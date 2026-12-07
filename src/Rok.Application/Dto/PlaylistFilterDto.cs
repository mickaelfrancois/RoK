using Rok.Shared.Enums;

namespace Rok.Application.Dto;

public class PlaylistFilterDto
{
    /// <summary>Format of a calendar date stored in <see cref="Value"/> and <see cref="Value2"/>, in the invariant culture.</summary>
    public const string DateFormat = "yyyy/MM/dd";

    public SmartPlaylistEntity Entity { get; set; }

    public SmartPlaylistField Field { get; set; }

    public SmartPlaylistFieldType FieldType { get; set; }

    public SmartPlaylistOperator Operator { get; set; }

    public string? Value { get; set; }

    public string? Value2 { get; set; }


    public string Key
    {
        get
        {
            return $"{Entity}{Field}{Operator}";
        }
    }
}