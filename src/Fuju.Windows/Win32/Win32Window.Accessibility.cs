using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

// The window's connection to assistive technologies (see Win32Accessibility).
internal sealed partial class Win32Window
{
    private Win32Accessibility? _accessibility;

    /// <summary>The window's accessibility, once the core connected it; never for a popup.</summary>
    internal Win32Accessibility? Accessibility => _accessibility;

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (_popupOwner is not null || _closed || _window == 0)
            return null;
        return _accessibility ??= new Win32Accessibility(this, _window, _focused, _scale, tree);
    }

    internal void OnAccessibilityDisposed(Win32Accessibility accessibility)
    {
        if (_accessibility == accessibility)
            _accessibility = null;
    }

    /// <summary><c>WM_GETOBJECT</c>: UI Automation asks for the window's root element.</summary>
    private bool TryHandleAccessibilityMessage(uint message, nint wParam, nint lParam, out nint result)
    {
        result = 0;
        return message == User32.WM_GETOBJECT && _accessibility is { } accessibility && accessibility.TryHandleGetObject(wParam, lParam, out result);
    }
}
