using System.Globalization;
using System.Text;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The clipboard's text and other formats, read back through the Win32 clipboard. What the person
/// at the machine had on it is put back after the tests (<see cref="PersonsClipboard"/>).
/// </summary>
[TestClass]
public sealed unsafe class ClipboardTests
{
    private const string Custom = "application/x-fuju-test";

    private static PersonsClipboard? s_persons;

    [ClassInitialize]
    public static void Save(TestContext context) => s_persons = PersonsClipboard.Save();

    [ClassCleanup]
    public static void Restore() => s_persons?.Restore();

    [TestMethod]
    public void ContentPutsHtmlWithExactOffsetsAndACustomFormatBesideTheText()
    {
        const string fragment = "<b>héllo</b> 世界 🌍";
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
    public void FilesAreCopiedAndCutAsExplorerWritesThem()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = platform.Clipboard!;
            string first = Path.Combine(Path.GetTempPath(), "a b é.txt");
            string second = Path.Combine(Path.GetTempPath(), "100% #1.png");
            Assert.IsTrue(clipboard.SetTextAsync("text").Result);
            Assert.IsFalse(clipboard.HasFiles);
            Assert.IsNull(clipboard.GetFilesAsync().Result);
            Assert.IsFalse(clipboard.SetFilesAsync([]).Result);
            Assert.AreEqual("text", clipboard.GetTextAsync().Result, "no files leave the clipboard as it was");

            Assert.IsTrue(clipboard.SetFilesAsync([StorageItem.FromPath(first), StorageItem.FromPath(second)]).Result);
            Assert.IsTrue(clipboard.HasFiles);
            Assert.IsFalse(clipboard.HasImage, "an image file is a file, not an image");
            Assert.IsFalse(clipboard.HasText);
            Assert.AreEqual(1u, BitConverter.ToUInt32(Read(Win32Clipboard.DropEffectFormatName)));
            Assert.IsFalse(clipboard.HasCutFilesAsync().Result);
            CollectionAssert.AreEqual(new[] { first, second }, Array.ConvertAll(clipboard.GetFilesAsync().Result!, f => f.LocalPath));

            Assert.IsTrue(clipboard.SetFilesAsync([StorageItem.FromPath(first)], cut: true).Result);
            Assert.AreEqual(2u, BitConverter.ToUInt32(Read(Win32Clipboard.DropEffectFormatName)));
            Assert.IsTrue(clipboard.HasCutFilesAsync().Result);

            Assert.IsTrue(clipboard.SetTextAsync("text").Result);
            Assert.IsFalse(clipboard.HasFiles);
            Assert.IsFalse(clipboard.HasCutFilesAsync().Result);
        });
    }

    [TestMethod]
    public void AnotherProgramsHtmlIsReadAsItsFragmentAndItsFormatsAreSeenWithoutReading()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = platform.Clipboard!;

            // As a browser writes it since Windows 10 20H2: version 1.0, a source address, and context around the fragment.
            const string fragment = "<b>bold</b> and <i>héllo</i> 世界";
            const string before = "<html><body>\r\n<ul><li><!--StartFragment-->";
            const string after = "<!--EndFragment--></li></ul>\r\n</body></html>";
            string Header(int startHtml, int endHtml, int startFragment, int endFragment) => string.Create(CultureInfo.InvariantCulture,
                $"Version:1.0\r\nStartHTML:{startHtml:D10}\r\nEndHTML:{endHtml:D10}\r\nStartFragment:{startFragment:D10}\r\nEndFragment:{endFragment:D10}\r\nSourceURL:https://example.com/page\r\n");
            int headerLength = Header(0, 0, 0, 0).Length;
            int start = headerLength + before.Length;
            int end = start + Encoding.UTF8.GetByteCount(fragment);
            byte[] html = Encoding.UTF8.GetBytes(Header(headerLength, end + after.Length, start, end) + before + fragment + after + "\0");
            Write((Win32Clipboard)clipboard, ("HTML Format", html), ("text/markdown", Encoding.UTF8.GetBytes("**bold**\0")));

            Assert.AreEqual(fragment, clipboard.GetFormatAsync("TEXT/HTML").Result);
            Assert.AreEqual("**bold**", clipboard.GetFormatAsync("text/markdown").Result);
            Assert.IsTrue(clipboard.HasFormatAsync("text/html").Result);
            Assert.IsTrue(clipboard.HasFormatAsync("text/markdown").Result);
            Assert.IsFalse(clipboard.HasFormatAsync("text/plain").Result, "only what was written");
            Assert.IsNull(clipboard.GetFormatAsync(Custom).Result);
            Assert.IsFalse(clipboard.HasFormatAsync(Custom).Result);

            // What the platform writes it reads back as written.
            var content = new ClipboardContent("plain");
            content.Set("text/html", fragment);
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);
            Assert.AreEqual("plain", clipboard.GetFormatAsync("text/plain").Result);
            Assert.IsTrue(clipboard.HasFormatAsync("text/plain").Result);
        });
    }

    [TestMethod]
    public void AFragmentWhoseOffsetsAreWrongIsFoundByItsCommentsAndOneWithoutContextByItsOffsets()
    {
        byte[] wrong = Encoding.UTF8.GetBytes(
            "Version:0.9\r\nStartHTML:0000000105\r\nEndHTML:0000000999\r\nStartFragment:0000000900\r\nEndFragment:0000000990\r\n" +
            "<html><body><!--StartFragment--><u>u</u><!--EndFragment--></body></html>");
        Assert.AreEqual("<u>u</u>", Win32Clipboard.HtmlFragment(wrong));

        const string header = "Version:1.0\r\nStartHTML:-1\r\nEndHTML:-1\r\nStartFragment:0000000092\r\nEndFragment:0000000100\r\n";
        Assert.AreEqual("<s>s</s>", Win32Clipboard.HtmlFragment(Encoding.UTF8.GetBytes(header + "abc<s>s</s>xyz")));
        Assert.AreEqual("<p>no header</p>", Win32Clipboard.HtmlFragment("<p>no header</p>"u8));
    }

    [TestMethod]
    public void ImagesRoundTripAsPngAndConvertFromDib()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IClipboard clipboard = platform.Clipboard!;
            byte[] png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");

            Assert.IsTrue(clipboard.SetImageAsync(png).Result);
            Assert.IsTrue(clipboard.HasImage == true);
            Assert.IsTrue(clipboard.HasFormatAsync("image/png").Result);
            Assert.IsFalse(clipboard.HasText ?? true, "only the image is on the clipboard");
            Assert.IsTrue(User32.IsClipboardFormatAvailable(User32.CF_DIBV5) != 0, "CF_DIBV5 is offered");
            Assert.IsTrue(User32.IsClipboardFormatAvailable(User32.CF_DIB) != 0, "CF_DIB is offered");
            CollectionAssert.AreEqual(png, Read("PNG"), "PNG is offered beside the DIB formats");
            byte[]? pasted = clipboard.GetImageAsync().Result;
            Assert.IsNotNull(pasted);
            Assert.AreEqual(1, new PngDecoder().Decode(pasted, default, CancellationToken.None).Width);

            // Another program's DIBV5 is converted to PNG.
            byte[] straight = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255];
            WriteRaw((Win32Clipboard)clipboard, User32.CF_DIBV5, Win32Clipboard.BuildDibV5(2, 2, straight));
            byte[]? fromDib = clipboard.GetImageAsync().Result;
            Assert.IsNotNull(fromDib);
            DecodedImage image = new PngDecoder().Decode(fromDib, default, CancellationToken.None);
            Assert.AreEqual(2, image.Width);
            Assert.AreEqual(2, image.Height);
            CollectionAssert.AreEqual(straight, image.Frames[0].Pixels, "the DIB pixels survive the conversion");

        });
    }

    private static void WriteRaw(Win32Clipboard clipboard, uint format, byte[] data)
    {
        Assert.IsTrue(clipboard.Open(CancellationToken.None), "OpenClipboard");
        try
        {
            Assert.AreNotEqual(0, User32.EmptyClipboard());
            nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, (nuint)data.Length);
            byte* bytes = (byte*)Kernel32.GlobalLock(memory);
            data.CopyTo(new Span<byte>(bytes, data.Length));
            Kernel32.GlobalUnlock(memory);
            Assert.AreNotEqual(0, User32.SetClipboardData(format, memory), "SetClipboardData(" + format + ")");
        }
        finally
        {
            User32.CloseClipboard();
        }
    }

    /// <summary>
    /// Puts formats on the clipboard as another program would, each a block of bytes under a registered name, opened for
    /// the platform's window: emptied without an owner, the clipboard refuses data.
    /// </summary>
    private static void Write(Win32Clipboard clipboard, params (string Name, byte[] Data)[] formats)
    {
        Assert.IsTrue(clipboard.Open(CancellationToken.None), "OpenClipboard");
        try
        {
            Assert.AreNotEqual(0, User32.EmptyClipboard());
            foreach ((string name, byte[] data) in formats)
            {
                nint memory = Kernel32.GlobalAlloc(Kernel32.GMEM_MOVEABLE, (nuint)data.Length);
                byte* bytes = (byte*)Kernel32.GlobalLock(memory);
                data.CopyTo(new Span<byte>(bytes, data.Length));
                Kernel32.GlobalUnlock(memory);
                Assert.AreNotEqual(0, User32.SetClipboardData(Format(name), memory), name);
            }
        }
        finally
        {
            User32.CloseClipboard();
        }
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

    /// <summary>
    /// The bytes of a registered format, read with the clipboard opened without an owner. It is opened the way the
    /// platform opens it, retried while another process holds it: clipboard listeners (clipboard history,
    /// remote-desktop clients) open it to read each write.
    /// </summary>
    private static byte[] Read(string name)
    {
        Assert.IsTrue(new Win32Clipboard(0).Open(CancellationToken.None), "OpenClipboard");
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
