namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>Navigation parameter of the smart playlist editor. No playlist id means a creation.</summary>
public class SmartPlaylistEditorOpenArgs
{
    public long? PlaylistId { get; set; }

    public SmartPlaylistEditorOpenArgs()
    {
    }

    public SmartPlaylistEditorOpenArgs(long? playlistId)
    {
        PlaylistId = playlistId;
    }
}