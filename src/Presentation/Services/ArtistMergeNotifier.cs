using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Services;

/// <summary>Tells the rest of the app which artists, albums and playlists a merge changed.</summary>
public class ArtistMergeNotifier(IMessenger messenger)
{
    /// <summary>Sends the messages that follow a merge; nothing is sent unless the merge completed or partially completed.</summary>
    /// <param name="outcome">What the merge changed.</param>
    /// <returns><see langword="true"/> when the messages were sent.</returns>
    public bool Publish(ArtistMergeOutcome outcome)
    {
        if (outcome.State is not (EArtistRenameState.Completed or EArtistRenameState.Partial))
            return false;

        messenger.Send(new ArtistUpdateMessage(outcome.DeletedArtistId, ActionType.Delete));
        messenger.Send(new ArtistUpdateMessage(outcome.ArtistId, ActionType.Update));

        foreach (long albumId in outcome.DeletedAlbumIds)
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Delete));

        foreach (long albumId in outcome.UpdatedAlbumIds)
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Update));

        foreach (long playlistId in outcome.ChangedPlaylistIds)
            messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));

        return true;
    }
}