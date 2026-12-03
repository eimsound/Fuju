using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace LayoutGuide.Tests;

[TestClass]
public sealed class LayoutTests
{
    private static Rect Bounds(UITest ui, string id) => UITest.BoundsOf(ui.FindByTestId(id));

    [TestMethod]
    public void TheSpacerPushesTheButtonToTheEndEdge()
    {
        using var ui = UITest.Mount(() => Column(Basics.Toolbar(() => { })), new Size(400, 100));
        Rect save = Bounds(ui, "save");
        Assert.AreEqual(400 - 12, save.Right, 0.01f, "the end padding is 12");
    }

    [TestMethod]
    public void AColumnStretchesItsChildrenAndAlignSelfOverridesIt()
    {
        using var ui = UITest.Mount(() => Basics.Form(), new Size(300, 400));
        Assert.AreEqual(300 - 32, Bounds(ui, "field").Width, 0.01f, "stretched to the column's width inside its padding");
        Rect button = Bounds(ui, "continue");
        Assert.AreEqual(300 - 16, button.Right, 0.01f, "aligned to the end edge");
        Assert.IsLessThan(300 - 32, button.Width);
    }

    [TestMethod]
    public void BaselineAlignmentPutsTheTextsOnOneLineAndTheIconOnTheLetters()
    {
        using var ui = UITest.Mount(() => Column(Basics.NameRow()).AlignItems(Align.Start), new Size(400, 100));
        Node label = ui.FindByTestId("label");
        float baseline = Bounds(ui, "label").Top + label.FirstLine.Baseline;
        foreach (string id in new[] { "field", "save" })
            Assert.AreEqual(baseline, Bounds(ui, id).Top + ui.FindByTestId(id).FirstLine.Baseline, 0.01f, id);
        Rect icon = Bounds(ui, "icon");
        Assert.AreEqual(Bounds(ui, "label").Top + label.FirstLine.Middle, icon.Top + (icon.Height / 2), 0.5f, "on the letters' middle, to the nearest pixel");
    }

    [TestMethod]
    public void AGroupInARowOfItsOwnStaysAtTheTopBesideSomethingTaller()
    {
        using var ui = UITest.Mount(() => Column(Basics.Header(() => { })).AlignItems(Align.Stretch), new Size(300, 100));
        Rect title = Bounds(ui, "header-title");
        Rect icon = Bounds(ui, "header-icon");
        Assert.AreEqual(0, Math.Min(title.Top, icon.Top), 0.01f, "the title and its icon at the top");
        Assert.AreEqual(title.Top + ui.FindByTestId("header-title").FirstLine.Middle, icon.Top + (icon.Height / 2), 0.5f);
        Assert.AreEqual(0, Bounds(ui, "close").Top, 0.01f);
        Assert.IsGreaterThan(title.Bottom, Bounds(ui, "close").Bottom, "the close button is taller");
    }

    [TestMethod]
    public void SpaceBetweenPutsTheFirstAndLastChildrenAtTheEdges()
    {
        using var ui = UITest.Mount(() => Basics.Pager(), new Size(400, 100));
        Assert.AreEqual(0, Bounds(ui, "previous").Left, 0.01f);
        Assert.AreEqual(400, Bounds(ui, "next").Right, 0.01f);
    }

    [TestMethod]
    public void GrowFactorsShareTheFreeSpace()
    {
        using var ui = UITest.Mount(() => Column(Basics.Split()), new Size(348, 100));
        Assert.AreEqual(100, Bounds(ui, "list").Width, 0.01f);
        Assert.AreEqual(200, Bounds(ui, "detail").Width, 0.01f);
        Assert.AreEqual(48, Bounds(ui, "rail").Width, 0.01f);
    }

    [TestMethod]
    public void AStackLayersItsChildrenAndAlignsEachOnBothAxes()
    {
        using var ui = UITest.Mount(() => Column(Basics.Badge()), new Size(200, 200));
        Rect avatar = Bounds(ui, "avatar");
        Rect dot = Bounds(ui, "dot");
        Assert.AreEqual(avatar.Right, dot.Right, 0.01f);
        Assert.AreEqual(avatar.Top, dot.Top, 0.01f);
    }

    [TestMethod]
    public void FixedLimitedAndGrowingWidths()
    {
        using var ui = UITest.Mount(() => Sizing.Sidebar(), new Size(1200, 300));
        Assert.AreEqual(240, Bounds(ui, "sidebar").Width, 0.01f);
        Assert.AreEqual(720, Bounds(ui, "content").Width, 0.01f, "it grows, but no wider than its maximum");
    }

