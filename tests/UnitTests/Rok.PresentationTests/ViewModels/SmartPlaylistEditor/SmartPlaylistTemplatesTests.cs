using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public class SmartPlaylistTemplatesTests
{
    private readonly SmartPlaylistTemplates _templates = new();
    private readonly SmartPlaylistRuleCatalog _catalog = new();

    [Theory(DisplayName = "templates_build_expected_groups")]
    [InlineData(SmartPlaylistTemplateId.TopRated, 1, SmartPlaylistSelectBy.Random, true)]
    [InlineData(SmartPlaylistTemplateId.Recent, 1, SmartPlaylistSelectBy.Newest, true)]
    [InlineData(SmartPlaylistTemplateId.Rediscover, 2, SmartPlaylistSelectBy.Random, true)]
    [InlineData(SmartPlaylistTemplateId.NeverPlayed, 1, SmartPlaylistSelectBy.Random, true)]
    [InlineData(SmartPlaylistTemplateId.MostPlayed, 0, SmartPlaylistSelectBy.MostPlayed, true)]
    [InlineData(SmartPlaylistTemplateId.GenreEra, 2, SmartPlaylistSelectBy.Random, false)]
    [InlineData(SmartPlaylistTemplateId.HiddenGems, 2, SmartPlaylistSelectBy.LeastPlayed, true)]
    [InlineData(SmartPlaylistTemplateId.OnRepeat, 1, SmartPlaylistSelectBy.MostPlayed, true)]
    [InlineData(SmartPlaylistTemplateId.FavoriteArtists, 1, SmartPlaylistSelectBy.Random, true)]
    [InlineData(SmartPlaylistTemplateId.Live, 1, SmartPlaylistSelectBy.Random, true)]
    [InlineData(SmartPlaylistTemplateId.Blank, 0, SmartPlaylistSelectBy.Random, true)]
    public void Template_BuildsExpectedGroup(SmartPlaylistTemplateId id, int ruleCount, SmartPlaylistSelectBy sortBy, bool complete)
    {
        // Act
        SmartPlaylistTemplate template = _templates.Get(id);

        // Assert
        Assert.Equal(ruleCount, template.Selection.Rules.Count);
        Assert.Equal(sortBy, template.Selection.SortBy);
        Assert.True(template.Selection.TrackCount >= 1);
        Assert.Equal(template.TrackMaximum, template.Selection.TrackCount);
        Assert.Equal(complete, template.Selection.Rules.All(_catalog.IsComplete));
    }

    [Fact(DisplayName = "templates_list_models_then_start_from_scratch")]
    public void All_ListsTemplatesBlankLast()
    {
        // Assert
        Assert.Equal(Enum.GetValues<SmartPlaylistTemplateId>().Length, _templates.All.Count);
        Assert.Equal(_templates.All.Count, _templates.All.Select(template => template.Id).Distinct().Count());
        Assert.Equal(SmartPlaylistTemplateId.Blank, _templates.All[^1].Id);
        Assert.Empty(_templates.All[^1].Selection.Rules);
    }

    [Fact(DisplayName = "top_rated_template_stores_four_stars_as_greater_than_three")]
    public void TopRated_UsesTheStoredScoreForFourStars()
    {
        // Act
        SmartPlaylistRule rule = _templates.Get(SmartPlaylistTemplateId.TopRated).Selection.Rules.Single();

        // Assert
        Assert.Equal(SmartPlaylistOperator.GreaterThan, rule.Operator);
        Assert.Equal(SmartPlaylistRuleCatalog.ToStoredScore(SmartPlaylistOperator.GreaterThan, 4).ToString(), rule.Value);
    }

    [Fact(DisplayName = "template_rules_only_use_catalog_fields_and_offered_operators")]
    public void TemplateRules_AreExpressibleInTheEditor()
    {
        // Act
        SmartPlaylistRule[] rules = [.. _templates.All.SelectMany(template => template.Selection.Rules)];

        // Assert
        Assert.All(rules, rule =>
        {
            SmartPlaylistFieldDefinition? definition = _catalog.Find(rule.Entity, rule.Field);

            Assert.NotNull(definition);
            Assert.Equal(definition.FieldType, rule.FieldType);
            Assert.Contains(rule.Operator, definition.Operators);
        });
    }
}