using Moq;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class LowQualityAlbumItemTests
{
    private readonly Mock<ILibraryHealthActions> _actions = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private int _deletedCalls;

    public LowQualityAlbumItemTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
    }

    private static LowQualityAlbum Album(long? albumId, params string[] paths)
    {
        var tracks = paths.Select((path, index) => new LowQualityTrack(index + 1, $"Track {index + 1}", path, 96)).ToList();

        return new LowQualityAlbum(EQualityIssueKind.Low, albumId, "Album", 3, "Artist", false, tracks.Count, tracks.Count, 96, 96, tracks);
    }

    private static AlbumDeletionPreview Preview()
    {
        var target = new DeletionTarget("C:\\Music\\Artist\\Album", EDeletionTargetKind.Folder, 4, 8_000_000);

        return new AlbumDeletionPreview(10, "Album", new AlbumDeletionPlan([target], [1, 2], 4, 8_000_000), 12, 2, 1);
    }

    private LowQualityAlbumItem CreateItem(LowQualityAlbum album)
    {
        return new LowQualityAlbumItem(album, new LibraryHealthTexts(_resources.Object), _actions.Object, () =>
        {
            _deletedCalls++;

            return Task.CompletedTask;
        });
    }

    [Theory(DisplayName = "delete_button_shown_only_for_album_with_id_and_path")]
    [InlineData(10L, "C:\\Music\\a.mp3", true)]
    [InlineData(null, "C:\\Music\\a.mp3", false)]
    [InlineData(10L, "", false)]
    public void DeleteCommand_CanExecute_DependsOnAlbumIdAndPath(long? albumId, string path, bool expected)
    {
        var item = CreateItem(Album(albumId, path));

        Assert.Equal(expected, item.DeleteCommand.CanExecute(null));
    }

    [Fact(DisplayName = "cancel_in_confirmation_changes_nothing")]
    public async Task DeleteCommand_ConfirmationCancelled_DeletesNothing()
    {
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(Preview(), null));
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.DeleteAlbumFilesAsync(It.IsAny<long>(), It.IsAny<IReadOnlyList<DeletionTarget>>()), Times.Never);
        Assert.Equal(0, _deletedCalls);
    }

    [Fact(DisplayName = "confirmation_shows_the_real_losses_and_the_path")]
    public async Task DeleteCommand_Confirmation_ShowsLossesAndPath()
    {
        _resources.Setup(r => r.GetString("libraryHealthDeleteAlbumFolder")).Returns("Folder: {0}");
        _resources.Setup(r => r.GetString("libraryHealthDeleteAlbumLosses")).Returns("Lost: {0} listens, {1} rated, {2} playlists");
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(Preview(), null));
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.ConfirmAsync(
            It.IsAny<string>(),
            It.Is<string>(message => message.Contains("Folder: C:\\Music\\Artist\\Album") && message.Contains("Lost: 12 listens, 2 rated, 1 playlists")),
            It.IsAny<string>(),
            It.IsAny<string>()), Times.Once);
    }

    [Fact(DisplayName = "confirmed_delete_reanalyzes_the_health_report")]
    public async Task DeleteCommand_Confirmed_DeletesThenReanalyzes()
    {
        var preview = Preview();
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(preview, null));
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.DeleteAlbumFilesAsync(10, preview.Plan.Targets)).ReturnsAsync(new AlbumDeletionResult(new AlbumDeletionOutcome(2, true, []), null));
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.DeleteAlbumFilesAsync(10, preview.Plan.Targets), Times.Once);
        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        Assert.Equal(1, _deletedCalls);
    }

    [Theory(DisplayName = "refused_delete_shows_a_message")]
    [InlineData("album.delete.in_playback", "libraryHealthDeleteAlbumInPlayback")]
    [InlineData("album.delete.no_recycle_bin", "libraryHealthDeleteAlbumNoRecycleBin")]
    [InlineData("album.not_found", "libraryHealthDeleteAlbumError")]
    public async Task DeleteCommand_PreviewRefused_ShowsMessage(string code, string expectedKey)
    {
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(null, code));
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), expectedKey, It.IsAny<string>()), Times.Once);
        _actions.Verify(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        Assert.Equal(0, _deletedCalls);
    }

    [Fact(DisplayName = "plan_changed_on_delete_shows_a_message_without_reanalysis")]
    public async Task DeleteCommand_DeleteRefused_ShowsMessage()
    {
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(Preview(), null));
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.DeleteAlbumFilesAsync(10, It.IsAny<IReadOnlyList<DeletionTarget>>())).ReturnsAsync(new AlbumDeletionResult(null, "album.delete.plan_changed"));
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), "libraryHealthDeleteAlbumPlanChanged", It.IsAny<string>()), Times.Once);
        Assert.Equal(0, _deletedCalls);
    }

    [Fact(DisplayName = "partial_failure_shows_failed_files")]
    public async Task DeleteCommand_PartialFailure_ShowsFailedFilesThenReanalyzes()
    {
        _actions.Setup(a => a.PreviewAlbumDeletionAsync(10)).ReturnsAsync(new AlbumDeletionPreviewResult(Preview(), null));
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.DeleteAlbumFilesAsync(10, It.IsAny<IReadOnlyList<DeletionTarget>>()))
            .ReturnsAsync(new AlbumDeletionResult(new AlbumDeletionOutcome(1, false, ["C:\\Music\\locked.mp3"]), null));
        var item = CreateItem(Album(10, "C:\\Music\\a.mp3"));

        await item.DeleteCommand.ExecuteAsync(null);

        _actions.Verify(a => a.ShowMessageAsync(It.IsAny<string>(), It.Is<string>(message => message.Contains("C:\\Music\\locked.mp3")), It.IsAny<string>()), Times.Once);
        Assert.Equal(1, _deletedCalls);
    }
}