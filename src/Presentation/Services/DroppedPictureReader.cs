using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Rok.Services;

/// <summary>A picture dropped on the app: either its bytes or the address to download it from.</summary>
/// <param name="Content">The bytes of the picture, when the drop carried them.</param>
/// <param name="Url">The address of the picture, when the drop only carried a link.</param>
/// <param name="Source">The drop format the picture was read from, for the logs.</param>
public sealed record DroppedPicture(byte[]? Content, Uri? Url, string Source);

/// <summary>Reads a picture from the data of a drag and drop, whatever the app it comes from (explorer, browser).</summary>
public static partial class DroppedPictureReader
{
    private const string KDataImagePrefix = "data:image/";

    /// <summary>Gets whether the dragged data holds a format a picture can be read from.</summary>
    /// <param name="view">The dragged data.</param>
    /// <returns><see langword="true"/> when the drop can be accepted.</returns>
    public static bool CanRead(DataPackageView view)
    {
        return view.Contains(StandardDataFormats.StorageItems)
            || view.Contains(StandardDataFormats.Bitmap)
            || view.Contains(StandardDataFormats.Html)
            || view.Contains(StandardDataFormats.WebLink)
            || view.Contains(StandardDataFormats.Text);
    }

    /// <summary>Reads the picture. HTML comes before the web link because a browser gives the link around an image, not the image itself.</summary>
    /// <param name="view">The dropped data.</param>
    /// <returns>The picture, or <see langword="null"/> when none of the formats holds one.</returns>
    public static async Task<DroppedPicture?> ReadAsync(DataPackageView view)
    {
        if (view.Contains(StandardDataFormats.StorageItems))
        {
            IReadOnlyList<IStorageItem> items = await view.GetStorageItemsAsync();

            if (items.OfType<StorageFile>().FirstOrDefault() is { } file)
                return new DroppedPicture(await ReadAllAsync(await file.OpenReadAsync()), null, StandardDataFormats.StorageItems);
        }

        if (view.Contains(StandardDataFormats.Bitmap))
        {
            RandomAccessStreamReference reference = await view.GetBitmapAsync();

            return new DroppedPicture(await ReadAllAsync(await reference.OpenReadAsync()), null, StandardDataFormats.Bitmap);
        }

        if (view.Contains(StandardDataFormats.Html))
        {
            string html = await view.GetHtmlFormatAsync();

            if (FromAddress(FindImageSource(HtmlFormatHelper.GetStaticFragment(html)), StandardDataFormats.Html) is { } picture)
                return picture;
        }

        if (view.Contains(StandardDataFormats.WebLink))
        {
            Uri link = await view.GetWebLinkAsync();

            if (FromAddress(link?.OriginalString, StandardDataFormats.WebLink) is { } picture)
                return picture;
        }

        if (view.Contains(StandardDataFormats.Text))
            return FromAddress(await view.GetTextAsync(), StandardDataFormats.Text);

        return null;
    }

    /// <summary>Finds the source of the first image of an HTML fragment.</summary>
    /// <param name="html">The HTML fragment.</param>
    /// <returns>The decoded value of the <c>src</c> attribute, or <see langword="null"/>.</returns>
    public static string? FindImageSource(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        Match match = ImageSourceRegex().Match(html);

        return match.Success ? WebUtility.HtmlDecode(match.Groups["src"].Value) : null;
    }

    /// <summary>Builds a picture from an address: the bytes of a <c>data:image</c> address, or a http(s) address to download.</summary>
    /// <param name="address">The address.</param>
    /// <param name="source">The drop format the address was read from.</param>
    /// <returns>The picture, or <see langword="null"/> when the address is neither.</returns>
    public static DroppedPicture? FromAddress(string? address, string source)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        address = address.Trim();

        if (address.StartsWith(KDataImagePrefix, StringComparison.OrdinalIgnoreCase))
            return FromDataAddress(address, source);

        if (Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return new DroppedPicture(null, uri, source);

        return null;
    }

    private static DroppedPicture? FromDataAddress(string address, string source)
    {
        int comma = address.IndexOf(',');

        if (comma < 0 || !address[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            return new DroppedPicture(Convert.FromBase64String(address[(comma + 1)..]), null, source);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static async Task<byte[]> ReadAllAsync(IRandomAccessStreamWithContentType stream)
    {
        using (stream)
        using (Stream input = stream.AsStreamForRead())
        using (MemoryStream output = new())
        {
            await input.CopyToAsync(output);

            return output.ToArray();
        }
    }

    [GeneratedRegex("<img\\b[^>]*?\\bsrc\\s*=\\s*[\"'](?<src>[^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex ImageSourceRegex();
}