using Fuju.Animation;
using Fuju.Styling;
using Fuju.Tests.Fakes;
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
    public void SwitchingToDarkBlendsTheFillAndClearColorsSmoothly()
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
    public void StrokeEdgesFlipAtHalfwayAndSingleSideShadowsFadeDuringThemeTransition()
    {
        ElevationToken elevToken = ElevationToken.Define(
            default,
            new Elevation(new Shadow(0, 4, Color.Rgb(0, 0, 0)), new Shadow(8, 12, Color.Rgb(10, 20, 30))),
            default);

        AppTheme.Transition = Motion.Milliseconds(200, Easing.Linear);
        using var ui = Harness.Open(() => Column(
            Stack().Width(60).Height(30).Background(Color.Rgb(240, 240, 240))
                .Border(1, FluentStrokes.ControlElevationBorder)
                .Style(new Style().Elevation(elevToken))));

        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(50)));
        Assert.AreEqual(StrokeEdge.Bottom, ui.Host.PaintTheme.Get(FluentStrokes.ControlElevationBorder).Edge);
        Shadow appearing = ui.Host.PaintTheme.Get(elevToken).Directional;
        Assert.IsTrue(appearing.IsVisible);
        Assert.AreEqual(0.25f, appearing.Color.A, 0.02f, "the shadow fades in from invisible");

        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(100)));
        Assert.AreEqual(StrokeEdge.Top, ui.Host.PaintTheme.Get(FluentStrokes.ControlElevationBorder).Edge);
    }
}
