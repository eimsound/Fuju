using Fuju.Imaging;
using Fuju.Imaging.Svg;

namespace Fuju.Tests.Imaging;

/// <summary>
/// A selection of resvg's own test suite (tests/data/resvg/, chosen by tools/images/resvg-selection.sh) rendered
/// through the framework's binding and compared with resvg's reference images exactly as resvg's integration tests
/// compare them: 300 pixels wide, demultiplied, at most 1 level apart in any channel, and no pixel may differ.
/// </summary>
[TestClass]
public sealed class ResvgSuiteTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheSelectionOfResvgsTestSuiteMatchesItsReferences()
    {
        string directory = Path.Combine(PngTestSupport.DataDirectory, "resvg");
        string[] files = Directory.GetFiles(directory, "*.svg");
        Array.Sort(files, StringComparer.Ordinal);
        Assert.IsGreaterThanOrEqualTo(100, files.Length, "the selection is there");

        var failures = new List<string>();
        foreach (string file in files)
        {
            byte[] svg = File.ReadAllBytes(file);
            byte[] reference = PngDecoder.DecodeStraight(File.ReadAllBytes(Path.ChangeExtension(file, ".png")), convertColors: false, out int refWidth, out int refHeight);

            // resvg's size rule: the document's size rounded up, scaled to 300 wide with the height rounded up.
            Size size = SvgRasterizer.ReadSize(svg);
            int w = (int)MathF.Ceiling(size.Width), h = (int)MathF.Ceiling(size.Height);
            int height = (int)MathF.Ceiling(h * 300f / w);
            byte[] actual = SvgRasterizer.Render(svg, 300, height, monochrome: false, out _);
            Demultiply(actual);

            int differing = refWidth == 300 && refHeight == height ? Differing(reference, actual) : -1;
            if (differing != 0)
                failures.Add(Path.GetFileNameWithoutExtension(file) + (differing < 0 ? ": size differs" : $": {differing} pixels differ"));
        }

        TestContext.WriteLine($"{files.Length} resvg suite files compared, {failures.Count} differ");
        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    /// <summary>As resvg's tests demultiply (integration/main.rs).</summary>
    private static void Demultiply(byte[] pixels)
    {
        for (int i = 0; i < pixels.Length; i += 4)
        {
            double a = pixels[i + 3] / 255.0;
            for (int c = 0; c < 3; c++)
                pixels[i + c] = Saturate(pixels[i + c] / a + 0.5);
        }

        static byte Saturate(double v) => double.IsNaN(v) ? (byte)0 : v >= 255 ? (byte)255 : (byte)v;
    }

    private static int Differing(byte[] expected, byte[] actual)
    {
        int count = 0;
        for (int i = 0; i < expected.Length; i += 4)
        {
            if (expected[i + 3] == 0 && actual[i + 3] == 0)
                continue;
            for (int c = 0; c < 4; c++)
            {
                if (Math.Abs(expected[i + c] - actual[i + c]) > 1)
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }
}
