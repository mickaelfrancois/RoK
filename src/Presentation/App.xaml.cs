using System.IO;
using CleanArch.DevKit.Mediator;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Configuration;
using Microsoft.UI.Windowing;
using Microsoft.Windows.AppLifecycle;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Application.Tag;
using Rok.Import;
using Rok.Infrastructure;
using Rok.Services.PlayerCommand.Api;
using Rok.Services.PlayerCommand.Terminal;
using Rok.Services.Taskbar;
using Rok.ViewModels.Player.Services;
using Serilog;
using Windows.ApplicationModel.Activation;
using Windows.Storage;
using Windows.Storage.AccessCache;
using WinRT.Interop;

namespace Rok;

public partial class App : Microsoft.UI.Xaml.Application
{
    public static ServiceProvider ServiceProvider { get; private set; } = null!;

    public static Window MainWindow { get; private set; } = null!;
    public static nint MainWindowHandle { get; private set; }

    private bool _closeConfirmed;

    private readonly Rok.Services.Diagnostics.FirstChanceRecorder _firstChanceRecorder = new(TimeProvider.System);

#if !DEBUG
    private const int MaxRecoveredBindingFailureReports = 3;
    private int _recoveredBindingFailures;
#endif

    public App()
    {
        HookGlobalDiagnostics();
        this.UnhandledException += Application_UnhandledException;

        this.InitializeComponent();
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        try
        {
            ServiceProvider = ConfigureServices();

            IAppOptions options = await LoadOptionsAsync();
            options.SessionsCount++;

            SetLanguage(options);

            IAppDbContext appDbContext = ServiceProvider.GetRequiredService<IAppDbContext>();
            appDbContext.GetOpenConnection();
            appDbContext.EnsureCreated();

            try
            {
                await ServiceProvider.GetRequiredService<ITagWriteRecovery>().RecoverAsync(CancellationToken.None);
            }
            catch (Exception recoveryException)
            {
                ServiceProvider.GetService<ILogger<App>>()?.LogError(recoveryException, "Tag write recovery failed: {Message}", recoveryException.Message);
            }

            try
            {
                Result<int> freezeResult = await ServiceProvider.GetRequiredService<IMediator>().Send(new FreezeYearRecapsRequest());

                if (freezeResult.IsFailure)
                    ServiceProvider.GetService<ILogger<App>>()?.LogError("Year recap freeze failed: {Errors}", string.Join("; ", freezeResult.Errors.Select(e => e.Message)));
            }
            catch (Exception freezeException)
            {
                ServiceProvider.GetService<ILogger<App>>()?.LogError(freezeException, "Year recap freeze failed: {Message}", freezeException.Message);
            }

            NavigationService navigationService = ServiceProvider.GetRequiredService<NavigationService>();
            ResourceLoader resourceLoader = ServiceProvider.GetRequiredService<ResourceLoader>();
            ITelemetryClient telemetryClient = ServiceProvider.GetRequiredService<ITelemetryClient>();
            IReviewPromptService reviewPromptService = ServiceProvider.GetRequiredService<IReviewPromptService>();

            if (options.SessionsCount == 1)
                _ = telemetryClient.CaptureEventAsync("Event", "FirstStart");

            string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets/Square44x44Logo.ico");

            IMessenger messenger = ServiceProvider.GetRequiredService<IMessenger>();
            MainWindow = new MainWindow(navigationService, telemetryClient, resourceLoader, appDbContext, options, reviewPromptService, messenger, ServiceProvider.GetRequiredService<Rok.Services.Diagnostics.ICrashBreadcrumbs>(), ServiceProvider.GetRequiredService<Rok.ViewModels.Recap.RecapNavBadgeViewModel>());
            MainWindow.AppWindow.SetIcon(iconPath);
            MainWindow.Title = "RoK";
#if DEBUG
            MainWindow.Title += " [DEBUG]";
#endif
            MainWindowHandle = WindowNative.GetWindowHandle(MainWindow);

            ServiceProvider.GetRequiredService<ThumbBarController>().Start();

            MainWindow.Activate();
            MainWindow.AppWindow.Closing += MainAppWindow_Closing;
            MainWindow.Closed += MainWindow_Closed;

#if DEBUG
            TryEnableXamlDiagnostics();
#endif

            ThemeManager.Initialize(options.Theme, MainWindow);

            AppInstance.GetCurrent().Activated += OnInstanceActivated;

            if (!string.IsNullOrWhiteSpace(args.Arguments))
                HandleCliCommand(args.Arguments);

            if (options.EnableWebApi)
                ServiceProvider.GetRequiredService<PlayerWebApiService>().Start();

            ISystemMediaTransportControlsService smtc = ServiceProvider.GetRequiredService<ISystemMediaTransportControlsService>();
            smtc.SetPlayerService(ServiceProvider.GetRequiredService<IPlayerService>());
            smtc.Initialize();

            ServiceProvider.GetRequiredService<AudioOutputCoordinator>().Start();
            ServiceProvider.GetRequiredService<ScrobbleQueueFlusher>().Start();
            ServiceProvider.GetRequiredService<ScrobbleCoordinator>().Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[OnLaunched] Fatal: " + ex);

            if (ServiceProvider != null)
            {
                try
                {
                    ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
                    await telemetry.CaptureExceptionAsync(ex);
                }
                catch { } // telemetry failure is non-fatal here — app is already exiting
            }

            Microsoft.UI.Xaml.Application.Current.Exit();
        }
    }

