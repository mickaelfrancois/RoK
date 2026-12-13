using Rok.ViewModels.LibraryHealth;
using Rok.ViewModels.Options;

namespace Rok.Services;

/// <summary>
/// Keeps where the user was on the options page when leaving it, so a back navigation from an album or an artist opened
/// from the library health section returns to that section and list position instead of the first section.
/// </summary>
public sealed class OptionsNavigationState
{
    /// <summary>Gets or sets the section on screen when the page was left.</summary>
    public EOptionsSection Section { get; set; }

    /// <summary>Gets or sets the state of the library health section when the page was left.</summary>
    public LibraryHealthViewState? Health { get; set; }
}