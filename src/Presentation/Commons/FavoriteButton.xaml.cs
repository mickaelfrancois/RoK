using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Rok.Commons;

/// <summary>
/// Compact heart button that toggles a favorite, with hover/press scaling and a pop when the user adds a favorite.
/// </summary>
public sealed partial class FavoriteButton : UserControl, IDisposable
{
    public static readonly DependencyProperty IsFavoriteProperty =
        DependencyProperty.Register(nameof(IsFavorite), typeof(bool), typeof(FavoriteButton), new PropertyMetadata(false));

    public static readonly DependencyProperty InactiveBrushProperty =
        DependencyProperty.Register(nameof(InactiveBrush), typeof(Brush), typeof(FavoriteButton), new PropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(FavoriteButton), null);

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(System.Windows.Input.ICommand), typeof(FavoriteButton), null);

    /// <summary>
    /// Gets or sets whether the item is a favorite.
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

    public System.Windows.Input.ICommand Command
    {
        get => (System.Windows.Input.ICommand)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    private bool _pendingExecute;


    public FavoriteButton()
    {
        InitializeComponent();

        Loaded += FavoriteButton_Loaded;
        Unloaded += FavoriteButton_Unloaded;
        heart.PointerEntered += Heart_PointerEntered;
        heart.PointerExited += Heart_PointerExited;
        heart.PointerReleased += Heart_PointerReleased;
        heart.PointerPressed += Heart_PointerPressed;
    }

    private void FavoriteButton_Loaded(object sender, RoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, "Normal", false);
    }

    private void FavoriteButton_Unloaded(object sender, RoutedEventArgs e)
    {
        _pendingExecute = false;
    }


    private void Heart_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, "Pressed", true);
        e.Handled = true;

        if (!_pendingExecute)
        {
            _pendingExecute = true;
            App.MainWindow.DispatcherQueue.TryEnqueue(() =>
            {
                if (!_pendingExecute) return;
                _pendingExecute = false;

                if (Command is { } cmd && cmd.CanExecute(CommandParameter))
                {
                    heart.ArmTransition();
                    cmd.Execute(CommandParameter);
                }

                VisualStateManager.GoToState(this, "PointerOver", false);
            });
        }
    }

    private void Heart_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, "Normal", true);
    }

    private void Heart_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, "Normal", true);
    }

    private void Heart_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, "PointerOver", true);
    }

    public void Dispose()
    {
        Loaded -= FavoriteButton_Loaded;
        Unloaded -= FavoriteButton_Unloaded;
        heart.PointerEntered -= Heart_PointerEntered;
        heart.PointerExited -= Heart_PointerExited;
        heart.PointerPressed -= Heart_PointerPressed;
        heart.PointerReleased -= Heart_PointerReleased;
    }
}