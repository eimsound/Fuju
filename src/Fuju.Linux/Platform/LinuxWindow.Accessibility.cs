using Fuju.Platform;

namespace Fuju.Linux.Platform;

// The window's connection to assistive technologies (see LinuxAccessibility).
internal abstract partial class LinuxWindow
{
    private LinuxAccessibility? _accessibility;

    /// <summary>The window's accessibility, once the core has connected it; for tests.</summary>
    internal LinuxAccessibility? Accessibility => _accessibility;

    /// <summary>
    /// Whether windows connect to AT-SPI: unless <c>FUJU_LINUX_ACCESSIBILITY=0</c>. Connecting costs nothing until
    /// assistive technologies are enabled in the session (see <see cref="AccessibilityStatus"/>).
    /// </summary>
    private static bool AccessibilityEnabled => Environment.GetEnvironmentVariable("FUJU_LINUX_ACCESSIBILITY") != "0";

    /// <inheritdoc />
    /// <remarks>
    /// The adapter is created when assistive technologies are enabled, now or later, not here; see
    /// <see cref="LinuxAccessibility"/>. <c>FUJU_LINUX_ACCESSIBILITY=0</c> leaves the window unconnected.
    /// </remarks>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (!LinuxAccessibility.IsSupported || _closed || !AccessibilityEnabled)
            return null;
        return _accessibility ??= new LinuxAccessibility(tree, this, Platform.AccessibilityStatus);
    }
}
