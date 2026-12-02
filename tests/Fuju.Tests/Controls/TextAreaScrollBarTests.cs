using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// A multi-line text area's vertical scroll bar under <see cref="ScrollBarMode.AlwaysBeside"/>: trailing-side
/// reservation in both directions, narrowed line wrapping, unbounded growth, clipping, hit testing, live mode
/// changes, and retained-paint parity.
/// </summary>
[TestClass]
public sealed class TextAreaScrollBarTests
{
    private const float Space = ScrollBar.DefaultThickness + (2 * ScrollBar.EdgeMargin);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static void SetMode(Harness ui, ScrollBarMode mode)
    {
        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = mode };
        ui.Settle();
    }

    private static string OverflowingParagraphs(int firstLineChars, int extraLines) =>
        new string('a', firstLineChars) + "\n" + string.Join('\n', Enumerable.Range(1, extraLines).Select(i => "line " + i));

    private static Pixel ExpectedOver(Color top, Color bottom)
    {
        static byte Channel(float c, float a, byte under) => (byte)Math.Clamp((int)MathF.Floor((c * a + under / 255f * (1 - a)) * 255 + 0.5f), 0, 255);
        Pixel b = Pixel.Of(bottom);
        return new Pixel(Channel(top.R, top.A, b.R), Channel(top.G, top.A, b.G), Channel(top.B, top.A, b.B), 255);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AlwaysBesideNarrowsWrappingAndReservesTrailingSpaceInBothDirections(bool rightToLeft)
    {
        // Width 200 minus TextFieldStyles.Padding (11 + 7 = 18) leaves 182 (181 wrap width).
        // 24 glyphs at 7 px advance = 168 px: fits on one line without the bar (168 <= 181),
        // and wraps to two lines once AlwaysBeside reserves 14 px (168 > 167).
        TextEditorNode area = null!;
        string text = OverflowingParagraphs(24, 15);
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(text).Width(200).Height(100))
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: 300, height: 240);

        ScrollBar bar = area.VerticalBar!;
        Assert.IsTrue(bar.IsVisible, "the text overflows");
        Assert.AreEqual(new Size(200, 100), area.Size);
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount, "fits on one line over the auto-hiding bar");
        Assert.AreEqual(rightToLeft ? 7f : 11f, area.Viewport.Position.X, 0.01f);

        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(new Size(200, 100), area.Size, "the text area keeps its width");
        Assert.AreEqual(182f - Space, area.Viewport.Size.Width, 0.01f, "viewport narrows by the bar's space");
        Assert.AreEqual(2, area.Editor.Layout.Paragraph(0).LineCount, "wrapped line narrows beside the bar");
        Assert.IsTrue(bar.IsVisible && bar.IsAlwaysShown && bar.IsExpanded);

        if (rightToLeft)
        {
            Assert.AreEqual(1 + ScrollBar.EdgeMargin, bar.Position.X, 0.01f, "bar sits on the left in RTL");
            Assert.AreEqual(7f + Space, area.Viewport.Position.X, 0.01f, "viewport shifts right of the bar in RTL");
            Assert.AreEqual(200f - 11f, area.Viewport.Position.X + area.Viewport.Size.Width, 0.01f, "start edge keeps its padding");
            Assert.IsLessThanOrEqualTo(area.Viewport.Position.X, bar.Position.X + bar.Size.Width, "no overlap between bar and viewport");
        }
        else
        {
            Assert.AreEqual(200f - 1f - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, bar.Position.X, 0.01f, "bar sits on the right in LTR");
            Assert.AreEqual(11f, area.Viewport.Position.X, 0.01f, "start edge keeps its padding");
            Assert.IsLessThanOrEqualTo(bar.Position.X, area.Viewport.Position.X + area.Viewport.Size.Width, "no overlap between viewport and bar");
        }

        // Switching to AlwaysShown or AutoHide returns the full width to the text.
        SetMode(ui, ScrollBarMode.AlwaysShown);
        Assert.IsTrue(bar.IsAlwaysShown && bar.IsExpanded);
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
        Assert.AreEqual(rightToLeft ? 7f : 11f, area.Viewport.Position.X, 0.01f);

        SetMode(ui, ScrollBarMode.AutoHide);
        Assert.IsFalse(bar.IsAlwaysShown);
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NonOverflowingTextAreaKeepsFullWidthInAlwaysBeside(bool rightToLeft)
    {
        TextEditorNode area = null!;
        string shortText = new('a', 24);
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(shortText).Width(200).Height(100))
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: 300, height: 240);

        ScrollBar bar = area.VerticalBar!;
        Assert.IsFalse(bar.IsVisible, "text that fits needs no bar");
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
        Assert.AreEqual(rightToLeft ? 7f : 11f, area.Viewport.Position.X, 0.01f);

        // Growing the text past the height adds the bar and narrows the wrap width.
        area.Text = OverflowingParagraphs(24, 15);
        ui.Settle();
        Assert.IsTrue(bar.IsVisible && bar.IsAlwaysShown);
        Assert.AreEqual(182f - Space, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(2, area.Editor.Layout.Paragraph(0).LineCount);

        // Shrinking it back frees the reserved space again.
        area.Text = shortText;
        ui.Settle();
        Assert.IsFalse(bar.IsVisible);
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
    }

    [TestMethod]
    public void UnboundedWidthTextAreaGrowsByTheBarInAlwaysBeside()
    {
        // Inside a Row (unbounded width), 15 glyphs = 105 px + 1 px caret = 106 px; plus 18 px padding = 124 px (> MinWidth 64).
        TextEditorNode area = null!;
        string text = string.Join('\n', Enumerable.Range(0, 20).Select(_ => "abcdefghijklmno"));
        using Harness ui = Harness.Open(() => Row(area = TextArea(text).Height(100)), width: 400, height: 240);

        Assert.AreEqual(124f, area.Size.Width, 0.01f);
        Assert.AreEqual(106f, area.Viewport.Size.Width, 0.01f);

        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(124f + Space, area.Size.Width, 0.01f, "unbounded text area grows by the bar's space");
        Assert.AreEqual(106f, area.Viewport.Size.Width, 0.01f, "viewport keeps the content's width");
        Assert.IsTrue(area.VerticalBar!.IsVisible);
        Assert.AreEqual(124f + Space - 1f - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, area.VerticalBar.Position.X, 0.01f);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UnwrappedTextNeverDrawsUnderneathTheBarInAlwaysBeside(bool rightToLeft)
    {
        // Every line has 40 glyphs (280 px), wider than the 168 px viewport; clipping must keep text out of both
        // the trailing padding gap and the bar's track.
        TextEditorNode area = null!;
        string text = string.Join('\n', Enumerable.Range(0, 16).Select(_ => new string('a', 40)));
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(text).Wrap(false).Width(200).Height(100))
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: 300, height: 240);

        ScrollBar bar = area.VerticalBar!;
        Assert.IsTrue(bar.IsVisible && bar.IsExpanded);
        Assert.AreEqual(182f - Space, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount, "unwrapped text stays on one line");

        // In the captured pixels at line 1's y (y = 24: bar starts at y = 2, so local y = 22 is below the 12 px top arrow
        // and inside line 1's [20, 32] glyph box), the bar's inner track edge (1 px into the 12 px bar, clear of the
        // centred 6 px thumb at [3, 9]) shows the track colour, and the gap beside the bar shows only the field fill.
        Image image = ui.Renderer.Capture();
        Point barOrigin = Origin(bar);
        int trackX = (int)barOrigin.X + 1;
        int gapX = rightToLeft ? (int)(barOrigin.X + bar.Size.Width) + 2 : (int)barOrigin.X - 2;
        int sampleY = (int)barOrigin.Y + 22;
        Theme theme = ui.Host.Theme;
        Color fieldBg = theme.Get(FluentColors.ControlFillColorDefault);
        Color windowBg = theme.Get(FluentColors.SolidBackgroundFillColorBase);
        Pixel fieldOverWindow = ExpectedOver(fieldBg, windowBg);
        Color fieldColor = new(fieldOverWindow.R / 255f, fieldOverWindow.G / 255f, fieldOverWindow.B / 255f, 1);
        Pixel expectedTrack = ExpectedOver(theme.Get(ScrollBarColors.Track), fieldColor);
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(fieldOverWindow, image[gapX, sampleY]),
            $"expected field fill in gap {fieldOverWindow}, got {image[gapX, sampleY]}");
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedTrack, image[trackX, sampleY]),
            $"expected track {expectedTrack}, got {image[trackX, sampleY]}");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CaretBoundsHitTestingAndRetainedPaintHoldInAlwaysBeside(bool rightToLeft)
    {
        TextEditorNode area = null!;
        string text = OverflowingParagraphs(24, 25);
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(text).Header("Notes").HelpText("Saved").Width(240).Height(140))
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: 320, height: 280);

        AssertSameAsFullRepaint(ui, "initial AlwaysBeside layout");

        // Clicking inside the first line maps cleanly in both directions: ASCII text right-aligned in RTL puts index 24
        // on the right edge and index 0 on the left side, inside the reserved trailing bar margin.
        Point vp = Origin(area.Viewport);
        float startClickX = rightToLeft ? vp.X + area.Viewport.Size.Width - 2 : vp.X + 2;
        ui.Window.Click(startClickX, vp.Y + 5);
        Finish(ui);
        Assert.IsTrue(area.IsFocused);
        Assert.AreEqual(rightToLeft ? 24 : 0, area.Selection.Caret, "hit test maps cleanly across the shifted viewport");
        if (rightToLeft)
        {
            ui.Window.Click(vp.X + 2, vp.Y + 5);
            Finish(ui);
            Assert.AreEqual(0, area.Selection.Caret, "clicking left inside the RTL viewport hits index 0");
        }

        Rect caretBounds = ((ITextInputTarget)area).CaretBounds;
        Assert.IsGreaterThanOrEqualTo(area.Viewport.Position.X - 1f, caretBounds.X);
        Assert.IsLessThanOrEqualTo(area.Viewport.Position.X + area.Viewport.Size.Width, caretBounds.X);
        AssertSameAsFullRepaint(ui, "focused");

        // Wheel scroll updates chunks and scrollbar thumb cleanly under retained paint.
        ui.Window.Scroll(vp.X + 40, vp.Y + 20, 0, 80, precise: true);
        ui.Window.Frame();
        Assert.AreEqual(80f, area.ScrollOffset.Y, 0.01f);
        AssertSameAsFullRepaint(ui, "scrolled");

        // Toggling modes re-wraps cleanly and matches full repaint.
        SetMode(ui, ScrollBarMode.AutoHide);
        AssertSameAsFullRepaint(ui, "switched to AutoHide");
        SetMode(ui, ScrollBarMode.AlwaysBeside);
        AssertSameAsFullRepaint(ui, "switched back to AlwaysBeside");
    }

    [TestMethod]
    public void DisabledTextAreaDoesNotShowOrReserveBarInAlwaysBeside()
    {
        TextEditorNode area = null!;
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(OverflowingParagraphs(24, 15)).Enabled(false).Width(200).Height(100)),
            width: 300, height: 240);

        Assert.IsFalse(area.VerticalBar!.IsVisible, "disabled area shows no bar");
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f, "no space reserved when bar is not shown");
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
    }

    [TestMethod]
    public void SteadyScrollingInAlwaysBesideDoesNotRebreakWrappedLines()
    {
        TextEditorNode area = null!;
        string text = OverflowingParagraphs(24, 40);
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;
        using Harness ui = Harness.Open(
            () => Column(area = TextArea(text).Width(200).Height(100)),
            width: 300, height: 240);

        // Warm up scroll path, then verify scrolling does not re-shape or re-break paragraphs.
        Point vp = Origin(area.Viewport);
        ui.Window.Scroll(vp.X + 40, vp.Y + 20, 0, 28, precise: true);
        Finish(ui);
        int shapesBefore = ui.Text.ShapeCalls;
        long bytes = Allocations(() =>
        {
            ui.Window.Scroll(vp.X + 40, vp.Y + 20, 0, 14, precise: true);
            ui.Window.Frame();
            ui.Window.Scroll(vp.X + 40, vp.Y + 20, 0, -14, precise: true);
            ui.Window.Frame();
        });
        Assert.AreEqual(shapesBefore, ui.Text.ShapeCalls, "steady scrolling does not reshape");
        Assert.AreEqual(0, bytes, "steady scrolling in AlwaysBeside allocates nothing");
    }
}
