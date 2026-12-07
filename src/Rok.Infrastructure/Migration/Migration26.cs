namespace Rok.Infrastructure.Migration;

/// <summary>
/// Creates <c>yearRecaps</c>: one frozen yearly listening recap per row. <c>payload</c> is the recap as JSON,
/// <c>schemaVersion</c> the version of its layout and <c>frozenAt</c> the UTC moment it was frozen.
/// </summary>
public class Migration26 : IMigration
{
    public int TargetVersion => 26;

    public void Apply(IDbConnection connection)
    {
        string query = """
            CREATE TABLE yearRecaps (
            year INTEGER PRIMARY KEY NOT NULL,
            schemaVersion INTEGER NOT NULL,
            payload TEXT NOT NULL,
            frozenAt DATETIME NOT NULL
            );
            """;

        connection.Execute(query);
    }
}