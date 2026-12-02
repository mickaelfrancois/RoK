using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Services;
using Rok.ViewModels.SmartPlaylistEditor;
using Rok.ViewModels.SmartPlaylistEditor.Services;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

/// <summary>Mix mode of the editor: how the selections add up, fold and fall back to a single one, and how the preview is written.</summary>
public sealed class SmartPlaylistEditorMixModeTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlaylistService> _generator = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly FakeTimeProvider _time = new();

    public SmartPlaylistEditorMixModeTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.MixTotal)).Returns("{0} tracks");
        _resources.Setup(r => r.GetString(SmartPlaylistTextKeys.MixSpread)).Returns("across {0} selections");
        _mediator.Setup<CountPlaylistTracksRequest, int>().Returns(7);
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ReturnsAsync(new PlaylistTracksDto());
    }

    private async Task<SmartPlaylistEditorViewModel> StartAsync()
    {
        SmartPlaylistEditorViewModel sut = new(
            new SmartPlaylistEditorService(_mediator, _generator.Object, new Messenger(), NullLogger<SmartPlaylistEditorService>.Instance),
            new NavigationService(Mock.Of<ITelemetryClient>()),
            _resources.Object,
            new SmartPlaylistRuleCatalog(),
            new SmartPlaylistRuleMapper(),
            new SmartPlaylistTemplates(),
            new Messenger(),
            _time,
            NullLogger<SmartPlaylistEditorViewModel>.Instance);

        await sut.InitializeAsync(null);
        sut.SelectTemplateCommand.Execute(sut.TemplateOptions[0]);
        await sut.WaitForPreviewAsync();

        return sut;
    }

    [Fact(DisplayName = "mix_header_adds_up_the_quotas_and_counts_the_selections")]
    public async Task MixTexts_SumTheQuotasAndCountTheSelections()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();
        sut.AddSelectionCommand.Execute(null);
        sut.Selections[0].TrackCount = 20;
        sut.Selections[1].TrackCount = 5;

        Assert.Equal(25, sut.TotalSelectionTracks);
        Assert.Equal("25 tracks", sut.MixTotalText);
        Assert.Equal("across 2 selections", sut.MixSpreadText);
    }

    [Fact(DisplayName = "mix_header_is_notified_when_a_quota_or_the_selections_change")]
    public async Task MixTexts_AreNotifiedOnChanges()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();
        sut.AddSelectionCommand.Execute(null);
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        sut.Selections[1].TrackCount = 3;
        sut.AddSelectionCommand.Execute(null);

        Assert.Contains(nameof(SmartPlaylistEditorViewModel.TotalSelectionTracks), raised);
        Assert.Contains(nameof(SmartPlaylistEditorViewModel.MixSpreadText), raised);
    }

    [Fact(DisplayName = "selections_get_a_distinct_color_in_order")]
    public async Task Selections_GetDistinctColorsInOrder()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();
        sut.AddSelectionCommand.Execute(null);
        sut.AddSelectionCommand.Execute(null);

        Assert.Equal([0, 1, 2], sut.Selections.Select(selection => selection.Index));
        Assert.Equal(3, sut.Selections.Select(selection => selection.AccentColor).Distinct().Count());
    }

    [Fact(DisplayName = "using_a_single_selection_keeps_only_the_first_one")]
    public async Task UseSingleSelection_KeepsTheFirstSelection()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();
        SmartPlaylistSelectionViewModel first = sut.Selections[0];
        sut.AddSelectionCommand.Execute(null);
        sut.AddSelectionCommand.Execute(null);

        sut.UseSingleSelectionCommand.Execute(null);

        Assert.Same(first, Assert.Single(sut.Selections));
        Assert.True(sut.IsSingleSelection);
        Assert.False(sut.IsMultiSelection);
        Assert.Equal(sut.TrackMaximum, first.TrackCount);
    }

    [Fact(DisplayName = "using_a_single_selection_with_one_selection_changes_nothing")]
    public async Task UseSingleSelection_WithOneSelection_ChangesNothing()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();

        sut.UseSingleSelectionCommand.Execute(null);

        Assert.Single(sut.Selections);
        Assert.False(sut.IsDirty);
    }

    [Fact(DisplayName = "folding_a_selection_toggles_its_state_glyph_and_label")]
    public async Task ToggleExpanded_FlipsStateGlyphAndLabel()
    {
        SmartPlaylistEditorViewModel sut = await StartAsync();
        SmartPlaylistSelectionViewModel selection = sut.Selections[0];
        string expandedGlyph = selection.ExpandGlyph;
        string expandedLabel = selection.ToggleLabel;

        selection.ToggleExpandedCommand.Execute(null);

        Assert.True(expandedGlyph != selection.ExpandGlyph);
        Assert.True(expandedLabel != selection.ToggleLabel);
        Assert.False(selection.IsExpanded);
    }

    [Theory(DisplayName = "track_duration_is_written_as_minutes_and_seconds_or_with_hours")]
    [InlineData(329, "5:29")]
    [InlineData(0, "0:00")]
    [InlineData(61, "1:01")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3725, "1:02:05")]
    public void FormatTrackDuration_WritesMinutesSecondsOrHours(long seconds, string expected)
    {
        Assert.Equal(expected, SmartPlaylistPreviewRow.FormatTrackDuration(seconds));
    }

    [Fact(DisplayName = "preview_rows_are_ranked_from_one_with_their_duration")]
    public async Task PreviewTracks_AreRankedWithTheirDuration()
    {
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>())).ReturnsAsync(new PlaylistTracksDto
        {
            Tracks =
            [
                new TrackDto { Title = "First", ArtistName = "A", Duration = 329 },
                new TrackDto { Title = "Second", ArtistName = "B", Duration = 61 }
            ]
        });

        SmartPlaylistEditorViewModel sut = await StartAsync();

        Assert.Equal(["1:First:A:5:29", "2:Second:B:1:01"], sut.PreviewTracks.Select(row => $"{row.Rank}:{row.Title}:{row.ArtistName}:{row.DurationText}"));
    }
}