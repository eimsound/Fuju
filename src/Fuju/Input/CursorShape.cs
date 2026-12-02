namespace Fuju;

/// <summary>
/// A pointer cursor the core asks a window for. The names follow the CSS <c>cursor</c> values where one
/// exists. A platform without a matching system cursor shows <see cref="Arrow"/>.
/// </summary>
public enum CursorShape : byte
{
    /// <summary>The ordinary arrow. Native push buttons use it on every desktop system.</summary>
    Arrow,

    /// <summary>A pointing hand, for links.</summary>
    PointingHand,

    /// <summary>The text I-beam, over text that can be selected or edited.</summary>
    Text,

    /// <summary>The I-beam for vertical text.</summary>
    VerticalText,

    /// <summary>A crosshair, for precise selection.</summary>
    Crosshair,

    /// <summary>An open hand: something can be grabbed and dragged.</summary>
    Grab,

    /// <summary>A closed hand: something is being dragged.</summary>
    Grabbing,

    /// <summary>The action is not allowed here.</summary>
    NotAllowed,

    /// <summary>Dropping here copies.</summary>
    Copy,

    /// <summary>Dropping here creates a link or alias.</summary>
    Link,

    /// <summary>A context menu is available.</summary>
    ContextMenu,

    /// <summary>Help is available.</summary>
    Help,

    /// <summary>The application is busy and does not accept input.</summary>
    Wait,

    /// <summary>The application is busy but still accepts input.</summary>
    Progress,

    /// <summary>Something can be moved in any direction.</summary>
    Move,

    /// <summary>An edge can be dragged left or right.</summary>
    ResizeLeftRight,

    /// <summary>An edge can be dragged up or down.</summary>
    ResizeUpDown,

    /// <summary>A corner can be dragged along the top-left to bottom-right diagonal.</summary>
    ResizeTopLeftBottomRight,

    /// <summary>A corner can be dragged along the top-right to bottom-left diagonal.</summary>
    ResizeTopRightBottomLeft,

    /// <summary>A column divider can be dragged left or right.</summary>
    ResizeColumn,

    /// <summary>A row divider can be dragged up or down.</summary>
    ResizeRow,

    /// <summary>Zooms in.</summary>
    ZoomIn,

    /// <summary>Zooms out.</summary>
    ZoomOut,

    /// <summary>No cursor is shown while the pointer is over the window.</summary>
    Hidden,
}
