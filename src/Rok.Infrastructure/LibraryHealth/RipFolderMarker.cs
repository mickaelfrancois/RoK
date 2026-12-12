namespace Rok.Infrastructure.LibraryHealth;

/// <summary>Marks a rip folder as applied by renaming it with <see cref="ImportedMarker"/>, so it is not picked again.</summary>
public static class RipFolderMarker
{
    /// <summary>Suffix of the name of a rip folder already applied.</summary>
    public const string ImportedMarker = " [imported]";

    /// <summary>Name of the file the ripper leaves at the root of a rip folder while the capture is running.</summary>
    public const string CaptureInProgressMarker = ".amzcap-capture-en-cours";

    /// <summary>Whether <paramref name="folder"/>, or one of its parents below <paramref name="root"/>, ends with <see cref="ImportedMarker"/>.</summary>
    /// <param name="root">Folder the search starts from.</param>
    /// <param name="folder">Folder to test.</param>
    public static bool IsImported(string root, string folder)
    {
        return Path.GetRelativePath(root, folder)
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment.EndsWith(ImportedMarker, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Renames an applied rip folder with <see cref="ImportedMarker"/>, with a time stamp when the name is taken.</summary>
    /// <param name="folder">Folder of the rip.</param>
    /// <param name="now">Local time, used for the time stamp.</param>
    /// <returns>The new path, or <see langword="null"/> when the folder could not be renamed.</returns>
    public static string? MarkImported(string folder, DateTime now)
    {
        string trimmed = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? parent = Path.GetDirectoryName(trimmed);

        if (parent is null || !Directory.Exists(trimmed))
            return null;

        string name = Path.GetFileName(trimmed);

        if (name.EndsWith(ImportedMarker, StringComparison.OrdinalIgnoreCase))
            return trimmed;

        string target = Path.Combine(parent, name + ImportedMarker);

        if (Directory.Exists(target))
            target = Path.Combine(parent, $"{name} {now:yyyyMMdd-HHmmss}{ImportedMarker}");

        try
        {
            Directory.Move(trimmed, target);

            return target;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}