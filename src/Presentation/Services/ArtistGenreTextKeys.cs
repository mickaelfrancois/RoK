namespace Rok.Services;

/// <summary>Resource keys of the texts of the artist genre change.</summary>
public static class ArtistGenreTextKeys
{
    /// <summary>Key of the line that shows the old and the new genre. Takes both names.</summary>
    public const string Change = "artistGenreChange";

    /// <summary>Key of the line that gives the number of files that are written. Takes the number.</summary>
    public const string Counts = "artistGenreCounts";

    /// <summary>Key of the line that tells the genre is created. Takes the name.</summary>
    public const string Created = "artistGenreCreated";

    /// <summary>Key of the line that counts the tracks of the artist that keep their own genre. Takes the number.</summary>
    public const string Kept = "artistGenreKept";

    /// <summary>Key of the line shown when an interrupted write is finished.</summary>
    public const string ResumeIntro = "artistGenreResumeIntro";

    /// <summary>Key of the message used when no specific one matches.</summary>
    public const string GenericError = "artistGenreError_Generic";

    /// <summary>Key of the message shown when the typed genre is too long.</summary>
    public const string InvalidGenre = "artistGenreError_InvalidGenre";

    private static readonly Dictionary<string, string> ErrorKeys = new()
    {
        ["artist.genre.disabled"] = "trackEditError_Disabled",
        ["artist.genre.pending"] = "artistGenreError_Pending",
        ["artist.genre.rename_pending"] = "artistGenreError_RenamePending",
        ["artist.genre.unchanged"] = "artistGenreError_Unchanged",
        ["artist.genre.unused"] = "artistGenreError_Unused",
        ["artist.not_found"] = "artistRenameError_NotFound"
    };

    /// <summary>Gets every key of the artist genre change that the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        Change,
        Counts,
        Created,
        Kept,
        ResumeIntro,
        GenericError,
        InvalidGenre,
        .. ErrorKeys.Values.Distinct()
    ];

    /// <summary>Maps an error code of the genre change to the key of its message.</summary>
    /// <param name="errorCode">The error code, for example <c>artist.genre.unused</c>.</param>
    /// <returns>The resource key, <see cref="GenericError"/> when the code is unknown.</returns>
    public static string Error(string? errorCode)
    {
        if (errorCode is not null && ErrorKeys.TryGetValue(errorCode, out string? key))
            return key;

        return GenericError;
    }
}