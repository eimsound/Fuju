using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Support;

/// <summary>Win32 calls the window tests make to drive and inspect windows from outside the platform.</summary>
internal static unsafe partial class NativeWindows
{
    [LibraryImport("user32")]
    public static partial nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32")]
    public static partial int PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32")]
    public static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32")]
    public static partial int GetClientRect(nint window, RECT* rect);

    [LibraryImport("user32")]
    public static partial int AdjustWindowRectExForDpi(RECT* rect, uint style, int menu, uint exStyle, uint dpi);

    [LibraryImport("user32")]
    public static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32")]
    public static partial nint GetWindowDpiAwarenessContext(nint window);

    [LibraryImport("user32")]
    public static partial int AreDpiAwarenessContextsEqual(nint a, nint b);

    [LibraryImport("user32")]
    public static partial nint GetCapture();

    [LibraryImport("user32")]
    public static partial int IsWindow(nint window);

    [LibraryImport("user32")]
    public static partial int IsWindowVisible(nint window);

    [LibraryImport("user32")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32")]
    public static partial int GetMessageW(MSG* message, nint window, uint filterMin, uint filterMax);

    [LibraryImport("user32")]
    public static partial int TranslateMessage(MSG* message);

    [LibraryImport("user32")]
    public static partial nint DispatchMessageW(MSG* message);

    [LibraryImport("user32")]
    public static partial nint CreatePopupMenu();

    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int AppendMenuW(nint menu, uint flags, nuint id, string text);

    [LibraryImport("user32")]
    public static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, void* parameters);

    [LibraryImport("user32")]
    public static partial int EndMenu();

    [LibraryImport("user32")]
    public static partial int DestroyMenu(nint menu);

    [LibraryImport("user32")]
    public static partial int ClientToScreen(nint window, POINT* point);

    [LibraryImport("user32")]
    public static partial int SetKeyboardState(byte* state);

    [LibraryImport("user32")]
    public static partial nint SetCapture(nint window);

    [LibraryImport("user32")]
    public static partial int ShowWindow(nint window, int command);

    [LibraryImport("user32")]
    public static partial nint GetKeyboardLayout(uint thread);

    [LibraryImport("user32")]
    public static partial int GetKeyboardLayoutList(int count, nint* layouts);

    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint LoadKeyboardLayoutW(string pwszKLID, uint flags);

    [LibraryImport("user32")]
    public static partial nint ActivateKeyboardLayout(nint hkl, uint flags);

    [LibraryImport("user32")]
    public static partial int UnloadKeyboardLayout(nint hkl);

    [LibraryImport("user32")]
    public static partial int GetWindowRect(nint window, RECT* rect);

    public const uint KLF_NOTELLSHELL = 0x00000080;

    public const uint WM_SYSCOMMAND = 0x0112;
    public const uint WM_ENTERSIZEMOVE = 0x0231;
    public const uint WM_EXITSIZEMOVE = 0x0232;
    public const uint WM_MOUSEMOVE = 0x0200;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_RBUTTONUP = 0x0205;
    public const uint WM_MBUTTONDOWN = 0x0207;
    public const uint WM_MBUTTONUP = 0x0208;
    public const uint WM_MOUSELEAVE = 0x02A3;
    public const nint SC_CLOSE = 0xF060;
    public const nint MK_LBUTTON = 0x0001;
    public const nint MK_RBUTTON = 0x0002;
    public const nint MK_MBUTTON = 0x0010;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint WS_OVERLAPPEDWINDOW = 0x00CF0000;
    public const uint MF_STRING = 0;
    public const uint TPM_RETURNCMD = 0x0100;
    public const uint TPM_NONOTIFY = 0x0080;

