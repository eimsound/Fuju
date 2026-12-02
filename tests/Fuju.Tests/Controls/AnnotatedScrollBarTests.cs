using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class AnnotatedScrollBarTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (UITest Ui, ScrollViewNode Scroller, AnnotatedScrollBarNode Bar) MountWithScrollView(
        AnnotatedScrollBarLabel[] labels,
        float height = 240,
        LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        ScrollViewNode scroller = null!;
        AnnotatedScrollBarNode bar = null!;

        UITest ui = UITest.Mount(() =>
            Row(
                    scroller = ScrollView(
                            Column(
                                    Text("Section A").Height(400),
                                    Text("Section M").Height(400),
                                    Text("Section Z").Height(400))
                                .Width(220))
                        .ScrollBars(false)
                        .Grow()
                        .Height(height),
                    bar = AnnotatedScrollBar(scroller, () => labels))
                .AlignItems(Align.Stretch)
                .Direction(direction)
                .Width(320)
                .Height(height),
            new Size(320, height));

        return (ui, scroller, bar);
    }

    [TestMethod]
    public void LabelClickJumpsScrollerToTargetOffsetAndUpdatesActiveLabel()
    {
        AnnotatedScrollBarLabel[] labels =
        [
            new("Z", 800f),
            new("A", 0f),
            new("M", 400f),
        ];

        var (ui, scroller, bar) = MountWithScrollView(labels);
        using (ui)
        {
            Assert.AreEqual("A", bar.ActiveLabel?.Content);

            ui.Click(ui.FindByText("M"));
            Assert.AreEqual(400f, scroller.ScrollOffset.Y, 0.5f);
            Assert.AreEqual("M", bar.ActiveLabel?.Content);

            ui.Click(ui.FindByText("Z"));
            Assert.AreEqual(800f, scroller.ScrollOffset.Y, 0.5f);
            Assert.AreEqual("Z", bar.ActiveLabel?.Content);
        }
    }

    [TestMethod]
    public void WorksWithVirtualizedListViewAndUpdatesWhenCollectionGrows()
    {
        StateList<string> items =
        [
            "Alpha", "Apricot", "Bravo", "Cedar", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India",
            "Juliet", "Kilo", "Lima", "Mango", "November", "Oscar", "Papa", "Quebec", "Romeo", "Sierra",
            "Tango", "Uniform", "Victor", "Whiskey", "Xray", "Yankee", "Zulu",
        ];
        ListViewNode<string, string> listView = null!;
        AnnotatedScrollBarNode bar = null!;

        using var ui = UITest.Mount(() =>
            Row(
                    listView = ListView(() => items, s => s, s => Text(s)).Grow().Height(240),
                    bar = AnnotatedScrollBar(listView, () =>
                    [
                        new("A", 0f),
                        new("M", 13 * ListViewNode.DefaultItemHeight),
                        new("Z", (items.Count - 1) * ListViewNode.DefaultItemHeight),
                    ]))
                .AlignItems(Align.Stretch)
                .Width(320)
                .Height(240),
            new Size(320, 240));

        listView.Items.ScrollBars(false);
        ui.RunUntilIdle();

        ui.Click(ui.FindByText("M"));
        Assert.AreEqual(13 * ListViewNode.DefaultItemHeight, listView.Items.ScrollOffset.Y, 0.5f);
        Assert.AreEqual("M", bar.ActiveLabel?.Content);

        ui.Click(ui.FindByText("Z"));
        float expectedBottom = listView.Items.MaxScrollOffset.Y;
        Assert.AreEqual(expectedBottom, listView.Items.ScrollOffset.Y, 0.5f, "Label offsets beyond max scroll are clamped.");
    }

    [TestMethod]
    public void DenseLabelsAreCulledWithoutOverlapAndRevealWhenHeightGrows()
    {
        AnnotatedScrollBarLabel[] dense = Enumerable.Range(0, 26)
            .Select(i => new AnnotatedScrollBarLabel(((char)('A' + i)).ToString(), i * 40f))
            .ToArray();

        float maxOffset = 25 * 40f;
        var offset = new Signal<float>(0f);
        var height = new Signal<float>(120f);
        AnnotatedScrollBarNode bar = null!;

        using var ui = UITest.Mount(() =>
            Column(
                bar = AnnotatedScrollBar(
                        () => dense,
                        () => offset.Value,
                        () => maxOffset,
                        () => height.Value,
                        v => offset.Value = v)
                    .Height(() => height.Value)),
            new Size(120, 700));

        int compactCount = bar.VisibleLabels.Count;
        Assert.IsLessThan(8, compactCount, "Dense labels must be culled in a short bar.");
        Assert.AreEqual("A", bar.VisibleLabels[0].Content);

        height.Value = 600f;
        ui.RunUntilIdle();
        Assert.IsGreaterThan(compactCount, bar.VisibleLabels.Count, "Growing the bar reveals previously culled labels.");
        Assert.HasCount(dense.Length, bar.VisibleLabels);
    }

    [TestMethod]
    public void DraggingThumbOpensFloatingDetailCalloutUpdatesAndClosesOnRelease()
    {
        AnnotatedScrollBarLabel[] labels =
        [
            new("A", 0f),
            new("M", 450f),
            new("Z", 900f),
        ];

        var (ui, scroller, bar) = MountWithScrollView(labels, height: 240);
        using (ui)
        {
            Rect thumb = bar.Thumb.BoundsInWindow;
            var start = new Point(thumb.X + (thumb.Width * 0.5f), thumb.Y + (thumb.Height * 0.5f));
            Rect track = bar.Track.BoundsInWindow;

            ui.Window.Move(start);
            ui.Window.Down(start);
            ui.RunUntilIdle();

            Assert.IsTrue(bar.IsDetailVisible);
            Assert.IsNotEmpty(ui.Window.Popups);
            Assert.AreEqual("A", bar.DetailText);

            float midY = track.Y + (track.Height * 0.55f);
            ui.Window.Move(new Point(start.X, midY));
            ui.RunUntilIdle();

            Assert.IsGreaterThan(200f, scroller.ScrollOffset.Y);
            Assert.AreEqual("M", bar.ActiveLabel?.Content);
            Assert.AreEqual("M", bar.DetailText);

            ui.Window.Up(new Point(start.X, midY));
            ui.RunUntilIdle();

            Assert.IsFalse(bar.IsDetailVisible);
            Assert.IsEmpty(ui.Window.Popups);
        }
    }

    [TestMethod]
    public void DetailLabelModifierCustomizesAndCanSuppressCallout()
    {
        var labels = new[]
        {
            new AnnotatedScrollBarLabel("Jan", 0f),
            new AnnotatedScrollBarLabel("Jun", 500f),
        };
        var offset = new Signal<float>(0f);
        bool suppress = false;
        AnnotatedScrollBarNode bar = null!;

        using var ui = UITest.Mount(() =>
            bar = AnnotatedScrollBar(
                    () => labels,
                    () => offset.Value,
                    () => 1000f,
                    () => 200f,
                    v => offset.Value = v)
                .DetailLabel(e =>
                {
                    e.Text = suppress ? null : $"{e.Text} ({(int)e.ScrollOffset}px)";
                })
                .Height(240),
            new Size(240, 300));

        Rect track = bar.Track.BoundsInWindow;
        var mid = new Point(track.X + (track.Width * 0.5f), track.Y + (track.Height * 0.6f));
        ui.Window.Down(mid);
        ui.RunUntilIdle();

        Assert.IsTrue(bar.IsDetailVisible);
        Assert.Contains("Jun (", bar.DetailText ?? string.Empty);

        ui.Window.Up(mid);
        ui.RunUntilIdle();
        Assert.IsFalse(bar.IsDetailVisible);

        suppress = true;
        ui.Window.Down(mid);
        ui.RunUntilIdle();
        Assert.IsFalse(bar.IsDetailVisible, "Clearing e.Text suppresses the floating callout.");
        ui.Window.Up(mid);
        ui.RunUntilIdle();
    }

    [TestMethod]
    public void KeyboardNavigationAndMouseWheelStepThroughRange()
    {
        var labels = new[] { new AnnotatedScrollBarLabel("Start", 0f), new AnnotatedScrollBarLabel("End", 800f) };
        var (ui, scroller, bar) = MountWithScrollView(labels, height: 240);
        using (ui)
        {
            Assert.IsTrue(bar.Focus());
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            Assert.AreEqual(40f, scroller.ScrollOffset.Y, 0.5f);

            ui.Press(Key.FromNamed(NamedKey.PageDown));
            Assert.AreEqual(40f + (240f * 0.875f), scroller.ScrollOffset.Y, 1f);

            ui.Press(Key.FromNamed(NamedKey.End));
            Assert.AreEqual(scroller.MaxScrollOffset.Y, scroller.ScrollOffset.Y, 0.5f);

            ui.Press(Key.FromNamed(NamedKey.ArrowUp));
            Assert.AreEqual(scroller.MaxScrollOffset.Y - 40f, scroller.ScrollOffset.Y, 0.5f);

            ui.Press(Key.FromNamed(NamedKey.Home));
            Assert.AreEqual(0f, scroller.ScrollOffset.Y, 0.5f);

            Rect track = bar.Track.BoundsInWindow;
            ui.Window.Scroll(new Point(track.X + (track.Width * 0.5f), track.Y + 40f), 0f, 120f);
            ui.RunUntilIdle();
            Assert.AreEqual(120f, scroller.ScrollOffset.Y, 0.5f);
        }
    }

    [TestMethod]
    public void RightToLeftMirrorsTrackBeforeLabelsAndHighContrastRendersCleanly()
    {
        var labels = new[] { new AnnotatedScrollBarLabel("A", 0f), new AnnotatedScrollBarLabel("B", 400f) };
        var (ui, _, bar) = MountWithScrollView(labels, height: 240, direction: LayoutDirection.RightToLeft);
        using (ui)
        {
            Rect track = bar.Track.BoundsInWindow;
            Rect firstLabel = ui.FindByText("A").BoundsInWindow;
            Assert.IsLessThan(firstLabel.X, track.X, "In RTL layout the track sits on the left of the labels.");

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

    [TestMethod]
    public void AccessibilityExposesScrollBarRoleAndRangeActions()
    {
        var labels = new[] { new AnnotatedScrollBarLabel("A", 0f), new AnnotatedScrollBarLabel("Z", 800f) };
        var (ui, scroller, _) = MountWithScrollView(labels, height: 240);
        using (ui)
        {
            AccessibleElement element = ui.FindAccessible(SemanticRole.ScrollBar);
            Assert.AreEqual(0d, element.Number, 0.1);
            Assert.AreEqual(scroller.MaxScrollOffset.Y, element.Maximum, 0.5);

            Assert.IsTrue(ui.PerformAccessibilityAction(element, SemanticAction.Increment));
            Assert.AreEqual(40f, scroller.ScrollOffset.Y, 0.5f);

            element = ui.FindAccessible(SemanticRole.ScrollBar);
            Assert.IsTrue(ui.PerformAccessibilityAction(element, new SemanticActionRequest(SemanticAction.SetValue) { Number = 500d }));
            Assert.AreEqual(500f, scroller.ScrollOffset.Y, 0.5f);

            element = ui.FindAccessible(SemanticRole.ScrollBar);
            Assert.IsTrue(ui.PerformAccessibilityAction(element, SemanticAction.Decrement));
            Assert.AreEqual(460f, scroller.ScrollOffset.Y, 0.5f);
        }
    }
}
