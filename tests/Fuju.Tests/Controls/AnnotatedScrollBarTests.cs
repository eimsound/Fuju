using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class AnnotatedScrollBarTests
{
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
    public void TheScrollBarNamesTheScrollViewItScrolls()
    {
        var (ui, _, _) = MountWithScrollView([new("A", 0f)]);
        using (ui)
        {
            AccessibleElement view = ui.FindAccessible(SemanticRole.ScrollView);
            Assert.AreEqual(view.Id, ui.FindAccessible(SemanticRole.ScrollBar).Controls?.Id);
        }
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

        Assert.IsLessThan(8, bar.VisibleLabels.Count, "Dense labels must be culled in a short bar.");
        Assert.AreEqual("A", bar.VisibleLabels[0].Content);

        height.Value = 600f;
        ui.RunUntilIdle();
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
    public void LabelWithItsOwnContentKeepsItsNameMakesRoomForItselfAndTakesTheItemHook()
    {
        Node tall = null!;
        AnnotatedScrollBarLabel[] labels =
        [
            new AnnotatedScrollBarLabel(Slot(() => tall = Column(Text("Jan"), Text("2026")).Height(44), "Start"), 0f)
                .ItemContainer(c => c.TestId("first")),
            new("Next", 20f),
            new("End", 800f),
        ];

        var (ui, scroller, bar) = MountWithScrollView(labels);
        using (ui)
        {
            Assert.AreEqual(44f, tall.Bounds.Height);
            CollectionAssert.AreEqual(new[] { "Start", "End" }, bar.VisibleLabels.Select(l => l.Content).ToArray());
            ui.FindAccessible(SemanticRole.Button, "Start");
            ui.FindByTestId("first");

            ui.Click(ui.FindByText("End"));
            ui.Click(tall);
            Assert.AreEqual(0f, scroller.ScrollOffset.Y, 0.5f);
        }
    }

    [TestMethod]
    public void HoveringTheTrackPreviewsTheOffsetInTheDetailTemplateWithoutScrolling()
    {
        AnnotatedScrollBarLabel[] labels = [new("A", 0f), new("Z", 600f)];

        var (ui, scroller, bar) = MountWithScrollView(labels);
        using (ui)
        {
            AnnotatedScrollBarDetail detail = null!;
            bar.DetailTemplate(d =>
            {
                detail = d;
                return Text(() => $"In {d.Label?.Content}");
            });
            Rect track = bar.Track.BoundsInWindow;

            ui.Window.Move(new Point(track.X + 6, track.Bottom - 8));
            ui.RunUntilIdle();
            Assert.IsTrue(bar.IsDetailVisible);
            Assert.AreEqual("Z", bar.DetailText);
            Assert.IsGreaterThan(600f, detail.ScrollOffset);
            Assert.AreEqual(0f, scroller.ScrollOffset.Y);

            ui.Unhover();
            Assert.IsFalse(bar.IsDetailVisible);
        }
    }
}
