using CleanArch.DevKit.Mediator;
using CleanArch.DevKit.Mediator.Results;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Domain.Entities;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Recap;

/// <summary>The top playlist is written and read back through the real repositories: tracks in order, header counters from the database.</summary>
public class CreateYearTopPlaylistIntegrationTests
{
    [Fact(DisplayName = "top_playlist_round_trips_with_its_tracks_in_order_and_its_counters")]
    public async Task Handle_ExistingTracks_PersistsPlaylistWithCountersAndOrder()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        DateTime now = DateTime.UtcNow;
        long[] ids = [9301, 9302, 9303];
        long[] top = [9303, 9999, 9301, 9302];

        fixture.Connection.Execute("INSERT INTO Genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (9301, 'G', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { now });
        fixture.Connection.Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate) VALUES (9301, 'A', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { now });
        fixture.Connection.Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId) VALUES (9301, 'Al', 0, 0, 0, 3, 600, 0, 0, @now, 9301, 9301)", new { now });

        foreach (long id in ids)
        {
            fixture.Connection.Execute("INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber) VALUES (@id, @title, 100, 1000, 128, @file, @now, 0, 0, 0, 0, @now, 9301, 9301, 1)", new { id, title = $"T{id}", file = $"/top/{id}", now });
        }

        TrackRepository tracks = new(fixture.Connection, fixture.Connection, NullLogger<TrackRepository>.Instance, TimeProvider.System);
        PlaylistHeaderRepository headers = new(fixture.Connection, fixture.Connection, NullLogger<PlaylistHeaderRepository>.Instance, TimeProvider.System);
        PlaylistTrackRepository playlistTracks = new(fixture.Connection, fixture.Connection, NullLogger<PlaylistTrackRepository>.Instance, TimeProvider.System);
        Mock<IMediator> mediator = new();
        mediator.Setup(m => m.Send(It.IsAny<GetYearRecapRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result<YearRecapDto>.Ok(new YearRecapDto { Year = 2026, TopTrackIds = top }));
        CreateYearTopPlaylistRequestHandler handler = new(mediator.Object, tracks, headers, playlistTracks, fixture.Connection, TimeProvider.System, NullLogger<CreateYearTopPlaylistRequestHandler>.Instance);

        // Act
        Result<YearTopPlaylistResult> result = await handler.Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        PlaylistHeaderEntity? header = await headers.GetByIdAsync(result.Value.PlaylistId);
        Assert.NotNull(header);
        Assert.Equal("Top 2026", header.Name);
        Assert.Equal(1, header.Type);
        Assert.Equal(3, header.TrackCount);
        Assert.Equal(300, header.Duration);

        List<PlaylistTrackEntity> links = (await playlistTracks.GetAsync(result.Value.PlaylistId)).OrderBy(l => l.Position).ToList();
        Assert.Equal([9303L, 9301L, 9302L], links.Select(l => l.TrackId).ToList());
        Assert.Equal([0, 1, 2], links.Select(l => l.Position).ToList());

        // Act: the top changes, the same name is requested again
        mediator.Setup(m => m.Send(It.IsAny<GetYearRecapRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result<YearRecapDto>.Ok(new YearRecapDto { Year = 2026, TopTrackIds = [9302L, 9301L] }));
        Result<YearTopPlaylistResult> second = await handler.Handle(new CreateYearTopPlaylistRequest(2026, "top 2026 "), CancellationToken.None);

        // Assert: same playlist, new tracks and counters, no duplicate
        Assert.True(second.IsSuccess);
        Assert.True(second.Value.WasUpdated);
        Assert.Equal(result.Value.PlaylistId, second.Value.PlaylistId);
        Assert.Single(await headers.GetAllAsync(), h => h.Name.Trim().Equals("Top 2026", StringComparison.OrdinalIgnoreCase));
        PlaylistHeaderEntity? updated = await headers.GetByIdAsync(second.Value.PlaylistId);
        Assert.Equal(2, updated!.TrackCount);
        Assert.Equal(200, updated.Duration);
        List<PlaylistTrackEntity> newLinks = (await playlistTracks.GetAsync(second.Value.PlaylistId)).OrderBy(l => l.Position).ToList();
        Assert.Equal([9302L, 9301L], newLinks.Select(l => l.TrackId).ToList());
    }
}