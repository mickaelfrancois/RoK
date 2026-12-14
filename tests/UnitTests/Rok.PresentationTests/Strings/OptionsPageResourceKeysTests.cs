using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Rok.PresentationTests.Strings;

public partial class OptionsPageResourceKeysTests
{
    private const string Prefix = "OptionsPage";

    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static readonly string[] RemovedUids =
    [
        "OptionTabAbout", "OptionTabCommand", "OptionTabHealth", "OptionTabLibrary", "OptionTabOptions",
        "OptionTabShortcuts", "OptionTabStatistics",
        "CommandTabApiConfigTitle", "CommandTabApiDocBaseUrl", "CommandTabApiDocTitle", "CommandTabCliTitle",
        "CommandTabCliUsage", "CommandTabHeaderCommand", "CommandTabHeaderCommandDescription",
        "CommandTabHeaderDescription", "CommandTabHeaderEndpoint", "CommandTabHeaderMethod", "CommandTabHeaderTest",
        "ApiEndpointStopDesc", "ApiEndpointPlayDesc", "ApiEndpointVolumeDesc", "CliStopDesc", "CliPlayDesc",
        "OptionsSectionAppearance", "OptionsSectionAudioOutput", "OptionsSectionLibrary", "OptionsSectionOnline",
        "OptionsSectionPlayback", "OptionsSectionScrobbling",
        "OptionsHideArtistsSwitch", "OptionsHideEnableWebApi", "OptionsWebApiPort", "OptionsTelemetryEnabledSwitch",
        "AddLibraryFolderButton", "RemoveLibraryFolderButton", "SupportProjectButtonText", "StoreReviewButton",
        "ResetListenCountConfirmationTitle", "ResetListenCountTitleConfirmation", "resetListenCount",
        "resetListenCountToolTip", "optionsThemeLabel", "optionsLanguageLabel"
    ];

    [GeneratedRegex("x:Uid=\"([^\"]+)\"")]
    private static partial Regex UidPattern();

    private static string PresentationFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        return Path.Combine(directory.FullName, "src", "Presentation");
    }

    private static HashSet<string> Keys(string folder, string language)
    {
        return XDocument.Load(Path.Combine(folder, "Strings", language, "Resources.resw")).Root!.Elements("data")
            .Select(item => item.Attribute("name")!.Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> SourceFiles(string folder, string extension)
    {
        string separator = Path.DirectorySeparatorChar.ToString();

        return Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories)
            .Where(file =>
            {
                string relative = Path.GetRelativePath(folder, file);

                return !relative.StartsWith("bin" + separator) && !relative.StartsWith("obj" + separator);
            });
    }

    [Fact(DisplayName = "options_page_keys_are_identical_in_four_languages")]
    public void OptionsPageKeys_AreIdenticalInFourLanguages()
    {
        // Arrange
        string folder = PresentationFolder();
        Dictionary<string, HashSet<string>> byLanguage = Languages.ToDictionary(
            language => language,
            language => Keys(folder, language).Where(key => key.StartsWith(Prefix, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal));

        // Act
        HashSet<string> union = byLanguage.Values.SelectMany(keys => keys).ToHashSet(StringComparer.Ordinal);
        List<string> gaps = byLanguage
            .SelectMany(pair => union.Where(key => !pair.Value.Contains(key)).Select(key => $"{pair.Key}: {key}"))
            .ToList();

        // Assert
        Assert.NotEmpty(union);
        Assert.True(gaps.Count == 0, "Missing keys: " + string.Join(", ", gaps));
    }

    [Fact(DisplayName = "options_page_keys_are_all_referenced")]
    public void OptionsPageKeys_AreAllReferenced()
    {
        // Arrange
        string folder = PresentationFolder();
        HashSet<string> keys = Keys(folder, "en-US").Where(key => key.StartsWith(Prefix, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        HashSet<string> uids = SourceFiles(folder, ".xaml")
            .SelectMany(file => UidPattern().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        string code = string.Concat(SourceFiles(folder, ".cs").Select(File.ReadAllText));

        // Act
        List<string> unreferenced = keys
            .Where(key => !uids.Contains(key.Split('.')[0]) && !code.Contains("\"" + key + "\"", StringComparison.Ordinal))
            .ToList();

        // Assert
        Assert.NotEmpty(keys);
        Assert.True(unreferenced.Count == 0, "Unreferenced keys: " + string.Join(", ", unreferenced));
    }

    [Theory(DisplayName = "removed_options_keys_are_gone")]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("es-ES")]
    [InlineData("uk-UA")]
    public void RemovedOptionsKeys_AreAbsent(string language)
    {
        // Arrange
        HashSet<string> keys = Keys(PresentationFolder(), language);

        // Act
        List<string> leftovers = keys
            .Where(key => RemovedUids.Contains(key.Split('.')[0], StringComparer.Ordinal))
            .ToList();

        // Assert
        Assert.True(leftovers.Count == 0, "Removed keys still present: " + string.Join(", ", leftovers));
    }
}