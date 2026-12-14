using Moq;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Services.PlayerCommand.Api;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public class RemoteSettingsViewModelTests
{
    private static readonly string[] KnownExactRoutes =
    [
        "/status", "/current", "/queue", "/play", "/pause", "/toggle", "/next", "/previous", "/mute",
        "/current/album-cover", "/current/artist-image"
    ];

    private static readonly string[] KnownPrefixRoutes =
    [
        "/volume/", "/listen/playlist/", "/listen/album/", "/listen/artist/", "/listen/genre/"
    ];

    private readonly AppOptions _options = new();

    [Fact(DisplayName = "test_disabled_when_web_api_off")]
    public void EnableWebApi_Off_DisablesTest()
    {
        // Arrange
        _options.EnableWebApi = true;
        RemoteSettingsViewModel sut = new(_options);
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.EnableWebApi = false;

        // Assert
        Assert.False(sut.CanTest);
        Assert.Contains(nameof(RemoteSettingsViewModel.CanTest), changed);
    }

    [Fact(DisplayName = "test_enabled_when_web_api_on")]
    public void EnableWebApi_On_EnablesTest()
    {
        // Arrange
        _options.EnableWebApi = false;
        RemoteSettingsViewModel sut = new(_options);
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.EnableWebApi = true;

        // Assert
        Assert.True(sut.CanTest);
        Assert.Contains(nameof(RemoteSettingsViewModel.CanTest), changed);
    }

    [Fact(DisplayName = "api_address_shows_the_configured_port")]
    public void ApiAddress_FollowsConfiguredPort()
    {
        // Arrange
        _options.WebApiPort = 5075;
        RemoteSettingsViewModel sut = new(_options);

        // Act
        string before = sut.ApiAddress;
        sut.WebApiPort = 6123;

        // Assert
        Assert.Equal("http://localhost:5075/api", before);
        Assert.Equal("http://localhost:6123/api", sut.ApiAddress);
        Assert.Equal("http://localhost:6123/api/player/status", sut.TestUrl);
        Assert.DoesNotContain("{port}", sut.ApiAddress);
    }

    [Fact(DisplayName = "web_api_port_nan_raises_property_changed_so_the_field_shows_the_kept_value")]
    public void WebApiPort_NaN_RaisesPropertyChanged()
    {
        // Arrange
        _options.WebApiPort = 5075;
        RemoteSettingsViewModel sut = new(_options);
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.WebApiPort = double.NaN;

        // Assert
        Assert.Contains(nameof(RemoteSettingsViewModel.WebApiPort), changed);
        Assert.Equal(5075, sut.WebApiPort);
    }

    [Fact(DisplayName = "web_api_port_is_kept_within_valid_range")]
    public void WebApiPort_OutOfRangeOrEmpty_StaysValid()
    {
        // Arrange
        _options.WebApiPort = 5075;
        RemoteSettingsViewModel sut = new(_options);

        // Act
        sut.WebApiPort = double.NaN;
        int afterEmpty = _options.WebApiPort;
        sut.WebApiPort = 0;
        int afterZero = _options.WebApiPort;
        sut.WebApiPort = 99999;

        // Assert
        Assert.Equal(5075, afterEmpty);
        Assert.Equal(RemoteSettingsViewModel.MinPort, afterZero);
        Assert.Equal(RemoteSettingsViewModel.MaxPort, _options.WebApiPort);
    }

    [Fact(DisplayName = "api_reference_count_matches_list")]
    public void ApiRoutesCount_MatchesTheList()
    {
        // Arrange
        RemoteSettingsViewModel sut = new(_options);

        // Act
        // Assert
        Assert.Equal(sut.ApiRoutes.Count, sut.ApiRoutesCount);
        Assert.Equal(WebApiReference.Routes.Count, WebApiReference.Count);
        Assert.Equal(sut.CommandLineEntries.Count, sut.CommandLineEntriesCount);
        Assert.Equal(16, sut.ApiRoutesCount);
        Assert.Equal(10, sut.CommandLineEntriesCount);
    }

    [Fact(DisplayName = "api_reference_paths_are_known_routes")]
    public void ApiRoutes_TestPathsAreKnownRoutes()
    {
        // Arrange
        PlayerStatusRouteHandler statusHandler = new(Mock.Of<IPlayerService>(), action => action());
        RemoteSettingsViewModel sut = new(_options);

        // Act
        // Assert
        Assert.True(statusHandler.CanHandle("GET", new Uri(sut.TestUrl).AbsolutePath));

        foreach (WebApiRouteReference route in sut.ApiRoutes)
        {
            Assert.StartsWith("/", route.Path);
            Assert.Equal("GET", route.Method);
            Assert.True(
                KnownExactRoutes.Contains(route.TestPath) || KnownPrefixRoutes.Any(prefix => route.TestPath.StartsWith(prefix, StringComparison.Ordinal)),
                $"Unknown route {route.TestPath}");
        }
    }

    [Fact(DisplayName = "api_reference_toggle_description_is_its_own_key")]
    public void ApiRoutes_Toggle_HasADedicatedDescriptionKey()
    {
        // Arrange
        // Act
        WebApiRouteReference toggle = WebApiReference.Routes.Single(route => route.Path == "/toggle");

        // Assert
        Assert.Equal("OptionsPageApiToggleDesc", toggle.DescriptionKey);
        Assert.Equal(WebApiReference.Routes.Count, WebApiReference.Routes.Select(route => route.DescriptionKey).Distinct().Count());
    }
}