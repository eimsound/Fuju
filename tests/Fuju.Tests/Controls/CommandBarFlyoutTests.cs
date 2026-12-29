using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class CommandBarFlyoutTests
{
    [TestMethod]
    public void StandardModeOpensExpandedAndTransientStartsCollapsedUntilMoreOrDown()
    {
        Node anchor = null!;
        using (var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            anchor = Button("Options", () => { }).CommandBarFlyout(
                [AppBarButton("Cut", () => { }, Glyphs.Checkmark)],
                [AppBarButton("Properties", () => { })],
                showMode: CommandBarFlyoutShowMode.Standard)), 400, 400))
        {
            CommandBarFlyoutBehaviour flyout = CommandBarFlyoutBehaviour.Of(anchor)!;
            ui.Window.Click(anchor);
            ui.Pump();

            Assert.IsTrue(flyout.IsOpen);
            Assert.IsTrue(flyout.IsExpanded);
            Assert.HasCount(1, ui.Window.Popups);
        }

        Node transientAnchor = null!;
        using (var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            transientAnchor = Button("Format", () => { }).CommandBarFlyout(
                [AppBarButton("Cut", () => { }, Glyphs.Checkmark)],
                [AppBarButton("Properties", () => { })],
                showMode: CommandBarFlyoutShowMode.Transient)), 400, 400))
        {
            CommandBarFlyoutBehaviour flyout = CommandBarFlyoutBehaviour.Of(transientAnchor)!;
            ui.Window.Click(transientAnchor);
            ui.Pump();

            Assert.IsTrue(flyout.IsOpen);
            Assert.IsFalse(flyout.IsExpanded);

            WindowHost popupHost = ui.Host.OpenPopupHosts[0];
            SemanticTree tree = popupHost.Semantics!;
            tree.Activate();
            ui.Settle();

            SemanticRecord more = FindElement(tree, SemanticRole.Button, ControlStrings.Current.More);
            Assert.AreEqual(SemanticProperties.False, more.Properties.Expanded);

            ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
            ui.Pump();

            Assert.IsTrue(flyout.IsExpanded);
            tree = popupHost.Semantics!;
            Assert.AreEqual(SemanticProperties.True, FindElement(tree, SemanticRole.Button, ControlStrings.Current.More).Properties.Expanded);
            FindElement(tree, SemanticRole.MenuItem, "Properties");
        }
    }

    [TestMethod]
    public void PrimaryToggleStaysOpenWhilePrimaryAndSecondaryActionsCloseAndInvokeInOwnerScope()
    {
        var bold = new Signal<bool>(false);
        string? lastAction = null;
        Scope? actionScope = null;
        Scope? expectedScope = null;
        Node anchor = null!;

        using var ui = Harness.Open(() =>
        {
            expectedScope = Scope.Current;
            return Column(
                Spacer().Height(150),
                anchor = Button("Edit", () => { }).CommandBarFlyout(
                    [
                        AppBarToggleButton("Bold", () => bold.Value, v =>
                        {
                            bold.Value = v;
                            actionScope = Scope.Current;
                        }, Glyphs.Checkmark),
                        AppBarButton("Copy", () =>
                        {
                            lastAction = "Copy";
                            actionScope = Scope.Current;
                        }, Glyphs.Clock),
                    ],
                    [
                        AppBarSeparator(),
                        AppBarButton("Select All", () =>
                        {
                            lastAction = "Select All";
                            actionScope = Scope.Current;
                        }),
                    ]));
        }, 400, 400);

        ui.Window.Click(anchor);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts[0];
        RowLayout primaryBar = (RowLayout)popup.Root!.Children[0].Children[0];
        Node boldBtn = primaryBar.Children[0];
        Node copyBtn = primaryBar.Children[1];

        ui.Window.Popups[0].Click(boldBtn);
        ui.Pump();
        Assert.IsTrue(bold.Value);
        Assert.AreSame(expectedScope, actionScope);
        Assert.HasCount(1, ui.Window.Popups, "Toggle button keeps flyout open.");

        ui.Window.Popups[0].Click(copyBtn);
        ui.Pump();
        Assert.AreEqual("Copy", lastAction);
        Assert.AreSame(expectedScope, actionScope);
        Assert.IsEmpty(ui.Window.Popups, "Primary button closes flyout.");

        ui.Window.Click(anchor);
        ui.Pump();
        popup = ui.Host.OpenPopupHosts[0];
        ui.Window.Popups[0].Click(Named(popup.Root!, "Select All"));
        ui.Pump();
        Assert.AreEqual("Select All", lastAction);
        Assert.AreSame(expectedScope, actionScope);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void CommandsFollowTheirSourceWhileOpenAndArrowsWalkThemInScreenOrder()
    {
        var rename = new Signal<bool>(false);
        var canShare = new Signal<bool>(false);
        AppBarButtonEntry copy = AppBarButton("Copy", () => { }), renameEntry = AppBarButton("Rename", () => { }), paste = AppBarButton("Paste", () => { });
        AppBarButtonEntry share = AppBarButton("Share", () => { }).Visible(() => canShare.Value);
        Node anchor = null!;
        using var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                () => rename.Value ? [copy, renameEntry, paste] : [copy, paste],
                () => [share])), 500, 400);
        ui.Window.Click(anchor);
        ui.Pump();
        CommandBarFlyoutBehaviour flyout = CommandBarFlyoutBehaviour.Of(anchor)!;
        Assert.IsFalse(flyout.IsExpanded, "Nothing to expand: the one secondary command is hidden.");
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        Node copyButton = Named(root, "Copy");
        Assert.IsTrue(copyButton.Focus());

        rename.Value = true;
        ui.Pump();
        Assert.AreSame(copyButton, Named(root, "Copy"));
        Assert.IsTrue(copyButton.IsFocused);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(Named(root, "Rename").IsFocused, "The new command is between the two it was put between.");

        canShare.Value = true;
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Pump();
        Assert.IsTrue(flyout.IsExpanded);
        Assert.IsTrue(Named(root, "Share").IsFocused);
    }

    [TestMethod]
    public void ACommandWithAMenuOpensItAndLeavesTheFlyoutOpen()
    {
        string? sorted = null;
        Node anchor = null!;
        using var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                [AppBarElement(() => Text("12 selected")), AppBarButton("Sort", () => [MenuFlyoutItem("By name", () => sorted = "name")])])), 500, 400);
        ui.Window.Click(anchor);
        ui.Pump();
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        MenuBehaviour sort = MenuBehaviour.Of(Named(root, "Sort"))!;
        sort.Open();
        ui.Pump();
        Assert.IsTrue(sort.IsOpen);
        ui.Window.Press(Key.FromNamed(NamedKey.Enter));
        ui.Pump();
        Assert.AreEqual("name", sorted);
        Assert.IsTrue(CommandBarFlyoutBehaviour.Of(anchor)!.IsOpen);
    }

    [TestMethod]
    public void LabelsFollowStateAndAnEntrysContainerIsItsButtonOrMenuRow()
    {
        var count = new Signal<int>(1);
        var configured = new List<Node>();
        Node anchor = null!;
        using var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                [
                    AppBarButton(Slot(() => $"Copy {count.Value}"), () => { }).ItemContainer(configured.Add),
                    AppBarButton("Cut", () => { }).ItemContainer(c => c.Enabled(false)),
                    AppBarButton(Slot(() => Text("B"), "Bold"), () => { }),
                ],
                [AppBarButton(Slot(() => $"Delete {count.Value}"), () => { }).ItemContainer(configured.Add)])), 500, 400);
        ui.Window.Click(anchor);
        ui.Pump();
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        Assert.HasCount(2, configured);
        Assert.AreSame(Named(root, "Copy 1"), configured[0]);
        Assert.AreSame(Named(root, "Delete 1"), configured[1]);
        count.Value = 2;
        ui.Pump();
        Assert.AreSame(Named(root, "Copy 2"), configured[0]);
        Assert.AreSame(Named(root, "Delete 2"), configured[1]);

        Assert.IsTrue(configured[0].Focus());
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(Named(root, "B").IsFocused, "The arrows skip a command disabled through its container.");
    }

    [TestMethod]
    public void TheSecondaryCommandsSlideOutAndBackAndWearTheDesignsSurface()
    {
        Fuju.Theming.Design previous = AppTheme.Design;
        var popups = new PlainPopups();
        AppTheme.Design = new PlainDesign(popups);
        try
        {
            Node anchor = null!;
            using var ui = Fuju.Testing.UITest.Mount(() => Column(
                Spacer().Height(150),
                anchor = Button("Edit", () => { }).CommandBarFlyout(
                    [AppBarButton("Copy", () => { })], [AppBarButton("Delete", () => { })], showMode: CommandBarFlyoutShowMode.Transient)), new Size(400, 400));
            CommandBarFlyoutBehaviour flyout = CommandBarFlyoutBehaviour.Of(anchor)!;
            ui.Click(anchor);
            ui.RunAnimations();
            Node root = flyout.Popup.Popup!.Root!;
            Node delete = Named(root, "Delete");
            Assert.AreEqual(1, popups.SurfacesAsked);

            flyout.Expand();
            ui.RunUntilIdle();
            float start = delete.BoundsInWindow.Y;
            Assert.IsTrue(delete.IsEffectivelyVisible);
            ui.RunAnimations();
            Assert.IsGreaterThan(start, delete.BoundsInWindow.Y);

            flyout.Collapse();
            ui.RunUntilIdle();
            Assert.IsTrue(delete.IsEffectivelyVisible, "It slides back first.");
            ui.RunAnimations();
            Assert.IsFalse(delete.IsEffectivelyVisible);
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void TheFlyoutOpensOnItsPlacementsSideAndEdge()
    {
        Node anchor = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout([AppBarButton("Copy", () => { }), AppBarButton("Paste", () => { })], placement: FlyoutPlacement.BottomEnd)).AlignItems(Align.Start), new Size(600, 400));
        ui.Click(anchor);
        PopupNode popup = CommandBarFlyoutBehaviour.Of(anchor)!.Popup;
        Assert.AreEqual((PopupDirection.Below, PopupAlign.End), (popup.Options.Direction, popup.Options.Align));
    }

    [TestMethod]
    public void TheSecondaryCommandsHaveAMenusKeysAroundContentAndPastWhatIsHidden()
    {
        var hidden = new Signal<bool>(true);
        var swapped = new Signal<bool>(false);
        string? ran = null;
        AppBarButtonEntry delete = AppBarButton("Delete", () => ran = "Delete");
        AppBarButtonEntry secret = AppBarButton("Secret", () => { }).Visible(() => !hidden.Value);
        AppBarButtonEntry export = AppBarButton("Export", () => [MenuFlyoutItem("PDF", () => ran = "PDF")]);
        AppBarElementEntry content = AppBarElement(() => Text("12 selected"));
        AppBarButtonEntry select = AppBarButton("Select all", () => ran = "Select all");
        Node anchor = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                () => [AppBarButton("Copy", () => { })],
                () => swapped.Value ? [export, delete, content, select] : [delete, secret, export, content, select])), new Size(600, 500));
        ui.Click(anchor);
        Node root = CommandBarFlyoutBehaviour.Of(anchor)!.Popup.Popup!.Root!;
        Assert.IsTrue(Named(root, "Copy").Focus());
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.IsTrue(Named(root, "Delete").IsFocused);
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.IsTrue(Named(root, "Export").IsFocused, "The hidden command is passed.");
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.IsTrue(Named(root, "Select all").IsFocused, "On past the content.");
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.IsTrue(Named(root, "Delete").IsFocused, "Round to the first.");
        ui.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.IsTrue(Named(root, "Copy").IsFocused, "Up to the primary commands.");

        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Type("e");
        Assert.IsTrue(Named(root, "Export").IsFocused, "Typing finds a command.");
        swapped.Value = true;
        ui.RunUntilIdle();
        Assert.IsTrue(Named(root, "Export").IsFocused, "The command keeps focus as those around it change.");

        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Click(ui.FindByRole(SemanticRole.MenuItem, "PDF"));
        Assert.AreEqual("PDF", ran);
        Assert.IsFalse(CommandBarFlyoutBehaviour.Of(anchor)!.IsOpen);
    }

    [TestMethod]
    public void ThePrimaryRowIsOneTabStopAndSeparatorsAloneShowTheMoreButton()
    {
        Node anchor = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                [AppBarButton("Cut", () => { }), AppBarButton("Copy", () => { })], [AppBarSeparator()], showMode: CommandBarFlyoutShowMode.Transient)), new Size(400, 400));
        ui.Click(anchor);
        Node root = CommandBarFlyoutBehaviour.Of(anchor)!.Popup.Popup!.Root!;
        var more = (Node)ui.FindAccessible(SemanticRole.Button, ControlStrings.Current.More).Node!;
        Node cut = Named(root, "Cut"), copy = Named(root, "Copy");
        Assert.IsTrue(cut.Focus());
        ui.Tab();
        Assert.IsTrue(cut.IsFocused, "The row's one Tab stop.");
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(copy.IsFocused);
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(more.IsFocused);
    }

    [TestMethod]
    public void ASecondaryRowHasTheFlyoutsSpacing()
    {
        Node anchor = null!;
        Node line = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Spacer().Height(150),
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                [AppBarButton("Cut", () => { })],
                [AppBarToggleButton("Bold", () => true, _ => { }), AppBarSeparator().ItemContainer(c => line = c), AppBarButton("Delete", () => { })])), new Size(400, 400));
        ui.Click(anchor);
        ui.RunAnimations();
        Node root = CommandBarFlyoutBehaviour.Of(anchor)!.Popup.Popup!.Root!;
        Node row = Named(root, "Bold");
        Assert.AreEqual(9, line.BoundsInWindow.Height);
        float gap = ui.FindByText("Bold").BoundsInWindow.X - ui.Find(n => n is IconNode && row.IsAncestorOrSelf(n)).BoundsInWindow.Right;
        Assert.AreEqual(10, gap, 0.01f);
    }

    private sealed class PlainDesign(PopupPresenter popups) : FluentDesign
    {
        public override PopupPresenter Popups => popups;
    }

    private sealed class PlainPopups : FluentPopupPresenter
    {
        public int SurfacesAsked { get; private set; }

        public override Fuju.Styling.Style Surface
        {
            get
            {
                SurfacesAsked++;
                return base.Surface;
            }
        }
    }

    /// <summary>The clickable node around a text.</summary>
    private static Node Named(Node root, string text)
    {
        Node? node = Find(root);
        while (node is not null && node.InteractionState?.Click is null)
            node = node.Parent;
        return node ?? throw new AssertFailedException("No command says " + text + ".");

        Node? Find(Node under)
        {
            if (under is TextNode { Content: var own } && own == text)
                return under;
            foreach (Node child in under.Children)
            {
                if (Find(child) is { } found)
                    return found;
            }

            return null;
        }
    }
}
