using System.Text.Json;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Mapping;
using Rok.Application.Tag;
using Rok.Domain.Entities;
using Rok.Domain.Enums;
using Rok.Shared.Extensions;

namespace Rok.Application.Features.Genres.Rename;

/// <summary>
/// Renames a genre: checks the files of its tracks, then updates the database in one transaction that also records which files
/// are still to write, then writes the new name in the tags one by one.
/// A rescan during an incident reads the database values for the files still to write, so the old name never comes back.
/// The outcome reuses <see cref="AlbumTagWriteOutcome"/> with <see cref="AlbumTagWriteOutcome.AlbumId"/> set to 0.
/// Every database access stays on the caller context: the application shares a single SQLite connection.
/// </summary>
public class GenreRenameService(
    IGenreRepository genreRepository,
    ITrackRepository trackRepository,
    IPlaylistHeaderRepository playlistHeaderRepository,
    IGenreRenameRepository genreRenameRepository,
    IPendingTagWriteRepository pendingTagWriteRepository,
    TrackFileTagWriter fileWriter,
    IImport import,
    ILibraryWriteGate libraryWriteGate,
    IAppOptions appOptions,
    ILogger<GenreRenameService> logger)
{
    private const long NoAlbum = 0;

    /// <summary>
    /// Tells what a rename would do, without changing anything.
    /// </summary>
    /// <param name="genreId">Id of the genre.</param>
    /// <param name="newName">Name asked by the user.</param>
    /// <param name="cancellationToken">Token observed while checking the files.</param>
    /// <returns>The preview, or an error when the rename cannot even be considered.</returns>
    public async Task<Result<GenreRenamePreview>> PreviewAsync(long genreId, string newName, CancellationToken cancellationToken)
    {
        Resolution resolution = await ResolveAsync(genreId, newName);

        if (resolution.Error is not null)
            return Result<GenreRenamePreview>.Fail(resolution.Error);

        Context context = resolution.Context!;

        if (context.Collision is not null)
            return Result<GenreRenamePreview>.Ok(new GenreRenamePreview(genreId, context.OldName, context.NewName, 0, 0, context.Tracks.Count, [], ToCollision(context.Collision)));

        Analysis analysis = await AnalyzeAsync(context, cancellationToken);

        return Result<GenreRenamePreview>.Ok(new GenreRenamePreview(
            genreId,
            context.OldName,
            context.NewName,
            analysis.Writes.Count,
            analysis.Writes.Where(t => t.AlbumId is not null).Select(t => t.AlbumId).Distinct().Count(),
            context.Tracks.Count,
            analysis.Blockers,
            null));
    }

    /// <summary>
    /// Renames the genre, in the database and in the tags of the files that carry the old name.
    /// </summary>
    /// <param name="genreId">Id of the genre.</param>
    /// <param name="newName">Name asked by the user.</param>
    /// <param name="progress">Receives the progress of the file writing.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The outcome, or an error when the rename is refused before any check.</returns>
    public async Task<Result<GenreRenameOutcome>> RenameAsync(long genreId, string newName, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        IDisposable? lease = null;

        try
        {
            if (import.UpdateInProgress || !libraryWriteGate.TryEnter(out lease))
                return Result<GenreRenameOutcome>.Ok(Busy());

            Resolution resolution = await ResolveAsync(genreId, newName);

            if (resolution.Error is not null)
                return Result<GenreRenameOutcome>.Fail(resolution.Error);

            Context context = resolution.Context!;

            if (context.Collision is not null)
                return Result<GenreRenameOutcome>.Fail(new ConflictError("genre.rename.collision", $"A genre named '{context.Collision.Name}' already exists."));

            Analysis analysis = await AnalyzeAsync(context, cancellationToken);

            if (analysis.Blockers.Count > 0)
                return Result<GenreRenameOutcome>.Ok(Outcome(EArtistRenameState.Blocked, analysis.Blockers, [], []));

            return Result<GenreRenameOutcome>.Ok(await ApplyAsync(context, analysis, progress, cancellationToken));
        }
        finally
        {
            lease?.Dispose();
        }
    }

    private async Task<GenreRenameOutcome> ApplyAsync(Context context, Analysis analysis, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        List<long> changedPlaylistIds;

        try
        {
            (GenreRenameDbChange change, changedPlaylistIds) = await BuildDbChangeAsync(context, analysis);

            await genreRenameRepository.ApplyAsync(change, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The database update of the rename of genre id {Id} failed and was rolled back.", context.Genre.Id);

            return Outcome(EArtistRenameState.Failed, [], [], []);
        }

        List<long> unsaved = [];
        TagChanges changes = new() { Genre = context.NewName };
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

        return Outcome(state, [], failures, changedPlaylistIds);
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

    private async Task<(GenreRenameDbChange Change, List<long> ChangedPlaylistIds)> BuildDbChangeAsync(Context context, Analysis analysis)
    {
        List<PlaylistCriteriaChange> criteria = [];
        List<long> changedPlaylistIds = [];

        foreach (PlaylistHeaderEntity playlist in await playlistHeaderRepository.GetAllAsync())
        {
            string? json = RewriteCriteria(playlist, context);

            if (json is null)
                continue;

            criteria.Add(new PlaylistCriteriaChange(playlist.Id, json));
            changedPlaylistIds.Add(playlist.Id);
        }

        List<PendingTagWrite> pending = analysis.Writes.Select(t => new PendingTagWrite(t.Id, ETagWriteFields.Genre)).ToList();

        return (new GenreRenameDbChange(context.Genre.Id, context.NewName, criteria, pending), changedPlaylistIds);
    }

    private string? RewriteCriteria(PlaylistHeaderEntity playlist, Context context)
    {
        if (playlist.Type != 0 || string.IsNullOrWhiteSpace(playlist.GroupsJson))
            return null;

        try
        {
            List<PlaylistGroupDto>? groups = JsonSerializer.Deserialize<List<PlaylistGroupDto>>(playlist.GroupsJson);

            if (groups is null || !SmartPlaylistGenreRewrite.Apply(groups, context.OldName, context.NewName))
                return null;

            return JsonSerializer.Serialize(groups);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "The criteria of playlist id {Id} are not readable, they are left untouched.", playlist.Id);

            return null;
        }
    }

    private async Task<Resolution> ResolveAsync(long genreId, string requestedName)
    {
        if (!appOptions.WriteTagsEnabled)
            return Resolution.Fail(new OperationError("genre.rename.disabled", "Writing tags is turned off."));

        List<GenreDto> genres = (await genreRepository.GetAllAsync()).Select(GenreDtoMapping.Map).ToList();
        GenreDto? genre = genres.FirstOrDefault(g => g.Id == genreId);

        if (genre is null)
            return Resolution.Fail(NotFoundError.ForEntity("Genre", genreId));

        string name = GenreNameRules.Normalize(requestedName);

        if (name.Length == 0)
            return Resolution.Fail(new OperationError("genre.rename.invalid_name", "The genre name must not be blank."));

        if (GenreNameRules.IsSameName(name, genre.Name))
            return Resolution.Fail(new OperationError("genre.rename.unchanged", "The genre already carries this name."));

        if (await pendingTagWriteRepository.CountByGenreAsync([genreId]) > 0)
            return Resolution.Fail(new OperationError("genre.rename.pending", "Some files of the genre are still waiting for a write: resume it first."));

        GenreDto? collision = GenreNameRules.FindCollision(genres, genreId, name);
        List<TrackEntity> tracks = (await trackRepository.GetByGenreIdAsync(genreId)).ToList();

        return Resolution.Ok(new Context(genre, genre.Name, name, collision, tracks));
    }

    private async Task<Analysis> AnalyzeAsync(Context context, CancellationToken cancellationToken)
    {
        List<ArtistRenameBlocker> blockers = [];

        if (import.UpdateInProgress)
            blockers.Add(new ArtistRenameBlocker(string.Empty, EArtistRenameBlock.ImportInProgress, null));

        TrackFileAnalysis files = await fileWriter.AnalyzeAsync(context.Tracks, [], cancellationToken);

        blockers.AddRange(files.Blockers);

        string oldKey = context.OldName.ToIndexKey();

        List<TrackEntity> writes = files.Files
            .Where(f => f.Check.Current is null || (f.Check.Current.Genre.ToIndexKey() == oldKey && !GenreNameRules.IsSameName(f.Check.Current.Genre, context.NewName)))
            .Select(f => f.Track)
            .ToList();

        return new Analysis(writes, blockers);
    }

    private static GenreRenameCollision ToCollision(GenreDto genre)
    {
        return new GenreRenameCollision(genre.Id, genre.Name, genre.TrackCount);
    }

    private static GenreRenameOutcome Busy()
    {
        ArtistRenameBlocker busy = new(string.Empty, EArtistRenameBlock.ImportInProgress, null);

        return Outcome(EArtistRenameState.Blocked, [busy], [], []);
    }

    private static GenreRenameOutcome Outcome(EArtistRenameState state, IReadOnlyList<ArtistRenameBlocker> blockers, IReadOnlyList<ArtistRenameFailure> failures, IReadOnlyList<long> changedPlaylistIds)
    {
        return new GenreRenameOutcome(new AlbumTagWriteOutcome(state, NoAlbum, blockers, failures, [], []), changedPlaylistIds);
    }

    private sealed record Context(GenreDto Genre, string OldName, string NewName, GenreDto? Collision, IReadOnlyList<TrackEntity> Tracks);

    private sealed record Analysis(IReadOnlyList<TrackEntity> Writes, IReadOnlyList<ArtistRenameBlocker> Blockers);

    private readonly record struct Resolution(Context? Context, Error? Error)
    {
        public static Resolution Ok(Context context) => new(context, null);

        public static Resolution Fail(Error error) => new(null, error);
    }
}