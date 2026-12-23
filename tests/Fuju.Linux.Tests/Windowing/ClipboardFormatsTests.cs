using System.Text;
using Fuju.Linux.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>Another client's clipboard format decoded as Chromium reads it: UTF-16 by its byte order mark, else UTF-8.</summary>
[TestClass]
public sealed class ClipboardFormatsTests
{
    [TestMethod]
    public void AFormatIsUtf8UnlessAByteOrderMarkSaysUtf16AndATerminatingNullIsDropped()
    {
        const string html = "<b>héllo</b> 世界 🌍";
        Assert.AreEqual(html, ClipboardFormats.Decode(Encoding.UTF8.GetBytes(html)));
        Assert.AreEqual(html, ClipboardFormats.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(html)]));
        Assert.AreEqual(html, ClipboardFormats.Decode([0xFF, 0xFE, .. Encoding.Unicode.GetBytes(html + "\0")]), "Firefox's text/html");
        Assert.AreEqual(html, ClipboardFormats.Decode([0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(html)]));
        Assert.AreEqual("", ClipboardFormats.Decode([]));
        Assert.IsTrue(ClipboardFormats.IsPlainText("text/plain;charset=utf-8"));
        Assert.IsFalse(ClipboardFormats.IsPlainText("text/plainish"));
    }

    [TestMethod]
    public void ImageTypesAreRecognizedAndPngDataIsKeptAsItIs()
    {
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
        Assert.IsTrue(ClipboardFormats.IsImage("IMAGE/PNG"));
        Assert.IsTrue(ClipboardFormats.IsImage("image/jpeg"));
        Assert.IsFalse(ClipboardFormats.IsImage("text/html"));
        Assert.IsTrue(ClipboardFormats.IsPng("image/png"));
        Assert.IsFalse(ClipboardFormats.IsPng("image/jpeg"));
        CollectionAssert.AreEqual(png, ClipboardFormats.ImageToPng(png, "image/png", CancellationToken.None));
        CollectionAssert.AreEqual(png, ClipboardFormats.ImageToPng(png, "image/x-png", CancellationToken.None));
        Assert.IsNull(ClipboardFormats.ImageToPng([1, 2, 3], "image/png", CancellationToken.None));
    }
}
