namespace Rok.Application.Features.Artists;

/// <summary>Pure rules for the external links of an artist.</summary>
public static class ArtistLinkRules
{
    /// <summary>Returns true when the value is empty or an absolute http or https URL.</summary>
    /// <param name="value">The link typed by the user.</param>
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri? uri))
            return false;

        return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>Trims the value and turns an empty value into null.</summary>
    /// <param name="value">The link typed by the user.</param>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim();
    }
}