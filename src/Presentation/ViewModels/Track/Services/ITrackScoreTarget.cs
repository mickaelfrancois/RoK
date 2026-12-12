namespace Rok.ViewModels.Track.Services;

/// <summary>A row that displays the score of a track and must follow its updates.</summary>
public interface ITrackScoreTarget
{
    /// <summary>Applies a new score received for the track of this row.</summary>
    void ApplyScore(int score);
}