namespace Rok.Application.Features.LibraryHealth;

/// <summary>Kind of missing tag reported by <see cref="IncompleteTagItem"/>.</summary>
public enum EIncompleteTagKind
{
    MissingTrackNumber,
    MissingAlbumYear,
    MissingGenre
}

/// <summary>Kind of poor quality reported by <see cref="LowQualityAlbum"/>.</summary>
public enum EQualityIssueKind
{
    /// <summary>Lossy file under 128 kb/s.</summary>
    Low,

    /// <summary>Lossy file at exactly 128 kb/s.</summary>
    Medium,

    /// <summary>Lossless file under 200 kb/s.</summary>
    SuspectLossless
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

/// <summary>
/// Tracks sharing an artist, a title and a duration within two seconds, at least two of them in the same album.
/// Files of the group found in other albums are listed too.
/// </summary>
public sealed record DuplicateGroup(
    string Title,
    long ArtistId,
    string? ArtistName,
    IReadOnlyList<DuplicateFile> Files);

/// <summary>Track of a <see cref="LowQualityAlbum"/> whose file has the quality issue of the album row.</summary>
/// <param name="TrackId">The track.</param>
/// <param name="Title">The title of the track.</param>
/// <param name="Path">The file of the track.</param>
/// <param name="Kbps">The bitrate of the file, in kilobits per second.</param>
public sealed record LowQualityTrack(
    long TrackId,
    string Title,
    string Path,
    int Kbps);

/// <summary>Album holding files of poor quality. Tracks without album are gathered in one row without album.</summary>
/// <param name="Kind">The quality issue of the row.</param>
/// <param name="AlbumId">The album, or <see langword="null"/> for the tracks without album.</param>
/// <param name="AlbumName">The name of the album.</param>
/// <param name="ArtistId">The artist of the album; for the tracks without album, the artist of most of them.</param>
/// <param name="ArtistName">The name of that artist.</param>
/// <param name="IsCompilation">Whether the album is a compilation, an album without an artist of its own.</param>
/// <param name="TrackCount">The number of analysed tracks of the album.</param>
/// <param name="AffectedCount">The number of its tracks with the issue.</param>
/// <param name="MinKbps">The lowest bitrate among those tracks, in kilobits per second.</param>
/// <param name="MaxKbps">
/// The highest bitrate among the album tracks of the same kind of file (lossy or lossless), in kilobits per second.
/// A variable bitrate file counts with its average bitrate.
/// </param>
/// <param name="Tracks">The tracks with the issue.</param>
public sealed record LowQualityAlbum(
    EQualityIssueKind Kind,
    long? AlbumId,
    string? AlbumName,
    long? ArtistId,
    string? ArtistName,
    bool IsCompilation,
    int TrackCount,
    int AffectedCount,
    int MinKbps,
    int MaxKbps,
    IReadOnlyList<LowQualityTrack> Tracks);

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
/// <param name="Match">How close the names are.</param>
/// <param name="Artists">The artists of the group.</param>
/// <param name="BiographyNamedArtistId">The artist whose name the biographies write, null when they name none or several.</param>
public sealed record ArtistNameGroup(
    EArtistNameMatch Match,
    IReadOnlyList<ArtistNameEntry> Artists,
    long? BiographyNamedArtistId = null);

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
    IReadOnlyList<MissingTrackFile> MissingTrackFiles,
    IReadOnlyList<LowQualityAlbum> LowQualityAlbums);