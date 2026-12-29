using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>Windows declared with state, the window control, window options, backdrops and custom title bars, on the fake platform.</summary>
[TestClass]
public sealed class WindowFeatureTests
{
    // ---- Multiple windows ----

    [TestMethod]
    public void AWindowExistsWhileItsConditionHoldsWithItsOwnTreeAndFocus()
    {
        Signal<bool> open = new(false);
        Node? field = null;
        int closedCallbacks = 0;
        using var ui = Harness.Open(() => Column(
            Column().Width(10).Height(10).Focusable(),
            ShowWindow(() => open.Value, new Window("Settings", new Size(300, 200), () => field = Column().Width(50).Height(20).Focusable()),
                closed: () => closedCallbacks++)));
        Assert.AreEqual(1, ui.Platform.Windows.Count);

        open.Value = true;
        ui.Pump();
        Assert.AreEqual(2, ui.Platform.Windows.Count);
        TestWindow second = ui.Platform.Windows[1];
        Assert.AreEqual("Settings", second.Options.Title);
        Assert.AreEqual(new Size(300, 200), second.Options.Size);
        WindowNode node = (WindowNode)ui.Root.Children[1];
        WindowHost settings = node.Window!;
        Assert.AreSame(field, settings.Root);
        Assert.AreNotSame(ui.Host, settings);
        ui.Root.Children[0].Focus();
        field!.Focus();
        Assert.AreSame(ui.Root.Children[0], ui.Host.FocusedNode, "each window has its own focus");
        Assert.AreSame(field, settings.FocusedNode);
        Assert.IsTrue(second.TestRenderer.RenderCount > 0, "and its own surface");

        open.Value = false;
        ui.Pump();
        Assert.IsTrue(second.IsClosed);
        Assert.IsFalse(field.IsMounted);
        Assert.AreEqual(0, closedCallbacks, "closing by state is not the user's closing");
    }

    [TestMethod]
    public void TheUserClosingAWindowClosesItAndTellsTheApplication()
    {
        Signal<bool> open = new(true);
        bool allow = false;
        using var ui = Harness.Open(() => Column(ShowWindow(() => open.Value,
            new Window("Second", () => Text("second")) { CanClose = () => allow }, closed: () => open.Value = false)));
        TestWindow second = ui.Platform.Windows[1];

        second.Events.OnCloseRequested();
        Assert.IsFalse(second.IsClosed, "CanClose kept it open");
        allow = true;
        second.Events.OnCloseRequested();
        Assert.IsTrue(second.IsClosed);
        ui.Pump();
        Assert.IsFalse(open.Value);
        Assert.AreEqual(1, ui.Platform.Windows.Count(w => !w.IsClosed));

        open.Value = true;
        ui.Pump();
        Assert.AreEqual(2, ui.Platform.Windows.Count(w => !w.IsClosed), "it opens again with its condition");
    }

    [TestMethod]
    public void AWindowClosesWithTheScopeAndTheWindowThatDeclareIt()
    {
        Signal<bool> section = new(true);
        using var ui = Harness.Open(() => Column(Show(() => section.Value, () => ShowWindow(() => true, new Window("A", () => Text("a"))))));
        TestWindow a = ui.Platform.Windows[1];
        section.Value = false;
        ui.Pump();
        Assert.IsTrue(a.IsClosed, "with its scope");

        section.Value = true;
        ui.Pump();
        TestWindow again = ui.Platform.Windows[^1];
        Assert.IsFalse(again.IsClosed);
        List<string> order = [];
        ((WindowNode)ui.Root.Children[0].Children[0]).Window!.Closed += _ => order.Add("declared");
        ui.Host.Closed += _ => order.Add("main");
        ui.Host.Close();
        Assert.IsTrue(again.IsClosed, "with the window that declares it");
        CollectionAssert.AreEqual(new[] { "declared", "main" }, order);
    }

    // ---- Options and control ----