    public const uint WM_SETFOCUS = 0x0007;
    public const uint WM_KILLFOCUS = 0x0008;
    public const uint WM_CANCELMODE = 0x001F;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const uint WM_CHAR = 0x0102;
    public const uint WM_SYSKEYDOWN = 0x0104;
    public const uint WM_SYSKEYUP = 0x0105;
    public const uint WM_SYSCHAR = 0x0106;
    public const uint WM_UNICHAR = 0x0109;
    public const uint WM_MOUSEWHEEL = 0x020A;
    public const uint WM_MOUSEHWHEEL = 0x020E;
    public const nint MK_SHIFT = 0x0004;
    public const nint MK_CONTROL = 0x0008;
    public const int SW_SHOWNOACTIVATE = 4;
    public const int SW_SHOWMINNOACTIVE = 7;

    /// <summary>A key message's LPARAM: repeat count 1, the scan code, the extended flag, and the previous-state and transition bits.</summary>
    public static nint KeyLParam(int scanCode, bool extended = false, bool repeat = false, bool up = false, bool alt = false) =>
        (nint)(uint)(1 | ((scanCode & 0xFF) << 16) | (extended ? 1 << 24 : 0) | (alt ? 1 << 29 : 0) | (repeat || up ? 1 << 30 : 0) | (up ? 1 << 31 : 0));

    /// <summary>
    /// Sets the calling thread's key state (what GetKeyState reports on it) to the given keys held and toggles on.
    /// Only this thread's input state changes; nothing is typed and the user's keyboard is unaffected.
    /// </summary>
    public static void SetKeys(int[] held, int[]? toggled = null)
    {
        byte* state = stackalloc byte[256];
        new Span<byte>(state, 256).Clear();
        foreach (int key in held)
            state[key] |= 0x80;
        if (toggled is not null)
        {
            foreach (int key in toggled)
                state[key] |= 0x01;
        }
        SetKeyboardState(state);
    }

    /// <summary>A client point in screen coordinates.</summary>
    public static POINT ToScreen(nint window, int x, int y)
    {
        POINT point = new() { X = x, Y = y };
        ClientToScreen(window, &point);
        return point;
    }

