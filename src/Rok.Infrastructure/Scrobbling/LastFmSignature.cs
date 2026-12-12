using System.Security.Cryptography;
using System.Text;

namespace Rok.Infrastructure.Scrobbling;

internal static class LastFmSignature
{
    private static readonly string[] ExcludedParameters = ["format", "callback"];

    public static string Compute(IEnumerable<KeyValuePair<string, string>> parameters, string secret)
    {
        StringBuilder builder = new();

        foreach (KeyValuePair<string, string> parameter in parameters
            .Where(p => !ExcludedParameters.Contains(p.Key, StringComparer.Ordinal))
            .OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            builder.Append(parameter.Key).Append(parameter.Value);
        }

        builder.Append(secret);

#pragma warning disable CA5351 // Last.fm mandates MD5 for api_sig; it is not used for security here.
        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
#pragma warning restore CA5351

        return Convert.ToHexStringLower(hash);
    }
}