using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Migration;

/// <summary>
/// Data only: recomputes once the counters of every album, artist and genre, which had drifted from the tracks and albums
/// in existing libraries. Later imports keep them right with the same statements.
/// </summary>
public class Migration25 : IMigration
{
    public int TargetVersion => 25;

    public void Apply(IDbConnection connection)
    {
        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        connection.Execute(LibraryCounterSql.RecountAllAlbumsSql, transaction: transaction);
        connection.Execute(LibraryCounterSql.RecountAllArtistsSql, transaction: transaction);
        connection.Execute(LibraryCounterSql.RecountAllGenresSql, transaction: transaction);

        transaction.Commit();
    }
}