    /// <summary>A mouse message's LPARAM: client coordinates in device pixels.</summary>
    public static nint Position(int x, int y) => (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));

    /// <summary>The client rectangle's size in device pixels.</summary>
    public static PixelSize ClientSize(nint window)
    {
        RECT rect;
        GetClientRect(window, &rect);
        return new PixelSize(rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    /// <summary>Resizes a window so that its client area has the given size in device pixels, as a program would.</summary>
    public static void SetClientSize(nint window, int width, int height)
    {
        RECT frame = new() { Right = width, Bottom = height };
        AdjustWindowRectExForDpi(&frame, WS_OVERLAPPEDWINDOW, 0, 0, GetDpiForWindow(window));
        SetWindowPos(window, 0, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}

/// <summary>Records every window event, for assertions after the event loop has ended.</summary>
internal sealed class Recorder : IWindowEvents
{
    public readonly List<TimeSpan> Frames = new(1024);
    public readonly List<(Size Size, float Scale)> Resizes = [];
    public readonly List<PointerEvent> Pointers = [];
    public readonly List<bool> Occlusions = [];
    public int CloseRequests;
    public int Closed;
    public Action<TimeSpan>? Frame;
    public Action? Resized;
    public Action? CloseRequested;
    public Action? RendererReset;

    public void OnFrame(TimeSpan timestamp)
    {
        Frames.Add(timestamp);
        Frame?.Invoke(timestamp);
    }

    public void OnResize(Size size, float scale)
    {
        Resizes.Add((size, scale));
        Resized?.Invoke();
    }

    public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

    public void OnCloseRequested()
    {
        CloseRequests++;
        CloseRequested?.Invoke();
    }

    public void OnClosed() => Closed++;

    public void OnRendererReset() => RendererReset?.Invoke();

    public void OnOcclusionChanged(bool occluded) => Occlusions.Add(occluded);
}

/// <summary>Runs a platform's event loop with a watchdog, and schedules work inside it.</summary>
internal static class Loop
{
    public const int WatchdogMilliseconds = 10_000;

    /// <summary>Runs <paramref name="platform"/>'s loop; a watchdog quits it if it has not ended after ten seconds.</summary>
    public static void Run(WindowsPlatform platform, Action onReady)
    {
        Assert.IsTrue(Unseen.IsInstalled || !OperatingSystem.IsWindows(), "Run a platform's loop inside UiThread.Run or StaThread.Run, which keep its windows out of sight.");
        bool timedOut = false;
        using (new Timer(_ => platform.Post(() =>
        {
            timedOut = true;
            platform.Quit();
        }), null, WatchdogMilliseconds, Timeout.Infinite))
        {
            platform.Run(onReady);
        }
        Assert.IsFalse(timedOut, "the event loop did not finish before the watchdog fired");
    }

    /// <summary>Runs <paramref name="action"/> on the UI thread after a delay, through <see cref="WindowsPlatform.Post"/>.</summary>
    public static Timer After(WindowsPlatform platform, int milliseconds, Action action) =>
        new(_ => platform.Post(action), null, milliseconds, Timeout.Infinite);

    /// <summary>
    /// Polls <paramref name="condition"/> on the UI thread until it holds, then runs <paramref name="action"/> once.
    /// </summary>
    public static IDisposable When(WindowsPlatform platform, Func<bool> condition, Action action, int pollMilliseconds = 10) =>
        new Poll(platform, condition, action, pollMilliseconds);

    private sealed class Poll : IDisposable
    {
        private readonly WindowsPlatform _platform;
        private readonly Func<bool> _condition;
        private readonly Action _action;
        private readonly Timer _timer;
        private int _inFlight;
        private int _disposed;

        public Poll(WindowsPlatform platform, Func<bool> condition, Action action, int pollMilliseconds)
        {
            _platform = platform;
            _condition = condition;
            _action = action;
            _timer = new Timer(_ =>
            {
                if (Volatile.Read(ref _disposed) != 0 || Interlocked.CompareExchange(ref _inFlight, 1, 0) != 0)
                    return;
                try
                {
                    _platform.Post(Tick);
                }
                catch
                {
                    Volatile.Write(ref _inFlight, 0);
                }
            }, null, 0, pollMilliseconds);
        }

        private void Tick()
        {
            try
            {
                if (Volatile.Read(ref _disposed) != 0)
                    return;
                if (_condition())
                {
                    Dispose();
                    _action();
                }
            }
            finally
            {
                Volatile.Write(ref _inFlight, 0);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                _timer.Dispose();
        }
    }
}

/// <summary>Temporarily activates a US English keyboard layout on the current thread and restores it on disposal.</summary>
internal sealed unsafe class UsKeyboardScope : IDisposable
{
    private readonly nint _previous;
    private readonly nint _loaded;

    public UsKeyboardScope()
    {
        _previous = NativeWindows.GetKeyboardLayout(0);
        nint us = 0;
        int count = NativeWindows.GetKeyboardLayoutList(0, null);
        if (count > 0)
        {
            var layouts = new nint[count];
            fixed (nint* p = layouts)
                count = NativeWindows.GetKeyboardLayoutList(count, p);
            for (int i = 0; i < count; i++)
            {
                if (((long)layouts[i] & 0xFFFF) == 0x0409)
                {
                    us = layouts[i];
                    break;
                }
            }
        }

        if (us == 0)
        {
            _loaded = NativeWindows.LoadKeyboardLayoutW("00000409", NativeWindows.KLF_NOTELLSHELL);
            us = _loaded;
        }

        if (us != 0 && us != _previous)
            NativeWindows.ActivateKeyboardLayout(us, 0);
    }

    public void Dispose()
    {
        if (_previous != 0 && NativeWindows.GetKeyboardLayout(0) != _previous)
            NativeWindows.ActivateKeyboardLayout(_previous, 0);
        if (_loaded != 0)
            NativeWindows.UnloadKeyboardLayout(_loaded);
    }
}
