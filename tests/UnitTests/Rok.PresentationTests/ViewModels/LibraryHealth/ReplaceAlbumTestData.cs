using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

internal static class ReplaceAlbumTestData
{
    public const string RipFolder = "D:\\Rips\\Album";

    public const string LibraryFolder = "C:\\Music\\Artist\\Album";

    public static LibraryTrack TrackOf(long id, string title, int number, long durationSeconds = 200, long bitrate = 128_000)
    {
        return new LibraryTrack(id, title, number, durationSeconds, bitrate, $"{LibraryFolder}\\{number:00} {title}.mp3", "Artist", "Rock");
    }

    public static RipFile RipOf(string title, int number, int durationSeconds = 200, int bitrate = 320_000, string album = "Album")
    {
        return new RipFile($"{RipFolder}\\{number:00} {title}.flac", title, number, durationSeconds, bitrate, "Artist", album);
    }

    public static LibraryAlbum AlbumOf(IReadOnlyList<LibraryTrack> tracks, bool pendingTagWrites = false)
    {
        return new LibraryAlbum(10, "Album", "Artist", "Rock", false, tracks, pendingTagWrites);
    }

    public static AlbumReplacementPreview Preview(
        LibraryAlbum album,
        IReadOnlyList<RipFile> rips,
        IReadOnlyDictionary<long, string?>? forced = null,
        bool whole = false,
        bool suggestWhole = false)
    {
        var options = new ReplacePlanOptions(false, forced ?? new Dictionary<long, string?>(), []) { ReplaceWholeAlbum = whole };
        var plan = ReplaceAlbumPlanner.Plan(RipFolder, rips, album, _ => false, options);

        return new AlbumReplacementPreview(
            plan,
            new RipFolderContent(rips, []),
            ReplaceAlbumPlanner.PlanKey(plan),
            new BitrateRange(128, 128),
            new BitrateRange(128, 320))
        {
            WholeReplacementSuggested = suggestWhole && !whole
        };
    }
}