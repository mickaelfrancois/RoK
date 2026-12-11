using Rok.Shared.Enums;

namespace Rok.Application.Messages;

/// <summary>Raised when the effective title casing mode changes.</summary>
public sealed record TitleCasingChanged(ETitleCasing Mode);