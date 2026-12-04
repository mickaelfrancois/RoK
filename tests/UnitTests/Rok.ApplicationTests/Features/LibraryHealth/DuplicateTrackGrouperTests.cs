using System.Diagnostics;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class DuplicateTrackGrouperTests
{
    [Fact(DisplayName = "same_title_artist_within_two_seconds_forms_a_group")]
    public void Group_SameTitleArtistTwoSecondsApart_FormsOneGroup()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, title: "Hello ", duration: 200, albumId: 10),
            HealthRows.Track(2, title: "hello", duration: 202, albumId: 10)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Files.Count);
    }

    [Fact(DisplayName = "three_seconds_apart_is_not_a_duplicate")]
    public void Group_ThreeSecondsApart_ReturnsNoGroup()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, duration: 200, albumId: 10),
            HealthRows.Track(2, duration: 203, albumId: 10)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "chained_durations_form_a_single_group")]
    public void Group_ChainedDurations_FormsSingleGroupOfThree()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, duration: 100, albumId: 10),
            HealthRows.Track(2, duration: 102, albumId: 10),
            HealthRows.Track(3, duration: 104, albumId: 10)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        var group = Assert.Single(groups);
        Assert.Equal(3, group.Files.Count);
    }

    [Fact(DisplayName = "different_artist_ids_never_group")]
    public void Group_DifferentArtistIds_ReturnsNoGroup()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, artistId: 1, albumId: 10),
            HealthRows.Track(2, artistId: 2, albumId: 10)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "null_artist_or_empty_title_is_ignored")]
    public void Group_NullArtistOrEmptyTitle_IsIgnored()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, artistId: null),
            HealthRows.Track(2, artistId: null),
            HealthRows.Track(3, title: " "),
            HealthRows.Track(4, title: string.Empty)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "two_files_in_same_album_report_the_whole_group")]
    public void Group_TwoFilesInSameAlbumAndOneElsewhere_ReportsAllThreeFiles()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10),
            HealthRows.Track(2, albumId: 10),
            HealthRows.Track(3, albumId: 11)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        var group = Assert.Single(groups);
        Assert.Equal([1L, 2L, 3L], group.Files.Select(file => file.TrackId).Order());
    }

    [Fact(DisplayName = "a_group_spread_over_different_albums_is_not_reported")]
    public void Group_EachFileInADifferentAlbum_ReturnsNoGroup()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, albumId: 10),
            HealthRows.Track(2, albumId: 11),
            HealthRows.Track(3, albumId: 12)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "files_without_album_are_not_reported")]
    public void Group_FilesWithoutAlbum_ReturnsNoGroup()
    {
        var tracks = new[]
        {
            HealthRows.Track(1),
            HealthRows.Track(2)
        };

        var groups = DuplicateTrackGrouper.Group(tracks);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "grouping_and_matching_scale_to_library_size")]
    public void Group_LargeLibrary_FinishesUnderThreshold()
    {
        var tracks = new List<HealthTrackRow>(45_000);

        for (var i = 0; i < 45_000; i++)
        {
            tracks.Add(HealthRows.Track(i, artistId: i % 1500, title: $"Title {i % 15_000}", duration: 180 + (i % 7), albumId: i % 1500));
        }

        var stopwatch = Stopwatch.StartNew();
        var groups = DuplicateTrackGrouper.Group(tracks);
        stopwatch.Stop();

        Assert.NotEmpty(groups);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"took {stopwatch.Elapsed}");
    }
}