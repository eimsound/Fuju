using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SemanticZoomTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed record ContactGroup(string Key, string[] Names);

    private static readonly ContactGroup[] Groups =
    [
        new("A", ["Alice", "Aaron", "Amber", "Arthur"]),
        new("B", ["Bella", "Ben", "Blake", "Brian"]),
        new("C", ["Clara", "Caleb", "Chloe", "Colin"]),
        new("D", ["Diana", "Daniel", "Derek", "Daisy"]),
    ];

    private static (UITest Ui, SemanticZoomNode Zoom, ScrollViewNode Scroller) MountGroupedDirectory()
    {
        SemanticZoomNode zoom = null!;
        ScrollViewNode scroller = null!;
        var anchors = new Dictionary<string, Node>();

        UITest ui = UITest.Mount(() =>
            zoom = SemanticZoom(
                    z =>
                    {
                        var col = Column().Gap(4).Padding(12).AlignItems(Align.Stretch);
                        foreach (ContactGroup group in Groups)
                        {
                            Node header = Row(Text($"Group {group.Key}").TextStyle(FluentTextStyles.BodyStrong))
                                .Style(SemanticZoomStyles.GroupHeader)
                                .Clickable(() => z.ZoomOut(group.Key));
                            anchors[group.Key] = header;
                            col.Add(header);

                            foreach (string name in group.Names)
                                col.Add(Text(name).Height(32).Padding(new Insets(12, 4)));
                        }

                        return scroller = ScrollView(col).Grow();
                    },
                    z =>
                    {
                        var wrap = Wrap().Gap(8).Padding(16);
                        foreach (ContactGroup group in Groups)
                        {
                            string key = group.Key;
                            wrap.Add(
                                Row(Text($"Tile {key}").TextStyle(FluentTextStyles.BodyStrong))
                                    .Width(80)
                                    .Height(60)
                                    .AlignItems(Align.Center)
                                    .Justify(Justify.Center)
                                    .Style(SemanticZoomStyles.GroupTile)
                                    .Clickable(() => z.ZoomIn(key)));
                        }

                        return wrap;
                    })
                .OnViewChanged(e =>
                {
                    if (!e.IsSourceZoomedInView && e.Group is string key && anchors.TryGetValue(key, out Node? target))
                        scroller.ScrollIntoView(target, ScrollAlignment.Start);
                })
                .Width(400)
                .Height(240),
            new Size(400, 240));

        return (ui, zoom, scroller);
    }

    [TestMethod]
    public void GroupHeaderZoomsOutAndGroupTileZoomsInAndScrollsToGroup()
    {
        var (ui, zoom, scroller) = MountGroupedDirectory();
        using (ui)
        {
            Assert.IsTrue(zoom.IsZoomedInView);
            Assert.IsTrue(zoom.ZoomedInView.IsEffectivelyVisible);
            Assert.IsFalse(zoom.ZoomedOutView.IsEffectivelyVisible);
            Assert.IsTrue(zoom.ToggleButton.IsVisible);

            ui.Click(ui.FindByText("Group A"));
            ui.RunAnimations();

            Assert.IsFalse(zoom.IsZoomedInView);
            Assert.IsFalse(zoom.ZoomedInView.IsEffectivelyVisible);
            Assert.IsTrue(zoom.ZoomedOutView.IsEffectivelyVisible);
            Assert.IsFalse(zoom.ToggleButton.IsVisible);
            Assert.AreEqual("A", zoom.ActiveGroup);

            ui.Click(ui.FindByText("Tile D"));
            ui.RunAnimations();

            Assert.IsTrue(zoom.IsZoomedInView);
            Assert.IsTrue(zoom.ZoomedInView.IsEffectivelyVisible);
            Assert.IsFalse(zoom.ZoomedOutView.IsEffectivelyVisible);
            Assert.AreEqual("D", zoom.ActiveGroup);
            Assert.IsGreaterThan(200f, scroller.ScrollOffset.Y, "Zooming into group D scrolls the zoomed-in view to that section.");
        }
    }

    [TestMethod]
    public void MarkedGroupsKeepThePlaceAcrossASwitchHoweverItIsMade()
    {
        SemanticZoomNode zoom = null!;
        ScrollViewNode items = null!, index = null!;
        var headers = new Dictionary<string, Node>();
        var tiles = new Dictionary<string, Node>();
        using UITest ui = UITest.Mount(() => ScrollView(Column(
            zoom = SemanticZoom(
                z =>
                {
                    var column = Column();
                    foreach (ContactGroup group in Groups)
                    {
                        column.Add(headers[group.Key] = Button($"Group {group.Key}", () => z.ZoomOut(group.Key)).ZoomGroup(group.Key));
                        foreach (string name in group.Names)
                            column.Add(Text(name).Height(60));
                    }

                    return items = ScrollView(column);
                },
                z =>
                {
                    var column = Column();
                    foreach (ContactGroup group in Groups)
                        column.Add(tiles[group.Key] = Button($"Tile {group.Key}", () => z.ZoomIn(group.Key)).Height(100).ZoomGroup(group.Key));
                    return index = ScrollView(column);
                }).Width(400).Height(240),
            Spacer().Height(1000))), new Size(400, 240));

        ui.Click(zoom.ToggleButton);
        ui.RunAnimations();
        Assert.AreEqual("A", zoom.ActiveGroup, "what is at the top");
        ui.Scroll(index, 0, 1000);
        ui.Click(tiles["C"]);
        ui.RunAnimations();
        Assert.AreEqual(0, headers["C"].BoundsInWindow.Y, 0.5f, "its header is at the top");
        Assert.AreEqual(headers["C"], ui.Host.FocusedNode);

        // The wheel over an item far below its header, with the focus elsewhere.
        items.ScrollTo(0, headers["D"].Bounds.Y - 100);
        ui.RunUntilIdle();
        ui.Window.Scroll(new ScrollEvent(new Point(20, 60), 0f, 120f) { Modifiers = KeyModifiers.Control, IsPrecise = true });
        ui.RunAnimations();
        Assert.AreEqual("C", zoom.ActiveGroup);
        Assert.IsTrue(new Rect(0, 0, 400, 240).Contains(UITest.CenterOf(tiles["C"])), "its tile is in view");
        ui.Press(Key.Escape);
        ui.RunAnimations();
        Assert.AreEqual(0, headers["C"].BoundsInWindow.Y, 0.5f, "a key goes to the focused tile's group");
        Assert.AreEqual(0, zoom.BoundsInWindow.Y, "the page around does not move");
    }

    [TestMethod]
    public void ControlWheelZoomsBetweenViewsWithoutScrollingInnerScrollView()
    {
        var (ui, zoom, scroller) = MountGroupedDirectory();
        using (ui)
        {
            // Plain wheel scrolls the inner ScrollView.
            ui.Window.Scroll(new ScrollEvent(new Point(150, 120), 0f, 80f) { IsPrecise = true });
            ui.RunUntilIdle();
            float scrolledOffset = scroller.ScrollOffset.Y;
            Assert.IsGreaterThan(0f, scrolledOffset);

            // Ctrl + positive DeltaY zooms out without altering scroller offset.
            ui.Window.Scroll(new ScrollEvent(new Point(150, 120), 0f, 120f)
            {
                Modifiers = KeyModifiers.Control,
                IsPrecise = true,
            });
            ui.RunAnimations();
            Assert.IsFalse(zoom.IsZoomedInView);
            Assert.AreEqual(scrolledOffset, scroller.ScrollOffset.Y, 0.5f);

            // Ctrl + negative DeltaY zooms back in.
            ui.Window.Scroll(new ScrollEvent(new Point(150, 120), 0f, -120f)
            {
                Modifiers = KeyModifiers.Control,
                IsPrecise = true,
            });
            ui.RunAnimations();
            Assert.IsTrue(zoom.IsZoomedInView);
            Assert.AreEqual(scrolledOffset, scroller.ScrollOffset.Y, 0.5f);
        }
    }

    [TestMethod]
    public void TwoFingerTouchPinchSwitchesViewsWhileSingleTouchMoveDoesNot()
    {
        var (ui, zoom, _) = MountGroupedDirectory();
        using (ui)
        {
            ui.Swipe(zoom, 100, 0);
            Assert.IsTrue(zoom.IsZoomedInView, "one finger does not switch views");

            ui.Pinch(zoom, 0.6f, spread: 200);
            ui.RunAnimations();
            Assert.IsFalse(zoom.IsZoomedInView, "fingers that come together zoom out");

            ui.Pinch(zoom, 1.8f);
            ui.RunAnimations();
            Assert.IsTrue(zoom.IsZoomedInView, "fingers that spread zoom in");
        }
    }

    [TestMethod]
    public void KeyboardShortcutsAndToggleButtonSwitchViewsAndRespectCanChangeViews()
    {
        var allowSwitch = new Signal<bool>(true);
        var started = new List<bool>();
        var ended = new List<bool>();
        SemanticZoomNode zoom = null!;

        using var ui = UITest.Mount(() =>
            zoom = SemanticZoom(
                    () => Column(Button("Detail", () => { })).Padding(12),
                    () => Column(Button("Overview", () => { })).Padding(12))
                .CanChangeViews(() => allowSwitch.Value)
                .OnViewChangeStarted(e => started.Add(e.IsSourceZoomedInView))
                .OnViewChanged(e => ended.Add(e.IsSourceZoomedInView))
                .Width(320)
                .Height(200),
            new Size(320, 200));

        // ToggleButton click zooms out.
        ui.Click(zoom.ToggleButton);
        ui.RunAnimations();
        Assert.IsFalse(zoom.IsZoomedInView);
        CollectionAssert.AreEqual(new[] { true }, started);
        CollectionAssert.AreEqual(new[] { true }, ended);

        // Escape zooms back in.
        ui.Press(Key.FromNamed(NamedKey.Escape));
        ui.RunAnimations();
        Assert.IsTrue(zoom.IsZoomedInView);

        // Ctrl + '-' zooms out, Ctrl + '=' zooms in.
        ui.Press(Key.FromCodePoint('-'), KeyModifiers.Control);
        ui.RunAnimations();
        Assert.IsFalse(zoom.IsZoomedInView);

        ui.Press(Key.FromCodePoint('='), KeyModifiers.Control);
        ui.RunAnimations();
        Assert.IsTrue(zoom.IsZoomedInView);

        // Disabling CanChangeViews hides toggle button and blocks gestures/shortcuts/code.
        allowSwitch.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(zoom.ToggleButton.IsVisible);

        zoom.ZoomOut();
        ui.Press(Key.FromCodePoint('-'), KeyModifiers.Control);
        ui.Window.Scroll(new ScrollEvent(new Point(100, 100), 0f, 120f)
        {
            Modifiers = KeyModifiers.Control,
            IsPrecise = true,
        });
        ui.RunAnimations();
        Assert.IsTrue(zoom.IsZoomedInView);
    }

    [TestMethod]
    public void ZoomToggle_FollowsShowsZoomToggle_BeforeAnyViewChange()
    {
        var shows = new Signal<bool>(false);
        SemanticZoomNode zoom = null!;
        using UITest ui = UITest.Mount(
            () => zoom = SemanticZoom(() => Text("in"), () => Text("out")).ShowsZoomToggle(() => shows.Value).Width(300).Height(200),
            new Size(300, 200));
        ui.RunUntilIdle();
        Assert.IsFalse(zoom.ToggleButton.IsVisible);

        shows.Value = true;
        ui.RunUntilIdle();
        Assert.IsTrue(zoom.ToggleButton.IsVisible);

        shows.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(zoom.ToggleButton.IsVisible);
    }

    [TestMethod]
    public void ZoomToggle_FollowsCanChangeViews_BeforeAnyViewChange()
    {
        var can = new Signal<bool>(true);
        SemanticZoomNode zoom = null!;
        using UITest ui = UITest.Mount(
            () => zoom = SemanticZoom(() => Text("in"), () => Text("out")).CanChangeViews(() => can.Value).Width(300).Height(200),
            new Size(300, 200));
        ui.RunUntilIdle();
        Assert.IsTrue(zoom.ToggleButton.IsVisible);

        can.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(zoom.ToggleButton.IsVisible);

        zoom.CanChangeViews = true;
        ui.RunUntilIdle();
        Assert.IsTrue(zoom.ToggleButton.IsVisible, "a plain value replaces the condition");
    }

    [TestMethod]
    public void SwitchThatNamesNoGroup_AsksTheViewBeingLeftWhereTheUserActed()
    {
        var requests = new List<SemanticZoomGroupRequest>();
        var groups = new List<object?>();
        var zoomedIn = new Signal<bool>(true);
        SemanticZoomNode zoom = null!;
        Node detail = null!;
        using UITest ui = UITest.Mount(
            () => zoom = SemanticZoom(
                    () => zoomedIn.Value,
                    v => zoomedIn.Value = v,
                    () => Column(detail = Button("Detail", () => { })).Padding(20),
                    () => Column(Button("Overview", () => { })))
                .GroupAt(request =>
                {
                    requests.Add(request);
                    return request.IsSourceZoomedInView ? "M" : "N";
                })
                .OnViewChanged(e => groups.Add(e.Group))
                .Width(320)
                .Height(200),
            new Size(320, 200));

        ui.Window.Scroll(new ScrollEvent(new Point(150, 120), 0f, 120f) { Modifiers = KeyModifiers.Control });
        ui.RunAnimations();
        Assert.AreEqual(new Point(150, 120), requests[0].Position);
        Assert.IsTrue(requests[0].IsSourceZoomedInView);

        ui.Pinch(zoom, 1.8f);
        ui.RunAnimations();
        Assert.IsNotNull(requests[1].Position);

        detail.Focus();
        ui.Press(Key.FromCodePoint('-'), KeyModifiers.Control);
        ui.RunAnimations();
        Assert.IsNull(requests[2].Position);
        Assert.AreSame(detail, requests[2].FocusedNode);

        zoomedIn.Value = true;
        ui.RunAnimations();
        CollectionAssert.AreEqual(new object[] { "M", "N", "M", "N" }, groups);
        Assert.AreEqual("N", zoom.ActiveGroup);

        zoom.ZoomOut("Z");
        ui.RunAnimations();
        Assert.AreEqual("Z", zoom.ActiveGroup);
        Assert.HasCount(4, requests);
    }
}
