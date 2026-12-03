using Rok.Services;

namespace Rok.PresentationTests.Services;

public class DroppedPictureReaderTests
{
    [Fact(DisplayName = "image_source_is_found_and_html_decoded")]
    public void FindImageSource_WithEncodedAmpersand_DecodesIt()
    {
        // Arrange
        const string html = "<a href=\"https://site/page\"><img alt=\"x\" src=\"https://img.site/a.jpg?w=1&amp;h=2\"></a>";

        // Act
        string? source = DroppedPictureReader.FindImageSource(html);

        // Assert
        Assert.Equal("https://img.site/a.jpg?w=1&h=2", source);
    }

    [Fact(DisplayName = "html_without_image_gives_no_source")]
    public void FindImageSource_WithoutImage_ReturnsNull()
    {
        // Arrange / Act
        string? source = DroppedPictureReader.FindImageSource("<a href=\"https://site/page\">link</a>");

        // Assert
        Assert.Null(source);
    }

    [Fact(DisplayName = "https_address_gives_a_picture_to_download")]
    public void FromAddress_Https_ReturnsUrl()
    {
        // Arrange / Act
        DroppedPicture? picture = DroppedPictureReader.FromAddress(" https://img.site/a.jpg ", "Text");

        // Assert
        Assert.NotNull(picture);
        Assert.Null(picture.Content);
        Assert.Equal("https://img.site/a.jpg", picture.Url!.AbsoluteUri);
    }

    [Fact(DisplayName = "data_image_address_gives_its_bytes")]
    public void FromAddress_DataImage_ReturnsBytes()
    {
        // Arrange
        string address = "data:image/png;base64," + Convert.ToBase64String([1, 2, 3]);

        // Act
        DroppedPicture? picture = DroppedPictureReader.FromAddress(address, "HTML Format");

        // Assert
        Assert.NotNull(picture);
        Assert.Equal([1, 2, 3], picture.Content);
        Assert.Null(picture.Url);
    }

    [Theory(DisplayName = "unsupported_address_gives_no_picture")]
    [InlineData("file:///C:/secret.jpg")]
    [InlineData("not an address")]
    [InlineData("data:image/png,raw")]
    [InlineData("data:image/png;base64,@@@")]
    [InlineData("")]
    public void FromAddress_Unsupported_ReturnsNull(string address)
    {
        // Arrange / Act
        DroppedPicture? picture = DroppedPictureReader.FromAddress(address, "Text");

        // Assert
        Assert.Null(picture);
    }
}