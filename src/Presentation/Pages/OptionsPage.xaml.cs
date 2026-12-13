using Microsoft.UI.Xaml.Controls;
using Rok.Application.Features.Scrobbling;
using Rok.Services;
using Rok.ViewModels.Options;
using Rok.ViewModels.Scrobbling;

namespace Rok.Pages;

/// <summary>
/// The options page shell: a navigation pane, one host for the settings sections and one host per tool (statistics,
/// library health). The tools are built the first time their section opens.
/// </summary>
public sealed partial class OptionsPage : Page
{
    private readonly IMessenger _messenger;
    private readonly ILogger<OptionsPage> _logger;
    private readonly OptionsViewModel _viewModel;
    private IDisposable? _outputStateSubscription;
    private IDisposable? _scrobbleStateSubscription;
    private EOptionsSection? _pendingSection;
    private bool _isPageLoaded;
    private bool _isVisiting;

    public LibrarySettingsViewModel LibraryViewModel { get; }

    public AudioSettingsViewModel AudioViewModel { get; }

    public RemoteSettingsViewModel RemoteViewModel { get; }

    public AppearanceSettingsViewModel AppearanceViewModel { get; }

    public ScrobblingSettingsViewModel ScrobblingViewModel { get; }

    public OptionsPage()
    {
        _messenger = App.ServiceProvider.GetRequiredService<IMessenger>();
        _logger = App.ServiceProvider.GetRequiredService<ILogger<OptionsPage>>();
        _viewModel = App.ServiceProvider.GetRequiredService<OptionsViewModel>();

        LibraryViewModel = App.ServiceProvider.GetRequiredService<LibrarySettingsViewModel>();
        AudioViewModel = App.ServiceProvider.GetRequiredService<AudioSettingsViewModel>();
        RemoteViewModel = App.ServiceProvider.GetRequiredService<RemoteSettingsViewModel>();
        AppearanceViewModel = App.ServiceProvider.GetRequiredService<AppearanceSettingsViewModel>();
        ScrobblingViewModel = App.ServiceProvider.GetRequiredService<ScrobblingSettingsViewModel>();

        InitializeComponent();

        LibrarySection.ViewModel = LibraryViewModel;
        PlaybackSection.ViewModel = AudioViewModel;
        AudioOutputSection.ViewModel = AudioViewModel;
        AppearanceSection.ViewModel = AppearanceViewModel;
        AccountsSection.ViewModel = ScrobblingViewModel;
        RemoteSection.ViewModel = RemoteViewModel;
        PrivacySection.ViewModel = _viewModel;
        RemoteSection.ShortcutsRequested += RemoteSection_ShortcutsRequested;
        KeyboardShortcutsSection.ParentRequested += KeyboardShortcutsSection_ParentRequested;

        Loaded += OptionsPage_Loaded;
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        // Only the view model state is set here: the pane selection is applied once the page is loaded, never while the
        // frame is navigating (a selection change during a navigation crashed the main navigation view, GH#467).
        bool isBack = e.NavigationMode == Microsoft.UI.Xaml.Navigation.NavigationMode.Back;
        _isVisiting = true;
        _pendingSection = _viewModel.BeginVisit(isBack);

        AudioViewModel.LoadOutputDevices();
        AudioViewModel.RefreshOutputStatus();
        _outputStateSubscription = _messenger.Subscribe<AudioOutputStateChanged>(message =>
            DispatcherQueue.TryEnqueue(() => AudioViewModel.ShowOutputStatus(message.State, message.IsLive)));

        ScrobblingViewModel.Refresh();
        _scrobbleStateSubscription = _messenger.Subscribe<ScrobbleAccountStateChanged>(_ =>
            DispatcherQueue.TryEnqueue(ScrobblingViewModel.Refresh));

        _ = LoadFoldersAsync();

        if (_isPageLoaded)
            ScheduleInitialSelection();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        _isVisiting = false;
        _pendingSection = null;

        LibraryHealthView? healthView = HealthView;
        _viewModel.EndVisit(healthView?.CaptureState());
        healthView?.CancelAnalysis();

        _outputStateSubscription?.Dispose();
        _outputStateSubscription = null;
        _scrobbleStateSubscription?.Dispose();
        _scrobbleStateSubscription = null;

        base.OnNavigatedFrom(e);
    }

    private async Task LoadFoldersAsync()
    {
        try
        {
            await LibraryViewModel.LoadAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load the library folders");
        }
    }

    private void OptionsPage_Loaded(object sender, RoutedEventArgs e)
    {
        _isPageLoaded = true;
        ScheduleInitialSelection();
    }

    private void ScheduleInitialSelection()
    {
        if (_pendingSection is not { } section)
            return;

        _pendingSection = null;

        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isVisiting)
                return;

