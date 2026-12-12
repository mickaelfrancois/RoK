using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;
using Rok.Infrastructure.Scrobbling;

namespace Rok.Infrastructure.UnitTests.Scrobbling;

public class ListenBrainzClientTests
{
    private const string Token = "lb-secret-token-4242";

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Lines.Add(formatter(state, exception));

            if (exception is not null)
            {
                Lines.Add(exception.ToString());
            }
        }
    }

    private sealed record Captured(HttpRequestMessage Request, string? Body);

    private static (ListenBrainzClient Client, List<Captured> Requests, CapturingLogger<ListenBrainzClient> Logger) CreateClient(
        Func<HttpResponseMessage>? response = null,
        Exception? throws = null,
        string? token = Token)
    {
        List<Captured> requests = [];
        Mock<HttpMessageHandler> handler = new(MockBehavior.Strict);
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage req, CancellationToken _) =>
            {
                string? body = req.Content is null ? null : await req.Content.ReadAsStringAsync();
                requests.Add(new Captured(req, body));

                if (throws is not null) throw throws;

                return response!();
            });

        HttpClient http = new(handler.Object) { BaseAddress = new Uri("https://api.listenbrainz.org/") };
        Mock<IScrobbleCredentialStore> store = new();
        store.Setup(s => s.Get(EScrobbleService.ListenBrainz)).Returns(token);
        CapturingLogger<ListenBrainzClient> logger = new();

        return (new ListenBrainzClient(http, store.Object, logger), requests, logger);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static ScrobbleEntry Entry(long startedAt = 1_700_000_000, string? album = "Album", int? trackNumber = 3) =>
        new(EScrobbleService.ListenBrainz, "Artist", "Title", album, null, trackNumber, 200, startedAt);

    [Fact(DisplayName = "validate_token_returns_user_name_for_valid_token")]
    public async Task ValidateTokenAsync_ValidToken_ReturnsUserName()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"code":200,"valid":true,"user_name":"mickael"}"""));

        string? name = await client.ValidateTokenAsync(Token, CancellationToken.None);

        Assert.Equal("mickael", name);
        Assert.Equal("Token", requests[0].Request.Headers.Authorization!.Scheme);
        Assert.Equal(Token, requests[0].Request.Headers.Authorization!.Parameter);
        Assert.EndsWith("/1/validate-token", requests[0].Request.RequestUri!.AbsolutePath);
        Assert.DoesNotContain(Token, requests[0].Request.RequestUri!.AbsoluteUri);
    }

    [Fact(DisplayName = "validate_token_returns_null_when_valid_is_false")]
    public async Task ValidateTokenAsync_ValidFalse_ReturnsNull()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"code":200,"valid":false,"message":"Token invalid."}"""));

        string? name = await client.ValidateTokenAsync(Token, CancellationToken.None);

        Assert.Null(name);
    }

    [Fact(DisplayName = "validate_token_returns_null_on_401")]
    public async Task ValidateTokenAsync_Unauthorized_ReturnsNull()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.Unauthorized, """{"code":401}"""));

        string? name = await client.ValidateTokenAsync(Token, CancellationToken.None);

        Assert.Null(name);
    }

    [Fact(DisplayName = "validate_token_returns_null_on_network_error")]
    public async Task ValidateTokenAsync_NetworkError_ReturnsNull()
    {
        var (client, _, _) = CreateClient(throws: new HttpRequestException("boom"));

        string? name = await client.ValidateTokenAsync(Token, CancellationToken.None);

        Assert.Null(name);
    }

    [Fact(DisplayName = "submit_sends_import_listens_with_listened_at")]
    public async Task SubmitAsync_SendsImportBody_WithListenedAt()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"status":"ok"}"""));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry(1_700_000_000), Entry(1_700_000_300, album: null, trackNumber: null)], CancellationToken.None);

        Assert.False(result.IsAuthInvalid);
        Assert.All(result.Items, i => Assert.Equal(EScrobbleOutcome.Accepted, i.Outcome));
        Assert.Equal(2, result.Items.Count);
        Captured sent = Assert.Single(requests);
        Assert.Equal(HttpMethod.Post, sent.Request.Method);
        Assert.Equal(Token, sent.Request.Headers.Authorization!.Parameter);
        JsonNode body = JsonNode.Parse(sent.Body!)!;
        Assert.Equal("import", (string?)body["listen_type"]);
        JsonArray payload = body["payload"]!.AsArray();
        Assert.Equal(2, payload.Count);
        Assert.Equal(1_700_000_000L, (long?)payload[0]!["listened_at"]);
        Assert.Equal("Artist", (string?)payload[0]!["track_metadata"]!["artist_name"]);
        Assert.Equal("Title", (string?)payload[0]!["track_metadata"]!["track_name"]);
        Assert.Equal("Album", (string?)payload[0]!["track_metadata"]!["release_name"]);
        Assert.Equal(3, (int?)payload[0]!["track_metadata"]!["additional_info"]!["tracknumber"]);
        Assert.Equal(200_000L, (long?)payload[0]!["track_metadata"]!["additional_info"]!["duration_ms"]);
        Assert.Equal("Rok", (string?)payload[0]!["track_metadata"]!["additional_info"]!["submission_client"]);
        Assert.Equal(1_700_000_300L, (long?)payload[1]!["listened_at"]);
        Assert.Null(payload[1]!["track_metadata"]!["release_name"]);
        Assert.Null(payload[1]!["track_metadata"]!["additional_info"]!["tracknumber"]);
    }

    [Fact(DisplayName = "now_playing_sends_playing_now_without_listened_at")]
    public async Task UpdateNowPlayingAsync_SendsPlayingNow_WithoutListenedAt()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"status":"ok"}"""));

        await client.UpdateNowPlayingAsync(new ScrobbleTrack("Artist", "Title", "Album", null, 1, 200), CancellationToken.None);

        Captured sent = Assert.Single(requests);
        JsonNode body = JsonNode.Parse(sent.Body!)!;
        Assert.Equal("playing_now", (string?)body["listen_type"]);
        Assert.Null(body["payload"]![0]!["listened_at"]);
        Assert.Equal("Title", (string?)body["payload"]![0]!["track_metadata"]!["track_name"]);
        Assert.Equal(Token, sent.Request.Headers.Authorization!.Parameter);
    }

    [Fact(DisplayName = "now_playing_swallows_network_error")]
    public async Task UpdateNowPlayingAsync_NetworkError_DoesNotThrow()
    {
        var (client, requests, _) = CreateClient(throws: new HttpRequestException("boom"));

        Exception? thrown = await Record.ExceptionAsync(() => client.UpdateNowPlayingAsync(new ScrobbleTrack("Artist", "Title", null, null, null, 200), CancellationToken.None));

        Assert.Null(thrown);
        Assert.Single(requests);
    }

    [Fact(DisplayName = "submit_returns_auth_invalid_on_401")]
    public async Task SubmitAsync_Unauthorized_ReturnsAuthInvalid()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.Unauthorized, """{"code":401}"""));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry()], CancellationToken.None);

        Assert.True(result.IsAuthInvalid);
    }

    [Fact(DisplayName = "submit_returns_auth_invalid_without_stored_token_and_sends_nothing")]
    public async Task SubmitAsync_NoStoredToken_ReturnsAuthInvalidWithoutHttpCall()
    {
        var (client, requests, _) = CreateClient(token: null);

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry()], CancellationToken.None);

        Assert.True(result.IsAuthInvalid);
        Assert.Empty(requests);
    }

    [Theory(DisplayName = "submit_returns_retry_for_transient_statuses")]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SubmitAsync_TransientStatus_ReturnsRetry(HttpStatusCode status)
    {
        var (client, _, _) = CreateClient(() => Json(status, "{}"));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry(), Entry(1_700_000_100)], CancellationToken.None);

        Assert.False(result.IsAuthInvalid);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, i => Assert.Equal(EScrobbleOutcome.Retry, i.Outcome));
    }

    [Fact(DisplayName = "submit_reads_rate_limit_reset_header_on_429")]
    public async Task SubmitAsync_TooManyRequests_ReadsRetryAfter()
    {
        var (client, _, _) = CreateClient(() =>
        {
            HttpResponseMessage response = Json(HttpStatusCode.TooManyRequests, "{}");
            response.Headers.Add("X-RateLimit-Reset-In", "42");
            return response;
        });

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry()], CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(42), result.RetryAfter);
    }

    [Fact(DisplayName = "submit_returns_retry_on_network_error")]
    public async Task SubmitAsync_NetworkError_ReturnsRetry()
    {
        var (client, _, _) = CreateClient(throws: new HttpRequestException("boom"));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry()], CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Retry, Assert.Single(result.Items).Outcome);
    }

    [Fact(DisplayName = "submit_returns_retry_on_timeout")]
    public async Task SubmitAsync_Timeout_ReturnsRetry()
    {
        var (client, _, _) = CreateClient(throws: new TaskCanceledException("timeout", new TimeoutException()));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry()], CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Retry, Assert.Single(result.Items).Outcome);
    }

    [Fact(DisplayName = "submit_drops_batch_on_400")]
    public async Task SubmitAsync_BadRequest_DropsBatch()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.BadRequest, """{"code":400,"error":"invalid"}"""));

        ScrobbleSubmitResult result = await client.SubmitAsync([Entry(), Entry(1_700_000_100)], CancellationToken.None);

        Assert.False(result.IsAuthInvalid);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, i =>
        {
            Assert.Equal(EScrobbleOutcome.Dropped, i.Outcome);
            Assert.False(string.IsNullOrEmpty(i.Reason));
        });
    }

    [Fact(DisplayName = "submit_with_empty_batch_sends_nothing")]
    public async Task SubmitAsync_EmptyBatch_SendsNothing()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, "{}"));

        ScrobbleSubmitResult result = await client.SubmitAsync([], CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Empty(requests);
    }

    [Fact(DisplayName = "max_batch_size_is_100")]
    public void MaxBatchSize_Is100()
    {
        var (client, _, _) = CreateClient();

        Assert.Equal(100, client.MaxBatchSize);
        Assert.Equal(EScrobbleService.ListenBrainz, client.Service);
    }

    [Fact(DisplayName = "no_log_line_contains_the_token_on_any_path")]
    public async Task AllPaths_DoNotLogTheToken()
    {
        List<CapturingLogger<ListenBrainzClient>> loggers = [];
        Func<HttpResponseMessage>[] responses =
        [
            () => Json(HttpStatusCode.OK, """{"valid":true,"user_name":"u"}"""),
            () => Json(HttpStatusCode.Unauthorized, "{}"),
            () => Json(HttpStatusCode.BadRequest, "{}"),
            () => Json(HttpStatusCode.TooManyRequests, "{}"),
            () => Json(HttpStatusCode.InternalServerError, "{}"),
        ];

        foreach (Func<HttpResponseMessage> response in responses)
        {
            var (client, _, logger) = CreateClient(response);
            await client.ValidateTokenAsync(Token, CancellationToken.None);
            await client.SubmitAsync([Entry()], CancellationToken.None);
            await client.UpdateNowPlayingAsync(new ScrobbleTrack("A", "T", null, null, null, 100), CancellationToken.None);
            loggers.Add(logger);
        }

        var (failing, _, failingLogger) = CreateClient(throws: new HttpRequestException("boom"));
        await failing.ValidateTokenAsync(Token, CancellationToken.None);
        await failing.SubmitAsync([Entry()], CancellationToken.None);
        await failing.UpdateNowPlayingAsync(new ScrobbleTrack("A", "T", null, null, null, 100), CancellationToken.None);
        loggers.Add(failingLogger);

        Assert.Contains(loggers, l => l.Lines.Count > 0);
        Assert.All(loggers, l => Assert.DoesNotContain(l.Lines, line => line.Contains(Token, StringComparison.Ordinal)));
    }
}