using Fuju.Accessibility;
using Fuju.Input;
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
    public void ASplitPanelsMinimumsFollowStateAndThePaneTakesItsOwnSizeAgain()
    {
        var minimum = new Signal<float>(50);
        SplitPanelNode panel = null!;
        using Harness ui = Harness.Open(() => panel = SplitPanel(Stack(), Stack(), () => minimum.Value, () => 80, position: () => 100, setPosition: _ => { }), 400, 300);
        Assert.AreEqual(100, panel.StartSize);
        minimum.Value = 180;
        Finish(ui);
        Assert.AreEqual(180, panel.StartSize);
        minimum.Value = 50;
        Finish(ui);
        Assert.AreEqual(100, panel.StartSize);
    }

    [TestMethod]
    public void AGripOnItsOwnResizesThePaneAfterItWithinItsLimits()
    {
        var width = new Signal<float>(100);
        SplitGripNode grip = null!;
        using Harness ui = Harness.Open(() => Row(Stack().Grow(),
            grip = SplitGrip(() => width.Value, v => width.Value = v, minimum: () => 60, maximum: () => 200, resizesEnd: true).AccessibleName("Details width"),
            Stack().Width(() => width.Value)).AlignItems(Align.Stretch), 400, 300);
        Assert.AreEqual(new Size(9, 300), grip.Size);
        Point c = UITest.CenterOf(grip);
        ui.Window.Down(c.X, c.Y);
        ui.Window.Move(c.X - 30, c.Y);
        ui.Window.Up(c.X - 30, c.Y);
        Finish(ui);
        Assert.AreEqual(130, width.Value, "towards the start, the pane after it grows");
        grip.Focus();
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual(122, width.Value);
        PressKey(ui, NamedKey.End);
        Assert.AreEqual(200, width.Value);
        PressKey(ui, NamedKey.Home);
        Assert.AreEqual(60, width.Value);
        var semantics = Semantics(ui, grip);
        Assert.AreEqual(SemanticRole.Splitter, semantics.Role);
        Assert.AreEqual("Details width", semantics.Name);
    }

    [TestMethod]
    public void AnExpanderCreatesItsContentOnFirstExpandSlidesItInAndOutAndKeepsIt()
    {
        var model = new Model();
        int created = 0;
        ColumnLayout expander = null!;
        using var ui = Harness.Open(() => Column(expander = Expander("More", () => { created++; return Stack().Height(60); },
            () => model.Open, v => model.Open = v)).Width(300));
        Node header = expander.Children[0];
        CollapsibleNode body = Find<CollapsibleNode>(expander);
        Assert.IsFalse(body.IsVisible);
        Assert.AreEqual(0, created);

        Click(ui, header);
        Assert.IsTrue(model.Open);
        Assert.AreEqual(1, created);
        Assert.AreEqual(0, body.Slide);

        model.Open = false;
        Finish(ui);
        Assert.IsFalse(body.IsVisible);
        Click(ui, header);
        Assert.IsTrue(body.IsVisible);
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
        CollapsibleNode body = Find<CollapsibleNode>(expander);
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

    [TestMethod]
    public void CollapsibleContentBelowAHeaderOfOnesOwnTurnsBackOnTheWayAndKeepsItsState()
    {
        var model = new Model();
        var read = new Signal<int>(0);
        int created = 0;
        CollapsibleNode area = null!;
        Node below = null!;
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(
            Row(Text("Advanced")).Height(30).Clickable(() => model.Open = !model.Open),
            area = Collapsible(() => model.Open, () =>
            {
                created++;
                _ = read.Value;
                return Column(field = TextField()).Height(100);
            }),
            below = Stack().Height(10)).Width(300));
        Assert.AreEqual(30, below.Position.Y);
        Assert.AreEqual(0, created);

        model.Open = true;
        Step(ui, 5);
        float part = area.Size.Height;
        Assert.IsGreaterThan(0f, part);
        Assert.IsLessThan(100f, part);
        Assert.AreEqual(100, area.Children[0].Size.Height, "the content keeps its height while part of it shows");

        model.Open = false;
        Step(ui, 1);
        Assert.IsGreaterThan(0f, area.Size.Height, "it turns back from where it was");
        Finish(ui);
        Assert.AreEqual(30, below.Position.Y);

        model.Open = true;
        read.Value = 1;
        Finish(ui);
        Assert.AreEqual(130, below.Position.Y);
        Assert.AreEqual(1, created, "kept while collapsed, and what it read while built does not build it again");
        field.Focus();
        model.Open = false;
        Finish(ui);
        Assert.IsFalse(field.IsFocused, "collapsed content does not hold the focus");
    }

    [TestMethod]
    public void AnExpandersHeaderTakesAnyContentNamedByItsTextWithControlsOfItsOwn()
    {
        var model = new Model();
        var on = new Signal<bool>(false);
        var name = new Signal<string>("Network");
        Node toggle = null!;
        using var ui = Testing.UITest.Mount(() => Column(
            Expander(Slot(() => Row(Column(Text(() => name.Value), Text("3 devices")).Grow(), toggle = ToggleSwitch(() => on.Value, v => on.Value = v).AccessibleName("On"))),
                () => Text("Inside"), () => model.Open, v => model.Open = v).TestId("network"),
            Expander(Slot(() => Icon(Glyphs.Search), () => name.Value + " search"), () => Text("Results")).TestId("search")), new Size(400, 400));

        AccessibleElement Header(string id) => ui.Accessibility.DescendantsAndSelf().Single(e => e.TestId == id);
        Assert.AreEqual("Network 3 devices", Header("network").Name);
        Assert.AreEqual("Network search", Header("search").Name);
        Assert.IsTrue(Header("network").DescendantsAndSelf().Any(e => e.Role == SemanticRole.Switch), "the switch is reachable");

        ui.Click(toggle);
        Assert.IsTrue(on.Value);
        Assert.IsFalse(model.Open, "a control in the header takes its own click");
        ui.Click(ui.FindByText("3 devices"));
        Assert.IsTrue(model.Open);

        name.Value = "Netzwerk";
        ui.RunUntilIdle();
        Assert.AreEqual("Netzwerk 3 devices", Header("network").Name);
        Assert.AreEqual("Netzwerk search", Header("search").Name);
        Assert.IsTrue(Header("network").Expanded, "a new text keeps the state");
    }

    [TestMethod]
    public void AnExpandersHeaderTextFollowsItsFunction()
    {
        var name = new Signal<string>("More");
        using var ui = Testing.UITest.Mount(() => Column(Expander(Slot(() => name.Value), () => Text("Inside"))), new Size(400, 400));
        ui.Click(ui.FindByText("More"));
        name.Value = "Mehr";
        ui.RunUntilIdle();
        Assert.IsTrue(ui.FindByRole(SemanticRole.Button, "Mehr").IsMounted);
        Assert.IsTrue(ui.FindByText("Inside").IsVisible);
    }
}
