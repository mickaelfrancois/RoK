using Rok.Application.Features.Artists.Requests;

namespace Rok.ApplicationTests.Features.Artists.Validators;

public class GetArtistOfficialNameRequestValidatorTests
{
    [Theory(DisplayName = "fails_when_the_musicbrainz_id_is_missing")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Validate_MissingId_Fails(string musicBrainzId)
    {
        // Arrange
        GetArtistOfficialNameRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetArtistOfficialNameRequest(musicBrainzId), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact(DisplayName = "succeeds_when_the_musicbrainz_id_is_given")]
    public async Task Validate_Id_Succeeds()
    {
        // Arrange
        GetArtistOfficialNameRequestValidator sut = new();

        // Act
        ValidationResult result = await sut.ValidateAsync(new GetArtistOfficialNameRequest("b10bbbfc-cf9e-42e0-be17-e2c3e1d2600d"), CancellationToken.None);

        // Assert
        Assert.True(result.IsValid);
    }
}