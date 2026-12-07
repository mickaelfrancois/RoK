using Rok.Application.Features.Recap.Requests;

namespace Rok.ApplicationTests.Features.Recap;

public class GetYearRecapRequestValidatorTests
{
    [Theory(DisplayName = "year_is_valid_from_the_first_recap_year")]
    [InlineData(2026)]
    [InlineData(2030)]
    public async Task Validate_YearFromFirstRecapYear_Succeeds(int year)
    {
        // Act
        ValidationResult result = await new GetYearRecapRequestValidator().ValidateAsync(new GetYearRecapRequest(year), CancellationToken.None);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory(DisplayName = "year_before_the_first_recap_year_is_invalid")]
    [InlineData(2025)]
    [InlineData(0)]
    public async Task Validate_YearBeforeFirstRecapYear_Fails(int year)
    {
        // Act
        ValidationResult result = await new GetYearRecapRequestValidator().ValidateAsync(new GetYearRecapRequest(year), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }
}