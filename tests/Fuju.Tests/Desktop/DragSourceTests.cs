using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>Drag sources on the fake platform: the threshold, the drag image, lazy data, drags within the application, results.</summary>
[TestClass]
public sealed class DragSourceTests
{
    private static readonly DataFormat Card = DataFormat.Custom("com.example.card");
    private static readonly Color Red = Color.Rgb(200, 0, 0);

    private sealed class CardModel(string title)
    {
        public string Title { get; } = title;
    }

    [TestMethod]
    public void APressThatStaysWithinTheThresholdClicksAndStartsNoDrag()
    {
        int clicks = 0, starts = 0;
        StackLayout source = null!;
        using var ui = Harness.Open(() => source = Stack().Width(100).Height(50).Clickable(() => clicks++)
            .DragSource(() =>
            {
                starts++;
                return new DragContent { Text = () => "x" };
            }));

        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Window.Move(12, 12);
        ui.Window.Up(12, 12);
        Assert.AreEqual(1, clicks);
        Assert.AreEqual(0, starts);
        Assert.AreEqual(0, ui.Window.BeginDragCalls);
        _ = source;
    }

    [TestMethod]
    public void TheDragStartsAtTheThresholdEndsThePressAndDrawsTheNode()
    {
        int clicks = 0;
        StackLayout source = null!;
        using var ui = Harness.Open(() => Column(
            Stack().Width(100).Height(20),
            source = Stack().Width(100).Height(50).Background(Red).Clickable(() => clicks++)
                .DragSource(() => new DragContent { Text = () => "x" })), scale: 2);

        ui.Window.Move(10, 30);
        ui.Window.Down(10, 30);
        ui.Window.Move(12, 32);
        Assert.AreEqual(0, ui.Window.BeginDragCalls, "Below the threshold.");
        ui.Window.Move(14, 30);
        Assert.AreEqual(1, ui.Window.BeginDragCalls, "At the threshold.");
        ui.Window.Up(14, 30);
        Assert.AreEqual(0, clicks, "The press ended when the drag started.");

        DragImage image = ui.Window.LastDragImage;
        Assert.AreEqual(new PixelSize(200, 100), image.Size, "The node's size at the window's scale.");
        Assert.AreEqual(2f, image.Scale);
        Assert.AreEqual(new Point(10, 10), image.Hotspot, "Where the press was, on the node.");
        Assert.HasCount(200 * 100 * 4, image.Pixels);
        Quad quad = ui.Renderer.LastOffscreenScene!.Quads.ToArray()[0];
        Assert.AreEqual(Red, quad.Background);
        Assert.AreEqual(0f, quad.Bounds.X, "Drawn at the origin of its own target.");
        Assert.AreEqual(0f, quad.Bounds.Y);
        Assert.AreEqual(200f, quad.Bounds.Width);
        _ = source;
    }

    [TestMethod]
    public void TheWindowPaintsTheDraggedNodeCorrectlyAfterItsImageWasRendered()
    {
        var colour = new Signal<Color>(Red);
        using var ui = Harness.Open(() => Column(
            Stack().Width(100).Height(20).Background(Color.Rgb(0, 0, 200)),
            Stack(Text("Card")).Width(100).Height(50).Background(colour).DragSource(() => new DragContent { Text = () => "x" })));
        ui.Window.Move(10, 30);
        ui.Window.Down(10, 30);
        ui.Window.Move(30, 30);
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        ui.Settle();

        colour.Value = Color.Rgb(0, 200, 0);
        ui.Settle();
        DropTargetTests.AssertSameAsFullRepaint(ui, "after the drag image");
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        DropTargetTests.AssertSameAsFullRepaint(ui, "mirrored after the drag image");
    }

    [TestMethod]
    public void StartReturningNullStartsNoDrag()
    {
        using var ui = Harness.Open(() => Stack().Width(100).Height(50).DragSource(() => null));
        ui.Window.Down(10, 10);
        ui.Window.Move(40, 10);
        Assert.AreEqual(0, ui.Window.BeginDragCalls);
    }

