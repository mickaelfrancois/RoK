using System.Xml.Linq;
using Rok.Application.Features.Artists.Genre;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class ArtistEditTextKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static string StringsFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        return Path.Combine(directory.FullName, "src", "Presentation", "Strings");
    }

    [Theory(DisplayName = "every_known_genre_error_code_maps_to_a_specific_key")]
    [InlineData("artist.genre.disabled")]
    [InlineData("artist.genre.pending")]
    [InlineData("artist.genre.rename_pending")]
    [InlineData("artist.genre.unchanged")]
    [InlineData("artist.genre.unused")]
    [InlineData("artist.not_found")]
    public void GenreError_KnownCode_MapsToASpecificKey(string code)
    {
        // Act
        string key = ArtistGenreTextKeys.Error(code);

        // Assert
        Assert.NotEqual(ArtistGenreTextKeys.GenericError, key);
        Assert.Contains(key, ArtistGenreTextKeys.AllKeys);
    }

    [Theory(DisplayName = "unknown_or_missing_genre_error_code_maps_to_the_generic_key")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("something.else")]
    public void GenreError_UnknownCode_MapsToTheGenericKey(string? code)
    {
        // Act
        string key = ArtistGenreTextKeys.Error(code);

        // Assert
        Assert.Equal(ArtistGenreTextKeys.GenericError, key);
    }

    [Fact(DisplayName = "every_artist_edit_and_genre_key_is_translated_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        // Arrange
        string folder = StringsFolder();
        string[] expected = [.. ArtistEditTextKeys.AllKeys, .. ArtistGenreTextKeys.AllKeys];

        foreach (string language in Languages)
        {
            XElement[] data = [.. XDocument.Load(Path.Combine(folder, language, "Resources.resw")).Root!.Elements("data")];
            HashSet<string?> names = [.. data.Select(item => item.Attribute("name")?.Value)];

            // Act
            string[] missing = [.. expected.Where(key => !names.Contains(key))];
            string[] empty = [.. data.Where(item => expected.Contains(item.Attribute("name")?.Value) && string.IsNullOrWhiteSpace(item.Element("value")?.Value)).Select(item => item.Attribute("name")!.Value)];

            // Assert
            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
            Assert.True(empty.Length == 0, $"{language} has empty values: {string.Join(", ", empty)}");
        }
    }

    [Fact(DisplayName = "every_artist_dialog_and_page_uid_key_is_translated_in_every_language")]
    public void EveryUidKey_ExistsInEveryResourceFile()
    {
        // Arrange
        string folder = StringsFolder();
        string[] expected =
        [
            "artistMenuRefresh.Text",
            "artistTagWritePendingBar.Title",
            "artistTagWritePendingBar.Message",
            "artistTagWriteResumeButton.Content",
            "artistCountryLabel.Text",
            "artistCountryNone.Content",
            "artistGenreLabel.Text",
            "artistGenreLockedNote.Text",
            "artistTagsLabel.Text",
            "artistTagsInput.PlaceholderText",
            "artistLinksExpander.Header",
            "artistLinkOfficialSite.Header"
        ];

        foreach (string language in Languages)
        {
            XElement[] data = [.. XDocument.Load(Path.Combine(folder, language, "Resources.resw")).Root!.Elements("data")];
            HashSet<string?> names = [.. data.Select(item => item.Attribute("name")?.Value)];

            // Act
            string[] missing = [.. expected.Where(key => !names.Contains(key))];

            // Assert
            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
        }
    }

    [Fact(DisplayName = "the_genre_prompt_lists_the_change_the_counts_and_the_blockers")]
    public void GenrePrompt_ListsChangeCountsAndBlockers()
    {
        // Arrange
        ArtistGenreEditPreview preview = new(7, "Rock", "Metal", true, 12, 12, 3, []);

        // Act
        AlbumTagWritePrompt prompt = ArtistGenreTexts.Prompt(preview, key => key == ArtistGenreTextKeys.Change ? "{0}>{1}" : "{0}");

        // Assert
        Assert.False(prompt.IsResume);
        Assert.Equal("Rock>Metal", Assert.Single(prompt.Changes));
        Assert.Equal(3, prompt.Notes.Count);
        Assert.Empty(prompt.Blockers);
    }
}