using Rok.Application.Features.LibraryHealth.Replace;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Rok.Infrastructure.LibraryHealth;

/// <summary>Finds the cover of a rip folder and reads picture sizes with the Windows imaging decoder.</summary>
public sealed class CoverReader : ICoverReader
{
    private static readonly string[] RipCoverNames = ["cover", "folder", "front"];
    private static readonly string[] PictureExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <inheritdoc />
    public async Task<AlbumCover?> FindRipCoverAsync(string ripFolder, CancellationToken cancellationToken = default)
    {
        string? path = await Task.Run(() => FindRipCoverFile(ripFolder), cancellationToken).ConfigureAwait(false);

        return path is null ? null : await ReadAsync(path, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AlbumCover?> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(path);
            using IRandomAccessStreamWithContentType stream = await file.OpenReadAsync();
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);

            return new AlbumCover(path, (int)decoder.OrientedPixelWidth, (int)decoder.OrientedPixelHeight, new FileInfo(path).Length);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Finds the cover file of a rip folder: the first of cover, folder then front, with a picture extension.</summary>
    /// <param name="ripFolder">Folder of the rip.</param>
    /// <returns>The path of the cover, or <see langword="null"/> when there is none.</returns>
    public static string? FindRipCoverFile(string ripFolder)
    {
        if (!Directory.Exists(ripFolder))
            return null;

        List<string> pictures = Directory.EnumerateFiles(ripFolder)
            .Where(f => PictureExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .ToList();

        foreach (string name in RipCoverNames)
        {
            string? match = pictures.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
                return match;
        }

        return null;
    }
}