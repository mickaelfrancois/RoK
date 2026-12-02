using System.Globalization;
using System.Text.RegularExpressions;
using Rok.Application.Dto.Lyrics;
using Rok.Application.Interfaces;

namespace Rok.Infrastructure.Lyrics;

public partial class LyricsParser : ILyricsParser
{
    private static readonly string[] LineSeparators = ["\r\n", "\n", "\r"];

    [GeneratedRegex(@"\[.*?\]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TimestampPattern();

    [GeneratedRegex(@"^(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TimeValuePattern();

    public SyncLyricsModel Parse(string lyrics)
    {
        Guard.NotNullOrEmpty(lyrics);

        SyncLyricsModel result = new();
        SortedDictionary<TimeSpan, string> sortedLyrics = new();

        string[] lines = lyrics.Split(LineSeparators, StringSplitOptions.None);

        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            ProcessLine(line, sortedLyrics);
        }

        PopulateResult(sortedLyrics, result);

        return result;
    }

    private static void ProcessLine(string line, SortedDictionary<TimeSpan, string> sortedLyrics)
    {
        int lastBracketIndex = line.LastIndexOf(']');
        if (lastBracketIndex < 0)
            return;

        string lyric = line[(lastBracketIndex + 1)..];

        if (string.IsNullOrWhiteSpace(lyric))
            return;

        MatchCollection matches = TimestampPattern().Matches(line);
        bool hasValidTimestamp = false;

        foreach (Match match in matches)
        {
            if (TryParseTimestamp(match.Value, out TimeSpan time))
            {
                hasValidTimestamp = true;

                sortedLyrics.TryAdd(time, lyric);
            }
        }

        if (!hasValidTimestamp && matches.Count > 0 && !sortedLyrics.ContainsKey(TimeSpan.Zero))
        {
            sortedLyrics.Add(TimeSpan.Zero, lyric);
        }
    }

    private static bool TryParseTimestamp(string timestampWithBrackets, out TimeSpan time)
    {
        time = TimeSpan.Zero;

        if (timestampWithBrackets.Length < 3)
            return false;

        string timestamp = timestampWithBrackets.Substring(1, timestampWithBrackets.Length - 2);

        Match match = TimeValuePattern().Match(timestamp);
        if (!match.Success)
            return false;

        int minutes = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        int seconds = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);

        if (seconds >= 60)
            return false;

        int milliseconds = 0;

        if (match.Groups[3].Success)
        {
            string fraction = match.Groups[3].Value.PadRight(3, '0');
            milliseconds = int.Parse(fraction, CultureInfo.InvariantCulture);
        }

        time = new TimeSpan(0, 0, minutes, seconds, milliseconds);

        return true;
    }

    private static void PopulateResult(SortedDictionary<TimeSpan, string> sortedLyrics, SyncLyricsModel result)
    {
        foreach (KeyValuePair<TimeSpan, string> item in sortedLyrics)
        {
            result.Time.Add(item.Key);
            result.Lyrics.Add(new LyricLine
            {
                Lyric = item.Value,
                Time = item.Key
            });
        }
    }
}