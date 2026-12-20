using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Countries.Requests;

public class GetAllCountriesRequest : IRequest<IEnumerable<CountryDto>>
{
}

public class GetAllCountriesRequestHandler(ICountryRepository _countryRepository) : IRequestHandler<GetAllCountriesRequest, IEnumerable<CountryDto>>
{
    public async Task<IEnumerable<CountryDto>> Handle(GetAllCountriesRequest request, CancellationToken cancellationToken)
    {
        IEnumerable<CountryEntity> countries = await _countryRepository.GetAllAsync();

        return countries.Select(c => new CountryDto
        {
            Id = c.Id,
            Code = c.Code,
            English = c.English,
            French = c.French
        }).ToList();
    }
}