namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>The audio files read from a rip folder.</summary>
/// <param name="Rips">The files whose tags could be read.</param>
/// <param name="Unreadable">File names that could not be read.</param>
public sealed record RipFolderContent(IReadOnlyList<RipFile> Rips, IReadOnlyList<string> Unreadable)
{
    /// <summary>Whether the ripper marker is present: the rip is still being written.</summary>
    public bool CaptureInProgress { get; init; }
}

/// <summary>Reads the audio files of a ripped album folder.</summary>
public interface IRipFolderReader
{
    /// <summary>
    /// Reads the audio files directly inside <paramref name="folder"/>, off the calling thread,
    /// and tells whether the ripper is still writing the folder.
    /// </summary>
    /// <param name="folder">Folder of the rip.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<RipFolderContent> ReadAsync(string folder, CancellationToken cancellationToken = default);
}