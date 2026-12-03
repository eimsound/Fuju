using Fuju.Testing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Dialogs as a modal overlay of their window: the awaited result, keys, focus trapped and restored, input blocked.</summary>
[TestClass]
public sealed class ContentDialogTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Ui : IDisposable
    {
        public Ui(ContentDialog dialog)
        {
            Harness = Harness.Open(() => Column(
                Ask = Button("Ask", async () => Results.Add(await Dialog.Show(dialog))),
                Behind = Button("Behind", () => BehindClicks++)), 600, 500);
        }

        public Harness Harness { get; }

        public StackLayout Ask { get; private set; } = null!;

        public StackLayout Behind { get; private set; } = null!;

        public List<ContentDialogResult> Results { get; } = [];

        public int BehindClicks;

        public OverlayLayers? Overlays => Harness.Host.Layers as OverlayLayers;

        public Node Root => Overlays!.Roots[^1];

        public void Open()
        {
            Harness.Window.Click(Ask);
            Harness.Pump();
        }

        public void Dispose() => Harness.Dispose();
    }

    private static ContentDialog Save(Signal<bool>? canSave = null) => new()
    {
        Title = "Save changes?",
        Content = () => Text("Your edits will be lost.").Wrap(),
        PrimaryButtonText = "Save",
        SecondaryButtonText = "Don't save",
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Primary,
        IsPrimaryButtonEnabled = canSave is null ? null : () => canSave.Value,
    };

    [TestMethod]
    public void EnterPressesTheDefaultButtonAndFocusReturns()
    {
        using var ui = new Ui(Save());
        ui.Ask.Focus();
        ui.Open();
        Assert.HasCount(1, ui.Overlays!.Roots);
        Node focused = ui.Harness.Host.FocusedNode!;
        Assert.IsTrue(ui.Root.IsAncestorOrSelf(focused), "focus is in the dialog");
        Assert.AreEqual("Save", ((TextNode)focused.Children[0]).Content, "the default button, the content having nothing focusable");
        ui.Harness.Window.Press(Key.Enter);
        ui.Harness.Pump();
        CollectionAssert.AreEqual(new[] { ContentDialogResult.Primary }, ui.Results);
        Assert.IsEmpty(ui.Overlays.Roots, "gone after its exit");
        Assert.AreEqual(ui.Ask, ui.Harness.Host.FocusedNode, "focus is back");
    }

    [TestMethod]
    public void EscapeClosesWithNoneAndADisabledDefaultIgnoresEnter()
    {
        var canSave = new Signal<bool>(false);
        using var ui = new Ui(Save(canSave));
        ui.Open();
        ui.Harness.Window.Click(5, 490); // On the smoke: focus stays on the dialog, on no button.
        ui.Harness.Window.Press(Key.Enter);
        ui.Harness.Pump();
        Assert.IsEmpty(ui.Results, "the default (primary) button is disabled");
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        CollectionAssert.AreEqual(new[] { ContentDialogResult.None }, ui.Results);
    }

    [TestMethod]
    public void TheWindowBehindTakesNoInputAndTabStaysInside()
    {
        using var ui = new Ui(Save());
        ui.Open();
        ui.Harness.Window.Click(ui.Behind);
        ui.Harness.Pump();
        Assert.AreEqual(0, ui.BehindClicks);
        Assert.IsFalse(ui.Behind.InteractionState!.IsHovered);
        Assert.IsEmpty(ui.Results);

        // A press on the smoke keeps focus in the dialog, and Tab cycles through its three buttons.
        ui.Harness.Window.Click(5, 490);
        for (int i = 0; i < 4; i++)
        {
            ui.Harness.Window.Tab();
            Assert.IsTrue(ui.Root.IsAncestorOrSelf(ui.Harness.Host.FocusedNode), "Tab " + i);
        }
    }

    [TestMethod]
    public void OneDialogAtATimeAndClosingTheWindowCompletesWithNone()
    {
        using var ui = new Ui(Save());
        ui.Open();
        Assert.ThrowsExactly<InvalidOperationException>(() => Dialog.Show(ui.Ask, Save()));
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        ContentDialogOperation second = Dialog.Show(ui.Ask, Save());
        ui.Harness.Pump();
        ui.Harness.Window.Close();
        ui.Harness.Pump();
        Assert.IsTrue(second.IsCompleted);
        Assert.AreEqual(ContentDialogResult.None, second.Result, "the window closed under it");
    }
}
