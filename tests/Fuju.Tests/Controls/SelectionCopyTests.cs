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
            list = List(() => rows, i => i, i => Text(Line(i)))
                .SelectionItemContent((i, content) =>
                {
                    content.Append(Line(i));
                    if (i == 50)
                        content.Set("text/html", "<b>middle</b>");
                }).SelectionArea()));
        try
        {
            TestWindow window = inner.Windows[0];
            window.Settle();
            SelectionArea area = SelectionArea.Of(list)!;
            Assert.AreEqual(SelectionCopyResult.NoSelection, await area.CopyAsync());

            Assert.IsTrue(area.PositionOf(list.LiveItemNode(0)!, 5, out SelectionEndpoint first));
            list.ScrollToIndex(99);
            window.Settle();
            Assert.IsNull(list.LiveItemNode(0));
            Assert.IsTrue(area.PositionOf(list.LiveItemNode(99)!, 3, out SelectionEndpoint last));
            area.SetEndpoints(last, first);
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
            Assert.AreEqual(last, area.Anchor);
            Assert.AreEqual(first, area.Focus);

            clipboard.Answer = ValueTask.FromException<bool>(new IOException());
            Assert.AreEqual(SelectionCopyResult.WriteFailed, await area.CopyAsync());

            answer = new TaskCompletionSource<bool>();
            clipboard.Answer = new(answer.Task);
            clipboard.Content = null;
            ValueTask<SelectionCopyResult> retry = area.CopyAsync();
            Assert.IsNotNull(clipboard.Content, "the write starts in the input handler");
            Assert.IsFalse(retry.IsCompleted);

            rows.Add(100);
            window.Settle();
            area.SelectAll();
            answer.SetResult(true);
            Assert.AreEqual(SelectionCopyResult.Copied, await retry);
            string expected = "中文\n" + string.Concat(Enumerable.Repeat("🙂\ttext\n", 98)) + "end";
            Assert.AreEqual(expected, clipboard.Content.Text);
            Assert.AreEqual("<b>middle</b>", clipboard.Content.Get("text/html"));
            Assert.AreEqual("omit " + expected + " omit\n🙂\ttext", area.GetText());
        }
        finally
        {
            host.Close();
        }
    }

    private sealed class ControlledClipboard : IClipboard
    {
        public ClipboardContent? Content;
        public ValueTask<bool> Answer;

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Content?.Text);

        public ValueTask<bool> SetTextAsync(string text) => throw new AssertFailedException("The selection has other formats.");

        public ValueTask<bool> SetContentAsync(ClipboardContent content)
        {
            Content = content;
            return Answer;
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
