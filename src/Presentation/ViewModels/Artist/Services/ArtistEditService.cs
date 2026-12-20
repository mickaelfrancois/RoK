using System.Globalization;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Countries.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Interfaces.Pictures;

namespace Rok.ViewModels.Artist.Services;

/// <summary>Edits an artist: its fields, its name through the rename dialogs, and its merge with another artist.</summary>
public class ArtistEditService(IMediator mediator, IDialogService dialogService, IAppOptions appOptions, IStringResourceProvider strings, IArtistPictureService artistPictures, ITelemetryClient telemetryClient, ILogger<ArtistEditService> logger)
{
    private const int MaxSuggestions = 8;
    private const int MinYear = 1000;

    private ArtistRenamePreview? _validatedPreview;
    private ArtistGenreEditPreview? _validatedGenre;
    private IReadOnlyList<(long Id, string Name)> _artistNames = [];
    private IReadOnlyList<CountryDto> _countries = [];

    /// <summary>Opens the edit dialog, saves the fields, then writes the genre and renames the artist when they changed.</summary>
    /// <param name="artist">The artist; its fields are updated when the dialog is confirmed.</param>
    /// <returns>What the edit changed.</returns>
    public async Task<ArtistEditResult> EditArtistAsync(ArtistDto artist)
    {
        ArtistNameMode nameMode = ArtistRenameRules.NameMode(appOptions.WriteTagsEnabled, artist.RenamePendingFrom);
        bool genreEditable = await IsGenreEditableAsync(artist);
        ArtistEditSuggestions suggestions = await LoadSuggestionsAsync(genreEditable);

        ArtistEditValues current = new()
        {
            Name = artist.Name,
            MusicBrainzID = artist.MusicBrainzID,
            FormedYear = artist.FormedYear?.ToString(CultureInfo.InvariantCulture),
            BornYear = artist.BornYear?.ToString(CultureInfo.InvariantCulture),
            DiedYear = artist.DiedYear?.ToString(CultureInfo.InvariantCulture),
            Disbanded = artist.Disbanded,
            IsLock = artist.IsLock,
            Members = artist.Members,
            Biography = artist.Biography,
            WikipediaUrl = artist.WikipediaUrl,
            OfficialSiteUrl = artist.OfficialSiteUrl,
            FacebookUrl = artist.FacebookUrl,
            TwitterUrl = artist.TwitterUrl,
            FlickrUrl = artist.FlickrUrl,
            InstagramUrl = artist.InstagramUrl,
            TiktokUrl = artist.TiktokUrl,
            ThreadsUrl = artist.ThreadsUrl,
            SongkickUrl = artist.SongkickUrl,
            SoundcloudUrl = artist.SoundcloudUrl,
            ImdbUrl = artist.ImdbUrl,
            LastFmUrl = artist.LastFmUrl,
            DiscogsUrl = artist.DiscogsUrl,
            BandsintownUrl = artist.BandsintownUrl,
            YoutubeUrl = artist.YoutubeUrl,
            AllMusicUrl = artist.AllMusicUrl,
            AudioDbID = artist.AudioDbID,
            CountryId = artist.CountryId,
            GenreName = artist.GenreName,
            GenreEditable = genreEditable,
            Tags = string.Join(", ", artist.GetTags())
        };

        _validatedPreview = null;
        _validatedGenre = null;

        ArtistEditValues? edited = await dialogService.ShowEditArtistAsync(current, nameMode, suggestions, values => ValidateAsync(artist, nameMode, genreEditable, values), typed => DuplicateHint(artist.Id, typed));

        if (edited is null)
            return ArtistEditResult.Nothing;

        _ = telemetryClient.CaptureEventAsync("Feature", "ArtistEdited");

        int? formedYear = ParseYear(edited.FormedYear, artist.FormedYear);
        int? bornYear = ParseYear(edited.BornYear, artist.BornYear);
        int? diedYear = ParseYear(edited.DiedYear, artist.DiedYear);

        UpdateArtistRequest command = new() { Id = artist.Id };
        command.MusicBrainzID.Set(edited.MusicBrainzID);
        command.FormedYear.Set(formedYear);
        command.BornYear.Set(bornYear);
        command.DiedYear.Set(diedYear);
        command.Disbanded.Set(edited.Disbanded);
        command.IsLock.Set(edited.IsLock);
        command.Members.Set(edited.Members);
        command.Biography.Set(edited.Biography);

        List<(ArtistLinkField Field, string? Value)> changedLinks = ChangedLinks(artist, edited);

        foreach ((ArtistLinkField field, string? value) in changedLinks)
            field.ToPatch(command, value);

        bool countryChanged = edited.CountryId != artist.CountryId;

        if (countryChanged)
            command.CountryId.Set(edited.CountryId);

        Result<bool> updated = await mediator.Send(command);

        if (updated.IsFailure)
        {
            logger.LogError("Failed to update artist {ArtistId}. Error: {Error}", artist.Id, updated.Errors[0]);
            return ArtistEditResult.Nothing;
        }

        artist.MusicBrainzID = edited.MusicBrainzID;
        artist.FormedYear = formedYear;
        artist.BornYear = bornYear;
        artist.DiedYear = diedYear;
        artist.Disbanded = edited.Disbanded;
        artist.IsLock = edited.IsLock;
        artist.Members = edited.Members;
        artist.Biography = edited.Biography;

        foreach ((ArtistLinkField field, string? value) in changedLinks)
            field.ToArtist(artist, value);

        if (countryChanged)
            ApplyCountry(artist, edited.CountryId);

        await SaveTagsAsync(artist, edited.Tags);

        AlbumTagWriteOutcome? genreOutcome = null;

        if (genreEditable && GenreChanged(artist, edited.GenreName))
        {
            bool proceed;

            (proceed, genreOutcome) = await ApplyGenreAsync(artist, edited.GenreName!.Trim());

            if (!proceed)
                return new ArtistEditResult(true, null) { GenreOutcome = genreOutcome };
        }

        if (nameMode != ArtistNameMode.Editable)
            return new ArtistEditResult(true, null) { GenreOutcome = genreOutcome };

        ArtistNameChange change = ArtistRenameRules.Evaluate(artist.Name, edited.Name);

        if (change.Kind != ArtistNameChangeKind.Changed)
            return new ArtistEditResult(true, null) { GenreOutcome = genreOutcome };

        ArtistRenamePreview? preview = _validatedPreview is not null && _validatedPreview.NewName == change.Name
            ? _validatedPreview
            : await LoadPreviewAsync(artist, change.Name);

        if (preview is null)
            return new ArtistEditResult(true, null) { GenreOutcome = genreOutcome };

        if (preview.Collision is not null)
            return new ArtistEditResult(true, null) { Merge = await OfferMergeAsync(artist, preview.Collision), GenreOutcome = genreOutcome };

        ArtistRenameOutcome? outcome = await ShowRenameAsync(artist.Id, preview, false);

        return new ArtistEditResult(true, outcome) { GenreOutcome = genreOutcome };
    }

