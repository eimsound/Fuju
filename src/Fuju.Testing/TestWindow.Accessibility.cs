using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// The test platform's accessibility: what a platform adapter would be, without a system behind it. It remembers the
/// window's semantic tree and counts the changes the core reports, so that tests can see that changes are sent.
/// </summary>
public sealed class TestAccessibility : IPlatformAccessibility
{
    internal TestAccessibility(AccessibilityTree tree) => Tree = tree;

    /// <summary>The window's semantic tree.</summary>
    public AccessibilityTree Tree { get; }

    /// <summary>How many times the core reported a change (after an activation).</summary>
    public int Changes { get; private set; }

    /// <summary>How many element changes the reports carried in all.</summary>
    public int ChangedElements { get; private set; }

    /// <summary>Whether the core disconnected it (the window closed).</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc/>
    public void TreeChanged()
    {
        Changes++;
        if (Delivery is { } deliver)
            deliver(Tree);
        else
            ChangedElements += Tree.Acknowledge();
    }

    /// <summary>
    /// Takes each report in place of acknowledging it: for a test that delivers the changes itself, as an adapter
    /// would (through AccessKit's update factory, say).
    /// </summary>
    public Action<AccessibilityTree>? Delivery { get; set; }

    /// <inheritdoc/>
    public void Dispose() => IsDisposed = true;
}

public partial class TestWindow
{
    /// <summary>The window's accessibility, once the core connected it; popups have none, as on the real platforms.</summary>
    public TestAccessibility? Accessibility { get; private set; }

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (this is TestPopup)
            return null;
        return Accessibility = new TestAccessibility(tree);
    }
}
