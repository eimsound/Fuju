using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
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
    public void TheSystemsPaletteIsUsedAsItIs()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault));
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Theme light = ui.Host.Theme;
        Assert.AreEqual(Measured, light.AccentPalette);
        Assert.AreEqual(Measured.Dark1, QuadAt(ui, box).Background, "light accent fills are Dark1");
        Assert.AreEqual(Measured.Dark2, light.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Measured.Dark3, light.Get(FluentColors.AccentTextFillColorSecondary));
        Assert.AreEqual(Measured.Accent, light.Get(FluentColors.SystemFillColorAttention));

        ui.Platform.Appearance = new SystemAppearance(IsDark: true, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Theme dark = ui.Host.Theme;
        Assert.AreEqual(Measured.Light2, QuadAt(ui, box).Background, "dark accent fills are Light2");
        Assert.AreEqual(Measured.Light3, dark.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Measured.Light2, dark.Get(FluentColors.SystemFillColorAttention));
        Assert.AreEqual(Measured.Light2.WithAlpha(0.9f), dark.Get(FluentColors.AccentFillColorSecondary));
    }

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

    [TestMethod]
    public void AChangeOfPaletteRepaintsWithoutRebuildingOrLayingOut()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => new Probe(box = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault), Text("abc")));
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Work work = Work.Start();
        long layouts = Probe.Layouts;
        int shapes = ui.Text.ShapeCalls;
        int renders = ui.Renderer.RenderCount;

        // Only one shade differs: still a change the platform reports and the window follows.
        AccentPalette changed = Measured with { Dark1 = Color.Hex(0x204060) };
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = changed };
        int frames = ui.Settle();
        Assert.IsGreaterThan(1, frames, "default theme transition animates palette changes");
        Assert.AreEqual(0, work.Runs, "no computation runs");
        Assert.AreEqual(0, work.NodesCreated, "no node is created");
        Assert.AreEqual(layouts, Probe.Layouts, "nothing is laid out");
        Assert.AreEqual(shapes, ui.Text.ShapeCalls, "no text is shaped");
        Assert.AreEqual(renders + frames, ui.Renderer.RenderCount, "only repaints across transition frames");
        Assert.AreEqual(changed.Dark1, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void TheDefaultAccentUsesWindows11Shades()
    {
        Assert.AreEqual(AccentPalette.Default, AccentPalette.Derive(Color.Hex(0x0078D4)));
        Assert.AreEqual(Color.Hex(0x0067C0), AccentPalette.Default.Dark1);
        Assert.AreEqual(AccentPalette.Default, Theme.Light.AccentPalette);
        Assert.AreSame(Theme.Light, Theme.Light.WithAccent(Color.Hex(0x0078D4)));
    }
}
