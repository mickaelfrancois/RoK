using System.Text.Json;
using CleanArch.DevKit.Mediator.Results;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Recap;

/// <summary>
/// The frozen recap of a year must survive the deletion of the tracks and albums it ranks. Runs the real repositories,
/// the real composer and the real freeze handler on the migrated in-memory database.
/// </summary>
public class YearRecapFreezeIntegrationTests
{
    private const int Year = 2026;
    private const long ArtistId = 9101;
    private const long GenreId = 9101;
    private const long TopAlbumId = 9101;
    private const long OtherAlbumId = 9102;
    private const long TopTrackId = 9101;

    private sealed record Context(
        SqliteDatabaseFixture Fixture,
        YearRecapRepository Recaps,
        YearRecapComposer Composer,
        FreezeYearRecapsRequestHandler Handler);

    private static Context CreateContext()
    {
        SqliteDatabaseFixture fixture = new();
        FakeTimeProvider time = new(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));

        ListeningEventRepository events = new(fixture.Connection, fixture.Connection, NullLogger<ListeningEventRepository>.Instance, time);
        YearRecapRepository recaps = new(fixture.Connection, NullLogger<YearRecapRepository>.Instance, time);
        YearRecapComposer composer = new(events, recaps, time);

        SeedListens(fixture);

        return new Context(fixture, recaps, composer, new FreezeYearRecapsRequestHandler(recaps, composer));
    }

    private static void SeedListens(SqliteDatabaseFixture fixture)
    {
        DateTime now = DateTime.UtcNow;

        fixture.Connection.Execute("INSERT INTO Genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (@GenreId, 'Recap genre', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { GenreId, now });
        fixture.Connection.Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate) VALUES (@ArtistId, 'Recap artist', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { ArtistId, now });

        foreach ((long albumId, string name) in new[] { (TopAlbumId, "Recap top album"), (OtherAlbumId, "Recap other album") })
        {
            fixture.Connection.Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId) VALUES (@albumId, @name, 0, 0, 0, 1, 600, 0, 0, @now, @ArtistId, @GenreId)", new { albumId, name, ArtistId, GenreId, now });
        }

        foreach ((long trackId, long albumId, int listens) in new[] { (TopTrackId, TopAlbumId, 20), (9102L, OtherAlbumId, 8), (9103L, OtherAlbumId, 6) })
        {
            fixture.Connection.Execute("INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber) VALUES (@trackId, @title, 180, 1000, 128, @file, @now, 0, 0, 0, 0, @now, @albumId, @ArtistId, 1)", new { trackId, title = $"Recap track {trackId}", file = $"/recap/{trackId}", albumId, ArtistId, now });

            for (int i = 0; i < listens; i++)
            {
                DateTime playedAt = new DateTime(Year, 3, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(i * 3 + trackId % 10);
                fixture.Connection.Execute("INSERT INTO ListeningEvents(trackId, artistId, albumId, genreId, playedAt, wasSkipped, durationPlayed, durationTotal) VALUES (@trackId, @ArtistId, @albumId, @GenreId, @playedAt, 0, 180, 180)", new { trackId, ArtistId, albumId, GenreId, playedAt });
            }
        }
    }

    private static void DeleteTopTrackAndAlbum(SqliteDatabaseFixture fixture)
    {
        fixture.Connection.Execute("DELETE FROM Tracks WHERE id = @TopTrackId", new { TopTrackId });
        fixture.Connection.Execute("DELETE FROM Albums WHERE id = @TopAlbumId", new { TopAlbumId });
    }

    private static string Serialize(YearRecapDto recap) => JsonSerializer.Serialize(recap);

    private static Task<YearRecapDto> ComposeAsync(Context context)
    {
        RecapPeriod period = context.Composer.GetPeriod(Year) ?? throw new InvalidOperationException("2026 must have a final period in January 2027.");

        return context.Composer.ComposeAsync(Year, period);
    }

    [Fact(DisplayName = "frozen_year_recap_is_identical_after_the_top_track_and_album_are_deleted")]
    public async Task Handle_FrozenRecap_SurvivesDeletionOfTopTrackAndAlbum()
    {
        // Arrange
        Context context = CreateContext();
        Result<int> frozen = await context.Handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);
        YearRecapDto before = await context.Recaps.GetAsync(Year) ?? throw new InvalidOperationException("The recap must be frozen.");
        Assert.Equal(1, frozen.Value);
        Assert.Equal(34, before.Totals.Listens);
        Assert.Equal(TopTrackId, before.TopTracks[0].Id);

        // Act
        DeleteTopTrackAndAlbum(context.Fixture);
        YearRecapDto after = await context.Recaps.GetAsync(Year) ?? throw new InvalidOperationException("The frozen recap must still exist.");

        // Assert
        Assert.Equal(Serialize(before), Serialize(after));
    }

    [Fact(DisplayName = "unfrozen_year_recap_changes_after_the_top_track_and_album_are_deleted")]
    public async Task ComposeAsync_WithoutFreeze_ChangesAfterDeletion()
    {
        // Arrange
        Context context = CreateContext();
        YearRecapDto before = await ComposeAsync(context);
        Assert.Equal(34, before.Totals.Listens);

        // Act
        DeleteTopTrackAndAlbum(context.Fixture);
        YearRecapDto after = await ComposeAsync(context);

        // Assert
        Assert.NotEqual(Serialize(before), Serialize(after));
        Assert.Equal(14, after.Totals.Listens);
    }
}