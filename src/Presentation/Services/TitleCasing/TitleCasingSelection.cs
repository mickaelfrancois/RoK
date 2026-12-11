namespace Rok.Services;

/// <summary>
/// Maps the title casing choice shown in the options to the effective mode.
/// Selecting the mode that is already effective stores nothing, so the option stays automatic.
/// </summary>
public sealed class TitleCasingSelection(IAppOptions options, ITitleCasingService service)
{
    /// <summary>
    /// Gets or sets the index of the effective mode: 0 as tagged, 1 sentence case, 2 title case.
    /// </summary>
    public int SelectedIndex
    {
        get => (int)service.Mode;
        set
        {
            if (!Enum.IsDefined(typeof(ETitleCasing), value) || value == (int)service.Mode)
                return;

            options.TitleCasing = (ETitleCasing)value;
            service.Refresh();
        }
    }
}