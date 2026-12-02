using Fuju.Platform;

namespace Fuju.Apple.MacOS;

// The window's connection to assistive technologies (see MacAccessibility).
internal sealed partial class MacWindow
{
    private MacAccessibility? _accessibility;

    /// <summary>The window's accessibility, once the core connected it; never for a popup.</summary>
    internal MacAccessibility? Accessibility => _accessibility;

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (_popupRole is not null || _closed)
            return null;
        return _accessibility ??= new MacAccessibility(this, tree);
    }

    internal void OnAccessibilityDisposed(MacAccessibility accessibility)
    {
        if (_accessibility == accessibility)
            _accessibility = null;
    }
}
