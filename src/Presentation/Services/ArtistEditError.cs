namespace Rok.Services;

/// <summary>Why the artist edit dialog refuses the typed values: the faulty field and the message to show.</summary>
/// <param name="Field">The field at fault: <see cref="NameField"/>, <see cref="GenreField"/>, or the name of a link property such as <c>FacebookUrl</c>.</param>
/// <param name="Message">The translated message.</param>
public sealed record ArtistEditError(string Field, string Message)
{
    /// <summary>The name of the name field.</summary>
    public const string NameField = "Name";

    /// <summary>The name of the genre field.</summary>
    public const string GenreField = "Genre";

    /// <summary>Gets a value indicating whether the error concerns the name field.</summary>
    public bool IsName => Field == NameField;
}