using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>A drag source with counted providers, standing in for the core's.</summary>
internal sealed class TestDragSource : IPlatformDragSource
{
    public static readonly DataFormat Card = DataFormat.Custom("com.example.fuju-test.card");
    public static readonly DataFormat LocalOnly = DataFormat.Custom("com.example.fuju-test.local");

    public int Provided { get; private set; }

    public DragEffects? EndedWith { get; private set; }

    public DataFormat[] Formats => [Card, LocalOnly, DataFormat.Files, DataFormat.Url, DataFormat.Text];

    public DragEffects AllowedEffects => DragEffects.Copy | DragEffects.Move;

    public bool IsExportable(DataFormat format) => format != LocalOnly;

    public object? Provide(DataFormat format)
    {
        Provided++;
        return format.Kind switch
        {
            DataFormatKind.Text => "héllo, 世界",
            DataFormatKind.Url => "https://example.com/fuju",
            DataFormatKind.Files => new[] { "/System/Library/CoreServices/SystemVersion.plist", "/tmp" },
            _ when format == Card => new byte[] { 1, 2, 3, 250 },
            _ => null,
        };
    }

    public void Ended(DragEffects effect) => EndedWith = effect;
}

/// <summary>
/// AppKit drag and drop with real objects: the drag's pasteboard items written to a real (uniquely named) pasteboard
/// and read back, so that the data provider runs as it does for another application; and the content view's dragging
/// destination methods called with a dragging info object that stands in for AppKit's, on a real window with the core
/// on top. A dragging session itself follows the mouse, so it is not started here.
/// </summary>
[TestClass]
public sealed unsafe class DragDropTests
{
    private static readonly void* s_send = LibSystem.Symbol("objc_msgSend"u8);

    // ---- A stand-in for AppKit's NSDraggingInfo ----

    private static nint s_infoClass;
    private static nint s_infoPasteboard;
    private static nint s_infoSource;
    private static nuint s_infoMask;
    private static CGPoint s_infoLocation;

