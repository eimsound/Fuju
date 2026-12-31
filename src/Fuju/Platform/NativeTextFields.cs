using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju.Platform;

/// <summary>
/// Optional on a window (<see cref="IPlatformWindow"/>) that paints into a sink: provides platform-native
/// text fields that take over editing inside <see cref="TextEditorNode"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Keyboard routing.</b> Key events on a native text field are delivered through <see cref="IWindowEvents.OnKey"/>
/// before the platform control acts on them. When the core returns <see langword="true"/> (handled), the platform
/// prevents the native control's default behaviour; otherwise the native control acts on the key.
/// </para>
/// <para>
/// The key goes first to the field's own key handlers and shortcuts, as for a drawn field. If they leave it, the core
/// returns <see langword="false"/> at once, without offering it to the nodes around the field, for every key that
/// types text and every key the field edits with: the arrows, <c>Home</c>, <c>End</c>, <c>Page Up</c> and
/// <c>Page Down</c> (alone or extending the selection), deletion, select all, cut, copy, paste, undo and redo, and
/// <c>Enter</c> in a multi-line field; and for every key while the input method composes. A container around the field
/// (a scroller's arrow and paging keys) and an application shortcut on the same key therefore do not get them, as with
/// a drawn field. The other keys go on up the tree as for a drawn field: <c>Tab</c> moves the focus, and
/// <c>Escape</c>, <c>Enter</c> in a single-line field and application shortcuts reach the nodes and forms around it.
/// So do undo, redo and <c>Enter</c> in a read-only field, and copy with nothing selected.
/// </para>
/// </remarks>
public interface IPlatformNativeTextFields
{
    /// <summary>Creates a native text field bound to <paramref name="client"/>, or returns <see langword="null"/> to keep Fuju's built-in rendering and editing.</summary>
    IPlatformNativeTextField? CreateTextField(INativeTextFieldClient client);
}

/// <summary>
/// One of the platform's own text fields, placed into the paint stream via
/// <see cref="IPaintSink.PlaceTextField"/>.
/// </summary>
public interface IPlatformNativeTextField : IDisposable
{
    /// <summary>Updates the visual presentation and editing constraints of the field; called only when a field of <paramref name="state"/> changes.</summary>
    void Update(in NativeTextFieldState state);

    /// <summary>Replaces the field's text as an application change, without reporting back through <see cref="INativeTextFieldClient.OnTextReplaced"/>.</summary>
    /// <remarks>
    /// The core calls it for a change the application makes and to correct what the user committed (see
    /// <see cref="INativeTextFieldClient.OnCompositionChanged"/>); a correction of a commit is not set while the input
    /// method composes. It ends any composition in the field: the platform drops the input method's marked text, and
    /// from this call on the core treats the field as not composing, whether or not the platform reports the end.
    /// </remarks>
    void SetText(ReadOnlySpan<char> text);

    /// <summary>Sets the selection in UTF-16 code units; equal indices place the caret.</summary>
    void SetSelection(int anchor, int caret);

    /// <summary>Gives keyboard focus to the platform field or takes it away.</summary>
    /// <remarks>
    /// The core gives the focus back when the window is activated again while the field has the core's focus. Taking the
    /// focus away ends any composition: the core commits what was composed when it calls this, whether or not the
    /// platform reports the end. A commit the control makes itself on losing the focus is reported within this call, or,
    /// if it is reported later, as a replacement of the composed range, never as an insertion of its own: by then the
    /// core has committed the composition, and an insertion would add the text a second time.
    /// </remarks>
    void SetFocused(bool focused);
}

