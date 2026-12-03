using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Tag;
using Rok.Infrastructure.Tag;
using Rok.Infrastructure.UnitTests.TestData;

namespace Rok.Infrastructure.UnitTests.Tag;

public sealed class TagFieldReaderTests : IDisposable
{
    private readonly DirectoryInfo _tempDir = Directory.CreateTempSubdirectory("TagFieldReaderTests_");

    public void Dispose() => _tempDir.Delete(recursive: true);

    [MediaFoundationEncoderFact(AudioFixtureFormat.Mp3, DisplayName = "tag_field_reader_matches_tag_service_on_mp3")]
    public void Read_ShouldMatchTagService_OnMp3()
    {
        // Arrange
        string path = Mp3TagFixture.CreateRich(_tempDir.FullName, 3);

        // Act & Assert
        AssertMatchesTagService(path);
    }

    [Fact(DisplayName = "tag_field_reader_matches_tag_service_on_flac")]
    public void Read_ShouldMatchTagService_OnFlac()
    {
        // Arrange
        string path = FlacTagFixture.CreateRich(_tempDir.FullName);

        // Act & Assert
        AssertMatchesTagService(path);
    }

    [MediaFoundationEncoderFact(AudioFixtureFormat.M4a, DisplayName = "tag_field_reader_matches_tag_service_on_m4a")]
    public void Read_ShouldMatchTagService_OnM4a()
    {
        // Arrange
        string path = M4aTagFixture.CreateRich(_tempDir.FullName, EMp4Layout.MoovBeforeMdat);

        // Act & Assert
        AssertMatchesTagService(path);
    }

