using Fuju.Accessibility;
using Fuju.Platform;

namespace Fuju;

/// <summary>The window's semantic tree: connecting it to the platform, flushing it after frames, popups' share in it.</summary>
public sealed partial class WindowHost
{
    private SemanticTree? _semantics; // The window's tree, when the application keeps accessibility and the platform has it.

    /// <summary>
    /// The semantic tree while an assistive technology is attached, else <see langword="null"/>: what the hooks in the
    /// nodes check. A popup shares the tree of the window that opened it.
    /// </summary>
    internal SemanticTree? ActiveSemantics;

    /// <summary>The window's semantic tree, active or not, for tests.</summary>
    internal SemanticTree? Semantics => _semantics ?? Owner?.Semantics;

    /// <summary>The window's title, for its element.</summary>
    internal string Title => _extensions?.OpenTitle ?? _description.Title;

    /// <summary>The window's title changed.</summary>
    internal void OnTitleChanged()
    {
        if (SemanticTree.IsSupported)
            ActiveSemantics?.OnTitleChanged();
    }

    /// <summary>Where the keyboard goes: this window or the innermost of its open popups.</summary>
    internal WindowHost KeyboardHost => KeyboardTarget();

    /// <summary>
    /// Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved",
    /// "3 results". Does nothing while no assistive technology is attached.
    /// </summary>
    /// <param name="message">What to say.</param>
    /// <param name="urgency">Whether to wait until the user is idle (<see cref="LiveRegion.Polite"/>) or interrupt (<see cref="LiveRegion.Assertive"/>).</param>
    public void Announce(string message, LiveRegion urgency = LiveRegion.Polite)
    {
        ArgumentNullException.ThrowIfNull(message);
        Semantics?.Announce(message, urgency);
    }

    /// <summary>
    /// Reads the window's semantic tree as assistive technologies see it, activating it if no assistive technology
    /// has yet: for testing an application's accessibility without one (Fuju.Testing's <c>UITest.Accessibility</c>).
    /// Returns <see langword="null"/> when the application does not keep accessibility or the platform has none. Once
    /// activated, the tree is kept current as if an assistive technology were attached.
    /// </summary>
    public AccessibleElement? ReadAccessibility()
    {
        SemanticTree? tree = Semantics;
        if (tree is null || _closed)
            return null;
        tree.Activate();
        tree.AfterFrame(); // Whatever is marked and not yet looked at.
        return tree.Root is { } root ? AccessibleElement.ReadTree(root) : null;
    }

    /// <summary>
    /// Asks an element to perform an action as an assistive technology would (through the same paths as the pointer
    /// and the keyboard); whether the element still exists and handled it.
    /// </summary>
    public bool PerformAccessibilityAction(AccessibleElement element, in SemanticActionRequest request)
    {
        ArgumentNullException.ThrowIfNull(element);
        return Semantics is { IsActive: true } tree && tree.Perform(element.Id, request);
    }

    /// <summary>An assistive technology began to read the window, or has gone.</summary>
    internal void OnAssistiveTechnologyChanged(bool attached) => _extensions?.Control?.OnAssistiveTechnologyChanged(attached);

    /// <summary>The tree needs a frame to send its changes in.</summary>
    internal void RequestSemanticsFrame() => RequestFrame();

    /// <summary>After <see cref="Attach"/>: connects a top-level window to assistive technologies, if the application keeps accessibility.</summary>
    private void ConnectSemantics(IPlatformWindow window)
    {
        if (SemanticTree.IsSupported)
            _semantics = SemanticTree.Connect(this, window);
    }

    /// <summary>A popup of <paramref name="owner"/> was attached: it shares the owner's tree, and its node shows it.</summary>
    private void AttachPopupSemantics(WindowHost owner, PopupNode node)
    {
        if (owner.ActiveSemantics is not { } tree)
            return;
        ActiveSemantics = tree;
        tree.OnPopupChanged(node);
    }

    /// <summary>The window or popup closed.</summary>
    private void CloseSemantics()
    {
        if (PopupNode is { } popupNode && ActiveSemantics is { } shared)
            shared.OnPopupChanged(popupNode);
        ActiveSemantics = null;
        _semantics?.Dispose();
        _semantics = null;
    }
}
