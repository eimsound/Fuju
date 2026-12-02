using Fuju.Graphics;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Drag and drop on Wayland, on headless sway: drops from another client (wl_dnd_peer: text, files, a custom format,
/// its actions), drags from the platform's window to another of its windows (recognised as its own) and to another
/// client, the drag image, refusals and effects, and a drop target in a popup. Input comes from wl_inject's virtual
/// pointer; the peer starts its drags from a real press on its own window.
/// </summary>
[TestClass]
public sealed class WaylandDragDropTests
{
    private const int PeerX = 600, PeerY = 300;

    private sealed class Session : IDisposable
    {
        public Sway Sway { get; }
        public Injector Input { get; }
        public DragPeer Peer { get; }
        public LinuxPlatform Platform { get; }
        public IPlatformWindow Window { get; }
        public RecordingEvents Events { get; }

        private readonly IDisposable _context;

        public Session(float scale = 1)
        {
            Sway = new Sway(scale);
            Input = new Injector(Sway);
            Peer = new DragPeer(Sway, x11: false);
            (Platform, Window, Events) = WaylandWindowTests.Open(Sway);
            _context = PlatformContext.Install(Platform);
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            Platform.Pump(() => Window.Scale == scale, 3000);
            Input.Extent((int)(Sway.Width / scale), (int)(Sway.Height / scale));
            if (scale != 1)
                return; // The peer's place is for an output of scale 1.
            Peer.Send(Platform, "window 200 150 dnd-peer");
            Sway.Message("[title=\"dnd-peer\"] move position " + PeerX + " " + PeerY);
            Assert.IsTrue(Platform.Pump(() => Sway.View("dnd-peer") is { X: PeerX, Y: PeerY }, 5000), "the peer did not move: " + Sway.Tree());
            // The peer's window took the focus and gave it back: let sway's transactions settle before any input.
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            Platform.Pump(static () => false, 200);
        }

        public IPlatformDragDrop DragDrop => (IPlatformDragDrop)Window;

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        /// <summary>Presses on the peer's window and lets it start its drag with what it was told to offer.</summary>
        public void PeerDrags()
        {
            // The press must reach the peer's surface, which takes the pointer once sway has placed it there.
            int entered = Peer.Count("pointer_enter"), pressed = Peer.Count("press");
            Input.Move(PeerX + 100, PeerY + 75);
            Peer.WaitForCount(Platform, "pointer_enter", entered + 1, "the pointer did not enter the peer: " + Peer.Output());
            Input.Button(Injector.BtnLeft, true);
            Peer.WaitForCount(Platform, "press", pressed + 1, "the press did not reach the peer");
            Peer.Send(Platform, "drag");
        }

        /// <summary>
        /// Makes a press on the window and a move past the threshold start <paramref name="source"/>'s drag from inside
        /// the pointer callback, as the core does.
        /// </summary>
        public void DragFromWindow(RecordingEvents events, IPlatformWindow window, IPlatformDragSource source, DragImage image = default)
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
            Input.Move(50, 50);
            Input.Button(Injector.BtnLeft, true);
            Input.Move(70, 65);
            Pump(() => started, "the drag did not start");
        }

        public void Dispose()
        {
            _context.Dispose();
            Window.Dispose();
            Platform.Dispose();
            Peer.Dispose();
            Input.Dispose();
            Sway.Dispose();
        }
    }

    [TestMethod]
    public void ADropFromAnotherClientCarriesTextFilesAndACustomFormat()
    {
        using Session s = new();
        DataFormat card = DataFormat.Custom("com.example.card");
        RecordingDrop drop = new() { ReadAtDrop = [DataFormat.Text, DataFormat.Files, card] };
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 hello wörld");
        s.Peer.Send(s.Platform, "offer text/uri-list file:///tmp/a%20b.txt\\r\\n# a comment\\r\\nfile:///tmp/c%C3%A9.txt\\r\\nhttps://example.com/\\r\\n");
        s.Peer.Send(s.Platform, "offer application/x-com.example.card CARD-1");
        s.Peer.Send(s.Platform, "actions 3");
        s.PeerDrags();

        s.Input.Move(100, 100);
        s.Pump(() => drop.Calls.Contains("enter"), "no enter; peer: " + s.Peer.Output());
        s.Input.Move(120, 110);
        s.Pump(() => drop.Calls.Contains("over") && drop.LastPosition == new Point(120, 110), "no move to (120, 110)");
        CollectionAssert.AreEqual(new[] { DataFormat.Text, DataFormat.Files, card }, drop.Data!.Formats);
        Assert.IsNull(drop.Data.LocalSource, "another client's drag");
        Assert.AreEqual(DragEffects.Copy | DragEffects.Move, drop.LastAllowed, "the source's actions");
        Assert.AreEqual(KeyModifiers.None, drop.LastModifiers, "the keys of another client's drag are not known");
        Assert.ThrowsExactly<InvalidOperationException>(() => drop.Data.ReadAsync(DataFormat.Text, CancellationToken.None).AsTask().GetAwaiter().GetResult(),
            "reading before the drop");

        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => drop.ReadsDone is { IsCompleted: true }, "the reads did not complete: " + string.Join(",", drop.Calls) + "; peer: " + s.Peer.Output());
        Assert.IsTrue(drop.ReadsDone!.IsCompletedSuccessfully, drop.ReadsDone.Exception?.ToString());
        Assert.AreEqual("hello wörld", drop.Reads[DataFormat.Text]);
        FileItem[] files = (FileItem[])drop.Reads[DataFormat.Files]!;
        CollectionAssert.AreEqual(new[] { "/tmp/a b.txt", "/tmp/cé.txt" }, Array.ConvertAll(files, f => f.Path));
        CollectionAssert.AreEqual("CARD-1"u8.ToArray(), (byte[])drop.Reads[card]!);
        Assert.AreEqual("action 1", s.Peer.WaitFor(s.Platform, "action "), "the compositor chose our copy");
        s.Peer.WaitFor(s.Platform, "finished");
        Assert.IsFalse(s.Peer.Events.Contains("cancelled"));
    }

    [TestMethod]
    public void TheImageKeepsItsLogicalSizeAndHotspotOnAFractionalOutput()
    {
        using Session s = new(scale: 1.5f);
        RecordingSource source = new(DragEffects.Copy, (DataFormat.Text, "scaled", true));
        byte[] red = new byte[30 * 30 * 4];
        for (int i = 0; i < red.Length; i += 4)
        {
            red[i] = 255;
            red[i + 3] = 255;
        }
        // 30 device pixels at the window's scale of 1.5 are 20 logical pixels; the hotspot (4, 4) is 6 device pixels in.
        s.DragFromWindow(s.Events, s.Window, source, new DragImage(red, new PixelSize(30, 30), 1.5f, new Point(4, 4)));
        s.Input.Move(200, 150);
        s.Platform.Pump(static () => false, 80);
        (int Width, int Height, byte[] Rgb) shot = s.Sway.Screenshot();
        (int x, int y) = (300 - 6, 225 - 6);
        Assert.AreEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, x + 2, y + 2), "inside the image's top-left corner");
        Assert.AreEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, x + 27, y + 27), "inside its bottom-right corner");
        Assert.AreNotEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, x + 33, y + 33), "beyond 30 device pixels");
        Assert.AreNotEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, x - 3, y - 3), "before the hotspot's offset");
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
        Assert.AreEqual(DragEffects.None, source.EndedWith, "released over a window that takes no drops");
    }

    [TestMethod]
    public void MovesOfADragOverAWindowAllocateNothing()
    {
        using Session s = new();
        RecordingDrop drop = new();
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 moves");
        s.PeerDrags();
        s.Input.Move(100, 100);
        s.Pump(() => drop.Calls.Contains("enter"), "no enter");
        long[] bytes = drop.Measure(300);
        s.Input.Send("path 100 100 380 280 300");
        s.Pump(() => drop.Overs >= 300, "the moves did not arrive: " + drop.Overs);
        // The first hundred warm up whatever the loop grows once.
        Assert.AreEqual(0, bytes[299] - bytes[100], "two hundred moves over the window allocated");
        s.Input.Button(Injector.BtnLeft, false);
    }

    [TestMethod]
    public void ARefusedDropCancelsTheOtherClientsDrag()
    {
        using Session s = new();
        RecordingDrop drop = new() { Effect = DragEffects.None };
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 refused");
        s.Peer.Send(s.Platform, "actions 2");
        s.PeerDrags();
        s.Input.Move(100, 100);
        s.Pump(() => drop.Calls.Contains("enter"), "no enter");
        Assert.AreEqual(DragEffects.Move, drop.LastAllowed, "a source that only moves");
        s.Input.Button(Injector.BtnLeft, false);
        s.Peer.WaitFor(s.Platform, "cancelled");
        s.Pump(() => drop.Calls.Contains("leave"), "the refused drag left: " + string.Join(",", drop.Calls));
        Assert.IsFalse(drop.Calls.Contains("drop"));
    }

    [TestMethod]
    public void ADragToAnotherWindowOfTheProcessCarriesTheSourceAndMoves()
    {
        using Session s = new();
        RecordingEvents secondEvents = new();
        IPlatformWindow second = s.Platform.CreateWindow(new WindowOptions("Second", new Size(300, 200)), secondEvents);
        secondEvents.Window = second;
        WaylandWindowTests.DrawAndSettle(s.Platform, second, secondEvents);
        s.Sway.Message("[title=\"Second\"] move position 450 0");
        s.Pump(() => s.Sway.View("Second") is { X: 450, Y: 0 }, "the second window did not move");
        RecordingDrop drop = new() { Effect = DragEffects.Move };
        ((IPlatformDragDrop)second).EnableDrop(drop);

        // Only a format that stays in the process: the compositor sees nothing but the process's token.
        RecordingSource source = new(DragEffects.Copy | DragEffects.Move, (DataFormat.Custom("com.example.card"), null, false));
        s.DragFromWindow(s.Events, s.Window, source);
        s.Input.Move(500, 50);
        s.Pump(() => drop.Calls.Contains("enter"), "the drag did not reach the second window");
        Assert.AreSame(source, drop.Data!.LocalSource, "a drag of this process is recognised");
        CollectionAssert.AreEqual(source.Formats, drop.Data.Formats, "the source's own formats");
        Assert.AreEqual(DragEffects.Copy | DragEffects.Move, drop.LastAllowed);
        s.Input.Move(520, 60);
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => source.EndedWith is not null, "the drag did not end; calls: " + string.Join(",", drop.Calls));
        Assert.IsTrue(drop.Calls.Contains("drop"));
        Assert.AreEqual(DragEffects.Move, source.EndedWith, "the compositor reports the move");
        Assert.AreEqual(1, source.EndedCalls);
        Assert.AreEqual(0, source.Provided.Count, "nothing went through the compositor");
        second.Dispose();
    }

    [TestMethod]
    public void ADragToAnotherClientProvidesTheDataAndShowsTheImage()
    {
        using Session s = new();
        s.Peer.Send(s.Platform, "accept text/plain;charset=utf-8 1 1");
        RecordingSource source = new(DragEffects.Copy | DragEffects.Move, (DataFormat.Text, "from fuju", true), (DataFormat.Files, new[] { "/tmp/x y.txt" }, true));
        byte[] red = new byte[32 * 32 * 4];
        for (int i = 0; i < red.Length; i += 4)
        {
            red[i] = 255;
            red[i + 3] = 255;
        }
        s.DragFromWindow(s.Events, s.Window, source, new DragImage(red, new PixelSize(32, 32), 1, new Point(4, 4)));
        s.Input.Move(PeerX + 50, PeerY + 40);
        string enter = s.Peer.WaitFor(s.Platform, "enter");
        StringAssert.Contains(enter, "text/plain;charset=utf-8");
        StringAssert.Contains(enter, "text/uri-list");
        s.Input.Move(PeerX + 60, PeerY + 50);
        s.Peer.WaitFor(s.Platform, "motion 60 50");

        // The icon's hotspot is under the pointer: (60, 50) on the peer is (4, 4) on the image.
        (int Width, int Height, byte[] Rgb) shot = s.Sway.Screenshot();
        Assert.AreEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, PeerX + 60 - 4 + 20, PeerY + 50 - 4 + 20), "the image's inside");
        Assert.AreNotEqual(((byte)255, (byte)0, (byte)0), WaylandWindowTests.PixelAt(shot, PeerX + 60 - 4 + 40, PeerY + 50 - 4 + 40), "beyond the image");

        s.Input.Button(Injector.BtnLeft, false);
        Assert.AreEqual("data text/plain;charset=utf-8 from fuju", s.Peer.WaitFor(s.Platform, "data "));
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
        Assert.AreEqual(DragEffects.Copy, source.EndedWith);
        CollectionAssert.Contains(source.Provided, DataFormat.Text);
    }

    [TestMethod]
    public void TheTargetsMoveIsTheEffectAndADropOnNothingCancels()
    {
        using Session s = new();
        s.Peer.Send(s.Platform, "accept text/plain;charset=utf-8 2 2");
        RecordingSource moved = new(DragEffects.Copy | DragEffects.Move, (DataFormat.Text, "move me", true));
        s.DragFromWindow(s.Events, s.Window, moved);
        s.Input.Move(PeerX + 50, PeerY + 40);
        s.Peer.WaitFor(s.Platform, "enter");
        s.Peer.WaitFor(s.Platform, "offer_action 2"); // The compositor has the peer's answer before the release.
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => moved.EndedWith is not null, "the move did not end");
        Assert.AreEqual(DragEffects.Move, moved.EndedWith);

        // Released over the window it started from, which takes no drops: cancelled.
        RecordingSource cancelled = new(DragEffects.Copy, (DataFormat.Text, "nowhere", true));
        s.DragFromWindow(s.Events, s.Window, cancelled);
        s.Input.Move(200, 150);
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => cancelled.EndedWith is not null, "the cancelled drag did not end");
        Assert.AreEqual(DragEffects.None, cancelled.EndedWith);
        Assert.AreEqual(1, cancelled.EndedCalls);
    }

    [TestMethod]
    public void AQuickFlickThatTheCompositorRefusesEndsTheDragAsNone()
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
        // Move and release before the platform reads either: the drag starts after the compositor has seen the release.
        s.Input.Move(50, 50);
        s.Input.Button(Injector.BtnLeft, true);
        s.Pump(() => s.Events.Pointer.Exists(p => p.Kind == PointerEventKind.Down), "no press");
        s.Input.Move(80, 70);
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => source.EndedWith is not null, "the refused drag never ended");
        Assert.IsTrue(started);
        Assert.AreEqual(DragEffects.None, source.EndedWith);
        s.Platform.Pump(static () => false, 60);
        Assert.AreEqual(1, source.EndedCalls);
    }

    [TestMethod]
    public void APopupTakesDropsOnceItsSurfaceExists()
    {
        using Session s = new();
        RecordingEvents popupEvents = new();
        IPlatformPopup popup = WaylandPopupTests.Open(s.Platform, s.Window, new PopupRequest(new Rect(40, 50, 100, 20), new Size(160, 100)), popupEvents);
        RecordingDrop drop = new() { ReadAtDrop = [DataFormat.Text] };
        ((IPlatformDragDrop)popup).EnableDrop(drop);
        Rect bounds = popup.Placement.Bounds;

        s.Peer.Send(s.Platform, "offer text/plain;charset=utf-8 into the popup");
        s.PeerDrags();
        s.Input.Move((int)(bounds.X + 30), (int)(bounds.Y + 20));
        s.Pump(() => drop.Calls.Contains("enter"), "no enter over the popup");
        s.Input.Move((int)(bounds.X + 40), (int)(bounds.Y + 25));
        s.Pump(() => drop.Calls.Contains("over"), "no move over the popup");
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => drop.ReadsDone is { IsCompleted: true }, "no drop on the popup");
        Assert.AreEqual("into the popup", drop.Reads[DataFormat.Text]);
        popup.Dispose();
    }
}
