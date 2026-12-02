using Fuju;
using static Fuju.UI;

namespace ControlsTextInput;

// snippet: document
public sealed class Editor : Component
{
    public TextDocument Notes { get; } = new("Title\nFirst line\nSecond line");
    public int ChangedLine { get; private set; } = -1;

    protected override Node Build()
    {
        Notes.TextChanged += change => ChangedLine = change.FirstLine;
        return Column(
            TextArea(Notes).Height(400),
            Text(() => $"{Notes.LineCount} lines").TestId("lines")
        ).Gap(8);
    }
}
// endsnippet: document
