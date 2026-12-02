using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Infrastructure.Player.Streaming;

namespace Rok.Infrastructure.UnitTests.Player.Streaming;

public sealed class IcyStreamHandlerTests
{
    private const int MetaInt = 16;

    [Fact(DisplayName = "utf8_stream_title_is_decoded_as_utf8")]
    public async Task Utf8StreamTitle_IsDecodedAsUtf8()
    {
        // Arrange
        byte[] metadata = Encoding.UTF8.GetBytes("StreamTitle='Céline Dion - Ô';");

        // Act
        string? title = await ReadTitleAsync(metadata);

        // Assert
        Assert.Equal("Céline Dion - Ô", title);
    }

    [Fact(DisplayName = "latin1_stream_title_falls_back_to_latin1")]
    public async Task Latin1StreamTitle_FallsBackToLatin1()
    {
        // Arrange
        byte[] metadata = [.. "StreamTitle='C"u8, 0xE9, .. "line Dion';"u8];

        // Act
        string? title = await ReadTitleAsync(metadata);

        // Assert
        Assert.Equal("Céline Dion", title);
    }

    private static async Task<string?> ReadTitleAsync(byte[] metadata)
    {
        int blocks = (metadata.Length + 15) / 16;
        byte[] body = new byte[MetaInt + 1 + (blocks * 16) + MetaInt];
        body[MetaInt] = (byte)blocks;
        metadata.CopyTo(body, MetaInt + 1);

        using HttpClient client = new(new StubHandler(body));
        using IcyStreamHandler sut = new(client, NullLogger.Instance);
        string? received = null;
        sut.MetadataChanged += (_, title) => received = title;

        await sut.ConnectAsync("http://radio.test/stream", CancellationToken.None);

        byte[] audio = new byte[MetaInt];
        await sut.AudioStream.ReadExactlyAsync(audio);
        await sut.AudioStream.ReadExactlyAsync(audio);

        return received;
    }

    private sealed class StubHandler(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            response.Headers.TryAddWithoutValidation("icy-metaint", MetaInt.ToString());

            return Task.FromResult(response);
        }
    }
}