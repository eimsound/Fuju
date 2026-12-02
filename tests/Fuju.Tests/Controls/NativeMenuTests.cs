using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// The system's menus through the optional platform interfaces: <see cref="Modifiers.NativeContextMenu{T}(T, MenuEntry[])"/>
/// and <see cref="SystemMenuBar"/>, on a platform without them (the drawn menu, nothing) and on fakes with them (the
/// description handed over as it is, and the platform's choice running the handler).
/// </summary>
[TestClass]
public sealed class NativeMenuTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Model
    {
        public readonly Signal<bool> Wrap = new(false);
        public readonly List<string> Invoked = [];
        public bool PasteEnabled;
        public WindowHost? InvokedIn;
    }

    private static MenuEntry[] Entries(Model m) =>
    [
        MenuFlyoutItem("Copy", () =>
        {
            m.Invoked.Add("copy");
            m.InvokedIn = WindowHost.Ambient;
        }, accelerator: "Ctrl+C"),
        MenuFlyoutItem("Paste", () => m.Invoked.Add("paste"), isEnabled: () => m.PasteEnabled),
        MenuFlyoutSeparator(),
        ToggleMenuFlyoutItem("Word wrap", () => m.Wrap.Value, v => m.Wrap.Value = v),
        MenuFlyoutSubItem("More", MenuFlyoutItem("Delete", () => m.Invoked.Add("delete"))),
    ];

    // ---- Context menus ----

    [TestMethod]
    public void WithoutASystemMenuTheNativeFormOpensTheDrawnMenuAndDescribesTheNodeAlike()
    {
        var m = new Model();
        StackLayout area = null!, drawn = null!;
        using var ui = Harness.Open(() => Column(
            area = Stack(Text("Area")).Width(300).Height(100).Focusable(true).NativeContextMenu(Entries(m)),
            drawn = Stack(Text("Drawn")).Width(300).Height(100).ContextMenu(Entries(m))), 400, 400);

        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(50, 60), PointerButton.Secondary));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual(new Rect(50, 60, 0, 0), ui.Window.Popups[0].Request.Anchor, "the drawn menu, at the pointer");
        Assert.IsTrue(MenuBehaviour.Of(area)!.IsOpen);
        ui.Window.Press(Key.Escape);
        ui.Pump();

        area.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ContextMenu));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual(new Rect(0, 100, 0, 0), ui.Window.Popups[0].Request.Anchor, "below the start corner for the keyboard");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        Assert.IsInstanceOfType<MenuBehaviour>(area.InteractionState!.Semantics);
        Assert.AreEqual(drawn.InteractionState!.Semantics!.GetType(), area.InteractionState!.Semantics!.GetType());
    }

    [TestMethod]
    public void WithASystemMenuTheEntriesGoToThePlatformAsTheyAreAndItsChoiceRunsTheHandler()
    {
        var m = new Model();
        MenuEntry[] entries = Entries(m);
        using var platform = new MenuPlatform();
        StackLayout area = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(400, 400), () => Column(
            area = Stack(Text("Area")).Width(300).Height(200).Focusable(true).NativeContextMenu(entries))));
        try
        {
            TestWindow window = platform.Inner.Windows[0];
            window.Settle();
            MenuWindow native = platform.MenuWindows[0];

            window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(50, 60), PointerButton.Secondary));
            window.Settle();
            Assert.HasCount(1, native.Shown);
            Assert.AreSame(entries, native.Shown[0].Items, "the description, unchanged");
            Assert.AreEqual(new Point(50, 60), native.Shown[0].At);
            Assert.AreEqual(LayoutDirection.LeftToRight, native.Shown[0].Direction);
            Assert.IsEmpty(window.Popups, "no drawn menu");
            Assert.IsFalse(MenuBehaviour.Of(area)!.IsOpen);

            Action<MenuEntry> invoke = native.Shown[0].Invoke;
            invoke(entries[0]);
            CollectionAssert.AreEqual(new[] { "copy" }, m.Invoked);
            Assert.AreSame(host, m.InvokedIn, "the action runs with its window, as a drawn menu's does");
            invoke(entries[1]);
            Assert.HasCount(1, m.Invoked, "a disabled entry does nothing");
            m.PasteEnabled = true;
            invoke(entries[1]);
            invoke(entries[2]);
            invoke(entries[4]);
            invoke(((MenuFlyoutSubItemEntry)entries[4]).Items[0]);
            CollectionAssert.AreEqual(new[] { "copy", "paste", "delete" }, m.Invoked, "separators and submenus run nothing");
            invoke(entries[3]);
            Assert.IsTrue(m.Wrap.Peek());
            window.Settle();

            area.Focus();
            window.Press(Key.FromNamed(NamedKey.F10), KeyModifiers.Shift);
            window.Settle();
            Assert.HasCount(2, native.Shown);
            Assert.AreEqual(new Point(0, 200), native.Shown[1].At, "below the start corner for the keyboard");

            native.Accepts = false;
            window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(20, 30), PointerButton.Secondary));
            window.Settle();
            Assert.HasCount(3, native.Shown);
            Assert.HasCount(1, window.Popups, "a platform that declines gets the drawn menu");
            Assert.AreEqual(new Rect(20, 30, 0, 0), window.Popups[0].Request.Anchor);
        }
        finally
        {
            host.Close();
        }
    }

    [TestMethod]
    public void InARightToLeftNodeThePlatformGetsTheDirectionAndTheStartCornerIsTheRight()
    {
        var m = new Model();
        using var platform = new MenuPlatform();
        StackLayout area = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(400, 400), () => Column(
            area = Stack(Text("Area")).Width(300).Height(200).Focusable(true).NativeContextMenu(Entries(m))))
        {
            Direction = LayoutDirection.RightToLeft,
        });
        try
        {
            TestWindow window = platform.Inner.Windows[0];
            window.Settle();
            MenuWindow native = platform.MenuWindows[0];
            Rect bounds = MenuBehaviour.Bounds(area);

            window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(350, 60), PointerButton.Secondary));
            window.Settle();
            Assert.HasCount(1, native.Shown);
            Assert.AreEqual(new Point(350, 60), native.Shown[0].At, "at the pointer");
            Assert.AreEqual(LayoutDirection.RightToLeft, native.Shown[0].Direction);

            area.Focus();
            window.Press(Key.FromNamed(NamedKey.ContextMenu));
            window.Settle();
            Assert.HasCount(2, native.Shown);
            Assert.AreEqual(new Point(bounds.Right, bounds.Bottom), native.Shown[1].At, "below the node's right corner for the keyboard");
            Assert.AreEqual(LayoutDirection.RightToLeft, native.Shown[1].Direction);
        }
        finally
        {
            host.Close();
        }
    }

    /// <summary>
    /// A secondary click on a node with a drawn menu while the system menu is open: the system menu closes, the drawn menu
    /// opens, and the platform reports the end of the system menu's tracking with a cancel, before or after the click.
    /// </summary>
    [TestMethod]
    [DataRow(false, DisplayName = "The cancel after the drawn menu opened")]
    [DataRow(true, DisplayName = "The cancel before the click")]
    public void ADrawnMenuOpenedAsTheSystemMenuClosesHoversItsItemsAndOpensSubmenusUnderThePointer(bool cancelFirst)
    {
        var m = new Model();
        int clicks = 0;
        using var platform = new MenuPlatform();
        StackLayout button = null!;
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(600, 400), () => Column(
            Row(
                Stack(Text("Native")).Width(300).Height(200).NativeContextMenu(Entries(m)),
                Stack(Text("Drawn")).Width(300).Height(200).ContextMenu(Entries(m))),
            button = Button("Button", () => clicks++))));
        try
        {
            TestWindow window = platform.Inner.Windows[0];
            window.Settle();
            MenuWindow native = platform.MenuWindows[0];

            window.Down(new Point(50, 60), PointerButton.Secondary);
            window.Settle();
            Assert.HasCount(1, native.Shown, "the system menu is up; it takes the release");

            var cancel = new PointerEvent(PointerEventKind.Cancel, new Point(50, 60), PointerButton.Primary);
            if (cancelFirst)
                window.Pointer(cancel);
            window.Down(new Point(350, 60), PointerButton.Secondary);
            window.Up(new Point(350, 60), PointerButton.Secondary);
            window.Settle();
            Assert.HasCount(1, window.Popups, "the drawn menu");
            if (!cancelFirst)
                window.Pointer(cancel);
            window.Settle();

            TestPopup popup = window.Popups[0];
            WindowHost menu = host.OpenPopupHosts[0];
            var level = (MenuLevel)menu.Root!.InteractionState!.Semantics!;
            Point copy = UITest.CenterOf(level.Items[0]);
            popup.Move(copy.X, copy.Y);
            Assert.IsTrue(level.Items[0].InteractionState!.IsHovered, "the item under the pointer is hovered");

            Point more = UITest.CenterOf(level.Items[3]);
            popup.Move(more.X, more.Y);
            Assert.IsTrue(level.Items[3].InteractionState!.IsHovered);
            popup.Wait(TimeSpan.FromMilliseconds(600));
            window.Settle();
            Assert.HasCount(1, popup.Popups, "the submenu opened on hover");

            window.Click(button);
            for (int i = 0; i < 20 && window.Popups.Count > 0; i++)
            {
                platform.Inner.DrainPosted();
                for (int w = 0; w < platform.Inner.Windows.Count; w++)
                    platform.Inner.Windows[w].Wait(TimeSpan.FromMilliseconds(100)); // The menus' exit fades.
            }

            Assert.IsEmpty(window.Popups, "a press outside closed the menus");
            Assert.AreEqual(0, clicks, "and clicked nothing");
            window.Click(button);
            Assert.AreEqual(1, clicks, "the next ordinary click is not swallowed");
        }
        finally
        {
            host.Close();
        }
    }

    // ---- The menu bar ----

    private static MenuBarItem[] Bar(Model m) =>
    [
        MenuBarItem("File", MenuFlyoutItem("Open…", () =>
        {
            m.Invoked.Add("open");
            m.InvokedIn = WindowHost.Ambient;
        })),
        MenuBarItem("Edit", Entries(m)),
    ];

    private sealed class BarApp(Model model, Func<Model, MenuBarItem[]> bar) : App
    {
        public MenuBarItem[]? Set { get; private set; }

        protected override Window MainWindow() => new("Main", () => Text("Main"));

        protected override void OnStarted()
        {
            Set = bar(model);
            SystemMenuBar.Set(Set);
        }
    }

    [TestMethod]
    public void WithoutASystemMenuBarSettingItDoesNothingAndItIsNotSupported()
    {
        Assert.IsFalse(SystemMenuBar.IsSupported, "no application runs");
        Assert.ThrowsExactly<InvalidOperationException>(() => SystemMenuBar.Set(Bar(new Model())));

        var platform = new TestPlatform();
        var app = new BarApp(new Model(), Bar);
        bool? supported = null;
        platform.Script = p =>
        {
            supported = SystemMenuBar.IsSupported;
            SystemMenuBar.Set();
            p.Windows[0].Events.OnCloseRequested();
        };
        Assert.AreEqual(0, App.Run(app, platform));
        Assert.IsNotNull(app.Set, "Set returned without an error");
        Assert.IsFalse(supported);
    }

    [TestMethod]
    public void WithASystemMenuBarTheItemsGoToThePlatformAsTheyAreAndItsChoiceRunsTheHandler()
    {
        using var platform = new MenuPlatform();
        var m = new Model();
        var app = new BarApp(m, Bar);
        bool? supported = null;
        WindowHost? main = null;
        platform.Inner.Script = p =>
        {
            supported = SystemMenuBar.IsSupported;
            main = (WindowHost)p.Windows[0].Events;
            Assert.HasCount(1, platform.Bars);
            Assert.AreSame(app.Set, platform.Bars[0].Items, "the description, unchanged");

            Action<MenuEntry> invoke = platform.Bars[0].Invoke;
            invoke(app.Set![0].Items[0]);
            invoke(app.Set[1].Items[3]);
            p.Windows[0].Settle();

            SystemMenuBar.Set();
            Assert.HasCount(2, platform.Bars);
            Assert.IsEmpty(platform.Bars[1].Items);
            p.Windows[0].Events.OnCloseRequested();
        };
        Assert.AreEqual(0, App.Run(app, platform));
        Assert.IsTrue(supported);
        CollectionAssert.AreEqual(new[] { "open" }, m.Invoked);
        Assert.AreSame(main, m.InvokedIn, "set in OnStarted, the actions run in the main window's scope");
        Assert.IsTrue(m.Wrap.Peek(), "the check item turned on");
    }

    [TestMethod]
    public void SetRejectsANullItem()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SystemMenuBar.Set(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => SystemMenuBar.Set(MenuBarItem("File"), null!));
    }

    // ---- Fakes ----

    /// <summary>A test platform with a system menu bar, whose windows have system context menus.</summary>
    private sealed class MenuPlatform : IPlatform, IPlatformMenuBar, IDisposable
    {
        public TestPlatform Inner { get; } = new();

        public List<MenuWindow> MenuWindows { get; } = [];

        public List<(MenuBarItem[] Items, Action<MenuEntry> Invoke)> Bars { get; } = [];

        public ITextSystem TextSystem => Inner.TextSystem;

        public IClipboard? Clipboard => Inner.Clipboard;

        public KeyModifiers PrimaryModifier => Inner.PrimaryModifier;

        public SystemAppearance Appearance => Inner.Appearance;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
        {
            var window = new MenuWindow((TestWindow)Inner.CreateWindow(options, events));
            MenuWindows.Add(window);
            return window;
        }

        public void Run(Action onReady) => Inner.Run(onReady);

        public void Quit() => Inner.Quit();

        public void Post(Action action) => Inner.Post(action);

        public void ObserveAppearance(Action? changed) => Inner.ObserveAppearance(changed);

        public void SetMenuBar(MenuBarItem[] items, Action<MenuEntry> invoke) => Bars.Add((items, invoke));

        public void Dispose() => Inner.Dispose();
    }

    /// <summary>A test window that records the context menus it is asked to show.</summary>
    private sealed class MenuWindow(TestWindow inner) : IPlatformWindow, IPlatformContextMenu
    {
        public bool Accepts { get; set; } = true;

        public List<(MenuEntry[] Items, Point At, LayoutDirection Direction, Action<MenuEntry> Invoke)> Shown { get; } = [];

        public Size Size => inner.Size;

        public float Scale => inner.Scale;

        public PixelSize PixelSize => inner.PixelSize;

        public IRenderer Renderer => inner.Renderer;

        public bool IsFocused => inner.IsFocused;

        public void RequestFrame() => inner.RequestFrame();

        public void RequestFrameAfter(TimeSpan delay) => inner.RequestFrameAfter(delay);

        public void Close() => inner.Close();

        public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events) => ((IPlatformWindow)inner).CreatePopup(request, events);

        public bool ShowContextMenu(MenuEntry[] items, Point position, LayoutDirection direction, Action<MenuEntry> invoke)
        {
            Shown.Add((items, position, direction, invoke));
            return Accepts;
        }

        public void Dispose() => inner.Dispose();
    }
}
