using Fuju;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace ControlsTextInput.Tests;

[TestClass]
public sealed class TextInputTests
{
    // snippet: typing-test
    [TestMethod]
    public void TypingUpdatesTheBoundValue()
    {
        using var ui = UITest.Mount(() => new SignIn());
        var name = ui.FindAll<TextEditorNode>()[0];

        ui.Type(name, "Ada");
        ui.Press(Key.Backspace);
        ui.Type("a");

        Assert.AreEqual("Ada", ui.Find<SignIn>().Name);
        Assert.AreEqual("Hello, Ada", ui.FindByTestId<TextNode>("greeting").Content);
    }
    // endsnippet: typing-test

    // snippet: clipboard-test
    [TestMethod]
    public void PastingSeveralLinesIntoAFieldJoinsThemWithSpaces()
    {
        using var ui = UITest.Mount(() => new SignIn());
        ui.Click(ui.FindAll<TextEditorNode>()[0]);

        ui.Platform.TestClipboard.Text = "Ada\nLovelace\n";
        ui.PressShortcut(Key.FromCodePoint('v'));

        Assert.AreEqual("Ada Lovelace", ui.Find<SignIn>().Name);
    }
    // endsnippet: clipboard-test

    // snippet: undo-test
    [TestMethod]
    public void UndoTakesBackAWordAtATime()
    {
        using var ui = UITest.Mount(() => new SignIn());
        ui.Type(ui.FindAll<TextEditorNode>()[0], "h");
        foreach (char c in "ello world")
            ui.Type(c.ToString()); // one key at a time, as a user types

        ui.PressShortcut(Key.FromCodePoint('z'));
        Assert.AreEqual("hello", ui.Find<SignIn>().Name);

        ui.PressShortcut(Key.FromCodePoint('z'), KeyModifiers.Shift);
        Assert.AreEqual("hello world", ui.Find<SignIn>().Name);
    }
    // endsnippet: undo-test

    // snippet: send-test
    [TestMethod]
    public void EnterSendsAndShiftEnterBreaksTheLine()
    {
        using var ui = UITest.Mount(() => new Chat());
        var chat = ui.Find<Chat>();

        ui.Type(ui.Find<TextEditorNode>(), "first");
        ui.Press(Key.Enter, KeyModifiers.Shift);
        ui.Type("line");
        ui.Press(Key.Enter);

        CollectionAssert.AreEqual(new[] { "first\nline" }, chat.Sent);
        Assert.AreEqual("", chat.Draft);
    }
    // endsnippet: send-test

    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Options()))
        {
            ui.Type(ui.FindByTestId<TextEditorNode>("code"), "12345678");
            Assert.AreEqual("123456", ui.Find<Options>().Code);
        }

        using (var ui = UITest.Mount(() => new Email()))
        {
            ui.Type(ui.FindByTestId("email"), "ada@example.org");
            Assert.IsTrue(ui.FindByTestId("subscribe").IsEnabled);
        }

        using (var ui = UITest.Mount(() => new Quantity()))
        {
            var digits = (TextEditorNode)ui.FindByTestId("digits");
            ui.Type(digits, "1a2");
            Assert.AreEqual("12", digits.Text);
        }

        using (var ui = UITest.Mount(() => new BirthDate()))
        {
            var date = (TextEditorNode)ui.FindByTestId("date");
            ui.Type(date, "12/05/2026");
            Assert.AreEqual("12052026", ui.Find<BirthDate>().Digits, "the slashes typed are dropped");
            ui.Type(date, "9");
            Assert.AreEqual("12052026", date.Text, "a ninth digit is rejected");
        }

        using (var ui = UITest.Mount(() => new Search()))
        {
            ui.Type(ui.FindByTestId("search"), "fuju");
            ui.Press(NamedKey.Enter);
            Assert.AreEqual(1, ui.Find<Search>().Searches);
        }

        using (var ui = UITest.Mount(() => new Message()))
        {
            ui.Type(ui.Find<TextEditorNode>(), "Ask @a");
            ui.Press(NamedKey.ArrowDown);
            ui.Press(NamedKey.Enter);
            Assert.AreEqual("Ask @Alan ", ui.Find<Message>().Draft);
        }

        using (var ui = UITest.Mount(() => new Payment(), new Size(400, 300)))
        {
            ui.Type(ui.FindByTestId("amount"), "12.50");
            Assert.IsNotNull(ui.FindByText("5/9"));
            Assert.AreEqual("Amount, required", ui.FindByTestId<TextEditorNode>("amount").HeaderText);
            ui.Click(ui.FindByTestId<TextEditorNode>("account").EndButtonAt(0));
            Assert.IsTrue(ui.Find<Payment>().Copied);
        }

        using (var ui = UITest.Mount(() => new Terms(), new Size(400, 300)))
        {
            Node message = ui.FindByText("Accept the terms to go on.");
            ui.Click(ui.FindByTestId("terms"));
            Assert.IsFalse(message.Parent!.IsVisible);
        }

        using (var ui = UITest.Mount(() => new Comment(), new Size(400, 300)))
        {
            Node undo = ui.FindByTestId("undo"), cut = ui.FindByTestId("cut");
            Assert.IsFalse(undo.IsEnabled || cut.IsEnabled);
            var box = ui.FindByTestId<TextEditorNode>("comment");
            ui.Type(box, "Hello");
            box.SelectAll();
            ui.RunUntilIdle();
            Assert.IsTrue(undo.IsEnabled && cut.IsEnabled);
            ui.Click(cut);
            Assert.AreEqual("", ui.Find<Comment>().Body);
            ui.Click(undo);
            Assert.AreEqual("Hello", ui.Find<Comment>().Body);
        }
    }
}
