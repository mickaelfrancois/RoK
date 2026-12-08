using CommunityToolkit.Mvvm.ComponentModel;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;

namespace Rok.ViewModels.Recap;

/// <summary>
/// Drives the dot of the Insights menu item: shown while the highlighted recap (preview in December, final in January)
/// is available and not opened yet. Opening the preview hides it until the final recap comes out.
/// </summary>
public partial class RecapNavBadgeViewModel(
    IMediator mediator,
    IAppOptions appOptions,
    ISettingsFile settingsFile,
    TimeProvider timeProvider,
    ILogger<RecapNavBadgeViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    /// <summary>Recomputes the badge. Reads the list of available years only, never a full recap.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            RecapHighlightWindow? window = RecapCalendar.GetHighlightWindow(timeProvider.GetLocalNow());

            if (window is null || IsSeen(window))
            {
                IsVisible = false;
                return;
            }

            Result<IReadOnlyList<RecapYearDto>> result = await mediator.Send(new GetRecapYearsRequest());

            // The recap may have been opened while the years were loading.
            IsVisible = !IsSeen(window) && result.IsSuccess && result.Value.Any(y => y.Year == window.Year && y.IsFinal == window.IsFinal);
        }
        catch (Exception ex)
        {
            IsVisible = false;
            logger.LogWarning(ex, "Unable to refresh the recap badge of the Insights menu.");
        }
    }

    /// <summary>Hides the badge for good when the opened recap is the highlighted one. Any other recap leaves it unchanged.</summary>
    /// <param name="year">The year of the opened recap.</param>
    /// <param name="isFinal">True when the opened recap is final.</param>
    public async Task MarkSeenAsync(int year, bool isFinal)
    {
        RecapHighlightWindow? window = RecapCalendar.GetHighlightWindow(timeProvider.GetLocalNow());

        if (window is null)
        {
            IsVisible = false;
            return;
        }

        if (window.Year != year || window.IsFinal != isFinal)
            return;

        IsVisible = false;

        if (IsSeen(window))
            return;

        appOptions.RecapNavBadgeSeenKey = window.Key;

        try
        {
            await settingsFile.SaveAsync(appOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to save the seen recap badge.");
        }
    }

    private bool IsSeen(RecapHighlightWindow window) => string.Equals(appOptions.RecapNavBadgeSeenKey, window.Key, StringComparison.Ordinal);
}