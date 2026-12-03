using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Testing.Tests;

// A control family as an application writes it, with nothing but the public API (this project does not see the
// framework's internals): the example of ColorToken's documentation.

/// <summary>The chip's colour tokens.</summary>
internal static class ChipTokens
{
    public static readonly StateTokens Fill = new(
        ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.Window));

    public static readonly ColorToken Text = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText);

    public static readonly ColorToken TextDisabled = ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    public static readonly ColorToken Stroke = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>The selected chip: the accent in light and dark, as WinUI's accent keys differ per variant.</summary>
    public static readonly ColorToken Selected = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight);

    /// <summary>An application colour that still takes a system colour in high contrast.</summary>
    public static readonly ColorToken Badge = ColorToken.Define(Color.Hex(0x8764B8), Color.Hex(0xB4A0FF), HighContrastRole.Highlight);

    /// <summary>The family's own name for a global token, in every variant.</summary>
    public static readonly ColorToken Accent = ColorToken.DefineAlias(FluentColors.AccentTextFillColorPrimary);
}

[TestClass]
public sealed class ControlFamilyTests
{
    private static readonly HighContrastColors Contrast = HighContrastColors.Default with
    {
        ButtonFace = Color.Hex(0x101010),
        Highlight = Color.Hex(0x00FF00),
        HighlightText = Color.Hex(0x000080),
        ButtonText = Color.Hex(0xFFFF00),
    };

    [TestMethod]
    public void AliasesFollowTheirTokenInLightAndDarkAndASystemColourInHighContrast()
    {
        Assert.AreEqual(Theme.Light.Get(FluentColors.ControlFillColorDefault), Theme.Light.Get(ChipTokens.Fill.Rest));
        Assert.AreEqual(Theme.Dark.Get(FluentColors.ControlFillColorSecondary), Theme.Dark.Get(ChipTokens.Fill.Hover));
        Assert.AreEqual(Theme.Light.Get(FluentColors.AccentFillColorDefault), Theme.Light.Get(ChipTokens.Selected));
        Assert.AreEqual(Theme.Dark.Get(FluentColors.AccentFillColorSecondary), Theme.Dark.Get(ChipTokens.Selected));

        Theme hc = Theme.Create(ThemeVariant.HighContrast, highContrast: Contrast);
        Assert.AreEqual(Contrast.ButtonFace, hc.Get(ChipTokens.Fill.Rest));
        Assert.AreEqual(Contrast.HighlightText, hc.Get(ChipTokens.Fill.Hover));
        Assert.AreEqual(Contrast.Highlight, hc.Get(ChipTokens.Fill.Pressed));
        Assert.AreEqual(Contrast.ButtonText, hc.Get(ChipTokens.Text));
        Assert.AreEqual(Contrast.Highlight, hc.Get(ChipTokens.Badge));
        Assert.AreEqual(hc.Get(FluentColors.AccentTextFillColorPrimary), hc.Get(ChipTokens.Accent), "the plain alias follows in high contrast too");
    }

    [TestMethod]
    public void AliasesFollowTheAccentAndThemeChangesOfTheirToken()
    {
        Color brand = Color.Hex(0xC239B3);
        Theme accented = Theme.Light.WithAccent(brand);
        Assert.AreEqual(accented.Get(FluentColors.AccentFillColorDefault), accented.Get(ChipTokens.Selected));
        Assert.AreNotEqual(Theme.Light.Get(ChipTokens.Selected), accented.Get(ChipTokens.Selected));

        Color fill = Color.Hex(0x336699);
        Theme custom = Theme.Dark.With(b => b.Set(FluentColors.ControlFillColorDefault, fill));
        Assert.AreEqual(fill, custom.Get(ChipTokens.Fill.Rest), "setting the global token restyles the family");

        Color own = Color.Hex(0x996633);
        Theme family = Theme.Dark.With(b => b.Set(ChipTokens.Fill.Rest, own));
        Assert.AreEqual(own, family.Get(ChipTokens.Fill.Rest), "setting the family's token restyles only it");
        Assert.AreEqual(Theme.Dark.Get(FluentColors.ControlFillColorDefault), family.Get(FluentColors.ControlFillColorDefault));
        Assert.AreEqual(Color.Hex(0xB4A0FF), Theme.Dark.Get(ChipTokens.Badge));
    }
}
