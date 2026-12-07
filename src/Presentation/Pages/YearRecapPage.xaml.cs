using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Rok.ViewModels.Recap;

namespace Rok.Pages;

public sealed partial class YearRecapPage : Page
{
    public YearRecapViewModel ViewModel { get; }
    private readonly ILogger<YearRecapPage> _logger;

    public YearRecapPage()
    {
        InitializeComponent();

        _logger = App.ServiceProvider.GetRequiredService<ILogger<YearRecapPage>>();
        ViewModel = App.ServiceProvider.GetRequiredService<YearRecapViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is not YearRecapOpenArgs args)
        {
            _logger.LogError("Navigation to YearRecapPage without YearRecapOpenArgs (received {ParameterType})", e.Parameter?.GetType().Name ?? "null");
            return;
        }

        try
        {
            await ViewModel.LoadAsync(args.Year);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Navigation to YearRecapPage failed");
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        Bindings.StopTracking();
        base.OnNavigatedFrom(e);
    }
}