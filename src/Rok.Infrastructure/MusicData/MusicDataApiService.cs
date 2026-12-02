using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Interfaces;
using Rok.Application.Options;

namespace Rok.Infrastructure.MusicData;

public class MusicDataApiService : IMusicDataApiService, IDisposable
{
    private const int KCacheDelayMinutes = 60 * 24;

    private const int KMinApiDelayDays = 7;

    private const string KInstallHeader = "X-Rok-Install";

    private readonly MusicDataApiOptions _musicDataApiOptions;

    private readonly IAppOptions _appOptions;

    private readonly HttpClient _httpClient;

    private readonly IHttpClientFactory _httpClientFactory;

    private readonly ILogger<MusicDataApiService> _logger;

    private static readonly SemaphoreSlim _concurrencyLimiter = new(5);

    private const int _concurrencyLimiterTimeout = 1000;

    public bool IsEnable { get; set; } = true;

    private readonly MemoryCache _artistCache = new(new MemoryCacheOptions());
    private readonly MemoryCache _albumCache = new(new MemoryCacheOptions());
    private readonly MemoryCache _lyricsCache = new(new MemoryCacheOptions());

    private bool _disposedValue;

    private DateTime? _ignoreRequestsUntil;
    private readonly object _rateLimitLock = new();
    public int RateLimitIgnoreSeconds { get; set; } = 60;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public MusicDataApiService(HttpClient httpClient, IHttpClientFactory httpClientFactory, IAppOptions appOptions, IOptions<MusicDataApiOptions> musicDataApiOptions, ILogger<MusicDataApiService> logger)
    {
        _httpClient = httpClient;
        _httpClientFactory = httpClientFactory;
        _appOptions = appOptions;
        _musicDataApiOptions = musicDataApiOptions.Value;
        _logger = logger;

        ConfigureHttpClient();
    }

    private void ConfigureHttpClient()
    {
        if (!_appOptions.NovaApiEnabled || _musicDataApiOptions.BaseAddress is null || _musicDataApiOptions.ApiKey is null)
        {
            _logger.LogInformation("RoK Music API is disabled.");

            IsEnable = false;
            return;
        }

        _logger.LogInformation("RoK Music API is enabled.");

        string appVersion = GetAppVersion();

        _httpClient.BaseAddress = new Uri(_musicDataApiOptions.BaseAddress);
        _httpClient.DefaultRequestHeaders.Add("User-Agent", $"Rok/{appVersion}");
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.Add("X-Api-Key", _musicDataApiOptions.ApiKey);
    }

    private static string GetAppVersion()
    {
        Assembly assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        return assembly.GetName().Version?.ToString() ?? "0.0.0";
    }

    public async Task<MusicDataArtistDto?> GetArtistAsync(string artistName, string? musicBrainzId)
    {
        if (!IsEnable)
            return null;

        if (artistName is null)
            return null;

        if (_artistCache.TryGetValue(artistName, out MusicDataArtistDto? cached))
            return cached;

        string url = string.IsNullOrEmpty(musicBrainzId)
            ? $"v1/artists/byname/{Uri.EscapeDataString(artistName)}"
            : $"v1/artists/bymbid/{Uri.EscapeDataString(musicBrainzId)}";

        (bool cacheable, MusicDataArtistDto? artist) = await GetAsync<MusicDataArtistDto>(url);

        if (cacheable)
            SaveArtistToCache(artistName, artist);

        return artist;
    }

    public async Task<MusicDataAlbumDto?> GetAlbumAsync(string albumName, string artistName, string? albumMusicBrainzId, string? artistMusicBrainzId)
    {
        if (!IsEnable)
            return null;

        if (artistName is null || albumName is null)
            return null;

        if (albumMusicBrainzId is not null && artistMusicBrainzId is null)
            albumMusicBrainzId = null;

        if (albumMusicBrainzId is null && artistMusicBrainzId is not null)
            artistMusicBrainzId = null;

        string key = $"{artistName}_{albumName}";

        if (_albumCache.TryGetValue(key, out MusicDataAlbumDto? cached))
            return cached;

        string url = string.IsNullOrEmpty(albumMusicBrainzId)
            ? $"v1/albums/byname/{Uri.EscapeDataString(artistName)}/{Uri.EscapeDataString(albumName)}"
            : $"v1/albums/bymbid/{Uri.EscapeDataString(artistMusicBrainzId!)}/{Uri.EscapeDataString(albumMusicBrainzId)}";

        (bool cacheable, MusicDataAlbumDto? album) = await GetAsync<MusicDataAlbumDto>(url);

        if (cacheable)
            SaveAlbumToCache(key, album);

        return album;
    }

