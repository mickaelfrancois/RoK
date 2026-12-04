namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// How likely two artists are the same one.
/// </summary>
public enum EArtistMergeLikeness
{
    /// <summary>Nothing hints that the two artists are the same.</summary>
    None,

    /// <summary>The names are close, but no track is shared.</summary>
    Possible,

    /// <summary>At least one track title and duration is shared.</summary>
    Probable
}