/// <summary>Callbacks raised by an <see cref="IPlatformNativeTextField"/> to synchronize user changes back to Fuju.</summary>
/// <remarks>
/// <para>
/// A report is an event of the window, as a key is: reported between frames, it first runs the work the application
/// left pending (<see cref="Reactive.Flush"/>), so that it applies to the bound values as the application last set
/// them (the text, read-only, enabled, the length limit), or finds the field removed and is ignored. A report within
/// one of the core's calls into the field answers that call and runs nothing first. A platform may report at any time
/// between frames, and need not flush first. One that does leaves the core nothing to run, and the core no longer sees
/// that the work gave the field another text: it reads the report in that text as it stands, giving the field the
/// result only when the reported range lies outside it.
/// </para>
/// <para>
/// When the pending work sets the field's text (<see cref="IPlatformNativeTextField.SetText"/>), a report made before
/// the field had it is read in the text the field was given: an edit's positions move as the new text moved the text
/// around them, the edit is applied, and the field is given the result; a change the input method composed is given
/// up, as setting the text ended the composition; and a selection or the start of a composition is ignored, the field
/// having been given the document's selection with the text. After such an edit the field is given the caret after
/// what was typed.
/// </para>
/// <para>
/// During one report the core may set the field's text more than once: first the pending value, then the result of
/// the edit applied to it. What the field holds when the report's call returns is the answer to it; a platform whose
/// field is across a connection sends on only that last text and selection.
/// </para>
/// <para>
/// <b>The receipt.</b> Every report returns whether the core applied it or gave it up, so that a platform which keeps a
/// copy of what was typed (a field across a connection, one that shows its own undo history) knows which reports are in
/// the text it holds now and which are not. An application that changes what was typed (a length limit, a transformation, a binding
/// that rewrites) still applies the report: what became of it is the text the field was given during the call. A field
/// that needs no more than its own text ignores the result.
/// </para>
/// </remarks>
public interface INativeTextFieldClient
{
    /// <summary>Reports that the user replaced <paramref name="length"/> UTF-16 code units starting at <paramref name="start"/> with <paramref name="text"/>.</summary>
    /// <returns>
    /// <see langword="true"/> when the edit is in the text, or in what the input method composes, as reported or as the
    /// application changed it. <see langword="false"/> when it was given up and nothing of it is left: the field is
    /// read-only or disabled, the application refused it (a binding that restores the text, a full length limit), it
    /// changed a composition the application's text had ended, or the field is no longer the editor's.
    /// </returns>
    bool OnTextReplaced(int start, int length, ReadOnlySpan<char> text);

    /// <summary>Reports that the user moved the caret or selection, in UTF-16 code units.</summary>
    /// <returns>
    /// Whether it is the editor's selection now; <see langword="false"/> when it was ignored: reported while the input
    /// method composes, against text the field no longer holds, or by a field that is no longer the editor's.
    /// </returns>
    bool OnSelectionChanged(int anchor, int caret);

    /// <summary>Reports that the platform control gained or lost keyboard focus due to user action within its window.</summary>
    /// <remarks>
    /// A change that comes with the window's own activation changing need not be reported. The window's loss of focus is
    /// reported first, through <see cref="IWindowEvents.OnFocusChanged"/>; a loss reported while the window is not
    /// focused is ignored, and the field keeps the core's focus, as a drawn field does.
    /// </remarks>
    /// <returns>
    /// Whether the editor has the core's focus as reported; <see langword="false"/> when it does not (a loss that comes with
    /// the window's, a field that cannot take the focus or is no longer the editor's).
    /// </returns>
    bool OnFocusChanged(bool focused);

    /// <summary>Reports that the platform's input method started (<see langword="true"/>) or ended composing text in the field.</summary>
    /// <remarks>
    /// <para>
    /// While it composes, <see cref="OnTextReplaced"/> reports the composed text as it changes, and the core shows it
    /// (the placeholder hides, the field's size and buttons follow it) but keeps it out of the bound value, the change
    /// callback and the undo history. When composition ends, what the field then holds where the composition was is
    /// committed as one edit and one undo step; to give a composition up, report its removal before ending it. A change
    /// reported outside the composition commits what was composed and starts a new composition there.
    /// </para>
    /// <para>
    /// When the length limit or the bound value changes what a commit leaves (a binding that rejects or rewrites the
    /// input), the core gives the field the document's text and selection (<see cref="IPlatformNativeTextField.SetText"/>,
    /// <see cref="IPlatformNativeTextField.SetSelection"/>), and does so once the composition ends, never while the input
    /// method composes: a commit that comes with a change outside the composition is corrected when the new composition
    /// ends, and until then the core reads the positions the field reports in the field's own text, moved as the
    /// correction moved the text around them.
    /// </para>
    /// <para>
    /// Selection reports are ignored while the input method composes, so the platform reports the end of every
    /// composition, one ended by a loss of focus the user caused included; one ended by the core
    /// (<see cref="IPlatformNativeTextField.SetText"/>, <see cref="IPlatformNativeTextField.SetFocused"/> with
    /// <see langword="false"/>) need not be reported. A platform whose input method reports no composition need not call
    /// this: each reported change is then an edit of its own.
    /// </para>
    /// </remarks>
    /// <returns>
    /// Whether the core treats the field as composing, or not composing, as reported; <see langword="false"/> for a
    /// start it ignored: made against text the field no longer holds, or by a field that is no longer the editor's.
    /// </returns>
    bool OnCompositionChanged(bool composing);

