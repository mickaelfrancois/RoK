using Rok.Application.Features.Artists.Merge;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class ArtistMergeComparisonTests
{
    private static ArtistMergeCard Card(long id, string name, string? mbid = null, string? style = null, string? country = null, int? formed = null, int? born = null, string? biography = null)
        => new(id, name, mbid, style, country, formed, born, null, biography, 1, 1, [], mbid is not null || biography is not null);

    private static ArtistMergePreview Preview(ArtistMergeCard source, ArtistMergeCard target)
        => new(source.Id, source.Name, target.Id, target.Name, 1, 1, [], [], [], [], EArtistMergePicture.None, source, target, new ArtistMergeEvidence(EArtistMergeLikeness.None, []), []);

    [Theory(DisplayName = "the_kept_value_wins_and_an_empty_kept_value_falls_back_to_the_merged_one")]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, false)]
    public void Survives_FollowsTheMergeRule(bool isKept, bool hasValue, bool otherHasValue, bool expected)
    {
        // Act
        bool survives = ArtistMergeComparison.Survives(isKept, hasValue, otherHasValue);

        // Assert
        Assert.Equal(expected, survives);
    }

    [Theory(DisplayName = "the_artist_named_in_the_biography_becomes_the_kept_one")]
    [InlineData(7, true)]
    [InlineData(9, false)]
    public void KeepFirstFromBiography_MergedArtistIsNamed_KeepsIt(long firstId, bool expected)
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(7, "Blink-182", biography: "Blink-182 is an American rock band."), Card(9, "Blink 182"));

        // Act
        bool? keepFirst = ArtistMergeComparison.KeepFirstFromBiography(preview, firstId);

        // Assert
        Assert.Equal(expected, keepFirst);
    }

    [Fact(DisplayName = "the_choice_stays_when_the_kept_artist_is_the_named_one")]
    public void KeepFirstFromBiography_KeptArtistIsNamed_ChangesNothing()
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(7, "Blink 182"), Card(9, "Blink-182", biography: "Blink-182 is an American rock band."));

        // Act
        bool? keepFirst = ArtistMergeComparison.KeepFirstFromBiography(preview, 7);

        // Assert
        Assert.Null(keepFirst);
        Assert.Equal(9, preview.BiographyNamedArtistId);
    }

    [Fact(DisplayName = "the_choice_stays_when_no_biography_names_an_artist")]
    public void KeepFirstFromBiography_NoArtistNamed_ChangesNothing()
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(7, "Prodigy"), Card(9, "The prodigy"));

        // Act
        bool? keepFirst = ArtistMergeComparison.KeepFirstFromBiography(preview, 7);

        // Assert
        Assert.Null(keepFirst);
    }

    [Fact(DisplayName = "the_first_artist_stays_on_the_left_when_it_is_the_merged_one")]
    public void Columns_FirstIsMerged_StaysOnTheLeft()
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(7, "Prodigy"), Card(9, "The prodigy"));

        // Act
        (ArtistMergeColumn first, ArtistMergeColumn second) = ArtistMergeComparison.Columns(preview, 7, false, false);

        // Assert
        Assert.Equal(7, first.Card.Id);
        Assert.False(first.IsKept);
        Assert.Equal(9, second.Card.Id);
        Assert.True(second.IsKept);
    }

    [Fact(DisplayName = "the_first_artist_stays_on_the_left_when_it_is_the_kept_one")]
    public void Columns_FirstIsKept_StaysOnTheLeft()
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(9, "The prodigy"), Card(7, "Prodigy"));

        // Act
        (ArtistMergeColumn first, ArtistMergeColumn second) = ArtistMergeComparison.Columns(preview, 7, false, false);

        // Assert
        Assert.Equal(7, first.Card.Id);
        Assert.True(first.IsKept);
        Assert.True(first.NameSurvives);
        Assert.Equal(9, second.Card.Id);
        Assert.False(second.IsKept);
        Assert.False(second.NameSurvives);
    }

    [Fact(DisplayName = "each_row_keeps_the_kept_value_or_falls_back_to_the_merged_one_when_the_kept_one_is_empty")]
    public void Columns_DecideEachRow()
    {
        // Arrange
        ArtistMergeCard merged = Card(7, "Prodigy", mbid: "2996c6a2", style: "Hip hop", country: "US", born: 1974, biography: "Albert Johnson");
        ArtistMergeCard kept = Card(9, "The prodigy", mbid: "4a4ee089", country: " ", formed: 1990);
        ArtistMergePreview preview = Preview(merged, kept);

        // Act
        (ArtistMergeColumn left, ArtistMergeColumn right) = ArtistMergeComparison.Columns(preview, 7, false, false);

        // Assert
        Assert.False(left.MusicBrainzIdSurvives);
        Assert.True(right.MusicBrainzIdSurvives);
        Assert.True(left.StyleSurvives);
        Assert.False(right.StyleSurvives);
        Assert.True(left.CountrySurvives);
        Assert.False(right.CountrySurvives);
        Assert.True(left.BiographySurvives);
        Assert.False(right.BiographySurvives);
        Assert.False(left.FormedYearSurvives);
        Assert.True(right.FormedYearSurvives);
        Assert.True(left.LifeYearsSurvive);
        Assert.False(right.LifeYearsSurvive);
    }

    [Theory(DisplayName = "the_kept_picture_wins_and_the_merged_picture_is_used_only_when_the_kept_one_has_none")]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, false, false)]
    public void Columns_PictureFollowsTheMergeRule(bool mergedHasPicture, bool keptHasPicture, bool expectedMerged, bool expectedKept)
    {
        // Arrange
        ArtistMergePreview preview = Preview(Card(7, "Prodigy"), Card(9, "The prodigy"));

        // Act
        (ArtistMergeColumn merged, ArtistMergeColumn kept) = ArtistMergeComparison.Columns(preview, 7, mergedHasPicture, keptHasPicture);

        // Assert
        Assert.Equal(expectedMerged, merged.PictureSurvives);
        Assert.Equal(expectedKept, kept.PictureSurvives);
    }

    [Theory(DisplayName = "the_official_name_differs_only_when_it_is_known_and_not_the_same_ignoring_case")]
    [InlineData("Prodigy", "The Prodigy", true)]
    [InlineData("The prodigy", "The Prodigy", false)]
    [InlineData("49ers", null, false)]
    [InlineData("49ers", " ", false)]
    public void OfficialNameDiffers_IgnoresCase(string name, string? officialName, bool expected)
    {
        // Act
        bool differs = ArtistMergeComparison.OfficialNameDiffers(name, officialName);

        // Assert
        Assert.Equal(expected, differs);
    }
}