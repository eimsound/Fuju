using Fuju.Accessibility;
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

    private static (UITest Ui, SemanticZoomNode Zoom, ScrollViewNode Scroller, Dictionary<string, Node> GroupAnchors) MountGroupedDirectory(
        LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        SemanticZoomNode zoom = null!;
        ScrollViewNode scroller = null!;
        var anchors = new Dictionary<string, Node>();
        var started = new List<SemanticZoomViewChangedEventArgs>();
        var completed = new List<SemanticZoomViewChangedEventArgs>();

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
                .OnViewChangeStarted(e => started.Add(e))
                .OnViewChanged(e =>
                {
                    completed.Add(e);
                    if (!e.IsSourceZoomedInView && e.Group is string key && anchors.TryGetValue(key, out Node? target))
                        scroller.ScrollIntoView(target, ScrollAlignment.Start);
                })
                .Direction(direction)
                .Width(400)
                .Height(240),
            new Size(400, 240));

        return (ui, zoom, scroller, anchors);
    }

    [TestMethod]
    public void GroupHeaderZoomsOutAndGroupTileZoomsInAndScrollsToGroup()
    {
        var (ui, zoom, scroller, _) = MountGroupedDirectory();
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
    public void ZoomedInScrollPositionIsPreservedAcrossViewSwitchWithoutGroup()
    {
        var (ui, zoom, scroller, _) = MountGroupedDirectory();
        using (ui)
        {
            scroller.ScrollTo(0f, 140f);
            ui.RunUntilIdle();
            Assert.AreEqual(140f, scroller.ScrollOffset.Y, 0.5f);

            zoom.ZoomOut();
            ui.RunAnimations();
            Assert.IsFalse(zoom.IsZoomedInView);

            zoom.ZoomIn();
            ui.RunAnimations();
            Assert.IsTrue(zoom.IsZoomedInView);
            Assert.AreEqual(140f, scroller.ScrollOffset.Y, 0.5f, "Returning without a target group keeps the previous scroll offset.");
        }
    }

    [TestMethod]
    public void ControlWheelZoomsBetweenViewsWithoutScrollingInnerScrollView()
    {
        var (ui, zoom, scroller, _) = MountGroupedDirectory();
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
        var (ui, zoom, _, _) = MountGroupedDirectory();
        using (ui)
        {
            // Single touch finger drag must not switch views.
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(120, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(220, 120), PointerButton.None)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.RunUntilIdle();
            Assert.IsTrue(zoom.IsZoomedInView);
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, new Point(220, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });

            // Two-finger pinch in: distance shrinks 200 -> 120 (ratio 0.6 <= 0.8) => ZoomOut.
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(100, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(300, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 2,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(140, 120), PointerButton.None)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(260, 120), PointerButton.None)
            {
                PointerType = PointerType.Touch,
                PointerId = 2,
            });
            ui.RunAnimations();
            Assert.IsFalse(zoom.IsZoomedInView);

            ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, new Point(140, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, new Point(260, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 2,
            });

            // Two-finger pinch out: distance expands 100 -> 180 (ratio 1.8 >= 1.2) => ZoomIn.
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(150, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(250, 120), PointerButton.Primary)
            {
                PointerType = PointerType.Touch,
                PointerId = 2,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(110, 120), PointerButton.None)
            {
                PointerType = PointerType.Touch,
                PointerId = 1,
            });
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(290, 120), PointerButton.None)
            {
                PointerType = PointerType.Touch,
                PointerId = 2,
            });
            ui.RunAnimations();
            Assert.IsTrue(zoom.IsZoomedInView);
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
    public void ControlledModeToggleVisibilityRtlAndAccessibilityWork()
    {
        var isZoomedIn = new Signal<bool>(true);
        SemanticZoomNode zoom = null!;

        using var ui = UITest.Mount(() =>
            zoom = SemanticZoom(
                    () => isZoomedIn.Value,
                    v => isZoomedIn.Value = v,
                    () => Column(Text("Items View").Padding(12)),
                    () => Column(Text("Groups View").Padding(12)))
                .Direction(LayoutDirection.RightToLeft)
                .Width(320)
                .Height(200),
            new Size(320, 200));

        // Toggle button sits at bottom-left in RTL (end side).
        Rect btnBounds = zoom.ToggleButton.BoundsInWindow;
        Assert.AreEqual(SemanticZoomStyles.ToggleButtonInset, btnBounds.X, 0.5f, "Bottom-end toggle sits on the left in RTL.");

        AccessibleElement region = ui.FindAccessible(SemanticRole.Region);
        Assert.AreEqual("semantic zoom", region.RoleDescription);
        ui.FindAccessible(SemanticRole.Button, ControlStrings.Current.ZoomOut);

        isZoomedIn.Value = false;
        ui.RunAnimations();
        Assert.IsFalse(zoom.IsZoomedInView);
        Assert.IsTrue(zoom.ZoomedOutView.IsEffectivelyVisible);
        Assert.IsFalse(zoom.ZoomedInView.IsEffectivelyVisible);

        zoom.ShowsZoomToggle = false;
        isZoomedIn.Value = true;
        ui.RunAnimations();
        Assert.IsFalse(zoom.ToggleButton.IsVisible);

        try
        {
            AppTheme.Mode = ThemeMode.HighContrast;
            ui.RunUntilIdle();
        }
        finally
        {
            AppTheme.Reset();
        }
    }
}
