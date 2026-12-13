using System.Runtime.InteropServices;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>A precision touchpad's scrolling and pinching, with their phases and momentum, through DirectManipulation.</summary>
/// <remarks>
/// <para>
/// Windows makes wheel messages of a precision touchpad's two fingers, which say neither where the gesture begins and
/// ends nor which of them are its inertia; a pinch arrives as the wheel with <c>Control</c>. DirectManipulation says
/// all of it, and is what Chromium, Firefox and XAML read a touchpad through: the window gives it a viewport that shows
/// nothing, hands it each touchpad contact as it lands (<c>DM_POINTERHITTEST</c>, <c>SetContact</c>), and reads the
/// viewport's status and its content's transform (<see cref="TouchpadGestures"/>). The contacts it takes make no wheel
/// messages (Source: "Processing input with Direct Manipulation": "If the client calls SetContact, the only messages
/// the UI thread receives when a manipulation is detected are WM_POINTERDOWN, DM_POINTERHITTEST, and
/// WM_POINTERCAPTURECHANGED"). A mouse's wheel, and a touchpad without a precision driver, go on as wheel messages.
/// </para>
/// <para>
/// <b>Created when a precision touchpad is first used</b> over the window: at the first wheel message one sends
/// (<c>GetCurrentInputMessageSource</c>), so a machine without one loads none of it, and that first gesture scrolls
/// without phases. Where DirectManipulation is missing or any step of setting it up fails, or the thread is not a
/// single-threaded apartment, the wheel messages stay as they are.
/// </para>
/// <para>
/// <b>Updates.</b> The viewport is updated by hand (<c>DIRECTMANIPULATION_VIEWPORT_OPTIONS_MANUALUPDATE</c>: "Update
/// must be called to redraw the content within the viewport"): while it is running or in inertia the window asks for
/// one with each tick of the frame pacer, as Blender's GHOST_TrackpadWin32 does on every pass of its loop.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window : ITouchpadGestureSink
{
    private TouchpadViewport? _touchpad;
    private TouchpadGestures? _touchpadGestures;
    private bool _touchpadTried;

    /// <summary>The window's touchpad viewport, once a precision touchpad was used over it and DirectManipulation took it; for tests.</summary>
    internal bool HasTouchpadViewport => _touchpad is not null;

    /// <summary>
    /// Sets up DirectManipulation for the window, once: called at the first wheel message of a precision touchpad, and by
    /// the tests. Returns whether the window has it.
    /// </summary>
    internal bool EnsureTouchpad()
    {
        if (_touchpadTried || _closed || _window == 0)
            return _touchpad is not null;
        _touchpadTried = true;
        _touchpad = TouchpadViewport.Create(this, _window, _pixelSize);
        return _touchpad is not null;
    }

    /// <summary>Lets go of DirectManipulation before the window is destroyed.</summary>
    private void DisposeTouchpad()
    {
        TouchpadViewport? touchpad = _touchpad;
        _touchpad = null;
        touchpad?.Dispose();
    }

    /// <summary>The touchpad's part of the window procedure.</summary>
    private bool TryHandleTouchpadMessage(uint message, nint wParam, out nint result)
    {
        result = 0;
        if (_touchpad is not { } touchpad)
            return false;
        switch (message)
        {
            case User32.DM_POINTERHITTEST:
            {
                // Only a touchpad's contacts: a finger on the screen and a pen stay the window's own pointers.
                uint id = (uint)(wParam & 0xFFFF);
                uint type;
                if (User32.GetPointerType(id, &type) != 0 && type == User32.PT_TOUCHPAD)
                    touchpad.SetContact(id);
                return true;
            }

            case User32.WM_POINTERACTIVATE:
            {
                // Source: Chromium, HWNDMessageHandler::OnPointerActivate: a touchpad's scroll over a window that is not
                // active "causes it to also generate a WM_POINTERDOWN message", which would activate it; scrolling a
                // window does not bring it forward.
                uint type;
                if (User32.GetPointerType((uint)(wParam & 0xFFFF), &type) != 0 && type == User32.PT_TOUCHPAD)
                {
                    result = User32.PA_NOACTIVATE;
                    return true;
                }

                return false;
            }
        }

        return false;
    }

    /// <summary>A tick of the frame pacer: the viewport's update while it moves, which asks for the next tick.</summary>
    private void UpdateTouchpad()
    {
        if (_touchpadGestures is not { IsMoving: true } gestures || _touchpad is not { } touchpad)
            return;
        touchpad.Update();
        if (gestures.IsMoving && !_closed)
            _platform.RequestTick();
    }

    /// <summary>
    /// A viewport's status change, as DirectManipulation reports it (<c>DIRECTMANIPULATION_STATUS</c> values). Called by
    /// the viewport's handler, and by the tests, which have no touchpad.
    /// </summary>
    internal void HandleTouchpadStatus(int current, int previous)
    {
        if (_closed)
            return;
        TouchpadGestures gestures = _touchpadGestures ??= new TouchpadGestures(this);
        bool wasMoving = gestures.IsMoving;
        if (gestures.StatusChanged(current, previous))
            _touchpad?.Reset();

        // The viewport began to move: its updates start with the next tick.
        if (!wasMoving && gestures.IsMoving && !_closed)
            _platform.RequestTick();
    }

    /// <summary>A change of the viewport's content transform (its scale and translation in pixels); see <see cref="HandleTouchpadStatus"/>.</summary>
    internal void HandleTouchpadContent(float scale, float x, float y)
    {
        if (!_closed)
            (_touchpadGestures ??= new TouchpadGestures(this)).ContentUpdated(scale, x, y);
    }

    void ITouchpadGestureSink.OnTouchpadPan(float dx, float dy, ScrollPhase phase, bool momentum)
    {
        if (_closed)
            return;

        // The transform moves with the content; the contract's delta is how far the view scrolls.
        ScrollEvent scrollEvent = new(CursorPosition(), -dx / _scale, -dy / _scale)
        {
            IsPrecise = true,
            Phase = phase,
            IsMomentum = momentum,
            Modifiers = Win32Keys.Modifiers(),
        };
        _events.OnScroll(scrollEvent);
    }

    void ITouchpadGestureSink.OnTouchpadPinch(PinchPhase phase, float scale)
    {
        if (!_closed)
            _events.OnPinch(new PinchEvent(phase, CursorPosition(), scale));
    }

    // DirectManipulation says nothing of where: at the pointer, as Chromium and Firefox place a touchpad's gestures.
    private Point CursorPosition()
    {
        POINT cursor;
        User32.GetCursorPos(&cursor);
        User32.ScreenToClient(_window, &cursor);
        return new Point(cursor.X / _scale, cursor.Y / _scale);
    }
}

