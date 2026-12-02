namespace Fuju.Linux.X11;

/// <summary>The display's input method (<see cref="X11InputMethod"/>), created when a window first takes text.</summary>
internal sealed partial class X11Display
{
    private X11InputMethod? _inputMethod;

    /// <summary>The X display name connected to (<c>DISPLAY</c> when none was given), which names IBus's address file.</summary>
    public string? DisplayName { get; private init; }

    /// <summary>The input method, once a window has taken text.</summary>
    internal X11InputMethod? InputMethod => _inputMethod;

    /// <summary>A bus address used instead of IBus's own resolution; for tests (set before a window takes text).</summary>
    internal string? InputMethodAddress { get; set; }

    /// <summary>Whether to reach IBus through its portal; null decides as libibus does. For tests.</summary>
    internal bool? InputMethodUsesPortal { get; set; }

    /// <summary>A window's text input state changed: the input method is created on first use, then follows it.</summary>
    internal void UpdateInputMethod(X11Window window)
    {
        if (_inputMethod is null)
        {
            if (!window.TextInput.IsActive)
                return;
            _inputMethod = new X11InputMethod(this);
        }
        _inputMethod.Update(window);
    }

    private void DisposeInputMethod()
    {
        _inputMethod?.Dispose();
        _inputMethod = null;
    }
}
