using Rok.Application.Features.Genres.Requests;

namespace Rok.ApplicationTests.Features.Genres.Validators;

public class GenreMergeRequestValidatorTests
{
    [Theory(DisplayName = "genre_merge_validator_rejects_bad_values")]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(-1, 2)]
    [InlineData(3, 3)]
    public async Task MergeValidator_BadValues_Fail(long sourceId, long targetId)
    {
        // Arrange
        MergeGenresRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new MergeGenresRequest(sourceId, targetId), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact(DisplayName = "genre_merge_validator_accepts_a_valid_request")]
    public async Task MergeValidator_ValidRequest_Succeeds()
    {
        // Arrange
        MergeGenresRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new MergeGenresRequest(1, 2), CancellationToken.None);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory(DisplayName = "genre_merge_preview_validator_rejects_bad_values")]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(3, 3)]
    public async Task PreviewValidator_BadValues_Fail(long sourceId, long targetId)
    {
        // Arrange
        GetGenreMergePreviewRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetGenreMergePreviewRequest(sourceId, targetId), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact(DisplayName = "genre_merge_preview_validator_accepts_a_valid_request")]
    public async Task PreviewValidator_ValidRequest_Succeeds()
    {
        // Arrange
        GetGenreMergePreviewRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetGenreMergePreviewRequest(1, 2), CancellationToken.None);

        // Assert
        Assert.True(result.IsValid);
    }
}