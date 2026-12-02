using System.Globalization;
using Fuju.Graphics;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// XDND on Xvfb with openbox: drops from another client (x11_dnd_peer, which sends the protocol's messages itself:
/// text, files, a custom format in a type list, its actions, a refusal), drags from the platform's window (xdotool's
/// pointer) to another of its windows and to the peer (with INCR for large data and the drag image on the screen),
/// cancelling with Escape, a drop target in a popup, and the threshold from an XSETTINGS manager.
/// </summary>
[TestClass]
public sealed class X11DragDropTests
{
    private sealed class Session : IDisposable
    {
        private readonly IDisposable _context;

        public Xvfb X { get; }
        public DragPeer Peer { get; }
        public LinuxPlatform Platform { get; }
        public X11Window Window { get; }
        public RecordingEvents Events { get; }
        public (int X, int Y) Origin { get; }

        public Session(Action<DragPeer>? beforeConnecting = null, int dpi = 0)
        {
            X = new Xvfb(dpi, windowManager: true);
            Peer = new DragPeer(X, x11: true);
            beforeConnecting?.Invoke(Peer);
            (Platform, Window, Events) = X11WindowTests.Open(X);
            _context = PlatformContext.Install(Platform);
            X11WindowTests.DrawAndSettle(Platform, Window, Events);
            (int X, int Y, int Width, int Height) placed = X.Geometry(Window.Id);
            X.XDoTool("windowmove " + Window.Id + " 20 20");
            // The move is done when the window has left where openbox placed it and stays where it went.
            (int X, int Y, int Width, int Height) last = placed;
            Pump(() =>
            {
                Thread.Sleep(20);
                (int X, int Y, int Width, int Height) now = X.Geometry(Window.Id);
                bool done = now != placed && now == last;
                last = now;
                return done;
            }, "the window was not moved");
            Origin = (last.X, last.Y);
        }

        public IPlatformDragDrop DragDrop => Window;

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        /// <summary>A pass of the loop, for events that have no condition to wait for.</summary>
        public void Settle() => Platform.Pump(() => false, 50);

        /// <summary>Opens the peer's window and moves it near a root position; returns its id and where its content is.</summary>
        public (uint Id, int X, int Y) PeerWindow(int x, int y)
        {
            Peer.Send(Platform, "window 200 150 dnd-peer");
            uint id = uint.Parse(Peer.WaitFor(Platform, "window ")[7..], CultureInfo.InvariantCulture);
            (int gx, int gy) = MoveTo(id, x, y);
            return (id, gx, gy);
        }

        /// <summary>Moves a top-level window near a root position (the window manager adds its frame) and returns where its content is.</summary>
        public (int X, int Y) MoveTo(uint window, int x, int y)
        {
            X.XDoTool("windowmove " + window + " " + x + " " + y);
            (int X, int Y, int Width, int Height) at = default;
            Pump(() => (at = X.Geometry(window)).X >= x - 20 && at.X <= x + 20 && at.Y >= y - 40 && at.Y <= y + 40,
                "the window did not move to " + x + "," + y + ": " + at);
            return (at.X, at.Y);
        }

