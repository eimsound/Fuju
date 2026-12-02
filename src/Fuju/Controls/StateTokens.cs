using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>A colour token for each of the four interaction states of one part of a control.</summary>
/// <remarks>
/// Define the four with <see cref="ColorToken.DefineAlias(ColorToken, HighContrastRole)"/> in the family's token class and
/// use them in the shared style's base and state layers. <see cref="ColorToken"/> describes how a control family is built.
/// </remarks>
public sealed class StateTokens(ColorToken rest, ColorToken hover, ColorToken pressed, ColorToken disabled)
{
    /// <summary>At rest.</summary>
    public ColorToken Rest { get; } = rest;

    /// <summary>Under the pointer.</summary>
    public ColorToken Hover { get; } = hover;

    /// <summary>Pressed.</summary>
    public ColorToken Pressed { get; } = pressed;

    /// <summary>Disabled.</summary>
    public ColorToken Disabled { get; } = disabled;
}
