using Fuju.Editing;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>
/// <see cref="KeyEventArgs.InterpretEditingKey"/>: a node that takes text, written outside the core's controls, gets the
/// platform's editing keys as <see cref="TextCommand"/>s, from the convention's table or from the system's key bindings,
/// and a press it does not perform goes on up the tree.
/// </summary>
[TestClass]
public sealed class EditingKeyTests
{
    /// <summary>An editor of the application's own: it interprets every press its handler leaves.</summary>
    private sealed class Editor : Node, ITextInputTarget
    {
        public readonly List<(TextCommand Command, bool Extend)> Commands = [];

        public Editor()
        {
            NodeInput.AddBehaviorKeyDown(this, e => e.InterpretEditingKey());
        }

        public TextInputPurpose Purpose => TextInputPurpose.MultilineText;

        public Rect CaretBounds => new(0, 0, 1, 16);

        public bool OnTextCommand(TextCommand command, bool extendSelection)
        {
            if (command == TextCommand.InsertLineBreak)
                return false; // As a single-line field: Enter is the form's.
            Commands.Add((command, extendSelection));
            return true;
        }

        public void OnTextInput(ReadOnlySpan<char> text)
        {
        }

        public void OnCompositionStart()
        {
        }

        public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
        {
        }

        public void OnCompositionEnd()
        {
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(100, 20));
    }

    private static (UITest Ui, Editor Editor, List<Key> Bubbled) Mount(TestOptions options)
    {
        Editor editor = null!;
        var bubbled = new List<Key>();
        UITest ui = UITest.Mount(() => Column(editor = new Editor()).OnKeyDown(e => bubbled.Add(e.Key)), options);
        ui.Focus(editor);
        return (ui, editor, bubbled);
    }

    [TestMethod]
    public void TheConventionsTableSendsItsCommandsToTheNodeThatTakesText()
    {
        (UITest ui, Editor editor, List<Key> bubbled) = Mount(new TestOptions());
        using (ui)
        {
            Assert.AreEqual(TextEditingConvention.Windows, ui.Host.EditingConvention);
            Assert.IsTrue(ui.Press(Key.ArrowRight, KeyModifiers.Control));
            Assert.IsTrue(ui.Press(Key.Home, KeyModifiers.Shift));
            CollectionAssert.AreEqual(new[] { (TextCommand.MoveWordRight, false), (TextCommand.MoveLineStart, true) }, editor.Commands);

            // A command the node does not perform, and a key with none, go on up the tree.
            Assert.IsFalse(ui.Press(Key.Enter));
            Assert.IsFalse(ui.Press(Key.Escape));
            CollectionAssert.AreEqual(new[] { Key.Enter, Key.Escape }, bubbled);
        }
    }

    [TestMethod]
    public void WhereTheSystemInterpretsKeysItsBindingsDecideAndTheEditMenuKeysComeFromTheTable()
    {
        (UITest ui, Editor editor, List<Key> bubbled) = Mount(new TestOptions { PrimaryModifier = KeyModifiers.Meta, InterpretsKeys = true });
        using (ui)
        {
            Assert.AreEqual(TextEditingConvention.Mac, ui.Host.EditingConvention);
            Assert.IsTrue(ui.Press(Key.Home)); // macOS scrolls; the Mac table would move to the start.
            Assert.IsTrue(ui.Press(Key.ArrowUp, KeyModifiers.Alt)); // Two selectors.
            Assert.IsTrue(ui.Press(Key.FromCodePoint('a'), KeyModifiers.Meta)); // A menu's key: the table's.
            Assert.IsTrue(ui.Press(Key.FromCodePoint('t'), KeyModifiers.Control));
            CollectionAssert.AreEqual(
                new[]
                {
                    (TextCommand.ScrollToStart, false), (TextCommand.MoveBackward, false), (TextCommand.MoveParagraphStart, false),
                    (TextCommand.SelectAll, false), (TextCommand.Transpose, false),
                },
                editor.Commands);

            Assert.IsFalse(ui.Press(Key.Enter));
            Assert.IsFalse(ui.Press(Key.Escape)); // cancelOperation: is no editing command.
            CollectionAssert.AreEqual(new[] { Key.Enter, Key.Escape }, bubbled);
        }
    }

    [TestMethod]
    public void WithoutTheSystemTheMacTableDecides()
    {
        (UITest ui, Editor editor, _) = Mount(new TestOptions { PrimaryModifier = KeyModifiers.Meta });
        using (ui)
        {
            Assert.IsTrue(ui.Press(Key.Home));
            Assert.IsTrue(ui.Press(Key.ArrowRight, KeyModifiers.Alt | KeyModifiers.Shift));
            CollectionAssert.AreEqual(new[] { (TextCommand.MoveDocumentStart, false), (TextCommand.MoveWordEndRight, true) }, editor.Commands);
        }
    }
}
