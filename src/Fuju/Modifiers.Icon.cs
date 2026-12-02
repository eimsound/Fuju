using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>Sets an icon's colour, overriding the inherited foreground.</summary>
    [Modifier]
    public static IconNode Color(this IconNode node, Color color)
    {
        node.IconColor = color;
        return node;
    }

    /// <summary>Sets an icon's colour to a theme token, overriding the inherited foreground.</summary>
    [Modifier]
    public static IconNode Color(this IconNode node, ColorToken color)
    {
        node.SetColor(ColorValue.Of(color));
        return node;
    }
}
