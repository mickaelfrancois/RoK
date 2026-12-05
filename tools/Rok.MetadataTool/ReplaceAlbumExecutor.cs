using Rok.Application.Interfaces;
using Rok.Application.Tag;
using Rok.Shared.Extensions;

namespace Rok.MetadataTool;

/// <summary>Outcome of the replacement of one album.</summary>
/// <param name="Applied">Whether the files and the database were changed.</param>
/// <param name="Warnings">Problems left after the database commit, which need a manual action.</param>
/// <param name="Error">Why nothing was changed, when <paramref name="Applied"/> is false.</param>
internal sealed record ReplaceAlbumResult(bool Applied, IReadOnlyList<string> Warnings, string? Error);

/// <summary>
/// Applies a replacement plan. Order: prepare and verify every new file under a temporary name, move the old files aside,
/// give the new files their final names, commit the database, then recycle the old files. A failure before the commit
/// puts every file back; after the commit only warnings remain.
/// </summary>
internal sealed class ReplaceAlbumExecutor(ITagService tagService, IRecycleBin recycleBin, ReplaceAlbumLibrary library, TimeProvider time)
{
    private const string AsideSuffix = ".rokold";
    private static readonly string[] SidecarExtensions = [".lrc", ".txt"];

    public async Task<ReplaceAlbumResult> ApplyAsync(ReplaceAlbumPlan plan, CancellationToken cancellationToken)
    {
        if (!plan.CanApply || plan.Album is null)
            return new ReplaceAlbumResult(false, [], "the plan has blockers");

        List<PreparedFile> prepared = [];
        List<(string Original, string Aside)> movedAside = [];
        List<string> placed = [];

        try
        {
            foreach (TrackReplacement replacement in plan.Replacements)
                prepared.Add(Prepare(replacement.Rip, replacement.Destination, replacement.Track.ArtistName, replacement.Track.GenreName, plan));

            foreach (TrackAddition addition in plan.Additions)
                prepared.Add(Prepare(addition.Rip, addition.Destination, plan.Album.ArtistName, plan.Album.GenreName, plan));

            foreach (TrackReplacement replacement in plan.Replacements)
            {
                string aside = replacement.Track.MusicFile + AsideSuffix;
                File.Move(replacement.Track.MusicFile, aside);
                movedAside.Add((replacement.Track.MusicFile, aside));
            }

            foreach (PreparedFile file in prepared)
            {
                File.Move(file.TempPath, file.Destination);
                placed.Add(file.Destination);
            }

            library.Record(plan);
        }
        catch (Exception ex)
        {
            List<string> rollbackErrors = Rollback(prepared, placed, movedAside);
            string error = ex.Message + (rollbackErrors.Count > 0 ? $" — ROLLBACK INCOMPLETE: {string.Join("; ", rollbackErrors)}" : string.Empty);

            return new ReplaceAlbumResult(false, [], error);
        }

        List<string> warnings = [];
        DateTime now = time.GetUtcNow().UtcDateTime;

        foreach (string destination in placed)
            Try(warnings, $"set the date of '{destination}'", () => File.SetLastWriteTimeUtc(destination, now));

        foreach (TrackReplacement replacement in plan.Replacements)
            await MoveSidecarsAsync(replacement, warnings, cancellationToken).ConfigureAwait(false);

        if (plan.AlbumKeyChanges)
        {
            foreach (LibraryTrack track in plan.KeptTracks)
                Try(warnings, $"write the album tag of kept file '{track.MusicFile}' (Rok would split the album on rescan: fix the tag)", () => WriteAlbumTag(track.MusicFile, plan.NewAlbumName, now));
        }

        foreach ((string original, string aside) in movedAside)
        {
            RecycleResult result = await recycleBin.SendToRecycleBinAsync(aside, cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
                warnings.Add($"old file '{aside}' could not go to the Recycle Bin (code {result.ErrorCode}): delete it by hand, it was '{Path.GetFileName(original)}'");
        }

        return new ReplaceAlbumResult(true, warnings, null);
    }

    private PreparedFile Prepare(RipFile rip, string destination, string artist, string? genre, ReplaceAlbumPlan plan)
    {
        string folder = Path.GetDirectoryName(destination)!;
        string tempPath = Path.Combine(folder, $"~rok-replace-{Guid.NewGuid():N}{Path.GetExtension(rip.Path)}");

        File.Copy(rip.Path, tempPath);
        PreparedFile prepared = new(tempPath, destination);

        try
        {
            TrackFile before = Read(tempPath);
            string expectedGenre = (genre ?? string.Empty).NormalizeIndexedName();
            bool artistDiffers = !string.Equals(before.Artist, artist.NormalizeIndexedName(), StringComparison.Ordinal);
            bool genreDiffers = !string.Equals(before.Genre, expectedGenre, StringComparison.Ordinal);
            bool albumDiffers = !string.Equals(before.Album, plan.NewAlbumName.Trim().NormalizeIndexedName(), StringComparison.Ordinal);
            string cleanTitle = TitleMatcher.CleanTitle(before.Title);
            bool titleDiffers = !string.Equals(before.Title, cleanTitle, StringComparison.Ordinal);

            if (artistDiffers || genreDiffers || albumDiffers || titleDiffers)
            {
                using TagLib.File file = TagLib.File.Create(tempPath);

                if (artistDiffers)
                {
                    file.Tag.Performers = [artist];

                    if (file.Tag.AlbumArtists.Length > 0)
                        file.Tag.AlbumArtists = [plan.Album!.ArtistName];
                }

                if (genreDiffers)
                    file.Tag.Genres = genre is null ? [] : [genre];

                if (albumDiffers)
                    file.Tag.Album = plan.NewAlbumName;

                if (titleDiffers)
                    file.Tag.Title = cleanTitle;

                file.Save();
            }

            TrackFile after = Read(tempPath);

            if (!string.Equals(after.Artist, artist.NormalizeIndexedName(), StringComparison.Ordinal))
                throw new InvalidOperationException($"'{Path.GetFileName(rip.Path)}': artist reads '{after.Artist}', expected '{artist}'");

            if (!string.Equals(after.Genre, expectedGenre, StringComparison.Ordinal))
                throw new InvalidOperationException($"'{Path.GetFileName(rip.Path)}': genre reads '{after.Genre}', expected '{genre}'");

            if (after.Album.ToIndexKey() != plan.NewAlbumName.ToIndexKey())
                throw new InvalidOperationException($"'{Path.GetFileName(rip.Path)}': album reads '{after.Album}', expected '{plan.NewAlbumName}'");

            if (!string.Equals(after.Title, cleanTitle, StringComparison.Ordinal))
                throw new InvalidOperationException($"'{Path.GetFileName(rip.Path)}': title reads '{after.Title}', expected '{cleanTitle}'");

            return prepared;
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }

    private TrackFile Read(string path)
    {
        TrackFile file = new();
        tagService.FillMusicProperties(path, file);

        return file;
    }

    private void WriteAlbumTag(string path, string album, DateTime now)
    {
        using (TagLib.File file = TagLib.File.Create(path))
        {
            file.Tag.Album = album;
            file.Save();
        }

        TrackFile after = Read(path);

        if (after.Album.ToIndexKey() != album.ToIndexKey())
            throw new InvalidOperationException($"album reads '{after.Album}'");

        File.SetLastWriteTimeUtc(path, now);
    }

    /// <summary>
    /// The lyrics of the rip win: the old sidecar goes to the Recycle Bin and the rip one is copied next to the new file.
    /// Without lyrics in the rip, the old sidecar is renamed after the new file.
    /// </summary>
    private async Task MoveSidecarsAsync(TrackReplacement replacement, List<string> warnings, CancellationToken cancellationToken)
    {
        string oldFolder = Path.GetDirectoryName(replacement.Track.MusicFile)!;
        string oldBase = Path.GetFileNameWithoutExtension(replacement.Track.MusicFile);
        string newBase = Path.GetFileNameWithoutExtension(replacement.Destination);
        string ripFolder = Path.GetDirectoryName(replacement.Rip.Path)!;
        string ripBase = Path.GetFileNameWithoutExtension(replacement.Rip.Path);

        foreach (string extension in SidecarExtensions)
        {
            string target = Path.Combine(oldFolder, newBase + extension);
            string ripSidecar = Path.Combine(ripFolder, ripBase + extension);
            string oldSidecar = Path.Combine(oldFolder, oldBase + extension);

            if (!File.Exists(ripSidecar))
            {
                if (!string.Equals(oldSidecar, target, StringComparison.OrdinalIgnoreCase) && File.Exists(oldSidecar) && !File.Exists(target))
                    Try(warnings, $"rename lyrics '{oldSidecar}'", () => File.Move(oldSidecar, target));

                continue;
            }

            if (File.Exists(oldSidecar))
            {
                RecycleResult result = await recycleBin.SendToRecycleBinAsync(oldSidecar, cancellationToken).ConfigureAwait(false);

                if (!result.Succeeded)
                {
                    warnings.Add($"old lyrics '{oldSidecar}' could not go to the Recycle Bin (code {result.ErrorCode}): the rip lyrics were not copied");
                    continue;
                }
            }

            if (File.Exists(target))
                warnings.Add($"lyrics '{target}' already exist: the rip lyrics '{ripSidecar}' were not copied");
            else
                Try(warnings, $"copy lyrics '{ripSidecar}'", () => File.Copy(ripSidecar, target));
        }
    }

    private static List<string> Rollback(List<PreparedFile> prepared, List<string> placed, List<(string Original, string Aside)> movedAside)
    {
        List<string> errors = [];

        foreach (string destination in placed)
            Try(errors, $"remove '{destination}'", () => File.Delete(destination));

        foreach ((string original, string aside) in movedAside)
            Try(errors, $"restore '{original}' from '{aside}'", () => File.Move(aside, original));

        foreach (PreparedFile file in prepared.Where(f => File.Exists(f.TempPath)))
            Try(errors, $"remove '{file.TempPath}'", () => File.Delete(file.TempPath));

        return errors;
    }

    private static void Try(List<string> errors, string action, Action body)
    {
        try
        {
            body();
        }
        catch (Exception ex)
        {
            errors.Add($"could not {action}: {ex.Message}");
        }
    }

    private sealed record PreparedFile(string TempPath, string Destination);
}