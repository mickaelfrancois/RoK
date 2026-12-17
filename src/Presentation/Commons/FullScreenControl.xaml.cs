using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Rok.Infrastructure.Files;
using Rok.Services;
using Rok.ViewModels.Player;

namespace Rok.Commons;

public sealed partial class FullScreenControl : UserControl
{
    public PlayerViewModel PlayerViewModel { get; set; }

    private int _trackAnimationIndex = 1;
    private readonly int _maxTrackAnimation = 3;

    private Storyboard? _kenBurnsStoryboard;
    private Storyboard? _coverEntrance;
    private Storyboard? _crossfadeStoryboard;
    private List<string> _backdrops = new();
    private int _currentBackdropIndex = -1;
    private string? _currentBackdropPath;
    private string? _backdropsArtistName;
    private Image? _pendingBackdropImage;
    private bool _isBackdropImageAInFront;
    private readonly Stopwatch _sinceLastBackdropChange = new();
    private readonly object _backdropsLock = new();
    private BackdropPicture? _backdropService;
    private readonly ILogger<FullScreenControl> _logger = App.ServiceProvider.GetRequiredService<ILogger<FullScreenControl>>();

    private const double KenBurnsMaxScale = 1.12;
    private const double LyricSlideOffset = 113;
    private Storyboard? _lyricStoryboard;
    private int _displayedLyricIndex = -1;
    private bool _isLyricsHooked;

    private readonly object _trackChangeLock = new();
    private CancellationTokenSource? _trackChangeCts;