    [TestMethod]
    public void TheControlFollowsTheWindowAndChangesIt()
    {
        AppWindow control = new() { State = WindowState.Maximized };
        int stateReads = 0;
        var platform = new TestPlatform();
        WindowHost host = WindowHost.Open(platform, new Window("Control", new Size(300, 200), () => Text(() =>
        {
            stateReads++;
            return control.State.ToString();
        })) { Control = control });
        TestWindow window = platform.Windows[0];
        window.Settle();
        Assert.AreEqual(WindowState.Maximized, window.Options.State, "what was set before opening is what it opens with");
        Assert.AreSame(control, host.AppWindow);
        Assert.IsTrue(control.IsOpen);
        Assert.AreEqual(new Size(300, 200), control.Size);
        Assert.AreEqual(new Point(100, 100), control.Position);

        int reads = stateReads;
        window.UserSetsState(WindowState.Normal);
        window.Settle();
        Assert.AreEqual(WindowState.Normal, control.State);
        Assert.AreEqual(reads + 1, stateReads, "a binding that reads the state ran again");
        Assert.AreEqual(0, window.StateRequests, "a change the platform reported is not applied back");

        control.Minimize();
        Assert.AreEqual(WindowState.Minimized, window.State);
        control.IsAlwaysOnTop = true;
        Assert.IsTrue(window.AlwaysOnTop);
        control.MinSize = new Size(100, 80);
        Assert.AreEqual(new Size(100, 80), window.MinSize);
        control.Size = new Size(320, 240);
        Assert.AreEqual(new Size(320, 240), window.Size);
        Assert.AreEqual(new Size(320, 240), host.Size);
        control.Position = new Point(5, 6);
        Assert.AreEqual(new Point(5, 6), window.Position);
        window.UserMoves(new Point(50, 60));
        Assert.AreEqual(new Point(50, 60), control.Position);
        control.Title = "Renamed";
        Assert.AreEqual("Renamed", window.Title);

        host.Close();
        Assert.IsFalse(control.IsOpen);
        control.State = WindowState.Normal; // Kept for the next window, applied to none.
        Assert.AreEqual(WindowState.Minimized, window.State);
    }

    [TestMethod]
    public void AWindowWhoseMaterialTheSystemShowsIsClearedToTransparentAndOtherwiseToItsBackground()
    {
        var mica = new Backdrop { Windows = WindowsBackdrop.Mica, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground) };
        var platform = new TestPlatform { MaterialSupport = MaterialSupport.Full };
        WindowHost host = WindowHost.Open(platform, new Window("Mica", () => Text("x")) { Backdrop = mica });
        platform.Windows[0].Settle();
        Assert.AreEqual(Color.Transparent, platform.Windows[0].TestRenderer.LastClear);

