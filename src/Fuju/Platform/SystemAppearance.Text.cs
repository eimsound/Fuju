namespace Fuju.Platform;

// The user's text settings: how much larger than designed text should be, and which interface font the desktop uses.
// Kept apart from the appearance proper so that the addition is self-contained.
#pragma warning disable CS0282 // See SystemAppearance.cs: the struct is never marshalled.
public readonly partial struct SystemAppearance
#pragma warning restore CS0282
{
    /// <summary>
    /// How much larger than designed the user wants text, as a factor (1.25: a quarter larger); 0, the default, and 1
    /// both mean as designed. Every font size and absolute line height the core lays text out with is multiplied by it,
    /// and nothing else is: padding, icons and control heights stay as they are, so controls that size to their text
    /// grow with it. A change lays the window's text out again.
    /// </summary>
    /// <remarks>
    /// Linux (GNOME, through the settings portal): <c>org.gnome.desktop.interface</c> <c>text-scaling-factor</c>. Windows:
    /// Settings, Accessibility, Text size (<c>UISettings.TextScaleFactor</c>, 1 to 2.25), followed through its change
    /// event; WinUI applies it to font sizes along a curve that scales large text less (see the Windows platform's
    /// <c>Win32TextScale</c>), where the core applies the factor itself. macOS gives third-party applications none (0);
    /// the web has the browser's default font size.
    /// </remarks>
    public float TextScale { get; init; }

    /// <summary>
    /// The family of the interface font the user chose on the desktop (GNOME's <c>font-name</c>, KDE's general font),
    /// or <see langword="null"/> where the system reports none or its interface font is fixed (Windows, macOS). The
    /// platform's text system already resolves a description without a family to it; the core lays text out again when
    /// it changes, so that text follows the new font.
    /// </summary>
    public string? InterfaceFontFamily { get; init; }

    /// <summary><see cref="TextScale"/>, with 0 (unreported) and anything not positive and finite read as 1.</summary>
    internal float TextScaleOrOne => TextScale > 0 && float.IsFinite(TextScale) ? TextScale : 1;

    private bool TextEqual(in SystemAppearance other) =>
        TextScale.Equals(other.TextScale) && string.Equals(InterfaceFontFamily, other.InterfaceFontFamily, StringComparison.Ordinal);
}
