using System.Globalization;
using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>
/// What the semantic model says beyond a node's own element: items a node draws itself, relations to other elements,
/// custom actions, the current item, sorting and the live regions a role implies.
/// </summary>
[TestClass]
public sealed class SemanticModelTests
{
    /// <summary>A chart's items: one series (key 1) of points (keys 100 + index), whose values are tracked state.</summary>
    private sealed class SeriesItems(Signal<double[]> values) : SemanticItems
    {
        public readonly List<(ulong Key, SemanticActionRequest Request)> Performed = [];
        public ulong Focused;

        public override ulong FocusedItem => Focused;

        public Node? Node => Owner;

        protected internal override void GetChildren(ulong parent, List<ulong> keys)
        {
            if (parent == 0)
                keys.Add(1);
            else if (parent == 1)
            {
                for (int i = 0; i < values.Peek().Length; i++)
                    keys.Add(100 + (ulong)i);
            }
        }

        protected internal override void Describe(ulong key, SemanticsBuilder semantics)
        {
            if (key == 1)
            {
                semantics.Role(SemanticRole.Group).Name("Sales");
                return;
            }

            double[] all = values.Value;
            int index = (int)(key - 100);
            semantics.Role(SemanticRole.GraphicsObject).Name("Q" + (index + 1).ToString(CultureInfo.InvariantCulture))
                .Value(index < all.Length ? all[index].ToString(CultureInfo.InvariantCulture) : null)
                .PositionInSet(index + 1, all.Length).Actions(SemanticActions.Focus).CustomAction(0, "Drill down");
        }

        protected internal override Rect GetBounds(ulong key) =>
            key == 1 ? new Rect(0, 0, 100, 50) : new Rect((int)(key - 100) * 20, 10, 10, 40);

        protected internal override bool Perform(ulong key, in SemanticActionRequest request)
        {
            Performed.Add((key, request));
            return request.Action == SemanticAction.CustomAction;
        }
    }

    private static AccessibleElement Find(Harness h, Func<AccessibleElement, bool> match) =>
        h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(match);

    [TestMethod]
    public void ANodesItemsAreElementsUnderItKeptCurrentWithTheStateTheyRead()
    {
        var values = new Signal<double[]>([3, 5, 2]);
        var items = new SeriesItems(values);
        Node chart = null!;
        using var h = Harness.Open(() => Column(Text("Above"),
            chart = Row().Width(100).Height(50).Role(SemanticRole.Figure).AccessibleName("Sales chart").SemanticItems(items)), 300, 200);
        SemanticTree tree = Activate(h);

        AccessibleElement figure = Find(h, e => e.Role == SemanticRole.Figure);
        Assert.AreEqual("Sales chart", figure.Name);
        AccessibleElement series = figure.Children.Single();
        Assert.AreEqual("Sales", series.Name);
        Assert.AreSame(chart, series.ItemOwner);
        Assert.AreEqual(1UL, series.ItemKey);
        string[] points = series.Children.Select(e => e.Name + "=" + e.Value).ToArray();
        CollectionAssert.AreEqual(new[] { "Q1=3", "Q2=5", "Q3=2" }, points);
        AccessibleElement second = series.Children[1];
        Assert.AreEqual(SemanticRole.GraphicsObject, second.Role);
        Assert.AreEqual(2, second.PositionInSet);
        Assert.AreEqual(3, second.SizeOfSet);
        Assert.AreEqual(figure.Bounds.X + 20, second.Bounds.X, 0.01, "an item's bounds are in the node's coordinates");
        Assert.AreEqual(figure.Bounds.Y + 10, second.Bounds.Y, 0.01);
        Assert.AreEqual(40, second.Bounds.Height, 0.01);
        CollectionAssert.AreEqual(new[] { "Drill down" }, second.CustomActions.Select(a => a.Name).ToArray());

        // A value the description read is tracked: the point says its new value, and keeps its element.
        ulong id = second.Id;
        values.Value = [3, 7, 2];
        Settle(h);
        AccessibleElement again = Find(h, e => e.Name == "Q2");
        Assert.AreEqual("7", again.Value);
        Assert.AreEqual(id, again.Id, "the same key is the same element");

        // A point more: the list of keys is read again, and the points that stayed keep their elements.
        values.Value = [3, 7, 2, 9];
        items.Invalidate();
        Settle(h);
        series = Find(h, e => e.Name == "Sales");
        CollectionAssert.AreEqual(new[] { "Q1", "Q2", "Q3", "Q4" }, series.Children.Select(e => e.Name).ToArray());
        Assert.AreEqual(id, series.Children[1].Id);
        Assert.AreEqual(4, series.Children[1].SizeOfSet);
        CheckConsistent(tree);

        // Fewer: the elements of the points gone are gone.
        values.Value = [1];
        items.Invalidate();
        Settle(h);
        series = Find(h, e => e.Name == "Sales");
        Assert.AreEqual("Q1=1", series.Children.Single().Name + "=" + series.Children.Single().Value);
        CheckConsistent(tree);
    }

