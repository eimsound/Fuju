using Fuju.Apple.Tests.Support;
using static Fuju.UI;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>A real custom-title-bar window tells its content where the traffic lights are, through <see cref="AppWindow"/>.</summary>
[TestClass]
public sealed class TitleBarInsetsTests
{
    private sealed class CustomApp(LayoutDirection direction) : App
    {
        public Insets Insets;
        public bool SystemDraws;
        public Insets MirroredInsets;

        protected override Window MainWindow() => new("Custom", new Size(320, 120), () => Stack())
        {
            ShowInactive = true,
            TitleBar = TitleBarStyle.Custom,
            Direction = direction,
        };

        protected override void OnStarted()
        {
            AppWindow window = AppWindow.Current;
            Insets = window.TitleBarInsets;
            SystemDraws = window.SystemDrawsWindowButtons;
            window.Direction = LayoutDirection.RightToLeft;
            MirroredInsets = window.TitleBarInsets;
            _ = Quit();
        }
    }

    [TestMethod]
    public void TheTrafficLightsAreAtTheStartAndTheSystemDrawsTheButtons()
    {
        using var platform = new ApplePlatform();
        var app = new CustomApp(LayoutDirection.LeftToRight);
        MainThread.Invoke(() =>
        {
            using IDisposable watchdog = RunLoopTimer.After(10, platform.Quit);
            App.Run(app, platform);
        }, TimeSpan.FromSeconds(30));

        Assert.IsTrue(app.SystemDraws, "macOS keeps its traffic lights in a custom title bar");
        Assert.IsGreaterThan(40f, app.Insets.Start, "the traffic lights take the start of the title bar");
        Assert.AreEqual(0f, app.Insets.End);
        Assert.AreEqual(app.Insets.Start, app.MirroredInsets.End, "mirrored, the same lights are at the end");
        Assert.AreEqual(0f, app.MirroredInsets.Start);
    }
}
