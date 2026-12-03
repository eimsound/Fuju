using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// A sheet begun on a small window and ended by its token after half a second, which runs the completion handler
/// block; the test checks that the sheet does not activate the application. Choosing a file needs a person.
/// </summary>
[TestClass]
public sealed class FileDialogTests
{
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
