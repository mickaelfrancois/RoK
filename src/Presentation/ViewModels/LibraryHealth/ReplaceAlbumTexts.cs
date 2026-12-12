using System.Globalization;
using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>Builds the texts of the replace-album dialog and flow. A code of the application layer gives a resource key; a generic key stands in for an unknown code.</summary>
/// <param name="texts">Gives the resource strings.</param>
public sealed class ReplaceAlbumTexts(LibraryHealthTexts texts)
{
    private const double BitsPerKilobit = 1000d;
    private const long BytesPerKilobyte = 1024;
    private const long BytesPerMegabyte = BytesPerKilobyte * BytesPerKilobyte;

    /// <summary>Gets a resource string.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The string.</returns>
    public string Get(string key) => texts.Get(key);

    /// <summary>Formats a resource string with the current culture.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The values to insert.</param>
    /// <returns>The text.</returns>
    public string Format(string key, params object[] arguments) => texts.Format(key, arguments);

    /// <summary>Formats the size of a picture file: in kilobytes below one megabyte, since a cover often weighs a few dozen kilobytes.</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>For example "46 Ko" or "1,5 Mo".</returns>
    public string Size(long bytes)
    {
        if (bytes >= BytesPerMegabyte)
            return texts.Size(bytes);

        var kilobytes = Math.Max(1, (long)Math.Round((double)bytes / BytesPerKilobyte));

        return texts.Format(ReplaceAlbumTextKeys.SizeKb, kilobytes.ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>Gives the label of the state of a row.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The label.</returns>
    public string State(ERowState state)
    {
        return texts.Get(state switch
        {
            ERowState.Replaced => ReplaceAlbumTextKeys.StateReplaced,
            ERowState.Added => ReplaceAlbumTextKeys.StateAdded,
            ERowState.Unchanged => ReplaceAlbumTextKeys.StateUnchanged,
            ERowState.Removed => ReplaceAlbumTextKeys.StateRemoved,
            _ => ReplaceAlbumTextKeys.StateToReview
        });
    }

    /// <summary>Gives the reason why a row is to check.</summary>
    /// <param name="reason">The reason.</param>
    /// <param name="gapSeconds">The duration gap, in seconds, between the file and the track.</param>
    /// <returns>The text.</returns>
    public string Reason(EReviewReason reason, int gapSeconds)
    {
        return reason switch
        {
            EReviewReason.DurationGap => texts.Format(ReplaceAlbumTextKeys.ReasonDurationGap, gapSeconds.ToString(CultureInfo.CurrentCulture)),
            EReviewReason.LowerQuality => texts.Get(ReplaceAlbumTextKeys.ReasonLowerQuality),
            _ => texts.Get(ReplaceAlbumTextKeys.ReasonAmbiguous)
        };
    }

    /// <summary>Formats a track number.</summary>
    /// <param name="number">The number, when known.</param>
    /// <returns>The number, or a dash.</returns>
    public static string TrackNumber(int? number) => number is > 0 ? number.Value.ToString(CultureInfo.CurrentCulture) : LibraryHealthTexts.Dash;

    /// <summary>Formats a duration.</summary>
    /// <param name="seconds">The duration in seconds.</param>
    /// <returns>For example "3:07".</returns>
    public static string Duration(long seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));

        return string.Create(CultureInfo.CurrentCulture, $"{(int)span.TotalMinutes}:{span.Seconds:00}");
    }

    /// <summary>Formats the bitrate and the duration of a file.</summary>
    /// <param name="bitrate">The bitrate in bit/s.</param>
    /// <param name="seconds">The duration in seconds.</param>
    /// <returns>For example "320 kb/s · 3:07".</returns>
    public string Quality(long bitrate, long seconds)
    {
        var kbps = (long)Math.Round(bitrate / BitsPerKilobit);
        var bitrateText = kbps > 0 ? texts.Format(ReplaceAlbumTextKeys.Bitrate, kbps.ToString(CultureInfo.CurrentCulture)) : LibraryHealthTexts.Dash;

        return $"{bitrateText} · {Duration(seconds)}";
    }

