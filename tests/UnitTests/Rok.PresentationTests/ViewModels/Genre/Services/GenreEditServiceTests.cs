using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Messages;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Genre.Services;

namespace Rok.PresentationTests.ViewModels.Genre.Services;

public class GenreEditServiceTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<IStringResourceProvider> _strings = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly List<LibraryRefreshMessage> _refreshes = [];
    private readonly List<long> _playlists = [];

    private string _typedName = "Hip-Hop";
    private int _writeRuns = 1;
    private AlbumTagWritePrompt? _prompt;
    private string? _validationError;
    private Func<string, string?>? _collisionHint;
    private GenreMergeChoice[]? _candidates;

    public GenreEditServiceTests()
    {
        _messenger.Subscribe<LibraryRefreshMessage>(message => _refreshes.Add(message));
        _messenger.Subscribe<PlaylistUpdatedMessage>(message => _playlists.Add(message.Id));
        _telemetry.Setup(client => client.CaptureEventAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>?>())).Returns(Task.CompletedTask);

        _dialogService
            .Setup(dialog => dialog.ShowRenameGenreAsync(It.IsAny<string>(), It.IsAny<Func<string, string?>>(), It.IsAny<Func<string, Task<string?>>>()))
            .Returns<string, Func<string, string?>, Func<string, Task<string?>>>(async (_, hint, validate) =>
            {
                _collisionHint = hint;
                _validationError = await validate(_typedName);

                return _validationError is null ? _typedName : null;
            });

        _dialogService
            .Setup(dialog => dialog.ShowAlbumTagWriteAsync(It.IsAny<AlbumTagWritePrompt>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>()))
            .Returns<AlbumTagWritePrompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>(async (prompt, write) =>
            {
                _prompt = prompt;

                AlbumTagWriteAttempt attempt = AlbumTagWriteAttempt.Failure(string.Empty);

                for (int run = 0; run < _writeRuns; run++)
                    attempt = await write(new Progress<ArtistRenameProgress>());

                return attempt.Outcome;
            });
    }

    private GenreEditService BuildService(bool writeTagsEnabled = true)
    {
        _appOptions.SetupGet(options => options.WriteTagsEnabled).Returns(writeTagsEnabled);
        _strings.Setup(strings => strings.GetString(It.IsAny<string>())).Returns<string>(key => key switch
        {
            GenreEditTextKeys.RenameChange => "{0} to {1}",
            GenreEditTextKeys.MergeChange => "{0} into {1}",
            GenreEditTextKeys.MergeCollisionIntro => "{0} exists ({1} tracks), {2} goes into it",
            GenreEditTextKeys.CollisionHint => "{0} exists",
            GenreEditTextKeys.RenameCounts => "{0}/{1}/{2}",
            GenreEditTextKeys.MergeCounts => "{0}/{1}/{2}/{3}",
            _ => key
        });

        return new GenreEditService(_mediator, _dialogService.Object, _appOptions.Object, _strings.Object, _messenger, _telemetry.Object, NullLogger<GenreEditService>.Instance);
    }

    private static AlbumTagWriteOutcome Write(EArtistRenameState state) => new(state, 0, [], [], [], []);

    private static GenreRenamePreview RenamePreview(GenreRenameCollision? collision = null, string newName = "Hip-Hop")
        => new(5, "Hip Hop", newName, 4, 2, 6, [], collision);

    private static GenreMergePreview MergePreview(long targetId = 9, int playlists = 0)
        => new(5, "Hip Hop", targetId, "Hip-Hop", 4, 6, 2, 1, playlists, []);

    private void SetupRename(GenreRenamePreview preview, EArtistRenameState state = EArtistRenameState.Completed, params long[] playlists)
    {
        _mediator.Setup<GetGenreRenamePreviewRequest, Result<GenreRenamePreview>>().Returns(Result<GenreRenamePreview>.Ok(preview));
        _mediator.Setup<RenameGenreRequest, Result<GenreRenameOutcome>>().Returns(Result<GenreRenameOutcome>.Ok(new GenreRenameOutcome(Write(state), playlists)));
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([]);
    }

    private void SetupMerge(GenreMergePreview preview, EArtistRenameState state = EArtistRenameState.Completed, params long[] playlists)
    {
        _mediator.Setup<GetGenreMergePreviewRequest, Result<GenreMergePreview>>().Returns(Result<GenreMergePreview>.Ok(preview));
        _mediator.Setup<MergeGenresRequest, Result<GenreMergeOutcome>>().Returns(Result<GenreMergeOutcome>.Ok(new GenreMergeOutcome(Write(state), preview.TargetId, playlists)));
    }

    [Fact(DisplayName = "UpdateFavoriteAsync should send the favorite command and update the genre state")]
    public async Task UpdateFavoriteAsync_ShouldSendCommandAndUpdateState()
    {
        // Arrange
        _mediator.Setup<UpdateGenreFavoriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        GenreDto genre = new() { Id = 5, IsFavorite = false };
        GenreEditService sut = BuildService();

        // Act
        await sut.UpdateFavoriteAsync(genre, isFavorite: true);

        // Assert
        Assert.True(genre.IsFavorite);
        UpdateGenreFavoriteRequest sent = Assert.Single(_mediator.Sent<UpdateGenreFavoriteRequest>());
        Assert.Equal(5, sent.Id);
        Assert.True(sent.IsFavorite);
    }

    [Fact(DisplayName = "update_favorite_does_not_change_the_genre_when_the_command_fails")]
    public async Task UpdateFavoriteAsync_CommandFails_LeavesGenreUnchanged()
    {
        // Arrange
        _mediator.Setup<UpdateGenreFavoriteRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        GenreDto genre = new() { Id = 5, IsFavorite = false };
        GenreEditService sut = BuildService();

        // Act
        await sut.UpdateFavoriteAsync(genre, isFavorite: true);

        // Assert
        Assert.False(genre.IsFavorite);
    }

    [Fact(DisplayName = "rename_with_writing_tags_off_shows_a_message_and_sends_no_request")]
    public async Task RenameAsync_WriteTagsDisabled_ShowsMessageAndSendsNothing()
    {
        // Arrange
        GenreEditService sut = BuildService(writeTagsEnabled: false);

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        _dialogService.Verify(dialog => dialog.ShowTextAsync("Hip Hop", GenreEditTextKeys.Disabled, false, "fr"), Times.Once);
        Assert.Empty(_mediator.Sent<GetGenreRenamePreviewRequest>());
        Assert.Empty(_mediator.Sent<RenameGenreRequest>());
        _dialogService.Verify(dialog => dialog.ShowRenameGenreAsync(It.IsAny<string>(), It.IsAny<Func<string, string?>>(), It.IsAny<Func<string, Task<string?>>>()), Times.Never);
    }

    [Fact(DisplayName = "merge_with_writing_tags_off_shows_a_message_and_sends_no_request")]
    public async Task MergeWithAsync_WriteTagsDisabled_ShowsMessageAndSendsNothing()
    {
        // Arrange
        GenreEditService sut = BuildService(writeTagsEnabled: false);

        // Act
        GenreEditResult? result = await sut.MergeWithAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        _dialogService.Verify(dialog => dialog.ShowTextAsync("Hip Hop", GenreEditTextKeys.Disabled, false, "fr"), Times.Once);
        Assert.Empty(_mediator.Sent<GetGenreMergePreviewRequest>());
        Assert.Empty(_mediator.Sent<MergeGenresRequest>());
    }

    [Fact(DisplayName = "rename_sends_the_request_with_the_normalized_name_and_returns_the_renamed_genre")]
    public async Task RenameAsync_Completed_ReturnsRenamedResult()
    {
        // Arrange
        SetupRename(RenamePreview());
        _typedName = "  Hip-Hop ";
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EGenreEditKind.Renamed, result.Kind);
        Assert.Equal(5, result.GenreId);
        RenameGenreRequest sent = Assert.Single(_mediator.Sent<RenameGenreRequest>());
        Assert.Equal("Hip-Hop", sent.NewName);
        Assert.Empty(_mediator.Sent<MergeGenresRequest>());
        Assert.Equal(["Hip Hop to Hip-Hop"], _prompt!.Changes);
        Assert.Equal(["4/2/6"], _prompt.Notes);
    }

    [Fact(DisplayName = "rename_publishes_the_library_refresh_and_one_message_per_changed_playlist")]
    public async Task RenameAsync_Completed_PublishesRefreshAndPlaylistMessages()
    {
        // Arrange
        SetupRename(RenamePreview(), EArtistRenameState.Completed, 11, 12);
        GenreEditService sut = BuildService();

        // Act
        await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        LibraryRefreshMessage refresh = Assert.Single(_refreshes);
        Assert.Equal(LibraryRefreshMessage.EState.Unchanged, refresh.ProcessState);
        Assert.Equal(6, refresh.Statistics.TracksUpdated);
        Assert.Equal(0, refresh.Statistics.GenresDeleted);
        Assert.Equal([11L, 12L], _playlists.Order());
    }

    [Fact(DisplayName = "rename_counts_one_telemetry_event_when_the_rename_completes")]
    public async Task RenameAsync_Completed_CapturesTheTelemetryCounter()
    {
        // Arrange
        SetupRename(RenamePreview());
        GenreEditService sut = BuildService();

        // Act
        await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        _telemetry.Verify(client => client.CaptureEventAsync("Feature", "GenreRenamed", null), Times.Once);
        _telemetry.Verify(client => client.CaptureEventAsync("Feature", "GenreMerged", null), Times.Never);
    }

    [Fact(DisplayName = "rename_that_is_blocked_publishes_nothing_and_returns_nothing")]
    public async Task RenameAsync_Blocked_ReturnsNull()
    {
        // Arrange
        SetupRename(RenamePreview(), EArtistRenameState.Blocked);
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        Assert.Empty(_refreshes);
        Assert.Empty(_playlists);
        _telemetry.Verify(client => client.CaptureEventAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>?>()), Times.Never);
    }

    [Fact(DisplayName = "rename_that_stays_partial_still_publishes_and_the_retry_resumes_instead_of_renaming_again")]
    public async Task RenameAsync_PartialThenRetry_ResumesTheWrite()
    {
        // Arrange
        SetupRename(RenamePreview(), EArtistRenameState.Partial, 11);
        _mediator.Setup<ResumeGenreTagWriteRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(Write(EArtistRenameState.Completed)));
        _writeRuns = 2;
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EArtistRenameState.Completed, result.Write.State);
        Assert.Single(_mediator.Sent<RenameGenreRequest>());
        ResumeGenreTagWriteRequest resumed = Assert.Single(_mediator.Sent<ResumeGenreTagWriteRequest>());
        Assert.Equal(5, resumed.GenreId);
        Assert.Equal([11L], _playlists);
    }

    [Fact(DisplayName = "rename_into_an_existing_name_merges_the_displayed_genre_into_the_existing_one")]
    public async Task RenameAsync_Collision_MergesTheDisplayedGenreIntoTheExistingOne()
    {
        // Arrange
        SetupRename(RenamePreview(new GenreRenameCollision(9, "Hip-Hop", 30)));
        SetupMerge(MergePreview(9), EArtistRenameState.Completed, 21);
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EGenreEditKind.Merged, result.Kind);
        Assert.Equal(9, result.GenreId);
        MergeGenresRequest sent = Assert.Single(_mediator.Sent<MergeGenresRequest>());
        Assert.Equal(5, sent.SourceId);
        Assert.Equal(9, sent.TargetId);
        Assert.Empty(_mediator.Sent<RenameGenreRequest>());
        Assert.Equal("Hip-Hop exists (30 tracks), Hip Hop goes into it", _prompt!.Notes[0]);
    }

    [Fact(DisplayName = "merge_publishes_the_refresh_with_a_deleted_genre_and_the_changed_playlists")]
    public async Task MergeWithAsync_Completed_PublishesRefreshAndPlaylistMessages()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([new GenreDto { Id = 9, Name = "Hip-Hop" }]);
        SetupMerge(MergePreview(9), EArtistRenameState.Completed, 21, 22);
        _dialogService.Setup(dialog => dialog.ShowMergeGenreAsync(It.IsAny<IReadOnlyList<GenreMergeChoice>>())).ReturnsAsync(new GenreMergeChoice(9, "Hip-Hop"));
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.MergeWithAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EGenreEditKind.Merged, result.Kind);
        Assert.Equal(9, result.GenreId);
        LibraryRefreshMessage refresh = Assert.Single(_refreshes);
        Assert.Equal(6, refresh.Statistics.TracksUpdated);
        Assert.Equal(1, refresh.Statistics.GenresDeleted);
        Assert.Equal([21L, 22L], _playlists.Order());
        _telemetry.Verify(client => client.CaptureEventAsync("Feature", "GenreMerged", null), Times.Once);
        Assert.Equal(["Hip Hop into Hip-Hop"], _prompt!.Changes);
    }

    [Fact(DisplayName = "merge_notes_mention_the_smart_playlists_only_when_some_name_a_genre")]
    public async Task MergeWithAsync_SmartPlaylists_AreMentionedOnlyWhenPresent()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([new GenreDto { Id = 9, Name = "Hip-Hop" }]);
        SetupMerge(MergePreview(9, playlists: 2));
        _dialogService.Setup(dialog => dialog.ShowMergeGenreAsync(It.IsAny<IReadOnlyList<GenreMergeChoice>>())).ReturnsAsync(new GenreMergeChoice(9, "Hip-Hop"));
        GenreEditService sut = BuildService();

        // Act
        await sut.MergeWithAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Equal(["4/6/2/1", GenreEditTextKeys.MergePlaylists], _prompt!.Notes);
    }

    [Fact(DisplayName = "merge_offers_the_other_genres_sorted_by_name_without_the_displayed_one")]
    public async Task MergeWithAsync_OffersTheOtherGenresSorted()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns(
        [
            new GenreDto { Id = 7, Name = "Rock" },
            new GenreDto { Id = 5, Name = "Hip Hop" },
            new GenreDto { Id = 3, Name = "Blues" }
        ]);
        _dialogService
            .Setup(dialog => dialog.ShowMergeGenreAsync(It.IsAny<IReadOnlyList<GenreMergeChoice>>()))
            .Callback<IReadOnlyList<GenreMergeChoice>>(candidates => _candidates = [.. candidates])
            .ReturnsAsync((GenreMergeChoice?)null);
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.MergeWithAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        Assert.NotNull(_candidates);
        Assert.Equal([new GenreMergeChoice(3, "Blues"), new GenreMergeChoice(7, "Rock")], _candidates);
        Assert.Empty(_mediator.Sent<GetGenreMergePreviewRequest>());
    }

    [Fact(DisplayName = "merge_whose_preview_is_refused_shows_the_mapped_message_and_writes_nothing")]
    public async Task MergeWithAsync_PreviewRefused_ShowsTheMessage()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([new GenreDto { Id = 9, Name = "Hip-Hop" }]);
        _mediator.Setup<GetGenreMergePreviewRequest, Result<GenreMergePreview>>().Returns(Result<GenreMergePreview>.Fail(new OperationError("genre.merge.pending", "pending")));
        _dialogService.Setup(dialog => dialog.ShowMergeGenreAsync(It.IsAny<IReadOnlyList<GenreMergeChoice>>())).ReturnsAsync(new GenreMergeChoice(9, "Hip-Hop"));
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.MergeWithAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        _dialogService.Verify(dialog => dialog.ShowTextAsync("Hip Hop", "genreEditError_Pending", false, "fr"), Times.Once);
        Assert.Empty(_mediator.Sent<MergeGenresRequest>());
    }

    [Theory(DisplayName = "rename_refuses_an_empty_or_unchanged_name_before_asking_for_a_preview")]
    [InlineData("   ", GenreEditTextKeys.InvalidName)]
    [InlineData("Hip Hop", "genreRenameError_Unchanged")]
    public async Task RenameAsync_InvalidTypedName_KeepsTheDialogOpenWithAMessage(string typed, string expectedKey)
    {
        // Arrange
        _typedName = typed;
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([]);
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        Assert.Equal(expectedKey, _validationError);
        Assert.Empty(_mediator.Sent<GetGenreRenamePreviewRequest>());
    }

    [Fact(DisplayName = "rename_maps_a_refused_preview_to_its_message_in_the_dialog")]
    public async Task RenameAsync_PreviewRefused_ReturnsTheMappedMessageToTheDialog()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([]);
        _mediator.Setup<GetGenreRenamePreviewRequest, Result<GenreRenamePreview>>().Returns(Result<GenreRenamePreview>.Fail(new OperationError("genre.rename.pending", "pending")));
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        Assert.Equal("genreEditError_Pending", _validationError);
        Assert.Empty(_mediator.Sent<RenameGenreRequest>());
    }

    [Fact(DisplayName = "the_collision_hint_names_another_genre_with_the_same_index_key_and_ignores_the_displayed_one")]
    public async Task RenameAsync_CollisionHint_NamesTheOtherGenre()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([new GenreDto { Id = 5, Name = "Hip Hop" }, new GenreDto { Id = 7, Name = "Rock" }]);
        _typedName = "   ";
        GenreEditService sut = BuildService();

        // Act
        await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.NotNull(_collisionHint);
        Assert.Equal("Rock exists", _collisionHint("rock"));
        Assert.Null(_collisionHint("hip hop"));
        Assert.Null(_collisionHint("Jazz"));
        Assert.Null(_collisionHint("  "));
    }

    [Fact(DisplayName = "rename_dismissed_by_the_user_sends_no_write")]
    public async Task RenameAsync_DialogDismissed_ReturnsNull()
    {
        // Arrange
        _typedName = "   ";
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([]);
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.RenameAsync(new GenreDto { Id = 5, Name = "Hip Hop" });

        // Assert
        Assert.Null(result);
        _dialogService.Verify(dialog => dialog.ShowAlbumTagWriteAsync(It.IsAny<AlbumTagWritePrompt>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>()), Times.Never);
    }

    [Theory(DisplayName = "has_pending_tag_write_reflects_the_request_and_is_false_on_failure")]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task HasPendingTagWriteAsync_ReturnsTheRequestValue(bool pending, bool expected)
    {
        // Arrange
        _mediator.Setup<GetGenrePendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(pending));
        GenreEditService sut = BuildService();

        // Act
        bool result = await sut.HasPendingTagWriteAsync(5);

        // Assert
        Assert.Equal(expected, result);
        Assert.Equal(5, Assert.Single(_mediator.Sent<GetGenrePendingTagWriteRequest>()).GenreId);
    }

    [Fact(DisplayName = "has_pending_tag_write_is_false_when_the_request_fails")]
    public async Task HasPendingTagWriteAsync_RequestFails_ReturnsFalse()
    {
        // Arrange
        _mediator.Setup<GetGenrePendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        GenreEditService sut = BuildService();

        // Act
        bool result = await sut.HasPendingTagWriteAsync(5);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "resume_tag_write_sends_the_resume_request_and_publishes_the_refresh")]
    public async Task ResumeTagWriteAsync_Completed_PublishesTheRefresh()
    {
        // Arrange
        _mediator.Setup<ResumeGenreTagWriteRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(Write(EArtistRenameState.Completed)));
        GenreEditService sut = BuildService();

        // Act
        GenreEditResult? result = await sut.ResumeTagWriteAsync(new GenreDto { Id = 5, Name = "Hip-Hop", TrackCount = 8 });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EGenreEditKind.Resumed, result.Kind);
        Assert.Equal(5, result.GenreId);
        Assert.True(_prompt!.IsResume);
        Assert.Equal(5, Assert.Single(_mediator.Sent<ResumeGenreTagWriteRequest>()).GenreId);
        Assert.Equal(8, Assert.Single(_refreshes).Statistics.TracksUpdated);
    }

    [Fact(DisplayName = "resume_tag_write_with_writing_tags_off_does_nothing")]
    public async Task ResumeTagWriteAsync_WriteTagsDisabled_ReturnsNull()
    {
        // Arrange
        GenreEditService sut = BuildService(writeTagsEnabled: false);

        // Act
        GenreEditResult? result = await sut.ResumeTagWriteAsync(new GenreDto { Id = 5, Name = "Hip-Hop" });

        // Assert
        Assert.Null(result);
        Assert.Empty(_mediator.Sent<ResumeGenreTagWriteRequest>());
    }

    [Fact(DisplayName = "can_edit_follows_the_write_tags_option")]
    public void CanEdit_FollowsTheOption()
    {
        // Arrange
        GenreEditService enabled = BuildService(writeTagsEnabled: true);
        bool whenEnabled = enabled.CanEdit;
        GenreEditService disabled = BuildService(writeTagsEnabled: false);

        // Act
        bool whenDisabled = disabled.CanEdit;

        // Assert
        Assert.True(whenEnabled);
        Assert.False(whenDisabled);
    }
}