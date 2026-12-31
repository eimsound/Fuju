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
    public void ADialogTakesTheWindowsThemeAndTheDirectionAndLanguageOfItsOpener()
    {
        StackLayout ask = null!, box = null!;
        var language = new Signal<UiLocale>(new UiLocale("de-DE"));
        using var ui = Harness.Open(() => Column(
            Stack(ask = Button("Ask", () => _ = Dialog.Show(new ContentDialog
            {
                Title = "Title",
                CloseButtonText = "Close",
                Content = () => box = Stack().Width(40).Height(20).Background(FluentColors.SolidBackgroundFillColorBase),
            }))).Theme(Theme.Dark).Direction(LayoutDirection.RightToLeft).Provide(UiLocale.Key, () => language.Value)).Theme(Theme.Light), 600, 500);
        AppTheme.ReducesMotion = true;
        ui.Window.Click(ask);
        ui.Settle();
        Rect at = box.BoundsInWindow;
        Color light = Theme.Light.Get(FluentColors.SolidBackgroundFillColorBase);
        Assert.AreNotEqual(light, Theme.Dark.Get(FluentColors.SolidBackgroundFillColorBase));
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Bounds == at && q.Background == light), "light, as the window is");
        Assert.IsTrue(box.IsRightToLeft);
        Assert.AreEqual("de-DE", UiLocale.At(box).Language);
        language.Value = new UiLocale("fr-FR");
        ui.Settle();
        Assert.AreEqual("fr-FR", UiLocale.At(box).Language, "followed while it is open");
    }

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
    public void CodeClosesTheDialogUnlessClosingKeepsItOpen()
    {
        bool keep = true;
        var asked = new List<ContentDialogResult>();
        using var ui = new Ui(Save());
        ContentDialogOperation shown = Dialog.Show(ui.Ask, new ContentDialog
        {
            Title = "Connecting",
            Closing = e =>
            {
                asked.Add(e.Result);
                e.Cancel = keep;
            },
        });
        ui.Harness.Pump();
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        Assert.IsFalse(shown.IsCompleted);

        keep = false;
        shown.Close(ContentDialogResult.Secondary);
        ui.Harness.Pump();
        Assert.IsTrue(shown.IsCompleted);
        Assert.AreEqual(ContentDialogResult.Secondary, shown.Result);
        Assert.IsEmpty(ui.Overlays!.Roots);
        CollectionAssert.AreEqual(new[] { ContentDialogResult.None, ContentDialogResult.Secondary }, asked);
        shown.Close();
        Assert.HasCount(2, asked, "a closed dialog is not asked again");
    }

    [TestMethod]
    public void AButtonsHandlerCanKeepTheDialogOpenNowOrLater()
    {
        int presses = 0, closePresses = 0;
        bool cancel = true;
        ContentDialogDeferral? deferral = null;
        ContentDialogButtonClickEventArgs? args = null;
        using var ui = new Ui(new ContentDialog
        {
            PrimaryButtonText = "Sign in",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            PrimaryButtonClick = e =>
            {
                presses++;
                e.Cancel = cancel;
                if (!cancel)
                {
                    args = e;
                    deferral = e.GetDeferral();
                }
            },
            CloseButtonClick = _ => closePresses++,
        });
        ui.Open();
        ui.Harness.Window.Press(Key.Enter);
        ui.Harness.Pump();
        Assert.AreEqual(1, presses);
        Assert.IsEmpty(ui.Results, "cancelled");

        cancel = false;
        ui.Harness.Window.Press(Key.Enter);
        ui.Harness.Pump();
        ui.Harness.Window.Press(Key.Enter);
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        Assert.AreEqual(2, presses, "presses wait for the deferral");
        Assert.AreEqual(0, closePresses);
        Assert.IsEmpty(ui.Results);

        args!.Cancel = true;
        deferral!.Complete();
        ui.Harness.Pump();
        Assert.IsEmpty(ui.Results, "cancelled once the work was done");

        ui.Harness.Window.Press(Key.Enter);
        deferral!.Complete();
        ui.Harness.Pump();
        CollectionAssert.AreEqual(new[] { ContentDialogResult.Primary }, ui.Results);
    }

    [TestMethod]
    public void EscapePressesTheCloseButton()
    {
        int closePresses = 0;
        using var ui = new Ui(new ContentDialog { CloseButtonText = "Cancel", CloseButtonClick = e => e.Cancel = ++closePresses == 1 });
        ui.Open();
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        Assert.IsEmpty(ui.Results);
        ui.Harness.Window.Press(Key.Escape);
        ui.Harness.Pump();
        Assert.AreEqual(2, closePresses);
        CollectionAssert.AreEqual(new[] { ContentDialogResult.None }, ui.Results);
    }

    [TestMethod]
    public void ADialogIsAsWideAsItsContentBetween320And548()
    {
        var width = new Signal<float>(100);
        Node content = null!;
        using var ui = new Ui(new ContentDialog
        {
            Title = "Title",
            CloseButtonText = "Close",
            Content = () => Column(content = Stack().Width(() => width.Value).Height(10), Stack().Height(1))
                .AlignItems(Align.Stretch),
        });
        ui.Harness.Window.Resize(new Size(1000, 500), 1);
        ui.Open();
        Node card = ui.Root.Children[0];
        Assert.AreEqual(320, card.Bounds.Size.Width, "the least width");
        Assert.AreEqual(320 - 48, content.Parent!.Children[1].Bounds.Size.Width, "content stretches across it");

        width.Value = 400;
        ui.Harness.Pump();
        Assert.AreEqual(400 + 48, card.Bounds.Size.Width, "as wide as the content needs");

        width.Value = 700;
        ui.Harness.Pump();
        Assert.AreEqual(548, card.Bounds.Size.Width, "the greatest width");
    }

    [TestMethod]
    public void ALongTextWrapsAtTheGreatestWidthAndLongButtonsWidenTheDialog()
    {
        using (var ui = new Ui(new ContentDialog
        {
            Content = () => Text(string.Join(' ', Enumerable.Repeat("words", 60))).Wrap(),
            CloseButtonText = "Close",
        }))
        {
            ui.Harness.Window.Resize(new Size(1000, 500), 1);
            ui.Open();
            Assert.AreEqual(548, ui.Root.Children[0].Bounds.Size.Width);
        }

        using var buttons = new Ui(new ContentDialog
        {
            PrimaryButtonText = "Discard every change and leave",
            SecondaryButtonText = "No",
            CloseButtonText = "Cancel",
        });
        buttons.Harness.Window.Resize(new Size(1000, 500), 1);
        buttons.Open();
        var texts = new List<TextNode>();
        CollectTexts(buttons.Root, texts);
        Node card = buttons.Root.Children[0];
        Assert.IsTrue(card.Bounds.Size.Width > 320, "widened for the longest button in equal columns");
        Node first = texts[0].Parent!, last = texts[2].Parent!;
        Assert.AreEqual(first.Bounds.Size.Width, last.Bounds.Size.Width, 1, "equal columns");
        Assert.IsTrue(first.Bounds.Size.Width >= texts[0].Bounds.Size.Width, "nothing is cut off");
    }

    private static void CollectTexts(Node node, List<TextNode> into)
    {
        if (node is TextNode text)
            into.Add(text);
        foreach (Node child in node.Children)
            CollectTexts(child, into);
    }

    [TestMethod]
    public void TrackedTextsFollowAndTheWidthCanBeRaised()
    {
        var text = new Signal<string>("Saving");
        StackLayout content = null!;
        using var ui = new Ui(new ContentDialog
        {
            TitleContent = Slot(() => text.Value),
            CloseButtonTextContent = Slot(() => text.Value + " close"),
            Content = () => content = Stack().Width(700).Height(10),
            MaxWidth = 800,
        });
        ui.Harness.Window.Resize(new Size(1000, 500), 1);
        ui.Open();
        ui.Harness.Pump();
        text.Value = "Saved";
        ui.Harness.Pump();
        var texts = new List<string>();
        Collect(ui.Root, texts);
        CollectionAssert.AreEqual(new[] { "Saved", "Saved close" }, texts);
        Assert.AreEqual(700 + 48, ui.Root.Children[0].Bounds.Size.Width, "wider than 548");
        Assert.AreEqual(700, content.Bounds.Size.Width);
    }

    [TestMethod]
    public void AScrollerInsideKeepsItsPlaceWhenTheDialogIsLaidOutAgain()
    {
        string paragraph = string.Join(' ', Enumerable.Repeat("words that wrap", 200));
        var note = new Signal<string>("Short");
        ScrollViewNode texts = null!;
        ListNode<int, int> list = null!;
        TextEditorNode area = null!;
        using var ui = new Ui(new ContentDialog
        {
            TitleContent = Slot(() => note.Value),
            CloseButtonText = "Close",
            Content = () => Column(
                Text(() => note.Value).Wrap(),
                (texts = ScrollView(Text(paragraph).Wrap())).Height(80),
                (list = List(() => Enumerable.Range(0, 50), static i => i, i => Text(i + " " + paragraph[..300]).Wrap())).Height(80),
                area = TextArea(paragraph).Height(80)),
        });
        ui.Harness.Window.Resize(new Size(800, 800), 1);
        ui.Open();
        ui.Harness.Pump();
        texts.ScrollTo(0, 200);
        list.ScrollTo(0, 700);
        area.View.ScrollTo(0, 150);
        ui.Harness.Pump();
        float textsAt = texts.ScrollOffset.Y, listAt = list.ScrollOffset.Y, areaAt = area.ScrollOffset.Y;
        Assert.AreEqual((200, 150), (textsAt, areaAt));
        note.Value = "Longer, so that the dialog is laid out again";
        ui.Harness.Pump();
        ui.Harness.Window.Resize(new Size(810, 800), 1);
        ui.Harness.Pump();
        Assert.AreEqual((textsAt, listAt, areaAt), (texts.ScrollOffset.Y, list.ScrollOffset.Y, area.ScrollOffset.Y));
    }

    [TestMethod]
    public void AScrollerInsideOpensAtTheOffsetItsStateGives()
    {
        string paragraph = string.Join(' ', Enumerable.Repeat("words that wrap", 200));
        Signal<Point> texts = new(new(0, 200)), rows = new(new(0, 700)), note = new(new(0, 150));
        ScrollViewNode view = null!;
        ListNode<int, int> list = null!;
        TextEditorNode area = null!;
        using var ui = new Ui(new ContentDialog
        {
            CloseButtonText = "Close",
            Content = () => Column(
                (view = ScrollView(Text(paragraph).Wrap()).ScrollOffset(() => texts.Value, at => texts.Value = at)).Height(80),
                (list = List(() => Enumerable.Range(0, 50), static i => i, i => Text(i + " " + paragraph[..300]).Wrap())
                    .ScrollOffset(() => rows.Value, at => rows.Value = at)).Height(80),
                (area = TextArea(paragraph).ScrollOffset(() => note.Value, at => note.Value = at)).Height(80)),
        });
        ui.Harness.Window.Resize(new Size(800, 800), 1);
        ui.Open();
        ui.Harness.Pump();
        Assert.AreEqual((200, 700, 150), (view.ScrollOffset.Y, list.ScrollOffset.Y, area.ScrollOffset.Y));
        Assert.AreEqual((200, 700, 150), (texts.Value.Y, rows.Value.Y, note.Value.Y));
    }

    [TestMethod]
    public void TheShortFormsCloseButtonCanFollowItsStateOrBeLeftOut()
    {
        var close = new Signal<string>("Later");
        StackLayout ask = null!, bare = null!;
        using var two = Harness.Open(() => Column(
            ask = Button("Ask", () => _ = Dialog.Show("Title", "Text", "Ok", null, Slot(() => close.Value))),
            bare = Button("Bare", () => _ = Dialog.Show("Title", "Text", "Ok", null, (ContentSlot?)null))), 600, 500);
        AppTheme.ReducesMotion = true;
        two.Window.Click(ask);
        two.Settle();
        close.Value = "Not now";
        two.Settle();
        var texts = new List<string>();
        Collect(((OverlayLayers)two.Host.Layers!).Roots[^1], texts);
        CollectionAssert.AreEqual(new[] { "Title", "Text", "Ok", "Not now" }, texts);
    }

    private static void Collect(Node node, List<string> into)
    {
        if (node is TextNode text)
            into.Add(text.Content);
        foreach (Node child in node.Children)
            Collect(child, into);
    }
}
