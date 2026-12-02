using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsOverlays.Tests;

[TestClass]
public sealed class OverlaysTests
{
    [TestMethod]
    public void TheFlyoutOpensInAPopupOfItsOwn()
    {
        using var ui = UITest.Mount(() => new Toolbar());
        ui.Click(ui.FindByText("View"));

        Assert.HasCount(1, ui.Window.Popups, "the content is in a separate surface");
        ui.Click(ui.FindByText("Show hidden files"));
        Assert.IsTrue(ui.Find<Toolbar>().ShowHidden);
    }

    [TestMethod]
    public void AClickOutsideOnlyDismisses()
    {
        using var ui = UITest.Mount(() => new Toolbar());
        Toolbar toolbar = ui.Find<Toolbar>();
        ui.Click(ui.FindByText("View"));

        ui.Click(ui.FindByText("Refresh"));
        ui.RunAnimations();
        Assert.IsEmpty(ui.Window.Popups, "the flyout is gone");
        Assert.AreEqual(0, toolbar.Refreshes, "the click that dismissed it did nothing else");

        ui.Click(ui.FindByText("Refresh"));
        Assert.AreEqual(1, toolbar.Refreshes);
    }

    [TestMethod]
    public void APopupMayExtendBeyondTheWindow()
    {
        // A window 60 px high: the flyout below the button is taller than the room left under it.
        using var ui = UITest.Mount(() => new Toolbar(), new Size(400, 60));
        ui.Click(ui.FindByText("View"));

        TestPopup popup = ui.Window.Popups[0];
        float windowBottom = ui.Window.ToScreen(new Point(0, 60)).Y;
        Assert.IsGreaterThan(windowBottom, popup.ScreenBounds.Bottom, "the popup's surface goes past the window's bottom edge");
    }

    [TestMethod]
    public void APopupIsOpenWhileItsConditionHoldsAndDismissalResetsIt()
    {
        using var ui = UITest.Mount(() => new Suggestions());
        Suggestions suggestions = ui.Find<Suggestions>();
        ui.Click(ui.FindByText("Suggest"));
        Assert.HasCount(1, ui.Window.Popups);
        ui.FindByText("apricot");

        ui.Press(Key.FromNamed(NamedKey.Escape));
        Assert.IsEmpty(ui.Window.Popups);
        Assert.IsFalse(suggestions.IsOpen, "Dismissed put the state back");
    }

    [TestMethod]
    public void WithoutASystemMenuTheNativeContextMenuIsTheDrawnOne()
    {
        using var ui = UITest.Mount(() => new Track());
        ui.RightClick(ui.FindByText("Track 1"));
        Assert.HasCount(1, ui.Window.Popups, "the test platform has no system menu");
        ui.Click(ui.FindByText("Remove"));
        Assert.AreEqual(1, ui.Find<Track>().Removed);
    }

    [TestMethod]
    public void TheComboBoxWritesTheChosenItem()
    {
        using var ui = UITest.Mount(() => new FruitPicker());
        ui.Click(ui.FindByText("Pick a fruit"));
        ui.Click(ui.FindByText("Banana"));

        Assert.AreEqual("Banana", ui.Find<FruitPicker>().Fruit);
        Assert.IsEmpty(ui.Window.Popups, "choosing closes the list");
    }

