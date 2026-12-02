using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Rok.Commons;

/// <summary>
/// Heart glyph showing a favorite state: an outline when off, a filled heart when on.
/// The pop animation only plays for a change the user asked for (see <see cref="ArmTransition"/>),
/// so recycled list items, track changes and page loads switch state silently.
/// </summary>
public sealed partial class FavoriteHeart : UserControl
{
    private const long ArmWindowMilliseconds = 1500;

    public static readonly DependencyProperty IsFavoriteProperty =
        DependencyProperty.Register(nameof(IsFavorite), typeof(bool), typeof(FavoriteHeart), new PropertyMetadata(false, OnIsFavoriteChanged));

    public static readonly DependencyProperty InactiveBrushProperty =
        DependencyProperty.Register(nameof(InactiveBrush), typeof(Brush), typeof(FavoriteHeart), new PropertyMetadata(null, OnInactiveBrushChanged));

    public static readonly DependencyProperty TriggerButtonProperty =
        DependencyProperty.Register(nameof(TriggerButton), typeof(ButtonBase), typeof(FavoriteHeart), new PropertyMetadata(null, OnTriggerButtonChanged));

    private long _armedUntil;

    public FavoriteHeart()
    {
        InitializeComponent();

        Loaded += FavoriteHeart_Loaded;
        Unloaded += FavoriteHeart_Unloaded;
    }

    /// <summary>
    /// Gets or sets whether the heart is shown as a favorite (filled).
    /// </summary>
    public bool IsFavorite
    {
        get => (bool)GetValue(IsFavoriteProperty);
        set => SetValue(IsFavoriteProperty, value);
    }

    /// <summary>
    /// Gets or sets the outline brush, for hosts whose background does not follow the theme (cover overlays).
    /// </summary>
    public Brush? InactiveBrush
    {
        get => (Brush?)GetValue(InactiveBrushProperty);
        set => SetValue(InactiveBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets the button whose click arms the pop animation, when the heart sits inside a regular button.
    /// </summary>
    public ButtonBase? TriggerButton
    {
        get => (ButtonBase?)GetValue(TriggerButtonProperty);
        set => SetValue(TriggerButtonProperty, value);
    }

    /// <summary>
    /// Marks the next favorite change as requested by the user, so it plays the pop animation.
    /// </summary>
    public void ArmTransition()
    {
        _armedUntil = Environment.TickCount64 + ArmWindowMilliseconds;
    }

    private static void OnIsFavoriteChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        FavoriteHeart heart = (FavoriteHeart)d;
        bool animate = heart.IsLoaded && Environment.TickCount64 <= heart._armedUntil;
        heart._armedUntil = 0;
        heart.ApplyState(animate);
    }

    private static void OnInactiveBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        FavoriteHeart heart = (FavoriteHeart)d;

        if (e.NewValue is Brush brush)
        {
            heart.outline.Fill = brush;
            return;
        }

        heart.outline.Fill = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["FavoriteInactiveBrush"];
    }

    private static void OnTriggerButtonChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        FavoriteHeart heart = (FavoriteHeart)d;

        if (e.OldValue is ButtonBase oldButton)
        {
            oldButton.Click -= heart.TriggerButton_Click;
        }

        if (e.NewValue is ButtonBase newButton && heart.IsLoaded)
        {
            newButton.Click += heart.TriggerButton_Click;
        }
    }

    private void TriggerButton_Click(object sender, RoutedEventArgs e)
    {
        ArmTransition();
    }

    private void ApplyState(bool animate)
    {
        VisualStateManager.GoToState(this, IsFavorite ? "Favorite" : "NotFavorite", animate);
    }

    private void FavoriteHeart_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyState(false);

        if (TriggerButton is not null)
        {
            TriggerButton.Click -= TriggerButton_Click;
            TriggerButton.Click += TriggerButton_Click;
        }
    }

    private void FavoriteHeart_Unloaded(object sender, RoutedEventArgs e)
    {
        _armedUntil = 0;

        if (TriggerButton is not null)
        {
            TriggerButton.Click -= TriggerButton_Click;
        }
    }
}