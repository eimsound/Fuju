using Fuju.Platform;

namespace Fuju;

public sealed partial class WindowHost
{
    /// <summary>
    /// The system's appearance and settings as the platform last reported them: the caret's blink period, the hover and
    /// long-press times, the text scale, among others (default before the window opens or after it closes). A node that
    /// draws its own caret or times its own gestures reads it when it uses a value, since the user may change it while
    /// the application runs. Not tracked.
    /// </summary>
    /// <remarks>A popup reads its top-level window's.</remarks>
    public SystemAppearance SystemAppearance => (_appearance ?? TopLevel._appearance)?.Appearance ?? default;

    private float _textScale = 1;
    private string? _interfaceFontFamily;

    /// <summary>
    /// The factor the system scales text by (<see cref="SystemAppearance.TextScale"/>), as of the last theme update;
    /// text nodes multiply their font sizes and absolute line heights by it.
    /// </summary>
    internal float TextScale => _textScale;

    /// <summary>
    /// Takes the system's text settings; true if the text scale or the interface font changed, and the window's text must
    /// be laid out again (with fonts resolved again, for a new interface font).
    /// </summary>
    private bool UpdateTextSettings()
    {
        SystemAppearance settings = SystemAppearance;
        float scale = settings.TextScaleOrOne;
        string? family = settings.InterfaceFontFamily;
        bool fontChanged = !string.Equals(family, _interfaceFontFamily, StringComparison.Ordinal);
        if (scale == _textScale && !fontChanged)
            return false;
        _textScale = scale;
        _interfaceFontFamily = family;
        if (fontChanged)
            Theming.FontFallback.Clear(); // Its results compare with the interface font's id, which has changed.
        return true;
    }
}
