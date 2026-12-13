using Fuju.Accessibility;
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

    /// <summary>
    /// Every message the application announced, in order, with its urgency: also those made before the tree was
    /// first read, and each of several in one frame, of which the tree keeps only the last.
    /// </summary>
    public IReadOnlyList<Announcement> Announcements => _announcements;

    private readonly List<Announcement> _announcements = [];

    /// <inheritdoc/>
    public void Announced(string message, LiveRegion urgency) => _announcements.Add(new Announcement(message, urgency));

    /// <inheritdoc/>
    public void Dispose() => IsDisposed = true;
}

/// <summary>A message the application announced to assistive technologies, and how urgently.</summary>
public readonly struct Announcement : IEquatable<Announcement>
{
    /// <summary>An announcement of <paramref name="message"/> with <paramref name="urgency"/>.</summary>
    public Announcement(string message, LiveRegion urgency)
    {
        Message = message;
        Urgency = urgency;
    }

    /// <summary>What a screen reader says.</summary>
    public string Message { get; }

    /// <summary><see cref="LiveRegion.Polite"/> (when the user is idle) or <see cref="LiveRegion.Assertive"/> (at once).</summary>
    public LiveRegion Urgency { get; }

    /// <inheritdoc/>
    public bool Equals(Announcement other) => Message == other.Message && Urgency == other.Urgency;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Announcement other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Message, (byte)Urgency);

    /// <summary>Whether two announcements say the same with the same urgency.</summary>
    public static bool operator ==(Announcement left, Announcement right) => left.Equals(right);

    /// <summary>Whether two announcements differ.</summary>
    public static bool operator !=(Announcement left, Announcement right) => !left.Equals(right);

    /// <summary>The message and its urgency, for a test's failure message: <c>"Zoom 5" (Polite)</c>.</summary>
    public override string ToString() => "\"" + Message + "\" (" + (Urgency == LiveRegion.Assertive ? "Assertive" : "Polite") + ")";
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
