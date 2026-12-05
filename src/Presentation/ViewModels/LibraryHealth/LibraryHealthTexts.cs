using System.Globalization;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Deletion;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>Builds the texts of the library health screen from the resource strings and the current culture.</summary>
/// <param name="resources">Gives a resource string from its key.</param>
public sealed class LibraryHealthTexts(IStringResourceProvider resources)
{
    private const double BytesPerMegabyte = 1024d * 1024d;
    private const double BitsPerKilobit = 1000d;
    private const int MaxListedFiles = 5;

    /// <summary>Gives the text shown when a value does not apply.</summary>
    public const string Dash = "—";

    /// <summary>Gets a resource string.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The string.</returns>
    public string Get(string key) => resources.GetString(key);

    /// <summary>Formats a file size in megabytes.</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>For example "8,1 Mo".</returns>
    public string Size(long bytes)
    {
        return Format(LibraryHealthTextKeys.SizeMb, (bytes / BytesPerMegabyte).ToString("N1", CultureInfo.CurrentCulture));
    }

    /// <summary>Formats the quality of a file: the bitrate of a lossy file, the depth and sample rate of a lossless one.</summary>
    /// <param name="file">The file.</param>
    /// <returns>For example "320 kb/s" or "16 bit / 44,1 kHz"; empty when nothing is known.</returns>
    public string Quality(DuplicateFile file)
    {
        if (file.IsLossless && file.BitsPerSample > 0 && file.SampleRate > 0)
        {
            var kilohertz = (file.SampleRate / 1000d).ToString("0.#", CultureInfo.CurrentCulture);

            return Format(LibraryHealthTextKeys.QualityLossless, file.BitsPerSample, kilohertz);
        }

        return file.Bitrate > 0 ? Format(LibraryHealthTextKeys.QualityLossy, (int)Math.Round(file.Bitrate / BitsPerKilobit)) : string.Empty;
    }

    /// <summary>Formats the line that tells when and on what the last analysis ran.</summary>
    /// <param name="report">The report.</param>
    /// <param name="now">The current time.</param>
    /// <returns>For example "Dernière analyse : il y a 2 min · 42 751 pistes · 3 310 albums · durée 0,6 s".</returns>
    public string LastRun(LibraryHealthReport report, DateTimeOffset now)
    {
        return Format(
            LibraryHealthTextKeys.LastRun,
            Age(now - report.AnalyzedAt),
            report.TotalTracks.ToString("N0", CultureInfo.CurrentCulture),
            report.TotalAlbums.ToString("N0", CultureInfo.CurrentCulture),
            report.Duration.TotalSeconds.ToString("N1", CultureInfo.CurrentCulture));
    }

    /// <summary>Formats how long ago something happened.</summary>
    /// <param name="age">The elapsed time.</param>
    /// <returns>For example "il y a 2 min".</returns>
    public string Age(TimeSpan age)
    {
        if (age < TimeSpan.FromMinutes(1))
            return resources.GetString(LibraryHealthTextKeys.AgoNow);

        if (age < TimeSpan.FromHours(1))
            return Format(LibraryHealthTextKeys.AgoMinutes, (int)age.TotalMinutes);

        if (age < TimeSpan.FromDays(1))
            return Format(LibraryHealthTextKeys.AgoHours, (int)age.TotalHours);

        return Format(LibraryHealthTextKeys.AgoDays, (int)age.TotalDays);
    }

    /// <summary>Formats the sub-title of a duplicate group.</summary>
    /// <param name="artist">The artist name.</param>
    /// <param name="fileCount">The number of files in the group.</param>
    /// <returns>For example "Miossec · 2 fichiers · même album".</returns>
    public string GroupSubtitle(string? artist, int fileCount)
    {
        return Format(LibraryHealthTextKeys.GroupSubtitle, string.IsNullOrWhiteSpace(artist) ? Dash : artist, fileCount, resources.GetString(LibraryHealthTextKeys.WhySameAlbum));
    }

    /// <summary>Formats the sub-title of a low quality album.</summary>
    /// <param name="artist">The artist name.</param>
    /// <param name="affected">The number of tracks with the issue.</param>
    /// <param name="total">The number of tracks of the album.</param>
    /// <param name="minKbps">The lowest bitrate among the affected tracks.</param>
    /// <returns>For example "Miossec · 3/12 pistes · min 96 kb/s".</returns>
    public string QualitySubtitle(string? artist, int affected, int total, int minKbps, int maxKbps)
    {
        var bitrate = maxKbps > minKbps
            ? string.Create(CultureInfo.CurrentCulture, $"{minKbps}–{maxKbps}")
            : minKbps.ToString(CultureInfo.CurrentCulture);

        return Format(LibraryHealthTextKeys.QualitySubtitle, string.IsNullOrWhiteSpace(artist) ? Dash : artist, affected, total, bitrate);
    }

