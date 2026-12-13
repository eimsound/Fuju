using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// A multi-line text area's vertical scroll bar under <see cref="ScrollBarMode.AlwaysBeside"/>: trailing-side
/// reservation in both directions, narrowed line wrapping, and live mode or content changes.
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
        Assert.AreEqual(rightToLeft ? 7f : 11f, (area.View.Position.X + area.Viewport.Position.X), 0.01f);

        SetMode(ui, ScrollBarMode.AlwaysBeside);
        Assert.AreEqual(new Size(200, 100), area.Size, "the text area keeps its width");
        Assert.AreEqual(182f - Space, area.Viewport.Size.Width, 0.01f, "viewport narrows by the bar's space");
        Assert.AreEqual(2, area.Editor.Layout.Paragraph(0).LineCount, "wrapped line narrows beside the bar");
        Assert.IsTrue(bar.IsVisible && bar.IsAlwaysShown && bar.IsExpanded);

        if (rightToLeft)
        {
            Assert.AreEqual(1 + ScrollBar.EdgeMargin, (area.View.Position.X + bar.Position.X), 0.01f, "bar sits on the left in RTL");
            Assert.AreEqual(7f + Space, (area.View.Position.X + area.Viewport.Position.X), 0.01f, "viewport shifts right of the bar in RTL");
            Assert.AreEqual(200f - 11f, (area.View.Position.X + area.Viewport.Position.X) + area.Viewport.Size.Width, 0.01f, "start edge keeps its padding");
            Assert.IsLessThanOrEqualTo((area.View.Position.X + area.Viewport.Position.X), (area.View.Position.X + bar.Position.X) + bar.Size.Width, "no overlap between bar and viewport");
        }
        else
        {
            Assert.AreEqual(200f - 1f - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, (area.View.Position.X + bar.Position.X), 0.01f, "bar sits on the right in LTR");
            Assert.AreEqual(11f, (area.View.Position.X + area.Viewport.Position.X), 0.01f, "start edge keeps its padding");
            Assert.IsLessThanOrEqualTo((area.View.Position.X + bar.Position.X), (area.View.Position.X + area.Viewport.Position.X) + area.Viewport.Size.Width, "no overlap between viewport and bar");
        }

        // Switching to AlwaysShown or AutoHide returns the full width to the text.
        SetMode(ui, ScrollBarMode.AlwaysShown);
        Assert.IsTrue(bar.IsAlwaysShown && bar.IsExpanded);
        Assert.AreEqual(182f, area.Viewport.Size.Width, 0.01f);
        Assert.AreEqual(1, area.Editor.Layout.Paragraph(0).LineCount);
        Assert.AreEqual(rightToLeft ? 7f : 11f, (area.View.Position.X + area.Viewport.Position.X), 0.01f);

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
        Assert.AreEqual(rightToLeft ? 7f : 11f, (area.View.Position.X + area.Viewport.Position.X), 0.01f);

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
}