    /// <summary>Formats a range of bitrates.</summary>
    /// <param name="range">The range, in kb/s.</param>
    /// <returns>For example "96–128 kb/s", or a dash when there is none.</returns>
    public string Bitrate(BitrateRange range)
    {
        if (range.MaxKbps <= 0)
            return LibraryHealthTexts.Dash;

        var value = range.MinKbps == range.MaxKbps
            ? range.MaxKbps.ToString(CultureInfo.CurrentCulture)
            : string.Create(CultureInfo.CurrentCulture, $"{range.MinKbps}–{range.MaxKbps}");

        return texts.Format(ReplaceAlbumTextKeys.Bitrate, value);
    }

    /// <summary>Gives the sentence that explains a blocker.</summary>
    /// <param name="blocker">The blocker.</param>
    /// <returns>The sentence.</returns>
    public string Blocker(ReplaceBlocker blocker)
    {
        var detail = blocker.Detail ?? string.Empty;

        return blocker.Kind switch
        {
            EReplaceBlocker.MultipleFolders => texts.Format(ReplaceAlbumTextKeys.BlockerMultipleFolders, detail),
            EReplaceBlocker.ArtistRenamePending => texts.Get(ReplaceAlbumTextKeys.BlockerArtistRenamePending),
            EReplaceBlocker.MultipleAlbumTags => texts.Get(ReplaceAlbumTextKeys.BlockerMultipleAlbumTags),
            EReplaceBlocker.DestinationOccupied => texts.Get(ReplaceAlbumTextKeys.BlockerDestinationOccupied),
            EReplaceBlocker.RipInsideLibrary => texts.Format(ReplaceAlbumTextKeys.BlockerRipInsideLibrary, detail),
            EReplaceBlocker.PendingTagWrites => texts.Get(ReplaceAlbumTextKeys.BlockerPendingTagWrites),
            EReplaceBlocker.AlbumNameTaken => texts.Format(ReplaceAlbumTextKeys.BlockerAlbumNameTaken, detail),
            EReplaceBlocker.UnreadableRipFiles => texts.Format(ReplaceAlbumTextKeys.BlockerUnreadableRipFiles, detail),
            EReplaceBlocker.NoRipFile => texts.Get(ReplaceAlbumTextKeys.BlockerNoRipFile),
            EReplaceBlocker.Unresolved => texts.Get(ReplaceAlbumTextKeys.BlockerUnresolved),
            EReplaceBlocker.RipCaptureInProgress => texts.Get(ReplaceAlbumTextKeys.BlockerRipCaptureInProgress),
            _ => texts.Get(ReplaceAlbumTextKeys.BlockerGeneric)
        };
    }

    /// <summary>Gives the message that explains why a preview or a replacement was refused.</summary>
    /// <param name="errorCode">The error code of the refusal.</param>
    /// <param name="errorMessage">The detail of the refusal.</param>
    /// <returns>The message.</returns>
    public string Error(string? errorCode, string? errorMessage)
    {
        return errorCode switch
        {
            "album.not_found" => texts.Get(ReplaceAlbumTextKeys.ErrorNotFound),
            "album.replace.busy" => texts.Get(ReplaceAlbumTextKeys.ErrorBusy),
            "album.replace.blocked" => texts.Get(ReplaceAlbumTextKeys.ErrorBlocked),
            "album.replace.plan_changed" => texts.Get(ReplaceAlbumTextKeys.ErrorPlanChanged),
            "album.replace.failed" when !string.IsNullOrWhiteSpace(errorMessage) => texts.Format(ReplaceAlbumTextKeys.ErrorFailed, errorMessage),
            _ => texts.Get(ReplaceAlbumTextKeys.ErrorGeneric)
        };
    }

    /// <summary>Builds the message shown once the album is replaced.</summary>
    /// <param name="warnings">The problems left after the commit.</param>
    /// <returns>A multi-line text.</returns>
    public string Done(IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0)
            return texts.Get(ReplaceAlbumTextKeys.Done);

        return string.Join("\n", [texts.Get(ReplaceAlbumTextKeys.DoneWarnings), .. warnings, string.Empty, texts.Get(ReplaceAlbumTextKeys.Done)]);
    }
}