using Fuju.Platform;
using Fuju.Typography;

namespace Fuju;

public sealed partial class WindowHost
{
    private Signal<UiLocale>? _locale;
    private bool _explicitDirection;
    private string? _interfaceLanguage;

    internal UiLocale LocalePreferences => TopLevel._locale?.Value ?? UiLocale.System;

    /// <inheritdoc/>
    public void OnLocaleChanged()
    {
        if (_closed || _window is null || !ReferenceEquals(this, TopLevel))
            return;

        UiLocale preferences = (_window as IPlatformLocale ?? _platform as IPlatformLocale)?.Locale ?? UiLocale.System;
        if (_locale is not null && _locale.Peek().SamePreferences(preferences))
            return;

        if (_locale is null)
            _locale = new Signal<UiLocale>(preferences);
        else
            _locale.Value = preferences;
        if (Opener is null)
            ApplyWindowLocale(UiLocale.System, preferences);
    }

    private void ApplyWindowLocale(UiLocale choice, UiLocale preferences)
    {
        UiLocale locale = choice.Resolve(preferences);
        string? language = ReferenceEquals(choice, UiLocale.System) && ReferenceEquals(preferences, UiLocale.System) &&
            Generation.ApplicationLanguages.Supported is null ? null : locale.Language;
        if (_description.Language is null && _interfaceLanguage != language)
        {
            TextLanguage.Use();
            _interfaceLanguage = language;
            _root?.InvalidateInheritedText();
        }
        if (!_explicitDirection)
            SetDirection(locale.IsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);
    }
}
