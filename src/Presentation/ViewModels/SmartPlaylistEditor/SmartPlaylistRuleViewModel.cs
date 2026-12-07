using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>One editable rule of a selection. Values stay exactly as stored until the user changes them.</summary>
public partial class SmartPlaylistRuleViewModel : ObservableObject
{
    private const int MaxStars = 5;

    private readonly SmartPlaylistRuleCatalog _catalog;
    private readonly IStringResourceProvider _resources;
    private readonly Action _changed;
    private readonly Action<SmartPlaylistRuleViewModel> _remove;

    private IReadOnlyList<SmartPlaylistOperatorOption>? _operatorOptions;
    private SmartPlaylistFieldType _fieldType;
    private SmartPlaylistOperator _operator;
    private SmartPlaylistDurationUnit? _chosenUnit;
    private string? _value;
    private string? _value2;

    public SmartPlaylistRuleViewModel(
        SmartPlaylistRule rule,
        SmartPlaylistRuleCatalog catalog,
        IStringResourceProvider resources,
        Action changed,
        Action<SmartPlaylistRuleViewModel> remove)
    {
        Guard.NotNull(rule);
        _catalog = Guard.NotNull(catalog);
        _resources = Guard.NotNull(resources);
        _changed = Guard.NotNull(changed);
        _remove = Guard.NotNull(remove);

        Entity = rule.Entity;
        Field = rule.Field;
        _fieldType = rule.FieldType;
        Definition = catalog.Find(rule.Entity, rule.Field);
        _operator = rule.Operator;
        _value = rule.Value;
        _value2 = rule.Value2;
        Tokens = new ObservableCollection<string>(rule.Tokens);

        UnitOptions =
        [
            .. Enum.GetValues<SmartPlaylistDurationUnit>()
                .Select(unit => new SmartPlaylistUnitOption(unit, resources.GetString(SmartPlaylistTextKeys.Unit(unit))))
        ];
    }

    public SmartPlaylistEntity Entity { get; }

    public SmartPlaylistField Field { get; }

    /// <summary>Field type written in the filter. It changes with the comparison, a calendar date being stored apart from a relative one.</summary>
    public SmartPlaylistFieldType FieldType => _fieldType;

    /// <summary>Catalog definition, or null for a field the editor no longer offers.</summary>
    public SmartPlaylistFieldDefinition? Definition { get; }

    /// <summary>Values of an "is one of" rule.</summary>
    public ObservableCollection<string> Tokens { get; }

    public string FieldLabel => _resources.GetString(SmartPlaylistTextKeys.Field(Entity, Field));

    public SmartPlaylistValueKind ValueKind => KindFor(_fieldType, _operator);

    public string OperatorLabel => _resources.GetString(SmartPlaylistTextKeys.Operator(ValueKind, _operator));

    /// <summary>
    /// Comparisons offered. A stored comparison the catalog no longer offers stays listed so that it can be shown.
    /// The list is built once: replacing it would reset the selection of the control it feeds.
    /// </summary>
    public IReadOnlyList<SmartPlaylistOperatorOption> OperatorOptions => _operatorOptions ??= BuildOperatorOptions();

    /// <summary>Units offered for a relative date.</summary>
    public IReadOnlyList<SmartPlaylistUnitOption> UnitOptions { get; }

    /// <summary>True when several comparisons are offered, so the user has a choice to make.</summary>
    public bool HasOperatorChoice => OperatorOptions.Count > 1;

    /// <summary>True when the rule is edited with stars: a score comparison whose stored value the star control can show without clamping it.</summary>
    public bool IsStars => ValueKind == SmartPlaylistValueKind.Stars && _operator != SmartPlaylistOperator.Between && Stars is >= 0 and <= MaxStars;

    /// <summary>True when the rule is edited with a number box. A score outside the stars scale falls back to it so that opening never rewrites it.</summary>
    public bool IsNumber => ValueKind is SmartPlaylistValueKind.Number or SmartPlaylistValueKind.Year || (ValueKind == SmartPlaylistValueKind.Stars && !IsStars);

