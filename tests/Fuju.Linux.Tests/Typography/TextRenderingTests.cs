using Fuju.Linux.Tests.Support;
using Fuju.Linux.Typography;
using Fuju.Tests.TextComparison;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Text drawn by the whole Linux stack offscreen: the core's layout on <see cref="LinuxTextSystem"/>, its glyphs in the
/// glyph atlas, drawn by the wgpu renderer. The panel is the one every platform renders (<see cref="TextSample"/>).
/// </summary>
[TestClass]
public sealed class TextRenderingTests
{
    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void EveryLineOfTheSamplePanelIsDrawn(float scale)
    {
        using var text = new LinuxTextSystem();
        using var platform = new OffscreenPlatform(OffscreenRenderer.Vulkan) { Scale = scale, TextSystem = text };
        WindowHost host = WindowHost.Open(platform, new Window("Text", TextSample.Size, TextSample.Build));
        OffscreenWindow window = platform.Windows[0];
        window.Settle(400);
        Image image = window.Image;

        Node column = FirstColumn(host.Root!);
        ReadOnlySpan<Node> lines = column.Children;
        for (int i = 0; i < lines.Length; i++)
        {
            Node line = lines[i];
            float top = 0;
            for (Node? n = line; n is not null; n = n.Parent)
                top += n.Position.Y;
            int y0 = (int)(top * scale), y1 = (int)((top + line.Size.Height) * scale);
            int dark = TextSample.DarkPixels(image.Width, y0, y1, image.Bytes);
            Assert.IsGreaterThan(20 * scale * scale, dark, $"line at {top} has ink");
            int colored = TextSample.ColoredPixels(image.Width, y0, y1, image.Bytes);
            if (i >= lines.Length - TextSample.EmojiRows)
                Assert.IsGreaterThan(200 * scale * scale, colored, $"the emoji at {top} are in colour");
            else
                Assert.AreEqual(0, colored, $"line at {top} is black on white");
        }

        window.Close();
    }

    private static Node FirstColumn(Node root)
    {
        Node node = root;
        while (node.Children.Length == 1)
            node = node.Children[0];
        return node;
    }
}