    [TestMethod]
    public void ADropWithinTheApplicationHandsOverTheObjectWithoutSerialising()
    {
        var card = new CardModel("Ace");
        int values = 0, serialised = 0, texts = 0;
        object? hovered = null, dropped = null;
        string? text = null;
        byte[] Serialize(object value)
        {
            serialised++;
            return [1, 2, 3];
        }

        DragResult? result = null;
        using var ui = Harness.Open(() => Row(
            Stack().Width(100).Height(50).DragSource(
                () => new DragContent { Text = () => { texts++; return "Ace"; } }.Add(Card, () => { values++; return card; }, Serialize),
                r => result = r),
            Stack().Width(100).Height(50).DropTarget(DragEffects.Move | DragEffects.Copy, Card)
                .OnDragEnter(e => hovered = e.Data.GetLocal(Card))
                .OnDrop(async e =>
                {
                    dropped = e.Data.GetLocal(Card);
                    text = await e.Data.GetTextAsync();
                })));

        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        IPlatformDragSource source = ui.Window.ActiveDrag!;
        Assert.AreEqual(0, values + texts, "Nothing is provided when the drag starts.");
        CollectionAssert.AreEqual(new[] { Card, DataFormat.Text }, source.Formats);

        // The platform recognises its own drag and hands the source back, as Windows and macOS do.
        Assert.AreEqual(DragEffects.Move, ui.Window.DragEnter(new TestDragData(source), 150, 10, source.AllowedEffects));
        Assert.AreSame(card, hovered, "The object is visible while the drag hovers.");
        Assert.AreEqual(DragEffects.Move, ui.Window.DropAt(150, 10, source.AllowedEffects));
        ui.Pump();
        ui.Window.EndDrag(DragEffects.Move);

        Assert.AreSame(card, dropped);
        Assert.AreEqual("Ace", text);
        Assert.AreEqual(1, values, "The object is provided once per drag.");
        Assert.AreEqual(0, serialised, "Nothing crosses a serialiser within the process.");
        Assert.AreEqual(0, ((DragSession)source).Serializations);
        Assert.AreEqual(new DragResult(DragEffects.Move), result);
    }

    [TestMethod]
    public void ATargetInAnotherProcessGetsLazilyProvidedAndSerialisedData()
    {
        var card = new CardModel("Ace");
        int values = 0, files = 0;
        using var ui = Harness.Open(() => Stack().Width(100).Height(50).DragSource(() =>
            new DragContent
                {
                    Files = () => { files++; return ["/tmp/a.txt"]; },
                    Url = () => "https://example.com/",
                    AllowedEffects = DragEffects.Copy,
                }
                .Add(Card, () => { values++; return card; }, v => System.Text.Encoding.UTF8.GetBytes(((CardModel)v).Title))
                .Add(DataFormat.Custom("com.example.local-only"), () => card)));

        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        IPlatformDragSource source = ui.Window.ActiveDrag!;
        Assert.AreEqual(DragEffects.Copy, source.AllowedEffects);
        Assert.IsTrue(source.IsExportable(Card));
        Assert.IsFalse(source.IsExportable(DataFormat.Custom("com.example.local-only")), "No serialiser: offered within the process only.");
        Assert.IsFalse(source.IsExportable(DataFormat.Text));
        Assert.IsNull(source.Provide(DataFormat.Custom("com.example.local-only")));

        Assert.AreEqual(0, files);
        CollectionAssert.AreEqual(new[] { "/tmp/a.txt" }, (string[])source.Provide(DataFormat.Files)!);
        Assert.AreEqual(1, files);
        Assert.AreEqual("https://example.com/", source.Provide(DataFormat.Url));
        CollectionAssert.AreEqual("Ace"u8.ToArray(), (byte[])source.Provide(Card)!);
        CollectionAssert.AreEqual("Ace"u8.ToArray(), (byte[])source.Provide(Card)!);
        Assert.AreEqual(1, values, "The object is provided once and serialised for each read.");
        Assert.AreEqual(2, ((DragSession)source).Serializations);
    }

    [TestMethod]
    public void AFailingProviderGivesNothingAndIsReported()
    {
        using var ui = Harness.Open(() => Stack().Width(100).Height(50).DragSource(() =>
            new DragContent { Text = () => throw new FormatException("provider") }));
        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        Assert.IsNull(ui.Window.ActiveDrag!.Provide(DataFormat.Text), "The exception does not reach the platform.");
        Assert.ThrowsExactly<FormatException>(() => ui.Pump());
    }

