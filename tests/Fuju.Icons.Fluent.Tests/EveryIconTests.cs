using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// Representative icons across styles (Regular, Filled, Light, Color), sizes (12–48), non-square view boxes,
/// RTL mirroring and localised variants: each decodes to a path on its view box, lies inside it, and draws non-empty
/// inside its pixels at its size: a monochrome icon by the exact-area rasteriser, a colour icon by the software renderer.
/// </summary>
[TestClass]
public sealed class EveryIconTests
{
    /// <summary>How far, in view-box units, the outline may reach outside the view box (antialiasing designs reach 0.0x).</summary>
    private const float BoundsSlack = 0.25f;

    internal static readonly (string Name, int Size, bool Mirrored, Func<VectorPath> Get)[] Samples =
    [
        ("AccessTime20Filled", 20, false, static () => FluentIcons.AccessTime20Filled),
        ("Add12Regular", 12, false, static () => FluentIcons.Add12Regular),
        ("Add16Regular", 16, false, static () => FluentIcons.Add16Regular),
        ("Add20Regular", 20, false, static () => FluentIcons.Add20Regular),
        ("Add24Regular", 24, false, static () => FluentIcons.Add24Regular),
        ("Add28Regular", 28, false, static () => FluentIcons.Add28Regular),
        ("Add32Light", 32, false, static () => FluentIcons.Add32Light),
        ("Add32Regular", 32, false, static () => FluentIcons.Add32Regular),
        ("Add48Regular", 48, false, static () => FluentIcons.Add48Regular),
        ("ZoomOut32Regular", 32, false, static () => FluentIcons.ZoomOut32Regular),
        ("DocumentBulletListCube16Filled", 16, false, static () => FluentIcons.DocumentBulletListCube16Filled),
        ("DocumentBulletListCube16Regular", 16, false, static () => FluentIcons.DocumentBulletListCube16Regular),
        ("DocumentTableSearch24Filled", 24, false, static () => FluentIcons.DocumentTableSearch24Filled),
        ("LineFlowDiagonalUpRight16Filled", 16, true, static () => FluentIcons.LineFlowDiagonalUpRight16Filled),
        ("LineFlowDiagonalUpRight16Regular", 16, true, static () => FluentIcons.LineFlowDiagonalUpRight16Regular),
        ("QuestionCircle16Color", 16, false, static () => FluentIcons.QuestionCircle16Color),
        ("QuestionCircle20Color", 20, false, static () => FluentIcons.QuestionCircle20Color),
        ("QuestionCircle24Color", 24, false, static () => FluentIcons.QuestionCircle24Color),
        ("QuestionCircle32Color", 32, false, static () => FluentIcons.QuestionCircle32Color),
        ("QuestionCircle48Color", 48, false, static () => FluentIcons.QuestionCircle48Color),
        ("DataLine20Color", 20, false, static () => FluentIcons.DataLine20Color),
        ("DataLine24Color", 24, false, static () => FluentIcons.DataLine24Color),
        ("DataLine32Color", 32, false, static () => FluentIcons.DataLine32Color),
        ("Laptop16Color", 16, false, static () => FluentIcons.Laptop16Color),
        ("Apps48Color", 48, false, static () => FluentIcons.Apps48Color),
        ("TextBold16Filled_ko", 16, false, static () => FluentIcons.TextBold16Filled_ko),
        ("TextBold16Regular_ko", 16, false, static () => FluentIcons.TextBold16Regular_ko),
        ("LocalLanguage16Regular_ko", 16, false, static () => FluentIcons.LocalLanguage16Regular_ko),
    ];

    private static string Text(Rect r) => $"({r.X}, {r.Y}, {r.Width} by {r.Height})";

    /// <summary>Paints an icon at its size at the corner.</summary>
    private sealed class IconCanvas(VectorPath path) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => constraints.Max;

