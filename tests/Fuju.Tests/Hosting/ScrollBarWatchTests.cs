using System.Text;
using Fuju.Platform;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Lazy reading and watching of the OS "always show scroll bars" setting through <see cref="IPlatformScrollBarWatch"/>:
/// applications without scroll bars never trigger it, and the first scroll container or text area triggers it once
/// per platform and applies the revealed setting on that layout pass (in both LTR and RTL).
/// </summary>
[TestClass]
public sealed class ScrollBarWatchTests
{
    private const float Space = ScrollBar.DefaultThickness + (2 * ScrollBar.EdgeMargin);

    private sealed class WatchingPlatform : IPlatform, IPlatformScrollBarWatch, IDisposable
    {
        private readonly TestPlatform _inner = new();
        private ScrollBarMode _revealedMode;
        private bool _watching;
        private Action? _observer;

        public WatchingPlatform(ScrollBarMode revealedMode)
        {
            _revealedMode = revealedMode;
        }

        public int WatchCalls { get; private set; }

        public TestPlatform Inner => _inner;

        public ITextSystem TextSystem => _inner.TextSystem;

        public IClipboard? Clipboard => _inner.Clipboard;

        public Fuju.Imaging.IImageDecoder? ImageDecoder => _inner.ImageDecoder;

        public KeyModifiers PrimaryModifier => _inner.PrimaryModifier;

        public bool OpensContextMenuOnRelease => _inner.OpensContextMenuOnRelease;

        public SystemAppearance Appearance =>
            _watching ? _inner.Appearance with { ScrollBars = _revealedMode } : _inner.Appearance;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
            _inner.CreateWindow(options, events);

        public void Run(Action onReady) => _inner.Run(onReady);

        public void Quit() => _inner.Quit();

        public void Post(Action action) => _inner.Post(action);

        public void ObserveAppearance(Action? changed)
        {
            _observer = changed;
            _inner.ObserveAppearance(changed);
        }

        public void WatchScrollBars()
        {
            WatchCalls++;
            if (_watching)
                return;
            _watching = true;
            _observer?.Invoke();
        }

        public void SetRevealedMode(ScrollBarMode mode)
        {
            _revealedMode = mode;
            if (_watching)
                _observer?.Invoke();
        }

        public void Settle()
        {
            for (int round = 0; round < 20; round++)
            {
                int delivered = 0;
                for (int i = 0; i < _inner.Windows.Count; i++)
                    delivered += _inner.Windows[i].Settle(60);
                if (delivered == 0)
                    return;
            }

            throw new InvalidOperationException("The windows kept requesting frames.");
        }

        public void Pump()
        {
            for (int i = 0; i < 100; i++)
            {
                int posted = _inner.DrainPosted();
                int frames = 0;
                for (int j = 0; j < _inner.Windows.Count; j++)
                    frames += _inner.Windows[j].Settle(60);
                if (posted == 0 && frames == 0)
                    return;
            }

            throw new InvalidOperationException("The event loop never became idle.");
        }

        public void Dispose() => _inner.Dispose();
    }

