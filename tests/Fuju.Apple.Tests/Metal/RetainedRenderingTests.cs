using Fuju.Apple.Tests.EndToEnd;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;
using static Fuju.UI;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// The new primitives and layer modifiers through a window, the paint context and the Metal renderer:
/// what a node paints reaches the pixels, and a frame built by replaying unchanged nodes renders
/// exactly what a full repaint does.
/// </summary>
[TestClass]
public sealed class RetainedRenderingTests
{
    /// <summary>A node of a fixed size that paints with a callback.</summary>
    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void ReplayedFramesRenderTheSamePixelsAsFullRepaints(float scale)
    {
        using var bitmap = Bitmap.FromStraightRgba(2, 2, [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 128]);
        StackLayout changing = Stack().Width(20).Height(20).Background(Red);
        Node content = Column(
            Stack(Stack().Width(40).Height(40).Background(Red), Stack().Width(40).Height(40).Background(Blue).Padding(0)).Opacity(0.5f),
            new Canvas(120, 40, c =>
            {
                c.DrawShadow(new Rect(10, 10, 50, 20), new CornerRadii(4), new BoxShadow(0, 4, 8, 0, new Color(0, 0, 0, 0.3f)));
                c.FillQuad(new Rect(10, 10, 50, 20), Color.White, default, default, new CornerRadii(4));
                c.DrawUnderline(10, 34, 50, 1, Blue, wavy: true);
                c.DrawImage(bitmap, new Rect(80, 5, 30, 30), new CornerRadii(6));
            }),
            Stack(Stack().Width(60).Height(30).Background(Color.Rgb(255, 255, 255).WithAlpha(0.4f)).BackdropBlur(3).CornerRadius(8)),
            changing).Gap(4);

        using var platform = new OffscreenPlatform { Scale = scale };
        WindowHost host = WindowHost.Open(platform, new Window("Retained", new Size(160, 200), () => content) { Background = Color.White });
        OffscreenWindow window = platform.Windows[0];
        try
        {
            window.Settle();
            Assert.IsTrue(host.Scene.Layers.Length >= 3, "the group and the acrylic surface are layers");

            int patched = host.PatchedFrames;
            changing.Background(Blue);
            window.Settle();
            Assert.IsTrue(host.PaintContext!.ReplayedNodes > 0 || host.PatchedFrames > patched, "the unchanged nodes were replayed or kept");
            Image retained = window.Image;

            host.InvalidatePaint();
            window.Settle();
            Assert.AreEqual(0, host.PaintContext.ReplayedNodes);
            Image full = window.Image;

            for (int y = 0; y < full.Height; y++)
            {
                for (int x = 0; x < full.Width; x++)
                    Assert.AreEqual(full[x, y], retained[x, y], "pixel " + x + ", " + y);
            }

            // The group: where the boxes overlap only the top one shows, at half opacity over white. Each box
            // at half opacity on its own would give (64, 64, 191): red would show through blue.
            Rgba overlap = full[(int)(20 * scale), (int)(20 * scale)];
            Assert.AreEqual(255, overlap.B, 1);
            Assert.AreEqual(128, overlap.R, 2, "red does not show through blue inside the group");
            Assert.AreEqual(128, overlap.G, 2);
        }
        finally
        {
            host.Close();
        }
    }
}