    [TestMethod]
    public void TheParentsConstraintsWinOverAFixedWidth()
    {
        using var ui = UITest.Mount(() => Column(Sizing.Narrow()), new Size(400, 100));
        Assert.AreEqual(100, Bounds(ui, "wide").Width, 0.01f);
    }

    [TestMethod]
    public void AnAspectRatioTakesTheWidthAndDerivesTheHeight()
    {
        using var ui = UITest.Mount(() => Column(Sizing.Video()), new Size(400, 400));
        Rect video = Bounds(ui, "video");
        Assert.AreEqual(320, video.Width, 0.01f);
        Assert.AreEqual(180, video.Height, 0.01f);
    }

    [TestMethod]
    public void ABorderTakesNoLayoutSpace()
    {
        using var ui = UITest.Mount(() => Column(Sizing.Bordered()), new Size(200, 100));
        TextNode text = ui.FindByText("OK");
        Rect box = Bounds(ui, "bordered");
        Assert.AreEqual(text.Bounds.Size.Width + 16, box.Width, 0.01f, "only the padding adds to the content");
        Assert.AreEqual(8, text.Bounds.Origin.X, 0.01f, "the text starts after the padding, under the border");
    }

    [TestMethod]
    public void TypedTracksShareTheGridsWidth()
    {
        using var ui = UITest.Mount(() => Column(Grids.Columns()), new Size(800, 200));
        float auto = Bounds(ui, "auto").Width;
        Assert.AreEqual(ui.FindByText("Name").Bounds.Size.Width, auto, 0.01f, "Auto sizes to the content");
        float star = Bounds(ui, "star").Width;
        float twoStars = Bounds(ui, "two-stars").Width;
        Assert.AreEqual(2 * star, twoStars, 1, "twice as wide, to the pixel: the shares are whole pixels");
        Assert.AreEqual(120, Bounds(ui, "fixed").Width, 0.01f);
        Assert.AreEqual(600, auto + star + twoStars + 120, 0.01f, "and add up to the width");
    }

    [TestMethod]
    public void CellsAndSpansPlaceChildren()
    {
        using var ui = UITest.Mount(() => Column(Grids.Settings()), new Size(400, 300));
        Rect title = Bounds(ui, "title");
        Rect name = Bounds(ui, "name-field");
        Rect mail = Bounds(ui, "mail-field");
        Assert.AreEqual(name.Left, mail.Left, 0.01f, "both fields are in the second column");
        float labelColumn = ui.FindByText("E-mail address").Bounds.Size.Width;
        Assert.AreEqual(labelColumn + 12, name.Left, 0.01f, "the first column is as wide as its widest label");
        Assert.IsLessThan(name.Top, title.Bottom + 0.01f);
        Assert.AreEqual(name.Bottom + 8, mail.Top, 0.01f);
    }

    [TestMethod]
    public void AGridAlignsEachRowsLabelAndFieldOnTheirText()
    {
        using var ui = UITest.Mount(() => Column(Grids.Profile()), new Size(400, 300));
        foreach ((string label, string field) in new[] { ("name-label", "name"), ("mail-label", "mail") })
        {
            Assert.AreEqual(
                Bounds(ui, field).Top + ui.FindByTestId(field).FirstLine.Baseline,
                Bounds(ui, label).Top + ui.FindByTestId(label).FirstLine.Baseline, 0.01f, label);
        }

        Assert.IsGreaterThan(Bounds(ui, "name").Bottom, Bounds(ui, "mail").Top, "each row is as tall as its group");
    }

    [TestMethod]
    public void WrapStartsNewLines()
    {
        using var ui = UITest.Mount(() => Column(Grids.Tags(["red", "green", "blue", "yellow", "purple"])), new Size(400, 200));
        float first = UITest.BoundsOf(ui.FindByText("red").Parent!).Top;
        float last = UITest.BoundsOf(ui.FindByText("purple").Parent!).Top;
        Assert.IsGreaterThan(first, last, "the last tag is on a later line");
    }

    [TestMethod]
    public void ViewboxScalesItsChildUniformly()
    {
        using var ui = UITest.Mount(() => Column(Grids.ScaledBadge()), new Size(300, 200));
        Rect inner = Bounds(ui, "inner");
        Assert.AreEqual(160, inner.Width, 0.01f);
        Assert.AreEqual(80, inner.Height, 0.01f);
        Assert.AreEqual(20, inner.Top, 0.01f);
    }

    [TestMethod]
    public void RelativePanelPlacesAndStretchesBetweenSiblings()
    {
        using var ui = UITest.Mount(() => Column(Grids.AnchoredToolbar()), new Size(300, 100));
        Rect icon = Bounds(ui, "icon");
        Rect title = Bounds(ui, "title");
        Rect action = Bounds(ui, "action");
        Assert.AreEqual(0, icon.Left, 0.01f);
        Assert.AreEqual(240, action.Right, 0.01f);
        Assert.AreEqual(icon.Right + 8, title.Left, 0.01f);
        Assert.AreEqual(action.Left - 8, title.Right, 0.01f);
    }

