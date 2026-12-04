using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Features.Artists.Requests;

namespace Rok.ApplicationTests.Features.Artists.Requests;

public class GetArtistOfficialNameRequestHandlerTests
{
    private const string MusicBrainzId = "b10bbbfc-cf9e-42e0-be17-e2c3e1d2600d";

    private readonly Mock<IMusicDataApiService> _api = new();
    private readonly GetArtistOfficialNameRequestHandler _sut;

    public GetArtistOfficialNameRequestHandlerTests()
    {
        _sut = new GetArtistOfficialNameRequestHandler(_api.Object, NullLogger<GetArtistOfficialNameRequestHandler>.Instance);
    }

    [Fact(DisplayName = "returns_the_trimmed_api_name_of_the_artist_found_by_musicbrainz_id")]
    public async Task Handle_Found_ReturnsTheTrimmedName()
    {
        // Arrange
        _api.Setup(a => a.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync((new MusicDataArtistDto { Name = "  The Beatles " }, true));

        // Act
        Result<string> result = await _sut.Handle(new GetArtistOfficialNameRequest($" {MusicBrainzId} "), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("The Beatles", result.Value);
        _api.Verify(a => a.GetArtistAsync(MusicBrainzId, MusicBrainzId), Times.Once);
    }

    [Fact(DisplayName = "fails_with_not_found_when_the_api_does_not_know_the_id")]
    public async Task Handle_NotFound_FailsWithNotFound()
    {
        // Arrange
        _api.Setup(a => a.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(((MusicDataArtistDto?)null, true));

        // Act
        Result<string> result = await _sut.Handle(new GetArtistOfficialNameRequest(MusicBrainzId), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("artist.not_found");
    }

    [Fact(DisplayName = "fails_as_unavailable_when_the_answer_is_not_definitive")]
    public async Task Handle_TransientFailure_FailsAsUnavailable()
    {
        // Arrange
        _api.Setup(a => a.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync((new MusicDataArtistDto { Name = "Stale" }, false));

        // Act
        Result<string> result = await _sut.Handle(new GetArtistOfficialNameRequest(MusicBrainzId), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode(GetArtistOfficialNameRequestHandler.UnavailableCode);
    }

    [Fact(DisplayName = "fails_with_not_found_when_the_api_name_is_blank")]
    public async Task Handle_BlankName_FailsWithNotFound()
    {
        // Arrange
        _api.Setup(a => a.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync((new MusicDataArtistDto { Name = "  " }, true));

        // Act
        Result<string> result = await _sut.Handle(new GetArtistOfficialNameRequest(MusicBrainzId), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("artist.not_found");
    }

    [Fact(DisplayName = "fails_as_unavailable_instead_of_throwing_when_the_network_fails")]
    public async Task Handle_NetworkFailure_FailsAsUnavailable()
    {
        // Arrange
        _api.Setup(a => a.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ThrowsAsync(new HttpRequestException("offline"));

        // Act
        Result<string> result = await _sut.Handle(new GetArtistOfficialNameRequest(MusicBrainzId), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode(GetArtistOfficialNameRequestHandler.UnavailableCode);
    }
}