using CleanArch.DevKit.Mediator.Results;
using Rok.Application.Errors;
using Rok.Application.Interfaces;
using Rok.Application.Player;

namespace Rok.Application.Features.LibraryHealth.Deletion;

/// <summary>Builds the deletion plan of an album from the database and the disk, and holds the guards shared by the preview and the deletion.</summary>
public sealed class AlbumDeletionPlanBuilder(IFolderResolver folderResolver, IAppOptions options, IFileSystem fileSystem, IPlayerService playerService, IRecycleBin recycleBin)
{
    /// <summary>Builds the plan of an album.</summary>
    /// <param name="tracks">Every track of the album, not only the ones with a quality defect.</param>
    /// <param name="cancellationToken">Token checked between folder listings.</param>
    /// <returns>The deletion plan, empty when no track has a file path.</returns>
    public async Task<AlbumDeletionPlan> BuildAsync(IReadOnlyList<TrackEntity> tracks, CancellationToken cancellationToken)
    {
        var files = tracks.Select(track => new AlbumTrackFile(track.Id, track.MusicFile, track.Size)).ToList();
        var candidates = AlbumDeletionPlanner.CandidateFolders(files.Where(file => !string.IsNullOrWhiteSpace(file.Path)).Select(file => file.Path));

        if (candidates.Count == 0)
        {
            return AlbumDeletionPlan.Empty;
        }

        var roots = await GetLibraryRootsAsync();
        var contents = await Task.Run(() => ListFoldersAsync(candidates, cancellationToken), cancellationToken);

        return AlbumDeletionPlanner.Plan(files, contents, roots);
    }

    /// <summary>Checks that no track of the album is playing or sits in the play queue.</summary>
    /// <param name="albumId">The album id.</param>
    /// <returns>A conflict error when the album is in use by the player, otherwise <c>null</c>.</returns>
    public Error? CheckNotInPlayback(long albumId)
    {
        var inPlayback = playerService.CurrentTrack?.AlbumId == albumId
            || playerService.Playlist.Any(track => track.AlbumId == albumId);

        return inPlayback
            ? new ConflictError("album.delete.in_playback", $"Album {albumId} is playing or queued.")
            : null;
    }

    /// <summary>Checks that every target lives on a volume that has a Recycle Bin.</summary>
    /// <param name="plan">The deletion plan.</param>
    /// <returns>A conflict error naming the first target without Recycle Bin, otherwise <c>null</c>.</returns>
    public Error? CheckRecyclable(AlbumDeletionPlan plan)
    {
        var unsupported = plan.Targets.FirstOrDefault(target => !recycleBin.CanRecycle(target.Path));

        return unsupported is null
            ? null
            : new ConflictError("album.delete.no_recycle_bin", $"'{unsupported.Path}' is not on a volume with a Recycle Bin.");
    }

    /// <summary>Resolves every library root. Returns an empty list when any token resolves to nothing, so the planner fails closed and sends track files only.</summary>
    private async Task<List<string>> GetLibraryRootsAsync()
    {
        var roots = new List<string>();

        foreach (var token in options.LibraryTokens)
        {
            var paths = await folderResolver.GetPathFromTokenAsync(token);

            if (paths.Count == 0)
            {
                return [];
            }

            roots.AddRange(paths);
        }

        return roots;
    }

    private async Task<Dictionary<string, IReadOnlyList<DiskFile>>> ListFoldersAsync(IReadOnlyList<string> folders, CancellationToken cancellationToken)
    {
        var contents = new Dictionary<string, IReadOnlyList<DiskFile>>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!fileSystem.DirectoryExists(folder))
            {
                continue;
            }

            var paths = await fileSystem.GetFilesAsync(folder, "*", true, cancellationToken);

            contents[folder] = [.. paths.Select(path => new DiskFile(path, fileSystem.GetFileLength(path)))];
        }

        return contents;
    }
}