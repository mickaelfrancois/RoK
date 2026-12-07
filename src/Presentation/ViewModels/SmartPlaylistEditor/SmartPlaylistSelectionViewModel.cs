using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>One selection (stored group) of the playlist: its rules, sort and quota per turn.</summary>
public partial class SmartPlaylistSelectionViewModel : ObservableObject
{
    private readonly SmartPlaylistRuleCatalog _catalog;
    private readonly IStringResourceProvider _resources;
    private readonly Action<bool> _changed;
    private readonly Action<SmartPlaylistSelectionViewModel> _remove;

    private static readonly Windows.UI.Color[] AccentPalette =
    [
        Windows.UI.Color.FromArgb(255, 0x6F, 0xA6, 0xEE),
        Windows.UI.Color.FromArgb(255, 0xF6, 0xB3, 0x5C),
        Windows.UI.Color.FromArgb(255, 0xE0, 0xE0, 0xE0),
        Windows.UI.Color.FromArgb(255, 0x9A, 0xD1, 0x8B),
        Windows.UI.Color.FromArgb(255, 0xC7, 0x9B, 0xF2)
    ];

    private string _name;
    private int _index;
    private bool _isExpanded = true;
    private int _trackCount;
    private SmartPlaylistSelectBy _sortBy;

    public SmartPlaylistSelectionViewModel(
        SmartPlaylistSelection selection,
        SmartPlaylistRuleCatalog catalog,
        IStringResourceProvider resources,
        Action<bool> changed,
        Action<SmartPlaylistSelectionViewModel> remove)
    {
        Guard.NotNull(selection);
        _catalog = Guard.NotNull(catalog);
        _resources = Guard.NotNull(resources);
        _changed = Guard.NotNull(changed);
        _remove = Guard.NotNull(remove);

        _name = selection.Name;
        Position = selection.Position;
        _trackCount = selection.TrackCount;
        _sortBy = selection.SortBy;

        Rules = [.. selection.Rules.Select(CreateRuleViewModel)];
        Rules.CollectionChanged += (_, _) => NotifyRulesChanged();

        SortOptions =
        [
            .. Enum.GetValues<SmartPlaylistSelectBy>()
                .Select(sort => new SmartPlaylistSortOption(sort, resources.GetString(SmartPlaylistTextKeys.Sort(sort))))
        ];
    }

    public ObservableCollection<SmartPlaylistRuleViewModel> Rules { get; }

    public IReadOnlyList<SmartPlaylistSortOption> SortOptions { get; }

