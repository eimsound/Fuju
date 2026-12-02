using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// Every icon of the package: it decodes to a path on its view box with the official mirroring, its bounds lie inside
/// the view box, and it rasterises to a non-empty mask inside the view box's pixels at its size on the CPU rasteriser.
/// </summary>
[TestClass]
public sealed class EveryIconTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>How far, in view-box units, the outline may reach outside the view box (antialiasing designs reach 0.0x).</summary>
    private const float BoundsSlack = 0.25f;

    private static string Text(Rect r) => $"({r.X}, {r.Y}, {r.Width} by {r.Height})";

    [TestMethod]
    public void TheCatalogueHasEveryIconOnce()
    {
        var names = new HashSet<string>();
        var official = new HashSet<string>();
        foreach (var icon in Catalogue.All())
        {
            Assert.IsTrue(names.Add(icon.Name), icon.Name);
            Assert.IsTrue(official.Add(icon.Official), icon.Official);
        }

        Assert.AreEqual(Catalogue.Count, names.Count);
    }

    [TestMethod]
    public void EveryIconDecodesOnItsViewBoxWithItsMirroring()
    {
        int count = 0;
        Parallel.ForEach(Catalogue.All(), icon =>
        {
            VectorPath path = icon.Get();
            Assert.IsFalse(path.IsEmpty, icon.Official);
            Assert.AreEqual(0f, path.ViewBox.X, icon.Official);
            Assert.AreEqual(0f, path.ViewBox.Y, icon.Official);
            // A handful of the set's files have a view box one unit wider or taller than their size (17 by 16).
            Assert.IsTrue(Math.Abs(path.ViewBox.Width - icon.Size) <= 1 && Math.Abs(path.ViewBox.Height - icon.Size) <= 1,
                $"{icon.Official}: view box {Text(path.ViewBox)}");
            Assert.AreEqual(icon.Mirrored, path.MirroredWhenRightToLeft, icon.Official);
            Assert.AreSame(path, icon.Get(), $"{icon.Official}: a second read returns the same path");
            Interlocked.Increment(ref count);
        });

        TestContext.WriteLine($"{count} icons decoded");
    }

    [TestMethod]
    public void EveryIconLiesInsideItsViewBox()
    {
        float worst = 0;
        string worstName = "";
        object gate = new();
        Parallel.ForEach(Catalogue.All(), static () => (Worst: 0f, Name: ""), (icon, _, local) =>
        {
            VectorPath path = icon.Get();
            Rect b = path.Bounds, box = path.ViewBox;
            Assert.IsTrue(b.Width > 0 && b.Height > 0, $"{icon.Official}: bounds {Text(b)}");
            float outside = MathF.Max(MathF.Max(box.X - b.X, box.Y - b.Y), MathF.Max(b.X + b.Width - box.Width, b.Y + b.Height - box.Height));
            if (outside > local.Worst)
                local = (outside, icon.Official);

            Assert.IsTrue(outside <= BoundsSlack, $"{icon.Official}: bounds {Text(b)} reach {outside} outside the view box {Text(box)}");
            // Sane: an icon is larger than a speck (the smallest, the weakest bar of a signal, is about one unit square).
            Assert.IsTrue(b.Width * b.Height >= 0.5f, $"{icon.Official}: bounds {Text(b)} are tiny");
            return local;
        }, local =>
        {
            lock (gate)
            {
                if (local.Worst > worst)
                {
                    worst = local.Worst;
                    worstName = local.Name;
                }
            }
        });

        TestContext.WriteLine($"furthest outside the view box: {worst} units ({worstName})");
    }

    private sealed class RasterizeTotals
    {
        public readonly OutlineRasterizer Rasterizer = new();
        public long Coverage;
        public int Count;
    }

    [TestMethod]
    public void EveryIconRasterisesNonEmptyInsideItsBoxAtItsSize()
    {
        long totalCoverage = 0;
        int count = 0;
        Parallel.ForEach(Catalogue.All(), static () => new RasterizeTotals(), (icon, _, local) =>
        {
            VectorPath path = icon.Get();
            if (path.ColorData is ColorPath colorPath)
            {
                ColorPathBitmap bmp = ColorPathRasterizer.Rasterize(local.Rasterizer, path, colorPath, new OutlineTransform(1, 0, 0, 1, 0, 0));
                Assert.IsTrue(bmp.Width > 0 && bmp.Height > 0, $"{icon.Official}: empty colour bitmap");
                Assert.IsTrue(bmp.Left >= 0 && bmp.Top >= 0 && bmp.Left + bmp.Width <= Math.Ceiling(path.ViewBox.Width) &&
                              bmp.Top + bmp.Height <= Math.Ceiling(path.ViewBox.Height),
                    $"{icon.Official}: colour bitmap {bmp.Left}, {bmp.Top}, {bmp.Width} by {bmp.Height} leaves the {Text(path.ViewBox)} box");
                long alphaSum = 0;
                for (int i = 3; i < bmp.Width * bmp.Height * 4; i += 4)
                    alphaSum += bmp.Pixels[i];
                Assert.IsTrue(alphaSum >= 255, $"{icon.Official}: covers less than one pixel");
                local.Coverage += alphaSum;
            }
            else
            {
                GlyphBitmap mask = Fuju.Tests.PathCoverage.ExactCoverage.Fill(local.Rasterizer, path, new OutlineTransform(1, 0, 0, 1, 0, 0));
                Assert.IsTrue(mask.Width > 0 && mask.Height > 0, $"{icon.Official}: empty mask");
                Assert.IsTrue(mask.Left >= 0 && mask.Top >= 0 && mask.Left + mask.Width <= Math.Ceiling(path.ViewBox.Width) &&
                              mask.Top + mask.Height <= Math.Ceiling(path.ViewBox.Height),
                    $"{icon.Official}: mask {mask.Left}, {mask.Top}, {mask.Width} by {mask.Height} leaves the {Text(path.ViewBox)} box");
                long sum = 0;
                for (int i = 0; i < mask.Width * mask.Height; i++)
                    sum += mask.Coverage[i];
                Assert.IsTrue(sum >= 255, $"{icon.Official}: covers less than one pixel");
                local.Coverage += sum;
            }

            local.Count++;
            return local;
        }, local =>
        {
            Interlocked.Add(ref totalCoverage, local.Coverage);
            Interlocked.Add(ref count, local.Count);
        });

        TestContext.WriteLine($"{count} icons rasterised at their sizes, {totalCoverage / 255} pixels covered in all");
    }
}
