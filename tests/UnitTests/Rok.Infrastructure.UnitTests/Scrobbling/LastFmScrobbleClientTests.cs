using System.Net;
using System.Text;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Options;
using Rok.Domain.Enums;
using Rok.Infrastructure.Scrobbling;

namespace Rok.Infrastructure.UnitTests.Scrobbling;

public class LastFmScrobbleClientTests
{
    private const string SessionKey = "lf-session-key-9876";
    private const string ApiKey = "lf-api-key";
    private const string ApiSecret = "lf-api-secret-5555";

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

    private sealed record Captured(HttpRequestMessage Request, string? Body)
    {
        public System.Collections.Specialized.NameValueCollection Form => HttpUtility.ParseQueryString(Body ?? string.Empty);
    }

    private static (LastFmScrobbleClient Client, List<Captured> Requests, CapturingLogger<LastFmScrobbleClient> Logger) CreateClient(
        Func<HttpResponseMessage>? response = null,
        Exception? throws = null,
        string? sessionKey = SessionKey,
        bool configured = true)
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

        HttpClient http = new(handler.Object) { BaseAddress = new Uri("https://ws.audioscrobbler.com/2.0/") };
        Mock<IScrobbleCredentialStore> store = new();
        store.Setup(s => s.Get(EScrobbleService.LastFm)).Returns(sessionKey);
        CapturingLogger<LastFmScrobbleClient> logger = new();
        LastFmOptions opts = configured ? new() { ApiKey = ApiKey, ApiSecret = ApiSecret } : new();

        return (new LastFmScrobbleClient(http, Options.Create(opts), store.Object, logger), requests, logger);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static ScrobbleEntry Entry(int i, string? album = "Album", int? trackNumber = 3) =>
        new(EScrobbleService.LastFm, $"Artist{i}", $"Title{i}", album, "AlbumArtist", trackNumber, 200, 1_700_000_000 + i);

    private static List<ScrobbleEntry> Entries(int count) => Enumerable.Range(0, count).Select(i => Entry(i)).ToList();

    private static string ScrobbleResponse(params string[] ignoredCodes)
    {
        IEnumerable<string> items = ignoredCodes.Select(c => $$$"""{"track":{"#text":"t"},"ignoredMessage":{"code":"{{{c}}}","#text":""}}""");

        return """{"scrobbles":{"scrobble":[""" + string.Join(",", items) + """],"@attr":{"accepted":1,"ignored":0}}}""";
    }

    private static string ErrorResponse(int code) => $$$"""{"error":{{{code}}},"message":"x"}""";

