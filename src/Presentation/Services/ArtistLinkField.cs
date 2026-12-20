using Rok.Application.Features.Artists.Requests;

namespace Rok.Services;

/// <summary>One link of an artist that the edit dialog shows, with the accessors that move it between the dialog, the artist and the update request.</summary>
/// <param name="Name">Name of the property, for example <c>FacebookUrl</c>.</param>
/// <param name="Label">The brand name shown in messages; ignored when <paramref name="LabelKey"/> is set.</param>
/// <param name="LabelKey">Resource key of the label when the label is a translated text.</param>
/// <param name="IsUrl">False for an identifier that is not a URL: the link rule does not apply.</param>
/// <param name="FromValues">Reads the field from the dialog values.</param>
/// <param name="FromArtist">Reads the field from the artist.</param>
/// <param name="ToArtist">Writes the field into the artist.</param>
/// <param name="ToPatch">Sets the field in the update request.</param>
public sealed record ArtistLinkField(
    string Name,
    string Label,
    string? LabelKey,
    bool IsUrl,
    Func<ArtistEditValues, string?> FromValues,
    Func<ArtistDto, string?> FromArtist,
    Action<ArtistDto, string?> ToArtist,
    Action<UpdateArtistRequest, string?> ToPatch)
{
    /// <summary>Gets every link the dialog edits, in the order shown.</summary>
    public static IReadOnlyList<ArtistLinkField> All { get; } =
    [
        new("WikipediaUrl", "Wikipedia", null, true, v => v.WikipediaUrl, a => a.WikipediaUrl, (a, x) => a.WikipediaUrl = x, (r, x) => r.WikipediaUrl.Set(x)),
        new("OfficialSiteUrl", "Official site", "artistEditLinkOfficialSite", true, v => v.OfficialSiteUrl, a => a.OfficialSiteUrl, (a, x) => a.OfficialSiteUrl = x, (r, x) => r.OfficialSiteUrl.Set(x)),
        new("FacebookUrl", "Facebook", null, true, v => v.FacebookUrl, a => a.FacebookUrl, (a, x) => a.FacebookUrl = x, (r, x) => r.FacebookUrl.Set(x)),
        new("TwitterUrl", "Twitter", null, true, v => v.TwitterUrl, a => a.TwitterUrl, (a, x) => a.TwitterUrl = x, (r, x) => r.TwitterUrl.Set(x)),
        new("FlickrUrl", "Flickr", null, true, v => v.FlickrUrl, a => a.FlickrUrl, (a, x) => a.FlickrUrl = x, (r, x) => r.FlickrUrl.Set(x)),
        new("InstagramUrl", "Instagram", null, true, v => v.InstagramUrl, a => a.InstagramUrl, (a, x) => a.InstagramUrl = x, (r, x) => r.InstagramUrl.Set(x)),
        new("TiktokUrl", "TikTok", null, true, v => v.TiktokUrl, a => a.TiktokUrl, (a, x) => a.TiktokUrl = x, (r, x) => r.TiktokUrl.Set(x)),
        new("ThreadsUrl", "Threads", null, true, v => v.ThreadsUrl, a => a.ThreadsUrl, (a, x) => a.ThreadsUrl = x, (r, x) => r.ThreadsUrl.Set(x)),
        new("SongkickUrl", "Songkick", null, true, v => v.SongkickUrl, a => a.SongkickUrl, (a, x) => a.SongkickUrl = x, (r, x) => r.SongkickUrl.Set(x)),
        new("SoundcloudUrl", "SoundCloud", null, true, v => v.SoundcloudUrl, a => a.SoundcloudUrl, (a, x) => a.SoundcloudUrl = x, (r, x) => r.SoundcloudUrl.Set(x)),
        new("ImdbUrl", "IMDb", null, true, v => v.ImdbUrl, a => a.ImdbUrl, (a, x) => a.ImdbUrl = x, (r, x) => r.ImdbUrl.Set(x)),
        new("LastFmUrl", "Last.fm", null, true, v => v.LastFmUrl, a => a.LastFmUrl, (a, x) => a.LastFmUrl = x, (r, x) => r.LastFmUrl.Set(x)),
        new("DiscogsUrl", "Discogs", null, true, v => v.DiscogsUrl, a => a.DiscogsUrl, (a, x) => a.DiscogsUrl = x, (r, x) => r.DiscogsUrl.Set(x)),
        new("BandsintownUrl", "Bandsintown", null, true, v => v.BandsintownUrl, a => a.BandsintownUrl, (a, x) => a.BandsintownUrl = x, (r, x) => r.BandsintownUrl.Set(x)),
        new("YoutubeUrl", "YouTube", null, true, v => v.YoutubeUrl, a => a.YoutubeUrl, (a, x) => a.YoutubeUrl = x, (r, x) => r.YoutubeUrl.Set(x)),
        new("AllMusicUrl", "AllMusic", null, true, v => v.AllMusicUrl, a => a.AllMusicUrl, (a, x) => a.AllMusicUrl = x, (r, x) => r.AllMusicUrl.Set(x)),
        new("AudioDbID", "AudioDB", null, false, v => v.AudioDbID, a => a.AudioDbID, (a, x) => a.AudioDbID = x, (r, x) => r.AudioDbID.Set(x))
    ];
}