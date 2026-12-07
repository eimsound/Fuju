namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Gives the node an identifier that tests find it by (Fuju.Testing: <c>ui.FindByTestId("save")</c>). It is not
    /// shown and changes neither layout nor paint. The accessibility tree gives it to the system as the element's
    /// automation identifier (UI Automation's <c>AutomationId</c>, <c>accessibilityIdentifier</c> on macOS, the AT-SPI
    /// accessible id on Linux), which the systems' UI automation tools find elements by; screen readers do not read it.
    /// On a control that is no element itself (a number box, an expander, a tab view), the element that stands for it
    /// reports it: see <see cref="Node.SemanticStandIn"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="id">The identifier; unique within the window by convention, which tests that find one node rely on.</param>
    public static T TestId<T>(this T node, string id)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(id);
        node.TestIdentifier = id;
        return node;
    }
}
