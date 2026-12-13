using CommunityToolkit.Mvvm.ComponentModel;
using Rok.ViewModels.LibraryHealth;
using Rok.ViewModels.Statistics;

namespace Rok.ViewModels.Options;

/// <summary>What the page must do with the library health tool when its section opens.</summary>
public enum EHealthActivation
{
    /// <summary>Nothing: the analysis already ran during this visit, or the section is not the health one.</summary>
    None,

    /// <summary>Start a new analysis.</summary>
    StartHealthAnalysis,

    /// <summary>Restore the state kept when the page was left, then resume the analysis.</summary>
    RestoreHealth
}

/// <summary>
/// Drives the options page shell: the open section, the pane selection, the lazy loading of the health and statistics
/// tools (once per visit) and the state kept for a back navigation. It holds no UI type, so it can be created and
/// tested without a window.
/// </summary>
public partial class OptionsViewModel : ObservableObject
{
    private readonly OptionsNavigationState _navigationState;
    private readonly IOptionsPrompts _prompts;
    private readonly ILogger<OptionsViewModel> _logger;
    private bool _isBackVisit;
    private bool _healthActivated;
    private bool _statisticsActivated;

    public OptionsViewModel(
        OptionsNavigationState navigationState,
        StatisticsViewModel statistics,
        IOptionsPrompts prompts,
        ILogger<OptionsViewModel> logger)
    {
        _navigationState = Guard.NotNull(navigationState);
        Statistics = Guard.NotNull(statistics);
        _prompts = Guard.NotNull(prompts);
        _logger = Guard.NotNull(logger);
    }

    public StatisticsViewModel Statistics { get; }

    /// <summary>Gets the section on screen.</summary>
    public EOptionsSection CurrentSection { get; private set; } = EOptionsSection.Library;

    /// <summary>Gets the pane entry to highlight: the keyboard shortcuts sub page highlights the remote control entry.</summary>
    public EOptionsSection PaneSelection => CurrentSection == EOptionsSection.KeyboardShortcuts ? EOptionsSection.Remote : CurrentSection;

    /// <summary>Gets the state of the health tool kept when the page was last left.</summary>
    public LibraryHealthViewState? HealthStateToRestore => _navigationState.Health;

    /// <summary>Starts a visit of the page: nothing is loaded yet.</summary>
    /// <param name="isBackNavigation">Whether the user comes back to the page.</param>
    /// <returns>The section to open: the remembered one on a back navigation, the library otherwise.</returns>
    public EOptionsSection BeginVisit(bool isBackNavigation)
    {
        _isBackVisit = isBackNavigation;
        _healthActivated = false;
        _statisticsActivated = false;

        EOptionsSection section = isBackNavigation ? _navigationState.Section : EOptionsSection.Library;
        SetCurrentSection(section);

        return section;
    }

    /// <summary>Opens a section and loads its tool the first time it is opened during the visit.</summary>
    /// <param name="section">The section to open.</param>
    /// <returns>What the page must do with the health tool.</returns>
    public async Task<EHealthActivation> ActivateAsync(EOptionsSection section)
    {
        SetCurrentSection(section);

        switch (section)
        {
            case EOptionsSection.Statistics:
                await ActivateStatisticsAsync();

                return EHealthActivation.None;

            case EOptionsSection.Health:
                return ActivateHealth();

            default:
                return EHealthActivation.None;
        }
    }

    /// <summary>Keeps the section and the state of the health tool for a back navigation.</summary>
    /// <param name="health">The state of the health tool, or <see langword="null"/> when it was not opened during the visit.</param>
    public void EndVisit(LibraryHealthViewState? health)
    {
        _navigationState.Section = CurrentSection;

        if (_healthActivated)
            _navigationState.Health = health;
    }

    /// <summary>Asks to confirm, then resets every listen count.</summary>
    /// <returns>A task completing when the reset is done or was cancelled.</returns>
    public async Task ResetListenCountsAsync()
    {
        if (!await _prompts.ConfirmResetListenCountsAsync())
            return;

        if (Statistics.ResetListenCountCommand.CanExecute(null))
            await Statistics.ResetListenCountCommand.ExecuteAsync(null);
    }

    private EHealthActivation ActivateHealth()
    {
        if (_healthActivated)
            return EHealthActivation.None;

        _healthActivated = true;

        return _isBackVisit && _navigationState.Section == EOptionsSection.Health && _navigationState.Health is not null
            ? EHealthActivation.RestoreHealth
            : EHealthActivation.StartHealthAnalysis;
    }

    private async Task ActivateStatisticsAsync()
    {
        if (_statisticsActivated)
            return;

        _statisticsActivated = true;

        try
        {
            await Statistics.LoadAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load the statistics");
        }
    }

    private void SetCurrentSection(EOptionsSection section)
    {
        if (CurrentSection == section)
            return;

        CurrentSection = section;
        OnPropertyChanged(nameof(CurrentSection));
        OnPropertyChanged(nameof(PaneSelection));
    }
}