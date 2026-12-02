using System.Text;
using Fuju.Linux.X11;

namespace Fuju.Linux.Tests.X11;

/// <summary>
/// Hand-written DPI resource parsing in <see cref="X11Display.ResourceDpi"/> and
/// <see cref="X11Display.TryParseFloat"/> (which avoids <c>float.TryParse</c> in Native AOT binaries).
/// </summary>
[TestClass]
public sealed class DpiParsingTests
{
    [TestMethod]
    [DataRow("Xft.dpi:\t96\n", 96f)]
    [DataRow("Xft.dpi: 144", 144f)]
    [DataRow("Xft.dpi: +192\n", 192f)]
    [DataRow("Xft.dpi: 120.5\n", 120.5f)]
    [DataRow("Xft.dpi: 96.25\n", 96.25f)]
    [DataRow("Xft.dpi: 144.\n", 144f)]
    [DataRow("Xft.dpi: .5\n", 0.5f)]
    [DataRow("Xft.dpi: 00168.7500\n", 168.75f)]
    [DataRow("Xft.dpi: 1.44e2\n", 144f)]
    [DataRow("Xft.dpi: 1440E-1\n", 144f)]
    [DataRow("Xft.dpi: 1.2e+2\n", 120f)]
    public void ValidResourceDpiValuesAreParsed(string resources, float expected)
    {
        float actual = X11Display.ResourceDpi(Encoding.ASCII.GetBytes(resources));
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("Xft.dpi:   \t 144.5 \t \r\n", 144.5f)]
    [DataRow("Xft.antialias:\t1\nXft.dpi:\t192\nXft.hinting:\t1\n", 192f)]
    [DataRow("Xft.dpi: bad\nXft.dpi: 120\n", 120f)]
    [DataRow("Xft.dpi: -96\nXft.dpi: 0\nXft.dpi: 144\n", 144f)]
    public void WhitespaceAndMultiLineDatabasesAreHandled(string resources, float expected)
    {
        float actual = X11Display.ResourceDpi(Encoding.ASCII.GetBytes(resources));
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("Xft.dpi: 0\n")]
    [DataRow("Xft.dpi: 0.0\n")]
    [DataRow("Xft.dpi: +0\n")]
    [DataRow("Xft.dpi: -0\n")]
    [DataRow("Xft.dpi: -96\n")]
    [DataRow("Xft.dpi: -120.5\n")]
    [DataRow("Xft.dpi: -1.44e2\n")]
    public void ZeroAndNegativeValuesReturnZero(string resources)
    {
        Assert.AreEqual(0f, X11Display.ResourceDpi(Encoding.ASCII.GetBytes(resources)));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Xft.antialias:\t1\n")]
    [DataRow("Xft.dpi2: 144\n")]
    [DataRow("my.Xft.dpi: 144\n")]
    [DataRow("Xft.dpi:\n")]
    [DataRow("Xft.dpi:   \t \r\n")]
    [DataRow("Xft.dpi: abc\n")]
    [DataRow("Xft.dpi: 96px\n")]
    [DataRow("Xft.dpi: 96 144\n")]
    [DataRow("Xft.dpi: .\n")]
    [DataRow("Xft.dpi: +\n")]
    [DataRow("Xft.dpi: -\n")]
    [DataRow("Xft.dpi: +.\n")]
    [DataRow("Xft.dpi: 12.34.56\n")]
    [DataRow("Xft.dpi: 96e\n")]
    [DataRow("Xft.dpi: 96e+\n")]
    [DataRow("Xft.dpi: 96e-\n")]
    [DataRow("Xft.dpi: .e2\n")]
    [DataRow("Xft.dpi: NaN\n")]
    [DataRow("Xft.dpi: Infinity\n")]
    [DataRow("Xft.dpi: 1e500\n")]
    [DataRow("Xft.dpi: 1e-500\n")]
    public void MalformedOrMissingEntriesReturnZero(string resources)
    {
        Assert.AreEqual(0f, X11Display.ResourceDpi(Encoding.ASCII.GetBytes(resources)));
    }

    [TestMethod]
    public void TryParseFloatDistinguishesSignedZeroAndRejectsTrailingNul()
    {
        Assert.IsTrue(X11Display.TryParseFloat("  -12.5 \t"u8, out float negative));
        Assert.AreEqual(-12.5f, negative);

        Assert.IsTrue(X11Display.TryParseFloat("0.0"u8, out float zero));
        Assert.AreEqual(0f, zero);

        Assert.IsTrue(X11Display.TryParseFloat("123456789012345678901"u8, out float large));
        Assert.AreEqual(123456789012345678901f, large);

        Assert.IsFalse(X11Display.TryParseFloat("96\0"u8, out _));
        Assert.IsFalse(X11Display.TryParseFloat("+-96"u8, out _));
    }
}
