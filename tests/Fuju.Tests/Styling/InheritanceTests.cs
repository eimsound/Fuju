using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>The foreground colour and the text properties flow down the tree, nearest setting first.</summary>
[TestClass]
public sealed class InheritanceTests
{
    private static readonly Color Red = Color.Rgb(200, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 200, 0);
    private static readonly TextStyleToken BodyStyle = TextStyleToken.Define(new TextStyle(null, 15, 21, 400));
    private static readonly TextStyleToken TitleStyle = TextStyleToken.Define(new TextStyle(null, 26, 34, 600));

    private static Color GlyphColor(Harness ui, int index = 0) => ui.Scene.MonoSprites[index].Color;

    [TestMethod]
    public void TextWithoutAColourTakesTheThemesPrimaryTextColour()
    {
        using var ui = Harness.Open(() => Stack(Text("a")));
        Assert.AreEqual(Light(FluentColors.TextFillColorPrimary), GlyphColor(ui));
    }

    [TestMethod]
    public void TextTakesTheNearestAncestorsForegroundUnlessItSetsItsOwn()
    {
        using var ui = Harness.Open(() => Column(
            Stack(Stack(Text("a"))).Foreground(Red),
            Stack(Stack(Text("b")).Foreground(Green)).Foreground(Red),
            Stack(Text("c").Color(Green)).Foreground(Red)));
        Assert.AreEqual(Red, GlyphColor(ui, 0), "from the grandparent");
        Assert.AreEqual(Green, GlyphColor(ui, 1), "the nearer ancestor wins");
        Assert.AreEqual(Green, GlyphColor(ui, 2), "the text's own colour wins");
    }

    [TestMethod]
    public void AStateStyleOnTheContainerRecoloursTheTextInsideIt()
    {
        StackLayout box = Stack(Text("a")).Foreground(Red).Hover(s => s.Foreground(Green));
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(Green, GlyphColor(ui));
    }

    [TestMethod]
    public void FontSizeIsInheritedAndAChangeLaysOutTheTextThatInheritsIt()
    {
        TextNode inherits = null!, own = null!;
        StackLayout parent = null!;
        using var ui = Harness.Open(() => parent = Stack(Column(inherits = Text("ab"), own = Text("cd").FontSize(10))).FontSize(20));

        // The fake text system advances half the size per character and is as tall as the size.
        Assert.AreEqual(new Size(20, 20), inherits.Size);
        Assert.AreEqual(new Size(10, 10), own.Size);

        parent.FontSize(30);
        ui.Settle();
        Assert.AreEqual(new Size(30, 30), inherits.Size);
        Assert.AreEqual(new Size(10, 10), own.Size, "its own size wins");
    }

    [TestMethod]
    public void ATextStyleTokenSetsSizeAndLineHeight()
    {
        TextNode body = null!, title = null!;
        using var ui = Harness.Open(() => Column(
            body = Text("ab").TextStyle(BodyStyle),
            Stack(title = Text("ab")).TextStyle(TitleStyle)));
        Assert.AreEqual(new Size(15, 21), body.Size, "style token sets size and line height");
        Assert.AreEqual(new Size(26, 34), title.Size, "style token sets size and line height, inherited");
        global::Fuju.Typography.ParagraphLayout paragraph = title.Layout!.Paragraph(0);
        global::Fuju.Typography.FontId actualFont = paragraph.RunsOf(paragraph.LineAt(0))[0].Font;
        Assert.AreEqual(ui.Text.ResolveFont(new global::Fuju.Typography.FontDescriptor(null, 600)), actualFont, "title weight resolves to semibold font");
    }

    [TestMethod]
    public void PropertiesSetDirectlyWinOverATextStyleAtTheSameLevel()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Stack(text = Text("ab")).TextStyle(BodyStyle).FontSize(18));
        Assert.AreEqual(new Size(18, 21), text.Size);
    }

    [TestMethod]
    public void TheLineHeightCentresTheGlyphsInTheLine()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Stack(text = Text("a").FontSize(10).LineHeight(20)));
        // The glyph is as tall as the ascent (8) and its top is at the baseline minus the ascent: (20 - 10) / 2.
        Assert.AreEqual(5, ui.Scene.MonoSprites[0].Bounds.Y);
        Assert.AreEqual(20, text.Size.Height);
    }
}
