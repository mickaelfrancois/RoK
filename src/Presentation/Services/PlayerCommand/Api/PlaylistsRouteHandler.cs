using System.Text.Json;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.WebApi.Contracts;

namespace Rok.Services.PlayerCommand.Api;

/// <summary>
/// Serves the playlist browsing routes of the web companion: <c>GET /api/playlists</c>,
/// <c>GET /api/playlists/{id}/tracks</c> and <c>POST /api/playlists/{id}/play</c>.
/// </summary>
/// <remarks>
/// The reads go through the UI thread like every other route: the application shares a single SQLite
/// connection, so querying straight from a listener thread would race with the queries the app itself runs.
/// </remarks>
public sealed class PlaylistsRouteHandler(IMediator mediator, IPlayerCommandService commandService, Action<Action> dispatch, ILogger<PlaylistsRouteHandler> logger) : IWebApiRouteHandler
{
    private const string Root = "/api/playlists";
    private const string Prefix = "/api/playlists/";
    private const string TracksSuffix = "/tracks";
    private const string PlaySuffix = "/play";

    public bool CanHandle(string method, string path) =>
        (method == "GET" && (path == Root || (path.StartsWith(Prefix, StringComparison.Ordinal) && path.EndsWith(TracksSuffix, StringComparison.Ordinal))))
        || (method == "POST" && path.StartsWith(Prefix, StringComparison.Ordinal) && path.EndsWith(PlaySuffix, StringComparison.Ordinal));

    public async Task<WebApiResult> HandleAsync(string path)
    {
        try
        {
            if (path == Root)
                return WebApiResult.Ok(await ListPlaylistsAsync());

            if (path.EndsWith(TracksSuffix, StringComparison.Ordinal))
            {
                return TryReadId(path, TracksSuffix, out long id)
                    ? await ListTracksAsync(id)
                    : WebApiResult.BadRequest();
            }

            if (!TryReadId(path, PlaySuffix, out long playlistId))
                return WebApiResult.BadRequest();

            return await UiDispatch.RunTaskAsync(dispatch, () => commandService.ListenPlaylistByIdAsync(playlistId))
                ? WebApiResult.Ok()
                : WebApiResult.NotFound($"Playlist {playlistId} is empty or unknown");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to serve playlist route {Path}", path);
            throw;
        }
    }


    private async Task<string> ListPlaylistsAsync()
    {
        IEnumerable<PlaylistHeaderDto> playlists =
            await UiDispatch.RunTaskAsync(dispatch, () => mediator.Send(new GetAllPlaylistsRequest()));

        // The query carries no ORDER BY, so each consumer orders for itself; the desktop list sorts by
        // name in PlaylistsDataLoader and the companion has to show the same order as the app.
        List<PlaylistSummary> summaries = [.. playlists.OrderBy(p => p.Name).Select(WebApiMapper.ToPlaylistSummary)];

        return JsonSerializer.Serialize(summaries, RokJsonContext.Default.ListPlaylistSummary);
    }


    private async Task<WebApiResult> ListTracksAsync(long playlistId)
    {
        Result<IEnumerable<TrackDto>> result =
            await UiDispatch.RunTaskAsync(dispatch, () => mediator.Send(new GetTracksByPlaylistIdRequest(playlistId)));

        if (result.IsFailure)
            return WebApiResult.BadRequest();

        List<LibraryTrack> items = [.. result.Value.Select(WebApiMapper.ToLibraryTrack)];

        return WebApiResult.Ok(JsonSerializer.Serialize(items, RokJsonContext.Default.ListLibraryTrack));
    }


    private static bool TryReadId(string path, string suffix, out long id)
    {
        id = 0;

        if (path.Length < Prefix.Length + suffix.Length)
            return false;

        return long.TryParse(path[Prefix.Length..^suffix.Length], out id);
    }
}