using System.Xml.Linq;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public class RemoteReferenceTextKeysTests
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

    [Fact(DisplayName = "web_api_reference_and_cli_description_keys_exist")]
    public void ReferenceKeys_ExistInEveryLanguage()
    {
        var keys = WebApiReference.Routes.Select(route => route.DescriptionKey)
            .Concat(CommandLineReference.Commands.Select(command => command.DescriptionKey))
            .ToArray();

        foreach (var language in Languages)
        {
            var values = Load(language);

            var missing = keys.Where(key => !values.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text)).ToArray();

            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
        }
    }

    [Fact(DisplayName = "web_api_reference_summary_keeps_its_count_placeholder_in_every_language")]
    public void ReferenceSummary_KeepsItsPlaceholder()
    {
        foreach (var language in Languages)
        {
            var values = Load(language);

            Assert.Contains("{0}", values["OptionsPageRemoteReferenceSummary"]);
        }
    }

    [Fact(DisplayName = "web_api_toggle_description_says_play_pause")]
    public void ToggleDescription_SaysPlayPause()
    {
        Assert.Equal("Play / pause", Load("en-US")["OptionsPageApiToggleDesc"]);
        Assert.Equal("Lecture / pause", Load("fr-FR")["OptionsPageApiToggleDesc"]);
    }
}