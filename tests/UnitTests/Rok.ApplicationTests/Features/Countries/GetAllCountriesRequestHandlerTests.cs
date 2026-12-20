using Moq;
using Rok.Application.Features.Countries.Requests;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.Countries;

public class GetAllCountriesRequestHandlerTests
{
    [Fact(DisplayName = "handle_maps_every_country_to_dto")]
    public async Task Handle_ShouldMapEveryCountry_ToDto()
    {
        // Arrange
        Mock<ICountryRepository> repository = new();
        repository.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new List<CountryEntity>
        {
            new() { Id = 1, Code = "FR", English = "France", French = "France" },
            new() { Id = 2, Code = "DE", English = "Germany", French = "Allemagne" }
        });
        GetAllCountriesRequestHandler handler = new(repository.Object);

        // Act
        List<CountryDto> result = (await handler.Handle(new GetAllCountriesRequest(), CancellationToken.None)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal(2, result[1].Id);
        Assert.Equal("DE", result[1].Code);
        Assert.Equal("Germany", result[1].English);
        Assert.Equal("Allemagne", result[1].French);
    }
}