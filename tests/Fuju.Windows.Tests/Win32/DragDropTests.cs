using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// OLE drag and drop with real objects: the system's own data objects passed to this assembly's <c>IDropTarget</c>,
/// this assembly's <c>IDataObject</c> read back through OLE (directly and through the shell's drag image helper),
/// and the core on top. <c>DoDragDrop</c> itself waits for a person's mouse, so it is not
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

                // Through the interface, as another process would see it.
                DataFormat[] formats = OleDragData.ReadFormats(native);
                CollectionAssert.AreEquivalent(new[] { DataFormat.Files, DataFormat.Url, DataFormat.Text, TestDragSource.Card }, formats);
                Assert.AreEqual(0, source.Provided, "Listing formats renders nothing.");

                Assert.AreEqual("héllo, 世界", OleDragData.Read(native, DataFormat.Text));
                Assert.AreEqual(1, source.Provided);
                Assert.AreEqual("https://example.com/fuju", OleDragData.Read(native, DataFormat.Url));
                StorageItem[] files = (StorageItem[])OleDragData.Read(native, DataFormat.Files)!;
                Assert.AreEqual(@"C:\Windows\win.ini", files.Single().LocalPath);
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
                    StorageItem[] files = (StorageItem[])events.Data.ReadAsync(DataFormat.Files, default).Result!;
                    Assert.AreEqual(path, files.Single().LocalPath, ignoreCase: true);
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
    public void FilesGivenAsContentsAreWrittenToATemporaryFolderWithTheirFolders()
    {
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            var virtualFiles = new VirtualFiles(
                new VirtualFile("report.txt") { Bytes = "in a stream"u8.ToArray(), Medium = Ole.TYMED_ISTREAM },
                new VirtualFile("notes.txt") { Bytes = "in memory"u8.ToArray(), Medium = Ole.TYMED_HGLOBAL },
                new VirtualFile("message.msg") { Medium = Ole.TYMED_ISTORAGE },
                new VirtualFile("archive") { IsFolder = true },
                new VirtualFile(@"archive\inner.txt") { Bytes = "inside"u8.ToArray(), Medium = Ole.TYMED_ISTREAM },
                new VirtualFile(@"..\..\escape.txt") { Bytes = "kept in"u8.ToArray(), Medium = Ole.TYMED_HGLOBAL },
                new VirtualFile("refused.txt"));
            try
            {
                CollectionAssert.AreEqual(new[] { DataFormat.Files }, OleDragData.ReadFormats(virtualFiles.Native).Where(f => f.Kind == DataFormatKind.Files).ToArray());
                Assert.AreEqual(0, virtualFiles.ContentsRead, "Listing formats reads nothing.");

                StorageItem[] items = (StorageItem[])OleDragData.Read(virtualFiles.Native, DataFormat.Files)!;
                CollectionAssert.AreEqual(new[] { "report.txt", "notes.txt", "message.msg", "archive", "_" }, items.Select(i => i.Name).ToArray(),
                    "The items at the top, without the one whose contents the source did not give.");
                Assert.AreEqual("in a stream", File.ReadAllText(items[0].LocalPath!));
                Assert.AreEqual("in memory", File.ReadAllText(items[1].LocalPath!), "As long as the source says, whatever the block's size.");
                CollectionAssert.AreEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }, File.ReadAllBytes(items[2].LocalPath!)[..4], "A compound file.");
                Assert.IsInstanceOfType<FolderItem>(items[3]);
                Assert.AreEqual("inside", File.ReadAllText(Path.Combine(items[3].LocalPath!, "inner.txt")));
                string folder = Path.GetDirectoryName(items[0].LocalPath!)!;
                Assert.AreEqual("kept in", File.ReadAllText(Path.Combine(folder, "_", "_", "escape.txt")), "No name leads out of the folder.");
                Assert.IsFalse(((FileItem)items[0]).CanWrite, "A copy.");

                DroppedFiles.DeleteAll();
                Assert.IsFalse(Directory.Exists(folder));
            }
            finally
            {
                Assert.AreEqual(0u, Com.Release(virtualFiles.Native), "Everything read was released.");
            }
        });
    }

    [TestMethod]
    public void AListOfContentsThatClaimsMoreFilesThanItHoldsGivesThoseItHolds()
    {
        byte[] list = VirtualFiles.Describe([new VirtualFile("a.txt") { Bytes = [1, 2, 3] }]);
        list[0] = 200;
        OleVirtualFiles.Entry entry = OleVirtualFiles.Parse(list).Single();
        Assert.AreEqual("a.txt", entry.Name);
        Assert.AreEqual(3L, entry.Size);
        Assert.IsEmpty(OleVirtualFiles.Parse([1, 0]));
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
                Assert.IsTrue(threshold > 0, "SM_CXDRAG in logical pixels: " + threshold);
                host.Close();
                Assert.IsNull(window.DropTarget, "Revoked when the window was destroyed.");
            });
        });
    }
}