    private static nint DraggingInfo()
    {
        if (s_infoClass == 0)
        {
            ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuTestDraggingInfo"u8);
            builder.AddMethod(ObjC.Sel("draggingPasteboard"u8), (delegate* unmanaged<nint, nint, nint>)&InfoPasteboard, "@@:"u8);
            builder.AddMethod(ObjC.Sel("draggingSource"u8), (delegate* unmanaged<nint, nint, nint>)&InfoSource, "@@:"u8);
            builder.AddMethod(ObjC.Sel("draggingSourceOperationMask"u8), (delegate* unmanaged<nint, nint, nuint>)&InfoMask, "Q@:"u8);
            builder.AddMethod(ObjC.Sel("draggingLocation"u8), (delegate* unmanaged<nint, nint, CGPoint>)&InfoLocation, "{CGPoint=dd}@:"u8);
            s_infoClass = builder.Register();
        }

        return Msg.Id(Msg.Id(s_infoClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
    }

    [UnmanagedCallersOnly]
    private static nint InfoPasteboard(nint self, nint cmd) => s_infoPasteboard;

    [UnmanagedCallersOnly]
    private static nint InfoSource(nint self, nint cmd) => s_infoSource;

    [UnmanagedCallersOnly]
    private static nuint InfoMask(nint self, nint cmd) => s_infoMask;

    [UnmanagedCallersOnly]
    private static CGPoint InfoLocation(nint self, nint cmd) => s_infoLocation;

    private static nuint Send(nint receiver, nint selector, nint argument) =>
        ((delegate* unmanaged<nint, nint, nint, nuint>)s_send)(receiver, selector, argument);

    private static void SendVoid(nint receiver, nint selector, nint argument) =>
        ((delegate* unmanaged<nint, nint, nint, void>)s_send)(receiver, selector, argument);

    private static nint UniquePasteboard() => Msg.Id(ObjC.Class("NSPasteboard"u8), MacDesktop.Sel.PasteboardWithUniqueName);

    private static void Write(nint pasteboard, nint[] items)
    {
        Msg.Int(pasteboard, AppKit.Sel.ClearContents);
        nint array = Msg.Id(Msg.Id(ObjC.Class("NSMutableArray"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        foreach (nint item in items)
            Msg.Void(array, MacDesktop.Sel.AddObject, item);
        Assert.AreNotEqual(0, (int)Msg.Bool(pasteboard, MacDesktop.Sel.WriteObjects, array), "writeObjects:");
        ObjC.Release(array);
    }

    [TestMethod]
    public void TheDragsPasteboardItemsPromiseEveryFormatAndProvideItOnlyWhenRead()
    {
        MainThread.Invoke(() =>
        {
            AppKit.EnsureLoaded();
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            var source = new TestDragSource();
            var session = new MacDragSession(source);
            nint pasteboard = UniquePasteboard();
            try
            {
                nint[] items = session.CreateItems();
                Assert.HasCount(2, items, "One item per file; the first carries the promises.");
                Assert.AreEqual(1, source.Provided, "Only the files, which AppKit wants when the drag starts.");
                Write(pasteboard, items);

                DataFormat[] formats = MacDragData.ReadFormats(pasteboard);
                CollectionAssert.AreEquivalent(new[] { DataFormat.Files, DataFormat.Url, DataFormat.Text, TestDragSource.Card }, formats,
                    "The format without a serialiser stays in the process; Fuju's own marker is not a format.");
                Assert.AreEqual(1, source.Provided, "Listing types provides nothing.");

                Assert.AreEqual("héllo, 世界", MacDragData.Read(pasteboard, DataFormat.Text));
                Assert.AreEqual(2, source.Provided, "The data provider ran for the read.");
                Assert.AreEqual("https://example.com/fuju", MacDragData.Read(pasteboard, DataFormat.Url));
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 250 }, (byte[])MacDragData.Read(pasteboard, TestDragSource.Card)!);
                StorageItem[] files = (StorageItem[])MacDragData.Read(pasteboard, DataFormat.Files)!;
                CollectionAssert.AreEqual(new[] { "/System/Library/CoreServices/SystemVersion.plist", "/tmp" }, files.Select(f => f.LocalPath).ToArray());
                Assert.IsNull(MacDragData.Read(pasteboard, TestDragSource.LocalOnly));
            }
            finally
            {
                Msg.Void(pasteboard, MacDesktop.Sel.ReleaseGlobally);
                session.Abandon();
            }

            Assert.AreEqual(DragEffects.None, source.EndedWith);
        }, TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public void TheContentViewTakesADropFromAnotherApplicationThroughTheCore()
    {
        StorageItem[]? dropped = null;
        nuint entered = 99, outside = 99;
        bool performed = false;
        DragEffects allowedSeen = default;
        using var platform = new ApplePlatform();
        IDisposable? watchdog = null, poll = null;
        try
        {
            MainThread.Invoke(() =>
            {
                platform.Run(() =>
                {
                    WindowHost host = WindowHost.Open(platform, new Window("Drop", new Size(200, 100), () => Row(
                        Stack().Width(100).Height(100),
                        Stack().Width(100).Height(100).DropTarget(DragEffects.Copy | DragEffects.Move, DataFormat.Files)
                            .OnDragEnter(e => allowedSeen = e.AllowedEffects)
                            .OnDrop(DropHandlers.ReadFiles(f => dropped = f)))));
                    var window = (MacWindow)host.Window;
                    Assert.IsTrue(window.AcceptsDrops);
                    watchdog = RunLoopTimer.After(10, host.Close);
                    poll = RunLoopTimer.When(() => host.Root?.Size.Width > 0, () => SimulateDrop(window, host));
                });
            }, TimeSpan.FromSeconds(30));
        }
        finally
        {
            MainThread.Invoke(() =>
            {
                poll?.Dispose();
                watchdog?.Dispose();
            }, TimeSpan.FromSeconds(10));
        }

        void SimulateDrop(MacWindow window, WindowHost host)
        {
                using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
                nint pasteboard = UniquePasteboard();
                nint info = DraggingInfo();
                try
                {
                    nint item = Msg.Id(Msg.Id(Msg.Id(ObjC.Class("NSPasteboardItem"u8), Foundation.Sel.Alloc), Foundation.Sel.Init), AppKit.Sel.Autorelease);
                    nint url = Msg.Id(MacDesktop.FileUrl("/System/Library/CoreServices/SystemVersion.plist"), MacDesktop.Sel.AbsoluteString);
                    Msg.Bool(item, MacDesktop.Sel.SetStringForType, url, Foundation.NewString(MacDesktop.TypeFileUrl));
                    Msg.Bool(item, MacDesktop.Sel.SetStringForType, Foundation.NewString("dropped text"), Foundation.NewString(MacDesktop.TypeText));
                    Write(pasteboard, [item]);

                    s_infoPasteboard = pasteboard;
                    s_infoSource = 0;
                    s_infoMask = MacDesktop.DragOperationCopy | MacDesktop.DragOperationGeneric;
                    // draggingLocation is in window coordinates, whose origin is the bottom left of the content.
                    s_infoLocation = new CGPoint(20, 50);
                    outside = Send(window.NativeView, MacDesktop.DragSel.DraggingEntered, info);
                    s_infoLocation = new CGPoint(150, 50);
                    entered = Send(window.NativeView, MacDesktop.DragSel.DraggingUpdated, info);
                    performed = Send(window.NativeView, MacDesktop.DragSel.PerformDragOperation, info) != 0;
                }
                finally
                {
                    ObjC.Release(info);
                    Msg.Void(pasteboard, MacDesktop.Sel.ReleaseGlobally);
                    host.Close();
                }
        }

        Assert.AreEqual(MacDesktop.DragOperationNone, outside, "Over the box that is no target.");
        Assert.AreEqual(MacDesktop.DragOperationCopy, entered, "Copy first for a drag from elsewhere.");
        Assert.AreEqual(DragEffects.Copy | DragEffects.Move, allowedSeen, "Generic counts as move.");
        Assert.IsTrue(performed);
        Assert.AreEqual("/System/Library/CoreServices/SystemVersion.plist", dropped!.Single().LocalPath);
    }

    // ---- File promises ----

    private static nint s_receiverClass;

    /// <summary>
    /// A stand-in for an <c>NSFilePromiseReceiver</c> that promises two files with one item, as an older source does, and
    /// writes one of them: AppKit calls real promises in only while it runs a drag.
    /// </summary>
    private static nint Receiver()
    {
        if (s_receiverClass == 0)
        {
            ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuTestFilePromiseReceiver"u8);
            builder.AddMethod(MacDesktop.DragSel.FileNames, (delegate* unmanaged<nint, nint, nint>)&PromisedNames, "@@:"u8);
            builder.AddMethod(MacDesktop.DragSel.ReceivePromisedFiles, (delegate* unmanaged<nint, nint, nint, nint, nint, nint, void>)&ReceivePromised, "v@:@@@@?"u8);
            s_receiverClass = builder.Register();
        }

        return Msg.Id(Msg.Id(s_receiverClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
    }

    [UnmanagedCallersOnly]
    private static nint PromisedNames(nint self, nint cmd) =>
        Msg.Id(MacDesktop.NewStringArray(["promised.txt", "refused.txt"]), AppKit.Sel.Autorelease);

    [UnmanagedCallersOnly]
    private static void ReceivePromised(nint self, nint cmd, nint folder, nint options, nint queue, nint reader)
    {
        string path = Path.Combine(MacDesktop.PathOfUrl(folder)!, "promised.txt");
        File.WriteAllText(path, "promised text");
        // void (^)(NSURL *, NSError *): the invoke function is the block's fourth field.
        var invoke = (delegate* unmanaged<nint, nint, nint, void>)(*(void**)(reader + 16));
        invoke(reader, MacDesktop.FileUrl(path), 0);
        invoke(reader, MacDesktop.FileUrl(path + ".refused"), Msg.Id(Msg.Id(ObjC.Class("NSError"u8), Foundation.Sel.Alloc), Foundation.Sel.Init));
    }

    [TestMethod]
    public void PromisedFilesAreWrittenToATemporaryFolderAndReadOnceAllAreAnswered()
    {
        Task<object?>? read = null;
        var platform = new ApplePlatform();
        IDisposable? watchdog = null, poll = null;
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                using (ObjC.AutoreleasePool())
                {
                    nint receivers = Msg.Id(ObjC.Class("NSArray"u8), MacDesktop.DragSel.ArrayWithObject, Receiver());
                    read = FilePromises.Receive(receivers);
                }

                Assert.IsFalse(read.IsCompleted, "Completes on the main thread, later.");
                watchdog = RunLoopTimer.After(10, platform.Quit);
                poll = RunLoopTimer.When(() => read.IsCompleted, platform.Quit);
            });
            poll?.Dispose();
            watchdog?.Dispose();
        }, TimeSpan.FromSeconds(30));

        Assert.IsTrue(read!.IsCompletedSuccessfully);
        StorageItem file = ((StorageItem[])read.Result!).Single();
        Assert.AreEqual("promised.txt", file.Name);
        Assert.AreEqual("promised text", File.ReadAllText(file.LocalPath!));
        Assert.IsFalse(((FileItem)file).CanWrite, "A copy.");
        MainThread.Invoke(platform.Dispose, TimeSpan.FromSeconds(10));
        Assert.IsFalse(File.Exists(file.LocalPath), "Deleted when the application ends.");
    }

    [TestMethod]
    public void APromiseShowsAsFilesAndIsNotCalledInOutsideTheDrop()
    {
        MainThread.Invoke(() =>
        {
            AppKit.EnsureLoaded();
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            nint pasteboard = UniquePasteboard();
            try
            {
                nint provider = Msg.Id(Msg.Id(ObjC.Class("NSFilePromiseProvider"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
                Msg.Void(provider, ObjC.Sel("setFileType:"u8), Foundation.NewString("public.plain-text"));
                Write(pasteboard, [provider]);
                using var data = new MacDragData(pasteboard, null);
                CollectionAssert.Contains(data.Formats, DataFormat.Files);
                ValueTask<object?> read = data.ReadAsync(DataFormat.Files, default);
                Assert.IsTrue(read.IsCompletedSuccessfully);
                Assert.IsNull(read.Result, "AppKit would end the process.");
            }
            finally
            {
                Msg.Void(pasteboard, MacDesktop.Sel.ReleaseGlobally);
            }
        }, TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public void ADragFromThisProcessIsRecognisedByItsSourceAndReadWithoutThePasteboard()
    {
        IPlatformDragData? data = null;
        var events = new RecordingDropEvents();
        var source = new TestDragSource();
        var platform = new ApplePlatform();
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                var window = (MacWindow)platform.CreateWindow(new WindowOptions("Drop", new Size(120, 80)) { ShowInactive = true }, new NullEvents());
                using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
                var session = new MacDragSession(source);
                nint info = DraggingInfo();
                try
                {
                    window.EnableDrop(events);
                    s_infoPasteboard = UniquePasteboard();
                    s_infoSource = session.Native;
                    s_infoMask = MacDesktop.DragOperationMove | MacDesktop.DragOperationGeneric;
                    s_infoLocation = new CGPoint(10, 10);
                    Send(window.NativeView, MacDesktop.DragSel.DraggingEntered, info);
                    data = events.Data;
                    SendVoid(window.NativeView, MacDesktop.DragSel.DraggingExited, info);
                }
                finally
                {
                    Msg.Void(s_infoPasteboard, MacDesktop.Sel.ReleaseGlobally);
                    ObjC.Release(info);
                    session.Abandon();
                    window.Close();
                    window.Dispose();
                }
            });
        }, TimeSpan.FromSeconds(30));

        Assert.AreSame(source, data!.LocalSource);
        CollectionAssert.AreEqual(source.Formats, data.Formats);
        Assert.AreEqual(DragEffects.Move, events.Allowed);
        Assert.AreEqual(0, source.Provided);
        CollectionAssert.AreEqual(new[] { "enter", "leave" }, events.Calls);
    }

    [TestMethod]
    public void ABlockCallsBackWithItsArgumentAndFreesItsStateWhenReleased()
    {
        var calls = new List<nint>();
        WeakReference weak = MakeAndRun(calls);
        Assert.AreEqual(42, calls.Single());
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(weak.IsAlive, "The dispose helper freed the handle when the last reference went.");
    }

    private static WeakReference MakeAndRun(List<nint> calls)
    {
        var state = new BlockState(calls);
        void* block = Blocks.WithInteger(state, &BlockState.Called);
        void* copy = Blocks.Copy(block);
        Blocks.Release(block);
        // A block's invoke function is the fourth field: isa, flags and reserved (two ints), then invoke.
        var invoke = (delegate* unmanaged<void*, nint, void>)(*(void**)((byte*)copy + 16));
        invoke(copy, 42);
        Blocks.Release(copy);
        return new WeakReference(state);
    }

    private sealed class BlockState(List<nint> calls)
    {
        public static void Called(object state, nint argument) => ((BlockState)state)._calls.Add(argument);

        private readonly List<nint> _calls = calls;
    }

    private sealed class NullEvents : IWindowEvents
    {
        public void OnFrame(TimeSpan timestamp)
        {
        }

        public void OnResize(Size size, float scale)
        {
        }

        public void OnPointer(in PointerEvent pointerEvent)
        {
        }

        public void OnCloseRequested()
        {
        }

        public void OnClosed()
        {
        }
    }
}

/// <summary>Asynchronous drop handlers, outside the unsafe test classes (an async lambda may not be written in an unsafe context).</summary>
internal static class DropHandlers
{
    public static Func<DropEventArgs, Task> ReadFiles(Action<StorageItem[]?> files) => async e => files(await e.Data.GetFilesAsync());
}

/// <summary>The core's side of a drop target, recording what AppKit's calls became.</summary>
internal sealed class RecordingDropEvents : IDropEvents
{
    public List<string> Calls { get; } = [];

    public IPlatformDragData? Data { get; private set; }

    public DragEffects Allowed { get; private set; }

    public DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("enter");
        Data = data;
        Allowed = allowed;
        return allowed & DragEffects.Move;
    }

    public DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("over");
        return allowed & DragEffects.Move;
    }

    public void DragLeave() => Calls.Add("leave");

    public DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add("drop");
        return allowed & DragEffects.Move;
    }
}
