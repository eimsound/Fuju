using Fuju.Input;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// OLE drag and drop with real objects: the system's own data objects passed to this assembly's <c>IDropTarget</c>,
/// this assembly's <c>IDataObject</c> read back through OLE (directly, through the shell's drag image helper and
/// through the OLE clipboard), and the core on top. <c>DoDragDrop</c> itself waits for a person's mouse, so it is not
/// driven here.
/// </summary>
[TestClass]
public sealed unsafe class DragDropTests
{
    private const uint AllOle = Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE | Ole.DROPEFFECT_LINK;

    private static string TempFile(string name)
    {
        string path = Path.Combine(Path.GetTempPath(), "fuju-dnd-" + Environment.ProcessId + "-" + name);
        File.WriteAllText(path, "fuju");
        return path;
    }

    [TestMethod]
    public void OleRefusesAMultithreadedApartmentWithAnExplanation()
    {
        InvalidOperationException? failure = null;
        UiThread.Run(() =>
        {
            Assert.AreEqual(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState(), "The runtime's default.");
            failure = Assert.ThrowsExactly<InvalidOperationException>(OleThread.EnsureInitialized);
        });
        StringAssert.Contains(failure!.Message, "[STAThread]");
    }

    [TestMethod]
    public void TheDataObjectOffersTheSourcesFormatsAndRendersThemOnlyWhenRead()
    {
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            var source = new TestDragSource();
            OleDataObject data = OleDataObject.Create(source, null);
            void* native = data.Native;
            try
            {
                Assert.AreEqual(4, data.OfferedFormats.Length, "The format without a serialiser stays in the process.");
                Assert.AreSame(source, OleDataObject.TryGetSource(native));

                // Through the interface, as another process would see it.
                DataFormat[] formats = OleDragData.ReadFormats(native);
                CollectionAssert.AreEquivalent(new[] { DataFormat.Files, DataFormat.Url, DataFormat.Text, TestDragSource.Card }, formats);
                Assert.AreEqual(0, source.Provided, "Listing formats renders nothing.");

                Assert.AreEqual("héllo, 世界", OleDragData.Read(native, DataFormat.Text));
                Assert.AreEqual(1, source.Provided);
                Assert.AreEqual("https://example.com/fuju", OleDragData.Read(native, DataFormat.Url));
                FileItem[] files = (FileItem[])OleDragData.Read(native, DataFormat.Files)!;
                Assert.AreEqual(@"C:\Windows\win.ini", files.Single().Path);
                byte[] card = (byte[])OleDragData.Read(native, TestDragSource.Card)!;
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 250 }, card.AsSpan(0, 4).ToArray());
                Assert.IsNull(OleDragData.Read(native, TestDragSource.LocalOnly));
                Assert.AreEqual(4, source.Provided);
                Assert.AreEqual("héllo, 世界", OleDragData.Read(native, DataFormat.Text));
                Assert.AreEqual(4, source.Provided, "A format is provided once and copied for every read.");
            }
            finally
            {
                Assert.AreEqual(0u, Com.Release(native), "The last reference frees the object.");
            }
        });
    }

    [TestMethod]
    public void TheDragImageHelperStoresThePictureInTheDataObject()
    {
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            var source = new TestDragSource();
            OleDataObject data = OleDataObject.Create(source, null);
            void* native = data.Native;
            try
            {
                byte[] pixels = new byte[32 * 16 * 4];
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    pixels[i] = 0;
                    pixels[i + 1] = 60;
                    pixels[i + 2] = 120;
                    pixels[i + 3] = 128;
                }

                Win32Window.SetDragImage(native, new DragImage(pixels, new PixelSize(32, 16), 1, new Point(4, 4)));
                DataFormat[] formats = OleDragData.ReadFormats(native);
                Console.WriteLine("formats after the drag image helper: " + string.Join(", ", formats.Select(f => f.Name ?? f.Kind.ToString())));
                Assert.IsTrue(formats.Any(f => f.Name == "DragImageBits"), "The helper stored the picture with SetData.");
                Assert.IsInstanceOfType<byte[]>(OleDragData.Read(native, DataFormat.Custom("DragImageBits")), "And reads it back with GetData.");
            }
            finally
            {
                Com.Release(native);
            }
        });
    }

    [TestMethod]
    public void TheOleClipboardReadsTheDataObjectBackAndKeepsItsDataAfterAFlush()
    {
        if (InteractiveSession.IsInteractive)
            Assert.Inconclusive("Would replace the clipboard of the user's session; runs in session 0 only.");
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            var source = new TestDragSource();
            OleDataObject data = OleDataObject.Create(source, null);
            void* native = data.Native;
            Com.Check(OleTesting.OleSetClipboard(native), "OleSetClipboard");
            Com.Release(native); // The clipboard holds its own reference.
            try
            {
                void* clip = null;
                Com.Check(OleTesting.OleGetClipboard(&clip), "OleGetClipboard");
                try
                {
                    Assert.IsNull(OleDataObject.TryGetSource(clip), "OLE hands out its own wrapper, as another process would get.");
                    DataFormat[] formats = OleDragData.ReadFormats(clip);
                    CollectionAssert.IsSubsetOf(new[] { DataFormat.Files, DataFormat.Url, DataFormat.Text, TestDragSource.Card }, formats);
                    Assert.AreEqual("https://example.com/fuju", OleDragData.Read(clip, DataFormat.Url));
                }
                finally
                {
                    Com.Release(clip);
                }

                Com.Check(OleTesting.OleFlushClipboard(), "OleFlushClipboard");
                Assert.AreEqual(4, source.Provided, "Flushing renders every format into the clipboard.");
                clip = null;
                Com.Check(OleTesting.OleGetClipboard(&clip), "OleGetClipboard");
                try
                {
                    Assert.AreEqual("héllo, 世界", OleDragData.Read(clip, DataFormat.Text), "Read from the clipboard's copy, the data object gone.");
                    Assert.AreEqual(@"C:\Windows\win.ini", ((FileItem[])OleDragData.Read(clip, DataFormat.Files)!).Single().Path);
                }
                finally
                {
                    Com.Release(clip);
                }
            }
            finally
            {
                OleTesting.OleSetClipboard(null);
            }
        });
    }

    [TestMethod]
    public void TheDropTargetPassesTheShellsDataObjectForAFileOn()
    {
        string path = TempFile("shell.txt");
        try
        {
            StaThread.Run(() =>
            {
                OleThread.EnsureInitialized();
                var events = new RecordingDropEvents();
                OleDropTarget target = OleDropTarget.Create(null, null, events);
                void* data = OleTesting.ShellDataObject(path);
                try
                {
                    uint effect = AllOle;
                    Assert.AreEqual(0, target.Enter(data, Ole.MK_LBUTTON | (uint)User32.MK_CONTROL, new POINT { X = 120, Y = 45 }, &effect));
                    Assert.AreEqual(Ole.DROPEFFECT_COPY, effect, "Ctrl copies.");
                    Assert.AreEqual(DragEffects.Copy, events.Allowed, "The shell's rule narrowed the allowed effects.");
                    Assert.IsTrue((events.Modifiers & KeyModifiers.Control) != 0);
                    Assert.AreEqual(new Point(120, 45), events.Position);
                    Assert.IsNull(events.Data!.LocalSource);
                    CollectionAssert.Contains(events.Data.Formats, DataFormat.Files);

                    effect = AllOle;
                    target.Over(Ole.MK_LBUTTON | (uint)User32.MK_SHIFT, new POINT { X = 121, Y = 46 }, &effect);
                    Assert.AreEqual(DragEffects.Move, events.Allowed, "Shift moves.");
                    effect = AllOle;
                    target.Over(Ole.MK_LBUTTON | Ole.MK_ALT, new POINT { X = 121, Y = 46 }, &effect);
                    Assert.AreEqual(DragEffects.Link, events.Allowed, "Alt links.");
                    Assert.AreEqual(Ole.DROPEFFECT_NONE, effect, "The recorder does not link.");

                    effect = AllOle;
                    Assert.AreEqual(0, target.Dropped(data, 0, new POINT { X = 122, Y = 47 }, &effect));
                    Assert.AreEqual(Ole.DROPEFFECT_COPY, effect);
                    CollectionAssert.AreEqual(new[] { "enter", "over", "over", "drop" }, events.Calls);
                    FileItem[] files = (FileItem[])events.Data.ReadAsync(DataFormat.Files, default).Result!;
                    Assert.AreEqual(path, files.Single().Path, ignoreCase: true);
                    events.Data.Dispose();
                }
                finally
                {
                    Com.Release(data);
                    Com.Release(target.Native);
                }
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void TheDropTargetRecognisesADragFromThisProcessAndReadsNothingThroughOle()
    {
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            var events = new RecordingDropEvents();
            OleDropTarget target = OleDropTarget.Create(null, null, events);
            var source = new TestDragSource();
            OleDataObject data = OleDataObject.Create(source, null);
            try
            {
                uint effect = Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE;
                target.Enter(data.Native, Ole.MK_LBUTTON, new POINT { X = 5, Y = 5 }, &effect);
                Assert.AreSame(source, events.Data!.LocalSource);
                CollectionAssert.AreEqual(source.Formats, events.Data.Formats, "Every format, the process-only one included.");
                target.Leave();
                CollectionAssert.AreEqual(new[] { "enter", "leave" }, events.Calls);
                Assert.AreEqual(0, source.Provided);
                events.Data.Dispose();
            }
            finally
            {
                Com.Release(data.Native);
                Com.Release(target.Native);
            }
        });
    }

    [TestMethod]
    public void TheDropSourceDropsOnReleaseAndCancelsOnEscape()
    {
        Assert.AreEqual(0, OleDropSource.Decide(false, Ole.MK_LBUTTON));
        Assert.AreEqual(Ole.DRAGDROP_S_DROP, OleDropSource.Decide(false, 0));
        Assert.AreEqual(Ole.DRAGDROP_S_DROP, OleDropSource.Decide(false, (uint)User32.MK_CONTROL));
        Assert.AreEqual(Ole.DRAGDROP_S_CANCEL, OleDropSource.Decide(true, Ole.MK_LBUTTON));
        Assert.AreEqual(DragEffects.Copy | DragEffects.Move, OleThread.Narrow(DragEffects.Copy | DragEffects.Move, Ole.MK_LBUTTON));
        Assert.AreEqual(DragEffects.Link, OleThread.Narrow(DragEffects.Copy | DragEffects.Link, (uint)(User32.MK_CONTROL | User32.MK_SHIFT)));
        Assert.AreEqual(DragEffects.None, OleThread.Narrow(DragEffects.Copy, (uint)User32.MK_SHIFT), "Explorer's rule: a key asking for what is not allowed leaves nothing.");
    }

    // ---- The core on top, in session 0 ----

    [TestMethod]
    public void AFileFromTheShellIsDroppedOnACoreDropTarget()
    {
        string path = TempFile("core.txt");
        try
        {
            StaThread.Run(() =>
            {
                FileItem[]? dropped = null;
                bool styled = false;
                using var platform = new OffscreenPlatform();
                WindowHost host = WindowHost.Open(platform, new Window("Drop", new Size(200, 100), () => Row(
                    Stack().Width(100).Height(100),
                    Stack().Width(100).Height(100).DropTarget(DragEffects.Copy, DataFormat.Files)
                        .OnDragEnter(_ => styled = true)
                        .OnDrop(DropHandlers.ReadFiles(files => dropped = files)))));
                OffscreenWindow window = platform.Windows.Single();
                window.Settle();
                OleDropTarget target = window.OleTarget ?? throw new AssertFailedException("The drop target registered nothing.");
                void* data = OleTesting.ShellDataObject(path);
                try
                {
                    uint effect = AllOle;
                    target.Enter(data, Ole.MK_LBUTTON, new POINT { X = 20, Y = 20 }, &effect);
                    Assert.AreEqual(Ole.DROPEFFECT_NONE, effect, "Over the box that is no target.");
                    effect = AllOle;
                    target.Over(Ole.MK_LBUTTON, new POINT { X = 150, Y = 20 }, &effect);
                    Assert.AreEqual(Ole.DROPEFFECT_COPY, effect);
                    Assert.IsTrue(styled);
                    effect = AllOle;
                    target.Dropped(data, 0, new POINT { X = 150, Y = 20 }, &effect);
                    Assert.AreEqual(Ole.DROPEFFECT_COPY, effect);
                    Assert.AreEqual(path, dropped!.Single().Path, ignoreCase: true);
                }
                finally
                {
                    Com.Release(data);
                    window.ReleaseDropTarget();
                    host.Close();
                }
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ADragFromACoreSourceRendersItsImageWithDirect3DAndDropsWithinTheProcessWithoutSerialising()
    {
        StaThread.Run(() =>
        {
            object card = new();
            object? received = null;
            int serialised = 0;
            DragResult? result = null;
            Color red = Color.Rgb(200, 0, 0);
            DataFormat format = DataFormat.Custom("com.example.fuju-test.object");
            using var platform = new OffscreenPlatform { Scale = 2 };
            WindowHost host = WindowHost.Open(platform, new Window("Drag", new Size(200, 100), () => Row(
                Stack(Text("Card").FontSize(14)).Width(100).Height(100).Background(red).DragSource(
                    () => new DragContent { Text = () => "card" }.Add(format, () => card, _ => { serialised++; return [1]; }),
                    r => result = r),
                Stack().Width(100).Height(100).DropTarget(DragEffects.Move | DragEffects.Copy, format)
                    .OnDrop(e => received = e.Data.GetLocal(format)))));
            OffscreenWindow window = platform.Windows.Single();
            window.Settle();
            try
            {
                window.Move(new Point(10, 10));
                window.Down(new Point(10, 10));
                window.Move(new Point(30, 10));
                IPlatformDragSource source = window.StartedDrag ?? throw new AssertFailedException("No drag started.");
                DragImage image = window.StartedImage;
                Assert.AreEqual(new PixelSize(200, 200), image.Size);
                int center = (150 * 200 + 100) * 4;
                CollectionAssert.AreEqual(new byte[] { 200, 0, 0, 255 }, image.Pixels.AsSpan(center, 4).ToArray(), "Read back from Direct3D 11.");
                int ink = 0;
                for (int i = 0; i < 200 * 60 * 4; i += 4)
                {
                    if (image.Pixels[i] < 150)
                        ink++;
                }

                Assert.IsGreaterThan(20, ink, "The label's glyphs were drawn into the image from the window's atlas.");

                // The drag reaches the window's own drop target through OLE with this assembly's data object.
                OleDataObject data = OleDataObject.Create(source, null);
                try
                {
                    uint effect = Ole.DROPEFFECT_COPY | Ole.DROPEFFECT_MOVE;
                    window.OleTarget!.Enter(data.Native, Ole.MK_LBUTTON, new POINT { X = 150, Y = 50 }, &effect);
                    Assert.AreEqual(Ole.DROPEFFECT_MOVE, effect, "Move first within the application.");
                    window.OleTarget.Dropped(data.Native, 0, new POINT { X = 150, Y = 50 }, &effect);
                }
                finally
                {
                    Com.Release(data.Native);
                }

                source.Ended(DragEffects.Move);
                Assert.AreSame(card, received);
                Assert.AreEqual(0, serialised);
                Assert.AreEqual(DragEffects.Move, result!.Value.Effect);
            }
            finally
            {
                window.ReleaseDropTarget();
                host.Close();
            }
        });
    }

    // ---- A real window, in the interactive session ----

    [TestMethod]
    public void AWindowIsRegisteredWhenItsFirstDropTargetMountsAndRevokedWhenItCloses()
    {
        InteractiveSession.Require();
        StaThread.Run(() =>
        {
            using var platform = new WindowsPlatform { OpensWindowsInactive = true };
            WindowHost? host = null;
            platform.Run(() =>
            {
                host = WindowHost.Open(platform, new Window("Drop", new Size(160, 120), () => Stack().OnDrop(_ => { })));
                var window = (Win32Window)host.Window;
                Assert.IsNotNull(window.DropTarget);
                Assert.AreEqual(OleTesting.DRAGDROP_E_ALREADYREGISTERED, Ole.RegisterDragDrop(window.NativeWindow, window.DropTarget.Native));
                float threshold = window.DragThreshold;
                Assert.IsTrue(threshold > 0 && threshold <= 16, "SM_CXDRAG in logical pixels: " + threshold);
                OleDropTarget target = window.DropTarget;
                host.Close();
                Assert.IsNull(window.DropTarget, "Revoked when the window was destroyed.");
                _ = target;
            });
        });
    }
}