    /// <summary>Position stored in the group. Kept as loaded so an untouched selection writes the same group.</summary>
    public int Position { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (!SetProperty(ref _name, value))
                return;

            OnPropertyChanged(nameof(ToggleLabel));
            _changed(false);
        }
    }

    /// <summary>Place of the selection among the selections of the draft. Picks its color.</summary>
    public int Index
    {
        get => _index;
        internal set
        {
            if (SetProperty(ref _index, value))
                OnPropertyChanged(nameof(AccentColor));
        }
    }

    /// <summary>Color tying the selection to its share of the distribution bar.</summary>
    public Windows.UI.Color AccentColor => AccentPalette[_index % AccentPalette.Length];

    /// <summary>True when the rules of the card are shown. A collapsed card keeps its name and quota.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (!SetProperty(ref _isExpanded, value))
                return;

            OnPropertyChanged(nameof(ExpandGlyph));
            OnPropertyChanged(nameof(ToggleLabel));
        }
    }

    public string ExpandGlyph => _isExpanded ? "\uE70E" : "\uE70D";

    /// <summary>Accessible name of the button folding or unfolding the card.</summary>
    public string ToggleLabel => string.Format(CultureInfo.CurrentCulture, _resources.GetString(_isExpanded ? SmartPlaylistTextKeys.Collapse : SmartPlaylistTextKeys.Expand), _name);

    /// <summary>Tracks taken from this selection at each turn when several selections are mixed.</summary>
    public int TrackCount
    {
        get => _trackCount;
        set
        {
            if (value < 1)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _trackCount, value))
                _changed(true);
        }
    }

    public SmartPlaylistSelectBy SortBy
    {
        get => _sortBy;
        set
        {
            if (!SetProperty(ref _sortBy, value))
                return;

            OnPropertyChanged(nameof(SortValue));
            _changed(true);
        }
    }

    /// <summary>Numeric identity of <see cref="SortBy"/>, for controls that bind a selected value. A null write, sent when the control loses its selection, is ignored.</summary>
    public int? SortValue
    {
        get => (int)_sortBy;
        set
        {
            if (value is int sort)
                SortBy = (SmartPlaylistSelectBy)sort;
        }
    }

    /// <summary>Text before the quota number, split from the localized "{0} tracks each turn" sentence.</summary>
    public string QuotaPrefix => SplitQuota().Prefix;

    /// <summary>Text after the quota number.</summary>
    public string QuotaSuffix => SplitQuota().Suffix;

    /// <summary>Accessible name of the quota number box.</summary>
    public string QuotaName => $"{QuotaPrefix} {QuotaSuffix}".Trim();

    /// <summary>Accessible name of the sort box.</summary>
    public string SortName => _resources.GetString(SmartPlaylistTextKeys.TracksTaking);

    public string TracksUnitText => _resources.GetString(SmartPlaylistTextKeys.TracksUnit);

    public string SortLeadText => _resources.GetString(SmartPlaylistTextKeys.SortLead);

    public string NameLabel => _resources.GetString(SmartPlaylistTextKeys.SelectionName);

    public string RemoveLabel => _resources.GetString(SmartPlaylistTextKeys.RemoveSelection);

    public string AddRuleText => _resources.GetString(SmartPlaylistTextKeys.AddRule);

    public string NoRulesText => _resources.GetString(SmartPlaylistTextKeys.NoRules);

    public string NameRulesOrText => _resources.GetString(SmartPlaylistTextKeys.NameRulesOr);

    /// <summary>True when the selection has no rule. It then takes the whole library.</summary>
    public bool HasNoRules => Rules.Count == 0;

    public bool HasIncompleteRule => Rules.Any(rule => !rule.IsComplete);

    /// <summary>True when several positive rules on the name of the same entity are combined by "or" by the engine.</summary>
    public bool ShowNameRulesOrLegend => Rules
        .Where(rule => rule.Field == SmartPlaylistField.Name && !rule.Operator.IsExclusion())
        .GroupBy(rule => rule.Entity)
        .Any(group => group.Count() > 1);

    /// <summary>Fields that can be added as a rule, grouped by entity and sorted by label within each group.</summary>
    public IReadOnlyList<SmartPlaylistFieldGroup> FieldGroups
    {
        get
        {
            StringComparer byLabel = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

            return
            [
                .. _catalog.Entities.Select(entity => new SmartPlaylistFieldGroup(
                    entity,
                    _resources.GetString(SmartPlaylistTextKeys.Entity(entity)),
                    [
                        .. _catalog.GetFields(entity)
                            .Select(definition => new SmartPlaylistFieldOption(definition, _resources.GetString(definition.LabelKey)))
                            .OrderBy(option => option.Label, byLabel)
                    ]))
                    .Where(group => group.Fields.Count > 0)
            ];
        }
    }

    /// <summary>Builds the selection record. With <paramref name="completeOnly"/>, incomplete rules are left out.</summary>
    /// <param name="completeOnly">True to keep only the rules the engine can run.</param>
    /// <returns>A new selection.</returns>
    public SmartPlaylistSelection ToSelection(bool completeOnly) => new(
        _name,
        Position,
        _trackCount,
        _sortBy,
        [.. Rules.Where(rule => !completeOnly || rule.IsComplete).Select(rule => rule.ToRule())]);

    [RelayCommand]
    private void AddRule(SmartPlaylistFieldDefinition? definition)
    {
        if (definition is null)
            return;

        Rules.Add(CreateRuleViewModel(_catalog.CreateRule(definition)));
        _changed(true);
    }

    [RelayCommand]
    private void ToggleExpanded()
    {
        IsExpanded = !IsExpanded;
    }

    [RelayCommand]
    private void Remove()
    {
        _remove(this);
    }

    private SmartPlaylistRuleViewModel CreateRuleViewModel(SmartPlaylistRule rule) =>
        new(rule, _catalog, _resources, OnRuleChanged, RemoveRule);

    private void OnRuleChanged()
    {
        NotifyRulesChanged();
        _changed(true);
    }

    private void RemoveRule(SmartPlaylistRuleViewModel rule)
    {
        if (Rules.Remove(rule))
            _changed(true);
    }

    private (string Prefix, string Suffix) SplitQuota()
    {
        const string placeholder = "{0}";

        string format = _resources.GetString(SmartPlaylistTextKeys.SelectionQuota);
        int index = format.IndexOf(placeholder, StringComparison.Ordinal);

        if (index < 0)
            return (string.Empty, format);

        return (format[..index].TrimEnd(), format[(index + placeholder.Length)..].TrimStart());
    }

    private void NotifyRulesChanged()
    {
        OnPropertyChanged(nameof(HasNoRules));
        OnPropertyChanged(nameof(HasIncompleteRule));
        OnPropertyChanged(nameof(ShowNameRulesOrLegend));
    }
}