        // The system stops showing it (or nothing is stated for this system): the solid colour, as for a solid backdrop.
        platform.MaterialSupport = MaterialSupport.None;
        platform.Windows[0].Settle();
        Assert.AreEqual(host.Theme.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase), platform.Windows[0].TestRenderer.LastClear);
        host.Close();

        WindowHost tinted = WindowHost.Open(platform, new Window("Tinted", () => Text("x")) { Backdrop = mica, Background = Color.Rgba(255, 0, 0, 64) });
        platform.Windows[1].Settle();
        Assert.AreEqual(Color.Rgba(255, 0, 0, 64), platform.Windows[1].TestRenderer.LastClear, "an explicit background wins");
        tinted.Close();

        WindowHost clear = WindowHost.Open(platform, new Window("Clear", () => Text("x")) { Backdrop = Backdrop.Transparent });
        platform.Windows[2].Settle();
        Assert.AreEqual(Color.Transparent, platform.Windows[2].TestRenderer.LastClear, "transparent means the same everywhere");
        clear.Close();
    }

    // ---- Custom title bar ----

    [TestMethod]
    public void TheTitleBarsRegionsAreWhatTheModifiersMark()
    {
        Node? caption = null, search = null, maximize = null, body = null;
        var platform = new TestPlatform();
        WindowHost host = WindowHost.Open(platform, new Window("Custom", new Size(400, 300), () => Column(
            caption = Row(
                search = Column().Width(100).Height(32).Clickable(() => { }),
                maximize = Column().Width(46).Height(32).Clickable(() => { }).WindowButton(FrameHit.MaximizeButton)).Width(400).Height(32).WindowDrag(),
            body = Column().Height(100))) { TitleBar = TitleBarStyle.Custom });
        platform.Windows[0].Settle();

        Assert.AreEqual(FrameHit.Caption, host.HitTestFrame(new Point(300, 10)), "the drag area");
        Assert.AreEqual(FrameHit.Client, host.HitTestFrame(UITest.CenterOf(search!)), "a control in it stays content");
        Assert.AreEqual(FrameHit.MaximizeButton, host.HitTestFrame(UITest.CenterOf(maximize!)));
        Assert.AreEqual(FrameHit.Client, host.HitTestFrame(new Point(10, 100)), "the rest of the window");
        host.Close();

        WindowHost system = WindowHost.Open(platform, new Window("System", () => Text("x").WindowDrag()));
        platform.Windows[1].Settle();
        Assert.AreEqual(FrameHit.Client, system.HitTestFrame(new Point(2, 2)), "without a custom title bar nothing is a frame");
        system.Close();
    }

    [TestMethod]
    public void ABeginWindowDragRequestEndsThePressAndCancelsItWhenThePlatformTakesTheMove()
    {
        int clicks = 0, cancels = 0;
        Point? pressedAt = null;
        bool? moveResult = null;
        ColumnLayout body = null!;
        using Harness ui = Harness.Open(() => Column(
            body = Column().Width(100).Height(100)
                .Clickable(() => clicks++)
                .OnPointerPressed(e => pressedAt = e.WindowPosition)
                .OnPointerMoved(e =>
                {
                    if (pressedAt is not { } start || moveResult is not null)
                        return;
                    float dx = e.WindowPosition.X - start.X;
                    float dy = e.WindowPosition.Y - start.Y;
                    if (dx * dx + dy * dy >= 25)
                        moveResult = AppWindow.Current.BeginWindowDrag();
                })
                .OnPointerCanceled(_ => cancels++)));

        Point centre = UITest.CenterOf(body);
        Point moved = new(centre.X + 10, centre.Y);
        ui.Window.Down(centre);
        ui.Window.Move(moved);
        Assert.AreEqual(false, moveResult, "the platform did not take the move");
        Assert.AreEqual(1, ui.Window.BeginWindowDragRequests);
        Assert.AreEqual(0, cancels, "a refused move leaves the press alone");
        ui.Window.Up(moved);
        Assert.AreEqual(1, clicks, "the press is still a click");

        ui.Window.CanBeginWindowDrag = true;
        pressedAt = null;
        moveResult = null;
        ui.Window.Down(centre);
        ui.Window.Move(moved);
        Assert.AreEqual(true, moveResult, "the platform took the move");
        Assert.AreEqual(2, ui.Window.BeginWindowDragRequests);
        Assert.AreEqual(1, cancels, "the handlers under the pointer see the press cancelled");
        ui.Window.Up(moved);
        Assert.AreEqual(1, clicks, "no click follows a move the platform took");

        ui.Window.Down(centre);
        ui.Window.Up(centre);
        Assert.AreEqual(2, clicks, "the next press is a normal click");
    }

    [TestMethod]
    public void ABeginWindowDragRequestDuringTouchEndsTheFingerPress()
    {
        int cancels = 0;
        bool? moveResult = null;
        ColumnLayout body = null!;
        using Harness ui = Harness.Open(() => Column(
            body = Column().Width(100).Height(100)
                .OnPointerMoved(_ => moveResult ??= AppWindow.Current.BeginWindowDrag())
                .OnPointerCanceled(_ => cancels++)));
        ui.Window.CanBeginWindowDrag = true;

        Point centre = UITest.CenterOf(body);
        ui.Window.TouchDown(centre, id: 7);
        Assert.IsTrue(ui.Host.IsTouchDown);
        ui.Window.TouchMove(new Point(centre.X + 10, centre.Y), id: 7);
        Assert.AreEqual(true, moveResult, "the platform took the move");
        Assert.AreEqual(1, cancels, "the handlers under the pointer see the press cancelled");
        Assert.IsFalse(ui.Host.IsTouchDown, "the core no longer thinks a finger is down");
    }

    [TestMethod]
    public void APressGivenToTheSystemEndsWithACancelAndItsReleaseIsNotDelivered()
    {
        int clicks = 0, cancels = 0, releases = 0;
        bool giveOnPress = false;
        bool? given = null;
        ColumnLayout body = null!;
        using Harness ui = Harness.Open(() => Column(
            body = Column().Width(100).Height(100)
                .Clickable(() => clicks++)
                .OnPointerPressed(_ =>
                {
                    if (giveOnPress)
                        given = AppWindow.Current.GivePressToSystem();
                })
                .OnPointerMoved(_ => given ??= AppWindow.Current.GivePressToSystem())
                .OnPointerReleased(_ => releases++)
                .OnPointerCanceled(_ => cancels++)));

        Point centre = UITest.CenterOf(body);
        Point moved = new(centre.X + 10, centre.Y);
        Assert.IsFalse(ui.Host.AppWindow.GivePressToSystem(), "there is no press to give");
        ui.Window.Move(centre);
        Assert.AreEqual(false, given, "a move without a press gives nothing");
        Assert.AreEqual(0, ui.Window.ReleasePressRequests);

        given = null;
        ui.Window.Down(centre);
        ui.Window.Move(moved);
        Assert.AreEqual(true, given);
        Assert.AreEqual(1, ui.Window.ReleasePressRequests, "the platform is told to let go of the press");
        Assert.AreEqual(1, cancels, "the handlers under the pointer see the press cancelled");
        ui.Window.Up(moved);
        Assert.AreEqual(0, releases, "the release of a given press is not delivered");
        Assert.AreEqual(0, clicks, "no click follows");

        // From the press's own handler, which runs before the window captures the press.
        giveOnPress = true;
        given = null;
        ui.Window.Down(centre);
        Assert.AreEqual(true, given);
        Assert.AreEqual(2, cancels, "the press ends once its event has been handled");
        Assert.IsFalse(ui.Host.AppWindow.GivePressToSystem(), "the press is over");
        ui.Window.Up(centre);
        Assert.AreEqual(0, releases);
        Assert.AreEqual(0, clicks);

        giveOnPress = false;
        given = false; // Moves give nothing now.
        ui.Window.Down(centre);
        ui.Window.Up(centre);
        Assert.AreEqual(1, releases, "the next press is released as usual");
        Assert.AreEqual(1, clicks, "and is a click");
    }
}
