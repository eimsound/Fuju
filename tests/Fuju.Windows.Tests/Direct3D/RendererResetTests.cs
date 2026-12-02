using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// A lost device through a window: the renderer moves to a new device with its textures empty and reports it, the core
/// writes again everything it draws (glyphs, a mipmapped image of its own texture), the renderer fills the coverage of
/// a path again on the new device, and a frame after the loss has the pixels of the frame before, a layer and a
/// backdrop blur included.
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
    public void AFrameAfterTheLossHasThePixelsOfTheFrameBefore()
    {
        byte[] stripes = new byte[300 * 300 * 4];
        for (int i = 0; i < 300 * 300; i++)
        {
            byte v = (byte)(i % 2 == 0 ? 255 : 0);
            stripes[i * 4] = v;
            stripes[i * 4 + 1] = (byte)(255 - v);
            stripes[i * 4 + 3] = 255;
        }

        using var bitmap = Bitmap.FromStraightRgba(300, 300, stripes);
        var colour = new Signal<Color>(Color.Rgb(30, 30, 30));
        Node Content() => Column(
            Text("Glyphs come back").Color(() => colour.Value),
            Icon(Glyphs.Add).Width(16).Height(16),
            new Canvas(60, 44, c => c.DrawImage(bitmap, new Rect(2, 2, 40, 40), new CornerRadii(4))),
            Stack(Stack().Width(30).Height(12).Background(Color.Rgb(255, 0, 0)), Text("in a layer")).Background(Color.Rgb(0, 128, 255)).Opacity(0.6f),
            Stack(Text("blurred")).Padding(4).BackdropBlur(3).Background(Color.Rgb(255, 255, 255).WithAlpha(0.3f))).Gap(4).Padding(6);

        D3D11Context context = D3D11Context.CreateWarp();
        using var platform = new OffscreenPlatform { Scale = 2, Context = context };
        WindowHost host = WindowHost.Open(platform, new Window("Lost", new Size(160, 200), Content) { Background = Color.White });
        try
        {
            OffscreenWindow window = platform.Windows[0];
            window.Settle();
            Image before = window.Image;
            long bytes = ((CapturingRenderer)window.Renderer).Inner.TextureBytes;

            // The loss is found by the next frame, which comes back empty; the reset it reports repaints.
            context.SimulateDeviceRemoval();
            colour.Value = Color.Rgb(31, 30, 30);
            window.Settle();
            colour.Value = Color.Rgb(30, 30, 30);
            window.Settle();
            Assert.IsTrue(context.IsReplaced, "the device was replaced");
            Assert.AreEqual(1, host.RendererResets, "and the reset reported once");
            Image after = window.Image;
            for (int y = 0; y < before.Height; y++)
            {
                for (int x = 0; x < before.Width; x++)
                    Assert.AreEqual(before[x, y], after[x, y], $"pixel {x}, {y}");
            }
        }
        finally
        {
            host.Close();
        }
    }
}