/// <summary>
/// A window's DirectManipulation viewport for touchpad contacts and the handler of its events, which it passes to the
/// window. Every call into
/// DirectManipulation can run a message loop inside it (Source: Chromium's direct_manipulation_helper_win.h, "Almost
/// every function in this class can spin a nested message loop"), in which the window may be destroyed: each is
/// followed by a look at whether this was disposed meanwhile.
/// </summary>
internal sealed unsafe class TouchpadViewport : ComOwner
{
    private static readonly void** s_vtable = CreateVtable();
    internal static string DiagFailure = "";
    private static bool Fail(string step, int hr) { DiagFailure = step + " hr=0x" + hr.ToString("X8"); return false; }

    private readonly Win32Window _owner;
    private readonly nint _window;
    private void* _manager;
    private void* _updateManager;
    private void* _viewport;
    private void* _handler;
    private uint _cookie;
    private bool _handlerAdded;
    private bool _activated;
    private bool _disposed;
    private int _width, _height;

    private TouchpadViewport(Win32Window owner, nint window)
        : base(owner.Platform)
    {
        _owner = owner;
        _window = window;
    }

    /// <summary>Sets a viewport up for a window, or returns null where DirectManipulation is not to be had.</summary>
    public static TouchpadViewport? Create(Win32Window owner, nint window, PixelSize size)
    {
        if (!OleThread.TryEnsureInitialized())
        {
            DiagFailure = "ole";
            return null;
        }
        var viewport = new TouchpadViewport(owner, window);
        if (viewport.SetUp(size))
            return viewport;
        viewport.Dispose();
        return null;
    }

