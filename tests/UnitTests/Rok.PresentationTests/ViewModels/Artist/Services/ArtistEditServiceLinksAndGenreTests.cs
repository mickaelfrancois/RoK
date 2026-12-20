using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Countries.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Services;
using Rok.ViewModels.Artist.Services;

namespace Rok.PresentationTests.ViewModels.Artist.Services;

public class ArtistEditServiceLinksAndGenreTests
{
    private readonly FakeMediator _mediator = SuccessfulWriteMediator.ForArtists();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<IStringResourceProvider> _strings = new();
    private readonly Mock<IArtistPictureService> _artistPictures = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();

    private ArtistEditValues? _current;
    private ArtistNameMode? _mode;
    private Func<ArtistEditValues, Task<ArtistEditError?>>? _validate;
    private Func<string, string?>? _duplicateHint;

    private ArtistEditService BuildService(bool writeTagsEnabled = true)
    {
        _appOptions.SetupGet(options => options.WriteTagsEnabled).Returns(writeTagsEnabled);
        _strings.Setup(strings => strings.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>().Returns(new List<ArtistDto>());
        _mediator.Setup<GetAllCountriesRequest, IEnumerable<CountryDto>>().Returns(new List<CountryDto>());
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns(new List<GenreDto>());
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(false));

        return new ArtistEditService(_mediator, _dialogService.Object, _appOptions.Object, _strings.Object, _artistPictures.Object, _telemetry.Object, NullLogger<ArtistEditService>.Instance);
    }

    private void SetupEditDialog(ArtistEditValues? returned)
    {
        _dialogService
            .Setup(x => x.ShowEditArtistAsync(It.IsAny<ArtistEditValues>(), It.IsAny<ArtistNameMode>(), It.IsAny<ArtistEditSuggestions>(), It.IsAny<Func<ArtistEditValues, Task<ArtistEditError?>>>(), It.IsAny<Func<string, string?>>()))
            .Callback<ArtistEditValues, ArtistNameMode, ArtistEditSuggestions, Func<ArtistEditValues, Task<ArtistEditError?>>, Func<string, string?>>((current, mode, _, validate, hint) =>
            {
                _current = current;
                _mode = mode;
                _validate = validate;
                _duplicateHint = hint;
            })
            .ReturnsAsync(returned);
    }

    private void SetupWriteDialog()
    {
        _dialogService
            .Setup(x => x.ShowAlbumTagWriteAsync(It.IsAny<AlbumTagWritePrompt>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>()))
            .Returns<AlbumTagWritePrompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>(async (_, run) => (await run(new Progress<ArtistRenameProgress>())).Outcome);
    }

    private void SetupRenameDialog()
    {
        _dialogService
            .Setup(x => x.ShowRenameArtistAsync(It.IsAny<ArtistRenamePreview>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>>>()))
            .Returns<ArtistRenamePreview, Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>>>(async (_, run) => (await run(new Progress<ArtistRenameProgress>())).Outcome);
    }

    private static AlbumTagWriteOutcome GenreOutcome(EArtistRenameState state) => new(state, 0, [], [], [7], []);

    private static ArtistGenreEditPreview GenrePreview() => new(7, "Rock", "Metal", false, 12, 12, 0, []);

    private static ArtistRenamePreview RenamePreview() => new(7, "Old", "New", 3, 1, [], null, false);

    private static ArtistRenameOutcome RenameOutcome(EArtistRenameState state) => new(state, "New", [], [], []);

    [Fact(DisplayName = "a_changed_invalid_link_is_refused_in_every_name_mode_and_names_the_field")]
    public async Task Validate_ChangedInvalidLink_NamesTheLinkInEveryNameMode()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", FacebookUrl = "https://facebook.com/old" };
        ArtistEditService sut = BuildService(writeTagsEnabled: false);
        SetupEditDialog(null);
        await sut.EditArtistAsync(artist);

        // Act
        ArtistEditError? error = await _validate!(new ArtistEditValues { Name = "Old", FacebookUrl = "www.facebook.com/new" });

