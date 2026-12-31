using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>A design's own scroll bars: sizes, no arrows, its own drawing, in both directions.</summary>
[TestClass]
public sealed class ScrollBarPresenterTests
{
    private readonly Design _previous = AppTheme.Design;

    [TestCleanup]
    public void Cleanup()
    {
        AppTheme.Design = _previous;
        AppTheme.Reset();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADesignGivesScrollBarsTheirSizeTheirPartsAndTheirDrawing(bool rightToLeft)
    {
        var look = new PillBars();
        AppTheme.Design = new PillDesign(look);
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(() =>
        {
            scroll = ScrollView(Stack().Height(2000)).Width(200).Height(200);
            return Column(scroll).Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);
        }, width: 300, height: 300);

        ScrollBar bar = scroll.VerticalBar!;
        Assert.AreEqual(new Size(8, 192), bar.Size);
        Assert.AreEqual(rightToLeft ? 4f : 188f, bar.Position.X, "the design's margin");
        Assert.AreEqual(184f, scroll.ViewportSize.Width, "the space beside the content follows the design's size");
        Assert.AreEqual(0f, bar.Thumb.Position.Y, "without arrows the thumb travels the whole bar");
        Assert.AreEqual(48f, bar.Thumb.Size.Height, "the design's shortest thumb");
        Assert.AreEqual(0, look.Arrows);
        Assert.IsGreaterThan(0, look.Tracks);
        Assert.AreEqual(1f, look.LastThumb.X);
        Assert.AreEqual(6f, look.LastThumb.Width);
        Assert.AreEqual(46f, look.LastThumb.Height);

        // A press at the bar's end pages: there is no arrow to press.
        Point origin = Origin(bar);
        ui.Window.Click(new Point(origin.X + 4, origin.Y + 191));
        Finish(ui);
        Assert.AreEqual(200 * Scroller.PageFraction, scroll.ScrollOffset.Y, 1f);
    }

    [TestMethod]
    public void ADesignChoosesWhenAScrollBarExpandsAndHides()
    {
        AppTheme.Design = new PillDesign(new PillBars());
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(() => Column(scroll = ScrollView(Stack().Height(2000)).Width(200).Height(200)), width: 300, height: 300);
        ScrollBar bar = scroll.VerticalBar!;
        Point origin = Origin(bar);
        ui.Window.Move(new Point(origin.X + 4, origin.Y + 100));
        ui.Window.Wait(TimeSpan.FromMilliseconds(50));
        Assert.IsTrue(bar.IsIndicatorShown);
        Assert.IsFalse(bar.IsExpanded);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        Assert.IsTrue(bar.IsExpanded, "expands after the design's 100 ms");
        ui.Window.Move(new Point(290, 290));
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.IsFalse(bar.IsIndicatorShown, "hides after the design's 500 ms");
    }

    [TestMethod]
    public void ABarsOwnThicknessIsKeptOverTheDesigns()
    {
        AppTheme.Design = new PillDesign(new PillBars());
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(() =>
        {
            scroll = ScrollView(Stack().Height(2000)).Width(200).Height(200);
            scroll.VerticalBar!.Thickness = 20;
            return Column(scroll);
        }, width: 300, height: 300);
        Assert.AreEqual(20f, scroll.VerticalBar!.Size.Width);
    }

    private sealed class PillDesign(ScrollBarPresenter bars) : Design
    {
        public override ScrollBarPresenter ScrollBars => bars;
    }

    private sealed class PillBars : ScrollBarPresenter
    {
        public int Arrows;
        public int Tracks;
        public Rect LastThumb;

        public override float Thickness => 8;

        public override float EdgeMargin => 4;

        public override float ArrowLength => 0;

        public override float MinimumThumbLength => 48;

        public override float ThumbMargin => 1;

        public override TimeSpan HideDelay => TimeSpan.FromMilliseconds(500);

        public override TimeSpan ExpandDelay => TimeSpan.FromMilliseconds(100);

        public override Motion ExpandMotion => Motion.Milliseconds(50);

        public override void PaintTrack(PaintContext context, Theme theme, in ScrollBarPaint bar) => Tracks++;

        public override void PaintArrow(PaintContext context, Theme theme, in ScrollBarPaint bar, Rect bounds, bool atEnd) => Arrows++;

        public override void PaintThumb(PaintContext context, Theme theme, in ScrollBarPaint bar)
        {
            LastThumb = ThumbBounds(bar);
            base.PaintThumb(context, theme, bar);
        }
    }
}
