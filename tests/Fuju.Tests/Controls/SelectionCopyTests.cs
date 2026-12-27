using Fuju.Platform;
using Fuju.Testing;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SelectionCopyTests
{
    [TestMethod]
    public async Task CopyReportsTheWriteAndKeepsTheOriginalContentWhileItWaits()
    {
        using var inner = new TestPlatform();
        var platform = new ClipboardPlatform(inner);
        StateList<int> rows = [];
        for (int i = 0; i < 100; i++)
            rows.Add(i);
        static string Line(int i) => i switch
        {
            0 => "omit 中文",
            99 => "end omit",
            _ => "🙂\ttext",
        };

        ListNode<int, int> list = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Copy", new Size(200, 100), () =>
            list = List(() => rows, i => i, i => Text(Line(i)).Height(20).FontSize(20))
                .SelectionItemContent((i, content) => content.Append(Line(i)))
                .SelectionArea()));
        try
        {
            TestWindow window = inner.Windows[0];
            window.Settle();
            SelectionArea area = SelectionArea.Of(list)!;
            Assert.AreEqual(SelectionCopyResult.NoSelection, await area.CopyAsync());

            // Start three characters into the last row, scroll back and shift-click past "omit ".
            float advance = 20 * TestTextSystem.AdvanceRatio;
            list.ScrollToIndex(99, ScrollAlignment.End);
            window.Settle();
            Point last = new(3 * advance, 90);
            window.Down(last);
            window.Up(last);
            list.ScrollToIndex(0);
            window.Settle();
            Point first = new(5 * advance, 10);
            window.Down(first, modifiers: KeyModifiers.Shift);
            window.Up(first, modifiers: KeyModifiers.Shift);
            string expected = "中文\n" + string.Concat(Enumerable.Repeat("🙂\ttext\n", 98)) + "end";
            Assert.AreEqual(SelectionCopyResult.NoClipboard, await area.CopyAsync());

            var clipboard = new ControlledClipboard();
            platform.Clipboard = clipboard;
            Assert.IsTrue(area.Copy(), "the synchronous call reports an attempt even when the write fails");

            var answer = new TaskCompletionSource<bool>();
            clipboard.Answer = new(answer.Task);
            ValueTask<SelectionCopyResult> rejected = area.CopyAsync();
            Assert.IsFalse(rejected.IsCompleted);
            answer.SetResult(false);
            Assert.AreEqual(SelectionCopyResult.WriteFailed, await rejected);
            Assert.AreEqual(expected, area.GetText());

            clipboard.Answer = ValueTask.FromException<bool>(new IOException());
            Assert.AreEqual(SelectionCopyResult.WriteFailed, await area.CopyAsync());

            answer = new TaskCompletionSource<bool>();
            clipboard.Answer = new(answer.Task);
            clipboard.Attempt = null;
            ValueTask<SelectionCopyResult> retry = area.CopyAsync();
            Assert.IsNotNull(clipboard.Attempt, "the write starts in the input handler");
            Assert.IsFalse(retry.IsCompleted);

            rows.Add(100);
            window.Settle();
            area.SelectAll();
            answer.SetResult(true);
            Assert.AreEqual(SelectionCopyResult.Copied, await retry);
            Assert.AreEqual(expected, clipboard.Content?.Text);
            Assert.AreEqual("omit " + expected + " omit\n🙂\ttext", area.GetText());
        }
        finally
        {
            host.Close();
        }
    }

    private sealed class CopyFixture : IDisposable
    {
        public readonly TestPlatform Platform = new();
        public readonly ControlledClipboard Clipboard = new() { Answer = new(true) };
        public readonly SelectionArea Area;
        private readonly WindowHost _host;

        public CopyFixture()
        {
            var platform = new ClipboardPlatform(Platform) { Clipboard = Clipboard };
            Node texts = null!;
            _host = WindowHost.Open(platform, new Window("Copy", new Size(200, 100), () =>
                texts = Column(Text("replacement")).SelectionArea()));
            Platform.Windows[0].Settle();
            Area = SelectionArea.Of(texts)!;
            Area.SelectAll();
        }

        public void Dispose()
        {
            _host.Close();
            Platform.Dispose();
        }
    }

    [TestMethod]
    public void CopyReportsUnexpectedWriteErrorsOnTheDispatcher()
    {
        using var f = new CopyFixture();
        var answer = new TaskCompletionSource<bool>();
        f.Clipboard.Answer = new(answer.Task);
        Assert.IsTrue(f.Area.Copy());

        var error = new InvalidOperationException();
        answer.SetException(error);
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(() => f.Platform.DrainPosted()));
    }

    [TestMethod]
    public async Task OnlyASuccessfulWriteExpiresThePreviousInlineCopy()
    {
        using var f = new CopyFixture();
        var draft = new InlineDocument();
        var token = new InlineToken(1, "@Ada");
        draft.TryReset(new InlineFragment(InlineSegment.FromToken(token)));
        await draft.CopyAsync(f.Clipboard, 0, 1);
        ClipboardContent original = f.Clipboard.Content!;

        f.Clipboard.Answer = new(false);
        Assert.IsTrue(f.Area.Copy());
        var answer = new TaskCompletionSource<bool>();
        f.Clipboard.Answer = new(answer.Task);
        ValueTask<SelectionCopyResult> pending = f.Area.CopyAsync();
        Assert.AreSame(token, (await draft.ReadPasteAsync(f.Clipboard)).Fragment?.Segments[0].Token);
        answer.SetResult(false);
        Assert.AreEqual(SelectionCopyResult.WriteFailed, await pending);
        f.Clipboard.Answer = ValueTask.FromException<bool>(new IOException());
        Assert.AreEqual(SelectionCopyResult.WriteFailed, await f.Area.CopyAsync());
        Assert.AreSame(token, (await draft.ReadPasteAsync(f.Clipboard)).Fragment?.Segments[0].Token);

        f.Clipboard.Answer = new(true);
        Assert.AreEqual(SelectionCopyResult.Copied, await f.Area.CopyAsync());
        f.Clipboard.Content = original; // Clipboard history restores the old marker and text.
        Assert.IsNull((await draft.ReadPasteAsync(f.Clipboard)).Fragment);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ASelectionWriteCannotExpireANewerInlineCopy(bool hasPreviousCopy)
    {
        using var f = new CopyFixture();
        var draft = new InlineDocument();
        var token = new InlineToken(1, "@Ada");
        draft.TryReset(new InlineFragment(InlineSegment.FromToken(token)));
        if (hasPreviousCopy)
            await draft.CopyAsync(f.Clipboard, 0, 1);

        var first = new TaskCompletionSource<bool>();
        f.Clipboard.Answer = new(first.Task);
        ValueTask<SelectionCopyResult> selection = f.Area.CopyAsync();
        var second = new TaskCompletionSource<bool>();
        f.Clipboard.Answer = new(second.Task);
        ValueTask inline = draft.CopyAsync(f.Clipboard, 0, 1);

        first.SetResult(true);
        Assert.AreEqual(SelectionCopyResult.Copied, await selection);
        Assert.IsFalse(inline.IsCompleted);
        second.SetResult(true);
        await inline;
        Assert.AreSame(token, (await draft.ReadPasteAsync(f.Clipboard)).Fragment?.Segments[0].Token);
    }

    [TestMethod]
    public async Task ASelectionWithNothingInItLeavesTheClipboardAlone()
    {
        using var inner = new TestPlatform();
        var clipboard = new ControlledClipboard { Answer = new(true) };
        var platform = new ClipboardPlatform(inner) { Clipboard = clipboard };
        bool includeHtml = false;
        Node texts = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Copy", new Size(200, 100), () =>
            texts = Column(Text(""), Text("")).SelectionArea().SelectionContent((_, content) =>
            {
                if (includeHtml)
                    content.Set("text/html", "<hr>");
                return includeHtml;
            })));
        try
        {
            inner.Windows[0].Settle();
            SelectionArea area = SelectionArea.Of(texts)!;
            area.SelectAll();
            Assert.IsTrue(area.HasSelection);
            Assert.IsFalse(area.Copy());
            Assert.AreEqual(SelectionCopyResult.NoSelection, await area.CopyAsync());
            Assert.IsNull(clipboard.Attempt);

            includeHtml = true;
            Assert.AreEqual(SelectionCopyResult.Copied, await area.CopyAsync());
            Assert.AreEqual("<hr>", clipboard.Content?.Get("text/html"));
        }
        finally
        {
            host.Close();
        }
    }

    private sealed class ControlledClipboard : IClipboard
    {
        public ClipboardContent? Attempt;
        public ClipboardContent? Content;
        public ValueTask<bool> Answer;

        public bool SupportsCustomFormats => true;

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Content?.Text);

        public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default) =>
            new(Content?.Get(mimeType));

        public ValueTask<bool> SetTextAsync(string text) => throw new AssertFailedException("Expected a content write.");

        public async ValueTask<bool> SetContentAsync(ClipboardContent content)
        {
            Attempt = content;
            if (!await Answer)
                return false;
            Content = content;
            return true;
        }
    }

    private sealed class ClipboardPlatform(TestPlatform inner) : IPlatform
    {
        public IClipboard? Clipboard { get; set; }
        public ITextSystem TextSystem => inner.TextSystem;
        public KeyModifiers PrimaryModifier => inner.PrimaryModifier;
        public SystemAppearance Appearance => inner.Appearance;
        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => inner.CreateWindow(options, events);
        public void Run(Action onReady) => inner.Run(onReady);
        public void Quit() => inner.Quit();
        public void Post(Action action) => inner.Post(action);
        public void ObserveAppearance(Action? changed) => inner.ObserveAppearance(changed);
    }
}
