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
    private static readonly Color Off = Color.Rgb(60, 60, 60);
    private static readonly Color Edge = Color.Rgb(70, 70, 70);

    private static StackLayout Box() => Stack().Width(50).Height(50);

    [TestMethod]
    public void ATokenResolvesAgainstTheThemeWhenPainting()
    {
        StackLayout box = Box().Background(FluentColors.ControlFillColorDefault);
        using var ui = Harness.Open(() => Stack(box));
        Assert.AreEqual(Light(FluentColors.ControlFillColorDefault), QuadAt(ui, box).Background);
    }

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
    public void DisabledWinsAndTheOtherStatesDoNotApply()
    {
        StackLayout box = Box().Background(Base).Border(1, Base)
            .Hover(s => s.Background(Hovered).BorderColor(Edge))
            .Disabled(s => s.Background(Off));
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();

        box.IsEnabled = false;
        ui.Settle();
        Assert.AreEqual(Off, box.PeekStyle().Background);
        Assert.AreEqual(Base, box.PeekStyle().Border.Main, "hover's border does not apply while disabled");
        Assert.AreEqual(Off, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void AnAncestorsDisabledStateAppliesTheDisabledLayer()
    {
        StackLayout box = Box().Background(Base).Disabled(s => s.Background(Off));
        StackLayout parent = Stack(box);
        using var ui = Harness.Open(() => Stack(parent));
        parent.IsEnabled = false;
        ui.Settle();
        Assert.AreEqual(Off, QuadAt(ui, box).Background);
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
    public void ASharedStyleSharesItsLayersAndAppliesItsPadding()
    {
        Style shared = new Style().Background(FluentColors.ControlFillColorDefault).Padding(new Insets(3)).Hover(s => s.Background(Hovered));
        StackLayout a = Box().Style(shared);
        StackLayout b = Box().Style(shared);
        Assert.IsTrue(shared.IsFrozen);
        Assert.AreSame(a.InteractionState!.Hover, b.InteractionState!.Hover, "one layer for every node");
        Assert.AreEqual(new Insets(3), a.ContentPadding);
        Assert.ThrowsExactly<InvalidOperationException>(() => shared.Background(Base));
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
    public void StateLayersMayOnlySetPaintProperties()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Box().Hover(s => s.FontSize(20)));
        Assert.ThrowsExactly<InvalidOperationException>(() => Box().Pressed(s => s.Padding(new Insets(2))));
    }

    [TestMethod]
    public void LaterModifiersWinOverASharedStyle()
    {
        Style shared = new Style().Background(Base).CornerRadius(4);
        StackLayout box = Box().Style(shared).Background(Down);
        using var ui = Harness.Open(() => Stack(box));
        Quad quad = QuadAt(ui, box);
        Assert.AreEqual(Down, quad.Background);
        Assert.AreEqual(new CornerRadii(4), quad.CornerRadii);
    }

    [TestMethod]
    public void AStrokeTokenDrawsItsEdgeWithItsOwnColour()
    {
        StackLayout box = Box().Border(1, FluentStrokes.ControlElevationBorder);
        using var ui = Harness.Open(() => Stack(box));
        Quad main = QuadAt(ui, box, 0);
        Quad edge = QuadAt(ui, box, 1);
        Assert.AreEqual(Light(FluentColors.ControlStrokeColorDefault), main.BorderColor);
        Assert.AreEqual(new Edges(1, 1, 1, 0), main.BorderWidths);
        Assert.AreEqual(Light(FluentColors.ControlStrokeColorSecondary), edge.BorderColor);
        Assert.AreEqual(new Edges(0, 0, 0, 1), edge.BorderWidths);
    }

    [TestMethod]
    public void TheBackgroundCanBeDrawnInsideTheBorder()
    {
        StackLayout box = Box().Background(Base).Border(1, Edge).CornerRadius(4).Style(new Style().BackgroundInsideBorder());
        using var ui = Harness.Open(() => Stack(box));
        Quad fill = ui.Scene.Quads[0];
        Assert.AreEqual(new Rect(1, 1, 48, 48), fill.Bounds);
        Assert.AreEqual(new CornerRadii(3), fill.CornerRadii);
        Assert.AreEqual(0, ui.Scene.Quads[1].Background.A, "the border quad has no fill");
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
    public void NodesWithoutStylingHaveNoStyleData()
    {
        StackLayout plain = Box();
        TextNode text = Text("x").Color(Base);
        using var ui = Harness.Open(() => Stack(plain, text));
        Assert.IsNull(plain.StyleDataOrNull);
        Assert.IsNull(text.StyleDataOrNull, "a text node's own colour lives in the node, not in style data");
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

    [TestMethod]
    public void CircularElevationStrokeDrawsOneUniformBorderInsteadOfBottomCrescent()
    {
        StackLayout pill = Stack().Width(22).Height(22).Background(Base).Border(1, FluentStrokes.ControlElevationBorder).CornerRadius(11);
        using var ui = Harness.Open(() => Stack(pill));
        ReadOnlySpan<Fuju.Graphics.Quad> quads = ui.Scene.Quads;
        Assert.AreEqual(1, quads.Length, "circular elevation stroke emits one quad instead of a split bottom crescent");
        Assert.AreEqual(Light(FluentColors.ControlStrokeColorDefault), quads[0].BorderColor);
        Assert.AreEqual(new Edges(1, 1, 1, 1), quads[0].BorderWidths);
    }

    [TestMethod]
    public void FocusVisualWithMarginsOutsetsOuterAndInnerRingsAsymmetricallyAndReplays()
    {
        StackLayout box = Stack().Width(40).Height(20).Background(Base)
            .FocusVisible(s => s.FocusVisual(7, 3))
            .Clickable(() => { });
        StackLayout sibling = Stack().Width(20).Height(20).Background(Hovered);
        using var ui = Harness.Open(() => Stack(Column(box, sibling)).Padding(20), width: 200, height: 150);

        ui.Window.Tab();
        ui.Settle();

        // Outer ring bounds: outset (7 + 2 + 1) horizontal = 10 -> [-10..+10], (3 + 2 + 1) vertical = 6 -> [-6..+6]? Wait: let's check FocusVisual(7, 3) ring bounds directly from rendered quads!
        // Box is at (20, 20) 40x20.
        ReadOnlySpan<Quad> quads = ui.Scene.Quads;
        Assert.IsGreaterThanOrEqualTo(3, quads.Length, "box background plus outer/inner focus rings");
        Quad? outerRing = null;
        Quad? innerRing = null;
        for (int i = 0; i < quads.Length; i++)
        {
            if (quads[i].Bounds.X < 20f && quads[i].BorderWidths.Left > 0f)
            {
                if (outerRing is null || quads[i].Bounds.Width > outerRing.Value.Bounds.Width)
                {
                    innerRing = outerRing;
                    outerRing = quads[i];
                }
                else
                {
                    innerRing = quads[i];
                }
            }
        }

        Assert.IsNotNull(outerRing, "outer focus ring must be emitted");
        Assert.IsNotNull(innerRing, "inner focus ring must be emitted");
        float horizMargin = 20f - outerRing.Value.Bounds.X;
        float vertMargin = 20f - outerRing.Value.Bounds.Y;
        Assert.AreEqual(4f, horizMargin - vertMargin, 0.01f, "horizontal outset exceeds vertical outset by 7 - 3 = 4px");
        Assert.AreEqual(40f + 2f * horizMargin, outerRing.Value.Bounds.Width, 0.01f);
        Assert.AreEqual(20f + 2f * vertMargin, outerRing.Value.Bounds.Height, 0.01f);

        sibling.BackgroundColor = Down;
        ui.Settle();
        Quad[] afterReplay = ui.Scene.Quads.ToArray();
        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        CollectionAssert.AreEqual(afterReplay, ui.Scene.Quads.ToArray());
    }
}
