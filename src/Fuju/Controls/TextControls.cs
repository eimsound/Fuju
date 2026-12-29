using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// One paragraph (or several, at line breaks) of rich text: spans with their own weight, slant, size, colour and
    /// decorations, and links.
    /// </summary>
    /// <param name="spans">The spans, in reading order. Each belongs to this node only.</param>
    /// <example><c>Text(Span("Read "), Span("the docs").Bold(), Span(" "), Hyperlink("here", OpenDocs))</c></example>
    public static TextNode Text(params TextSpan[] spans)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var node = new TextNode();
        node.SetSpans(spans);
        return node;
    }

    /// <summary>A span of fixed text, for <see cref="Text(TextSpan[])"/>.</summary>
    public static TextSpan Span(string text) => new(text);

    /// <summary>A span whose text follows a tracked function; the node lays out again when it changes.</summary>
    public static TextSpan Span(Func<string> text)
    {
        var span = new TextSpan("");
        Binding<string>.Start(span, text, static (s, v) => ((TextSpan)s).Text = v);
        return span;
    }

    /// <summary>A hyperlink span: Fluent's hyperlink colours and states, a <c>Tab</c> stop, activated by a click, <c>Enter</c> or <c>Space</c>.</summary>
    /// <param name="text">The link text.</param>
    /// <param name="onClick">What activating it does.</param>
    public static HyperlinkSpan Hyperlink(string text, Action onClick) => new(text, onClick);

    /// <summary>A hyperlink span whose text follows a tracked function.</summary>
    public static HyperlinkSpan Hyperlink(Func<string> text, Action onClick)
    {
        var link = new HyperlinkSpan("", onClick);
        Binding<string>.Start(link, text, static (s, v) => ((TextSpan)s).Text = v);
        return link;
    }

    /// <summary>
    /// A node placed in the middle of a text, as one character: an image in a sentence, a formula. See
    /// <see cref="InlineObjectSpan"/>.
    /// </summary>
    /// <param name="node">The node; it must have no parent.</param>
    /// <param name="alternativeText">What the object is copied as and what a screen reader reads in the text.</param>
    /// <example><c>Text(Span("Press "), InlineObject(Image("save.png").Width(16).Height(16), "Save"), Span(" to keep it."))</c></example>
    public static InlineObjectSpan InlineObject(Node node, string alternativeText = "") => new(node, alternativeText);

    /// <summary>A single-line text box in Fluent's look, bound two ways to a value.</summary>
    /// <param name="text">The tracked value shown; the field shows it again whenever it changes.</param>
    /// <param name="onChanged">
    /// Called with the new text after each change the user makes. The field then reads <paramref name="text"/> again
    /// and shows what it returns, so a setter that filters or rewrites the value is what the user sees: with
    /// <c>v =&gt; Digits = OnlyDigits(v)</c> a typed letter disappears and the caret stays where it was typed. A getter
    /// that does not return what the setter stored therefore undoes every edit; a field whose text is only read
    /// (a search box feeding a debounced query, say) binds to the state the setter writes.
    /// </param>
    /// <example><c>TextField(() => Draft, v => Draft = v).Placeholder("Name")</c></example>
    /// <remarks>
    /// Its frame is WinUI's <c>TextBox</c>: <see cref="TextFieldPresenter.Field"/>, 32 px tall at the body size. It takes
    /// focus by click or <c>Tab</c> (which selects all), and edits with the platform's keys (on macOS the system's key
    /// bindings, through <c>interpretKeyEvents:</c>; on iOS and on the web on Apple systems the macOS text keys;
    /// elsewhere the Windows text box keys), the clipboard and the input method. <c>Enter</c> inserts nothing and goes on to the ancestors' handlers. Pasted line breaks become spaces.
    /// </remarks>
    public static TextEditorNode TextField(Func<string> text, Action<string> onChanged) => Bind(CreateField(multiline: false, password: false), text, onChanged);

    /// <summary>A single-line text box holding its own text, starting with <paramref name="text"/>.</summary>
    public static TextEditorNode TextField(string text = "")
    {
        TextEditorNode node = CreateField(multiline: false, password: false);
        node.Text = text;
        return node;
    }

    /// <summary>A multi-line text box that wraps its lines, bound two ways to a value. <c>Enter</c> inserts a line break.</summary>
    /// <param name="text">The tracked value shown.</param>
    /// <param name="onChanged">Called with the new text after each change the user makes; line breaks are <c>\n</c>.</param>
    public static TextEditorNode TextArea(Func<string> text, Action<string> onChanged) => Bind(CreateField(multiline: true, password: false), text, onChanged);

    /// <summary>A multi-line text box holding its own text.</summary>
    public static TextEditorNode TextArea(string text = "")
    {
        TextEditorNode node = CreateField(multiline: true, password: false);
        node.Text = text;
        return node;
    }

    /// <summary>
    /// A password box: the text is shown as bullets (U+25CF), cannot be copied or cut, is moved through as one word,
    /// and input methods are told it is a password.
    /// </summary>
    /// <param name="password">The tracked value.</param>
    /// <param name="onChanged">Called with the new password after each change the user makes.</param>
    public static TextEditorNode PasswordBox(Func<string> password, Action<string> onChanged) => Bind(CreateField(multiline: false, password: true), password, onChanged);

    /// <summary>A password box holding its own text.</summary>
    public static TextEditorNode PasswordBox(string password = "")
    {
        TextEditorNode node = CreateField(multiline: false, password: true);
        node.Text = password;
        return node;
    }

    private static TextEditorNode CreateField(bool multiline, bool password, TextDocument? document = null)
    {
        var node = new TextEditorNode(multiline, password, document);
        node.Style(node.Look.Field);
        node.MinimumHeight = node.Look.MinHeight;
        node.MinimumWidth = node.Look.MinWidth;
        return node;
    }

    private static TextEditorNode Bind(TextEditorNode node, Func<string> text, Action<string> onChanged)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(onChanged);
        Binding<string>.Start(node, text, static (n, v) => ((TextEditorNode)n).SetBoundText(v));
        node.OnChanged = onChanged;
        node.BoundText = text;
        return node;
    }
}

