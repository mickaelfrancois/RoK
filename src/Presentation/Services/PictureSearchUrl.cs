namespace Rok.Services;

/// <summary>Builds the address of a web image search.</summary>
public static class PictureSearchUrl
{
    private const string KSearchAddress = "https://www.google.com/search?tbm=isch&q=";

    /// <summary>Builds the search for the cover of an album.</summary>
    /// <param name="albumName">The name of the album.</param>
    /// <param name="artistName">The name of the artist, when known.</param>
    /// <returns>The address to open in the browser.</returns>
    public static Uri ForAlbum(string albumName, string? artistName)
    {
        string query = string.IsNullOrWhiteSpace(artistName)
            ? $"{albumName} album cover"
            : $"{artistName} {albumName} album cover";

        return Build(query);
    }

    /// <summary>Builds the search for the photo of an artist.</summary>
    /// <param name="artistName">The name of the artist.</param>
    /// <returns>The address to open in the browser.</returns>
    public static Uri ForArtist(string artistName) => Build($"{artistName} band");

    private static Uri Build(string query) => new(KSearchAddress + Uri.EscapeDataString(query.Trim()));
}