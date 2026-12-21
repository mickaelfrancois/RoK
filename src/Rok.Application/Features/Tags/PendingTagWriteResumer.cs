using Microsoft.Extensions.Logging;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Tag;
using Rok.Domain.Entities;
using Rok.Domain.Enums;

namespace Rok.Application.Features.Tags;

/// <summary>
/// Writes again, from the database values, the files of a list of tracks that still have a pending tag write.
/// The tracks are grouped by album and the tracks without album form a group of their own.
/// A group with a blocker writes nothing and is reported, the other groups go on.
/// The caller holds the library write gate. Every database access is sequential: the application shares a single SQLite connection.
/// </summary>
public class PendingTagWriteResumer(
    IAlbumRepository albumRepository,
    IPendingTagWriteRepository pendingTagWriteRepository,
    TrackFileTagWriter fileWriter,
    ILogger<PendingTagWriteResumer> logger)
{
    /// <summary>
    /// Resumes the pending writes of the candidate tracks. Tracks without a pending row are ignored.
    /// </summary>
    /// <param name="candidates">Tracks that may have a pending write.</param>
    /// <param name="pending">The pending rows, which tell the fields still to write per track.</param>
    /// <param name="progress">Receives the progress of the file writing, group by group.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The worst state of the groups, with the blockers, the failures and the ids of the artists to refresh. <c>AlbumId</c> is 0.</returns>
    public async Task<AlbumTagWriteOutcome> ResumeAsync(
        IEnumerable<TrackEntity> candidates,
        IReadOnlyList<PendingTagWrite> pending,
        IProgress<ArtistRenameProgress>? progress,
        CancellationToken cancellationToken)
    {
        Dictionary<long, ETagWriteFields> fieldsByTrack = pending.ToDictionary(p => p.TrackId, p => p.Fields);
        List<TrackEntity> tracks = candidates.Where(t => fieldsByTrack.ContainsKey(t.Id)).ToList();

        EArtistRenameState state = EArtistRenameState.Completed;
        List<ArtistRenameBlocker> blockers = [];
        List<ArtistRenameFailure> failures = [];
        List<long> artistIds = [];

        foreach (IGrouping<long?, TrackEntity> group in GroupByAlbum(tracks))
        {
            AlbumEntity? album = group.Key is long albumId ? await albumRepository.GetByIdAsync(albumId) : null;
            TrackFileAnalysis analysis = await fileWriter.AnalyzeAsync(group.ToList(), [], cancellationToken);

            if (analysis.Blockers.Count > 0)
            {
                state = Worst(state, EArtistRenameState.Blocked);
                blockers.AddRange(analysis.Blockers);

                continue;
            }

            List<ArtistRenameFailure> groupFailures = await ResumeGroupAsync(album, analysis, fieldsByTrack, progress, cancellationToken);

            if (groupFailures.Count > 0)
                state = Worst(state, EArtistRenameState.Partial);

            failures.AddRange(groupFailures);

            if (album?.ArtistId is long albumArtistId)
                artistIds.Add(albumArtistId);
            else
                artistIds.AddRange(group.Where(t => t.ArtistId is not null).Select(t => t.ArtistId!.Value));
        }

        return new AlbumTagWriteOutcome(state, 0, blockers, failures, artistIds.Distinct().ToList(), []);
    }

    private static IEnumerable<IGrouping<long?, TrackEntity>> GroupByAlbum(List<TrackEntity> tracks)
    {
        return tracks
            .GroupBy(t => t.AlbumId)
            .OrderBy(g => g.Key is null)
            .ThenBy(g => g.Key);
    }

    private async Task<List<ArtistRenameFailure>> ResumeGroupAsync(
        AlbumEntity? album,
        TrackFileAnalysis analysis,
        Dictionary<long, ETagWriteFields> fieldsByTrack,
        IProgress<ArtistRenameProgress>? progress,
        CancellationToken cancellationToken)
    {
        List<PlannedFileWrite> toWrite = [];
        List<long> unsaved = [];

        foreach (CheckedTrackFile file in analysis.Files)
        {
            ETagWriteFields fields = fieldsByTrack[file.Track.Id];

            if (album is null && (fields & AlbumFields) != 0)
                logger.LogWarning("Track id {Id} has no album: the album, year and compilation fields of its pending write are ignored.", file.Track.Id);

            TagChanges changes = BuildResumeChanges(album, file.Track, fields);

            if (IsEmpty(changes) || IsAlreadyWritten(changes, file.Check.Current))
            {
                await CompleteTrackAsync(file.Track, file.Check.FileDateModified, file.Check.Size, unsaved);
                continue;
            }

            toWrite.Add(new PlannedFileWrite(file.Track, changes));
        }

        Dictionary<long, TrackEntity> byId = toWrite.ToDictionary(w => w.Track.Id, w => w.Track);
        List<ArtistRenameFailure> failures = await fileWriter.WriteAsync(
            toWrite,
            (id, date, size) => CompleteTrackAsync(byId[id], date, size, unsaved),
            progress,
            cancellationToken);

        failures.AddRange(ToFailures(analysis.Files.Select(f => f.Track), unsaved));

        return failures;
    }

    private const ETagWriteFields AlbumFields = ETagWriteFields.Album | ETagWriteFields.Year | ETagWriteFields.Compilation;

    private static TagChanges BuildResumeChanges(AlbumEntity? album, TrackEntity track, ETagWriteFields fields)
    {
        return new TagChanges
        {
            Album = album is not null && fields.HasFlag(ETagWriteFields.Album) ? album.Name : null,
            Artist = fields.HasFlag(ETagWriteFields.Artist) && !string.IsNullOrEmpty(track.ArtistName) ? track.ArtistName : null,
            Year = album is not null && fields.HasFlag(ETagWriteFields.Year) ? album.Year : null,
            Genre = fields.HasFlag(ETagWriteFields.Genre) && !string.IsNullOrEmpty(track.GenreName) ? track.GenreName : null,
            Disc = fields.HasFlag(ETagWriteFields.Disc) ? track.Disc : null,
            IsCompilation = album is not null && fields.HasFlag(ETagWriteFields.Compilation) ? album.IsCompilation : null
        };
    }

    private static bool IsEmpty(TagChanges changes)
    {
        return changes.Album is null
            && changes.Artist is null
            && changes.Year is null
            && changes.Genre is null
            && changes.Disc is null
            && changes.IsCompilation is null;
    }

    private static bool IsAlreadyWritten(TagChanges changes, TagFieldValues? current)
    {
        if (current is null)
            return false;

        return (changes.Album is null || string.Equals(current.Album, changes.Album, StringComparison.Ordinal))
            && (changes.Artist is null || string.Equals(current.Artist, changes.Artist, StringComparison.Ordinal))
            && (changes.Genre is null || string.Equals(current.Genre, changes.Genre, StringComparison.Ordinal))
            && (changes.Year is null || current.Year == changes.Year)
            && (changes.Disc is null || current.Disc == changes.Disc)
            && (changes.IsCompilation is null || current.IsCompilation == changes.IsCompilation);
    }

    private async Task CompleteTrackAsync(TrackEntity track, DateTimeOffset? fileDate, long? size, List<long> unsaved)
    {
        try
        {
            await pendingTagWriteRepository.CompleteAsync(track.Id, fileDate?.DateTime ?? track.FileDate, size ?? track.Size);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Tags written in the file of track id {Id} but its pending write could not be cleared.", track.Id);

            unsaved.Add(track.Id);
        }
    }

    private static IEnumerable<ArtistRenameFailure> ToFailures(IEnumerable<TrackEntity> tracks, List<long> unsaved)
    {
        return tracks
            .Where(t => unsaved.Contains(t.Id))
            .Select(t => new ArtistRenameFailure(t.MusicFile, ETagWriteReason.IoError));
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
}