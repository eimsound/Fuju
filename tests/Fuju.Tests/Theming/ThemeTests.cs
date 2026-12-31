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
    public void AnOverlayShownFromASubtreeTakesWhatTheSubtreeInheritsAndFollowsIt()
    {
        Color brand = Color.Hex(0xCA182B);
        var account = new ContextKey<string>("none");
        var shown = new Signal<bool>(true);
        StackLayout scope = null!, opener = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            scope = Stack(
                Stack(opener = Stack().Width(10).Height(10))
                    .Theme(t => t.With(b => b.Set(FluentColors.AccentFillColorDefault, brand)))
            ).Theme(ThemeVariant.Dark).Provide(account, "ada"))));

        StackLayout accent = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault);
        StackLayout fill = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault);
        StackLayout own = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault).Theme(ThemeVariant.Light);
        Node overlay = Column(accent, fill, own);
        ui.Host.ShowOverlay(overlay, modal: true, origin: opener);
        ui.Settle();
        Assert.AreEqual(brand, QuadAt(ui, accent).Background, "the subtree's own tokens");
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, fill).Background, "the subtree's variant");
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, own).Background, "the content's own theme stays");
        Assert.AreEqual(ThemeVariant.Dark, fill.EffectiveTheme.Variant);
        Assert.AreEqual("ada", account.Get(fill), "what the subtree provides");

        scope.Theme(ThemeVariant.Light);
        ui.Settle();
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, fill).Background, "a change above the origin reaches the overlay");
        Assert.AreEqual(brand, QuadAt(ui, accent).Background);

        // The opener goes: the overlay keeps the theme it last had rather than turning to the window's.
        scope.Theme(ThemeVariant.Dark);
        ui.Settle();
        shown.Value = false;
        ui.Settle();
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, fill).Background);
        Assert.AreEqual(ThemeVariant.Light, ui.Host.Theme.Variant);
    }

    [TestMethod]
    public void AnOverlaysAnimatedSurfaceRepaintsInTheThemeItsOriginChangesTo()
    {
        AppTheme.ReducesMotion = true;
        var theme = new Signal<Theme>(Theme.Dark);
        StackLayout scope = null!, opener = null!;
        using var ui = Harness.Open(() => Column(
            Text("Page"),
            scope = Stack(opener = Stack().Width(10).Height(10)).Theme(() => theme.Value)).Theme(Theme.Light));

        // A dialog's surface that fades and grows in over a scrim, as Material's does.
        var motion = new Signal<float>(1);
        StackLayout fill = Stack().Width(10).Height(10).Background(FluentColors.ControlSolidFillColorDefault);
        StackLayout surface = Stack(fill).Padding(4).Background(FluentColors.ControlSolidFillColorDefault).Foreground(ThemeColors.Foreground)
            .Opacity(() => motion.Value).Scale(() => .96f + .04f * motion.Value).Translate(() => new Point(0, 0));
        Node backdrop = Stack().Background(Color.Hex(0x000000)).Opacity(() => 0.3f * motion.Value);
        ui.Host.ShowOverlay(Grid([Star], [Star], backdrop.Cell(0, 0).AlignSelf(Align.Stretch),
            Stack(surface).Cell(0, 0).AlignSelf(Align.Center)), modal: true, origin: opener);
        ui.Settle();
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, surface).Background);

        theme.Value = Theme.Light; // A signal behind the origin's .Theme(...).
        ui.Settle();
        Assert.AreEqual(ThemeVariant.Light, surface.EffectiveTheme.Variant);
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, surface).Background, "the surface");
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, fill).Background, "inside it");

        scope.Theme(Theme.Dark); // A direct call.
        ui.Settle();
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, surface).Background);
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, fill).Background);
    }

    [TestMethod]
    public void AnOverlayFollowsADirectionSetOnItsOriginOrAboveItAfterItOpened()
    {
        var locale = new Signal<UiLocale>(new UiLocale("en"));
        StackLayout middle = null!, trigger = null!;
        using var ui = Harness.Open(() => Column(Stack(
            middle = Stack(trigger = Stack().Width(10).Height(10))).Provide(UiLocale.Key, () => locale.Value)));
        StackLayout content = Stack().Width(10).Height(10);
        ui.Host.ShowOverlay(Column(content), modal: true, origin: trigger);
        ui.Settle();
        Assert.IsFalse(content.IsRightToLeft);

        locale.Value = new UiLocale("ar");
        ui.Settle();
        Assert.IsTrue(content.IsRightToLeft, "the language's direction");

        trigger.FlowDirection = LayoutDirection.LeftToRight;
        ui.Settle();
        Assert.IsFalse(content.IsRightToLeft, "a direction set on the origin");

        trigger.FlowDirection = LayoutDirection.Inherit;
        ui.Settle();
        Assert.IsTrue(content.IsRightToLeft);

        middle.FlowDirection = LayoutDirection.LeftToRight;
        ui.Settle();
        Assert.IsFalse(content.IsRightToLeft, "a direction set between the origin and the language");
        middle.FlowDirection = LayoutDirection.Inherit;
        ui.Settle();
        Assert.IsTrue(content.IsRightToLeft);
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

        ui.Platform.Appearance = new SystemAppearance(IsDark: false, IsHighContrast: true);
        ui.Settle();
        Assert.AreEqual(ThemeVariant.HighContrast, ui.Host.Theme.Variant);

        AppTheme.Mode = ThemeMode.Light;
        ui.Settle();
        Assert.AreEqual(ThemeVariant.Light, ui.Host.Theme.Variant, "the application can force a variant");
    }

    [TestMethod]
    public void TheApplicationsThemeReachesEveryOpenWindow()
    {
        var platform = new TestPlatform();
        WindowHost first = WindowHost.Open(platform, new Window("First", () => Text("1")));
        WindowHost second = WindowHost.Open(platform, new Window("Second", () => Text("2")));
        TestWindow[] windows = [.. platform.Windows];
        Color accent = Color.Rgb(200, 30, 30);

        AppTheme.Mode = ThemeMode.Dark;
        AppTheme.Accent = accent;
        foreach (TestWindow window in windows)
            window.Settle(60);
        Assert.AreEqual((ThemeVariant.Dark, ThemeVariant.Dark), (first.Theme.Variant, second.Theme.Variant));
        Assert.AreEqual(first.Theme.Get(ThemeColors.Accent), second.Theme.Get(ThemeColors.Accent));
        Assert.AreNotEqual(Theme.Dark.Get(ThemeColors.Accent), second.Theme.Get(ThemeColors.Accent), "the accent too");

        // A window closed in between hears of nothing more; the others still follow.
        first.Close();
        AppTheme.Mode = ThemeMode.Light;
        windows[1].Settle(60);
        Assert.AreEqual((ThemeVariant.Dark, ThemeVariant.Light), (first.Theme.Variant, second.Theme.Variant));
        second.Close();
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

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) => default;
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

    [TestMethod]
    public void ReducesTransparencyFollowsAppearanceOverridesAndInvalidatesRetainedPaint()
    {
        Color translucent = Color.Rgba(10, 20, 30, 128);
        Color solid = Color.Rgb(40, 50, 60);
        Color canvasTranslucent = Color.Rgba(70, 80, 90, 128);
        Color canvasSolid = Color.Rgb(100, 110, 120);
        var openPopup = new Signal<bool>(true);
        var probe = new TransparencyProbeNode(translucent, solid);
        var popupProbe = new TransparencyProbeNode(translucent, solid);

        using var ui = Harness.Open(() => new Probe(
            Column(
                probe,
                Canvas(c =>
                {
                    Assert.AreEqual(probe.LastReducesTransparency, c.ReducesTransparency);
                    c.FillRect(new Rect(0, 0, 10, 10), c.ReducesTransparency ? canvasSolid : canvasTranslucent);
                }).Width(10).Height(10),
                ShowPopup(() => openPopup.Value, () => popupProbe))));

        WindowHost popupHost = ui.Host.OpenPopupHosts[0];
        Assert.IsNull(AppTheme.ReducesTransparency);
        Assert.IsFalse(ui.Host.ReducesTransparency);
        Assert.IsFalse(popupHost.ReducesTransparency);
        Assert.IsFalse(probe.LastReducesTransparency);
        Assert.IsFalse(popupProbe.LastReducesTransparency);
        Assert.AreEqual(translucent, ui.Scene.Quads[0].Background);
        Assert.AreEqual(canvasTranslucent, ui.Scene.Quads[1].Background);
        Assert.AreEqual(translucent, ui.Window.Popups[0].TestRenderer.LastScene!.Quads[0].Background);

        // System appearance toggles ReducesTransparency on: repaints main window and popup without rebuilding or laying out.
        Work work = Work.Start();
        long layouts = Probe.Layouts;
        int renders = ui.Renderer.RenderCount;
        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ReducesTransparency = true };
        ui.Settle();

        Assert.AreEqual(1, work.Runs, "only the CanvasNode paint tracker runs");
        Assert.AreEqual(0, work.NodesCreated, "no node is created");
        Assert.AreEqual(0, work.TreeMutations, "the tree is not mutated");
        Assert.AreEqual(layouts, Probe.Layouts, "nothing is laid out");
        Assert.AreEqual(renders + 1, ui.Renderer.RenderCount);
        Assert.IsTrue(ui.Host.ReducesTransparency);
        Assert.IsTrue(popupHost.ReducesTransparency);
        Assert.IsTrue(probe.LastReducesTransparency);
        Assert.IsTrue(popupProbe.LastReducesTransparency);
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, "retained paint must not replay stale translucent frames");
        Assert.AreEqual(solid, ui.Scene.Quads[0].Background);
        Assert.AreEqual(canvasSolid, ui.Scene.Quads[1].Background);
        Assert.AreEqual(solid, ui.Window.Popups[0].TestRenderer.LastScene!.Quads[0].Background);

        // Explicit AppTheme.ReducesTransparency override wins over SystemAppearance and triggers repaint.
        AppTheme.ReducesTransparency = false;
        ui.Settle();
        Assert.IsFalse(ui.Host.ReducesTransparency);
        Assert.IsFalse(popupHost.ReducesTransparency);
        Assert.IsFalse(probe.LastReducesTransparency);
        Assert.IsFalse(popupProbe.LastReducesTransparency);
        Assert.AreEqual(translucent, ui.Scene.Quads[0].Background);
        Assert.AreEqual(canvasTranslucent, ui.Scene.Quads[1].Background);
        Assert.AreEqual(translucent, ui.Window.Popups[0].TestRenderer.LastScene!.Quads[0].Background);

        // Returning AppTheme.ReducesTransparency to null follows SystemAppearance again.
        AppTheme.ReducesTransparency = null;
        ui.Settle();
        Assert.IsTrue(ui.Host.ReducesTransparency);
        Assert.IsTrue(popupHost.ReducesTransparency);
        Assert.AreEqual(solid, ui.Scene.Quads[0].Background);

        // Retained paint entry key rejects patching directly if ReducesTransparency flips without a full repaint.
        ui.Host.PaintEnvironment.Reset(ui.Host.Theme, reducesTransparency: false);
        Assert.IsFalse(ui.Host.SceneTarget!.TryPatch(ui.Host.PaintContext!, ui.Root, null, ui.Scene, new Fuju.Graphics.Scene(), ui.Host.Scale, new Fuju.Graphics.PatchDamage()));
    }

    private sealed class TransparencyProbeNode(Color translucent, Color solid) : Node
    {
        public bool LastReducesTransparency { get; private set; }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(10, 10));

        protected override void PaintContent(Fuju.Graphics.PaintContext context)
        {
            LastReducesTransparency = context.ReducesTransparency;
            context.FillRect(new Rect(0, 0, Size.Width, Size.Height), context.ReducesTransparency ? solid : translucent);
        }
    }
}
