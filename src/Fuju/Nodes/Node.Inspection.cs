namespace Fuju;

// What tests and tools read about a node beyond its properties: its interaction state and its test
// identifier. Fuju.Testing finds and checks nodes through these; nothing in the framework depends on them.
public abstract partial class Node
{
    /// <summary>Whether the pointer is over the node or one of its descendants.</summary>
    /// <remarks>Tracked only for nodes that react to the pointer (clickable nodes, nodes with a <c>Hover</c> style).</remarks>
    public bool IsHovered => _extras?.Interaction is { IsHovered: true };

    /// <summary>
    /// Whether the node is pressed: by the primary pointer button, while the pointer stays over it, or by
    /// <c>Space</c> or <c>Enter</c> held while it has focus.
    /// </summary>
    public bool IsPressed => _extras?.Interaction is { } interaction && (interaction.IsPressed || interaction.IsKeyPressed);

    /// <summary>
    /// Whether the node has focus that arrived by keyboard, which is when it shows its <c>FocusVisible</c> style.
    /// </summary>
    public bool IsFocusVisible => _extras?.Interaction is { IsFocusVisible: true };

    /// <summary>
    /// The identifier tests find the node by, set with the <c>TestId</c> modifier; <see langword="null"/> if none.
    /// Not shown to users; the accessibility tree gives it to the system as the element's automation identifier
    /// (UI Automation's <c>AutomationId</c>, <c>accessibilityIdentifier</c> on macOS, the AT-SPI accessible id on Linux).
    /// A control that is no element itself gives it to the element that stands for it (see <see cref="SemanticStandIn"/>).
    /// </summary>
    public string? TestIdentifier
    {
        get => _extras?.TestIdentifier;
        set
        {
            if (value == _extras?.TestIdentifier)
                return;
            Extras.TestIdentifier = value;
            if (_host?.ActiveSemantics is { } tree)
            {
                tree.OnPropertiesChangedIfElement(this);
                tree.OnPropertiesChangedIfElement(SemanticStandIn);
            }
        }
    }
}
