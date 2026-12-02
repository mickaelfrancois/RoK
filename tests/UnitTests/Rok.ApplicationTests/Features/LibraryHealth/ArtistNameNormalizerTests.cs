using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class ArtistNameNormalizerTests
{
    [Theory(DisplayName = "normalization_collides_known_variants")]
    [InlineData("Beatles", "The beatles")]
    [InlineData("B.b king", "Bb king")]
    [InlineData("4 skins", "The 4-skins")]
    [InlineData("Simon & Garfunkel", "Simon and Garfunkel")]
    [InlineData("Beyoncé", "Beyonce")]
    [InlineData("Beatles, The", "Beatles")]
    public void Normalize_KnownVariants_ProduceSameKey(string first, string second)
    {
        var firstKey = ArtistNameNormalizer.Normalize(first);
        var secondKey = ArtistNameNormalizer.Normalize(second);

        Assert.Equal(firstKey, secondKey);
        Assert.NotEmpty(firstKey);
    }

    [Fact(DisplayName = "normalization_keeps_distinct_names_apart")]
    public void Normalize_DistinctNames_ProduceDifferentKeys()
    {
        var lorde = ArtistNameNormalizer.Normalize("Lorde");
        var lordi = ArtistNameNormalizer.Normalize("Lordi");

        Assert.NotEqual(lorde, lordi);
    }

    [Theory(DisplayName = "punctuation_only_name_is_skipped")]
    [InlineData("...")]
    [InlineData(" - ")]
    [InlineData("")]
    [InlineData(null)]
    public void Normalize_NoLetterOrDigit_ReturnsEmpty(string? name)
    {
        var key = ArtistNameNormalizer.Normalize(name);

        Assert.Equal(string.Empty, key);
    }
}