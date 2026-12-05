using Rok.Shared;

namespace Rok.Application.Features.LibraryHealth.Deletion;

/// <summary>Decides what an album deletion sends to the recycle bin: a whole folder when it only holds the album, otherwise the track files.</summary>
public static class AlbumDeletionPlanner
{
    private static readonly HashSet<string> AnnexExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff",
        ".cue", ".log", ".nfo", ".m3u", ".m3u8", ".txt", ".lrc", ".sfv", ".md5", ".accurip", ".ffp",
    };

    private static readonly HashSet<string> AnnexNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "desktop.ini", "Thumbs.db", ".DS_Store",
    };

    /// <summary>Lists the folders whose content must be read from disk to build the plan.</summary>
    /// <param name="trackPaths">The audio file paths of the album tracks.</param>
    /// <returns>The distinct track folders, plus the common parent when it is the direct parent of two or more of them.</returns>
    public static IReadOnlyList<string> CandidateFolders(IEnumerable<string> trackPaths)
    {
        var trackFolders = TrackFolders(trackPaths);
        var parent = CommonParent(trackFolders);

        if (parent is null || trackFolders.Contains(parent, StringComparer.OrdinalIgnoreCase))
        {
            return trackFolders;
        }

        return [parent, .. trackFolders];
    }

    /// <summary>Tells whether a path is a library root or lies under one.</summary>
    /// <param name="path">The path to test.</param>
    /// <param name="libraryRoots">The library root folders.</param>
    /// <returns><c>true</c> when the path is inside the library.</returns>
    public static bool IsInsideLibrary(string path, IEnumerable<string> libraryRoots)
    {
        var normalized = Normalize(path);

        foreach (var root in libraryRoots)
        {
            if (IsSameOrUnder(normalized, Normalize(root)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Builds the deletion plan of an album.</summary>
    /// <param name="tracks">Every track of the album, not only the ones with a quality defect.</param>
    /// <param name="diskContents">The recursive disk content of each candidate folder, keyed by folder path. A folder missing from the map is never sent whole.</param>
    /// <param name="libraryRoots">The library root folders. When empty, no folder is ever sent whole (fail closed): only track files.</param>
    /// <returns>The targets to send to the recycle bin and the tracks they cover.</returns>
    public static AlbumDeletionPlan Plan(IReadOnlyList<AlbumTrackFile> tracks, IReadOnlyDictionary<string, IReadOnlyList<DiskFile>> diskContents, IReadOnlyCollection<string> libraryRoots)
    {
        var withPath = tracks.Where(track => !string.IsNullOrWhiteSpace(track.Path)).ToList();

        if (withPath.Count == 0)
        {
            return AlbumDeletionPlan.Empty;
        }

        var contents = new Dictionary<string, IReadOnlyList<DiskFile>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (folder, files) in diskContents)
        {
            contents[Normalize(folder)] = files;
        }

        var albumFiles = withPath.Select(track => Normalize(track.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var trackFolders = TrackFolders(withPath.Select(track => track.Path));
        var roots = libraryRoots.Select(Normalize).ToList();
        var parent = CommonParent(trackFolders);
        var targets = new List<DeletionTarget>();

        if (parent is not null && TryFolderTarget(parent, contents, albumFiles, roots, out var parentTarget))
        {
            targets.Add(parentTarget);
        }
        else
        {
            foreach (var folder in trackFolders)
            {
                if (TryFolderTarget(folder, contents, albumFiles, roots, out var folderTarget))
                {
                    targets.Add(folderTarget);

                    continue;
                }

                targets.AddRange(FileTargets(folder, withPath, contents));
            }

            targets = RemoveNestedTargets(targets);
        }

        var trackIds = withPath.Select(track => track.TrackId).ToList();

        return new AlbumDeletionPlan(targets, trackIds, targets.Sum(target => target.FileCount), targets.Sum(target => target.Size));
    }

    private static bool TryFolderTarget(string folder, Dictionary<string, IReadOnlyList<DiskFile>> contents, HashSet<string> albumFiles, List<string> roots, out DeletionTarget target)
    {
        target = null!;

        if (roots.Count == 0 || IsProtected(folder, roots) || !contents.TryGetValue(folder, out var files) || !IsOwnedByAlbum(files, albumFiles))
        {
            return false;
        }

        target = new DeletionTarget(folder, EDeletionTargetKind.Folder, files.Count, files.Sum(file => file.Size));

        return true;
    }

    private static List<DeletionTarget> FileTargets(string folder, List<AlbumTrackFile> tracks, Dictionary<string, IReadOnlyList<DiskFile>> contents)
    {
        contents.TryGetValue(folder, out var files);

        var targets = new List<DeletionTarget>();

        foreach (var track in tracks)
        {
            var trackFolder = Path.GetDirectoryName(track.Path);

            if (string.IsNullOrEmpty(trackFolder) || !string.Equals(Normalize(trackFolder), folder, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var normalizedPath = Normalize(track.Path);
            var onDisk = files?.FirstOrDefault(file => string.Equals(Normalize(file.Path), normalizedPath, StringComparison.OrdinalIgnoreCase));

            targets.Add(new DeletionTarget(normalizedPath, EDeletionTargetKind.File, 1, onDisk?.Size ?? track.Size));
        }

        return targets;
    }

    private static List<DeletionTarget> RemoveNestedTargets(List<DeletionTarget> targets)
    {
        var folders = targets.Where(target => target.Kind == EDeletionTargetKind.Folder).Select(target => target.Path).ToList();

        return targets
            .Where(target => !folders.Any(folder => !string.Equals(folder, target.Path, StringComparison.OrdinalIgnoreCase) && IsSameOrUnder(target.Path, folder)))
            .ToList();
    }

    private static bool IsOwnedByAlbum(IReadOnlyList<DiskFile> files, HashSet<string> albumFiles)
    {
        foreach (var file in files)
        {
            if (!albumFiles.Contains(Normalize(file.Path)) && !IsKnownAnnex(file.Path))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsKnownAnnex(string path)
    {
        var extension = Path.GetExtension(path);

        if (!string.IsNullOrEmpty(extension) && AnnexExtensions.Contains(extension))
        {
            return true;
        }

        return AnnexNames.Contains(Path.GetFileName(path));
    }

    private static bool IsProtected(string folder, List<string> roots)
    {
        var driveRoot = Path.GetPathRoot(folder);

        if (string.IsNullOrEmpty(driveRoot) || string.Equals(driveRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), folder, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var root in roots)
        {
            if (IsSameOrUnder(root, folder))
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> TrackFolders(IEnumerable<string> trackPaths)
    {
        return trackPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.GetDirectoryName(path))
            .Where(folder => !string.IsNullOrEmpty(folder))
            .Select(folder => Normalize(folder!))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? CommonParent(List<string> trackFolders)
    {
        var candidates = trackFolders
            .Select(folder => Path.GetDirectoryName(folder))
            .Where(parent => !string.IsNullOrEmpty(parent))
            .Select(parent => Normalize(parent!))
            .GroupBy(parent => parent, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() >= 2);

        foreach (var candidate in candidates)
        {
            if (trackFolders.All(folder => IsSameOrUnder(folder, candidate.Key)))
            {
                return candidate.Key;
            }
        }

        return null;
    }

    private static bool IsSameOrUnder(string path, string ancestor)
    {
        return string.Equals(path, ancestor, StringComparison.OrdinalIgnoreCase)
               || path.StartsWith(ancestor + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}