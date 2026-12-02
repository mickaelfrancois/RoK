using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.Infrastructure.MusicData;

namespace Rok.Infrastructure.UnitTests.MusicData;

public class MusicDataApiServiceTests
{
    private sealed class SequenceHandler(IEnumerable<(HttpStatusCode Status, string Body)> responses) : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new(responses);

        public int CallCount { get; private set; }

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            Requests.Add(request);

            (HttpStatusCode status, string body) = _responses.Count > 0 ? _responses.Dequeue() : (HttpStatusCode.OK, "{}");

            HttpResponseMessage response = new(status)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body))
            };
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");

            return Task.FromResult(response);
        }
    }

    private const string InstallHeader = "X-Rok-Install";

    private static readonly Guid InstallId = Guid.Parse("6f1c2b0e-8d3a-4f5b-9c7e-1a2b3c4d5e6f");

    private static MusicDataApiService CreateService(SequenceHandler handler)
    {
        return CreateService(handler, new Mock<IAppOptions>(), new Mock<IHttpClientFactory>());
    }

    private static MusicDataApiService CreateService(SequenceHandler handler, Mock<IAppOptions> appOptions, Mock<IHttpClientFactory> factory)
    {
        HttpClient httpClient = new(handler);

        appOptions.SetupGet(o => o.NovaApiEnabled).Returns(true);
        appOptions.SetupGet(o => o.Id).Returns(InstallId);

        IOptions<MusicDataApiOptions> options = Options.Create(new MusicDataApiOptions
        {
            BaseAddress = "https://musicdata.test/",
            ApiKey = "test-key"
        });

        return new MusicDataApiService(httpClient, factory.Object, appOptions.Object, options, NullLogger<MusicDataApiService>.Instance);
    }

    [Fact(DisplayName = "install_header_carries_the_install_id_when_telemetry_is_enabled")]
    public async Task Install_header_carries_the_install_id_when_telemetry_is_enabled()
    {
        // Arrange
        SequenceHandler handler = new([(HttpStatusCode.OK, """{ "name": "Radiohead" }""")]);
        Mock<IAppOptions> appOptions = new();
        appOptions.SetupGet(o => o.TelemetryEnabled).Returns(true);
        MusicDataApiService sut = CreateService(handler, appOptions, new Mock<IHttpClientFactory>());

        // Act
        await sut.GetArtistAsync("Radiohead", null);

        // Assert
        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.True(request.Headers.TryGetValues(InstallHeader, out IEnumerable<string>? values));
        Assert.Equal(InstallId.ToString(), Assert.Single(values!));
    }

    [Fact(DisplayName = "install_header_is_not_sent_when_telemetry_is_disabled")]
    public async Task Install_header_is_not_sent_when_telemetry_is_disabled()
    {
        // Arrange
        SequenceHandler handler = new([(HttpStatusCode.OK, """{ "name": "Radiohead" }""")]);
        Mock<IAppOptions> appOptions = new();
        appOptions.SetupGet(o => o.TelemetryEnabled).Returns(false);
        MusicDataApiService sut = CreateService(handler, appOptions, new Mock<IHttpClientFactory>());

        // Act
        await sut.GetArtistAsync("Radiohead", null);

        // Assert
        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.False(request.Headers.Contains(InstallHeader));
    }

    [Fact(DisplayName = "install_header_follows_a_telemetry_opt_out_made_during_the_session")]
    public async Task Install_header_follows_a_telemetry_opt_out_made_during_the_session()
    {
        // Arrange
        SequenceHandler handler = new(
        [
            (HttpStatusCode.OK, """{ "name": "Radiohead" }"""),
            (HttpStatusCode.OK, """{ "name": "Portishead" }""")
        ]);
        Mock<IAppOptions> appOptions = new();
        appOptions.SetupSequence(o => o.TelemetryEnabled).Returns(true).Returns(false);
        MusicDataApiService sut = CreateService(handler, appOptions, new Mock<IHttpClientFactory>());

        // Act
        await sut.GetArtistAsync("Radiohead", null);
        await sut.GetArtistAsync("Portishead", null);

        // Assert
        Assert.Equal(2, handler.Requests.Count);
        Assert.True(handler.Requests[0].Headers.Contains(InstallHeader));
        Assert.False(handler.Requests[1].Headers.Contains(InstallHeader));
    }

    [Fact(DisplayName = "install_header_is_not_sent_when_downloading_a_picture")]
    public async Task Install_header_is_not_sent_when_downloading_a_picture()
    {
        // Arrange
        SequenceHandler apiHandler = new([]);
        SequenceHandler downloadHandler = new([(HttpStatusCode.OK, "jpeg")]);
        Mock<IAppOptions> appOptions = new();
        appOptions.SetupGet(o => o.TelemetryEnabled).Returns(true);
        Mock<IHttpClientFactory> factory = new();
        factory.Setup(f => f.CreateClient("MusicDataDownload")).Returns(new HttpClient(downloadHandler));
        MusicDataApiService sut = CreateService(apiHandler, appOptions, factory);
        string coverFile = Path.Combine(Path.GetTempPath(), $"rok-cover-{Guid.NewGuid():N}.jpg");

        try
        {
            // Act
            await sut.DownloadCoverAsync(new MusicDataAlbumDto { PictureUrl = "https://cdn.test/cover.jpg" }, coverFile, CancellationToken.None);

            // Assert
            HttpRequestMessage request = Assert.Single(downloadHandler.Requests);
            Assert.False(request.Headers.Contains(InstallHeader));
            Assert.Empty(apiHandler.Requests);
        }
        finally
        {
            File.Delete(coverFile);
        }
    }

    [Fact(DisplayName = "transient_failure_is_not_cached_and_is_retried_on_next_call")]
    public async Task Transient_failure_is_not_cached_and_is_retried_on_next_call()
    {
        // Arrange
        SequenceHandler handler = new(
        [
            (HttpStatusCode.InternalServerError, "boom"),
            (HttpStatusCode.OK, """{ "name": "Radiohead" }""")
        ]);
        MusicDataApiService sut = CreateService(handler);

        // Act
        (MusicDataArtistDto? first, bool firstIsDefinitive) = await sut.GetArtistAsync("Radiohead", null);
        (MusicDataArtistDto? second, bool secondIsDefinitive) = await sut.GetArtistAsync("Radiohead", null);

        // Assert
        Assert.Null(first);
        Assert.False(firstIsDefinitive);
        Assert.NotNull(second);
        Assert.True(secondIsDefinitive);
        Assert.Equal("Radiohead", second!.Name);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact(DisplayName = "successful_response_is_cached_and_not_requeried")]
    public async Task Successful_response_is_cached_and_not_requeried()
    {
        // Arrange
        SequenceHandler handler = new(
        [
            (HttpStatusCode.OK, """{ "name": "Radiohead" }""")
        ]);
        MusicDataApiService sut = CreateService(handler);

        // Act
        (MusicDataArtistDto? first, _) = await sut.GetArtistAsync("Radiohead", null);
        (MusicDataArtistDto? second, bool secondIsDefinitive) = await sut.GetArtistAsync("Radiohead", null);

        // Assert
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.True(secondIsDefinitive);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact(DisplayName = "definitive_not_found_is_cached_as_negative")]
    public async Task Definitive_not_found_is_cached_as_negative()
    {
        // Arrange
        SequenceHandler handler = new(
        [
            (HttpStatusCode.NotFound, string.Empty)
        ]);
        MusicDataApiService sut = CreateService(handler);

        // Act
        (MusicDataArtistDto? first, bool firstIsDefinitive) = await sut.GetArtistAsync("Unknown Artist", null);
        (MusicDataArtistDto? second, bool secondIsDefinitive) = await sut.GetArtistAsync("Unknown Artist", null);

        // Assert
        Assert.Null(first);
        Assert.True(firstIsDefinitive);
        Assert.Null(second);
        Assert.True(secondIsDefinitive);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact(DisplayName = "a_service_unavailable_response_does_not_disable_the_api")]
    public async Task A_service_unavailable_response_does_not_disable_the_api()
    {
        // Arrange
        SequenceHandler handler = new(
        [
            (HttpStatusCode.ServiceUnavailable, string.Empty),
            (HttpStatusCode.OK, """{ "name": "Portishead" }""")
        ]);
        MusicDataApiService sut = CreateService(handler);

        // Act
        await sut.GetArtistAsync("Radiohead", null);
        (MusicDataArtistDto? second, _) = await sut.GetArtistAsync("Portishead", null);

        // Assert
        Assert.NotNull(second);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact(DisplayName = "an_unauthorized_response_disables_the_api")]
    public async Task An_unauthorized_response_disables_the_api()
    {
        // Arrange
        SequenceHandler handler = new([(HttpStatusCode.Unauthorized, string.Empty)]);
        MusicDataApiService sut = CreateService(handler);

        // Act
        await sut.GetArtistAsync("Radiohead", null);
        await sut.GetArtistAsync("Portishead", null);

        // Assert
        Assert.Equal(1, handler.CallCount);
    }

    [Fact(DisplayName = "api_enabled_option_is_read_at_each_request")]
    public async Task Api_enabled_option_is_read_at_each_request()
    {
        // Arrange
        SequenceHandler handler = new([(HttpStatusCode.OK, """{ "name": "Radiohead" }""")]);
        Mock<IAppOptions> appOptions = new();
        MusicDataApiService sut = CreateService(handler, appOptions, new Mock<IHttpClientFactory>());
        appOptions.SetupGet(o => o.NovaApiEnabled).Returns(false);

        // Act
        (MusicDataArtistDto? whileDisabled, bool whileDisabledIsDefinitive) = await sut.GetArtistAsync("Radiohead", null);
        appOptions.SetupGet(o => o.NovaApiEnabled).Returns(true);
        (MusicDataArtistDto? onceEnabled, _) = await sut.GetArtistAsync("Radiohead", null);

        // Assert
        Assert.Null(whileDisabled);
        Assert.False(whileDisabledIsDefinitive);
        Assert.NotNull(onceEnabled);
        Assert.Equal(1, handler.CallCount);
    }
}