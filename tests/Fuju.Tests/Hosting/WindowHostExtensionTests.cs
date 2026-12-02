using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Lazy extension slot attachment, coexistence, lifecycle hooks, teardown cleanup, and zero-allocation
/// steady frames on <see cref="WindowHost"/>.
/// </summary>
[TestClass]
public sealed class WindowHostExtensionTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class ProbeExtension : WindowExtension
    {
        public int FrameStarts;
        public int AfterLayouts;
        public int BeforePaints;
        public int AfterPaints;
        public int FocusChanges;
        public bool? LastFocused;
        public int ThemeChanges;
        public int Resizes;
        public Size LastSize;
        public int Moves;
        public int StateChanges;
        public WindowState LastState;
        public int DirectionChanges;
        public int Closings;
        public int Closeds;
        public bool ClosingSawOpen;
        public Action? OnClosedAction;

        public override void OnFrameStart(TimeSpan timestamp) => FrameStarts++;

        public override void OnAfterLayout() => AfterLayouts++;

        public override void OnBeforePaint() => BeforePaints++;

        public override void OnAfterPaint() => AfterPaints++;

        public override void OnFocusChanged(bool focused)
        {
            FocusChanges++;
            LastFocused = focused;
        }

        public override void OnThemeChanged() => ThemeChanges++;

        public override void OnResized(Size size)
        {
            Resizes++;
            LastSize = size;
        }

        public override void OnMoved() => Moves++;

        public override void OnStateChanged(WindowState state)
        {
            StateChanges++;
            LastState = state;
        }

        public override void OnDirectionChanged() => DirectionChanges++;

        public override void OnClosing()
        {
            Closings++;
            ClosingSawOpen = OnClosingHost is { IsClosed: false };
        }

        public WindowHost? OnClosingHost { get; set; }

        public override void OnClosed()
        {
            Closeds++;
            OnClosedAction?.Invoke();
        }
    }

    private sealed class StateOnlyExtension
    {
        public int Counter { get; set; }
    }

    [TestMethod]
    public void PlainCounterWindowAttachesNoExtensions()
    {
        using var ui = Harness.Open(() => new Counter());
        Assert.IsFalse(ui.Host.HasExtensions, "Opening a plain window must not allocate the extension container.");
        Assert.AreEqual(0, ui.Host.ExtensionCount);

        StackLayout plus = ui.All<StackLayout>()[1];
        for (int i = 0; i < 10; i++)
        {
            ui.Window.Click(plus);
            ui.Settle();
        }

        ui.Window.Move(390, 290);
        ui.Settle();
        ui.Window.Events.OnFrame(ui.Window.Now + TimeSpan.FromMilliseconds(16));

        Assert.IsFalse(ui.Host.HasExtensions, "Idle, hover, click and conditional Show frames must not allocate extensions.");
        Assert.AreEqual(0, ui.Host.ExtensionCount);
    }

    [TestMethod]
    public void ExtensionsAttachLazilyOnFirstUseAndSupportReentrantCreation()
    {
        var slot = new WindowExtensionSlot<StateOnlyExtension>();
        var reentrantSlot = new WindowExtensionSlot<StateOnlyExtension>();
        using var ui = Harness.Open(() => Text("Plain"));
        Assert.IsFalse(ui.Host.HasExtensions);
        Assert.IsNull(ui.Host.GetExtension(slot));

        int creations = 0;
        StateOnlyExtension first = ui.Host.GetOrCreateExtension(slot, () =>
        {
            creations++;
            return new StateOnlyExtension { Counter = 42 };
        });

        Assert.IsTrue(ui.Host.HasExtensions);
        Assert.AreEqual(1, ui.Host.ExtensionCount);
        Assert.AreEqual(1, creations);
        Assert.AreEqual(42, first.Counter);
        Assert.AreSame(first, ui.Host.GetExtension(slot));

        StateOnlyExtension second = ui.Host.GetOrCreateExtension(slot, () =>
        {
            creations++;
            return new StateOnlyExtension { Counter = 99 };
        });
        Assert.AreSame(first, second);
        Assert.AreEqual(1, creations);

        // Factory that reentrantly attaches another built-in extension (overlays) during creation.
        StateOnlyExtension reentrant = ui.Host.GetOrCreateExtension(reentrantSlot, host =>
        {
            _ = host.Overlays;
            return new StateOnlyExtension { Counter = 7 };
        });
        Assert.AreSame(reentrant, ui.Host.GetExtension(reentrantSlot));
        Assert.AreEqual(3, ui.Host.ExtensionCount, "Two slot extensions plus Overlays.");
    }

    [TestMethod]
    public void MultipleCoexistingExtensionsReceiveHooksAndReplaceCleanly()
    {
        var slotA = new WindowExtensionSlot<ProbeExtension>();
        var slotB = new WindowExtensionSlot<ProbeExtension>();
        var slotState = new WindowExtensionSlot<StateOnlyExtension>();
        var openPopup = new Signal<bool>(false);
        StackLayout dropTarget = null!;

        using var ui = Harness.Open(() => Column(
            dropTarget = Stack(Text("Drop")).Width(80).Height(40).OnDrop(_ => { }),
            ShowPopup(() => openPopup.Value, () => Text("Popup"))));

        // DropRouter and PopupLayer attached via mounting drop target + ShowPopup.
        Assert.IsTrue(ui.Host.HasExtensions);
        Assert.IsNotNull(DropRouter.Find(ui.Host));

        var extA = new ProbeExtension { OnClosingHost = ui.Host };
        var extB = new ProbeExtension { OnClosingHost = ui.Host };
        var state = new StateOnlyExtension { Counter = 5 };

        ui.Host.SetExtension(slotA, extA);
        ui.Host.SetExtension(slotB, extB);
        ui.Host.SetExtension(slotState, state);

        Assert.AreSame(extA, ui.Host.GetExtension(slotA));
        Assert.AreSame(extB, ui.Host.GetExtension(slotB));
        Assert.AreSame(state, ui.Host.GetExtension(slotState));

        // Frame, paint, resize, move, focus, theme, state, direction hooks.
        ui.Host.InvalidatePaint();
        ui.Settle();
        ui.Window.SetFocused(false);
        ui.Window.SetFocused(true);
        ui.Window.Resize(new Size(500, 350), 1);
        ui.Settle();
        ui.Window.UserMoves(new Point(20, 30));
        ui.Window.UserSetsState(WindowState.Maximized);
        AppTheme.Mode = ThemeMode.Dark;
        ui.Settle();
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();

        Assert.IsGreaterThan(0, extA.FrameStarts);
        Assert.IsGreaterThan(0, extB.FrameStarts);
        Assert.IsGreaterThan(0, extA.AfterLayouts);
        Assert.IsGreaterThan(0, extB.AfterLayouts);
        Assert.IsGreaterThan(0, extA.BeforePaints);
        Assert.IsGreaterThan(0, extA.AfterPaints);
        Assert.AreEqual(2, extA.FocusChanges);
        Assert.IsTrue(extA.LastFocused);
        Assert.AreEqual(1, extA.Resizes);
        Assert.AreEqual(new Size(500, 350), extA.LastSize);
        Assert.AreEqual(1, extA.Moves);
        Assert.AreEqual(1, extA.StateChanges);
        Assert.AreEqual(WindowState.Maximized, extA.LastState);
        Assert.AreEqual(1, extA.ThemeChanges);
        Assert.AreEqual(1, extA.DirectionChanges);
        Assert.AreEqual(extA.DirectionChanges, extB.DirectionChanges);

        // Replacing slotA detaches the old extension from future hooks; removing slotB stops its hooks.
        var extA2 = new ProbeExtension { OnClosingHost = ui.Host };
        ui.Host.SetExtension(slotA, extA2);
        ui.Host.SetExtension(slotB, null);

        int prevFramesA = extA.FrameStarts;
        int prevFramesB = extB.FrameStarts;
        ui.Window.Events.OnFrame(ui.Window.Now + TimeSpan.FromMilliseconds(16));
        Assert.AreEqual(prevFramesA, extA.FrameStarts, "Replaced extension no longer receives frame hooks.");
        Assert.AreEqual(prevFramesB, extB.FrameStarts, "Removed extension no longer receives frame hooks.");
        Assert.AreEqual(1, extA2.FrameStarts, "Replacement extension receives frame hooks.");

        // Built-in Delays, Overlays, and Popups coexist alongside slot extensions.
        _ = ui.Host.Delays;
        Toast.Show(dropTarget, "Coexisting");
        openPopup.Value = true;
        ui.Pump();
        Assert.IsGreaterThan(0, ui.Host.OverlayRoots.Length);
        Assert.HasCount(1, ui.Host.OpenPopupHosts);
        Assert.IsNotNull(DropRouter.Find(ui.Host));
    }

    [TestMethod]
    public void TeardownRunsExtensionHooksAndClearsAllExtensions()
    {
        var slotA = new WindowExtensionSlot<ProbeExtension>();
        var slotB = new WindowExtensionSlot<ProbeExtension>();
        var slotState = new WindowExtensionSlot<StateOnlyExtension>();
        var openPopup = new Signal<bool>(true);

        using var ui = Harness.Open(() => Column(
            Stack().Width(40).Height(40).OnDrop(_ => { }),
            ShowPopup(() => openPopup.Value, () => Text("Popup"))));
        ui.Pump();

        _ = ui.Host.Delays;
        _ = ui.Host.Overlays;
        _ = ui.Host.AppWindow;
        Assert.IsNotNull(DropRouter.Find(ui.Host));

        var extA = new ProbeExtension { OnClosingHost = ui.Host };
        var extB = new ProbeExtension { OnClosingHost = ui.Host };
        // Verify removing a slot inside OnClosed does not skip or double-invoke sibling extensions.
        extA.OnClosedAction = () => ui.Host.SetExtension(slotB, null);
        ui.Host.SetExtension(slotA, extA);
        ui.Host.SetExtension(slotB, extB);
        ui.Host.SetExtension(slotState, new StateOnlyExtension { Counter = 11 });

        bool closedEventSawNoExtensions = false;
        ui.Host.Closed += h => closedEventSawNoExtensions = !h.HasExtensions && h.ExtensionCount == 0 && DropRouter.Find(h) is null;

        ui.Host.Close();

        Assert.AreEqual(1, extA.Closings);
        Assert.AreEqual(1, extB.Closings);
        Assert.IsTrue(extA.ClosingSawOpen, "OnClosing runs while the host is not yet marked closed.");
        Assert.IsTrue(extB.ClosingSawOpen);
        Assert.AreEqual(1, extA.Closeds, "OnClosed runs once per extension.");
        Assert.AreEqual(1, extB.Closeds, "Sibling extension still receives OnClosed once.");
        Assert.IsTrue(closedEventSawNoExtensions, "Extensions and slots are cleared before Closed fires.");
        Assert.IsFalse(ui.Host.HasExtensions);
        Assert.AreEqual(0, ui.Host.ExtensionCount);
        Assert.IsNull(ui.Host.GetExtension(slotA));
        Assert.IsNull(ui.Host.GetExtension(slotB));
        Assert.IsNull(ui.Host.GetExtension(slotState));
        Assert.IsNull(DropRouter.Find(ui.Host));
        Assert.IsEmpty(ui.Host.OpenPopupHosts);
        Assert.IsTrue(ui.Host.OverlayRoots.IsEmpty);
    }

    [TestMethod]
    public void SteadyFramesWithMultipleExtensionsAllocateNothing()
    {
        var slotA = new WindowExtensionSlot<ProbeExtension>();
        var slotB = new WindowExtensionSlot<StateOnlyExtension>();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(
            button = Button("Tap", () => { }).OnDrop(_ => { })));

        _ = ui.Host.Delays;
        _ = ui.Host.AppWindow;
        var ext = new ProbeExtension { OnClosingHost = ui.Host };
        ui.Host.SetExtension(slotA, ext);
        ui.Host.GetOrCreateExtension(slotB, static () => new StateOnlyExtension { Counter = 1 });

        Point inside = UITest.CenterOf(button);
        // Warm up pointer, hover repaint, idle frame, and slot lookup call sites.
        for (int i = 0; i < 4; i++)
        {
            ui.Window.Move(inside.X, inside.Y);
            ui.Settle();
            ui.Window.Move(350, 250);
            ui.Settle();
            ui.Window.Events.OnFrame(ui.Window.Now);
            _ = ui.Host.GetExtension(slotA);
            _ = ui.Host.GetOrCreateExtension(slotB, static () => new StateOnlyExtension());
        }

        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                ui.Window.Move(inside.X, inside.Y);
                ui.Settle();
                ui.Window.Move(350, 250);
                ui.Settle();
                ui.Window.Events.OnFrame(ui.Window.Now);
                _ = ui.Host.GetExtension(slotA);
                _ = ui.Host.GetOrCreateExtension(slotB, static () => new StateOnlyExtension());
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes, "Steady idle and hover frames with attached extensions must allocate nothing.");
    }

    [TestMethod]
    public void BackdropExtensionAttachesOnlyForNonSolidBackdropsAndUpdatesOnSupportChange()
    {
        var solidPlatform = new TestPlatform();
        WindowHost solidHost = WindowHost.Open(solidPlatform, new Window("Solid", () => Text("x")));
        solidPlatform.Windows[0].Settle();
        Assert.IsFalse(solidHost.HasExtensions);
        solidHost.Close();

        var mica = new Backdrop { Windows = WindowsBackdrop.Mica, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground) };
        var platform = new TestPlatform { MaterialSupport = MaterialSupport.Full };
        WindowHost host = WindowHost.Open(platform, new Window("Mica", () => Text("x")) { Backdrop = mica });
        TestWindow window = platform.Windows[0];
        window.Settle();
        Assert.IsTrue(host.HasExtensions);
        Assert.AreEqual(Color.Transparent, window.TestRenderer.LastClear);

        platform.MaterialSupport = MaterialSupport.None;
        window.Settle();
        Assert.AreEqual(host.Theme.Get(FluentColors.SolidBackgroundFillColorBase), window.TestRenderer.LastClear);

        host.AppWindow.Backdrop = Backdrop.Transparent;
        window.Settle();
        Assert.AreEqual(Color.Transparent, window.TestRenderer.LastClear);

        host.AppWindow.Backdrop = Backdrop.Solid;
        window.Settle();
        Assert.AreEqual(host.Theme.Get(FluentColors.SolidBackgroundFillColorBase), window.TestRenderer.LastClear);

        host.Close();
        Assert.IsFalse(host.HasExtensions);
    }
}
