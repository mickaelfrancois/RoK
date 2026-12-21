using System.Text.Json;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Mapping;
using Rok.Application.Tag;
using Rok.Domain.Entities;
using Rok.Domain.Enums;
using Rok.Shared.Extensions;

namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// Merges a genre into another one: checks the files of its tracks, then updates the database in one transaction that also
/// records which files are still to write, then remaps the saved genre filters, then writes the kept genre name in the tags one by one.
/// A rescan during an incident reads the database values for the files still to write, so the merged genre never comes back.
/// The outcome reuses <see cref="AlbumTagWriteOutcome"/> with <see cref="AlbumTagWriteOutcome.AlbumId"/> set to 0.
/// Every database access stays on the caller context: the application shares a single SQLite connection.
/// </summary>
public class GenreMergeService(
    IGenreRepository genreRepository,
    ITrackRepository trackRepository,
    IPlaylistHeaderRepository playlistHeaderRepository,
    IGenreMergeRepository genreMergeRepository,
    IPendingTagWriteRepository pendingTagWriteRepository,
    TrackFileTagWriter fileWriter,
    IImport import,
    ILibraryWriteGate libraryWriteGate,
    IAppOptions appOptions,
    ISettingsFile settingsFile,
    ILogger<GenreMergeService> logger)
{
    private const long NoAlbum = 0;

    /// <summary>
    /// Tells what a merge would do, without changing anything.
    /// </summary>
    /// <param name="sourceId">Id of the genre that disappears.</param>
    /// <param name="targetId">Id of the genre that stays.</param>
    /// <param name="cancellationToken">Token observed while checking the files.</param>
    /// <returns>The preview, or an error when the merge cannot even be considered.</returns>
    public async Task<Result<GenreMergePreview>> PreviewAsync(long sourceId, long targetId, CancellationToken cancellationToken)
    {
        Resolution resolution = await ResolveAsync(sourceId, targetId);

        if (resolution.Error is not null)
            return Result<GenreMergePreview>.Fail(resolution.Error);

        Context context = resolution.Context!;
        Analysis analysis = await AnalyzeAsync(context, cancellationToken);
        int playlistCount = BuildPlan(context).Impacts.Count;

        return Result<GenreMergePreview>.Ok(new GenreMergePreview(
            context.Source.Id,
            context.Source.Name,
            context.Target.Id,
            context.Target.Name,
            analysis.Writes.Count,
            context.Tracks.Count,
            context.Tracks.Where(t => t.AlbumId is not null).Select(t => t.AlbumId).Distinct().Count(),
            context.Source.ArtistCount,
            playlistCount,
            analysis.Blockers));
    }

    /// <summary>
    /// Merges the genre <paramref name="sourceId"/> into <paramref name="targetId"/>, in the database and in the tags of the files that carry the merged genre.
    /// </summary>
    /// <param name="sourceId">Id of the genre that disappears.</param>
    /// <param name="targetId">Id of the genre that stays.</param>
    /// <param name="progress">Receives the progress of the file writing.</param>
    /// <param name="cancellationToken">Token observed while checking and between two files.</param>
    /// <returns>The outcome, or an error when the merge is refused before any check.</returns>
    public async Task<Result<GenreMergeOutcome>> MergeAsync(long sourceId, long targetId, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        IDisposable? lease = null;

        try
        {
            if (import.UpdateInProgress || !libraryWriteGate.TryEnter(out lease))
                return Result<GenreMergeOutcome>.Ok(Busy(targetId));

            Resolution resolution = await ResolveAsync(sourceId, targetId);

            if (resolution.Error is not null)
                return Result<GenreMergeOutcome>.Fail(resolution.Error);

            Context context = resolution.Context!;
            Analysis analysis = await AnalyzeAsync(context, cancellationToken);

            if (analysis.Blockers.Count > 0)
                return Result<GenreMergeOutcome>.Ok(Outcome(EArtistRenameState.Blocked, targetId, analysis.Blockers, [], []));

            return Result<GenreMergeOutcome>.Ok(await ApplyAsync(context, analysis, progress, cancellationToken));
        }
        finally
        {
            lease?.Dispose();
        }
    }

    private async Task<GenreMergeOutcome> ApplyAsync(Context context, Analysis analysis, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        Plan plan;

        try
        {
            plan = BuildPlan(context);

            List<PendingTagWrite> pending = analysis.Writes.Select(t => new PendingTagWrite(t.Id, ETagWriteFields.Genre)).ToList();

            await genreMergeRepository.ApplyAsync(new GenreMergeDbChange(context.Source.Id, context.Target.Id, plan.Criteria, pending), cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The database update of the merge of genre id {Source} into id {Target} failed and was rolled back.", context.Source.Id, context.Target.Id);

            return Outcome(EArtistRenameState.Failed, context.Target.Id, [], [], []);
        }

        await RemapSavedFiltersAsync(context);

        List<long> unsaved = [];
        TagChanges changes = new() { Genre = context.Target.Name };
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

        return Outcome(state, context.Target.Id, [], failures, plan.ChangedPlaylistIds);
    }

    private async Task RemapSavedFiltersAsync(Context context)
    {
        try
        {
            bool albums = GenreFilterRemap.Apply(appOptions.AlbumsFilterByGenresId, context.Source.Id, context.Target.Id);
            bool artists = GenreFilterRemap.Apply(appOptions.ArtistsFilterByGenresId, context.Source.Id, context.Target.Id);
            bool tracks = GenreFilterRemap.Apply(appOptions.TracksFilterByGenresId, context.Source.Id, context.Target.Id);

            if (albums || artists || tracks)
                await settingsFile.SaveAsync(appOptions);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The saved genre filters could not be remapped after the merge of genre id {Source} into id {Target}.", context.Source.Id, context.Target.Id);
        }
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

    private Plan BuildPlan(Context context)
    {
        List<PlaylistCriteriaChange> criteria = [];
        List<SmartPlaylistMergeImpact> impacts = [];
        List<long> changedPlaylistIds = [];

        foreach (PlaylistHeaderEntity playlist in context.Playlists)
        {
            List<PlaylistGroupDto>? groups = ReadGroups(playlist);

            if (groups is null)
                continue;

            SmartPlaylistMergeImpact? impact = SmartPlaylistGenreRewrite.Describe(playlist.Id, playlist.Name, groups, context.Source.Name, context.Target.Name);

            if (impact is not null)
                impacts.Add(impact);

            if (!SmartPlaylistGenreRewrite.Apply(groups, context.Source.Name, context.Target.Name))
                continue;

            criteria.Add(new PlaylistCriteriaChange(playlist.Id, JsonSerializer.Serialize(groups)));
            changedPlaylistIds.Add(playlist.Id);
        }

        return new Plan(criteria, impacts, changedPlaylistIds);
    }

    private List<PlaylistGroupDto>? ReadGroups(PlaylistHeaderEntity playlist)
    {
        if (playlist.Type != 0 || string.IsNullOrWhiteSpace(playlist.GroupsJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<List<PlaylistGroupDto>>(playlist.GroupsJson);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "The criteria of playlist id {Id} are not readable, they are left untouched.", playlist.Id);

            return null;
        }
    }

    private async Task<Resolution> ResolveAsync(long sourceId, long targetId)
    {
        if (!appOptions.WriteTagsEnabled)
            return Resolution.Fail(new OperationError("genre.merge.disabled", "Writing tags is turned off."));

        List<GenreDto> genres = (await genreRepository.GetAllAsync()).Select(GenreDtoMapping.Map).ToList();
        GenreDto? source = genres.FirstOrDefault(g => g.Id == sourceId);

        if (source is null)
            return Resolution.Fail(NotFoundError.ForEntity("Genre", sourceId));

        GenreDto? target = genres.FirstOrDefault(g => g.Id == targetId);

        if (target is null)
            return Resolution.Fail(NotFoundError.ForEntity("Genre", targetId));

        if (sourceId == targetId)
            return Resolution.Fail(new OperationError("genre.merge.same_genre", "A genre cannot be merged with itself."));

        if (await pendingTagWriteRepository.CountByGenreAsync([sourceId, targetId]) > 0)
            return Resolution.Fail(new OperationError("genre.merge.pending", "Some files of the genres are still waiting for a write: resume it first."));

        List<TrackEntity> tracks = (await trackRepository.GetByGenreIdAsync(sourceId)).ToList();
        List<PlaylistHeaderEntity> playlists = (await playlistHeaderRepository.GetAllAsync()).ToList();

        return Resolution.Ok(new Context(source, target, tracks, playlists));
    }

    private async Task<Analysis> AnalyzeAsync(Context context, CancellationToken cancellationToken)
    {
        List<ArtistRenameBlocker> blockers = [];

        if (import.UpdateInProgress)
            blockers.Add(new ArtistRenameBlocker(string.Empty, EArtistRenameBlock.ImportInProgress, null));

        TrackFileAnalysis files = await fileWriter.AnalyzeAsync(context.Tracks, [], cancellationToken);

        blockers.AddRange(files.Blockers);

        string sourceKey = context.Source.Name.ToIndexKey();

        List<TrackEntity> writes = files.Files
            .Where(f => f.Check.Current is null || (f.Check.Current.Genre.ToIndexKey() == sourceKey && !GenreNameRules.IsSameName(f.Check.Current.Genre, context.Target.Name)))
            .Select(f => f.Track)
            .ToList();

        return new Analysis(writes, blockers);
    }

    private static GenreMergeOutcome Busy(long targetId)
    {
        ArtistRenameBlocker busy = new(string.Empty, EArtistRenameBlock.ImportInProgress, null);

        return Outcome(EArtistRenameState.Blocked, targetId, [busy], [], []);
    }

    private static GenreMergeOutcome Outcome(EArtistRenameState state, long targetId, IReadOnlyList<ArtistRenameBlocker> blockers, IReadOnlyList<ArtistRenameFailure> failures, IReadOnlyList<long> changedPlaylistIds)
    {
        return new GenreMergeOutcome(new AlbumTagWriteOutcome(state, NoAlbum, blockers, failures, [], []), targetId, changedPlaylistIds);
    }

    private sealed record Context(GenreDto Source, GenreDto Target, IReadOnlyList<TrackEntity> Tracks, IReadOnlyList<PlaylistHeaderEntity> Playlists);

    private sealed record Analysis(IReadOnlyList<TrackEntity> Writes, IReadOnlyList<ArtistRenameBlocker> Blockers);

    private sealed record Plan(IReadOnlyList<PlaylistCriteriaChange> Criteria, IReadOnlyList<SmartPlaylistMergeImpact> Impacts, IReadOnlyList<long> ChangedPlaylistIds);

    private readonly record struct Resolution(Context? Context, Error? Error)
    {
        public static Resolution Ok(Context context) => new(context, null);

        public static Resolution Fail(Error error) => new(null, error);
    }
}