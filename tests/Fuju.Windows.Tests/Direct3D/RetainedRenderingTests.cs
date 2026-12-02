using Fuju.Graphics;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// The new primitives and layer modifiers through a window, the paint context and the Direct3D renderer:
/// what a node paints reaches the pixels, and a frame built by replaying unchanged nodes renders exactly
/// what a full repaint does. The Metal test of the same name, in session 0 through an offscreen platform.
/// </summary>
/// <remarks>
/// The Apple test checks the core's internal counters (how many nodes were replayed) and forces the full
/// repaint on the same host; this assembly cannot see the core's internals (src/Fuju/Fuju.csproj lists only
/// Fuju.Tests and Fuju.Apple.Tests). Here replay shows through the public API, a canvas whose paint callback is
/// not called again, and the frame after a change is compared with the first frame of a second window opened
/// on the same content in its changed state, which paints everything.
/// </remarks>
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

    private static Node Content(Bitmap bitmap, StackLayout changing, Action? painted = null) => Column(
        Stack(Stack().Width(40).Height(40).Background(Red), Stack().Width(40).Height(40).Background(Blue).Padding(0)).Opacity(0.5f),
        new Canvas(120, 40, c =>
        {
            painted?.Invoke();
            c.DrawShadow(new Rect(10, 10, 50, 20), new CornerRadii(4), new BoxShadow(0, 4, 8, 0, new Color(0, 0, 0, 0.3f)));
            c.FillQuad(new Rect(10, 10, 50, 20), Color.White, default, default, new CornerRadii(4));
            c.DrawUnderline(10, 34, 50, 1, Blue, wavy: true);
            c.DrawImage(bitmap, new Rect(80, 5, 30, 30), new CornerRadii(6));
        }),
        Stack(Stack().Width(60).Height(30).Background(Color.Rgb(255, 255, 255).WithAlpha(0.4f)).BackdropBlur(3).CornerRadius(8)),
        changing).Gap(4);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void ReplayedFramesRenderTheSamePixelsAsFullRepaints(float scale)
    {
        using var bitmap = Bitmap.FromStraightRgba(2, 2, [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 128]);
        using var platform = new OffscreenPlatform { Scale = scale };

        StackLayout changing = Stack().Width(20).Height(20).Background(Red);
        int canvasPaints = 0;
        Node content = Content(bitmap, changing, () => canvasPaints++);
        WindowHost host = WindowHost.Open(platform, new Window("Retained", new Size(160, 200), () => content) { Background = Color.White });
        OffscreenWindow window = platform.Windows[0];
        try
        {
            window.Settle();
            Image before = window.Image;
            Assert.AreEqual(1, canvasPaints);
            changing.Background(Blue);
            window.Settle();
            Image retained = window.Image;
            Assert.AreEqual(1, canvasPaints, "the canvas was replayed from the previous frame, not painted again");
            // The changing box is the column's last child: 40 + 4 + 40 + 4 + 30 + 4 logical pixels down.
            int bx = (int)(10 * scale), by = (int)(132 * scale);
            before.AssertPixel(bx, by, Red, what: "before the change");
            retained.AssertPixel(bx, by, Blue, what: "the change reached the pixels");

            Node fresh = Content(bitmap, Stack().Width(20).Height(20).Background(Blue));
            WindowHost freshHost = WindowHost.Open(platform, new Window("Full", new Size(160, 200), () => fresh) { Background = Color.White });
            try
            {
                OffscreenWindow full = platform.Windows[1];
                full.Settle();
                Image repainted = full.Image;
                for (int y = 0; y < repainted.Height; y++)
                {
                    for (int x = 0; x < repainted.Width; x++)
                        Assert.AreEqual(repainted[x, y], retained[x, y], "pixel " + x + ", " + y);
                }

                // The group: where the boxes overlap only the top one shows, at half opacity over white. Each box
                // at half opacity on its own would give (64, 64, 191): red would show through blue.
                Rgba overlap = repainted[(int)(20 * scale), (int)(20 * scale)];
                Assert.AreEqual(255, overlap.B, 1);
                Assert.AreEqual(128, overlap.R, 2, "red does not show through blue inside the group");
                Assert.AreEqual(128, overlap.G, 2);
            }
            finally
            {
                freshHost.Close();
            }
        }
        finally
        {
            host.Close();
        }
    }
}
