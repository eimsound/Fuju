using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// The colours a node paints with, resolved: every theme token looked up in the theme in effect at the node, and the
/// state styles of the states it is in applied (<see cref="Node.ResolvedColors"/>).
/// </summary>
public readonly struct NodeColors : IEquatable<NodeColors>
{
    /// <summary>Creates resolved colours.</summary>
    /// <param name="Background">The background fill; transparent when the node has none.</param>
    /// <param name="Border">The border's colours; transparent when the node has none.</param>
    /// <param name="Foreground">The colour of the node's text and icons, its own or inherited.</param>
    public NodeColors(Color Background, Stroke Border, Color Foreground)
    {
        this.Background = Background;
        this.Border = Border;
        this.Foreground = Foreground;
    }

    /// <summary>The background fill; transparent when the node has none.</summary>
    public Color Background { get; init; }

    /// <summary>The border's colours (its <see cref="Stroke.Main"/> for a one-colour border); transparent when the node has none.</summary>
    public Stroke Border { get; init; }

    /// <summary>
    /// The colour of text and icons at the node: its own (<c>.Color(...)</c>) or the nearest ancestor's, else the theme's
    /// <see cref="ThemeColors.Foreground"/>. For a text node it is the colour of the text that sets none in
    /// its spans.
    /// </summary>
    public Color Foreground { get; init; }

    /// <inheritdoc/>
    public bool Equals(NodeColors other) => Background == other.Background && Border == other.Border && Foreground == other.Foreground;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NodeColors other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Background, Border, Foreground);

    /// <summary>Whether two sets of colours are equal.</summary>
    public static bool operator ==(NodeColors left, NodeColors right) => left.Equals(right);

    /// <summary>Whether two sets of colours differ.</summary>
    public static bool operator !=(NodeColors left, NodeColors right) => !left.Equals(right);
}

public abstract partial class Node
{
    /// <summary>
    /// The colours the node paints with now: background, border and foreground (text and icons), with every token
    /// resolved against the theme in effect at the node (a subtree's <c>.Theme(...)</c> included) and the state styles of
    /// the states it is in (hovered, pressed, focused, disabled) applied, as they are once any transition has finished.
    /// For tests and diagnostics: Fuju.Testing reads it to check a look without comparing pixels.
    /// </summary>
    /// <remarks>Read it after the window has run (in a test, after an action, which runs until idle); while a transition
    /// runs, what is painted is on its way to these values. Reading allocates nothing and changes nothing.</remarks>
    public NodeColors ResolvedColors
    {
        get
        {
            Theme theme = ThemeAt();
            ResolvedStyle own = PeekStyle();
            return new NodeColors(own.Background, own.Border, ResolveForeground(theme));
        }
    }

    /// <summary>The foreground in effect at the node, as painting passes it down.</summary>
    private Color ResolveForeground(Theme theme) => StatedForeground(theme) ?? theme.Get(ThemeColors.Foreground);

    /// <summary>The foreground this node or the nearest above it states, or null where none does.</summary>
    internal Color? StatedForeground(Theme theme)
    {
        for (Node? node = this; node is not null; node = node.TextParent)
        {
            if (node is TextNode text && text.OwnColorOrNull(theme) is { } own)
                return own;
            if (node.StyleDataOrNull is not null)
            {
                ResolvedStyle style = node.PeekStyle();
                if (style.HasForeground)
                    return style.Foreground;
            }
        }

        return null;
    }
}
