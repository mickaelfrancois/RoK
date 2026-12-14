using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace Rok.Commons;

/// <summary>
/// Startup splash: plays the signature animation most of the time, rarely a variant,
/// and a plain fade when Windows animations are turned off.
/// </summary>
public sealed partial class SplashScreenControl : UserControl
{
    private Storyboard? _storyboard;

    /// <summary>
    /// Raised once the animation has finished playing.
    /// </summary>
    public event EventHandler? Completed;

    public SplashScreenControl()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Starts the splash animation.
    /// </summary>
    public void Start()
    {
        if (_storyboard is not null)
            return;

        _storyboard = SelectStoryboard();
        _storyboard.Completed += Storyboard_Completed;
        _storyboard.Begin();
    }

    private Storyboard SelectStoryboard()
    {
#if DEBUG
        if (NextDebugPreview() is { } preview)
            return preview;
#endif

        if (!new UISettings().AnimationsEnabled)
            return FadeStoryboard;

        return SplashAnimationPicker.Pick(Random.Shared.NextDouble) switch
        {
            SplashAnimation.EqualizerSlam => EqualizerSlamStoryboard,
            SplashAnimation.Shockwave => ShockwaveStoryboard,
            SplashAnimation.VolumeRamp => VolumeRampStoryboard,
            _ => BeatDropStoryboard
        };
    }

#if DEBUG
    private const string DebugPreviewIndexKey = "Debug.SplashPreviewIndex";

    /// <summary>
    /// Debug builds play every animation in turn, one per launch, so each one can be reviewed.
    /// </summary>
    private Storyboard NextDebugPreview()
    {
        Storyboard[] storyboards = [BeatDropStoryboard, EqualizerSlamStoryboard, ShockwaveStoryboard, VolumeRampStoryboard, FadeStoryboard];
        Windows.Foundation.Collections.IPropertySet values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
        int index = (values[DebugPreviewIndexKey] as int? ?? 0) % storyboards.Length;
        values[DebugPreviewIndexKey] = index + 1;

        System.Diagnostics.Debug.WriteLine($"Splash preview {index + 1}/{storyboards.Length}");

        return storyboards[index];
    }
#endif

    private void Storyboard_Completed(object? sender, object e)
    {
        if (_storyboard is not null)
            _storyboard.Completed -= Storyboard_Completed;

        Completed?.Invoke(this, EventArgs.Empty);
    }
}