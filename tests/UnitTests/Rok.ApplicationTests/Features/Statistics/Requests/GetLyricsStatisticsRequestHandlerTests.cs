using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Statistics;
using Rok.Application.Features.Statistics.Requests;
using Rok.Application.Interfaces;

namespace Rok.ApplicationTests.Features.Statistics.Requests;

public sealed class GetLyricsStatisticsRequestHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [Fact(DisplayName = "when_a_library_folder_is_missing_the_other_folders_of_the_token_are_still_counted")]
    public async Task Handle_MissingFolderBeforeExistingOne_CountsTheExistingOne()
    {
        // Arrange
        string missing = Path.Combine(_root, "missing");
        string existing = Path.Combine(_root, "existing");

        Directory.CreateDirectory(existing);
        await File.WriteAllTextAsync(Path.Combine(existing, "a.lrc"), "x");
        await File.WriteAllTextAsync(Path.Combine(existing, "b.txt"), "x");
        await File.WriteAllTextAsync(Path.Combine(existing, "c.txt"), "x");

        Mock<IFolderResolver> folderResolver = new();
        folderResolver.Setup(f => f.GetPathFromTokenAsync("token")).ReturnsAsync([missing, existing]);

        Mock<IAppOptions> options = new();
        options.SetupGet(o => o.LibraryTokens).Returns(["token"]);

        GetLyricsStatisticsRequestHandler sut = new(folderResolver.Object, options.Object, NullLogger<GetLyricsStatisticsRequestHandler>.Instance);

        // Act
        LyricsStatisticsDto result = await sut.Handle(new GetLyricsStatisticsRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(1, result.TotalSyncLyrics);
        Assert.Equal(2, result.TotalRawLyrics);
    }
}