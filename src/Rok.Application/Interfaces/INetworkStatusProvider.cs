namespace Rok.Application.Interfaces;

/// <summary>Tells whether the machine has internet access, and when that changes.</summary>
public interface INetworkStatusProvider
{
    /// <summary>Gets a value indicating whether the machine currently has internet access. Assumed true when it cannot be determined.</summary>
    bool IsConnected { get; }

    /// <summary>Raised, on a background thread, when internet access appears or disappears. The argument is the new <see cref="IsConnected"/> value.</summary>
    event EventHandler<bool>? ConnectivityChanged;
}