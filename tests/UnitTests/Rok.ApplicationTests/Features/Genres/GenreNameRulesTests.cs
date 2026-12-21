using Rok.Application.Dto;
using Rok.Application.Features.Genres;

namespace Rok.ApplicationTests.Features.Genres;

public class GenreNameRulesTests
{
    private static List<GenreDto> Genres() =>
    [
        new GenreDto { Id = 1, Name = "Hip Hop" },
        new GenreDto { Id = 2, Name = "Jazz" },
    ];

    [Fact(DisplayName = "genre_name_is_trimmed_and_normalized")]
    public void Normalize_TypedName_IsTrimmedAndNormalized()
    {
        // Arrange
        string typed = "  Hip\u2013Hop  ";

        // Act
        string normalized = GenreNameRules.Normalize(typed);

        // Assert
        Assert.Equal("Hip-Hop", normalized);
        Assert.Equal(string.Empty, GenreNameRules.Normalize(null));
    }

    [Theory(DisplayName = "genre_collision_uses_the_index_key")]
    [InlineData("hip hop", 1)]
    [InlineData("JAZZ", 2)]
    public void FindCollision_SameKeyAsAnotherGenre_ReturnsIt(string name, long expectedId)
    {
        // Arrange
        List<GenreDto> genres = Genres();

        // Act
        GenreDto? collision = GenreNameRules.FindCollision(genres, 99, name);

        // Assert
        Assert.NotNull(collision);
        Assert.Equal(expectedId, collision.Id);
    }

    [Fact(DisplayName = "genre_collision_ignores_the_renamed_genre_and_unknown_names")]
    public void FindCollision_SameGenreOrNewName_ReturnsNull()
    {
        // Arrange
        List<GenreDto> genres = Genres();

        // Act
        GenreDto? self = GenreNameRules.FindCollision(genres, 1, "hip hop");
        GenreDto? unknown = GenreNameRules.FindCollision(genres, 1, "Blues");

        // Assert
        Assert.Null(self);
        Assert.Null(unknown);
    }

    [Fact(DisplayName = "genre_same_name_is_an_ordinal_comparison")]
    public void IsSameName_CaseOnlyDifference_IsNotTheSame()
    {
        // Arrange & Act & Assert
        Assert.True(GenreNameRules.IsSameName("Hip Hop", "Hip Hop"));
        Assert.False(GenreNameRules.IsSameName("hip hop", "Hip Hop"));
    }
}