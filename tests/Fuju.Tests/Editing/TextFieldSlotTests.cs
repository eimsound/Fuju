using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>What a text box shows around its text: content beside it, the header, the help text and the validation message.</summary>
[TestClass]
public sealed class TextFieldSlotTests
{
    private const float Advance = 7;
    private const float Gap = 4;

    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count && ui.Window.Frame(); i++)
        {
        }
    }

    private static AccessibleElement Element(Harness ui, Node node)
    {
        foreach (AccessibleElement e in ui.Host.ReadAccessibility()!.DescendantsAndSelf())
        {
            if (e.Node == node)
                return e;
        }

        throw new AssertFailedException("The node is not in the accessibility tree.");
    }

    private static Rect Caret(TextEditorNode field) => ((global::Fuju.Input.ITextInputTarget)field).CaretBounds;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ContentSitsBesideTheTextOnItsLine(bool rtl)
    {
        TextEditorNode plain = null!, field = null!;
        TextNode unit = null!;
        using Harness ui = Harness.Open(() => Column(
            plain = TextField("12").Width(200),
            field = TextField("12").StartContent("$$").EndContent(Slot(() => unit = Text("kg"))).EndButton(Glyphs.Search, "Search", () => { }).Width(200))
            .Direction(rtl ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight).AlignItems(Align.Start), 400, 300);
        plain.Select(0, 0);
        field.Select(0, 0);
        ui.Settle();

        TextNode sign = ui.All<TextNode>().Single(t => t.Content == "$$");
        Rect box = field.BoundsInWindow, before = sign.BoundsInWindow, after = unit.BoundsInWindow, button = field.EndButtonAt(0).BoundsInWindow;
        float start(Rect r) => rtl ? box.Right - r.Right : r.X - box.X;
        float end(Rect r) => rtl ? r.X - box.X : box.Right - r.Right;
        Edges padding = field.ResolvedPadding;
        Assert.AreEqual(rtl ? padding.Right : padding.Left, start(before), 0.01f, "at the padding");
        Assert.AreEqual(end(button) + button.Width + AppTheme.Design.TextFields.InnerButtonGap, end(after), 0.01f, "inside the button");
        Assert.AreEqual(plain.BoundsInWindow.Height, box.Height, "a text makes the box no taller");
        if (!rtl)
        {
            Assert.AreEqual(Caret(plain).X + (2 * Advance) + Gap, Caret(field).X, 0.01f, "the text starts after it");
            Assert.AreEqual(box.Width - end(after) - after.Width - Gap, field.ViewportLeft(padding, rtl) + field.View.Children[0].Size.Width, 0.01f, "and ends before the unit");
        }

        float baseline = field.BoundsInWindow.Y + field.FirstLine.Baseline;
        Assert.AreEqual(baseline, before.Y + sign.FirstLine.Baseline, 0.5f, "on the text's line");
        Assert.AreEqual(baseline, after.Y + unit.FirstLine.Baseline, 0.5f);
    }

    [TestMethod]
    public void ContentTakesNoRoomWhileEmptyAndTheFieldGrowsWithATallOne()
    {
        var busy = new Signal<bool>(false);
        TextEditorNode plain = null!, field = null!, tall = null!;
        using Harness ui = Harness.Open(() => Column(
            plain = TextField("12").Width(200),
            field = TextField("12").StartContent(Slot(() => Show(() => busy.Value, () => Stack().Width(16).Height(16)))).Width(200),
            tall = TextField("12").EndContent(Slot(() => Stack().Width(16).Height(60))).Width(200)).AlignItems(Align.Start), 400, 300);
        plain.Select(0, 0);
        field.Select(0, 0);
        ui.Settle();
        Assert.AreEqual(Caret(plain).X, Caret(field).X);
        busy.Value = true;
        ui.Settle();
        Assert.AreEqual(Caret(plain).X + 16 + Gap, Caret(field).X);
        Assert.IsGreaterThanOrEqualTo(60f, tall.BoundsInWindow.Height);
        Assert.ThrowsExactly<InvalidOperationException>(() => TextArea("x").StartContent("$"));
        Assert.ThrowsExactly<InvalidOperationException>(() => TextArea("x").EndContent("$"));
    }

    [TestMethod]
    public void APressOnContentIsTheFieldsUnlessSomethingInItTakesIt()
    {
        int sent = 0, asked = 0;
        TextEditorNode field = null!;
        Node send = null!, help = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("hello world")
            .Header(Slot(() => Row(Text("To"), help = Text("?").Clickable(() => asked++)).Gap(4), "To"))
            .StartContent("@").EndContent(Slot(() => send = Text("Send").Clickable(() => sent++))).Width(240)), 400, 300);
        field.Select(0, 5);
        ui.Window.Click(UITest.CenterOf(send));
        ui.Window.Click(UITest.CenterOf(help));
        Frames(ui);
        Assert.AreEqual((1, 1), (sent, asked));
        Assert.AreEqual((0, 5), field.Selection, "the selection stays");

        ui.Window.Down(UITest.CenterOf(send), PointerButton.Secondary);
        ui.Window.Up(UITest.CenterOf(send), PointerButton.Secondary);
        Frames(ui);
        Assert.IsFalse(MenuBehaviour.Of(field)?.IsOpen ?? false, "nor does it open the edit menu");

        ui.Window.Click(UITest.CenterOf(ui.All<TextNode>().Single(t => t.Content == "@")));
        Frames(ui);
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual((0, 0), field.Selection, "a press on the sign puts the caret at the start");
    }

    [TestMethod]
    public void AnEndButtonsIconFollowsStateOrIsAnyContent()
    {
        var copied = new Signal<bool>(false);
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("x")
            .EndButton(Slot(() => copied.Value ? Glyphs.ValidationSuccess : Glyphs.Search), "Copy", () => copied.Value = true)
            .EndButton(Slot(() => Text("A")), "Match case", () => { })));
        IconNode icon = Find<IconNode>(field.EndButtonAt(0));
        Assert.AreSame(Glyphs.Search, icon.IconPath);
        Assert.AreEqual(12, icon.Size.Width);
        ui.Window.Click(UITest.CenterOf(field.EndButtonAt(0)));
        Frames(ui);
        Assert.AreSame(Glyphs.ValidationSuccess, icon.IconPath);
        Assert.AreEqual("A", Find<TextNode>(field.EndButtonAt(1)).Content);
    }

    [TestMethod]
    public void AHeaderAndHelpTextOfAnyContentNameAndDescribeTheField()
    {
        var label = new Signal<string>("Email, required");
        TextEditorNode field = null!, unnamed = null!, tracked = null!;
        using Harness ui = Harness.Open(() => Column(
            field = TextField("x")
                .Header(Slot(() => Row(Text("Email"), Text("*")).Gap(4), () => label.Value))
                .HelpText(Slot(() => Row(Text("Forgot it?"), Button("Reset", () => { })), "Forgot it? Reset")),
            unnamed = TextField("x").Header(Slot(() => Column(Text("Name")))).HelpText(Slot(() => Column(Text("As on your passport")))),
            tracked = TextField("x").Header(Slot(() => label.Value))), 400, 400);

        Assert.IsGreaterThan(0f, field.FrameBounds.Y, "above the frame");
        Assert.IsGreaterThan(field.FrameBounds.Bottom, field.Size.Height, "below it");
        Assert.AreEqual("Email, required", field.HeaderText);
        Assert.AreEqual(("Email, required", "Forgot it? Reset"), (Element(ui, field).Name, Element(ui, field).Description));
        Assert.AreEqual(("Name", "As on your passport"), (Element(ui, unnamed).Name, Element(ui, unnamed).Description), "by the text inside");
        Assert.AreEqual("Email, required", Element(ui, tracked).Name);

        label.Value = "E-Mail, Pflicht";
        ui.Settle();
        Assert.AreEqual("E-Mail, Pflicht", Element(ui, field).Name);
        Assert.AreEqual("E-Mail, Pflicht", tracked.HeaderText);

        // An empty text takes no room, and a text takes the content's place.
        label.Value = "";
        ui.Settle();
        Assert.AreEqual(0f, tracked.FrameBounds.Y);
        unnamed.HeaderText = "Full name";
        ui.Settle();
        Assert.AreEqual("Full name", Element(ui, unnamed).Name);
        Assert.IsFalse(ui.All<TextNode>().Any(t => t.Content == "Name"));
    }

    [TestMethod]
    public void AValidationMessageIsAnyContentWithAnIconOfItsOwn()
    {
        var state = new Signal<int>(0);
        var name = new Signal<string>("Ada");
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("x").HelpText("Your login").Validation(() => state.Value switch
        {
            0 => Validation.Error(Slot(() => Row(Text(() => name.Value + " is taken."), Button("Sign in", () => { })))),
            1 => Validation.Success("Free", Glyphs.Search),
            2 => Validation.Error("Too short"),
            _ => Validation.None,
        })), 400, 300);
        RowLayout row = field.ValidationRow!;
        Assert.AreEqual("Ada is taken.", Find<TextNode>(row).Content);
        Assert.AreSame(Glyphs.ValidationError, Find<IconNode>(row).IconPath);
        Assert.AreEqual("Ada is taken. Your login", Element(ui, field).Description);
        Assert.IsTrue(Element(ui, field).IsInvalid);
        Assert.AreEqual(1, name.SubscriptionCount);

        state.Value = 1;
        ui.Settle();
        Assert.AreSame(Glyphs.Search, Find<IconNode>(row).IconPath);
        Assert.AreEqual("Free", Find<TextNode>(row).Content);
        Assert.AreEqual("Free\nYour login", Element(ui, field).Description);
        Assert.AreEqual(0, name.SubscriptionCount, "the content before is gone with its bindings");

        state.Value = 2;
        ui.Settle();
        Assert.AreEqual("Too short", Find<TextNode>(row).Content);
        Assert.AreSame(Glyphs.ValidationError, Find<IconNode>(row).IconPath);
        state.Value = 3;
        ui.Settle();
        Assert.IsFalse(row.IsVisible);
        Assert.AreEqual(Validation.Error("a"), Validation.Error("a"));
        Assert.AreNotEqual(Validation.Error("a"), Validation.Warning("a"));
    }

    [TestMethod]
    public void AValidationMessageStandsBelowAnyControl()
    {
        var chosen = new Signal<bool>(false);
        RowLayout message = null!;
        StackLayout picker = null!;
        using Harness ui = Harness.Open(() =>
        {
            message = ValidationMessage(() => chosen.Value ? Validation.None : Validation.Error("Choose a colour"));
            return Column(Column(picker = Button("Colour", () => { }).DescribedBy(message), message)).AlignItems(Align.Start);
        });
        Assert.IsTrue(message.IsVisible);
        Assert.AreEqual("Choose a colour", Find<TextNode>(message).Content);
        chosen.Value = true;
        ui.Settle();
        Assert.IsFalse(message.IsVisible);
        Assert.AreEqual(picker.Parent!.Size.Height, picker.Size.Height, "it takes no room");
    }

    [TestMethod]
    public void AFocusedFieldMadeReadOnlyLosesItsClearButtonAndIsReadAsReadOnly()
    {
        var locked = new Signal<bool>(false);
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("hello").ReadOnly(() => locked.Value)));
        ui.Window.Click(field);
        Frames(ui);
        Assert.IsTrue(field.Button!.IsVisible);
        Assert.IsFalse(Element(ui, field).IsReadOnly);

        locked.Value = true;
        Frames(ui);
        Assert.IsTrue(Element(ui, field).IsReadOnly);
        Assert.IsFalse(field.Button.IsVisible, "there is nothing it could clear");
        locked.Value = false;
        Frames(ui);
        Assert.IsTrue(field.Button.IsVisible);
        Assert.IsFalse(Element(ui, field).IsReadOnly);
    }

    [TestMethod]
    public void ATextAreaMadeReadOnlyIsReadAsReadOnly()
    {
        var locked = new Signal<bool>(false);
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea("hello").ReadOnly(() => locked.Value)));
        Assert.IsFalse(Element(ui, area).IsReadOnly);
        locked.Value = true;
        Frames(ui);
        Assert.IsTrue(Element(ui, area).IsReadOnly);
    }
}
