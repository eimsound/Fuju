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

    [TestMethod]
    public void ThePasswordBoxMasksAndRefusesToCopy()
    {
        using var ui = UITest.Mount(() => new SignIn());
        var password = ui.FindAll<TextEditorNode>()[1];
        ui.Platform.TestClipboard.Text = "before";

        ui.Type(password, "secret");
        ui.PressShortcut(Key.FromCodePoint('a'));
        ui.PressShortcut(Key.FromCodePoint('c'));

        Assert.IsTrue(password.IsPassword);
        Assert.AreEqual("secret", ui.Find<SignIn>().Password);
        Assert.AreEqual("before", ui.Platform.TestClipboard.Text);
    }

    [TestMethod]
    public void TheTextAreaInsertsLineBreaksOnEnter()
    {
        using var ui = UITest.Mount(() => new SignIn());
        var notes = ui.FindAll<TextEditorNode>()[2];

        ui.Type(notes, "one");
        ui.Press(Key.Enter);
        ui.Type("two");

        Assert.AreEqual("one\ntwo", ui.Find<SignIn>().Notes);
    }

    [TestMethod]
    public void MaxLengthAndReadOnly()
    {
        using var ui = UITest.Mount(() => new Options());
        var code = ui.FindByTestId<TextEditorNode>("code");

        ui.Type(code, "12345678");
        Assert.AreEqual("123456", ui.Find<Options>().Code);

        ui.Click(ui.FindByText("Locked"));
        Assert.IsTrue(code.IsReadOnly);
        ui.Type(code, "x");
        Assert.AreEqual("123456", ui.Find<Options>().Code);
    }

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
    public void TheErrorShowsAndTheButtonEnablesWithTheValue()
    {
        using var ui = UITest.Mount(() => new Email());

        var email = (TextEditorNode)ui.FindByTestId("email");
        ui.Type(email, "ada");
        Assert.AreEqual(Validation.Error("Enter an address with an @."), email.ValidationStatus);
        Assert.IsFalse(ui.FindByTestId("subscribe").IsEnabled);

        ui.Type("@example.org");
        Assert.AreEqual(Validation.None, email.ValidationStatus);
        Assert.IsTrue(ui.FindByTestId("subscribe").IsEnabled);
    }

    [TestMethod]
    public void AFilteringSetterTakesTheRejectedCharacterOffTheScreen()
    {
        using var ui = UITest.Mount(() => new Quantity());
        var digits = (TextEditorNode)ui.FindByTestId("digits");
        ui.Type(digits, "1a2");
        Assert.AreEqual("12", digits.Text);
    }

    [TestMethod]
    public void TheSearchButtonAndEnterBothSearch()
    {
        Search search = null!;
        using var ui = UITest.Mount(() => search = new Search());
        var field = (TextEditorNode)ui.FindByTestId("search");
        ui.Type(field, "fuju");
        ui.Press(NamedKey.Enter);
        Assert.AreEqual(1, search.Searches);
        ui.PerformAccessibilityAction(ui.FindAccessible(Fuju.Accessibility.SemanticRole.Button, "Search"), Fuju.Accessibility.SemanticAction.Click);
        Assert.AreEqual(2, search.Searches, "the button is named and clicks");
    }
}