    private readonly DispatcherTimer _progressionTimer = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };


    public FullScreenControl()
    {
        InitializeComponent();

        PlayerViewModel = App.ServiceProvider.GetRequiredService<PlayerViewModel>();
        DataContext = PlayerViewModel;

        _progressionTimer.Tick += ProgresionTimer_Tick;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }


    private void ListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ListBox? list = sender as ListBox;

        if (list != null && e.AddedItems.Count > 0)
            list.ScrollIntoView(e.AddedItems[0]);
    }

    public Visibility GetSynchronizedLyricsVisibility(bool lyricsExist, bool isSynchronized, bool? isLyricsToggleChecked)
    {
        return lyricsExist && isSynchronized && isLyricsToggleChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }


    public Visibility GetPlainLyricsVisibility(bool lyricsExist, bool isSynchronized, bool? isLyricsToggleChecked)
    {
        return lyricsExist && !isSynchronized && isLyricsToggleChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }


    private void Slider_ManipulationStarted(object sender, Microsoft.UI.Xaml.Input.ManipulationStartedRoutedEventArgs e)
    {
        if (_progressionTimer.IsEnabled)
            _progressionTimer.Stop();
    }


    private void Slider_PointerCaptureLost(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        Slider slider = (Slider)sender;

        slider.Tag = slider.Value;

        PlayerViewModel.SetPosition(slider.Value);

        _progressionTimer.Start();
    }


    private void ProgresionTimer_Tick(object? sender, object? e)
    {
        progressSlider.Tag = progressSlider.Value = PlayerViewModel.ListenDuration.TotalSeconds;

        RotateBackdropIfDue();
    }


    private void RotateBackdropIfDue()
    {
        if (!PlayerViewModel.IsFullScreen)
            return;

        int backdropCount;

        lock (_backdropsLock)
        {
            backdropCount = _backdrops.Count;
        }

        TimeSpan remaining = PlayerViewModel.DurationTotal - PlayerViewModel.ListenDuration;

        if (!BackdropRotationPolicy.ShouldRotate(backdropCount, remaining, _sinceLastBackdropChange.Elapsed))
            return;

        ShowNextBackdrop();
    }


    public async Task TrackChangedAsync(TrackDto? newTrack, TrackDto? previousTrack)
    {
        if (newTrack == null)
            return;

        _logger.LogDebug("Track changed - updating full screen view.");

        CancellationToken ct;
        lock (_trackChangeLock)
        {
            _trackChangeCts?.Cancel();
            _trackChangeCts?.Dispose();
            _trackChangeCts = new CancellationTokenSource();
            ct = _trackChangeCts.Token;
        }

        try
        {
            _trackAnimationIndex++;

            if (_trackAnimationIndex > _maxTrackAnimation)
                _trackAnimationIndex = 1;

            switch (_trackAnimationIndex)
            {
                case 1:
                    changeTrackAnimation1?.Storyboard.Begin();
                    break;

                case 2:
                    changeTrackAnimation2?.Storyboard.Begin();
                    break;

                case 3:
                    changeTrackAnimation3?.Storyboard.Begin();
                    break;
            }

            if (!string.Equals(newTrack.ArtistName, _backdropsArtistName, StringComparison.Ordinal))
            {
                await LoadBackdropsForCurrentArtistAsync(newTrack.ArtistName, ct);
                if (ct.IsCancellationRequested)
                    return;
            }

            if (newTrack.ArtistId != previousTrack?.ArtistId)
                _coverEntrance?.Begin();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while handling track change.");
        }
    }


    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _kenBurnsStoryboard = (Storyboard)Resources["KenBurnsAnimation"];
        _coverEntrance = (Storyboard)Resources["CoverEntranceAnimation"];

        _backdropService = App.ServiceProvider.GetRequiredService<BackdropPicture>();

        BackdropContainer.SizeChanged += BackdropContainer_SizeChanged;
        BackdropImageA.ImageOpened += BackdropImage_ImageOpened;
        BackdropImageB.ImageOpened += BackdropImage_ImageOpened;
        BackdropImageA.ImageFailed += BackdropImage_ImageFailed;
        BackdropImageB.ImageFailed += BackdropImage_ImageFailed;
        ClipBackdropContainer(BackdropContainer.ActualWidth, BackdropContainer.ActualHeight);

        _kenBurnsStoryboard?.Begin();
        _coverEntrance?.Begin();

        _progressionTimer.Start();

        if (!_isLyricsHooked)
        {
            PlayerViewModel.PropertyChanged += PlayerViewModel_PropertyChanged;
            _isLyricsHooked = true;
        }

        _displayedLyricIndex = PlayerViewModel.CurrentLyricIndex;

        if (_currentBackdropPath != null || PlayerViewModel.CurrentTrack == null)
            return;

        CancellationToken ct;
        lock (_trackChangeLock)
        {
            _trackChangeCts ??= new CancellationTokenSource();
            ct = _trackChangeCts.Token;
        }

        _ = LoadBackdropsForCurrentArtistAsync(PlayerViewModel.CurrentTrack.Track.ArtistName, ct);
    }


    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _progressionTimer.Stop();
        _kenBurnsStoryboard?.Stop();
        _coverEntrance?.Stop();
        _crossfadeStoryboard?.Stop();
        _crossfadeStoryboard = null;

        if (_pendingBackdropImage != null)
        {
            _pendingBackdropImage = null;
            _currentBackdropPath = null;
        }

        if (_isLyricsHooked)
        {
            PlayerViewModel.PropertyChanged -= PlayerViewModel_PropertyChanged;
            _isLyricsHooked = false;
        }

        _lyricStoryboard?.Stop();
        _lyricStoryboard = null;

        BackdropContainer.SizeChanged -= BackdropContainer_SizeChanged;
        BackdropImageA.ImageOpened -= BackdropImage_ImageOpened;
        BackdropImageB.ImageOpened -= BackdropImage_ImageOpened;
        BackdropImageA.ImageFailed -= BackdropImage_ImageFailed;
        BackdropImageB.ImageFailed -= BackdropImage_ImageFailed;

        lock (_trackChangeLock)
        {
            _trackChangeCts?.Cancel();
            _trackChangeCts?.Dispose();
            _trackChangeCts = null;
        }
    }


    private void PlayerViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlayerViewModel.CurrentLyricIndex))
            return;

        if (DispatcherQueue.HasThreadAccess)
        {
            AnimateLyricChange();
            return;
        }

        DispatcherQueue.TryEnqueue(AnimateLyricChange);
    }


    private void AnimateLyricChange()
    {
        if (!_isLyricsHooked)
            return;

        int newIndex = PlayerViewModel.CurrentLyricIndex;
        bool isNextLine = newIndex == _displayedLyricIndex + 1 && _displayedLyricIndex >= 0;
        _displayedLyricIndex = newIndex;

        _lyricStoryboard?.Stop();

        Storyboard storyboard = new();

        if (isNextLine)
        {
            DoubleAnimation slide = new()
            {
                From = LyricSlideOffset,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(450),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(slide, SyncedLyricsTranslate);
            Storyboard.SetTargetProperty(slide, "Y");
            storyboard.Children.Add(slide);
        }
        else
        {
            SyncedLyricsTranslate.Y = 0;
        }

        DoubleAnimation fade = new()
        {
            From = 0.6,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(isNextLine ? 450 : 200),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(fade, CurrentLyricText);
        Storyboard.SetTargetProperty(fade, "Opacity");
        storyboard.Children.Add(fade);

        _lyricStoryboard = storyboard;
        storyboard.Begin();
    }


    private async Task LoadBackdropsForCurrentArtistAsync(string artistName, CancellationToken ct = default)
    {
        try
        {
            BackdropPicture? backdropService = _backdropService;

            if (string.IsNullOrEmpty(artistName) || backdropService == null || ct.IsCancellationRequested)
                return;

            List<string> newBackdrops = await Task.Run(() =>
            {
                List<string> artistBackdrops = backdropService.GetBackdrops(artistName);

                return artistBackdrops.Count > 0 ? artistBackdrops : backdropService.GetGenericBackdrops();
            }, ct);

            if (ct.IsCancellationRequested)
                return;

            lock (_backdropsLock)
            {
                _backdrops = newBackdrops;
                _backdropsArtistName = artistName;
                _currentBackdropIndex = _currentBackdropPath == null ? -1 : newBackdrops.IndexOf(_currentBackdropPath);
            }

            ShowNextBackdrop();
        }
        catch (OperationCanceledException)
        {
            // Operation was canceled, no action needed.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading backdrops for artist.");
        }
    }


    private void ShowNextBackdrop()
    {
        string backdropPath;

        lock (_backdropsLock)
        {
            int count = _backdrops.Count;

            if (count == 0)
                return;

            bool isBackdropShown = _currentBackdropIndex >= 0 && _currentBackdropIndex < count;
            int roll = isBackdropShown && count >= 2 ? Random.Shared.Next(count - 1) : Random.Shared.Next(count);

            _currentBackdropIndex = BackdropRotationPolicy.PickNextIndex(count, _currentBackdropIndex, roll);
            backdropPath = _backdrops[_currentBackdropIndex];
        }

        _sinceLastBackdropChange.Restart();

        if (backdropPath == _currentBackdropPath)
            return;

        try
        {
            Image hiddenImage = _isBackdropImageAInFront ? BackdropImageB : BackdropImageA;

            double width = ActualWidth * (XamlRoot?.RasterizationScale ?? 1) * KenBurnsMaxScale;
            int decodeWidth = width > 0 ? (int)width : 1920;

            _currentBackdropPath = backdropPath;
            _pendingBackdropImage = hiddenImage;
            hiddenImage.Source = new BitmapImage
            {
                DecodePixelWidth = decodeWidth,
                UriSource = new Uri(backdropPath, UriKind.Absolute)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing next backdrop.");
        }
    }


    private void BackdropImage_ImageOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not Image incoming || incoming != _pendingBackdropImage)
            return;

        _pendingBackdropImage = null;

        Image outgoing = incoming == BackdropImageA ? BackdropImageB : BackdropImageA;

        double incomingFrom = incoming.Opacity;
        double outgoingFrom = outgoing.Opacity;

        _crossfadeStoryboard?.Stop();

        incoming.Opacity = 1;
        outgoing.Opacity = 0;

        Storyboard crossfade = new();
        crossfade.Children.Add(CreateOpacityAnimation(incoming, incomingFrom, 1));
        crossfade.Children.Add(CreateOpacityAnimation(outgoing, outgoingFrom, 0));

        _crossfadeStoryboard = crossfade;
        _isBackdropImageAInFront = incoming == BackdropImageA;

        crossfade.Begin();
    }


    private void BackdropImage_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (ReferenceEquals(sender, _pendingBackdropImage))
        {
            _pendingBackdropImage = null;
            _currentBackdropPath = null;

            lock (_backdropsLock)
            {
                _currentBackdropIndex = -1;
            }
        }

        _logger.LogWarning("Backdrop image failed to open: {Error}", e.ErrorMessage);
    }


    private static DoubleAnimation CreateOpacityAnimation(Image target, double from, double to)
    {
        DoubleAnimation animation = new()
        {
            From = from,
            To = to,
            Duration = new Duration(TimeSpan.FromSeconds(1.2))
        };

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, "Opacity");

        return animation;
    }


    private void BackdropContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ClipBackdropContainer(e.NewSize.Width, e.NewSize.Height);
    }


    private void ClipBackdropContainer(double width, double height)
    {
        BackdropContainer.Clip = new RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(0, 0, width, height)
        };
    }
}