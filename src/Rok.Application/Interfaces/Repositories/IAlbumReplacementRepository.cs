using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Application.Interfaces.Repositories;

/// <summary>Database access of the replacement of an album by a rip.</summary>
public interface IAlbumReplacementRepository
{
    /// <summary>Every album with its artist and genre, without tracks.</summary>
    Task<IReadOnlyList<LibraryAlbum>> GetAlbumHeadersAsync(CancellationToken cancellationToken = default);

    /// <summary>The album with its tracks, its pending artist rename and its pending tag writes; <c>null</c> when it does not exist.</summary>
    Task<LibraryAlbum?> GetAlbumAsync(long albumId, CancellationToken cancellationToken = default);

    /// <summary>Whether another album of the same artist already carries <paramref name="name"/> (compared with the index key).</summary>
    Task<bool> IsAlbumNameTakenAsync(long albumId, string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// In one transaction: points the replaced tracks at their new file, deletes the removed tracks and recounts the library counters,
    /// and renames the album when its name changes.
    /// Rolled back, then rethrown, on failure. Never touches <c>tracks.fileDate</c>: the import must still read the new files.
    /// </summary>
    Task RecordAsync(ReplaceAlbumPlan plan, CancellationToken cancellationToken = default);
}