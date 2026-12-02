using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Plain text on the Win32 clipboard, and the retries while another program holds it open.
/// </summary>
/// <remarks>
/// The clipboard belongs to the window station. These tests only run in session 0 (the SSH session), whose
/// clipboard is not the user's; in the interactive session they are inconclusive rather than overwrite what the
/// user copied.
/// </remarks>
[TestClass]
public sealed unsafe class ClipboardTests
{
    private static void RequireOwnClipboard()
    {
        if (InteractiveSession.IsInteractive)
            Assert.Inconclusive("Would replace the clipboard of the user's session; runs in session 0 only.");
    }

    [TestMethod]
    public void TextRoundTripsThroughTheClipboard()
    {
        RequireOwnClipboard();
        string? read = "unset", afterClear = "unset";
        bool written = false, canceled = false;
        KeyModifiers primary = default;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = ((IPlatform)platform).Clipboard!;
            primary = ((IPlatform)platform).PrimaryModifier;
            written = clipboard.SetTextAsync("héllo, 世界 🌍\r\nline two").Result;
            read = clipboard.GetTextAsync().Result;
            canceled = clipboard.GetTextAsync(new CancellationToken(true)).IsCanceled;

            Assert.AreNotEqual(0, User32.OpenClipboard(0));
            User32.EmptyClipboard();
            User32.CloseClipboard();
            afterClear = clipboard.GetTextAsync().Result;
            Assert.AreSame(clipboard, ((IPlatform)platform).Clipboard, "one clipboard per platform");
        });

        Assert.IsTrue(written);
        Assert.AreEqual("héllo, 世界 🌍\r\nline two", read);
        Assert.IsNull(afterClear, "no text on the clipboard");
        Assert.IsTrue(canceled);
        Assert.AreEqual(KeyModifiers.Control, primary);
    }

    [TestMethod]
    public void OpeningIsRetriedWhileAnotherProgramHoldsTheClipboard()
    {
        RequireOwnClipboard();
        bool writtenAfterShortHold = false, writtenDuringLongHold = true;
        int attemptsAfterShortHold = 0;
        string? readDuringLongHold = "unset";
        long longHoldMilliseconds = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Clipboard clipboard = (Win32Clipboard)((IPlatform)platform).Clipboard!;
            clipboard.SetTextAsync("before").AsTask().Wait();

            // Another thread opens the clipboard (with no window, as a program may) and holds it.
            static Thread Hold(ManualResetEventSlim opened, int milliseconds) => new(() =>
            {
                bool open = User32.OpenClipboard(0) != 0;
                opened.Set();
                if (!open)
                    return;
                Thread.Sleep(milliseconds);
                User32.CloseClipboard();
            });

            using (ManualResetEventSlim opened = new())
            {
                Thread holder = Hold(opened, 25);
                holder.Start();
                opened.Wait();
                writtenAfterShortHold = clipboard.SetTextAsync("after a short hold").Result;
                attemptsAfterShortHold = clipboard.LastAttempts;
                holder.Join();
            }

            using (ManualResetEventSlim opened = new())
            {
                Thread holder = Hold(opened, 1000);
                holder.Start();
                opened.Wait();
                long start = Environment.TickCount64;
                writtenDuringLongHold = clipboard.SetTextAsync("refused").Result;
                readDuringLongHold = clipboard.GetTextAsync().Result;
                longHoldMilliseconds = Environment.TickCount64 - start;
                holder.Join();
            }
        });

        Assert.IsTrue(writtenAfterShortHold, "written once the other program closed the clipboard");
        Assert.IsTrue(attemptsAfterShortHold > 1, "it took retries (" + attemptsAfterShortHold + ")");
        Assert.IsFalse(writtenDuringLongHold, "refused while held for longer than the retries last");
        Assert.IsNull(readDuringLongHold);
        Assert.IsTrue(longHoldMilliseconds < 1000, "gave up while the other program still held it (" + longHoldMilliseconds + " ms for both)");
    }
}
