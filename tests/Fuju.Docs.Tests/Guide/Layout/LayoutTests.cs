using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace LayoutGuide.Tests;

[TestClass]
public sealed class LayoutTests
{
    private static List<Message> Messages(int count) =>
        Enumerable.Range(0, count).Select(i => new Message { Id = i, Subject = "Message " + i }).ToList();

    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => Column(Basics.Toolbar(() => { })), new Size(400, 100)))
            ui.FindByTestId("save");
        using (var ui = UITest.Mount(() => Basics.Form(), new Size(300, 400)))
            ui.FindByTestId("continue");
        using (var ui = UITest.Mount(() => Basics.Pager(), new Size(400, 100)))
            ui.FindByTestId("next");
        using (var ui = UITest.Mount(() => Column(Basics.Split()), new Size(348, 100)))
            ui.FindByTestId("detail");
        using (var ui = UITest.Mount(() => Column(Basics.Badge()), new Size(200, 200)))
            ui.FindByTestId("dot");
        using (var ui = UITest.Mount(() => Column(Basics.NameRow()).AlignItems(Align.Start), new Size(400, 100)))
            ui.FindByTestId("icon");
        using (var ui = UITest.Mount(() => Column(Basics.OrderRow()).AlignItems(Align.Start), new Size(400, 100)))
        {
            Node order = ui.FindByTestId("order"), total = ui.FindByTestId("total");
            Assert.AreEqual(order.BoundsInWindow.Y + order.LastLine.Baseline, total.BoundsInWindow.Y + total.FirstLine.Baseline);
        }

        using (var ui = UITest.Mount(() => Column(Basics.Header(() => { })).AlignItems(Align.Stretch), new Size(300, 100)))
            ui.FindByTestId("close");
        using (var ui = UITest.Mount(() => BaselineStrips.Item(), new Size(300, 100)))
            ui.FindByTestId("strip-label");

        using (var ui = UITest.Mount(() => Sizing.Sidebar(), new Size(1200, 300)))
            ui.FindByTestId("content");
        using (var ui = UITest.Mount(() => Column(Sizing.Narrow()), new Size(400, 100)))
            ui.FindByTestId("wide");
        using (var ui = UITest.Mount(() => Column(Sizing.Video()), new Size(400, 400)))
            ui.FindByTestId("video");
        using (var ui = UITest.Mount(() => Column(Sizing.Bordered()), new Size(200, 100)))
            ui.FindByTestId("bordered");

        using (var ui = UITest.Mount(() => Column(Grids.Columns()), new Size(800, 200)))
            ui.FindByTestId("fixed");
        using (var ui = UITest.Mount(() => Column(Grids.Settings()), new Size(400, 300)))
            ui.FindByTestId("mail-field");
        using (var ui = UITest.Mount(() => Column(Grids.Profile()), new Size(400, 300)))
            ui.FindByTestId("mail");
        string? opened = null;
        using (var ui = UITest.Mount(() => Column(Grids.Filters(["red", "green", "blue", "yellow"], tag => opened = tag)).Width(110), new Size(110, 200)))
        {
            Node button = ui.FindAllContainingText("+")[0];
            ui.Click(button);
            ui.Click(ui.FindByRole(Fuju.Accessibility.SemanticRole.MenuItem, "yellow"));
            Assert.AreEqual("yellow", opened);
        }

        using (var ui = UITest.Mount(() => Column(Grids.Tags(["red", "green", "blue", "yellow", "purple"])), new Size(400, 200)))
            ui.FindByText("purple");
        using (var ui = UITest.Mount(() => Column(Grids.ScaledBadge()), new Size(300, 200)))
            ui.FindByTestId("inner");
        using (var ui = UITest.Mount(() => Column(Grids.AnchoredToolbar()), new Size(300, 100)))
            ui.FindByTestId("action");
        using (var ui = UITest.Mount(() => Column(Grids.PinnedCanvas()), new Size(300, 200)))
            ui.FindByTestId("banner");

        using (var ui = UITest.Mount(() => Lists.Article(["Paragraph 1", "Paragraph 2"]), new Size(300, 200)))
            ui.FindByTestId<ScrollViewNode>("scroll");

        using (var ui = UITest.Mount(() => new Inbox(), new Size(400, 300)))
        {
            foreach (Message message in Messages(20))
                ui.Find<Inbox>().Messages.Add(message);
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new ForgetfulInbox(), new Size(400, 300)))
        {
            foreach (Message message in Messages(20))
                ui.Find<ForgetfulInbox>().Messages.Add(message);
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => Column(RightToLeft.Header()), new Size(400, 100)))
            ui.Direction = LayoutDirection.RightToLeft;
        using (var ui = UITest.Mount(() => Column(RightToLeft.Segments()), new Size(400, 100)))
            ui.Direction = LayoutDirection.RightToLeft;
        using (var ui = UITest.Mount(() => Column(RightToLeft.Nudged()), new Size(100, 40)))
            ui.Direction = LayoutDirection.RightToLeft;
        using (var ui = UITest.Mount(() => Column(RightToLeft.PhoneNumber()), new Size(300, 100)))
        {
            ui.Direction = LayoutDirection.RightToLeft;
            Assert.AreEqual(LayoutDirection.LeftToRight, ui.FindByTestId("number").ResolvedDirection);
        }

        UITest.Run(new ArabicApp(), ui => Assert.AreEqual(LayoutDirection.RightToLeft, ui.Direction));

        using (var ui = UITest.Mount(() => Column(EqualRows.Choices()), new Size(400, 100)))
            ui.Direction = LayoutDirection.RightToLeft;

        static Node TwiceContent()
        {
            var row = new TwiceMeasuringRow();
            row.Add(Text("Twice"));
            return Column(row);
        }
#if DEBUG
        Assert.Throws<Exception>(() =>
        {
            using var ui = UITest.Mount(TwiceContent);
        });
#else
        using (var ui = UITest.Mount(TwiceContent))
            ui.FindByText("Twice");
#endif
    }
}
