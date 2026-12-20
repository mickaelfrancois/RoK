namespace Rok.Application.Options;

/// <summary>Switches that keep a feature hidden until it is ready; bound from the <c>Features</c> section.</summary>
public sealed class FeatureOptions
{
    /// <summary>Shows the "Replace with a rip" action on the Quality page albums and in the menu of the album page.</summary>
    public bool ReplaceAlbumFromRip { get; set; }
}