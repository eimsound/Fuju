using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The settings card and the settings expander.</summary>
[TestClass]
public sealed class SettingsCardTests
{
    private sealed class CardRow : Component
    {
        protected override Node Build() => SettingsCard("In a component", content: Stack().Width(20).Height(20));
    }

    [TestMethod]
    public void ASettingsCardInsideASettingsExpanderIsARowOfItsCardNotACardInACard()
    {
        SettingsExpanderNode expander = null!;
        SettingsCardNode plain = null!, clickable = null!, alone = null!;
        using var ui = Harness.Open(() => Column(
            alone = SettingsCard("Alone"),
            expander = SettingsExpander("Network",
                () => [plain = SettingsCard("Proxy", content: Stack().Width(20).Height(20)), new CardRow(), clickable = SettingsCard("More", onClick: () => { })],
                icon: Glyphs.Search, headerContent: Stack().Width(20).Height(20), isExpanded: () => true)).Width(500), 500, 600);
        Finish(ui);

        SettingsExpanderItems items = Find<SettingsExpanderItems>(expander);
        SettingsCardNode inComponent = Find<SettingsCardNode>(Find<CardRow>(expander));
        Assert.AreEqual(new Insets(1), alone.StyleData.Current.BorderWidths);
        Assert.AreEqual(SettingsCardStyles.MinHeight, alone.Size.Height);
        foreach (SettingsCardNode card in new[] { plain, inComponent, clickable })
        {
            Assert.AreEqual(default, card.StyleData.Current.BorderWidths, card.Header);
            Assert.AreEqual(default, card.StyleData.Current.RadiiAsSet, card.Header);
            Assert.AreEqual(SettingsCardStyles.ItemMinHeight, card.Size.Height, card.Header);
            Assert.AreEqual(items.Size.Width, card.Size.Width, card.Header);
        }

        float TextX(Node root, string text) => Find<TextNode>(root, t => t.Content == text).BoundsInWindow.X;
        Assert.AreEqual(TextX(expander.HeaderRow, "Network"), TextX(plain, "Proxy"), "the rows' texts line up with the header's");
        Assert.AreEqual(expander.HeaderContent!.BoundsInWindow.X, plain.Content!.BoundsInWindow.X, "and their controls with the header's");
    }

    [TestMethod]
    public void ASettingsExpandersRowsFollowTheirSourceKeepingStateFocusAndTheExpansion()
    {
        var names = new StateList<string>(["b", "c"]);
        int created = 0;
        var fields = new Dictionary<string, TextEditorNode>();
        SettingsExpanderNode expander = null!;
        using var ui = Harness.Open(() => Column(expander = SettingsExpander("Servers", () => names, static n => n, n =>
        {
            created++;
            return SettingsCard(n, content: fields[n] = TextField().Width(80));
        })).Width(500), 500, 600);
        Assert.AreEqual(0, created, "nothing is built before it opens");

        Click(ui, expander.HeaderRow);
        Assert.IsTrue(expander.IsExpanded);
        SettingsExpanderItems items = Find<SettingsExpanderItems>(expander);
        Assert.AreEqual(2, created);
        Assert.AreEqual(1, items.Lines.Length);
        float height = expander.Size.Height;
        TextEditorNode kept = fields["c"];
        kept.Focus();

        names.Insert(0, "a");
        Finish(ui);
        Assert.IsTrue(expander.IsExpanded);
        Assert.AreEqual(3, created, "only the new row is built");
        Assert.AreEqual(2, items.Lines.Length, "a line between every two rows");
        Assert.AreEqual(SettingsCardStyles.ItemMinHeight, items.Lines[0]);
        Assert.AreEqual(height + SettingsCardStyles.ItemMinHeight + 1, expander.Size.Height);
        Assert.IsTrue(kept.IsFocused);

        names.Remove("b");
        Finish(ui);
        Assert.AreEqual(1, items.Lines.Length);
        Assert.AreEqual(height, expander.Size.Height);
        Assert.IsTrue(kept.IsFocused);

        Click(ui, expander.HeaderRow);
        names.Add("d");
        Finish(ui);
        Assert.IsFalse(expander.IsExpanded);
        Click(ui, expander.HeaderRow);
        Assert.AreEqual(4, created);
        Assert.AreSame(kept, fields["c"]);
    }

