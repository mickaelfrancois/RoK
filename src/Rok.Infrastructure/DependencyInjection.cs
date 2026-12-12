using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Features.Playlists.IO;
using Rok.Application.Features.Radios.Services;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Application.Tag;
using Rok.Infrastructure.Files;
using Rok.Infrastructure.FileSystem;
using Rok.Infrastructure.LastFm;
using Rok.Infrastructure.LibraryHealth;
using Rok.Infrastructure.Localization;
using Rok.Infrastructure.Lyrics;
using Rok.Infrastructure.Migration;
using Rok.Infrastructure.MusicData;
using Rok.Infrastructure.Network;
using Rok.Infrastructure.Player;
using Rok.Infrastructure.Player.Mix;
using Rok.Infrastructure.Player.Output;
using Rok.Infrastructure.Playlists;
using Rok.Infrastructure.Playlists.Formats;
using Rok.Infrastructure.Power;
using Rok.Infrastructure.RadioBrowser;
using Rok.Infrastructure.Repositories;
using Rok.Infrastructure.Scrobbling;
using Rok.Infrastructure.Social;
using Rok.Infrastructure.Tag;
using Rok.Infrastructure.Telemetry;
using Rok.Infrastructure.Translate;
using Serilog;
using Serilog.Events;
using Windows.Storage;

