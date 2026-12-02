using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Rok.PresentationTests.Strings;

public partial class XamlUidResourceKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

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

    [Theory(DisplayName = "every_xaml_uid_has_a_resource_key")]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("es-ES")]
    [InlineData("uk-UA")]
    public void XamlUids_HaveAtLeastOnePropertyKey(string language)
    {
        // Arrange
        string folder = PresentationFolder();
        HashSet<string> keys = Keys(folder, language);
        string separator = Path.DirectorySeparatorChar.ToString();
        List<string> missing = [];

        // Act
        foreach (string file in Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder, file);

            if (relative.StartsWith("bin" + separator) || relative.StartsWith("obj" + separator))
                continue;

            foreach (Match match in UidPattern().Matches(File.ReadAllText(file)))
            {
                string uid = match.Groups[1].Value;

                if (!keys.Any(key => key.StartsWith(uid + ".", StringComparison.Ordinal)))
                    missing.Add($"{relative}: {uid}");
            }
        }

        // Assert
        Assert.True(missing.Count == 0, "x:Uid without resource key: " + string.Join(", ", missing.Distinct()));
    }
}