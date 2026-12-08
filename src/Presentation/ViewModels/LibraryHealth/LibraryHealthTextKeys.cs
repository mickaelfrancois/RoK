namespace Rok.ViewModels.LibraryHealth;

/// <summary>Resource keys of the texts the library health view model builds.</summary>
public static class LibraryHealthTextKeys
{
    /// <summary>Label of the duplicates card.</summary>
    public const string CardDuplicates = "libraryHealthCardDuplicates";

    /// <summary>Label of the missing covers card.</summary>
    public const string CardCovers = "libraryHealthCardCovers";

    /// <summary>Label of the incomplete tags card.</summary>
    public const string CardTags = "libraryHealthCardTags";

    /// <summary>Label of the artists card.</summary>
    public const string CardArtists = "libraryHealthCardArtists";

    /// <summary>Label of the quality card.</summary>
    public const string CardQuality = "libraryHealthCardQuality";

    /// <summary>Sub-title of the quality card. Takes the albums at 128 kb/s and the suspect lossless albums.</summary>
    public const string CardQualityHint = "libraryHealthCardQualityHint";

    /// <summary>Pill of the albums with lossy files under 128 kb/s. Takes the count.</summary>
    public const string PillQualityLow = "libraryHealthPillQualityLow";

    /// <summary>Pill of the albums with lossy files at 128 kb/s. Takes the count.</summary>
    public const string PillQualityMedium = "libraryHealthPillQualityMedium";

    /// <summary>Pill of the albums with suspect lossless files. Takes the count.</summary>
    public const string PillQualitySuspect = "libraryHealthPillQualitySuspect";

    /// <summary>Help of the low bitrate list.</summary>
    public const string HelpQualityLow = "libraryHealthHelpQualityLow";

    /// <summary>Help of the 128 kb/s list.</summary>
    public const string HelpQualityMedium = "libraryHealthHelpQualityMedium";

    /// <summary>Help of the suspect lossless list.</summary>
    public const string HelpQualitySuspect = "libraryHealthHelpQualitySuspect";

    /// <summary>Empty state of the low bitrate list.</summary>
    public const string EmptyQualityLow = "libraryHealthEmptyQualityLow";

    /// <summary>Empty state of the 128 kb/s list.</summary>
    public const string EmptyQualityMedium = "libraryHealthEmptyQualityMedium";

    /// <summary>Empty state of the suspect lossless list.</summary>
    public const string EmptyQualitySuspect = "libraryHealthEmptyQualitySuspect";

    /// <summary>Help of the quality list while every kind is listed.</summary>
    public const string HelpQualityAll = "libraryHealthHelpQualityAll";

    /// <summary>Empty state of the quality list while every kind is listed.</summary>
    public const string EmptyQualityAll = "libraryHealthEmptyQualityAll";

    /// <summary>Badge of a row with lossy files under 128 kb/s.</summary>
    public const string QualityBadgeLow = "libraryHealthQualityBadgeLow";

    /// <summary>Badge of a row with lossy files at 128 kb/s.</summary>
    public const string QualityBadgeMedium = "libraryHealthQualityBadgeMedium";

    /// <summary>Badge of a row with suspect lossless files.</summary>
    public const string QualityBadgeSuspect = "libraryHealthQualityBadgeSuspect";

    /// <summary>Sub-title of a low quality album. Takes the artist, the affected tracks, the album tracks and the lowest bitrate.</summary>
    public const string QualitySubtitle = "libraryHealthQualitySubtitle";

    /// <summary>Title of the row of the tracks without album.</summary>
    public const string NoAlbum = "libraryHealthNoAlbum";

    /// <summary>Text shown in place of the artist of a compilation.</summary>
    public const string Compilation = "libraryHealthCompilation";

    /// <summary>Sub-title of the duplicates card.</summary>
    public const string CardDuplicatesHint = "libraryHealthCardDuplicatesHint";

    /// <summary>Sub-title of the missing covers card.</summary>
    public const string CardCoversHint = "libraryHealthCardCoversHint";

