using System.Globalization;

namespace Fuju.Testing;

/// <summary>Compares images pixel by pixel with a tolerance per channel, and against reference images stored as PNG files.</summary>
/// <remarks>
/// <para>
/// A reference image is a PNG file kept with the tests. <see cref="AssertMatchesReference"/> fails when the capture
/// differs from it by more than the tolerance in any channel of any pixel (or in more pixels than allowed), and
/// writes the capture and a difference image for inspection to the directory <see cref="OutputVariable"/> names, or
/// to <c>fuju-reference-failures</c> in the temporary directory.
/// </para>
/// <para>
/// When the reference file does not exist, the capture is written as the new reference and the comparison fails,
/// so that a person looks at it before it is committed. With the environment variable
/// <c>FUJU_UPDATE_REFERENCES=1</c>, every compared capture is written as the reference and nothing fails.
/// </para>
/// <para>
/// The default tolerance is 1 per channel, the bound between Fuju's renderers. References made with the software
/// renderer and <see cref="TestTextSystem"/> are the same on every machine; references of real text or of a GPU
/// renderer belong to one system.
/// </para>
/// </remarks>
public static class ImageComparison
{
    /// <summary>The environment variable that makes reference comparisons write the references instead.</summary>
    public const string UpdateVariable = "FUJU_UPDATE_REFERENCES";

    /// <summary>The environment variable naming the directory failed comparisons write their images to.</summary>
    public const string OutputVariable = "FUJU_TEST_OUTPUT";

    /// <summary>Compares two images.</summary>
    /// <param name="expected">The expected image.</param>
    /// <param name="actual">The actual image.</param>
    /// <param name="tolerance">The largest difference of a channel that still counts as equal.</param>
    public static ImageDifference Compare(Image expected, Image actual, int tolerance = 1)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance);
        if (expected.Width != actual.Width || expected.Height != actual.Height)
            return new ImageDifference(expected, actual, tolerance, sizeMatches: false, 0, 0, -1, -1);

        int max = 0, count = 0, firstX = -1, firstY = -1;
        byte[] a = expected.Bytes, b = actual.Bytes;
        for (int i = 0; i < a.Length; i += 4)
        {
            int d = Math.Max(Math.Max(Math.Abs(a[i] - b[i]), Math.Abs(a[i + 1] - b[i + 1])), Math.Max(Math.Abs(a[i + 2] - b[i + 2]), Math.Abs(a[i + 3] - b[i + 3])));
            if (d > max)
                max = d;
            if (d > tolerance)
            {
                if (count++ == 0)
                {
                    firstX = (i / 4) % expected.Width;
                    firstY = (i / 4) / expected.Width;
                }
            }
        }

        return new ImageDifference(expected, actual, tolerance, sizeMatches: true, max, count, firstX, firstY);
    }

    /// <summary>Fails unless two images are equal within a tolerance.</summary>
    /// <param name="expected">The expected image.</param>
    /// <param name="actual">The actual image.</param>
    /// <param name="tolerance">The largest difference of a channel that still counts as equal.</param>
    /// <param name="allowedPixels">How many pixels may differ by more than the tolerance.</param>
    /// <exception cref="UITestException">The images differ.</exception>
    public static void AssertMatches(Image expected, Image actual, int tolerance = 1, int allowedPixels = 0)
    {
        ImageDifference difference = Compare(expected, actual, tolerance);
        if (!difference.IsWithin(allowedPixels))
            throw new UITestException(difference.Describe());
    }

    /// <summary>Fails unless an image matches a reference PNG file within a tolerance; see the remarks on <see cref="ImageComparison"/>.</summary>
    /// <param name="actual">The image, typically a capture.</param>
    /// <param name="referencePath">The reference file.</param>
    /// <param name="tolerance">The largest difference of a channel that still counts as equal.</param>
    /// <param name="allowedPixels">How many pixels may differ by more than the tolerance.</param>
    /// <exception cref="UITestException">The reference is missing or differs.</exception>
    public static void AssertMatchesReference(Image actual, string referencePath, int tolerance = 1, int allowedPixels = 0)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentException.ThrowIfNullOrEmpty(referencePath);
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            actual.Save(referencePath);
            return;
        }

        if (!File.Exists(referencePath))
        {
            actual.Save(referencePath);
            throw new UITestException("The reference image " + referencePath + " did not exist. It has been written from this run; check it and commit it.");
        }

        Image expected = Image.Load(referencePath);
        ImageDifference difference = Compare(expected, actual, tolerance);
        if (difference.IsWithin(allowedPixels))
            return;

        string output = Environment.GetEnvironmentVariable(OutputVariable) is { Length: > 0 } configured
            ? configured
            : Path.Combine(Path.GetTempPath(), "fuju-reference-failures");
        string name = Path.GetFileNameWithoutExtension(referencePath);
        string actualPath = Path.Combine(output, name + ".actual.png");
        actual.Save(actualPath);
        string detail = "Wrote " + actualPath;
        if (difference.SizeMatches)
        {
            string diffPath = Path.Combine(output, name + ".diff.png");
            difference.CreateDifferenceImage().Save(diffPath);
            detail += " and " + diffPath;
        }

        throw new UITestException("The capture differs from " + referencePath + ": " + difference.Describe() + " " + detail
            + ". If the change is intended, run with " + UpdateVariable + "=1 to rewrite the reference.");
    }
}

