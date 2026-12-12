namespace Rok.Infrastructure.Migration;

/// <summary>
/// Creates <c>scrobbleQueue</c>: listens waiting to be sent to a scrobbling service, one row per service.
/// There is no foreign key to <c>tracks</c>, so a pending listen survives the deletion of its track.
/// All instants are Unix seconds (UTC).
/// </summary>
public class Migration27 : IMigration
{
    public int TargetVersion => 27;

    public void Apply(IDbConnection connection)
    {
        string query = """
            CREATE TABLE scrobbleQueue (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            service INTEGER NOT NULL,
            artist TEXT NOT NULL,
            title TEXT NOT NULL,
            album TEXT NULL,
            albumArtist TEXT NULL,
            trackNumber INTEGER NULL,
            durationSeconds INTEGER NOT NULL,
            startedAtUnix INTEGER NOT NULL,
            attempts INTEGER NOT NULL DEFAULT 0,
            createdAtUnix INTEGER NOT NULL,
            UNIQUE (service, startedAtUnix, artist, title)
            );
            CREATE INDEX idx_scrobbleQueue_service_startedAtUnix ON scrobbleQueue (service, startedAtUnix);
            """;

        connection.Execute(query);
    }
}