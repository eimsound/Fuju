namespace Fuju.Accessibility;

/// <summary>
/// What a message that goes away by itself shows, for <see cref="AppWindow.RecommendedTimeout"/>: a user who needs
/// longer to read or to act asks the system for it, and a message with controls may need longer than one of text.
/// </summary>
[Flags]
public enum TimeoutContent : byte
{
    /// <summary>Nothing in particular.</summary>
    None = 0,

    /// <summary>Icons or images.</summary>
    Icons = 1,

    /// <summary>Text to read.</summary>
    Text = 2,

    /// <summary>Controls to act on, such as a snack bar's action.</summary>
    Controls = 4,
}
