using System.Globalization;
using Rok.Application.Features.Artists.Genre;

namespace Rok.Services;

/// <summary>Builds the texts of the artist genre change from the resource strings.</summary>
public static class ArtistGenreTexts
{
    /// <summary>Builds what the write dialog shows for a genre change that is about to start.</summary>
    /// <param name="preview">What the change would do.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The prompt.</returns>
    public static AlbumTagWritePrompt Prompt(ArtistGenreEditPreview preview, Func<string, string> localize)
    {
        return new AlbumTagWritePrompt(
            [Format(localize, ArtistGenreTextKeys.Change, preview.OldGenre, preview.NewGenre)],
            NoteLines(preview, localize),
            ArtistRenameTexts.BlockerLines(preview.Blockers, localize),
            false);
    }

    /// <summary>Builds what the write dialog shows for an interrupted genre write that is about to be finished.</summary>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The prompt.</returns>
    public static AlbumTagWritePrompt ResumePrompt(Func<string, string> localize)
    {
        return new AlbumTagWritePrompt([], [localize(ArtistGenreTextKeys.ResumeIntro)], [], true);
    }

    /// <summary>Gives the message of a refused request, the generic one when the code is unknown or has no text.</summary>
    /// <param name="errorCode">The error code of the request.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The message.</returns>
    public static string ErrorMessage(string? errorCode, Func<string, string> localize)
    {
        string message = localize(ArtistGenreTextKeys.Error(errorCode));

        return string.IsNullOrEmpty(message) ? localize(ArtistGenreTextKeys.GenericError) : message;
    }

    private static List<string> NoteLines(ArtistGenreEditPreview preview, Func<string, string> localize)
    {
        List<string> lines = [Format(localize, ArtistGenreTextKeys.Counts, preview.FileCount)];

        if (preview.CreatesGenre)
            lines.Add(Format(localize, ArtistGenreTextKeys.Created, preview.NewGenre));

        if (preview.GenreKeptCount > 0)
            lines.Add(Format(localize, ArtistGenreTextKeys.Kept, preview.GenreKeptCount));

        return lines;
    }

    private static string Format(Func<string, string> localize, string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(key), arguments);
    }
}