    // The order is Firefox's DirectManipulationOwner::Init, which sets a top-level window up as here; the configuration
    // is Chromium's and Firefox's.
    private bool SetUp(PixelSize size)
    {
        Guid clsid = DirectManipulation.ClsidManager, iid = DirectManipulation.IidManager;
        void* manager = null;
        { int hr1 = Ole.CoCreateInstance(&clsid, null, Ole.CLSCTX_INPROC_SERVER, &iid, &manager); if (hr1 < 0 || manager == null) return Fail("step1: Ole.CoCreateInstance(&clsid, null, Ole.C", hr1); }
        _manager = manager;

        iid = DirectManipulation.IidUpdateManager;
        void* updateManager = null;
        { int hr2 = DirectManipulation.GetUpdateManager(_manager, &iid, &updateManager); if (hr2 < 0 || updateManager == null) return Fail("step2: DirectManipulation.GetUpdateManager(_man", hr2); }
        _updateManager = updateManager;

        iid = DirectManipulation.IidViewport;
        void* viewport = null;
        { int hr3 = DirectManipulation.CreateViewport(_manager, _window, &iid, &viewport); if (hr3 < 0 || viewport == null) return Fail("step3: DirectManipulation.CreateViewport(_manag", hr3); }
        _viewport = viewport;

        const int Configuration = DirectManipulation.ConfigurationInteraction | DirectManipulation.ConfigurationTranslationX |
            DirectManipulation.ConfigurationTranslationY | DirectManipulation.ConfigurationTranslationInertia |
            DirectManipulation.ConfigurationRailsX | DirectManipulation.ConfigurationRailsY | DirectManipulation.ConfigurationScaling;
        { int hr4 = DirectManipulation.ActivateConfiguration(_viewport, Configuration); if (hr4 < 0 || _disposed) return Fail("step4: DirectManipulation.ActivateConfiguration", hr4); }
        { int hr5 = DirectManipulation.SetViewportOptions(_viewport, DirectManipulation.ViewportOptionsManualUpdate); if (hr5 < 0 || _disposed) return Fail("step5: DirectManipulation.SetViewportOptions(_v", hr5); }

        _handler = ComObject.Create(s_vtable, this);
        uint cookie;
        { int hr6 = DirectManipulation.AddEventHandler(_viewport, _window, _handler, &cookie); if (hr6 < 0 || _disposed) return Fail("step6: DirectManipulation.AddEventHandler(_view", hr6); }
        _cookie = cookie;
        _handlerAdded = true;

        if (!SetRect(size) || _disposed)
            return Fail("setrect", 0);
        { int hr7 = DirectManipulation.Activate(_manager, _window); if (hr7 < 0 || _disposed) return Fail("step7: DirectManipulation.Activate(_manager, _w", hr7); }
        _activated = true;
        { int hr8 = DirectManipulation.Enable(_viewport); if (hr8 < 0 || _disposed) return Fail("step8: DirectManipulation.Enable(_viewport)", hr8); }
        { int hrU = DirectManipulation.Update(_updateManager); return hrU >= 0 && !_disposed ? true : Fail("update", hrU); }
    }

