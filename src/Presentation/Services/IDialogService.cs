using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tracks.Services;
using Rok.ViewModels.LibraryHealth;

namespace Rok.Services;

public interface IDialogService
{
    Task ShowTextAsync(string title, string content, bool showTranslateButton = false, string targetLanguage = "fr");

    /// <summary>Shows the album edit dialog seeded with <paramref name="current"/>.</summary>
    /// <param name="current">The values the album has now.</param>
    /// <param name="taggedMode">Whether the fields written into the tags are hidden, locked or editable.</param>
    /// <param name="suggestions">The names the artist and genre fields suggest.</param>
    /// <param name="validateAsync">Judges the typed values when the user saves; returns the message to show, or <see langword="null"/> when they are accepted.</param>
    /// <returns>The edited values when the user confirms; <see langword="null"/> when the dialog is dismissed.</returns>
    Task<AlbumEditValues?> ShowEditAlbumAsync(AlbumEditValues current, AlbumTaggedFieldsMode taggedMode, AlbumEditSuggestions suggestions, Func<AlbumEditValues, Task<string?>> validateAsync);

    /// <summary>Shows the album tag write dialog: the confirmation, then the progress, then the result.</summary>
    /// <param name="prompt">What the write would do.</param>
    /// <param name="writeAsync">Runs the write and reports its progress; called again when the user retries.</param>
    /// <returns>The last outcome that changed the library (completed or partial); <see langword="null"/> when nothing was written.</returns>
    Task<AlbumTagWriteOutcome?> ShowAlbumTagWriteAsync(AlbumTagWritePrompt prompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>> writeAsync);

    /// <summary>Shows the album merge dialog: the choice of the albums, the preview, then the progress and the result.</summary>
    /// <param name="request">What the dialog starts with.</param>
    /// <param name="actions">What the dialog calls to preview, run and search.</param>
    /// <returns>The last outcome that changed the library (completed or partial); <see langword="null"/> when nothing was merged.</returns>
    Task<AlbumTagWriteOutcome?> ShowMergeAlbumsAsync(AlbumMergeDialogRequest request, AlbumMergeDialogActions actions);

    /// <summary>Shows the artist edit dialog seeded with <paramref name="current"/>.</summary>
    /// <param name="current">The values the artist has now.</param>
    /// <param name="nameMode">Whether the name field is hidden, locked or editable.</param>
    /// <param name="suggestions">The countries to pick and the genre names to suggest.</param>
    /// <param name="validateAsync">Judges the typed values (name and links included) when the user saves, whatever the name mode; returns the faulty field and its message, or <see langword="null"/> when the values are accepted.</param>
    /// <param name="duplicateHint">Gives, while the name is typed, a warning when another artist already carries it, or <see langword="null"/>.</param>
    /// <returns>The edited values when the user confirms; <see langword="null"/> when the dialog is dismissed.</returns>
    Task<ArtistEditValues?> ShowEditArtistAsync(ArtistEditValues current, ArtistNameMode nameMode, ArtistEditSuggestions suggestions, Func<ArtistEditValues, Task<ArtistEditError?>> validateAsync, Func<string, string?> duplicateHint);

    /// <summary>Shows the rename dialog: the confirmation, then the progress, then the result.</summary>
    /// <param name="preview">What the rename would do.</param>
    /// <param name="renameAsync">Runs the rename and reports its progress; called again when the user retries.</param>
    /// <returns>The last outcome of the rename; <see langword="null"/> when the user left without starting it.</returns>
    Task<ArtistRenameOutcome?> ShowRenameArtistAsync(ArtistRenamePreview preview, Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>> renameAsync);

    /// <summary>Shows the merge dialog: the choice of the artists, the preview, then the progress and the result.</summary>
    /// <param name="request">What the dialog starts with.</param>
    /// <param name="actions">What the dialog calls to preview, run and search.</param>
    /// <returns>The last outcome that changed the library (completed or partial); <see langword="null"/> when nothing was merged.</returns>
    Task<ArtistMergeOutcome?> ShowMergeArtistsAsync(ArtistMergeDialogRequest request, ArtistMergeDialogActions actions);

    /// <summary>Shows the dialog that asks for the new name of a genre. The dialog stays open while <paramref name="validateAsync"/> returns a refusal.</summary>
    /// <param name="currentName">The name the genre has now.</param>
    /// <param name="collisionHint">Gives, while the name is typed, a hint when another genre already carries it, or <see langword="null"/>.</param>
    /// <param name="validateAsync">Judges the typed name when the user confirms; returns the message to show, or <see langword="null"/> when the name is accepted.</param>
    /// <returns>The typed name when the user confirms; <see langword="null"/> when the dialog is dismissed.</returns>
    Task<string?> ShowRenameGenreAsync(string currentName, Func<string, string?> collisionHint, Func<string, Task<string?>> validateAsync);

    /// <summary>Shows the dialog that asks which genre another genre is merged into.</summary>
    /// <param name="candidates">The genres the user can pick.</param>
    /// <returns>The picked genre; <see langword="null"/> when the dialog is dismissed.</returns>
    Task<GenreMergeChoice?> ShowMergeGenreAsync(IReadOnlyList<GenreMergeChoice> candidates);

    /// <summary>Shows the track edit dialog. The dialog stays open while <paramref name="trySaveAsync"/> returns a refusal.</summary>
    /// <param name="current">The tag fields the track has now.</param>
    /// <param name="trySaveAsync">Saves the changed fields; returns the saved values, or the message to show.</param>
    /// <returns>The saved values; <see langword="null"/> when the dialog is dismissed.</returns>
    Task<TrackEditSaved?> ShowEditTrackAsync(TrackEditValues current, Func<TrackTagsEdit, Task<TrackEditAttempt>> trySaveAsync);

    /// <summary>Shows the dialog that replaces an album by a rip. The dialog stays open while the import is refused.</summary>
    /// <param name="viewModel">The loaded view model; <see cref="ReplaceAlbumDialogViewModel.Outcome"/> holds the result once the album is replaced.</param>
    /// <returns>A task that ends when the dialog closes.</returns>
    Task ShowReplaceAlbumAsync(ReplaceAlbumDialogViewModel viewModel);
}