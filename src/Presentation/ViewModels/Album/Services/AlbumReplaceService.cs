using Microsoft.Extensions.Options;
using Rok.Application.Options;
using Rok.ViewModels.LibraryHealth;

namespace Rok.ViewModels.Album.Services;

/// <summary>Replaces the files of an album by those of a rip, from the album page, through the flow of the Quality page.</summary>
public class AlbumReplaceService(ILibraryHealthActions actions, IStringResourceProvider strings, IOptions<FeatureOptions> features)
{
    /// <summary>Gets whether the "replace with a rip" action is turned on by the Features section.</summary>
    public bool IsEnabled { get; } = features.Value.ReplaceAlbumFromRip;

    /// <summary>Asks for the folder of a rip, previews the replacement, shows the dialog, then tells the result.</summary>
    /// <param name="album">The album to replace.</param>
    /// <param name="onImported">Runs once the import that reads the new files ends.</param>
    /// <returns>A task that ends with the flow.</returns>
    public Task ReplaceFromRipAsync(AlbumDto album, Func<Task> onImported)
    {
        Guard.NotNull(album);

        return LowQualityAlbumItem.ReplaceAlbumAsync(album.Id, album.Name, new LibraryHealthTexts(strings), actions, onImported);
    }
}