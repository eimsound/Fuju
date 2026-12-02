using Fuju;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class MenuBarTests
{
    [TestMethod]
    public void WithoutASystemMenuBarTheWindowDrawsTheSameMenus()
    {
        NoteMenus.Saved.Value = 0;
        UITest.Run(new MenuNotesApp(), ui =>
        {
            Assert.IsFalse(SystemMenuBar.IsSupported, "the test platform has no menu bar of its own");
            ui.Click(ui.FindByText("File"));
            ui.Click(ui.FindByText("Save"));
            Assert.AreEqual("Saved 1 times", ui.FindByTestId<TextNode>("saved").Content);
        });
    }
}
