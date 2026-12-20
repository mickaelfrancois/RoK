namespace Rok.Services;

/// <summary>Immutable carrier for the artist fields edited through the artist edit dialog.</summary>
/// <remarks>
/// Year fields are carried as <see langword="string"/> so the dialog binds them to plain
/// <c>TextBox</c> controls (mirroring the album dialog); <see cref="ArtistEditService"/> parses
/// them back to <see cref="int"/> when building the update command. An empty or non-numeric
/// year maps to <see langword="null"/>.
/// </remarks>
public sealed record ArtistEditValues
{
    /// <summary>Gets the name typed in the dialog. It is only used when the name field is editable.</summary>
    public string? Name { get; init; }

    public string? MusicBrainzID { get; init; }

    public string? FormedYear { get; init; }

    public string? BornYear { get; init; }

    public string? DiedYear { get; init; }

    public bool Disbanded { get; init; }

    public bool IsLock { get; init; }

    public string? Members { get; init; }

    public string? Biography { get; init; }

    public string? WikipediaUrl { get; init; }

    public string? OfficialSiteUrl { get; init; }

    public string? FacebookUrl { get; init; }

    public string? TwitterUrl { get; init; }

    public string? FlickrUrl { get; init; }

    public string? InstagramUrl { get; init; }

    public string? TiktokUrl { get; init; }

    public string? ThreadsUrl { get; init; }

    public string? SongkickUrl { get; init; }

    public string? SoundcloudUrl { get; init; }

    public string? ImdbUrl { get; init; }

    public string? LastFmUrl { get; init; }

    public string? DiscogsUrl { get; init; }

    public string? BandsintownUrl { get; init; }

    public string? YoutubeUrl { get; init; }

    public string? AllMusicUrl { get; init; }

    /// <summary>Gets the AudioDB identifier. It is an identifier, not a link: the URL rule does not apply to it.</summary>
    public string? AudioDbID { get; init; }

    /// <summary>Gets the chosen country; <see langword="null"/> when the artist has none.</summary>
    public long? CountryId { get; init; }

    /// <summary>Gets the genre typed in the dialog. It is only used when <see cref="GenreEditable"/> is true.</summary>
    public string? GenreName { get; init; }

    /// <summary>Gets a value indicating whether the genre field can be edited.</summary>
    public bool GenreEditable { get; init; }

    /// <summary>Gets the tags as typed: names separated by commas.</summary>
    public string? Tags { get; init; }
}