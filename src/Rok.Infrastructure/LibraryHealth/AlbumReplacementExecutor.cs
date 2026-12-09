using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Interfaces;
using Rok.Application.Tag;
using Rok.Infrastructure.Files;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.LibraryHealth;

/// <summary>
/// The file side of the replacement of an album: temporary copies verified before anything moves, old files set aside under
/// <c>.rokold</c>, complete rollback on failure, lyrics of the rip first. Every phase runs on the thread pool and never touches the database.
/// </summary>
public sealed class AlbumReplacementExecutor(ITagService tagService, IRecycleBin recycleBin, TimeProvider time) : IAlbumReplacementExecutor
{
    private const string AsideSuffix = ".rokold";
    private const string GenreFrame = "TCON";
    private static readonly string[] SidecarExtensions = [".lrc", ".txt"];

    /// <inheritdoc />
    public Task PrepareAndPlaceAsync(ReplaceAlbumPlan plan, ReplacementPlacement placement, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => PrepareAndPlaceCore(plan, placement), cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> RollbackAsync(ReplacementPlacement placement, CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<string>>(() => RollbackCore(placement), cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> FinishAsync(ReplaceAlbumPlan plan, ReplacementPlacement placement, CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<string>>(() => FinishCoreAsync(plan, placement, cancellationToken), cancellationToken);
    }

    private void PrepareAndPlaceCore(ReplaceAlbumPlan plan, ReplacementPlacement placement)
    {
        foreach (TrackReplacement replacement in plan.Replacements)
            placement.Prepared.Add(Prepare(replacement.Rip, replacement.Destination, replacement.Track.ArtistName, replacement.Track.GenreName, plan));

        foreach (TrackAddition addition in plan.Additions)
            placement.Prepared.Add(Prepare(addition.Rip, addition.Destination, plan.Album!.ArtistName, plan.Album.GenreName, plan));

        foreach (LibraryTrack track in plan.Replacements.Select(r => r.Track).Concat(plan.RemovedTracks))
        {
            string aside = track.MusicFile + AsideSuffix;
            File.Move(track.MusicFile, aside);
            placement.MovedAside.Add((track.MusicFile, aside));
        }

        foreach (PreparedReplacementFile file in placement.Prepared)
        {
            File.Move(file.TempPath, file.Destination);
            placement.Placed.Add(file.Destination);
        }
    }

    private async Task<IReadOnlyList<string>> FinishCoreAsync(ReplaceAlbumPlan plan, ReplacementPlacement placement, CancellationToken cancellationToken)
    {
        List<string> warnings = [];
        DateTime now = time.GetUtcNow().UtcDateTime;

        foreach (string destination in placement.Placed)
            Try(warnings, $"set the date of '{destination}'", () => File.SetLastWriteTimeUtc(destination, now));

        foreach (LibraryTrack track in plan.RemovedTracks)
            await RecycleSidecarsAsync(track, warnings, cancellationToken).ConfigureAwait(false);

        foreach (TrackReplacement replacement in plan.Replacements)
            await MoveSidecarsAsync(replacement, warnings, cancellationToken).ConfigureAwait(false);

        if (plan.AlbumKeyChanges)
        {
            foreach (LibraryTrack track in plan.KeptTracks)
                Try(warnings, $"write the album tag of kept file '{track.MusicFile}' (Rok would split the album on rescan: fix the tag)", () => WriteAlbumTag(track.MusicFile, plan.NewAlbumName, now));
        }

        if (plan.Cover is { } cover)
            await ReplaceCoverAsync(cover, warnings, cancellationToken).ConfigureAwait(false);

        foreach ((string original, string aside) in placement.MovedAside)
        {
            RecycleResult result = await recycleBin.SendToRecycleBinAsync(aside, cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
                warnings.Add($"old file '{aside}' could not go to the Recycle Bin (code {result.ErrorCode}): delete it by hand, it was '{Path.GetFileName(original)}'");
        }

        if (RipFolderMarker.MarkImported(plan.RipFolder, time.GetLocalNow().DateTime) is null)
            warnings.Add($"rip folder '{plan.RipFolder}' could not be renamed with '{RipFolderMarker.ImportedMarker}': move it away or it will be offered again");

        return warnings;
    }

    private PreparedReplacementFile Prepare(RipFile rip, string destination, string artist, string? genre, ReplaceAlbumPlan plan)
    {
        string folder = Path.GetDirectoryName(destination)!;
        string tempPath = Path.Combine(folder, $"~rok-replace-{Guid.NewGuid():N}{Path.GetExtension(rip.Path)}");

        File.Copy(rip.Path, tempPath);
        PreparedReplacementFile prepared = new(tempPath, destination);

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
                    WriteGenre(file, genre);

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

    /// <summary>
    /// Writes the genre as text. TagLib turns a known name into its ID3v1 number ("(43)") when <c>Id3v2.Tag.UseNumericGenres</c> is on,
    /// a static shared by the whole process: the ID3v2 frame is written directly so that the static stays untouched.
    /// </summary>
    private static void WriteGenre(TagLib.File file, string? genre)
    {
        file.Tag.Genres = genre is null ? [] : [genre];

        if (file.GetTag(TagLib.TagTypes.Id3v2, false) is not TagLib.Id3v2.Tag id3v2)
            return;

        if (genre is null)
        {
            id3v2.RemoveFrames(GenreFrame);

            return;
        }

        TagLib.Id3v2.TextInformationFrame frame = TagLib.Id3v2.TextInformationFrame.Get(id3v2, GenreFrame, true);
        frame.Text = [genre];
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

    /// <summary>The lyrics of a removed track go to the Recycle Bin with it, before the new files take their names.</summary>
    private async Task RecycleSidecarsAsync(LibraryTrack track, List<string> warnings, CancellationToken cancellationToken)
    {
        string folder = Path.GetDirectoryName(track.MusicFile)!;
        string baseName = Path.GetFileNameWithoutExtension(track.MusicFile);

        foreach (string extension in SidecarExtensions)
        {
            string sidecar = Path.Combine(folder, baseName + extension);

            if (!File.Exists(sidecar))
                continue;

            RecycleResult result = await recycleBin.SendToRecycleBinAsync(sidecar, cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
                warnings.Add($"lyrics '{sidecar}' of a removed track could not go to the Recycle Bin (code {result.ErrorCode}): delete them by hand");
        }
    }

    private async Task ReplaceCoverAsync(CoverCopy cover, List<string> warnings, CancellationToken cancellationToken)
    {
        if (!File.Exists(cover.RipPath))
        {
            warnings.Add($"rip cover '{cover.RipPath}' is gone: the album keeps its cover");
            return;
        }

        foreach (string name in AlbumPicture.FileNames)
        {
            string old = Path.Combine(cover.TargetFolder, name);

            if (!File.Exists(old))
                continue;

            RecycleResult result = await recycleBin.SendToRecycleBinAsync(old, cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                warnings.Add($"old cover '{old}' could not go to the Recycle Bin (code {result.ErrorCode}): the rip cover was not copied");
                return;
            }
        }

        string extension = Path.GetExtension(cover.RipPath).ToLowerInvariant();
        string target = Path.Combine(cover.TargetFolder, "cover" + (extension == ".jpeg" ? ".jpg" : extension));

        Try(warnings, $"copy the rip cover '{cover.RipPath}'", () => File.Copy(cover.RipPath, target));
    }

    private static List<string> RollbackCore(ReplacementPlacement placement)
    {
        List<string> errors = [];

        foreach (string destination in placement.Placed)
            Try(errors, $"remove '{destination}'", () => File.Delete(destination));

        foreach ((string original, string aside) in placement.MovedAside)
            Try(errors, $"restore '{original}' from '{aside}'", () => File.Move(aside, original));

        foreach (PreparedReplacementFile file in placement.Prepared.Where(f => File.Exists(f.TempPath)))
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
}