/// <summary>The modifiers of text nodes and text fields.</summary>
public static partial class TextModifiers
{
    /// <summary>Wraps lines between words at the node's width (<see cref="TextWrapping.Wrap"/>).</summary>
    public static TextNode Wrap(this TextNode node) => node.Wrap(TextWrapping.Wrap);

    /// <summary>Sets how lines wider than the node continue.</summary>
    [Modifier]
    public static TextNode Wrap(this TextNode node, TextWrapping wrapping)
    {
        node.Wrapping = wrapping;
        return node;
    }

    /// <summary>Sets how lines are placed across the node's width; start and end follow the node's direction.</summary>
    [Modifier]
    public static TextNode TextAlign(this TextNode node, TextAlignment alignment)
    {
        node.TextAlignment = alignment;
        return node;
    }

    /// <summary>
    /// Shows at most this many lines; text beyond them is left out and the last line ends with an ellipsis. With
    /// <c>MaxLines(1)</c> and no wrapping, a line wider than the node is cut short with an ellipsis.
    /// </summary>
    [Modifier]
    public static TextNode MaxLines(this TextNode node, int lines)
    {
        node.LineLimit = lines;
        return node;
    }

    /// <summary>
    /// Strokes the outline of the text's glyphs, over or under their fill: a halo that keeps a label legible over a map
    /// or a photograph (under), an outlined title (over). Paint only. See <see cref="Typography.TextStroke"/>; a span's
    /// own stroke (<see cref="TextSpan.Stroke"/>) takes its place in the span.
    /// </summary>
    [Modifier]
    public static TextNode TextStroke(this TextNode node, Typography.TextStroke stroke)
    {
        node.TextStroke = stroke;
        return node;
    }

    /// <summary>Strokes the outline of the text's glyphs in a colour, <paramref name="width"/> logical pixels wide, under their fill unless <paramref name="overFill"/>.</summary>
    public static TextNode TextStroke(this TextNode node, Color color, float width, bool overFill = false) =>
        node.TextStroke(new Typography.TextStroke(color, width, overFill));

    /// <summary>Sets how each paragraph's base direction is chosen.</summary>
    [Modifier]
    public static TextNode TextDirection(this TextNode node, TextDirection direction)
    {
        node.ReadingDirection = direction;
        return node;
    }

    /// <summary>
    /// Lets the user select the text and copy it: a selection area of its own text (<c>.SelectionArea()</c>). Drag,
    /// double-click for a word, triple-click for a paragraph, shift-click and <c>Shift</c> with the arrows to extend,
    /// the platform's select-all and copy keys. The node takes focus by a press and shows the text cursor. The
    /// selection uses the theme's selected-text colours.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Selectable text is not a <c>Tab</c> stop, as WinUI's <c>TextBlock</c> with <c>IsTextSelectionEnabled</c> is not:
    /// a page of selectable paragraphs would otherwise put a stop on every one. Where a keyboard user must be able to
    /// reach and copy a text (an error code, a generated key), add <c>.TabStop(true)</c>, before or after this modifier;
    /// once focused, <c>Shift</c> with the arrows selects and the copy key copies. Screen readers reach every selectable
    /// text through its text pattern regardless. Links inside it stay <c>Tab</c> stops.
    /// </para>
    /// <para>Inside a <c>.SelectionArea()</c> the text is part of that area, as all text there is, and this changes nothing.</para>
    /// </remarks>
    public static TextNode Selectable(this TextNode node)
    {
        NodeSelection marker = NodeSelection.Of(node);
        if (marker.Area is not null)
            return node;
        SelectionArea.Join(node);
        marker.Area = new SelectionArea(node, joins: true);
        marker.Area.Install();
        return node;
    }

