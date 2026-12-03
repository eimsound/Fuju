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
        ("Add16Regular", 16, false, static () => FluentIcons.Add16Regular),
        ("Add20Regular", 20, false, static () => FluentIcons.Add20Regular),
        ("Add24Regular", 24, false, static () => FluentIcons.Add24Regular),
        ("Add28Regular", 28, false, static () => FluentIcons.Add28Regular),
        ("Add32Light", 32, false, static () => FluentIcons.Add32Light),
        ("Add32Regular", 32, false, static () => FluentIcons.Add32Regular),
        ("Add48Regular", 48, false, static () => FluentIcons.Add48Regular),
        ("ZoomOut32Regular", 32, false, static () => FluentIcons.ZoomOut32Regular),
        ("DocumentBulletListCube16Filled", 16, false, static () => FluentIcons.DocumentBulletListCube16Filled),
        ("DocumentBulletListCube16Regular", 16, false, static () => FluentIcons.DocumentBulletListCube16Regular),
        ("DocumentTableSearch24Filled", 24, false, static () => FluentIcons.DocumentTableSearch24Filled),
        ("LineFlowDiagonalUpRight16Filled", 16, true, static () => FluentIcons.LineFlowDiagonalUpRight16Filled),
        ("LineFlowDiagonalUpRight16Regular", 16, true, static () => FluentIcons.LineFlowDiagonalUpRight16Regular),
        ("QuestionCircle16Color", 16, false, static () => FluentIcons.QuestionCircle16Color),
        ("QuestionCircle20Color", 20, false, static () => FluentIcons.QuestionCircle20Color),
        ("QuestionCircle24Color", 24, false, static () => FluentIcons.QuestionCircle24Color),
        ("QuestionCircle32Color", 32, false, static () => FluentIcons.QuestionCircle32Color),
        ("QuestionCircle48Color", 48, false, static () => FluentIcons.QuestionCircle48Color),
        ("DataLine20Color", 20, false, static () => FluentIcons.DataLine20Color),
        ("DataLine24Color", 24, false, static () => FluentIcons.DataLine24Color),
        ("DataLine32Color", 32, false, static () => FluentIcons.DataLine32Color),
        ("Laptop16Color", 16, false, static () => FluentIcons.Laptop16Color),
        ("Apps48Color", 48, false, static () => FluentIcons.Apps48Color),
        ("TextBold16Filled_ko", 16, false, static () => FluentIcons.TextBold16Filled_ko),
        ("TextBold16Regular_ko", 16, false, static () => FluentIcons.TextBold16Regular_ko),
        ("LocalLanguage16Regular_ko", 16, false, static () => FluentIcons.LocalLanguage16Regular_ko),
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
