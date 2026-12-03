using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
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
            Assert.IsNotNull(FindElement(tree, SemanticRole.MenuItem, "Properties"));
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
        ColumnLayout rootCol = (ColumnLayout)popup.Root!.Children[0];
        Node secondaryMenu = rootCol.Children[1];
        Node selectAllItem = secondaryMenu.Children[1].Children[1].Children[0];
        ui.Window.Popups[0].Click(selectAllItem);
        ui.Pump();
        Assert.AreEqual("Select All", lastAction);
        Assert.AreSame(expectedScope, actionScope);
        Assert.IsEmpty(ui.Window.Popups);
    }
}