    /// <summary>True when a second number is entered ("between").</summary>
    public bool IsBetween => IsNumber && _operator == SmartPlaylistOperator.Between;

    public bool IsDuration => ValueKind == SmartPlaylistValueKind.RelativeDuration;

    /// <summary>True when a second relative date is entered ("between"). Both bounds share one unit.</summary>
    public bool IsDurationBetween => IsDuration && _operator == SmartPlaylistOperator.Between;

    /// <summary>True when the rule is edited with a date picker.</summary>
    public bool IsCalendarDate => ValueKind == SmartPlaylistValueKind.CalendarDate;

    /// <summary>True when a second calendar date is entered ("between").</summary>
    public bool IsCalendarDateBetween => IsCalendarDate && _operator == SmartPlaylistOperator.Between;

    public bool IsYesNo => ValueKind == SmartPlaylistValueKind.YesNo;

    public bool IsTokens => ValueKind == SmartPlaylistValueKind.Tokens;

    public bool IsText => ValueKind == SmartPlaylistValueKind.Text;

    /// <summary>Accessible name of the button removing the rule.</summary>
    public string RemoveLabel => string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.RemoveRule), FieldLabel);

    /// <summary>Accessible name of the controls that enter the value, which tells them from the comparison box.</summary>
    public string ValueName => $"{FieldLabel} {OperatorLabel}";

    /// <summary>Accessible name of the unit box.</summary>
    public string UnitName => $"{FieldLabel} {_resources.GetString(SmartPlaylistTextKeys.Unit(DurationUnit))}";

    public string AndText => _resources.GetString(SmartPlaylistTextKeys.And);

    public string YesText => _resources.GetString(SmartPlaylistTextKeys.BoolValue(true));

    public string NoText => _resources.GetString(SmartPlaylistTextKeys.BoolValue(false));

    public string TokenPlaceholder => _resources.GetString(SmartPlaylistTextKeys.TokenPlaceholder(Entity));

    /// <summary>Comparison of the rule. Changing it keeps the field type.</summary>
    public SmartPlaylistOperator Operator
    {
        get => _operator;
        set => Comparison = new SmartPlaylistComparison(_fieldType, value);
    }

    /// <summary>Comparison of the rule with the field type it is stored with.</summary>
    public SmartPlaylistComparison Comparison
    {
        get => new(_fieldType, _operator);
        set
        {
            if (value == Comparison)
                return;

            SmartPlaylistValueKind oldKind = ValueKind;
            int stars = Stars;

            _fieldType = value.FieldType;
            _operator = value.Operator;
            AdaptValueToKind(oldKind, stars);

            OnPropertyChanged();
            OnPropertyChanged(nameof(Operator));
            OnPropertyChanged(nameof(FieldType));
            NotifyValueChanged();
            _changed();
        }
    }

    /// <summary>Numeric identity of <see cref="Comparison"/>, for controls that bind a selected value. A null write, sent when the control loses its selection, is ignored.</summary>
    public int? OperatorValue
    {
        get => Comparison.Id;
        set
        {
            SmartPlaylistOperatorOption? option = OperatorOptions.FirstOrDefault(candidate => candidate.Id == value);

            if (option is not null)
                Comparison = option.Comparison;
        }
    }

    public string? Value
    {
        get => _value;
        set
        {
            if (!SetProperty(ref _value, value))
                return;

            NotifyValueChanged();
            _changed();
        }
    }

    public string? Value2
    {
        get => _value2;
        set
        {
            if (!SetProperty(ref _value2, value))
                return;

            NotifyValueChanged();
            _changed();
        }
    }

    /// <summary>Stars shown for a score rule. "At least N" is stored as "greater than N-1".</summary>
    public int Stars
    {
        get => int.TryParse(_value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stored)
            ? SmartPlaylistRuleCatalog.ToDisplayStars(_operator, stored)
            : 0;
        set
        {
            if (IsStars)
                Value = SmartPlaylistRuleCatalog.ToStoredScore(_operator, value).ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Value shown by the number box. The page creates every editor and hides the unused ones, which can still write back
    /// a coerced value, so a write is ignored unless the rule holds a number.
    /// </summary>
    public string? NumberText
    {
        get => _value;
        set
        {
            if (IsNumber)
                Value = value;
        }
    }

    /// <summary>Second value of a "between" rule. Ignored unless the rule holds two numbers.</summary>
    public string? NumberText2
    {
        get => _value2;
        set
        {
            if (IsBetween)
                Value2 = value;
        }
    }

    /// <summary>Value shown by the text box. Ignored unless the rule holds a text.</summary>
    public string? TextValue
    {
        get => _value;
        set
        {
            if (IsText)
                Value = value;
        }
    }

    /// <summary>Amount of a relative date rule, in <see cref="DurationUnit"/>.</summary>
    public int DurationAmount
    {
        get => AmountOf(_value);
        set
        {
            if (!IsDuration)
                return;

            _chosenUnit ??= DurationUnit;
            Value = new SmartPlaylistRelativeDuration(value, DurationUnit).ToStoredValue();
        }
    }

    /// <summary>Amount typed in the number box. An emptied box (NaN) or a negative amount is ignored and the stored amount is shown again.</summary>
    public double DurationAmountInput
    {
        get => DurationAmount;
        set
        {
            if (!double.IsFinite(value) || value < 0)
            {
                OnPropertyChanged();
                return;
            }

            DurationAmount = (int)Math.Min(value, SmartPlaylistRelativeDuration.MaxAmount);
        }
    }

    /// <summary>
    /// Second amount of a "between" relative date, in <see cref="DurationUnit"/>. Empty (NaN) while no second bound is stored,
    /// so the box shows an empty value like the number boxes. An emptied box or a negative amount is ignored.
    /// </summary>
    public double DurationAmountInput2
    {
        get => TryReadDays(_value2, out _) ? AmountOf(_value2) : double.NaN;
        set
        {
            if (!double.IsFinite(value) || value < 0)
            {
                OnPropertyChanged();
                return;
            }

            if (!IsDurationBetween)
                return;

            _chosenUnit ??= DurationUnit;
            Value2 = new SmartPlaylistRelativeDuration((int)Math.Min(value, SmartPlaylistRelativeDuration.MaxAmount), DurationUnit).ToStoredValue();
        }
    }

    /// <summary>Unit of a relative date, shared by both bounds of a "between". A unit chosen by the user is kept while the stored days divide exactly.</summary>
    public SmartPlaylistDurationUnit DurationUnit
    {
        get => SmartPlaylistRelativeDuration.CommonUnit(StoredDays(), _chosenUnit);
        set
        {
            if (!IsDuration)
                return;

            if (value == DurationUnit)
            {
                _chosenUnit = value;
                return;
            }

            int amount = DurationAmount;
            bool hasSecond = IsDurationBetween && TryReadDays(_value2, out _);
            int amount2 = hasSecond ? AmountOf(_value2) : 0;

            _chosenUnit = value;

            string newValue = new SmartPlaylistRelativeDuration(amount, value).ToStoredValue();
            string? newValue2 = hasSecond ? new SmartPlaylistRelativeDuration(amount2, value).ToStoredValue() : _value2;

            if (newValue != _value || newValue2 != _value2)
            {
                _value = newValue;
                _value2 = newValue2;
                NotifyValueChanged();
                _changed();
            }

            OnPropertyChanged(nameof(DurationAmount));
            OnPropertyChanged(nameof(DurationAmountInput));
            OnPropertyChanged(nameof(DurationAmountInput2));
            OnPropertyChanged(nameof(DurationUnitValue));
            OnPropertyChanged(nameof(UnitName));
        }
    }

    /// <summary>Numeric identity of <see cref="DurationUnit"/>, for controls that bind a selected value. A null write, sent when the control loses its selection, is ignored.</summary>
    public int? DurationUnitValue
    {
        get => (int)DurationUnit;
        set
        {
            if (value is int unit)
                DurationUnit = (SmartPlaylistDurationUnit)unit;
        }
    }

    /// <summary>Date shown by the first date picker. Ignored unless the rule holds a calendar date.</summary>
    public DateTimeOffset? DateValue
    {
        get => ToDateOffset(_value);
        set
        {
            if (IsCalendarDate)
                Value = ToStoredDate(value);
        }
    }

    /// <summary>Date shown by the second date picker of a "between". Ignored unless the rule holds two calendar dates.</summary>
    public DateTimeOffset? DateValue2
    {
        get => ToDateOffset(_value2);
        set
        {
            if (IsCalendarDateBetween)
                Value2 = ToStoredDate(value);
        }
    }

    /// <summary>Value of a yes/no rule.</summary>
    public bool BoolValue
    {
        get => bool.TryParse(_value, out bool parsed) && parsed;
        set
        {
            if (IsYesNo)
                Value = value ? "true" : "false";
        }
    }

    /// <summary>True when the rule can be sent to the engine.</summary>
    public bool IsComplete => _catalog.IsComplete(ToRule());

    /// <summary>Builds the rule record from the current state.</summary>
    /// <returns>A new rule.</returns>
    public SmartPlaylistRule ToRule() => new()
    {
        Entity = Entity,
        Field = Field,
        FieldType = _fieldType,
        Operator = _operator,
        Value = _value,
        Value2 = _value2,
        Tokens = [.. Tokens]
    };

    [RelayCommand]
    private void AddToken(string? token)
    {
        string trimmed = token?.Trim() ?? string.Empty;

        if (trimmed.Length == 0 || Tokens.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            return;

        Tokens.Add(trimmed);
        NotifyValueChanged();
        _changed();
    }

    [RelayCommand]
    private void RemoveToken(string? token)
    {
        if (token is null || !Tokens.Remove(token))
            return;

        NotifyValueChanged();
        _changed();
    }

    [RelayCommand]
    private void Remove()
    {
        _remove(this);
    }

    private List<int> StoredDays()
    {
        List<int> days = [];

        if (TryReadDays(_value, out int first))
            days.Add(first);

        if (IsDurationBetween && TryReadDays(_value2, out int second))
            days.Add(second);

        return days;
    }

    private int AmountOf(string? stored) =>
        TryReadDays(stored, out int days) ? SmartPlaylistRelativeDuration.AmountIn(days, DurationUnit) : 0;

    private static bool TryReadDays(string? stored, out int days) =>
        int.TryParse(stored, NumberStyles.Integer, CultureInfo.InvariantCulture, out days);

    private static DateTimeOffset? ToDateOffset(string? stored) =>
        SmartPlaylistRuleCatalog.TryReadDate(stored, out DateOnly date) ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue)) : null;

    private static string? ToStoredDate(DateTimeOffset? picked) =>
        picked is DateTimeOffset value ? SmartPlaylistRuleCatalog.ToStoredDate(DateOnly.FromDateTime(value.DateTime)) : null;

    private List<SmartPlaylistOperatorOption> BuildOperatorOptions()
    {
        SmartPlaylistComparison current = Comparison;
        IReadOnlyList<SmartPlaylistComparison> offered = Definition?.Comparisons ?? [current];
        IEnumerable<SmartPlaylistComparison> all = offered.Contains(current) ? offered : offered.Append(current);

        return [.. all.Select(comparison => new SmartPlaylistOperatorOption(
            comparison,
            _resources.GetString(SmartPlaylistTextKeys.Operator(KindFor(comparison.FieldType, comparison.Operator), comparison.Operator))))];
    }

    private SmartPlaylistValueKind KindFor(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op) =>
        Definition?.ValueKindFor(fieldType, op) ?? KindOf(fieldType);

    private void AdaptValueToKind(SmartPlaylistValueKind oldKind, int stars)
    {
        SmartPlaylistValueKind newKind = ValueKind;

        if (oldKind != newKind && IsDateKind(oldKind) && IsDateKind(newKind))
        {
            _value = newKind == SmartPlaylistValueKind.RelativeDuration ? SmartPlaylistRuleCatalog.DefaultDays : null;
            _value2 = null;
            _chosenUnit = null;
        }
        else if (oldKind == SmartPlaylistValueKind.Tokens && newKind != SmartPlaylistValueKind.Tokens)
        {
            _value = Tokens.FirstOrDefault();
            Tokens.Clear();
        }
        else if (oldKind != SmartPlaylistValueKind.Tokens && newKind == SmartPlaylistValueKind.Tokens)
        {
            Tokens.Clear();

            if (!string.IsNullOrWhiteSpace(_value))
                Tokens.Add(_value.Trim());

            _value = null;
        }
        else if (newKind == SmartPlaylistValueKind.Stars && oldKind == SmartPlaylistValueKind.Stars && int.TryParse(_value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            _value = SmartPlaylistRuleCatalog.ToStoredScore(_operator, stars).ToString(CultureInfo.InvariantCulture);
        }
    }

    private void NotifyValueChanged()
    {
        OnPropertyChanged(nameof(ValueKind));
        OnPropertyChanged(nameof(OperatorLabel));
        OnPropertyChanged(nameof(ValueName));
        OnPropertyChanged(nameof(UnitName));
        OnPropertyChanged(nameof(OperatorValue));
        OnPropertyChanged(nameof(HasOperatorChoice));
        OnPropertyChanged(nameof(IsStars));
        OnPropertyChanged(nameof(IsNumber));
        OnPropertyChanged(nameof(IsBetween));
        OnPropertyChanged(nameof(IsDuration));
        OnPropertyChanged(nameof(IsDurationBetween));
        OnPropertyChanged(nameof(IsCalendarDate));
        OnPropertyChanged(nameof(IsCalendarDateBetween));
        OnPropertyChanged(nameof(DateValue));
        OnPropertyChanged(nameof(DateValue2));
        OnPropertyChanged(nameof(IsYesNo));
        OnPropertyChanged(nameof(IsTokens));
        OnPropertyChanged(nameof(IsText));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Value2));
        OnPropertyChanged(nameof(NumberText));
        OnPropertyChanged(nameof(NumberText2));
        OnPropertyChanged(nameof(TextValue));
        OnPropertyChanged(nameof(Stars));
        OnPropertyChanged(nameof(DurationAmount));
        OnPropertyChanged(nameof(DurationAmountInput));
        OnPropertyChanged(nameof(DurationAmountInput2));
        OnPropertyChanged(nameof(DurationUnit));
        OnPropertyChanged(nameof(DurationUnitValue));
        OnPropertyChanged(nameof(BoolValue));
        OnPropertyChanged(nameof(IsComplete));
    }

    private static bool IsDateKind(SmartPlaylistValueKind kind) =>
        kind is SmartPlaylistValueKind.RelativeDuration or SmartPlaylistValueKind.Year or SmartPlaylistValueKind.CalendarDate;

    private static SmartPlaylistValueKind KindOf(SmartPlaylistFieldType fieldType) => fieldType switch
    {
        SmartPlaylistFieldType.Day => SmartPlaylistValueKind.RelativeDuration,
        SmartPlaylistFieldType.Date => SmartPlaylistValueKind.CalendarDate,
        SmartPlaylistFieldType.Year => SmartPlaylistValueKind.Year,
        SmartPlaylistFieldType.Bool => SmartPlaylistValueKind.YesNo,
        SmartPlaylistFieldType.String => SmartPlaylistValueKind.Text,
        _ => SmartPlaylistValueKind.Number
    };
}