    private static void SetLanguage(IAppOptions options)
    {
        string? userLanguage = options.Language;

        if (string.IsNullOrEmpty(userLanguage) || userLanguage == "System")
        {
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
        }
        else
        {
            string[] supportedLanguages = new[] { "en-US", "fr-FR", "es-ES", "uk-UA" };

            if (supportedLanguages.Contains(userLanguage))
                Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = userLanguage;
            else
                Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = "en-US";
        }
    }

    private void OnInstanceActivated(object? sender, AppActivationArguments args)
    {
        if (args.Kind != ExtendedActivationKind.Launch)
            return;

        if (args.Data is ILaunchActivatedEventArgs launchArgs)
            HandleCliCommand(launchArgs.Arguments);
    }

    private void HandleCliCommand(string? arguments)
    {
        IPlayerCommandHandler handler = ServiceProvider.GetRequiredService<IPlayerCommandHandler>();
        MainWindow?.DispatcherQueue.TryEnqueue(() => _ = handler.HandleAsync(arguments));
    }

    [Conditional("DEBUG")]
    private void TryEnableXamlDiagnostics()
    {
        try
        {
            DebugSettings debug = this.DebugSettings;
            debug.IsBindingTracingEnabled = true;
            debug.BindingFailed += (_, e) =>
            {
                Debug.WriteLine("[BindingFailed] " + e.Message);
            };
            debug.XamlResourceReferenceFailed += (_, e2) =>
            {
                Debug.WriteLine("[XamlResourceReferenceFailed] " + e2.Message);
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Activation diagnostics XAML échouée: " + ex);
        }
    }

    private static ServiceProvider ConfigureServices()
    {
        IServiceCollection services = new ServiceCollection();

        IConfiguration config = new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                    .Build();
        services.AddSingleton<IConfiguration>(config);
        services.Configure<TelemetryOptions>(config.GetSection("Telemetry"));
        services.Configure<NovaApiOptions>(config.GetSection("NovaApi"));
        services.Configure<MusicDataApiOptions>(config.GetSection("MusicDataApi"));
        services.Configure<TranslateApiOptions>(config.GetSection("TranslateApi"));
        services.Configure<DiscordOptions>(config.GetSection("Discord"));
        services.Configure<RadioBrowserOptions>(config.GetSection("RadioBrowser"));
        services.Configure<FeatureOptions>(config.GetSection("Features"));

        services.AddHttpClient();

        services.AddApplication();
        services.AddImport();
        services.AddInfrastructure(ApplicationData.Current.LocalFolder.Path);
        services.AddLogger(ApplicationData.Current.LocalFolder.Path);
        services.AddLogic();

        services.AddSingleton<Action<Action>>(_ => action => MainWindow.DispatcherQueue.TryEnqueue(() => action()));

        // Registered after AddLogic so that it lands last in IEnumerable<IWebApiRouteHandler>: this handler
        // answers a very broad set of paths and would shadow the API routes if it came first.
        services.AddSingleton<IWebApiRouteHandler>(provider => new WebAppRouteHandler(
            Path.Combine(ApplicationData.Current.LocalFolder.Path, "webapp"),
            provider.GetRequiredService<IAppOptions>(),
            provider.GetRequiredService<IFileSystem>(),
            provider.GetRequiredService<ILogger<WebAppRouteHandler>>()));

        services.AddSingleton<PlayerWebApiService>();

        return services.BuildServiceProvider();
    }

    private static async Task<IAppOptions> LoadOptionsAsync()
    {
        IAppOptions options = ServiceProvider.GetRequiredService<IAppOptions>();
        ISettingsFile settingFileService = ServiceProvider.GetRequiredService<ISettingsFile>();

        IAppOptions? newOptions = settingFileService.Exists() ? await settingFileService.LoadAsync<AppOptions>() : null;

        if (newOptions != null)
        {
            options.CopyFrom(newOptions);

            await settingFileService.RemoveInvalidLibraryTokensAsync(options);
        }
        else
        {
            options.InitializeOptions(ApplicationData.Current.LocalFolder.Path);
        }

        if (options.LibraryTokens.Count == 0)
        {
            try
            {
                string token = StorageApplicationPermissions.FutureAccessList.Add(KnownFolders.MusicLibrary);
                options.LibraryTokens.Add(token);
            }
            catch (Exception ex)
            {
                ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
                _ = telemetry.CaptureExceptionAsync(ex);
            }
        }

        return options;
    }

    private async void MainAppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closeConfirmed)
            return;

