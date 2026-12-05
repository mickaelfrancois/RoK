namespace Rok.Services;

/// <summary>Resource keys of the texts of the artist merge.</summary>
public static class ArtistMergeTextKeys
{
    /// <summary>Key of the sentence shown when a rename collides with an existing artist. Takes the name, the album count and the track count.</summary>
    public const string Collision = "artistMergeCollision";

    /// <summary>Key of the line "merged artist into kept artist". Takes both names.</summary>
    public const string Summary = "artistMergeSummary";

    /// <summary>Key of the line that gives the number of files and albums. Takes both quantities.</summary>
    public const string Counts = "artistMergeCounts";

    /// <summary>Key of the line that gives the number of files and albums when there is one file. Takes both quantities.</summary>
    public const string CountsOne = "artistMergeCountsOne";

    /// <summary>Key of one file. Takes the number.</summary>
    public const string FilesOne = "artistMergeFilesOne";

    /// <summary>Key of several files. Takes the number.</summary>
    public const string FilesMany = "artistMergeFilesMany";

    /// <summary>Key of one track. Takes the number.</summary>
    public const string TracksOne = "artistMergeTracksOne";

    /// <summary>Key of several tracks. Takes the number.</summary>
    public const string TracksMany = "artistMergeTracksMany";

    /// <summary>Key of one album. Takes the number.</summary>
    public const string AlbumsOne = "artistMergeAlbumsOne";

    /// <summary>Key of several albums. Takes the number.</summary>
    public const string AlbumsMany = "artistMergeAlbumsMany";

    /// <summary>Key of the header of what the merge changes.</summary>
    public const string ChangesHeader = "artistMergeChangesHeader";

    /// <summary>Key of the name shown for the files without album.</summary>
    public const string NoAlbum = "artistMergeNoAlbum";

    /// <summary>Key of the badge of an album folded into an album of the same name of the kept artist.</summary>
    public const string JoinsAlbum = "artistMergeJoinsAlbum";

    /// <summary>Key of the header of the list of smart playlists that can change.</summary>
    public const string PlaylistsHeader = "artistMergePlaylistsHeader";

    /// <summary>Key of the note added to a smart playlist whose criteria are rewritten.</summary>
    public const string PlaylistRewritten = "artistMergePlaylistRewritten";

    /// <summary>Key of the header of the list of reasons that block the merge.</summary>
    public const string BlockersHeader = "artistMergeBlockersHeader";

    /// <summary>Key of the header of the list of files that still carry the old name.</summary>
    public const string FailuresHeader = "artistMergeFailuresHeader";

    /// <summary>Key of the text of the button that keeps one of the two artists.</summary>
    public const string KeepThis = "artistMergeKeepThis";

    /// <summary>Key of the line that gives the genre of one artist. Takes the genre.</summary>
    public const string Genre = "artistMergeGenre";

    /// <summary>Key of the line that gives the country of one artist. Takes the country.</summary>
    public const string Country = "artistMergeCountry";

    /// <summary>Key of the line that gives the year a band was formed. Takes the year.</summary>
    public const string FormedYear = "artistMergeFormedYear";

    /// <summary>Key of the line that gives the official name of one artist. Takes the name.</summary>
    public const string OfficialName = "artistMergeOfficialName";

    /// <summary>Key of the tooltip shown when the official name differs from the name in the library.</summary>
    public const string OfficialNameDiffers = "artistMergeOfficialNameDiffers";

    /// <summary>Key of the badge shown on the artist whose name the biographies write.</summary>
    public const string NamedInBiography = "artistMergeNamedInBiography";

    /// <summary>Key of the tooltip of that badge.</summary>
    public const string NamedInBiographyHelp = "artistMergeNamedInBiographyHelp";

    /// <summary>Key of the note shown on an artist without MusicBrainz id nor biography.</summary>
    public const string NotEnriched = "artistMergeNotEnriched";

    /// <summary>Key of the sentence shown when the two artists share one title. Takes the title with its durations.</summary>
    public const string EvidenceProbableOne = "artistMergeEvidenceProbableOne";

    /// <summary>Key of the sentence shown when the two artists share several titles. Takes the count and the titles with their durations.</summary>
    public const string EvidenceProbableMany = "artistMergeEvidenceProbableMany";

    /// <summary>Key of the sentence shown when the two names are close but no title is shared.</summary>
    public const string EvidencePossible = "artistMergeEvidencePossible";

    /// <summary>Key of the placeholder of the box that searches the other artist.</summary>
    public const string OtherPlaceholder = "artistMergeOtherPlaceholder";

    /// <summary>Key of the text of the button that starts the merge.</summary>
    public const string StartButton = "artistMergeStart";

    /// <summary>Key of the text of the button that finishes an incomplete merge.</summary>
    public const string ResumeButton = "artistMergeResume";

    /// <summary>Key of the text of the button that leaves the dialog before the merge.</summary>
    public const string CancelButton = "artistMergeCancel";

    /// <summary>Key of the text of the button that leaves the dialog after an attempt.</summary>
    public const string CloseButton = "artistMergeClose";

    /// <summary>Key of the message used when no specific one matches.</summary>
    public const string GenericError = "artistMergeError_Generic";

    private static readonly Dictionary<string, string> ErrorKeys = new()
    {
        ["artist.merge.disabled"] = "trackEditError_Disabled",
        ["artist.merge.same_artist"] = "artistMergeError_SameArtist",
        ["artist.merge.pending_rename"] = "artistMergeError_PendingRename",
        ["artist.not_found"] = "artistMergeError_NotFound"
    };

    /// <summary>Gets every key of the screens of the merge that the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        Collision,
        Summary,
        Counts,
        CountsOne,
        FilesOne,
        FilesMany,
        TracksOne,
        TracksMany,
        AlbumsOne,
        AlbumsMany,
        ChangesHeader,
        NoAlbum,
        JoinsAlbum,
        PlaylistsHeader,
        PlaylistRewritten,
        BlockersHeader,
        FailuresHeader,
        KeepThis,
        Genre,
        Country,
        FormedYear,
        OfficialName,
        OfficialNameDiffers,
        NamedInBiography,
        NamedInBiographyHelp,
        NotEnriched,
        EvidenceProbableOne,
        EvidenceProbableMany,
        EvidencePossible,
        OtherPlaceholder,
        StartButton,
        ResumeButton,
        CancelButton,
        CloseButton,
        GenericError,
        .. ErrorKeys.Values.Distinct()
    ];

    /// <summary>Maps an error code of the merge to the key of its message.</summary>
    /// <param name="errorCode">The error code, for example <c>artist.merge.same_artist</c>.</param>
    /// <returns>The resource key, <see cref="GenericError"/> when the code is unknown.</returns>
    public static string Error(string? errorCode)
    {
        if (errorCode is not null && ErrorKeys.TryGetValue(errorCode, out string? key))
            return key;

        return GenericError;
    }
}