using Rok.Shared.Text;

namespace Rok.Services;

/// <summary>
/// Resolves the effective title casing mode from the options and the UI language, then caches it until <see cref="Refresh"/>.
/// </summary>
public sealed class TitleCasingService(IAppOptions options, IUiLanguageProvider uiLanguageProvider, IMessenger messenger) : ITitleCasingService
{
    private const int NotResolved = -1;

    private int _mode = NotResolved;

    public ETitleCasing Mode
    {
        get
        {
            int mode = Volatile.Read(ref _mode);

            if (mode != NotResolved)
                return (ETitleCasing)mode;

            ETitleCasing resolved = Resolve();
            Volatile.Write(ref _mode, (int)resolved);

            return resolved;
        }
    }

    public string Apply(string? value)
    {
        return TitleCasing.Apply(value, Mode) ?? string.Empty;
    }

    public void Refresh()
    {
        ETitleCasing resolved = Resolve();
        int previous = Interlocked.Exchange(ref _mode, (int)resolved);

        if (previous == NotResolved || previous == (int)resolved)
            return;

        messenger.Send(new TitleCasingChanged(resolved));
    }

    private ETitleCasing Resolve()
    {
        return TitleCasing.ResolveEffective(options.TitleCasing, options.Language, uiLanguageProvider.GetUiLanguage());
    }
}