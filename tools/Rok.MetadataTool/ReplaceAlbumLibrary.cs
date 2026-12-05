using Microsoft.Data.Sqlite;

namespace Rok.MetadataTool;

/// <summary>Reads the albums a replacement needs and records a replacement in the Rok database.</summary>
internal sealed class ReplaceAlbumLibrary(string connectionString)
{
    /// <summary>Every album with its artist and genre, without tracks.</summary>
    public IReadOnlyList<LibraryAlbum> GetAlbumHeaders()
    {
        using SqliteConnection connection = Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT al.id, al.name, IFNULL(ar.name, ''), g.name, IFNULL(ar.renamePendingFrom, '')
            FROM albums al
            LEFT JOIN artists ar ON ar.id = al.artistId
            LEFT JOIN genres g ON g.id = al.genreId
            """;

        List<LibraryAlbum> albums = [];
        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            albums.Add(new LibraryAlbum(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4).Length > 0,
                []));
        }

        return albums;
    }

    /// <summary>The album with its tracks.</summary>
    public LibraryAlbum WithTracks(LibraryAlbum album)
    {
        using SqliteConnection connection = Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, IFNULL(t.title, ''), t.trackNumber, IFNULL(t.duration, 0), IFNULL(t.bitrate, 0), t.musicFile, IFNULL(ar.name, ''), g.name
            FROM tracks t
            LEFT JOIN artists ar ON ar.id = t.artistId
            LEFT JOIN genres g ON g.id = t.genreId
            WHERE t.albumId = @albumId
            ORDER BY t.trackNumber, t.id
            """;
        command.Parameters.AddWithValue("@albumId", album.Id);

        List<LibraryTrack> tracks = [];
        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            tracks.Add(new LibraryTrack(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetInt64(3),
                reader.GetInt64(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        }

        return album with { Tracks = tracks };
    }

    /// <summary>Points the replaced tracks at their new file and renames the album, in one transaction.</summary>
    public void Record(ReplaceAlbumPlan plan)
    {
        using SqliteConnection connection = Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        foreach (TrackReplacement replacement in plan.Replacements)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE tracks SET musicFile = @musicFile WHERE id = @id";
            command.Parameters.AddWithValue("@musicFile", replacement.Destination);
            command.Parameters.AddWithValue("@id", replacement.Track.Id);

            if (command.ExecuteNonQuery() != 1)
                throw new InvalidOperationException($"Track {replacement.Track.Id} not found.");
        }

        if (plan.Album is not null && !string.Equals(plan.Album.Name, plan.NewAlbumName, StringComparison.Ordinal))
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE albums SET name = @name WHERE id = @id";
            command.Parameters.AddWithValue("@name", plan.NewAlbumName);
            command.Parameters.AddWithValue("@id", plan.Album.Id);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        SqliteConnection connection = new(connectionString);
        connection.Open();

        return connection;
    }
}