    [TestMethod]
    public void AnItemIsWhereItsNodeIsScrolledAndScaled()
    {
        var values = new Signal<double[]>([3, 5, 2]);
        var scale = new Signal<float>(1f);
        using var h = Harness.Open(() => ScrollView(Column(
            Row().Height(300),
            Row().Width(100).Height(50).Role(SemanticRole.Figure).AccessibleName("Chart").SemanticItems(new SeriesItems(values))
                .Style(() => new Fuju.Styling.Style().Scale(scale.Value)),
            Row().Height(600))).Height(200), 300, 200);
        Activate(h);
        Rect Point(string name) => Find(h, e => e.Name == name).Bounds;
        Rect Chart() => Find(h, e => e.Role == SemanticRole.Figure).Bounds;
        Assert.AreEqual(Chart().X + 20, Point("Q2").X, 0.01);
        Assert.AreEqual(Chart().Y + 10, Point("Q2").Y, 0.01);

        // Scrolled, with no new layout: the points move with the chart.
        h.Window.Scroll(50, 50, 0, 250);
        Settle(h);
        Assert.IsLessThan(100, Chart().Y, "the chart scrolled up");
        Assert.AreEqual(Chart().X + 20, Point("Q2").X, 0.01);
        Assert.AreEqual(Chart().Y + 10, Point("Q2").Y, 0.01);

        // Scaled about its centre: the points scale with it.
        scale.Value = 2f;
        Settle(h);
        Rect chart = Chart(), point = Point("Q2");
        Assert.AreEqual(200, chart.Width, 0.5);
        Assert.AreEqual(chart.X + 40, point.X, 0.5);
        Assert.AreEqual(chart.Y + 20, point.Y, 0.5);
        Assert.AreEqual(20, point.Width, 0.5);
    }

    [TestMethod]
    public void AnItemTurnsWithItsNode()
    {
        // A chart turned a quarter about its centre: a point 10 by 40 at (20, 10) in it is 40 by 10, turned with it.
        using var h = Harness.Open(() => Column(Row().Width(100).Height(50).Role(SemanticRole.Figure).AccessibleName("Chart")
            .SemanticItems(new SeriesItems(new Signal<double[]>([3, 5, 2]))).Rotate(90)).Padding(60), 300, 300);
        Activate(h);
        Rect chart = Find(h, e => e.Role == SemanticRole.Figure).Bounds, point = Find(h, e => e.Name == "Q2").Bounds;
        Assert.AreEqual(50, chart.Width, 0.5);
        Assert.AreEqual(100, chart.Height, 0.5);
        Assert.AreEqual(40, point.Width, 0.5);
        Assert.AreEqual(10, point.Height, 0.5);
        // Its centre, (25, 30) in the chart, is (-25, 5) from the chart's centre; a quarter turn takes that to (-5, -25).
        float cx = chart.X + (chart.Width / 2), cy = chart.Y + (chart.Height / 2);
        Assert.AreEqual(cx - 5, point.X + (point.Width / 2), 0.5);
        Assert.AreEqual(cy - 25, point.Y + (point.Height / 2), 0.5);
    }

    [TestMethod]
    public void AnItemsActionsReachTheItemsAndFocusGoesToTheNodeAndTheFocusedItem()
    {
        var values = new Signal<double[]>([3, 5, 2]);
        var items = new SeriesItems(values);
        Node chart = null!;
        using var h = Harness.Open(() => Column(Button("Before", () => { }),
            chart = Row().Width(100).Height(50).Focusable().Role(SemanticRole.Figure).AccessibleName("Sales chart").SemanticItems(items)), 300, 200);
        SemanticTree tree = Activate(h);
        AccessibleElement third = Find(h, e => e.Name == "Q3");

        SemanticCustomAction drill = third.CustomActions.Single();
        Assert.IsTrue(h.Host.PerformAccessibilityAction(third, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = drill.Id }));
        Assert.AreEqual(102UL, items.Performed.Single().Key);
        Assert.AreEqual(0, items.Performed.Single().Request.CustomAction);

