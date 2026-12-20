using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Tag;
using Rok.Domain.Entities;
using Rok.Domain.Enums;

namespace Rok.Application.Features.Artists.Genre;

/// <summary>
/// Changes the genre of an artist: checks the files of the tracks that carry the old genre, then updates the database in one
/// transaction that also records which files are still to write, then writes the files one by one.
/// A rescan during an incident reads the database values for the files still to write, so the genre never goes back.
/// The outcome reuses <see cref="AlbumTagWriteOutcome"/> with <see cref="AlbumTagWriteOutcome.AlbumId"/> set to 0.
/// Every database access stays on the caller context: the application shares a single SQLite connection.
/// </summary>
public class ArtistGenreEditService(
    IArtistRepository artistRepository,
    IGenreRepository genreRepository,
    ITrackRepository trackRepository,
    IArtistGenreEditRepository artistGenreEditRepository,
    IPendingTagWriteRepository pendingTagWriteRepository,
    TrackFileTagWriter fileWriter,
    IImport import,
    ILibraryWriteGate libraryWriteGate,
    IAppOptions appOptions,
    AlbumEditService albumEditService,
    ILogger<ArtistGenreEditService> logger)
{
    private const long NoAlbum = 0;

    /// <summary>
    /// Tells what a genre change would do, without changing anything.
    /// </summary>
    /// <param name="artistId">Id of the artist.</param>
    /// <param name="genreName">Genre name asked by the user.</param>
    /// <param name="cancellationToken">Token observed while checking the files.</param>
    /// <returns>The preview, or an error when the change cannot even be considered.</returns>
    public async Task<Result<ArtistGenreEditPreview>> PreviewAsync(long artistId, string genreName, CancellationToken cancellationToken)
    {
        Resolution resolution = await ResolveAsync(artistId, genreName);

        if (resolution.Error is not null)
            return Result<ArtistGenreEditPreview>.Fail(resolution.Error);

        Context context = resolution.Context!;
        Analysis analysis = await AnalyzeAsync(context, cancellationToken);

        return Result<ArtistGenreEditPreview>.Ok(new ArtistGenreEditPreview(
            artistId,
            context.Artist.GenreName,
            context.TargetGenreName,
            context.ExistingGenre is null,
            analysis.Writes.Count,
            context.MovedTracks.Count,
            context.KeptCount,
            analysis.Blockers));
    }

    /// <summary>
    /// Changes the genre of the artist, in the database and in the tags of the files of its tracks that carry the old genre.
    /// </summary>
    /// <param name="artistId">Id of the artist.</param>
    /// <param name="genreName">Genre name asked by the user.</param>
    /// <param name="progress">Receives the progress of the file writing.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The outcome, or an error when the change is refused before any check.</returns>
    public async Task<Result<AlbumTagWriteOutcome>> EditAsync(long artistId, string genreName, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        IDisposable? lease = null;

        try
        {
            if (import.UpdateInProgress || !libraryWriteGate.TryEnter(out lease))
                return Result<AlbumTagWriteOutcome>.Ok(Busy());

            Resolution resolution = await ResolveAsync(artistId, genreName);

            if (resolution.Error is not null)
                return Result<AlbumTagWriteOutcome>.Fail(resolution.Error);

            Context context = resolution.Context!;
            Analysis analysis = await AnalyzeAsync(context, cancellationToken);

            if (analysis.Blockers.Count > 0)
                return Result<AlbumTagWriteOutcome>.Ok(new AlbumTagWriteOutcome(EArtistRenameState.Blocked, NoAlbum, analysis.Blockers, [], [], []));

            return Result<AlbumTagWriteOutcome>.Ok(await ApplyAsync(context, analysis, progress, cancellationToken));
        }
        finally
        {
            lease?.Dispose();
        }
    }

    /// <summary>
    /// Writes again, from the database values, the files of the albums of an artist that an earlier genre change left half done.
    /// The write gate is not held here: each album resume takes it itself.
    /// </summary>
    /// <param name="artistId">Id of the artist.</param>
    /// <param name="progress">Receives the progress of the file writing, album by album.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The outcome with the worst state of the albums, or the first error met.</returns>
    public async Task<Result<AlbumTagWriteOutcome>> ResumeAsync(long artistId, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        if (!appOptions.WriteTagsEnabled)
            return Result<AlbumTagWriteOutcome>.Fail(new OperationError("artist.genre.disabled", "Writing tags is turned off."));

        await pendingTagWriteRepository.DeleteOrphansAsync(cancellationToken);

        IReadOnlyList<long> albumIds = await pendingTagWriteRepository.GetAlbumIdsByArtistAsync(artistId, cancellationToken);
        EArtistRenameState state = EArtistRenameState.Completed;
        List<ArtistRenameBlocker> blockers = [];
        List<ArtistRenameFailure> failures = [];
        List<long> artistIds = [artistId];

        foreach (long albumId in albumIds)
        {
            Result<AlbumTagWriteOutcome> result = await albumEditService.ResumeAsync(albumId, progress, cancellationToken);

            if (result.IsFailure)
                return result;

            AlbumTagWriteOutcome outcome = result.Value;

            state = Worst(state, outcome.State);
            blockers.AddRange(outcome.Blockers);
            failures.AddRange(outcome.Failures);
            artistIds.AddRange(outcome.UpdatedArtistIds);
        }

        return Result<AlbumTagWriteOutcome>.Ok(new AlbumTagWriteOutcome(state, NoAlbum, blockers, failures, artistIds.Distinct().ToList(), []));
    }

    private static EArtistRenameState Worst(EArtistRenameState left, EArtistRenameState right)
    {
        return Severity(right) > Severity(left) ? right : left;
    }

    private static int Severity(EArtistRenameState state)
    {
        return state switch
        {
            EArtistRenameState.Failed => 3,
            EArtistRenameState.Blocked => 2,
            EArtistRenameState.Partial => 1,
            _ => 0
        };
    }

    private async Task<AlbumTagWriteOutcome> ApplyAsync(Context context, Analysis analysis, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        ArtistEntity artist = context.Artist;

        ArtistGenreDbChange change = new(
            artist.Id,
            artist.GenreId,
            context.ExistingGenre?.Id,
            context.ExistingGenre is null ? context.TargetGenreName : null,
            analysis.Writes.Select(t => new PendingTagWrite(t.Id, ETagWriteFields.Genre)).ToList());

        try
        {
            await artistGenreEditRepository.ApplyAsync(change, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The database update of the genre change of artist id {Id} failed and was rolled back.", artist.Id);

            return new AlbumTagWriteOutcome(EArtistRenameState.Failed, NoAlbum, [], [], [], []);
        }

        List<long> unsaved = [];
        TagChanges changes = new() { Genre = context.TargetGenreName };
        List<PlannedFileWrite> toWrite = analysis.Writes.Select(t => new PlannedFileWrite(t, changes)).ToList();
        Dictionary<long, TrackEntity> tracks = analysis.Writes.ToDictionary(t => t.Id);

        List<ArtistRenameFailure> failures = await fileWriter.WriteAsync(
            toWrite,
            (id, date, size) => CompleteTrackAsync(tracks[id], date, size, unsaved),
            progress,
            cancellationToken);

        failures.AddRange(analysis.Writes
            .Where(t => unsaved.Contains(t.Id))
            .Select(t => new ArtistRenameFailure(t.MusicFile, ETagWriteReason.IoError)));

        EArtistRenameState state = failures.Count == 0 ? EArtistRenameState.Completed : EArtistRenameState.Partial;

        return new AlbumTagWriteOutcome(state, NoAlbum, [], failures, [artist.Id], []);
    }

    private async Task CompleteTrackAsync(TrackEntity track, DateTimeOffset? fileDate, long? size, List<long> unsaved)
    {
        try
        {
            await pendingTagWriteRepository.CompleteAsync(track.Id, fileDate?.DateTime ?? track.FileDate, size ?? track.Size);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Genre written in the file of track id {Id} but its pending write could not be cleared.", track.Id);

            unsaved.Add(track.Id);
        }
    }

    private static AlbumTagWriteOutcome Busy()
    {
        ArtistRenameBlocker busy = new(string.Empty, EArtistRenameBlock.ImportInProgress, null);

        return new AlbumTagWriteOutcome(EArtistRenameState.Blocked, NoAlbum, [busy], [], [], []);
    }

    private async Task<Resolution> ResolveAsync(long artistId, string requestedGenre)
    {
        if (!appOptions.WriteTagsEnabled)
            return Resolution.Fail(new OperationError("artist.genre.disabled", "Writing tags is turned off."));

        ArtistEntity? artist = await artistRepository.GetByIdAsync(artistId);

        if (artist is null)
            return Resolution.Fail(NotFoundError.ForEntity("Artist", artistId));

        if (await pendingTagWriteRepository.CountByArtistAsync(artistId) > 0)
            return Resolution.Fail(new OperationError("artist.genre.pending", "Some files of the artist are still waiting for a write: resume it first."));

        if (!string.IsNullOrEmpty(artist.RenamePendingFrom))
            return Resolution.Fail(new OperationError("artist.genre.rename_pending", "The artist has a rename still pending."));

        string genreInput = AlbumNameRules.Normalize(requestedGenre);

        if (ArtistNameRules.HasSameKey(artist.GenreName, genreInput))
            return Resolution.Fail(new OperationError("artist.genre.unchanged", "The artist already carries this genre."));

        GenreEntity? existingGenre = (await genreRepository.GetAllAsync()).FirstOrDefault(g => ArtistNameRules.HasSameKey(g.Name, genreInput));
        string targetGenreName = existingGenre?.Name ?? genreInput;
        List<TrackEntity> artistTracks = (await trackRepository.GetByArtistIdAsync(artistId)).ToList();
        List<TrackEntity> moved = artistTracks.Where(t => t.GenreId == artist.GenreId).ToList();

        if (existingGenre is null && moved.Count == 0)
            return Resolution.Fail(new OperationError("artist.genre.unused", "No track carries the artist genre: the new genre would be removed by the next library cleaning."));

        return Resolution.Ok(new Context(artist, targetGenreName, existingGenre, moved, artistTracks.Count - moved.Count));
    }

    private async Task<Analysis> AnalyzeAsync(Context context, CancellationToken cancellationToken)
    {
        List<ArtistRenameBlocker> blockers = [];

        if (import.UpdateInProgress)
            blockers.Add(new ArtistRenameBlocker(string.Empty, EArtistRenameBlock.ImportInProgress, null));

        TrackFileAnalysis files = await fileWriter.AnalyzeAsync(context.MovedTracks, [], cancellationToken);

        blockers.AddRange(files.Blockers);

        List<TrackEntity> writes = files.Files
            .Where(f => f.Check.Current is null || !ArtistNameRules.HasSameKey(f.Check.Current.Genre, context.TargetGenreName))
            .Select(f => f.Track)
            .ToList();

        return new Analysis(writes, blockers);
    }

    private sealed record Context(ArtistEntity Artist, string TargetGenreName, GenreEntity? ExistingGenre, IReadOnlyList<TrackEntity> MovedTracks, int KeptCount);

    private sealed record Analysis(IReadOnlyList<TrackEntity> Writes, IReadOnlyList<ArtistRenameBlocker> Blockers);

    private readonly record struct Resolution(Context? Context, Error? Error)
    {
        public static Resolution Ok(Context context) => new(context, null);

        public static Resolution Fail(Error error) => new(null, error);
    }
}