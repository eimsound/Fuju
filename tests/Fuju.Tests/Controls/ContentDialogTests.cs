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

    [TestMethod]
    public void TheDialogIsCentredAndPaintedOverTheContentAndReplayEqualsARepaint()
    {
        using var ui = new Ui(Save());
        ui.Open();
        Node card = ui.Root.Children[0];
        Assert.AreEqual(300f, card.Position.X + (card.Size.Width / 2), 1f);
        Assert.IsGreaterThanOrEqualTo(320f, card.Size.Width);
        Assert.IsGreaterThanOrEqualTo(184f, card.Size.Height);

        // Hover a dialog button: only it repaints, and the frame equals a full repaint.
        Node save = ((Node)ui.Harness.Host.FocusedNode!);
        Point p = UITest.CenterOf(save);
        ui.Harness.Window.Move(p.X, p.Y);
        ui.Harness.Settle();
        var retained = ui.Harness.Scene.Quads.ToArray();
        ui.Harness.Host.InvalidatePaint();
        ui.Harness.Window.FrameAtSameTime();
        CollectionAssert.AreEqual(ui.Harness.Scene.Quads.ToArray(), retained);
    }

    private static (Node Card, Node Scroll, Node Commands) Measure(ContentDialog dialog, float width = 1280, float height = 900, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        ContentDialogOperation? operation = null;
        using UITest ui = UITest.Mount(new Window("Test", new Size(width, height), () => Button("Ask", () => operation = Dialog.Show(dialog))) { Direction = direction });
        ui.Click(ui.FindByText("Ask"));
        ui.RunAnimations();
        Node card = ui.Find(n => n.Children.Length > 0 && n.Children[0] is ScrollViewNode && n.Parent is StackLayout);
        return (card, card.Children[0], card.Children[^1]);
    }

    [TestMethod]
    public void AShortDialogIsAsTallAsItsContentAndItsMinimumAndTheCommandsStayAtTheBottom()
    {
        // WinUI sizes the dialog to its content between ContentDialogMinHeight (184) and ContentDialogMaxHeight (756).
        (Node card, Node scroll, Node commands) = Measure(new ContentDialog { Title = "Delete file?", Content = () => Text("Gone."), CloseButtonText = "Cancel" });
        Assert.IsLessThan(300f, card.Size.Height, "a title, a line and the commands");
        Assert.IsGreaterThanOrEqualTo(184f, card.Size.Height);
        Assert.AreEqual(card.Size.Height, commands.Position.Y + commands.Size.Height, 0.5f, "the commands end the card");
        Assert.AreEqual(scroll.Size.Height, commands.Position.Y, 0.5f, "the content above them");

        (Node bare, _, _) = Measure(new ContentDialog { Content = () => Text("x") });
        Assert.AreEqual(184f, bare.Size.Height, 0.5f, "the minimum, given to the content area");
    }

    [TestMethod]
    public void ALongDialogStopsAtItsMaximumOrTheWindowAndScrollsItsContent()
    {
        var dialog = new ContentDialog { Title = "Licence", Content = () => Column(Spacer().Height(2000)), CloseButtonText = "Close" };
        (Node card, Node scroll, Node commands) = Measure(dialog);
        Assert.AreEqual(756f, card.Size.Height, 0.5f);
        Assert.AreEqual(756f, commands.Position.Y + commands.Size.Height, 0.5f, "the commands stay inside the card");
        Assert.IsLessThan(756f, scroll.Size.Height);

        (Node small, _, Node smallCommands) = Measure(dialog, 600, 400);
        Assert.AreEqual(400f, small.Size.Height, 0.5f, "the window's height");
        Assert.AreEqual(400f, smallCommands.Position.Y + smallCommands.Size.Height, 0.5f);
    }

    [TestMethod]
    public void TheCardFillsItsWidthInBothDirections()
    {
        var dialog = new ContentDialog { Title = "Title", Content = () => Text("x"), PrimaryButtonText = "Yes", CloseButtonText = "No" };
        (Node ltr, Node scroll, Node commands) = Measure(dialog);
        (Node rtl, Node rtlScroll, Node rtlCommands) = Measure(dialog, direction: LayoutDirection.RightToLeft);
        Assert.AreEqual(ltr.Size, rtl.Size);
        Assert.AreEqual(ltr.Size.Width, scroll.Size.Width, 0.5f);
        Assert.AreEqual(ltr.Size.Width, commands.Size.Width, 0.5f);
        Assert.AreEqual(rtl.Size.Width, rtlScroll.Size.Width, 0.5f);
        Assert.AreEqual(rtl.Size.Width, rtlCommands.Size.Width, 0.5f);
    }

    [TestMethod]
    public void SecondaryCloseDefaultNoneAndReactivePrimaryButtonEnablementWorkCorrectly()
    {
        var canPrimary = new Signal<bool>(false);
        var note = new Signal<string>("draft");
        ContentDialogOperation? operation = null;

        ContentDialog CreateDialog() => new()
        {
            Title = "Unsaved work",
            Content = () => Column(Text("Save changes?"), TextField(() => note.Value, v => note.Value = v)),
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Discard",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.None,
            IsPrimaryButtonEnabled = () => canPrimary.Value,
        };

        using UITest ui = UITest.Mount(
            () => Button("Ask", () => operation = Dialog.Show(CreateDialog())),
            new Size(640, 480));

        // 1. DefaultButton.None: pressing Enter does not dismiss; disabled primary ignores click; Secondary returns Secondary.
        ui.Click(ui.FindByText("Ask"));
        Assert.IsNotNull(operation);
        Assert.IsFalse(operation.IsCompleted);

        ui.Window.Press(NamedKey.Enter);
        ui.RunUntilIdle();
        Assert.IsFalse(operation.IsCompleted, "DefaultButton.None ignores Enter");

        ui.Click(ui.FindByText("Save"));
        Assert.IsFalse(operation.IsCompleted, "disabled Primary button does not close dialog");

        ui.Click(ui.FindByText("Discard"));
        Assert.IsTrue(operation.IsCompleted);
        Assert.AreEqual(ContentDialogResult.Secondary, operation.Result);
        ui.Window.Wait(TimeSpan.FromMilliseconds(250));
        ui.RunUntilIdle();

        // 2. CloseButtonText returns None.
        operation = null;
        ui.Click(ui.FindByText("Ask"));
        Assert.IsNotNull(operation);
        ui.Click(ui.FindByText("Cancel"));
        Assert.IsTrue(operation.IsCompleted);
        Assert.AreEqual(ContentDialogResult.None, operation.Result);
        ui.Window.Wait(TimeSpan.FromMilliseconds(250));
        ui.RunUntilIdle();

        // 3. Reactive IsPrimaryButtonEnabled flips live to allow clicking Primary.
        operation = null;
        ui.Click(ui.FindByText("Ask"));
        Assert.IsNotNull(operation);
        canPrimary.Value = true;
        ui.RunUntilIdle();
        ui.Click(ui.FindByText("Save"));
        Assert.IsTrue(operation.IsCompleted);
        Assert.AreEqual(ContentDialogResult.Primary, operation.Result);
    }
}
