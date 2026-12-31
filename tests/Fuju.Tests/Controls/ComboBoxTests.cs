using Fuju.Fluent;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The drop-down selection: binding, the list over the selected item, keyboard, type-ahead.</summary>
[TestClass]
public sealed class ComboBoxTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly string[] Fruit = ["Apple", "Banana", "Cherry", "Date", "Elderberry"];

    private static Harness Open(Signal<string?> selected, out ComboBoxNode<string, string> box, string? placeholder = "Pick a fruit")
    {
        ComboBoxNode<string, string> made = null!;
        Harness ui = Harness.Open(() => Column(Spacer().Height(200), made = ComboBox(() => selected.Value, v => selected.Value = v, Fruit, placeholder).Width(200)), 400, 500);
        box = made;
        return ui;
    }

    [TestMethod]
    public void TheListOpensOverTheBoxWithTheSelectedItemOnItAndAtLeastItsWidth()
    {
        var selected = new Signal<string?>("Cherry");
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        ui.Window.Click(box);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        Assert.IsGreaterThanOrEqualTo(200f, popup.Placement.Bounds.Width, "at least as wide as the box");
        Node row = box.ItemRows[2];
        Point rowCentre = UITest.CenterOf(row); // In the popup's coordinates.
        float inOwner = popup.Placement.Bounds.Y + rowCentre.Y - popup.Request.Margin;
        float boxCentre = 200 + (box.Size.Height / 2);
        Assert.AreEqual(boxCentre, inOwner, 1.5f, "the selected item's middle on the box's middle");
        Assert.AreEqual(row, ui.Host.OpenPopupHosts[0].FocusedNode, "the selected item has focus");
    }

    [TestMethod]
    public void TheListGrowsFromTheBoxWithItsMaterialAndShrinksBackWhileItsRowsCanBePressedAtOnce()
    {
        var selected = new Signal<string?>("Cherry");
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(200), box = ComboBox(() => selected.Value, v => selected.Value = v, Fruit).Width(200)),
            400, 500, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Window.Click(box);
        ui.Platform.DrainPosted();
        ui.Window.Frame();
        TestPopup popup = ui.Window.Popups[^1];
        popup.Frame();
        Rect first = popup.Material.Bounds;
        Assert.AreEqual(1f, popup.Material.Opacity, "opaque at once");
        float whole = popup.Placement.Bounds.Height, middle = 200 + (box.Size.Height / 2) - popup.Placement.Bounds.Y + popup.Request.Margin;
        Assert.AreEqual(middle, first.Y + (first.Height / 2), 1f, "around the box");
        Assert.AreEqual(whole / 2, first.Height, whole / 5, "from about half of its height");
        popup.Frame();
        popup.Frame();
        Assert.IsGreaterThan(first.Height, popup.Material.Bounds.Height, "it grows");
        Node last = box.ItemRows[4];
        popup.Click(UITest.CenterOf(last));
        Assert.AreEqual("Elderberry", selected.Value, "a row that is not painted yet is in place");

        ui.Pump();
        box.Open();
        ui.Pump();
        popup = ui.Window.Popups[^1];
        Assert.AreEqual(popup.Placement.Bounds.Height - 2, popup.Material.Bounds.Height, 0.01f, "then it is whole, inside its border");
        box.Close();
        ui.Platform.DrainPosted();
        ui.Window.Frame();
        for (int i = 0; i < 4; i++)
            popup.Frame();
        Assert.IsLessThan(popup.Placement.Bounds.Height - 2, popup.Material.Bounds.Height, "closing, it shrinks");
        ui.Pump();
        Assert.IsEmpty(ui.Host.OpenPopupHosts);
    }

    [TestMethod]
    public void TheKeyboardChangesTheSelectionClosedAndMovesFocusOpen()
    {
        var selected = new Signal<string?>("Banana");
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Cherry", selected.Value, "closed, Down selects the next");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Assert.AreEqual("Elderberry", selected.Value);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Elderberry", selected.Value, "no wrap");
        Assert.IsEmpty(ui.Window.Popups);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.Alt);
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        WindowHost list = ui.Host.OpenPopupHosts[0];
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        Assert.AreEqual(box.ItemRows[0], list.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Elderberry", selected.Value, "moving focus does not select");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Banana", selected.Value);
        Assert.IsEmpty(ui.Window.Popups);

        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);
        Assert.AreEqual("Banana", selected.Value, "Escape changes nothing");
        Assert.AreEqual(box, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void TypeAheadSelectsTheNextMatch()
    {
        var selected = new Signal<string?>(null);
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        box.Focus();
        ui.Window.Press(Key.FromCodePoint('c'));
        Assert.AreEqual("Cherry", selected.Value);
    }

    private static Harness OpenLong(Signal<string?> selected, Func<IEnumerable<string>> items, out ComboBoxNode<string, string> box, float height = 700)
    {
        ComboBoxNode<string, string> made = null!;
        Harness ui = Harness.Open(() => Column(made = ComboBox(() => selected.Value, v => selected.Value = v, items, s => s, s => s).Width(200)), 400, height);
        box = made;
        box.Focus();
        return ui;
    }

    [TestMethod]
    public void ALongListBuildsOnlyTheRowsInViewAndTheKeyboardReachesTheRest()
    {
        string[] names = [.. Enumerable.Range(0, 2000).Select(i => "Item " + i), "Zebra"];
        var selected = new Signal<string?>("Item 900");
        using Harness ui = OpenLong(selected, () => names, out ComboBoxNode<string, string> box);
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        Assert.IsLessThan(40, box.ItemRows.Length);
        Assert.AreEqual("Item 900", TextIn(list.FocusedNode), "opens on the selected item");
        Assert.AreEqual(ComboBoxStyles.MaxDropDownHeight, ui.Window.Popups[0].Placement.Bounds.Height);

        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown)); // Before a frame has built the first rows.
        ui.Pump();
        Assert.AreEqual("Item 1", TextIn(list.FocusedNode));
        ui.Window.Press(Key.FromCodePoint('z'));
        ui.Pump();
        Assert.AreEqual("Zebra", TextIn(list.FocusedNode));
        Assert.AreEqual("Zebra", selected.Value);
        Assert.IsLessThan(40, box.ItemRows.Length);
        ui.Window.Press(Key.FromNamed(NamedKey.PageUp));
        ui.Pump();
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Item 1986", selected.Value);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void AListTheScreenCutsShortStillShowsTheItemWithFocus()
    {
        string[] names = [.. Enumerable.Range(0, 100).Select(i => "Item " + i)];
        var selected = new Signal<string?>("Item 60");
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = ComboBox(() => selected.Value, v => selected.Value = v, names).Width(200)), 400, 200,
            configure: p => p.Screens.Add(new TestScreen(new Rect(0, 0, 800, 400), new Rect(0, 0, 800, 400), 1)));
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        float height = ui.Window.Popups[0].Placement.Bounds.Height;
        Assert.IsLessThan(ComboBoxStyles.MaxDropDownHeight, height);
        AssertInView("Item 60");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Pump();
        AssertInView("Item 99");
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Pump();
        AssertInView("Item 0");

        void AssertInView(string text)
        {
            Assert.AreEqual(text, TextIn(list.FocusedNode));
            Rect row = list.FocusedNode!.BoundsInWindow;
            float margin = ui.Window.Popups[0].Request.Margin;
            Assert.IsTrue(row.Y >= margin && row.Bottom <= margin + height, text + " at " + row.Y + " to " + row.Bottom);
        }
    }

    [TestMethod]
    public void TheListWidensForAWiderRowThatScrollsIntoView()
    {
        string[] names = [.. Enumerable.Range(0, 100).Select(i => "Item " + i), new string('w', 60)];
        var selected = new Signal<string?>("Item 0");
        using Harness ui = OpenLong(selected, () => names, out ComboBoxNode<string, string> box);
        box.Open();
        ui.Pump();
        Assert.AreEqual(200, ui.Window.Popups[0].Placement.Bounds.Width);
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Pump();
        float wide = ui.Window.Popups[0].Placement.Bounds.Width;
        Assert.IsGreaterThan(300, wide);
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Pump();
        Assert.AreEqual(wide, ui.Window.Popups[0].Placement.Bounds.Width, "and stays as wide while it is open");
    }

    [TestMethod]
    public void AnOpenListFollowsItsItems()
    {
        var items = new Signal<string[]>([]);
        var selected = new Signal<string?>(null);
        using Harness ui = OpenLong(selected, () => items.Value, out ComboBoxNode<string, string> box);
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        float empty = ui.Window.Popups[0].Placement.Bounds.Height;
        items.Value = ["One", "Two", "Three"];
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(empty + (3 * ComboBoxStyles.ItemStride), ui.Window.Popups[0].Placement.Bounds.Height, "the popup grows");
        Assert.AreEqual("One", TextIn(list.FocusedNode));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Node? two = list.FocusedNode;
        items.Value = ["Zero", "One", "Two"];
        ui.Pump();
        Assert.AreSame(two, list.FocusedNode, "the row of an item that stays is kept, with its focus");
        items.Value = ["Zero", "One"];
        ui.Pump();
        Assert.AreEqual("One", TextIn(list.FocusedNode), "its neighbour's when it goes");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("One", selected.Value);
    }

    [TestMethod]
    public void TheListIsAsTallAsAskedAndLooksAsTheDesignsPopupsDo()
    {
        Fuju.Theming.Design previous = AppTheme.Design;
        AppTheme.Design = new ChequeredDesign();
        try
        {
            var selected = new Signal<string?>(null);
            using Harness ui = OpenLong(selected, () => Fruit, out ComboBoxNode<string, string> box);
            box.MaxDropDownHeight = 100;
            box.Open();
            ui.Pump();
            Assert.AreEqual(100, ui.Window.Popups[0].Placement.Bounds.Height);
            Assert.AreEqual(3, ui.Window.Popups[0].Request.Margin);
            Assert.AreEqual(new CornerRadii(13), ui.Host.OpenPopupHosts[0].Root!.CornerRadii);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.MaxDropDownHeight = float.PositiveInfinity);
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    private sealed class ChequeredDesign : FluentDesign
    {
        public override PopupPresenter Popups { get; } = new Look();

        private sealed class Look : FluentPopupPresenter
        {
            public override float ShadowMargin => 3;

            public override Style Surface { get; } = new Style().CornerRadius(13);
        }
    }

    private static string? TextIn(Node? node)
    {
        if (node is TextNode text)
            return text.Content;
        foreach (Node child in node is null ? default : node.Children)
        {
            if (TextIn(child) is { } found)
                return found;
        }

        return null;
    }

    private sealed class Plan(string name, bool isAvailable = true)
    {
        public string Name { get; } = name;

        public Signal<bool> IsAvailable { get; } = new(isAvailable);
    }

    private static Harness OpenPlans(Signal<Plan?> selected, Plan[] plans, Action<ComboBoxNode<Plan, string>> with, out ComboBoxNode<Plan, string> box, ContentSlot? placeholder = null)
    {
        ComboBoxNode<Plan, string> made = null!;
        Harness ui = Harness.Open(() =>
        {
            made = ComboBox(() => selected.Value, v => selected.Value = v, () => plans, p => p.Name, p => p.Name, placeholder).Width(200);
            with(made);
            return Column(made);
        }, 400, 700);
        box = made;
        return ui;
    }

    private static List<string> Texts(Node node)
    {
        var texts = new List<string>();
        void Walk(Node n)
        {
            if (n is TextNode text)
                texts.Add(text.Content);
            foreach (Node child in n.Children)
                Walk(child);
        }

        Walk(node);
        return texts;
    }

    [TestMethod]
    public void AnItemTemplateShowsInTheRowsAndTheBoxUnlessTheBoxHasItsOwn()
    {
        Plan[] plans = [new("Free"), new("Team")];
        var selected = new Signal<Plan?>(null);
        int made = 0;
        using Harness ui = OpenPlans(selected, plans, b => b.ItemTemplate(p =>
        {
            made++;
            return Column(Text(p.Name), Text(p.Name + " details")).Height(60);
        }), out ComboBoxNode<Plan, string> box, "Pick a plan");
        Assert.AreSequenceEqual(["Pick a plan"], Texts(box));
        selected.Value = plans[1];
        ui.Pump();
        Assert.AreSequenceEqual(["Team", "Team details"], Texts(box));
        Assert.AreEqual(1, made);
        box.Open();
        ui.Pump();
        Assert.AreEqual(2, box.ItemRows.Length);
        Assert.AreSequenceEqual(["Free", "Free details"], Texts(box.ItemRows[0]));
        Assert.AreEqual(72f, box.ItemRows[0].Size.Height, "the content's height and the item's padding");
        box.Close();
        ui.Pump();

        box.SelectionTemplate(p => Text("Plan: " + p.Name));
        ui.Pump();
        Assert.AreSequenceEqual(["Plan: Team"], Texts(box));
        Assert.AreEqual("Team", box.SelectedText, "what accessibility reports");
    }

    [TestMethod]
    public void ThePlaceholderFollowsStateOrIsAnyContent()
    {
        var word = new Signal<string>("Pick");
        var selected = new Signal<Plan?>(null);
        Plan[] plans = [new("Free")];
        using (Harness ui = OpenPlans(selected, plans, _ => { }, out ComboBoxNode<Plan, string> box, Slot(() => word.Value)))
        {
            word.Value = "Choose";
            ui.Pump();
            Assert.AreSequenceEqual(["Choose"], Texts(box));
            Assert.AreEqual("Choose", box.PlaceholderText);
        }

        using (Harness ui = OpenPlans(selected, plans, _ => { }, out ComboBoxNode<Plan, string> box, Slot(() => Row(Text("No"), Text("plan")), "No plan")))
        {
            Assert.AreSequenceEqual(["No", "plan"], Texts(box));
            Assert.AreEqual("No plan", box.PlaceholderText);
            selected.Value = plans[0];
            ui.Pump();
            Assert.AreSequenceEqual(["Free"], Texts(box));
        }
    }

    [TestMethod]
    public void AnItemDisabledThroughItsContainerIsPassedOverOpenAndClosed()
    {
        Plan[] plans = [new("Free", false), new("Plus"), new("Pro", false), new("Team"), new("Vast", false)];
        var selected = new Signal<Plan?>(plans[1]);
        using Harness ui = OpenPlans(selected, plans, b => b.ItemContainer((p, row) => row.TestId(p.Name).Enabled(() => p.IsAvailable.Value)), out ComboBoxNode<Plan, string> box);
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Team", selected.Value!.Name, "closed, Down passes over the disabled one");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Assert.AreEqual("Team", selected.Value!.Name);
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        Assert.AreEqual("Plus", selected.Value!.Name);
        ui.Window.Press(Key.FromCodePoint('v'));
        Assert.AreEqual("Plus", selected.Value!.Name, "type-ahead does not take a disabled one");

        box.Open();
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        Assert.IsFalse(box.ItemRows[2].IsEnabled);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(box.ItemRows[3], list.FocusedNode);
        plans[2].IsAvailable.Value = true;
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.AreEqual(box.ItemRows[2], list.FocusedNode, "one that becomes available");
        ui.Window.Popups[0].Click(UITest.CenterOf(box.ItemRows[4]));
        ui.Pump();
        Assert.IsTrue(box.IsDropDownOpen, "a click on a disabled one does nothing");
        Assert.AreEqual("Plus", selected.Value!.Name);
    }

    [TestMethod]
    public void TypeAheadPassesOverDisabledItemsAndTheSpaceBeforeAText()
    {
        var selected = new Signal<string?>(null);
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = ComboBox(() => selected.Value, v => selected.Value = v, ["Cedar", "  Cherry"])
            .ItemContainer((name, row) => row.Enabled(name != "Cedar"))), 400, 300);
        box.Focus();
        ui.Window.Press(Key.FromCodePoint('c'));
        Assert.AreEqual("  Cherry", selected.Value);
    }

    [TestMethod]
    public void AValidationMessageSitsBelowTheFrameAndLeavesTheListWhereItOpens()
    {
        var selected = new Signal<string?>(null);
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(
            Spacer().Height(200),
            box = ComboBox(() => selected.Value, v => selected.Value = v, Fruit).Width(200)
                .Validation(() => selected.Value is null ? Validation.Error("Choose a fruit") : Validation.None)), 400, 500);
        Color Border() => box.PeekStyle().Border.Main;
        Color error = ui.Host.Theme.Get(FluentColors.SystemFillColorCritical);
        RowLayout message = box.ValidationRow!;
        float frame = box.FrameBounds.Height;
        Assert.AreEqual(32f, frame, "the box keeps its height");
        Assert.AreEqual(frame + AppTheme.Design.TextFields.ValidationGap, message.Position.Y);
        Assert.AreEqual(message.Position.Y + message.Size.Height, box.Size.Height);
        Assert.AreEqual(error, Border());
        AccessibleElement element = ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Node == box);
        Assert.IsTrue(element.IsInvalid);
        Assert.AreEqual("Choose a fruit", element.Description);

        ui.Window.Click(message);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups, "the message is not part of the box");
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        float inOwner = ui.Window.Popups[0].Placement.Bounds.Y + UITest.CenterOf(box.ItemRows[0]).Y - ui.Window.Popups[0].Request.Margin;
        Assert.AreEqual(200 + (frame / 2), inOwner, 1.5f, "the first item lies on the box, not on the message");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.IsFalse(message.IsVisible);
        Assert.AreEqual(frame, box.Size.Height);
        Assert.AreNotEqual(error, Border(), "the box's own border comes back");
        ui.Window.Click(box);
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreSame(box.Children[0], box.Popup.Options.Anchor, "a list that opens below hugs the frame, not the message");
    }
}
