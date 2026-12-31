using Fuju.Apple.Metal;
using Fuju.Graphics;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Apple.Tests.Metal;

/// <summary>A patched frame copies only what changed into the frame's buffer, which last held the scene several frames ago.</summary>
[TestClass]
public sealed class PatchedUploadTests
{
    [TestMethod]
    public void PatchedFramesDrawWhatTheWholeSceneDraws()
    {
        VectorPath diamond = VectorPath.Parse("M10 0L20 10L10 20L0 10Z");
        var boxes = new List<StackLayout>();
        var shapes = new List<IconNode>();
        using var ui = UITest.Mount(() =>
        {
            ColumnLayout column = Column();
            for (int y = 0; y < 5; y++)
            {
                RowLayout row = Row();
                for (int x = 0; x < 8; x++)
                {
                    StackLayout box = Stack().Width(20).Height(20).Background(Color.Rgb(200, 200, 200)).Border(1, Color.Rgb(0, 0, 0));
                    boxes.Add(box);
                    row.Add(box);
                }

                IconNode shape = Icon(diamond).Width(20).Height(20).Color(Color.Rgb(90, 90, 90));
                shapes.Add(shape);
                row.Add(shape);
                column.Add(row);
            }

            return column;
        });
        var size = new PixelSize(200, 110);
        byte[] kept = new byte[size.Width * size.Height * 4], whole = new byte[kept.Length];
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        int patched = 0;
        for (int frame = 0; frame < 12; frame++)
        {
            Scene last = ui.Scene;
            long version = last.Version;
            boxes[frame * 7 % boxes.Count].Background(Color.Rgb((byte)(20 * frame), 0, 200));
            shapes[frame % shapes.Count].Color(Color.Rgb(0, (byte)(20 * frame), 0));
            ui.RunUntilIdle();
            if (ReferenceEquals(last, ui.Scene) && version != ui.Scene.Version)
                patched++;

            renderer.RenderToPixels(ui.Scene, size, Color.White, kept);
            using MetalRenderer fresh = MetalRenderer.CreateOffscreen();
            fresh.RenderToPixels(ui.Scene, size, Color.White, whole);
            Assert.IsTrue(whole.AsSpan().SequenceEqual(kept), "frame " + frame);
        }

        Assert.IsGreaterThan(8, patched, "most frames are patched");
    }
}
