using CounterFixture;
using Fuju.Apple.Tests.Support;
using Fuju.Apple.Tests.Typography;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// Writes images of the counter, rendered through the real pipeline, for people to look at:
/// <c>artifacts/counter-1x.png</c> and <c>counter-2x.png</c> (three clicks, the pointer over "+") and
/// <c>counter-plenty-2x.png</c> (ten clicks, the pointer gone). What they show is checked numerically
/// here and in <see cref="CounterRenderingTests"/>; the files are only for viewing.
/// </summary>
[TestClass]
public sealed class CounterImageTests
{
    /// <summary>The repository's <c>artifacts</c> directory.</summary>
    private static string ArtifactsDirectory => Path.GetDirectoryName(TextTestSupport.SamplesDirectory)!;

    private static string Write(OffscreenWindow window, string name)
    {
        Image image = window.Image;
        byte[] straight = Png.Unpremultiply(image.Bytes);
        byte[] file = Png.Encode(image.Width, image.Height, straight);
        string path = Path.Combine(ArtifactsDirectory, name);
        File.WriteAllBytes(path, file);

        // The file decodes to exactly the pixels rendered.
        (int width, int height, byte[] rgba) = Png.Decode(File.ReadAllBytes(path));
        Assert.AreEqual(image.Width, width);
        Assert.AreEqual(image.Height, height);
        CollectionAssert.AreEqual(straight, rgba);
        return path;
    }

    [TestMethod]
    [DataRow(1f, "counter-1x.png")]
    [DataRow(2f, "counter-2x.png")]
    public void WritesTheCounterAfterThreeClicksWithPlusHovered(float scale, string name)
    {
        using var platform = new OffscreenPlatform { Scale = scale };
        WindowHost host = WindowHost.Open(platform, new Window("Counter", () => new Counter()));
        OffscreenWindow window = platform.Windows[0];
        window.Settle();
        var counter = (Counter)host.Root!;
        Node plus = counter.Children[0].Children[1].Children[1];
        Point center = Center(plus);
        for (int i = 0; i < 3; i++)
            window.Click(center);

        Assert.AreEqual("Clicked 3 times", ((TextNode)counter.Children[0].Children[0]).Content);
        Assert.AreEqual(246, window.Image[(int)(center.X * scale), (int)((center.Y + 7) * scale)].G, "+ is drawn hovered: ControlFillColorSecondary over SolidBackgroundFillColorBase");
        Write(window, name);
    }

    [TestMethod]
    public void WritesTheCounterAtPlentyAtScale2()
    {
        using var platform = new OffscreenPlatform { Scale = 2 };
        WindowHost host = WindowHost.Open(platform, new Window("Counter", () => new Counter()));
        OffscreenWindow window = platform.Windows[0];
        window.Settle();
        var counter = (Counter)host.Root!;
        Point center = Center(counter.Children[0].Children[1].Children[1]);
        for (int i = 0; i < 10; i++)
            window.Click(center);
        window.Leave();
        window.Settle();

        Assert.AreEqual(10, counter.Count);
        Assert.AreEqual(1, counter.Children[0].Children[2].Children.Length, "the note is shown");
        Write(window, "counter-plenty-2x.png");
    }

    [TestMethod]
    public void PngChunksCarryTheStandardCrc()
    {
        // The CRC of the IEND chunk type with no data, as every PNG file ends with it.
        Assert.AreEqual(0xAE426082u, Png.Crc("IEND"u8));
        Assert.AreEqual(0xCBF43926u, Png.Crc("123456789"u8), "the CRC-32 check value");
    }

    private static Point Center(Node node)
    {
        float x = node.Size.Width / 2, y = node.Size.Height / 2;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }
}
