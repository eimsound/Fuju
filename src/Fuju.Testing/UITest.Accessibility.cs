using Fuju.Accessibility;
using Fuju.Platform;

namespace Fuju.Testing;

// Accessibility: the window's semantic tree as assistive technologies see it, without one attached.
public sealed partial class UITest
{
    /// <summary>
    /// The window's semantic tree as a screen reader sees it, read after running until idle: roles, names, states,
    /// values and bounds. The first read builds the tree, as an assistive technology's first question does; from then
    /// on it is kept current.
    /// </summary>
    /// <example><c>Assert.AreEqual(true, ui.FindAccessible(SemanticRole.CheckBox, "Agree").Toggled);</c></example>
    /// <exception cref="UITestException">The application does not keep accessibility (<c>FujuAccessibility</c> is false).</exception>
    public AccessibleElement Accessibility
    {
        get
        {
            RunUntilIdle();
            return Host.ReadAccessibility() ?? throw new UITestException("The window has no semantic tree: the application does not keep accessibility.");
        }
    }

    /// <summary>
    /// Whether an assistive technology reads the window: what <see cref="AppWindow.HasAssistiveTechnology"/> tells the
    /// application. Setting it attaches one, or takes it away, as the system would, and runs until idle. It is
    /// <see langword="false"/> at first, and reading <see cref="Accessibility"/> does not change it.
    /// </summary>
    /// <example><c>ui.HasAssistiveTechnology = true; ui.Expect("toolbar").IsVisible();</c></example>
    /// <exception cref="UITestException">The application does not keep accessibility (<c>FujuAccessibility</c> is false).</exception>
    public bool HasAssistiveTechnology
    {
        get => Window.Accessibility is { IsDisposed: false } accessibility && accessibility.Tree.HasAssistiveTechnology;
        set
        {
            AccessibilityTree tree = Window.Accessibility?.Tree ?? throw new UITestException("The window has no semantic tree: the application does not keep accessibility.");
            if (value)
            {
                tree.AssistiveTechnologyAttached();
                tree.RequestActivation();
            }
            else
            {
                tree.Deactivate();
            }

            RunUntilIdle();
        }
    }

    /// <summary>
    /// Every message the application announced (<see cref="AppWindow.Announce"/>, <see cref="WindowHost.Announce"/>) since
    /// the window opened, in order, with its urgency. The tree (<see cref="Accessibility"/>) holds only the latest, as a
    /// <see cref="SemanticRole.Status"/> element named by it, and only once the tree has been read, as a screen reader
    /// hears only what is said while it listens.
    /// </summary>
    /// <example><c>Assert.AreEqual(new Announcement("Zoom 5", LiveRegion.Polite), ui.Announcements[^1]);</c></example>
    public IReadOnlyList<Announcement> Announcements => Window.Accessibility?.Announcements ?? [];

    /// <summary>The one accessible element with a role and, if given, a name.</summary>
    /// <exception cref="UITestException">There is no such element, or more than one.</exception>
    public AccessibleElement FindAccessible(SemanticRole role, string? name = null)
    {
        AccessibleElement? found = null;
        int count = 0;
        foreach (AccessibleElement element in Accessibility.DescendantsAndSelf())
        {
            if (element.Role == role && (name is null || element.Name == name))
            {
                found = element;
                count++;
            }
        }

#pragma warning disable FUJU0204 // The role's name in a test failure is the point; Fuju.Testing ships in test executables only.
        string description = role + (name is null ? "" : " named \"" + name + "\"");
#pragma warning restore FUJU0204
        return count switch
        {
            1 => found!,
            0 => throw new UITestException("No accessible " + description + " was found."),
            _ => throw new UITestException(count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " accessible elements " + description + " were found, not one."),
        };
    }

    /// <summary>
    /// The accessible element of a node: its own, or, for a control that is no element itself, the element of the node
    /// that stands in for it (<see cref="Node.SemanticStandIn"/>: a number box's field, an expander's header, a tab view's
    /// tab list), which carries the control's state and test identifier. <see langword="null"/> if neither is exposed.
    /// </summary>
    public AccessibleElement? AccessibleElementOf(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return ElementOf(Accessibility, node, null, out _);
    }

    /// <summary>Asks an element to perform an action as an assistive technology would, then runs until idle; whether it was handled.</summary>
    public bool PerformAccessibilityAction(AccessibleElement element, SemanticAction action) =>
        PerformAccessibilityAction(element, new SemanticActionRequest(action) { Number = double.NaN });

    /// <summary>
    /// Runs one of an element's custom actions, found by its name ("Delete"), as an assistive technology would, then runs
    /// until idle; whether it was handled.
    /// </summary>
    /// <exception cref="UITestException">The element offers no custom action by that name.</exception>
    public bool PerformAccessibilityAction(AccessibleElement element, string customAction)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(customAction);
        foreach (SemanticCustomAction action in element.CustomActions)
        {
            if (string.Equals(action.Name, customAction, StringComparison.Ordinal))
                return PerformAccessibilityAction(element, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = action.Id, Number = double.NaN });
        }

        var offered = new System.Text.StringBuilder();
        foreach (SemanticCustomAction action in element.CustomActions)
            offered.Append(offered.Length == 0 ? "" : ", ").Append('"').Append(action.Name).Append('"');
        throw new UITestException("The element offers no custom action named \"" + customAction + "\"" +
            (offered.Length == 0 ? "; it offers none." : "; it offers " + offered + "."));
    }

    /// <summary>Asks an element to perform an action with its data (a value to set, a selection), then runs until idle; whether it was handled.</summary>
    public bool PerformAccessibilityAction(AccessibleElement element, in SemanticActionRequest request)
    {
        bool handled = Host.PerformAccessibilityAction(element, request);
        RunUntilIdle();
        return handled;
    }
}
