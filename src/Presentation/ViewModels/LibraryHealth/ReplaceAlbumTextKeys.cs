namespace Rok.ViewModels.LibraryHealth;

/// <summary>Resource keys of the texts of the replace-album dialog and flow.</summary>
public static class ReplaceAlbumTextKeys
{
    /// <summary>Tooltip of the icon button that replaces an album by a rip.</summary>
    public const string Tip = "replaceAlbumTip";

    /// <summary>Title of the dialog and of its messages; {0} is the album name.</summary>
    public const string Title = "replaceAlbumTitle";

    /// <summary>Primary button of the dialog.</summary>
    public const string Import = "replaceAlbumImport";

    /// <summary>Close button of the dialog.</summary>
    public const string Cancel = "replaceAlbumCancel";

    /// <summary>Button that closes a message.</summary>
    public const string Close = "replaceAlbumClose";

    /// <summary>Shown while the replacement runs.</summary>
    public const string Busy = "replaceAlbumBusy";

    /// <summary>Current album name; {0} is the name.</summary>
    public const string NameCurrent = "replaceAlbumNameCurrent";

    /// <summary>Album name of the rip; {0} is the name.</summary>
    public const string NameRip = "replaceAlbumNameRip";

    /// <summary>Check box that replaces the album cover by the rip cover.</summary>
    public const string CoverReplace = "replaceAlbumCoverReplace";

    /// <summary>Cover sizes; {0} is the size of the rip cover, {1} the size of the current cover.</summary>
    public const string CoverSizes = "replaceAlbumCoverSizes";

    /// <summary>Size shown when the album has no cover.</summary>
    public const string CoverNone = "replaceAlbumCoverNone";

    /// <summary>File size in kilobytes; {0} is the size.</summary>
    public const string SizeKb = "replaceAlbumSizeKb";

    /// <summary>Artist line; {0} is the artist.</summary>
    public const string Artist = "replaceAlbumArtist";

    /// <summary>Genre line; {0} is the genre.</summary>
    public const string Genre = "replaceAlbumGenre";

    /// <summary>Quality line; {0} is the bitrate before, {1} after.</summary>
    public const string Quality = "replaceAlbumQuality";

    /// <summary>A bitrate; {0} is the value in kb/s.</summary>
    public const string Bitrate = "replaceAlbumBitrate";

    /// <summary>Header of the list of the tracks now in the library.</summary>
    public const string CurrentSection = "replaceAlbumCurrentSection";

    /// <summary>Header of the list of the tracks after the replacement.</summary>
    public const string AfterSection = "replaceAlbumAfterSection";

    /// <summary>Column header: track number.</summary>
    public const string ColNumber = "replaceAlbumColNumber";

    /// <summary>Column header: title.</summary>
    public const string ColTitle = "replaceAlbumColTitle";

    /// <summary>Column header: bitrate and duration.</summary>
    public const string ColQuality = "replaceAlbumColQuality";

    /// <summary>Column header: state of the row.</summary>
    public const string ColState = "replaceAlbumColState";

    /// <summary>State: the file is replaced.</summary>
    public const string StateReplaced = "replaceAlbumStateReplaced";

    /// <summary>State: the file is added to the album.</summary>
    public const string StateAdded = "replaceAlbumStateAdded";

    /// <summary>State: the track stays as it is.</summary>
    public const string StateUnchanged = "replaceAlbumStateUnchanged";

    /// <summary>State: the track has no file in the rip and is removed.</summary>
    public const string StateRemoved = "replaceAlbumStateRemoved";

    /// <summary>State: the pairing needs the user's check.</summary>
    public const string StateToReview = "replaceAlbumStateToReview";

    /// <summary>Why a row is to check: several files fit.</summary>
    public const string ReasonAmbiguous = "replaceAlbumReasonAmbiguous";

    /// <summary>Why a row is to check: the durations differ; {0} is the gap in seconds.</summary>
    public const string ReasonDurationGap = "replaceAlbumReasonDurationGap";

    /// <summary>Why a row is to check: the rip has a lower bitrate.</summary>
    public const string ReasonLowerQuality = "replaceAlbumReasonLowerQuality";

    /// <summary>Choice that removes the current track, when the rip is taken as it is.</summary>
    public const string ChoiceRemove = "replaceAlbumChoiceRemove";

    /// <summary>Check box that takes the rip as it is and removes the tracks without a ripped file.</summary>
    public const string WholeAlbum = "replaceAlbumWholeAlbum";

    /// <summary>Label of the rip folder in the header.</summary>
    public const string RipFolderLabel = "replaceAlbumRipFolderLabel";

    /// <summary>Label of the library folder of the album in the header.</summary>
    public const string AlbumFolderLabel = "replaceAlbumAlbumFolderLabel";

    /// <summary>Choice that keeps the current track.</summary>
    public const string ChoiceKeep = "replaceAlbumChoiceKeep";

    /// <summary>Accessible name of the list of choices of a row; {0} is the title of the track.</summary>
    public const string ChoiceLabel = "replaceAlbumChoiceLabel";

    /// <summary>Check: same number of tracks; {0} is the count.</summary>
    public const string CheckCountSame = "replaceAlbumCheckCountSame";

    /// <summary>Check: the counts differ; {0} tracks of the album, {1} files of the rip.</summary>
    public const string CheckCountDiffers = "replaceAlbumCheckCountDiffers";

    /// <summary>Check: every replaced track keeps its title.</summary>
    public const string CheckTitlesSame = "replaceAlbumCheckTitlesSame";

    /// <summary>Check: {0} replaced tracks get another title.</summary>
    public const string CheckTitlesDiffer = "replaceAlbumCheckTitlesDiffer";

