using Fuju.Tests.Fakes;
using Fuju.Imaging;
using Fuju.Graphics;
using static Fuju.UI;
using Fuju.Accessibility;
using Fuju.Fluent;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class PersonPictureTests
{
    [TestMethod]
    public void InitialsAreWholeCodePoints()
    {
        Assert.AreEqual("AL", PersonPictureNode.ExtractInitials("ada lovelace"));
        Assert.AreEqual("\U00010400\U00010401", PersonPictureNode.ExtractInitials("\U00010428x \U00010429y"), "a letter outside the BMP, whole and upper-cased");
        Assert.AreEqual("\U0001F468", PersonPictureNode.ExtractInitials("\U0001F468‍\U0001F469"), "an emoji's first code point, no lone surrogate");
    }

    [TestMethod]
    public void ATrackedPersonChangesInPlace()
    {
        var name = new Signal<string?>("Ada Lovelace");
        var initials = new Signal<string?>(null);
        PersonPictureNode picture = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(picture = PersonPicture(() => name.Value, initials: () => initials.Value)), new Size(200, 200));
        Assert.AreEqual("AL", picture.Initials);

        name.Value = "Grace Hopper";
        ui.RunUntilIdle();
        Assert.AreEqual("GH", picture.Initials);
        Assert.AreEqual("GH", ControlTestSupport.Find<TextNode>(picture).Content);
        ui.FindAccessible(SemanticRole.Image, "Grace Hopper");

        initials.Value = "G";
        ui.RunUntilIdle();
        Assert.AreEqual("G", ControlTestSupport.Find<TextNode>(picture).Content);

        name.Value = null;
        initials.Value = null;
        ui.RunUntilIdle();
        Assert.IsNull(picture.Initials);
        Assert.IsGreaterThan(0, ControlTestSupport.Find<IconNode>(picture).Bounds.Size.Width, "the person glyph");
        Assert.IsFalse(ControlTestSupport.Find<TextNode>(picture).IsVisible);
    }

    [TestMethod]
    public void TheInitialsAreCentredByTheirLettersAsInWinUI()
    {
        PersonPictureNode picture = null!;
        using var ui = Harness.Open(() => Column(picture = PersonPicture("Ada Lovelace", size: 100)));
        TextNode text = ControlTestSupport.Find<TextNode>(picture);
        Assert.AreEqual(28, text.Size.Height, "the capital letters of 40 px");
        Assert.AreEqual(50, text.BoundsInWindow.Y - picture.BoundsInWindow.Y + (text.Size.Height / 2));
    }

    [TestMethod]
    public void ALoadedPictureHidesTheInitialsAndGlyphBehindIt()
    {
        ImageSource face = ImageSource.FromBytes(FakeImageDecoder.Encode(8, 8, new Color(1, 0, 0, 1)), "face");
        PersonPictureNode fixedName = null!, tracked = null!;
        using var ui = Harness.Open(() => Column(
            fixedName = PersonPicture("Ada Lovelace", face),
            tracked = PersonPicture(() => "Ada Lovelace", () => face)));
        ui.PumpUntil(() => ui.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));
        ControlTestSupport.Finish(ui);
        foreach (PersonPictureNode picture in new[] { fixedName, tracked })
        {
            Node fallback = picture.Children[0].Children[0];
            Assert.IsFalse(fallback.IsVisible);
        }
    }
}
