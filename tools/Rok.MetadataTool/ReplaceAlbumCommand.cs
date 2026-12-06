using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Tag;
using Rok.Infrastructure.FileSystem;
using Rok.Infrastructure.LibraryHealth;
using Rok.Infrastructure.Repositories;
using Rok.Infrastructure.Tag;

namespace Rok.MetadataTool;

/// <summary>
/// Replaces the files of library albums by a new rip, keeping the albums and tracks of the database (identifiers,
/// listens, scores, playlists). The artist and the genre of the library always win; every other field comes from the rip.
/// </summary>
internal static class ReplaceAlbumCommand
{
    private const int ExitSuccess = 0;
    private const int ExitError = 1;
    private const int ExitRokOpen = 2;
    private const string ImportedMarker = " [imported]";
    private const string CaptureInProgressMarker = ".amzcap-capture-en-cours";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length < 2 || args.Contains("--help") || args.Contains("-h"))
        {
            PrintUsage();
            return args.Length < 2 ? ExitError : ExitSuccess;
        }

        string databasePath = args[0];
        string ripsRoot = args[1];
        bool apply = args.Contains("--apply");
        bool allowLower = args.Contains("--allow-lower");
        long? albumId = ReadAlbumId(args);
        string? albumNameChoice = ReadOption(args, "--album-name");

        if (albumNameChoice is not null and not "library" and not "rip")
        {
            Console.Error.WriteLine("--album-name expects 'library' or 'rip'.");
            return ExitError;
        }

        if (!File.Exists(databasePath))
        {
            Console.Error.WriteLine($"Database not found: {databasePath}");
            return ExitError;
        }

        if (!Directory.Exists(ripsRoot))
        {
            Console.Error.WriteLine($"Rip folder not found: {ripsRoot}");
            return ExitError;
        }

        if (apply && RokInstanceProbe.Detect(databasePath, IsInstalledRokDatabase(databasePath) ? null : () => []) != RokInstanceState.None)
        {
            Console.Error.WriteLine("Rok (or another program) is using the database. Close Rok, then retry.");
            return ExitRokOpen;
        }

        string connectionString = apply
            ? ToolDatabase.AnalysisWriteConnectionString(databasePath)
            : ToolDatabase.CanOpenImmutable(databasePath)
                ? ToolDatabase.ImmutableReadOnlyConnectionString(databasePath)
                : ToolDatabase.ReadOnlyConnectionString(databasePath);

        if (!ToolDatabase.ColumnExists(connectionString, "Artists", "renamePendingFrom"))
        {
            Console.Error.WriteLine("Database schema is out of date for this tool. Open the database once in Rok, then retry.");
            return ExitError;
        }

        List<string> ripFolders = FindAlbumFolders(ripsRoot);

        if (albumId is not null && ripFolders.Count != 1)
        {
            Console.Error.WriteLine($"--album-id needs a single ripped album folder; '{ripsRoot}' holds {ripFolders.Count}.");
            return ExitError;
        }

        Console.WriteLine($"Database : {databasePath}");
        Console.WriteLine($"Rips     : {ripsRoot} ({ripFolders.Count} album folder(s))");
        Console.WriteLine($"Mode     : {(apply ? "APPLY (files and database will be modified)" : "dry-run (nothing is written)")}");
        Console.WriteLine();

        TagService tagService = new(NullLogger<TagService>.Instance);
        using SqliteConnection connection = new(connectionString);
        AlbumReplacementRepository library = new(connection, TimeProvider.System);
        IReadOnlyList<LibraryAlbum> headers = await library.GetAlbumHeadersAsync().ConfigureAwait(false);
        RipFolderReader ripReader = new(tagService);
        AlbumReplacementRunner runner = new(new AlbumReplacementExecutor(tagService, new ShellRecycleBin(), TimeProvider.System), library);

        bool backupDone = false;
        int applied = 0;
        int blocked = 0;
        int failed = 0;

        foreach (string ripFolder in ripFolders)
        {
            if (IsCaptureInProgress(ripFolder))
            {
                Console.WriteLine($"== {ripFolder}");
                Console.WriteLine($"   SKIPPED: the rip is still in progress ({CaptureInProgressMarker} present)");
                Console.WriteLine();
                blocked++;
                continue;
            }

            RipFolderContent content = await ripReader.ReadAsync(ripFolder).ConfigureAwait(false);
            IReadOnlyList<RipFile> rips = content.Rips;
            IReadOnlyList<string> unreadable = content.Unreadable;

            IReadOnlyList<LibraryAlbum> candidates = albumId is { } id
                ? headers.Where(h => h.Id == id).ToList()
                : ReplaceAlbumPlanner.FindCandidates(rips, headers);

            LibraryAlbum? full = candidates.Count == 1 ? await library.GetAlbumAsync(candidates[0].Id).ConfigureAwait(false) : null;

            ReplaceAlbumPlan plan = full is not null
                ? ReplaceAlbumPlanner.Plan(ripFolder, rips, full, File.Exists, allowLower)
                : ReplaceAlbumPlanner.Unresolved(ripFolder, rips, candidates);

            if (unreadable.Count > 0)
                plan = plan with { Blockers = [.. plan.Blockers, new ReplaceBlocker(EReplaceBlocker.UnreadableRipFiles, string.Join(", ", unreadable))] };

            PrintPlan(plan);

            if (!plan.CanApply)
            {
                blocked++;
                continue;
            }

            if (!apply)
                continue;

            if (plan.AlbumNameDiffers)
            {
                string? chosen = ChooseAlbumName(plan, albumNameChoice);

                if (chosen is null)
                {
                    Console.WriteLine("   SKIPPED: unknown answer (1, 2 or Enter; or pass --album-name library|rip)");
                    Console.WriteLine();
                    blocked++;
                    continue;
                }

                plan = plan.WithAlbumName(chosen);
                Console.WriteLine($"   Album name applied: '{chosen}'{(plan.AlbumKeyChanges ? " (kept files get the new album tag)" : string.Empty)}");
            }

            if (!backupDone)
            {
                string backup = ToolDatabase.CreateBackup(databasePath, DateTime.Now);
                Console.WriteLine($"   Database backup: {backup}");
                backupDone = true;
            }

            ReplaceAlbumResult result = await runner.ApplyAsync(plan).ConfigureAwait(false);

            if (result.Applied)
            {
                applied++;
                Console.WriteLine("   APPLIED");

                string? marked = MarkImported(ripFolder);
                Console.WriteLine(marked is null
                    ? "   WARNING: could not rename the rip folder; move it away or the next run will see it again"
                    : $"   Rip folder renamed: {Path.GetFileName(marked)}");
            }
            else
            {
                failed++;
                Console.WriteLine($"   FAILED, nothing changed: {result.Error}");
            }

            foreach (string warning in result.Warnings)
                Console.WriteLine($"   WARNING: {warning}");

            Console.WriteLine();
        }

        Console.WriteLine($"Albums: {ripFolders.Count} | blocked: {blocked}{(apply ? $" | applied: {applied} | failed: {failed}" : string.Empty)}");

        if (apply && applied > 0)
            Console.WriteLine("Open Rok and run a library scan: it reads the new files into the same tracks.");

        return failed > 0 ? ExitError : ExitSuccess;
    }

    /// <summary>A running Rok only matters for its own database (and the files it can play); a copy elsewhere is only guarded by its lock.</summary>
    private static bool IsInstalledRokDatabase(string databasePath)
    {
        string packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");

        return Path.GetFullPath(databasePath).StartsWith(packages, StringComparison.OrdinalIgnoreCase);
    }

    private static long? ReadAlbumId(string[] args)
    {
        return long.TryParse(ReadOption(args, "--album-id"), out long id) ? id : null;
    }

    private static string? ReadOption(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);

        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    /// <summary>The album name to apply: from <c>--album-name</c>, otherwise asked on the console with the rip name as default; <c>null</c> on an unknown answer.</summary>
    private static string? ChooseAlbumName(ReplaceAlbumPlan plan, string? choice)
    {
        string library = plan.Album!.Name;
        string rip = plan.RipAlbumName;

        if (choice is not null)
            return choice == "library" ? library : rip;

        if (Console.IsInputRedirected)
            return rip;

        Console.WriteLine("   The album names differ. Which one to apply?");
        Console.WriteLine($"     1) library : '{library}'");
        Console.WriteLine($"     2) rip     : '{rip}'");
        Console.Write("   Choice [1/2, Enter = 2]: ");

        return Console.ReadLine()?.Trim() switch
        {
            "1" => library,
            "2" or "" => rip,
            _ => null,
        };
    }

    private static List<string> FindAlbumFolders(string root)
    {
        return Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
            .Prepend(root)
            .Where(folder => !IsImported(root, folder) && Directory.EnumerateFiles(folder).Any(RipFolderReader.IsAudio))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>A folder already applied, or inside one: its name ends with <see cref="ImportedMarker"/>.</summary>
    private static bool IsImported(string root, string folder)
    {
        return Path.GetRelativePath(root, folder)
            .Split(Path.DirectorySeparatorChar)
            .Any(segment => segment.EndsWith(ImportedMarker, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The ripper drops <see cref="CaptureInProgressMarker"/> next to the audio files while it writes the album.</summary>
    private static bool IsCaptureInProgress(string folder) => File.Exists(Path.Combine(folder, CaptureInProgressMarker));

    /// <summary>Renames an applied rip folder with <see cref="ImportedMarker"/>; returns the new path, or <c>null</c> when it fails.</summary>
    private static string? MarkImported(string folder)
    {
        string parent = Path.GetDirectoryName(folder.TrimEnd(Path.DirectorySeparatorChar))!;
        string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar));
        string target = Path.Combine(parent, name + ImportedMarker);

        if (Directory.Exists(target))
            target = Path.Combine(parent, $"{name} {DateTime.Now:yyyyMMdd-HHmmss}{ImportedMarker}");

        try
        {
            Directory.Move(folder, target);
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

    private static void PrintPlan(ReplaceAlbumPlan plan)
    {
        RipFile? first = plan.Replacements.Select(r => r.Rip).Concat(plan.Additions.Select(a => a.Rip)).FirstOrDefault();
        Console.WriteLine($"== {plan.RipFolder}");

        if (plan.Album is null)
        {
            foreach (ReplaceBlocker blocker in plan.Blockers)
                Console.WriteLine($"   BLOCKED: {FormatBlocker(blocker)}");

            Console.WriteLine();
            return;
        }

        string rename = plan.AlbumNameDiffers
            ? $"names differ: library '{plan.Album.Name}' / rip '{plan.RipAlbumName}' (rip by default, asked at --apply; --album-name library|rip)"
            : string.Equals(plan.Album.Name, plan.NewAlbumName, StringComparison.Ordinal)
                ? $"'{plan.Album.Name}' (unchanged)"
                : $"'{plan.Album.Name}' -> '{plan.NewAlbumName}' (letter case of the rip)";

        Console.WriteLine($"   Album #{plan.Album.Id} {rename}");
        Console.WriteLine($"   Artist '{plan.Album.ArtistName}' | genre '{plan.Album.GenreName}' (kept){(first is not null && first.Artist != plan.Album.ArtistName ? $" | rip artist '{first.Artist}' rewritten" : string.Empty)}");
        Console.WriteLine($"   Folder {plan.TargetFolder}");

        foreach (TrackReplacement r in plan.Replacements.OrderBy(r => r.Rip.TrackNumber))
            Console.WriteLine($"   REPLACE {Path.GetFileName(r.Track.MusicFile)} ({Kbps(r.Track.Bitrate)}) -> {Path.GetFileName(r.Destination)} ({Kbps(r.Rip.Bitrate)}) title {r.TitleScore:0.00}{(r.IsLowerQuality ? " LOWER BITRATE" : string.Empty)}");

        foreach (TrackReplacement r in plan.SkippedLowerQuality)
            Console.WriteLine($"   SKIP    {Path.GetFileName(r.Track.MusicFile)} ({Kbps(r.Track.Bitrate)}): rip '{Path.GetFileName(r.Rip.Path)}' is lower ({Kbps(r.Rip.Bitrate)}), use --allow-lower");

        foreach (TrackAddition a in plan.Additions)
            Console.WriteLine($"   ADD     {Path.GetFileName(a.Destination)} ({Kbps(a.Rip.Bitrate)}): no library track matches");

        foreach (LibraryTrack t in plan.KeptTracks.Where(t => plan.SkippedLowerQuality.All(s => s.Track.Id != t.Id)))
            Console.WriteLine($"   KEEP    {Path.GetFileName(t.MusicFile)} ({Kbps(t.Bitrate)}): no ripped file matches");

        foreach (ReplaceBlocker blocker in plan.Blockers)
            Console.WriteLine($"   BLOCKED: {FormatBlocker(blocker)}");

        Console.WriteLine();
    }

    private static string FormatBlocker(ReplaceBlocker blocker) => blocker.Kind switch
    {
        EReplaceBlocker.MultipleFolders => $"the library tracks span {blocker.Detail} folders",
        EReplaceBlocker.ArtistRenamePending => "an artist rename is still in progress in Rok",
        EReplaceBlocker.MultipleAlbumTags => "the ripped files carry more than one album tag",
        EReplaceBlocker.DestinationOccupied => $"'{blocker.Detail}' would overwrite a library file that is not replaced",
        EReplaceBlocker.RipInsideLibrary => $"the rip folder '{blocker.Detail}' is inside the library",
        EReplaceBlocker.PendingTagWrites => "the album has tag writes still waiting for their file",
        EReplaceBlocker.AlbumNameTaken => $"another album of the artist is already named '{blocker.Detail}'",
        EReplaceBlocker.UnreadableRipFiles => $"unreadable ripped file(s): {blocker.Detail}",
        EReplaceBlocker.NoRipFile => "the rip folder holds no audio file",
        EReplaceBlocker.Unresolved => blocker.Detail ?? "no library album matches",
        _ => blocker.Kind.ToString()
    };

    private static string Kbps(long bitrate) => $"{bitrate / 1000}k";

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: Rok.MetadataTool replace-album <database.sqlite> <rips folder> [--apply] [--allow-lower] [--album-id N] [--album-name library|rip]");
        Console.WriteLine();
        Console.WriteLine("  Replaces the files of library albums by a new rip. Each folder of audio files under");
        Console.WriteLine("  <rips folder> is one album. The rip is matched to the library album of the same artist");
        Console.WriteLine("  and name, and each ripped file to a track by title and duration.");
        Console.WriteLine();
        Console.WriteLine("  Kept: album and track identifiers, listens, scores, playlists, the artist and the genre");
        Console.WriteLine("  (rewritten in the new files when they differ). Taken from the rip: file names, title,");
        Console.WriteLine("  track number and every other tag. When the album names differ, --apply asks which one");
        Console.WriteLine("  to keep (the rip one by default). The old files go to the Recycle Bin and the rip");
        Console.WriteLine("  folder is renamed '<name> [imported]'; such folders are skipped by later runs, and so");
        Console.WriteLine("  is a folder holding the ripper marker '.amzcap-capture-en-cours'.");
        Console.WriteLine();
        Console.WriteLine("  Without --apply nothing is written. --apply needs Rok closed and backs the database up first.");
        Console.WriteLine("  Run a library scan in Rok afterwards.");
        Console.WriteLine();
        Console.WriteLine("  --allow-lower   Also replace a track when the new file has a lower bitrate.");
        Console.WriteLine("  --album-id N    Library album to replace, when the rip folder matches none or several.");
        Console.WriteLine("  --album-name X  Album name to keep when the names differ: library or rip (no question asked).");
    }
}