    [TestMethod]
    public void AbsolutePositionsStretchedEdgesAndZIndex()
    {
        using var ui = UITest.Mount(() => Column(Grids.PinnedCanvas()), new Size(300, 200));
        Rect banner = Bounds(ui, "banner");
        Rect corner = Bounds(ui, "corner");
        Rect placed = Bounds(ui, "placed");
        Assert.AreEqual(12, banner.Left, 0.01f);
        Assert.AreEqual(216, banner.Width, 0.01f);
        Assert.AreEqual(12, banner.Top, 0.01f);
        Assert.AreEqual(228, corner.Right, 0.01f);
        Assert.AreEqual(128, corner.Bottom, 0.01f);
        Assert.AreEqual(16, placed.Left, 0.01f);
        Assert.AreEqual(48, placed.Top, 0.01f);
    }

    [TestMethod]
    public void AScrollContainerScrollsWhereItsHeightIsLimited()
    {
        string[] paragraphs = Enumerable.Range(1, 40).Select(i => "Paragraph " + i).ToArray();
        using var ui = UITest.Mount(() => Lists.Article(paragraphs), new Size(300, 200));
        var scroll = ui.FindByTestId<ScrollViewNode>("scroll");
        Assert.IsGreaterThan(0f, scroll.MaxScrollOffset.Y, "the content overflows the viewport");
        scroll.ScrollTo(0, 100);
        ui.RunUntilIdle();
        Assert.AreEqual(100, scroll.ScrollOffset.Y, 0.01f);
    }

    private static List<Message> Messages(int count) =>
        Enumerable.Range(0, count).Select(i => new Message { Id = i, Subject = "Message " + i }).ToList();

    [TestMethod]
    public void TheListCreatesOnlyTheRowsInView()
    {
        using var ui = UITest.Mount(() => new Inbox(), new Size(400, 300));
        Inbox inbox = ui.Find<Inbox>();
        foreach (Message message in Messages(1000))
            inbox.Messages.Add(message);
        ui.RunUntilIdle();
        int rows = ui.FindAllContainingText("Message ").Count;
        Assert.IsGreaterThan(0, rows);
        Assert.IsLessThan(50, rows, "a few screens' worth, not a thousand");
    }

    [TestMethod]
    public void StateInTheDataSurvivesScrolling()
    {
        using var ui = UITest.Mount(() => new Inbox(), new Size(400, 300));
        Inbox inbox = ui.Find<Inbox>();
        foreach (Message message in Messages(1000))
            inbox.Messages.Add(message);
        ui.RunUntilIdle();

        StarFirstThenScrollAwayAndBack(ui);
        Assert.IsTrue(inbox.Messages[0].IsStarred);
        Assert.HasCount(1, ui.FindAllContainingText("Starred"), "the new row shows the state kept in the data");
    }

    [TestMethod]
    public void StateInTheRowIsLostWhenItScrollsOut()
    {
        using var ui = UITest.Mount(() => new ForgetfulInbox(), new Size(400, 300));
        ForgetfulInbox inbox = ui.Find<ForgetfulInbox>();
        foreach (Message message in Messages(1000))
            inbox.Messages.Add(message);
        ui.RunUntilIdle();

        StarFirstThenScrollAwayAndBack(ui);
        Assert.IsEmpty(ui.FindAllContainingText("Starred"), "the row was destroyed and created again, with its state");
    }

    private static void StarFirstThenScrollAwayAndBack(UITest ui)
    {
        Node firstRow = ui.FindByText("Message 0").Parent!;
        ui.Click(ui.Find(node => node.Parent == firstRow && node is StackLayout));
        Assert.HasCount(1, ui.FindAllContainingText("Starred"));

        // The click focused the button, and the row that holds the focus is never destroyed: move the focus away.
        ListNode list = ui.Find<ListNode>();
        ui.Focus(list);
        list.ScrollToIndex(999, ScrollAlignment.End);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
        Assert.IsEmpty(ui.FindAllContainingText("Message 0"), "the first row has been destroyed");

        list.ScrollToIndex(0, ScrollAlignment.Start);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
        Assert.HasCount(1, ui.FindAllContainingText("Message 0"), "the first row has been created again");
    }

    [TestMethod]
    public void RowsMirrorInRightToLeftLayout()
    {
        using var ui = UITest.Mount(() => Column(RightToLeft.Header()), new Size(400, 100));
        Assert.AreEqual(16, Bounds(ui, "back").Left, 0.01f, "start padding on the left");

        ui.Direction = LayoutDirection.RightToLeft;
        Assert.AreEqual(400 - 16, Bounds(ui, "back").Right, 0.01f, "start padding on the right");
        Assert.AreEqual(8, Bounds(ui, "title").Left, 0.01f, "end padding on the left");
    }

