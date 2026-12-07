using System.ComponentModel;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.Pages;

public sealed partial class SmartPlaylistEditorPage : Page
{
    private const double NarrowThreshold = 900;

    private readonly ILogger<SmartPlaylistEditorPage> _logger;

    private bool _isNarrow;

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
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ApplyLayout(ActualWidth);
        RebuildDistributionBar();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void RulesScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateRulesMinHeight();
    }

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyLayout(e.NewSize.Width);
    }

    private void ApplyLayout(double width)
    {
        _isNarrow = width < NarrowThreshold;

        VisualStateManager.GoToState(this, _isNarrow ? "NarrowLayout" : "WideLayout", true);
        UpdateRulesMinHeight();
    }

    private void UpdateRulesMinHeight()
    {
        rulesLayout.MinHeight = _isNarrow ? 0 : rulesScroll.ActualHeight;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SmartPlaylistEditorViewModel.TotalSelectionTracks) or nameof(SmartPlaylistEditorViewModel.MixSpreadText) or nameof(SmartPlaylistEditorViewModel.MixTotalText))
            RebuildDistributionBar();
    }

    private void RebuildDistributionBar()
    {
        distributionBar.ColumnDefinitions.Clear();
        distributionBar.Children.Clear();

        for (int index = 0; index < ViewModel.Selections.Count; index++)
        {
            SmartPlaylistSelectionViewModel selection = ViewModel.Selections[index];

            distributionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, selection.TrackCount), GridUnitType.Star) });

            Border segment = new()
            {
                Background = new SolidColorBrush(selection.AccentColor),
                CornerRadius = new CornerRadius(7)
            };

            Grid.SetColumn(segment, index);
            distributionBar.Children.Add(segment);
        }

        AutomationProperties.SetName(distributionBar, $"{ViewModel.MixTotalText} {ViewModel.MixSpreadText}");
    }

    private void OnTemplateClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SmartPlaylistTemplateOption option })
            ViewModel.SelectTemplateCommand.Execute(option);
    }

    private void OnAddRuleFlyoutOpening(object? sender, object e)
    {
        if (sender is not MenuFlyout { Target: FrameworkElement { Tag: SmartPlaylistSelectionViewModel selection } } flyout)
            return;

        flyout.Items.Clear();

        foreach (SmartPlaylistFieldGroup group in selection.FieldGroups)
        {
            if (group.Fields.Count == 1)
            {
                flyout.Items.Add(CreateAddRuleItem(selection, group.Fields[0]));
                continue;
            }

            MenuFlyoutSubItem subItem = new() { Text = group.Label };

            foreach (SmartPlaylistFieldOption option in group.Fields)
                subItem.Items.Add(CreateAddRuleItem(selection, option));

            flyout.Items.Add(subItem);
        }
    }

    private static MenuFlyoutItem CreateAddRuleItem(SmartPlaylistSelectionViewModel selection, SmartPlaylistFieldOption option)
    {
        MenuFlyoutItem item = new() { Text = option.Label };
        SmartPlaylistFieldDefinition definition = option.Definition;

        item.Click += (_, _) => selection.AddRuleCommand.Execute(definition);

        return item;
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