using Rok.Application.Dto;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Genres.Requests;
using Rok.Shared.Enums;

namespace Rok.ViewModels.Genre.Services;

/// <summary>Edits a genre: its favorite flag, its name, its merge with another genre and the finish of an interrupted write.</summary>
public class GenreEditService(IMediator mediator, IDialogService dialogService, IAppOptions appOptions, IStringResourceProvider strings, IMessenger messenger, ITelemetryClient telemetryClient, ILogger<GenreEditService> logger)
{
    private GenreRenamePreview? _validatedPreview;
    private IReadOnlyList<GenreDto> _genres = [];

    /// <summary>Gets whether renaming and merging are available: they rewrite the tags of the files.</summary>
    public bool CanEdit => appOptions.WriteTagsEnabled;

    /// <summary>Saves the favorite flag of a genre.</summary>
    /// <param name="genre">The genre; its flag is updated when the save succeeds.</param>
    /// <param name="isFavorite">The new value of the flag.</param>
    public async Task UpdateFavoriteAsync(GenreDto genre, bool isFavorite)
    {
        Result<bool> result = await mediator.Send(new UpdateGenreFavoriteRequest(genre.Id, isFavorite));

        if (result.IsFailure)
            return;

        genre.IsFavorite = isFavorite;
    }

    /// <summary>Gets whether some files of the genre still wait for a write left half done.</summary>
    /// <param name="genreId">Id of the genre.</param>
    /// <returns><see langword="true"/> when a write is pending; <see langword="false"/> when none is or the check failed.</returns>
    public async Task<bool> HasPendingTagWriteAsync(long genreId)
    {
        try
        {
            Result<bool> result = await mediator.Send(new GetGenrePendingTagWriteRequest(genreId));

            return result.IsSuccess && result.Value;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to check the pending tag write of genre {GenreId}", genreId);

            return false;
        }
    }

    /// <summary>Finishes a write that was interrupted, after the user confirmed it in the write dialog.</summary>
    /// <param name="genre">The genre whose files still wait for a write.</param>
    /// <returns>What the resume changed; <see langword="null"/> when nothing was written.</returns>
    public async Task<GenreEditResult?> ResumeTagWriteAsync(GenreDto genre)
    {
        if (!CanEdit)
            return null;

        WriteSession session = new();

        return await RunAsync(GenreRenameTexts.ResumePrompt(Localize), EGenreEditKind.Resumed, genre.Id, genre.TrackCount, session, progress => TryResumeAsync(genre.Id, session, progress));
    }

    /// <summary>Asks for the new name of the genre, then renames it; merges it into the genre that already carries the name.</summary>
    /// <param name="genre">The displayed genre.</param>
    /// <returns>What the rename or the merge changed; <see langword="null"/> when nothing was written.</returns>
    public async Task<GenreEditResult?> RenameAsync(GenreDto genre)
    {
        if (!await EnsureEditableAsync(genre))
            return null;

        await LoadGenresAsync();

        _validatedPreview = null;

        string? typed = await dialogService.ShowRenameGenreAsync(genre.Name, text => CollisionHint(genre.Id, text), text => ValidateNameAsync(genre, text));

        if (typed is null)
            return null;

        string newName = GenreNameRules.Normalize(typed);

        GenreRenamePreview? preview = _validatedPreview is not null && _validatedPreview.NewName == newName
            ? _validatedPreview
            : await LoadRenamePreviewAsync(genre, newName);

        if (preview is null)
            return null;

        if (preview.Collision is not null)
            return await MergeIntoAsync(genre, preview.Collision.GenreId, GenreMergeTexts.CollisionIntro(preview.Collision, genre.Name, Localize));

        WriteSession session = new();

        return await RunAsync(GenreRenameTexts.Prompt(preview, Localize), EGenreEditKind.Renamed, genre.Id, preview.TrackCount, session, progress => TryRenameAsync(genre.Id, preview.NewName, session, progress));
    }

