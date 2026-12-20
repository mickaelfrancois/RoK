namespace Rok.Services;

/// <summary>Resource keys of the texts of the artist edit dialog that are not about the rename or the genre write.</summary>
public static class ArtistEditTextKeys
{
    /// <summary>Key of the message shown when a link is neither empty nor an http or https address. Takes the name of the link.</summary>
    public const string InvalidLink = "artistEditError_InvalidLink";

    /// <summary>Key of the label of the official site link.</summary>
    public const string OfficialSiteLabel = "artistEditLinkOfficialSite";

    /// <summary>Key of the warning shown under the name field when another artist already carries the name. Takes the name.</summary>
    public const string DuplicateName = "artistEditDuplicateName";

    /// <summary>Gets every key of the artist edit dialog that the resource files must hold.</summary>
    public static IReadOnlyCollection<string> AllKeys { get; } =
    [
        InvalidLink,
        OfficialSiteLabel,
        DuplicateName
    ];
}