using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;

namespace Rok.Infrastructure.Files;

public class AlbumPicture(IFileSystem _fileSystem) : IAlbumPicture
{
    public const string KCompilationFolderName = "Compilations";

    /// <summary>Names of the album cover file, in the order Rok looks for them.</summary>
    public static readonly IReadOnlyList<string> FileNames = ["cover.jpg", "cover.png", "cover.webp"];

    public bool PictureFileExists(string albumPath)
    {
        Guard.NotNullOrEmpty(albumPath);

        return _fileSystem.FileExists(GetPictureFile(albumPath));
    }

    public string GetPictureFile(string albumPath)
    {
        Guard.NotNullOrEmpty(albumPath);

        for (int i = 0; i < FileNames.Count; i++)
        {
            string path = Path.Join(albumPath, FileNames[i]);

            if (_fileSystem.FileExists(path))
                return path;
        }

        return Path.Join(albumPath, FileNames[0]);
    }
}