    /// <summary>Hints which keyboard to show for a single-line text field. See <see cref="TextEditorNode.InputPurpose"/>.</summary>
    /// <example><c>TextField().InputPurpose(TextInputPurpose.Email)</c></example>
    [Modifier]
    public static TextEditorNode InputPurpose(this TextEditorNode node, TextInputPurpose purpose)
    {
        node.InputPurpose = purpose;
        return node;
    }

    /// <summary>Sets the text a field shows while it is empty.</summary>
    [Modifier]
    public static TextEditorNode Placeholder(this TextEditorNode node, string text)
    {
        node.PlaceholderText = text;
        return node;
    }

    /// <summary>
    /// Sets how opaque a field's placeholder is, from 0 to 1 (the default); a tracked lambda fades it:
    /// <c>.PlaceholderOpacity(() =&gt; fade.Value)</c>. See <see cref="TextEditorNode.PlaceholderOpacity"/>.
    /// </summary>
    [Modifier]
    public static TextEditorNode PlaceholderOpacity(this TextEditorNode node, float opacity)
    {
        node.PlaceholderOpacity = opacity;
        return node;
    }

    /// <summary>
    /// Places a field's lines at its start, centred or at its end, as the field's layout direction has them; the caret,
    /// clicks and the placeholder follow. See <see cref="TextEditorNode.TextAlignment"/>.
    /// </summary>
    [Modifier]
    public static TextEditorNode TextAlign(this TextEditorNode node, TextAlignment alignment)
    {
        node.TextAlignment = alignment;
        return node;
    }

    /// <summary>Draws a field's caret in a colour of its own instead of the text's.</summary>
    [Modifier]
    public static TextEditorNode CaretColor(this TextEditorNode node, Color color)
    {
        node.SetCaretColor(color);
        return node;
    }

