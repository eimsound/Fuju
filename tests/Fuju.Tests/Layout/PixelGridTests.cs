using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>Layout results lie on the device pixel grid (<see cref="PixelGrid"/>).</summary>
[TestClass]
public sealed class PixelGridTests
{
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    /// <summary>
    /// A tree whose inputs are all off the grid: text of natural and fixed line height at sizes whose metrics are
    /// fractional, padding and gaps of fractions of a pixel, a centred child, growing children whose shares do not divide
    /// evenly, a row aligned by baseline and one taller than its baseline group, a grid with star tracks, a grid's rows
    /// and a wrap's line aligned by baseline, and a wrap.
    /// </summary>
    private static Node Representative() => Column(
        Text("Natural").FontSize(13.7f),
        Text("Fixed line").FontSize(12.3f).LineHeight(17.3f),
        Stack(Box(13.3f, 7.1f)).AlignItems(Align.Center).Width(50.7f).Height(21.3f).Padding(1.3f, 0.7f),
        Row(Box(10, 3).Grow(1), Box(10, 3).Grow(1), Box(10, 3).Grow(1), Box(7.7f, 3)).Gap(1.3f),
        Row(Text("Base").FontSize(13.1f), Box(9.7f, 9.7f), Text("line").FontSize(17.3f).Padding(top: 0.9f))
            .AlignItems(Align.Baseline).Gap(2.1f),
        Row(Box(9.7f, 9.7f), Text("centred").FontSize(12.7f)).AlignItems(Align.Baseline).Height(27.9f),
        Grid(columns: [Star, 2 * Star, Auto, 21.3f], Box(5, 6.3f), Text("cell").FontSize(11.1f), Box(7.7f, 4), Box(3, 3)).Gap(1.1f, 0.3f),
        Grid([Auto, Star], [Auto, 23.7f],
                Text("Label").FontSize(11.3f), Stack(Text("field").FontSize(13.9f)).Padding(2.3f), Box(7.3f, 7.3f), Text("x").FontSize(12.1f))
            .AlignItems(Align.Start, Align.Baseline).Gap(1.3f, 0.7f),
        Wrap(Box(9.1f, 9.1f), Text("flow").FontSize(12.9f), Box(12.3f, 31.1f).AlignSelf(Align.Start)).AlignItems(Align.Baseline).Gap(2.7f, 1.1f),
        Wrap(Box(40.3f, 5.5f), Box(70.1f, 3.3f), Text("wrapped").FontSize(10.9f), Box(90.7f, 4.1f)).Gap(3.3f, 1.7f).Justify(Justify.Center))
        .Padding(3.3f, 1.7f).Gap(0.7f);

    [TestMethod]
    [DataRow(2f, false, 1.25f)]
    [DataRow(2f, true, 1.75f)]
    [DataRow(1.25f, false, 2f)]
    [DataRow(1.25f, true, 1.5f)]
    public void EveryPositionAndSizeIsWholeDevicePixelsAndAScaleChangeLaysOutAgain(float scale, bool mirrored, float nextScale)
    {
        using var ui = Harness.Open(Representative, width: 300, height: 400, scale: scale);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        AssertOnGrid(ui.Root, new PixelGrid(scale));

        ui.Window.Resize(ui.Window.Size, nextScale);
        ui.Settle();
        AssertOnGrid(ui.Root, new PixelGrid(nextScale));
    }

    private static void AssertOnGrid(Node node, PixelGrid grid)
    {
        if (!node.IsVisible)
            return;
        string where = node.GetType().Name + " at " + node.Bounds.X + ", " + node.Bounds.Y + " sized " + node.Size.Width + " by " + node.Size.Height;
        Assert.IsTrue(grid.Contains(node.Position.X) && grid.Contains(node.Position.Y), "position of the " + where);
        Assert.IsTrue(grid.Contains(node.Size.Width) && grid.Contains(node.Size.Height), "size of the " + where);
        if (node is TextNode text)
        {
            TextLine line = node.FirstLine;
            Assert.IsTrue(grid.Contains(line.Baseline), "first baseline of the " + where);
            TextLayout layout = text.Layout!;
            for (int i = 0; i < layout.Paragraph(0).LineCount; i++)
            {
                Assert.IsTrue(grid.Contains(layout.Paragraph(0).LineAt(i).Height), "line height in the " + where);
                Assert.IsTrue(grid.Contains(layout.Paragraph(0).LineAt(i).Baseline), "baseline in the " + where);
            }
        }

        foreach (Node child in node.Children)
            AssertOnGrid(child, grid);
    }

    /// <summary>
    /// What the user sees: two identical options (a box and its label, centred or aligned by baseline) placed where
    /// the content above them ends at different fractions of a pixel show the label the same number of device pixels
    /// from the box.
    /// </summary>
    [TestMethod]
    [DataRow(2f, Align.Center)]
    [DataRow(2f, Align.Baseline)]
    [DataRow(1.25f, Align.Center)]
    [DataRow(1.75f, Align.Baseline)]
    public void TheSameSubtreeAtTwoPlacesShowsTheSameDevicePixelDistances(float scale, Align alignment)
    {
        RowLayout first = null!, second = null!;
        Node Option() => Row(Box(16, 16).Background(Red), Text("Medium").FontSize(14.3f).Foreground(Blue)).AlignItems(alignment).Gap(8);
        using var ui = Harness.Open(
            () => Column(
                Text("Above").FontSize(13.7f),
                first = (RowLayout)Option(),
                Text("Between").FontSize(16.9f),
                Box(10, 7.45f),
                second = (RowLayout)Option()).AlignItems(Align.Start),
            width: 300, height: 300, scale: scale);

        Quad[] boxes = Array.FindAll(ui.Scene.Quads.ToArray(), q => q.Background == Red);
        Assert.HasCount(2, boxes);
        MonoSprite[] glyphs = ui.Scene.MonoSprites.ToArray();

        // The texts above end at fractions of a pixel (13.7 px text, a 7.45 px box), so unrounded layout would put the two
        // rows at different fractions and round the box's edges and the baseline differently in each.
        // The label's glyphs (blue, near the option's row) relative to the box, in device pixels.
        float[] Offsets(Quad box, float top, float bottom)
        {
            var offsets = new List<float>();
            foreach (MonoSprite glyph in glyphs)
            {
                if (glyph.Color == Blue && glyph.Bounds.Y >= top && glyph.Bounds.Y < bottom)
                    offsets.Add(glyph.Bounds.Y - box.Bounds.Y);
            }

            return offsets.ToArray();
        }

        float[] upper = Offsets(boxes[0], first.BoundsInWindow.Y * scale - 1, first.BoundsInWindow.Bottom * scale + 1);
        float[] lower = Offsets(boxes[1], second.BoundsInWindow.Y * scale - 1, second.BoundsInWindow.Bottom * scale + 1);
        Assert.IsNotEmpty(upper);
        CollectionAssert.AreEqual(upper, lower);
        Assert.AreEqual(boxes[0].Bounds.Height, boxes[1].Bounds.Height);
    }
}
