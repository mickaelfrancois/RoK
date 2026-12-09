using Moq;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;
using static Rok.PresentationTests.ViewModels.LibraryHealth.ReplaceAlbumTestData;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class LowQualityAlbumItemReplaceTests
{
    private const string LastFolder = "D:\\Rips\\Last";
    private const string NewFolder = "D:\\Rips\\Album";

    private readonly Mock<ILibraryHealthActions> _actions = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly Mock<IDisposable> _importWatch = new();

    public LowQualityAlbumItemReplaceTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _actions.SetupGet(a => a.LastReplaceAlbumFolder).Returns(LastFolder);
        _actions.Setup(a => a.PickRipFolderAsync(LastFolder)).ReturnsAsync(NewFolder);
        _actions.Setup(a => a.WatchLibraryImportEnd(It.IsAny<Func<Task>>())).Returns(_importWatch.Object);
    }

    private static LowQualityAlbum LowQuality(long? albumId, params string[] paths)
    {
        var tracks = paths.Select((path, index) => new LowQualityTrack(index + 1, $"Track {index + 1}", path, 96)).ToList();

        return new LowQualityAlbum(EQualityIssueKind.Low, albumId, "Album", 3, "Artist", false, tracks.Count, tracks.Count, 96, 96, tracks);
    }

    private LowQualityAlbumItem CreateItem(LowQualityAlbum album, bool replaceEnabled)
    {
        return new LowQualityAlbumItem(album, new LibraryHealthTexts(_resources.Object), _actions.Object, () => Task.CompletedTask, replaceEnabled);
    }

    private void SetupPreview()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);

        _actions
            .Setup(a => a.PreviewReplacementAsync(10, NewFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementPreviewResult(Preview(album, [RipOf("Intro", 1, 100)]), null, null));
    }

    [Theory(DisplayName = "replace_button_shown_only_when_the_flag_is_on_and_the_album_has_an_id_and_a_path")]
    [InlineData(true, 10L, "C:\\Music\\a.mp3", true)]
    [InlineData(false, 10L, "C:\\Music\\a.mp3", false)]
    [InlineData(true, null, "C:\\Music\\a.mp3", false)]
    [InlineData(true, 10L, "", false)]
    public void IsReplaceVisible_DependsOnFlagAlbumIdAndPath(bool enabled, long? albumId, string path, bool expected)
    {
        var item = CreateItem(LowQuality(albumId, path), enabled);

        Assert.Equal(expected, item.IsReplaceVisible);
        Assert.Equal(expected, item.ReplaceCommand.CanExecute(null));
    }

    [Fact(DisplayName = "replace_flow_offers_the_last_folder_then_remembers_the_parent_of_the_new_one")]
    public async Task ReplaceCommand_OffersLastFolderThenSavesTheChosenOne()
    {
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, NewFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementPreviewResult(null, "album.not_found", null));
        var item = CreateItem(LowQuality(10, "C:\\Music\\a.mp3"), true);

        await item.ReplaceCommand.ExecuteAsync(null);

        _actions.Verify(a => a.PickRipFolderAsync(LastFolder), Times.Once);
        _actions.Verify(a => a.SaveLastReplaceAlbumFolderAsync("D:\\Rips"), Times.Once);
        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), "replaceAlbumErrorNotFound", It.IsAny<string>()), Times.Once);
        _actions.Verify(a => a.ShowReplaceAlbumDialogAsync(It.IsAny<ReplaceAlbumDialogViewModel>()), Times.Never);
    }

    [Fact(DisplayName = "cancelled_picker_changes_nothing")]
    public async Task ReplaceCommand_PickerCancelled_DoesNothing()
    {
        _actions.Setup(a => a.PickRipFolderAsync(LastFolder)).ReturnsAsync((string?)null);
        var item = CreateItem(LowQuality(10, "C:\\Music\\a.mp3"), true);

        await item.ReplaceCommand.ExecuteAsync(null);

        _actions.Verify(a => a.SaveLastReplaceAlbumFolderAsync(It.IsAny<string>()), Times.Never);
        _actions.Verify(a => a.PreviewReplacementAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact(DisplayName = "closed_dialog_without_import_releases_the_import_subscription")]
    public async Task ReplaceCommand_DialogClosedWithoutImport_DisposesTheWatch()
    {
        SetupPreview();
        var item = CreateItem(LowQuality(10, "C:\\Music\\a.mp3"), true);

        await item.ReplaceCommand.ExecuteAsync(null);

        _importWatch.Verify(w => w.Dispose(), Times.Once);
        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "applied_replacement_shows_the_result_and_keeps_the_subscription_until_the_import_ends")]
    public async Task ReplaceCommand_Applied_ShowsResultAndKeepsTheWatch()
    {
        SetupPreview();
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, NewFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(new AlbumReplacementOutcome(true, []), null, null));
        _actions
            .Setup(a => a.ShowReplaceAlbumDialogAsync(It.IsAny<ReplaceAlbumDialogViewModel>()))
            .Returns<ReplaceAlbumDialogViewModel>(async viewModel => _ = await viewModel.ImportAsync());
        var item = CreateItem(LowQuality(10, "C:\\Music\\a.mp3"), true);

        await item.ReplaceCommand.ExecuteAsync(null);

        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), "replaceAlbumDone", It.IsAny<string>()), Times.Once);
        _importWatch.Verify(w => w.Dispose(), Times.Never);
    }
}