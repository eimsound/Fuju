using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Drag and drop on Wayland, on headless sway: drops from another client (wl_dnd_peer: text, files, a custom format,
/// its actions), drags from the platform's window to another client, and refused quick flicks. Input comes from
/// wl_inject's virtual pointer; the peer starts its drags from a real press on its own window.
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

        public Session()
        {
            Sway = new Sway();
            Input = new Injector(Sway);
            Peer = new DragPeer(Sway, x11: false);
            (Platform, Window, Events) = WaylandWindowTests.Open(Sway);
            _context = PlatformContext.Install(Platform);
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            Platform.Pump(() => Window.Scale == 1, 3000);
            Input.Extent(Sway.Width, Sway.Height);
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
        StorageItem[] files = (StorageItem[])drop.Reads[DataFormat.Files]!;
        CollectionAssert.AreEqual(new[] { "/tmp/a b.txt", "/tmp/cé.txt" }, Array.ConvertAll(files, f => f.LocalPath));
        CollectionAssert.AreEqual("CARD-1"u8.ToArray(), (byte[])drop.Reads[card]!);
        Assert.AreEqual("action 1", s.Peer.WaitFor(s.Platform, "action "), "the compositor chose our copy");
        s.Peer.WaitFor(s.Platform, "finished");
        Assert.IsFalse(s.Peer.Events.Contains("cancelled"));
    }

    [TestMethod]
    public void AKeyOfTheDocumentPortalIsReadBeforeTheUris()
    {
        using PrivateBus bus = new();
        using DocumentsStandIn documents = new(bus.Address);
        documents.Files["key"] = ["/run/user/1000/doc/1/a b.txt"];
        using Session s = new();
        s.Platform.PortalBusAddress = bus.Address;
        RecordingDrop drop = new() { ReadAtDrop = [DataFormat.Files] };
        s.DragDrop.EnableDrop(drop);
        s.Peer.Send(s.Platform, "offer text/uri-list file:///tmp/a%20b.txt\\r\\n");
        s.Peer.Send(s.Platform, "offer application/vnd.portal.filetransfer key");
        s.Peer.Send(s.Platform, "actions 1");
        s.PeerDrags();
        s.Input.Move(100, 100);
        s.Pump(() => drop.Calls.Contains("enter"), "no enter; peer: " + s.Peer.Output());
        CollectionAssert.AreEqual(new[] { DataFormat.Files }, drop.Data!.Formats, "the key is no format of its own");
        s.Input.Move(120, 110);
        s.Pump(() => drop.Calls.Contains("over"), "no move");
        s.Input.Button(Injector.BtnLeft, false);
        s.Pump(() => drop.ReadsDone is { IsCompleted: true }, "the read did not complete; peer: " + s.Peer.Output());
        Assert.IsTrue(drop.ReadsDone!.IsCompletedSuccessfully, drop.ReadsDone.Exception?.ToString());
        Assert.AreEqual("/run/user/1000/doc/1/a b.txt", ((StorageItem[])drop.Reads[DataFormat.Files]!).Single().LocalPath);
    }

    [TestMethod]
    public void FilesDraggedToAnotherClientAreGivenThroughTheDocumentPortal()
    {
        using PrivateBus bus = new();
        using DocumentsStandIn documents = new(bus.Address);
        using Session s = new();
        s.Platform.PortalBusAddress = bus.Address;
        s.Peer.Send(s.Platform, "accept application/vnd.portal.filetransfer 1 1");
        RecordingSource source = new(DragEffects.Copy, (DataFormat.Files, new[] { bus.RuntimeDirectory }, true));
        s.DragFromWindow(s.Events, s.Window, source);
        s.Input.Move(PeerX + 50, PeerY + 40);
        StringAssert.Contains(s.Peer.WaitFor(s.Platform, "enter"), "application/vnd.portal.filetransfer");
        s.Input.Move(PeerX + 60, PeerY + 50);
        s.Peer.WaitFor(s.Platform, "motion 60 50");
        s.Input.Button(Injector.BtnLeft, false);
        Assert.AreEqual("data application/vnd.portal.filetransfer key-1", s.Peer.WaitFor(s.Platform, "data "));
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
        CollectionAssert.Contains(documents.Calls.ToArray(), "AddFiles key-1 1");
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

        s.Input.Button(Injector.BtnLeft, false);
        Assert.AreEqual("data text/plain;charset=utf-8 from fuju", s.Peer.WaitFor(s.Platform, "data "));
        s.Pump(() => source.EndedWith is not null, "the drag did not end");
        Assert.AreEqual(DragEffects.Copy, source.EndedWith);
        CollectionAssert.Contains(source.Provided, DataFormat.Text);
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
}
