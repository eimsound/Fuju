using CounterFixture;
using Fuju.Apple.Tests.Support;
using Fuju.Apple.Tests.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The shared test counter's component, hosted by the real <see cref="WindowHost"/> with Core Text and the
/// Metal renderer, checked against the pixels each frame actually renders.
/// </summary>
/// <remarks>
/// Every test runs at scale 1 and at scale 2. Geometry is taken from the laid-out tree and converted to
/// device pixels with the paint context's snapping rule (each edge rounded to the nearest pixel, halves
/// up), so the expectations follow layout rather than hard-coded coordinates. The colours are those of
/// Fluent's light theme composited over its window background (<c>SolidBackgroundFillColorBase</c>, #F3F3F3):
/// the button fills (<c>ControlFillColor*</c>) and strokes (<c>ControlStrokeColor*</c>) are translucent, and the
/// standard button draws its fill inside its border, so the border shows the window behind it. The arithmetic
/// for each value is next to it.
/// </remarks>
[TestClass]
public sealed class CounterRenderingTests
{
    // SolidBackgroundFillColorBase.
    private static readonly Rgba White = Grey(243);

    // ControlFillColorDefault #B3FFFFFF over 243: 0.702 * 255 + 0.298 * 243.
    private static readonly Rgba ButtonBackground = Grey(251);

    // ControlFillColorSecondary #80F9F9F9 over 243: 0.502 * 249 + 0.498 * 243.
    private static readonly Rgba HoverBackground = Grey(246);

    // ControlFillColorTertiary #4DF9F9F9 over 243: 0.302 * 249 + 0.698 * 243.
    private static readonly Rgba PressedBackground = Grey(245);

    // ControlStrokeColorDefault #0F000000 over 243, and ControlStrokeColorSecondary #29000000 on the bottom
    // edge (ControlElevationBorderBrush); pressed, the border is ControlStrokeColorDefault on every side.
    private static readonly Rgba Border = Grey(229);
    private static readonly Rgba BottomBorder = Grey(204);
    private static readonly Rgba PressedBorder = Grey(229);

    // TextFillColorPrimary #E4000000 at full coverage over 243.
    private const int LabelGrey = 26;
    private const float CornerRadius = 4;

    public TestContext TestContext { get; set; } = null!;

    private static Rgba Grey(byte value) => new(value, value, value, 255);

    /// <summary>One counter window on the offscreen platform, with the nodes the tests look at.</summary>
    private sealed class CounterWindow : IDisposable
    {
        public CounterWindow(float scale)
        {
            Scale = scale;
            Platform = new OffscreenPlatform { Scale = scale };
            Host = WindowHost.Open(Platform, new Window("Counter", () => new Counter()));
            Window = Platform.Windows[0];
            Window.Settle();
            Counter = (Counter)Host.Root!;
            Node column = Counter.Children[0];
            Label = (TextNode)column.Children[0];
            Node row = column.Children[1];
            Minus = (StackLayout)row.Children[0];
            Plus = (StackLayout)row.Children[1];
            Show = (ShowNode)column.Children[2];
        }

        public float Scale { get; }

        public OffscreenPlatform Platform { get; }

        public WindowHost Host { get; }

        public OffscreenWindow Window { get; }

        public Counter Counter { get; }

        public TextNode Label { get; }

        public StackLayout Minus { get; }

        public StackLayout Plus { get; }

        public ShowNode Show { get; }

        public Image Image => Window.Image;

        /// <summary>The "That is plenty" text, while it is shown.</summary>
        public TextNode? Plenty => Show.Children.Length > 0 ? (TextNode)Show.Children[0] : null;

        public void Click(Node node) => Window.Click(Center(node));

        public void Dispose()
        {
            if (!Host.IsClosed)
                Window.Close();
            Platform.Dispose();
        }
    }

    /// <summary>A rectangle in whole device pixels, right and bottom exclusive.</summary>
    private readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;

        public int Height => Bottom - Top;

        public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

