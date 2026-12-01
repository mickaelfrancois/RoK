using System.Xml.Linq;
using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public class SmartPlaylistTextKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static readonly string[] RawNames = ["Equal", "Vrai", "Faux", "Se terminer"];

    private static string StringsFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "src", "Presentation", "Strings");
    }

    private static Dictionary<string, string> Resources(string language) =>
        XDocument.Load(Path.Combine(StringsFolder(), language, "Resources.resw")).Root!
            .Elements("data")
            .ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")!.Value);

    [Fact(DisplayName = "every_smart_editor_key_is_translated_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        // Arrange
        IReadOnlyList<string> keys = SmartPlaylistTextKeys.AllKeys();

        foreach (string language in Languages)
        {
            Dictionary<string, string> resources = Resources(language);

            // Act
            string[] missing = [.. keys.Where(key => !resources.TryGetValue(key, out string? value) || string.IsNullOrWhiteSpace(value))];

            // Assert
            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
        }
    }

    [Fact(DisplayName = "every_smart_editor_resource_is_a_known_key_in_every_language")]
    public void EveryEditorResource_IsReferencedByTheKeyTable()
    {
        // Arrange
        HashSet<string> keys = [.. SmartPlaylistTextKeys.AllKeys()];

        foreach (string language in Languages)
        {
            // Act
            string[] orphans = [.. Resources(language).Keys.Where(name => name.StartsWith("smartEditor", StringComparison.Ordinal) && !keys.Contains(name))];

            // Assert
            Assert.True(orphans.Length == 0, $"{language} has unused: {string.Join(", ", orphans)}");
        }
    }

    [Fact(DisplayName = "all_keys_are_non_empty_and_distinct")]
    public void AllKeys_AreDistinct()
    {
        // Act
        IReadOnlyList<string> keys = SmartPlaylistTextKeys.AllKeys();

        // Assert
        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(key)));
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(keys, key => Assert.DoesNotContain('[', key));
    }

    [Fact(DisplayName = "french_labels_contain_no_raw_operator_names")]
    public void FrenchLabels_HaveNoRawOperatorNames()
    {
        // Arrange
        Dictionary<string, string> french = Resources("fr-FR");

        // Act
        string[] offenders = [.. SmartPlaylistTextKeys.AllKeys().Where(key => RawNames.Any(raw => french[key].Contains(raw, StringComparison.Ordinal)))];

        // Assert
        Assert.True(offenders.Length == 0, $"Raw names in: {string.Join(", ", offenders)}");
        Assert.NotEqual(french[SmartPlaylistTextKeys.Sort(SmartPlaylistSelectBy.MostRecent)], french[SmartPlaylistTextKeys.Sort(SmartPlaylistSelectBy.Newest)]);
    }

    [Theory(DisplayName = "sort_labels_are_unique_in_every_language")]
    [InlineData("fr-FR")]
    [InlineData("en-US")]
    [InlineData("es-ES")]
    [InlineData("uk-UA")]
    public void SortLabels_AreUnique(string language)
    {
        // Arrange
        Dictionary<string, string> resources = Resources(language);

        // Act
        string[] labels = [.. Enum.GetValues<SmartPlaylistSelectBy>().Select(sort => resources[SmartPlaylistTextKeys.Sort(sort)])];

        // Assert
        Assert.Equal(labels.Length, labels.Distinct().Count());
    }

    [Fact(DisplayName = "is_bestof_label_does_not_reuse_the_count_key")]
    public void IsBestof_HasItsOwnKey()
    {
        // Act
        string key = SmartPlaylistTextKeys.Field(SmartPlaylistEntity.Albums, SmartPlaylistField.IsBestof);

        // Assert
        Assert.NotEqual(SmartPlaylistTextKeys.Field(SmartPlaylistEntity.Artists, SmartPlaylistField.BestofCount), key);
        Assert.DoesNotContain("playlistGroup", key, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "unknown_operator_combination_falls_back_to_the_generic_label")]
    public void Operator_FallsBackToGenericLabel()
    {
        // Act
        string key = SmartPlaylistTextKeys.Operator(SmartPlaylistValueKind.YesNo, SmartPlaylistOperator.Between);

        // Assert
        Assert.Equal(SmartPlaylistTextKeys.GenericOperator, key);
    }
}