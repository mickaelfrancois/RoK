namespace Rok.Application.Features.LibraryHealth.Deletion;

/// <summary>A file found on disk while listing a candidate folder.</summary>
/// <param name="Path">The full file path.</param>
/// <param name="Size">The file size in bytes.</param>
public sealed record DiskFile(string Path, long Size);

/// <summary>A track of the album as stored in the database.</summary>
/// <param name="TrackId">The track id.</param>
/// <param name="Path">The audio file path, empty when the track has none.</param>
/// <param name="Size">The size stored in the database, used when the file is absent from the disk listing.</param>
public sealed record AlbumTrackFile(long TrackId, string Path, long Size);

/// <summary>Tells whether a deletion target is a whole folder or a single file.</summary>
public enum EDeletionTargetKind
{
    /// <summary>A whole folder with everything in it.</summary>
    Folder,

    /// <summary>A single track file.</summary>
    File
}

/// <summary>One path sent to the recycle bin.</summary>
/// <param name="Path">The folder or file path.</param>
/// <param name="Kind">Whether the path is a folder or a file.</param>
/// <param name="FileCount">The number of files that go with the target.</param>
/// <param name="Size">The size in bytes of those files.</param>
public sealed record DeletionTarget(string Path, EDeletionTargetKind Kind, int FileCount, long Size);

/// <summary>What deleting an album sends to the recycle bin.</summary>
/// <param name="Targets">The folders and files to send.</param>
/// <param name="TrackIds">The ids of the album tracks that have a file path.</param>
/// <param name="FileCount">The number of files over all targets.</param>
/// <param name="TotalSize">The size in bytes over all targets.</param>
public sealed record AlbumDeletionPlan(IReadOnlyList<DeletionTarget> Targets, IReadOnlyList<long> TrackIds, int FileCount, long TotalSize)
{
    /// <summary>A plan with nothing to delete.</summary>
    public static AlbumDeletionPlan Empty { get; } = new([], [], 0, 0);
}

/// <summary>What the user sees before confirming an album deletion.</summary>
/// <param name="AlbumId">The album id.</param>
/// <param name="AlbumName">The album name.</param>
/// <param name="Plan">What would be sent to the recycle bin.</param>
/// <param name="ListenCount">The listens of the album tracks that would be lost.</param>
/// <param name="RatedTrackCount">The rated tracks that would be lost.</param>
/// <param name="PlaylistCount">The playlists that hold one of the tracks.</param>
public sealed record AlbumDeletionPreview(long AlbumId, string AlbumName, AlbumDeletionPlan Plan, int ListenCount, int RatedTrackCount, int PlaylistCount);

/// <summary>What an album deletion did.</summary>
/// <param name="RemovedTrackCount">The tracks removed from the database.</param>
/// <param name="AlbumRemoved">Whether the album itself is gone.</param>
/// <param name="FailedFiles">The files still on disk after the deletion.</param>
public sealed record AlbumDeletionOutcome(int RemovedTrackCount, bool AlbumRemoved, IReadOnlyList<string> FailedFiles);