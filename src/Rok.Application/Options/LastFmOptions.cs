namespace Rok.Application.Options;

/// <summary>Last.fm application credentials, bound to the <c>LastFm</c> configuration section.</summary>
public sealed class LastFmOptions
{
    public string? ApiKey { get; set; }

    public string? ApiSecret { get; set; }

    /// <summary>Whether both the API key and the shared secret are present.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ApiSecret);
}