    /// <summary>Draws a field's caret in a theme colour (a design's primary colour), instead of the text's.</summary>
    public static TextEditorNode CaretColor(this TextEditorNode node, ColorToken color)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetCaretColor(color);
        return node;
    }

    /// <summary>
    /// Sets how a password box masks what is typed: every character at once (the default), the last character typed
    /// shown for a moment, or as the system does. See <see cref="Fuju.PasswordMasking"/>.
    /// </summary>
    public static TextEditorNode PasswordMasking(this TextEditorNode node, PasswordMasking masking)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.PasswordMasking = masking;
        return node;
    }

    /// <summary>Makes a field read-only: its text can be selected and copied but not changed.</summary>
    [Modifier]
    public static TextEditorNode ReadOnly(this TextEditorNode node, bool readOnly)
    {
        node.IsReadOnly = readOnly;
        return node;
    }

    /// <summary>
    /// Sets whether a text area's lines wrap at its width (<see cref="TextEditorNode.WrapsLines"/>); on by default.
    /// Unwrapped, long lines run past the edge and the area scrolls sideways. A single-line field never wraps.
    /// </summary>
    [Modifier]
    public static TextEditorNode Wrap(this TextEditorNode node, bool wraps)
    {
        node.WrapsLines = wraps;
        return node;
    }

    /// <summary>
    /// Shows or hides a text field's clear button (WinUI's <c>DeleteButton</c>), which otherwise appears while the
    /// field has focus and text. Does nothing to a password box or a text area.
    /// </summary>
    [Modifier]
    public static TextEditorNode ClearButton(this TextEditorNode node, bool shown)
    {
        if (!node.IsPassword)
            node.ShowsInnerButton = shown;
        return node;
    }

    /// <summary>
    /// Shows or hides a password box's reveal button (WinUI's <c>RevealButton</c>, <c>PasswordRevealMode</c> Peek or
    /// Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
    /// </summary>
    [Modifier]
    public static TextEditorNode RevealButton(this TextEditorNode node, bool shown)
    {
        if (node.IsPassword)
            node.ShowsInnerButton = shown;
        return node;
    }

    /// <summary>
    /// Adds a button inside a single-line field's end, after its clear or reveal button, as WinUI's
    /// <c>AutoSuggestBox</c> has its query button: a search, a picker, a copy button. It is always shown, has the
    /// look of the field's own buttons (30 px wide, a 12 px glyph in <c>TextFillColorSecondary</c>, the subtle fills
    /// under the pointer and when pressed), and never takes focus, so the field keeps it; give its action a keyboard
    /// path as well (<c>Enter</c> through <c>OnKeyDown</c>, or a shortcut). Each call adds one more, outward; in
    /// right-to-left layout they are on the left.
    /// </summary>
    /// <param name="node">The field; a text area throws <see cref="InvalidOperationException"/>.</param>
    /// <param name="glyph">
    /// The icon, 12 by 12: a path (a Fluent icon, say), drawn in the button's foreground, an image or any content.
    /// <c>Slot(() =&gt; Copied ? Glyphs.Check : Glyphs.Copy)</c> follows state.
    /// </param>
    /// <param name="accessibleName">What assistive technologies read for the button.</param>
    /// <param name="onClick">What a click does.</param>
    /// <example><c>TextField(() =&gt; Query, v =&gt; Query = v).EndButton(FluentIcons.Search16Regular, "Search", Search)</c></example>
    public static TextEditorNode EndButton(this TextEditorNode node, IconSlot glyph, string accessibleName, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(glyph);
        ArgumentNullException.ThrowIfNull(accessibleName);
        ArgumentNullException.ThrowIfNull(onClick);
        node.AddEndButton(new TextFieldButton(node.Look, glyph, onClick, null).AccessibleName(accessibleName));
        return node;
    }

    /// <summary>Adds an end button whose name for assistive technologies tracks its inputs.</summary>
    public static TextEditorNode EndButton(this TextEditorNode node, IconSlot glyph, Func<string> accessibleName, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(glyph);
        ArgumentNullException.ThrowIfNull(accessibleName);
        ArgumentNullException.ThrowIfNull(onClick);
        var button = new TextFieldButton(node.Look, glyph, onClick, null);
        button.AccessibleName(accessibleName);
        node.AddEndButton(button);
        return node;
    }

    /// <summary>
    /// Calls <paramref name="handler"/> with the text after each change the user makes (not a change made by setting
    /// <see cref="TextEditorNode.Text"/>), replacing the one <c>TextField(text, onChanged)</c> was given.
    /// </summary>
    public static TextEditorNode OnTextChanged(this TextEditorNode node, Action<string> handler)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(handler);
        node.OnChanged = handler;
        return node;
    }

    /// <summary>
    /// Filters or rewrites the user's edits before they change the field's text: what is typed, pasted, deleted or
    /// accepted from an input method. See <see cref="TextInputTransformation"/>.
    /// </summary>
    /// <example><c>TextField(() =&gt; Code, v =&gt; Code = v).InputTransformation(OnlyDigits)</c></example>
    public static TextEditorNode InputTransformation(this TextEditorNode node, TextInputTransformation? transformation)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.InputTransformation = transformation;
        return node;
    }

    /// <summary>Filters or rewrites the user's edits with a function; see <see cref="TextInputTransformation"/>.</summary>
    /// <example><c>.InputTransformation(edit =&gt; { if (!edit.Text.All(char.IsAsciiDigit)) edit.Reject(); })</c></example>
    public static TextEditorNode InputTransformation(this TextEditorNode node, Action<TextFieldEdit> transform)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.InputTransformation = Fuju.TextInputTransformation.Create(transform);
        return node;
    }

    /// <summary>
    /// Changes how a single-line field shows its text without changing the text: separators, grouping, a unit. See
    /// <see cref="TextOutputTransformation"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field is a text area or a password box.</exception>
    public static TextEditorNode OutputTransformation(this TextEditorNode node, TextOutputTransformation? transformation)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.OutputTransformation = transformation;
        return node;
    }

    /// <summary>Changes how a single-line field shows its text with a function; see <see cref="TextOutputTransformation"/>.</summary>
    /// <example><c>.OutputTransformation(b =&gt; { if (b.Text.Length &gt; 2) b.Insert(2, "/"); })</c></example>
    public static TextEditorNode OutputTransformation(this TextEditorNode node, Action<TextOutputBuffer> transform)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.OutputTransformation = Fuju.TextOutputTransformation.Create(transform);
        return node;
    }

    /// <summary>Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.</summary>
    [Modifier]
    public static TextEditorNode MaxLength(this TextEditorNode node, int length)
    {
        node.LengthLimit = length;
        return node;
    }
}
