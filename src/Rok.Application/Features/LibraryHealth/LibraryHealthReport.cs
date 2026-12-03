namespace Rok.Application.Features.LibraryHealth;

/// <summary>Why the tracks of a duplicate group coexist.</summary>
public enum EDuplicateCategory
{
    SameAlbum,
    OtherAlbums,
    BestOfLiveCompilation
}

/// <summary>Kind of missing tag reported by <see cref="IncompleteTagItem"/>.</summary>
public enum EIncompleteTagKind
{
    MissingTrackNumber,
    MissingAlbumYear,
    MissingGenre
}

/// <summary>Confidence of an artist name match.</summary>
public enum EArtistNameMatch
{
    Probable,
    ToCheck
}

/// <summary>One file of a duplicate group.</summary>
public sealed record DuplicateFile(
    long TrackId,
    string Path,
    long? AlbumId,
    string? AlbumName,
    string Format,
    bool IsLossless,
    int Bitrate,
    long Size,
    int SampleRate,
    int BitsPerSample,
    bool IsBest);

/// <summary>Tracks sharing an artist, a title and a duration within two seconds.</summary>
public sealed record DuplicateGroup(
    string Title,
    long ArtistId,
    string? ArtistName,
    EDuplicateCategory Category,
    IReadOnlyList<DuplicateFile> Files);

/// <summary>Album whose folder has no cover file.</summary>
public sealed record MissingCoverAlbum(
    long AlbumId,
    string Name,
    string AlbumPath,
    long? ArtistId,
    string? ArtistName);

/// <summary>Track or album row with a missing tag. Track fields are null for an album row.</summary>
public sealed record IncompleteTagItem(
    EIncompleteTagKind Kind,
    bool IsAlbum,
    long? TrackId,
    string? Title,
    long? AlbumId,
    string? AlbumName,
    string? ArtistName,
    string? Path);

/// <summary>Artist with at least one album but no photo.</summary>
public sealed record ArtistWithoutPhoto(
    long ArtistId,
    string Name,
    int AlbumCount);

/// <summary>Artist member of an <see cref="ArtistNameGroup"/>.</summary>
public sealed record ArtistNameEntry(
    long ArtistId,
    string Name,
    int TrackCount,
    string? RenamePendingFrom);

/// <summary>Artists whose names are the same once normalized, or one edit apart.</summary>
public sealed record ArtistNameGroup(
    EArtistNameMatch Match,
    IReadOnlyList<ArtistNameEntry> Artists);

/// <summary>Album whose stored folder holds none of its tracks, usually because the folder was renamed or moved.</summary>
/// <param name="AlbumId">The album.</param>
/// <param name="Name">The name of the album.</param>
/// <param name="ArtistName">The name of the artist of the album.</param>
/// <param name="AlbumPath">The folder stored for the album.</param>
/// <param name="NewFolder">The folder that holds all its tracks, or <see langword="null"/> when they are spread or the folder is gone.</param>
public sealed record MovedAlbumFolder(
    long AlbumId,
    string Name,
    string? ArtistName,
    string AlbumPath,
    string? NewFolder);

/// <summary>Album whose stored track count differs from the number of its tracks.</summary>
/// <param name="AlbumId">The album.</param>
/// <param name="Name">The name of the album.</param>
/// <param name="ArtistName">The name of the artist of the album.</param>
/// <param name="AlbumPath">The folder of the album.</param>
/// <param name="StoredCount">The track count stored for the album.</param>
/// <param name="ActualCount">The number of tracks of the album.</param>
public sealed record AlbumTrackCountMismatch(
    long AlbumId,
    string Name,
    string? ArtistName,
    string AlbumPath,
    int StoredCount,
    int ActualCount);

/// <summary>Playlist holding entries whose track no longer exists.</summary>
/// <param name="PlaylistId">The playlist.</param>
/// <param name="Name">The name of the playlist.</param>
/// <param name="MissingCount">The number of such entries.</param>
public sealed record PlaylistWithMissingTracks(
    long PlaylistId,
    string Name,
    int MissingCount);

/// <summary>Track whose file is gone while the folder it belongs to is reachable.</summary>
/// <param name="TrackId">The track.</param>
/// <param name="Title">The title of the track.</param>
/// <param name="ArtistName">The name of its artist.</param>
/// <param name="AlbumId">Its album.</param>
/// <param name="AlbumName">The name of its album.</param>
/// <param name="Path">The file stored for the track.</param>
public sealed record MissingTrackFile(
    long TrackId,
    string Title,
    string? ArtistName,
    long? AlbumId,
    string? AlbumName,
    string Path);

/// <summary>Result of the library health analysis.</summary>
public sealed record LibraryHealthReport(
    DateTimeOffset AnalyzedAt,
    TimeSpan Duration,
    int TotalTracks,
    int TotalAlbums,
    IReadOnlyList<DuplicateGroup> Duplicates,
    IReadOnlyList<MissingCoverAlbum> MissingCovers,
    IReadOnlyList<IncompleteTagItem> IncompleteTags,
    IReadOnlyList<ArtistWithoutPhoto> ArtistsWithoutPhoto,
    IReadOnlyList<ArtistNameGroup> ArtistNameGroups,
    IReadOnlyList<MovedAlbumFolder> MovedAlbumFolders,
    IReadOnlyList<AlbumTrackCountMismatch> TrackCountMismatches,
    IReadOnlyList<PlaylistWithMissingTracks> PlaylistsWithMissingTracks,
    IReadOnlyList<MissingTrackFile> MissingTrackFiles);