    /// <summary>Gets whether some files of the artist still wait for a genre write left half done.</summary>
    /// <param name="artistId">Id of the artist.</param>
    /// <returns><see langword="true"/> when a write is pending; <see langword="false"/> when none is or the check failed.</returns>
    public async Task<bool> HasPendingTagWriteAsync(long artistId)
    {
        try
        {
            Result<bool> result = await mediator.Send(new GetArtistPendingTagWriteRequest(artistId));

            return result.IsSuccess && result.Value;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to check the pending tag write of artist {ArtistId}", artistId);

            return false;
        }
    }

    /// <summary>Finishes a genre write that was interrupted, after the user confirmed it in the write dialog.</summary>
    /// <param name="artist">The artist whose files still wait for a write.</param>
    /// <returns>What the resume changed.</returns>
    public async Task<ArtistEditResult> ResumeTagWriteAsync(ArtistDto artist)
    {
        if (!appOptions.WriteTagsEnabled)
            return ArtistEditResult.Nothing;

        AlbumTagWriteOutcome? outcome = await dialogService.ShowAlbumTagWriteAsync(ArtistGenreTexts.ResumePrompt(Localize), progress => TryResumeGenreAsync(artist.Id, progress));

        return new ArtistEditResult(false, null) { GenreOutcome = outcome };
    }

