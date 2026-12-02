using Fuju.Linux.Platform;

namespace Fuju.Linux;

// Whether assistive technologies are enabled in the session, for the windows' accessibility (see AccessibilityStatus).
public sealed partial class LinuxPlatform
{
    private AccessibilityStatus? _accessibilityStatus;

    /// <summary>The session's accessibility status, watched from the first window that connects accessibility.</summary>
    internal AccessibilityStatus AccessibilityStatus => _accessibilityStatus ??= new AccessibilityStatus(this);

    /// <summary>
    /// Whether windows create AccessKit's adapter when assistive technologies are enabled; tests of the status turn it
    /// off, because AccessKit's thread belongs to the process and binds to the session bus of the process's
    /// environment, once. The windows then only record that they would have (<see cref="LinuxAccessibility.HasAdapter"/>).
    /// </summary>
    internal bool CreatesAccessKitAdapters { get; set; } = true;
}
