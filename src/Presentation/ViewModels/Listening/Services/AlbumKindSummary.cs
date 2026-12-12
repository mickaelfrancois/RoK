using System.Globalization;

namespace Rok.ViewModels.Listening.Services;

/// <summary>Formats the album counts of a detail page header, one part per kind of album.</summary>
public static class AlbumKindSummary
{
    /// <summary>Joins the non-zero counts of studio albums, best of, live albums and compilations.</summary>
    /// <param name="resources">Gives the localized formats.</param>
    /// <param name="albumCount">The number of studio albums.</param>
    /// <param name="bestOfCount">The number of best of.</param>
    /// <param name="liveCount">The number of live albums.</param>
    /// <param name="compilationCount">The number of compilations.</param>
    /// <returns>For example "1 album, 1 best of"; empty when every count is zero.</returns>
    public static string Format(IStringResourceProvider resources, int albumCount, int bestOfCount, int liveCount, int compilationCount)
    {
        return string.Join(", ", new[]
        {
            FormatCount(resources, albumCount, "artistSummaryAlbum", "artistSummaryAlbums"),
            FormatCount(resources, bestOfCount, "artistSummaryBestOf", "artistSummaryBestOfs"),
            FormatCount(resources, liveCount, "artistSummaryLive", "artistSummaryLives"),
            FormatCount(resources, compilationCount, "artistSummaryCompilation", "artistSummaryCompilations")
        }.Where(part => part.Length > 0));
    }

    private static string FormatCount(IStringResourceProvider resources, int count, string singularKey, string pluralKey)
    {
        if (count <= 0)
            return string.Empty;

        return string.Format(CultureInfo.CurrentCulture, resources.GetString(count == 1 ? singularKey : pluralKey), count);
    }
}