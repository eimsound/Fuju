using System.Globalization;
using System.Text;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The clipboard's text and other formats, read back through the Win32 clipboard. The clipboard is the window
/// station's, so a test run in a session of its own does not touch the desktop user's.
/// </summary>
[TestClass]
public sealed unsafe class ClipboardTests
{
    private const string Custom = "application/x-fuju-test";

    [TestMethod]
    [DataRow("<b>plain</b> ASCII")]
    [DataRow("<b>héllo</b> 世界 🌍")]
    public void ContentPutsHtmlWithExactOffsetsAndACustomFormatBesideTheText(string fragment)
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = platform.Clipboard!;
            var content = new ClipboardContent("héllo 世界");
            content.Set("text/html", fragment);
            content.Set(Custom, "custom ✓");
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);

            Assert.AreEqual("héllo 世界", clipboard.GetTextAsync().Result);
            Assert.AreEqual("custom ✓", Utf8UpToNull(Read(Custom)));

            byte[] html = Read("HTML Format");
            int length = Array.IndexOf(html, (byte)0);
            Assert.IsGreaterThan(0, length, "CF_HTML ends with a null");
            string header = Encoding.ASCII.GetString(html, 0, 105);
            int startHtml = Offset(header, "StartHTML"), endHtml = Offset(header, "EndHTML");
            int startFragment = Offset(header, "StartFragment"), endFragment = Offset(header, "EndFragment");
            StringAssert.StartsWith(header, "Version:0.9\r\n");
            Assert.AreEqual(length, endHtml, "EndHTML is the length without the null");
            Assert.AreEqual("<html>", Encoding.ASCII.GetString(html, startHtml, 6));
            Assert.AreEqual(fragment, Encoding.UTF8.GetString(html, startFragment, endFragment - startFragment));
            StringAssert.EndsWith(Encoding.UTF8.GetString(html, 0, startFragment), "<!--StartFragment-->");
            StringAssert.StartsWith(Encoding.UTF8.GetString(html, endFragment, endHtml - endFragment), "<!--EndFragment-->");

            Assert.IsTrue(clipboard.SetTextAsync("text").Result);
            Assert.AreEqual("text", clipboard.GetTextAsync().Result);
            Assert.IsFalse(Available("HTML Format"), "Text written afterwards replaces every format");
            Assert.IsFalse(Available(Custom));
        });
    }

    [TestMethod]
    public void ContentOfPlainTextOnlyPutsTextAlone()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = platform.Clipboard!;
            var rich = new ClipboardContent("rich");
            rich.Set("text/html", "<i>rich</i>");
            Assert.IsTrue(clipboard.SetContentAsync(rich).Result);
            Assert.IsTrue(clipboard.SetContentAsync(new ClipboardContent("plain")).Result);
            Assert.AreEqual("plain", clipboard.GetTextAsync().Result);
            Assert.IsFalse(Available("HTML Format"));
        });
    }

    private static int Offset(string header, string name)
    {
        int at = header.IndexOf("\r\n" + name + ":", StringComparison.Ordinal) + name.Length + 3;
        return int.Parse(header.AsSpan(at, 10), CultureInfo.InvariantCulture);
    }

    private static uint Format(string name)
    {
        fixed (char* chars = name)
            return Ole.RegisterClipboardFormatW(chars);
    }

    private static bool Available(string name) => User32.IsClipboardFormatAvailable(Format(name)) != 0;

    /// <summary>The bytes of a registered format, read with the clipboard opened without an owner.</summary>
    private static byte[] Read(string name)
    {
        Assert.AreNotEqual(0, User32.OpenClipboard(0), "OpenClipboard");
        try
        {
            nint memory = User32.GetClipboardData(Format(name));
            Assert.AreNotEqual(0, memory, name + " is on the clipboard");
            byte* bytes = (byte*)Kernel32.GlobalLock(memory);
            try
            {
                return new ReadOnlySpan<byte>(bytes, (int)Kernel32.GlobalSize(memory)).ToArray();
            }
            finally
            {
                Kernel32.GlobalUnlock(memory);
            }
        }
        finally
        {
            User32.CloseClipboard();
        }
    }

    private static string Utf8UpToNull(byte[] bytes)
    {
        int end = Array.IndexOf(bytes, (byte)0);
        return Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end);
    }
}
