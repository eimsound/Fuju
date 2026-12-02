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
    public void TheFluentTablesHoldWinUIsValues()
    {
        // Common_themeresources_any.xaml, as written there.
        Assert.AreEqual(Color.Argb(0xE4000000), Theme.Light.Get(FluentColors.TextFillColorPrimary));
        Assert.AreEqual(Color.Argb(0xFFFFFFFF), Theme.Dark.Get(FluentColors.TextFillColorPrimary));
        Assert.AreEqual(Color.Argb(0xB3FFFFFF), Theme.Light.Get(FluentColors.ControlFillColorDefault));
        Assert.AreEqual(Color.Argb(0x0FFFFFFF), Theme.Dark.Get(FluentColors.ControlFillColorDefault));
        Assert.AreEqual(Color.Argb(0x29000000), Theme.Light.Get(FluentColors.ControlStrokeColorSecondary));
        Assert.AreEqual(Color.Argb(0xFF202020), Theme.Dark.Get(FluentColors.SolidBackgroundFillColorBase));
        Assert.AreEqual(Color.Argb(0xB3000000), Theme.Dark.Get(FluentColors.FocusStrokeColorInner));
        Assert.AreEqual(Color.Argb(0xFFC42B1C), Theme.Light.Get(FluentColors.SystemFillColorCritical));
        Assert.AreEqual(4, Theme.Light.Get(FluentMetrics.ControlCornerRadius));
        Assert.AreEqual(8, Theme.Light.Get(FluentMetrics.OverlayCornerRadius));
        Assert.AreEqual(TimeSpan.FromMilliseconds(83), Theme.Light.Get(FluentMotion.ControlFaster).Duration);
        Assert.AreEqual(new TextStyle(FluentTextStyles.DisplayFamily, 28, 36, 600), Theme.Light.Get(FluentTextStyles.Title));
    }

    [TestMethod]
    public void TheAccentFillsAreTheDefaultBluesShades()
    {
        // Windows 11 default-blue AccentPalette: Dark1 #0067C0 (light AccentFillColorDefault), Light2 #4CC2FF (dark).
        Assert.AreEqual(Color.Hex(0x0067C0), Theme.Light.Get(FluentColors.AccentFillColorDefault));
        Assert.AreEqual(Color.Hex(0x0067C0).WithAlpha(0.9f), Theme.Light.Get(FluentColors.AccentFillColorSecondary));
        Assert.AreEqual(Color.Hex(0x0067C0).WithAlpha(0.8f), Theme.Light.Get(FluentColors.AccentFillColorTertiary));
        Assert.AreEqual(Color.Hex(0x4CC2FF), Theme.Dark.Get(FluentColors.AccentFillColorDefault));
        Assert.AreEqual(Color.Hex(0x003E92), Theme.Light.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Color.Hex(0x99EBFF), Theme.Dark.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Color.Hex(0x0078D4), Theme.Light.Get(FluentColors.SystemAccentColor));
    }

    [TestMethod]
    public void AnotherAccentGetsShadesOfItsOwnHueOrderedByLightness()
    {
        Theme light = Theme.Create(ThemeVariant.Light, Color.Hex(0x00A050));
        Theme dark = Theme.Create(ThemeVariant.Dark, Color.Hex(0x00A050));
        Color fill = light.Get(FluentColors.AccentFillColorDefault);
        Color darkFill = dark.Get(FluentColors.AccentFillColorDefault);
        Assert.IsTrue(fill.G > fill.R && fill.G > fill.B, "green stays green");
        Assert.IsTrue(Luma(fill) < Luma(Color.Hex(0x00A050)), "the light theme fills with a darker shade");
        Assert.IsTrue(Luma(darkFill) > Luma(Color.Hex(0x00A050)), "the dark theme fills with a lighter shade");
        Assert.IsTrue(Luma(light.Get(FluentColors.AccentTextFillColorSecondary)) < Luma(light.Get(FluentColors.AccentTextFillColorPrimary)));
    }

    private static float Luma(Color c) => 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;

    [TestMethod]
    public void HighContrastTokensTakeTheSystemColours()
    {
        var colors = new HighContrastColors(Color.Black, Color.White, Color.Hex(0x111111), Color.Hex(0xEEEEEE),
            Color.Hex(0x1AEBFF), Color.Black, Color.Hex(0x3FF23F), Color.Hex(0xFFFF00));
        Theme theme = Theme.Create(ThemeVariant.HighContrast, highContrast: colors);
        Assert.AreEqual(Color.White, theme.Get(FluentColors.TextFillColorPrimary), "WindowText");
        Assert.AreEqual(Color.Hex(0x3FF23F), theme.Get(FluentColors.TextFillColorDisabled), "GrayText");
        Assert.AreEqual(Color.Hex(0x111111), theme.Get(FluentColors.ControlFillColorDefault), "ButtonFace");
        Assert.AreEqual(Color.Hex(0xEEEEEE), theme.Get(FluentColors.ControlStrokeColorDefault), "ButtonText");
        Assert.AreEqual(Color.Black, theme.Get(FluentColors.SolidBackgroundFillColorBase), "Window");
        Assert.AreEqual(Color.Hex(0x1AEBFF), theme.Get(FluentColors.ButtonForegroundPointerOver), "Highlight");
        Assert.AreEqual(new Stroke(Color.White), theme.Get(FluentStrokes.ControlElevationBorder), "solid WindowText");
        Assert.IsFalse(theme.Get(FluentElevation.Flyout).IsVisible, "no shadows in high contrast");
    }

    [TestMethod]
    public void TheElevationBorderEdgeIsAtTheBottomInLightAndTheTopInDark()
    {
        Assert.AreEqual(StrokeEdge.Bottom, Theme.Light.Get(FluentStrokes.ControlElevationBorder).Edge);
        Assert.AreEqual(StrokeEdge.Top, Theme.Dark.Get(FluentStrokes.ControlElevationBorder).Edge);
        Assert.AreEqual(StrokeEdge.Bottom, Theme.Dark.Get(FluentStrokes.AccentControlElevationBorder).Edge);
    }

    [TestMethod]
    public void ShadowsFollowWinUIsRecipe()
    {
        Elevation tooltip = Theme.Light.Get(FluentElevation.Tooltip); // depth 16: e = 8
        // The recipe's blur plus 1 (HWCompNodeWinRT.cpp), its opacity as a byte.
        Assert.AreEqual(new Shadow(4, 9, new Color(0, 0, 0, 35 / 255f)), tooltip.Directional);
        Assert.IsFalse(tooltip.Ambient.IsVisible);
        Elevation flyout = Theme.Dark.Get(FluentElevation.Flyout); // depth 32: e = 16
        Assert.AreEqual(new Shadow(8, 17, new Color(0, 0, 0, 66 / 255f)), flyout.Directional);
        Elevation dialog = Theme.Light.Get(FluentElevation.Dialog); // depth 128: e = 64
        Assert.AreEqual(new Shadow(2, (64 / 3f) + 1, new Color(0, 0, 0, 38 / 255f)), dialog.Ambient);
        Assert.AreEqual(new Shadow(32, 65, new Color(0, 0, 0, 48 / 255f)), dialog.Directional);
    }

    [TestMethod]
    public void OverridingAGlobalColourCarriesThroughToTheTokensThatAliasIt()
    {
        Color brand = Color.Hex(0x7A1FA2);
        Theme theme = Theme.Light.With(b => b.Set(FluentColors.AccentFillColorDefault, brand));
        Assert.AreEqual(brand, theme.Get(FluentColors.AccentFillColorDefault));
        Assert.AreEqual(brand, theme.Get(FluentColors.AccentButtonBackground), "the accent button follows");
        Assert.AreEqual(Theme.Light.Get(FluentColors.TextFillColorPrimary), theme.Get(FluentColors.TextFillColorPrimary));
        Assert.AreEqual(brand, theme.WithVariant(ThemeVariant.Dark).Get(FluentColors.AccentFillColorDefault), "overrides survive a variant switch");
    }

    [TestMethod]
    public void ApplicationTokensHaveTypedKeysAndPerVariantDefaults()
    {
        ColorToken brand = ColorToken.Define(Color.Hex(0x101010), Color.Hex(0xF0F0F0));
        var spacing = new ThemeToken<Edges>(new Edges(4), new Edges(6), new Edges(8));
        Assert.AreEqual(Color.Hex(0x101010), Theme.Light.Get(brand), "a theme made before the token still resolves it");
        Assert.AreEqual(Color.Hex(0xF0F0F0), Theme.Dark.Get(brand));
        Assert.AreEqual(Color.Hex(0xF0F0F0), Theme.HighContrast.Get(brand), "high contrast defaults to the dark value");
        Assert.AreEqual(new Edges(6), Theme.Dark.Get(spacing));

        Theme custom = Theme.Light.With(b => b.Set(brand, Color.Black).Set(spacing, new Edges(1)));
        Assert.AreEqual(Color.Black, custom.Get(brand));
        Assert.AreEqual(new Edges(1), custom.Get(spacing));
    }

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
    public void SwitchingToAThemeWithAnotherTypeRampLaysOutTheText()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Stack(text = Text("ab")));
        Assert.AreEqual(14, text.Size.Height);

        AppTheme.Light = Theme.Light.With(b => b.Set(FluentTextStyles.Default, new TextStyle(FluentTextStyles.TextFamily, 20)));
        ui.Settle();
        Assert.AreEqual(20, text.Size.Height);
    }

    [TestMethod]
    public void ThemeSwitchingOnTenThousandNodesOnlyRepaints()
    {
        AppTheme.Transition = default;
        const int Count = 10_000;
        Node[] nodes = new Node[Count];
        using var ui = Harness.Open(() =>
        {
            for (int i = 0; i < Count; i++)
            {
                nodes[i] = (i % 2 == 0)
                    ? Stack().Width(4).Height(4).Background(FluentColors.ControlFillColorDefault).Border(1, FluentStrokes.ControlElevationBorder)
                    : Text("x");
            }

            return new Probe(nodes);
        }, width: 400, height: 50_000);
        long layouts = Probe.Layouts;
        Work work = Work.Start();

        // Warm both themes, then measure a switch each way.
        AppTheme.Mode = ThemeMode.Dark;
        ui.Settle();
        AppTheme.Mode = ThemeMode.Light;
        ui.Settle();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        const int Switches = 10; // About 10 ms each (Release, JIT) since the scene orders primitives with a bounds tree.
        for (int i = 0; i < Switches; i++)
        {
            AppTheme.Mode = i % 2 == 0 ? ThemeMode.Dark : ThemeMode.Light;
            ui.Settle();
        }

        watch.Stop();

        // The same repaint without a theme change, to separate resolving from painting and rendering.
        var repaint = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < Switches; i++)
        {
            ui.Host.InvalidatePaint();
            ui.Settle();
        }

        repaint.Stop();

        // Resolving alone: every decorated node against the other theme.
        var resolve = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < Switches; i++)
        {
            Theme theme = i % 2 == 0 ? Theme.Dark : Theme.Light;
            for (int n = 0; n < Count; n += 2)
                _ = nodes[n].StyleData.Prepare(theme, disabled: false).Background;
        }

        resolve.Stop();
        Assert.AreEqual(layouts, Probe.Layouts, "no layout");
        Assert.AreEqual(0, work.Runs + work.NodesCreated + work.TreeMutations, "no rebuild");
        Console.WriteLine("theme switch, 10,000 nodes (5,000 decorated boxes, 5,000 texts), switch and repaint: "
            + (watch.Elapsed.TotalMilliseconds / Switches).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms; the same repaint without a switch: "
            + (repaint.Elapsed.TotalMilliseconds / Switches).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms; resolving the 5,000 decorated nodes against the new theme: "
            + (resolve.Elapsed.TotalMilliseconds / Switches).ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " ms");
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
}
