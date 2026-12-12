using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Tag;

namespace Rok.Infrastructure.LibraryHealth;

/// <summary>Reads the audio files of a rip folder with <see cref="ITagService"/>, on the thread pool.</summary>
public sealed class RipFolderReader(ITagService tagService) : IRipFolderReader
{
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".ogg", ".opus", ".wma", ".wav", ".aiff",
    };

    /// <summary>Whether the path has the extension of a supported audio file.</summary>
    public static bool IsAudio(string path) => AudioExtensions.Contains(Path.GetExtension(path));

    /// <inheritdoc />
    public Task<RipFolderContent> ReadAsync(string folder, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Read(folder, cancellationToken), cancellationToken);
    }

    private RipFolderContent Read(string folder, CancellationToken cancellationToken)
    {
        bool captureInProgress = File.Exists(Path.Combine(folder, RipFolderMarker.CaptureInProgressMarker));
        List<RipFile> rips = [];
        List<string> unreadable = [];

        foreach (string path in Directory.EnumerateFiles(folder).Where(IsAudio).Order(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                TrackFile file = new();
                tagService.FillMusicProperties(path, file);
                rips.Add(new RipFile(path, file.Title, file.TrackNumber, (int)Math.Round(file.Duration.TotalSeconds), file.Bitrate, file.Artist, file.Album));
            }
            catch (Exception)
            {
                unreadable.Add(Path.GetFileName(path));
            }
        }

        return new RipFolderContent(rips, unreadable) { CaptureInProgress = captureInProgress };
    }
}