        args.Cancel = true;

        if (ServiceProvider.GetRequiredService<AppShutdown>().HasStarted)
            return;

        try
        {
            await RunShutdownAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[Shutdown] " + ex);
        }
        finally
        {
            _closeConfirmed = true;
            CloseMainWindow();
        }
    }

    private async void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        if (ServiceProvider.GetRequiredService<AppShutdown>().HasStarted)
            return;

        try
        {
            await RunShutdownAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[Shutdown] " + ex);
        }
    }

    private static async Task RunShutdownAsync()
    {
        AppShutdown shutdown = ServiceProvider.GetRequiredService<AppShutdown>();
        PlayerListenTracker listenTracker = ServiceProvider.GetRequiredService<PlayerListenTracker>();

        bool ran = await shutdown.RunAsync(listenTracker.SessionListenedCount,
        [
            () => ServiceProvider.GetRequiredService<IEqualizerWindowService>().Close(),
            () => ServiceProvider.GetRequiredService<ThumbBarController>().Dispose(),
            () => ServiceProvider.GetRequiredService<ScrobbleCoordinator>().Dispose(),
            () => ServiceProvider.GetRequiredService<ScrobbleQueueFlusher>().Dispose()
        ]);

        if (ran)
            await Log.CloseAndFlushAsync();
    }

    private static void CloseMainWindow()
    {
        try
        {
            MainWindow.Close();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("[Shutdown] Close failed, exiting: " + ex);
            Microsoft.UI.Xaml.Application.Current.Exit();
        }
    }

    private void Application_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            ILogger<App>? logger = ServiceProvider.GetService<Microsoft.Extensions.Logging.ILogger<App>>();
            logger?.LogError(e.Exception, "Unhandler exception: {Message}", e.Exception.Message);