    /// <summary>Opens the merge dialog so the user picks the other artist, after the displayed artist.</summary>
    /// <param name="artist">The displayed artist; it stays by default.</param>
    /// <returns>The outcome of the merge; <see langword="null"/> when merging is not available or the user left without merging.</returns>
    public Task<ArtistMergeOutcome?> MergeWithAsync(ArtistDto artist)
    {
        if (!appOptions.WriteTagsEnabled || !string.IsNullOrEmpty(artist.RenamePendingFrom))
            return Task.FromResult<ArtistMergeOutcome?>(null);

        ArtistMergeDialogRequest request = new(new ArtistMergeChoice(artist.Id, artist.Name), null, true, null);

        return dialogService.ShowMergeArtistsAsync(request, BuildMergeActions(artist.Id));
    }

    /// <summary>Gets whether merging is available: it rewrites the tags of the files.</summary>
    public bool CanMerge => appOptions.WriteTagsEnabled;

    /// <summary>Opens the merge dialog with both artists already chosen; the first one stays by default.</summary>
    /// <param name="first">The artist that stays by default.</param>
    /// <param name="second">The artist merged into the first.</param>
    /// <param name="anyRenamePending">Whether one of the two artists has an interrupted rename.</param>
    /// <returns>The outcome of the merge; <see langword="null"/> when merging is not available or the user left without merging.</returns>
    public Task<ArtistMergeOutcome?> MergePairAsync(ArtistMergeChoice first, ArtistMergeChoice second, bool anyRenamePending)
    {
        if (!CanMerge || anyRenamePending)
            return Task.FromResult<ArtistMergeOutcome?>(null);

        ArtistMergeDialogRequest request = new(first, second, true, null);

        return dialogService.ShowMergeArtistsAsync(request, BuildMergeActions(first.Id));
    }

    /// <summary>Finishes a rename that was interrupted, after the user confirmed it in the rename dialog.</summary>
    /// <param name="artist">The artist that carries a pending rename.</param>
    /// <returns>What the resume changed.</returns>
    public async Task<ArtistEditResult> ResumeRenameAsync(ArtistDto artist)
    {
        if (!appOptions.WriteTagsEnabled || string.IsNullOrEmpty(artist.RenamePendingFrom))
            return ArtistEditResult.Nothing;

        ArtistRenamePreview? preview = await LoadPreviewAsync(artist, artist.Name);

        if (preview is null)
            return ArtistEditResult.Nothing;

        ArtistRenameOutcome? outcome = await ShowRenameAsync(artist.Id, preview, true);

        return new ArtistEditResult(false, outcome);
    }

    private async Task<ArtistEditError?> ValidateAsync(ArtistDto artist, ArtistNameMode nameMode, bool genreEditable, ArtistEditValues values)
    {
        ArtistEditError? linkError = ValidateLinks(artist, values);

        if (linkError is not null)
            return linkError;

        if (nameMode == ArtistNameMode.Editable)
        {
            string? nameError = await ValidateNameAsync(artist, values.Name ?? string.Empty);

            if (nameError is not null)
                return new ArtistEditError(ArtistEditError.NameField, nameError);
        }

        if (!genreEditable || !GenreChanged(artist, values.GenreName))
            return null;

        string? genreError = await ValidateGenreAsync(artist, values.GenreName!.Trim());

        return genreError is null ? null : new ArtistEditError(ArtistEditError.GenreField, genreError);
    }

    private ArtistEditError? ValidateLinks(ArtistDto artist, ArtistEditValues values)
    {
        foreach ((ArtistLinkField field, string? value) in ChangedLinks(artist, values))
        {
            if (field.IsUrl && !ArtistLinkRules.IsValid(value))
            {
                string label = field.LabelKey is null ? field.Label : Localize(field.LabelKey);
                string message = string.Format(CultureInfo.CurrentCulture, Localize(ArtistEditTextKeys.InvalidLink), label);

                return new ArtistEditError(field.Name, message);
            }
        }

        return null;
    }

    private static List<(ArtistLinkField Field, string? Value)> ChangedLinks(ArtistDto artist, ArtistEditValues values)
    {
        List<(ArtistLinkField Field, string? Value)> changed = [];

        foreach (ArtistLinkField field in ArtistLinkField.All)
        {
            string? typed = ArtistLinkRules.Normalize(field.FromValues(values));

            if (typed != ArtistLinkRules.Normalize(field.FromArtist(artist)))
                changed.Add((field, typed));
        }

        return changed;
    }

