using Rok.Infrastructure.Scrobbling;

namespace Rok.Infrastructure.UnitTests.Scrobbling;

public class LastFmSignatureTests
{
    [Fact(DisplayName = "compute_excludes_format_and_callback_and_matches_known_vector")]
    public void Compute_UnsortedWithFormatAndCallback_MatchesKnownVector()
    {
        KeyValuePair<string, string>[] parameters =
        [
            new("token", "yyyyyyy"),
            new("format", "json"),
            new("method", "auth.getSession"),
            new("callback", "http://localhost"),
            new("api_key", "xxxxxxxx"),
        ];

        string signature = LastFmSignature.Compute(parameters, "secret");

        Assert.Equal("1ef2144b4f486f475a07b8c8dfc11404", signature);
    }

    [Fact(DisplayName = "compute_sorts_ordinally_and_hashes_utf8")]
    public void Compute_IndexedKeysAndNonAscii_MatchesKnownVector()
    {
        KeyValuePair<string, string>[] parameters =
        [
            new("track[1]", "b"),
            new("track[0]", "a"),
            new("artist[0]", "é"),
            new("api_key", "k"),
            new("sk", "s"),
            new("method", "track.scrobble"),
        ];

        string signature = LastFmSignature.Compute(parameters, "sec");

        Assert.Equal("002855ee8c9a15565b78fe53ae8aba33", signature);
    }
}