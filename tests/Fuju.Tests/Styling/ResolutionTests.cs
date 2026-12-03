using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>How a node's own properties, its state layers and its theme combine into what it paints.</summary>
[TestClass]
public sealed class ResolutionTests
{
    private static readonly Color Base = Color.Rgb(10, 10, 10);
    private static readonly Color Hovered = Color.Rgb(20, 20, 20);
    private static readonly Color Down = Color.Rgb(30, 30, 30);
    private static readonly Color Focus = Color.Rgb(40, 40, 40);
    private static readonly Color Keyboard = Color.Rgb(50, 50, 50);
    private static readonly Color Edge = Color.Rgb(70, 70, 70);

    private static StackLayout Box() => Stack().Width(50).Height(50);

    [TestMethod]
    public void PressedOverridesHoverPerPropertyAndHoverKeepsWhatPressedDoesNotSet()
    {
        StackLayout box = Box().Background(Base).Border(1, Base)
            .Hover(s => s.Background(Hovered).BorderColor(Edge))
            .Pressed(s => s.Background(Down))
            .Clickable(() => { });
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);

        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(Hovered, box.PeekStyle().Background);
        Assert.AreEqual(Edge, box.PeekStyle().Border.Main);

        ui.Window.Down(center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(Down, box.PeekStyle().Background, "pressed over hover");
        Assert.AreEqual(Edge, box.PeekStyle().Border.Main, "hover's border stays: layers combine per property");
        Assert.AreEqual(Down, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void FocusedOverridesPressedAndFocusVisibleOverridesFocused()
    {
        StackLayout box = Box().Background(Base)
            .Pressed(s => s.Background(Down))
            .Focused(s => s.Background(Focus))
            .FocusVisible(s => s.Background(Keyboard).Ring(Edge))
            .Clickable(() => { });
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);

        ui.Window.Down(center.X, center.Y); // Focus by press: not visible.
        ui.Settle();
        Assert.AreEqual(Focus, box.PeekStyle().Background, "focused over pressed");
        ui.Window.Up(center.X, center.Y);

        ui.Window.Tab();
        ui.Settle();
        Assert.AreEqual(Keyboard, box.PeekStyle().Background, "focus-visible over focused");
        Assert.IsTrue(box.PeekStyle().HasRing);
    }

    [TestMethod]
    public void ResolutionHappensOnlyWhenAnInputChangesNeverPerFrame()
    {
        var other = new Signal<Color>(Base);
        StackLayout styled = Box().Background(FluentColors.ControlFillColorDefault).Hover(s => s.Background(Hovered));
        using var ui = Harness.Open(() => Column(styled, Box().Background(() => other.Value)));

        long before = NodeStyle.Resolutions;
        for (int i = 0; i < 10; i++)
        {
            other.Value = i % 2 == 0 ? Edge : Base;
            ui.Settle();
        }

        // Only the node whose own colour changed resolves again.
        Assert.AreEqual(10, NodeStyle.Resolutions - before);

        before = NodeStyle.Resolutions;
        Point center = UITest.CenterOf(styled);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(1, NodeStyle.Resolutions - before, "a state change resolves the node once");
    }

    [TestMethod]
    public void AddingToASharedLayerCopiesItInsteadOfChangingIt()
    {
        Style shared = new Style().Hover(s => s.Background(Hovered));
        StackLayout a = Box().Style(shared);
        StackLayout b = Box().Style(shared).Hover(s => s.BorderColor(Edge));
        Assert.AreNotSame(a.InteractionState!.Hover, b.InteractionState!.Hover);
        Assert.AreEqual(StyleProperties.Background, a.InteractionState.Hover!.Properties);
        Assert.AreEqual(StyleProperties.Background | StyleProperties.BorderColor, b.InteractionState.Hover!.Properties);
    }

    [TestMethod]
    public void MatchingBorderAndFillCollapseAndTransparentBorderDoesNotInset()
    {
        StackLayout matched = Box().Background(Base).Border(1, Base).CornerRadius(4).Style(new Style().BackgroundInsideBorder());
        StackLayout reactive = Box().Background(Base).Border(1, Color.Transparent).Style(new Style().BackgroundInsideBorder());
        using var ui = Harness.Open(() => Column(matched, reactive));

        Quad matchedQuad = QuadAt(ui, matched);
        int matchedQuads = 0;
        var matchedBounds = new Rect(0, 0, 50, 50);
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Bounds.Intersects(matchedBounds))
                matchedQuads++;
        }

        Assert.AreEqual(1, matchedQuads, "matching fill and uniform border collapse into a single seamless quad");
        Assert.AreEqual(Base, matchedQuad.Background);
        Assert.AreEqual(default(Edges), matchedQuad.BorderWidths);

        Assert.AreEqual(2, ui.Scene.Quads.Length, "transparent border emits only the fill quad");
        Assert.AreEqual(new Rect(0, 50, 50, 50), ui.Scene.Quads[1].Bounds, "transparent border does not inset inside-border fill");

        reactive.BorderColor = Edge;
        ui.Settle();
        Assert.AreEqual(3, ui.Scene.Quads.Length, "opaque inside-border paints separate fill and border quads");
        Assert.AreEqual(new Rect(1, 51, 48, 48), ui.Scene.Quads[1].Bounds, "switching to a visible border insets inside-border fill");
        Assert.AreEqual(Base, ui.Scene.Quads[1].Background);
        Assert.AreEqual(new Rect(0, 50, 50, 50), ui.Scene.Quads[2].Bounds);
        Assert.AreEqual(Edge, ui.Scene.Quads[2].BorderColor);
    }

    [TestMethod]
    public void ClippedRoundedContainerPaintsBorderAfterItsClippedChildren()
    {
        StackLayout child = Box().Width(100).Height(60).Background(Down);
        StackLayout card = Stack(child).Width(100).Height(60).Border(1, Base).CornerRadius(8).Clip();
        using var ui = Harness.Open(() => Stack(card));
        ReadOnlySpan<Fuju.Graphics.Quad> quads = ui.Scene.Quads;
        Assert.AreEqual(2, quads.Length, "child background + deferred parent border (parent fill is transparent)");
        Assert.AreEqual(Down, quads[0].Background, "clipped child draws inside first");
        Assert.AreNotEqual(0u, quads[0].Clip, "child is clipped by the parent's rounded rect");
        Assert.AreEqual(Base, quads[1].BorderColor, "parent border draws after PopClip so children never slice its corners");
        Assert.AreEqual(0u, quads[1].Clip, "parent border itself is outside its inner clip");
        Assert.AreEqual(new CornerRadii(8), quads[1].CornerRadii);
    }
}
