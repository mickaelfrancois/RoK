using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;

namespace Rok.ViewModels.Recap;

/// <summary>Drives the yearly recap banner of the albums page: a preview in December, the final recap in January. A closed banner stays closed for its key.</summary>
public partial class RecapBannerViewModel(
    IMediator mediator,
    IAppOptions appOptions,
    ISettingsFile settingsFile,
    NavigationService navigationService,
    IResourceService resources,
    TimeProvider timeProvider,
    ILogger<RecapBannerViewModel> logger) : ObservableObject
{
    private const int PreviewMonth = 12;
    private const int FinalMonth = 1;

    private string _currentKey = string.Empty;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial int Year { get; private set; }

    /// <summary>Recomputes the banner. Reads the list of available years only, never a full recap.</summary>
    public async Task RefreshAsync()
    {
        IsVisible = false;

        DateTimeOffset now = timeProvider.GetLocalNow();
        bool isFinal = now.Month == FinalMonth;

        if (now.Month != PreviewMonth && !isFinal)
            return;

        int year = isFinal ? now.Year - 1 : now.Year;
        string key = BuildKey(year, isFinal);

        if (string.Equals(appOptions.RecapBannerDismissedKey, key, StringComparison.Ordinal))
            return;

        Result<IReadOnlyList<RecapYearDto>> result = await mediator.Send(new GetRecapYearsRequest());

        if (result.IsFailure || !result.Value.Any(y => y.Year == year && y.IsFinal == isFinal))
            return;

        Year = year;
        Title = string.Format(CultureInfo.CurrentCulture, resources.GetString(isFinal ? "Recap_BannerFinalTitle" : "Recap_BannerPreviewTitle"), year);
        _currentKey = key;
        IsVisible = true;
    }

    [RelayCommand]
    private void Open()
    {
        if (Year > 0)
            navigationService.NavigateToYearRecap(Year);
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        IsVisible = false;

        if (_currentKey.Length == 0)
            return;

        appOptions.RecapBannerDismissedKey = _currentKey;

        try
        {
            await settingsFile.SaveAsync(appOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to save the closed recap banner.");
        }
    }

    private static string BuildKey(int year, bool isFinal)
        => string.Create(CultureInfo.InvariantCulture, $"{year}-{(isFinal ? "final" : "preview")}");
}