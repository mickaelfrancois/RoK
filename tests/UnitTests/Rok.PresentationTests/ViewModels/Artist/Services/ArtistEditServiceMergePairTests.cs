using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Services;
using Rok.ViewModels.Artist.Services;

namespace Rok.PresentationTests.ViewModels.Artist.Services;

public class ArtistEditServiceMergePairTests
{
    private readonly FakeMediator _mediator = SuccessfulWriteMediator.ForArtists();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<IStringResourceProvider> _strings = new();
    private readonly Mock<IArtistPictureService> _artistPictures = new();

    private readonly ArtistMergeChoice _first = new(7, "Lavillier");
    private readonly ArtistMergeChoice _second = new(9, "Lavilliers");

    private ArtistEditService BuildService(bool writeTagsEnabled)
    {
        _appOptions.SetupGet(options => options.WriteTagsEnabled).Returns(writeTagsEnabled);
        _strings.Setup(strings => strings.GetString(It.IsAny<string>())).Returns<string>(key => key);

        return new ArtistEditService(_mediator, _dialogService.Object, _appOptions.Object, _strings.Object, _artistPictures.Object, Mock.Of<ITelemetryClient>(), NullLogger<ArtistEditService>.Instance);
    }

    private void VerifyNoDialog()
        => _dialogService.Verify(x => x.ShowMergeArtistsAsync(It.IsAny<ArtistMergeDialogRequest>(), It.IsAny<ArtistMergeDialogActions>()), Times.Never);

    [Fact(DisplayName = "merge_pair_returns_null_when_write_tags_disabled")]
    public async Task MergePairAsync_WriteTagsDisabled_ReturnsNullWithoutDialog()
    {
        // Arrange
        ArtistEditService sut = BuildService(false);

        // Act
        ArtistMergeOutcome? outcome = await sut.MergePairAsync(_first, _second, false);

        // Assert
        Assert.Null(outcome);
        Assert.False(sut.CanMerge);
        VerifyNoDialog();
    }

    [Fact(DisplayName = "merge_pair_returns_null_when_rename_pending")]
    public async Task MergePairAsync_RenamePending_ReturnsNullWithoutDialog()
    {
        // Arrange
        ArtistEditService sut = BuildService(true);

        // Act
        ArtistMergeOutcome? outcome = await sut.MergePairAsync(_first, _second, true);

        // Assert
        Assert.Null(outcome);
        VerifyNoDialog();
    }

    [Fact(DisplayName = "merge_pair_opens_dialog_with_both_artists_preselected")]
    public async Task MergePairAsync_Allowed_OpensTheDialogWithBothArtists()
    {
        // Arrange
        ArtistMergeOutcome expected = new(EArtistRenameState.Completed, 7, "Lavillier", [], [], [], 9, [], []);
        ArtistMergeDialogRequest? request = null;
        _dialogService
            .Setup(x => x.ShowMergeArtistsAsync(It.IsAny<ArtistMergeDialogRequest>(), It.IsAny<ArtistMergeDialogActions>()))
            .Callback<ArtistMergeDialogRequest, ArtistMergeDialogActions>((shown, _) => request = shown)
            .ReturnsAsync(expected);
        ArtistEditService sut = BuildService(true);

        // Act
        ArtistMergeOutcome? outcome = await sut.MergePairAsync(_first, _second, false);

        // Assert
        Assert.Same(expected, outcome);
        Assert.True(sut.CanMerge);
        Assert.Equal(new ArtistMergeDialogRequest(_first, _second, true, null), request);
    }
}