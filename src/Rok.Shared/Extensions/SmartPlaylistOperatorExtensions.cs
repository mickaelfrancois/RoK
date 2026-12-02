using Rok.Shared.Enums;

namespace Rok.Shared.Extensions;

public static class SmartPlaylistOperatorExtensions
{
    /// <summary>
    /// Determines whether the operator excludes the matching values (<see cref="SmartPlaylistOperator.NotEquals"/> or <see cref="SmartPlaylistOperator.NotContains"/>).
    /// </summary>
    /// <param name="op">The operator to test.</param>
    /// <returns><see langword="true"/> if the operator is an exclusion; otherwise, <see langword="false"/>.</returns>
    public static bool IsExclusion(this SmartPlaylistOperator op) => op is SmartPlaylistOperator.NotEquals or SmartPlaylistOperator.NotContains;
}