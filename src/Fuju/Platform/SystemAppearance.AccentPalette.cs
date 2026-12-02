using Fuju.Theming;

namespace Fuju.Platform;

// The system's whole accent palette: the member and its equality hook. It takes no part in the hash code: equal values
// still hash equally, and hashing seven more colours would only add code.
#pragma warning disable CS0282 // See SystemAppearance.cs: the struct is never marshalled.
public readonly partial struct SystemAppearance
#pragma warning restore CS0282
{
    /// <summary>
    /// The whole accent palette, where the system publishes one (Windows: <c>AccentPalette</c>, the shades
    /// <c>UISettings.GetColorValue</c> returns as <c>AccentLight1</c> to <c>AccentDark3</c>); <see langword="null"/>
    /// where it gives only <see cref="AccentColor"/>, from which the theme then derives the shades
    /// (<see cref="Theming.AccentPalette.Derive"/>). Its <see cref="Theming.AccentPalette.Accent"/> is <see cref="AccentColor"/>.
    /// </summary>
    public AccentPalette? AccentPalette { get; init; }

    private bool PaletteEqual(in SystemAppearance other) => Nullable.Equals(AccentPalette, other.AccentPalette);
}
