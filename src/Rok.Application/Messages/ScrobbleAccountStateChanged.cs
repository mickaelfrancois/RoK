using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;

namespace Rok.Application.Messages;

/// <summary>Sent when the account state of a scrobbling service changes (connected, disconnected, reconnection required).</summary>
/// <param name="Service">The service concerned.</param>
/// <param name="State">The new state.</param>
public sealed record ScrobbleAccountStateChanged(EScrobbleService Service, EScrobbleAccountState State);