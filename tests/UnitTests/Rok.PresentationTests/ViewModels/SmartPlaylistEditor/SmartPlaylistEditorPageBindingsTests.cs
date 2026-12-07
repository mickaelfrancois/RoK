using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Playlists;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;
using Rok.ViewModels.SmartPlaylistEditor.Services;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

/// <summary>Properties the editor page binds to, which keep the controls stable while the user edits.</summary>
public sealed class SmartPlaylistEditorPageBindingsTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlaylistService> _generator = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly FakeTimeProvider _time = new();

    public SmartPlaylistEditorPageBindingsTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.SelectionQuota)).Returns("{0} tracks each turn");
        _mediator.Setup<CountPlaylistTracksRequest, int>().Returns(7);
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ReturnsAsync(new PlaylistTracksDto());
    }

    private SmartPlaylistEditorViewModel BuildSut() => new(
        new SmartPlaylistEditorService(_mediator, _generator.Object, new Messenger(), NullLogger<SmartPlaylistEditorService>.Instance),
        new NavigationService(Mock.Of<ITelemetryClient>()),
        _resources.Object,
        new SmartPlaylistRuleCatalog(),
        new SmartPlaylistRuleMapper(),
        new SmartPlaylistTemplates(),
        new Messenger(),
        _time,
        NullLogger<SmartPlaylistEditorViewModel>.Instance);

    private async Task<SmartPlaylistEditorViewModel> StartFromTemplateAsync(SmartPlaylistTemplateId id)
    {
        SmartPlaylistEditorViewModel sut = BuildSut();

        await sut.InitializeAsync(null);
        sut.SelectTemplateCommand.Execute(sut.TemplateOptions.Single(option => option.Template.Id == id));
        await sut.WaitForPreviewAsync();

        return sut;
    }

    [Fact(DisplayName = "add_rule_fields_are_grouped_by_entity_and_sorted_by_label")]
    public async Task FieldGroups_AreGroupedByEntityAndSortedByLabel()
    {
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.Field(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score))).Returns("Zebra");
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.Field(SmartPlaylistEntity.Tracks, SmartPlaylistField.Name))).Returns("abricot");
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.Entity(SmartPlaylistEntity.Tracks))).Returns("Titres");
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Blank);
        SmartPlaylistRuleCatalog catalog = new();

        IReadOnlyList<SmartPlaylistFieldGroup> groups = sut.Selections[0].FieldGroups;

        Assert.Equal(catalog.Entities, groups.Select(group => group.Entity));
        Assert.Equal("Titres", groups[0].Label);
        Assert.Equal("abricot", groups[0].Fields[0].Label);
        Assert.Equal("Zebra", groups[0].Fields[^1].Label);
        Assert.All(groups, group => Assert.Equal(
            group.Fields.Select(option => option.Label).Order(StringComparer.Create(System.Globalization.CultureInfo.CurrentCulture, ignoreCase: true)),
            group.Fields.Select(option => option.Label)));
        Assert.Equal(catalog.Fields.Count, groups.Sum(group => group.Fields.Count));
    }

    [Fact(DisplayName = "choosing_a_calendar_date_comparison_stores_a_date_filter_and_resets_the_days")]
    public async Task CalendarComparison_StoresDateFilter()
    {
        // Arrange
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Rediscover);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[1];
        SmartPlaylistComparison between = new(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between);

        // Act
        rule.OperatorValue = between.Id;
        bool completeWithoutDates = rule.IsComplete;
        rule.DateValue = new DateTimeOffset(new DateTime(2024, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        rule.DateValue2 = new DateTimeOffset(new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Unspecified));
        SmartPlaylistRule stored = rule.ToRule();

        // Assert
        Assert.False(completeWithoutDates);
        Assert.True(rule.IsCalendarDate);
        Assert.True(rule.IsCalendarDateBetween);
        Assert.False(rule.IsDuration);
        Assert.Equal(between.Id, rule.OperatorValue);
        Assert.Equal(SmartPlaylistFieldType.Date, stored.FieldType);
        Assert.Equal(SmartPlaylistOperator.Between, stored.Operator);
        Assert.Equal("2024/12/31", stored.Value);
        Assert.Equal("2024/06/15", stored.Value2);
        Assert.True(rule.IsComplete);
    }

    [Fact(DisplayName = "choosing_a_year_comparison_uses_the_number_box_and_back_to_days_restores_the_default")]
    public async Task YearComparison_UsesNumberBox_AndBackToDaysRestoresDefault()
    {
        // Arrange
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Rediscover);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[1];

        // Act
        rule.OperatorValue = new SmartPlaylistComparison(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals).Id;
        rule.NumberText = "2024";
        SmartPlaylistRule year = rule.ToRule();
        rule.OperatorValue = (int)SmartPlaylistOperator.LessThan;
        SmartPlaylistRule days = rule.ToRule();

        // Assert
        Assert.Equal(SmartPlaylistFieldType.Year, year.FieldType);
        Assert.Equal(SmartPlaylistOperator.Equals, year.Operator);
        Assert.Equal("2024", year.Value);
        Assert.Equal(SmartPlaylistFieldType.Day, days.FieldType);
        Assert.Equal(SmartPlaylistOperator.LessThan, days.Operator);
        Assert.Equal(SmartPlaylistRuleCatalog.DefaultDays, days.Value);
        Assert.True(rule.IsDuration);
    }

    [Fact(DisplayName = "hidden_date_pickers_never_write_into_a_relative_date_rule")]
    public async Task DateValue_OnRelativeRule_IsIgnored()
    {
        // Arrange
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Rediscover);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[1];
        string? before = rule.Value;

        // Act
        rule.DateValue = null;
        rule.DateValue2 = new DateTimeOffset(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));

        // Assert
        Assert.Equal(before, rule.Value);
        Assert.Null(rule.Value2);
    }

    [Fact(DisplayName = "operator_options_list_is_not_replaced_when_the_rule_changes")]
    public async Task OperatorOptions_AfterEdits_AreTheSameList()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        IReadOnlyList<SmartPlaylistOperatorOption> before = rule.OperatorOptions;

        rule.Stars = 5;
        rule.Operator = SmartPlaylistOperator.Equals;

        Assert.Same(before, rule.OperatorOptions);
    }

    [Fact(DisplayName = "operator_value_reads_and_writes_the_operator")]
    public async Task OperatorValue_RoundTripsTheOperator()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        List<string?> raised = [];
        rule.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        rule.OperatorValue = (int)SmartPlaylistOperator.LessThan;

        Assert.Equal(SmartPlaylistOperator.LessThan, rule.Operator);
        Assert.Equal((int)SmartPlaylistOperator.LessThan, rule.OperatorValue);
        Assert.Contains(nameof(SmartPlaylistRuleViewModel.OperatorValue), raised);
        Assert.All(rule.OperatorOptions, option => Assert.Equal((int)option.Operator, option.Id));
    }

    [Fact(DisplayName = "value_kind_flags_follow_the_field_and_the_comparison")]
    public async Task KindFlags_FollowFieldAndComparison()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Rediscover);
        SmartPlaylistRuleViewModel score = sut.Selections[0].Rules[0];
        SmartPlaylistRuleViewModel lastListen = sut.Selections[0].Rules[1];

        Assert.True(score.IsStars);
        Assert.False(score.IsNumber);
        Assert.True(score.HasOperatorChoice);
        Assert.True(lastListen.IsDuration);
        Assert.False(lastListen.IsStars);

        score.Operator = SmartPlaylistOperator.Between;

        Assert.False(score.IsStars);
        Assert.True(score.IsNumber);
        Assert.True(score.IsBetween);
    }

    [Fact(DisplayName = "token_and_text_flags_switch_with_the_comparison")]
    public async Task KindFlags_NameRule_SwitchBetweenTokensAndText()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);
        SmartPlaylistRuleViewModel genre = sut.Selections[0].Rules[0];

        Assert.True(genre.IsTokens);
        Assert.False(genre.IsText);

        genre.Operator = SmartPlaylistOperator.Contains;

        Assert.True(genre.IsText);
        Assert.False(genre.IsTokens);
    }

    [Fact(DisplayName = "relative_date_unit_chosen_by_the_user_is_kept")]
    public async Task DurationUnit_ChosenByUser_IsKept()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        Assert.Equal(SmartPlaylistDurationUnit.Months, rule.DurationUnit);

        rule.DurationUnitValue = (int)SmartPlaylistDurationUnit.Days;
        rule.DurationAmount = 14;

        Assert.Equal("14", rule.Value);
        Assert.Equal(SmartPlaylistDurationUnit.Days, rule.DurationUnit);
        Assert.Equal(14, rule.DurationAmount);

        rule.DurationAmount = 7;

        Assert.Equal(SmartPlaylistDurationUnit.Days, rule.DurationUnit);
        Assert.Equal(7, rule.DurationAmount);
    }

    [Fact(DisplayName = "typing_an_amount_freezes_the_displayed_unit")]
    public async Task DurationAmountInput_WhenUnitWasDerived_KeepsTheDisplayedUnit()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        rule.Value = "7";

        Assert.Equal(SmartPlaylistDurationUnit.Weeks, rule.DurationUnit);

        rule.DurationAmountInput = 30;

        Assert.Equal("210", rule.Value);
        Assert.Equal(SmartPlaylistDurationUnit.Weeks, rule.DurationUnit);
        Assert.Equal(30, rule.DurationAmountInput);
    }

    [Fact(DisplayName = "assigning_the_unit_already_shown_raises_no_notification")]
    public async Task DurationUnit_SameUnitAgain_RaisesNoNotification()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        List<string?> raised = [];
        rule.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        rule.DurationUnitValue = (int)rule.DurationUnit;
        rule.DurationUnit = rule.DurationUnit;

        Assert.Empty(raised);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "relative_date_unit_falls_back_when_the_days_do_not_divide")]
    public async Task DurationUnit_WhenDaysDoNotDivide_FallsBackToDerivedUnit()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        rule.DurationUnit = SmartPlaylistDurationUnit.Weeks;
        rule.Value = "10";

        Assert.Equal(SmartPlaylistDurationUnit.Days, rule.DurationUnit);
        Assert.Equal(10, rule.DurationAmount);
    }

    [Fact(DisplayName = "relative_date_between_shows_an_empty_second_bound_until_it_is_entered")]
    public async Task DurationBetween_SecondBound_IsEmptyUntilEntered()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        rule.Operator = SmartPlaylistOperator.Between;

        Assert.True(rule.IsDurationBetween);
        Assert.False(rule.IsBetween);
        Assert.True(double.IsNaN(rule.DurationAmountInput2));
        Assert.False(rule.IsComplete);

        rule.DurationAmountInput2 = 3;

        Assert.Equal("90", rule.Value2);
        Assert.Equal(SmartPlaylistDurationUnit.Months, rule.DurationUnit);
        Assert.Equal(1, rule.DurationAmount);
        Assert.Equal(3, rule.DurationAmountInput2);
        Assert.True(rule.IsComplete);
    }

    [Fact(DisplayName = "relative_date_between_unit_change_converts_both_bounds")]
    public async Task DurationBetween_UnitChange_ConvertsBothBounds()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        rule.Operator = SmartPlaylistOperator.Between;
        rule.DurationAmountInput2 = 3;

        rule.DurationUnitValue = (int)SmartPlaylistDurationUnit.Weeks;

        Assert.Equal("7", rule.Value);
        Assert.Equal("21", rule.Value2);
        Assert.Equal(SmartPlaylistDurationUnit.Weeks, rule.DurationUnit);
        Assert.Equal(1, rule.DurationAmount);
        Assert.Equal(3, rule.DurationAmountInput2);
    }

    [Fact(DisplayName = "relative_date_between_unit_divides_both_bounds")]
    public async Task DurationBetween_Unit_DividesBothBounds()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        rule.Operator = SmartPlaylistOperator.Between;

        rule.Value2 = "45";

        Assert.Equal(SmartPlaylistDurationUnit.Days, rule.DurationUnit);
        Assert.Equal(30, rule.DurationAmount);
        Assert.Equal(45, rule.DurationAmountInput2);
    }

    [Fact(DisplayName = "relative_date_second_bound_is_ignored_unless_between")]
    public async Task DurationSecondBound_WriteIgnoredUnlessBetween()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        rule.DurationAmountInput2 = 3;

        Assert.Null(rule.Value2);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "hidden_editors_cannot_rewrite_a_number_rule")]
    public async Task NumberRule_WritesFromOtherKindsAreIgnored()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.NeverPlayed);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        rule.Stars = 5;
        rule.DurationAmount = 1;
        rule.DurationUnitValue = (int)SmartPlaylistDurationUnit.Years;
        rule.BoolValue = true;
        rule.TextValue = "x";
        rule.NumberText2 = "9";

        Assert.Equal("0", rule.Value);
        Assert.Null(rule.Value2);
        Assert.False(sut.IsDirty);

        rule.NumberText = "12";

        Assert.Equal("12", rule.Value);
    }

    [Fact(DisplayName = "hidden_editors_cannot_rewrite_a_relative_date_or_a_name_rule")]
    public async Task DurationAndNameRules_WritesFromOtherKindsAreIgnored()
    {
        SmartPlaylistEditorViewModel recent = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel duration = recent.Selections[0].Rules[0];
        SmartPlaylistEditorViewModel genreEra = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);
        SmartPlaylistRuleViewModel genre = genreEra.Selections[0].Rules[0];

        duration.NumberText = "1";
        duration.TextValue = "x";
        duration.Stars = 5;

        genre.TextValue = "x";
        genre.NumberText = "1";
        genre.DurationAmount = 1;

        Assert.Equal("30", duration.Value);
        Assert.Null(genre.Value);
        Assert.False(recent.IsDirty);
        Assert.False(genreEra.IsDirty);
    }

    [Fact(DisplayName = "score_outside_the_stars_scale_is_edited_as_a_number_so_opening_does_not_clamp_it")]
    public async Task Score_OutsideStarsScale_FallsBackToNumberEditor()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        Assert.True(rule.IsStars);

        rule.Value = "7";

        Assert.False(rule.IsStars);
        Assert.True(rule.IsNumber);
        Assert.Equal("7", rule.NumberText);

        rule.NumberText = "2";

        Assert.True(rule.IsStars);
        Assert.Equal("2", rule.Value);
    }

    [Fact(DisplayName = "quota_below_one_is_ignored_and_the_display_is_refreshed")]
    public async Task TrackCount_BelowOne_IsIgnoredAndNotified()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistSelectionViewModel selection = sut.Selections[0];
        List<string?> raised = [];
        selection.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        selection.TrackCount = 0;

        Assert.Equal(50, selection.TrackCount);
        Assert.Contains(nameof(SmartPlaylistSelectionViewModel.TrackCount), raised);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "selection_sort_value_reads_and_writes_the_sort")]
    public async Task SortValue_RoundTripsTheSort()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistSelectionViewModel selection = sut.Selections[0];

        selection.SortValue = (int)SmartPlaylistSelectBy.Newest;

        Assert.Equal(SmartPlaylistSelectBy.Newest, selection.SortBy);
        Assert.All(selection.SortOptions, option => Assert.Equal((int)option.Sort, option.Id));
        Assert.All(sut.SortOptions, option => Assert.Equal((int)option.Sort, option.Id));
    }

    [Fact(DisplayName = "quota_sentence_is_split_around_the_number")]
    public async Task Quota_SplitsTheSentenceAroundThePlaceholder()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        Assert.Equal(string.Empty, sut.Selections[0].QuotaPrefix);
        Assert.Equal("tracks each turn", sut.Selections[0].QuotaSuffix);
    }

    [Fact(DisplayName = "primary_selection_and_mode_follow_the_selections")]
    public async Task PrimarySelection_FollowsTheSelections()
    {
        SmartPlaylistEditorViewModel sut = BuildSut();
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Assert.Null(sut.PrimarySelection);

        await sut.InitializeAsync(null);
        sut.SelectTemplateCommand.Execute(sut.TemplateOptions[0]);
        await sut.WaitForPreviewAsync();

        Assert.Same(sut.Selections[0], sut.PrimarySelection);
        Assert.False(sut.IsMultiSelection);

        sut.AddSelectionCommand.Execute(null);

        Assert.True(sut.IsMultiSelection);
        Assert.Same(sut.Selections[0], sut.PrimarySelection);
        Assert.Contains(nameof(SmartPlaylistEditorViewModel.IsMultiSelection), raised);
        Assert.Contains(nameof(SmartPlaylistEditorViewModel.PrimarySelection), raised);
    }

    [Fact(DisplayName = "name_suggestions_are_filtered_and_loaded_once_per_entity")]
    public async Task SuggestNamesAsync_FiltersAndCaches()
    {
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns(
        [
            new GenreDto { Name = "Rock" },
            new GenreDto { Name = "Hard rock" },
            new GenreDto { Name = "Jazz" },
            new GenreDto { Name = "rock" }
        ]);
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);

        IReadOnlyList<string> first = await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, " ro");
        IReadOnlyList<string> second = await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, "jaz");

        Assert.Equal(["Hard rock", "Rock"], first);
        Assert.Equal(["Jazz"], second);
        Assert.Single(_mediator.Sent<GetAllGenresRequest>());
    }

    [Fact(DisplayName = "name_suggestions_are_empty_without_text_or_for_entities_without_names")]
    public async Task SuggestNamesAsync_EmptyTextOrTracks_ReturnsNothingWithoutRequest()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);

        IReadOnlyList<string> empty = await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, "  ");
        IReadOnlyList<string> tracks = await sut.SuggestNamesAsync(SmartPlaylistEntity.Tracks, "a");

        Assert.Empty(empty);
        Assert.Empty(tracks);
        Assert.Empty(_mediator.Sent<GetAllGenresRequest>());
    }

    [Fact(DisplayName = "name_suggestions_stop_after_the_editor_is_closed")]
    public async Task SuggestNamesAsync_AfterClose_ReturnsNothing()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);

        sut.Close();

        Assert.Empty(await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, "ro"));
        Assert.Empty(_mediator.Sent<GetAllGenresRequest>());
    }

    [Fact(DisplayName = "service_lists_distinct_sorted_names_of_artists_albums_and_genres")]
    public async Task GetNamesAsync_ReturnsDistinctSortedNames()
    {
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>().Returns([new ArtistDto { Name = "b" }, new ArtistDto { Name = "A" }, new ArtistDto { Name = "B" }]);
        _mediator.Setup<GetAllAlbumsRequest, IEnumerable<AlbumDto>>().Returns([new AlbumDto { Name = "Z" }, new AlbumDto { Name = " " }]);
        SmartPlaylistEditorService service = new(_mediator, _generator.Object, new Messenger(), NullLogger<SmartPlaylistEditorService>.Instance);

        IReadOnlyList<string> artists = await service.GetNamesAsync(SmartPlaylistEntity.Artists);
        IReadOnlyList<string> albums = await service.GetNamesAsync(SmartPlaylistEntity.Albums);
        IReadOnlyList<string> countries = await service.GetNamesAsync(SmartPlaylistEntity.Countries);

        Assert.Equal(["A", "b"], artists);
        Assert.Equal(["Z"], albums);
        Assert.Empty(countries);
    }

    [Fact(DisplayName = "page_texts_come_from_the_resource_keys")]
    public void Texts_ResolveTheirKeys()
    {
        SmartPlaylistEditorViewModel sut = BuildSut();

        Assert.Equal(SmartPlaylistTextKeys.Create, sut.Texts.Create);
        Assert.Equal(SmartPlaylistTextKeys.Unsaved, sut.Texts.Unsaved);
        Assert.Equal(SmartPlaylistTextKeys.KickerEdit, sut.Texts.KickerEdit);
    }

    [Fact(DisplayName = "a_failed_name_load_is_not_cached")]
    public async Task SuggestNamesAsync_AfterAFailure_LoadsAgainOnTheNextCall()
    {
        int calls = 0;
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns(_ =>
        {
            if (calls++ == 0)
                throw new InvalidOperationException("boom");

            return [new GenreDto { Name = "Rock" }];
        });
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);

        IReadOnlyList<string> failed = await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, "ro");
        IReadOnlyList<string> retried = await sut.SuggestNamesAsync(SmartPlaylistEntity.Genres, "ro");

        Assert.Empty(failed);
        Assert.Equal(["Rock"], retried);
    }

    [Fact(DisplayName = "a_null_selected_value_never_overwrites_the_operator_unit_or_sort")]
    public async Task SelectedValues_WhenControlSendsNull_KeepTheCurrentValues()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        SmartPlaylistSelectionViewModel selection = sut.Selections[0];
        SmartPlaylistOperator op = rule.Operator;
        SmartPlaylistDurationUnit unit = rule.DurationUnit;
        SmartPlaylistSelectBy sort = selection.SortBy;
        string? stored = rule.Value;

        rule.OperatorValue = null;
        rule.DurationUnitValue = null;
        selection.SortValue = null;

        Assert.Equal(op, rule.Operator);
        Assert.Equal(unit, rule.DurationUnit);
        Assert.Equal(sort, selection.SortBy);
        Assert.Equal(stored, rule.Value);
        Assert.False(sut.IsDirty);
    }

    [Theory(DisplayName = "an_emptied_duration_amount_keeps_the_stored_value")]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1d)]
    public async Task DurationAmountInput_WithInvalidValue_KeepsTheStoredDaysAndNotifies(double invalid)
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        string? stored = rule.Value;
        List<string?> raised = [];
        rule.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        rule.DurationAmountInput = invalid;

        Assert.Equal(stored, rule.Value);
        Assert.Contains(nameof(SmartPlaylistRuleViewModel.DurationAmountInput), raised);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "a_huge_duration_amount_is_capped_to_the_longest_duration")]
    public async Task DurationAmountInput_WithHugeValue_StoresTheCap()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        rule.DurationUnit = SmartPlaylistDurationUnit.Years;
        rule.DurationAmountInput = 1e12;

        Assert.Equal(SmartPlaylistRelativeDuration.MaxDays.ToString(System.Globalization.CultureInfo.InvariantCulture), rule.Value);
    }

    [Fact(DisplayName = "accessible_names_tell_the_controls_of_a_rule_and_a_selection_apart")]
    public async Task AccessibleNames_AreDistinct()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];
        SmartPlaylistSelectionViewModel selection = sut.Selections[0];

        Assert.NotEqual(rule.FieldLabel, rule.ValueName);
        Assert.NotEqual(rule.ValueName, rule.UnitName);
        Assert.NotEqual(selection.NameLabel, selection.QuotaName);
        Assert.NotEqual(selection.NameLabel, selection.SortName);
        Assert.NotEqual(selection.QuotaName, selection.SortName);
    }
}