    [MediaFoundationEncoderTheory(AudioFixtureFormat.Mp3, DisplayName = "tag_field_reader_reads_the_artist_like_tag_service")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Read_ShouldReadTheArtistLikeTagService(bool withAlbumArtist, bool withPerformer)
    {
        // Arrange
        string[] albumArtists = withAlbumArtist ? [" Album Artist "] : [];
        string[] performers = withPerformer ? ["Performer\u2010One"] : [];
        string path = Mp3TagFixture.CreateWithArtists(_tempDir.FullName, 4, albumArtists, performers);

        // Act & Assert
        AssertMatchesTagService(path);

        using TagLib.File file = TagLib.File.Create(path);
        string expected = withPerformer ? "Performer-One" : withAlbumArtist ? "Album Artist" : "";
        Assert.Equal(expected, TagFieldReader.Read(file.Tag).Artist);
    }

    [Theory(DisplayName = "tag_field_reader_reads_album_genre_and_year_like_tag_service")]
    [InlineData("  Spaced ‐ Album ", " Rock‐Pop ", "2001-05-12", "Spaced - Album", "Rock-Pop", 2001)]
    [InlineData("Plain", "Jazz", "1999", "Plain", "Jazz", 1999)]
    [InlineData("Plain", "Jazz", null, "Plain", "Jazz", null)]
    public void Read_ShouldReadAlbumGenreAndYearLikeTagService(string album, string genre, string? date, string expectedAlbum, string expectedGenre, int? expectedYear)
    {
        // Arrange
        string path = FlacTagFixture.CreateWithAlbumFields(_tempDir.FullName, album, [genre, "Other"], date);

        // Act & Assert
        AssertMatchesTagService(path);

        using TagLib.File file = TagLib.File.Create(path);
        TagFieldValues values = TagFieldReader.Read(file.Tag);
        Assert.Equal(expectedAlbum, values.Album);
        Assert.Equal(expectedGenre, values.Genre);
        Assert.Equal(expectedYear, values.Year);
    }

    [MediaFoundationEncoderTheory(AudioFixtureFormat.Mp3, DisplayName = "read_compilation_flag_reads_tcmp_on_mp3")]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadCompilationFlag_ShouldReadTcmp_OnMp3(bool flag)
    {
        // Arrange
        string path = Mp3TagFixture.CreateRich(_tempDir.FullName, 3);
        SetCompilationFlag(path, flag);

        // Act & Assert
        AssertFlagIsRead(path, flag);
    }

    [Theory(DisplayName = "read_compilation_flag_reads_compilation_field_on_flac")]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadCompilationFlag_ShouldReadCompilationField_OnFlac(bool flag)
    {
        // Arrange
        string path = FlacTagFixture.CreateRich(_tempDir.FullName);
        SetCompilationFlag(path, flag);

        // Act & Assert
        AssertFlagIsRead(path, flag);
    }

    [MediaFoundationEncoderTheory(AudioFixtureFormat.M4a, DisplayName = "read_compilation_flag_reads_cpil_on_m4a")]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadCompilationFlag_ShouldReadCpil_OnM4a(bool flag)
    {
        // Arrange
        string path = M4aTagFixture.CreateRich(_tempDir.FullName, EMp4Layout.MoovBeforeMdat);
        SetCompilationFlag(path, flag);

        // Act & Assert
        AssertFlagIsRead(path, flag);
    }

    [Theory(DisplayName = "replace_first_artist_value_replaces_the_first_and_keeps_the_others")]
    [InlineData("", "New", "New")]
    [InlineData("Old", "New", "New")]
    [InlineData("Old\u001FGuest", "New", "New\u001FGuest")]
    public void ReplaceFirstJoinedArtistValue_ShouldKeepTheOtherValues(string joined, string first, string expected)
    {
        // Act
        string result = TagFieldReader.ReplaceFirstJoinedArtistValue(joined, first);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "main_artist_joins_split_values_and_drops_the_guests")]
    [InlineData("", "", "")]
    [InlineData("AC|DC", "AC|DC", "AC/DC")]
    [InlineData("AC|DC", "", "AC")]
    [InlineData("Lordi|Michael Monroe", "Lordi", "Lordi")]
    [InlineData("While She Sleeps|Mat Welsh|LANDMVRKS", "LANDMVRKS", "LANDMVRKS")]
    [InlineData("(feat. Someone)", "", "(feat. Someone)")]
    [InlineData("Tarja feat. Marko Hietala", "", "Tarja")]
    [InlineData("La Canaille Feat. DJ Pone", "La Canaille", "La Canaille")]
    [InlineData("Gorillaz featuring Bootie Brown", "", "Gorillaz")]
    [InlineData("Daft Punk (ft. Pharrell)", "", "Daft Punk")]
    [InlineData("Serj Tankian; The F.C.C.", "", "Serj Tankian")]
    [InlineData("Little Feat", "", "Little Feat")]
    [InlineData("Earth, Wind & Fire", "", "Earth, Wind & Fire")]
    public void MainArtist_ShouldJoinSplitValuesAndDropTheGuests(string values, string otherValues, string expected)
    {
        // Act
        string result = TagFieldReader.MainArtist(Split(values), Split(otherValues));

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "replace_main_artist_keeps_the_guest_part_and_the_following_values")]
    [InlineData("", "", "New", "New")]
    [InlineData("AC|DC", "AC|DC", "New", "New")]
    [InlineData("Lordi|Michael Monroe", "Lordi", "New", "New|Michael Monroe")]
    [InlineData("While She Sleeps|Mat Welsh|LANDMVRKS", "LANDMVRKS", "New", "While She Sleeps|Mat Welsh|New")]
    [InlineData("Tarja feat. Marko Hietala", "", "New", "New feat. Marko Hietala")]
    [InlineData("Serj Tankian; The F.C.C.", "", "New", "New; The F.C.C.")]
    public void ReplaceMainArtist_ShouldKeepTheGuestPartAndTheFollowingValues(string values, string otherValues, string artist, string expected)
    {
        // Act
        string[] result = TagFieldReader.ReplaceMainArtist(Split(values), Split(otherValues), artist);

        // Assert
        Assert.Equal(Split(expected), result);
    }

    [Fact(DisplayName = "replace_joined_main_artist_matches_replace_main_artist")]
    public void ReplaceJoinedMainArtist_ShouldMatchReplaceMainArtist()
    {
        // Act
        string result = TagFieldReader.ReplaceJoinedMainArtist("AC\u001FDC", "AC\u001FDC", "New");

        // Assert
        Assert.Equal("New", result);
    }

    [MediaFoundationEncoderFact(AudioFixtureFormat.Mp3, DisplayName = "tag_field_reader_reads_a_slash_artist_from_id3v23_as_one_name")]
    public void Read_ShouldReadASlashArtist_FromId3v23_AsOneName()
    {
        // Arrange
        string path = Mp3TagFixture.CreateWithArtists(_tempDir.FullName, 3, ["AC/DC"], ["AC/DC"]);

        // Act & Assert
        AssertMatchesTagService(path);

        using TagLib.File file = TagLib.File.Create(path);
        Assert.Equal(["AC", "DC"], file.Tag.Performers);
        Assert.Equal("AC/DC", TagFieldReader.Read(file.Tag).Artist);
    }

    [Theory(DisplayName = "canonical_composers_splits_trims_and_rejoins")]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("AC/DC", "AC; DC")]
    [InlineData(" A ;B; ; C ", "A; B; C")]
    public void CanonicalComposers_ShouldNormalize(string? input, string expected)
    {
        // Act
        string result = TagFieldReader.CanonicalComposers(input);

        // Assert
        Assert.Equal(expected, result);
    }

    private static string[] Split(string values)
    {
        return values.Length == 0 ? [] : values.Split('|');
    }

    private static void SetCompilationFlag(string path, bool flag)
    {
        using TagLib.File file = TagLib.File.Create(path);

        foreach (TagLib.TagTypes type in new[] { TagLib.TagTypes.Id3v2, TagLib.TagTypes.Xiph, TagLib.TagTypes.Apple })
        {
            switch (file.GetTag(type, false))
            {
                case TagLib.Id3v2.Tag id3v2:
                    id3v2.IsCompilation = flag;
                    break;
                case TagLib.Ogg.XiphComment xiph:
                    xiph.IsCompilation = flag;
                    break;
                case TagLib.Mpeg4.AppleTag apple:
                    apple.IsCompilation = flag;
                    break;
            }
        }

        file.Save();
    }

    private static void AssertFlagIsRead(string path, bool expected)
    {
        // Arrange
        TagService service = new(NullLogger<TagService>.Instance);
        TrackFile track = new();

        // Act
        service.FillMusicProperties(path, track);

        bool flag;
        string mimeType;

        using (TagLib.File file = TagLib.File.Create(path))
        {
            flag = TagFieldReader.ReadCompilationFlag(file);
            mimeType = file.MimeType;
        }

        // Assert
        Assert.Equal(expected, flag);
        Assert.Equal(expected, track.HasCompilationFlag);
        Assert.Equal(expected, TagFieldReader.ReadFile(path, mimeType).IsCompilation);
    }

    private static void AssertMatchesTagService(string path)
    {
        // Arrange
        TagService service = new(NullLogger<TagService>.Instance);
        TrackFile track = new();

        // Act
        service.FillMusicProperties(path, track);

        TagFieldValues values;

        using (TagLib.File file = TagLib.File.Create(path))
            values = TagFieldReader.Read(file.Tag);

        // Assert
        Assert.Equal(track.Title, values.Title);
        Assert.Equal(track.TrackNumber, values.TrackNumber);
        Assert.Equal(track.Disc, values.Disc);
        Assert.Equal(track.Bpm, values.Bpm);
        Assert.Equal(track.Composers, values.Composers);
        Assert.Equal(track.Artist, values.Artist);
        Assert.Equal(track.Album, values.Album);
        Assert.Equal(track.Genre, values.Genre);
        Assert.Equal(track.Year, values.Year);
    }
}