using System.Diagnostics.CodeAnalysis;

namespace Fuju;

/// <summary>
/// What an application puts where a control shows a label, a header or a description: a text, a text that follows
/// state, or any content. As the <c>Content</c> and <c>Header</c> of WinUI's controls.
/// </summary>
/// <remarks>
/// <para>
/// <b>Giving one.</b> A <see cref="string"/> converts by itself: <c>Expander("Details", ...)</c>. A lambda or a method is
/// given through <c>UI.Slot</c>: <c>Slot(() =&gt; Words.Details)</c> for a text that follows state and the language,
/// <c>Slot(() =&gt; Row(Icon(Glyphs.Search), Text("Find")))</c> for content. (C# converts a lambda to a delegate type
/// only; a variable that already is a <c>Func&lt;string&gt;</c> or a <c>Func&lt;Node&gt;</c> converts by itself.)
/// </para>
/// <para>
/// <b>Showing one.</b> A slot is a description, not a node: a control calls <see cref="ToNode"/> each time it builds the
/// place it shows it in, so one slot can be shown many times (a menu that opens again, a row that is recycled, a label
/// that is also in an overflow menu). Content is laid out as the control's own child and inherits its foreground, text
/// style, language, direction and context.
/// </para>
/// <para>
/// <b>Name.</b> <see cref="Name"/> is the text, or for content the name given with it. Content without one is named, as
/// any content of a control is, by the text inside it; where there is no node to read (type-ahead, a system menu) it has
/// no name, so give one there.
/// </para>
/// </remarks>
public sealed class ContentSlot
{
    private readonly string? _text;
    private readonly Func<string>? _read;
    private readonly Func<Node>? _build;

    private ContentSlot(string? text, Func<string>? read, Func<Node>? build)
    {
        _text = text;
        _read = read;
        _build = build;
    }

    /// <summary>Whether it is a text, fixed or tracked, rather than content.</summary>
    public bool IsText => _build is null;

    /// <summary>
    /// The text, or the name given with the content; <see langword="null"/> for content without one. Reading it is
    /// tracked where the text is.
    /// </summary>
    public string? Name => _read is { } read ? read() : _text;

    /// <summary>The function a text or a name follows, or <see langword="null"/> for a fixed one or none.</summary>
    internal Func<string>? TrackedName => _read;

    /// <summary>
    /// Creates a node that shows it: a <see cref="TextNode"/> for a text (following it if it is tracked), or else the
    /// content, built anew.
    /// </summary>
    /// <remarks>
    /// The node and its bindings belong to the scope current at the call. Nothing the content's function reads while it
    /// builds is tracked, whoever calls: what should change inside it is bound inside it.
    /// </remarks>
    /// <param name="text">
    /// Sets what applies to a text only, such as <c>static t =&gt; t.MaxLines(1)</c>; not called for content. Set the
    /// foreground and the text style on the node around instead, so that content inherits them too.
    /// </param>
    /// <exception cref="InvalidOperationException">The content's function returned <see langword="null"/>.</exception>
    public Node ToNode(Action<TextNode>? text = null)
    {
        if (_build is { } build)
        {
            Computation? previous = Computation.Current;
            Computation.Current = null;
            try
            {
                return build() ?? throw new InvalidOperationException("A slot's content function returned null.");
            }
            finally
            {
                Computation.Current = previous;
            }
        }

        TextNode node = _read is { } read ? UI.Text(read) : UI.Text(_text!);
        text?.Invoke(node);
        return node;
    }

    /// <summary>A fixed text; <see langword="null"/> stays <see langword="null"/>, for a slot left out.</summary>
    /// <param name="text">The text.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator ContentSlot?(string? text) => text is null ? null : new(text, null, null);

    /// <summary>A text that follows a tracked function.</summary>
    /// <param name="text">The tracked text.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator ContentSlot?(Func<string>? text) => text is null ? null : new(null, text, null);

    /// <summary>Any content, without a name.</summary>
    /// <param name="content">Creates the content; called each time it is shown.</param>
    [return: NotNullIfNotNull(nameof(content))]
    public static implicit operator ContentSlot?(Func<Node>? content) => content is null ? null : new(null, null, content);

    internal static ContentSlot Named(Func<Node> content, string? name, Func<string>? readName) => new(name, readName, content);
}
