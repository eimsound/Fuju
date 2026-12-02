using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Whatever route runs an application's handler, the handler runs in its window: what it shows without naming a node
/// (<c>Toast.Show</c>, <c>Dialog.Show</c>, a file dialog) finds that window. The routes: the pointer, a key, a shortcut,
/// an assistive technology's action, a context request, a menu's action (by pointer, key and assistive technology), a
/// timer (a repeating button's repeats), text input, scrolling, focus, a drop, a close request and an <c>await</c>'s
/// continuation.
/// </summary>
[TestClass]
public sealed class HandlerWindowTests
{
    private const string Message = "Saved.";

    private static void Saved() => Toast.Show(Message);

    private static void AssertToastShown(UITest ui, string route)
    {
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: Message }), route);
    }

    [TestMethod]
    public void APointerClick()
    {
        using UITest ui = UITest.Mount(() => Button("Save", Saved), new Size(400, 300));
        ui.Click(ui.FindByText("Save"));
        AssertToastShown(ui, "pointer");
    }

    [TestMethod]
    public void AKeyOnAFocusedButton()
    {
        using UITest ui = UITest.Mount(() => Button("Save", Saved), new Size(400, 300));
        ui.Tab();
        ui.Press(Key.Enter);
        AssertToastShown(ui, "key");
    }

    [TestMethod]
    public void AShortcut()
    {
        using UITest ui = UITest.Mount(() => Column(Text("Body")).Shortcut(new KeyChord('s', KeyModifiers.Control), Saved), new Size(400, 300));
        ui.Press('s', KeyModifiers.Control);
        AssertToastShown(ui, "shortcut");
    }

    [TestMethod]
    public void AnAssistiveTechnologysClick()
    {
        using UITest ui = UITest.Mount(() => Button("Save", Saved), new Size(400, 300));
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Save"), SemanticAction.Click));
        AssertToastShown(ui, "accessibility action");
    }

    [TestMethod]
    public void AContextRequest()
    {
        using UITest ui = UITest.Mount(() => Text("Body").OnContextRequested(e => { e.Handled = true; Saved(); }), new Size(400, 300));
        ui.RightClick(ui.FindByText("Body"));
        AssertToastShown(ui, "context request");
    }

    [TestMethod]
    public void AMenuItemByPointerKeyAndAssistiveTechnology()
    {
        using UITest ui = UITest.Mount(() => Text("Body").ContextMenu(MenuFlyoutItem("Save", Saved)), new Size(400, 300));
        ui.RightClick(ui.FindByText("Body"));
        ui.Click(ui.FindByText("Save"));
        AssertToastShown(ui, "menu item, pointer");

        ui.AdvanceTime(TimeSpan.FromSeconds(10));
        ui.RightClick(ui.FindByText("Body"));
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Press(Key.Enter);
        AssertToastShown(ui, "menu item, key");

        ui.AdvanceTime(TimeSpan.FromSeconds(10));
        ui.RightClick(ui.FindByText("Body"));
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.MenuItem, "Save"), SemanticAction.Click));
        AssertToastShown(ui, "menu item, accessibility action");
    }

    [TestMethod]
    public void ATimersRepeat()
    {
        int clicks = 0;
        using UITest ui = UITest.Mount(() => Text("Hold").Repeating(() =>
        {
            if (++clicks == 2)
                Saved(); // The second click is the first repeat, which a timer runs.
        }), new Size(400, 300));
        Point p = UITest.CenterOf(ui.FindByText("Hold"));
        ui.Window.Move(p);
        ui.Window.Down(p);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(520));
        ui.Window.Up(p);
        Assert.IsGreaterThanOrEqualTo(2, clicks);
        AssertToastShown(ui, "timer");
    }

    [TestMethod]
    public void TextInputScrollingAndFocus()
    {
        using UITest ui = UITest.Mount(() => Column(
            TextField(() => "", text =>
            {
                if (text == "a")
                    Toast.Show("Typed.");
            }).TestId("field"),
            Button("Focus me", () => { }).OnFocusChanged(focused =>
            {
                if (focused)
                    Toast.Show("Focused.");
            }),
            Text("Wheel").OnScroll(e => Toast.Show("Scrolled."))), new Size(400, 300));
        ui.Type(ui.FindByTestId("field"), "a");
        ui.Tab();
        ui.Scroll(ui.FindByText("Wheel"), 0, 10);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Typed." }), "text input");
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Focused." }), "focus");
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Scrolled." }), "scrolling");
    }

    [TestMethod]
    public void ADrop()
    {
        using UITest ui = UITest.Mount(() => Text("Drop here").OnDrop(e => Saved()), new Size(400, 300));
        ui.DropText(ui.FindByText("Drop here"), "hello");
        AssertToastShown(ui, "drop");
    }

    [TestMethod]
    public void ACloseRequest()
    {
        bool asked = false;
        using UITest ui = UITest.Mount(new Window("Test", new Size(400, 300), () => Text("Body"))
        {
            CanClose = () =>
            {
                asked = true;
                Saved();
                return false;
            },
        });
        ui.Window.RequestClose();
        Assert.IsTrue(asked);
        AssertToastShown(ui, "close request");
    }

    [TestMethod]
    public void ADialogAndAFileDialogFromASynchronousClickHandler()
    {
        Task<FileItem?>? file = null;
        using UITest ui = UITest.Mount(() => Column(
            Button("Ask", () => Dialog.Show("Delete?", "It goes to the bin.")),
            Button("Open", () => { file = FileDialog.Open(); })), new Size(600, 500));
        ui.Click(ui.FindByText("Ask"));
        ui.RunAnimations();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "It goes to the bin." }), "the dialog");
        ui.Press(Key.Escape);
        ui.RunAnimations();

        ui.Click(ui.FindByText("Open")); // A synchronous handler, outside the component's scope.
        Assert.IsNotNull(file, "the file dialog opened");
        ui.CancelFileDialog();
    }

    [TestMethod]
    public void NoWindowOutsideAnyWindowsCode()
    {
        // Code that runs for no window (here, the test itself) still has to name a node.
        Assert.ThrowsExactly<InvalidOperationException>(() => Toast.Show(Message));
    }
}