    /// <summary>Sub-title of the incomplete tags card. Takes the missing numbers, years and genres.</summary>
    public const string CardTagsHint = "libraryHealthCardTagsHint";

    /// <summary>Sub-title of the artists card. Takes the artists without photo and the close names.</summary>
    public const string CardArtistsHint = "libraryHealthCardArtistsHint";

    /// <summary>Pill of the tracks without number. Takes the count.</summary>
    public const string PillNumber = "libraryHealthPillNumber";

    /// <summary>Pill of the albums without year. Takes the count.</summary>
    public const string PillYear = "libraryHealthPillYear";

    /// <summary>Pill of the tracks and albums without genre. Takes the count.</summary>
    public const string PillGenre = "libraryHealthPillGenre";

    /// <summary>Pill of the close artist names. Takes the probable and the to-check counts.</summary>
    public const string PillNames = "libraryHealthPillNames";

    /// <summary>Pill of the artists without photo. Takes the count.</summary>
    public const string PillPhoto = "libraryHealthPillPhoto";

    /// <summary>Help text of the duplicates inside one album.</summary>
    public const string HelpSameAlbum = "libraryHealthHelpSameAlbum";

    /// <summary>Help text of the missing covers.</summary>
    public const string HelpCovers = "libraryHealthHelpCovers";

    /// <summary>Help text of the tracks without number. Takes the count.</summary>
    public const string HelpNumber = "libraryHealthHelpNumber";

    /// <summary>Help text of the albums without year. Takes the count.</summary>
    public const string HelpYear = "libraryHealthHelpYear";

    /// <summary>Help text of the tracks and albums without genre. Takes the count.</summary>
    public const string HelpGenre = "libraryHealthHelpGenre";

    /// <summary>Help text of the close artist names.</summary>
    public const string HelpNames = "libraryHealthHelpNames";

    /// <summary>Help text of the artists without photo.</summary>
    public const string HelpPhoto = "libraryHealthHelpPhoto";

    /// <summary>Title of the empty state.</summary>
    public const string EmptyTitle = "libraryHealthEmptyTitle";

    /// <summary>Sentence of the empty duplicates list.</summary>
    public const string EmptyDuplicates = "libraryHealthEmptyDuplicates";

    /// <summary>Sentence of the empty missing covers list.</summary>
    public const string EmptyCovers = "libraryHealthEmptyCovers";

    /// <summary>Sentence of the empty list of tracks without number.</summary>
    public const string EmptyNumber = "libraryHealthEmptyNumber";

    /// <summary>Sentence of the empty list of albums without year.</summary>
    public const string EmptyYear = "libraryHealthEmptyYear";

    /// <summary>Sentence of the empty list of items without genre.</summary>
    public const string EmptyGenre = "libraryHealthEmptyGenre";

    /// <summary>Sentence of the empty list of close artist names.</summary>
    public const string EmptyNames = "libraryHealthEmptyNames";

    /// <summary>Sentence of the empty list of artists without photo.</summary>
    public const string EmptyPhoto = "libraryHealthEmptyPhoto";

    /// <summary>Sentence of a list emptied by the search; {0} is the search text.</summary>
    public const string EmptySearch = "libraryHealthEmptySearch";

    /// <summary>Title of a list emptied by the search.</summary>
    public const string EmptySearchTitle = "libraryHealthEmptySearchTitle";

    /// <summary>Count shown next to the search; {0} is the rows shown, {1} the rows of the list.</summary>
    public const string SearchCount = "libraryHealthSearchCount";

    /// <summary>Reason of a duplicate group inside one album.</summary>
    public const string WhySameAlbum = "libraryHealthWhySameAlbum";

    /// <summary>Sub-title of a duplicate group. Takes the artist, the file count and the reason.</summary>
    public const string GroupSubtitle = "libraryHealthGroupSubtitle";

    /// <summary>File size in megabytes. Takes the size.</summary>
    public const string SizeMb = "libraryHealthSizeMb";

