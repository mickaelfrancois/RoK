using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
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
    private bool _isGenericBackdropList;
    private Image? _pendingBackdropImage;
    private bool _isBackdropImageAInFront;
    private bool _isBackdropHooked;
    private readonly Stopwatch _sinceLastBackdropChange = new();
    private readonly object _backdropsLock = new();
    private BackdropPicture? _backdropService;
    private readonly ILogger<FullScreenControl> _logger = App.ServiceProvider.GetRequiredService<ILogger<FullScreenControl>>();
    private readonly IHaloTempoProvider _haloTempo = App.ServiceProvider.GetRequiredService<IHaloTempoProvider>();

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

    private const double NormalCoverSize = 220;
    private const double IdleCoverSize = 184;
    private const double NormalTitleFontSize = 34;
    private const double IdleTitleFontSize = 84;
    private const double NormalArtistFontSize = 22;
    private const double IdleArtistFontSize = 44;
    private const double NormalTitleMaxWidth = 900;
    private const double IdleDimOpacity = 0.2;
    private const double PointerMoveThreshold = 4;
    private const float HaloInset = 3;
    private static readonly TimeSpan IdleFadeDuration = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan IdleLayoutDuration = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan IdleGrowDuration = TimeSpan.FromSeconds(0.7);
    private static readonly TimeSpan WakeDuration = TimeSpan.FromSeconds(0.5);

    private readonly DispatcherTimer _idleTimer = new()
    {
        Interval = TimeSpan.FromSeconds(10)
    };

    private readonly PointerEventHandler _pointerMovedHandler;
    private readonly PointerEventHandler _pointerPressedHandler;
    private readonly KeyEventHandler _keyDownHandler;
    private UIElement? _keyInputRoot;
    private bool _isIdleInputHooked;
    private Windows.Foundation.Point? _lastPointerPosition;
    private bool _isIdle;
    private bool _wasFullScreen;
    private Storyboard? _idleFadeStoryboard;
    private Storyboard? _idleLayoutStoryboard;
    private Storyboard? _idleGrowStoryboard;
    private bool _isIdleGrown;

    private SpriteVisual? _haloVisual;
    private DropShadow? _haloShadow;
    private CompositionColorBrush? _haloBrush;
    private TimeSpan _haloHalfPeriod = HaloTempoPolicy.DefaultHalfPeriod;
    private TimeSpan _haloAnimationHalfPeriod = HaloTempoPolicy.DefaultHalfPeriod;
    private long _haloTempoRequestedTrackId;
    private long _haloTempoAppliedTrackId;


    public FullScreenControl()
    {
        InitializeComponent();

        PlayerViewModel = App.ServiceProvider.GetRequiredService<PlayerViewModel>();
        DataContext = PlayerViewModel;

        _progressionTimer.Tick += ProgresionTimer_Tick;
        _idleTimer.Tick += IdleTimer_Tick;

        _pointerMovedHandler = Root_PointerMoved;
        _pointerPressedHandler = Root_PointerPressed;
        _keyDownHandler = Root_KeyDown;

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
        SyncIdleWithFullScreen();
    }


    private void RotateBackdropIfDue()
    {
        if (!PlayerViewModel.IsFullScreen)
            return;

        int backdropCount;
        bool isGenericBackdropList;
        string? backdropsArtistName;

        lock (_backdropsLock)
        {
            backdropCount = _backdrops.Count;
            isGenericBackdropList = _isGenericBackdropList;
            backdropsArtistName = _backdropsArtistName;
        }

        int rotatableCount = isGenericBackdropList ? Math.Max(backdropCount, 2) : backdropCount;
        TimeSpan remaining = PlayerViewModel.DurationTotal - PlayerViewModel.ListenDuration;

        if (!BackdropRotationPolicy.ShouldRotate(rotatableCount, remaining, _sinceLastBackdropChange.Elapsed))
            return;

        if (!isGenericBackdropList || string.IsNullOrEmpty(backdropsArtistName))
        {
            ShowNextBackdrop();
            return;
        }

        CancellationToken ct;
        lock (_trackChangeLock)
        {
            _trackChangeCts ??= new CancellationTokenSource();
            ct = _trackChangeCts.Token;
        }

        _sinceLastBackdropChange.Restart();
        _ = LoadBackdropsForCurrentArtistAsync(backdropsArtistName, ct);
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

        _ = RefreshHaloTempoAsync(newTrack.Id, ct);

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

            if (_isIdle)
                UpdateHaloColor();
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

        if (!_isBackdropHooked)
        {
            BackdropContainer.SizeChanged += BackdropContainer_SizeChanged;
            BackdropImageA.ImageOpened += BackdropImage_ImageOpened;
            BackdropImageB.ImageOpened += BackdropImage_ImageOpened;
            BackdropImageA.ImageFailed += BackdropImage_ImageFailed;
            BackdropImageB.ImageFailed += BackdropImage_ImageFailed;
            _isBackdropHooked = true;
        }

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

        HookIdleInput();

        if (PlayerViewModel.CurrentTrack == null)
            return;

        CancellationToken ct;
        lock (_trackChangeLock)
        {
            _trackChangeCts ??= new CancellationTokenSource();
            ct = _trackChangeCts.Token;
        }

        if (PlayerViewModel.CurrentTrack.Track.Id != _haloTempoAppliedTrackId)
            _ = RefreshHaloTempoAsync(PlayerViewModel.CurrentTrack.Track.Id, ct);

        if (_currentBackdropPath != null)
            return;

        _ = LoadBackdropsForCurrentArtistAsync(PlayerViewModel.CurrentTrack.Track.ArtistName, ct);
    }


    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _progressionTimer.Stop();
        UnhookIdleInput();
        ResetIdleState();
        DisposeHalo();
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
        _isBackdropHooked = false;

        lock (_trackChangeLock)
        {
            _trackChangeCts?.Cancel();
            _trackChangeCts?.Dispose();
            _trackChangeCts = null;
        }

        _haloTempoAppliedTrackId = 0;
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

            (List<string> newBackdrops, bool isGeneric) = await Task.Run(() =>
            {
                List<string> artistBackdrops = backdropService.GetBackdrops(artistName);

                return artistBackdrops.Count > 0 ? (artistBackdrops, false) : (backdropService.GetGenericBackdrops(), true);
            }, ct);

            if (ct.IsCancellationRequested)
                return;

            lock (_backdropsLock)
            {
                _backdrops = newBackdrops;
                _backdropsArtistName = artistName;
                _isGenericBackdropList = isGeneric;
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


    private void HookIdleInput()
    {
        if (_isIdleInputHooked)
            return;

        AddHandler(PointerMovedEvent, _pointerMovedHandler, true);
        AddHandler(PointerPressedEvent, _pointerPressedHandler, true);

        _keyInputRoot = XamlRoot?.Content ?? this;
        _keyInputRoot.AddHandler(KeyDownEvent, _keyDownHandler, true);

        CoverHaloHost.SizeChanged += CoverHaloHost_SizeChanged;
        _isIdleInputHooked = true;
    }


    private void UnhookIdleInput()
    {
        _idleTimer.Stop();
        _wasFullScreen = false;
        _lastPointerPosition = null;

        if (!_isIdleInputHooked)
            return;

        RemoveHandler(PointerMovedEvent, _pointerMovedHandler);
        RemoveHandler(PointerPressedEvent, _pointerPressedHandler);
        _keyInputRoot?.RemoveHandler(KeyDownEvent, _keyDownHandler);
        _keyInputRoot = null;

        CoverHaloHost.SizeChanged -= CoverHaloHost_SizeChanged;
        _isIdleInputHooked = false;
    }


    private void SyncIdleWithFullScreen()
    {
        bool isFullScreen = PlayerViewModel.IsFullScreen;

        if (isFullScreen == _wasFullScreen)
        {
            if (_isIdle)
                UpdateHaloColor();

            return;
        }

        _wasFullScreen = isFullScreen;

        if (isFullScreen)
        {
            RestartIdleTimer();
            return;
        }

        _idleTimer.Stop();
        ResetIdleState();
    }


    private void Root_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        Windows.Foundation.Point position = e.GetCurrentPoint(this).Position;

        if (_lastPointerPosition is Windows.Foundation.Point last
            && Math.Abs(position.X - last.X) < PointerMoveThreshold
            && Math.Abs(position.Y - last.Y) < PointerMoveThreshold)
        {
            return;
        }

        _lastPointerPosition = position;
        RegisterUserActivity();
    }


    private void Root_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        RegisterUserActivity();
    }


    private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        RegisterUserActivity();
    }


    private void RegisterUserActivity()
    {
        if (!PlayerViewModel.IsFullScreen)
            return;

        ExitIdle();
        RestartIdleTimer();
    }


    private void RestartIdleTimer()
    {
        _idleTimer.Stop();

        if (PlayerViewModel.IsFullScreen)
            _idleTimer.Start();
    }


    private void IdleTimer_Tick(object? sender, object? e)
    {
        _idleTimer.Stop();

        if (!PlayerViewModel.IsFullScreen)
            return;

        EnterIdle();
    }


    private void EnterIdle()
    {
        if (_isIdle)
            return;

        _isIdle = true;
        TransportRow.IsHitTestVisible = false;

        double headerFrom = HeaderPanel.Opacity;
        double transportFrom = TransportRow.Opacity;
        double scoreFrom = score.Opacity;
        double dimFrom = IdleDimOverlay.Opacity;
        double coverFrom = cover.ActualWidth > 0 ? cover.ActualWidth : NormalCoverSize;

        StopIdleStoryboards();

        HeaderPanel.Opacity = 0;
        HeaderPanel.IsHitTestVisible = false;
        TransportRow.Opacity = 0;
        score.Opacity = 0;
        score.IsHitTestVisible = false;
        IdleDimOverlay.Opacity = IdleDimOpacity;
        cover.Width = IdleCoverSize;
        cover.Height = IdleCoverSize;

        Storyboard fade = new();
        fade.Children.Add(CreateIdleAnimation(HeaderPanel, "Opacity", headerFrom, 0, IdleFadeDuration));
        fade.Children.Add(CreateIdleAnimation(TransportRow, "Opacity", transportFrom, 0, IdleFadeDuration));
        fade.Children.Add(CreateIdleAnimation(score, "Opacity", scoreFrom, 0, IdleFadeDuration));
        fade.Completed += IdleFadeStoryboard_Completed;

        Storyboard layout = new();
        layout.Children.Add(CreateIdleAnimation(IdleDimOverlay, "Opacity", dimFrom, IdleDimOpacity, IdleLayoutDuration));
        layout.Children.Add(CreateIdleAnimation(cover, "Width", coverFrom, IdleCoverSize, IdleLayoutDuration, true));
        layout.Children.Add(CreateIdleAnimation(cover, "Height", coverFrom, IdleCoverSize, IdleLayoutDuration, true));

        _idleFadeStoryboard = fade;
        _idleLayoutStoryboard = layout;

        fade.Begin();
        layout.Begin();
    }


    private void IdleFadeStoryboard_Completed(object? sender, object? e)
    {
        if (!_isIdle || !ReferenceEquals(sender, _idleFadeStoryboard))
            return;

        FlipSnapshot titleFrom = CaptureFlip(title);
        FlipSnapshot artistFrom = CaptureFlip(artist);

        _idleGrowStoryboard?.Stop();

        TransportRow.Visibility = Visibility.Collapsed;
        score.Visibility = Visibility.Collapsed;
        title.FontSize = IdleTitleFontSize;
        artist.FontSize = IdleArtistFontSize;
        title.MaxWidth = Math.Max(NormalTitleMaxWidth, TrackInfoPanel.ActualWidth);

        UpdateLayout();

        Storyboard grow = new();
        AddFlipAnimations(grow, title, titleTransform, titleFrom, IdleGrowDuration);
        AddFlipAnimations(grow, artist, artistTransform, artistFrom, IdleGrowDuration);

        _idleGrowStoryboard = grow;
        grow.Begin();

        _isIdleGrown = true;
        StartHalo();
    }


    private void ExitIdle()
    {
        if (!_isIdle)
            return;

        _isIdle = false;

        double headerFrom = HeaderPanel.Opacity;
        double transportFrom = TransportRow.Visibility == Visibility.Visible ? TransportRow.Opacity : 0;
        double scoreFrom = score.Visibility == Visibility.Visible ? score.Opacity : 0;
        double dimFrom = IdleDimOverlay.Opacity;
        double coverFrom = cover.ActualWidth > 0 ? cover.ActualWidth : IdleCoverSize;
        FlipSnapshot titleFrom = CaptureFlip(title);
        FlipSnapshot artistFrom = CaptureFlip(artist);

        StopIdleStoryboards();
        ApplyNormalLayout();
        UpdateLayout();

        Storyboard wake = new();
        wake.Children.Add(CreateIdleAnimation(HeaderPanel, "Opacity", headerFrom, 1, WakeDuration));
        wake.Children.Add(CreateIdleAnimation(TransportRow, "Opacity", transportFrom, 1, WakeDuration));
        wake.Children.Add(CreateIdleAnimation(score, "Opacity", scoreFrom, 1, WakeDuration));
        wake.Children.Add(CreateIdleAnimation(IdleDimOverlay, "Opacity", dimFrom, 0, WakeDuration));
        wake.Children.Add(CreateIdleAnimation(cover, "Width", coverFrom, NormalCoverSize, WakeDuration, true));
        wake.Children.Add(CreateIdleAnimation(cover, "Height", coverFrom, NormalCoverSize, WakeDuration, true));
        AddFlipAnimations(wake, title, titleTransform, titleFrom, WakeDuration);
        AddFlipAnimations(wake, artist, artistTransform, artistFrom, WakeDuration);

        _idleGrowStoryboard = wake;
        wake.Begin();

        StopHalo(true);
    }


    private void ResetIdleState()
    {
        _isIdle = false;

        StopIdleStoryboards();
        ApplyNormalLayout();
        StopHalo(false);
    }


    private void ApplyNormalLayout()
    {
        HeaderPanel.Opacity = 1;
        HeaderPanel.IsHitTestVisible = true;
        TransportRow.Visibility = Visibility.Visible;
        TransportRow.Opacity = 1;
        TransportRow.IsHitTestVisible = true;
        score.Visibility = Visibility.Visible;
        score.Opacity = 1;
        score.IsHitTestVisible = true;
        IdleDimOverlay.Opacity = 0;
        cover.Width = NormalCoverSize;
        cover.Height = NormalCoverSize;
        title.FontSize = NormalTitleFontSize;
        title.MaxWidth = NormalTitleMaxWidth;
        artist.FontSize = NormalArtistFontSize;
    }


    private void StopIdleStoryboards()
    {
        _isIdleGrown = false;

        if (_idleFadeStoryboard != null)
        {
            _idleFadeStoryboard.Completed -= IdleFadeStoryboard_Completed;
            _idleFadeStoryboard.Stop();
            _idleFadeStoryboard = null;
        }

        _idleLayoutStoryboard?.Stop();
        _idleLayoutStoryboard = null;

        _idleGrowStoryboard?.Stop();
        _idleGrowStoryboard = null;
    }


    private FlipSnapshot CaptureFlip(FrameworkElement element)
    {
        Windows.Foundation.Point bottomLeft = element.TransformToVisual(NowPlayingPanel).TransformPoint(new Windows.Foundation.Point(0, element.ActualHeight));
        double scale = element.RenderTransform is CompositeTransform transform ? transform.ScaleY : 1;

        return new FlipSnapshot(bottomLeft, element.ActualHeight * scale);
    }


    private void AddFlipAnimations(Storyboard storyboard, FrameworkElement element, CompositeTransform transform, FlipSnapshot from, TimeSpan duration)
    {
        FlipSnapshot to = CaptureFlip(element);

        if (to.Height <= 0 || from.Height <= 0)
            return;

        double scaleFrom = from.Height / to.Height;

        storyboard.Children.Add(CreateIdleAnimation(transform, "ScaleX", scaleFrom, 1, duration));
        storyboard.Children.Add(CreateIdleAnimation(transform, "ScaleY", scaleFrom, 1, duration));
        storyboard.Children.Add(CreateIdleAnimation(transform, "TranslateX", from.BottomLeft.X - to.BottomLeft.X, 0, duration));
        storyboard.Children.Add(CreateIdleAnimation(transform, "TranslateY", from.BottomLeft.Y - to.BottomLeft.Y, 0, duration));
    }


    private static DoubleAnimation CreateIdleAnimation(DependencyObject target, string property, double from, double to, TimeSpan duration, bool isDependent = false)
    {
        DoubleAnimation animation = new()
        {
            From = from,
            To = to,
            Duration = new Duration(duration),
            EnableDependentAnimation = isDependent,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };

        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);

        return animation;
    }


    private void StartHalo()
    {
        if (PlayerViewModel.CurrentAlbum == null)
            return;

        EnsureHalo();

        if (_haloVisual == null || _haloShadow == null)
            return;

        Compositor compositor = _haloVisual.Compositor;

        ApplyHaloColor();
        UpdateHaloSize();
        _haloVisual.IsVisible = true;

        ScalarKeyFrameAnimation fadeIn = compositor.CreateScalarKeyFrameAnimation();
        fadeIn.InsertKeyFrame(0f, _haloVisual.Opacity);
        fadeIn.InsertKeyFrame(1f, 1f);
        fadeIn.Duration = TimeSpan.FromSeconds(0.8);
        _haloVisual.StartAnimation("Opacity", fadeIn);

        _haloAnimationHalfPeriod = _haloHalfPeriod;
        _haloShadow.StartAnimation("BlurRadius", CreateBreathingAnimation(compositor, 30f, 56f, _haloHalfPeriod));
        _haloShadow.StartAnimation("Opacity", CreateBreathingAnimation(compositor, 0.85f, 1f, _haloHalfPeriod));
    }


    private async Task RefreshHaloTempoAsync(long trackId, CancellationToken ct)
    {
        try
        {
            _haloTempoRequestedTrackId = trackId;

            TimeSpan halfPeriod = await _haloTempo.GetHalfPeriodAsync(trackId, ct);

            if (ct.IsCancellationRequested || trackId != _haloTempoRequestedTrackId)
                return;

            ApplyHaloTempo(halfPeriod);
            _haloTempoAppliedTrackId = trackId;
        }
        catch (OperationCanceledException)
        {
            // Operation was canceled, no action needed.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while applying halo tempo.");
        }
    }


    private void ApplyHaloTempo(TimeSpan halfPeriod)
    {
        if (halfPeriod == _haloHalfPeriod)
            return;

        if (_haloVisual is { IsVisible: true } && _haloShadow != null)
        {
            float playbackRate = (float)(_haloAnimationHalfPeriod / halfPeriod);

            SetPlaybackRate(_haloShadow.TryGetAnimationController("BlurRadius"), playbackRate);
            SetPlaybackRate(_haloShadow.TryGetAnimationController("Opacity"), playbackRate);
        }

        _haloHalfPeriod = halfPeriod;
    }


    private static void SetPlaybackRate(AnimationController? controller, float playbackRate)
    {
        if (controller == null)
            return;

        controller.PlaybackRate = playbackRate;
        controller.Dispose();
    }


    private static ScalarKeyFrameAnimation CreateBreathingAnimation(Compositor compositor, float from, float to, TimeSpan halfPeriod)
    {
        ScalarKeyFrameAnimation animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, from);
        animation.InsertKeyFrame(1f, to);
        animation.Duration = halfPeriod;
        animation.Direction = AnimationDirection.Alternate;
        animation.IterationBehavior = AnimationIterationBehavior.Forever;

        return animation;
    }


    private void StopHalo(bool isAnimated)
    {
        if (_haloVisual == null || _haloShadow == null)
            return;

        if (!isAnimated || !_haloVisual.IsVisible)
        {
            HideHalo();
            return;
        }

        Compositor compositor = _haloVisual.Compositor;

        ScalarKeyFrameAnimation fadeOut = compositor.CreateScalarKeyFrameAnimation();
        fadeOut.InsertKeyFrame(1f, 0f);
        fadeOut.Duration = WakeDuration;

        CompositionScopedBatch batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        _haloVisual.StartAnimation("Opacity", fadeOut);
        batch.End();
        batch.Completed += HaloFadeOut_Completed;
    }


    private void HaloFadeOut_Completed(object sender, CompositionBatchCompletedEventArgs args)
    {
        if (sender is CompositionScopedBatch batch)
        {
            batch.Completed -= HaloFadeOut_Completed;
            batch.Dispose();
        }

        if (_isIdle)
            return;

        HideHalo();
    }


    private void HideHalo()
    {
        if (_haloVisual == null || _haloShadow == null)
            return;

        _haloShadow.StopAnimation("BlurRadius");
        _haloShadow.StopAnimation("Opacity");
        _haloVisual.StopAnimation("Opacity");
        _haloVisual.Opacity = 0f;
        _haloVisual.IsVisible = false;
    }


    private void EnsureHalo()
    {
        if (_haloVisual != null)
            return;

        Compositor compositor = ElementCompositionPreview.GetElementVisual(CoverHaloHost).Compositor;

        _haloShadow = compositor.CreateDropShadow();
        _haloShadow.BlurRadius = 30f;
        _haloShadow.Opacity = 0f;

        _haloBrush = compositor.CreateColorBrush(GetHaloColor());

        _haloVisual = compositor.CreateSpriteVisual();
        _haloVisual.Brush = _haloBrush;
        _haloVisual.Shadow = _haloShadow;
        _haloVisual.Opacity = 0f;
        _haloVisual.IsVisible = false;
        _haloVisual.Offset = new Vector3(HaloInset, HaloInset, 0);

        ElementCompositionPreview.SetElementChildVisual(CoverHaloHost, _haloVisual);
    }


    private void DisposeHalo()
    {
        if (_haloVisual == null)
            return;

        HideHalo();
        ElementCompositionPreview.SetElementChildVisual(CoverHaloHost, null);

        _haloVisual.Dispose();
        _haloShadow?.Dispose();
        _haloBrush?.Dispose();

        _haloVisual = null;
        _haloShadow = null;
        _haloBrush = null;
    }


    private void UpdateHaloColor()
    {
        bool isHaloHidden = _haloVisual == null || !_haloVisual.IsVisible;

        if (_isIdle && _isIdleGrown && PlayerViewModel.CurrentAlbum != null && isHaloHidden)
        {
            StartHalo();
            return;
        }

        ApplyHaloColor();
    }


    private void ApplyHaloColor()
    {
        if (_haloShadow == null || _haloBrush == null || _haloVisual == null)
            return;

        if (PlayerViewModel.CurrentAlbum == null)
        {
            HideHalo();
            return;
        }

        Windows.UI.Color color = GetHaloColor();
        _haloShadow.Color = color;
        _haloBrush.Color = color;
    }


    private Windows.UI.Color GetHaloColor()
    {
        Windows.UI.Color color = PlayerViewModel.CurrentAlbum?.DominantColor ?? default;

        if (color.A != 0)
            return SpotlightColor.FromDominant(color);

        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("SystemAccentColor", out object? accent) && accent is Windows.UI.Color accentColor)
            return accentColor;

        return Microsoft.UI.Colors.White;
    }


    private void CoverHaloHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateHaloSize();
    }


    private void UpdateHaloSize()
    {
        if (_haloVisual == null)
            return;

        float width = (float)Math.Max(0, CoverHaloHost.ActualWidth - (2 * HaloInset));
        float height = (float)Math.Max(0, CoverHaloHost.ActualHeight - (2 * HaloInset));
        _haloVisual.Size = new Vector2(width, height);
    }


    private readonly record struct FlipSnapshot(Windows.Foundation.Point BottomLeft, double Height);
}