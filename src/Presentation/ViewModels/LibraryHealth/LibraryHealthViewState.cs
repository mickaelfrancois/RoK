using Rok.Application.Features.LibraryHealth;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>Where the user was on the library health tab, kept so a back navigation returns to the same place.</summary>
/// <param name="Section">The section on screen.</param>
/// <param name="TagFilter">The incomplete tags pill.</param>
/// <param name="ArtistFilter">The artists pill.</param>
/// <param name="ConsistencyFilter">The consistency pill.</param>
/// <param name="QualityFilter">The quality pill; null when every kind is listed.</param>
/// <param name="FirstVisibleIndex">The first item visible in the list on screen.</param>
/// <param name="SearchText">The text that filters the lists.</param>
public sealed record LibraryHealthViewState(
    ELibraryHealthSection Section,
    EIncompleteTagKind TagFilter,
    EArtistFilter ArtistFilter,
    EConsistencyFilter ConsistencyFilter,
    EQualityIssueKind? QualityFilter,
    int FirstVisibleIndex = 0,
    string SearchText = "");