    /// <summary>Quality of a lossy file. Takes the bitrate in kb/s.</summary>
    public const string QualityLossy = "libraryHealthQualityLossy";

    /// <summary>Quality of a lossless file. Takes the bit depth and the sample rate in kHz.</summary>
    public const string QualityLossless = "libraryHealthQualityLossless";

    /// <summary>Line of the last analysis. Takes the age, the track count, the album count and the duration in seconds.</summary>
    public const string LastRun = "libraryHealthLastRun";

    /// <summary>Age of an analysis made less than a minute ago.</summary>
    public const string AgoNow = "libraryHealthAgoNow";

    /// <summary>Age in minutes. Takes the count.</summary>
    public const string AgoMinutes = "libraryHealthAgoMinutes";

    /// <summary>Age in hours. Takes the count.</summary>
    public const string AgoHours = "libraryHealthAgoHours";

    /// <summary>Age in days. Takes the count.</summary>
    public const string AgoDays = "libraryHealthAgoDays";

    /// <summary>One album.</summary>
    public const string AlbumCountOne = "libraryHealthAlbumCountOne";

    /// <summary>Several albums. Takes the count.</summary>
    public const string AlbumCountMany = "libraryHealthAlbumCountMany";

    /// <summary>One track.</summary>
    public const string TrackCountOne = "libraryHealthTrackCountOne";

    /// <summary>Several tracks. Takes the count.</summary>
    public const string TrackCountMany = "libraryHealthTrackCountMany";

    /// <summary>Badge of a probable name match.</summary>
    public const string BadgeProbable = "libraryHealthBadgeProbable";

    /// <summary>Badge of a name match to check.</summary>
    public const string BadgeToCheck = "libraryHealthBadgeToCheck";

    /// <summary>Badge of the artist name that the biographies write.</summary>
    public const string NamedInBiography = "libraryHealthNamedInBiography";

    /// <summary>Text of the button that opens a track.</summary>
    public const string FixTrack = "libraryHealthFixTrack";

    /// <summary>Text of the button that opens an album.</summary>
    public const string FixAlbum = "libraryHealthFixAlbum";

    /// <summary>Tool tip of the merge button when writing tags is off.</summary>
    public const string MergeDisabled = "libraryHealthMergeDisabled";

    /// <summary>Tool tip of the merge button when a rename is pending.</summary>
    public const string MergePending = "libraryHealthMergePending";

    /// <summary>Message shown when the analysis fails.</summary>
    public const string Error = "libraryHealthError";

    /// <summary>Accessible name of the icon-only play button.</summary>
    public const string PlayAction = "libraryHealthPlayAction";

    /// <summary>Accessible name of the placeholder shown for a missing cover.</summary>
    public const string CoverMissing = "libraryHealthCoverMissing";

    /// <summary>Accessible name of the placeholder shown for a missing artist photo.</summary>
    public const string PhotoMissing = "libraryHealthPhotoMissing";

    /// <summary>Label of the consistency card.</summary>
    public const string CardConsistency = "libraryHealthCardConsistency";

    /// <summary>Sub-title of the consistency card.</summary>
    public const string CardConsistencyHint = "libraryHealthCardConsistencyHint";

    /// <summary>Pill of the moved album folders; {0} is the count.</summary>
    public const string PillFolders = "libraryHealthPillFolders";

    /// <summary>Pill of the wrong album track counts; {0} is the count.</summary>
    public const string PillTrackCounts = "libraryHealthPillTrackCounts";

    /// <summary>Pill of the playlists pointing to deleted tracks; {0} is the count.</summary>
    public const string PillPlaylists = "libraryHealthPillPlaylists";

    /// <summary>Pill of the tracks whose file is gone; {0} is the count.</summary>
    public const string PillMissingFiles = "libraryHealthPillMissingFiles";

    /// <summary>Help text of the wrong album track counts.</summary>
    public const string HelpTrackCounts = "libraryHealthHelpTrackCounts";

