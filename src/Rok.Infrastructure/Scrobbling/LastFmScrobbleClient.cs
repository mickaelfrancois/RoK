using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Options;
using Rok.Domain.Enums;

namespace Rok.Infrastructure.Scrobbling;

internal sealed class LastFmScrobbleClient(
    HttpClient http,
    IOptions<LastFmOptions> options,
    IScrobbleCredentialStore credentials,
    ILogger<LastFmScrobbleClient> logger)
    : IScrobbleServiceClient, ILastFmAuthClient
{
    private const string AuthorizeUrl = "https://www.last.fm/api/auth/";
    private const int TransportError = -1;
    private const int ErrorInvalidAuthToken = 4;
    private const int ErrorInvalidParameters = 6;
    private const int ErrorInvalidSession = 9;
    private const int ErrorInvalidSignature = 13;
    private const int ErrorTokenNotAuthorized = 14;
    private const int ErrorKeySuspended = 26;

    private LastFmOptions Options => options.Value;

    public EScrobbleService Service => EScrobbleService.LastFm;

    public int MaxBatchSize => 50;

    public async Task<string?> GetTokenAsync(CancellationToken ct)
    {
        if (!Options.IsConfigured) return null;

        (JsonNode? root, int? error) = await CallAsync("auth.getToken", [], null, ct);

        string? token = root?["token"]?.GetValue<string>();

        return error is null && !string.IsNullOrWhiteSpace(token) ? token : null;
    }

    public string GetAuthorizeUrl(string token)
    {
        if (!Options.IsConfigured) return string.Empty;

        return $"{AuthorizeUrl}?api_key={Uri.EscapeDataString(Options.ApiKey!)}&token={Uri.EscapeDataString(token)}";
    }

    public async Task<LastFmSessionResult> GetSessionAsync(string token, CancellationToken ct)
    {
        if (!Options.IsConfigured || string.IsNullOrWhiteSpace(token)) return LastFmSessionResult.Failed;

        (JsonNode? root, int? error) = await CallAsync("auth.getSession", [new("token", token)], null, ct);

        if (error == ErrorTokenNotAuthorized) return LastFmSessionResult.Pending;

        string? key = root?["session"]?["key"]?.GetValue<string>();
        string? name = root?["session"]?["name"]?.GetValue<string>();

        if (error is not null || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(name))
        {
            return LastFmSessionResult.Failed;
        }

        return LastFmSessionResult.Connected(key, name);
    }

    public async Task UpdateNowPlayingAsync(ScrobbleTrack track, CancellationToken ct)
    {
        if (!Options.IsConfigured) return;

        string? sessionKey = credentials.Get(EScrobbleService.LastFm);

        if (string.IsNullOrEmpty(sessionKey)) return;

        List<KeyValuePair<string, string>> parameters =
        [
            new("artist", track.Artist),
            new("track", track.Title),
        ];

        AddOptional(parameters, "album", track.Album);
        AddOptional(parameters, "albumArtist", track.AlbumArtist);
        AddOptional(parameters, "trackNumber", track.TrackNumber);
        AddOptional(parameters, "duration", track.DurationSeconds > 0 ? track.DurationSeconds : null);

        (_, int? error) = await CallAsync("track.updateNowPlaying", parameters, sessionKey, ct);

        if (error is { } code)
        {
            logger.LogDebug("Last.fm track.updateNowPlaying answered error {ErrorCode}", code);
        }
    }

    public async Task<ScrobbleSubmitResult> SubmitAsync(IReadOnlyList<ScrobbleEntry> entries, CancellationToken ct)
    {
        if (entries.Count == 0) return new ScrobbleSubmitResult(false, []);

        if (!Options.IsConfigured) return ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Retry);

        string? sessionKey = credentials.Get(EScrobbleService.LastFm);

        if (string.IsNullOrEmpty(sessionKey)) return ScrobbleSubmitResult.AuthInvalid();

        List<KeyValuePair<string, string>> parameters = [];

        for (int i = 0; i < entries.Count; i++)
        {
            ScrobbleEntry entry = entries[i];

            parameters.Add(new($"artist[{i}]", entry.Artist));
            parameters.Add(new($"track[{i}]", entry.Title));
            parameters.Add(new($"timestamp[{i}]", entry.StartedAtUnix.ToString(CultureInfo.InvariantCulture)));
            AddOptional(parameters, $"album[{i}]", entry.Album);
            AddOptional(parameters, $"albumArtist[{i}]", entry.AlbumArtist);
            AddOptional(parameters, $"trackNumber[{i}]", entry.TrackNumber);
            AddOptional(parameters, $"duration[{i}]", entry.DurationSeconds > 0 ? entry.DurationSeconds : null);
        }

        (JsonNode? root, int? error) = await CallAsync("track.scrobble", parameters, sessionKey, ct);

        if (error is { } code) return MapBatchError(code, entries.Count);

        return root is null
            ? ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Retry)
            : MapItems(root, entries.Count);
    }

    private static void AddOptional(List<KeyValuePair<string, string>> parameters, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parameters.Add(new(name, value));
        }
    }

    private static void AddOptional(List<KeyValuePair<string, string>> parameters, string name, int? value)
    {
        if (value is { } number)
        {
            parameters.Add(new(name, number.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private ScrobbleSubmitResult MapBatchError(int code, int count)
    {
        logger.LogWarning("Last.fm track.scrobble answered error {ErrorCode}", code);

        return code switch
        {
            ErrorInvalidSession or ErrorInvalidAuthToken or ErrorKeySuspended => ScrobbleSubmitResult.AuthInvalid(),
            ErrorInvalidParameters or ErrorInvalidSignature => ScrobbleSubmitResult.ForAll(
                count,
                ScrobbleItemResult.Dropped($"rejected by Last.fm (error {code})")),
            _ => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Retry),
        };
    }

    private ScrobbleSubmitResult MapItems(JsonNode root, int count)
    {
        List<JsonNode?> nodes = root["scrobbles"]?["scrobble"] switch
        {
            JsonArray array => [.. array],
            JsonObject single => [single],
            _ => [],
        };

        if (nodes.Count != count)
        {
            logger.LogWarning("Last.fm returned {Returned} results for a batch of {Count} listens", nodes.Count, count);

            return ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Retry);
        }

        return new ScrobbleSubmitResult(false, nodes.Select(MapItem).ToArray());
    }

    private ScrobbleItemResult MapItem(JsonNode? node)
    {
        int ignoredCode = ReadInt(node?["ignoredMessage"]?["code"]) ?? 0;

        if (ignoredCode == 0) return ScrobbleItemResult.Accepted;

        if (ignoredCode is >= 1 and <= 4)
        {
            logger.LogWarning("Last.fm ignored a listen with code {IgnoredCode}", ignoredCode);

            return ScrobbleItemResult.Dropped($"ignored by Last.fm (code {ignoredCode})");
        }

        return ScrobbleItemResult.Retry;
    }

    private async Task<(JsonNode? Root, int? Error)> CallAsync(
        string method,
        List<KeyValuePair<string, string>> parameters,
        string? sessionKey,
        CancellationToken ct)
    {
        try
        {
            List<KeyValuePair<string, string>> form =
            [
                new("method", method),
                new("api_key", Options.ApiKey!),
                .. parameters,
            ];

            if (sessionKey is not null)
            {
                form.Add(new("sk", sessionKey));
            }

            form.Add(new("api_sig", LastFmSignature.Compute(form, Options.ApiSecret!)));
            form.Add(new("format", "json"));

            using HttpRequestMessage request = new(HttpMethod.Post, string.Empty)
            {
                Content = new FormUrlEncodedContent(form),
            };

            using HttpResponseMessage response = await http.SendAsync(request, ct);

            string body = await response.Content.ReadAsStringAsync(ct);
            JsonNode? root = TryParse(body);
            int? error = ReadInt(root?["error"]);

            if (error is null && !response.IsSuccessStatusCode)
            {
                logger.LogWarning("Last.fm {Method} answered {StatusCode}", method, (int)response.StatusCode);

                return (null, TransportError);
            }

            return (root, error);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Last.fm {Method} failed: {ErrorType}", method, ex.GetType().Name);

            return (null, TransportError);
        }
    }

    private static JsonNode? TryParse(string body)
    {
        try
        {
            return JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? ReadInt(JsonNode? node)
    {
        if (node is not JsonValue value) return null;

        if (value.TryGetValue(out int number)) return number;

        return value.TryGetValue(out string? text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;
    }
}