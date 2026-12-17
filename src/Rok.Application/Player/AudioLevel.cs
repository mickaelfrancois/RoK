namespace Rok.Application.Player;

/// <summary>Loudness of the audio being heard, as linear amplitudes from 0 to 1.</summary>
/// <param name="Rms">RMS amplitude of the mono-summed signal.</param>
/// <param name="Bass">RMS amplitude of the low band of the mono-summed signal.</param>
public readonly record struct AudioLevel(float Rms, float Bass);