    /// <summary>Help text of the playlists pointing to deleted tracks.</summary>
    public const string HelpPlaylists = "libraryHealthHelpPlaylists";

    /// <summary>Help text of the tracks whose file is gone.</summary>
    public const string HelpMissingFiles = "libraryHealthHelpMissingFiles";

    /// <summary>Sentence of the empty track counts list.</summary>
    public const string EmptyTrackCounts = "libraryHealthEmptyTrackCounts";

    /// <summary>Sentence of the empty playlists list.</summary>
    public const string EmptyPlaylists = "libraryHealthEmptyPlaylists";

    /// <summary>Sentence of the empty missing files list.</summary>
    public const string EmptyMissingFiles = "libraryHealthEmptyMissingFiles";

    /// <summary>Label of the folder stored for an album.</summary>
    public const string LabelOldFolder = "libraryHealthLabelOldFolder";

    /// <summary>Label of the folder that holds the tracks of an album.</summary>
    public const string LabelNewFolder = "libraryHealthLabelNewFolder";

    /// <summary>Label of the track count stored for an album.</summary>
    public const string LabelStoredCount = "libraryHealthLabelStoredCount";

    /// <summary>Label of the number of tracks of an album.</summary>
    public const string LabelActualCount = "libraryHealthLabelActualCount";

    /// <summary>Label of the number of playlist entries pointing to deleted tracks.</summary>
    public const string LabelMissingEntries = "libraryHealthLabelMissingEntries";

    /// <summary>Label of the file of a track that is gone.</summary>
    public const string LabelMissingFile = "libraryHealthLabelMissingFile";

    /// <summary>Text of the button that opens an album.</summary>
    public const string OpenAlbum = "libraryHealthOpenAlbum";

    /// <summary>Text of the button that opens a playlist.</summary>
    public const string OpenPlaylist = "libraryHealthOpenPlaylist";

    /// <summary>Text of the button that opens a track.</summary>
    public const string OpenTrack = "libraryHealthOpenTrack";

    /// <summary>Title of the confirmation before tracks are removed from the library.</summary>
    public const string ConfirmRemoveTitle = "libraryHealthConfirmRemoveTitle";

    /// <summary>Text of the confirmation before tracks are removed; {0} is the count.</summary>
    public const string ConfirmRemoveText = "libraryHealthConfirmRemoveText";

    /// <summary>Button that confirms the removal of tracks.</summary>
    public const string ConfirmRemoveButton = "libraryHealthConfirmRemoveButton";

    /// <summary>Tooltip of the picture area of a card, which opens the file picker.</summary>
    public const string AddPictureTip = "libraryHealthAddPictureTip";

    /// <summary>Tooltip of the icon button that opens the album page.</summary>
    public const string OpenAlbumTip = "libraryHealthOpenAlbumTip";

    /// <summary>Tooltip of the icon button that opens the album folder.</summary>
    public const string OpenFolderTip = "libraryHealthOpenFolderTip";

    /// <summary>Tooltip of the icon button that opens the artist page.</summary>
    public const string OpenArtistTip = "libraryHealthOpenArtistTip";

    /// <summary>Title of the confirmation before tag writing is turned on.</summary>
    public const string EnableTagWritingTitle = "libraryHealthEnableTagWritingTitle";

    /// <summary>Text of the confirmation before tag writing is turned on.</summary>
    public const string EnableTagWritingText = "libraryHealthEnableTagWritingText";

    /// <summary>Button that turns on tag writing.</summary>
    public const string EnableTagWritingConfirm = "libraryHealthEnableTagWritingConfirm";

    /// <summary>Button that closes a confirmation without doing anything.</summary>
    public const string CancelButton = "libraryHealthCancelButton";

    /// <summary>Help text of the album folders.</summary>
    public const string HelpFolders = "libraryHealthHelpFolders";

    /// <summary>Sentence of the empty album folders list.</summary>
    public const string EmptyFolders = "libraryHealthEmptyFolders";

