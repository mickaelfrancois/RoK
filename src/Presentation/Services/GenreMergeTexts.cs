using System.Globalization;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;

namespace Rok.Services;

/// <summary>Builds the texts of the genre merge from the resource strings.</summary>
public static class GenreMergeTexts
{
    /// <summary>Builds what the write dialog shows for a merge that is about to start.</summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="intro">A sentence that explains why the merge is proposed, or <see langword="null"/>.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The prompt.</returns>
    public static AlbumTagWritePrompt Prompt(GenreMergePreview preview, string? intro, Func<string, string> localize)
    {
        List<string> notes = [];

        if (!string.IsNullOrEmpty(intro))
            notes.Add(intro);

        notes.Add(Format(localize, GenreEditTextKeys.MergeCounts, preview.FileCount, preview.TrackCount, preview.AlbumCount, preview.ArtistCount));

        if (preview.SmartPlaylistCount > 0)
            notes.Add(Format(localize, GenreEditTextKeys.MergePlaylists, preview.SmartPlaylistCount));

        return new AlbumTagWritePrompt(
            [Format(localize, GenreEditTextKeys.MergeChange, preview.SourceName, preview.TargetName)],
            notes,
            ArtistRenameTexts.BlockerLines(preview.Blockers, localize),
            false);
    }

    /// <summary>Gives the sentence that explains why a rename leads to a merge.</summary>
    /// <param name="collision">The existing genre that carries the typed name.</param>
    /// <param name="sourceName">Name of the genre that is merged into it.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The sentence.</returns>
    public static string CollisionIntro(GenreRenameCollision collision, string sourceName, Func<string, string> localize)
    {
        return Format(localize, GenreEditTextKeys.MergeCollisionIntro, collision.Name, collision.TrackCount, sourceName);
    }

    /// <summary>Gives the message of a refused request, the generic one when the code is unknown or has no text.</summary>
    /// <param name="errorCode">The error code of the request.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The message.</returns>
    public static string ErrorMessage(string? errorCode, Func<string, string> localize)
    {
        return GenreRenameTexts.ErrorMessage(errorCode, localize);
    }

    private static string Format(Func<string, string> localize, string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(key), arguments);
    }
}