using System.Collections;
using System.Reflection;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Shared.Enums;

namespace Rok.ApplicationTests.Options;

public class AppOptionsTests
{
    [Fact(DisplayName = "copy_from_preserves_total_tracks_listened")]
    public void CopyFrom_PreservesTotalTracksListened()
    {
        // Arrange
        AppOptions source = new() { TotalTracksListened = 42 };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal(42, target.TotalTracksListened);
    }

    [Fact(DisplayName = "copy_from_preserves_recap_banner_dismissed_key")]
    public void CopyFrom_PreservesRecapBannerDismissedKey()
    {
        // Arrange
        AppOptions source = new() { RecapBannerDismissedKey = "2026-preview" };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal("2026-preview", target.RecapBannerDismissedKey);
    }

    [Fact(DisplayName = "copy_from_preserves_replay_gain_options")]
    public void CopyFrom_PreservesReplayGainOptions()
    {
        // Arrange
        AppOptions source = new() { ReplayGainMode = EReplayGainMode.Track, ReplayGainPreampDb = 3.5 };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal(EReplayGainMode.Track, target.ReplayGainMode);
        Assert.Equal(3.5, target.ReplayGainPreampDb);
    }

    [Fact(DisplayName = "replay_gain_defaults_to_auto_without_preamp")]
    public void ReplayGain_DefaultsToAutoWithoutPreamp()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.Equal(EReplayGainMode.Auto, options.ReplayGainMode);
        Assert.Equal(0, options.ReplayGainPreampDb);
    }

    [Fact(DisplayName = "output_defaults_to_windows_default_in_shared_mode")]
    public void Output_DefaultsToWindowsDefaultInSharedMode()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.Equal(string.Empty, options.OutputDeviceId);
        Assert.Equal(EAudioOutputMode.Shared, options.OutputMode);
    }

    [Fact(DisplayName = "last_replace_album_folder_defaults_to_null_and_survives_copy_from")]
    public void LastReplaceAlbumFolder_DefaultsToNullAndSurvivesCopyFrom()
    {
        // Arrange
        AppOptions source = new() { LastReplaceAlbumFolder = @"D:\Rips\Album" };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Null(new AppOptions().LastReplaceAlbumFolder);
        Assert.Equal(@"D:\Rips\Album", target.LastReplaceAlbumFolder);
    }

    [Fact(DisplayName = "title_casing_defaults_to_null")]
    public void TitleCasing_DefaultsToNull()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.Null(options.TitleCasing);
    }

    [Theory(DisplayName = "copy_from_preserves_title_casing")]
    [InlineData(ETitleCasing.AsTagged)]
    [InlineData(ETitleCasing.SentenceCase)]
    [InlineData(ETitleCasing.TitleCase)]
    [InlineData(null)]
    public void CopyFrom_PreservesTitleCasing(ETitleCasing? casing)
    {
        // Arrange
        AppOptions source = new() { TitleCasing = casing };
        AppOptions target = new() { TitleCasing = casing is null ? ETitleCasing.TitleCase : null };

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal(casing, target.TitleCasing);
    }

    [Fact(DisplayName = "copy_from_preserves_review_fields")]
    public void CopyFrom_PreservesReviewFields()
    {
        // Arrange
        DateTimeOffset lastPrompt = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);
        AppOptions source = new() { SessionsCount = 7, HasRated = true, ReviewLastPromptDate = lastPrompt };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal(7, target.SessionsCount);
        Assert.True(target.HasRated);
        Assert.Equal(lastPrompt, target.ReviewLastPromptDate);
    }

    [Fact(DisplayName = "mix_mode_is_disabled_by_default")]
    public void MixMode_IsDisabledByDefault()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.False(options.MixMode);
    }

    [Fact(DisplayName = "copy_from_preserves_mix_mode")]
    public void CopyFrom_PreservesMixMode()
    {
        // Arrange
        AppOptions source = new() { MixMode = true };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.True(target.MixMode);
    }

    [Fact(DisplayName = "write_tags_is_disabled_by_default")]
    public void WriteTags_IsDisabledByDefault()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.False(options.WriteTagsEnabled);
    }

    [Fact(DisplayName = "copy_from_preserves_write_tags_enabled")]
    public void CopyFrom_PreservesWriteTagsEnabled()
    {
        // Arrange
        AppOptions source = new() { WriteTagsEnabled = true };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.True(target.WriteTagsEnabled);
    }

    [Fact(DisplayName = "player_modes_default_to_repeat_off_and_shuffle_disabled")]
    public void PlayerModes_DefaultToRepeatOffAndShuffleDisabled()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.Equal(ERepeatMode.Off, options.RepeatMode);
        Assert.False(options.ShuffleEnabled);
    }

    [Fact(DisplayName = "copy_from_preserves_player_modes")]
    public void CopyFrom_PreservesPlayerModes()
    {
        // Arrange
        AppOptions source = new() { RepeatMode = ERepeatMode.One, ShuffleEnabled = true };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.Equal(ERepeatMode.One, target.RepeatMode);
        Assert.True(target.ShuffleEnabled);
    }

    [Fact(DisplayName = "copy_from_keeps_scrobbling_options")]
    public void CopyFrom_KeepsScrobblingOptions()
    {
        // Arrange
        AppOptions source = new()
        {
            LastFmScrobblingEnabled = true,
            LastFmUserName = "lastfm-user",
            ListenBrainzScrobblingEnabled = true,
            ListenBrainzUserName = "lb-user",
        };
        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        Assert.True(target.LastFmScrobblingEnabled);
        Assert.Equal("lastfm-user", target.LastFmUserName);
        Assert.True(target.ListenBrainzScrobblingEnabled);
        Assert.Equal("lb-user", target.ListenBrainzUserName);
    }

    [Fact(DisplayName = "scrobbling_options_default_to_disabled_without_user_name")]
    public void ScrobblingOptions_DefaultToDisabledWithoutUserName()
    {
        // Act
        AppOptions options = new();

        // Assert
        Assert.False(options.LastFmScrobblingEnabled);
        Assert.Null(options.LastFmUserName);
        Assert.False(options.ListenBrainzScrobblingEnabled);
        Assert.Null(options.ListenBrainzUserName);
    }

    [Fact(DisplayName = "copy_from_copies_every_interface_property")]
    public void CopyFrom_CopiesEveryInterfaceProperty()
    {
        // Arrange
        PropertyInfo[] properties = [.. typeof(IAppOptions).GetProperties().Where(property => property.CanRead && property.CanWrite)];
        Assert.NotEmpty(properties);

        AppOptions defaults = new();
        AppOptions source = new();

        foreach (PropertyInfo property in properties)
        {
            object? defaultValue = property.GetValue(defaults);
            object value = CreateNonDefaultValue(property, defaultValue);

            if (AreEqual(value, defaultValue))
                Assert.Fail($"Generated value for {property.Name} equals its default; fix the generator");

            property.SetValue(source, value);
        }

        AppOptions target = new();

        // Act
        target.CopyFrom(source);

        // Assert
        List<string> missing = [.. properties.Where(property => !AreEqual(property.GetValue(source), property.GetValue(target))).Select(property => property.Name)];
        Assert.True(missing.Count == 0, $"CopyFrom does not copy: {string.Join(", ", missing)}");
    }

    private static object CreateNonDefaultValue(PropertyInfo property, object? defaultValue)
    {
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        if (type == typeof(bool))
            return !(bool)(defaultValue ?? false);

        if (type == typeof(int))
            return (int)(defaultValue ?? 0) + 1;

        if (type == typeof(double))
            return (double)(defaultValue ?? 0d) + 1.5;

        if (type == typeof(string))
            return $"{property.Name}-value";

        if (type == typeof(Guid))
            return Guid.NewGuid();

        if (type == typeof(DateTimeOffset))
            return new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        if (type.IsEnum)
        {
            foreach (object candidate in Enum.GetValues(type))
            {
                if (!candidate.Equals(defaultValue))
                    return candidate;
            }

            Assert.Fail($"Enum {type.Name} of {property.Name} has no non-default value");
        }

        if (type == typeof(List<string>))
            return new List<string> { $"{property.Name}-item" };

        if (type == typeof(List<long>))
            return new List<long> { 4242 };

        Assert.Fail($"No non-default value for {property.Name} ({type.Name}); extend the generator");
        return null!;
    }

    private static bool AreEqual(object? left, object? right)
    {
        if (left is IEnumerable leftItems and not string && right is IEnumerable rightItems and not string)
            return leftItems.Cast<object>().SequenceEqual(rightItems.Cast<object>());

        return Equals(left, right);
    }
}