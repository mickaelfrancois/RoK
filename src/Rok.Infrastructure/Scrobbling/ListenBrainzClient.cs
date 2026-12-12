using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;

namespace Rok.Infrastructure.Scrobbling;

internal sealed class ListenBrainzClient(
    HttpClient http,
    IScrobbleCredentialStore credentials,
    ILogger<ListenBrainzClient> logger)
    : IScrobbleServiceClient, IListenBrainzAuthClient
{
    private const string SubmitClientName = "Rok";

    public EScrobbleService Service => EScrobbleService.ListenBrainz;

    public int MaxBatchSize => 100;

    public async Task<string?> ValidateTokenAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, "1/validate-token");
            request.Headers.Authorization = new AuthenticationHeaderValue("Token", token);

            using HttpResponseMessage response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("ListenBrainz token validation failed with status {StatusCode}", (int)response.StatusCode);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(ct);
            JsonNode? root = JsonNode.Parse(json);

            bool valid = root?["valid"]?.GetValue<bool>() ?? false;
            string? userName = root?["user_name"]?.GetValue<string>();

            return valid && !string.IsNullOrWhiteSpace(userName) ? userName : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning("ListenBrainz token validation failed: {ErrorType}", ex.GetType().Name);
            return null;
        }
    }

    public async Task UpdateNowPlayingAsync(ScrobbleTrack track, CancellationToken ct)
    {
        string? token = credentials.Get(EScrobbleService.ListenBrainz);

        if (string.IsNullOrEmpty(token)) return;

        JsonObject payloadItem = new()
        {
            ["track_metadata"] = BuildMetadata(track.Artist, track.Title, track.Album, track.TrackNumber, track.DurationSeconds),
        };

        HttpStatusCode? status = await PostAsync("playing_now", [payloadItem], token, ct);

        if (status is { } code && code != HttpStatusCode.OK)
        {
            logger.LogDebug("ListenBrainz playing_now answered {StatusCode}", (int)code);
        }
    }

    public async Task<ScrobbleSubmitResult> SubmitAsync(IReadOnlyList<ScrobbleEntry> entries, CancellationToken ct)
    {
        if (entries.Count == 0) return new ScrobbleSubmitResult(false, []);

        string? token = credentials.Get(EScrobbleService.ListenBrainz);

        if (string.IsNullOrEmpty(token)) return ScrobbleSubmitResult.AuthInvalid();

        List<JsonObject> payload = entries
            .Select(e => new JsonObject
            {
                ["listened_at"] = e.StartedAtUnix,
                ["track_metadata"] = BuildMetadata(e.Artist, e.Title, e.Album, e.TrackNumber, e.DurationSeconds),
            })
            .ToList();

        (HttpStatusCode? status, TimeSpan? retryAfter) = await PostWithRetryHintAsync("import", payload, token, ct);

        return status switch
        {
            HttpStatusCode.OK => ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Accepted),
            HttpStatusCode.Unauthorized => ScrobbleSubmitResult.AuthInvalid(),
            HttpStatusCode.BadRequest => DropBatch(entries.Count),
            _ => ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Retry, retryAfter),
        };
    }

    private ScrobbleSubmitResult DropBatch(int count)
    {
        logger.LogWarning("ListenBrainz rejected a batch of {Count} listens as invalid; dropping it", count);

        return ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Dropped("rejected by ListenBrainz (HTTP 400)"));
    }

    private static JsonObject BuildMetadata(string artist, string title, string? album, int? trackNumber, int durationSeconds)
    {
        JsonObject additionalInfo = new()
        {
            ["submission_client"] = SubmitClientName,
        };

        if (trackNumber is { } number)
        {
            additionalInfo["tracknumber"] = number;
        }

        if (durationSeconds > 0)
        {
            additionalInfo["duration_ms"] = durationSeconds * 1000L;
        }

        JsonObject metadata = new()
        {
            ["artist_name"] = artist,
            ["track_name"] = title,
        };

        if (!string.IsNullOrWhiteSpace(album))
        {
            metadata["release_name"] = album;
        }

        metadata["additional_info"] = additionalInfo;

        return metadata;
    }

    private async Task<HttpStatusCode?> PostAsync(string listenType, IEnumerable<JsonObject> payload, string token, CancellationToken ct)
    {
        (HttpStatusCode? status, _) = await PostWithRetryHintAsync(listenType, payload, token, ct);

        return status;
    }

    private async Task<(HttpStatusCode? Status, TimeSpan? RetryAfter)> PostWithRetryHintAsync(
        string listenType,
        IEnumerable<JsonObject> payload,
        string token,
        CancellationToken ct)
    {
        try
        {
            JsonObject body = new()
            {
                ["listen_type"] = listenType,
                ["payload"] = new JsonArray(payload.Select(p => (JsonNode?)p).ToArray()),
            };

            using HttpRequestMessage request = new(HttpMethod.Post, "1/submit-listens")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Token", token);

            using HttpResponseMessage response = await http.SendAsync(request, ct);

            if (response.StatusCode != HttpStatusCode.OK)
            {
                logger.LogWarning("ListenBrainz {ListenType} answered {StatusCode}", listenType, (int)response.StatusCode);
            }

            return (response.StatusCode, ReadRetryAfter(response));
        }
        catch (Exception ex)
        {
            logger.LogWarning("ListenBrainz {ListenType} failed: {ErrorType}", listenType, ex.GetType().Name);

            return (null, null);
        }
    }

    private static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("X-RateLimit-Reset-In", out IEnumerable<string>? values)
            && int.TryParse(values.FirstOrDefault(), out int seconds)
            && seconds > 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        return null;
    }
}