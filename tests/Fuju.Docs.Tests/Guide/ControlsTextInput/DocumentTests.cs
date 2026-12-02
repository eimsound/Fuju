using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsTextInput.Tests;

[TestClass]
public sealed class DocumentTests
{
    // snippet: document-test
    [TestMethod]
    public void TheAreaEditsTheDocumentInPlace()
    {
        using var ui = UITest.Mount(() => new Editor());
        var editor = ui.Find<Editor>();
        var area = ui.Find<TextEditorNode>();

        ui.Focus(area);
        area.Select(5, 5); // the end of "Title"
        ui.Press(Key.Enter);

        Assert.AreEqual("Title", editor.Notes.GetLine(0));
        Assert.AreEqual(0, editor.ChangedLine);
        Assert.AreEqual("4 lines", ui.FindByTestId<TextNode>("lines").Content);

        editor.Notes.Insert(0, "# "); // from code: one undo step
        ui.RunUntilIdle();
        Assert.AreEqual("# Title", editor.Notes.GetLine(0));
        Assert.IsTrue(editor.Notes.Undo());
        Assert.AreEqual("Title", editor.Notes.GetLine(0));
    }
    // endsnippet: document-test
}
