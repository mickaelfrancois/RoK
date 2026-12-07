namespace Rok.Application.Features.Recap.Requests;

/// <summary>
/// Creates a classic playlist holding the top tracks of a recap year, in the order of the top.
/// When a classic playlist of the same name exists (trimmed, case-insensitive), its tracks are replaced instead.
/// </summary>
/// <param name="Year">The recap year, at least <see cref="RecapCalendar.FirstRecapYear"/>.</param>
/// <param name="Name">The name of the playlist.</param>
public sealed record CreateYearTopPlaylistRequest(int Year, string Name) : IRequest<Result<YearTopPlaylistResult>>;

/// <summary>The playlist written by <see cref="CreateYearTopPlaylistRequest"/>.</summary>
/// <param name="PlaylistId">The id of the created or updated playlist.</param>
/// <param name="WasUpdated">True when an existing playlist was refreshed, false when a new one was created.</param>
public sealed record YearTopPlaylistResult(long PlaylistId, bool WasUpdated);