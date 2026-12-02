using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.LibraryHealth;

namespace Rok.Pages;

/// <summary>The library health tab of the options page.</summary>
public sealed partial class LibraryHealthView : UserControl
{
    private readonly ILogger<LibraryHealthView> _logger;
    private readonly DispatcherQueueTimer _clock;

    /// <summary>Gets the view model of the tab.</summary>
    public LibraryHealthViewModel ViewModel { get; }

    /// <summary>Creates the view.</summary>
    public LibraryHealthView()
    {
        ViewModel = App.ServiceProvider.GetRequiredService<LibraryHealthViewModel>();
        _logger = App.ServiceProvider.GetRequiredService<ILogger<LibraryHealthView>>();

        _clock = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(30);
        _clock.Tick += (_, _) => ViewModel.RefreshLastRunText();

        InitializeComponent();

        Loaded += (_, _) => _clock.Start();
        Unloaded += (_, _) => _clock.Stop();
    }

    /// <summary>Starts the analysis without waiting for it.</summary>
    public void StartAnalysis()
    {
        _ = RunAnalysisAsync();
    }

    /// <summary>Cancels the analysis in progress.</summary>
    public void CancelAnalysis()
    {
        ViewModel.Cancel();
    }

    private async Task RunAnalysisAsync()
    {
        try
        {
            await ViewModel.AnalyzeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Library health analysis could not start");
        }
    }
}