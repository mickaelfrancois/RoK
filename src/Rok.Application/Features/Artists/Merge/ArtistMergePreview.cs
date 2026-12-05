using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// What merging two artists would do, shown before the user confirms.
/// </summary>
/// <param name="SourceId">Id of the artist that disappears.</param>
/// <param name="SourceName">Name of the artist that disappears.</param>
/// <param name="TargetId">Id of the artist that stays.</param>
/// <param name="TargetName">Name of the artist that stays; the files are rewritten with it.</param>
/// <param name="FileCount">Number of track files of the merged artist.</param>
/// <param name="AlbumCount">Number of distinct albums of these files.</param>
/// <param name="MergedAlbums">Homonym albums that become one.</param>
/// <param name="Conflicts">Fields filled on both artists with different values; the kept artist's value wins.</param>
/// <param name="Blockers">Reasons the merge cannot start. Empty when it can.</param>
/// <param name="Playlists">Smart playlists whose result can change.</param>
/// <param name="Picture">Which artist picture survives.</param>
/// <param name="SourceCard">The artist that disappears, as shown side by side.</param>
/// <param name="TargetCard">The artist that stays, as shown side by side.</param>
/// <param name="Evidence">What hints that the two artists are the same one.</param>
/// <param name="UpdatedAlbums">Albums whose files are rewritten, by name.</param>
public sealed record ArtistMergePreview(
    long SourceId,
    string SourceName,
    long TargetId,
    string TargetName,
    int FileCount,
    int AlbumCount,
    IReadOnlyList<AlbumMergeGroupPreview> MergedAlbums,
    IReadOnlyList<ArtistMergeFieldConflict> Conflicts,
    IReadOnlyList<ArtistRenameBlocker> Blockers,
    IReadOnlyList<SmartPlaylistMergeImpact> Playlists,
    EArtistMergePicture Picture,
    ArtistMergeCard SourceCard,
    ArtistMergeCard TargetCard,
    ArtistMergeEvidence Evidence,
    IReadOnlyList<ArtistMergeUpdatedAlbum> UpdatedAlbums)
{
    /// <summary>Gets the id of the artist whose name the biographies write, null when they name neither or both.</summary>
    public long? BiographyNamedArtistId => ArtistBiographyNameRule.FindNamedArtist(
    [
        new ArtistBiographyCandidate(SourceCard.Id, SourceCard.Name, SourceCard.Biography),
        new ArtistBiographyCandidate(TargetCard.Id, TargetCard.Name, TargetCard.Biography),
    ]);
}