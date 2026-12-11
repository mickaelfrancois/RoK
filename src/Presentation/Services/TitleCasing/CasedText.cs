namespace Rok.Services;

/// <summary>
/// Remembers the cased form of one raw string for the mode it was computed with. A new mode or a new raw
/// string reference invalidates it, so a row only pays the transformation when it is actually displayed.
/// </summary>
public struct CasedText
{
    private ETitleCasing _mode;
    private string? _raw;
    private string? _cased;

    /// <summary>
    /// Returns <paramref name="raw"/> capitalized by <paramref name="service"/>, reusing the previous result when nothing changed.
    /// </summary>
    public string Get(ITitleCasingService service, string? raw)
    {
        ETitleCasing mode = service.Mode;

        if (_cased is not null && _mode == mode && ReferenceEquals(_raw, raw))
            return _cased;

        _cased = service.Apply(raw);
        _mode = mode;
        _raw = raw;

        return _cased;
    }
}