    /// <summary>
    /// Reports a paste the user made in a field whose state asks for it (<see cref="NativeTextFieldState.ReportsPaste"/>),
    /// in place of the control's own paste, which the platform holds back. The application's paste handlers hear of it;
    /// if none takes it, the core reads <see cref="IPlatform.Clipboard"/> and gives the field the resulting text. The
    /// clipboard answers with what was pasted, where the platform has that only with the paste (a browser's event).
    /// </summary>
    void OnPaste();
}

/// <summary>Snapshot of styling and configuration properties for an <see cref="IPlatformNativeTextField"/>.</summary>
public readonly struct NativeTextFieldState : IEquatable<NativeTextFieldState>
{
    /// <summary>The semantic input purpose (including password masking state).</summary>
    public TextInputPurpose Purpose { get; init; }

    /// <summary>Whether the field accepts multiple lines.</summary>
    public bool IsMultiline { get; init; }

    /// <summary>Whether lines wrap at the viewport width.</summary>
    public bool WrapsLines { get; init; }

    /// <summary>Whether user edits are disallowed while selection and copy remain enabled.</summary>
    public bool IsReadOnly { get; init; }

    /// <summary>Whether the field is effectively enabled for interaction.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>Whether the layout direction is right-to-left.</summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>Maximum number of UTF-16 code units permitted, or <c>0</c> for unlimited.</summary>
    public int LengthLimit { get; init; }

    /// <summary>The resolved font identifier.</summary>
    public FontId Font { get; init; }

    /// <summary>The font size in logical pixels.</summary>
    public float FontSize { get; init; }

    /// <summary>The line height in logical pixels.</summary>
    public float LineHeight { get; init; }

    /// <summary>
    /// The OpenType feature settings the text is shaped with, or <see langword="null"/> for the font's defaults. A field
    /// that cannot set them shows the font's defaults.
    /// </summary>
    public FontFeatures? Features { get; init; }

    /// <summary>
    /// The space added after each character, in logical pixels; zero for none. Where it is not zero the optional
    /// ligatures are off unless <see cref="Features"/> turns them on, as in drawn text.
    /// </summary>
    public float LetterSpacing { get; init; }

    /// <summary>The resolved text foreground colour.</summary>
    public Color Foreground { get; init; }

    /// <summary>The highlight colour behind selected text.</summary>
    public Color SelectionBackground { get; init; }

    /// <summary>The caret colour.</summary>
    public Color CaretColor { get; init; }

    /// <summary>The horizontal alignment of lines within the viewport.</summary>
    public TextAlignment Alignment { get; init; }

    /// <summary>
    /// Whether the application takes pastes in the field: the platform then holds back the control's own paste and calls
    /// <see cref="INativeTextFieldClient.OnPaste"/> instead. Otherwise the control pastes by itself and reports the text.
    /// </summary>
    public bool ReportsPaste { get; init; }

    /// <inheritdoc/>
    public bool Equals(NativeTextFieldState other) =>
        Purpose == other.Purpose &&
        IsMultiline == other.IsMultiline &&
        WrapsLines == other.WrapsLines &&
        IsReadOnly == other.IsReadOnly &&
        IsEnabled == other.IsEnabled &&
        IsRightToLeft == other.IsRightToLeft &&
        LengthLimit == other.LengthLimit &&
        Font.Equals(other.Font) &&
        FontSize.Equals(other.FontSize) &&
        LineHeight.Equals(other.LineHeight) &&
        FontFeatures.Same(Features, other.Features) &&
        LetterSpacing.Equals(other.LetterSpacing) &&
        Foreground == other.Foreground &&
        SelectionBackground == other.SelectionBackground &&
        CaretColor == other.CaretColor &&
        Alignment == other.Alignment &&
        ReportsPaste == other.ReportsPaste;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NativeTextFieldState other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add((byte)Purpose);
        hash.Add(IsMultiline);
        hash.Add(WrapsLines);
        hash.Add(IsReadOnly);
        hash.Add(IsEnabled);
        hash.Add(IsRightToLeft);
        hash.Add(LengthLimit);
        hash.Add(Font);
        hash.Add(FontSize);
        hash.Add(LineHeight);
        hash.Add(LetterSpacing);
        hash.Add(Foreground);
        hash.Add(SelectionBackground);
        hash.Add(CaretColor);
        hash.Add((byte)Alignment);
        hash.Add(ReportsPaste);
        return hash.ToHashCode();
    }

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(NativeTextFieldState left, NativeTextFieldState right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(NativeTextFieldState left, NativeTextFieldState right) => !left.Equals(right);
}
