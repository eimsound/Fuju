using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The split panel and the expander.</summary>
[TestClass]
public sealed class ContainerTests
{
    private sealed class Model : Observable
    {
        public float Split { get => Get(ref field); set => Set(ref field, value); } = 100;

        public bool Open { get => Get(ref field); set => Set(ref field, value); }
    }

    private static (Harness Ui, SplitPanelNode Panel, Model Model) OpenSplit(LayoutDirection direction = LayoutDirection.LeftToRight, Orientation orientation = Orientation.Horizontal)
    {
        var model = new Model();
        SplitPanelNode panel = null!;
        Harness ui = Harness.Open(() => panel = SplitPanel(Stack(), Stack(), orientation, startMinimum: 50, endMinimum: 80,
            position: () => model.Split, setPosition: v => model.Split = v).Direction(direction), width: 400, height: 300);
        return (ui, panel, model);
    }

    [TestMethod]
    public void TheStartPaneKeepsItsSizeTheEndPaneTakesTheRestAndTheDividerIsBetween()
    {
        var (ui, panel, model) = OpenSplit();
        using (ui)
        {
            Assert.AreEqual(100, panel.StartSize);
            Assert.AreEqual(new Rect(101, 0, 299, 300), panel.Children[1].Bounds);
            Assert.AreEqual(100.5f - 4.5f, panel.Divider.Position.X, "a 9 px grip centred on the 1 px line");
            Hover(ui, panel.Divider);
            Assert.AreEqual(CursorShape.ResizeColumn, ui.Window.Cursor);

            Point c = UITest.CenterOf(panel.Divider);
            ui.Window.Down(c.X, c.Y);
            ui.Window.Move(c.X + 60, c.Y);
            ui.Window.Up(c.X + 60, c.Y);
            Finish(ui);
            Assert.AreEqual(160, model.Split);
            ui.Window.Down(c.X + 60, c.Y);
            ui.Window.Move(1000, c.Y);
            ui.Window.Up(1000, c.Y);
            Finish(ui);
            Assert.AreEqual(399 - 80, model.Split, "the end pane's minimum");
        }
    }

    [TestMethod]
    public void TheKeyboardMovesTheDividerMirroredAndHomeAndEndGoToTheLimits()
    {
        var (ui, panel, model) = OpenSplit(LayoutDirection.RightToLeft);
        using (ui)
        {
            Assert.AreEqual(300, panel.Children[0].Position.X, "the start pane on the right");
            panel.Divider.Focus();
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(108, model.Split, "left grows the start pane in right-to-left layout");
            PressKey(ui, NamedKey.Home);
            Assert.AreEqual(50, model.Split, "the start pane's minimum");
            PressKey(ui, NamedKey.End);
            Assert.AreEqual(319, model.Split);
        }
    }

    [TestMethod]
    public void AnExpanderCreatesItsContentOnFirstExpandSlidesItInAndOutAndKeepsIt()
    {
        var model = new Model();
        int created = 0;
        ColumnLayout expander = null!;
        using var ui = Harness.Open(() => Column(expander = Expander("More", () => { created++; return Stack().Height(60); },
            () => model.Open, v => model.Open = v), Stack().Height(10)).Width(300));
        Node header = expander.Children[0];
        ExpanderBody body = Find<ExpanderBody>(expander);
        Assert.IsFalse(body.IsVisible);
        Assert.AreEqual(0, created);

        Click(ui, header);
        Assert.IsTrue(model.Open);
        Assert.AreEqual(1, created);
        Assert.AreEqual(0, body.Slide);
        Assert.IsGreaterThanOrEqualTo(60f, body.Size.Height);

        model.Open = false;
        Step(ui, 4);
        Assert.IsTrue(body.IsVisible, "still sliding away");
        Finish(ui);
        Assert.IsFalse(body.IsVisible);
        Click(ui, header);
        Assert.AreEqual(1, created, "kept while collapsed");
    }

    [TestMethod]
    public void AnExpanderGrowsAndShrinksItsLayoutHeightSmoothlyWithItsContent()
    {
        var model = new Model();
        ColumnLayout expander = null!;
        Node below = null!;
        using var ui = Harness.Open(() => Column(
            expander = Expander("More", () => Stack().Height(60), () => model.Open, v => model.Open = v),
            below = Stack().Height(10)).Width(300));
        ExpanderBody body = Find<ExpanderBody>(expander);
        float collapsedBelowY = below.Position.Y;
        Assert.IsFalse(body.IsVisible);

        model.Open = true;
        Step(ui, 1);
        Assert.IsTrue(body.IsVisible);
        Step(ui, 4);
        float midHeight = body.Size.Height;
        Assert.IsGreaterThan(0f, midHeight, "body height should start growing during expand animation");
        Assert.AreEqual(collapsedBelowY + midHeight, below.Position.Y, 0.5f, "sibling card should move smoothly with the expander body");

        Finish(ui);
        float expandedHeight = body.Size.Height;
        Assert.IsGreaterThan(midHeight, expandedHeight, "body height must not snap immediately to full expanded height");
        Assert.IsGreaterThanOrEqualTo(60f, expandedHeight);
        Assert.AreEqual(collapsedBelowY + expandedHeight, below.Position.Y, 0.5f);

        model.Open = false;
        Step(ui, 4);
        Assert.IsTrue(body.IsVisible);
        Assert.IsGreaterThan(0f, body.Size.Height);
        Assert.IsLessThan(expandedHeight, body.Size.Height);
        Assert.AreEqual(collapsedBelowY + body.Size.Height, below.Position.Y, 0.5f);

        Finish(ui);
        Assert.IsFalse(body.IsVisible);
        Assert.AreEqual(collapsedBelowY, below.Position.Y, 0.01f);
    }
}
