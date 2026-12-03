using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;
using Windows.ApplicationModel.DataTransfer;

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

    /// <summary>Loads a saved picture for a card, bypassing the image cache so a replaced file shows its new content.</summary>
    /// <param name="path">The path of the picture file.</param>
    /// <param name="version">Changes each time the file is replaced; only there to make the binding reload.</param>
    /// <returns>The picture, or <see langword="null"/> when there is none.</returns>
    public static ImageSource? LoadPicture(string? path, int version)
    {
        _ = version;

        if (string.IsNullOrEmpty(path))
            return null;

        return new BitmapImage
        {
            CreateOptions = BitmapCreateOptions.IgnoreImageCache,
            DecodePixelWidth = 400,
            UriSource = new Uri(path, UriKind.Absolute)
        };
    }

    private void PictureCard_DragOver(object sender, DragEventArgs e)
    {
        if (DroppedPictureReader.CanRead(e.DataView))
            e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private async void PictureCard_Drop(object sender, DragEventArgs e)
    {
        try
        {
            DroppedPicture? picture;
            DragOperationDeferral deferral = e.GetDeferral();

            try
            {
                _logger.LogInformation("Picture dropped with formats {Formats}", string.Join(", ", e.DataView.AvailableFormats));

                picture = await DroppedPictureReader.ReadAsync(e.DataView);
            }
            finally
            {
                deferral.Complete();
            }

            object? card = (sender as FrameworkElement)?.DataContext;

            if (picture is null)
            {
                _logger.LogWarning("No picture found in the dropped data");
                (card as PictureCardItem)?.ReportNothingDropped();

                return;
            }

            switch (card)
            {
                case MissingCoverItem cover:
                    await cover.DropPictureCommand.ExecuteAsync(picture);
                    break;

                case ArtistWithoutPhotoItem artist:
                    await artist.DropPictureCommand.ExecuteAsync(picture);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read the dropped picture");
        }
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