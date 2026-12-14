namespace Rok.ViewModels.Options;

/// <summary>One address of the web API, as listed in the reference of the options.</summary>
/// <param name="Method">HTTP method.</param>
/// <param name="Path">Full path, as the server receives it (never to be combined with a base path).</param>
/// <param name="DescriptionKey">Resource key of the description.</param>
/// <param name="TestPath">Path opened by the test button; it answers with the configured port.</param>
public sealed record WebApiRouteReference(string Method, string Path, string DescriptionKey, string TestPath);

/// <summary>The addresses of the web API listed in the options. The count shown in the header comes from this list.</summary>
public static class WebApiReference
{
    public static IReadOnlyList<WebApiRouteReference> Routes { get; } =
    [
        new("GET", "/status", "OptionsPageApiStatusDesc", "/status"),
        new("GET", "/current", "OptionsPageApiCurrentDesc", "/current"),
        new("GET", "/current/album-cover", "OptionsPageApiAlbumCoverDesc", "/current/album-cover"),
        new("GET", "/current/artist-image", "OptionsPageApiArtistImageDesc", "/current/artist-image"),
        new("GET", "/queue", "OptionsPageApiQueueDesc", "/queue"),
        new("GET", "/play", "OptionsPageApiPlayDesc", "/play"),
        new("GET", "/pause", "OptionsPageApiPauseDesc", "/pause"),
        new("GET", "/toggle", "OptionsPageApiToggleDesc", "/toggle"),
        new("GET", "/next", "OptionsPageApiNextDesc", "/next"),
        new("GET", "/previous", "OptionsPageApiPreviousDesc", "/previous"),
        new("GET", "/listen/playlist/{name}", "OptionsPageApiListenPlaylistDesc", "/listen/playlist/radio"),
        new("GET", "/listen/album/{name}", "OptionsPageApiListenAlbumDesc", "/listen/album/thriller"),
        new("GET", "/listen/artist/{name}", "OptionsPageApiListenArtistDesc", "/listen/artist/madonna"),
        new("GET", "/listen/genre/{name}", "OptionsPageApiListenGenreDesc", "/listen/genre/rock"),
        new("GET", "/volume/{value}", "OptionsPageApiVolumeDesc", "/volume/20"),
        new("GET", "/mute", "OptionsPageApiMuteDesc", "/mute")
    ];

    public static int Count => Routes.Count;
}

/// <summary>One command of the command line, as listed in the options.</summary>
/// <param name="Command">The command, as typed.</param>
/// <param name="DescriptionKey">Resource key of the description.</param>
public sealed record CommandLineEntry(string Command, string DescriptionKey);

/// <summary>The commands of the command line listed in the options.</summary>
public static class CommandLineReference
{
    public static IReadOnlyList<CommandLineEntry> Commands { get; } =
    [
        new("rok play", "OptionsPageCliPlayDesc"),
        new("rok pause", "OptionsPageCliPauseDesc"),
        new("rok next", "OptionsPageCliNextDesc"),
        new("rok prev", "OptionsPageCliPrevDesc"),
        new("rok volume {volume 0-100}", "OptionsPageCliVolumeDesc"),
        new("rok mute", "OptionsPageCliMuteDesc"),
        new("rok listen playlist {playlist}", "OptionsPageCliListenPlaylistDesc"),
        new("rok listen album {album}", "OptionsPageCliListenAlbumDesc"),
        new("rok listen artist {artist}", "OptionsPageCliListenArtistDesc"),
        new("rok listen genre {genre}", "OptionsPageCliListenGenreDesc")
    ];

    public static int Count => Commands.Count;
}