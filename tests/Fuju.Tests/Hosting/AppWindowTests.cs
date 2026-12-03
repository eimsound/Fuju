using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Async;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// How application code reaches its window (<see cref="AppWindow.Current"/>, <see cref="AppWindow.Of(Node)"/>) and the
/// scope every handler the framework invokes runs in.
/// </summary>
[TestClass]
public sealed class AppWindowTests
{
    /// <summary>What a handler saw: its window, its scope, whether a file dialog could be shown and a dialog opened.</summary>
    private sealed class Seen
    {
        public AppWindow? Window;
        public Scope? Scope;
        public int Runs;

        public void Record()
        {
            Window = AppWindow.Current;
            Scope = Scope.CurrentScope;
            Runs++;
        }
    }

    private sealed class Probe(Seen seen, Func<Seen, Node> build) : Component
    {
        public Scope? BuildScope;
        public AppWindow? BuildWindow;

        protected override Node Build()
        {
            BuildScope = Scope.CurrentScope;
            BuildWindow = AppWindow.Current;
            return build(seen);
        }
    }

    [TestMethod]
    public void EveryKindOfHandlerRunsInItsBuildScopeWithItsWindow()
    {
        var seen = new Seen();
        AccessibleElement? element = null;
        StackLayout click = null!, key = null!, shortcut = null!, accessible = null!, scroll = null!;
        Probe probe = null!;
        using var ui = UITest.Mount(() => probe = new Probe(seen, s => Column(
            click = Button("Click", s.Record),
            key = Stack().Width(40).Height(20).Focusable().OnKeyDown(e =>
            {
                if (e.Key == (Key)'k')
                    s.Record();
            }),
            shortcut = Stack().Width(40).Height(20).Shortcut(new KeyChord((Key)'j', KeyModifiers.Primary), s.Record),
            accessible = Stack().Width(40).Height(20).AccessibleName("Act").AccessibleAction("Do", s.Record),
            scroll = Stack().Width(40).Height(20).OnScroll(_ => s.Record()))), new Size(300, 300));

        AppWindow window = ui.Host.AppWindow;
        Assert.AreSame(window, probe.BuildWindow, "Build");
        Assert.IsNotNull(probe.BuildScope);

        void Check(string kind)
        {
            Assert.AreSame(window, seen.Window, kind);
            Assert.AreSame(probe.BuildScope, seen.Scope, kind + ": the scope the node was built in");
            seen.Window = null;
            seen.Scope = null;
        }

        ui.Click(click);
        Check("click");
        ui.Focus(click);
        ui.Press(Key.Enter);
        Check("Enter on a button");
        ui.Focus(key);
        ui.Press((Key)'k');
        Check("key handler");
        ui.Focus(key);
        ui.PressShortcut((Key)'j');
        Check("shortcut");
        element = ui.AccessibleElementOf(accessible);
        Assert.IsNotNull(element);
        Assert.IsTrue(ui.PerformAccessibilityAction(element, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0 }));
        Check("accessibility action");
        ui.Scroll(scroll, 0, 10);
        Check("scroll");
        Assert.AreEqual(6, seen.Runs);
    }

    [TestMethod]
    public void TextFocusDragAndRepeatHandlersRunInTheirBuildScopeWithTheirWindow()
    {
        var seen = new Seen();
        Probe probe = null!;
        TextEditorNode field = null!;
        SliderNode slider = null!;
        StackLayout repeat = null!, focusable = null!;
        using var ui = UITest.Mount(() => probe = new Probe(seen, s => Column(
            field = (TextEditorNode)TextField(() => "", _ => s.Record()),
            slider = Slider(() => 0, _ => s.Record()).Width(200),
            repeat = RepeatButton("Repeat", s.Record),
            focusable = Stack().Width(20).Height(20).Focusable().OnFocusChanged(_ => s.Record()))), new Size(400, 400));
        AppWindow window = ui.Host.AppWindow;

        void Check(string kind)
        {
            Assert.IsGreaterThan(0, seen.Runs, kind + " ran");
            Assert.AreSame(window, seen.Window, kind);
            Assert.AreSame(probe.BuildScope, seen.Scope, kind + ": the scope the node was built in");
            seen.Window = null;
            seen.Scope = null;
            seen.Runs = 0;
        }

        ui.Type(field, "a");
        Check("typing into a text field");
        ui.Drag(slider, new Point(UITest.BoundsOf(slider).Right - 4, UITest.CenterOf(slider).Y));
        Check("dragging a slider");
        ui.Click(repeat);
        Check("a repeat button");
        ui.Focus(focusable);
        Check("focus changing");
    }

    [TestMethod]
    public void PopupContentFindsItsPopupInBuildInAHandlerAndAfterAnAwait()
    {
        var open = new Signal<bool>(true);
        var resume = new TaskCompletionSource();
        PopupNode? inBuild = null, inHandler = null, afterAwait = null;
        PopupNode popup = null!;
        using var ui = UITest.Mount(() => Column(popup = ShowPopup(() => open.Value, () =>
        {
            inBuild = PopupNode.Current;
            return Button("Later", async () =>
            {
                inHandler = PopupNode.Current;
                await resume.Task;
                afterAwait = PopupNode.Current;
            });
        }, new PopupOptions { LightDismiss = false, Dismissed = () => open.Value = false })), new Size(300, 300));

        Assert.AreSame(popup, inBuild);
        ui.Click(ui.FindByText("Later"));
        Assert.AreSame(popup, inHandler);
        resume.SetResult();
        ui.RunUntilIdle();
        Assert.AreSame(popup, afterAwait);
        Assert.IsNull(PopupNode.Current, "outside the popup's code");
    }

    [TestMethod]
    public void ASynchronousClickHandlerCanShowAFileDialogAndADialog()
    {
        Task<FileItem?>? open = null;
        ContentDialogOperation? dialog = null;
        var sure = new ContentDialog { Title = "Sure?", PrimaryButtonText = "Yes", CloseButtonText = "No" };
        StackLayout files = null!, ask = null!;
        using var ui = UITest.Mount(() => Column(
            files = Button("Open", () => open = FileDialog.Open()),
            ask = Button("Ask", () => dialog = Dialog.Show(sure))), new Size(400, 400));

        ui.Click(files);
        Assert.IsNotNull(open);
        Assert.HasCount(1, ui.Window.FileDialogs);
        ui.Window.FileDialogs[0].Cancel();
        ui.RunUntilIdle();
        Assert.IsNull(ui.Await(open));

        ui.Click(ask);
        Assert.IsNotNull(dialog);
        ui.Click(ui.FindByText("No"));
        ui.RunUntilIdle();
    }

    [TestMethod]
    public void AMenuItemAndAPopupsContentReachTheWindowThatOpenedThem()
    {
        var seen = new Seen();
        var open = new Signal<bool>(false);
        StackLayout menu = null!;
        Node inPopup = null!;
        AppWindow? fromPopupBuild = null;
        using var ui = UITest.Mount(() => Column(
            menu = Button("File").MenuFlyout(MenuFlyoutItem("Save", seen.Record)),
            ShowPopup(() => open.Value, () =>
            {
                fromPopupBuild = AppWindow.Current;
                return inPopup = Stack().Width(30).Height(30);
            }, new PopupOptions { LightDismiss = false })), new Size(400, 400));

        ui.Click(menu);
        ui.Click(ui.FindByText("Save"));
        Assert.AreSame(ui.Host.AppWindow, seen.Window);

        open.Value = true;
        ui.RunUntilIdle();
        Assert.AreSame(ui.Host.AppWindow, fromPopupBuild);
        Assert.AreSame(ui.Host.AppWindow, AppWindow.Of(inPopup), "a popup is part of its window");
    }

    [TestMethod]
    public void OutsideAnyWindowAndForANodeNotMountedTheErrorSaysWhy()
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => _ = AppWindow.Current);
        StringAssert.Contains(error.Message, "AppWindow.Of(node)");
        error = Assert.ThrowsExactly<InvalidOperationException>(() => AppWindow.Of(Stack()));
        StringAssert.Contains(error.Message, "not mounted yet");
    }

    [TestMethod]
    public void CloseAsksCanCloseAndClosesWhenItAgrees()
    {
        bool allow = false;
        int asked = 0;
        using var ui = UITest.Mount(new Window("Doc", new Size(200, 100), () => Stack()) { CanClose = () => { asked++; return allow; } });
        AppWindow window = ui.Host.AppWindow;

        Task<bool> refused = window.Close();
        Assert.IsTrue(refused.IsCompletedSuccessfully);
        Assert.IsFalse(refused.Result);
        Assert.IsFalse(ui.Host.IsClosed);

        allow = true;
        Assert.IsTrue(ui.Await(window.Close()));
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Host.IsClosed);
        Assert.AreEqual(2, asked);
    }

    [TestMethod]
    public void CanCloseAsyncCanAwaitADialogAndARequestWhileAskingWaitsForTheSameAnswer()
    {
        int asked = 0;
        ContentDialog? question = null;
        AppWindow? askedIn = null;
        var answers = new List<ContentDialogResult>();
        using var ui = UITest.Mount(new Window("Doc", new Size(400, 300), () => Stack())
        {
            CanCloseAsync = async () =>
            {
                asked++;
                askedIn = AppWindow.Current;
                question = new ContentDialog { Title = "Save changes?", PrimaryButtonText = "Discard", CloseButtonText = "Cancel" };
                ContentDialogResult result = await Dialog.Show(question);
                answers.Add(result);
                return result == ContentDialogResult.Primary;
            },
        });

        // The close button: the question is shown and the window stays while it is up.
        ui.Window.Events.OnCloseRequested();
        ui.RunUntilIdle();
        Assert.AreSame(ui.Host.AppWindow, askedIn);
        Assert.IsNotNull(question);
        ui.Window.Events.OnCloseRequested();
        Task<bool> fromCode = ui.Host.AppWindow.Close();
        Assert.AreEqual(1, asked, "asked once");

        ui.Click(ui.FindByText("Cancel"));
        Assert.IsFalse(ui.Await(fromCode));
        ui.AdvanceTime(TimeSpan.FromSeconds(2)); // The first dialog plays its exit and goes (RunAnimations does not finish it).
        Assert.IsFalse(ui.Host.IsClosed);

        ui.Window.Events.OnCloseRequested();
        ui.RunUntilIdle();
        Assert.AreEqual(2, asked);
        ui.Click(ui.FindByText("Discard"));
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { ContentDialogResult.None, ContentDialogResult.Primary }, answers);
        Assert.IsTrue(ui.Host.IsClosed);
    }

    private sealed class TwoWindowApp(Func<bool> mainMayClose, Func<bool> otherMayClose) : App
    {
        public readonly Signal<bool> OtherOpen = new(true);
        public int Started;
        public AppWindow? StartedIn;

        protected override Window MainWindow() => new("Main", new Size(200, 100), () => Column(
            ShowWindow(() => OtherOpen.Value, new Window("Other", new Size(100, 100), () => Stack()) { CanClose = otherMayClose })))
        {
            CanClose = mainMayClose,
        };

        protected override void OnStarted()
        {
            Started++;
            StartedIn = AppWindow.Current;
        }
    }

    [TestMethod]
    public void QuitAsksEveryWindowAndTheSystemsRequestComesThroughIt()
    {
        bool mainMay = true, otherMay = false;
        var app = new TwoWindowApp(() => mainMay, () => otherMay);
        UITest.Run(app, ui =>
        {
            Assert.AreSame(app, App.Current);
            Assert.AreEqual(1, app.Started);
            Assert.AreSame(ui.Host.AppWindow, app.StartedIn);
            Assert.IsTrue(ui.Platform.ObservesQuitRequests, "a window that asks routes the system's quit through the core");

            Task<bool> refused = app.Quit();
            Assert.IsFalse(ui.Await(refused));
            Assert.IsFalse(ui.Platform.QuitRequested);

            ui.Platform.RequestQuitFromSystem(); // Cmd+Q
            ui.RunUntilIdle();
            Assert.IsFalse(ui.Platform.QuitRequested);

            otherMay = true;
            Assert.IsTrue(ui.Await(app.Quit()));
            Assert.IsTrue(ui.Platform.QuitRequested);
        });
        Assert.IsFalse(ObservingAfterRun(), "App.Current is cleared");
    }

    private static bool ObservingAfterRun()
    {
        try
        {
            _ = App.Current;
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    [TestMethod]
    public void WithoutAWindowThatAsksTheSystemsQuitIsThePlatformsOwn()
    {
        UITest.Run(new TestApp(() => Stack()), ui =>
        {
            Assert.IsFalse(ui.Platform.ObservesQuitRequests);
            Assert.IsTrue(ui.Await(App.Current.Quit()));
            Assert.IsTrue(ui.Platform.QuitRequested);
        });
    }

    [TestMethod]
    public void DirectionThemeAndBackdropAreTrackedAndChangeTheWindow()
    {
        var directions = new List<LayoutDirection>();
        var themes = new List<Theme>();
        var backdrops = new List<bool>();
        using var ui = UITest.Mount(() => Stack().Width(10).Height(10)
            .Opacity(() =>
            {
                AppWindow window = AppWindow.Current;
                directions.Add(window.Direction);
                themes.Add(window.Theme);
                backdrops.Add(window.Backdrop.IsTransparent);
                return 1;
            }));
        AppWindow window = ui.Host.AppWindow;
        Assert.AreEqual(LayoutDirection.LeftToRight, directions[^1]);

        window.Direction = LayoutDirection.RightToLeft;
        ui.RunUntilIdle();
        Assert.AreEqual(LayoutDirection.RightToLeft, ui.Host.Direction);
        Assert.AreEqual(LayoutDirection.RightToLeft, directions[^1]);

        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunUntilIdle();
        Assert.AreSame(ui.Host.Theme, themes[^1]);
        Assert.AreSame(Theme.Dark, window.Theme);

        window.Backdrop = Backdrop.Transparent;
        ui.RunUntilIdle();
        Assert.IsTrue(backdrops[^1]);
        Assert.IsTrue(ui.Window.Backdrop.IsTransparent, "the platform window was told");
    }

    [TestMethod]
    public void TitleBarInsetsFollowTheSystemsButtonsMirroredAndInFullScreen()
    {
        Insets seen = default;
        bool systemDraws = false;
        using var ui = UITest.Mount(new Window("T", new Size(400, 100), () => Stack().Width(10).Height(10).Opacity(() =>
        {
            seen = AppWindow.Current.TitleBarInsets;
            systemDraws = AppWindow.Current.SystemDrawsWindowButtons;
            return 1;
        }))
        { TitleBar = TitleBarStyle.Custom });

        Assert.AreEqual(0, seen.Start);
        Assert.IsFalse(systemDraws, "no system buttons on the test window: the application draws them");

        ui.Window.SystemTitleBarControls = new Rect(8, 6, 70, 16);
        ui.Window.Events.OnResize(new Size(400, 100), 1); // A change the platform reports re-reads them.
        ui.RunUntilIdle();
        Assert.AreEqual(78, seen.Start);
        Assert.AreEqual(0, seen.End);
        Assert.IsTrue(systemDraws);

        ui.Host.AppWindow.Direction = LayoutDirection.RightToLeft;
        ui.RunUntilIdle();
        Assert.AreEqual(0, seen.Start);
        Assert.AreEqual(78, seen.End, "the traffic lights stay on the left: the end edge when mirrored");

        ui.Window.SystemTitleBarControls = default;
        ui.Window.Events.OnStateChanged(WindowState.FullScreen);
        ui.RunUntilIdle();
        Assert.AreEqual(0, seen.End);
        Assert.IsFalse(systemDraws);
    }

    [TestMethod]
    public void ACustomTitleBarDrawsNoWindowButtonsWhereWindowsHaveNone()
    {
        bool systemDraws = false;
        using var ui = UITest.Mount(new Window("T", new Size(400, 100), () => Stack().Width(10).Height(10).Opacity(() =>
        {
            systemDraws = AppWindow.Current.SystemDrawsWindowButtons;
            return 1;
        }))
        { TitleBar = TitleBarStyle.Custom }, new TestOptions { HasWindowButtons = false });

        Assert.IsTrue(systemDraws);
    }

    [TestMethod]
    public void TheWindowButtonsOffsetIsTrackedAndMovesTheButtonsOfAnOpenWindow()
    {
        Point seen = default;
        using (var ui = UITest.Mount(new Window("T", new Size(400, 100), () => Stack().Width(10).Height(10).Opacity(() =>
        {
            seen = AppWindow.Current.WindowButtonsOffset;
            return 1;
        }))
        { TitleBar = TitleBarStyle.Custom, WindowButtonsOffset = new Point(12, 9) }))
        {
            Assert.AreEqual(new Point(12, 9), ui.Window.Options.WindowButtonsOffset, "the description's offset is what the window opens with");
            Assert.AreEqual(new Point(12, 9), seen);

            ui.Window.SystemTitleBarControls = new Rect(0, 0, 100, 40); // As the platform reports the moved buttons.
            ui.Host.AppWindow.WindowButtonsOffset = new Point(20, 4);
            ui.RunUntilIdle();
            Assert.AreEqual(new Point(20, 4), ui.Window.WindowButtonsOffset, "the platform window was told");
            Assert.AreEqual(new Point(20, 4), seen);
            Assert.AreEqual(100, ui.Host.AppWindow.TitleBarInsets.Start, "the insets were read again");
        }

        var early = new AppWindow { WindowButtonsOffset = new Point(5, 6) };
        using var later = UITest.Mount(new Window("Late", new Size(100, 100), () => Stack()) { Control = early, TitleBar = TitleBarStyle.Custom });
        Assert.AreEqual(new Point(5, 6), later.Window.Options.WindowButtonsOffset, "written before opening, it is what the window opens with");
    }

    [TestMethod]
    public void ValuesWrittenBeforeTheWindowOpensAreWhatItOpensWith()
    {
        var early = new AppWindow { Backdrop = Backdrop.Transparent, State = WindowState.Maximized, Title = "Early" };
        using var ui = UITest.Mount(new Window("Late", new Size(100, 100), () => Stack()) { Control = early });
        Assert.IsTrue(ui.Window.Options.Backdrop.IsTransparent);
        Assert.AreEqual(WindowState.Maximized, ui.Window.Options.State);
        Assert.AreEqual("Early", ui.Window.Options.Title);
        Assert.AreSame(early, ui.Host.AppWindow);
    }

    [TestMethod]
    public void SafeAreaAndKeyboardInsetsAreTrackedAndMirrorInRightToLeftLayout()
    {
        Insets safeArea = default;
        Insets keyboard = default;
        using var ui = UITest.Mount(() => Stack().Width(10).Height(10).Opacity(() =>
        {
            safeArea = AppWindow.Current.SafeAreaInsets;
            keyboard = AppWindow.Current.KeyboardInsets;
            return 1;
        }));

        Assert.AreEqual(default, safeArea);
        Assert.AreEqual(default, keyboard);

        ui.Window.SetSafeAreaInsets(new Edges(12, 44, 20, 34));
        ui.Window.SetKeyboardInsets(new Edges(0, 0, 0, 320));
        ui.RunUntilIdle();
        Assert.AreEqual(new Insets(12, 44, 20, 34), safeArea);
        Assert.AreEqual(new Insets(0, 0, 0, 320), keyboard);

        ui.Host.AppWindow.Direction = LayoutDirection.RightToLeft;
        ui.RunUntilIdle();
        Assert.AreEqual(new Insets(20, 44, 12, 34), safeArea);
        Assert.AreEqual(new Insets(0, 0, 0, 320), keyboard);
    }

    [TestMethod]
    public void TheContentIsLaidOutInsideTheSafeAreaAndAboveTheKeyboard()
    {
        using var ui = UITest.Mount(new Window("Test", new Size(400, 800), () => Stack().TestId("root")));
        Node root = ui.FindByTestId("root");
        ui.Window.SetSafeAreaInsets(new Edges(10, 44, 20, 34));
        ui.RunUntilIdle();
        Assert.AreEqual(new Rect(10, 44, 370, 722), UITest.BoundsOf(root));

        ui.Window.SetKeyboardInsets(new Edges(0, 0, 0, 300));
        ui.RunUntilIdle();
        Assert.AreEqual(new Rect(10, 44, 370, 456), UITest.BoundsOf(root));

        ui.Window.SetKeyboardInsets(default);
        ui.RunUntilIdle();
        Assert.AreEqual(new Rect(10, 44, 370, 722), UITest.BoundsOf(root));
    }

    [TestMethod]
    public void AnEdgeToEdgeWindowLeavesTheSafeAreaToItsContent()
    {
        using var ui = UITest.Mount(new Window("Test", new Size(400, 800), () => Stack().TestId("root")) { EdgeToEdge = true });
        ui.Window.SetSafeAreaInsets(new Edges(10, 44, 20, 34));
        ui.RunUntilIdle();
        Assert.AreEqual(new Rect(0, 0, 400, 800), UITest.BoundsOf(ui.FindByTestId("root")));
    }

    [TestMethod]
    public void CanCloseAsyncFaultedTasksReportAndMultiWindowQuitOrdersInReverseReusesTaskAndStopsOnVeto()
    {
        int phase = 0;
        var closeErrorApp = new FaultCloseApp(() =>
            phase == 0
                ? Task.FromException<bool>(new InvalidOperationException("fault-sync-task"))
                : ThrowAsync());

        static async Task<bool> ThrowAsync()
        {
            await Task.Yield();
            throw new InvalidOperationException("fault-async-task");
        }

        UITest.Run(closeErrorApp, ui =>
        {
            ui.Window.Events.OnCloseRequested();
            ui.RunUntilIdle();
            Assert.IsFalse(ui.Host.IsClosed, "sync-completed faulted CanCloseAsync keeps window open");
            Assert.HasCount(1, closeErrorApp.Errors);
            StringAssert.Contains(closeErrorApp.Errors[0].Message, "fault-sync-task");

            phase = 1;
            ui.Window.Events.OnCloseRequested();
            Assert.IsTrue(SpinWait.SpinUntil(() => { ui.RunUntilIdle(); return closeErrorApp.Errors.Count == 2; }, TimeSpan.FromSeconds(5)));
            Assert.IsFalse(ui.Host.IsClosed, "async faulted CanCloseAsync keeps window open");
            StringAssert.Contains(closeErrorApp.Errors[1].Message, "fault-async-task");
        });

        var quitOrder = new List<string>();
        TaskCompletionSource<bool>? pendingOther = null;
        TaskCompletionSource<bool>? pendingMain = null;
        var multiApp = new AsyncQuitApp(
            () => { quitOrder.Add("Main"); return (pendingMain = new()).Task; },
            () => { quitOrder.Add("Other"); return (pendingOther = new()).Task; });

        UITest.Run(multiApp, ui =>
        {
            Task<bool> q1 = multiApp.Quit();
            Task<bool> q2 = multiApp.Quit();
            Assert.AreSame(q1, q2, "re-entrant Quit() shares in-flight Task");
            CollectionAssert.AreEqual(new[] { "Other" }, quitOrder, "most recently opened window is asked first");
            Assert.IsFalse(q1.IsCompleted);

            pendingOther!.SetResult(false);
            Assert.IsFalse(ui.Await(q1), "veto by Other cancels Quit without asking Main");
            CollectionAssert.AreEqual(new[] { "Other" }, quitOrder);
            Assert.IsTrue(multiApp.HasOpenWindows);

            quitOrder.Clear();
            Task<bool> approved = multiApp.Quit();
            Assert.IsNotNull(pendingOther);
            pendingOther.SetResult(true);
            ui.RunUntilIdle();
            CollectionAssert.AreEqual(new[] { "Other", "Main" }, quitOrder, "second approve advances in reverse order to Main");
            pendingMain!.SetResult(true);
            Assert.IsTrue(ui.Await(approved));
        });
    }

    private sealed class FaultCloseApp(Func<Task<bool>> canCloseAsync) : App
    {
        public List<Exception> Errors { get; } = [];
        protected override Window MainWindow() => new("Main", new Size(200, 100), () => Stack()) { CanCloseAsync = canCloseAsync };
        protected override void OnUnhandledException(Exception exception) => Errors.Add(exception);
    }

    private sealed class AsyncQuitApp(Func<Task<bool>> mainClose, Func<Task<bool>> otherClose) : App
    {
        protected override Window MainWindow() => new("Main", new Size(200, 100), () => Column(
            ShowWindow(() => true, new Window("Other", new Size(100, 100), () => Stack()) { CanCloseAsync = otherClose })))
        {
            CanCloseAsync = mainClose,
        };
    }
}
