using System.Globalization;
using Moq;
using Rok.Application.Features.LibraryHealth;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class LibraryHealthTextsTests
{
    private readonly LibraryHealthTexts _texts;

    public LibraryHealthTextsTests()
    {
        var resources = new Mock<IStringResourceProvider>();
        var values = new Dictionary<string, string>
        {
            [LibraryHealthTextKeys.SizeMb] = "{0} Mo",
            [LibraryHealthTextKeys.QualityLossy] = "{0} kb/s",
            [LibraryHealthTextKeys.QualityLossless] = "{0} bit / {1} kHz",
            [LibraryHealthTextKeys.LastRun] = "Dernière analyse : {0} · {1} pistes · {2} albums · durée {3} s",
            [LibraryHealthTextKeys.AgoNow] = "à l'instant",
            [LibraryHealthTextKeys.AgoMinutes] = "il y a {0} min",
            [LibraryHealthTextKeys.AgoHours] = "il y a {0} h",
            [LibraryHealthTextKeys.AgoDays] = "il y a {0} j",
            [LibraryHealthTextKeys.GroupSubtitle] = "{0} · {1} fichiers · {2}",
            [LibraryHealthTextKeys.WhySameAlbum] = "même album",
            [LibraryHealthTextKeys.AlbumCountOne] = "1 album",
            [LibraryHealthTextKeys.AlbumCountMany] = "{0} albums"
        };
        resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => values.GetValueOrDefault(key, key));
        _texts = new LibraryHealthTexts(resources.Object);
    }

    private static DuplicateFile File(bool lossless, int bitrate, long size, int sampleRate, int bits)
    {
        return new DuplicateFile(1, "a.mp3", 1, "Album", "MP3", lossless, bitrate, size, sampleRate, bits, false);
    }

    private static T InFrench<T>(Func<T> action)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");

        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact(DisplayName = "texts_format_size_quality_and_last_run")]
    public void Texts_FormatSizeQualityAndLastRun()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        var report = new LibraryHealthReport(now.AddMinutes(-2), TimeSpan.FromSeconds(0.6), 100, 10, [], [], [], [], [], [], [], [], [], []);

        // Act
        var size = InFrench(() => _texts.Size(8_493_466));
        var lossy = InFrench(() => _texts.Quality(File(false, 320_000, 1, 0, 0)));
        var lossless = InFrench(() => _texts.Quality(File(true, 900_000, 1, 44100, 16)));
        var lastRun = InFrench(() => _texts.LastRun(report, now));

        // Assert
        Assert.Equal("8,1 Mo", size);
        Assert.Equal("320 kb/s", lossy);
        Assert.Equal("16 bit / 44,1 kHz", lossless);
        Assert.Equal("Dernière analyse : il y a 2 min · 100 pistes · 10 albums · durée 0,6 s", lastRun);
    }

    [Fact(DisplayName = "quality_is_empty_when_nothing_is_known")]
    public void Quality_NothingKnown_IsEmpty()
    {
        // Act
        var quality = _texts.Quality(File(false, 0, 1, 0, 0));

        // Assert
        Assert.Equal(string.Empty, quality);
    }

    [Theory(DisplayName = "age_picks_the_unit_that_fits")]
    [InlineData(30, "à l'instant")]
    [InlineData(120, "il y a 2 min")]
    [InlineData(7200, "il y a 2 h")]
    [InlineData(172800, "il y a 2 j")]
    public void Age_PicksTheUnitThatFits(int seconds, string expected)
    {
        // Act
        var age = _texts.Age(TimeSpan.FromSeconds(seconds));

        // Assert
        Assert.Equal(expected, age);
    }

    [Fact(DisplayName = "group_subtitle_names_artist_count_and_reason")]
    public void GroupSubtitle_NamesArtistCountAndReason()
    {
        // Act
        var subtitle = _texts.GroupSubtitle("Miossec", 2);

        // Assert
        Assert.Equal("Miossec · 2 fichiers · même album", subtitle);
    }

    [Fact(DisplayName = "album_count_uses_the_singular_for_one")]
    public void AlbumCount_One_UsesTheSingular()
    {
        // Act
        var one = _texts.AlbumCount(1);
        var many = _texts.AlbumCount(6);

        // Assert
        Assert.Equal("1 album", one);
        Assert.Equal("6 albums", many);
    }

    [Fact(DisplayName = "every_library_health_key_exists_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        // Arrange
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        foreach (var language in new[] { "en-US", "fr-FR", "es-ES", "uk-UA" })
        {
            var data = System.Xml.Linq.XDocument.Load(Path.Combine(directory.FullName, "src", "Presentation", "Strings", language, "Resources.resw")).Root!.Elements("data");
            var values = data.ToDictionary(item => item.Attribute("name")!.Value, item => item.Element("value")!.Value);

            // Act
            var missing = LibraryHealthTextKeys.AllKeys.Where(key => !values.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text)).ToArray();

            // Assert
            Assert.True(missing.Length == 0, $"{language} misses: {string.Join(", ", missing)}");
        }
    }

    [Fact(DisplayName = "quality_subtitle_shows_artist_affected_tracks_and_bitrate_range")]
    public void QualitySubtitle_ShowsArtistAffectedTracksAndBitrateRange()
    {
        // Arrange
        var resources = new Mock<IStringResourceProvider>();
        resources.Setup(r => r.GetString(LibraryHealthTextKeys.QualitySubtitle)).Returns("{0} · {1}/{2} pistes · {3} kb/s");
        var texts = new LibraryHealthTexts(resources.Object);

        // Act
        var withArtist = texts.QualitySubtitle("Miossec", 3, 12, 96, 320);
        var withoutArtist = texts.QualitySubtitle(null, 12, 12, 128, 128);

        // Assert
        Assert.Equal("Miossec · 3/12 pistes · 96–320 kb/s", withArtist);
        Assert.Equal("— · 12/12 pistes · 128 kb/s", withoutArtist);
    }
}