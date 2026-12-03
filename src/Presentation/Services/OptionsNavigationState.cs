using Rok.ViewModels.LibraryHealth;

namespace Rok.Services;

/// <summary>
/// Keeps where the user was on the options page when leaving it, so a back navigation from an album or an artist opened
/// from the library health tab returns to that tab, section and list position instead of the first tab.
/// </summary>
public sealed class OptionsNavigationState
{
    /// <summary>Gets or sets the tab on screen when the page was left.</summary>
    public int SelectedTab { get; set; }

    /// <summary>Gets or sets the state of the library health tab when the page was left.</summary>
    public LibraryHealthViewState? Health { get; set; }
}