    /// <summary>Shown in place of the new folder when the tracks are not in one existing folder.</summary>
    public const string FolderNoTarget = "libraryHealthFolderNoTarget";

    /// <summary>Message once an album points to its new folder.</summary>
    public const string FolderFixed = "libraryHealthFolderFixed";

    /// <summary>Message once a consistency issue is fixed.</summary>
    public const string IssueFixed = "libraryHealthIssueFixed";

    /// <summary>Message when a fix could not be applied.</summary>
    public const string FixFailed = "libraryHealthFixFailed";

    /// <summary>Message when no picture was found automatically and the browser was opened.</summary>
    public const string StatusBrowserOpened = "libraryHealthStatusBrowserOpened";

    /// <summary>Message when the album folder does not exist.</summary>
    public const string StatusFolderMissing = "libraryHealthStatusFolderMissing";

    /// <summary>Message when a dropped link could not be downloaded.</summary>
    public const string StatusDownloadFailed = "libraryHealthStatusDownloadFailed";

    /// <summary>Message when the dropped data is not a picture.</summary>
    public const string StatusNotAnImage = "libraryHealthStatusNotAnImage";

    /// <summary>Message when a drop held nothing usable.</summary>
    public const string StatusNothingDropped = "libraryHealthStatusNothingDropped";

    /// <summary>Message when the picture could not be written.</summary>
    public const string StatusFailed = "libraryHealthStatusFailed";

    /// <summary>Tooltip of the icon button that deletes the files of an album.</summary>
    public const string DeleteAlbumTip = "libraryHealthDeleteAlbumTip";

    /// <summary>Title of the deletion dialogs; {0} is the album name.</summary>
    public const string DeleteAlbumTitle = "libraryHealthDeleteAlbumTitle";

    /// <summary>Line of a folder sent to the Recycle Bin; {0} is the path.</summary>
    public const string DeleteAlbumFolder = "libraryHealthDeleteAlbumFolder";

    /// <summary>Line of a file sent to the Recycle Bin; {0} is the path.</summary>
    public const string DeleteAlbumFile = "libraryHealthDeleteAlbumFile";

    /// <summary>Line that groups files of one folder; {0} is the count, {1} the folder.</summary>
    public const string DeleteAlbumFilesIn = "libraryHealthDeleteAlbumFilesIn";

    /// <summary>Total line; {0} is the number of files, {1} their size.</summary>
    public const string DeleteAlbumSummary = "libraryHealthDeleteAlbumSummary";

    /// <summary>Tells that folders go to the Recycle Bin and can be restored.</summary>
    public const string DeleteAlbumRecycleFolder = "libraryHealthDeleteAlbumRecycleFolder";

    /// <summary>Tells that files go to the Recycle Bin and can be restored.</summary>
    public const string DeleteAlbumRecycleFiles = "libraryHealthDeleteAlbumRecycleFiles";

    /// <summary>What the library loses; {0} listens, {1} rated tracks, {2} playlists.</summary>
    public const string DeleteAlbumLosses = "libraryHealthDeleteAlbumLosses";

    /// <summary>Button that confirms the deletion.</summary>
    public const string DeleteAlbumConfirm = "libraryHealthDeleteAlbumConfirm";

    /// <summary>Refusal: a track of the album is playing or queued.</summary>
    public const string DeleteAlbumInPlayback = "libraryHealthDeleteAlbumInPlayback";

    /// <summary>Refusal: a target is on a volume without a Recycle Bin.</summary>
    public const string DeleteAlbumNoRecycleBin = "libraryHealthDeleteAlbumNoRecycleBin";

    /// <summary>Refusal: the files changed since the confirmation.</summary>
    public const string DeleteAlbumPlanChanged = "libraryHealthDeleteAlbumPlanChanged";

    /// <summary>Refusal: the album could not be deleted.</summary>
    public const string DeleteAlbumError = "libraryHealthDeleteAlbumError";

