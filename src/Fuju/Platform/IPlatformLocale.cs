namespace Fuju.Platform;

/// <summary>
/// Language and regional preferences of a platform or one of its windows. A window's own choice takes precedence,
/// so each remote page can report its own settings. Report changes through <see cref="IWindowEvents.OnLocaleChanged"/>.
/// </summary>
public interface IPlatformLocale
{
    /// <summary>The current preferences, captured with <see cref="UiLocale.FromPreferences"/>.</summary>
    UiLocale Locale { get; }
}
