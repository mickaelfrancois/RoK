namespace Rok.Infrastructure.Migration;

/// <summary>
/// Renames <c>artists.soundcloundUrl</c> to <c>soundcloudUrl</c> (typo fix). Values are kept.
/// </summary>
public class Migration28 : IMigration
{
    public int TargetVersion => 28;

    public void Apply(IDbConnection connection)
    {
        connection.Execute("ALTER TABLE artists RENAME COLUMN soundcloundUrl TO soundcloudUrl;");
    }
}