    [TestMethod]
    public void TheComboBoxChangesWithTheArrowsWhileClosed()
    {
        using var ui = UITest.Mount(() => new FruitPicker());
        ui.Tab();
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Apple", ui.Find<FruitPicker>().Fruit);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void MenuItemsRunTheirActions()
    {
        using var ui = UITest.Mount(() => new Editor());
        Editor editor = ui.Find<Editor>();

        ui.Click(ui.FindByText("Edit"));
        ui.Click(ui.FindByText("Word wrap"));
        ui.RunAnimations();
        Assert.IsTrue(editor.WordWrap);
        Assert.IsEmpty(ui.Window.Popups, "invoking an item closes the menu");

        ui.Click(ui.FindByText("Edit"));
        ui.Click(ui.FindByText("Zoom"));
        ui.Click(ui.FindByText("200 %"));
        Assert.AreEqual(200, editor.Zoom);
    }

    [TestMethod]
    public void ASecondaryClickOpensTheContextMenu()
    {
        using var ui = UITest.Mount(() => new Editor());
        ui.RightClick(ui.FindByText("A line of the document"));
        ui.Click(ui.FindByText("Delete line"));
        Assert.AreEqual(1, ui.Find<Editor>().Deleted);
    }

    [TestMethod]
    public void TheCommandBarFlyoutTogglesAndExpandsSecondaryCommands()
    {
        using var ui = UITest.Mount(() => new SelectionToolbar(), new Size(400, 300));
        SelectionToolbar toolbar = ui.Find<SelectionToolbar>();

        ui.Click(ui.FindByText("Actions"));
        Assert.HasCount(1, ui.Window.Popups);
        ui.Press(Key.Space);
        Assert.IsTrue(toolbar.Bold);
        Assert.HasCount(1, ui.Window.Popups, "toggle buttons keep the flyout open");

        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Click(ui.FindByText("Delete"));
        ui.RunAnimations();
        Assert.AreEqual(1, toolbar.Deletes);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void TheDialogsPrimaryButtonDeletes()
    {
        using var ui = UITest.Mount(() => new FileRow());
        ui.Click(ui.FindByText("Delete"));
        ui.FindByText("Delete the file?");
        Assert.IsEmpty(ui.Window.Popups, "a dialog is drawn inside the window, not in a popup");

        // Two texts read "Delete" now: the window's button, then the dialog's (overlays come after the window's tree).
        ui.Click(ui.FindAllContainingText("Delete").FindAll(t => t.Content == "Delete")[^1]);
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Find<FileRow>().Deleted);
    }

    [TestMethod]
    public void EscapeClosesTheDialogWithNone()
    {
        using var ui = UITest.Mount(() => new FileRow());
        ui.Click(ui.FindByText("Delete"));
        ui.Press(Key.FromNamed(NamedKey.Escape));
        ui.AdvanceTime(TimeSpan.FromSeconds(1)); // Its exit.
        Assert.IsFalse(ui.Find<FileRow>().Deleted);
        Assert.IsEmpty(ui.FindAllContainingText("Delete the file?"));
    }

    [TestMethod]
    public void TheResultIsComparedWithEquals()
    {
        using var ui = UITest.Mount(() => new ClosingEditor());
        ui.Click(ui.FindByText("Close"));
        ui.Click(ui.FindByText("Don't save"));
        ui.RunUntilIdle();
        Assert.AreEqual("discarded", ui.Find<ClosingEditor>().Outcome);

        ui.AdvanceTime(TimeSpan.FromSeconds(1));
        ui.Click(ui.FindByText("Close"));
        ui.Press(Key.FromNamed(NamedKey.Enter)); // The default button.
        ui.RunUntilIdle();
        Assert.AreEqual("saved", ui.Find<ClosingEditor>().Outcome);
    }

    [TestMethod]
    public void AToastGoesAwayByItself()
    {
        using var ui = UITest.Mount(() => new SaveButton());
        ui.Click(ui.FindByText("Save"));
        ui.FindByText("Saved");

        // The entrance (200 + 400 ms), the time shown, then the exit (400 + 200 ms).
        ui.AdvanceTime(TimeSpan.FromMilliseconds(600 + Toast.DefaultDurationMilliseconds - 100));
        ui.FindByText("Saved");
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100 + 600 + 100));
        Assert.IsEmpty(ui.FindAllContainingText("Saved"));
    }

    [TestMethod]
    public void AtMostFourToastsAreShownAndTheRestWait()
    {
        using var ui = UITest.Mount(() => new SaveButton());
        for (int i = 0; i < Toast.MaxShown + 1; i++)
            ui.Click(ui.FindByText("Save"));

        Assert.HasCount(Toast.MaxShown, ui.FindAllContainingText("Saved"));
    }

    [TestMethod]
    public void TheInfoBarShowsWhileItsStateHoldsAndItsCloseButtonClearsIt()
    {
        using var ui = UITest.Mount(() => new Status());
        Status status = ui.Find<Status>();
        Assert.IsEmpty(ui.FindAllContainingText("Offline"));

        status.Offline = true;
        ui.RunUntilIdle();
        ui.FindByText("Offline");

        ui.Click(ui.Find<IconNode>(i => i.IconPath == Glyphs.Close));
        Assert.IsFalse(status.Offline);
        Assert.IsEmpty(ui.FindAllContainingText("Offline"));
    }
}
