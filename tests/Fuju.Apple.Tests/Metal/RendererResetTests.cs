using Fuju.Apple.Tests.EndToEnd;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;
using static Fuju.UI;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// The core's renderer reset on Metal: every texture is replaced by an empty one (as on a new device; Metal on Apple
/// silicon never loses its device, so the loss is simulated), the window reports it, and the next frame, written again
/// from what the core holds, has the same pixels: text, a path, a mipmapped image of its own texture, a layer and a blur.
/// </summary>
[TestClass]
public sealed class RendererResetTests
{
    /// <summary>A node of a fixed size that paints with a callback.</summary>
    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    [TestMethod]
    public void TheFrameAfterAResetHasThePixelsOfTheFrameBefore()
    {
        // 300 x 300: too large for the image atlas's pages, so a texture of its own, with mipmaps, drawn small.
        byte[] stripes = new byte[300 * 300 * 4];
        for (int i = 0; i < 300 * 300; i++)
        {
            byte v = (byte)(i % 2 == 0 ? 255 : 0);
            stripes[i * 4] = v;
            stripes[i * 4 + 1] = (byte)(255 - v);
            stripes[i * 4 + 3] = 255;
        }

        using var bitmap = Bitmap.FromStraightRgba(300, 300, stripes);
        Node content = Column(
            Text("Glyphs come back"),
            Icon(Glyphs.Add).Width(16).Height(16),
            new Canvas(60, 44, c => c.DrawImage(bitmap, new Rect(2, 2, 40, 40), new CornerRadii(4))),
            Stack(Stack().Width(30).Height(12).Background(Color.Rgb(255, 0, 0)), Text("in a layer")).Background(Color.Rgb(0, 128, 255)).Opacity(0.6f),
            Stack(Text("blurred")).Padding(4).BackdropBlur(3).Background(Color.Rgb(255, 255, 255).WithAlpha(0.3f))).Gap(4).Padding(6);

        using var platform = new OffscreenPlatform { Scale = 2 };
        WindowHost host = WindowHost.Open(platform, new Window("Reset", new Size(160, 200), () => content) { Background = Color.White });
        OffscreenWindow window = platform.Windows[0];
        try
        {
            window.Settle();
            Assert.IsTrue(host.Scene.Layers.Length >= 3, "a layer and a blur");
            Image before = window.Image;

            window.SimulateRendererReset();
            Assert.AreEqual(1, host.RendererResets);
            window.Settle();
            Assert.AreEqual(0, host.PaintContext!.ReplayedNodes, "repainted, nothing replayed");
            Image after = window.Image;
            for (int y = 0; y < before.Height; y++)
            {
                for (int x = 0; x < before.Width; x++)
                    Assert.AreEqual(before[x, y], after[x, y], "pixel " + x + ", " + y);
            }
        }
        finally
        {
            host.Close();
        }
    }
}
