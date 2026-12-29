using Fuju.Accessibility;
using Fuju.Imaging;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>What a control shows for the label, icon and item container an application gives it.</summary>
[TestClass]
public sealed class SlotTests
{
    private sealed class Entry(ContentSlot label) : IItemEntry
    {
        public ContentSlot Label { get; } = label;

        public Action<Node>? ConfigureContainer { get; set; }
    }

    /// <summary>A control with every kind of slot parameter, as the built-in ones declare them.</summary>
    private static StackLayout Card(ContentSlot header, ContentSlot? description = null, IconSlot? icon = null)
    {
        ColumnLayout column = Column(header.ToNode(static t => t.MaxLines(1)));
        if (description is not null)
            column.Add(description.ToNode());
        if (icon is not null)
            column.Add(Icon(icon));
        return Stack(column).Clickable(() => { }).AccessibleName(header);
    }

    private static string Greeting() => "method";

    private static TextNode Badge() => Text("badge");

    [TestMethod]
    public void EveryWayToGiveASlotReachesTheControl()
    {
        Func<string> text = Greeting;
        Func<TextNode> content = Badge;
        string? none = null;
        VectorPath? noIcon = null;
        VectorPath? path = Glyphs.Add;
        ImageSource image = ImageSource.File("none.png");

        Assert.AreEqual("fixed", Label(Card("fixed", none, noIcon)));
        Assert.AreEqual("fixed", Label(Card(header: "fixed", description: null, icon: null)));
        Assert.AreEqual("lambda", Label(Card(Slot(() => "lambda"))));
        Assert.AreEqual("method", Label(Card(Slot(Greeting))));
        Assert.AreEqual("method", Label(Card(text)));
        Assert.AreEqual("content", Label(Card(Slot(() => Row(Text("content"))))));
        Assert.AreEqual("badge", Label(Card(Slot(Badge))));
        Assert.AreEqual("badge", Label(Card(content)));

        Assert.AreSame(Glyphs.Add, Find<IconNode>(Card("x", icon: path)).IconPath);
        Assert.AreSame(Glyphs.Add, Find<IconNode>(Card("x", icon: Slot(() => Glyphs.Add))).IconPath);
        Assert.AreEqual(image, Find<ImageNode>(Card("x", icon: image)).ImageSource);
        Assert.AreEqual("badge", Find<TextNode>(Icon(Slot(Badge))).Content);

        static string Label(Node card) => Find<TextNode>(card).Content;
    }

    [TestMethod]
    public void ATrackedTextChangesItsNodeAndTheNameOfItsControl()
    {
        var title = new Signal<string>("Files");
        StackLayout card = null!;
        using var ui = UITest.Mount(() => card = Card(Slot(() => title.Value)));
        TextNode label = Find<TextNode>(card);
        Assert.AreEqual(1, label.LineLimit);
        Assert.AreEqual("Files", ui.AccessibleElementOf(card)?.Name);

        title.Value = "Dateien";
        ui.Window.Settle(400);
        Assert.AreEqual("Dateien", label.Content);
        Assert.AreEqual("Dateien", ui.AccessibleElementOf(card)?.Name);
    }

    [TestMethod]
    public void ContentIsNamedByTheNameGivenWithItOrElseByItsText()
    {
        StackLayout named = null!, unnamed = null!;
        using var ui = UITest.Mount(() => Column(
            named = Card(Slot(() => Row(Text("3")), "Three unread")),
            unnamed = Card(Slot(() => Row(Text("Inbox"), Text("3"))))));
        Assert.AreEqual("Three unread", ui.AccessibleElementOf(named)?.Name);
        Assert.AreEqual("Inbox 3", ui.AccessibleElementOf(unnamed)?.Name);
    }

    [TestMethod]
    public void ContentIsBuiltForEachPlaceAndItsReadsDoNotRebuildThePlace()
    {
        var count = new Signal<int>(1);
        int built = 0, places = 0;
        ContentSlot slot = Slot(() =>
        {
            built++;
            int now = count.Value;
            return Text("Count " + now);
        });
        using var ui = UITest.Mount(() => Column(
            Dynamic(() =>
            {
                places++;
                return slot.ToNode();
            }),
            slot.ToNode()));
        Assert.AreEqual(2, built);

        count.Value = 2;
        ui.Window.Settle(400);
        Assert.AreEqual(1, places);
        Assert.AreEqual(2, built);
    }

    [TestMethod]
    public void AnyIconTakesTheSpaceOfAPath()
    {
        Node path = null!, image = null!, small = null!, large = null!, sized = null!;
        using var ui = UITest.Mount(() => Column(
            path = Icon((IconSlot)Glyphs.Add),
            image = Icon(ImageSource.File("none.png")),
            small = Icon(Slot(() => Stack().Width(8).Height(8))),
            large = Icon(Slot(() => Stack().Width(100).Height(100))),
            sized = Icon(Slot(() => Stack())).Width(20).Height(20)).AlignItems(Align.Start));
        var size = new Size(IconNode.DefaultSize, IconNode.DefaultSize);
        Assert.AreEqual(size, path.Size);
        Assert.AreEqual(size, image.Size);
        Assert.AreEqual(size, small.Size);
        Assert.AreEqual(size, large.Size);
        Assert.AreEqual(new Size(20, 20), sized.Size);
        Assert.AreEqual(new Rect(4, 4, 8, 8), small.Children[0].Bounds);
    }

    [TestMethod]
    public void OnlyAPathIsGivenWhereOnlyAPathCanBeShown()
    {
        var open = new Signal<bool>(false);
        IconSlot tracked = Slot(() => open.Value ? Glyphs.ChevronDown : Glyphs.ChevronEnd);
        Assert.AreSame(Glyphs.ChevronEnd, tracked.Path);
        open.Value = true;
        Assert.AreSame(Glyphs.ChevronDown, tracked.Path);
        Assert.IsNull(((IconSlot)ImageSource.File("none.png")).Path);
        Assert.IsNull(((IconSlot)Slot(Badge)).Path);
    }

    [TestMethod]
    public void AnItemContainerTakesEveryModifierSaidForItEachTimeItIsMade()
    {
        var enabled = new Signal<bool>(true);
        int made = 0;
        Entry entry = new Entry("Inbox")
            .ItemContainer(c => c.TestId("inbox").Enabled(() => enabled.Value))
            .ItemContainer(_ => made += enabled.Value ? 1 : 100);
        var again = new Signal<int>(0);
        using var ui = UITest.Mount(() => Dynamic(() =>
        {
            _ = again.Value;
            StackLayout container = Card(entry.Label);
            entry.ApplyItemContainer(container);
            return container;
        }));
        Assert.AreEqual(1, made);

        enabled.Value = false;
        ui.Window.Settle(400);
        Assert.IsFalse(ui.FindByTestId("inbox").IsEnabled);
        Assert.AreEqual(1, made, "what the function reads is not tracked");

        enabled.Value = true;
        again.Value++;
        ui.Window.Settle(400);
        Assert.AreEqual(2, made);
        Assert.IsTrue(ui.FindByTestId("inbox").IsEnabled);
    }
}
