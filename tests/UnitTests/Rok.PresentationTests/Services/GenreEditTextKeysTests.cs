using System.Xml.Linq;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class GenreEditTextKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static readonly string[] ScreenKeys =
    [
        "RenameGenreDialog.Title",
        "RenameGenreDialog.PrimaryButtonText",
        "RenameGenreDialog.CloseButtonText",
        "genreRenameNameBox.Header",
        "MergeGenreDialog.Title",
        "MergeGenreDialog.PrimaryButtonText",
        "MergeGenreDialog.CloseButtonText",
        "genreMergeTargetBox.Header",
        "genreMergeTargetBox.PlaceholderText",
        "genreMenuRename.Text",
        "genreMenuMerge.Text",
        "genreTagWritePendingBar.Title",
        "genreTagWritePendingBar.Message",
        "genreTagWriteResumeButton.Content"
    ];

    private static string StringsFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        return Path.Combine(directory.FullName, "src", "Presentation", "Strings");
    }

    private static Dictionary<string, string> Values(string folder, string language)
    {
        return XDocument.Load(Path.Combine(folder, language, "Resources.resw")).Root!.Elements("data")
            .ToDictionary(item => item.Attribute("name")!.Value, item => item.Element("value")!.Value);
    }

    [Theory(DisplayName = "every_known_genre_error_code_maps_to_a_specific_key")]
    [InlineData("genre.rename.disabled")]
    [InlineData("genre.merge.disabled")]
    [InlineData("genre.resume.disabled")]
    [InlineData("genre.rename.collision")]
    [InlineData("genre.rename.pending")]
    [InlineData("genre.merge.pending")]
    [InlineData("genre.rename.unchanged")]
    [InlineData("genre.rename.invalid_name")]
    [InlineData("genre.merge.same_genre")]
    [InlineData("genre.not_found")]
    public void KnownCode_MapsToASpecificKey(string code)
    {
        // Act
        string key = GenreEditTextKeys.Error(code);

        // Assert
        Assert.NotEqual(GenreEditTextKeys.GenericError, key);
        Assert.Contains(key, GenreEditTextKeys.AllKeys);
    }

    [Theory(DisplayName = "unknown_or_missing_genre_error_code_maps_to_the_generic_key")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("something.else")]
    public void UnknownCode_MapsToTheGenericKey(string? code)
    {
        // Act
        string key = GenreEditTextKeys.Error(code);

        // Assert
        Assert.Equal(GenreEditTextKeys.GenericError, key);
    }

    [Fact(DisplayName = "every_genre_edit_key_is_translated_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        // Arrange
        string folder = StringsFolder();
        string[] expected = [.. GenreEditTextKeys.AllKeys, .. ScreenKeys];

        foreach (string language in Languages)
        {
            Dictionary<string, string> values = Values(folder, language);

            // Act
            string[] missing = [.. expected.Where(key => !values.ContainsKey(key))];
            string[] empty = [.. expected.Where(key => values.TryGetValue(key, out string? value) && string.IsNullOrWhiteSpace(value))];

            // Assert
            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
            Assert.True(empty.Length == 0, $"{language} has empty values: {string.Join(", ", empty)}");
        }
    }

    [Fact(DisplayName = "the_genre_texts_keep_their_placeholders_and_no_square_brackets_in_every_language")]
    public void FormattedTexts_KeepTheirPlaceholders()
    {
        // Arrange
        string folder = StringsFolder();

        foreach (string language in Languages)
        {
            Dictionary<string, string> values = Values(folder, language);

            // Act
            bool renameChange = values[GenreEditTextKeys.RenameChange].Contains("{0}") && values[GenreEditTextKeys.RenameChange].Contains("{1}");
            bool renameCounts = values[GenreEditTextKeys.RenameCounts].Contains("{0}") && values[GenreEditTextKeys.RenameCounts].Contains("{1}") && values[GenreEditTextKeys.RenameCounts].Contains("{2}");
            bool collisionHint = values[GenreEditTextKeys.CollisionHint].Contains("{0}");
            bool mergeChange = values[GenreEditTextKeys.MergeChange].Contains("{0}") && values[GenreEditTextKeys.MergeChange].Contains("{1}");
            bool mergeCounts = Enumerable.Range(0, 4).All(index => values[GenreEditTextKeys.MergeCounts].Contains($"{{{index}}}"));
            bool mergePlaylists = values[GenreEditTextKeys.MergePlaylists].Contains("{0}");
            bool mergeIntro = Enumerable.Range(0, 3).All(index => values[GenreEditTextKeys.MergeCollisionIntro].Contains($"{{{index}}}"));
            string[] withBrackets = [.. ScreenKeys.Concat(GenreEditTextKeys.AllKeys).Where(key => values[key].Contains('[') || values[key].Contains(']'))];

            // Assert
            Assert.True(renameChange, $"{language} rename change");
            Assert.True(renameCounts, $"{language} rename counts");
            Assert.True(collisionHint, $"{language} collision hint");
            Assert.True(mergeChange, $"{language} merge change");
            Assert.True(mergeCounts, $"{language} merge counts");
            Assert.True(mergePlaylists, $"{language} merge playlists");
            Assert.True(mergeIntro, $"{language} merge intro");
            Assert.True(withBrackets.Length == 0, $"{language} has square brackets: {string.Join(", ", withBrackets)}");
        }
    }
}