using System.Text.RegularExpressions;
using System.Xml.Linq;
using Rok.ViewModels.LibraryHealth;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class ReplaceAlbumTextKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static Dictionary<string, string> Load(string language)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        var data = XDocument.Load(Path.Combine(directory.FullName, "src", "Presentation", "Strings", language, "Resources.resw")).Root!.Elements("data");

        return data.ToDictionary(item => item.Attribute("name")!.Value, item => item.Element("value")!.Value);
    }

    [Fact(DisplayName = "every_replace_album_key_exists_and_is_not_empty_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        foreach (var language in Languages)
        {
            var values = Load(language);

            var missing = ReplaceAlbumTextKeys.AllKeys.Where(key => !values.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text)).ToArray();

            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
        }
    }

    [Fact(DisplayName = "every_replace_album_key_keeps_its_placeholders_in_every_language")]
    public void EveryKey_KeepsItsPlaceholders()
    {
        var reference = Load("en-US");

        foreach (var language in Languages)
        {
            var values = Load(language);

            var different = ReplaceAlbumTextKeys.AllKeys
                .Where(key => Placeholders(values[key]) != Placeholders(reference[key]))
                .ToArray();

            Assert.True(different.Length == 0, $"{language} changes the placeholders of: {string.Join(", ", different)}");
        }
    }

    [Fact(DisplayName = "replace_album_keys_hold_no_brackets_and_are_unique")]
    public void AllKeys_HaveNoBracketsAndNoDuplicate()
    {
        Assert.DoesNotContain(ReplaceAlbumTextKeys.AllKeys, key => key.Contains('[') || key.Contains(']'));
        Assert.Equal(ReplaceAlbumTextKeys.AllKeys.Count, ReplaceAlbumTextKeys.AllKeys.Distinct().Count());
    }

    private static string Placeholders(string text)
    {
        return string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(match => match.Value).Order(StringComparer.Ordinal));
    }
}