/// <summary>The result of comparing two images.</summary>
public sealed class ImageDifference
{
    internal ImageDifference(Image expected, Image actual, int tolerance, bool sizeMatches, int max, int count, int x, int y)
    {
        Expected = expected;
        Actual = actual;
        Tolerance = tolerance;
        SizeMatches = sizeMatches;
        MaxDifference = max;
        DifferentPixels = count;
        FirstDifferenceX = x;
        FirstDifferenceY = y;
    }

    /// <summary>The expected image.</summary>
    public Image Expected { get; }

    /// <summary>The actual image.</summary>
    public Image Actual { get; }

    /// <summary>The tolerance compared with.</summary>
    public int Tolerance { get; }

    /// <summary>Whether the images have the same size; nothing else is compared otherwise.</summary>
    public bool SizeMatches { get; }

    /// <summary>The largest difference of any channel of any pixel.</summary>
    public int MaxDifference { get; }

    /// <summary>The number of pixels with a channel that differs by more than the tolerance.</summary>
    public int DifferentPixels { get; }

    /// <summary>The column of the first pixel (in row order) that differs by more than the tolerance; -1 if none.</summary>
    public int FirstDifferenceX { get; }

    /// <summary>The row of that pixel; -1 if none.</summary>
    public int FirstDifferenceY { get; }

    /// <summary>Whether the images match: same size, and at most <paramref name="allowedPixels"/> pixels beyond the tolerance.</summary>
    public bool IsWithin(int allowedPixels = 0) => SizeMatches && DifferentPixels <= allowedPixels;

    /// <summary>
    /// An image of the differences: pixels within the tolerance are the expected image, faded; pixels beyond it are
    /// red, brighter the larger the difference.
    /// </summary>
    public Image CreateDifferenceImage()
    {
        if (!SizeMatches)
            throw new InvalidOperationException("Images of different sizes have no difference image.");
        byte[] e = Expected.Bytes, a = Actual.Bytes;
        var bytes = new byte[e.Length];
        for (int i = 0; i < e.Length; i += 4)
        {
            int d = Math.Max(Math.Max(Math.Abs(e[i] - a[i]), Math.Abs(e[i + 1] - a[i + 1])), Math.Max(Math.Abs(e[i + 2] - a[i + 2]), Math.Abs(e[i + 3] - a[i + 3])));
            if (d > Tolerance)
            {
                bytes[i] = (byte)Math.Min(255, 128 + d);
                bytes[i + 3] = 255;
            }
            else
            {
                int grey = (e[i] + e[i + 1] + e[i + 2]) / 3;
                byte faded = (byte)(255 - (255 - grey) / 4);
                bytes[i] = bytes[i + 1] = bytes[i + 2] = faded;
                bytes[i + 3] = 255;
            }
        }

        return new Image(Expected.Width, Expected.Height, bytes);
    }

    /// <summary>A sentence describing the difference, for failure messages.</summary>
    public string Describe()
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        if (!SizeMatches)
        {
            return "the sizes differ: expected " + Expected.Width.ToString(c) + " x " + Expected.Height.ToString(c)
                + ", actual " + Actual.Width.ToString(c) + " x " + Actual.Height.ToString(c) + ".";
        }

        if (DifferentPixels == 0)
            return "the images match within " + Tolerance.ToString(c) + " (largest difference " + MaxDifference.ToString(c) + ").";

        return DifferentPixels.ToString(c) + " pixels differ by more than " + Tolerance.ToString(c) + " (largest difference "
            + MaxDifference.ToString(c) + "); the first at (" + FirstDifferenceX.ToString(c) + ", " + FirstDifferenceY.ToString(c)
            + "): expected " + Expected[FirstDifferenceX, FirstDifferenceY].ToString() + ", actual "
            + Actual[FirstDifferenceX, FirstDifferenceY].ToString() + ".";
    }
}
