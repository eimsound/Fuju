using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>Start/end corner radii: resolved from the node's direction when it paints, repainted when it changes, animated in their own terms.</summary>
public sealed partial class RetainedStyleTests
{
    private static readonly CornerRadii LeftRounded = new(6, 0, 0, 6);
    private static readonly CornerRadii RightRounded = new(0, 6, 6, 0);

    private static CornerRadii ClipRadii(Harness ui)
    {
        foreach (ClipRect clip in ui.Scene.Clips)
        {
            if (clip.CornerRadii != default)
                return clip.CornerRadii;
        }

        throw new AssertFailedException("No rounded clip.");
    }

    [TestMethod]
    public void StartEndRadiiResolveFromTheDirectionForTheFillClipAndShadow()
    {
        // As wide as the window: a change of direction moves nothing and resizes nothing, only the corners mirror.
        StackLayout box = Stack(Stack().Height(20).Background(Green)).Height(20).Background(White).Clip()
            .CornerRadius(RelativeCornerRadii.Start(6)).Elevation(FluentElevation.Flyout);
        using var ui = Harness.Open(() => Column(box, Static()).AlignItems(Align.Stretch).Padding(30), width: 200, height: 120);
        Rect bounds = FindQuad(ui, White).Bounds;
        Assert.AreEqual(LeftRounded, FindQuad(ui, White).CornerRadii);
        Assert.AreEqual(LeftRounded, ClipRadii(ui));
        Assert.AreEqual(LeftRounded, ui.Scene.Shadows[^1].CornerRadii);
        Assert.AreEqual(LeftRounded, box.CornerRadii, "the property reads the corners as they resolve");

        ui.Host.Direction = LayoutDirection.RightToLeft;
        Assert.IsTrue(ui.Window.Frame(), "a change of direction repaints");
        AssertSameAsFullRepaint(ui, "after the change of direction");
        Assert.AreEqual(bounds, FindQuad(ui, White).Bounds, "the box did not move");
        Assert.AreEqual(RightRounded, FindQuad(ui, White).CornerRadii);
        Assert.AreEqual(RightRounded, ClipRadii(ui));
        Assert.AreEqual(RightRounded, ui.Scene.Shadows[^1].CornerRadii);
        Assert.AreEqual(RightRounded, box.CornerRadii);

        // A subtree's own direction mirrors it too, and physical radii never do.
        box.CornerRadius(LeftRounded);
        ui.Settle();
        Assert.AreEqual(LeftRounded, FindQuad(ui, White).CornerRadii);
    }

    [TestMethod]
    public void ATransitionFromPhysicalToStartEndRadiiRunsInTheTargetsTerms()
    {
        StackLayout box = Stack().Width(60).Height(20).Background(White).CornerRadius(LeftRounded)
            .Transition(StyleProperties.CornerRadii, Motion.Milliseconds(100));
        using var ui = Harness.Open(() => Column(box).Direction(LayoutDirection.RightToLeft));
        Assert.AreEqual(LeftRounded, FindQuad(ui, White).CornerRadii);

        // In right-to-left layout the start corners are the right ones: the radii move from left to right.
        box.CornerRadius(RelativeCornerRadii.Start(6));
        bool sawMiddle = false;
        SettleComparing(ui, "physical to start/end", (_, _, _) =>
        {
            CornerRadii r = FindQuad(ui, White).CornerRadii;
            Assert.AreEqual(r.TopLeft, r.BottomLeft, 1e-4f);
            Assert.AreEqual(6, r.TopLeft + r.TopRight, 1e-3f, "one radius shrinks as the other grows");
            sawMiddle |= r.TopLeft is > 0.5f and < 5.5f;
        });
        Assert.IsTrue(sawMiddle, "the radii animated");
        Assert.AreEqual(RightRounded, FindQuad(ui, White).CornerRadii);
    }
}
