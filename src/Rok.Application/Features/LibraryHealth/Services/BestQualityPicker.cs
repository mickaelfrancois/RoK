using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Picks the best quality file of a duplicate group.</summary>
public static class BestQualityPicker
{
    private static readonly HashSet<string> LosslessExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".flac", ".wav", ".aiff", ".aif", ".ape", ".wv"
    };

    /// <summary>Tells whether the file extension denotes a lossless format.</summary>
    public static bool IsLossless(string path)
    {
        return LosslessExtensions.Contains(Path.GetExtension(path));
    }

    /// <summary>
    /// Returns the id of the best track (lossless, then bitrate, then size), or null when the two best are tied.
    /// </summary>
    public static long? Pick(IReadOnlyList<HealthTrackRow> tracks)
    {
        if (tracks.Count < 2)
        {
            return null;
        }

        var ordered = tracks
            .OrderByDescending(t => IsLossless(t.MusicFile))
            .ThenByDescending(t => t.Bitrate)
            .ThenByDescending(t => t.Size)
            .ToList();

        var first = ordered[0];
        var second = ordered[1];

        var tied = IsLossless(first.MusicFile) == IsLossless(second.MusicFile)
            && first.Bitrate == second.Bitrate
            && first.Size == second.Size;

        return tied ? null : first.Id;
    }
}