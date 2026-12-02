using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The open and save panels as this assembly configures them, read back from real <c>NSOpenPanel</c> and
/// <c>NSSavePanel</c> objects, and a sheet begun on a small window and ended by its token after half a second, which
/// runs the completion handler block; the test checks that the sheet does not activate the application. Choosing a
/// file needs a person.
/// </summary>
[TestClass]
public sealed unsafe class FileDialogTests
{
    private static string? StringOf(nint panel, nint selector) => MacDesktop.String(Msg.Id(panel, selector));

    [TestMethod]
    public void AnOpenPanelIsConfiguredFromTheOptions()
    {
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            var request = new MacFilePanel(FileDialogKind.Open, true,
                new FileDialogOptions { Title = "Pick an image", Filters = [new("Images", "png", ".jpg")], Folder = "/System/Library" }, default);
            nint panel = request.Create();
            request.Configure(panel);
            Assert.AreEqual(1, (int)Msg.Bool(panel, MacDesktop.PanelSel.AllowsMultipleSelection));
            Assert.AreEqual(1, (int)Msg.Bool(panel, MacDesktop.PanelSel.CanChooseFiles));
            Assert.AreEqual(0, (int)Msg.Bool(panel, MacDesktop.PanelSel.CanChooseDirectories));
            Assert.AreEqual("Pick an image", StringOf(panel, MacDesktop.PanelSel.Message));
            Assert.AreEqual("/System/Library", MacDesktop.PathOfUrl(Msg.Id(panel, MacDesktop.PanelSel.DirectoryURL)));
            nint types = Msg.Id(panel, MacDesktop.PanelSel.AllowedContentTypes);
            Assert.AreEqual(2u, (uint)Msg.UInt(types, MacDesktop.Sel.Count));
            Assert.AreEqual("png", StringOf(Msg.Id(types, MacDesktop.Sel.ObjectAtIndex, (nuint)0), MacDesktop.Sel.PreferredFilenameExtension));
        }, TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public void SaveAndFolderPanelsGetTheirOwnSettings()
    {
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            var save = new MacFilePanel(FileDialogKind.Save, true, new FileDialogOptions { DefaultName = "report.txt", Filters = [new("All", "*")] }, default);
            nint savePanel = save.Create();
            save.Configure(savePanel);
            Assert.AreEqual("report.txt", StringOf(savePanel, MacDesktop.PanelSel.NameFieldStringValue));
            Assert.AreEqual(0u, (uint)Msg.UInt(Msg.Id(savePanel, MacDesktop.PanelSel.AllowedContentTypes), MacDesktop.Sel.Count), "A filter for every file allows everything.");

            var folders = new MacFilePanel(FileDialogKind.Folder, false, new FileDialogOptions(), default);
            nint folderPanel = folders.Create();
            folders.Configure(folderPanel);
            Assert.AreEqual(1, (int)Msg.Bool(folderPanel, MacDesktop.PanelSel.CanChooseDirectories));
            Assert.AreEqual(0, (int)Msg.Bool(folderPanel, MacDesktop.PanelSel.CanChooseFiles));
            Assert.AreEqual(0, (int)Msg.Bool(folderPanel, MacDesktop.PanelSel.AllowsMultipleSelection));
        }, TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public void ASheetEndedByItsTokenCompletesThroughItsBlockAsCancelled()
    {
        using var platform = new ApplePlatform();
        Task<FileItem[]?>? shown = null;
        MacWindow? window = null;
        bool wasUp = false, activeDuringSheet = false, activeBefore = false;
        using var cancel = new CancellationTokenSource();
        MainThread.Invoke(() =>
        {
            platform.Run(() =>
            {
                activeBefore = Msg.Bool(Msg.Id(ObjC.Class("NSApplication"u8), AppKit.Sel.SharedApplication), AppKit.Sel.IsActive) != 0;
                MacWindow opened = (MacWindow)platform.CreateWindow(new WindowOptions("Fuju test", new Size(320, 240)) { ShowInactive = true }, new SilentEvents());
                window = opened;
                shown = opened.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions { Title = "Fuju test" }, cancel.Token);
                IDisposable watchdog = RunLoopTimer.After(10, opened.Close);
                IDisposable cancelling = RunLoopTimer.When(
                    () => Msg.Id(opened.NativeWindow, ObjC.Sel("attachedSheet"u8)) != 0,
                    () =>
                    {
                        wasUp = !shown.IsCompleted;
                        activeDuringSheet = Msg.Bool(Msg.Id(ObjC.Class("NSApplication"u8), AppKit.Sel.SharedApplication), AppKit.Sel.IsActive) != 0;
                        cancel.Cancel();
                    });
                shown.ContinueWith(_ => platform.Post(() =>
                {
                    cancelling.Dispose();
                    watchdog.Dispose();
                    opened.Close();
                }), TaskScheduler.Default);
            });
        }, TimeSpan.FromSeconds(30));
        window?.Dispose();

        Assert.IsTrue(wasUp, "The sheet was up until the token ended it.");
        Assert.IsFalse(!activeBefore && activeDuringSheet, "The sheet must not activate the application (take the focus).");
        Assert.IsTrue(shown!.IsCanceled, "Status: " + shown.Status);
    }

    private sealed class SilentEvents : IWindowEvents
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