            EOptionsSection paneSection = section == EOptionsSection.KeyboardShortcuts ? EOptionsSection.Remote : section;

            if (FindNavigationItem(paneSection) is { } item)
                SectionsNav.SelectedItem = item;

            if (section == EOptionsSection.KeyboardShortcuts)
                _ = OpenSectionAsync(section);
        });
    }

    private NavigationViewItem? FindNavigationItem(EOptionsSection section)
    {
        string tag = section.ToString();

        return SectionsNav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(item => (string)item.Tag == tag);
    }

    private async void SectionsNav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is not string tag || !Enum.TryParse(tag, out EOptionsSection section))
            return;

        await OpenSectionAsync(section);
    }

    private async void SectionsNav_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        // Selecting the entry that is already selected raises no selection change: leave the sub page from here.
        if (args.InvokedItemContainer?.Tag is string tag
            && tag == nameof(EOptionsSection.Remote)
            && _viewModel.CurrentSection == EOptionsSection.KeyboardShortcuts)
        {
            await OpenSectionAsync(EOptionsSection.Remote);
        }
    }

    private async void RemoteSection_ShortcutsRequested(object? sender, EventArgs e)
    {
        await OpenSectionAsync(EOptionsSection.KeyboardShortcuts);
    }

    private async void KeyboardShortcutsSection_ParentRequested(object? sender, EventArgs e)
    {
        await OpenSectionAsync(EOptionsSection.Remote);
    }

    private async Task OpenSectionAsync(EOptionsSection section)
    {
        try
        {
            ShowSection(section);

            EHealthActivation activation = await _viewModel.ActivateAsync(section);

            ApplyHealthActivation(section, activation);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to open the options section {Section}", section);
        }
    }

    private void ShowSection(EOptionsSection section)
    {
        bool isTool = section is EOptionsSection.Health or EOptionsSection.Statistics;

        SettingsScroll.Visibility = VisibleWhen(!isTool);

        LibrarySection.Visibility = VisibleWhen(section == EOptionsSection.Library);
        PlaybackSection.Visibility = VisibleWhen(section == EOptionsSection.Playback);
        AudioOutputSection.Visibility = VisibleWhen(section == EOptionsSection.AudioOutput);
        AppearanceSection.Visibility = VisibleWhen(section == EOptionsSection.Appearance);
        AccountsSection.Visibility = VisibleWhen(section == EOptionsSection.Accounts);
        RemoteSection.Visibility = VisibleWhen(section == EOptionsSection.Remote);
        KeyboardShortcutsSection.Visibility = VisibleWhen(section == EOptionsSection.KeyboardShortcuts);
        PrivacySection.Visibility = VisibleWhen(section == EOptionsSection.Privacy);
        AboutSection.Visibility = VisibleWhen(section == EOptionsSection.About);

        if (!isTool)
            SettingsScroll.ChangeView(0, 0, null, true);

        if (section == EOptionsSection.Statistics)
            EnsureStatisticsHost();

        if (section == EOptionsSection.Health)
            EnsureHealthHost();

        if (StatisticsHost is { } statisticsHost)
            statisticsHost.Visibility = VisibleWhen(section == EOptionsSection.Statistics);

        if (HealthHost is { } healthHost)
            healthHost.Visibility = VisibleWhen(section == EOptionsSection.Health);
    }

    private static Visibility VisibleWhen(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private void EnsureStatisticsHost()
    {
        if (StatisticsHost is not null)
            return;

        FindName(nameof(StatisticsHost));
        StatisticsSection.ViewModel = _viewModel.Statistics;
    }

    private void EnsureHealthHost()
    {
        if (HealthHost is not null)
            return;

        FindName(nameof(HealthHost));
        HealthView.TagWritingSettingRequested += HealthView_TagWritingSettingRequested;
    }

    private void ApplyHealthActivation(EOptionsSection section, EHealthActivation activation)
    {
        if (section != EOptionsSection.Health || HealthView is not { } healthView)
            return;

        switch (activation)
        {
            case EHealthActivation.StartHealthAnalysis:
                healthView.StartAnalysis();
                break;

            case EHealthActivation.RestoreHealth when _viewModel.HealthStateToRestore is { } state:
                healthView.RestoreAndStartAnalysis(state);
                break;

            default:
                healthView.RefreshMergeAvailability();
                break;
        }
    }

    private void HealthView_TagWritingSettingRequested(object? sender, EventArgs e)
    {
        if (FindNavigationItem(EOptionsSection.Library) is not { } item)
            return;

        SectionsNav.SelectedItem = item;
        DispatcherQueue.TryEnqueue(LibrarySection.BringTagWritingIntoView);
    }
}