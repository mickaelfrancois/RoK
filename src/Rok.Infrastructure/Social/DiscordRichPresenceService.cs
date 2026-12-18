using System.Diagnostics.CodeAnalysis;
using System.Text;
using DiscordRPC;
using DiscordRPC.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Options;

namespace Rok.Infrastructure.Social;

public sealed class DiscordRichPresenceService : IDisposable, IDiscordRichPresenceService
{
    private const string StoreUrl = "https://apps.microsoft.com/store/detail/9NX19R28Q92S?cid=discord-rpc";

    private const int MaxFieldBytes = 128;

    private readonly DiscordRpcClient? _client;
    private readonly ILogger<DiscordRichPresenceService> _logger;
    private readonly IAppOptions _appOptions;
    private readonly ITelemetryClient _telemetryClient;
    private readonly object _lock = new();
    private int _connectionReported;
    private bool _isInitialized;
    private bool _disposed;
    private string _currentStationName = string.Empty;

    public DiscordRichPresenceService(ILogger<DiscordRichPresenceService> logger, IOptions<DiscordOptions> discordOptions, IAppOptions appOptions, ITelemetryClient telemetryClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _appOptions = appOptions ?? throw new ArgumentNullException(nameof(appOptions));
        _telemetryClient = telemetryClient ?? throw new ArgumentNullException(nameof(telemetryClient));

        string? applicationId = discordOptions?.Value?.ApplicationId;

        if (string.IsNullOrWhiteSpace(applicationId))
        {
            _logger.LogWarning("Discord ApplicationId is not configured. Discord Rich Presence will be disabled.");
            return;
        }

        try
        {
            _client = new DiscordRpcClient(applicationId)
            {
                Logger = new ConsoleLogger { Level = DiscordRPC.Logging.LogLevel.Warning }
            };

            _client.OnReady += (sender, e) =>
            {
                if (_disposed || e?.User == null) return;
                _logger.LogInformation("Discord Rich Presence connected for {User}", e.User.Username);

                if (Interlocked.Exchange(ref _connectionReported, 1) == 0)
                    _ = _telemetryClient.CaptureEventAsync("Feature", "DiscordConnected");
            };

            _client.OnError += (sender, e) =>
            {
                if (_disposed || e == null) return;
                _logger.LogError("Discord RPC error: {Message}", e.Message);
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create Discord RPC client");
            _client = null;
        }
    }

    public void Initialize()
    {
        lock (_lock)
        {
            if (_disposed || _client == null)
                return;

            if (string.IsNullOrEmpty(_client.ApplicationID))
                return;

            if (_isInitialized)
                return;

            try
            {
                _client.Initialize();
                _isInitialized = true;
                _logger.LogInformation("Discord Rich Presence initialized");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Discord Rich Presence");
            }
        }
    }

    public void UpdatePresence(string trackTitle, string artistName, string albumName, TimeSpan elapsed, TimeSpan duration)
    {
        lock (_lock)
        {
            if (!CanPublish())
                return;

            if (string.IsNullOrWhiteSpace(trackTitle))
                return;

            try
            {
                RichPresence presence = new()
                {
                    Details = TruncateUtf8(trackTitle, MaxFieldBytes),
                    State = string.IsNullOrWhiteSpace(artistName) ? "Unknown Artist" : TruncateUtf8($"by {artistName}", MaxFieldBytes),
                    StatusDisplay = StatusDisplayType.Details,
                    Type = ActivityType.Listening,
                    Buttons =
                    [
                        new Button { Label = "Download Rok", Url = StoreUrl }
                    ]
                };

                _client.SetPresence(presence);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while updating Discord presence");
            }
        }
    }

    public void UpdateRadioStation(RadioStationDto station)
    {
        lock (_lock)
        {
            if (!CanPublish())
                return;

            _currentStationName = station.Name;

            try
            {
                RichPresence presence = new()
                {
                    Details = TruncateUtf8($"Listening to {station.Name}", MaxFieldBytes),
                    State = string.Empty,
                    StatusDisplay = StatusDisplayType.Details,
                    Type = ActivityType.Listening,
                    Buttons =
                    [
                        new Button { Label = "Download Rok", Url = StoreUrl }
                    ]
                };

                _client.SetPresence(presence);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while updating Discord radio station presence");
            }
        }
    }

    public void UpdateRadioMetadata(string streamTitle)
    {
        lock (_lock)
        {
            if (!CanPublish())
                return;

            try
            {
                RichPresence presence = new()
                {
                    Details = TruncateUtf8($"Listening to {_currentStationName}", MaxFieldBytes),
                    State = TruncateUtf8(streamTitle, MaxFieldBytes),
                    StatusDisplay = StatusDisplayType.Details,
                    Type = ActivityType.Listening,
                    Buttons =
                    [
                        new Button { Label = "Download Rok", Url = StoreUrl }
                    ]
                };

                _client.SetPresence(presence);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while updating Discord radio metadata presence");
            }
        }
    }

    internal static string TruncateUtf8(string value, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(value) <= maxBytes)
            return value;

        int byteCount = 0;
        int index = 0;

        while (index < value.Length)
        {
            int charCount = char.IsSurrogatePair(value, index) ? 2 : 1;
            int charBytes = Encoding.UTF8.GetByteCount(value.AsSpan(index, charCount));

            if (byteCount + charBytes > maxBytes)
                break;

            byteCount += charBytes;
            index += charCount;
        }

        return value[..index];
    }

    [MemberNotNullWhen(true, nameof(_client))]
    private bool CanPublish()
    {
        return !_disposed && _client != null && _isInitialized && _appOptions.DiscordRichPresenceEnabled;
    }

    public void ClearPresence()
    {
        lock (_lock)
        {
            if (_disposed || _client == null || !_isInitialized)
                return;

            _currentStationName = string.Empty;

            try
            {
                _client.ClearPresence();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while clearing Discord presence");
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            if (_client != null)
            {
                try
                {
                    if (_isInitialized)
                    {
                        _client.ClearPresence();
                        _client.Deinitialize();
                    }
                    _client.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during Discord client disposal");
                }
            }

            _isInitialized = false;
            _disposed = true;
        }
    }
}