using Fuju;
using Fuju.Platform;
using static Fuju.UI;

namespace Publishing;

// The two ways to make a cursor follow state. Both work; they differ only in what a Native AOT build carries.

public sealed partial class Handle : Component
{
    [State] public partial bool Dragging { get; set; }

    protected override Node Build() =>
        // snippet: cursor-enum
        Text("Drag me").Cursor(() => Dragging ? CursorShape.Grabbing : CursorShape.Grab)   // a Func<CursorShape>
        // endsnippet: cursor-enum
        .TestId("enum");
}

public sealed partial class CheapHandle : Component
{
    [State] public partial bool Dragging { get; set; }

    protected override Node Build() =>
        // snippet: cursor-condition
        Text("Drag me").Cursor(() => Dragging, CursorShape.Grabbing, CursorShape.Grab)     // a Func<bool>
        // endsnippet: cursor-condition
        .TestId("condition");
}

public sealed partial class Toolbar : Component
{
    [State] public partial bool Compact { get; set; }

    protected override Node Build() =>
        // snippet: align-condition
        Column(Text("A"), Text("B")).AlignItems(() => Compact, Align.Start, Align.Stretch)   // a Func<bool>
        // endsnippet: align-condition
        .TestId("align");
}