        public PixelRect Inflate(int by) => new(Left - by, Top - by, Right + by, Bottom + by);
    }

    private static Point Origin(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static Point Center(Node node)
    {
        Point origin = Origin(node);
        return new Point(origin.X + node.Size.Width / 2, origin.Y + node.Size.Height / 2);
    }

    private static int Snap(float value) => (int)MathF.Floor(value + 0.5f);

    /// <summary>A node's bounds in device pixels, snapped as the paint context snaps them.</summary>
    private static PixelRect Device(Node node, float scale)
    {
        Point origin = Origin(node);
        return new PixelRect(
            Snap(origin.X * scale), Snap(origin.Y * scale),
            Snap((origin.X + node.Size.Width) * scale), Snap((origin.Y + node.Size.Height) * scale));
    }

    /// <summary>A point inside a button's padding, clear of its label and border.</summary>
    private static (int X, int Y) Interior(PixelRect button, float scale) =>
        (button.Left + (int)(4 * scale), (button.Top + button.Bottom) / 2);

    private static void AssertButton(Image image, PixelRect button, float scale, Rgba background, Rgba border, string what) =>
        AssertButton(image, button, scale, background, border, border == PressedBorder && background == PressedBackground ? border : BottomBorder, what);

    private static void AssertButton(Image image, PixelRect button, float scale, Rgba background, Rgba border, Rgba bottom, string what)
    {
        (int x, int y) = Interior(button, scale);
        image.AssertPixel(x, y, background, 1, what + " background");
        image.AssertPixel(button.Right - 1 - (int)(4 * scale), y, background, 1, what + " background (right)");

        // The 1-pixel border, scaled, inside the bounds on every side; sampled away from the rounded corners.
        int radius = (int)MathF.Ceiling(CornerRadius * scale);
        int b = (int)scale;
        for (int i = 0; i < b; i++)
        {
            image.AssertPixel(button.Left + radius + 1, button.Top + i, border, 2, what + " top border");
            image.AssertPixel(button.Left + radius + 1, button.Bottom - 1 - i, bottom, 2, what + " bottom border");
            image.AssertPixel(button.Left + i, y, border, 2, what + " left border");
            image.AssertPixel(button.Right - 1 - i, y, border, 2, what + " right border");
        }

        image.AssertPixel(button.Left + radius + 1, button.Top + b, background, 1, what + " just inside the top border");
        image.AssertPixel(button.Left + radius + 1, button.Bottom - 1 - b, background, 1, what + " just inside the bottom border");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheWindowIsClearedToItsBackgroundOutsideTheContent(float scale)
    {
        using var ui = new CounterWindow(scale);
        Image image = ui.Image;
        Assert.AreEqual(ui.Host.PixelSize.Width, image.Width);
        Assert.AreEqual((int)(640 * scale), image.Width);
        Assert.AreEqual((int)(480 * scale), image.Height);

        // Everything right of the label and below the buttons is window background.
        PixelRect label = Device(ui.Label, scale);
        PixelRect plus = Device(ui.Plus, scale);
        int contentRight = Math.Max(label.Right, plus.Right) + 2;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                if (x >= contentRight || y >= plus.Bottom || x < label.Left - 2 || y < label.Top - 2)
                    image.AssertPixel(x, y, White, 0, "window background");
            }
        }
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void ButtonsHaveTheirBackgroundBorderAndRoundedCorners(float scale)
    {
        using var ui = new CounterWindow(scale);
        Image image = ui.Image;
        foreach ((StackLayout button, string name) in new[] { (ui.Minus, "-"), (ui.Plus, "+") })
        {
            PixelRect rect = Device(button, scale);
            AssertButton(image, rect, scale, ButtonBackground, Border, name);

            // The corners are cut by the radius: along the top row, the outer edge of a circle of radius r
            // (in device pixels) leaves r - sqrt(r - 0.25) pixels of background before the border starts.
            float r = CornerRadius * scale;
            float expectedStart = r - MathF.Sqrt(r - 0.25f);
            foreach (bool left in new[] { true, false })
            {
                int start = -1;
                for (int i = 0; i < rect.Width / 2; i++)
                {
                    int x = left ? rect.Left + i : rect.Right - 1 - i;
                    if (image[x, rect.Top].G <= (White.G + Border.G) / 2)
                    {
                        start = i;
                        break;
                    }
                }

                Assert.IsTrue(Math.Abs(start + 0.5f - expectedStart) <= 1,
                    $"{name}: the border starts {start} px from the {(left ? "left" : "right")} corner; a radius of {r} px puts it at {expectedStart:F2}");
                image.AssertPixel(left ? rect.Left : rect.Right - 1, rect.Top, White, 1, name + " corner pixel");
                image.AssertPixel(left ? rect.Left : rect.Right - 1, rect.Bottom - 1, White, 1, name + " corner pixel");
            }
        }
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void HoverAndPressChangeOnlyTheButtonUnderThePointer(float scale)
    {
        using var ui = new CounterWindow(scale);
        PixelRect minus = Device(ui.Minus, scale);
        PixelRect plus = Device(ui.Plus, scale);
        Point center = Center(ui.Plus);
        int frames = ui.Window.RenderedFrames;

        ui.Window.Move(center);
        Assert.IsGreaterThanOrEqualTo(1, ui.Window.Settle(), "hovering repaints; the background fades over 83 ms");
        AssertButton(ui.Image, plus, scale, HoverBackground, Border, "hovered +");
        AssertButton(ui.Image, minus, scale, ButtonBackground, Border, "-");

        ui.Window.Down(center);
        ui.Window.Settle();
        AssertButton(ui.Image, plus, scale, PressedBackground, PressedBorder, "pressed +");
        AssertButton(ui.Image, minus, scale, ButtonBackground, Border, "-");
        Assert.AreEqual(0, ui.Counter.Count, "a press alone is not a click");

        ui.Window.Up(center);
        ui.Window.Settle();
        Assert.AreEqual(1, ui.Counter.Count);
        AssertButton(ui.Image, plus, scale, HoverBackground, Border, "+ after the click, still hovered");

        // Pressing and leaving the button before the release cancels the click.
        ui.Window.Down(center);
        ui.Window.Move(new Point(center.X, center.Y + 100));
        ui.Window.Settle();
        AssertButton(ui.Image, plus, scale, ButtonBackground, Border, "+ with the pointer dragged off");
        ui.Window.Up(new Point(center.X, center.Y + 100));
        ui.Window.Leave();
        ui.Window.Settle();
        Assert.AreEqual(1, ui.Counter.Count, "a release away from the button is not a click");
        AssertButton(ui.Image, plus, scale, ButtonBackground, Border, "+ after the pointer left");
        Assert.IsTrue(ui.Window.RenderedFrames > frames);

        // Moving over nothing interactive repaints nothing.
        frames = ui.Window.RenderedFrames;
        ui.Window.Move(new Point(400, 300));
        Assert.AreEqual(0, ui.Window.Settle());
        Assert.AreEqual(frames, ui.Window.RenderedFrames);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void GlyphInkIsWhereLayoutPutsTheTextAndNowhereElse(float scale)
    {
        using var ui = new CounterWindow(scale);
        for (int i = 0; i < 10; i++)
            ui.Click(ui.Plus);
        Assert.IsNotNull(ui.Plenty, "the note is shown at ten");
        Image image = ui.Image;

        TextNode[] texts = [ui.Label, (TextNode)ui.Minus.Children[0], (TextNode)ui.Plus.Children[0], ui.Plenty];
        PixelRect[] textRects = Array.ConvertAll(texts, t => Device(t, scale));
        PixelRect[] buttons = [Device(ui.Minus, scale), Device(ui.Plus, scale)];

        // Glyph masks may overhang a line's advance box by a side bearing; allow a pixel and a bit.
        int margin = 1 + (int)scale;
        int[] inkInside = new int[texts.Length];
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Rgba p = image[x, y];
                int text = Array.FindIndex(textRects, r => r.Inflate(margin).Contains(x, y));
                if (text >= 0)
                {
                    // Ink: clearly darker than anything the decoration paints, or coloured (the note).
                    if (p.G < 0x90 || p.R - p.B > 40)
                        inkInside[text]++;
                    continue;
                }

                int button = Array.FindIndex(buttons, r => r.Contains(x, y));
                if (button >= 0)
                {
                    // Decoration only: greys no darker than the bottom border, blended towards the background at the
                    // corners. At the two bottom corners the side borders and the bottom edge are separate quads whose
                    // anti-aliased ends overlap by a pixel or so, which darkens them a little more.
                    if (p.R != p.G || p.G != p.B || p.G < BottomBorder.G - 8)
                        Assert.Fail($"pixel ({x}, {y}) inside a button but outside its label is {p}");
                    continue;
                }

                if (p.MaxDifference(White) != 0)
                    Assert.Fail($"pixel ({x}, {y}) outside every text and button is {p}, expected the window background");
            }
        }

        for (int i = 0; i < texts.Length; i++)
        {
            TextTestSupport.AppendMeasurement($"counter at scale {scale}: '{texts[i].Content}': {inkInside[i]} ink pixels in {textRects[i].Width} x {textRects[i].Height}");
            int least = texts[i].Content.Length == 1 ? 2 : texts[i].Content.Length * 4;
            Assert.IsTrue(inkInside[i] >= least * scale * scale, $"'{texts[i].Content}' has only {inkInside[i]} ink pixels");
        }

        // The ink of each line spans its advance box horizontally (to within the side bearings).
        foreach (TextNode text in new[] { ui.Label, ui.Plenty })
        {
            PixelRect rect = Device(text, scale);
            (int inkLeft, int inkRight) = InkColumns(image, rect.Inflate(margin));
            Assert.IsTrue(Math.Abs(inkLeft - rect.Left) <= 2 * scale && Math.Abs(inkRight - rect.Right) <= 2 * scale,
                $"'{text.Content}': ink spans {inkLeft}..{inkRight}, the line {rect.Left}..{rect.Right}");
        }
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AClickRedrawsTheLabelAsCoreTextDrawsTheNewText(float scale)
    {
        using var ui = new CounterWindow(scale);
        Assert.AreEqual("Clicked 0 times", ui.Label.Content);
        PixelRect region = Device(ui.Label, scale).Inflate(2 * (int)scale);
        byte[] before = Coverage(ui.Image, region);
        double zeroError = ReferenceError(ui, before, region, "Clicked 0 times");

        ui.Click(ui.Plus);
        Assert.AreEqual("Clicked 1 times", ui.Label.Content);
        byte[] after = Coverage(ui.Image, region);
        int changed = 0;
        for (int i = 0; i < before.Length; i++)
            changed += Math.Abs(before[i] - after[i]) > 64 ? 1 : 0;
        Assert.IsTrue(changed >= 10 * scale * scale, $"the label's pixels changed in only {changed} places");

        double rightError = ReferenceError(ui, after, region, "Clicked 1 times");
        double wrongError = ReferenceError(ui, after, region, "Clicked 0 times");
        TextTestSupport.AppendMeasurement($"counter label at scale {scale}: before vs 'Clicked 0 times' {zeroError:P1}; after vs 'Clicked 1 times' {rightError:P1}, vs 'Clicked 0 times' {wrongError:P1}");
        Assert.IsTrue(zeroError < 0.1, $"the first frame differs from Core Text's drawing by {zeroError:P1}");
        Assert.IsTrue(rightError < 0.1, $"the redrawn label differs from Core Text's drawing by {rightError:P1}");
        Assert.IsTrue(wrongError > 0.4 && wrongError > 5 * rightError, $"the old text matches about as well ({wrongError:P1} vs {rightError:P1})");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheNoteAppearsAtTenAndGoesBelowIt(float scale)
    {
        using var ui = new CounterWindow(scale);
        PixelRect row = Device(ui.Plus.Parent!, scale);
        for (int i = 0; i < 9; i++)
            ui.Click(ui.Plus);
        Assert.AreEqual(9, ui.Counter.Count);
        Assert.IsNull(ui.Plenty);
        AssertBlank(ui.Image, row.Bottom, "below the buttons at nine");

        ui.Click(ui.Plus);
        Assert.AreEqual("Clicked 10 times", ui.Label.Content);
        TextNode plenty = ui.Plenty ?? throw new AssertFailedException("the note is not shown at ten");
        Assert.AreEqual("That is plenty", plenty.Content);
        PixelRect note = Device(plenty, scale);
        Assert.AreEqual(row.Bottom + Snap(12 * scale), note.Top, 1, "the note sits a gap below the buttons");

        // The note's ink is the note's colour: every inked pixel is one blend of the background and 0xD08030.
        Image image = ui.Image;
        int inked = 0;
        for (int y = note.Top; y < note.Bottom; y++)
        {
            for (int x = note.Left; x < note.Right; x++)
            {
                Rgba p = image[x, y];
                double coverage = (White.G - p.G) / (double)(White.G - 0x80);
                if (coverage < 0.3)
                    continue;
                inked++;
                double expectedR = White.R - coverage * (White.R - 0xD0);
                double expectedB = White.B - coverage * (White.B - 0x30);
                Assert.IsTrue(Math.Abs(p.R - expectedR) <= 4 && Math.Abs(p.B - expectedB) <= 6,
                    $"note pixel ({x}, {y}) is {p}, not a blend of the background and 0xD08030 at {coverage:F2}");
            }
        }

        Assert.IsTrue(inked >= 40 * scale * scale, $"the note has only {inked} inked pixels");

        ui.Click(ui.Minus);
        Assert.AreEqual(9, ui.Counter.Count);
        Assert.IsNull(ui.Plenty);
        AssertBlank(ui.Image, row.Bottom, "below the buttons back at nine");
    }

    private static void AssertBlank(Image image, int fromRow, string what)
    {
        for (int y = fromRow; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.AssertPixel(x, y, White, 0, what);
        }
    }

    /// <summary>The leftmost and one past the rightmost column with ink in a rectangle.</summary>
    private static (int Left, int Right) InkColumns(Image image, PixelRect rect)
    {
        int left = int.MaxValue, right = int.MinValue;
        for (int y = Math.Max(0, rect.Top); y < Math.Min(image.Height, rect.Bottom); y++)
        {
            for (int x = Math.Max(0, rect.Left); x < Math.Min(image.Width, rect.Right); x++)
            {
                Rgba p = image[x, y];
                if (p.G < 0xC0 || p.R - p.B > 40)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x + 1);
                }
            }
        }

        return (left, right);
    }

    /// <summary>The label's coverage per pixel, recovered from its colour on the window background.</summary>
    private static byte[] Coverage(Image image, PixelRect region)
    {
        byte[] coverage = new byte[region.Width * region.Height];
        for (int y = 0; y < region.Height; y++)
        {
            for (int x = 0; x < region.Width; x++)
            {
                int g = image[region.Left + x, region.Top + y].G;
                coverage[y * region.Width + x] = (byte)Math.Clamp((White.G - g) * 255 / (White.G - LabelGrey), 0, 255);
            }
        }

        return coverage;
    }

    /// <summary>
    /// How far a rendered region is from <c>CTLineDraw</c>'s drawing of a string at the label's origin and
    /// rounded baseline: the summed absolute coverage difference over the reference's summed coverage.
    /// </summary>
    private static double ReferenceError(CounterWindow ui, byte[] ours, PixelRect region, string text)
    {
        TextNode label = ui.Label;
        Point origin = Origin(label);
        FontId font = ui.Platform.TextSystem.ResolveFont(default);
        double originX = origin.X * ui.Scale - region.Left;
        int baseline = Snap((origin.Y + label.FirstBaseline) * ui.Scale) - region.Top;
        CoverageImage reference = TextTestSupport.DrawReference(ui.Platform.CoreText, text, font, label.TextSize, ui.Scale,
            originX, baseline, region.Width, region.Height);

        long difference = 0, total = 0;
        for (int i = 0; i < ours.Length; i++)
        {
            difference += Math.Abs(ours[i] - reference.Pixels[i]);
            total += reference.Pixels[i];
        }

        return difference / (double)total;
    }
}
