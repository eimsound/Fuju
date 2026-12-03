using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>A node that takes text and records what it is sent, standing in for a text field.</summary>
internal sealed class FakeTextField : Component, ITextInputTarget
{
    public readonly List<string> Log = [];

    public TextInputPurpose Purpose { get; set; } = TextInputPurpose.Text;

    public Rect CaretBounds { get; set; } = new(4, 2, 1, 16);

    public string Committed { get; private set; } = "";

    public string? Composition { get; private set; }

    public List<(TextCommand Command, bool ExtendSelection)> Commands { get; } = [];

    public bool OnTextCommand(TextCommand command, bool extendSelection)
    {
        Commands.Add((command, extendSelection));
        Log.Add($"cmd {command} {extendSelection}");
        return true;
    }

    public void OnTextInput(ReadOnlySpan<char> text)
    {
        Committed += text.ToString();
        Composition = Composition is null ? null : "";
        Log.Add("text " + text.ToString());
    }

    public void OnCompositionStart()
    {
        Composition = "";
        Log.Add("start");
    }

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        Composition = text.ToString();
        Log.Add("update " + Composition + " " + selectionStart.ToString(System.Globalization.CultureInfo.InvariantCulture) + "+" +
                selectionLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public void OnCompositionEnd()
    {
        Composition = null;
        Log.Add("end");
    }

    protected override Node Build() => Stack().Width(100).Height(20);
}
