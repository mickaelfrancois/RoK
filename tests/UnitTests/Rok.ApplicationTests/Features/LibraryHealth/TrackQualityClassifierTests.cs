using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class TrackQualityClassifierTests
{
    [Theory(DisplayName = "lossy_bitrate_gives_the_expected_quality")]
    [InlineData(127_000, EQualityIssueKind.Low)]
    [InlineData(127_600, EQualityIssueKind.Medium)]
    [InlineData(128_000, EQualityIssueKind.Medium)]
    [InlineData(64_000, EQualityIssueKind.Low)]
    public void Classify_LossyBitrate_GivesTheExpectedQuality(int bitrate, EQualityIssueKind expected)
    {
        // Arrange
        var track = HealthRows.Track(1, file: "a.mp3", bitrate: bitrate);

        // Act
        var kind = TrackQualityClassifier.Classify(track);

        // Assert
        Assert.Equal(expected, kind);
    }

    [Theory(DisplayName = "lossy_file_above_128_kbps_is_fine")]
    [InlineData(129_000)]
    [InlineData(320_000)]
    public void Classify_LossyAbove128_IsFine(int bitrate)
    {
        // Arrange
        var track = HealthRows.Track(1, file: "a.mp3", bitrate: bitrate);

        // Act
        var kind = TrackQualityClassifier.Classify(track);

        // Assert
        Assert.Null(kind);
    }

    [Theory(DisplayName = "unknown_bitrate_is_ignored")]
    [InlineData(0, "a.mp3")]
    [InlineData(-1, "a.mp3")]
    [InlineData(0, "a.flac")]
    public void Classify_UnknownBitrate_IsIgnored(int bitrate, string file)
    {
        // Arrange
        var track = HealthRows.Track(1, file: file, bitrate: bitrate);

        // Act
        var kind = TrackQualityClassifier.Classify(track);

        // Assert
        Assert.Null(kind);
    }

    [Theory(DisplayName = "lossless_file_is_suspect_only_under_200_kbps")]
    [InlineData(199_000, true)]
    [InlineData(200_000, false)]
    [InlineData(96_000, true)]
    [InlineData(900_000, false)]
    public void Classify_LosslessBitrate_IsSuspectUnder200(int bitrate, bool suspect)
    {
        // Arrange
        var track = HealthRows.Track(1, file: "a.flac", bitrate: bitrate);
        EQualityIssueKind? expected = suspect ? EQualityIssueKind.SuspectLossless : null;

        // Act
        var kind = TrackQualityClassifier.Classify(track);

        // Assert
        Assert.Equal(expected, kind);
    }

    [Fact(DisplayName = "low_track_puts_the_album_in_low_only")]
    public void FindAlbums_LowAndMediumInSameAlbum_ListsTheAlbumInLowOnly()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10, bitrate: 96_000),
            HealthRows.Track(2, albumId: 10, bitrate: 128_000),
            HealthRows.Track(3, albumId: 10, bitrate: 128_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        var album = Assert.Single(albums);
        Assert.Equal(EQualityIssueKind.Low, album.Kind);
        Assert.Equal(1, album.AffectedCount);
        Assert.Equal(3, album.TrackCount);
        Assert.Equal(96, album.MinKbps);
        Assert.Equal(128, album.MaxKbps);
    }

    [Fact(DisplayName = "album_of_128_kbps_files_is_listed_in_medium")]
    public void FindAlbums_Only128Kbps_ListsTheAlbumInMedium()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10, bitrate: 128_000),
            HealthRows.Track(2, albumId: 10, bitrate: 128_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        var album = Assert.Single(albums);
        Assert.Equal(EQualityIssueKind.Medium, album.Kind);
        Assert.Equal(2, album.AffectedCount);
        Assert.Equal(2, album.TrackCount);
        Assert.Equal(128, album.MinKbps);
        Assert.Equal(128, album.MaxKbps);
    }

    [Fact(DisplayName = "album_row_takes_the_album_artist_and_flags_a_compilation")]
    public void FindAlbums_AlbumRows_GiveTheArtistAndTheCompilation()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, artistId: 5, albumId: 10, bitrate: 96_000),
            HealthRows.Track(2, artistId: 5, albumId: 10, bitrate: 96_000),
            HealthRows.Track(3, artistId: 6, albumId: 10, bitrate: 96_000),
            HealthRows.Track(4, artistId: 7, albumId: 20, bitrate: 96_000)
        };
        HealthAlbumRow[] albums =
        [
            new(10, "Album 10", @"D:\Music\10", 2001, null, 6, "Album Artist"),
            new(20, "Album 20", @"D:\Music\20", 2005, null, null, null)
        ];

        // Act
        var rows = TrackQualityClassifier.FindAlbums(tracks, albums);

        // Assert
        var album = rows.Single(row => row.AlbumId == 10);
        Assert.Equal(6, album.ArtistId);
        Assert.Equal("Album Artist", album.ArtistName);
        Assert.False(album.IsCompilation);
        var compilation = rows.Single(row => row.AlbumId == 20);
        Assert.True(compilation.IsCompilation);
        Assert.Null(compilation.ArtistId);
    }

    [Fact(DisplayName = "suspect_lossless_is_listed_independently_of_low")]
    public void FindAlbums_LowAndSuspectInSameAlbum_ListsBothRows()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10, bitrate: 96_000),
            HealthRows.Track(2, albumId: 10, file: "b.flac", bitrate: 150_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        Assert.Equal([EQualityIssueKind.Low, EQualityIssueKind.SuspectLossless], albums.Select(a => a.Kind));
        Assert.Equal(96, albums[0].MaxKbps);
        Assert.Equal(150, albums[1].MinKbps);
        Assert.Equal(150, albums[1].MaxKbps);
        Assert.Equal(2, Assert.Single(albums[1].Tracks).TrackId);
    }

    [Fact(DisplayName = "mixed_album_lists_only_the_affected_tracks")]
    public void FindAlbums_MixedAlbum_ListsOnlyTheAffectedTracks()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, title: "Bad", albumId: 10, file: "bad.mp3", bitrate: 112_000),
            HealthRows.Track(2, title: "Worse", albumId: 10, file: "worse.mp3", bitrate: 64_000),
            HealthRows.Track(3, title: "Good", albumId: 10, file: "good.mp3", bitrate: 320_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        var album = Assert.Single(albums);
        Assert.Equal(2, album.AffectedCount);
        Assert.Equal(3, album.TrackCount);
        Assert.Equal(64, album.MinKbps);
        Assert.Equal(320, album.MaxKbps);
        Assert.Equal(10, album.AlbumId);
        Assert.Equal("Album 10", album.AlbumName);
        Assert.Equal("Artist", album.ArtistName);
        Assert.Equal([1L, 2L], album.Tracks.Select(t => t.TrackId).Order());
        Assert.Contains(album.Tracks, t => t is { TrackId: 2, Title: "Worse", Path: "worse.mp3", Kbps: 64 });
    }

    [Fact(DisplayName = "tracks_without_album_form_one_row_without_album_name")]
    public void FindAlbums_TracksWithoutAlbum_FormOneRow()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: null, bitrate: 96_000),
            HealthRows.Track(2, albumId: null, bitrate: 64_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        var album = Assert.Single(albums);
        Assert.Null(album.AlbumId);
        Assert.Null(album.AlbumName);
        Assert.Equal(2, album.AffectedCount);
    }

    [Fact(DisplayName = "rows_are_sorted_by_affected_count_then_album_name")]
    public void FindAlbums_SortsByAffectedCountThenAlbumName()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 30, bitrate: 96_000),
            HealthRows.Track(2, albumId: 20, bitrate: 96_000),
            HealthRows.Track(3, albumId: 10, bitrate: 96_000),
            HealthRows.Track(4, albumId: 10, bitrate: 96_000)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        Assert.Equal([10L, 20L, 30L], albums.Select(a => a.AlbumId!.Value));
    }

    [Fact(DisplayName = "album_of_good_files_is_not_listed")]
    public void FindAlbums_GoodFiles_ReturnsNothing()
    {
        // Arrange
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10, bitrate: 320_000),
            HealthRows.Track(2, albumId: 10, file: "b.flac", bitrate: 900_000),
            HealthRows.Track(3, albumId: 10, bitrate: 0)
        };

        // Act
        var albums = TrackQualityClassifier.FindAlbums(tracks, []);

        // Assert
        Assert.Empty(albums);
    }
}