using Rok.ViewModels.LibraryHealth;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class LibraryHealthSearchTests
{
    [Theory(DisplayName = "search_ignores_case_and_accents")]
    [InlineData("beyonce", "Beyoncé")]
    [InlineData("BEYONCÉ", "beyonce")]
    [InlineData("motorhead", "Motörhead")]
    [InlineData("road", "Abbey Road")]
    public void Matches_IgnoresCaseAndAccents(string search, string field)
    {
        // Act
        var matches = LibraryHealthSearch.Matches(search, field);

        // Assert
        Assert.True(matches);
    }

    [Fact(DisplayName = "search_skips_null_and_empty_fields")]
    public void Matches_SkipsNullAndEmptyFields()
    {
        // Act
        var matches = LibraryHealthSearch.Matches("abbey", null, string.Empty, "Abbey Road");

        // Assert
        Assert.True(matches);
    }

    [Fact(DisplayName = "search_rejects_a_row_without_the_text")]
    public void Matches_RejectsARowWithoutTheText()
    {
        // Act
        var matches = LibraryHealthSearch.Matches("nirvana", "Abbey Road", "The Beatles", null);

        // Assert
        Assert.False(matches);
    }
}