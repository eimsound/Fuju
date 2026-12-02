using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Theming;

[TestClass]
public sealed class ThemeTransitionTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void DefaultTransitionAnimatesThemeChangesSmoothly()
    {
        Assert.AreEqual(Motion.Milliseconds(250, Easing.FastOutSlowIn), AppTheme.Transition);
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault));

        Color lightBg = Light(FluentColors.ControlSolidFillColorDefault);
        Color darkBg = Dark(FluentColors.ControlSolidFillColorDefault);

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(lightBg, QuadAt(ui, box).Background, "default transition keeps Light on first frame");

        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        Color midBg = QuadAt(ui, box).Background;
        Assert.AreNotEqual(lightBg, midBg);
        Assert.AreNotEqual(darkBg, midBg);

        ui.Settle();
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        AssertColor(darkBg, QuadAt(ui, box).Background);
        AssertColor(Dark(FluentColors.SolidBackgroundFillColorBase), ui.Renderer.LastClear);
    }

    [TestMethod]
    public void ZeroDurationTransitionSnapsThemeChangesAtOnce()
    {
        AppTheme.Transition = default;
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault));

        AppTheme.Mode = ThemeMode.Dark;

        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame());
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
        Assert.AreEqual(Dark(FluentColors.SolidBackgroundFillColorBase), ui.Renderer.LastClear);
    }

    [TestMethod]
    public void LightToDarkAndBackBlendColorsAndClearColorSmoothly()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault));

        Color lightBg = Light(FluentColors.ControlSolidFillColorDefault);
        Color darkBg = Dark(FluentColors.ControlSolidFillColorDefault);
        Color lightClear = Light(FluentColors.SolidBackgroundFillColorBase);
        Color darkClear = Dark(FluentColors.SolidBackgroundFillColorBase);

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame(), "t = 0 frame starts at Light without flashing Dark");
        AssertColor(lightBg, QuadAt(ui, box).Background, "t = 0 fill");
        AssertColor(lightClear, ui.Renderer.LastClear, "t = 0 clear");

        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        float easedMid = Easing.FastOutSlowIn.Evaluate(0.5f);
        Color midBg = QuadAt(ui, box).Background;
        AssertColor(Theme.LerpColor(lightBg, darkBg, easedMid), midBg, "midpoint fill");
        AssertColor(Theme.LerpColor(lightClear, darkClear, easedMid), ui.Renderer.LastClear, "midpoint clear");
        Assert.AreNotEqual(lightBg, midBg);
        Assert.AreNotEqual(darkBg, midBg);

        ui.Settle();
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.AreSame(ui.Host.Theme, ui.Host.PaintTheme);
        AssertColor(darkBg, QuadAt(ui, box).Background, "settled Dark fill");
        AssertColor(darkClear, ui.Renderer.LastClear, "settled Dark clear");

        AppTheme.Mode = ThemeMode.Light;
        Assert.IsTrue(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame(), "reverse t = 0 keeps Dark");
        AssertColor(darkBg, QuadAt(ui, box).Background, "reverse t = 0 fill");

        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        Color backMid = QuadAt(ui, box).Background;
        AssertColor(Theme.LerpColor(darkBg, lightBg, easedMid), backMid, "reverse midpoint fill");
        AssertColor(Theme.LerpColor(darkClear, lightClear, easedMid), ui.Renderer.LastClear, "reverse midpoint clear");

        ui.Settle();
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        AssertColor(lightBg, QuadAt(ui, box).Background, "settled Light fill");
        AssertColor(lightClear, ui.Renderer.LastClear, "settled Light clear");
    }

    [TestMethod]
    public void ThemeTransitionDoesNotRebuildComponentsOrRunLayout()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        Probe.Layouts = 0;
        var host = new CountingComponent();
        using var ui = Harness.Open(() => host);

        int buildsAfterOpen = host.Builds;
        long layoutsAfterOpen = Probe.Layouts;

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(100)));
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(100)));
        ui.Settle();

        Assert.AreEqual(buildsAfterOpen, host.Builds, "theme transition must not rebuild components");
        Assert.AreEqual(layoutsAfterOpen, Probe.Layouts, "theme transition must not trigger layout");
    }

    [TestMethod]
    public void MidTransitionInterruptionsContinueSmoothlyWithoutCyclesOrSnaps()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        Color accentOverride = Color.Hex(0xE81123);
        StackLayout box = null!;
        StackLayout accented = null!;
        using var ui = Harness.Open(() => Column(
            box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault),
            accented = Stack().Width(40).Height(40)
                .Theme(t => t.WithAccent(accentOverride))
                .Background(FluentColors.AccentFillColorDefault)));

        Color lightBg = Light(FluentColors.ControlSolidFillColorDefault);
        Color darkBg = Dark(FluentColors.ControlSolidFillColorDefault);

        // Interrupt 1: Light -> Dark, advance 100 ms, interrupt back to Light.
        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(100)));
        Color mid1 = QuadAt(ui, box).Background;
        Assert.AreNotEqual(lightBg, mid1);
        Assert.AreNotEqual(darkBg, mid1);

        AppTheme.Mode = ThemeMode.Light;
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(mid1, QuadAt(ui, box).Background, "interruption 1 starts from blended frame");

        // Interrupt 2: advance 80 ms, interrupt back to Dark.
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(80)));
        Color mid2 = QuadAt(ui, box).Background;
        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(mid2, QuadAt(ui, box).Background, "interruption 2 starts from second snapshot");

        // Interrupt 3: advance 80 ms, interrupt back to Light (exercises both alternating snapshot buffers).
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(80)));
        Color mid3 = QuadAt(ui, box).Background;
        AppTheme.Mode = ThemeMode.Light;
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(mid3, QuadAt(ui, box).Background, "interruption 3 starts cleanly");

        ui.Settle();
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        AssertColor(lightBg, QuadAt(ui, box).Background, "settles on final Light target");
        AssertColor(Theme.Light.WithAccent(accentOverride).Get(FluentColors.AccentFillColorDefault),
            QuadAt(ui, accented).Background, "derived-accent subtree settles on final target");
    }

    [TestMethod]
    public void ForcedDarkSubtreeStaysSolidDuringTransitions()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        StackLayout plain = null!;
        StackLayout forcedDark = null!;
        using var ui = Harness.Open(() => Column(
            plain = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault),
            forcedDark = Stack().Width(40).Height(40).Theme(ThemeVariant.Dark).Background(FluentColors.ControlSolidFillColorDefault)));

        Color darkBg = Dark(FluentColors.ControlSolidFillColorDefault);
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background);

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background, "forced Dark stays solid at t = 0");
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background, "forced Dark stays solid mid-transition");
        ui.Settle();
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background, "forced Dark stays solid after settle");

        AppTheme.Mode = ThemeMode.Light;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background, "forced Dark stays solid on reverse midpoint");
        Assert.AreNotEqual(darkBg, QuadAt(ui, plain).Background, "unforced sibling is mid-transition");
        ui.Settle();
        AssertColor(darkBg, QuadAt(ui, forcedDark).Background, "forced Dark stays solid after reverse settle");
    }

    [TestMethod]
    public void ReducesMotionSnapsThemeChangeImmediately()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        AppTheme.ReducesMotion = true;
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault));

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);

        // Enabling ReducesMotion mid-transition snaps on the next frame.
        AppTheme.ReducesMotion = false;
        AppTheme.Mode = ThemeMode.Light;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(80)));
        Assert.IsTrue(ui.Host.Clock.IsRunning);

        AppTheme.ReducesMotion = true;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        AssertColor(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void HighContrastTransitionsAlwaysSnapImmediately()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault));

        AppTheme.Mode = ThemeMode.HighContrast;
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(Theme.HighContrast.Get(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ui.Window.Frame());
        AssertColor(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void RetainedPaintMatchesFullRepaintDuringAndAfterTransition()
    {
        AppTheme.Transition = Motion.Milliseconds(250, Easing.FastOutSlowIn);
        bool hovered = false;
        StackLayout staticBox = null!;
        StackLayout dynamicBox = null!;
        using var ui = Harness.Open(() => Column(
            staticBox = Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault),
            dynamicBox = Stack().Width(40).Height(40).Background(() => hovered ? FluentColors.AccentFillColorDefault : FluentColors.LayerFillColorDefault)));

        // Midpoint comparison against explicit full repaint at the same timestamp.
        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(125)));
        AssertSameAsFullRepaint(ui, "midpoint frame");

        // Post-transition retained replay vs full repaint.
        ui.Settle();
        // Force a small repaint on dynamicBox via GroupOpacity so staticBox must replay from the settled theme.
        dynamicBox.GroupOpacity = 0.75f;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0, "static sibling should replay after transition settles");
        AssertSameAsFullRepaint(ui, "post-transition partial repaint");
    }

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        Quad[] beforeQuads = ui.Scene.Quads.ToArray();
        Color beforeClear = ui.Renderer.LastClear;
        byte[] beforePixels = ui.Renderer.Capture().Bytes;

        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": full repaint frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": full repaint must not replay");

        CollectionAssert.AreEqual(beforeQuads, ui.Scene.Quads.ToArray(), what + ": quads");
        Assert.AreEqual(beforeClear, ui.Renderer.LastClear, what + ": clear color");
        CollectionAssert.AreEqual(beforePixels, ui.Renderer.Capture().Bytes, what + ": pixels");
    }

    private sealed class CountingComponent : Component
    {
        public int Builds { get; private set; }

        protected override Node Build()
        {
            Builds++;
            return new Probe(
                Stack().Width(40).Height(40).Background(FluentColors.ControlSolidFillColorDefault),
                Text("Theme").Color(FluentColors.TextFillColorPrimary));
        }
    }
}
