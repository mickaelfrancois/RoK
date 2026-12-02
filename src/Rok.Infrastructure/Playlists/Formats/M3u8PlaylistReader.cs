using System.Globalization;
using System.Text;
using Rok.Application.Features.Playlists.IO;

namespace Rok.Infrastructure.Playlists.Formats;

public sealed class M3u8PlaylistReader : IPlaylistFormatReader
{
    private const string ExtinfPrefix = "#EXTINF:";
    private const string ArtistTitleSeparator = " - ";
    private const int WindowsWesternCodePage = 1252;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public ExportPlaylistFormat Format => ExportPlaylistFormat.M3u8;

    public async Task<PlaylistFileModel> ReadAsync(Stream stream, string fileNameHint, CancellationToken cancellationToken)
    {
        string content = await DecodeAsync(stream, fileNameHint, cancellationToken);
        using StringReader reader = new(content);

        List<PlaylistFileEntry> entries = new();
        TimeSpan? pendingDuration = null;
        string? pendingArtist = null;
        string? pendingTitle = null;

        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string trimmed = line.Trim();

            if (trimmed.Length == 0)
                continue;

            if (trimmed.StartsWith(ExtinfPrefix, StringComparison.Ordinal))
            {
                ParseExtinf(trimmed, out pendingDuration, out pendingArtist, out pendingTitle);
                continue;
            }

            if (trimmed[0] == '#')
                continue;

            entries.Add(new PlaylistFileEntry(trimmed, pendingTitle, pendingArtist, pendingDuration));
            pendingDuration = null;
            pendingArtist = null;
            pendingTitle = null;
        }

        string name = Path.GetFileNameWithoutExtension(fileNameHint);
        return new PlaylistFileModel(name, entries);
    }

    private static async Task<string> DecodeAsync(Stream stream, string fileNameHint, CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();
        await stream.CopyToAsync(buffer, cancellationToken);
        byte[] bytes = buffer.ToArray();

        bool isLegacyM3u = string.Equals(Path.GetExtension(fileNameHint), ".m3u", StringComparison.OrdinalIgnoreCase);

        if (!isLegacyM3u || HasByteOrderMark(bytes))
        {
            using StreamReader reader = new(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding ansi = CodePagesEncodingProvider.Instance.GetEncoding(WindowsWesternCodePage) ?? Encoding.Latin1;
            return ansi.GetString(bytes);
        }
    }

    private static bool HasByteOrderMark(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;

        return span.StartsWith(Encoding.UTF8.Preamble)
            || span.StartsWith(Encoding.Unicode.Preamble)
            || span.StartsWith(Encoding.BigEndianUnicode.Preamble);
    }

    private static void ParseExtinf(string line, out TimeSpan? duration, out string? artist, out string? title)
    {
        duration = null;
        artist = null;
        title = null;

        ReadOnlySpan<char> payload = line.AsSpan(ExtinfPrefix.Length);
        int comma = payload.IndexOf(',');

        ReadOnlySpan<char> durationSpan = comma >= 0 ? payload[..comma] : payload;
        if (int.TryParse(durationSpan.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds) && seconds >= 0)
            duration = TimeSpan.FromSeconds(seconds);

        if (comma < 0)
            return;

        string label = payload[(comma + 1)..].Trim().ToString();
        if (label.Length == 0)
            return;

        int sep = label.IndexOf(ArtistTitleSeparator, StringComparison.Ordinal);
        if (sep < 0)
        {
            title = label;
            return;
        }

        string a = label[..sep].Trim();
        string t = label[(sep + ArtistTitleSeparator.Length)..].Trim();
        artist = a.Length == 0 ? null : a;
        title = t.Length == 0 ? null : t;
    }
}