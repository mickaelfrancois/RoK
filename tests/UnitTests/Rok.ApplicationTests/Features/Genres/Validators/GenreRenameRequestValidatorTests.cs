using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Genres.Requests;

namespace Rok.ApplicationTests.Features.Genres.Validators;

public class GenreRenameRequestValidatorTests
{
    [Theory(DisplayName = "genre_rename_validator_rejects_bad_values")]
    [InlineData(0, "New")]
    [InlineData(-1, "New")]
    [InlineData(1, "")]
    [InlineData(1, "   ")]
    public async Task RenameValidator_BadValues_Fail(long id, string name)
    {
        // Arrange
        RenameGenreRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new RenameGenreRequest(id, name), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Theory(DisplayName = "genre_rename_validator_checks_the_name_length")]
    [InlineData(GenreRenameLimits.MaxNameLength, true)]
    [InlineData(GenreRenameLimits.MaxNameLength + 1, false)]
    public async Task RenameValidator_NameLength_IsBounded(int length, bool expected)
    {
        // Arrange
        RenameGenreRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new RenameGenreRequest(1, new string('a', length)), CancellationToken.None);

        // Assert
        Assert.Equal(expected, result.IsValid);
    }

    [Fact(DisplayName = "genre_rename_validator_accepts_a_valid_request")]
    public async Task RenameValidator_ValidRequest_Succeeds()
    {
        // Arrange
        RenameGenreRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new RenameGenreRequest(1, "Hip-Hop"), CancellationToken.None);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory(DisplayName = "genre_rename_preview_validator_rejects_bad_values")]
    [InlineData(0, "New")]
    [InlineData(1, "")]
    [InlineData(1, "   ")]
    public async Task PreviewValidator_BadValues_Fail(long id, string name)
    {
        // Arrange
        GetGenreRenamePreviewRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetGenreRenamePreviewRequest(id, name), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Theory(DisplayName = "genre_rename_preview_validator_checks_the_name_length")]
    [InlineData(GenreRenameLimits.MaxNameLength, true)]
    [InlineData(GenreRenameLimits.MaxNameLength + 1, false)]
    public async Task PreviewValidator_NameLength_IsBounded(int length, bool expected)
    {
        // Arrange
        GetGenreRenamePreviewRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetGenreRenamePreviewRequest(1, new string('a', length)), CancellationToken.None);

        // Assert
        Assert.Equal(expected, result.IsValid);
    }
}