    [TestMethod]
    public void AWindowWithoutScrollBarsNeverAsksToWatchTheSetting()
    {
        using var platform = new WatchingPlatform(ScrollBarMode.AlwaysShown);
        WindowHost host = WindowHost.Open(platform, new Window("Counter", new Size(300, 200), () => Column(
            Text("Hello"),
            Button("Click", static () => { }))));
        try
        {
            platform.Settle();
            Assert.AreEqual(0, platform.WatchCalls);
            Assert.AreEqual(ScrollBarMode.AutoHide, platform.Appearance.ScrollBars);
        }
        finally
        {
            host.Close();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheFirstScrollContainerStartsWatchingOnceAndAppliesTheSettingImmediately(bool rightToLeft)
    {
        using var platform = new WatchingPlatform(ScrollBarMode.AlwaysBeside);
        var showScroll = new Signal<bool>(false);
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Main", new Size(300, 400), () => Column(
            Text("Header"),
            Show(() => showScroll.Value, () => scroll = ScrollView(content = Stack().Height(500)).Height(200)))
            .AlignItems(Align.Stretch)
            .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight)));
        WindowHost? second = null;
        try
        {
            platform.Settle();
            Assert.AreEqual(0, platform.WatchCalls);

            showScroll.Value = true;
            platform.Pump();
            Assert.AreEqual(1, platform.WatchCalls);
            Assert.IsTrue(scroll.VerticalBar!.IsVisible);
            Assert.IsTrue(scroll.VerticalBar.IsAlwaysShown);
            Assert.IsTrue(scroll.VerticalBar.IsExpanded);
            Assert.AreEqual(300 - Space, content.Size.Width);
            Assert.AreEqual(rightToLeft ? Space : 0, content.Position.X);

            second = WindowHost.Open(platform, new Window("Second", new Size(300, 200), () => Column(
                ScrollView(Stack().Height(500)).Height(150)).AlignItems(Align.Stretch)));
            platform.Settle();
            Assert.AreEqual(1, platform.WatchCalls, "watching is started at most once per platform");

            platform.SetRevealedMode(ScrollBarMode.AutoHide);
            platform.Settle();
            Assert.IsFalse(scroll.VerticalBar.IsAlwaysShown);
            Assert.AreEqual(300, content.Size.Width);
        }
        finally
        {
            second?.Close();
            host.Close();
        }
    }

    [TestMethod]
    public void ATextAreaStartsWatchingWhenItFirstLaysOut()
    {
        using var platform = new WatchingPlatform(ScrollBarMode.AlwaysShown);
        TextEditorNode area = null!;
        var lines = new StringBuilder();
        for (int i = 0; i < 40; i++)
        {
            if (i > 0)
                lines.Append('\n');
            lines.Append("line ").Append(i);
        }
        WindowHost host = WindowHost.Open(platform, new Window("Editor", new Size(300, 200), () => Column(
            area = TextArea(lines.ToString()).Height(120)).AlignItems(Align.Stretch)));
        try
        {
            platform.Settle();
            Assert.AreEqual(1, platform.WatchCalls);
            Assert.IsTrue(area.VerticalBar!.IsVisible);
            Assert.IsTrue(area.VerticalBar.IsAlwaysShown);
            Assert.IsTrue(area.VerticalBar.IsExpanded);
        }
        finally
        {
            host.Close();
        }
    }

    [TestMethod]
    public void EachPlatformInstanceStartsItsOwnWatch()
    {
        using var firstPlatform = new WatchingPlatform(ScrollBarMode.AlwaysShown);
        using var secondPlatform = new WatchingPlatform(ScrollBarMode.AlwaysBeside);
        ScrollViewNode firstScroll = null!;
        ScrollViewNode secondScroll = null!;
        WindowHost first = WindowHost.Open(firstPlatform, new Window("First", new Size(300, 200), () => Column(
            firstScroll = ScrollView(Stack().Height(500)).Height(150)).AlignItems(Align.Stretch)));
        WindowHost second = WindowHost.Open(secondPlatform, new Window("Second", new Size(300, 200), () => Column(
            secondScroll = ScrollView(Stack().Height(500)).Height(150)).AlignItems(Align.Stretch)));
        try
        {
            firstPlatform.Settle();
            secondPlatform.Settle();
            Assert.AreEqual(1, firstPlatform.WatchCalls);
            Assert.AreEqual(1, secondPlatform.WatchCalls);
            Assert.IsTrue(firstScroll.VerticalBar!.IsAlwaysShown);
            Assert.IsTrue(secondScroll.VerticalBar!.IsAlwaysShown);
        }
        finally
        {
            second.Close();
            first.Close();
        }
    }

    [TestMethod]
    public void APopupWithAScrollBarStartsWatchingThroughItsOwner()
    {
        using var platform = new WatchingPlatform(ScrollBarMode.AlwaysBeside);
        var open = new Signal<bool>(false);
        ScrollViewNode scroll = null!;
        StackLayout content = null!;
        WindowHost host = WindowHost.Open(platform, new Window("PopupOwner", new Size(400, 300), () => Column(
            Column().Width(80).Height(30),
            ShowPopup(() => open.Value, () => scroll = ScrollView(content = Stack().Width(120).Height(500)).Height(100), new PopupOptions()))));
        try
        {
            platform.Settle();
            Assert.AreEqual(0, platform.WatchCalls);

            open.Value = true;
            platform.Pump();
            Assert.AreEqual(1, platform.WatchCalls);
            Assert.IsTrue(scroll.VerticalBar!.IsVisible);
            Assert.IsTrue(scroll.VerticalBar.IsAlwaysShown);
            Assert.AreEqual(120, content.Size.Width);
            Assert.AreEqual(120 + Space, scroll.Size.Width);
        }
        finally
        {
            host.Close();
        }
    }
}