    /// <summary>Asks which genre the displayed genre is merged into, then merges it.</summary>
    /// <param name="genre">The displayed genre; it disappears.</param>
    /// <returns>What the merge changed; <see langword="null"/> when nothing was written.</returns>
    public async Task<GenreEditResult?> MergeWithAsync(GenreDto genre)
    {
        if (!await EnsureEditableAsync(genre))
            return null;

        await LoadGenresAsync();

        IReadOnlyList<GenreMergeChoice> candidates =
        [
            .. _genres
                .Where(other => other.Id != genre.Id)
                .OrderBy(other => other.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(other => new GenreMergeChoice(other.Id, other.Name))
        ];

        GenreMergeChoice? target = await dialogService.ShowMergeGenreAsync(candidates);

        if (target is null)
            return null;

        return await MergeIntoAsync(genre, target.Id, null);
    }

    private async Task<GenreEditResult?> MergeIntoAsync(GenreDto genre, long targetId, string? intro)
    {
        GenreMergePreview? preview = await LoadMergePreviewAsync(genre, targetId);

        if (preview is null)
            return null;

        WriteSession session = new();

        return await RunAsync(GenreMergeTexts.Prompt(preview, intro, Localize), EGenreEditKind.Merged, preview.TargetId, preview.TrackCount, session, progress => TryMergeAsync(preview.SourceId, preview.TargetId, session, progress));
    }

    private async Task<GenreEditResult?> RunAsync(AlbumTagWritePrompt prompt, EGenreEditKind kind, long genreId, int trackCount, WriteSession session, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>> writeAsync)
    {
        AlbumTagWriteOutcome? outcome = await dialogService.ShowAlbumTagWriteAsync(prompt, writeAsync);

        if (outcome?.State is not (EArtistRenameState.Completed or EArtistRenameState.Partial))
            return null;

        Publish(kind, trackCount, session.ChangedPlaylistIds);

        return new GenreEditResult(kind, outcome, genreId);
    }

    private void Publish(EGenreEditKind kind, int trackCount, IEnumerable<long> changedPlaylistIds)
    {
        messenger.Send(new LibraryRefreshMessage
        {
            ProcessState = LibraryRefreshMessage.EState.Unchanged,
            Statistics = new ImportStatisticsDto
            {
                TracksUpdated = trackCount,
                GenresDeleted = kind == EGenreEditKind.Merged ? 1 : 0
            }
        });

        foreach (long playlistId in changedPlaylistIds)
            messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));
    }

    private async Task<bool> EnsureEditableAsync(GenreDto genre)
    {
        if (CanEdit)
            return true;

        await dialogService.ShowTextAsync(genre.Name, Localize(GenreEditTextKeys.Disabled));

        return false;
    }

    private async Task LoadGenresAsync()
    {
        try
        {
            IEnumerable<GenreDto> genres = await mediator.Send(new GetAllGenresRequest());

            _genres = [.. genres];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load the genres to suggest");

            _genres = [];
        }
    }

    private string? CollisionHint(long genreId, string typedName)
    {
        string name = GenreNameRules.Normalize(typedName);

        if (name.Length == 0)
            return null;

        GenreDto? other = GenreNameRules.FindCollision(_genres, genreId, name);

        return other is null
            ? null
            : GenreRenameTexts.CollisionHint(new GenreRenameCollision(other.Id, other.Name, other.TrackCount), Localize);
    }

    private async Task<string?> ValidateNameAsync(GenreDto genre, string typedName)
    {
        string name = GenreNameRules.Normalize(typedName);

        if (name.Length == 0 || name.Length > GenreRenameLimits.MaxNameLength)
            return Localize(GenreEditTextKeys.InvalidName);

        if (GenreNameRules.IsSameName(genre.Name, name))
            return GenreRenameTexts.ErrorMessage("genre.rename.unchanged", Localize);

        try
        {
            Result<GenreRenamePreview> result = await mediator.Send(new GetGenreRenamePreviewRequest(genre.Id, name));

            if (!result.IsSuccess)
                return GenreRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);

            _validatedPreview = result.Value;

            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to check the new name of genre {GenreId}", genre.Id);

            return GenreRenameTexts.ErrorMessage(null, Localize);
        }
    }

    private async Task<GenreRenamePreview?> LoadRenamePreviewAsync(GenreDto genre, string newName)
    {
        string error;

        try
        {
            Result<GenreRenamePreview> result = await mediator.Send(new GetGenreRenamePreviewRequest(genre.Id, newName));

            if (result.IsSuccess)
                return result.Value;

            error = GenreRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare the rename of genre {GenreId}", genre.Id);
            error = GenreRenameTexts.ErrorMessage(null, Localize);
        }

        await dialogService.ShowTextAsync(genre.Name, error);

        return null;
    }

    private async Task<GenreMergePreview?> LoadMergePreviewAsync(GenreDto genre, long targetId)
    {
        string error;

        try
        {
            Result<GenreMergePreview> result = await mediator.Send(new GetGenreMergePreviewRequest(genre.Id, targetId));

            if (result.IsSuccess)
                return result.Value;

            error = GenreMergeTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare the merge of genre {SourceId} into {TargetId}", genre.Id, targetId);
            error = GenreMergeTexts.ErrorMessage(null, Localize);
        }

        await dialogService.ShowTextAsync(genre.Name, error);

        return null;
    }

    private async Task<AlbumTagWriteAttempt> TryRenameAsync(long genreId, string newName, WriteSession session, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            if (session.Interrupted)
                return await TryResumeAsync(genreId, session, progress);

            Result<GenreRenameOutcome> result = await mediator.Send(new RenameGenreRequest(genreId, newName) { Progress = progress });

            if (!result.IsSuccess)
                return AlbumTagWriteAttempt.Failure(GenreRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

            session.Record(result.Value.Write, result.Value.ChangedPlaylistIds);

            if (result.Value.Write.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
                _ = telemetryClient.CaptureEventAsync("Feature", "GenreRenamed");

            return AlbumTagWriteAttempt.Success(result.Value.Write);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to rename genre {GenreId}", genreId);

            return AlbumTagWriteAttempt.Failure(GenreRenameTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<AlbumTagWriteAttempt> TryMergeAsync(long sourceId, long targetId, WriteSession session, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            if (session.Interrupted)
                return await TryResumeAsync(targetId, session, progress);

            Result<GenreMergeOutcome> result = await mediator.Send(new MergeGenresRequest(sourceId, targetId) { Progress = progress });

            if (!result.IsSuccess)
                return AlbumTagWriteAttempt.Failure(GenreMergeTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

            session.Record(result.Value.Write, result.Value.ChangedPlaylistIds);

            if (result.Value.Write.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
                _ = telemetryClient.CaptureEventAsync("Feature", "GenreMerged");

            return AlbumTagWriteAttempt.Success(result.Value.Write);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to merge genre {SourceId} into {TargetId}", sourceId, targetId);

            return AlbumTagWriteAttempt.Failure(GenreMergeTexts.ErrorMessage(null, Localize));
        }
    }

    private async Task<AlbumTagWriteAttempt> TryResumeAsync(long genreId, WriteSession session, IProgress<ArtistRenameProgress> progress)
    {
        try
        {
            Result<AlbumTagWriteOutcome> result = await mediator.Send(new ResumeGenreTagWriteRequest(genreId) { Progress = progress });

            if (!result.IsSuccess)
                return AlbumTagWriteAttempt.Failure(GenreRenameTexts.ErrorMessage(result.Errors.FirstOrDefault()?.Code, Localize));

            session.Record(result.Value, []);

            return AlbumTagWriteAttempt.Success(result.Value);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to resume the tag write of genre {GenreId}", genreId);

            return AlbumTagWriteAttempt.Failure(GenreRenameTexts.ErrorMessage(null, Localize));
        }
    }

    private string Localize(string key) => strings.GetString(key);

    private sealed class WriteSession
    {
        public bool Interrupted { get; private set; }

        public HashSet<long> ChangedPlaylistIds { get; } = [];

        public void Record(AlbumTagWriteOutcome write, IEnumerable<long> changedPlaylistIds)
        {
            Interrupted = write.State == EArtistRenameState.Partial;
            ChangedPlaylistIds.UnionWith(changedPlaylistIds);
        }
    }
}