using Rok.Application.Features.LibraryHealth;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>Where the user was on the library health tab, kept so a back navigation returns to the same place.</summary>
/// <param name="Section">The section on screen.</param>
/// <param name="DuplicateFilter">The duplicates pill.</param>
/// <param name="TagFilter">The incomplete tags pill.</param>
/// <param name="ArtistFilter">The artists pill.</param>
/// <param name="ConsistencyFilter">The consistency pill.</param>
/// <param name="FirstVisibleIndex">The first item visible in the list on screen.</param>
public sealed record LibraryHealthViewState(
    ELibraryHealthSection Section,
    EDuplicateCategory DuplicateFilter,
    EIncompleteTagKind TagFilter,
    EArtistFilter ArtistFilter,
    EConsistencyFilter ConsistencyFilter,
    int FirstVisibleIndex = 0);