    private string? DuplicateHint(long artistId, string typedName)
    {
        (long Id, string Name)? duplicate = ArtistNameRules.FindDuplicate(_artistNames, artistId, typedName);

        return duplicate is null ? null : string.Format(CultureInfo.CurrentCulture, Localize(ArtistEditTextKeys.DuplicateName), duplicate.Value.Name);
    }

    private static bool GenreChanged(ArtistDto artist, string? typedGenre)
    {
        string typed = typedGenre?.Trim() ?? string.Empty;

        return typed.Length > 0 && !string.Equals(typed, artist.GenreName, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<bool> IsGenreEditableAsync(ArtistDto artist)
    {
        if (!appOptions.WriteTagsEnabled || !string.IsNullOrEmpty(artist.RenamePendingFrom))
            return false;

        return !await HasPendingTagWriteAsync(artist.Id);
    }

    private async Task<ArtistEditSuggestions> LoadSuggestionsAsync(bool withGenres)
    {
        _artistNames = [];
        _countries = [];

        try
        {
            IEnumerable<ArtistDto> artists = await mediator.Send(new GetAllArtistsRequest());
            IEnumerable<CountryDto> countries = await mediator.Send(new GetAllCountriesRequest());

            _artistNames = [.. artists.Select(artist => (artist.Id, artist.Name))];
            _countries = [.. countries.OrderBy(country => country.English, StringComparer.CurrentCultureIgnoreCase)];

            IReadOnlyList<string> genres = [];

            if (withGenres)
            {
                IEnumerable<GenreDto> allGenres = await mediator.Send(new GetAllGenresRequest());

                genres = [.. allGenres.Select(genre => genre.Name)];
            }

            return new ArtistEditSuggestions(_countries, genres);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load the countries, genres and artist names to suggest");

            return new ArtistEditSuggestions(_countries, []);
        }
    }

    private void ApplyCountry(ArtistDto artist, long? countryId)
    {
        CountryDto? country = countryId is null ? null : _countries.FirstOrDefault(item => item.Id == countryId);

        artist.CountryId = countryId;
        artist.CountryCode = country?.Code ?? string.Empty;
        artist.CountryName = country?.English ?? string.Empty;
    }

    private async Task SaveTagsAsync(ArtistDto artist, string? typedTags)
    {
        List<string> tags = ParseTags(typedTags);

        if (new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase).SetEquals(artist.GetTags()))
            return;

        Result<bool> result = await mediator.Send(new UpdateArtistTagsRequest(artist.Id, tags));

        if (result.IsFailure)
        {
            logger.LogError("Failed to update the tags of artist {ArtistId}. Error: {Error}", artist.Id, result.Errors[0]);
            return;
        }

        artist.TagsAsString = string.Join(",", tags);
    }

    private static List<string> ParseTags(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
            return [];

        return
        [
            .. typed
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
        ];
    }

    private async Task<string?> ValidateGenreAsync(ArtistDto artist, string typedGenre)
    {
        if (typedGenre.Length > AlbumEditLimits.MaxNameLength)
            return Localize(ArtistGenreTextKeys.InvalidGenre);

        try
        {
            Result<ArtistGenreEditPreview> result = await mediator.Send(new GetArtistGenreEditPreviewRequest(artist.Id, typedGenre));

            if (!result.IsSuccess)
                return ArtistGenreTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);

            _validatedGenre = result.Value;

            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to check the new genre of artist {ArtistId}", artist.Id);

            return ArtistGenreTexts.ErrorMessage(null, Localize);
        }
    }

