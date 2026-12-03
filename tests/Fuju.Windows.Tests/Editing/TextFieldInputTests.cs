using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Editing;

/// <summary>
/// A text field in a real window with IMM32 messages scripted as a Pinyin input method sends them
/// (<see cref="ScriptedInputMethod"/> stands in for the input method context), and the clause attributes.
/// No real input method is driven: that would need the user's keyboard. Needs the interactive session.
/// </summary>
[TestClass]
public sealed class TextFieldInputTests
{
    private static void WithField(ScriptedInputMethod ime, Action<Win32Window, TextEditorNode> body)
    {
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true, InputMethod = ime };
            Loop.Run(platform, () =>
            {
                TextEditorNode field = null!;
                WindowHost host = WindowHost.Open(platform, new Window("Fuju text field test", new Size(240, 80),
                    () => Column(field = TextField(""), Button("Other", () => { }))));
                try
                {
                    var window = (Win32Window)host.Window;
                    SendMessageW(window.NativeWindow, WM_SETFOCUS, 0, 0);
                    Assert.IsTrue(field.Focus());
                    body(window, field);
                }
                finally
                {
                    host.Close();
                    platform.Quit();
                }
            });
        });
    }

    private static void Compose(Win32Window window, ScriptedInputMethod ime, string text, int cursor, byte[]? attributes = null)
    {
        ime.Composition = text;
        ime.CursorPosition = cursor;
        ime.Attributes = attributes ?? [];
        uint flags = Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS | (attributes is null ? 0u : Imm32.GCS_COMPATTR);
        SendMessageW(window.NativeWindow, Imm32.WM_IME_COMPOSITION, 0, (nint)flags);
    }

    private static void Commit(Win32Window window, ScriptedInputMethod ime, string text)
    {
        ime.Composition = "";
        ime.Result = text;
        SendMessageW(window.NativeWindow, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_RESULTSTR);
        SendMessageW(window.NativeWindow, Imm32.WM_IME_ENDCOMPOSITION, 0, 0);
    }

    [TestMethod]
    public void PinyinComposesAndCommitsIntoTheField()
    {
        var ime = new ScriptedInputMethod();
        var states = new List<string>();
        bool enabled = false;
        WithField(ime, (window, field) =>
        {
            enabled = window.InputMethodEnabled;
            SendMessageW(window.NativeWindow, Imm32.WM_IME_STARTCOMPOSITION, 0, 0);
            foreach (string reading in new[] { "n", "ni", "ni'h", "ni'ha", "ni'hao" })
            {
                Compose(window, ime, reading, reading.Length);
                states.Add(field.Text);
            }

            Compose(window, ime, "\u4F60\u597D", 2, [Imm32.ATTR_TARGET_CONVERTED, Imm32.ATTR_TARGET_CONVERTED]);
            states.Add(field.Text + " " + field.Editor.CompositionTargetLength);
            Commit(window, ime, "\u4F60\u597D");
            states.Add(field.Text);
            states.Add(field.Editor.IsComposing ? "composing" : "done");
        });

        Assert.IsTrue(enabled, "the focused field turns the input method on");
        CollectionAssert.AreEqual(new[] { "n", "ni", "ni'h", "ni'ha", "ni'hao", "\u4F60\u597D 2", "\u4F60\u597D", "done" }, states);
        Assert.IsNotEmpty(ime.Placements, "the candidate window was placed at the caret");
    }

    [TestMethod]
    public void TheClausesComeFromCompClauseAndCompAttr()
    {
        var ime = new ScriptedInputMethod();
        string clauses = "";
        WithField(ime, (window, field) =>
        {
            SendMessageW(window.NativeWindow, Imm32.WM_IME_STARTCOMPOSITION, 0, 0);
            ime.Composition = "漢字変換";
            ime.CursorPosition = 4;
            ime.Attributes = [2, 2, Imm32.ATTR_TARGET_CONVERTED, Imm32.ATTR_TARGET_CONVERTED]; // ATTR_CONVERTED, then the target.
            ime.Clauses = [0, 2, 4];
            SendMessageW(window.NativeWindow, Imm32.WM_IME_COMPOSITION, 0,
                (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS | Imm32.GCS_COMPATTR | Imm32.GCS_COMPCLAUSE));
            clauses = string.Join(" ", field.Editor.CompositionClauses.ToArray().Select(c => $"{c.Start}+{c.Length}{(c.IsTarget ? "!" : "")}"));
        });
        Assert.AreEqual("0+2 2+2!", clauses);
    }
}
