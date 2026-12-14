using CommunityToolkit.Mvvm.ComponentModel;

namespace Rok.ViewModels.Options;

/// <summary>
/// Drives the remote control section of the options: web API activation, port and network access, and the address
/// shown to the user. It reads the options, not the running server: the server applies them at startup.
/// </summary>
public partial class RemoteSettingsViewModel : ObservableObject
{
    public const int MinPort = 1;

    public const int MaxPort = 65535;

    private const string TestRoute = "/api/player/status";

    private readonly IAppOptions _options;

    public RemoteSettingsViewModel(IAppOptions options)
    {
        _options = Guard.NotNull(options);
    }

    public bool EnableWebApi
    {
        get => _options.EnableWebApi;
        set
        {
            if (_options.EnableWebApi == value)
                return;

            _options.EnableWebApi = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanTest));
        }
    }

    public bool WebApiAllowLan
    {
        get => _options.WebApiAllowLan;
        set
        {
            if (_options.WebApiAllowLan == value)
                return;

            _options.WebApiAllowLan = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the port; a value outside the valid range is brought back into it, <see cref="double.NaN"/> keeps the current one.</summary>
    public double WebApiPort
    {
        get => _options.WebApiPort;
        set
        {
            if (double.IsNaN(value))
            {
                OnPropertyChanged();

                return;
            }

            int port = (int)Math.Clamp(Math.Round(value), MinPort, MaxPort);

            if (_options.WebApiPort == port)
            {
                OnPropertyChanged();

                return;
            }

            _options.WebApiPort = port;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ApiAddress));
            OnPropertyChanged(nameof(TestUrl));
        }
    }

    /// <summary>Gets the address of the API with the configured port.</summary>
    public string ApiAddress => $"http://localhost:{_options.WebApiPort}/api";

    /// <summary>Gets a value indicating whether the test button is usable: the API is switched on.</summary>
    public bool CanTest => _options.EnableWebApi;

    /// <summary>Gets the address opened by the test button.</summary>
    public string TestUrl => BuildTestUrl(TestRoute);

    public IReadOnlyList<WebApiRouteReference> ApiRoutes => WebApiReference.Routes;

    public int ApiRoutesCount => WebApiReference.Count;

    public IReadOnlyList<CommandLineEntry> CommandLineEntries => CommandLineReference.Commands;

    public int CommandLineEntriesCount => CommandLineReference.Count;

    /// <summary>Builds the address of a path of the API on the configured port.</summary>
    /// <param name="path">The path, starting with a slash.</param>
    /// <returns>The full address.</returns>
    public string BuildTestUrl(string path) => $"http://localhost:{_options.WebApiPort}{path}";
}