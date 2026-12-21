using System.Globalization;
using Rok.Application.Features.Genres.Rename;

namespace Rok.Services;

/// <summary>Builds the texts of the genre rename from the resource strings.</summary>
public static class GenreRenameTexts
{
    /// <summary>Builds what the write dialog shows for a rename that is about to start.</summary>
    /// <param name="preview">What the rename would do.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The prompt.</returns>
    public static AlbumTagWritePrompt Prompt(GenreRenamePreview preview, Func<string, string> localize)
    {
        return new AlbumTagWritePrompt(
            [Format(localize, GenreEditTextKeys.RenameChange, preview.OldName, preview.NewName)],
            [Format(localize, GenreEditTextKeys.RenameCounts, preview.FileCount, preview.AlbumCount, preview.TrackCount)],
            ArtistRenameTexts.BlockerLines(preview.Blockers, localize),
            false);
    }

    /// <summary>Builds what the write dialog shows for an interrupted write that is about to be finished.</summary>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The prompt.</returns>
    public static AlbumTagWritePrompt ResumePrompt(Func<string, string> localize)
    {
        return new AlbumTagWritePrompt([], [localize(GenreEditTextKeys.ResumeIntro)], [], true);
    }

    /// <summary>Gives the hint shown while the typed name is the one of another genre.</summary>
    /// <param name="collision">The other genre.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The hint.</returns>
    public static string CollisionHint(GenreRenameCollision collision, Func<string, string> localize)
    {
        return Format(localize, GenreEditTextKeys.CollisionHint, collision.Name);
    }

    /// <summary>Gives the message of a refused request, the generic one when the code is unknown or has no text.</summary>
    /// <param name="errorCode">The error code of the request.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The message.</returns>
    public static string ErrorMessage(string? errorCode, Func<string, string> localize)
    {
        string message = localize(GenreEditTextKeys.Error(errorCode));

        return string.IsNullOrEmpty(message) ? localize(GenreEditTextKeys.GenericError) : message;
    }

    private static string Format(Func<string, string> localize, string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(key), arguments);
    }
}