    [Fact(DisplayName = "submit_posts_indexed_signed_form_for_a_batch_of_50")]
    public async Task SubmitAsync_BatchOf50_PostsIndexedForm()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, ScrobbleResponse(Enumerable.Repeat("0", 50).ToArray())));
        List<ScrobbleEntry> entries = Entries(50);

        ScrobbleSubmitResult result = await client.SubmitAsync(entries, CancellationToken.None);

        Assert.Equal(50, result.Items.Count);
        Assert.All(result.Items, i => Assert.Equal(EScrobbleOutcome.Accepted, i.Outcome));
        Assert.Equal(HttpMethod.Post, requests[0].Request.Method);
        Assert.Equal("https://ws.audioscrobbler.com/2.0/", requests[0].Request.RequestUri!.AbsoluteUri);
        Assert.DoesNotContain("sk", requests[0].Request.RequestUri!.Query);
        Assert.DoesNotContain("api_sig", requests[0].Request.RequestUri!.AbsoluteUri);
        var form = requests[0].Form;
        Assert.Equal("track.scrobble", form["method"]);
        Assert.Equal(ApiKey, form["api_key"]);
        Assert.Equal(SessionKey, form["sk"]);
        Assert.Equal("json", form["format"]);
        Assert.Equal("Artist49", form["artist[49]"]);
        Assert.Equal("Title0", form["track[0]"]);
        Assert.Equal("1700000007", form["timestamp[7]"]);
        Assert.Equal("Album", form["album[3]"]);
        Assert.Equal("AlbumArtist", form["albumArtist[3]"]);
        Assert.Equal("3", form["trackNumber[3]"]);
        Assert.Equal("200", form["duration[3]"]);
        Assert.False(string.IsNullOrEmpty(form["api_sig"]));
    }

    [Fact(DisplayName = "submit_signature_matches_the_sent_parameters")]
    public async Task SubmitAsync_Signature_IsComputedOverSentParameters()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, ScrobbleResponse("0")));

        await client.SubmitAsync([Entry(0)], CancellationToken.None);

        var form = requests[0].Form;
        List<KeyValuePair<string, string>> sent = form.AllKeys
            .Where(k => k is not null && k != "api_sig")
            .Select(k => new KeyValuePair<string, string>(k!, form[k]!))
            .ToList();
        Assert.Equal(LastFmSignature.Compute(sent, ApiSecret), form["api_sig"]);
    }

    [Fact(DisplayName = "submit_omits_missing_optional_fields")]
    public async Task SubmitAsync_NoAlbumNoTrackNumber_OmitsFields()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, ScrobbleResponse("0")));

        await client.SubmitAsync([Entry(0, album: null, trackNumber: null)], CancellationToken.None);

        var form = requests[0].Form;
        Assert.Null(form["album[0]"]);
        Assert.Null(form["trackNumber[0]"]);
    }

    [Fact(DisplayName = "submit_maps_ignored_code_3_to_dropped_and_accepted_per_item")]
    public async Task SubmitAsync_MixedIgnored_MapsPerItem()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.OK, ScrobbleResponse("3", "0")));

        ScrobbleSubmitResult result = await client.SubmitAsync(Entries(2), CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Dropped, result.Items[0].Outcome);
        Assert.Equal(EScrobbleOutcome.Accepted, result.Items[1].Outcome);
    }

    [Fact(DisplayName = "submit_maps_ignored_code_5_to_retry")]
    public async Task SubmitAsync_IgnoredCode5_MapsToRetry()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.OK, ScrobbleResponse("5")));

        ScrobbleSubmitResult result = await client.SubmitAsync(Entries(1), CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Retry, result.Items[0].Outcome);
    }

    [Fact(DisplayName = "submit_handles_single_scrobble_object_response")]
    public async Task SubmitAsync_SingleObjectResponse_IsAccepted()
    {
        const string body = """{"scrobbles":{"scrobble":{"ignoredMessage":{"code":"0","#text":""}},"@attr":{"accepted":1,"ignored":0}}}""";
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.OK, body));

        ScrobbleSubmitResult result = await client.SubmitAsync(Entries(1), CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Accepted, Assert.Single(result.Items).Outcome);
    }

    [Theory(DisplayName = "submit_maps_error_codes_to_batch_result")]
    [InlineData(9, true, EScrobbleOutcome.Accepted)]
    [InlineData(4, true, EScrobbleOutcome.Accepted)]
    [InlineData(26, true, EScrobbleOutcome.Accepted)]
    [InlineData(11, false, EScrobbleOutcome.Retry)]
    [InlineData(16, false, EScrobbleOutcome.Retry)]
    [InlineData(29, false, EScrobbleOutcome.Retry)]
    [InlineData(6, false, EScrobbleOutcome.Dropped)]
    [InlineData(13, false, EScrobbleOutcome.Dropped)]
    public async Task SubmitAsync_ErrorCode_MapsToBatchResult(int code, bool authInvalid, EScrobbleOutcome expected)
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.Forbidden, ErrorResponse(code)));

        ScrobbleSubmitResult result = await client.SubmitAsync(Entries(2), CancellationToken.None);

        Assert.Equal(authInvalid, result.IsAuthInvalid);

        if (!authInvalid)
        {
            Assert.Equal(2, result.Items.Count);
            Assert.All(result.Items, i => Assert.Equal(expected, i.Outcome));
        }
    }

    [Fact(DisplayName = "submit_maps_http_500_and_network_error_to_retry")]
    public async Task SubmitAsync_ServerErrorOrException_Retry()
    {
        var (serverClient, _, _) = CreateClient(() => Json(HttpStatusCode.InternalServerError, "oops"));
        var (failingClient, _, _) = CreateClient(throws: new HttpRequestException("boom"));

        ScrobbleSubmitResult server = await serverClient.SubmitAsync(Entries(1), CancellationToken.None);
        ScrobbleSubmitResult failing = await failingClient.SubmitAsync(Entries(1), CancellationToken.None);

        Assert.Equal(EScrobbleOutcome.Retry, server.Items[0].Outcome);
        Assert.Equal(EScrobbleOutcome.Retry, failing.Items[0].Outcome);
    }

    [Fact(DisplayName = "submit_without_session_key_is_auth_invalid_and_sends_nothing")]
    public async Task SubmitAsync_NoSessionKey_AuthInvalid()
    {
        var (client, requests, _) = CreateClient(sessionKey: null);

        ScrobbleSubmitResult result = await client.SubmitAsync(Entries(1), CancellationToken.None);

        Assert.True(result.IsAuthInvalid);
        Assert.Empty(requests);
    }

    [Fact(DisplayName = "unconfigured_client_makes_no_http_call")]
    public async Task UnconfiguredClient_MakesNoHttpCall()
    {
        var (client, requests, _) = CreateClient(configured: false);

        ScrobbleSubmitResult submit = await client.SubmitAsync(Entries(1), CancellationToken.None);
        await client.UpdateNowPlayingAsync(new ScrobbleTrack("a", "t", null, null, null, 100), CancellationToken.None);
        string? token = await client.GetTokenAsync(CancellationToken.None);
        LastFmSessionResult session = await client.GetSessionAsync("tok", CancellationToken.None);

        Assert.Empty(requests);
        Assert.Equal(EScrobbleOutcome.Retry, submit.Items[0].Outcome);
        Assert.Null(token);
        Assert.Equal(ELastFmSessionStatus.Failed, session.Status);
        Assert.Equal(string.Empty, client.GetAuthorizeUrl("tok"));
    }

    [Fact(DisplayName = "now_playing_posts_signed_form_with_session_key")]
    public async Task UpdateNowPlayingAsync_PostsSignedForm()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"nowplaying":{}}"""));

        await client.UpdateNowPlayingAsync(new ScrobbleTrack("Artist", "Title", "Album", "AA", 4, 180), CancellationToken.None);

        var form = requests[0].Form;
        Assert.Equal("track.updateNowPlaying", form["method"]);
        Assert.Equal("Artist", form["artist"]);
        Assert.Equal("Title", form["track"]);
        Assert.Equal("Album", form["album"]);
        Assert.Equal("4", form["trackNumber"]);
        Assert.Equal("180", form["duration"]);
        Assert.Equal(SessionKey, form["sk"]);
        Assert.DoesNotContain(SessionKey, requests[0].Request.RequestUri!.AbsoluteUri);
    }

    [Fact(DisplayName = "now_playing_without_session_key_does_nothing")]
    public async Task UpdateNowPlayingAsync_NoSessionKey_DoesNothing()
    {
        var (client, requests, _) = CreateClient(sessionKey: null);

        await client.UpdateNowPlayingAsync(new ScrobbleTrack("a", "t", null, null, null, 100), CancellationToken.None);

        Assert.Empty(requests);
    }

    [Fact(DisplayName = "get_token_returns_token_and_authorize_url_is_built")]
    public async Task GetTokenAsync_Success_ReturnsToken()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"token":"abc123"}"""));

        string? token = await client.GetTokenAsync(CancellationToken.None);

        Assert.Equal("abc123", token);
        Assert.Equal("auth.getToken", requests[0].Form["method"]);
        Assert.Equal($"https://www.last.fm/api/auth/?api_key={ApiKey}&token=abc123", client.GetAuthorizeUrl("abc123"));
    }

    [Fact(DisplayName = "get_session_returns_key_and_user_name")]
    public async Task GetSessionAsync_Success_ReturnsSession()
    {
        var (client, requests, _) = CreateClient(() => Json(HttpStatusCode.OK, """{"session":{"name":"mickael","key":"sk-123","subscriber":0}}"""));

        LastFmSessionResult result = await client.GetSessionAsync("abc123", CancellationToken.None);

        Assert.Equal(ELastFmSessionStatus.Connected, result.Status);
        Assert.Equal("sk-123", result.SessionKey);
        Assert.Equal("mickael", result.UserName);
        Assert.Equal("abc123", requests[0].Form["token"]);
        Assert.Null(requests[0].Form["sk"]);
    }

    [Fact(DisplayName = "get_session_returns_pending_on_error_14")]
    public async Task GetSessionAsync_Error14_ReturnsPending()
    {
        var (client, _, _) = CreateClient(() => Json(HttpStatusCode.Forbidden, ErrorResponse(14)));

        LastFmSessionResult result = await client.GetSessionAsync("abc123", CancellationToken.None);

        Assert.Equal(ELastFmSessionStatus.Pending, result.Status);
        Assert.Null(result.SessionKey);
    }

    [Fact(DisplayName = "get_session_returns_failed_on_other_error_or_network_failure")]
    public async Task GetSessionAsync_OtherErrors_ReturnsFailed()
    {
        var (errorClient, _, _) = CreateClient(() => Json(HttpStatusCode.Forbidden, ErrorResponse(15)));
        var (failingClient, _, _) = CreateClient(throws: new HttpRequestException("boom"));

        LastFmSessionResult error = await errorClient.GetSessionAsync("abc123", CancellationToken.None);
        LastFmSessionResult failing = await failingClient.GetSessionAsync("abc123", CancellationToken.None);

        Assert.Equal(ELastFmSessionStatus.Failed, error.Status);
        Assert.Equal(ELastFmSessionStatus.Failed, failing.Status);
    }

    [Fact(DisplayName = "no_log_line_contains_the_session_key_or_secret")]
    public async Task AllPaths_NeverLogSecrets()
    {
        List<CapturingLogger<LastFmScrobbleClient>> loggers = [];
        Func<HttpResponseMessage>[] responses =
        [
            () => Json(HttpStatusCode.Forbidden, ErrorResponse(9)),
            () => Json(HttpStatusCode.Forbidden, ErrorResponse(6)),
            () => Json(HttpStatusCode.InternalServerError, SessionKey + ApiSecret),
            () => Json(HttpStatusCode.OK, ScrobbleResponse("1", "5")),
            () => Json(HttpStatusCode.OK, """{"scrobbles":{"scrobble":[]}}"""),
        ];

        foreach (Func<HttpResponseMessage> response in responses)
        {
            var (client, _, logger) = CreateClient(response);
            loggers.Add(logger);
            await client.SubmitAsync(Entries(2), CancellationToken.None);
            await client.UpdateNowPlayingAsync(new ScrobbleTrack("a", "t", null, null, null, 100), CancellationToken.None);
            await client.GetSessionAsync("abc123", CancellationToken.None);
        }

        var (throwing, _, throwingLogger) = CreateClient(throws: new HttpRequestException($"failed {SessionKey} {ApiSecret}"));
        loggers.Add(throwingLogger);
        await throwing.SubmitAsync(Entries(2), CancellationToken.None);
        await throwing.GetTokenAsync(CancellationToken.None);

        string[] lines = loggers.SelectMany(l => l.Lines).ToArray();
        Assert.NotEmpty(lines);
        Assert.DoesNotContain(lines, l => l.Contains(SessionKey, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains(ApiSecret, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "service_and_max_batch_size_are_last_fm_and_50")]
    public void ServiceAndMaxBatchSize_AreLastFmAnd50()
    {
        var (client, _, _) = CreateClient();

        Assert.Equal(EScrobbleService.LastFm, client.Service);
        Assert.Equal(50, client.MaxBatchSize);
    }
}