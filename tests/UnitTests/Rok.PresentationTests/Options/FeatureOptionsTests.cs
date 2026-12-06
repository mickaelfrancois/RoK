using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rok.Application.Options;

namespace Rok.PresentationTests.Options;

public class FeatureOptionsTests
{
    [Fact(DisplayName = "replace_album_from_rip_binds_true_from_features_section")]
    public void ReplaceAlbumFromRip_BindsTrueFromFeaturesSection()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Features:ReplaceAlbumFromRip"] = "true" })
            .Build();

        // Act
        FeatureOptions options = Resolve(config);

        // Assert
        Assert.True(options.ReplaceAlbumFromRip);
    }

    [Fact(DisplayName = "replace_album_from_rip_is_false_when_features_section_is_absent")]
    public void ReplaceAlbumFromRip_IsFalseWhenFeaturesSectionIsAbsent()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder().Build();

        // Act
        FeatureOptions options = Resolve(config);

        // Assert
        Assert.False(options.ReplaceAlbumFromRip);
    }

    private static FeatureOptions Resolve(IConfiguration config)
    {
        ServiceCollection services = new();
        services.Configure<FeatureOptions>(config.GetSection("Features"));

        using ServiceProvider provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<FeatureOptions>>().Value;
    }
}