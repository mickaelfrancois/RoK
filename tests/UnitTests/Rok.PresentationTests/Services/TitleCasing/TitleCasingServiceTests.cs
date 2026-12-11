using Moq;
using Rok.Application.Messages;
using Rok.Application.Options;
using Rok.Services;
using Rok.Shared.Enums;

namespace Rok.PresentationTests.Services.TitleCasing;

public class TitleCasingServiceTests
{
    private readonly AppOptions _options = new();
    private readonly Mock<IUiLanguageProvider> _uiLanguage = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly List<ETitleCasing> _received = [];

    public TitleCasingServiceTests()
    {
        _messenger.Subscribe<TitleCasingChanged>(message => _received.Add(message.Mode));
    }

    private TitleCasingService BuildService() => new(_options, _uiLanguage.Object, _messenger);

    [Theory(DisplayName = "when_no_choice_is_made_then_the_mode_follows_the_ui_language")]
    [InlineData("en-US", ETitleCasing.TitleCase)]
    [InlineData("fr-FR", ETitleCasing.SentenceCase)]
    [InlineData(null, ETitleCasing.SentenceCase)]
    public void Mode_NoChoice_FollowsUiLanguage(string? uiLanguage, ETitleCasing expected)
    {
        // Arrange
        _uiLanguage.Setup(p => p.GetUiLanguage()).Returns(uiLanguage);
        TitleCasingService sut = BuildService();

        // Act
        ETitleCasing mode = sut.Mode;

        // Assert
        Assert.Equal(expected, mode);
    }

    [Fact(DisplayName = "when_an_explicit_choice_is_stored_then_it_wins_over_the_language")]
    public void Mode_ExplicitChoice_WinsOverLanguage()
    {
        // Arrange
        _options.TitleCasing = ETitleCasing.AsTagged;
        _uiLanguage.Setup(p => p.GetUiLanguage()).Returns("en-US");
        TitleCasingService sut = BuildService();

        // Act
        ETitleCasing mode = sut.Mode;

        // Assert
        Assert.Equal(ETitleCasing.AsTagged, mode);
    }

    [Fact(DisplayName = "when_the_language_option_is_explicit_then_it_wins_over_the_ui_language")]
    public void Mode_ExplicitLanguageOption_WinsOverUiLanguage()
    {
        // Arrange
        _options.Language = "en-US";
        _uiLanguage.Setup(p => p.GetUiLanguage()).Returns("fr-FR");
        TitleCasingService sut = BuildService();

        // Act
        ETitleCasing mode = sut.Mode;

        // Assert
        Assert.Equal(ETitleCasing.TitleCase, mode);
    }

    [Fact(DisplayName = "when_the_mode_is_read_twice_then_the_ui_language_is_read_once")]
    public void Mode_ReadTwice_ResolvesOnce()
    {
        // Arrange
        TitleCasingService sut = BuildService();

        // Act
        _ = sut.Mode;
        _ = sut.Mode;

        // Assert
        _uiLanguage.Verify(p => p.GetUiLanguage(), Times.Once);
    }

    [Fact(DisplayName = "when_refresh_changes_the_mode_then_one_message_is_sent")]
    public void Refresh_ModeChanges_SendsOneMessage()
    {
        // Arrange
        _options.TitleCasing = ETitleCasing.SentenceCase;
        TitleCasingService sut = BuildService();
        _ = sut.Mode;
        _options.TitleCasing = ETitleCasing.TitleCase;

        // Act
        sut.Refresh();

        // Assert
        Assert.Equal([ETitleCasing.TitleCase], _received);
        Assert.Equal(ETitleCasing.TitleCase, sut.Mode);
    }

    [Fact(DisplayName = "when_refresh_keeps_the_same_mode_then_no_message_is_sent")]
    public void Refresh_ModeUnchanged_SendsNothing()
    {
        // Arrange
        _options.TitleCasing = ETitleCasing.SentenceCase;
        TitleCasingService sut = BuildService();
        _ = sut.Mode;

        // Act
        sut.Refresh();

        // Assert
        Assert.Empty(_received);
    }

    [Fact(DisplayName = "when_the_ui_language_changes_then_refresh_sends_the_new_mode")]
    public void Refresh_LanguageChanges_SendsNewMode()
    {
        // Arrange
        _uiLanguage.Setup(p => p.GetUiLanguage()).Returns("fr-FR");
        TitleCasingService sut = BuildService();
        _ = sut.Mode;
        _uiLanguage.Setup(p => p.GetUiLanguage()).Returns("en-US");

        // Act
        sut.Refresh();

        // Assert
        Assert.Equal([ETitleCasing.TitleCase], _received);
    }

    [Theory(DisplayName = "when_a_value_is_applied_then_it_follows_the_mode")]
    [InlineData(ETitleCasing.SentenceCase, "Too dumb to die")]
    [InlineData(ETitleCasing.TitleCase, "Too Dumb to Die")]
    [InlineData(ETitleCasing.AsTagged, "too dumb to die")]
    public void Apply_FollowsMode(ETitleCasing mode, string expected)
    {
        // Arrange
        _options.TitleCasing = mode;
        TitleCasingService sut = BuildService();

        // Act
        string result = sut.Apply("too dumb to die");

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact(DisplayName = "when_the_value_is_null_then_apply_returns_an_empty_string")]
    public void Apply_Null_ReturnsEmpty()
    {
        // Arrange
        _options.TitleCasing = ETitleCasing.TitleCase;
        TitleCasingService sut = BuildService();

        // Act
        string result = sut.Apply(null);

        // Assert
        Assert.Equal(string.Empty, result);
    }
}