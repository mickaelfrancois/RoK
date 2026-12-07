using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public class SmartPlaylistRuleCatalogTests
{
    private readonly SmartPlaylistRuleCatalog _catalog = new();

    [Fact(DisplayName = "every_catalog_combination_has_field_and_operator_labels")]
    public void EveryCombination_HasDistinctNonEmptyKeys()
    {
        // Arrange
        SmartPlaylistOperator[] allOperators = Enum.GetValues<SmartPlaylistOperator>();

        // Act
        string[] fieldKeys = [.. _catalog.Fields.Select(definition => definition.LabelKey)];

        // Assert
        Assert.All(fieldKeys, key => Assert.False(string.IsNullOrWhiteSpace(key)));
        Assert.Equal(fieldKeys.Length, fieldKeys.Distinct().Count());

        foreach (SmartPlaylistFieldDefinition definition in _catalog.Fields)
        {
            string[] offeredKeys = [.. definition.Operators.Select(op => SmartPlaylistTextKeys.Operator(definition.ValueKindFor(op), op))];

            Assert.All(offeredKeys, key => Assert.NotEqual(SmartPlaylistTextKeys.GenericOperator, key));
            Assert.Equal(offeredKeys.Length, offeredKeys.Distinct().Count());
            Assert.All(allOperators, op => Assert.False(string.IsNullOrWhiteSpace(SmartPlaylistTextKeys.Operator(definition.ValueKindFor(op), op))));
        }
    }

    [Theory(DisplayName = "legacy_day_and_boolean_combinations_keep_a_label")]
    [InlineData(SmartPlaylistValueKind.RelativeDuration, SmartPlaylistOperator.Equals)]
    [InlineData(SmartPlaylistValueKind.RelativeDuration, SmartPlaylistOperator.NotEquals)]
    [InlineData(SmartPlaylistValueKind.RelativeDuration, SmartPlaylistOperator.Between)]
    [InlineData(SmartPlaylistValueKind.YesNo, SmartPlaylistOperator.Equals)]
    [InlineData(SmartPlaylistValueKind.YesNo, SmartPlaylistOperator.NotEquals)]
    public void LegacyCombination_HasSpecificKey(SmartPlaylistValueKind kind, SmartPlaylistOperator op)
    {
        // Act
        string key = SmartPlaylistTextKeys.Operator(kind, op);

        // Assert
        Assert.NotEqual(SmartPlaylistTextKeys.GenericOperator, key);
    }

    [Fact(DisplayName = "day_fields_also_offer_calendar_comparisons_with_distinct_ids_and_labels")]
    public void DayFields_OfferCalendarComparisons()
    {
        // Act
        SmartPlaylistFieldDefinition[] dayFields = [.. _catalog.Fields.Where(definition => definition.FieldType == SmartPlaylistFieldType.Day)];

        // Assert
        Assert.NotEmpty(dayFields);

        foreach (SmartPlaylistFieldDefinition definition in dayFields)
        {
            Assert.Contains(new SmartPlaylistComparison(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals), definition.Comparisons);
            Assert.Contains(new SmartPlaylistComparison(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between), definition.Comparisons);
            Assert.Equal(definition.Comparisons.Count, definition.Comparisons.Select(comparison => comparison.Id).Distinct().Count());

            string[] keys = [.. definition.Comparisons.Select(comparison => SmartPlaylistTextKeys.Operator(definition.ValueKindFor(comparison.FieldType, comparison.Operator), comparison.Operator))];

            Assert.All(keys, key => Assert.NotEqual(SmartPlaylistTextKeys.GenericOperator, key));
            Assert.Equal(keys.Length, keys.Distinct().Count());
        }
    }

    [Theory(DisplayName = "calendar_rule_is_complete_only_with_valid_bounds")]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "2024", null, true)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "0", null, false)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "9999", null, false)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Between, "2020", null, false)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Between, "2020", "2023", true)]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan, "2024/06/15", null, true)]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan, "30", null, false)]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2024/06/15", null, false)]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2024/06/15", "2024/12/31", true)]
    public void CalendarRule_IsCompleteOnlyWithValidBounds(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string value, string? value2, bool expected)
    {
        // Arrange
        SmartPlaylistRule rule = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.LastListen,
            FieldType = fieldType,
            Operator = op,
            Value = value,
            Value2 = value2
        };

        // Act
        bool complete = _catalog.IsComplete(rule);

        // Assert
        Assert.Equal(expected, complete);
    }

    [Fact(DisplayName = "catalog_never_offers_negative_operator_with_tokens")]
    public void Tokens_AreOnlyOfferedWithOneOf()
    {
        // Act
        (SmartPlaylistFieldDefinition Definition, SmartPlaylistOperator Operator)[] withTokens =
        [
            .. _catalog.Fields.SelectMany(definition => definition.Operators.Select(op => (definition, op)))
                .Where(pair => pair.definition.ValueKindFor(pair.op) == SmartPlaylistValueKind.Tokens)
        ];

        // Assert
        Assert.NotEmpty(withTokens);
        Assert.All(withTokens, pair => Assert.Equal(SmartPlaylistOperator.Equals, pair.Operator));
        Assert.All(withTokens, pair => Assert.Equal(SmartPlaylistField.Name, pair.Definition.Field));
    }

    [Fact(DisplayName = "catalog_offers_less_than_greater_than_and_between_on_day_fields")]
    public void DayFields_OfferLessThanGreaterThanAndBetween()
    {
        // Act
        SmartPlaylistFieldDefinition[] dayFields = [.. _catalog.Fields.Where(definition => definition.FieldType == SmartPlaylistFieldType.Day)];

        // Assert
        Assert.NotEmpty(dayFields);
        Assert.All(dayFields, definition => Assert.Equal([SmartPlaylistOperator.LessThan, SmartPlaylistOperator.GreaterThan, SmartPlaylistOperator.Between], definition.Operators));
    }

    [Theory(DisplayName = "duration_fields_are_numbers_without_equality")]
    [InlineData(SmartPlaylistEntity.Tracks)]
    [InlineData(SmartPlaylistEntity.Albums)]
    public void DurationFields_AreNumbersWithoutEquality(SmartPlaylistEntity entity)
    {
        // Act
        SmartPlaylistFieldDefinition? definition = _catalog.Find(entity, SmartPlaylistField.Duration);

        // Assert
        Assert.NotNull(definition);
        Assert.Equal(SmartPlaylistValueKind.Number, definition.ValueKind);
        Assert.Equal([SmartPlaylistOperator.LessThan, SmartPlaylistOperator.GreaterThan, SmartPlaylistOperator.Between], definition.Operators);
    }

    [Theory(DisplayName = "catalog_offers_the_new_rules")]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLossless, SmartPlaylistValueKind.YesNo)]
    [InlineData(SmartPlaylistEntity.Artists, SmartPlaylistField.LiveCount, SmartPlaylistValueKind.Number)]
    [InlineData(SmartPlaylistEntity.Artists, SmartPlaylistField.FormedYear, SmartPlaylistValueKind.Number)]
    [InlineData(SmartPlaylistEntity.Genres, SmartPlaylistField.LastListen, SmartPlaylistValueKind.RelativeDuration)]
    public void Catalog_OffersTheNewRules(SmartPlaylistEntity entity, SmartPlaylistField field, SmartPlaylistValueKind kind)
    {
        // Act
        SmartPlaylistFieldDefinition? definition = _catalog.Find(entity, field);

        // Assert
        Assert.NotNull(definition);
        Assert.Equal(kind, definition.ValueKind);
    }

    [Fact(DisplayName = "score_at_least_n_stars_maps_to_greater_than_n_minus_one")]
    public void AtLeastFourStars_IsStoredAsGreaterThanThree()
    {
        // Act
        int stored = SmartPlaylistRuleCatalog.ToStoredScore(SmartPlaylistOperator.GreaterThan, 4);
        int displayed = SmartPlaylistRuleCatalog.ToDisplayStars(SmartPlaylistOperator.GreaterThan, 3);

        // Assert
        Assert.Equal(3, stored);
        Assert.Equal(4, displayed);
    }

    [Theory(DisplayName = "score_other_operators_keep_the_stored_value")]
    [InlineData(SmartPlaylistOperator.Equals)]
    [InlineData(SmartPlaylistOperator.LessThan)]
    public void OtherOperators_DoNotShiftTheScore(SmartPlaylistOperator op)
    {
        // Assert
        Assert.Equal(4, SmartPlaylistRuleCatalog.ToStoredScore(op, 4));
        Assert.Equal(4, SmartPlaylistRuleCatalog.ToDisplayStars(op, 4));
    }

    [Fact(DisplayName = "catalog_orders_tracks_fields_by_usage_with_rating_first")]
    public void TracksFields_StartWithTheRating()
    {
        // Act
        IReadOnlyList<SmartPlaylistFieldDefinition> fields = _catalog.GetFields(SmartPlaylistEntity.Tracks);

        // Assert
        Assert.Equal(SmartPlaylistField.Score, fields[0].Field);
        Assert.Equal(SmartPlaylistValueKind.Stars, fields[0].ValueKind);
        Assert.Equal(SmartPlaylistField.Name, fields[^1].Field);
    }

    [Fact(DisplayName = "catalog_finds_every_offered_field_and_nothing_else")]
    public void Find_ReturnsOnlyOfferedFields()
    {
        // Assert
        Assert.All(_catalog.Fields, definition => Assert.Same(definition, _catalog.Find(definition.Entity, definition.Field)));
        Assert.Null(_catalog.Find(SmartPlaylistEntity.Countries, SmartPlaylistField.Score));
    }

    [Fact(DisplayName = "new_rule_has_first_operator_and_is_complete_when_a_default_exists")]
    public void CreateRule_UsesFirstOperatorAndDefaults()
    {
        // Act
        SmartPlaylistRule rating = _catalog.CreateRule(_catalog.Find(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score)!);
        SmartPlaylistRule lastListen = _catalog.CreateRule(_catalog.Find(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen)!);
        SmartPlaylistRule listenCount = _catalog.CreateRule(_catalog.Find(SmartPlaylistEntity.Tracks, SmartPlaylistField.ListenCount)!);
        SmartPlaylistRule genre = _catalog.CreateRule(_catalog.Find(SmartPlaylistEntity.Genres, SmartPlaylistField.Name)!);

        // Assert
        Assert.Equal(SmartPlaylistOperator.GreaterThan, rating.Operator);
        Assert.Equal("3", rating.Value);
        Assert.True(_catalog.IsComplete(rating));
        Assert.Equal("30", lastListen.Value);
        Assert.True(_catalog.IsComplete(lastListen));
        Assert.False(_catalog.IsComplete(listenCount));
        Assert.False(_catalog.IsComplete(genre));
    }

    [Fact(DisplayName = "token_rule_is_complete_only_with_a_token")]
    public void IsComplete_RequiresATokenForNameRules()
    {
        // Arrange
        SmartPlaylistRule empty = new()
        {
            Entity = SmartPlaylistEntity.Genres,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals
        };

        // Act
        SmartPlaylistRule withToken = empty with { Tokens = ["Rock"] };

        // Assert
        Assert.False(_catalog.IsComplete(empty));
        Assert.True(_catalog.IsComplete(withToken));
    }

    [Fact(DisplayName = "between_rule_needs_both_bounds_to_be_complete")]
    public void IsComplete_RequiresSecondBoundForBetween()
    {
        // Arrange
        SmartPlaylistRule rule = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Year,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.Between,
            Value = "1990"
        };

        // Act
        SmartPlaylistRule closed = rule with { Value2 = "1999" };

        // Assert
        Assert.False(_catalog.IsComplete(rule));
        Assert.True(_catalog.IsComplete(closed));
    }

    [Fact(DisplayName = "unknown_legacy_field_is_treated_as_complete_so_it_is_never_dropped")]
    public void IsComplete_AcceptsFieldsOutsideTheCatalog()
    {
        // Arrange
        SmartPlaylistRule rule = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Size,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.GreaterThan,
            Value = string.Empty
        };

        // Assert
        Assert.Null(_catalog.Find(rule.Entity, rule.Field));
        Assert.True(_catalog.IsComplete(rule));
    }
}