using Rok.Application.Features.Artists.Merge;

namespace Rok.ApplicationTests.Features.Artists.Merge;

public class ArtistBiographyNameRuleTests
{
    private static ArtistBiographyCandidate Artist(long id, string name, string? biography = null) => new(id, name, biography);

    [Fact(DisplayName = "the_artist_whose_spelling_the_biography_writes_is_named")]
    public void FindNamedArtist_BiographyWritesOneSpelling_NamesIt()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "Motley crue", "Mötley Crüe is an American heavy metal band formed in Los Angeles."),
            Artist(2, "Mötley crüe"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Equal(2, named);
    }

    [Fact(DisplayName = "case_is_ignored_but_punctuation_tells_the_names_apart")]
    public void FindNamedArtist_CaseDiffers_PunctuationDecides()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "Blink 182", "Blink-182 is an American rock band formed in Poway, California."),
            Artist(2, "Blink-182"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Equal(2, named);
    }

    [Fact(DisplayName = "a_name_found_inside_a_longer_found_name_gives_way_to_it")]
    public void FindNamedArtist_ShortNameInsideLongerName_LongerWins()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "Sash", "Sash! is a German DJ and production team."),
            Artist(2, "Sash!"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Equal(2, named);
    }

    [Fact(DisplayName = "a_name_inside_another_word_is_not_found")]
    public void FindNamedArtist_NameInsideAWord_IsNotFound()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "Snap", "Snapping their fingers, the duo started in Frankfurt."),
            Artist(2, "Snaps"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Null(named);
    }

    [Fact(DisplayName = "no_artist_is_named_when_the_biography_writes_both_spellings")]
    public void FindNamedArtist_BothSpellingsWritten_NamesNone()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "U96", "U96 (also written U 96) is a German techno project."),
            Artist(2, "U 96"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Null(named);
    }

    [Fact(DisplayName = "no_artist_is_named_without_any_biography")]
    public void FindNamedArtist_NoBiography_NamesNone()
    {
        // Arrange
        ArtistBiographyCandidate[] artists = [Artist(1, "Dr alban", " "), Artist(2, "Dr. alban")];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Null(named);
    }

    [Fact(DisplayName = "a_name_shorter_than_three_letters_is_never_named")]
    public void FindNamedArtist_ShortName_IsIgnored()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "M", "Matthieu Chedid, known as M, is a French singer."),
            Artist(2, "-m-"),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Null(named);
    }

    [Fact(DisplayName = "the_biography_of_any_artist_of_the_group_counts")]
    public void FindNamedArtist_BiographyOfTheOtherArtist_Counts()
    {
        // Arrange
        ArtistBiographyCandidate[] artists =
        [
            Artist(1, "Dr. alban"),
            Artist(2, "Dr alban", "Dr. Alban is a Swedish musician born in Nigeria."),
        ];

        // Act
        long? named = ArtistBiographyNameRule.FindNamedArtist(artists);

        // Assert
        Assert.Equal(1, named);
    }
}