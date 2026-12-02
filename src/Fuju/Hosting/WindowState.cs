using Fuju.Platform;

namespace Fuju;

/// <summary>How a window is shown: normally, maximised, minimised or full screen.</summary>
public enum WindowState : byte
{
    /// <summary>At its own size and position ("restored").</summary>
    Normal,

    /// <summary>Filling the work area of its screen (on macOS, "zoomed").</summary>
    Maximized,

    /// <summary>Minimised to the task bar or the Dock.</summary>
    Minimized,

    /// <summary>Covering its whole screen without a frame (on macOS, in a full-screen space of its own).</summary>
    FullScreen,
}

/// <summary>Who draws a window's title bar.</summary>
public enum TitleBarStyle : byte
{
    /// <summary>The system draws it.</summary>
    System,

    /// <summary>
    /// The application draws it: its content reaches the top of the window, and regions of it are marked as the drag
    /// area or as window buttons (<see cref="IWindowEvents.HitTestFrame"/>). The system keeps moving, resizing, snapping,
    /// its window menu and double-click behaviour. On macOS the system's own window buttons (the traffic lights) stay
    /// and the content must keep clear of <see cref="IPlatformWindow.SystemTitleBarControls"/>.
    /// </summary>
    Custom,
}

/// <summary>What a point of a window's content is to the system, for a custom title bar.</summary>
public enum FrameHit : byte
{
    /// <summary>Ordinary content: input goes to the application.</summary>
    Client,

    /// <summary>The drag area: pressing moves the window, double-clicking maximises or restores it (as the user's settings say), a secondary click opens the window menu.</summary>
    Caption,

    /// <summary>The minimise button.</summary>
    MinimizeButton,

    /// <summary>The maximise (or restore) button; on Windows 11 hovering it opens snap layouts.</summary>
    MaximizeButton,

    /// <summary>The close button.</summary>
    CloseButton,
}
