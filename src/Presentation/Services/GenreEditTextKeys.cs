namespace Rok.Services;

/// <summary>Resource keys of the texts of the genre rename and merge.</summary>
public static class GenreEditTextKeys
{
    /// <summary>Key of the line that shows the old and the new name of a rename. Takes both names.</summary>
    public const string RenameChange = "genreRenameChange";

    /// <summary>Key of the line that counts what a rename touches. Takes the files, the albums and the tracks.</summary>
    public const string RenameCounts = "genreRenameCounts";

    /// <summary>Key of the hint shown under the name field when another genre already carries the name. Takes the name.</summary>
    public const string CollisionHint = "genreRenameCollisionHint";

    /// <summary>Key of the message shown when the typed name is empty or too long.</summary>
    public const string InvalidName = "genreRenameError_InvalidName";

    /// <summary>Key of the line that shows the merged genre and the kept one. Takes both names.</summary>
    public const string MergeChange = "genreMergeChange";

    /// <summary>Key of the line that counts what a merge touches. Takes the files, the tracks, the albums and the artists.</summary>
    public const string MergeCounts = "genreMergeCounts";

    /// <summary>Key of the line that counts the smart playlists that name one of the two genres. Takes the number.</summary>
    public const string MergePlaylists = "genreMergePlaylists";

    /// <summary>Key of the sentence shown when a rename leads to a merge. Takes the existing name, its track count and the name of the merged genre.</summary>
    public const string MergeCollisionIntro = "genreMergeCollisionIntro";

    /// <summary>Key of the line shown when an interrupted write is finished.</summary>
    public const string ResumeIntro = "genreResumeIntro";

    /// <summary>Key of the message used when no specific one matches.</summary>
    public const string GenericError = "genreEditError_Generic";

    /// <summary>Key of the message shown when writing the tags is turned off.</summary>
    public const string Disabled = "trackEditError_Disabled";

    private static readonly Dictionary<string, string> ErrorKeys = new()
    {
        ["genre.rename.disabled"] = Disabled,
        ["genre.merge.disabled"] = Disabled,
        ["genre.resume.disabled"] = Disabled,
        ["genre.rename.collision"] = "genreRenameError_Collision",
        ["genre.rename.pending"] = "genreEditError_Pending",
        ["genre.merge.pending"] = "genreEditError_Pending",
        ["genre.rename.unchanged"] = "genreRenameError_Unchanged",
        ["genre.rename.invalid_name"] = InvalidName,
        ["genre.merge.same_genre"] = "genreMergeError_SameGenre",
        ["genre.not_found"] = "genreEditError_NotFound"
    };

    /// <summary>Gets every key of the genre rename and merge texts that the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        RenameChange,
        RenameCounts,
        CollisionHint,
        MergeChange,
        MergeCounts,
        MergePlaylists,
        MergeCollisionIntro,
        ResumeIntro,
        GenericError,
        .. ErrorKeys.Values.Distinct()
    ];

    /// <summary>Maps an error code of the genre rename, merge or resume to the key of its message.</summary>
    /// <param name="errorCode">The error code, for example <c>genre.rename.collision</c>.</param>
    /// <returns>The resource key, <see cref="GenericError"/> when the code is unknown.</returns>
    public static string Error(string? errorCode)
    {
        if (errorCode is not null && ErrorKeys.TryGetValue(errorCode, out string? key))
            return key;

        return GenericError;
    }
}