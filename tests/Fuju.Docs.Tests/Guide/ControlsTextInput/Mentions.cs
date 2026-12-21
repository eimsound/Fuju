using Fuju;
using static Fuju.UI;

namespace ControlsTextInput;

// snippet: mentions
public sealed record Person(long Id, string Name);

public sealed class Composer(Action<long> openProfile) : Component
{
    public InlineDocument Draft { get; } = new();
    public TextEditorNode Box { get; private set; } = null!;

    protected override Node Build() => Box = TextArea(Draft, item => Row(
        Name(item.Token),
        Button("×", () => item.TryRemove())
            .Enabled(() => item.CanRemove)
            .AccessibleName($"Remove {item.Token.AlternativeText}")));

    private Node Name(InlineToken token) =>
        Button(token.AlternativeText, () => openProfile(((Person)token.Value).Id));

    // The suggestion belongs to the query from '@' up to the caret.
    public bool Accept(Person person, int start, int caret, int version) =>
        Box.IsFocused && !Draft.IsComposing && Draft.Version == version &&
        Box.Selection == (caret, caret) &&
        Box.TryReplaceToken(start, caret, new InlineToken(person, "@" + person.Name));

    public TextNode Message(InlineFragment sent) => Text(sent, Name).Wrap().Selectable();
}
// endsnippet: mentions
