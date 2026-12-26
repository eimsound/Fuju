namespace Fuju.Icons.Fluent.Tests;

/// <summary>
/// Representative icons across styles (Regular, Filled, Light, Color), sizes (12–48), non-square view boxes,
/// RTL mirroring and localised variants: each decodes to a path on its view box and preserves expected mirroring.
/// </summary>
[TestClass]
public sealed class EveryIconTests
{
    internal static readonly (string Name, int Size, bool Mirrored, Func<VectorPath> Get)[] Samples =
    [
        ("AccessTime20Filled", 20, false, static () => FluentIcons.AccessTime20Filled),
        ("Add12Regular", 12, false, static () => FluentIcons.Add12Regular),
        ("Add28Regular", 28, false, static () => FluentIcons.Add28Regular),
        ("Add32Light", 32, false, static () => FluentIcons.Add32Light),
        ("ZoomOut32Regular", 32, false, static () => FluentIcons.ZoomOut32Regular),
        ("DocumentTableSearch24Filled", 24, false, static () => FluentIcons.DocumentTableSearch24Filled),
        ("LineFlowDiagonalUpRight16Regular", 16, true, static () => FluentIcons.LineFlowDiagonalUpRight16Regular),
        ("QuestionCircle48Color", 48, false, static () => FluentIcons.QuestionCircle48Color),
        ("DataLine32Color", 32, false, static () => FluentIcons.DataLine32Color),
        ("TextBold16Filled_ko", 16, false, static () => FluentIcons.TextBold16Filled_ko),
    ];

    private static string Text(Rect r) => $"({r.X}, {r.Y}, {r.Width} by {r.Height})";

    [TestMethod]
    public void SampleIconsDecodeOnTheirViewBoxWithExpectedMirroring()
    {
        foreach (var icon in Samples)
        {
            VectorPath path = icon.Get();
            Assert.IsFalse(path.IsEmpty, icon.Name);
            Assert.AreEqual(0f, path.ViewBox.X, icon.Name);
            Assert.AreEqual(0f, path.ViewBox.Y, icon.Name);
            // A handful of the set's files have a view box one unit wider or taller than their size (17 by 16).
            Assert.IsTrue(Math.Abs(path.ViewBox.Width - icon.Size) <= 1 && Math.Abs(path.ViewBox.Height - icon.Size) <= 1,
                $"{icon.Name}: view box {Text(path.ViewBox)}");
            Assert.AreEqual(icon.Mirrored, path.MirroredWhenRightToLeft, icon.Name);
            Assert.AreSame(path, icon.Get(), $"{icon.Name}: a second read returns the same path");
        }
    }
}