    [TestMethod]
    public void ASettingsExpandersLinesSkipTheRowsThatAreHidden()
    {
        var shown = new Signal<bool>(false);
        SettingsExpanderNode expander = null!;
        using var ui = Harness.Open(() => Column(expander = SettingsExpander("Network",
            () => [SettingsCard("Proxy").Visible(() => shown.Value), SettingsCard("Port")], isExpanded: () => true)).Width(500), 500, 400);
        Finish(ui);
        SettingsExpanderItems items = Find<SettingsExpanderItems>(expander);
        Assert.AreEqual(0, items.Lines.Length);
        shown.Value = true;
        Finish(ui);
        Assert.AreEqual(1, items.Lines.Length);
    }

    [TestMethod]
    public void SettingsTextsFollowTheirFunctionsInTheCardAndItsAccessibleNameKeepingTheExpansion()
    {
        var name = new Signal<string>("Language");
        var details = new Signal<string>("");
        SettingsCardNode card = null!;
        using var ui = Testing.UITest.Mount(() => Column(
            card = SettingsCard(Slot(() => name.Value), Slot(() => details.Value)).TestId("card"),
            SettingsExpander(Slot(() => name.Value), () => [SettingsCard("Inside")], Slot(() => details.Value)).TestId("expander")), new Size(500, 500));
        AccessibleElement Element(string id) => ui.Accessibility.DescendantsAndSelf().Single(e => e.TestId == id);
        ui.Click(ui.FindByRole(SemanticRole.Button, "Language"));
        Assert.AreEqual(SettingsCardStyles.MinHeight, card.Size.Height);

        name.Value = "Sprache";
        details.Value = "Startet neu";
        ui.RunUntilIdle();
        Assert.AreEqual(SettingsCardStyles.MinHeightWithDescription, card.Size.Height);
        foreach (string id in new[] { "card", "expander" })
        {
            Assert.AreEqual("Sprache", Element(id).Name);
            Assert.AreEqual("Startet neu", Element(id).Description);
        }

        Assert.IsTrue(Element("expander").Expanded);
    }

    [TestMethod]
    public void ContentInASettingsCardsSlotsNamesAndDescribesItAndKeepsItsControls()
    {
        Node picture = null!, link = null!;
        var feature = new Signal<string>("features");
        int clicks = 0;
        using var ui = Testing.UITest.Mount(() => Column(
            SettingsCard(Slot(() => Row(Text("Account"), Text("Beta"))),
                Slot(() => Row(Text("Signed in."), link = HyperlinkButton("Manage", () => clicks++))),
                Slot(() => picture = Stack())).TestId("account"),
            SettingsCard(Slot(() => Icon(Glyphs.Search), "Search"), Slot(() => Stack().Height(4), "Half done"), onClick: () => { }).TestId("search"),
            SettingsExpander(Slot(() => Row(Text("Beta"), Text(() => feature.Value))), () => [Text("Row")], "About it", headerContent: Text("Off")).TestId("beta")), new Size(500, 400));
        AccessibleElement Element(string id) => ui.Accessibility.DescendantsAndSelf().Single(e => e.TestId == id);
        Assert.AreEqual("Account Beta", Element("account").Name);
        StringAssert.Contains(Element("account").Description, "Signed in.");
        Assert.AreEqual("Search", Element("search").Name);
        Assert.AreEqual("Half done", Element("search").Description);
        Assert.AreEqual("Beta features", Element("beta").Name, "the header's text alone");
        feature.Value = "tests";
        ui.RunUntilIdle();
        Assert.AreEqual("Beta tests", Element("beta").Name);
        Assert.IsTrue(picture.IsMounted);
        ui.Click(link);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void OnlyAClickableSettingsCardsDescriptionShowsThePointer()
    {
        SettingsCardNode still = null!, clickable = null!;
        using var ui = Harness.Open(() => Column(still = SettingsCard("Still", "About it"), clickable = SettingsCard("Clickable", "About that", onClick: () => { }))
            .Width(500).Theme(ThemeVariant.HighContrast), 500, 300);
        Color Shown(Node card) => Find<ColumnLayout>(card, s => s.Children.Length == 1 && s.Children[0] is TextNode).StyleData.Current.Foreground;
        Color rest = Shown(still);
        Assert.AreEqual(rest, Shown(clickable));
        Hover(ui, still);
        Assert.AreEqual(rest, Shown(still));
        Hover(ui, clickable);
        Assert.AreNotEqual(rest, Shown(clickable));
    }
}