namespace Rok.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string applicationLocalPath)
    {
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

        string connectionString = "Data Source=database.sqlite;Mode=ReadWriteCreate;Cache=Shared;Pooling=True;";

        services.AddSingleton<IDbConnection>(c =>
        {
            return new SqliteConnection(connectionString);
        });

        services.AddKeyedSingleton<IDbConnection>("BackgroundConnection", new SqliteConnection(connectionString));

        string privateConnectionString = connectionString.Replace("Cache=Shared", "Cache=Private", StringComparison.Ordinal) + "Default Timeout=5;";

        services.AddSingleton<ITrackAnalysisRepository>(_ => new TrackAnalysisRepository(() => new SqliteConnection(privateConnectionString)));
        services.AddSingleton<ILibraryHealthRepository>(_ => new LibraryHealthRepository(() => new SqliteConnection(privateConnectionString)));
        services.AddSingleton<IScrobbleQueueRepository>(sp => new ScrobbleQueueRepository(() => new SqliteConnection(privateConnectionString), sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IPowerStateProvider, WindowsPowerStateProvider>();
        services.AddSingleton<INetworkStatusProvider, NetworkStatusProvider>();
        services.AddSingleton<IScrobbleCredentialStore, PasswordVaultCredentialStore>();

        services.AddSingleton<IFileSystem, DefaultFileSystem>();
        services.AddSingleton<IRecycleBin, ShellRecycleBin>();
        services.AddSingleton<ISettingsFile>(c => new SettingsFileService(applicationLocalPath, c.GetRequiredService<IFolderResolver>(), c.GetRequiredService<IFileSystem>()));
        services.AddSingleton(c => new TagLibTagWriter(applicationLocalPath, c.GetRequiredService<ILogger<TagLibTagWriter>>()));
        services.AddSingleton<ITagWriter>(c => c.GetRequiredService<TagLibTagWriter>());
        services.AddSingleton<ITagWriteRecovery>(c => c.GetRequiredService<TagLibTagWriter>());
        services.AddSingleton<IArtistPicture, ArtistPicture>();
        services.AddSingleton<IAlbumPicture, AlbumPicture>();
        services.AddSingleton<IRadioPicture, RadioPicture>();
        services.AddSingleton<BackdropPicture>();
        services.AddSingleton<IBackdropPicture, BackdropPicture>();
        services.AddSingleton<IDominantColorCalculator, DominantColorCalculator>();
        services.AddSingleton<ICallDetectionService, CallDetectionService>();
        services.AddSingleton<ISystemMediaTransportControlsService, SystemMediaTransportControlsService>();
        services.AddSingleton(TimeProvider.System);

        services.AddSingleton<IAudioDeviceService, WasapiDeviceService>();
        services.AddSingleton<IAudioOutputFactory, WasapiOutputFactory>();
        services.AddSingleton<IAudioFormatProbe, TagLibAudioFormatProbe>();
        services.AddSingleton<IPlayerEngine, NAudioMediaPlayer>();
        services.AddSingleton<IAudioEnvelopeReader, NAudioEnvelopeReader>();
        services.AddSingleton<ILyricsService, LyricsService>();
        services.AddSingleton<ILyricsParser, LyricsParser>();

        services.AddScoped<IAppDbContext, AppDbContext>();

        services.AddSingleton<IMigrationService, MigrationService>();
        services.AddSingleton<IMigration, Migration2>();
        services.AddSingleton<IMigration, Migration3>();
        services.AddSingleton<IMigration, Migration4>();
        services.AddSingleton<IMigration, Migration5>();
        services.AddSingleton<IMigration, Migration6>();
        services.AddSingleton<IMigration, Migration7>();
        services.AddSingleton<IMigration, Migration8>();
        services.AddSingleton<IMigration, Migration9>();
        services.AddSingleton<IMigration, Migration10>();
        services.AddSingleton<IMigration, Migration11>();
        services.AddSingleton<IMigration, Migration12>();
        services.AddSingleton<IMigration, Migration13>();
        services.AddSingleton<IMigration, Migration14>();
        services.AddSingleton<IMigration, Migration15>();
        services.AddSingleton<IMigration, Migration16>();
        services.AddSingleton<IMigration, Migration17>();
        services.AddSingleton<IMigration, Migration18>();
        services.AddSingleton<IMigration, Migration19>();
        services.AddSingleton<IMigration, Migration20>();
        services.AddSingleton<IMigration, Migration21>();
        services.AddSingleton<IMigration, Migration22>();
        services.AddSingleton<IMigration, Migration23>();
        services.AddSingleton<IMigration, Migration24>();
        services.AddSingleton<IMigration, Migration25>();
        services.AddSingleton<IMigration, Migration26>();
        services.AddSingleton<IMigration, Migration27>();

        services.AddScoped<IArtistRepository, ArtistRepository>();
        services.AddScoped<IArtistRenameRepository, ArtistRenameRepository>();
        services.AddScoped<IArtistMergeRepository, ArtistMergeRepository>();
        services.AddScoped<IPendingTagWriteRepository, PendingTagWriteRepository>();
        services.AddScoped<IYearRecapRepository, YearRecapRepository>();
        services.AddScoped<IAlbumEditRepository, AlbumEditRepository>();
        services.AddScoped<IAlbumMergeRepository, AlbumMergeRepository>();
        services.AddScoped<IAlbumReplacementRepository, AlbumReplacementRepository>();
        services.AddSingleton<IRipFolderReader, RipFolderReader>();
        services.AddSingleton<ICoverReader, CoverReader>();
        services.AddSingleton<IAlbumReplacementExecutor, AlbumReplacementExecutor>();
        services.AddScoped<IAlbumCompilationRepository, AlbumCompilationRepository>();
        services.AddScoped<ILibraryRepairRepository, LibraryRepairRepository>();
        services.AddScoped<ILibraryCounterRepository, LibraryCounterRepository>();
        services.AddScoped<IAlbumRepository, AlbumRepository>();
        services.AddScoped<IGenreRepository, GenreRepository>();
        services.AddScoped<ITrackRepository, TrackRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<ICountryRepository, CountryRepository>();
        services.AddScoped<IPlaylistHeaderRepository, PlaylistHeaderRepository>();
        services.AddScoped<IPlaylistTrackRepository, PlaylistTrackRepository>();
        services.AddScoped<IPlaylistTrackGenerateRepository, PlaylistTrackGenerateRepository>();
        services.AddScoped<IListeningEventRepository, ListeningEventRepository>();
        services.AddScoped<IEqualizerPresetRepository, EqualizerPresetRepository>();
        services.AddTransient<IRadioStationRepository, RadioStationRepository>();

        services.AddSingleton<IPlaylistFormatReader, M3u8PlaylistReader>();
        services.AddSingleton<IPlaylistFormatWriter, M3u8PlaylistWriter>();
        services.AddSingleton<IPlaylistFormatResolver, PlaylistFormatResolver>();

        services.AddHttpClient("MusicDataDownload");
        services.AddHttpClient<IRadioStreamUrlResolver, RadioStreamUrlResolver>();
        services.AddHttpClient("RadioStream", c =>
        {
            c.Timeout = Timeout.InfiniteTimeSpan;
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Rok/1.0");
        });
        services.AddHttpClient<IRadioBrowserClient, RadioBrowserClient>((sp, client) =>
        {
            RadioBrowserOptions opts = sp.GetRequiredService<IOptions<RadioBrowserOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseAddress);
            client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(opts.UserAgent);
        });

        services.AddHttpClient<ListenBrainzClient>(client =>
        {
            client.BaseAddress = new Uri("https://api.listenbrainz.org/");
            client.Timeout = TimeSpan.FromSeconds(10);
            Version? version = typeof(ListenBrainzClient).Assembly.GetName().Version;
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Rok/{version?.Major ?? 1}.{version?.Minor ?? 0}");
        });
        services.AddTransient<IScrobbleServiceClient>(sp => sp.GetRequiredService<ListenBrainzClient>());
        services.AddTransient<IListenBrainzAuthClient>(sp => sp.GetRequiredService<ListenBrainzClient>());

        services.AddHttpClient<LastFmScrobbleClient>(client =>
        {
            client.BaseAddress = new Uri("https://ws.audioscrobbler.com/2.0/");
            client.Timeout = TimeSpan.FromSeconds(10);
            Version? version = typeof(LastFmScrobbleClient).Assembly.GetName().Version;
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Rok/{version?.Major ?? 1}.{version?.Minor ?? 0}");
        });
        services.AddTransient<IScrobbleServiceClient>(sp => sp.GetRequiredService<LastFmScrobbleClient>());
        services.AddTransient<ILastFmAuthClient>(sp => sp.GetRequiredService<LastFmScrobbleClient>());

        services.AddSingleton<ITagService, TagService>();
        services.AddSingleton<IMusicDataApiService, MusicDataApiService>();
        services.AddSingleton<ITranslateService, TranslateService>();
        services.AddSingleton<ILastFmClient, LastFmClient>();
        services.AddSingleton<ITelemetryClient, TelemetryClient>();
        services.AddSingleton<IDiscordRichPresenceService, DiscordRichPresenceService>();

        services.AddSingleton<IResourceService, ResourceService>();

        return services;
    }


    public static IServiceCollection AddLogger(this IServiceCollection services, string applicationLocalPath)
    {
        string logPath = Path.Combine(ApplicationData.Current.LocalFolder.Path, "Logs", "rok-.log");

        // Configure Serilog
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(
#if DEBUG
                Serilog.Events.LogEventLevel.Verbose
#else
                Serilog.Events.LogEventLevel.Information
#endif
            )
             .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Extensions.Http", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .WriteTo.Console(outputTemplate: "{Timestamp:HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .WriteTo.Debug()
            .WriteTo.File(logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 2,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        services.AddLogging(builder =>
        {
#if DEBUG
            LogLevel defaultMinLevel = LogLevel.Trace;
#else
            LogLevel defaultMinLevel = LogLevel.Information;
#endif
            builder.ClearProviders();
            builder.SetMinimumLevel(defaultMinLevel);

            builder.AddSerilog(dispose: true);
        });

        return services;
    }
}