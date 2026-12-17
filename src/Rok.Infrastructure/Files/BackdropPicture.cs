using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.Files;

public class BackdropPicture : IBackdropPicture
{
    private const string KArtistFolderName = "@Artists";

    private static readonly string[] GenericBackdropFiles =
    [
        "wallpaper1.jpg", "wallpaper2.jpg", "wallpaper3.jpg", "wallpaper4.jpg", "wallpaper5.jpg", "wallpaper6.jpg",
        "wallpaper7.jpg", "wallpaper8.jpg", "wallpaper9.jpg", "wallpaper10.jpg", "wallpaper11.jpg", "wallpaper12.jpg",
        "wallpaper13.jpeg", "wallpaper14.jpeg", "wallpaper15.jpeg", "wallpaper16.jpeg", "wallpaper17.jpeg", "wallpaper18.jpg"
    ];

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif" };

    public string RepositoryArtistPath { get; private set; } = string.Empty;

    private readonly ILogger<BackdropPicture> _logger;

    public BackdropPicture(IAppOptions options, ILogger<BackdropPicture> logger)
    {
        _logger = logger;
        SetRepositoryArtistPath(options.CachePath);
    }

    public void SetRepositoryArtistPath(string path)
    {
        Guard.NotNullOrEmpty(path);

        RepositoryArtistPath = Path.Combine(path, KArtistFolderName);

        EnsureFolderExists(RepositoryArtistPath);
    }

    public string GetArtistPictureFolder(string artistName)
    {
        Guard.NotNullOrEmpty(artistName);

        return Path.Combine(RepositoryArtistPath, artistName.ToFileName());
    }


    public List<string> GetBackdrops(string artistName)
    {
        Guard.NotNullOrEmpty(artistName);

        string picturePath = GetArtistPictureFolder(artistName);

        if (!Directory.Exists(picturePath))
        {
            EnsureFolderExists(picturePath);
            return [];
        }

        List<string> backdrops = [];

        List<string> files = GetBackdropFiles(picturePath);

        foreach (string file in files)
        {
            try
            {
                FileInfo fileInfo = new(file);

                if (fileInfo.Length > 0)
                    backdrops.Add(file);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while loading picture '{File}': {Message}.", file, ex.Message);
            }
        }

        backdrops.Shuffle();

        return backdrops;
    }


    public bool HasBackdrops(string artistName)
    {
        Guard.NotNullOrEmpty(artistName, nameof(artistName));

        string picturePath = GetArtistPictureFolder(artistName);

        if (!Directory.Exists(picturePath))
        {
            EnsureFolderExists(picturePath);
            return false;
        }

        return GetBackdropFiles(picturePath).Count != 0;
    }

    private static List<string> GetBackdropFiles(string folder)
    {
        return Directory.EnumerateFiles(folder, "backdrop*", SearchOption.TopDirectoryOnly)
            .Where(file => ImageExtensions.Contains(Path.GetExtension(file)))
            .ToList();
    }


    public string GetRandomGenericBackdrop()
    {
        string fileName = GenericBackdropFiles[Random.Shared.Next(GenericBackdropFiles.Length)];

        return GenericBackdropUri(fileName);
    }

    /// <summary>
    /// Returns every generic backdrop shipped with the application, in a random order.
    /// </summary>
    public List<string> GetGenericBackdrops()
    {
        List<string> backdrops = GenericBackdropFiles.Select(GenericBackdropUri).ToList();

        backdrops.Shuffle();

        return backdrops;
    }

    private static string GenericBackdropUri(string fileName)
    {
        return $"ms-appx:///Assets/Backdrop/{fileName}";
    }

    private static void EnsureFolderExists(string path)
    {
        Directory.CreateDirectory(path);
    }
}