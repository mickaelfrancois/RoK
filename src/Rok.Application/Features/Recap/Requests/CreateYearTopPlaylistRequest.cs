namespace Rok.Application.Features.Recap.Requests;

/// <summary>Creates a classic playlist holding the top tracks of a recap year, in the order of the top.</summary>
/// <param name="Year">The recap year, at least <see cref="RecapCalendar.FirstRecapYear"/>.</param>
/// <param name="Name">The name of the playlist.</param>
public sealed record CreateYearTopPlaylistRequest(int Year, string Name) : IRequest<Result<long>>;