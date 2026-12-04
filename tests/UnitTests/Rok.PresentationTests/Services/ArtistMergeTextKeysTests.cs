using System.Xml.Linq;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class ArtistMergeTextKeysTests
{
    private static readonly string[] Languages = ["en-US", "fr-FR", "es-ES", "uk-UA"];

    private static readonly string[] ScreenKeys =
    [
        "MergeArtistDialog.Title",
        "artistMenuMerge.Text"
    ];

    private static string StringsFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Presentation", "Strings")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        return Path.Combine(directory.FullName, "src", "Presentation", "Strings");
    }

    [Theory(DisplayName = "every_known_merge_error_code_maps_to_a_specific_key")]
    [InlineData("artist.merge.disabled")]
    [InlineData("artist.merge.same_artist")]
    [InlineData("artist.merge.pending_rename")]
    [InlineData("artist.not_found")]
    public void KnownCode_MapsToASpecificKey(string code)
    {
        // Act
        string key = ArtistMergeTextKeys.Error(code);

        // Assert
        Assert.NotEqual(ArtistMergeTextKeys.GenericError, key);
    }

    [Theory(DisplayName = "unknown_or_missing_merge_code_maps_to_the_generic_key")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("something.else")]
    public void UnknownCode_MapsToTheGenericKey(string? code)
    {
        // Act
        string key = ArtistMergeTextKeys.Error(code);

        // Assert
        Assert.Equal(ArtistMergeTextKeys.GenericError, key);
    }

    [Fact(DisplayName = "merge_text_keys_exist_in_every_language")]
    public void EveryKey_ExistsInEveryResourceFile()
    {
        // Arrange
        string folder = StringsFolder();
        string[] expected = [.. ArtistMergeTextKeys.AllKeys, .. ScreenKeys];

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

    [Fact(DisplayName = "the_merge_formatted_texts_keep_their_placeholders_in_every_language")]
    public void FormattedTexts_KeepTheirPlaceholders()
    {
        // Arrange
        string folder = StringsFolder();
        (string Key, int Count)[] formatted =
        [
            (ArtistMergeTextKeys.Collision, 3),
            (ArtistMergeTextKeys.Summary, 2),
            (ArtistMergeTextKeys.Counts, 2),
            (ArtistMergeTextKeys.CountsOne, 2),
            (ArtistMergeTextKeys.FilesOne, 1),
            (ArtistMergeTextKeys.FilesMany, 1),
            (ArtistMergeTextKeys.TracksOne, 1),
            (ArtistMergeTextKeys.TracksMany, 1),
            (ArtistMergeTextKeys.AlbumsOne, 1),
            (ArtistMergeTextKeys.AlbumsMany, 1),
            (ArtistMergeTextKeys.Genre, 1),
            (ArtistMergeTextKeys.Country, 1),
            (ArtistMergeTextKeys.FormedYear, 1),
            (ArtistMergeTextKeys.OfficialName, 1),
            (ArtistMergeTextKeys.EvidenceProbableOne, 1),
            (ArtistMergeTextKeys.EvidenceProbableMany, 2)
        ];

        foreach (string language in Languages)
        {
            Dictionary<string, string> values = XDocument.Load(Path.Combine(folder, language, "Resources.resw")).Root!.Elements("data")
                .ToDictionary(item => item.Attribute("name")!.Value, item => item.Element("value")!.Value);

            foreach ((string key, int count) in formatted)
            {
                // Act
                string text = values[key];

                // Assert
                for (int index = 0; index < count; index++)
                    Assert.True(text.Contains($"{{{index}}}"), $"{language} {key} misses {{{index}}}");
            }
        }
    }

    [Fact(DisplayName = "the_merge_blockers_reuse_the_rename_blocker_keys")]
    public void Blockers_ReuseTheRenameKeys()
    {
        // Act
        string[] keys = [.. Enum.GetValues<EArtistRenameBlock>().Select(ArtistRenameTextKeys.Blocker)];

        // Assert
        Assert.All(keys, key => Assert.Contains(key, ArtistRenameTextKeys.AllKeys));
    }

    [Fact(DisplayName = "the_preview_lines_name_the_albums_and_playlists")]
    public void Texts_BuildThePreviewLines()
    {
        // Arrange
        ArtistMergePreview preview = new(
            7,
            "Source",
            9,
            "Target",
            12,
            3,
            [new AlbumMergeGroupPreview("Back in Black", 2)],
            [new ArtistMergeFieldConflict("Biography", new string('a', 100), "short\nbio")],
            [],
            [new SmartPlaylistMergeImpact(1, "Rock", true), new SmartPlaylistMergeImpact(2, "Mix", false)],
            EArtistMergePicture.Source,
            new ArtistMergeCard(7, "Source", null, null, null, null, null, null, null, 0, 0, [], false),
            new ArtistMergeCard(9, "Target", null, null, null, null, null, null, null, 0, 0, [], false),
            new ArtistMergeEvidence(EArtistMergeLikeness.None, []),
            []);
        Func<string, string> localize = key => key switch
        {
            ArtistMergeTextKeys.Summary => "{0} into {1}",
            ArtistMergeTextKeys.Counts => "{0}, {1}",
            ArtistMergeTextKeys.FilesMany => "{0} files",
            ArtistMergeTextKeys.AlbumsMany => "{0} albums",
            ArtistMergeTextKeys.PlaylistRewritten => "rewritten",
            _ => key
        };

        // Act
        string summary = ArtistMergeTexts.Summary(preview, localize);
        string counts = ArtistMergeTexts.Counts(preview, localize);
        IReadOnlyList<string> playlists = ArtistMergeTexts.PlaylistLines(preview, localize);

        // Assert
        Assert.Equal("Source into Target", summary);
        Assert.Equal("12 files, 3 albums", counts);
        Assert.Equal(["Rock (rewritten)", "Mix"], playlists);
    }

    [Theory(DisplayName = "an_updated_album_shows_its_name_or_the_no_album_text_and_its_track_count")]
    [InlineData("Help", 1, "Help", "1 track")]
    [InlineData(null, 3, "NO_ALBUM", "3 tracks")]
    public void UpdatedAlbum_GivesTheNameAndTheTracks(string? name, int tracks, string expectedName, string expectedTracks)
    {
        // Arrange
        ArtistMergeUpdatedAlbum album = new(name, tracks, false);

        // Act
        string shownName = ArtistMergeTexts.UpdatedAlbumName(album, key => key == ArtistMergeTextKeys.NoAlbum ? "NO_ALBUM" : Plurals(key));
        string shownTracks = ArtistMergeTexts.UpdatedAlbumTracks(album, Plurals);

        // Assert
        Assert.Equal(expectedName, shownName);
        Assert.Equal(expectedTracks, shownTracks);
    }

    [Fact(DisplayName = "an_unknown_merge_code_or_an_empty_text_falls_back_to_the_generic_message")]
    public void ErrorMessage_EmptyText_FallsBackToTheGenericMessage()
    {
        // Act
        string message = ArtistMergeTexts.ErrorMessage("artist.merge.same_artist", key => key == ArtistMergeTextKeys.GenericError ? "generic" : string.Empty);

        // Assert
        Assert.Equal("generic", message);
    }

    [Fact(DisplayName = "the_collision_intro_gives_the_name_and_the_counts")]
    public void CollisionIntro_GivesTheNameAndTheCounts()
    {
        // Act
        string intro = ArtistMergeTexts.CollisionIntro(new ArtistRenameCollision("Taken", 2, 14), _ => "{0}|{1}|{2}");

        // Assert
        Assert.Equal("Taken|2|14", intro);
    }

    private static ArtistMergeCard Card(int? formed = null, int? born = null, int? died = null)
        => new(1, "Artist", null, null, null, formed, born, died, null, 124, 9, [], false);

    [Theory(DisplayName = "the_formed_year_line_gives_the_year_the_band_was_formed")]
    [InlineData(1990, "formed 1990")]
    [InlineData(null, null)]
    public void FormedYear_FormatsTheYear(int? formed, string? expected)
    {
        // Act
        string? line = ArtistMergeTexts.FormedYear(Card(formed, 1970, 2000), key => key == ArtistMergeTextKeys.FormedYear ? "formed {0}" : key);

        // Assert
        Assert.Equal(expected, line);
    }

    [Theory(DisplayName = "the_life_years_line_gives_the_birth_and_death_years")]
    [InlineData(1974, 2017, "1974 – 2017")]
    [InlineData(1974, null, "1974 –")]
    [InlineData(null, 2017, "– 2017")]
    [InlineData(null, null, null)]
    public void LifeYears_FormatsTheKnownYears(int? born, int? died, string? expected)
    {
        // Act
        string? line = ArtistMergeTexts.LifeYears(Card(1990, born, died));

        // Assert
        Assert.Equal(expected, line);
    }

    [Theory(DisplayName = "the_card_counts_use_the_singular_for_one_track_or_one_album")]
    [InlineData(124, 9, "124 tracks · 9 albums")]
    [InlineData(1, 1, "1 track · 1 album")]
    public void CardCounts_AgreesWithTheNumbers(int tracks, int albums, string expected)
    {
        // Arrange
        ArtistMergeCard card = new(1, "Artist", null, null, null, null, null, null, null, tracks, albums, [], false);

        // Act
        string counts = ArtistMergeTexts.CardCounts(card, Plurals);

        // Assert
        Assert.Equal(expected, counts);
    }

    [Theory(DisplayName = "the_counts_line_agrees_with_one_file_or_several")]
    [InlineData(1, 1, "one: 1 file / 1 album")]
    [InlineData(12, 3, "many: 12 files / 3 albums")]
    public void Counts_AgreesWithTheFileCount(int files, int albums, string expected)
    {
        // Arrange
        ArtistMergePreview preview = new(
            7, "Source", 9, "Target", files, albums, [], [], [], [], EArtistMergePicture.None,
            new ArtistMergeCard(7, "Source", null, null, null, null, null, null, null, 0, 0, [], false),
            new ArtistMergeCard(9, "Target", null, null, null, null, null, null, null, 0, 0, [], false),
            new ArtistMergeEvidence(EArtistMergeLikeness.None, []),
            []);

        // Act
        string counts = ArtistMergeTexts.Counts(preview, Plurals);

        // Assert
        Assert.Equal(expected, counts);
    }

    private static string Plurals(string key) => key switch
    {
        ArtistMergeTextKeys.Counts => "many: {0} / {1}",
        ArtistMergeTextKeys.CountsOne => "one: {0} / {1}",
        ArtistMergeTextKeys.FilesOne => "{0} file",
        ArtistMergeTextKeys.FilesMany => "{0} files",
        ArtistMergeTextKeys.TracksOne => "{0} track",
        ArtistMergeTextKeys.TracksMany => "{0} tracks",
        ArtistMergeTextKeys.AlbumsOne => "{0} album",
        ArtistMergeTextKeys.AlbumsMany => "{0} albums",
        _ => key
    };

    [Fact(DisplayName = "a_probable_match_with_one_title_names_it_with_both_durations_in_minutes_and_seconds")]
    public void Evidence_ProbableWithOneTitle_NamesItWithBothDurations()
    {
        // Arrange
        ArtistMergeEvidence evidence = new(EArtistMergeLikeness.Probable, [new ArtistMergeCommonTitle("Touch me", 221, 226)]);

        // Act
        string? text = ArtistMergeTexts.Evidence(evidence, key => key == ArtistMergeTextKeys.EvidenceProbableOne ? "one: {0}" : key);

        // Assert
        Assert.Equal("one: Touch me (3:41 / 3:46)", text);
    }

    [Fact(DisplayName = "a_probable_match_with_several_titles_gives_the_count_and_the_titles")]
    public void Evidence_ProbableWithSeveralTitles_GivesTheCountAndTheTitles()
    {
        // Arrange
        ArtistMergeEvidence evidence = new(EArtistMergeLikeness.Probable, [new ArtistMergeCommonTitle("Firestarter", 280, 279), new ArtistMergeCommonTitle("Breathe", 335, 605)]);

        // Act
        string? text = ArtistMergeTexts.Evidence(evidence, key => key == ArtistMergeTextKeys.EvidenceProbableMany ? "{0}: {1}" : key);

        // Assert
        Assert.Equal("2: Firestarter (4:40 / 4:39), Breathe (5:35 / 10:05)", text);
    }

    [Fact(DisplayName = "a_possible_match_says_the_names_are_close")]
    public void Evidence_Possible_SaysTheNamesAreClose()
    {
        // Act
        string? text = ArtistMergeTexts.Evidence(new ArtistMergeEvidence(EArtistMergeLikeness.Possible, []), key => key);

        // Assert
        Assert.Equal(ArtistMergeTextKeys.EvidencePossible, text);
    }

    [Fact(DisplayName = "no_evidence_gives_no_banner")]
    public void Evidence_None_ReturnsNull()
    {
        // Act
        string? text = ArtistMergeTexts.Evidence(new ArtistMergeEvidence(EArtistMergeLikeness.None, []), key => key);

        // Assert
        Assert.Null(text);
    }
}