        /// <summary>Makes a press on the window and a move past the threshold start the drag from inside the pointer callback.</summary>
        public void DragFromWindow(RecordingEvents events, X11Window window, IPlatformDragSource source, DragImage image = default)
        {
            bool pressed = false, started = false;
            Point at = default;
            events.PointerHandler = e =>
            {
                if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary)
                {
                    pressed = true;
                    at = e.Position;
                }
                else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel)
                {
                    pressed = false;
                }
                else if (e.Kind == PointerEventKind.Move && pressed && !started &&
                    MathF.Abs(e.Position.X - at.X) + MathF.Abs(e.Position.Y - at.Y) >= ((IPlatformDragDrop)window).DragThreshold)
                {
                    started = true;
                    ((IPlatformDragDrop)window).BeginDrag(source, image);
                }
            };
            (int x, int y, _, _) = X.Geometry(window.Id);
            X.XDoTool("mousemove " + (x + 50) + " " + (y + 50));
            Settle();
            X.XDoTool("mousedown 1");
            Pump(() => pressed, "no press on the window");
            X.XDoTool("mousemove " + (x + 70) + " " + (y + 65));
            Pump(() => started, "the drag did not start");
        }

        public void Dispose()
        {
            _context.Dispose();
            Window.Dispose();
            Platform.Dispose();
            Peer.Dispose();
            X.Dispose();
        }
    }

    [TestMethod]
    public void ADropFromAnotherClientCarriesTextFilesAndACustomFormatFromATypeList()
    {
        using Session s = new();
        DataFormat card = DataFormat.Custom("com.example.card");
        RecordingDrop drop = new() { ReadAtDrop = [DataFormat.Text, DataFormat.Files, card] };
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 hello wörld");
        s.Peer.Send(s.Platform, "offer text/uri-list file:///tmp/a%20b.txt\\r\\nfile:///tmp/c%C3%A9.txt\\r\\n");
        s.Peer.Send(s.Platform, "offer application/x-com.example.card CARD-1");
        s.Peer.Send(s.Platform, "offer TARGETS -");
        uint target = s.Window.Id;
        s.Peer.Send(s.Platform, "enter " + target);
        s.Peer.Send(s.Platform, "position " + target + " " + (s.Origin.X + 100) + " " + (s.Origin.Y + 80) + " copy");
        Assert.AreEqual("status 1 copy", s.Peer.WaitFor(s.Platform, "status"));
        Assert.AreEqual(new Point(100, 80), drop.LastPosition, "the window's logical pixels");
        CollectionAssert.AreEqual(new[] { DataFormat.Text, DataFormat.Files, card }, drop.Data!.Formats, "from XdndTypeList, without TARGETS");
        Assert.IsNull(drop.Data.LocalSource);
        Assert.AreEqual(DragEffects.Copy, drop.LastAllowed, "the action the source proposed");

        drop.Effect = DragEffects.Move;
        s.Peer.Send(s.Platform, "position " + target + " " + (s.Origin.X + 110) + " " + (s.Origin.Y + 90) + " move");
        s.Pump(() => s.Peer.Events.FindAll(e => e.StartsWith("status", StringComparison.Ordinal)).Count == 2, "no second status");
        Assert.AreEqual("status 1 move", s.Peer.Events.FindLast(e => e.StartsWith("status", StringComparison.Ordinal)));
        Assert.AreEqual(DragEffects.Move, drop.LastAllowed);
        Assert.AreEqual(2, drop.Calls.Count(c => c is "enter" or "over"));

        s.Peer.Send(s.Platform, "drop " + target);
        s.Pump(() => drop.ReadsDone is { IsCompleted: true }, "the reads did not complete: " + s.Peer.Output());
        Assert.IsTrue(drop.ReadsDone!.IsCompletedSuccessfully, drop.ReadsDone.Exception?.ToString());
        Assert.AreEqual("hello wörld", drop.Reads[DataFormat.Text]);
        CollectionAssert.AreEqual(new[] { "/tmp/a b.txt", "/tmp/cé.txt" }, Array.ConvertAll((FileItem[])drop.Reads[DataFormat.Files]!, f => f.Path));
        CollectionAssert.AreEqual("CARD-1"u8.ToArray(), (byte[])drop.Reads[card]!);
        Assert.AreEqual("finished 1 move", s.Peer.WaitFor(s.Platform, "finished"), "XdndFinished once the data was disposed");
    }

    [TestMethod]
    public void PositionsOfADragOverAWindowAllocateNothing()
    {
        using Session s = new();
        RecordingDrop drop = new();
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 moves");
        uint target = s.Window.Id;
        s.Peer.Send(s.Platform, "enter " + target);
        s.Peer.Send(s.Platform, "position " + target + " " + (s.Origin.X + 10) + " " + (s.Origin.Y + 10) + " copy");
        s.Pump(() => drop.Calls.Contains("enter"), "no enter");
        long[] bytes = drop.Measure(300);
        s.Peer.Send(s.Platform, "positions " + target + " " + (s.Origin.X + 20) + " " + (s.Origin.Y + 20) + " 300 copy");
        s.Pump(() => drop.Overs >= 300, "the positions did not arrive: " + drop.Overs);
        Assert.AreEqual(0, bytes[299] - bytes[100], "two hundred positions over the window allocated");
        s.Peer.Send(s.Platform, "leave " + target);
    }

    [TestMethod]
    public void ARefusedDropIsFinishedAsRefusedAndALeaveEndsTheDrag()
    {
        using Session s = new();
        RecordingDrop drop = new() { Effect = DragEffects.None };
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 no");
        uint target = s.Window.Id;
        s.Peer.Send(s.Platform, "enter " + target);
        s.Peer.Send(s.Platform, "position " + target + " " + (s.Origin.X + 10) + " " + (s.Origin.Y + 10) + " copy");
        Assert.AreEqual("status 0 none", s.Peer.WaitFor(s.Platform, "status"));
        s.Peer.Send(s.Platform, "drop " + target);
        Assert.AreEqual("finished 0 none", s.Peer.WaitFor(s.Platform, "finished"));
        Assert.IsTrue(drop.Calls.Contains("drop"));

        s.Peer.Send(s.Platform, "enter " + target);
        s.Peer.Send(s.Platform, "position " + target + " " + (s.Origin.X + 10) + " " + (s.Origin.Y + 10) + " copy");
        s.Pump(() => drop.Calls.Count(c => c == "enter") == 2, "no second enter");
        s.Peer.Send(s.Platform, "leave " + target);
        s.Pump(() => drop.Calls[^1] == "leave", "no leave");
    }

    [TestMethod]
    public void ADragToAnotherWindowOfTheProcessCarriesTheSourceAndMoves()
    {
        using Session s = new();
        RecordingEvents secondEvents = new();
        var second = (X11Window)s.Platform.CreateWindow(new WindowOptions("Second", new Size(300, 200)), secondEvents);
        secondEvents.Window = second;
        X11WindowTests.DrawAndSettle(s.Platform, second, secondEvents);
        (int sx, int sy) = s.MoveTo(second.Id, 500, 100);
        RecordingDrop drop = new() { Effect = DragEffects.Move, DisposeAfterReads = false };
        ((IPlatformDragDrop)second).EnableDrop(drop);

        RecordingSource source = new(DragEffects.Copy | DragEffects.Move, (DataFormat.Text, "inside", true), (DataFormat.Custom("com.example.card"), null, false));
        s.DragFromWindow(s.Events, s.Window, source);
        s.X.XDoTool("mousemove " + (sx + 60) + " " + (sy + 50));
        s.Pump(() => drop.Calls.Contains("enter"), "the drag did not reach the second window");
        Assert.AreSame(source, drop.Data!.LocalSource, "a drag of this process is recognised");
        CollectionAssert.AreEqual(source.Formats, drop.Data.Formats);
        Assert.AreEqual(DragEffects.Copy | DragEffects.Move, drop.LastAllowed);
        Assert.AreEqual(new Point(60, 50), drop.LastPosition);
        s.X.XDoTool("mousemove " + (sx + 70) + " " + (sy + 60));
        s.Pump(() => drop.LastPosition == new Point(70, 60), "no move over the second window");
        s.X.XDoTool("mouseup 1");
        s.Pump(() => drop.Calls.Contains("drop"), "no drop; calls: " + string.Join(",", drop.Calls));

        // While the drop handler still holds the data, input is the application's again and Escape ends nothing.
        int moves = secondEvents.Pointer.Count;
        s.X.XDoTool("mousemove " + (sx + 90) + " " + (sy + 70));
        s.Pump(() => secondEvents.Pointer.Count > moves, "the window got no pointer events after the drop");
        s.X.XDoTool("key Escape");
        s.Platform.Pump(static () => false, 60);
        Assert.IsNull(source.EndedWith, "the drag ends when the target finishes");
        drop.Data!.Dispose();
        s.Pump(() => source.EndedWith is not null, "the drag did not end once the data was disposed");
        Assert.AreEqual(DragEffects.Move, source.EndedWith);
        Assert.AreEqual(1, source.EndedCalls);
        Assert.AreEqual(0, source.Provided.Count, "nothing was converted");
        second.Dispose();
    }

    [TestMethod]
    public void ADragToAnotherClientProvidesLargeDataIncrementallyAndShowsTheImage()
    {
        using Session s = new();
        (_, int px, int py) = s.PeerWindow(600, 400);
        s.Peer.Send(s.Platform, "accept text/plain;charset=utf-8 copy");
        string large = new('x', 1_000_000);
        RecordingSource source = new(DragEffects.Copy | DragEffects.Move, (DataFormat.Text, large, true), (DataFormat.Files, new[] { "/tmp/x y.txt" }, true));
        byte[] red = new byte[32 * 32 * 4];
        for (int i = 0; i < red.Length; i += 4)
        {
            red[i] = 255;
            red[i + 3] = 255;
        }
        s.DragFromWindow(s.Events, s.Window, source, new DragImage(red, new PixelSize(32, 32), 1, new Point(4, 4)));
        s.X.XDoTool("mousemove " + (px + 50) + " " + (py + 50));
        string enter = s.Peer.WaitFor(s.Platform, "enter");
        StringAssert.Contains(enter, "text/plain;charset=utf-8");
        StringAssert.Contains(enter, "text/uri-list");
        s.Peer.WaitFor(s.Platform, "position " + (px + 50) + " " + (py + 50) + " copy");

        // Shift asks for a move, which the source allows: the next position proposes it.
        s.X.XDoTool("keydown shift");
        s.Peer.WaitFor(s.Platform, "position " + (px + 50) + " " + (py + 50) + " move");
        s.X.XDoTool("keyup shift");
        s.Peer.WaitForCount(s.Platform, "position " + (px + 50) + " " + (py + 50) + " copy", 2, "releasing Shift proposes a copy again");
        X11DragDrop dragDrop = X11DragDrop.For((X11Display)s.Platform.Connection)!;
        s.Pump(() => s.X.Geometry(dragDrop.ImageWindow) is var image && image.X == px + 46 && image.Y == py + 46, "the image's hotspot is not under the pointer");
        (int Width, int Height, byte[] Rgb) shot = s.X.Screenshot();
        int at = ((py + 46 + 20) * shot.Width + px + 46 + 20) * 3;
        Assert.AreEqual((255, 0, 0), (shot.Rgb[at], shot.Rgb[at + 1], shot.Rgb[at + 2]), "the image on the screen");

        s.X.XDoTool("mouseup 1");
        string data = s.Peer.WaitFor(s.Platform, "data ", 15000);
        StringAssert.StartsWith(data, "data text/plain;charset=utf-8 1000000 xxxx", "the whole text, through INCR");
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
        Assert.AreEqual(DragEffects.Copy, source.EndedWith);
        Assert.AreEqual(0u, dragDrop.ImageWindow, "the image went with the drag");
    }

    [TestMethod]
    public void EscapeAndAReleaseOverNothingCancel()
    {
        using Session s = new();
        (_, int px, int py) = s.PeerWindow(600, 400);
        s.Peer.Send(s.Platform, "accept text/plain;charset=utf-8 copy");
        RecordingSource escaped = new(DragEffects.Copy, (DataFormat.Text, "esc", true));
        s.DragFromWindow(s.Events, s.Window, escaped);
        s.X.XDoTool("mousemove " + (px + 50) + " " + (py + 50));
        s.Peer.WaitFor(s.Platform, "position");
        s.X.XDoTool("key Escape");
        s.Pump(() => escaped.EndedWith is not null, "Escape did not end the drag");
        Assert.AreEqual(DragEffects.None, escaped.EndedWith);
        s.Peer.WaitFor(s.Platform, "leave");
        s.X.XDoTool("mouseup 1");

        RecordingSource nowhere = new(DragEffects.Copy, (DataFormat.Text, "nowhere", true));
        s.DragFromWindow(s.Events, s.Window, nowhere);
        s.X.XDoTool("mousemove 1000 20");
        s.Settle();
        s.X.XDoTool("mouseup 1");
        s.Pump(() => nowhere.EndedWith is not null, "the release did not end the drag");
        Assert.AreEqual(DragEffects.None, nowhere.EndedWith);
        Assert.IsFalse(s.Peer.Events.Exists(e => e.StartsWith("data", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AQuickFlickWhoseButtonIsAlreadyUpEndsTheDragAsNone()
    {
        using Session s = new();
        RecordingSource source = new(DragEffects.Copy, (DataFormat.Text, "flick", true));
        bool started = false;
        s.Events.PointerHandler = e =>
        {
            if (e.Kind == PointerEventKind.Move && !started && s.Events.Pointer.Exists(p => p.Kind == PointerEventKind.Down))
            {
                started = true;
                s.DragDrop.BeginDrag(source, default);
            }
        };
        // Press, move and release before the platform reads any of it: the drag starts with the button up.
        s.X.XDoTool("mousemove " + (s.Origin.X + 50) + " " + (s.Origin.Y + 50) + " mousedown 1 mousemove " + (s.Origin.X + 80) + " " + (s.Origin.Y + 70) + " mouseup 1");
        s.Pump(() => source.EndedWith is not null, "the drag never ended");
        Assert.IsTrue(started);
        Assert.AreEqual(DragEffects.None, source.EndedWith);
        Assert.AreEqual(1, source.EndedCalls);
        Assert.IsNull(X11DragDrop.For((X11Display)s.Platform.Connection)!.Outgoing);
    }

    [TestMethod]
    public void APopupTakesDropsOnceItsWindowExists()
    {
        using Session s = new();
        RecordingEvents popupEvents = new();
        IPlatformPopup popup = s.Window.CreatePopup(new PopupRequest(new Rect(40, 50, 100, 20), new Size(160, 100)), popupEvents)!;
        popupEvents.Window = popup;
        popup.RequestFrame();
        s.Pump(() => popupEvents.Frames > 0, "the popup drew no frame");
        var window = (X11Window)popup;
        RecordingDrop drop = new() { ReadAtDrop = [DataFormat.Text] };
        ((IPlatformDragDrop)popup).EnableDrop(drop);
        (int x, int y, _, _) = s.X.Geometry(window.Id);

        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 into the popup");
        s.Peer.Send(s.Platform, "enter " + window.Id);
        s.Peer.Send(s.Platform, "position " + window.Id + " " + (x + 30) + " " + (y + 20) + " copy");
        Assert.AreEqual("status 1 copy", s.Peer.WaitFor(s.Platform, "status"));
        Assert.AreEqual(new Point(30, 20), drop.LastPosition);
        s.Peer.Send(s.Platform, "drop " + window.Id);
        s.Pump(() => drop.ReadsDone is { IsCompleted: true }, "no drop on the popup");
        Assert.AreEqual("into the popup", drop.Reads[DataFormat.Text]);
        popup.Dispose();
    }

    [TestMethod]
    public void TheScaleAppliesToPositionsAndTheImagesHotspot()
    {
        using Session s = new(dpi: 192);
        Assert.AreEqual(2f, s.Window.Scale);
        RecordingDrop drop = new();
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 scaled");
        s.Peer.Send(s.Platform, "enter " + s.Window.Id);
        s.Peer.Send(s.Platform, "position " + s.Window.Id + " " + (s.Origin.X + 100) + " " + (s.Origin.Y + 80) + " copy");
        s.Peer.WaitFor(s.Platform, "status");
        Assert.AreEqual(new Point(50, 40), drop.LastPosition, "root device pixels become the window's logical pixels");
        s.Peer.Send(s.Platform, "leave " + s.Window.Id);

        RecordingSource source = new(DragEffects.Copy, (DataFormat.Text, "scaled", true));
        s.DragFromWindow(s.Events, s.Window, source, new DragImage(new byte[32 * 32 * 4], new PixelSize(32, 32), 2, new Point(4, 4)));
        s.X.XDoTool("mousemove 700 500");
        X11DragDrop dragDrop = X11DragDrop.For((X11Display)s.Platform.Connection)!;
        s.Pump(() => s.X.Geometry(dragDrop.ImageWindow) is var image && image.X == 692 && image.Y == 492,
            "the hotspot of (4, 4) logical pixels is 8 device pixels in: " + s.X.Geometry(dragDrop.ImageWindow));
        s.X.XDoTool("mouseup 1");
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
    }

    [TestMethod]
    public void TheThresholdFollowsXSettings()
    {
        using Session s = new(peer => peer.Send(null, "xsettings Net/DndDragThreshold 12"));
        Assert.AreEqual(12f, s.DragDrop.DragThreshold);
        s.Peer.Send(s.Platform, "xsettings Net/DndDragThreshold 20");
        s.Pump(() => s.DragDrop.DragThreshold == 20f, "the new threshold was not read: " + s.DragDrop.DragThreshold);
    }
}
