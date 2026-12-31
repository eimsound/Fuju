using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>Pastes on their way to the application's handlers (<see cref="InputModifiers.OnPaste{T}"/>) and to the text box.</summary>
[TestClass]
public sealed class PasteTests
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47];

    [TestMethod]
    public void APageHearsOfEveryWayToPasteIntoItsTextBoxesAndCanTakeIt()
    {
        var taken = new List<Node>();
        bool takes = true;
        TextEditorNode name = null!, notes = null!;
        using var ui = UITest.Mount(() => Column(
                name = TextField("a"),
                notes = TextArea("b"),
                TextArea("c").OnPaste(_ => Assert.Fail("not in this box")))
            .OnPaste(e =>
            {
                taken.Add(e.Target);
                e.Handled = takes;
            }));
        ui.Platform.TestClipboard.Text = "!";

        ui.Focus(name);
        ui.PressShortcut(Key.FromCodePoint('v'));
        ui.Focus(notes);
        notes.Select(1, 1);
        ui.Window.Events.OnTextCommand(TextCommand.Paste, extendSelection: false); // The system's Edit menu.
        Assert.IsTrue(notes.Paste());
        CollectionAssert.AreEqual(new Node[] { name, notes, notes }, taken);
        Assert.AreEqual(("a", "b"), (name.Text, notes.Text));

        takes = false;
        ui.PressShortcut(Key.FromCodePoint('v'));
        Assert.AreEqual("b!", notes.Text, "a paste no handler takes is the text box's, once");
        Assert.HasCount(4, taken);
    }

    [TestMethod]
    public void AHandlerThatWaitedForTheClipboardCanGiveThePasteBack()
    {
        PasteEventArgs? paste = null;
        TextEditorNode box = null!;
        using var ui = UITest.Mount(() => box = TextArea("").OnPaste(e =>
        {
            paste = e;
            e.Handled = true;
        }));
        ui.Platform.TestClipboard.Text = "text";
        ui.Focus(box);
        box.Paste();
        Assert.AreEqual("", box.Text);
        Assert.IsTrue(paste!.Continue());
        Assert.AreEqual("text", box.Text);
        Assert.IsFalse(paste.Continue(), "only once");
        Assert.AreEqual("text", box.Text);
    }

    [TestMethod]
    public void ABoxThatTakesImagesOffersPasteForOneAndHearsOfNothingElse()
    {
        int images = 0;
        TextEditorNode plain = null!, message = null!;
        using var ui = UITest.Mount(() => Column(
            plain = TextArea(""),
            message = TextArea("").OnPaste(e =>
            {
                images++;
                e.Handled = true;
            }, PasteKinds.Image)));
        ui.Platform.TestClipboard.Image = s_png;
        Assert.IsFalse(plain.CanPaste);
        Assert.IsTrue(message.CanPaste);
        ui.Focus(plain);
        Assert.IsFalse(ui.Window.Events.MayPaste);
        ui.Focus(message);
        Assert.IsTrue(ui.Window.Events.MayPaste);
        message.Paste();
        Assert.AreEqual(1, images);

        ui.Platform.TestClipboard.Text = "text";
        message.Paste();
        Assert.AreEqual(1, images);
        Assert.AreEqual("text", message.Text);
    }

    [TestMethod]
    public void AFocusedNodeWithoutTextHearsOfThePasteKeyOnceAndOfTheMenu()
    {
        int pastes = 0, keys = 0;
        Node canvas = null!;
        using var ui = UITest.Mount(() => Column(canvas = Stack().Width(50).Height(50).Focusable().OnPaste(_ => pastes++, PasteKinds.Files | PasteKinds.Text))
            .OnKeyDown(_ => keys++));
        ui.Platform.TestClipboard.Text = "text";
        ui.Focus(canvas);
        Assert.IsTrue(ui.Window.Events.MayPaste);
        ui.PressShortcut(Key.FromCodePoint('v'));
        Assert.AreEqual((1, 1), (pastes, keys), "the application's key handlers come first");
        Assert.IsTrue(ui.Window.Events.OnTextCommand(TextCommand.Paste, extendSelection: false));
        Assert.AreEqual(2, pastes);
    }

    [TestMethod]
    public void ANativeFieldLeavesItsPasteToTheApplicationOnlyWhereItTakesPastes()
    {
        bool takes = true;
        TextEditorNode heard = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true, NativeTextFields = true }, () => Column(
            TextField("a"),
            Column(heard = TextField("b")).OnPaste(e => e.Handled = takes)));
        ui.Platform.TestClipboard.Text = "!";
        TestNativeTextField[] fields = [.. ui.Window.NativeTextFields];
        CollectionAssert.AreEqual(new[] { false, true }, fields.Select(field => field.State.ReportsPaste).ToArray());
        fields[1].Focus();
        fields[1].Select(1, 1);
        fields[1].Paste(ui.Platform.TestClipboard);
        Assert.AreEqual("b", heard.Text);
        takes = false;
        fields[1].Paste(ui.Platform.TestClipboard);
        Assert.AreEqual(("b!", "b!"), (heard.Text, fields[1].Text));
    }
}
