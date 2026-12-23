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
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, ClipboardFormats.ImageToPng([1, 2, 3], "image/png", CancellationToken.None), "PNG data is read as offered");
        Assert.IsNull(ClipboardFormats.ImageToPng([1, 2, 3], "image/jpeg", CancellationToken.None), "other image types are decoded");
    }

    [TestMethod]
    public void ImageDataIsReadByTheOfferedMimeType()
    {
        byte[] jpeg = Convert.FromBase64String(
            "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQH/wAALCAAQABABAREA/8QAFAABAAAAAAAAAAAAAAAAAAAAAP/EABQQAQAAAAAAAAAAAAAAAAAAAAD/2gAIAQEAAD8AAP/Z");
        CollectionAssert.AreEqual(jpeg, ClipboardFormats.ImageToPng(jpeg, "image/png", CancellationToken.None), "PNG data is returned as it is");
        byte[]? png = ClipboardFormats.ImageToPng(jpeg, "image/jpeg", CancellationToken.None);
        Assert.IsNotNull(png, "JPEG data offered as image/jpeg is decoded");
        Assert.IsTrue(Fuju.Imaging.PngDecoder.IsPng(png));
        Fuju.Imaging.DecodedImage image = new Fuju.Imaging.PngDecoder().Decode(png, default, CancellationToken.None);
        Assert.AreEqual(16, image.Width);
        Assert.AreEqual(16, image.Height);
    }

    [TestMethod]
    public void AnImageFileCopiedInAFileManagerIsPastedAsItsImage()
    {
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
        string directory = Path.Combine(Path.GetTempPath(), "fuju-clipboard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "屏幕 截图.png");
        try
        {
            File.WriteAllBytes(file, png);
            string uri = new Uri(file).AbsoluteUri;
            Assert.AreEqual(true, ClipboardFormats.IsFileList("text/uri-list"));
            CollectionAssert.AreEqual(png, ClipboardFormats.FileListToPng(uri + "\r\n", CancellationToken.None), "text/uri-list");
            CollectionAssert.AreEqual(png, ClipboardFormats.FileListToPng("copy\n" + uri + "\n", CancellationToken.None), "x-special/gnome-copied-files");
            CollectionAssert.AreEqual(png, ClipboardFormats.FileListToPng(file, CancellationToken.None), "text/plain path");
            CollectionAssert.AreEqual(png, ClipboardFormats.ContentToPng(System.Text.Encoding.UTF8.GetBytes(uri + "\r\n"), "text/uri-list", CancellationToken.None));
            Assert.IsNull(ClipboardFormats.FileListToPng(Path.Combine(directory, "missing.png"), CancellationToken.None));
            Assert.IsNull(ClipboardFormats.FileListToPng("not a file", CancellationToken.None));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