        protected override void PaintContent(PaintContext context) => context.FillPath(path, default, 1, Color.White);
    }

    [TestMethod]
    public void SampleIconsDecodeOnTheirViewBoxWithExpectedMirroring()
    {
        foreach (var icon in Samples)
        {
            VectorPath path = icon.Get();
            Assert.IsFalse(path.IsEmpty, icon.Name);
            Assert.AreEqual(0f, path.ViewBox.X, icon.Name);
            Assert.AreEqual(0f, path.ViewBox.Y, icon.Name);
            // A handful of the set's files have a view box one unit wider or taller than their size (17 by 16).
            Assert.IsTrue(Math.Abs(path.ViewBox.Width - icon.Size) <= 1 && Math.Abs(path.ViewBox.Height - icon.Size) <= 1,
                $"{icon.Name}: view box {Text(path.ViewBox)}");
            Assert.AreEqual(icon.Mirrored, path.MirroredWhenRightToLeft, icon.Name);
            Assert.AreSame(path, icon.Get(), $"{icon.Name}: a second read returns the same path");
        }
    }

    [TestMethod]
    public void SampleIconsLieInsideTheirViewBox()
    {
        foreach (var icon in Samples)
        {
            VectorPath path = icon.Get();
            Rect b = path.Bounds, box = path.ViewBox;
            Assert.IsTrue(b.Width > 0 && b.Height > 0, $"{icon.Name}: bounds {Text(b)}");
            float outside = MathF.Max(MathF.Max(box.X - b.X, box.Y - b.Y), MathF.Max(b.X + b.Width - box.Width, b.Y + b.Height - box.Height));
            Assert.IsTrue(outside <= BoundsSlack, $"{icon.Name}: bounds {Text(b)} reach {outside} outside the view box {Text(box)}");
            Assert.IsTrue(b.Width * b.Height >= 0.5f, $"{icon.Name}: bounds {Text(b)} are tiny");
        }
    }

    [TestMethod]
    public void SampleIconsRasteriseNonEmptyInsideTheirBoxAtTheirSize()
    {
        var rasterizer = new OutlineRasterizer();
        int monoCount = 0;
        int colorCount = 0;
        foreach (var icon in Samples)
        {
            VectorPath path = icon.Get();
            if (path.IsColor)
            {
                // Drawn at the window's corner on a transparent window, which is 8 pixels larger: nothing may reach past the box.
                int box = (int)Math.Ceiling(Math.Max(path.ViewBox.Width, path.ViewBox.Height));
                var window = new Window("Icon", new Size(box + 8, box + 8), () => new IconCanvas(path)) { Background = Color.Transparent };
                using Fuju.Testing.UITest ui = Fuju.Testing.UITest.Mount(window);
                Fuju.Testing.Image image = ui.Renderer.Capture();
                long alphaSum = 0;
                for (int y = 0; y < image.Height; y++)
                {
                    for (int x = 0; x < image.Width; x++)
                    {
                        byte a = image[x, y].A;
                        Assert.IsTrue(a == 0 || (x < Math.Ceiling(path.ViewBox.Width) && y < Math.Ceiling(path.ViewBox.Height)),
                            $"{icon.Name}: pixel ({x}, {y}) is drawn outside the {Text(path.ViewBox)} box");
                        alphaSum += a;
                    }
                }

                Assert.IsGreaterThanOrEqualTo(255L, alphaSum, $"{icon.Name}: covers less than one pixel");
                colorCount++;
            }
            else
            {
                GlyphBitmap mask = Fuju.Tests.PathCoverage.ExactCoverage.Fill(rasterizer, path, new OutlineTransform(1, 0, 0, 1, 0, 0));
                Assert.IsTrue(mask.Width > 0 && mask.Height > 0, $"{icon.Name}: empty mask");
                Assert.IsTrue(mask.Left >= 0 && mask.Top >= 0 && mask.Left + mask.Width <= Math.Ceiling(path.ViewBox.Width) &&
                              mask.Top + mask.Height <= Math.Ceiling(path.ViewBox.Height),
                    $"{icon.Name}: mask {mask.Left}, {mask.Top}, {mask.Width} by {mask.Height} leaves the {Text(path.ViewBox)} box");
                long sum = 0;
                for (int i = 0; i < mask.Width * mask.Height; i++)
                    sum += mask.Coverage[i];
                Assert.IsGreaterThanOrEqualTo(255L, sum, $"{icon.Name}: covers less than one pixel");
                monoCount++;
            }
        }

        Assert.IsGreaterThan(0, monoCount);
        Assert.IsGreaterThan(0, colorCount);
    }
}
