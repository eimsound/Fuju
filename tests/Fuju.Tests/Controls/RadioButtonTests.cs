using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class RadioButtonTests
{
    private sealed class Model : Observable
    {
        public int Choice { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout CircleOf(Node row) => Find<StackLayout>(row, s => s.Parent != row && s.Children.Length > 0);

    private static StackLayout DotOf(Node row)
    {
        StackLayout circle = CircleOf(row);
        return Find<StackLayout>(circle, s => s != circle);
    }

    [TestMethod]
    public void RadioButtonsBoundToOneValueSelectOnClickAndSpaceButNotEnterAndNeverDeselect()
    {
        var model = new Model { Choice = 0 };
        RowLayout a = null!, b = null!;
        using var ui = Harness.Open(() => Column(
            a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0),
            b = RadioButton("B", () => model.Choice == 1, () => model.Choice = 1)).Padding(10));
        Color aSelected = QuadAt(ui, CircleOf(a)).Background;
        Color bUnselected = QuadAt(ui, CircleOf(b)).Background;
        Assert.AreNotEqual(aSelected, bUnselected);

        Click(ui, Find<TextNode>(b));
        Assert.AreEqual(1, model.Choice);
        ui.Window.Move(0, 0);
        Finish(ui);
        Assert.AreEqual(bUnselected, QuadAt(ui, CircleOf(a)).Background);
        Assert.AreEqual(aSelected, QuadAt(ui, CircleOf(b)).Background);
        Click(ui, b);
        Assert.AreEqual(1, model.Choice, "a click on the selected one keeps it");

        a.Focus();
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(1, model.Choice, "Enter is ignored");
        ui.Window.Press(Key.Space);
        Assert.AreEqual(0, model.Choice);
    }

    [TestMethod]
    public void StandaloneArrowsMoveFocusAmongSiblingsWrappingWithoutSelecting()
    {
        var model = new Model();
        RowLayout a = null!, b = null!, c = null!;
        using var ui = Harness.Open(() => Column(
            a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0),
            b = RadioButton("B", () => model.Choice == 1, () => model.Choice = 1).Enabled(false),
            c = RadioButton("C", () => model.Choice == 2, () => model.Choice = 2)));
        ui.Window.Tab();
        Assert.AreEqual(a, ui.Host.FocusedNode);
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(c, ui.Host.FocusedNode, "skips the disabled one");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(a, ui.Host.FocusedNode, "wraps");
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual(c, ui.Host.FocusedNode);
        Assert.AreEqual(0, model.Choice, "focus only");
    }

    [TestMethod]
    public void AGroupIsOneTabStopAndItsArrowsSelectWithoutWrapping()
    {
        var model = new Model { Choice = 1 };
        ColumnLayout group = null!;
        using var ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            group = RadioButtons(() => model.Choice, i => model.Choice = i, "A", "B", "C"),
            Button("After", () => { })));
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual(group.Children[1], ui.Host.FocusedNode, "Tab enters at the selected button");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(2, model.Choice, "selection follows focus");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(2, model.Choice, "no wrap");
        Assert.AreEqual(group.Children[2], ui.Host.FocusedNode);
        PressKey(ui, NamedKey.ArrowUp, KeyModifiers.Control);
        Assert.AreEqual(group.Children[1], ui.Host.FocusedNode, $"focused {System.Array.IndexOf(group.Children.ToArray(), ui.Host.FocusedNode)} choice {model.Choice}");
        Assert.AreEqual(2, model.Choice, "Control moves focus only");
        ui.Window.Tab();
        Assert.AreEqual("After", ((TextNode)ui.Host.FocusedNode!.Children[0]).Content, "one stop");
    }

    [TestMethod]
    public void AGroupsDisabledButtonIsGreyedAndSkippedByTabArrowsAndClicks()
    {
        var model = new Model { Choice = -1 };
        var locked = new Signal<bool>(true);
        ColumnLayout group = null!;
        using var ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            group = RadioButtons(() => model.Choice, i => model.Choice = i, ["A", "B", "C"], i => i != 1 || !locked.Value)));
        Assert.IsFalse(group.Children[1].IsEnabled, "B is disabled");
        Click(ui, group.Children[1]);
        Assert.AreEqual(-1, model.Choice, "a disabled button ignores clicks");

        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual(group.Children[0], ui.Host.FocusedNode, "Tab enters at the first enabled button when none is selected");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(group.Children[2], ui.Host.FocusedNode, "the arrow skips the disabled one");
        Assert.AreEqual(2, model.Choice);

        locked.Value = false;
        Finish(ui);
        Assert.IsTrue(group.Children[1].IsEnabled, "isEnabled is tracked");
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual(1, model.Choice);
    }

    [TestMethod]
    public void AFirstDisabledButtonPassesTheTabStopOn()
    {
        var model = new Model { Choice = -1 };
        ColumnLayout group = null!;
        using var ui = Harness.Open(() => Column(
            group = RadioButtons(() => model.Choice, i => model.Choice = i, ["A", "B"], i => i != 0)));
        ui.Window.Tab();
        Assert.AreEqual(group.Children[1], ui.Host.FocusedNode);
    }

    [TestMethod]
    public void AGroupObjectLaysItsButtonsOutAnywhereWithOneTabStopAndMirroredArrows()
    {
        var model = new Model { Choice = 0 };
        RowLayout a = null!, b = null!, c = null!;
        using var ui = Harness.Open(() =>
        {
            var group = new RadioGroup();
            return Column(
                Row(
                    a = group.RadioButton("A", () => model.Choice == 0, () => model.Choice = 0),
                    b = group.RadioButton("B", () => model.Choice == 1, () => model.Choice = 1)),
                Text("Between"),
                c = group.RadioButton("C", () => model.Choice == 2, () => model.Choice = 2),
                Button("After", () => { }))
                .Direction(LayoutDirection.RightToLeft);
        });
        ui.Window.Tab();
        Assert.AreEqual(a, ui.Host.FocusedNode, "enters at the selected one");
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreEqual(b, ui.Host.FocusedNode, "left goes forward in right-to-left layout");
        Assert.AreEqual(1, model.Choice);
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(c, ui.Host.FocusedNode, "across containers");
        Assert.AreEqual(2, model.Choice);
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(c, ui.Host.FocusedNode, "no wrap");
        PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Control);
        Assert.AreEqual(b, ui.Host.FocusedNode);
        Assert.AreEqual(2, model.Choice, "Control moves focus only");
        ui.Window.Tab();
        Assert.AreEqual("After", ((TextNode)ui.Host.FocusedNode!.Children[0]).Content, "one stop");
    }

    [TestMethod]
    public void TheDotGrowsUnderThePointerWithoutLayoutAndEveryFrameEqualsAFullRepaint()
    {
        var model = new Model();
        RowLayout a = null!;
        using var ui = Harness.Open(() => Column(a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0)));
        StackLayout dot = DotOf(a);
        Size restDotSize = dot.Size;
        Point label = UITest.CenterOf(Find<TextNode>(a));
        ui.Window.Move(label.X, label.Y);
        int frames = SettleComparing(ui, "hover");
        Assert.IsGreaterThan(1, frames, "hover animates: " + frames);
        Assert.IsGreaterThan(1f, dot.PeekStyle().Scale);
        Assert.AreEqual(restDotSize, dot.Size, "a paint-time scale");
        ui.Window.Down(label.X, label.Y);
        SettleComparing(ui, "press");
        Assert.IsLessThan(1f, dot.PeekStyle().Scale);
    }

    [TestMethod]
    public void HighContrastAndMirroring()
    {
        AppTheme.Mode = ThemeMode.HighContrast;
        var model = new Model();
        RowLayout a = null!;
        using var ui = Harness.Open(() => Column(a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0)).Direction(LayoutDirection.RightToLeft));
        AssertColor(ui.Host.Theme.HighContrastColors.HighlightText, FillOf(ui, CircleOf(a)).Background, "RadioButtonOuterEllipseCheckedFill");
        Assert.IsTrue(a.Children[0].Position.X > a.Children[1].Position.X, "the circle at the start edge, on the right");
    }

    [TestMethod]
    public void HoverAndPressFramesAllocateNothing()
    {
        var model = new Model();
        RowLayout a = null!;
        using var ui = Harness.Open(() => Column(a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0)));
        Point label = UITest.CenterOf(Find<TextNode>(a));
        Assert.AreEqual(0, Allocations(() =>
        {
            ui.Window.Move(label.X, label.Y);
            Finish(ui);
            ui.Window.Down(label.X, label.Y);
            Finish(ui);
            ui.Window.Up(label.X, label.Y);
            ui.Window.Move(1000, 1000);
            Finish(ui);
        }));
    }

    [TestMethod]
    public void CheckedDotHasUniformBorderAndSubpixelScaleAnimationWithoutCrescentOrSnapWobble()
    {
        RowLayout a = null!;
        using var ui = Harness.Open(() => Column(a = RadioButton("A", () => true, () => { })).Padding(10), scale: 1);
        StackLayout circle = CircleOf(a);
        StackLayout dot = DotOf(a);
        float circleWidth = QuadAt(ui, circle).Bounds.Width;
        Quad dotRest = QuadAt(ui, dot);
        float restWidth = dotRest.Bounds.Width;

        Point label = UITest.CenterOf(Find<TextNode>(a));
        ui.Window.Move(label.X, label.Y);
        float expectedCenterX = dotRest.Bounds.X + (dotRest.Bounds.Width / 2f);
        float expectedCenterY = dotRest.Bounds.Y + (dotRest.Bounds.Height / 2f);
        var frames = new List<Rect>();
        while (Step(ui, 1) == 1)
        {
            // Where the dot is shown: its bounds through its clip entry's transform, which a running scale animates.
            Rect? dotFrame = null;
            foreach (Quad q in ui.Scene.Quads)
            {
                Rect shown = ui.Scene.Clips[(int)q.Clip].Transform.Map(q.Bounds);
                if (shown.Width < circleWidth &&
                    MathF.Abs((shown.X + (shown.Width / 2f)) - expectedCenterX) < 1f &&
                    MathF.Abs((shown.Y + (shown.Height / 2f)) - expectedCenterY) < 1f)
                {
                    dotFrame = shown;
                }
            }

            Assert.IsTrue(dotFrame.HasValue, "dot quad should be rendered on every animation frame");
            frames.Add(dotFrame.Value);
        }

        float hoverWidth = frames[^1].Width;
        Assert.IsGreaterThan(restWidth, hoverWidth);
        bool sawSubpixelSize = false;
        foreach (Rect mid in frames)
        {
            if (mid.Width <= restWidth + 1e-4f || mid.Width >= hoverWidth - 1e-4f)
                continue;
            if (MathF.Abs(mid.Width - MathF.Round(mid.Width)) > 0.01f)
                sawSubpixelSize = true;
            Assert.AreEqual(mid.Width, mid.Height, 1e-3f, "scaled dot remains circular instead of snapping to unequal integers");
            Assert.AreEqual(expectedCenterX, mid.X + (mid.Width / 2f), 1e-2f, "center X stays locked during scale animation");
            Assert.AreEqual(expectedCenterY, mid.Y + (mid.Height / 2f), 1e-2f, "center Y stays locked during scale animation");
        }

        Assert.IsTrue(sawSubpixelSize, "intermediate scale frames should show the dot at fractional sizes");
    }
}
