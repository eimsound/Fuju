using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// The system's "always show scroll bars" setting (<see cref="SystemAppearance.ScrollBars"/>): bars that never hide,
/// over the content or beside it, in both directions, followed live, in scrolling containers, lists and popups.
/// </summary>
[TestClass]
public sealed class ScrollBarModeTests
{
    private const float Space = ScrollBar.DefaultThickness + (2 * ScrollBar.EdgeMargin);

    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static void SetMode(Harness ui, ScrollBarMode mode)
    {
        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = mode };
        ui.Settle();
    }

    [TestMethod]
    public void BarsThatNeverHideStayExpandedOverTheContent()
    {
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content = Stack().Height(500)).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        ScrollBar bar = scroll.VerticalBar!;
        Assert.IsFalse(bar.IsIndicatorShown, "auto-hiding: nothing shown until something happens");

        SetMode(ui, ScrollBarMode.AlwaysShown);
        Assert.IsTrue(bar.IsAlwaysShown);
        Assert.IsTrue(bar.IsIndicatorShown);
        Assert.IsTrue(bar.IsExpanded, "WinUI shows the expanded bar when bars do not hide");
        Assert.AreEqual(1f, bar.Visibility);
        Assert.AreEqual(300, content.Size.Width, "over the content: the content keeps the whole width");

        // Time passes and the pointer comes and goes: it stays.
        ui.Window.Wait(TimeSpan.FromSeconds(5));
        Assert.IsTrue(bar.IsIndicatorShown);
        Assert.IsTrue(bar.IsExpanded);

        SetMode(ui, ScrollBarMode.AutoHide);
        Assert.IsFalse(bar.IsAlwaysShown);
        ui.Window.Wait(TimeSpan.FromSeconds(3));
        Assert.IsFalse(bar.IsIndicatorShown, "auto-hiding again: it hides after the usual wait");
        Assert.IsFalse(bar.IsExpanded);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BarsBesideTheContentTakeItsSpaceAtTheEndEdge(bool rightToLeft)
    {
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content = Stack().Height(500)).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        ui.Host.Direction = rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
        SetMode(ui, ScrollBarMode.AlwaysBeside);

        Assert.AreEqual(new Size(300, 200), scroll.Size, "the container keeps its size");
        Assert.AreEqual(300 - Space, content.Size.Width, "the content gives up the bar's space");
        Assert.AreEqual(new Size(300 - Space, 200), scroll.ViewportSize);
        ScrollBar bar = scroll.VerticalBar!;
        Assert.IsTrue(bar.IsVisible && bar.IsAlwaysShown && bar.IsExpanded);
        float barX = rightToLeft ? ScrollBar.EdgeMargin : 300 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness;
        Assert.AreEqual(barX, bar.Position.X);
        Assert.AreEqual(rightToLeft ? Space : 0, content.Position.X, "the content sits beside the bar, on its start side");
        Assert.IsTrue(content.Position.X + content.Size.Width <= (rightToLeft ? 300 : barX), "no overlap");

        // Content that fits needs no bar and keeps the whole width.
        content.Height(100);
        ui.Settle();
        Assert.IsFalse(bar.IsVisible);
        Assert.AreEqual(300, content.Size.Width);
        Assert.AreEqual(0, content.Position.X);
    }

    [TestMethod]
    public void TwoAxesEachGiveUpTheirBarsSpace()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(500, 500), ScrollAxes.Both).Width(200).Height(150)), width: 300, height: 400);
        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(new Size(200, 150), scroll.Size);
        Assert.AreEqual(new Size(200 - Space, 150 - Space), scroll.ViewportSize);
        Assert.IsTrue(scroll.VerticalBar!.IsVisible);
        Assert.IsTrue(scroll.HorizontalBar!.IsVisible);
        Assert.AreEqual(150 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, scroll.HorizontalBar.Position.Y);
    }

    [TestMethod]
    public void ABarWhoseSpaceMakesTheContentOverflowIsKept()
    {
        // 290 wide content fits a 300 wide container, but not beside a vertical bar: the horizontal bar the vertical
        // one causes must come, and neither may flip back.
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(290, 500), ScrollAxes.Both).Width(300).Height(200)), width: 400, height: 400);
        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.IsTrue(scroll.VerticalBar!.IsVisible);
        Assert.IsTrue(scroll.HorizontalBar!.IsVisible, "the vertical bar's space makes the content wider than the viewport");
        Assert.AreEqual(new Size(300 - Space, 200 - Space), scroll.ViewportSize);
        scroll.Height(199);
        ui.Settle();
        scroll.Height(200);
        ui.Settle();
        Assert.AreEqual(new Size(300 - Space, 200 - Space), scroll.ViewportSize, "stable across layouts");
    }

    [TestMethod]
    public void ContainersSizedByTheirContentGrowByTheBar()
    {
        // A drop-down or a menu: as wide as its content, which does not narrow for the bar.
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content = Box(120, 500)).Height(100)), width: 300, height: 400);
        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(120, content.Size.Width);
        Assert.AreEqual(new Size(120 + Space, 100), scroll.Size);
    }

    [TestMethod]
    public void ContainersWithoutBarsKeepNoSpace()
    {
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content = Stack().Height(500)).Height(200).ScrollBars(false)).AlignItems(Align.Stretch), width: 300, height: 400);
        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(300, content.Size.Width);
        Assert.IsFalse(scroll.VerticalBar!.IsVisible);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ListsGiveUpTheBarsSpaceAcrossTheList(bool rightToLeft)
    {
        int[] items = Enumerable.Range(0, 100).ToArray();
        ListNode list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => items, static i => i, static i => Stack().Height(30)).AlignItems(Align.Stretch).Height(200))
            .AlignItems(Align.Stretch).Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight), width: 300, height: 400);
        Node first = list.Children[0];
        Assert.AreEqual(300, first.Size.Width);

        SetMode(ui, ScrollBarMode.AlwaysBeside);
        first = list.Children[0];
        Assert.AreEqual(300 - Space, first.Size.Width, "items narrow for the bar");
        Assert.AreEqual(rightToLeft ? Space : 0, first.Position.X);
        Assert.AreEqual(new Size(300, 200), list.Size);
        Assert.IsTrue(list.VerticalBar!.IsVisible && list.VerticalBar.IsExpanded);

        SetMode(ui, ScrollBarMode.AutoHide);
        Assert.AreEqual(300, list.Children[0].Size.Width, "back over the content");
    }

    [TestMethod]
    public void TheApplicationCanAskForBarsThatNeverHide()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(10, 500)).Height(200)), width: 300, height: 400);
        AppTheme.ScrollBars = ScrollBarMode.AlwaysShown;
        ui.Settle();
        Assert.IsTrue(scroll.VerticalBar!.IsAlwaysShown);
        AppTheme.ScrollBars = null;
        ui.Settle();
        Assert.IsFalse(scroll.VerticalBar.IsAlwaysShown);
    }
    [TestMethod]
    public void PopupsFollowTheSettingAndGrowByTheBar()
    {
        var open = new Signal<bool>(false);
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        using var ui = Harness.Open(() => Column(Column().Width(80).Height(30),
            ShowPopup(() => open.Value, () => scroll = ScrollView(content = Box(120, 500)).Height(100), new PopupOptions())), 400, 300);
        open.Value = true;
        ui.Pump();
        Assert.AreEqual(120, scroll.Size.Width);

        SetMode(ui, ScrollBarMode.AlwaysBeside);
        ui.Pump();
        Assert.AreEqual(120, content.Size.Width, "a drop-down's content does not narrow");
        Assert.AreEqual(120 + Space, scroll.Size.Width, "the popup grows by the bar; mode " + scroll.Host?.ScrollBars + ", popup host " + (scroll.Host == ui.Host ? "main" : "own") + ", bar " + scroll.VerticalBar!.IsVisible);
        Assert.IsTrue(scroll.VerticalBar!.IsAlwaysShown);
    }
    [TestMethod]
    [DataRow(ScrollBarMode.AlwaysShown)]
    [DataRow(ScrollBarMode.AlwaysBeside)]
    public void ABarThatNeverHidesLetsTheWindowGoIdleAfterThePointerLeaves(ScrollBarMode mode)
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Stack().Height(500)).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        SetMode(ui, mode);
        ScrollBar bar = scroll.VerticalBar!;
        Point on = StyleTestSupport.Origin(bar);
        ui.Window.Move(new Point(on.X + 6, on.Y + 100));
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Window.Move(new Point(10, 300));
        ui.Window.Leave();
        ui.Window.Wait(TimeSpan.FromSeconds(3));
        Assert.IsTrue(bar.IsExpanded, "it does not contract");
        Assert.IsTrue(bar.IsIndicatorShown, "nor hide");
        Assert.IsFalse(ui.Window.FramePending, "no frame is asked for");
        Assert.IsNull(ui.Window.DelayedFrameAt, "and no wait is left");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATablesHeaderStaysAlignedWithItsCellsBesideTheBar(bool rightToLeft)
    {
        string[] rows = Enumerable.Range(0, 40).Select(i => "r" + i).ToArray();
        TableViewNode<string, string> table = null!;
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using var ui = Harness.Open(() => Column(table = TableView(() => rows, static r => r,
                TableViewColumn("Name", static (string r) => Text(r), Star), TableViewColumn("Other", static (string r) => Text("x"), Star)).Height(300))
            .AlignItems(Align.Stretch).Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight), width: 400, height: 400);
        Node header = FindText(table, "Other").Parent!;
        Node cell = FindText(table, "x").Parent!;
        Assert.AreEqual(StyleTestSupport.Origin(header).X, StyleTestSupport.Origin(cell).X, 0.01f, "the column starts at the same place");
        Assert.AreEqual(header.Size.Width, cell.Size.Width, 0.01f);
        Assert.IsTrue(table.Rows.VerticalBar!.IsVisible);
        float end = rightToLeft ? StyleTestSupport.Origin(header).X : StyleTestSupport.Origin(header).X + header.Size.Width;
        Assert.AreEqual(rightToLeft ? Space : 400 - Space, end, 1, "the last column ends beside the bar");
    }

    [TestMethod]
    public void APopupOpenedWithTheSettingOnHasItsBarsFromItsFirstFrame()
    {
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        string[] items = Enumerable.Range(0, 60).Select(i => "Item " + i).ToArray();
        string? selected = null;
        using var ui = Harness.Open(() => Column(ComboBox(() => selected, v => selected = v, items).TestId("combo")), 400, 300);
        Node combo = ui.Root.Children[0];
        Point at = StyleTestSupport.Origin(combo);
        ui.Window.Click(new Point(at.X + 10, at.Y + 10));
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Count > 0 ? ui.Host.OpenPopupHosts[0] : throw new AssertFailedException("the drop-down did not open");
        ScrollViewNode scroll = FindScroll(popup.Root!) ?? throw new AssertFailedException("no scrolling list in the drop-down");
        Assert.IsTrue(scroll.VerticalBar!.IsVisible && scroll.VerticalBar.IsAlwaysShown);
        Node item = FindText(scroll, "Item 0");
        Assert.IsTrue(StyleTestSupport.Origin(item).X + item.Size.Width <= StyleTestSupport.Origin(scroll.VerticalBar).X, "the items end before the bar");
    }

    [TestMethod]
    public void AListRevealedBeforeItsFirstLayoutKeepsTheRevealBesideTheBar()
    {
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        int[] items = Enumerable.Range(0, 200).ToArray();
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() =>
        {
            list = List(() => items, static i => i, static i => Text("i" + i)).AlignItems(Align.Stretch).Height(200);
            list.ScrollToIndex(120);
            return Column(list).AlignItems(Align.Stretch);
        }, width: 300, height: 400);
        Node shown = FindText(list, "i120");
        Assert.AreEqual(0, StyleTestSupport.Origin(shown).Y - StyleTestSupport.Origin(list).Y, 0.5f, "the revealed item is at the top");
        Assert.AreEqual(300 - Space, shown.Parent == list ? shown.Size.Width : shown.Size.Width, 0.5f);
    }

    [TestMethod]
    public void StartEndRadiiAnimateThroughTheTrackedModifier()
    {
        Fuju.Animation.Animated<RelativeCornerRadii> radii = null!;
        StackLayout box = null!;
        using var ui = Harness.Open(() =>
        {
            radii = Fuju.Animation.Animated.Create(RelativeCornerRadii.Start(0));
            box = Stack().Width(40).Height(20).CornerRadius(() => radii.Value);
            return Column(box).Direction(LayoutDirection.RightToLeft);
        });
        _ = radii.AnimateTo(RelativeCornerRadii.Start(6), Fuju.Animation.Motion.Milliseconds(64));
        ui.Settle();
        Assert.AreEqual(new CornerRadii(0, 6, 6, 0), box.CornerRadii, "the start corners are the right ones");
    }

    [TestMethod]
    public void TheTextAreasBarFollowsTheSettingLive()
    {
        TextEditorNode area = null!;
        using var ui = Harness.Open(() => Column(area = TextArea(string.Join("\n", Enumerable.Range(0, 60).Select(i => "line " + i))).Height(120)).AlignItems(Align.Stretch), width: 300, height: 400);
        ScrollBar bar = area.VerticalBar!;
        Assert.IsTrue(bar.IsVisible, "the text overflows");
        Assert.IsFalse(bar.IsAlwaysShown);
        SetMode(ui, ScrollBarMode.AlwaysShown);
        Assert.IsTrue(bar.IsAlwaysShown && bar.IsExpanded && bar.IsIndicatorShown);
        SetMode(ui, ScrollBarMode.AutoHide);
        Assert.IsFalse(bar.IsAlwaysShown);
    }

    private static TextNode FindText(Node root, string text) =>
        Find<TextNode>(root, t => t.Content == text) ?? throw new AssertFailedException("no text " + text);

    private static ScrollViewNode? FindScroll(Node root) => Find<ScrollViewNode>(root, static _ => true);

    private static T? Find<T>(Node node, Func<T, bool> match)
        where T : Node
    {
        if (node is T t && match(t))
            return t;
        foreach (Node child in node.Children)
        {
            if (Find(child, match) is { } found)
                return found;
        }

        return null;
    }
}