    /// <summary>Header of the list of files that could not be deleted.</summary>
    public const string DeleteAlbumPartial = "libraryHealthDeleteAlbumPartial";

    /// <summary>Button that closes a message.</summary>
    public const string DeleteAlbumClose = "libraryHealthDeleteAlbumClose";

    /// <summary>Gets every key the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        CardDuplicates,
        CardQuality,
        CardQualityHint,
        PillQualityLow,
        PillQualityMedium,
        PillQualitySuspect,
        HelpQualityLow,
        HelpQualityMedium,
        HelpQualitySuspect,
        EmptyQualityLow,
        EmptyQualityMedium,
        EmptyQualitySuspect,
        HelpQualityAll,
        EmptyQualityAll,
        QualityBadgeLow,
        QualityBadgeMedium,
        QualityBadgeSuspect,
        QualitySubtitle,
        NoAlbum,
        Compilation,
        CardCovers,
        CardTags,
        CardArtists,
        CardDuplicatesHint,
        CardCoversHint,
        CardTagsHint,
        CardArtistsHint,
        PillNumber,
        PillYear,
        PillGenre,
        PillNames,
        PillPhoto,
        HelpSameAlbum,
        HelpCovers,
        HelpNumber,
        HelpYear,
        HelpGenre,
        HelpNames,
        HelpPhoto,
        EmptyTitle,
        EmptyDuplicates,
        EmptyCovers,
        EmptyNumber,
        EmptyYear,
        EmptyGenre,
        EmptyNames,
        EmptyPhoto,
        EmptySearch,
        EmptySearchTitle,
        SearchCount,
        WhySameAlbum,
        GroupSubtitle,
        SizeMb,
        QualityLossy,
        QualityLossless,
        LastRun,
        AgoNow,
        AgoMinutes,
        AgoHours,
        AgoDays,
        AlbumCountOne,
        AlbumCountMany,
        TrackCountOne,
        TrackCountMany,
        BadgeProbable,
        BadgeToCheck,
        NamedInBiography,
        FixTrack,
        FixAlbum,
        MergeDisabled,
        MergePending,
        Error,
        PlayAction,
        CoverMissing,
        PhotoMissing,
        CardConsistency,
        CardConsistencyHint,
        PillFolders,
        PillTrackCounts,
        PillPlaylists,
        PillMissingFiles,
        HelpFolders,
        HelpTrackCounts,
        HelpPlaylists,
        HelpMissingFiles,
        EmptyFolders,
        EmptyTrackCounts,
        EmptyPlaylists,
        EmptyMissingFiles,
        LabelOldFolder,
        LabelNewFolder,
        LabelStoredCount,
        LabelActualCount,
        LabelMissingEntries,
        LabelMissingFile,
        OpenAlbum,
        OpenPlaylist,
        OpenTrack,
        ConfirmRemoveTitle,
        ConfirmRemoveText,
        ConfirmRemoveButton,
        AddPictureTip,
        OpenAlbumTip,
        OpenFolderTip,
        OpenArtistTip,
        EnableTagWritingTitle,
        EnableTagWritingText,
        EnableTagWritingConfirm,
        CancelButton,
        FolderNoTarget,
        FolderFixed,
        IssueFixed,
        FixFailed,
        StatusBrowserOpened,
        StatusFolderMissing,
        StatusDownloadFailed,
        StatusNotAnImage,
        StatusNothingDropped,
        StatusFailed,
        DeleteAlbumTip,
        DeleteAlbumTitle,
        DeleteAlbumFolder,
        DeleteAlbumFile,
        DeleteAlbumFilesIn,
        DeleteAlbumSummary,
        DeleteAlbumRecycleFolder,
        DeleteAlbumRecycleFiles,
        DeleteAlbumLosses,
        DeleteAlbumConfirm,
        DeleteAlbumInPlayback,
        DeleteAlbumNoRecycleBin,
        DeleteAlbumPlanChanged,
        DeleteAlbumError,
        DeleteAlbumPartial,
        DeleteAlbumClose
    ];
}