    /// <summary>Check: {0} rows to check.</summary>
    public const string CheckToReview = "replaceAlbumCheckToReview";

    /// <summary>Check: {0} tracks have no file in the rip and stay as they are.</summary>
    public const string CheckWithoutFile = "replaceAlbumCheckWithoutFile";

    /// <summary>Check: {0} tracks have no file in the rip and are removed.</summary>
    public const string CheckRemoved = "replaceAlbumCheckRemoved";

    /// <summary>Tooltip of a row whose title changes; {0} is the current title.</summary>
    public const string TitleChanged = "replaceAlbumTitleChanged";

    /// <summary>What stays the same, appended to the banner.</summary>
    public const string UnchangedBody = "replaceAlbumUnchangedBody";

    /// <summary>Banner; {0} is the number of files sent to the Recycle Bin, {1} the number of files copied.</summary>
    public const string Notice = "replaceAlbumNotice";

    /// <summary>Blocker; {0} is the number of folders.</summary>
    public const string BlockerMultipleFolders = "replaceAlbumBlockerMultipleFolders";

    /// <summary>Blocker: an artist rename is running.</summary>
    public const string BlockerArtistRenamePending = "replaceAlbumBlockerArtistRenamePending";

    /// <summary>Blocker: the rip names the album in several ways.</summary>
    public const string BlockerMultipleAlbumTags = "replaceAlbumBlockerMultipleAlbumTags";

    /// <summary>Blocker: a file name is already taken.</summary>
    public const string BlockerDestinationOccupied = "replaceAlbumBlockerDestinationOccupied";

    /// <summary>Blocker; {0} is the rip folder.</summary>
    public const string BlockerRipInsideLibrary = "replaceAlbumBlockerRipInsideLibrary";

    /// <summary>Blocker: tag writes are pending.</summary>
    public const string BlockerPendingTagWrites = "replaceAlbumBlockerPendingTagWrites";

    /// <summary>Blocker; {0} is the album name.</summary>
    public const string BlockerAlbumNameTaken = "replaceAlbumBlockerAlbumNameTaken";

    /// <summary>Blocker; {0} lists the files.</summary>
    public const string BlockerUnreadableRipFiles = "replaceAlbumBlockerUnreadableRipFiles";

    /// <summary>Blocker: the rip is still being captured.</summary>
    public const string BlockerRipCaptureInProgress = "replaceAlbumBlockerRipCaptureInProgress";

    /// <summary>Blocker: no audio file in the folder.</summary>
    public const string BlockerNoRipFile = "replaceAlbumBlockerNoRipFile";

    /// <summary>Blocker: no album matches.</summary>
    public const string BlockerUnresolved = "replaceAlbumBlockerUnresolved";

    /// <summary>Blocker not listed above.</summary>
    public const string BlockerGeneric = "replaceAlbumBlockerGeneric";

    /// <summary>Refusal: the album is gone.</summary>
    public const string ErrorNotFound = "replaceAlbumErrorNotFound";

    /// <summary>Refusal: an import or another change is running.</summary>
    public const string ErrorBusy = "replaceAlbumErrorBusy";

    /// <summary>Refusal: the replacement is blocked.</summary>
    public const string ErrorBlocked = "replaceAlbumErrorBlocked";

    /// <summary>Refusal: the rip or the album changed since the preview.</summary>
    public const string ErrorPlanChanged = "replaceAlbumErrorPlanChanged";

    /// <summary>Refusal: the replacement failed; {0} is the detail.</summary>
    public const string ErrorFailed = "replaceAlbumErrorFailed";

    /// <summary>Refusal not listed above.</summary>
    public const string ErrorGeneric = "replaceAlbumErrorGeneric";

    /// <summary>Message once the album is replaced.</summary>
    public const string Done = "replaceAlbumDone";

    /// <summary>Header of the warnings left after the replacement.</summary>
    public const string DoneWarnings = "replaceAlbumDoneWarnings";

    /// <summary>Gets every key the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        Tip,
        Title,
        Import,
        Cancel,
        Close,
        Busy,
        NameCurrent,
        NameRip,
        CoverReplace,
        CoverSizes,
        CoverNone,
        SizeKb,
        Artist,
        Genre,
        Quality,
        Bitrate,
        CurrentSection,
        AfterSection,
        ColNumber,
        ColTitle,
        ColQuality,
        ColState,
        StateReplaced,
        StateAdded,
        StateUnchanged,
        StateRemoved,
        StateToReview,
        ReasonAmbiguous,
        ReasonDurationGap,
        ReasonLowerQuality,
        ChoiceKeep,
        ChoiceRemove,
        WholeAlbum,
        RipFolderLabel,
        AlbumFolderLabel,
        ChoiceLabel,
        CheckCountSame,
        CheckCountDiffers,
        CheckTitlesSame,
        CheckTitlesDiffer,
        CheckToReview,
        CheckWithoutFile,
        CheckRemoved,
        TitleChanged,
        UnchangedBody,
        Notice,
        BlockerMultipleFolders,
        BlockerArtistRenamePending,
        BlockerMultipleAlbumTags,
        BlockerDestinationOccupied,
        BlockerRipInsideLibrary,
        BlockerPendingTagWrites,
        BlockerAlbumNameTaken,
        BlockerUnreadableRipFiles,
        BlockerRipCaptureInProgress,
        BlockerNoRipFile,
        BlockerUnresolved,
        BlockerGeneric,
        ErrorNotFound,
        ErrorBusy,
        ErrorBlocked,
        ErrorPlanChanged,
        ErrorFailed,
        ErrorGeneric,
        Done,
        DoneWarnings
    ];
}