    /// <summary>Formats a number of albums.</summary>
    /// <param name="count">The count.</param>
    /// <returns>For example "6 albums".</returns>
    public string AlbumCount(int count)
    {
        return count == 1 ? resources.GetString(LibraryHealthTextKeys.AlbumCountOne) : Format(LibraryHealthTextKeys.AlbumCountMany, count);
    }

    /// <summary>Formats a number of tracks.</summary>
    /// <param name="count">The count.</param>
    /// <returns>For example "45 pistes".</returns>
    public string TrackCount(int count)
    {
        return count == 1 ? resources.GetString(LibraryHealthTextKeys.TrackCountOne) : Format(LibraryHealthTextKeys.TrackCountMany, count);
    }

    /// <summary>Builds the message that asks the user to confirm the deletion of an album: what is sent to the Recycle Bin and what the library loses.</summary>
    /// <param name="preview">What the deletion would do.</param>
    /// <returns>A multi-line text.</returns>
    public string DeleteAlbumConfirmation(AlbumDeletionPreview preview)
    {
        var plan = preview.Plan;
        var folders = plan.Targets.Where(target => target.Kind == EDeletionTargetKind.Folder).ToList();
        var files = plan.Targets.Where(target => target.Kind == EDeletionTargetKind.File).ToList();
        var lines = new List<string>();

        lines.AddRange(folders.Select(target => Format(LibraryHealthTextKeys.DeleteAlbumFolder, target.Path)));

        if (files.Count <= MaxListedFiles)
        {
            lines.AddRange(files.Select(target => Format(LibraryHealthTextKeys.DeleteAlbumFile, target.Path)));
        }
        else
        {
            lines.AddRange(files
                .GroupBy(target => System.IO.Path.GetDirectoryName(target.Path) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(group => Format(LibraryHealthTextKeys.DeleteAlbumFilesIn, Number(group.Count()), group.Key)));
        }

        lines.Add(string.Empty);
        lines.Add(Format(LibraryHealthTextKeys.DeleteAlbumSummary, Number(plan.FileCount), Size(plan.TotalSize)));
        lines.Add(resources.GetString(folders.Count > 0 ? LibraryHealthTextKeys.DeleteAlbumRecycleFolder : LibraryHealthTextKeys.DeleteAlbumRecycleFiles));
        lines.Add(string.Empty);
        lines.Add(Format(LibraryHealthTextKeys.DeleteAlbumLosses, Number(preview.ListenCount), Number(preview.RatedTrackCount), Number(preview.PlaylistCount)));

        return string.Join("\n", lines);
    }

    /// <summary>Gives the message that explains why an album deletion was refused.</summary>
    /// <param name="errorCode">The error code of the refusal.</param>
    /// <returns>The message.</returns>
    public string DeleteAlbumRefusal(string? errorCode)
    {
        return resources.GetString(errorCode switch
        {
            "album.delete.in_playback" => LibraryHealthTextKeys.DeleteAlbumInPlayback,
            "album.delete.no_recycle_bin" => LibraryHealthTextKeys.DeleteAlbumNoRecycleBin,
            "album.delete.plan_changed" => LibraryHealthTextKeys.DeleteAlbumPlanChanged,
            _ => LibraryHealthTextKeys.DeleteAlbumError
        });
    }

    /// <summary>Builds the message that lists the files an album deletion could not remove.</summary>
    /// <param name="failedFiles">The files still on disk.</param>
    /// <returns>A multi-line text.</returns>
    public string DeleteAlbumPartial(IReadOnlyList<string> failedFiles)
    {
        return string.Join("\n", [resources.GetString(LibraryHealthTextKeys.DeleteAlbumPartial), .. failedFiles]);
    }

    /// <summary>Formats a resource string with the current culture.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The values to insert.</param>
    /// <returns>The text.</returns>
    public string Format(string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, resources.GetString(key), arguments);
    }

    /// <summary>Formats a count for display.</summary>
    /// <param name="count">The count.</param>
    /// <returns>The count with the thousands separator of the current culture.</returns>
    public static string Number(int count) => count.ToString("N0", CultureInfo.CurrentCulture);
}