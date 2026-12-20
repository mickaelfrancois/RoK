using Rok.Application.Features.Artists;

namespace Rok.ApplicationTests.Features.Artists;

public class ArtistLinkRulesTests
{
    [Theory(DisplayName = "valid_links_are_accepted")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("http://a.b")]
    [InlineData("https://a.b/x")]
    public void IsValid_ShouldReturnTrue_WhenValueIsEmptyOrHttpUrl(string? value)
    {
        // Act
        bool result = ArtistLinkRules.IsValid(value);

        // Assert
        Assert.True(result);
    }

    [Theory(DisplayName = "invalid_links_are_rejected")]
    [InlineData("www.a.b")]
    [InlineData("ftp://a.b")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    [InlineData("file:///c:/x")]
    public void IsValid_ShouldReturnFalse_WhenValueIsNotHttpUrl(string value)
    {
        // Act
        bool result = ArtistLinkRules.IsValid(value);

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "normalize_trims_and_maps_empty_to_null")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  https://a.b  ", "https://a.b")]
    public void Normalize_ShouldTrimAndMapEmptyToNull(string? value, string? expected)
    {
        // Act
        string? result = ArtistLinkRules.Normalize(value);

        // Assert
        Assert.Equal(expected, result);
    }
}