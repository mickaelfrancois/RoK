using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Messages;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;
using Rok.ViewModels.SmartPlaylistEditor.Services;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public sealed class SmartPlaylistEditorViewModelTests : IDisposable
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlaylistService> _generator = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly FakeTimeProvider _time = new();
    private readonly RecordingNavigationService _navigation = new();
    private readonly List<PlaylistUpdatedMessage> _messages = [];
    private readonly IDisposable _subscription;

    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<string> Calls { get; } = [];

        public override void NavigateToSmartPlaylist(long playlistId) => Calls.Add($"smart:{playlistId}");

        public override void NavigateToSmartPlaylistEditor(long? playlistId) => Calls.Add($"editor:{playlistId}");

        public override void NavigateToPlaylists() => Calls.Add("playlists");

        public override void RemoveLastEntry() => Calls.Add("remove");

        public override void GoBack() => Calls.Add("back");
    }

    public SmartPlaylistEditorViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _mediator.Setup<CountPlaylistTracksRequest, int>().Returns(7);
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Ok(42));
        _mediator.Setup<CreatePlaylistTracksRequest, Unit>().Returns(Unit.Value);
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ReturnsAsync(() => Tracks(3));
        _subscription = _messenger.Subscribe<PlaylistUpdatedMessage>(message => _messages.Add(message));
    }

    public void Dispose() => _subscription.Dispose();

    private static PlaylistTracksDto Tracks(int count) => new()
    {
        Tracks = [.. Enumerable.Range(1, count).Select(i => new TrackDto { Id = i, Title = $"t{i}", Duration = 100 })]
    };

    private static PlaylistFilterDto Filter(
        SmartPlaylistEntity entity,
        SmartPlaylistField field,
        SmartPlaylistFieldType fieldType,
        SmartPlaylistOperator op,
        string value) => new()
        {
            Entity = entity,
            Field = field,
            FieldType = fieldType,
            Operator = op,
            Value = value
        };

    private static PlaylistGroupDto Group(string name, int position, int trackCount, SmartPlaylistSelectBy sortBy, params PlaylistFilterDto[] filters) => new()
    {
        Name = name,
        Position = position,
        TrackCount = trackCount,
        SortBy = sortBy,
        Filters = [.. filters]
    };

    private static PlaylistHeaderDto Seed(string name) => name switch
    {
        "radio" => new PlaylistHeaderDto
        {
            Id = 5,
            Name = "Radio",
            Type = (int)PlaylistType.Smart,
            TrackMaximum = 100,
            Duration = 1234,
            TrackCount = 9,
            Picture = "pic",
            ShuffleOnPlay = true,
            RefreshOnPlay = true,
            Groups =
            [
                Group("New tracks", 0, 5, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "90")),
                Group("Best of", 1, 1, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0"))
            ]
        },
        "bestof" => new PlaylistHeaderDto
        {
            Id = 6,
            Name = "Best of",
            Type = (int)PlaylistType.Smart,
            TrackMaximum = 100,
            Groups =
            [
                Group("Best of least played", 0, 10, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0")),
                Group("Best of most played", 1, 2, SmartPlaylistSelectBy.MostPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0"))
            ]
        },
        "year" => new PlaylistHeaderDto
        {
            Id = 7,
            Name = "Album of the year",
            Type = (int)PlaylistType.Smart,
            TrackMaximum = 60,
            Duration = 1234,
            TrackCount = 9,
            Picture = "pic",
            ShuffleOnPlay = true,
            Groups =
            [
                Group("Album of the year", 0, 10, SmartPlaylistSelectBy.Random,
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Equals, "2025"))
            ]
        },
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private SmartPlaylistEditorViewModel BuildSut() => new(
        new SmartPlaylistEditorService(_mediator, _generator.Object, _messenger, NullLogger<SmartPlaylistEditorService>.Instance),
        _navigation,
        _resources.Object,
        new SmartPlaylistRuleCatalog(),
        new SmartPlaylistRuleMapper(),
        new SmartPlaylistTemplates(),
        _messenger,
        _time,
        NullLogger<SmartPlaylistEditorViewModel>.Instance);

    private async Task<SmartPlaylistEditorViewModel> OpenAsync(PlaylistHeaderDto playlist)
    {
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Ok(playlist));

        SmartPlaylistEditorViewModel sut = BuildSut();

        await sut.InitializeAsync(new SmartPlaylistEditorOpenArgs(playlist.Id));
        await sut.WaitForPreviewAsync();

        return sut;
    }

    private async Task<SmartPlaylistEditorViewModel> StartFromTemplateAsync(SmartPlaylistTemplateId id)
    {
        SmartPlaylistEditorViewModel sut = BuildSut();

        await sut.InitializeAsync(null);
        sut.SelectTemplateCommand.Execute(sut.TemplateOptions.Single(option => option.Template.Id == id));
        await sut.WaitForPreviewAsync();

        return sut;
    }

    [Fact(DisplayName = "opening_creation_writes_nothing")]
    public async Task InitializeAsync_WithoutPlaylist_WritesNothing()
    {
        SmartPlaylistEditorViewModel sut = BuildSut();

        await sut.InitializeAsync(new SmartPlaylistEditorOpenArgs());
        await sut.WaitForPreviewAsync();

        Assert.Equal(SmartPlaylistEditorStep.Template, sut.Step);
        Assert.True(sut.IsNew);
        Assert.Empty(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Empty(_messages);
    }

    [Fact(DisplayName = "choosing_a_template_writes_nothing_and_starts_the_preview")]
    public async Task SelectTemplate_WritesNothingAndRefreshesPreview()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        Assert.Equal(SmartPlaylistEditorStep.Rules, sut.Step);
        Assert.Equal("smartEditorTemplateTopRatedName", sut.Name);
        Assert.Equal(7, sut.MatchingCount);
        Assert.Equal(3, sut.RetainedCount);
        Assert.False(sut.IsDirty);
        Assert.Empty(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "cancel_creation_navigates_back_without_writing")]
    public async Task Cancel_NavigatesBackWithoutWriting()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.CancelCommand.Execute(null);

        Assert.Equal(["back"], _navigation.Calls);
        Assert.Empty(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Empty(_messages);
    }

    [Fact(DisplayName = "create_sends_one_request_with_rules_limit_and_refresh")]
    public async Task Create_SendsOneRequestWithRulesLimitAndRefresh()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        sut.RefreshOnPlay = true;

        await sut.CreateCommand.ExecuteAsync(null);

        CreatePlaylistRequest created = Assert.Single(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Equal((int)PlaylistType.Smart, created.Type);
        Assert.Equal("smartEditorTemplateTopRatedName", created.Name);
        Assert.Equal(50, created.TrackMaximum);
        Assert.True(created.RefreshOnPlay);
        Assert.False(created.ShuffleOnPlay);

        PlaylistGroupDto group = Assert.Single(created.Groups);
        PlaylistFilterDto filter = Assert.Single(group.Filters);
        Assert.Equal(SmartPlaylistField.Score, filter.Field);
        Assert.Equal(SmartPlaylistOperator.GreaterThan, filter.Operator);
        Assert.Equal("3", filter.Value);

        CreatePlaylistTracksRequest tracks = Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Equal(42, tracks.PlaylistId);
        Assert.Equal([1L, 2L, 3L], tracks.Tracks.Select(t => t.TrackId));
        Assert.Equal([1, 2, 3], tracks.Tracks.Select(t => t.Position));

        PlaylistUpdatedMessage message = Assert.Single(_messages);
        Assert.Equal(42, message.Id);
        Assert.Equal(ActionType.Add, message.Action);
        Assert.Equal(["smart:42", "remove"], _navigation.Calls);
        _generator.Verify(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>()), Times.Once);
    }

    [Fact(DisplayName = "create_regenerates_the_tracks_when_the_preview_is_out_of_date")]
    public async Task Create_WithPendingChange_GeneratesTracksForCurrentRules()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        sut.Selections[0].Rules[0].Stars = 5;

        await sut.CreateCommand.ExecuteAsync(null);

        CreatePlaylistRequest created = Assert.Single(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Equal("4", created.Groups[0].Filters[0].Value);
        _generator.Verify(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>()), Times.Exactly(2));
        Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "failed_create_stays_on_the_editor")]
    public async Task Create_WhenRequestFails_DoesNotNavigate()
    {
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Fail(new OperationError("playlist.create_failed", "no")));
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        await sut.CreateCommand.ExecuteAsync(null);

        Assert.Empty(_navigation.Calls);
        Assert.Empty(_messages);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.False(sut.IsBusy);
    }

    [Fact(DisplayName = "create_is_disabled_while_a_rule_is_incomplete")]
    public async Task Create_WithIncompleteRule_IsDisabledAndRuleIsNotCounted()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);

        Assert.True(sut.HasIncompleteRule);
        Assert.False(sut.CreateCommand.CanExecute(null));
        Assert.Empty(_mediator.Sent<CountPlaylistTracksRequest>().Last().Group.Filters);
    }

    [Fact(DisplayName = "create_becomes_enabled_once_every_rule_is_complete")]
    public async Task Create_AfterCompletingRules_IsEnabled()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);
        SmartPlaylistRuleViewModel genre = sut.Selections[0].Rules[0];
        SmartPlaylistRuleViewModel year = sut.Selections[0].Rules[1];

        genre.AddTokenCommand.Execute("Rock");
        year.Value = "1990";
        year.Value2 = "1999";

        Assert.False(sut.HasIncompleteRule);
        Assert.True(sut.CreateCommand.CanExecute(null));
    }

    [Fact(DisplayName = "create_is_disabled_when_the_name_is_blank")]
    public async Task Create_WithBlankName_IsDisabled()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.Name = "  ";

        Assert.False(sut.CreateCommand.CanExecute(null));
    }

    [Fact(DisplayName = "preview_count_refreshes_after_debounce_when_rule_changes")]
    public async Task RuleChange_RefreshesCountAfterDebounce()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        _mediator.Setup<CountPlaylistTracksRequest, int>().Returns(12);

        sut.Selections[0].Rules[0].Stars = 5;
        _time.Advance(TimeSpan.FromMilliseconds(299));

        Assert.Single(_mediator.Sent<CountPlaylistTracksRequest>());
        Assert.Equal(7, sut.MatchingCount);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await sut.WaitForPreviewAsync();

        Assert.Equal(2, _mediator.Sent<CountPlaylistTracksRequest>().Count);
        Assert.Equal(12, sut.MatchingCount);
        Assert.Equal("4", _mediator.Sent<CountPlaylistTracksRequest>().Last().Group.Filters[0].Value);
    }

    [Fact(DisplayName = "quick_changes_send_a_single_count")]
    public async Task RapidChanges_SendOneCount()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.Selections[0].Rules[0].Stars = 5;
        _time.Advance(TimeSpan.FromMilliseconds(200));
        sut.Selections[0].Rules[0].Stars = 2;
        _time.Advance(TimeSpan.FromMilliseconds(200));

        Assert.Single(_mediator.Sent<CountPlaylistTracksRequest>());

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await sut.WaitForPreviewAsync();

        Assert.Equal(2, _mediator.Sent<CountPlaylistTracksRequest>().Count);
        Assert.Equal("1", _mediator.Sent<CountPlaylistTracksRequest>().Last().Group.Filters[0].Value);
    }

    [Fact(DisplayName = "stale_preview_result_is_discarded")]
    public async Task StalePreview_IsNotApplied()
    {
        TaskCompletionSource<PlaylistTracksDto> first = new();
        _generator.SetupSequence(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>()))
            .Returns(first.Task)
            .ReturnsAsync(Tracks(3));

        SmartPlaylistEditorViewModel sut = BuildSut();
        await sut.InitializeAsync(null);
        sut.SelectTemplateCommand.Execute(sut.TemplateOptions.Single(option => option.Template.Id == SmartPlaylistTemplateId.TopRated));

        sut.Selections[0].Rules[0].Stars = 5;
        first.SetResult(Tracks(1));
        _time.Advance(TimeSpan.FromMilliseconds(300));
        await sut.WaitForPreviewAsync();

        Assert.Equal(3, sut.RetainedCount);
        Assert.Equal(3, sut.PreviewTracks.Count);
    }

    [Fact(DisplayName = "name_change_does_not_refresh_the_preview")]
    public async Task NameChange_DoesNotCount()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.Name = "Another name";
        _time.Advance(TimeSpan.FromSeconds(1));
        await sut.WaitForPreviewAsync();

        Assert.Single(_mediator.Sent<CountPlaylistTracksRequest>());
        Assert.True(sut.IsDirty);
    }

    [Fact(DisplayName = "reroll_regenerates_preview_without_recount")]
    public async Task Reroll_GeneratesAgainWithoutCounting()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.RerollCommand.Execute(null);
        await sut.WaitForPreviewAsync();

        _generator.Verify(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>()), Times.Exactly(2));
        Assert.Single(_mediator.Sent<CountPlaylistTracksRequest>());
    }

    [Fact(DisplayName = "preview_failure_is_logged_and_keeps_the_editor_usable")]
    public async Task Preview_WhenGenerationThrows_DoesNotCrash()
    {
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ThrowsAsync(new InvalidOperationException("boom"));

        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        Assert.False(sut.IsPreviewLoading);
        Assert.Equal(SmartPlaylistEditorStep.Rules, sut.Step);
    }

    [Theory(DisplayName = "opening_existing_playlist_is_not_dirty")]
    [InlineData("radio")]
    [InlineData("bestof")]
    [InlineData("year")]
    public async Task InitializeAsync_WithExistingPlaylist_IsNotDirty(string seed)
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed(seed));

        Assert.False(sut.IsDirty);
        Assert.False(sut.IsNew);
        Assert.Equal(SmartPlaylistEditorStep.Rules, sut.Step);
        Assert.Empty(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<CreatePlaylistRequest>());
    }

    [Fact(DisplayName = "opening_existing_playlist_counts_every_selection")]
    public async Task InitializeAsync_WithTwoSelections_CountsEachOne()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("radio"));

        Assert.False(sut.IsSingleSelection);
        Assert.Equal(2, _mediator.Sent<CountPlaylistTracksRequest>().Count);
        Assert.Equal(14, sut.MatchingCount);
    }

    [Fact(DisplayName = "opening_a_missing_playlist_goes_back")]
    public async Task InitializeAsync_WhenPlaylistCannotBeLoaded_GoesBack()
    {
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Fail(NotFoundError.ForEntity("Playlist", 5)));
        SmartPlaylistEditorViewModel sut = BuildSut();

        await sut.InitializeAsync(new SmartPlaylistEditorOpenArgs(5));

        Assert.Equal(["back"], _navigation.Calls);
    }

    [Fact(DisplayName = "editing_a_rule_sets_dirty_and_save_clears_it")]
    public async Task Save_AfterEditingRule_KeepsStatisticsAndClearsDirty()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.Selections[0].Rules[0].Value = "2024";

        Assert.True(sut.IsDirty);

        await sut.SaveCommand.ExecuteAsync(null);

        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal(7, update.Id);
        Assert.Equal(300, update.Duration);
        Assert.Equal(3, update.TrackCount);
        Assert.Equal("pic", update.Picture);
        Assert.True(update.ShuffleOnPlay);
        Assert.Equal(60, update.TrackMaximum);
        Assert.Equal("2024", update.Groups[0].Filters[0].Value);
        Assert.False(sut.IsDirty);
        Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
        PlaylistUpdatedMessage message = Assert.Single(_messages);
        Assert.Equal(ActionType.Update, message.Action);
        Assert.Equal(["back"], _navigation.Calls);
    }

    [Fact(DisplayName = "save_keeps_the_tracks_when_only_the_name_changed")]
    public async Task Save_AfterRenaming_DoesNotReplaceTracks()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal("Renamed", update.Name);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "save_replaces_the_tracks_when_the_limit_changed")]
    public async Task Save_AfterChangingLimit_ReplacesTracks()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.TrackMaximum = 30;
        await sut.SaveCommand.ExecuteAsync(null);

        Assert.Equal(30, Assert.Single(_mediator.Sent<UpdatePlaylistRequest>()).TrackMaximum);
        Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "failed_save_stays_on_the_editor")]
    public async Task Save_WhenRequestFails_DoesNotNavigate()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Fail(new OperationError("playlist.update_failed", "no")));
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        Assert.Empty(_navigation.Calls);
        Assert.Empty(_messages);
        Assert.True(sut.IsDirty);
    }

    [Fact(DisplayName = "failed_save_tells_the_user")]
    public async Task Save_WhenRequestFails_SendsAnErrorNotification()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Fail(new OperationError("playlist.update_failed", "no")));
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));
        List<ShowNotificationMessage> notifications = [];
        using IDisposable subscription = _messenger.Subscribe<ShowNotificationMessage>(notifications.Add);

        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        ShowNotificationMessage notification = Assert.Single(notifications);
        Assert.Equal(SmartPlaylistTextKeys.SaveFailed, notification.Message);
        Assert.Equal(NotificationType.Error, notification.Type);
    }

    [Fact(DisplayName = "failed_create_tells_the_user")]
    public async Task Create_WhenRequestFails_SendsAnErrorNotification()
    {
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Fail(new OperationError("playlist.create_failed", "no")));
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        List<ShowNotificationMessage> notifications = [];
        using IDisposable subscription = _messenger.Subscribe<ShowNotificationMessage>(notifications.Add);

        await sut.CreateCommand.ExecuteAsync(null);

        ShowNotificationMessage notification = Assert.Single(notifications);
        Assert.Equal(SmartPlaylistTextKeys.CreateFailed, notification.Message);
        Assert.Equal(NotificationType.Error, notification.Type);
    }

    [Fact(DisplayName = "save_stores_the_previewed_tracks_after_a_reroll_without_rule_changes")]
    public async Task Save_AfterRerollWithoutRuleChange_ReplacesTracksWithThePreview()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.RerollCommand.Execute(null);
        await sut.WaitForPreviewAsync();
        await sut.SaveCommand.ExecuteAsync(null);

        Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "saving_multi_group_playlist_untouched_keeps_groups_json")]
    public async Task Save_WithoutChange_KeepsGroupsJsonAndLimit()
    {
        PlaylistHeaderDto radio = Seed("radio");
        string expectedJson = JsonSerializer.Serialize(radio.Groups);
        SmartPlaylistEditorViewModel sut = await OpenAsync(radio);

        await sut.SaveCommand.ExecuteAsync(null);

        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal(expectedJson, JsonSerializer.Serialize(update.Groups));
        Assert.Equal(100, update.TrackMaximum);
        Assert.True(update.RefreshOnPlay);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "single_group_limit_never_writes_zero_track_count")]
    public async Task Save_SingleGroupWithZeroQuota_WritesTrackMaximum()
    {
        PlaylistHeaderDto playlist = Seed("year");
        playlist.Groups[0].TrackCount = 0;
        SmartPlaylistEditorViewModel sut = await OpenAsync(playlist);

        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        Assert.Equal(60, Assert.Single(_mediator.Sent<UpdatePlaylistRequest>()).Groups[0].TrackCount);
    }

    [Fact(DisplayName = "single_group_keeps_a_positive_quota")]
    public async Task Save_SingleGroupWithPositiveQuota_KeepsQuota()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));

        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        Assert.Equal(10, Assert.Single(_mediator.Sent<UpdatePlaylistRequest>()).Groups[0].TrackCount);
    }

    [Fact(DisplayName = "new_selection_takes_the_track_maximum_as_quota")]
    public async Task AddSelection_NewGroupQuotaIsTrackMaximum()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        sut.TrackMaximum = 80;

        sut.AddSelectionCommand.Execute(null);

        Assert.Equal(2, sut.Selections.Count);
        Assert.False(sut.IsSingleSelection);
        Assert.Equal(80, sut.Selections[1].TrackCount);
        Assert.Equal(1, sut.Selections[1].Position);
        Assert.True(sut.Selections[1].HasNoRules);
    }

    [Fact(DisplayName = "last_selection_cannot_be_removed")]
    public async Task RemoveSelection_WithSingleSelection_Keeps()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.RemoveSelectionCommand.Execute(sut.Selections[0]);

        Assert.Single(sut.Selections);
    }

    [Fact(DisplayName = "removing_the_last_rule_is_allowed_and_means_the_whole_library")]
    public async Task RemoveRule_LastRule_LeavesNoRule()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.Selections[0].Rules[0].RemoveCommand.Execute(null);

        Assert.True(sut.Selections[0].HasNoRules);
        Assert.False(sut.HasIncompleteRule);
        Assert.True(sut.CreateCommand.CanExecute(null));
    }

    [Fact(DisplayName = "adding_a_rule_uses_the_default_value_of_the_field")]
    public async Task AddRule_StartsWithUsableDefault()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Blank);
        SmartPlaylistRuleCatalog catalog = new();

        sut.Selections[0].AddRuleCommand.Execute(catalog.Find(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score));

        SmartPlaylistRuleViewModel rule = Assert.Single(sut.Selections[0].Rules);
        Assert.True(rule.IsComplete);
        Assert.Equal(4, rule.Stars);
        Assert.True(sut.IsDirty);
    }

    [Fact(DisplayName = "two_name_rules_on_the_same_entity_show_the_or_legend")]
    public async Task NameRules_OnSameEntity_ShowLegend()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Blank);
        SmartPlaylistRuleCatalog catalog = new();
        SmartPlaylistFieldDefinition genreName = catalog.Find(SmartPlaylistEntity.Genres, SmartPlaylistField.Name)!;

        sut.Selections[0].AddRuleCommand.Execute(genreName);

        Assert.False(sut.Selections[0].ShowNameRulesOrLegend);

        sut.Selections[0].AddRuleCommand.Execute(genreName);

        Assert.True(sut.Selections[0].ShowNameRulesOrLegend);
    }

    [Fact(DisplayName = "two_exclusion_name_rules_do_not_show_the_or_legend")]
    public async Task NameRules_TwoExclusions_HideLegend()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Blank);
        SmartPlaylistRuleCatalog catalog = new();
        SmartPlaylistFieldDefinition genreName = catalog.Find(SmartPlaylistEntity.Genres, SmartPlaylistField.Name)!;

        sut.Selections[0].AddRuleCommand.Execute(genreName);
        sut.Selections[0].AddRuleCommand.Execute(genreName);
        sut.Selections[0].Rules[0].Operator = SmartPlaylistOperator.NotEquals;
        sut.Selections[0].Rules[1].Operator = SmartPlaylistOperator.NotContains;

        Assert.False(sut.Selections[0].ShowNameRulesOrLegend);
    }

    [Fact(DisplayName = "the_or_legend_follows_the_operator_of_the_second_name_rule")]
    public async Task NameRules_ChangingOperator_RefreshesLegend()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Blank);
        SmartPlaylistRuleCatalog catalog = new();
        SmartPlaylistFieldDefinition genreName = catalog.Find(SmartPlaylistEntity.Genres, SmartPlaylistField.Name)!;

        sut.Selections[0].AddRuleCommand.Execute(genreName);
        sut.Selections[0].AddRuleCommand.Execute(genreName);
        sut.Selections[0].Rules[1].Operator = SmartPlaylistOperator.NotEquals;

        Assert.False(sut.Selections[0].ShowNameRulesOrLegend);

        sut.Selections[0].Rules[1].Operator = SmartPlaylistOperator.Contains;

        Assert.True(sut.Selections[0].ShowNameRulesOrLegend);
    }

    [Fact(DisplayName = "changing_the_comparison_keeps_the_stars_shown")]
    public async Task RuleOperator_StarsComparisonChange_KeepsDisplayedStars()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        Assert.Equal(4, rule.Stars);

        rule.Operator = SmartPlaylistOperator.Equals;

        Assert.Equal(4, rule.Stars);
        Assert.Equal("4", rule.Value);
    }

    [Fact(DisplayName = "switching_a_name_rule_between_is_one_of_and_contains_keeps_the_text")]
    public async Task RuleOperator_NameRule_MovesBetweenTokensAndText()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.GenreEra);
        SmartPlaylistRuleViewModel genre = sut.Selections[0].Rules[0];

        genre.AddTokenCommand.Execute("Rock");
        genre.AddTokenCommand.Execute("rock");
        genre.AddTokenCommand.Execute(" ");

        Assert.Equal(["Rock"], genre.Tokens);

        genre.Operator = SmartPlaylistOperator.Contains;

        Assert.Empty(genre.Tokens);
        Assert.Equal("Rock", genre.Value);
        Assert.True(genre.IsComplete);

        genre.Operator = SmartPlaylistOperator.Equals;

        Assert.Equal(["Rock"], genre.Tokens);
        Assert.Null(genre.Value);
        Assert.Equal(SmartPlaylistValueKind.Tokens, genre.ValueKind);
    }

    [Fact(DisplayName = "relative_date_rule_stores_days_from_amount_and_unit")]
    public async Task RuleDuration_AmountAndUnit_WriteDays()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.Recent);
        SmartPlaylistRuleViewModel rule = sut.Selections[0].Rules[0];

        Assert.Equal(1, rule.DurationAmount);
        Assert.Equal(SmartPlaylistDurationUnit.Months, rule.DurationUnit);

        rule.DurationUnit = SmartPlaylistDurationUnit.Weeks;

        Assert.Equal("7", rule.Value);

        rule.DurationAmount = 3;

        Assert.Equal("21", rule.Value);
    }

    [Fact(DisplayName = "stale_legacy_comparison_stays_in_the_offered_list")]
    public async Task OperatorOptions_LegacyComparison_IsListed()
    {
        PlaylistHeaderDto playlist = Seed("year");
        playlist.Groups[0].Filters.Add(Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.Between, "10"));
        SmartPlaylistEditorViewModel sut = await OpenAsync(playlist);

        SmartPlaylistRuleViewModel legacy = sut.Selections[0].Rules[1];

        Assert.Contains(legacy.OperatorOptions, option => option.Operator == SmartPlaylistOperator.Between);
        Assert.Equal(legacy.Definition!.Comparisons.Count, legacy.OperatorOptions.Count);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "closing_the_editor_stops_pending_refreshes")]
    public async Task Close_CancelsPendingDebounce()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);

        sut.Selections[0].Rules[0].Stars = 5;
        sut.Close();
        _time.Advance(TimeSpan.FromSeconds(1));
        await sut.WaitForPreviewAsync();

        Assert.Single(_mediator.Sent<CountPlaylistTracksRequest>());
    }

    [Fact(DisplayName = "save_keeps_the_stored_tracks_when_the_generation_fails")]
    public async Task Save_WhenGenerationFails_KeepsTheStoredTracksAndSavesTheFields()
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ThrowsAsync(new InvalidOperationException("boom"));

        sut.TrackMaximum = 30;
        sut.Name = "Renamed";
        await sut.SaveCommand.ExecuteAsync(null);

        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal("Renamed", update.Name);
        Assert.Equal(30, update.TrackMaximum);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Equal(["back"], _navigation.Calls);
    }

    [Fact(DisplayName = "create_stores_no_tracks_when_the_generation_fails")]
    public async Task Create_WhenGenerationFails_CreatesThePlaylistWithoutTracks()
    {
        SmartPlaylistEditorViewModel sut = await StartFromTemplateAsync(SmartPlaylistTemplateId.TopRated);
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ThrowsAsync(new InvalidOperationException("boom"));

        sut.TrackMaximum = 30;
        await sut.CreateCommand.ExecuteAsync(null);

        Assert.Single(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Theory(DisplayName = "an_emptied_or_invalid_limit_keeps_the_previous_value")]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(int.MinValue)]
    public async Task TrackMaximum_WithInvalidValue_KeepsThePreviousValueAndNotifies(int invalid)
    {
        SmartPlaylistEditorViewModel sut = await OpenAsync(Seed("year"));
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        sut.TrackMaximum = invalid;

        Assert.Equal(60, sut.TrackMaximum);
        Assert.Contains(nameof(SmartPlaylistEditorViewModel.TrackMaximum), raised);
        Assert.False(sut.IsDirty);
    }
}