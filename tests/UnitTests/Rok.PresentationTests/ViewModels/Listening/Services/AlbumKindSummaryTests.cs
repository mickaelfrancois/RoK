using Moq;
using Rok.Services;
using Rok.ViewModels.Listening.Services;

namespace Rok.PresentationTests.ViewModels.Listening.Services;

public class AlbumKindSummaryTests
{
    private readonly Mock<IStringResourceProvider> _resources = new();

    public AlbumKindSummaryTests()
    {
        _resources.Setup(r => r.GetString("artistSummaryAlbum")).Returns("{0} album");
        _resources.Setup(r => r.GetString("artistSummaryAlbums")).Returns("{0} albums");
        _resources.Setup(r => r.GetString("artistSummaryBestOf")).Returns("{0} best of");
        _resources.Setup(r => r.GetString("artistSummaryBestOfs")).Returns("{0} best ofs");
        _resources.Setup(r => r.GetString("artistSummaryLive")).Returns("{0} live album");
        _resources.Setup(r => r.GetString("artistSummaryLives")).Returns("{0} live albums");
        _resources.Setup(r => r.GetString("artistSummaryCompilation")).Returns("{0} compilation");
        _resources.Setup(r => r.GetString("artistSummaryCompilations")).Returns("{0} compilations");
    }

    [Fact(DisplayName = "when_every_kind_has_one_album_then_the_summary_uses_the_singulars_in_order")]
    public void Format_ShouldUseTheSingularsInOrder_WhenEveryKindHasOneAlbum()
    {
        // Act
        string result = AlbumKindSummary.Format(_resources.Object, 1, 1, 1, 1);

        // Assert
        Assert.Equal("1 album, 1 best of, 1 live album, 1 compilation", result);
    }

    [Fact(DisplayName = "when_every_kind_has_several_albums_then_the_summary_uses_the_plurals")]
    public void Format_ShouldUseThePlurals_WhenEveryKindHasSeveralAlbums()
    {
        // Act
        string result = AlbumKindSummary.Format(_resources.Object, 3, 2, 4, 5);

        // Assert
        Assert.Equal("3 albums, 2 best ofs, 4 live albums, 5 compilations", result);
    }

    [Fact(DisplayName = "when_some_kinds_are_zero_then_the_summary_skips_them")]
    public void Format_ShouldSkipTheZeroKinds()
    {
        // Act
        string result = AlbumKindSummary.Format(_resources.Object, 0, 1, 0, 2);

        // Assert
        Assert.Equal("1 best of, 2 compilations", result);
    }

    [Fact(DisplayName = "when_every_kind_is_zero_then_the_summary_is_empty")]
    public void Format_ShouldBeEmpty_WhenEveryKindIsZero()
    {
        // Act
        string result = AlbumKindSummary.Format(_resources.Object, 0, 0, 0, 0);

        // Assert
        Assert.Equal(string.Empty, result);
    }
}