    [TestMethod]
    public void StartAndEndCornersMirror()
    {
        using var ui = UITest.Mount(() => Column(RightToLeft.Segments()), new Size(400, 100));
        Assert.AreEqual(new CornerRadii(4, 0, 0, 4), ui.FindByTestId("first").CornerRadii, "rounded on the left");

        ui.Direction = LayoutDirection.RightToLeft;
        Assert.AreEqual(new CornerRadii(0, 4, 4, 0), ui.FindByTestId("first").CornerRadii, "rounded on the right");
        Assert.AreEqual(new CornerRadii(4, 0, 0, 4), ui.FindByTestId("last").CornerRadii);
    }

    [TestMethod]
    public void TranslateDoesNotMirror()
    {
        using var ui = UITest.Mount(() => Column(RightToLeft.Nudged()), new Size(100, 40));
        Pixel red = Pixel.Of(Color.Hex(0xC42B1C));
        Assert.AreEqual(red, ui.Capture()[70, 5], "centred at 45 to 55, then moved 20 to the right");

        ui.Direction = LayoutDirection.RightToLeft;
        Image mirrored = ui.Capture();
        Assert.AreEqual(red, mirrored[70, 5], "still moved to the right");
        Assert.AreNotEqual(red, mirrored[30, 5], "a mirrored translation would have moved it left");
    }

    [TestMethod]
    public void ASubtreeCanSetItsOwnDirection()
    {
        using var ui = UITest.Mount(() => Column(RightToLeft.PhoneNumber()), new Size(300, 100));
        ui.Direction = LayoutDirection.RightToLeft;
        Node number = ui.FindByTestId("number");
        Assert.AreEqual(LayoutDirection.LeftToRight, number.ResolvedDirection);
        Assert.IsLessThan(ui.FindByText("555 0100").Bounds.Origin.X, ui.FindByText("+1").Bounds.Origin.X, "+1 stays on the left");
    }

    [TestMethod]
    public void TheWindowDescriptionSetsTheDirection()
    {
        UITest.Run(new ArabicApp(), ui =>
        {
            Assert.AreEqual(LayoutDirection.RightToLeft, ui.Direction);
            Assert.AreEqual(LayoutDirection.RightToLeft, ui.FindByTestId("back").ResolvedDirection);
        });
    }

    [TestMethod]
    public void TheOwnContainerDividesItsWidthAndMirrors()
    {
        using var ui = UITest.Mount(() => Column(EqualRows.Choices()), new Size(400, 100));
        Rect yes = Bounds(ui, "yes");
        Rect notNow = Bounds(ui, "not-now");
        Assert.AreEqual(146, yes.Width, 0.01f);
        Assert.AreEqual(146, notNow.Width, 0.01f);
        Assert.AreEqual(0, yes.Left, 0.01f);
        Assert.AreEqual(154, notNow.Left, 0.01f);

        ui.Direction = LayoutDirection.RightToLeft;
        Assert.AreEqual(400, Bounds(ui, "yes").Right, 0.01f, "the first child is at the start edge, now the right");
        Assert.AreEqual(100, Bounds(ui, "not-now").Left, 0.01f);
    }

    [TestMethod]
    public void ABaselineGroupPlacesAContainersChildrenAsARowAlignedByBaselineDoes()
    {
        using var ui = UITest.Mount(() => BaselineStrips.Item(), new Size(300, 100));
        Rect stripIcon = Bounds(ui, "strip-icon"), rowIcon = Bounds(ui, "row-icon");
        Assert.AreEqual(rowIcon.Top - 36, stripIcon.Top, 0.01f, "centred in 36 pixels as the row centres it");
        Assert.AreEqual(Bounds(ui, "row-label").Top - 36, Bounds(ui, "strip-label").Top, 0.01f);
        Assert.IsGreaterThan(0f, stripIcon.Top);
    }

    [TestMethod]
    public void MeasuringAChildTwiceThrowsInDebugBuilds()
    {
        static Node Content()
        {
            var row = new TwiceMeasuringRow();
            row.Add(Text("Twice"));
            return Column(row);
        }

        // This project builds Fuju from source in its own configuration, so DEBUG here means a Debug build of Fuju.
#if DEBUG
        Assert.Throws<Exception>(() =>
        {
            using var ui = UITest.Mount(Content);
        });
#else
        using var ui = UITest.Mount(Content);
        Assert.IsNotNull(ui.FindByText("Twice"), "release builds do not check");
#endif
    }
}
