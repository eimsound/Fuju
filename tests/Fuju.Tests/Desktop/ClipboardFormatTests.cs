using Fuju.Platform;
using Fuju.Testing;

namespace Fuju.Tests.Desktop;

/// <summary>Reading the clipboard's other formats: what a platform that reads only text answers, and the test clipboard.</summary>
[TestClass]
public sealed class ClipboardFormatTests
{
    /// <summary>A platform's clipboard written before formats could be read: text only.</summary>
    private sealed class TextOnly(string? text) : IClipboard
    {
        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(text);

        public ValueTask<bool> SetTextAsync(string value) => new(true);
    }

    [TestMethod]
    public void AClipboardThatReadsOnlyTextAnswersPlainTextAndNothingElse()
    {
        IClipboard clipboard = new TextOnly("hello");
        Assert.AreEqual("hello", clipboard.GetFormatAsync("text/plain").Result);
        Assert.AreEqual("hello", clipboard.GetFormatAsync("text/plain;charset=utf-8").Result);
        Assert.IsNull(clipboard.GetFormatAsync("text/html").Result);
        Assert.IsTrue(clipboard.HasFormatAsync("TEXT/PLAIN").Result);
        Assert.IsFalse(clipboard.HasFormatAsync("text/html").Result);
        Assert.IsFalse(((IClipboard)new TextOnly(null)).HasFormatAsync("text/plain").Result);
        Assert.ThrowsExactly<ArgumentException>(() => clipboard.GetFormatAsync(""));
        Assert.IsFalse(clipboard.SupportsImages);
        Assert.IsNull(clipboard.HasImage);
        Assert.IsNull(clipboard.GetImageAsync().Result);
        Assert.IsFalse(clipboard.SetImageAsync(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "images", "quadrants.png"))).Result);
    }

    [TestMethod]
    public void TheTestClipboardCopiesAndPastesPngImagesBesideItsText()
    {
        byte[] png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "images", "quadrants.png"));
        var clipboard = new TestClipboard();
        Assert.IsTrue(clipboard.SupportsImages);
        Assert.IsFalse(clipboard.HasImage);
        Assert.IsNull(clipboard.GetImageAsync().Result);
        Assert.IsTrue(clipboard.SetImageAsync(png).Result);
        Assert.IsTrue(clipboard.HasImage);
        Assert.IsNull(clipboard.Text);
        CollectionAssert.AreEqual(png, clipboard.GetImageAsync().Result);

        clipboard.Text = "plain";
        Assert.IsFalse(clipboard.HasImage);
        Assert.IsNull(clipboard.GetImageAsync().Result);
        clipboard.Image = png;
        Assert.IsTrue(clipboard.HasImage);
        Assert.IsNull(clipboard.Text);
        CollectionAssert.AreEqual(png, clipboard.GetImageAsync().Result);

        var content = new ClipboardContent("rich");
        content.Set("text/html", "<b>rich</b>");
        _ = clipboard.SetContentAsync(content);
        Assert.IsFalse(clipboard.HasImage);
        Assert.IsNull(clipboard.GetImageAsync().Result);

        _ = clipboard.SetImageAsync(png);
        Assert.IsFalse(clipboard.HasText);
        Assert.IsNull(clipboard.GetFormatAsync("text/html").Result);
    }

    [TestMethod]
    public void AClipboardWithoutFilesOffersNoneAndTakesNone()
    {
        IClipboard clipboard = new TextOnly("a");
        Assert.IsFalse(clipboard.SupportsFiles);
        Assert.IsFalse(clipboard.SupportsCutFiles);
        Assert.IsNull(clipboard.HasFiles);
        Assert.IsNull(clipboard.GetFilesAsync().Result);
        Assert.IsFalse(clipboard.HasCutFilesAsync().Result);
        Assert.IsFalse(clipboard.SetFilesAsync([StorageItem.FromPath("/a.txt")]).Result);
        Assert.IsTrue(clipboard.GetFilesAsync(new CancellationToken(true)).IsCanceled);
        Assert.IsTrue(clipboard.HasCutFilesAsync(new CancellationToken(true)).IsCanceled);
    }

    [TestMethod]
    public void TheTestClipboardHoldsFilesInPlaceOfEverythingElse()
    {
        var clipboard = new TestClipboard { Text = "text" };
        StorageItem file = StorageItem.FromPath("/a.txt");
        Assert.IsFalse(clipboard.SetFilesAsync([]).Result);
        Assert.AreEqual("text", clipboard.Text);

        Assert.IsTrue(clipboard.SetFilesAsync([file], cut: true).Result);
        Assert.IsTrue(clipboard.HasFiles);
        Assert.IsTrue(clipboard.HasCutFilesAsync().Result);
        Assert.IsNull(clipboard.Text);
        CollectionAssert.AreEqual(new[] { file }, clipboard.GetFilesAsync().Result);

        clipboard.Files = [file];
        Assert.IsFalse(clipboard.HasCutFilesAsync().Result);
        clipboard.Text = "text";
        Assert.IsFalse(clipboard.HasFiles);
        Assert.IsNull(clipboard.GetFilesAsync().Result);
        clipboard.Files = [file];
        clipboard.Image = [1];
        Assert.IsNull(clipboard.Files);
    }

    [TestMethod]
    public void TheTestClipboardReadsTheFormatsOfTheContentLastPutOnIt()
    {
        var clipboard = new TestClipboard();
        var content = new ClipboardContent("bold");
        content.Set("text/html", "<b>bold</b>");
        _ = clipboard.SetContentAsync(content);
        Assert.AreEqual("<b>bold</b>", clipboard.GetFormatAsync("text/html").Result);
        Assert.AreEqual("bold", clipboard.GetFormatAsync("text/plain").Result);
        Assert.IsTrue(clipboard.HasFormatAsync("text/html").Result);
        Assert.IsFalse(clipboard.HasFormatAsync("text/markdown").Result);

        clipboard.Text = "plain";
        Assert.IsNull(clipboard.GetFormatAsync("text/html").Result, "text set afterwards replaces every format");
        Assert.IsFalse(clipboard.HasFormatAsync("text/html").Result);
    }
}
