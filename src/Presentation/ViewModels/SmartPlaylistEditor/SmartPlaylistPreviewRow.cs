namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>One line of the live preview.</summary>
/// <param name="Rank">Place of the track in the preview, from 1.</param>
/// <param name="Title">Track title.</param>
/// <param name="ArtistName">Artist of the track.</param>
/// <param name="DurationText">Duration written as m:ss, or h:mm:ss from one hour.</param>
public sealed record SmartPlaylistPreviewRow(int Rank, string Title, string ArtistName, string DurationText)
{
    /// <summary>Writes a track duration as m:ss, or h:mm:ss from one hour.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The text.</returns>
    public static string FormatTrackDuration(long seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Math.Max(0, seconds));

        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{(int)time.TotalMinutes}:{time.Seconds:00}";
    }
}