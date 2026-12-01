using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.Pages;

public sealed partial class SmartPlaylistEditorPage : Page
{
    private const double NarrowThreshold = 900;

    private readonly ILogger<SmartPlaylistEditorPage> _logger;

    public SmartPlaylistEditorViewModel ViewModel { get; }

    public SmartPlaylistEditorPage()
    {
        _logger = App.ServiceProvider.GetRequiredService<ILogger<SmartPlaylistEditorPage>>();
        ViewModel = App.ServiceProvider.GetRequiredService<SmartPlaylistEditorViewModel>();

        InitializeComponent();
        DataContext = ViewModel;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        try
        {
            await ViewModel.InitializeAsync(e.Parameter as SmartPlaylistEditorOpenArgs);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Navigation to SmartPlaylistEditorPage failed");
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        ViewModel.Close();
        base.OnNavigatedFrom(e);
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyLayout(ActualWidth);
    }

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyLayout(e.NewSize.Width);
    }

    private void ApplyLayout(double width)
    {
        string state = width < NarrowThreshold ? "NarrowLayout" : "WideLayout";

        VisualStateManager.GoToState(this, state, true);
    }

    private void OnTemplateClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SmartPlaylistTemplateOption option })
            ViewModel.SelectTemplateCommand.Execute(option);
    }

    private void OnAddRulePicked(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox { Tag: SmartPlaylistSelectionViewModel selection } picker || picker.SelectedItem is not SmartPlaylistFieldOption option)
            return;

        picker.SelectedItem = null;
        selection.AddRuleCommand.Execute(option.Definition);
    }

    private void OnRemoveTokenClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string token } chip)
            return;

        for (DependencyObject? parent = VisualTreeHelper.GetParent(chip); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ItemsControl { Tag: SmartPlaylistRuleViewModel rule })
            {
                rule.RemoveTokenCommand.Execute(token);
                return;
            }
        }
    }

    private async void OnTokenTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || sender.Tag is not SmartPlaylistRuleViewModel rule)
            return;

        string typed = sender.Text;
        IReadOnlyList<string> names = await ViewModel.SuggestNamesAsync(rule.Entity, typed);

        if (sender.Text == typed)
            sender.ItemsSource = names;
    }

    private void OnTokenQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (sender.Tag is not SmartPlaylistRuleViewModel rule)
            return;

        rule.AddTokenCommand.Execute(args.ChosenSuggestion as string ?? args.QueryText);
        sender.Text = string.Empty;
    }
}