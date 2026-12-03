using Rok.Services;

namespace Rok.PresentationTests.Services;

public class PictureSearchUrlTests
{
    [Fact(DisplayName = "album_search_contains_artist_and_album_escaped")]
    public void ForAlbum_WithArtist_EscapesBothNames()
    {
        // Arrange / Act
        Uri uri = PictureSearchUrl.ForAlbum("Error", "The Warning");

        // Assert
        Assert.Equal("https://www.google.com/search?tbm=isch&q=The%20Warning%20Error%20album%20cover", uri.AbsoluteUri);
    }

    [Fact(DisplayName = "album_search_without_artist_uses_album_only")]
    public void ForAlbum_WithoutArtist_UsesAlbumOnly()
    {
        // Arrange / Act
        Uri uri = PictureSearchUrl.ForAlbum("Error", null);

        // Assert
        Assert.Equal("https://www.google.com/search?tbm=isch&q=Error%20album%20cover", uri.AbsoluteUri);
    }

    [Fact(DisplayName = "artist_search_escapes_reserved_characters")]
    public void ForArtist_WithReservedCharacters_EscapesThem()
    {
        // Arrange / Act
        Uri uri = PictureSearchUrl.ForArtist("AC/DC & Co");

        // Assert
        Assert.Equal("https://www.google.com/search?tbm=isch&q=AC%2FDC%20%26%20Co%20band", uri.AbsoluteUri);
    }
}