        // Assert
        Assert.Equal(ArtistNameMode.Hidden, _mode);
        Assert.NotNull(error);
        Assert.Equal("FacebookUrl", error.Field);
        Assert.Equal(ArtistEditTextKeys.InvalidLink, error.Message);
    }

    [Fact(DisplayName = "a_link_stored_without_a_scheme_does_not_block_the_save_when_it_is_not_changed")]
    public async Task EditArtistAsync_UnchangedSchemeLessLink_IsAccepted()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", OfficialSiteUrl = "www.old.example" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(new ArtistEditValues { Name = "Old", OfficialSiteUrl = "www.old.example", Biography = "bio" });

        // Act
        await sut.EditArtistAsync(artist);
        ArtistEditError? error = await _validate!(new ArtistEditValues { Name = "Old", OfficialSiteUrl = "www.old.example" });

        // Assert
        Assert.Null(error);
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(sent.OfficialSiteUrl.IsSet);
    }

    [Fact(DisplayName = "the_audio_db_identifier_is_not_checked_as_a_url")]
    public async Task Validate_AudioDbIdentifier_IsNotCheckedAsAnUrl()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(null);
        await sut.EditArtistAsync(artist);

        // Act
        ArtistEditError? error = await _validate!(new ArtistEditValues { Name = "Old", AudioDbID = "111239" });

        // Assert
        Assert.Null(error);
    }

    [Fact(DisplayName = "changed_links_are_sent_normalized_and_the_artist_follows")]
    public async Task EditArtistAsync_ChangedLinks_AreSentNormalized()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", FacebookUrl = "https://facebook.com/old", TwitterUrl = "https://x.com/old" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(new ArtistEditValues { Name = "Old", FacebookUrl = "  https://facebook.com/new  ", TwitterUrl = "  ", SoundcloudUrl = "https://soundcloud.com/a" });

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.Equal("https://facebook.com/new", sent.FacebookUrl.Value);
        Assert.True(sent.TwitterUrl.IsSet);
        Assert.Null(sent.TwitterUrl.Value);
        Assert.Equal("https://soundcloud.com/a", sent.SoundcloudUrl.Value);
        Assert.Equal("https://facebook.com/new", artist.FacebookUrl);
        Assert.Null(artist.TwitterUrl);
        Assert.Equal("https://soundcloud.com/a", artist.SoundcloudUrl);
    }

    [Fact(DisplayName = "a_changed_country_is_sent_and_an_unchanged_one_is_not")]
    public async Task EditArtistAsync_Country_IsSentOnlyWhenChanged()
    {
        // Arrange
        ArtistDto changed = new() { Id = 7, Name = "Old", CountryId = 1 };
        ArtistDto unchanged = new() { Id = 8, Name = "Other", CountryId = 1 };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetAllCountriesRequest, IEnumerable<CountryDto>>().Returns(new List<CountryDto> { new() { Id = 2, Code = "FR", English = "France" } });
        SetupEditDialog(new ArtistEditValues { Name = "Old", CountryId = 2 });

        // Act
        await sut.EditArtistAsync(changed);
        SetupEditDialog(new ArtistEditValues { Name = "Other", CountryId = 1 });
        await sut.EditArtistAsync(unchanged);

        // Assert
        UpdateArtistRequest[] sent = [.. _mediator.Sent<UpdateArtistRequest>()];
        Assert.Equal(2, sent[0].CountryId.Value);
        Assert.False(sent[1].CountryId.IsSet);
        Assert.Equal(2, changed.CountryId);
        Assert.Equal("FR", changed.CountryCode);
        Assert.Equal("France", changed.CountryName);
    }

    [Fact(DisplayName = "changed_tags_are_saved_split_trimmed_and_without_duplicates")]
    public async Task EditArtistAsync_ChangedTags_AreSaved()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", TagsAsString = "rock" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<UpdateArtistTagsRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        SetupEditDialog(new ArtistEditValues { Name = "Old", Tags = " rock, indie ,Indie,, " });

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistTagsRequest sent = Assert.Single(_mediator.Sent<UpdateArtistTagsRequest>());
        Assert.Equal(7, sent.Id);
        Assert.Equal(["rock", "indie"], sent.Tags);
        Assert.Equal("rock,indie", artist.TagsAsString);
    }

    [Fact(DisplayName = "unchanged_tags_send_no_request")]
    public async Task EditArtistAsync_UnchangedTags_SendNoRequest()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", TagsAsString = "rock,indie" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(new ArtistEditValues { Name = "Old", Tags = "Indie, rock" });

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        Assert.Empty(_mediator.Sent<UpdateArtistTagsRequest>());
    }

    [Fact(DisplayName = "the_duplicate_hint_names_another_artist_with_the_same_name_and_ignores_the_artist_itself")]
    public async Task DuplicateHint_SameName_NamesTheOtherArtist()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>().Returns(new List<ArtistDto> { new() { Id = 7, Name = "Old" }, new() { Id = 9, Name = "Taken" } });
        SetupEditDialog(null);
        await sut.EditArtistAsync(artist);

        // Act
        string? duplicate = _duplicateHint!("  taken ");
        string? itself = _duplicateHint("Old");
        string? free = _duplicateHint("Free");

        // Assert
        Assert.Equal(ArtistEditTextKeys.DuplicateName, duplicate);
        Assert.Null(itself);
        Assert.Null(free);
    }

    [Fact(DisplayName = "the_genre_is_editable_only_when_writing_tags_is_on_nothing_is_pending_and_no_rename_is_pending")]
    public async Task EditArtistAsync_GenreEditable_FollowsTheConditions()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistDto renaming = new() { Id = 8, Name = "New", GenreName = "Rock", RenamePendingFrom = "Old" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(null);

        // Act
        await sut.EditArtistAsync(artist);
        bool editable = _current!.GenreEditable;
        await sut.EditArtistAsync(renaming);
        bool editableDuringRename = _current.GenreEditable;
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        await sut.EditArtistAsync(artist);
        bool editableWhilePending = _current.GenreEditable;

        // Assert
        Assert.True(editable);
        Assert.False(editableDuringRename);
        Assert.False(editableWhilePending);
        Assert.Equal("Rock", _current.GenreName);
    }

    [Fact(DisplayName = "the_genre_is_not_editable_when_writing_tags_is_off")]
    public async Task EditArtistAsync_WritingOff_GenreNotEditable()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService(writeTagsEnabled: false);
        SetupEditDialog(null);

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        Assert.False(_current!.GenreEditable);
    }

    [Fact(DisplayName = "a_refused_genre_preview_is_returned_on_the_genre_field")]
    public async Task Validate_RefusedGenre_IsReturnedOnTheGenreField()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>().Returns(Result<ArtistGenreEditPreview>.Fail(new OperationError("artist.genre.unused", "unused")));
        SetupEditDialog(null);
        await sut.EditArtistAsync(artist);

        // Act
        ArtistEditError? error = await _validate!(new ArtistEditValues { Name = "Old", GenreName = "Metal", GenreEditable = true });

        // Assert
        Assert.NotNull(error);
        Assert.Equal(ArtistEditError.GenreField, error.Field);
        Assert.Equal("artistGenreError_Unused", error.Message);
    }

    [Fact(DisplayName = "a_completed_genre_write_goes_on_with_the_rename")]
    public async Task EditArtistAsync_CompletedGenre_ChainsTheRename()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>().Returns(Result<ArtistGenreEditPreview>.Ok(GenrePreview()));
        _mediator.Setup<EditArtistGenreRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(GenreOutcome(EArtistRenameState.Completed)));
        _mediator.Setup<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>().Returns(Result<ArtistRenamePreview>.Ok(RenamePreview()));
        _mediator.Setup<RenameArtistRequest, Result<ArtistRenameOutcome>>().Returns(Result<ArtistRenameOutcome>.Ok(RenameOutcome(EArtistRenameState.Completed)));
        SetupEditDialog(new ArtistEditValues { Name = "New", GenreName = "Metal" });
        SetupWriteDialog();
        SetupRenameDialog();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        EditArtistGenreRequest genre = Assert.Single(_mediator.Sent<EditArtistGenreRequest>());
        Assert.Equal("Metal", genre.GenreName);
        Assert.True(result.GenreChanged);
        Assert.True(result.NameChanged);
        Assert.Single(_mediator.Sent<RenameArtistRequest>());
        Assert.Equal("Metal", artist.GenreName);
    }

    [Fact(DisplayName = "a_partial_genre_write_does_not_chain_the_rename")]
    public async Task EditArtistAsync_PartialGenre_DoesNotChainTheRename()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>().Returns(Result<ArtistGenreEditPreview>.Ok(GenrePreview()));
        _mediator.Setup<EditArtistGenreRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(GenreOutcome(EArtistRenameState.Partial)));
        SetupEditDialog(new ArtistEditValues { Name = "New", GenreName = "Metal" });
        SetupWriteDialog();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.True(result.Updated);
        Assert.True(result.GenreChanged);
        Assert.Equal(EArtistRenameState.Partial, result.GenreOutcome!.State);
        Assert.Empty(_mediator.Sent<GetArtistRenamePreviewRequest>());
        Assert.Empty(_mediator.Sent<RenameArtistRequest>());
        _dialogService.Verify(x => x.ShowRenameArtistAsync(It.IsAny<ArtistRenamePreview>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>>>()), Times.Never);
    }

    [Fact(DisplayName = "a_blocked_genre_write_does_not_chain_the_rename")]
    public async Task EditArtistAsync_BlockedGenre_DoesNotChainTheRename()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>().Returns(Result<ArtistGenreEditPreview>.Ok(GenrePreview()));
        _mediator.Setup<EditArtistGenreRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(GenreOutcome(EArtistRenameState.Blocked)));
        SetupEditDialog(new ArtistEditValues { Name = "New", GenreName = "Metal" });
        SetupWriteDialog();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.False(result.GenreChanged);
        Assert.Empty(_mediator.Sent<RenameArtistRequest>());
        Assert.Equal("Rock", artist.GenreName);
    }

    [Fact(DisplayName = "an_unchanged_genre_starts_no_genre_write")]
    public async Task EditArtistAsync_UnchangedGenre_StartsNoWrite()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old", GenreName = "Rock" };
        ArtistEditService sut = BuildService();
        SetupEditDialog(new ArtistEditValues { Name = "Old", GenreName = " rock " });

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.Null(result.GenreOutcome);
        Assert.Empty(_mediator.Sent<GetArtistGenreEditPreviewRequest>());
        Assert.Empty(_mediator.Sent<EditArtistGenreRequest>());
    }

    [Fact(DisplayName = "a_completed_rename_counts_one_artist_renamed_event")]
    public async Task EditArtistAsync_CompletedRename_ReportsArtistRenamed()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>().Returns(Result<ArtistRenamePreview>.Ok(RenamePreview()));
        _mediator.Setup<RenameArtistRequest, Result<ArtistRenameOutcome>>().Returns(Result<ArtistRenameOutcome>.Ok(RenameOutcome(EArtistRenameState.Completed)));
        SetupEditDialog(new ArtistEditValues { Name = "New" });
        SetupRenameDialog();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRenamed", It.IsAny<Dictionary<string, object>?>()), Times.Once);
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRenameResumed", It.IsAny<Dictionary<string, object>?>()), Times.Never);
    }

    [Fact(DisplayName = "a_refused_rename_counts_no_artist_renamed_event")]
    public async Task EditArtistAsync_RefusedRename_ReportsNothing()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>().Returns(Result<ArtistRenamePreview>.Ok(RenamePreview()));
        _mediator.Setup<RenameArtistRequest, Result<ArtistRenameOutcome>>().Returns(Result<ArtistRenameOutcome>.Fail(new ConflictError("artist.rename.collision", "taken")));
        SetupEditDialog(new ArtistEditValues { Name = "New" });
        SetupRenameDialog();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRenamed", It.IsAny<Dictionary<string, object>?>()), Times.Never);
    }

    [Fact(DisplayName = "a_completed_resumed_rename_counts_one_artist_rename_resumed_event")]
    public async Task ResumeRenameAsync_Completed_ReportsArtistRenameResumed()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "New", RenamePendingFrom = "Old" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>().Returns(Result<ArtistRenamePreview>.Ok(RenamePreview()));
        _mediator.Setup<RenameArtistRequest, Result<ArtistRenameOutcome>>().Returns(Result<ArtistRenameOutcome>.Ok(RenameOutcome(EArtistRenameState.Completed)));
        SetupRenameDialog();

        // Act
        await sut.ResumeRenameAsync(artist);

        // Assert
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRenameResumed", It.IsAny<Dictionary<string, object>?>()), Times.Once);
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRenamed", It.IsAny<Dictionary<string, object>?>()), Times.Never);
    }

    [Theory(DisplayName = "has_pending_tag_write_follows_the_request_and_is_false_when_it_fails")]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task HasPendingTagWriteAsync_FollowsTheRequest(bool pending, bool expected)
    {
        // Arrange
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(pending));

        // Act
        bool result = await sut.HasPendingTagWriteAsync(7);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact(DisplayName = "has_pending_tag_write_is_false_when_the_request_is_refused")]
    public async Task HasPendingTagWriteAsync_RefusedRequest_IsFalse()
    {
        // Arrange
        ArtistEditService sut = BuildService();
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Fail(new NotFoundError("artist.not_found", "missing")));

        // Act
        bool result = await sut.HasPendingTagWriteAsync(7);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "resume_tag_write_sends_the_resume_request_through_the_write_dialog")]
    public async Task ResumeTagWriteAsync_SendsTheResumeRequest()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService();
        _mediator.Setup<ResumeArtistTagWriteRequest, Result<AlbumTagWriteOutcome>>().Returns(Result<AlbumTagWriteOutcome>.Ok(GenreOutcome(EArtistRenameState.Completed)));
        SetupWriteDialog();

        // Act
        ArtistEditResult result = await sut.ResumeTagWriteAsync(artist);

        // Assert
        Assert.False(result.Updated);
        Assert.True(result.GenreChanged);
        ResumeArtistTagWriteRequest sent = Assert.Single(_mediator.Sent<ResumeArtistTagWriteRequest>());
        Assert.Equal(7, sent.ArtistId);
        Assert.NotNull(sent.Progress);
    }

    [Fact(DisplayName = "resume_tag_write_does_nothing_when_writing_tags_is_off")]
    public async Task ResumeTagWriteAsync_WritingOff_DoesNothing()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Old" };
        ArtistEditService sut = BuildService(writeTagsEnabled: false);

        // Act
        ArtistEditResult result = await sut.ResumeTagWriteAsync(artist);

        // Assert
        Assert.Same(ArtistEditResult.Nothing, result);
        Assert.Empty(_mediator.Sent<ResumeArtistTagWriteRequest>());
    }
}