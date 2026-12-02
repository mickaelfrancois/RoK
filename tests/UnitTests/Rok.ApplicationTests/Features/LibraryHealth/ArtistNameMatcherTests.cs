using System.Diagnostics;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class ArtistNameMatcherTests
{
    [Theory(DisplayName = "one_edit_detects_substitution_insertion_deletion")]
    [InlineData("helloween", "halloween")]
    [InlineData("lavillier", "lavilliers")]
    [InlineData("lavilliers", "lavillier")]
    [InlineData("xlavillier", "lavillier")]
    public void IsWithinOneEdit_OneEdit_ReturnsTrue(string first, string second)
    {
        Assert.True(ArtistNameMatcher.IsWithinOneEdit(first, second));
    }

    [Theory(DisplayName = "two_edits_or_identical_are_not_within_one_edit")]
    [InlineData("helloween", "hxlloxeen")]
    [InlineData("abcdef", "abcdefgh")]
    [InlineData("abcdef", "abcdef")]
    public void IsWithinOneEdit_ZeroOrTwoEdits_ReturnsFalse(string first, string second)
    {
        Assert.False(ArtistNameMatcher.IsWithinOneEdit(first, second));
    }

    [Fact(DisplayName = "near_names_are_reported_as_to_check")]
    public void Match_OneEditApart_ReportsToCheckPair()
    {
        var artists = new[]
        {
            HealthRows.Artist(1, "Lavillier"),
            HealthRows.Artist(2, "Lavilliers", trackCount: 9)
        };

        var groups = ArtistNameMatcher.Match(artists);

        var group = Assert.Single(groups);
        Assert.Equal(EArtistNameMatch.ToCheck, group.Match);
        Assert.Equal(2, group.Artists[0].ArtistId);
    }

    [Fact(DisplayName = "two_edits_or_short_names_are_not_near")]
    public void Match_ShortNamesOrTwoEdits_ReturnsNoPair()
    {
        var artists = new[]
        {
            HealthRows.Artist(1, "Abba"),
            HealthRows.Artist(2, "Abbe"),
            HealthRows.Artist(3, "Beatles"),
            HealthRows.Artist(4, "Beetlxs")
        };

        var groups = ArtistNameMatcher.Match(artists);

        Assert.Empty(groups);
    }

    [Fact(DisplayName = "same_key_forms_a_probable_group")]
    public void Match_SameKey_ReportsProbableGroup()
    {
        var artists = new[]
        {
            HealthRows.Artist(1, "Beatles"),
            HealthRows.Artist(2, "The beatles"),
            HealthRows.Artist(3, "...")
        };

        var groups = ArtistNameMatcher.Match(artists);

        var group = Assert.Single(groups);
        Assert.Equal(EArtistNameMatch.Probable, group.Match);
        Assert.Equal(2, group.Artists.Count);
    }

    [Fact(DisplayName = "names_in_same_probable_group_are_not_reported_as_near_pair")]
    public void Match_SameProbableGroup_IsNotAlsoANearPair()
    {
        var artists = new[]
        {
            HealthRows.Artist(1, "Helloween"),
            HealthRows.Artist(2, "The Helloween")
        };

        var groups = ArtistNameMatcher.Match(artists);

        Assert.DoesNotContain(groups, g => g.Match == EArtistNameMatch.ToCheck);
        Assert.Single(groups, g => g.Match == EArtistNameMatch.Probable);
    }

    [Fact(DisplayName = "grouping_and_matching_scale_to_library_size")]
    public void Match_LargeArtistList_FinishesUnderThreshold()
    {
        var artists = new List<HealthArtistRow>(3_000);

        for (var i = 0; i < 3_000; i++)
        {
            artists.Add(HealthRows.Artist(i, $"Artist number {i * 7919 % 100_003}"));
        }

        var stopwatch = Stopwatch.StartNew();
        var groups = ArtistNameMatcher.Match(artists);
        stopwatch.Stop();

        Assert.NotNull(groups);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"took {stopwatch.Elapsed}");
    }
}