    public async Task<MusicDataLyricsDto?> GetLyricsAsync(string artistName, string albumName, string title, long duration)
    {
        if (!IsEnable)
            return null;

        if (string.IsNullOrEmpty(artistName))
            return null;

        if (string.IsNullOrEmpty(title))
            return null;

        string key = $"{artistName}_{title}";

        if (_lyricsCache.TryGetValue(key, out MusicDataLyricsDto? cached))
            return cached;

        string url = $"v1/lyrics?artistName={Uri.EscapeDataString(artistName)}&albumName={Uri.EscapeDataString(albumName)}&title={Uri.EscapeDataString(title)}&duration={duration}";

        (bool cacheable, MusicDataLyricsDto? lyrics) = await GetAsync<MusicDataLyricsDto>(url);

        if (cacheable)
            SaveLyricsToCache(key, lyrics);

        return lyrics;
    }

    public async Task DownloadArtistPictureAsync(MusicDataArtistDto artist, string artistFile, CancellationToken cancellationToken)
    {
        if (!IsEnable)
            return;

        if (string.IsNullOrEmpty(artist.PictureUrl))
            return;

        try
        {
            await DownloadFileAsync(artist.PictureUrl, artistFile, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading artist picture {Url}", artistFile);
        }
    }

    public async Task DownloadArtistBackdropsAsync(MusicDataArtistDto artist, string artistFolder, CancellationToken cancellationToken)
    {
        if (!IsEnable)
            return;

        List<string> urls = new();
        if (!string.IsNullOrWhiteSpace(artist.FanartUrl))
            urls.Add(artist.FanartUrl);
        if (!string.IsNullOrWhiteSpace(artist.Fanart2Url))
            urls.Add(artist.Fanart2Url);
        if (!string.IsNullOrWhiteSpace(artist.Fanart3Url))
            urls.Add(artist.Fanart3Url);
        if (!string.IsNullOrWhiteSpace(artist.Fanart4Url))
            urls.Add(artist.Fanart4Url);
        if (!string.IsNullOrWhiteSpace(artist.Fanart5Url))
            urls.Add(artist.Fanart5Url);

        if (urls.Count == 0)
            return;

        foreach (string pictureUrl in urls)
        {
            string fileName = Path.Combine(artistFolder, "backdrop" + Guid.NewGuid().ToString("d") + ".jpg");

            try
            {
                await DownloadFileAsync(pictureUrl, fileName, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading artist backdrop {Url}", fileName);
            }
        }
    }

    public async Task DownloadCoverAsync(MusicDataAlbumDto album, string coverFile, CancellationToken cancellationToken)
    {
        if (!IsEnable)
            return;

        if (string.IsNullOrEmpty(album.PictureUrl))
            return;

        try
        {
            await DownloadFileAsync(album.PictureUrl, coverFile, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading album cover {Url}", coverFile);
        }
    }

    public bool IsApiRetryAllowed(DateTime? lastAttempt)
    {
        if (!lastAttempt.HasValue)
            return true;

        DateTime threshold = lastAttempt.Value.AddDays(KMinApiDelayDays);
        return DateTime.UtcNow >= threshold;
    }

    private async Task DownloadFileAsync(string url, string targetFile, CancellationToken cancellationToken)
    {
        HttpClient downloadClient = _httpClientFactory.CreateClient("MusicDataDownload");
        using HttpResponseMessage response = await downloadClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
            return;

        string? folder = Path.GetDirectoryName(targetFile);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        // Downloaded beside the target and moved over it only once complete, so a dropped
        // connection never leaves a truncated picture that would later pass for a valid one.
        string tempFile = targetFile + "." + Guid.NewGuid().ToString("n") + ".tmp";
        long? expectedLength = response.Content.Headers.ContentLength;

        try
        {
            long copied;

            using (Stream responseStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            using (FileStream fileStream = new(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true))
            {
                await responseStream.CopyToAsync(fileStream, cancellationToken);
                await fileStream.FlushAsync(cancellationToken);

                copied = fileStream.Length;
            }

            if (expectedLength.HasValue && expectedLength.Value != copied)
                throw new IOException($"Incomplete download: expected {expectedLength.Value} bytes, received {copied}.");

            File.Move(tempFile, targetFile, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(tempFile);
            }
            catch (IOException)
            {
                /* Best effort cleanup */
            }

            throw;
        }
    }

    private void SaveArtistToCache(string key, MusicDataArtistDto? artist)
    {
        using ICacheEntry entry = _artistCache.CreateEntry(key);

        entry.Value = artist;
        entry.AbsoluteExpiration = DateTime.UtcNow.AddMinutes(KCacheDelayMinutes);
    }

    private void SaveAlbumToCache(string key, MusicDataAlbumDto? album)
    {
        using ICacheEntry entry = _albumCache.CreateEntry(key);

        entry.Value = album;
        entry.AbsoluteExpiration = DateTime.UtcNow.AddMinutes(KCacheDelayMinutes);
    }

    private void SaveLyricsToCache(string key, MusicDataLyricsDto? lyrics)
    {
        using ICacheEntry entry = _lyricsCache.CreateEntry(key);

        entry.Value = lyrics;
        entry.AbsoluteExpiration = DateTime.UtcNow.AddMinutes(KCacheDelayMinutes);
    }

    // Cacheable is true only when the API gave a definitive answer (a 2xx
    // response — even an empty one — or a 404 "not found"). Transient outcomes
    // (active rate-limit window, busy concurrency limiter, cancellation, network
    // errors, auth/server errors) return Cacheable = false so the caller retries
    // on the next request instead of caching the failure for hours.
    private async Task<(bool Cacheable, T? Value)> GetAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        if (IsRateLimitActive(out DateTime ignoreUntilSnapshot))
        {
            _logger.LogDebug("Skipping request due to active rate-limit window until {Until} for {Url}", ignoreUntilSnapshot, url);
            return (false, default);
        }

        bool acquired;

        try
        {
            acquired = await _concurrencyLimiter.WaitAsync(_concurrencyLimiterTimeout, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Request cancelled before entering limiter {Url}", url);
            return (false, default);
        }

        if (!acquired)
        {
            _logger.LogWarning("Concurrency limiter timed out for {Url}", url);
            return (false, default);
        }

        try
        {
            _logger.LogDebug("Sending request to RoK API {Url}", url);

            using HttpRequestMessage request = CreateGetRequest(url);
            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("RoK API response successful {Url}", url);

                using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                T? result = await JsonSerializer.DeserializeAsync<T>(stream, _jsonOptions, cancellationToken);

                return (true, result);
            }

            _logger.LogError("RoK API response {Error} {Url}", response.StatusCode, url);
            HandleErrorResponse(response);

            bool isDefinitiveNegative = response.StatusCode == System.Net.HttpStatusCode.NotFound;

            return (isDefinitiveNegative, default);
        }
        catch (OperationCanceledException)
        {
            // Cancellation requested by caller — expected, no action needed
            return (false, default);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HTTP error {Url}", url);
            return (false, default);
        }
        finally
        {
            try
            {
                _concurrencyLimiter.Release();
            }
            catch (SemaphoreFullException ex)
            {
                _logger.LogWarning(ex, "Semaphore release called when full for {Url}", url);
            }
        }
    }

    // The install id is read on every request so that it reflects the loaded settings
    // and a telemetry opt-out made during the session.
    private HttpRequestMessage CreateGetRequest(string url)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);

        if (_appOptions.TelemetryEnabled)
            request.Headers.Add(KInstallHeader, _appOptions.Id.ToString());

        return request;
    }

    private void HandleErrorResponse(HttpResponseMessage response)
    {
        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden || response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            _logger.LogInformation("RoK API will be disabled because RoK API response with error 401: unauthorized");
            IsEnable = false;
        }

        if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
        {
            _logger.LogInformation("RoK API will be disabled because RoK API response with error 503: Service unavailable");
            IsEnable = false;
        }

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            _logger.LogInformation("RoK API rate limit exceeded.");
            DeterminateRateLimitReset(response);
        }
    }

    private bool IsRateLimitActive(out DateTime until)
    {
        DateTime? snapshot;
        lock (_rateLimitLock)
        {
            snapshot = _ignoreRequestsUntil;
        }

        if (snapshot.HasValue && DateTime.UtcNow < snapshot.Value)
        {
            until = snapshot.Value;
            return true;
        }

        until = default;
        return false;
    }

    private void DeterminateRateLimitReset(HttpResponseMessage response)
    {
        var ignoreDuration = TimeSpan.FromSeconds(RateLimitIgnoreSeconds);

        if (response.Headers.RetryAfter != null)
        {
            if (response.Headers.RetryAfter.Delta.HasValue)
            {
                ignoreDuration = response.Headers.RetryAfter.Delta.Value;
            }
            else if (response.Headers.RetryAfter.Date.HasValue)
            {
                DateTimeOffset date = response.Headers.RetryAfter.Date.Value;

                TimeSpan delta = date - DateTimeOffset.UtcNow;
                if (delta > TimeSpan.Zero)
                    ignoreDuration = delta;
            }
        }

        DateTime until = DateTime.UtcNow.Add(ignoreDuration);

        lock (_rateLimitLock)
        {
            _ignoreRequestsUntil = until;
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposedValue)
        {
            _disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}