namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>A cover picture file, its size in pixels and its weight on disk.</summary>
/// <param name="Path">Path of the picture file.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Bytes">Size of the file in bytes.</param>
public sealed record AlbumCover(string Path, int Width, int Height, long Bytes);

/// <summary>The cover of a rip, offered in place of the cover the album has now.</summary>
/// <param name="Rip">Cover found in the rip folder.</param>
/// <param name="Current">Cover the album has now; <see langword="null"/> when it has none or it cannot be read.</param>
public sealed record CoverChoice(AlbumCover Rip, AlbumCover? Current)
{
    /// <summary>
    /// Gets whether the rip cover replaces the current one by default: the album has none, or the rip cover file is lighter,
    /// since every cover shown is loaded in memory.
    /// </summary>
    public bool RipIsLighter => Current is null || Rip.Bytes < Current.Bytes;
}

/// <summary>The rip cover to copy into the album folder after the replacement.</summary>
/// <param name="RipPath">Path of the rip cover.</param>
/// <param name="TargetFolder">Folder of the album, where the cover goes.</param>
public sealed record CoverCopy(string RipPath, string TargetFolder);

/// <summary>Finds and measures cover pictures, off the calling thread.</summary>
public interface ICoverReader
{
    /// <summary>Finds the cover of a rip folder (cover, folder or front picture) and reads its size.</summary>
    /// <param name="ripFolder">Folder of the rip.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The cover, or <see langword="null"/> when there is none or it cannot be read.</returns>
    Task<AlbumCover?> FindRipCoverAsync(string ripFolder, CancellationToken cancellationToken = default);

    /// <summary>Reads the size of a picture file.</summary>
    /// <param name="path">Path of the picture.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The cover, or <see langword="null"/> when the file is missing or cannot be read.</returns>
    Task<AlbumCover?> ReadAsync(string path, CancellationToken cancellationToken = default);
}