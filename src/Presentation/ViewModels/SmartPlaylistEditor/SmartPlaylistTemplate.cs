namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>A starting point offered when creating a smart playlist.</summary>
/// <param name="Id">Template identity, also used to build its resource keys.</param>
/// <param name="TrackMaximum">Number of tracks kept.</param>
/// <param name="Selection">Selection the editor starts with.</param>
public sealed record SmartPlaylistTemplate(SmartPlaylistTemplateId Id, int TrackMaximum, SmartPlaylistSelection Selection);