    [TestMethod]
    public void TheResultIsReportedOnceAndACancelledDragReportsNone()
    {
        var results = new List<DragResult>();
        using var ui = Harness.Open(() => Stack().Width(100).Height(50).DragSource(() => new DragContent { Text = () => "x" }, results.Add));
        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        IPlatformDragSource first = ui.Window.ActiveDrag!;
        ui.Window.EndDrag(DragEffects.None);
        first.Ended(DragEffects.Copy);
        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].IsCancelled);

        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        Assert.AreEqual(2, ui.Window.BeginDragCalls, "A new drag can start once the last one ended.");
        ui.Window.EndDrag(DragEffects.Copy);
        Assert.AreEqual(DragEffects.Copy, results[1].Effect);
    }

    [TestMethod]
    public void NoSecondDragStartsWhileOneIsInProgress()
    {
        using var ui = Harness.Open(() => Row(
            Stack().Width(100).Height(50).DragSource(() => new DragContent { Text = () => "a" }),
            Stack().Width(100).Height(50).DragSource(() => new DragContent { Text = () => "b" })));
        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        ui.Window.Down(150, 10);
        ui.Window.Move(170, 10);
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        ui.Window.EndDrag(DragEffects.None);
    }

    [TestMethod]
    public void TheImageOfANodeInsideAStyledParentInheritsItsForeground()
    {
        TextNode label = null!;
        Color foreground = Color.Rgb(1, 2, 3);
        using var ui = Harness.Open(() => Column(label = Text("Drag me").DragSource(() => new DragContent { Text = () => "x" })).Foreground(foreground));
        Point center = UITest.CenterOf(label);
        ui.Window.Down(center.X, center.Y);
        ui.Window.Move(center.X + 20, center.Y);
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        Assert.IsFalse(ui.Window.LastDragImage.IsEmpty);
        MonoSprite[] glyphs = ui.Renderer.LastOffscreenScene!.MonoSprites.ToArray();
        Assert.IsGreaterThan(0, glyphs.Length);
        Assert.AreEqual(foreground, glyphs[0].Color, "The text takes the colour its parent gives it, as in the window.");
        ui.Window.EndDrag(DragEffects.None);
    }

    // ---- With .Draggable(...): one tracker per node, the last applied ----

    [TestMethod]
    public void ADragSourceAppliedAfterDraggableReplacesIt()
    {
        var phases = new List<DragPhase>();
        using var ui = Harness.Open(() => Stack().Width(100).Height(50)
            .Draggable(e => phases.Add(e.Phase), threshold: 2)
            .DragSource(() => new DragContent { Text = () => "x" }));
        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        Assert.AreEqual(1, ui.Window.BeginDragCalls, "The system drag starts.");
        Assert.IsEmpty(phases, "The replaced .Draggable is never called.");
        ui.Window.EndDrag(DragEffects.None);
    }

    [TestMethod]
    public void DraggableAppliedAfterADragSourceReplacesIt()
    {
        int starts = 0, clicks = 0;
        var phases = new List<DragPhase>();
        using var ui = Harness.Open(() => Stack().Width(100).Height(50).Clickable(() => clicks++)
            .DragSource(() =>
            {
                starts++;
                return new DragContent { Text = () => "x" };
            })
            .Draggable(e => phases.Add(e.Phase), threshold: 2));
        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Window.Move(30, 10);
        ui.Window.Up(30, 10);
        Assert.AreEqual(0, starts, "The replaced drag source is never asked for content.");
        Assert.AreEqual(0, ui.Window.BeginDragCalls);
        CollectionAssert.AreEqual(new[] { DragPhase.Started, DragPhase.Ended }, phases);
        Assert.AreEqual(0, clicks, "The drag replaced the click, as .Draggable's threshold does.");
    }

    [TestMethod]
    public void NestedDraggableAndDragSourceTheInnermostPressedNodeTakesThePress()
    {
        var outerPhases = new List<DragPhase>();
        var innerPhases = new List<DragPhase>();
        int outerStarts = 0;
        using var ui = Harness.Open(() => Row(
            // A card dragged out of the window by its body, moved within it by its handle.
            Stack(Stack().Width(20).Height(50).Draggable(e => innerPhases.Add(e.Phase)))
                .Width(100).Height(50)
                .DragSource(() =>
                {
                    outerStarts++;
                    return new DragContent { Text = () => "card" };
                }),
            // And the other way round: a draggable panel with a part that starts a system drag.
            Stack(Stack().Width(20).Height(50).DragSource(() => new DragContent { Text = () => "part" }))
                .Width(100).Height(50).Draggable(e => outerPhases.Add(e.Phase))));

        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Window.Move(40, 10);
        ui.Window.Up(40, 10);
        CollectionAssert.AreEqual(new[] { DragPhase.Started, DragPhase.Moved, DragPhase.Ended }, innerPhases);
        Assert.AreEqual(0, outerStarts);
        Assert.AreEqual(0, ui.Window.BeginDragCalls);

        ui.Window.Move(60, 10);
        ui.Window.Down(60, 10);
        ui.Window.Move(90, 10);
        Assert.AreEqual(1, outerStarts, "Pressed outside the handle: the card's drag source.");
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        ui.Window.EndDrag(DragEffects.None);

        ui.Window.Move(110, 10);
        ui.Window.Down(110, 10);
        ui.Window.Move(140, 10);
        Assert.AreEqual(2, ui.Window.BeginDragCalls, "The part's system drag.");
        Assert.IsEmpty(outerPhases, "The panel's .Draggable never had the press.");
        ui.Window.EndDrag(DragEffects.None);
    }

    [TestMethod]
    public void ADisabledDragSourceStartsNoDragAndItsPressGoesNowhereElse()
    {
        var enabled = new Signal<bool>(false);
        var phases = new List<DragPhase>();
        using var ui = Harness.Open(() => Stack(Stack().Width(100).Height(50).Enabled(enabled)
            .DragSource(() => new DragContent { Text = () => "x" })).Draggable(e => phases.Add(e.Phase)));
        ui.Window.Down(10, 10);
        ui.Window.Move(40, 10);
        ui.Window.Up(40, 10);
        Assert.AreEqual(0, ui.Window.BeginDragCalls);
        Assert.IsEmpty(phases, "As for .Draggable, a disabled behaviour takes the press and ignores it.");

        enabled.Value = true;
        ui.Settle();
        ui.Window.Down(10, 10);
        ui.Window.Move(40, 10);
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        ui.Window.EndDrag(DragEffects.None);
    }
}
