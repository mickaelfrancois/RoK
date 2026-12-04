using Rok.Application.Features.Artists.Merge;

namespace Rok.ApplicationTests.Features.Artists.Merge;

public class ArtistMergeEvidenceRulesTests
{
    [Theory(DisplayName = "normalize_title_lowers_strips_accents_brackets_and_punctuation")]
    [InlineData("Touch Me", "touch me")]
    [InlineData("Die Walküre", "die walkure")]
    [InlineData("Song (Remix)", "song")]
    [InlineData("Song [Live]", "song")]
    [InlineData("Song (Radio Edit) [Live]", "song")]
    [InlineData("  Rock'n'Roll,   Baby!  ", "rock n roll baby")]
    [InlineData("Été - Part 2", "ete part 2")]
    [InlineData("(Intro)", "")]
    [InlineData("   ", "")]
    public void NormalizeTitle_ReturnsTheComparableForm(string title, string expected)
    {
        // Act
        string result = ArtistMergeEvidenceRules.NormalizeTitle(title);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "names_are_close_when_equal_without_case_accents_article_and_punctuation")]
    [InlineData("The 49ers", "49ers", true)]
    [InlineData("Prodigy", "The prodigy", true)]
    [InlineData("AC/DC", "ACDC", true)]
    [InlineData("Beyoncé", "beyonce", true)]
    [InlineData("Muse", "Mute", false)]
    [InlineData("Theatre", "atre", false)]
    [InlineData("", "", false)]
    public void AreNamesClose_ComparesTheNames(string a, string b, bool expected)
    {
        // Act
        bool result = ArtistMergeEvidenceRules.AreNamesClose(a, b);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact(DisplayName = "a_shared_title_with_a_close_duration_makes_the_merge_probable")]
    public void Evaluate_SharedTitle_IsProbable()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Touch Me", 226)];
        List<(string Title, long Duration)> target = [("Touch me", 221), ("Die walküre", 218)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("The 49ers", "49ers", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.Probable, result.Likeness);
        Assert.Equal(new ArtistMergeCommonTitle("Touch Me", 226, 221), Assert.Single(result.CommonTitles));
    }

    [Fact(DisplayName = "a_shared_title_with_durations_more_than_ten_seconds_apart_is_not_common")]
    public void Evaluate_DurationTooFar_IsNotCommon()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Touch Me", 232)];
        List<(string Title, long Duration)> target = [("Touch me", 221)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.None, result.Likeness);
        Assert.Empty(result.CommonTitles);
    }

    [Fact(DisplayName = "a_duration_difference_of_exactly_ten_seconds_is_common")]
    public void Evaluate_DurationAtTolerance_IsCommon()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Touch Me", 231)];
        List<(string Title, long Duration)> target = [("Touch me", 221)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.Probable, result.Likeness);
    }

    [Fact(DisplayName = "an_unknown_duration_does_not_prevent_a_common_title")]
    public void Evaluate_ZeroDuration_IsIgnored()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Touch Me", 0)];
        List<(string Title, long Duration)> target = [("Touch me", 400)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.Probable, result.Likeness);
        Assert.Equal(new ArtistMergeCommonTitle("Touch Me", 0, 400), Assert.Single(result.CommonTitles));
    }

    [Fact(DisplayName = "close_names_without_shared_titles_make_the_merge_possible")]
    public void Evaluate_CloseNamesOnly_IsPossible()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Firestarter", 280)];
        List<(string Title, long Duration)> target = [("Breathe", 335)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Prodigy", "The prodigy", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.Possible, result.Likeness);
        Assert.Empty(result.CommonTitles);
    }

    [Fact(DisplayName = "different_names_without_shared_titles_give_no_likeness")]
    public void Evaluate_NothingShared_IsNone()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Uprising", 304)];
        List<(string Title, long Duration)> target = [("Breathe", 335)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Muse", "Mute", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.None, result.Likeness);
        Assert.Empty(result.CommonTitles);
    }

    [Fact(DisplayName = "at_most_five_common_titles_are_listed_sorted_by_title")]
    public void Evaluate_ManyCommonTitles_ListsFiveSorted()
    {
        // Arrange
        string[] titles = ["Golf", "Echo", "Alpha", "Foxtrot", "Delta", "Charlie", "Bravo"];
        List<(string Title, long Duration)> source = titles.Select(t => (t, 200L)).ToList();
        List<(string Title, long Duration)> target = titles.Select(t => (t.ToUpperInvariant(), 201L)).ToList();

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(["Alpha", "Bravo", "Charlie", "Delta", "Echo"], result.CommonTitles.Select(t => t.Title));
    }

    [Fact(DisplayName = "a_title_found_several_times_is_listed_once_with_the_first_source_title")]
    public void Evaluate_DuplicateTitles_AreListedOnce()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("Touch Me", 226), ("Touch me (Live)", 230), ("Touch Me", 500)];
        List<(string Title, long Duration)> target = [("touch me", 221), ("Touch Me [Remastered]", 224)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(new ArtistMergeCommonTitle("Touch Me", 226, 221), Assert.Single(result.CommonTitles));
    }

    [Fact(DisplayName = "a_title_left_empty_after_normalization_is_never_common")]
    public void Evaluate_EmptyNormalizedTitle_IsIgnored()
    {
        // Arrange
        List<(string Title, long Duration)> source = [("(Intro)", 60)];
        List<(string Title, long Duration)> target = [("[Intro]", 60)];

        // Act
        ArtistMergeEvidence result = ArtistMergeEvidenceRules.Evaluate("Alpha", "Omega", source, target);

        // Assert
        Assert.Equal(EArtistMergeLikeness.None, result.Likeness);
    }
}