using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>Dashed and dotted borders: where the dashes of each side and corner land, and how the style reaches the node.</summary>
[TestClass]
public sealed class BorderStyleTests
{
    private const int Side = 60;
    private static readonly Color Line = Color.Rgb(255, 0, 0);
    private static readonly Color Fill = Color.Rgb(0, 0, 255);
    private static readonly ThemeToken<BorderStyle> Token = new(BorderStyle.Solid, BorderStyle.Dashed, BorderStyle.Solid);

    private static StackLayout Box() => Stack().Width(Side).Height(Side);

    /// <summary>Whether each pixel of a node's window shows its border.</summary>
    private static Func<int, int, bool> Render(Node node)
    {
        using var ui = Harness.Open(() => node, Side, Side);
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[Side * Side * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(Side, Side), Color.Black, pixels);
        return (x, y) => pixels[(y * Side + x) * 4] > 128;
    }

    [TestMethod]
    public void DashesMeetAtEveryCornerAndLeaveGapsAlongEverySide()
    {
        // 4 px wide: dashes of 8 and gaps of 4, fitted to the 56 between the middles of two corners: five of 7.47 and 3.73.
        Func<int, int, bool> at = Render(Box().Background(Fill).Border(4, Line).BorderStyle(BorderStyle.Dashed));
        foreach ((int x, int y) in new[] { (0, 0), (59, 0), (59, 59), (0, 59), (13, 1), (1, 13), (58, 13), (13, 58), (46, 1) })
            Assert.IsTrue(at(x, y), $"a dash at {x}, {y}");
        foreach ((int x, int y) in new[] { (7, 1), (1, 7), (58, 7), (7, 58), (52, 1), (30, 30) })
            Assert.IsFalse(at(x, y), $"no dash at {x}, {y}");

        Func<int, int, bool> dots = Render(Box().Border(6, Line).CornerRadius(20).BorderStyle(BorderStyle.Dotted));
        Assert.IsFalse(dots(2, 2), "the dots follow the corner's radius");
        Assert.IsTrue(dots(7, 7), "with one in its middle");
    }

    [TestMethod]
    public void ASideOnItsOwnEndsWithDashesAndSidesKeepTheirWidths()
    {
        Func<int, int, bool> bottom = Render(Box().Border(new Insets(0, 0, 0, 3), Line).BorderStyle(BorderStyle.Dashed));
        Assert.IsTrue(bottom(1, 58) && bottom(58, 58) && !bottom(1, 50) && !bottom(30, 1));
        Assert.IsFalse(Enumerable.Range(0, Side).All(x => bottom(x, 58)));

        Func<int, int, bool> uneven = Render(Box().Border(new Insets(2, 6, 2, 2), Line).BorderStyle(BorderStyle.Dashed));
        Assert.IsTrue(Enumerable.Range(10, 40).Any(x => uneven(x, 5)) && !Enumerable.Range(10, 40).Any(x => uneven(x, 55)));
    }

    [TestMethod]
    public void APatternRunsRoundTheBorderInItsOwnLengthsWithItsCaps()
    {
        // Clockwise from the top left, 2 px wide: half way between the edges the top side is 58 long.
        Func<int, int, bool> at = Render(Box().Border(2, Line).BorderStyle(new BorderStyle(new DashPattern([10f, 10f]))));
        Assert.IsTrue(at(5, 0) && !at(15, 0) && at(25, 0) && !at(55, 0) && at(59, 5) && !at(59, 15));

        Func<int, int, bool> square = Render(Box().Border(4, Line).BorderStyle(new BorderStyle(new DashPattern([0f, 20f]), StrokeCap.Square)));
        Assert.IsTrue(square(22, 1) && !square(30, 1) && square(42, 1), "a dash of no length is as long as its caps");
        Assert.IsTrue(new BorderStyle(new DashPattern([])).Equals(BorderStyle.Solid));
    }

    [TestMethod]
    public void TheStyleComesFromAStateAndAThemeTokenAndASolidOneIsTheQuadsBorder()
    {
        StackLayout hovered = Box().Border(2, Line).Hover(s => s.BorderStyle(BorderStyle.Dotted));
        StackLayout themed = Box().Border(2, Line).BorderStyle(Token);
        StackLayout solid = Box().Border(2, Line).BorderStyle(BorderStyle.Dashed).Style(new Style()).BorderStyle(BorderStyle.Solid);
        using var ui = Harness.Open(() => Column(hovered, themed, solid));
        Assert.AreEqual(0, ui.Scene.PathFills.Length);

        ui.Window.Move(30, 30);
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.PathFills.Length);
        themed.Theme(Theme.Dark);
        ui.Settle();
        Assert.AreEqual(2, ui.Scene.PathFills.Length);
        Assert.AreEqual(1, ui.Scene.Quads.Length);
    }

    [TestMethod]
    public void APaintSinkIsHandedTheDashesAsOnePath()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Box().Border(2, Line).BorderStyle(BorderStyle.Dashed));
        string dump = ui.Window.RecordingSink!.Describe();
        Assert.AreEqual(1, dump.Split("DrawPath").Length - 1, dump);
        Assert.IsFalse(dump.Contains("FillQuad"), dump);
    }

    [TestMethod]
    public void RepaintingADashedBorderAllocatesNothing()
    {
        StackLayout box = Box().Border(2, Line).CornerRadius(8).BorderStyle(BorderStyle.Dotted);
        using var ui = Harness.Open(() => box);
        Allocations.AssertNone(16, i =>
        {
            box.BorderWidths = new Insets(2 + (i & 1));
            ui.Settle();
        });
    }
}
