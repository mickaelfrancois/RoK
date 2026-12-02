namespace Rok.Application.Messages;

public class MediaChangedMessage(TrackDto? newTrack, TrackDto? previousTrack, long? durationPlayed)
{
    public TrackDto? NewTrack { get; init; } = newTrack;

    public TrackDto? PreviousTrack { get; init; } = previousTrack;

    public long? DurationPlayed { get; init; } = durationPlayed;

    /// <summary>True when the last track of the queue ended by itself: its listen is reported, and it stays the current track.</summary>
    public bool QueueEnded { get; init; }
}