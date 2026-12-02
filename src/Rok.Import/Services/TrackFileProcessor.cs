using Microsoft.Extensions.Logging;
using Rok.Application.Tag;

namespace Rok.Import.Services;

public class TrackFileProcessor(ITagService _tagService, ILogger<TrackFileProcessor> _logger)
{
    /// <summary>
    /// Reads the tags of each file. A file whose tags cannot be read is removed from <paramref name="files"/>
    /// and added to <paramref name="unreadFiles"/>, so its track is kept as it is.
    /// </summary>
    public void ReadMusicProperties(List<TrackFile> files, ICollection<string> unreadFiles)
    {
        files.RemoveAll(file =>
        {
            try
            {
                _tagService.FillMusicProperties(file.FullPath, file);

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The tags of '{File}' could not be read, the file is skipped.", file.FullPath);
                unreadFiles.Add(file.FullPath);

                return true;
            }
        });
    }

    public void DetectCompilations(List<TrackFile> files)
    {
        IEnumerable<IGrouping<string, TrackFile>> albumGroups = files.GroupBy(
            file => file.Album,
            StringComparer.OrdinalIgnoreCase);

        foreach (IGrouping<string, TrackFile> albumGroup in albumGroups)
        {
            bool isMultiArtist = albumGroup
                .Select(file => file.Artist)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() > 1;
            bool isTagged = albumGroup.Any(file => file.HasCompilationFlag);
            bool isCompilation = isMultiArtist || isTagged;

            if (isCompilation)
                _logger.LogInformation("Album '{Album}' is marked as a compilation.", albumGroup.Key);

            foreach (TrackFile file in albumGroup)
            {
                file.IsMultiArtist = isMultiArtist;
                file.IsTaggedCompilation = isTagged;
                file.IsCompilation = isCompilation;
            }
        }
    }
}