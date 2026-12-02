using Fuju.Accessibility;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The accessibility, semantic tree, keyboard and pointer pages, driven as a user and a screen reader would.</summary>
[TestClass]
public sealed class AccessibilityInputTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    private static string TextOf(UITest ui, string id) => ui.FindByTestId<TextNode>(id).Content;

    private static AccessibleElement ElementOf(UITest ui, string id) =>
        ui.AccessibleElementOf(ui.FindByTestId(id)) ?? throw new AssertFailedException("No element for " + id);

    [TestMethod]
    public void AnIconOnlyButtonIsReadByItsNameAndAFieldByItsLabelAndHint()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            AccessibleElement delete = ui.FindAccessible(SemanticRole.Button, "Delete");
            Assert.IsTrue(ui.PerformAccessibilityAction(delete, SemanticAction.Click));
            ui.RunUntilIdle();
            Assert.AreEqual("Deleted 1 times", ui.FindAllContainingText("Deleted ")[0].Content);

            Assert.AreEqual(SemanticRole.TextInput, ElementOf(ui, "accessibility-email").Role);
        }
    }

    /// <summary>
    /// <c>.LabelledBy(label)</c> names a node by another node's text and <c>.DescribedBy</c> describes it by another's:
    /// the element read through <c>ReadAccessibility</c> has that name and description, as a screen reader gets them.
    /// </summary>
    [TestMethod]
    public void AFieldLabelledByTextReadsBackWithThatName()
    {
        TextNode label = null!, hint = null!;
        using UITest ui = UITest.Mount(() =>
        {
            label = UI.Text("Email address");
            hint = UI.Text("We never share it.");
            return UI.Column(label, UI.TextField("").LabelledBy(label).DescribedBy(hint).TestId("field"), hint);
        });
        AccessibleElement field = ui.AccessibleElementOf(ui.FindByTestId("field"))!;
        Assert.AreEqual("Email address", field.Name);
        Assert.AreEqual("We never share it.", field.Description);
    }

    [TestMethod]
    public void HeadingsRegionsAndHiddenDecorationAreWhatAScreenReaderSees()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            AccessibleElement heading = ui.FindAccessible(SemanticRole.Heading, "Order summary");
            Assert.AreEqual(2, heading.Level);
            ui.FindAccessible(SemanticRole.Region, "Shipping details");
            // The stars are hidden; only the sentence is read.
            Node stars = ui.FindByText("Rated 3 out of 4 by reviewers").Parent!;
            foreach (AccessibleElement element in ui.Accessibility.DescendantsAndSelf())
                Assert.IsFalse(element.Node is IconNode icon && IsInside(icon, stars), "A hidden star is exposed.");
        }
    }

    [TestMethod]
    public void LiveRegionsArePoliteOrAssertive()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            Assert.AreEqual(LiveRegion.Polite, ElementOf(ui, "accessibility-results").Live);
            ui.Click(ui.FindByText("Find more"));
            ui.RunUntilIdle();
            Assert.AreEqual("3 results", TextOf(ui, "accessibility-results"));
            Assert.AreEqual(LiveRegion.Assertive, ElementOf(ui, "accessibility-offline").Live);
        }
    }

    [TestMethod]
    public void CustomActionsAreOfferedAndPerformed()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            AccessibleElement message = ui.AccessibleElementOf(ui.FindAll(n => n.TestIdentifier == "accessibility-message")[0])!;
            Assert.AreNotEqual(SemanticActions.None, message.Actions & SemanticActions.CustomAction);
            Assert.IsTrue(ui.PerformAccessibilityAction(message, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0 }));
            ui.RunUntilIdle();
            Assert.AreEqual("Archived Lunch on Friday?", TextOf(ui, "accessibility-last-action"));
            Assert.HasCount(2, ui.FindAll(n => n.TestIdentifier == "accessibility-message"));
        }
    }

    [TestMethod]
    public void TheRatingIsASliderWithASpokenValueAndArrowKeys()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            AccessibleElement rating = ElementOf(ui, "accessibility-rating");
            Assert.AreEqual(SemanticRole.Slider, rating.Role);
            Assert.AreEqual("3 of 5 stars", rating.Value);
            Assert.AreEqual(5, rating.Maximum);
            ui.Focus(ui.FindByTestId("accessibility-rating"));
            ui.Press(NamedKey.ArrowRight);
            ui.RunUntilIdle();
            Assert.AreEqual("4 of 5 stars", ElementOf(ui, "accessibility-rating").Value);
            Assert.IsTrue(ui.PerformAccessibilityAction(ElementOf(ui, "accessibility-rating"), SemanticAction.Decrement));
            ui.RunUntilIdle();
            Assert.AreEqual("3 of 5 stars", ElementOf(ui, "accessibility-rating").Value);
        }
    }

    [TestMethod]
    public void AnnouncingReachesTheWindowThroughTheProbe()
    {
        (UITest ui, _) = Open("accessibility");
        using (ui)
        {
            ui.Click(ui.FindByTestId("accessibility-announce-button"));
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Announced \"Saved 1 times\""));
            Assert.IsEmpty(ui.Host.OpenPopupHosts, "The probe's popup closed again.");
        }
    }

    [TestMethod]
    public void TheSemanticTreePageReadsTheGallerysOwnTree()
    {
        (UITest ui, _) = Open("semantic-tree");
        using (ui)
        {
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "semantic-tree-tree"));
            ui.Click(ui.FindByTestId("semantic-tree-read"));
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            Node tree = ui.FindByTestId("semantic-tree-tree");
            Assert.IsTrue(tree.IsVisible);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content.EndsWith(" elements", StringComparison.Ordinal) && t.Content != "0 elements"));

            ui.Type(ui.FindByTestId("semantic-tree-filter"), "navigation");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n.TestIdentifier == "semantic-tree-matches"));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Spans.Length > 0 && t.Spans[0].Text == "navigation"), "The pane is a navigation landmark.");
        }
    }

    [TestMethod]
    public void TabFollowsFocusOrderAndTheFocusVisualShowsForTheKeyboard()
    {
        (UITest ui, _) = Open("keyboard");
        using (ui)
        {
            Node first = ui.FindByTestId("keyboard-first");
            ui.Focus(first);
            ui.Tab();
            Assert.AreSame(ui.FindByTestId("keyboard-second"), ui.FocusedNode);
            ui.Tab();
            Assert.AreSame(ui.FindByTestId("keyboard-third"), ui.FocusedNode);

            Node custom = ui.FindByTestId("keyboard-custom");
            ui.Click(custom);
            Assert.AreSame(custom, ui.FocusedNode);
            Assert.IsFalse(custom.IsFocusVisible, "A click focuses without the focus visual.");
            Assert.AreEqual("Focused: the custom node", TextOf(ui, "keyboard-focused"));
            ui.Tab(backward: true);
            ui.Tab();
            Assert.IsTrue(custom.IsFocusVisible, "Tab shows the focus visual.");
        }
    }

    [TestMethod]
    public void AContainingScopeKeepsTabInside()
    {
        (UITest ui, _) = Open("keyboard");
        using (ui)
        {
            ui.Click(ui.FindByTestId("keyboard-open-scope"));
            ui.RunUntilIdle();
            Node field = ui.FindByTestId("keyboard-scope-field");
            ui.Focus(field);
            for (int i = 0; i < 3; i++)
                ui.Tab();
            Assert.AreSame(field, ui.FocusedNode, "Tab wrapped inside the scope: field, Done, Cancel, field.");
            ui.Press(Key.Escape); // From inside the field.
            ui.RunUntilIdle();
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "keyboard-scope-region"));
        }
    }

    [TestMethod]
    public void ShortcutsWorkFromAnywhereButATextField()
    {
        (UITest ui, _) = Open("keyboard");
        using (ui)
        {
            ui.Focus(ui.FindByTestId("keyboard-first"));
            ui.PressShortcut(Key.FromCodePoint('b'));
            ui.Press(NamedKey.F5);
            ui.RunUntilIdle();
            string primary = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
            Assert.AreEqual(primary + "+B pressed 1 times, F5 pressed 1 times", TextOf(ui, "keyboard-shortcut-count"));
        }
    }

    [TestMethod]
    public void KeyEventsAreLogged()
    {
        (UITest ui, _) = Open("keyboard");
        using (ui)
        {
            ui.Focus(ui.FindByTestId("keyboard-log-target"));
            ui.Press(Key.FromCodePoint('a'), KeyModifiers.Shift);
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "1 down Shift+A"));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "2 up Shift+A"));
        }
    }

    [TestMethod]
    public void EachBoxShowsItsCursor()
    {
        (UITest ui, _) = Open("pointer");
        using (ui)
        {
            ui.Hover(ui.FindByTestId("pointer-cursor:Help"));
            Assert.AreEqual(CursorShape.Help, ui.Window.Cursor);
            ui.Hover(ui.FindByTestId("pointer-cursor:Resize up-down"));
            Assert.AreEqual(CursorShape.ResizeUpDown, ui.Window.Cursor);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheBoxFollowsADragInEitherDirection(bool rightToLeft)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount(rightToLeft ? Environment.RightToLeft : Environment.Light);
        using (ui)
        {
            GalleryHarness.Show(ui, state, "pointer");
            Node box = ui.FindByTestId("pointer-drag-box");
            Scroller.BringIntoView(box);
            ui.RunUntilIdle();
            Point start = UITest.CenterOf(box);
            ui.Drag(box, new Point(start.X + 40, start.Y + 30));
            ui.RunUntilIdle();
            Assert.AreEqual("Dropped, moved 40 by 30", TextOf(ui, "pointer-drag-status"));
        }
    }

    [TestMethod]
    public void ScrollDoubleClickAndContextRequestsAreReported()
    {
        (UITest ui, _) = Open("pointer");
        using (ui)
        {
            Node area = ui.FindByTestId("pointer-scroll-area");
            ui.Scroll(area, 0, 12);
            ui.RunUntilIdle();
            StringAssert.StartsWith(TextOf(ui, "pointer-scroll-status"), "1 events; the last: dx 0, dy 12");

            Node target = ui.FindByTestId("pointer-double-target");
            Scroller.BringIntoView(target);
            ui.RunUntilIdle();
            ui.DoubleClick(target);
            Assert.AreEqual("2 clicks, 1 double clicks", TextOf(ui, "pointer-double-status"));

            Node events = ui.FindByTestId("pointer-events-area");
            Scroller.BringIntoView(events);
            ui.RunUntilIdle();
            ui.RightClick(events);
            StringAssert.StartsWith(TextOf(ui, "pointer-events-status"), "Released the secondary button at ");

            Node context = ui.FindByTestId("pointer-context-target");
            ui.RightClick(context);
            ui.RunUntilIdle();
            StringAssert.StartsWith(TextOf(ui, "pointer-context-status"), "From the pointer at ");
            ui.Focus(context);
            ui.Press(NamedKey.F10, KeyModifiers.Shift);
            ui.RunUntilIdle();
            Assert.AreEqual("From the keyboard", TextOf(ui, "pointer-context-status"));
        }
    }

    private static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }
}
