using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Theming;

/// <summary>The Fluent tables, token overrides, subtree themes, application tokens and font fallback.</summary>
[TestClass]
public sealed class ThemeTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void ASubtreeCanUseAnotherVariantOrOverrideTokens()
    {
        Color brand = Color.Hex(0x7A1FA2);
        StackLayout dark = null!, branded = null!, plain = null!;
        using var ui = Harness.Open(() => Column(
            Stack(dark = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault)).Theme(ThemeVariant.Dark),
            Stack(branded = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault))
                .Theme(t => t.With(b => b.Set(FluentColors.AccentFillColorDefault, brand))),
            plain = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault)));
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, dark).Background);
        Assert.AreEqual(brand, QuadAt(ui, branded).Background);
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, plain).Background);
    }

    [TestMethod]
    public void TheWindowFollowsTheSystemAppearanceAndItsChanges()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault));
        Assert.AreEqual(ThemeVariant.Light, ui.Host.Theme.Variant);

        ui.Platform.Appearance = new SystemAppearance(IsDark: true);
        ui.Settle();
        Assert.AreEqual(ThemeVariant.Dark, ui.Host.Theme.Variant);
        Assert.AreEqual(Dark(FluentColors.AccentFillColorDefault), QuadAt(ui, box).Background);
        Assert.AreEqual(Dark(FluentColors.SolidBackgroundFillColorBase), ui.Renderer.LastClear);

        ui.Platform.Appearance = new SystemAppearance(IsDark: true, AccentColor: Color.Hex(0xE81123));
        ui.Settle();
        Assert.AreEqual(Color.Hex(0xE81123), ui.Host.Theme.Accent);

        ui.Platform.Appearance = new SystemAppearance(IsDark: false, IsHighContrast: true);
        ui.Settle();
        Assert.AreEqual(ThemeVariant.HighContrast, ui.Host.Theme.Variant);

        AppTheme.Mode = ThemeMode.Light;
        ui.Settle();
        Assert.AreEqual(ThemeVariant.Light, ui.Host.Theme.Variant, "the application can force a variant");
    }

    [TestMethod]
    public void SwitchingThemeRepaintsWithoutRebuildingOrLayingOut()
    {
        StackLayout box = null!;
        TextNode text = null!;
        using var ui = Harness.Open(() => new Probe(box = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault), text = Text("abc")));
        Work work = Work.Start();
        long layouts = Probe.Layouts;
        int shapes = ui.Text.ShapeCalls;
        int renders = ui.Renderer.RenderCount;

        AppTheme.Mode = ThemeMode.Dark;
        int frames = ui.Settle();
        Assert.IsGreaterThan(1, frames, "default theme transition animates over multiple frames");
        Assert.AreEqual(0, work.Runs, "no computation runs");
        Assert.AreEqual(0, work.NodesCreated, "no node is created");
        Assert.AreEqual(0, work.TreeMutations);
        Assert.AreEqual(layouts, Probe.Layouts, "nothing is laid out");
        Assert.AreEqual(shapes, ui.Text.ShapeCalls, "no text is shaped");
        Assert.AreEqual(renders + frames, ui.Renderer.RenderCount, "only repaints across transition frames");
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
        Assert.AreEqual(Dark(FluentColors.TextFillColorPrimary), ui.Scene.MonoSprites[0].Color);
    }

    [TestMethod]
    public void AMissingFamilyFallsBackThroughTheListToTheInterfaceFont()
    {
        var text = new FamilyTextSystem("Segoe UI");
        FontFallback.Clear();
        FontId variable = FontFallback.Resolve(text, FluentTextStyles.TextFamily, 400, false);
        Assert.AreEqual(text.ResolveFont(new FontDescriptor("Segoe UI")), variable, "Segoe UI Variable is missing; Segoe UI is next");

        var none = new FamilyTextSystem();
        FontFallback.Clear();
        Assert.AreEqual(none.ResolveFont(new FontDescriptor(null)), FontFallback.Resolve(none, FluentTextStyles.TextFamily, 400, false),
            "no listed family: the interface font, as on macOS");
        FontFallback.Clear();
    }

    /// <summary>A text system with a set of families; any other name resolves to the interface font, id 0.</summary>
    private sealed class FamilyTextSystem(params string[] families) : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor)
        {
            int index = descriptor.Family is null ? -1 : Array.IndexOf(families, descriptor.Family);
            return new FontId(index + 1);
        }

        public FontMetrics GetFontMetrics(FontId font, float size) => default;

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => output.EndRun(0);

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX) => default;
    }

    [TestMethod]
    public void ColorLinksResolveForwardChainsBreakCyclesAndClearLinksWhenAppOverridesWithFixedColor()
    {
        ColorToken targetLater = ColorToken.Define(Color.Rgb(10, 20, 30), Color.Rgb(40, 50, 60));
        ColorToken linkedFirst = ColorToken.Define(Color.Rgb(1, 1, 1), Color.Rgb(2, 2, 2));
        ColorToken chainHead = ColorToken.Define(Color.Rgb(3, 3, 3), Color.Rgb(4, 4, 4));
        ColorToken cycleA = ColorToken.Define(Color.Rgb(9, 9, 9), Color.Rgb(9, 9, 9));
        ColorToken cycleB = ColorToken.Define(Color.Rgb(8, 8, 8), Color.Rgb(8, 8, 8));

        Color overrideColor = Color.Rgb(200, 100, 50);
        Theme themed = Theme.Light.With(b => b
            .Set(linkedFirst, targetLater)
            .Set(chainHead, linkedFirst)
            .Set(targetLater, overrideColor)
            .Set(cycleA, cycleB)
            .Set(cycleB, cycleA));

        Assert.AreEqual(overrideColor, themed.Get(linkedFirst), "forward link resolves dynamically through updated target");
        Assert.AreEqual(overrideColor, themed.Get(chainHead), "chained links follow transitively");
        Assert.AreEqual(default, themed.Get(cycleA), "cycle protection breaks loop and returns transparent default");
        Assert.AreEqual(default, themed.Get(cycleB));

        // Design link + Application fixed color override via ThemeOverrides.Combine / ClearLinksOfColors.
        var designBuilder = new ThemeBuilder(null);
        designBuilder.Set(ThemeColors.HoverFill, targetLater);
        designBuilder.Set(ThemeColors.PressedFill, linkedFirst);

        var fixedOverride = Color.Rgb(123, 45, 67);
        var appBuilder = new ThemeBuilder(null);
        appBuilder.Set(ThemeColors.HoverFill, fixedOverride);

        ThemeOverrides? combined = ThemeOverrides.Combine(designBuilder.Build(), appBuilder.Build());
        Assert.IsNotNull(combined);
        Assert.IsTrue(combined.ColorLinks.TryGet(ThemeColors.HoverFill.Id, out int clearedLink) && clearedLink == 0,
            "application fixed color clears design link on the same token");
        Assert.IsTrue(combined.ColorLinks.TryGet(ThemeColors.PressedFill.Id, out int keptLink) && keptLink == linkedFirst.Id,
            "unrelated design link remains intact");
    }
}