        // Focus the items do not take themselves focuses the node.
        Assert.IsTrue(h.Host.PerformAccessibilityAction(third, new SemanticActionRequest(SemanticAction.Focus)));
        Assert.IsTrue(chart.IsFocused);
        Settle(h);
        Assert.AreEqual(Find(h, e => e.Role == SemanticRole.Figure).Id, tree.FocusId, "no focused item: the node has the focus");

        // The focused item has it for assistive technologies while the node has the keyboard focus.
        items.Focused = 101;
        items.Invalidate();
        Settle(h);
        Assert.AreEqual(Find(h, e => e.Name == "Q2").Id, tree.FocusId);
        items.Focused = 0;
        items.Invalidate();
        Settle(h);
        Assert.AreEqual(Find(h, e => e.Role == SemanticRole.Figure).Id, tree.FocusId);
    }

    [TestMethod]
    public void ChurnWithItemsKeepsTheTreeConsistentAndSteadyFramesAllocateNothing()
    {
        var values = new Signal<double[]>([1, 2, 3]);
        var items = new SeriesItems(values);
        var shown = new Signal<bool>(true);
        using var h = Harness.Open(() => Column(
            Show(() => shown.Value, () => Row().Width(100).Height(50).Role(SemanticRole.Figure).AccessibleName("Chart").SemanticItems(items)),
            Text("After")), 300, 200);
        SemanticTree tree = Activate(h);
        var random = new Random(11);
        for (int step = 0; step < 150; step++)
        {
            switch (random.Next(4))
            {
                case 0:
                    values.Value = Enumerable.Range(0, random.Next(8)).Select(i => (double)i * step).ToArray();
                    items.Invalidate();
                    break;
                case 1:
                    values.Value = values.Peek().Select(v => v + 1).ToArray();
                    break;
                case 2:
                    shown.Value = !shown.Peek();
                    break;
                default:
                    items.Invalidate();
                    break;
            }

            Settle(h);
            CheckConsistent(tree);
            _ = tree.TakeUpdate(false, []);
        }

        shown.Value = true;
        values.Value = [1, 2, 3, 4, 5];
        items.Invalidate();
        Settle(h);
        Allocations.AssertNone(50, _ =>
        {
            h.Root.InvalidateOwnPaint();
            Settle(h);
        }, "repaints of a window with items");
    }

    [TestMethod]
    public void RelationsReachEveryTargetAndJoinTheTextsThatNameAndDescribe()
    {
        TextNode first = null!, last = null!, error = null!;
        Node list = null!, next = null!, help = null!;
        using var h = Harness.Open(() =>
        {
            first = Text("Given");
            last = Text("name");
            error = Text("Required");
            help = Text("As on your passport");
            list = Column(Text("Suggestions")).Role(SemanticRole.ListBox).AccessibleName("Suggestions");
            next = Button("Next", () => { });
            return Column(first, last, error, help, list, next,
                TextField("").LabelledBy(first, last).DescribedBy(help).Controls(list).ErrorMessage(error).FlowsTo(next)
                    .Details(help).TestId("field"));
        }, 400, 400);
        Activate(h);
        AccessibleElement field = Find(h, e => e.TestId == "field");
        Assert.AreEqual("Given name", field.Name, "several labels are read in order");
        Assert.AreEqual("As on your passport", field.Description);
        Assert.AreEqual("Suggestions", field.Related(SemanticRelation.Controls).Single().Name);
        Assert.AreEqual("Next", field.Related(SemanticRelation.FlowsTo).Single().Name);
        Assert.AreEqual("Required", field.Related(SemanticRelation.ErrorMessage).Single().Value);
        Assert.HasCount(2, field.Related(SemanticRelation.LabelledBy));
        Assert.HasCount(1, field.Related(SemanticRelation.Details));
    }

    [TestMethod]
    public void ARelationGivenByADescriberFollowsItsState()
    {
        var target = new Signal<int>(0);
        Node a = null!, b = null!;
        using var h = Harness.Open(() =>
        {
            a = Text("Panel A").Role(SemanticRole.Region).AccessibleName("A");
            b = Text("Panel B").Role(SemanticRole.Region).AccessibleName("B");
            return Column(a, b, Row().Width(20).Height(20).Focusable().TestId("tab")
                .Semantics(s => s.Role(SemanticRole.Tab).Name("Tab").Controls(target.Value == 0 ? a : b)));
        }, 300, 200);
        Activate(h);
        Assert.AreEqual("A", Find(h, e => e.TestId == "tab").Related(SemanticRelation.Controls).Single().Name);
        target.Value = 1;
        Settle(h);
        Assert.AreEqual("B", Find(h, e => e.TestId == "tab").Related(SemanticRelation.Controls).Single().Name);
    }

    [TestMethod]
    public void CustomActionsAreOfferedByNameAndEachRunsItsOwnHandler()
    {
        var done = new List<string>();
        var locale = new Signal<UiLocale>(new UiLocale("en"));
        using var h = Harness.Open(() => Column(
            Text("Message from Ana").TestId("row").AccessibleAction("Archive", () => done.Add("archive"))
                .AccessibleAction(static () => ControlStrings.Current.Delete, () => done.Add("delete"))).Provide(UiLocale.Key, locale),
            300, 200);
        Activate(h);
        AccessibleElement row = Find(h, e => e.TestId == "row");
        CollectionAssert.AreEqual(new[] { "Archive", "Delete" }, row.CustomActions.Select(a => a.Name).ToArray());
        SemanticCustomAction delete = row.CustomActions.Single(a => a.Name == "Delete");
        locale.Value = new UiLocale("fr");
        Settle(h);
        row = Find(h, e => e.TestId == "row");
        Assert.AreEqual(delete.Id, row.CustomActions.Single(a => a.Name == "Supprimer").Id);
        Assert.IsTrue(h.Host.PerformAccessibilityAction(row, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = delete.Id }));
        CollectionAssert.AreEqual(new[] { "delete" }, done);
        Assert.IsFalse(h.Host.PerformAccessibilityAction(row, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 1234 }),
            "an action the element does not offer is not handled");
    }

    [TestMethod]
    public void TheCurrentItemAndASortedColumnAreStatesOfTheirOwn()
    {
        var page = new Signal<int>(1);
        using var h = Harness.Open(() => Column(
            Row(
                Text("Home").TestId("home").AccessibleCurrent(() => page.Value == 0 ? SemanticCurrent.Page : null),
                Text("Settings").TestId("settings").Semantics(s => s.Role(SemanticRole.Link).Current(page.Value == 1 ? SemanticCurrent.Page : null))),
            Text("Name").TestId("header").Semantics(s => s.Role(SemanticRole.ColumnHeader).Sort(SortDirection.Descending)),
            Text("Step 2").TestId("step").AccessibleCurrent(SemanticCurrent.Step)), 300, 200);
        Activate(h);
        Assert.AreEqual(SemanticCurrent.Page, Find(h, e => e.TestId == "settings").Current);
        Assert.AreEqual(SemanticCurrent.Step, Find(h, e => e.TestId == "step").Current);
        Assert.IsNull(Find(h, e => e.TestId == "home").Current);
        Assert.AreEqual(SortDirection.Descending, Find(h, e => e.TestId == "header").Sort);
        page.Value = 0;
        Settle(h);
        Assert.IsNull(Find(h, e => e.TestId == "settings").Current);
        Assert.AreEqual(SemanticCurrent.Page, Find(h, e => e.TestId == "home").Current, "the modifier's state is tracked");
    }

    [TestMethod]
    public void RolesThatAreLiveRegionsAreLiveWithoutBeingToldAndAnExplicitSettingWins()
    {
        using var h = Harness.Open(() => Column(
            Text("Build started").Role(SemanticRole.Log).TestId("log"),
            Text("Disk full").Role(SemanticRole.Alert).TestId("alert"),
            Text("Quiet").Role(SemanticRole.Status).LiveRegion(Fuju.Accessibility.LiveRegion.Assertive).TestId("status"),
            Text("Plain").TestId("plain")), 300, 200);
        Activate(h);
        Assert.AreEqual(Fuju.Accessibility.LiveRegion.Polite, Find(h, e => e.TestId == "log").Live);
        Assert.AreEqual(Fuju.Accessibility.LiveRegion.Assertive, Find(h, e => e.TestId == "alert").Live);
        Assert.AreEqual(Fuju.Accessibility.LiveRegion.Assertive, Find(h, e => e.TestId == "status").Live);
        Assert.AreEqual(Fuju.Accessibility.LiveRegion.Off, Find(h, e => e.TestId == "plain").Live);
    }
}
