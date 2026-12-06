namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>A new file copied next to the library files under a temporary name.</summary>
/// <param name="TempPath">Temporary path of the new file.</param>
/// <param name="Destination">Final path of the new file.</param>
public sealed record PreparedReplacementFile(string TempPath, string Destination);

/// <summary>
/// The file changes made so far by <see cref="IAlbumReplacementExecutor.PrepareAndPlaceAsync"/>. The executor fills it as it goes,
/// so that <see cref="IAlbumReplacementExecutor.RollbackAsync"/> can undo a partial run.
/// </summary>
public sealed class ReplacementPlacement
{
    /// <summary>New files created under a temporary name.</summary>
    public List<PreparedReplacementFile> Prepared { get; } = [];

    /// <summary>Old files moved aside, with their original path.</summary>
    public List<(string Original, string Aside)> MovedAside { get; } = [];

    /// <summary>New files given their final name.</summary>
    public List<string> Placed { get; } = [];
}