namespace Rok.Domain.Entities;

/// <summary>
/// Frozen yearly listening recap: one row per year, holding the recap as a versioned JSON payload.
/// </summary>
[Table("yearRecaps")]
public class YearRecapEntity
{
    /// <summary>Gets or sets the recap year; also the primary key.</summary>
    [Dapper.Contrib.Extensions.ExplicitKey]
    public int Year { get; set; }

    /// <summary>Gets or sets the version of the JSON layout of <see cref="Payload"/>.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Gets or sets the recap serialized as JSON.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC moment the recap was frozen.</summary>
    public DateTime FrozenAt { get; set; }
}