    private async Task<(bool Proceed, AlbumTagWriteOutcome? Outcome)> ApplyGenreAsync(ArtistDto artist, string typedGenre)
    {
        ArtistGenreEditPreview? preview = _validatedGenre is not null && string.Equals(_validatedGenre.NewGenre, typedGenre, StringComparison.OrdinalIgnoreCase)
            ? _validatedGenre
            : await LoadGenrePreviewAsync(artist, typedGenre);

        if (preview is null)
            return (true, null);

        GenreWriteSession session = new();
        AlbumTagWriteOutcome? outcome = await dialogService.ShowAlbumTagWriteAsync(ArtistGenreTexts.Prompt(preview, Localize), progress => TryWriteGenreAsync(artist.Id, typedGenre, session, progress));

        if (outcome?.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
            artist.GenreName = preview.NewGenre;

        return (outcome is null || outcome.State == EArtistRenameState.Completed, outcome);
    }

    private async Task<ArtistGenreEditPreview?> LoadGenrePreviewAsync(ArtistDto artist, string typedGenre)
    {
        string error;

        try
        {
            Result<ArtistGenreEditPreview> result = await mediator.Send(new GetArtistGenreEditPreviewRequest(artist.Id, typedGenre));

            if (result.IsSuccess)
                return result.Value;

            error = ArtistGenreTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare the genre change of artist {ArtistId}", artist.Id);
            error = ArtistGenreTexts.ErrorMessage(null, Localize);
        }

        await dialogService.ShowTextAsync(artist.Name, error);

        return null;
    }

    private async Task<AlbumTagWriteAttempt> TryWriteGenreAsync(long artistId, string genreName, GenreWriteSession session, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            AlbumTagWriteOutcome? partial = session.Partial;

            Result<AlbumTagWriteOutcome> result = partial is not null
                ? await mediator.Send(new ResumeArtistTagWriteRequest(artistId) { Progress = progress })
                : await mediator.Send(new EditArtistGenreRequest(artistId, genreName) { Progress = progress });

            if (!result.IsSuccess)
                return AlbumTagWriteAttempt.Failure(ArtistGenreTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

            AlbumTagWriteOutcome outcome = partial is null
                ? result.Value
                : partial with
                {
                    State = result.Value.State,
                    Blockers = result.Value.Blockers,
                    Failures = result.Value.Failures,
                    UpdatedArtistIds = [.. partial.UpdatedArtistIds.Union(result.Value.UpdatedArtistIds)],
                    DeletedAlbumIds = [.. partial.DeletedAlbumIds.Union(result.Value.DeletedAlbumIds)]
                };

            if (result.Value.State == EArtistRenameState.Partial)
                session.Partial = outcome;
            else if (result.Value.State == EArtistRenameState.Completed)
                session.Partial = null;

            return AlbumTagWriteAttempt.Success(outcome);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write the genre of artist {ArtistId}", artistId);

            return AlbumTagWriteAttempt.Failure(ArtistGenreTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<AlbumTagWriteAttempt> TryResumeGenreAsync(long artistId, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            Result<AlbumTagWriteOutcome> result = await mediator.Send(new ResumeArtistTagWriteRequest(artistId) { Progress = progress });

            return result.IsSuccess
                ? AlbumTagWriteAttempt.Success(result.Value)
                : AlbumTagWriteAttempt.Failure(ArtistGenreTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to resume the tag write of artist {ArtistId}", artistId);

            return AlbumTagWriteAttempt.Failure(ArtistGenreTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<string?> ValidateNameAsync(ArtistDto artist, string typedName)
    {
        ArtistNameChange change = ArtistRenameRules.Evaluate(artist.Name, typedName);

        if (change.Kind == ArtistNameChangeKind.Invalid)
            return Localize(ArtistRenameTextKeys.InvalidName);

        if (change.Kind == ArtistNameChangeKind.Unchanged)
            return null;

        try
        {
            Result<ArtistRenamePreview> result = await mediator.Send(new GetArtistRenamePreviewRequest(artist.Id, change.Name));

            if (!result.IsSuccess)
                return ArtistRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);

            _validatedPreview = result.Value;

            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to check the new name of artist {ArtistId}", artist.Id);

            return ArtistRenameTexts.ErrorMessage(null, Localize);
        }
    }

    private async Task<ArtistRenamePreview?> LoadPreviewAsync(ArtistDto artist, string newName)
    {
        string error;

        try
        {
            Result<ArtistRenamePreview> result = await mediator.Send(new GetArtistRenamePreviewRequest(artist.Id, newName));

            if (result.IsSuccess)
                return result.Value;

            error = ArtistRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare the rename of artist {ArtistId}", artist.Id);
            error = ArtistRenameTexts.ErrorMessage(null, Localize);
        }

        await dialogService.ShowTextAsync(artist.Name, error);

        return null;
    }

    private Task<ArtistRenameOutcome?> ShowRenameAsync(long artistId, ArtistRenamePreview preview, bool isResume)
    {
        return dialogService.ShowRenameArtistAsync(preview, progress => TryRenameAsync(artistId, preview.NewName, isResume, progress));
    }

    private async Task<ArtistRenameAttempt> TryRenameAsync(long artistId, string newName, bool isResume, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            Result<ArtistRenameOutcome> result = await mediator.Send(new RenameArtistRequest(artistId, newName) { Progress = progress });

            if (result.IsSuccess)
            {
                if (result.Value.State == EArtistRenameState.Completed)
                    _ = telemetryClient.CaptureEventAsync("Feature", isResume ? "ArtistRenameResumed" : "ArtistRenamed");

                return ArtistRenameAttempt.Success(result.Value);
            }

            return ArtistRenameAttempt.Failure(ArtistRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to rename artist {ArtistId}", artistId);

            return ArtistRenameAttempt.Failure(ArtistRenameTexts.ErrorMessage(null, Localize));
        }
    }

    private Task<ArtistMergeOutcome?> OfferMergeAsync(ArtistDto artist, ArtistRenameCollision collision)
    {
        if (collision.ArtistId <= 0 || !appOptions.WriteTagsEnabled)
            return Task.FromResult<ArtistMergeOutcome?>(null);

        ArtistMergeDialogRequest request = new(
            new ArtistMergeChoice(artist.Id, artist.Name),
            new ArtistMergeChoice(collision.ArtistId, collision.Name),
            false,
            ArtistMergeTexts.CollisionIntro(collision, Localize),
            KeepBiographyName: false);

        return dialogService.ShowMergeArtistsAsync(request, BuildMergeActions(artist.Id));
    }

    private ArtistMergeDialogActions BuildMergeActions(long displayedArtistId)
    {
        MergeSession session = new();

        return new ArtistMergeDialogActions(
            PreviewMergeAsync,
            (sourceId, targetId, progress) => TryMergeAsync(sourceId, targetId, session, progress),
            text => SearchArtistsAsync(session, displayedArtistId, text),
            PicturePath,
            OfficialNameAsync);
    }

    private string? PicturePath(string artistName)
    {
        try
        {
            return artistPictures.PictureExists(artistName) ? artistPictures.GetPictureFilePath(artistName) : null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to find the picture of artist {ArtistName}", artistName);

            return null;
        }
    }

    private async Task<string?> OfficialNameAsync(string musicBrainzId)
    {
        try
        {
            Result<string> result = await mediator.Send(new GetArtistOfficialNameRequest(musicBrainzId));

            return result.IsSuccess ? result.Value : null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get the official name of artist {MusicBrainzId}", musicBrainzId);

            return null;
        }
    }

    private async Task<ArtistMergePreviewAttempt> PreviewMergeAsync(long sourceId, long targetId)
    {
        try
        {
            Result<ArtistMergePreview> result = await mediator.Send(new GetArtistMergePreviewRequest(sourceId, targetId));

            if (result.IsSuccess)
                return ArtistMergePreviewAttempt.Success(result.Value);

            return ArtistMergePreviewAttempt.Failure(ArtistMergeTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to preview the merge of artist {SourceId} into {TargetId}", sourceId, targetId);

            return ArtistMergePreviewAttempt.Failure(ArtistMergeTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<ArtistMergeAttempt> TryMergeAsync(long sourceId, long targetId, MergeSession session, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            if (session.Partial is not null)
                return await TryResumeMergeAsync(session, progress);

            Result<ArtistMergeOutcome> result = await mediator.Send(new MergeArtistsRequest(sourceId, targetId) { Progress = progress });

            if (!result.IsSuccess)
                return ArtistMergeAttempt.Failure(ArtistMergeTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

            if (result.Value.State == EArtistRenameState.Partial)
                session.Partial = result.Value;

            _ = telemetryClient.CaptureEventAsync("Feature", "ArtistMerged");

            return ArtistMergeAttempt.Success(result.Value);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to merge artist {SourceId} into {TargetId}", sourceId, targetId);

            return ArtistMergeAttempt.Failure(ArtistMergeTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<ArtistMergeAttempt> TryResumeMergeAsync(MergeSession session, IProgress<ArtistRenameProgress> progress)
    {
        ArtistMergeOutcome partial = session.Partial!;

        Result<ArtistRenameOutcome> result = await mediator.Send(new RenameArtistRequest(partial.ArtistId, partial.Name) { Progress = progress });

        if (!result.IsSuccess)
            return ArtistMergeAttempt.Failure(ArtistRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

        ArtistRenameOutcome resumed = result.Value;

        ArtistMergeOutcome next = partial with
        {
            State = resumed.State,
            Blockers = resumed.Blockers,
            Failures = resumed.Failures,
            ChangedPlaylistIds = [.. partial.ChangedPlaylistIds.Union(resumed.ChangedPlaylistIds)]
        };

        if (resumed.State == EArtistRenameState.Completed)
            session.Partial = null;
        else if (resumed.State == EArtistRenameState.Partial)
            session.Partial = next;

        return ArtistMergeAttempt.Success(next);
    }

    private async Task<IReadOnlyList<ArtistMergeChoice>> SearchArtistsAsync(MergeSession session, long displayedArtistId, string text)
    {
        try
        {
            if (session.Artists is null)
            {
                IEnumerable<ArtistDto> all = await mediator.Send(new GetAllArtistsRequest());

                session.Artists = [.. all.Select(artist => new ArtistMergeChoice(artist.Id, artist.Name))];
            }

            string typed = text.Trim();

            return
            [
                .. session.Artists
                    .Where(artist => artist.Id != displayedArtistId && artist.Name.Contains(typed, StringComparison.CurrentCultureIgnoreCase))
                    .OrderBy(artist => artist.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Take(MaxSuggestions)
            ];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to search the artists to merge with artist {ArtistId}", displayedArtistId);

            return [];
        }
    }

    private string Localize(string key) => strings.GetString(key);

    private sealed class GenreWriteSession
    {
        public AlbumTagWriteOutcome? Partial { get; set; }
    }

    private sealed class MergeSession
    {
        public ArtistMergeOutcome? Partial { get; set; }

        public IReadOnlyList<ArtistMergeChoice>? Artists { get; set; }
    }

    /// <summary>Parses a year typed in the dialog; empty input clears the year, and input that is not a plausible year keeps <paramref name="existing"/>.</summary>
    private static int? ParseYear(string? value, int? existing)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        bool valid = int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int year)
            && year >= MinYear
            && year <= DateTime.UtcNow.Year + 1;

        return valid ? year : existing;
    }

    public async Task UpdateFavoriteAsync(ArtistDto artist, bool isFavorite)
    {
        Result<bool> result = await mediator.Send(new UpdateArtistFavoriteRequest(artist.Id, isFavorite));

        if (result.IsFailure)
        {
            logger.LogError("Failed to update the favorite flag of artist {ArtistId}. Error: {Error}", artist.Id, result.Errors[0]);
            return;
        }

        artist.IsFavorite = isFavorite;
    }

    public async Task<bool> OpenOfficialSiteAsync(ArtistDto artist)
    {
        try
        {
            string? url = artist.OfficialSiteUrl;
            if (url == null)
                url = artist.WikipediaUrl;

            if (string.IsNullOrWhiteSpace(url))
                return false;

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url.Trim();
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
            {
                logger.LogWarning("Invalid URL for artist {ArtistName}: {Url}", artist.Name, url);
                return false;
            }

            bool success = await Windows.System.Launcher.LaunchUriAsync(uri);
            if (!success)
            {
                logger.LogWarning("Unable to open URL {Url} for artist {ArtistName}", url, artist.Name);
            }

            return success;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while opening URL for artist {ArtistName}", artist.Name);
            return false;
        }
    }

    public Task UpdateTagsAsync(long id, IEnumerable<string> tags)
    {
        return mediator.Send(new UpdateArtistTagsRequest(id, tags));
    }

    public Task UpdatePictureDominantColorAsync(long id, long? colorValue)
    {
        return mediator.Send(new UpdateArtistPictureDominantColorRequest(id, colorValue));
    }
}