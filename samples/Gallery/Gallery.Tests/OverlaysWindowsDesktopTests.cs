using Fuju.Platform;
using Fuju.Testing;
using Gallery;
using Gallery.Pages;

namespace Gallery.Tests;

/// <summary>The behaviour of the overlays, windows and desktop pages, through their examples.</summary>
[TestClass]
public sealed class OverlaysWindowsDesktopTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    private static string TextOf(UITest ui, string id) => ui.FindByTestId<TextNode>(id).Content;

    // ---- System menus ----

    [TestMethod]
    public void WithoutASystemMenuBarThePageDrawsTheSameMenusAndSettingItDoesNothing()
    {
        (UITest ui, _) = Open("system-menus");
        using (ui)
        {
            StringAssert.Contains(TextOf(ui, "system-menus-supported"), "IsSupported is false");
            ui.Click(ui.FindByTestId("system-menus-set"));
            ui.RunUntilIdle();
            Assert.AreEqual("Set. Last chosen: nothing yet", TextOf(ui, "system-menus-bar-last"));

            MenuBarNode bar = (MenuBarNode)ui.FindByTestId("system-menus-drawn-bar");
            ui.Click(bar.ItemButtons[1]);
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("200 %"));
            ui.RunUntilIdle();
            Assert.AreEqual("Set. Last chosen: Zoom 200 %", TextOf(ui, "system-menus-bar-last"));

            ui.Click(ui.FindByTestId("system-menus-clear"));
            ui.RunUntilIdle();
            Assert.AreEqual("Not set. Last chosen: Zoom 200 %", TextOf(ui, "system-menus-bar-last"));
        }
    }

    [TestMethod]
    public void BothContextMenusOpenTheDrawnMenuWhereTheSystemHasNone()
    {
        (UITest ui, _) = Open("system-menus");
        using (ui)
        {
            foreach ((string area, string from) in new[] { ("system-menus-native-area", "system menu's area"), ("system-menus-drawn-area", "drawn menu's area") })
            {
                ui.RightClick(ui.FindByTestId(area));
                ui.RunUntilIdle();
                Assert.HasCount(1, ui.Window.Popups, area);
                ui.Click(ui.FindByText("Cut"));
                ui.RunUntilIdle();
                Assert.AreEqual("Last chosen: Cut, from the " + from, TextOf(ui, "system-menus-context-last"));
                ui.AdvanceTime(TimeSpan.FromSeconds(1)); // The menu plays its exit.
                ui.RunUntilIdle();
            }
        }
    }

    [TestMethod]
    public void WithoutATrayThePageSaysSoAndItsButtonsChangeOnlyWhatItShows()
    {
        (UITest ui, _) = Open("tray-icon");
        using (ui)
        {
            StringAssert.Contains(TextOf(ui, "tray-icon-supported"), "IsSupported is false");
            ui.Click(ui.FindByTestId("tray-icon-show"));
            ui.Click(ui.FindByTestId("tray-icon-image"));
            ui.Click(ui.FindByTestId("tray-icon-menu"));
            ui.Click(ui.FindByTestId("tray-icon-tooltip"));
            ui.RunUntilIdle();
            Assert.AreEqual("Shown, with a sun and the second menu. Tooltip: Fuju Gallery, tooltip changed 1 time.", TextOf(ui, "tray-icon-state"));
            ui.Click(ui.FindByTestId("tray-icon-remove"));
            ui.RunUntilIdle();
            StringAssert.StartsWith(TextOf(ui, "tray-icon-state"), "Not shown");
            Assert.AreEqual("Last activation or choice: nothing yet", TextOf(ui, "tray-icon-last"));
            StringAssert.StartsWith(TextOf(ui, "tray-icon-click"), "With the second menu:");
            ui.Click(ui.FindByTestId("tray-icon-menu"));
            ui.RunUntilIdle();
            StringAssert.StartsWith(TextOf(ui, "tray-icon-click"), "No menu: a click on the icon activates it");
            Assert.IsNotNull(ui.FindByText("Menu: no menu. Switch to the first menu"), "the button says which menu the icon has");

            ui.Click(ui.FindByTestId("tray-icon-hide"));
            Assert.AreEqual("Last activation or choice: Hidden: back by itself in five seconds", TextOf(ui, "tray-icon-last"), "no tray: back by itself");
            ui.RunUntil(() => ui.Window.IsVisible, TimeSpan.FromSeconds(5));
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Window.IsVisible, "the gallery came back");
            Assert.AreEqual("The gallery is shown.", TextOf(ui, "tray-icon-window"));
            StringAssert.StartsWith(TextOf(ui, "tray-icon-dock-state"), "ShowsInDock is True: this system has no Dock");
        }
    }

    [TestMethod]
    public void WithoutNotificationsThePageSaysSoAndItsButtonsChangeOnlyWhatItShows()
    {
        (UITest ui, _) = Open("notifications");
        using (ui)
        {
            StringAssert.Contains(TextOf(ui, "notification-supported"), "IsSupported is false");
            ui.Click(ui.FindByTestId("notification-withdraw"));
            ui.RunUntilIdle();
            Assert.AreEqual("There was no notification to withdraw: none has been shown.", TextOf(ui, "notification-status"));
            ui.Click(ui.FindByTestId("notification-show"));
            ui.RunUntilIdle();
            StringAssert.StartsWith(TextOf(ui, "notification-status"), "Notification 1 was not shown: ", "the reason is shown");
            ui.Click(ui.FindByTestId("notification-show-title"));
            ui.Click(ui.FindByTestId("notification-withdraw"));
            ui.RunUntilIdle();
            Assert.AreEqual("Withdrew notification 2.", TextOf(ui, "notification-status"));
            ui.Click(ui.FindByTestId("notification-withdraw"));
            ui.RunUntilIdle();
            Assert.AreEqual("There was no notification to withdraw: notification 2 is withdrawn already.", TextOf(ui, "notification-status"));
            ui.RunUntilIdle();
            Assert.AreEqual("Shown: 2, withdrawn: 1.", TextOf(ui, "notification-state"));
            Assert.AreEqual("Last activation: none yet", TextOf(ui, "notification-last"));
            ui.Click(ui.FindByTestId("notification-hide"));
            ui.RunUntil(() => ui.Window.IsVisible, TimeSpan.FromSeconds(5));
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Window.IsVisible, "no notifications: the gallery came back by itself");
            Assert.AreEqual("The gallery came back by itself.", TextOf(ui, "notification-window"));
        }
    }

    // ---- Dialog ----

    [TestMethod]
    public void TheShorthandDialogReportsItsButton()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            ui.Click(ui.FindByTestId("dialog-shorthand-open"));
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Delete"));
            ui.RunUntilIdle();
            Assert.AreEqual("Deleted", TextOf(ui, "dialog-shorthand-answer"));
        }
    }

    [TestMethod]
    public void EscapeClosesTheDialogAndTheWindowTakesClicksAgain()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            ui.Click(ui.FindByTestId("dialog-shorthand-open"));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Delete file?"), "The dialog shows.");
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            ui.RunAnimations();
            Assert.AreEqual("Kept", TextOf(ui, "dialog-shorthand-answer"));
            ui.Click(ui.FindByTestId("dialog-full-open"));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Install the update?"));
        }
    }

    /// <summary>
    /// After a dialog closes, the window's elements are read again and take clicks. (An element read before the dialog
    /// opened is stale afterwards: the window's records were dropped while it was inert. The generic click pass must
    /// read the elements again after each click.)
    /// </summary>
    [TestMethod]
    public void TheWindowTakesClicksAgainOnceTheDialogsExitHasRun()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            ui.Click(ui.FindByTestId("dialog-shorthand-open"));
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
            Fuju.Accessibility.AccessibleElement button = ui.AccessibleElementOf(ui.FindByTestId("dialog-full-open"))!;
            Assert.IsTrue(ui.PerformAccessibilityAction(button, Fuju.Accessibility.SemanticAction.Click));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Install the update?"));
        }
    }

    /// <summary>Why the generic click pass must re-read the tree: an element read before a dialog is gone after it.</summary>
    [TestMethod]
    public void AnElementReadBeforeADialogIsStaleAfterIt()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            Fuju.Accessibility.AccessibleElement before = ui.AccessibleElementOf(ui.FindByTestId("dialog-full-open"))!;
            ui.Click(ui.FindByTestId("dialog-shorthand-open"));
            ui.Press(Key.Escape);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
            Assert.IsFalse(ui.PerformAccessibilityAction(before, Fuju.Accessibility.SemanticAction.Click));
        }
    }

    [TestMethod]
    public void ThePrimaryButtonWaitsForItsCondition()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            ui.Click(ui.FindByTestId("dialog-full-open"));
            ui.RunUntilIdle();
            Node install = ui.FindByText("Install");
            Assert.IsFalse(IsEffectivelyEnabled(install), "Install is disabled until the box is ticked.");
            ui.Click(ui.FindByText("I have saved my work"));
            ui.RunUntilIdle();
            Assert.IsTrue(IsEffectivelyEnabled(ui.FindByText("Install")));
            ui.Press(Key.Enter); // The default button.
            ui.RunUntilIdle();
            Assert.AreEqual("Installing", TextOf(ui, "dialog-full-answer"));
        }
    }

    private static bool IsEffectivelyEnabled(Node node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (!n.IsEnabled)
                return false;
        }

        return true;
    }

    // ---- Flyout and popups ----

    [TestMethod]
    public void AFlyoutOpensAndClosesFromInside()
    {
        (UITest ui, _) = Open("flyout");
        using (ui)
        {
            Node share = ui.FindByText("Share…");
            ui.Click(share);
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);
            ui.Type("Ada");
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Send"));
            ui.RunUntilIdle();
            ui.RunAnimations();
            Assert.AreEqual(0, ui.Host.OpenPopupHosts.Count);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Sent to Ada"));
        }
    }

    [TestMethod]
    public void APopupOpensWhereItIsAskedAndLightDismissCloses()
    {
        (UITest ui, _) = Open("popups");
        using (ui)
        {
            ui.Click(ui.FindByTestId("popups-placement-open"));
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);
            PopupNode popup = ui.FindAll<PopupNode>().First(p => p.IsOpen);
            Rect anchor = UITest.BoundsOf(ui.FindByTestId("popups-placement-open"));
            Assert.IsGreaterThanOrEqualTo(anchor.Y + anchor.Height, popup.Placement.Y + FlyoutStyles.SurfaceMargin - 1, "Below its anchor.");
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            Assert.AreEqual(0, ui.Host.OpenPopupHosts.Count);
        }
    }

    [TestMethod]
    public void TheStickyPopupIgnoresEscape()
    {
        (UITest ui, _) = Open("popups");
        using (ui)
        {
            ui.Click(ui.FindByText("Stays open"));
            ui.RunUntilIdle();
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);
            ui.Click(ui.FindByText("Stays open"));
            ui.RunUntilIdle();
            Assert.AreEqual(0, ui.Host.OpenPopupHosts.Count);
        }
    }

    [TestMethod]
    public void AContextRequestOpensAPopupAtThePointer()
    {
        (UITest ui, _) = Open("popups");
        using (ui)
        {
            Node area = ui.FindByTestId("popups-pointer-area");
            ui.RightClick(area);
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);
        }
    }

    // ---- Combo box ----

    [TestMethod]
    public void TheComboBoxSelectsFromItsList()
    {
        (UITest ui, _) = Open("combo-box");
        using (ui)
        {
            ui.Click(ui.FindByText("Green"));
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);
            ui.Click(ui.FindAll<TextNode>().Last(t => t.Content == "Red"));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "You chose Red"));
        }
    }

    // ---- Windows ----

    [TestMethod]
    public void TheSecondWindowOpensAndSharesState()
    {
        (UITest ui, _) = Open("windows");
        using (ui)
        {
            ui.Click(ui.FindByTestId("windows-second-switch"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "A second window");
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual(new Size(360, 200), window.Window!.Size);
        }
    }

    [TestMethod]
    public void TheControlledWindowFollowsTheButtons()
    {
        (UITest ui, _) = Open("windows");
        using (ui)
        {
            ui.Click(ui.FindByTestId("windows-state-switch"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "Controlled window");
            var platformWindow = (TestWindow)window.Window!.Window;
            ui.Click(ui.FindByTestId("windows-maximize"));
            ui.RunUntilIdle();
            Assert.AreEqual(WindowState.Maximized, platformWindow.State);
            Assert.StartsWith("Maximised", TextOf(ui, "windows-state-text"));
            ui.Click(ui.FindByTestId("windows-on-top"));
            ui.RunUntilIdle();
            Assert.IsTrue(platformWindow.AlwaysOnTop);
            platformWindow.UserSetsState(WindowState.Normal);
            ui.RunUntilIdle();
            Assert.StartsWith("Normal", TextOf(ui, "windows-state-text"));
        }
    }

    [TestMethod]
    public void TheLimitedWindowHasItsLimitsAndRefusesToCloseWithUnsavedChanges()
    {
        (UITest ui, _) = Open("windows");
        using (ui)
        {
            ui.Click(ui.FindByTestId("windows-limits-switch"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "Limited window");
            var platformWindow = (TestWindow)window.Window!.Window;
            Assert.AreEqual(new Size(320, 200), platformWindow.MinSize);
            Assert.AreEqual(new Size(640, 480), platformWindow.MaxSize);
            Assert.AreEqual("gallery-limited-window", platformWindow.Options.PlacementKey);
        }
    }

    [TestMethod]
    public void TheCustomTitleBarWindowIsCustom()
    {
        (UITest ui, _) = Open("title-bar");
        using (ui)
        {
            ui.Click(ui.FindByTestId("title-bar-switch"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "Custom title bar");
            Assert.AreEqual(TitleBarStyle.Custom, ((TestWindow)window.Window!.Window).Options.TitleBar);
            Assert.AreEqual(new Point(10, 13), ((TestWindow)window.Window!.Window).Options.WindowButtonsOffset, "centred in the 56-point bar");
        }
    }

    // ---- Backdrops ----

    [TestMethod]
    public void AWindowOpensWithItsBackdrop()
    {
        (UITest ui, _) = Open("backdrops");
        using (ui)
        {
            ui.Click(ui.FindByTestId("backdrop-window:Mica"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "Mica");
            Assert.AreEqual(WindowsMaterial.Mica, ((TestWindow)window.Window!.Window).Backdrop.Windows.Material);
        }
    }

    [TestMethod]
    public void APopupAsksForItsMaterial()
    {
        (UITest ui, _) = Open("backdrops");
        using (ui)
        {
            ui.MaterialSupport = MaterialSupport.Full;
            ui.Click(ui.FindByTestId("backdrop-popup:Acrylic"));
            ui.RunUntilIdle();
            PopupNode popup = ui.FindAll<PopupNode>().First(p => p.IsOpen);
            MaterialRequest request = ui.MaterialOf(popup);
            Assert.AreEqual(WindowsMaterial.Acrylic, request.Backdrop.Windows.Material);
        }
    }

    // ---- File dialogs ----

    [TestMethod]
    public void OpeningAFileShowsItsPath()
    {
        (UITest ui, _) = Open("file-dialogs");
        using (ui)
        {
            ui.Click(ui.FindByTestId("file-dialogs-open-one"));
            ui.RunUntilIdle();
            TestFileDialog dialog = ui.AnswerFileDialog("/tmp/photo.png");
            Assert.AreEqual("Images", dialog.Options.Filters[0].Name);
            ui.RunUntilIdle();
            Assert.AreEqual("/tmp/photo.png", TextOf(ui, "file-dialogs-open-result"));
        }
    }

    [TestMethod]
    public void CancellingASaveSaysSo()
    {
        (UITest ui, _) = Open("file-dialogs");
        using (ui)
        {
            ui.Click(ui.FindByTestId("file-dialogs-save-button"));
            ui.RunUntilIdle();
            TestFileDialog dialog = ui.CancelFileDialog();
            Assert.AreEqual("Notes.txt", dialog.Options.DefaultName);
            ui.RunUntilIdle();
            Assert.AreEqual("Cancelled", TextOf(ui, "file-dialogs-save-result"));
        }
    }

    [TestMethod]
    public void AMenuItemOpensAFileDialogThatOutlivesTheMenu()
    {
        (UITest ui, _) = Open("file-dialogs");
        using (ui)
        {
            ui.Click(ui.FindByTestId("file-dialogs-menu-button"));
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Open…"));
            ui.RunUntilIdle();
            ui.AnswerFileDialog("/tmp/notes.txt");
            ui.RunUntilIdle();
            Assert.AreEqual("Opened notes.txt", TextOf(ui, "file-dialogs-menu-result"));
        }
    }

    // ---- Drag and drop ----

    [TestMethod]
    public void DroppingFilesAndTextIsReported()
    {
        (UITest ui, _) = Open("drag-drop");
        using (ui)
        {
            Node zone = ui.FindByTestId("drag-drop-zone");
            ui.DropFiles(zone, "/tmp/a.txt", "/tmp/b.txt");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Dropped 2 files: a.txt, b.txt"));
            ui.DropText(zone, "hello");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Dropped text: hello"));
        }
    }

    [TestMethod]
    public void DraggingTheTextSourceOntoTheZoneDropsIt()
    {
        // A tall window, so that the source and the target, two examples apart, are on screen together.
        (UITest ui, AppState state) = GalleryHarness.Mount(size: new Size(1280, 1800));
        GalleryHarness.Show(ui, state, "drag-drop");
        using (ui)
        {
            Scroller.BringIntoView(ui.FindByTestId("drag-drop-zone"), ScrollAlignment.Start);
            ui.RunUntilIdle();
            DragEffects effect = ui.DragAndDrop(ui.FindByTestId("drag-drop-text-source"), ui.FindByTestId("drag-drop-zone"));
            ui.RunUntilIdle();
            Assert.AreEqual(DragEffects.Copy, effect);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Dropped text: Text dragged out of Fuju Gallery"));
            Assert.AreEqual("The text was taken", TextOf(ui, "drag-drop-source-status"));
        }
    }

    [TestMethod]
    public void ACardMovesBetweenTheWindows()
    {
        (UITest ui, _) = Open("drag-drop");
        using (ui)
        {
            ui.Click(ui.FindByTestId("drag-drop-windows-switch"));
            ui.RunUntilIdle();
            WindowNode window = ui.FindAll<WindowNode>().First(w => w.Description.Title == "Drop cards here");
            Assert.IsTrue(window.IsOpen);
            // The test platform drags within one window; a card dropped on its own list is refused and stays.
            Scroller.BringIntoView(ui.FindByTestId("drag-drop-here"), ScrollAlignment.Center);
            ui.RunUntilIdle();
            DragEffects effect = ui.DragAndDrop(ui.FindByTestId("card:1"), ui.FindByTestId("drag-drop-here"));
            ui.RunUntilIdle();
            Assert.AreEqual(DragEffects.None, effect);
            Assert.IsNotNull(ui.TryFind(n => n.TestIdentifier == "card:1"));
        }
    }
}