    // The viewport shows nothing: its rectangle is only what its content is measured in, and what the transform is set
    // back to after each sequence. The window's own, as Firefox gives it.
    private bool SetRect(PixelSize size)
    {
        _width = Math.Max(1, size.Width);
        _height = Math.Max(1, size.Height);
        RECT rect = new() { Left = 0, Top = 0, Right = _width, Bottom = _height };
        return DirectManipulation.SetViewportRect(_viewport, &rect) >= 0;
    }

    /// <summary>The window's size changed.</summary>
    public void Resize(PixelSize size)
    {
        if (!_disposed && _viewport != null)
            SetRect(size);
    }

    /// <summary>A touchpad's contact landed on the window: DirectManipulation takes it.</summary>
    public void SetContact(uint pointerId)
    {
        if (!_disposed && _viewport != null)
            DirectManipulation.SetContact(_viewport, pointerId);
    }

    /// <summary>Asks the viewport for its updates, which it reports to its handler.</summary>
    public void Update()
    {
        if (!_disposed && _updateManager != null)
            DirectManipulation.Update(_updateManager);
    }

    /// <summary>Sets the content's transform back to nothing, for the next sequence to start from.</summary>
    public void Reset()
    {
        if (!_disposed && _viewport != null)
            DirectManipulation.ZoomToRect(_viewport, 0, 0, _width, _height, 0);
    }

    /// <summary>Lets go of everything; the order is Firefox's DirectManipulationOwner::Destroy.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        void* viewport = _viewport, manager = _manager, updateManager = _updateManager, handler = _handler;
        _viewport = _manager = _updateManager = _handler = null;
        if (viewport != null)
        {
            DirectManipulation.Stop(viewport);
            DirectManipulation.Disable(viewport);
            if (_handlerAdded)
                DirectManipulation.RemoveEventHandler(viewport, _cookie);
            DirectManipulation.Abandon(viewport);
        }

        if (manager != null && _activated)
            DirectManipulation.Deactivate(manager, _window);
        Com.Release(handler);
        Com.Release(viewport);
        Com.Release(updateManager);
        Com.Release(manager);
    }

    private static void** CreateVtable()
    {
        void** table = ComObject.CreateVtable(typeof(TouchpadViewport), DirectManipulation.ViewportEventHandler_MethodCount);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[DirectManipulation.ViewportEventHandler_OnViewportStatusChanged] = (delegate* unmanaged[Stdcall]<void*, void*, int, int, int>)&OnViewportStatusChanged;
        table[DirectManipulation.ViewportEventHandler_OnViewportUpdated] = (delegate* unmanaged[Stdcall]<void*, void*, int>)&OnViewportUpdated;
        table[DirectManipulation.ViewportEventHandler_OnContentUpdated] = (delegate* unmanaged[Stdcall]<void*, void*, void*, int>)&OnContentUpdated;
        return table;
    }

    // The interaction handler DirectManipulation also asks for is not implemented: the status says when to update.
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result) =>
        ComObject.Answer(self, iid, result, DirectManipulation.IidViewportEventHandler);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int OnViewportStatusChanged(void* self, void* viewport, int current, int previous)
    {
        TouchpadViewport? owner = ComObject.Owner<TouchpadViewport>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        try
        {
            if (!owner._disposed)
                owner._owner.HandleTouchpadStatus(current, previous);
        }
        catch (Exception e)
        {
            owner.Report(e);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int OnViewportUpdated(void* self, void* viewport) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int OnContentUpdated(void* self, void* viewport, void* content)
    {
        TouchpadViewport? owner = ComObject.Owner<TouchpadViewport>(self);
        if (owner is null)
            return Ole.E_UNEXPECTED;
        try
        {
            float* matrix = stackalloc float[6];
            if (!owner._disposed && content != null && DirectManipulation.GetContentTransform(content, matrix) >= 0)
                owner._owner.HandleTouchpadContent(matrix[0], matrix[4], matrix[5]);
        }
        catch (Exception e)
        {
            owner.Report(e);
        }

        return 0;
    }
}
