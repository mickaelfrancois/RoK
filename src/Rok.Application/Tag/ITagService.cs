namespace Rok.Application.Tag;

public interface ITagService
{
    void FillProperties(string file, TrackFile track);

    void FillBasicProperties(string file, TrackFile track);

    /// <summary>
    /// Reads the tags and audio properties of a file.
    /// </summary>
    /// <exception cref="Exception">The file could not be read (locked, corrupt or unsupported); the track is left partly filled.</exception>
    void FillMusicProperties(string file, TrackFile track);

}