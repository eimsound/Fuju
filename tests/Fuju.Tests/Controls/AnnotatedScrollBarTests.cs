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
}
