using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.ApplicationTests.Features.LibraryHealth;

internal static class HealthRows
{
    public static HealthTrackRow Track(
        long id,
        long? artistId = 1,
        string title = "Song",
        long duration = 200,
        long? albumId = null,
        bool albumIsBestOf = false,
        bool albumIsLive = false,
        bool albumIsCompilation = false,
        bool isLive = false,
        string file = "a.mp3",
        int bitrate = 320,
        long size = 8_000_000)
    {
        return new HealthTrackRow(
            id,
            title,
            artistId,
            "Artist",
            albumId,
            albumId.HasValue ? $"Album {albumId}" : null,
            albumIsBestOf,
            albumIsLive,
            albumIsCompilation,
            isLive,
            duration,
            file,
            bitrate,
            size,
            44100,
            16,
            1,
            null);
    }

    public static HealthArtistRow Artist(long id, string name, int trackCount = 1)
    {
        return new HealthArtistRow(id, name, null, trackCount, 1);
    }
}