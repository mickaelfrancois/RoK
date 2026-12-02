using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.Infrastructure.MusicData;

namespace Rok.Infrastructure.UnitTests.MusicData;

public sealed class MusicDataApiServiceDownloadTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rok-download-" + Guid.NewGuid().ToString("n"));

    public MusicDataApiServiceDownloadTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class FailingStream(byte[] firstChunk) : Stream
    {
        private bool _served;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_served)
                throw new IOException("connection reset");

            _served = true;
            firstChunk.CopyTo(buffer);

            return firstChunk.Length;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Read(buffer.Span));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class DelegateHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond());
    }

    private static MusicDataApiService CreateService(Func<HttpResponseMessage> respond)
    {
        Mock<IHttpClientFactory> factory = new();
        factory.Setup(f => f.CreateClient("MusicDataDownload")).Returns(() => new HttpClient(new DelegateHandler(respond)));

        Mock<IAppOptions> appOptions = new();
        appOptions.SetupGet(o => o.NovaApiEnabled).Returns(true);

        IOptions<MusicDataApiOptions> options = Options.Create(new MusicDataApiOptions
        {
            BaseAddress = "https://musicdata.test/",
            ApiKey = "test-key"
        });

        return new MusicDataApiService(new HttpClient(), factory.Object, appOptions.Object, options, NullLogger<MusicDataApiService>.Instance);
    }

    private static HttpResponseMessage Interrupted() => new(HttpStatusCode.OK)
    {
        Content = new StreamContent(new FailingStream([1, 2, 3, 4]))
    };

    private static HttpResponseMessage Complete(byte[] body) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(body)
    };

    private static MusicDataAlbumDto Album() => new() { PictureUrl = "https://cdn.test/cover.jpg" };

    [Fact(DisplayName = "interrupted_cover_download_leaves_no_file")]
    public async Task Interrupted_cover_download_leaves_no_file()
    {
        // Arrange
        string target = Path.Combine(_folder, "cover.jpg");
        MusicDataApiService sut = CreateService(Interrupted);

        // Act
        await sut.DownloadCoverAsync(Album(), target, CancellationToken.None);

        // Assert
        Assert.False(File.Exists(target));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact(DisplayName = "interrupted_cover_download_keeps_the_existing_cover")]
    public async Task Interrupted_cover_download_keeps_the_existing_cover()
    {
        // Arrange
        string target = Path.Combine(_folder, "cover.jpg");
        byte[] good = [9, 9, 9, 9, 9, 9];
        await File.WriteAllBytesAsync(target, good);
        MusicDataApiService sut = CreateService(Interrupted);

        // Act
        await sut.DownloadCoverAsync(Album(), target, CancellationToken.None);

        // Assert
        Assert.Equal(good, await File.ReadAllBytesAsync(target));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact(DisplayName = "interrupted_artist_picture_download_leaves_no_file")]
    public async Task Interrupted_artist_picture_download_leaves_no_file()
    {
        // Arrange
        string target = Path.Combine(_folder, "artist.jpg");
        MusicDataApiService sut = CreateService(Interrupted);
        MusicDataArtistDto artist = new() { PictureUrl = "https://cdn.test/artist.jpg" };

        // Act
        await sut.DownloadArtistPictureAsync(artist, target, CancellationToken.None);

        // Assert
        Assert.False(File.Exists(target));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact(DisplayName = "cover_download_shorter_than_content_length_is_rejected")]
    public async Task Cover_download_shorter_than_content_length_is_rejected()
    {
        // Arrange
        string target = Path.Combine(_folder, "cover.jpg");
        MusicDataApiService sut = CreateService(() =>
        {
            HttpResponseMessage response = Complete([1, 2, 3]);
            response.Content.Headers.ContentLength = 10;

            return response;
        });

        // Act
        await sut.DownloadCoverAsync(Album(), target, CancellationToken.None);

        // Assert
        Assert.False(File.Exists(target));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact(DisplayName = "complete_cover_download_replaces_the_target_without_leftover")]
    public async Task Complete_cover_download_replaces_the_target_without_leftover()
    {
        // Arrange
        string target = Path.Combine(_folder, "cover.jpg");
        await File.WriteAllBytesAsync(target, [9, 9]);
        byte[] body = [1, 2, 3, 4, 5];
        MusicDataApiService sut = CreateService(() => Complete(body));

        // Act
        await sut.DownloadCoverAsync(Album(), target, CancellationToken.None);

        // Assert
        Assert.Equal(body, await File.ReadAllBytesAsync(target));
        Assert.Single(Directory.GetFiles(_folder));
    }
}