#if DEBUG
            e.Handled = true;
#else
            if (Rok.Services.Diagnostics.RecoverableBindingFailure.IsMatch(e.Exception, _firstChanceRecorder.Last()))
            {
                e.Handled = true;
                ReportRecoveredBindingFailure(e.Exception);
                return;
            }

            CrashStore crashStore = new();
            crashStore.IncrementCrashCount();

            CaptureCrashContext(e.Exception);

            ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
            _ = telemetry.CaptureExceptionAsync(e.Exception);
#endif
        }
        catch
        {
            // Ignore any logging errors to avoid masking the original exception.
        }
    }

#if !DEBUG
    // The flaky MeasureOverride COMException has a bare framework-only stack (no app frame),
    // so the current/previous page is the only signal for which screen triggered it. Emit it as
    // a "crash" event (CaptureEventAsync persists the payload) and block briefly so it ships
    // before the process is torn down.
    private void CaptureCrashContext(Exception exception)
    {
        try
        {
            ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
            Dictionary<string, object> properties = BuildCrashProperties(exception);

            Task.Run(async () => await telemetry.CaptureEventAsync("crash", exception.GetType().Name, properties))
                .Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // Never let crash diagnostics throw inside an exception handler.
        }
    }

    // The app survives a null item in generated x:Bind code, so the report is neither blocking
    // nor counted as a crash. A failure that repeats on every layout pass is reported only a few times.
    private void ReportRecoveredBindingFailure(Exception exception)
    {
        try
        {
            if (Interlocked.Increment(ref _recoveredBindingFailures) > MaxRecoveredBindingFailureReports)
                return;

            ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
            _ = telemetry.CaptureEventAsync("binding_failure_recovered", exception.GetType().Name, BuildCrashProperties(exception));
        }
        catch
        {
            // Never let crash diagnostics throw inside an exception handler.
        }
    }

    private Dictionary<string, object> BuildCrashProperties(Exception exception)
    {
        Rok.Services.NavigationService? navigation = ServiceProvider.GetService<Rok.Services.NavigationService>();
        Rok.Services.Diagnostics.ICrashBreadcrumbs? breadcrumbs = ServiceProvider.GetService<Rok.Services.Diagnostics.ICrashBreadcrumbs>();

        return Rok.Services.Diagnostics.CrashContextBuilder.Build(
            exception,
            navigation?.Trail.Snapshot(),
            breadcrumbs?.Snapshot() ?? [],
            _firstChanceRecorder.Snapshot());
    }
#endif

    private void HookGlobalDiagnostics()
    {
        // 1st chance
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
        {
            _firstChanceRecorder.Record(e.Exception);

#if DEBUG
            if (e.Exception is NullReferenceException or InvalidOperationException or FileNotFoundException)
                Debug.WriteLine("[FirstChance] " + e.Exception.GetType().Name + " - " + e.Exception.Message);
#endif
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Debug.WriteLine("[AppDomain.Unhandled] " + e.ExceptionObject);

#if !DEBUG
            if (e.ExceptionObject is Exception ex)
            {
                CrashStore crashStore = new();
                crashStore.IncrementCrashCount();

                CaptureCrashContext(ex);

                ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
                Task.Run(async () => await telemetry.CaptureExceptionAsync(ex))
                    .Wait(TimeSpan.FromSeconds(2));
            }
#endif
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            if (e.Exception is Exception ex)
            {
#if !DEBUG
                ITelemetryClient telemetry = ServiceProvider.GetRequiredService<ITelemetryClient>();
                Task.Run(async () => await telemetry.CaptureExceptionAsync(ex))
                    .Wait(TimeSpan.FromSeconds(2));
#endif
            }
            e.SetObserved();
        };
    }
}