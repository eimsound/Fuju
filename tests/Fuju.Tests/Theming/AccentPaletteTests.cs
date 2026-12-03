using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Theming;

/// <summary>The accent palette: the system's used as it is, derived where the system gives one colour, followed live.</summary>
[TestClass]
public sealed class AccentPaletteTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly AccentPalette Measured = new(
        Color.Hex(0x3E7DA5), Color.Hex(0x4C95BC), Color.Hex(0x90C8D9), Color.Hex(0xB2E8EF),
        Color.Hex(0x30638A), Color.Hex(0x1F4368), Color.Hex(0x0B1E41));

    [TestMethod]
    public void OneColourIsDerivedAndTheApplicationsAccentWins()
    {
        using var ui = Harness.Open(() => Stack().Width(10).Height(10));
        Color red = Color.Hex(0xE81123);
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: red);
        ui.Settle();
        Assert.AreEqual(AccentPalette.Derive(red), ui.Host.Theme.AccentPalette);

        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        AppTheme.Accent = red;
        ui.Settle();
        Assert.AreEqual(AccentPalette.Derive(red), ui.Host.Theme.AccentPalette, "an accent the application sets wins over the system's palette");

        AppTheme.Accent = null;
        ui.Settle();
        Assert.AreEqual(Measured, ui.Host.Theme.AccentPalette);
        Assert.AreSame(ui.Host.Theme, Theme.Light.WithAccent(Measured), "the palette's theme is kept");
    }
}
