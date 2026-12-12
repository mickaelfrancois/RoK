using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Windows.Networking.Connectivity;

namespace Rok.Infrastructure.Network;

/// <summary>Reads internet access from <see cref="NetworkInformation"/> and raises <see cref="ConnectivityChanged"/> when it changes.</summary>
public sealed class NetworkStatusProvider : INetworkStatusProvider, IDisposable
{
    private readonly ILogger<NetworkStatusProvider> _logger;
    private readonly bool _subscribed;
    private int _lastConnected;
    private int _readFailureLogged;

    /// <summary>Initializes a new instance of the <see cref="NetworkStatusProvider"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public NetworkStatusProvider(ILogger<NetworkStatusProvider> logger)
    {
        _logger = logger;
        _lastConnected = ReadIsConnected() ? 1 : 0;

        try
        {
            NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
            _subscribed = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Network: could not subscribe to connectivity changes");
        }
    }

    /// <inheritdoc />
    public event EventHandler<bool>? ConnectivityChanged;

    /// <inheritdoc />
    public bool IsConnected => ReadIsConnected();

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_subscribed)
            return;

        try
        {
            NetworkInformation.NetworkStatusChanged -= OnNetworkStatusChanged;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Network: could not unsubscribe from connectivity changes");
        }
    }

    private bool ReadIsConnected()
    {
        try
        {
            ConnectionProfile? profile = NetworkInformation.GetInternetConnectionProfile();

            return profile?.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
        }
        catch (Exception ex)
        {
            if (Interlocked.Exchange(ref _readFailureLogged, 1) == 0)
                _logger.LogWarning(ex, "Network: could not read the connectivity, assuming connected");

            return true;
        }
    }

    private void OnNetworkStatusChanged(object? sender)
    {
        try
        {
            int connected = ReadIsConnected() ? 1 : 0;

            if (Interlocked.Exchange(ref _lastConnected, connected) == connected)
                return;

            ConnectivityChanged?.Invoke(this, connected == 1);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Network: connectivity change handler failed");
        }
    }
}