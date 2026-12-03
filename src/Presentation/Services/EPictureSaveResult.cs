namespace Rok.Services;

/// <summary>Outcome of an attempt to give a picture to an album or an artist.</summary>
public enum EPictureSaveResult
{
    /// <summary>The picture was saved.</summary>
    Saved,

    /// <summary>The user closed the file picker without choosing.</summary>
    Cancelled,

    /// <summary>No picture was found automatically; a web image search was opened in the browser.</summary>
    BrowserOpened,

    /// <summary>The album folder stored in the library does not exist.</summary>
    FolderMissing,

    /// <summary>The dropped link could not be downloaded.</summary>
    DownloadFailed,

    /// <summary>The dropped data is not a picture.</summary>
    NotAnImage,

    /// <summary>The drop held nothing a picture can be read from.</summary>
    NothingDropped,

    /// <summary>The picture could not be written.</summary>
    Failed
}