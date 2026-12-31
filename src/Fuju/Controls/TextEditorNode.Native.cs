using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

public sealed partial class TextEditorNode
{
    private IPlatformNativeTextField? _nativeField;
    private NativeClient? _nativeClient;
    private bool _nativeFieldChecked;
    private bool _hasNativeState;
    private NativeTextFieldState _lastNativeState;
    private Rect _nativeViewportRect;
    private float _resolvedLineHeight;
    private bool _fromNativeEdit;
    private bool _nativeCorrected;
    private bool _fromNativeSelection;
    private bool _fromNativeFocus;
    private bool _nativeComposing;
    private bool _nativePushPending; // The field's text differs from the document's while it composes: set it when it ends.
    private int _nativeShift; // While composing, the field's position of the composition less the document's.
    private int _nativeCompositionLength; // While composing, the composition's length in the field's text.
    private int _nativeCalls; // Calls into the field under way: a report within one answers the core, it is not new input.
    private bool _nativePushed; // The field was given the document's text since this was last cleared.

    /// <summary>Whether this editor is backed by a platform native text field instead of Fuju's drawn viewport.</summary>
    internal bool IsNativeTextField => _nativeField is not null;

    /// <summary>What the field reports to, for tests that deliver a report as a field across a connection does.</summary>
    internal INativeTextFieldClient? NativeFieldClient => _nativeClient;

    /// <summary>
    /// Whether a key press that reached this native-backed field unhandled is one its native control acts on, which the
    /// core then leaves to it instead of passing it on up the tree (a scroller's arrow keys): the keys of the field's
    /// editing key bindings, except those a drawn field would pass on too (<c>Enter</c> in a single-line field, undo
    /// and <c>Enter</c> in a read-only one, copy with nothing selected), and every key while the input method composes.
    /// </summary>
    internal bool LeavesKeyToNativeField(in KeyEvent keyEvent)
    {
        if (_nativeField is null || Host is not { } host)
            return false;
        if (_nativeComposing || _editor.IsComposing)
            return true;
        if (!TextKeyBindings.For(host.EditingConvention).TryMatch(keyEvent, out TextKeyBinding binding))
            return false;
        return binding.Command switch
        {
            TextCommand.InsertLineBreak when !_editor.IsMultiline => false,
            TextCommand.Undo or TextCommand.Redo or TextCommand.InsertLineBreak when _editor.IsReadOnly => false,
            TextCommand.Copy when !_editor.HasSelection && !_editor.IsPassword => false,
            _ => true,
        };
    }

    private void EnsureNativeTextField()
    {
        if (_nativeField is not null || _nativeFieldChecked || !IsMounted || Host is not { PaintContext.PlacesTextFields: true, PlatformWindow: { } window })
            return;
        _nativeFieldChecked = true;
        // Even an empty inline document needs the drawn editor. Changing editors at the
        // first token would hand the composition and the selection to a different owner.
        if (Document.Inlines is not null || window is not IPlatformNativeTextFields provider)
            return;
        // A client for each field, so that a report from a field that has gone is known.
        var client = new NativeClient(this);
        if (provider.CreateTextField(client) is not { } field)
            return;

        _nativeClient = client;
        _nativeField = field;
        _view.IsVisible = false;
        ClearChunksForNativeMode();
        _blinker.Stop();
        PushNativeTextAndSelection();
        if (IsFocused)
            SetNativeFocused(field, true);
    }

    private void DisposeNativeTextField()
    {
        if (_nativeField is { } field)
        {
            bool composing = _nativeComposing;
            _nativeField = null;
            _nativeClient = null;
            _hasNativeState = false;
            _nativeComposing = false;
            _nativePushPending = false;
            _nativeShift = 0;
            _nativeCompositionLength = 0;
            _editor.EndComposition(); // A composition the field had not finished is given up.
            _view.IsVisible = true;
            field.Dispose();
            if (composing && Host is { IsClosed: false } host)
                host.ObserveComposition(started: false);
        }

        _nativeFieldChecked = false;
    }

    private void ClearChunksForNativeMode()
    {
        for (int i = 0; i < _chunks.Count; i++)
            _viewport.Remove(_chunks[i]);
        _chunks.Clear();
    }

    /// <summary>
    /// Gives the field the document's text and selection. Setting its text ends what its input method composed
    /// (<see cref="IPlatformNativeTextField.SetText"/>), whether or not the platform reports the end.
    /// </summary>
    private void PushNativeTextAndSelection()
    {
        if (_nativeField is not { } field)
            return;
        bool composing = _nativeComposing;
        _nativeComposing = false;
        _nativePushPending = false;
        _nativeShift = 0;
        _nativeCompositionLength = 0;
        _nativePushed = true;
        _nativeCalls++;
        try
        {
            field.SetText(_editor.Text);
            field.SetSelection(_editor.Anchor, _editor.Caret);
        }
        finally
        {
            _nativeCalls--;
            if (composing)
                Host?.ObserveComposition(started: false);
        }
    }

    /// <summary>Gives the field the document's selection.</summary>
    private void PushNativeSelection(IPlatformNativeTextField field)
    {
        _nativeCalls++;
        try
        {
            field.SetSelection(_editor.Anchor, _editor.Caret);
        }
        finally
        {
            _nativeCalls--;
        }
    }

    /// <summary>Gives the field the keyboard focus or takes it away; a commit it reports within the call answers the core.</summary>
    private void SetNativeFocused(IPlatformNativeTextField field, bool focused)
    {
        _nativeCalls++;
        try
        {
            field.SetFocused(focused);
        }
        finally
        {
            _nativeCalls--;
        }
    }

    /// <summary>
    /// Handles a report from the field as an event of the window (<see cref="WindowHost.Handle"/>): work the application
    /// left pending runs first, so that the report applies to the bound values as the application last set them (the
    /// text, read-only, enabled, the length limit), or finds the field removed. Not within a call of the core into the
    /// field, which a report then answers.
    /// </summary>
    /// <param name="host">The editor's window.</param>
    /// <param name="replaced">
    /// The text the field held when the report was made, if the pending work gave the field another: the report's
    /// positions are in it.
    /// </param>
    /// <param name="wasComposing">Whether the field was composing when the report was made.</param>
    private WindowHost.HandlingScope EnterNativeReport(WindowHost host, out string? replaced, out bool wasComposing)
    {
        replaced = null;
        wasComposing = _nativeComposing;
        if (_nativeCalls > 0)
            return new WindowHost.HandlingScope(host);
        if (!Reactive.HasPendingWork)
            return host.Handle();
        string before = _editor.Text;
        _nativePushed = false;
        WindowHost.HandlingScope scope = host.Handle();
        if (_nativePushed)
            replaced = before;
        return scope;
    }

    private void SyncNativeState(IPlatformNativeTextField field)
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        Theme theme = environment.Theme;
        if (!_fontResolved && Host is { } host)
        {
            _textSystem = host.TextSystem;
            ApplyFont(TextFonts.Resolve(this, _textSystem));
            _language = TextFonts.Language(this);
            _fontResolved = true;
        }

        Color foreground = environment.HasForeground ? environment.Foreground : theme.Get(ThemeColors.Foreground);
        Color selectionBackground = theme.Get(ThemeColors.SelectionBackground);
        float lineHeight = _resolvedLineHeight > 0
            ? _resolvedLineHeight
            : (!float.IsNaN(_lineHeight) && _lineHeight > 0 ? _lineHeight : _size * 1.33f);
        var state = new NativeTextFieldState
        {
            Purpose = _editor.IsPassword && _editor.RevealsPassword ? TextInputPurpose.Text : _purpose,
            IsMultiline = _editor.IsMultiline,
            WrapsLines = _wraps,
            IsReadOnly = _editor.IsReadOnly,
            IsEnabled = IsEffectivelyEnabled,
            IsRightToLeft = IsRightToLeft,
            LengthLimit = LengthLimit,
            Font = _font,
            FontSize = _size,
            LineHeight = lineHeight,
            Features = _features,
            LetterSpacing = _letterSpacing,
            Foreground = foreground,
            SelectionBackground = selectionBackground,
            CaretColor = CaretColorIn(theme, foreground),
            Alignment = LineAlignment,
            ReportsPaste = PasteRouting.Installed?.Hears(this) == true,
        };
        if (!_hasNativeState || state != _lastNativeState)
        {
            _hasNativeState = true;
            _lastNativeState = state;
            _nativeCalls++;
            try
            {
                field.Update(in state);
            }
            finally
            {
                _nativeCalls--;
            }
        }
    }

    /// <summary>
    /// Whether an edit the field reports is text input, which the window's observers hear of. An answer to one of the
    /// core's calls is not, nor is a change of what the input method composes, which is entered once committed. Nor is a
    /// replacement by the same text: a field may report so, later, the commit the core made when it took the focus
    /// (<see cref="IPlatformNativeTextField.SetFocused"/>).
    /// </summary>
    private bool IsNativeTextInput(int start, int length, ReadOnlySpan<char> text, string? replaced, bool wasComposing)
    {
        if (_nativeCalls > 0 || _nativeComposing)
            return false;
        if (replaced is not null)
            return !wasComposing;
        return length != text.Length || !text.SequenceEqual(_editor.Document.GetText(start, start + length));
    }

    /// <summary>
    /// The user edited the field's text. A report made against text the field no longer holds (<paramref name="replaced"/>,
    /// the application set another before it arrived) is read in the text the field was given: an edit is applied to it
    /// and the field gets the result, and a change the input method composed is given up, as setting the text ended the
    /// composition.
    /// </summary>
    /// <returns>Whether the edit was applied, rather than given up (<see cref="INativeTextFieldClient.OnTextReplaced"/>).</returns>
    private bool OnNativeTextReplaced(int start, int length, ReadOnlySpan<char> text, string? replaced, bool wasComposing)
    {
        if (!IsMounted || _nativeField is null)
            return false;
        if (replaced is not null)
        {
            if (wasComposing)
                return false;
            string current = _editor.Text;
            int end = MapThroughRewrite(replaced, current, Math.Clamp(start + Math.Max(0, length), 0, replaced.Length));
            start = MapThroughRewrite(replaced, current, Math.Clamp(start, 0, replaced.Length));
            length = Math.Max(0, end - start);
        }

        if (!IsEffectivelyEnabled || _editor.IsReadOnly)
        {
            // Reverted, which ends the field's composition: what the editor composed before it turned read-only or
            // disabled is given up with it. Giving it up changes the text without pushing it, so the field is set once.
            _fromNativeEdit = true;
            try
            {
                _editor.EndComposition();
            }
            finally
            {
                _fromNativeEdit = false;
            }

            PushNativeTextAndSelection();
            return false;
        }

        if (_nativeComposing)
        {
            ComposeFromNative(start, length, text);
            return true;
        }

        int beforeLength = _editor.Document.Length;
        int clampedStart = Math.Clamp(start, 0, beforeLength);
        int clampedLength = Math.Clamp(length, 0, beforeLength - clampedStart);
        int expectedLength = beforeLength - clampedLength + text.Length;

        // A range outside the document was reported against text the field held before it was given the document's (a
        // platform that runs the pending work itself before reporting): the field gets the result.
        bool outside = clampedStart != start || clampedLength != length;
        bool hasSingleLineBreak = !_editor.IsMultiline && text.IndexOfAny('\r', '\n') >= 0;

        string removed = _editor.Document.GetText(clampedStart, clampedStart + clampedLength);

        _fromNativeEdit = true;
        _nativeCorrected = false;
        try
        {
            PrepareForInput();
            _editor.Rewrote = false;
            bool changed = _editor.ReplaceFromInputMethod(clampedStart, clampedStart + clampedLength, text);

            // The selection the editor holds is the one the application's text came with, moved by the edit. The user's
            // caret is after what they typed, and the field's own report of it was made against the text it no longer
            // holds, so it is given up: the caret is put there.
            if (replaced is not null)
            {
                int after = Math.Clamp(clampedStart + text.Length, 0, _editor.Document.Length);
                _editor.SelectFromInputMethod(after, after);
            }

            if (replaced is not null ||
                outside ||
                _nativeCorrected ||
                _editor.Rewrote ||
                hasSingleLineBreak ||
                _editor.Document.Length != expectedLength ||
                (!changed && (clampedLength > 0 || !text.IsEmpty)))
            {
                PushNativeTextAndSelection();
            }

            // Given up: the text is what it was where the edit was made, though the edit was to change it.
            return text.SequenceEqual(removed) ||
                (changed && !(_editor.Document.Length == beforeLength &&
                              string.Equals(_editor.Document.GetText(clampedStart, clampedStart + clampedLength), removed, StringComparison.Ordinal)));
        }
        finally
        {
            _fromNativeEdit = false;
            _nativeCorrected = false;
        }
    }

    /// <summary>
    /// The input method changed the text it is composing: the editor's composition follows it, shown and laid out but
    /// outside the undo history, the bindings and the change callback until it is committed.
    /// </summary>
    private void ComposeFromNative(int start, int length, ReadOnlySpan<char> text)
    {
        _fromNativeEdit = true;
        try
        {
            PrepareForInput();
            int nativeStart = start;
            int documentLength = _editor.Document.Length;

            // The field's composition is as long as what it sent, which the editor may have filtered (a single-line field
            // drops line breaks): positions inside it and after it are read in the editor's.
            int fieldStart = start - _nativeShift, fieldEnd = fieldStart + Math.Max(0, length);
            int changedInComposition = 0;
            if (_editor.IsComposing)
            {
                int compositionStart = _editor.CompositionStart;
                int fieldCompositionEnd = compositionStart + _nativeCompositionLength;
                changedInComposition = Math.Max(0, Math.Min(fieldEnd, fieldCompositionEnd) - Math.Max(fieldStart, compositionStart));
                fieldStart = FromFieldComposition(fieldStart);
                fieldEnd = FromFieldComposition(fieldEnd);
            }

            start = Math.Clamp(fieldStart, 0, documentLength);
            int end = Math.Clamp(fieldEnd, start, documentLength);
            if (_editor.IsComposing &&
                (start < _editor.CompositionStart || end > _editor.CompositionStart + _editor.CompositionLength))
            {
                // A change outside the composition: what was composed is committed, and a new composition starts here.
                string before = _editor.Text;
                if (CommitNativeComposition())
                {
                    // The field composes on, over its own text: it is given the document's when the composition ends, and
                    // until then its positions are read in the document as the rewrite moved them.
                    _nativePushPending = true;
                    string after = _editor.Text;
                    // Inside what was rewritten a position keeps its offset, which may fall inside a character the rewrite
                    // made: the range is kept to whole characters, never taking more than the offsets name.
                    int mappedStart = MapThroughRewrite(before, after, start);
                    int startBefore = TextBoundaries.SnapToGrapheme(_editor.Document, _editor.Breaker, mappedStart);
                    mappedStart = startBefore < mappedStart ? TextBoundaries.NextGrapheme(_editor.Document, _editor.Breaker, startBefore) : startBefore;
                    int mappedEnd = TextBoundaries.SnapToGrapheme(_editor.Document, _editor.Breaker, MapThroughRewrite(before, after, end));
                    end = Math.Max(mappedStart, mappedEnd);
                    start = mappedStart;
                }

                documentLength = _editor.Document.Length;
                start = Math.Min(start, documentLength);
                end = Math.Clamp(end, start, documentLength);
                changedInComposition = 0;
            }

            if (!_editor.IsComposing)
            {
                // The composition replaces what the input method's first change replaces.
                _editor.SelectFromInputMethod(start, end);
                _editor.StartComposition();
                end = start;
                _nativeShift = _nativePushPending ? nativeStart - start : 0;
                _nativeCompositionLength = 0;
                changedInComposition = 0;
            }

            int composedStart = _editor.CompositionStart;
            string composed = _editor.Document.GetText(composedStart, composedStart + _editor.CompositionLength);
            int from = start - composedStart, to = end - composedStart;
            string next = string.Concat(composed.AsSpan(0, from), text, composed.AsSpan(to));
            _editor.UpdateComposition(next, from + text.Length, 0);
            _nativeCompositionLength += text.Length - changedInComposition;
            if (_editor.CompositionLength != _nativeCompositionLength ||
                !_editor.Document.GetText(composedStart, composedStart + _editor.CompositionLength).Equals(next, StringComparison.Ordinal))
                _nativePushPending = true; // The editor filtered what was composed: the field is corrected when it ends.
        }
        finally
        {
            _fromNativeEdit = false;
        }
    }

    /// <summary>
    /// Where a position the field reports (in its text, less <see cref="_nativeShift"/>) is in the document while the
    /// editor composes: before the composition it is the same; inside the field's composition it keeps its offset, up to
    /// the end of the editor's; after it, it moves by the difference of their lengths.
    /// </summary>
    private int FromFieldComposition(int position)
    {
        int start = _editor.CompositionStart;
        if (position <= start)
            return position;
        int fieldEnd = start + _nativeCompositionLength;
        return position >= fieldEnd
            ? position - (_nativeCompositionLength - _editor.CompositionLength)
            : Math.Min(position, start + _editor.CompositionLength);
    }

    /// <summary>
    /// The field's composition is over, ended by its input method or by the core, which took the field's focus: what was
    /// composed is committed, and the window's observers hear of the end.
    /// </summary>
    private void EndNativeCompositionHere()
    {
        if (!_nativeComposing)
            return;
        _nativeComposing = false;
        WindowHost? host = Host;
        try
        {
            EndNativeComposition();
        }
        finally
        {
            host?.ObserveComposition(started: false);
        }
    }

    /// <summary>
    /// The input method committed what it composed (or gave it up): one edit, one undo step, one change. The field gets
    /// the document's text and selection if committing, this time or earlier in its composition, made them differ.
    /// </summary>
    private void EndNativeComposition()
    {
        bool push = _nativePushPending;
        _nativePushPending = false;
        _nativeShift = 0;
        _nativeCompositionLength = 0;
        if (_editor.IsComposing)
        {
            _fromNativeEdit = true;
            try
            {
                push |= CommitNativeComposition();
            }
            finally
            {
                _fromNativeEdit = false;
            }
        }

        if (push)
            PushNativeTextAndSelection();
    }

    /// <summary>
    /// Commits the editor's composition as one edit and one undo step; whether the field's text now differs from the
    /// document, because the length limit, the input transformation or the binding changed what was committed.
    /// </summary>
    private bool CommitNativeComposition()
    {
        // What was composed is text input now that it is entered, and so is nothing in the place of a selection. A
        // composition given up edits nothing.
        if (_editor.CompositionLength > 0 || _editor.Document.ReplacedLength > 0)
        {
            Host?.ObserveText();
            if (!_editor.IsComposing)
                return false; // An observer closed the window: the composition went with the field.
        }

        _nativeCorrected = false;
        try
        {
            int compositionStart = _editor.CompositionStart;
            string composed = _editor.Document.GetText(compositionStart, compositionStart + _editor.CompositionLength);
            int lengthBefore = _editor.Document.Length;
            _editor.Rewrote = false;
            _editor.Insert(composed, EditKind.Other);
            return _nativeCorrected || _editor.Rewrote || _editor.Document.Length != lengthBefore;
        }
        finally
        {
            _nativeCorrected = false;
        }
    }

    /// <summary>
    /// Where a position in <paramref name="before"/> is in <paramref name="after"/>, the text a rewrite left: it keeps its
    /// place in the part both start with and its distance from the end in the part both end with, and a position in
    /// what was rewritten keeps its offset, up to the end of what replaced it (a text upper-cased keeps every position).
    /// </summary>
    private static int MapThroughRewrite(string before, string after, int position)
    {
        int prefix = before.AsSpan().CommonPrefixLength(after);
        if (position <= prefix)
            return position;
        int suffix = 0;
        int limit = Math.Min(before.Length, after.Length) - prefix;
        while (suffix < limit && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix])
            suffix++;
        int fromEnd = before.Length - position;
        return fromEnd <= suffix ? after.Length - fromEnd : Math.Min(position, after.Length - suffix);
    }

    private void OnNativeCompositionChanged(bool composing)
    {
        if (!IsMounted || _nativeField is null || composing == _nativeComposing)
            return;
        if (!composing)
        {
            EndNativeCompositionHere();
            return;
        }

        _nativeComposing = true;
        Host?.ObserveComposition(started: true);
    }

    /// <summary>The user selected in the field; whether the editor's selection follows.</summary>
    private bool OnNativeSelectionChanged(int anchor, int caret)
    {
        if (!IsMounted || _nativeField is null || _nativeComposing)
            return false;
        _fromNativeSelection = true;
        try
        {
            PrepareForInput();
            _editor.SelectFromInputMethod(anchor, caret);
            return true;
        }
        finally
        {
            _fromNativeSelection = false;
        }
    }

    private void OnNativeFocusChanged(bool focused)
    {
        if (!IsMounted || _nativeField is null)
            return;
        _fromNativeFocus = true;
        try
        {
            if (focused)
            {
                if (!IsFocused)
                    Focus();
            }
            else if (IsFocused && Host is { IsFocused: true } host)
            {
                // A blur while the window is inactive came with the window's loss of focus: the field keeps the focus,
                // as a drawn one does, and has it again when the window is activated.
                host.Input.ClearFocus();
            }
        }
        finally
        {
            _fromNativeFocus = false;
        }
    }

    /// <summary>
    /// What the platform's field reports to: a separate object, so that the control's own type does not carry the
    /// client interface.
    /// </summary>
    /// <remarks>
    /// A report is handled as an event of the window (<see cref="EnterNativeReport"/>). One made against text the field
    /// no longer holds moves no selection and starts no composition: the field was given the document's selection with
    /// the text, and setting the text ended the composition.
    /// </remarks>
    private sealed class NativeClient(TextEditorNode owner) : INativeTextFieldClient
    {
        /// <summary>Whether this is the client of the editor's field now: not of one disposed, by the pending work too.</summary>
        private bool IsCurrent => ReferenceEquals(owner._nativeClient, this);

        public bool OnTextReplaced(int start, int length, ReadOnlySpan<char> text)
        {
            if (!IsCurrent || owner.Host is not { } host)
                return false;
            using WindowHost.HandlingScope handling = owner.EnterNativeReport(host, out string? replaced, out bool wasComposing);
            if (IsCurrent && owner.IsNativeTextInput(start, length, text, replaced, wasComposing))
                host.ObserveText();
            return IsCurrent && owner.OnNativeTextReplaced(start, length, text, replaced, wasComposing);
        }

        public bool OnSelectionChanged(int anchor, int caret)
        {
            if (!IsCurrent || owner.Host is not { } host)
                return false;
            using WindowHost.HandlingScope handling = owner.EnterNativeReport(host, out string? replaced, out _);
            return IsCurrent && replaced is null && owner.OnNativeSelectionChanged(anchor, caret);
        }

        public bool OnFocusChanged(bool focused)
        {
            if (!IsCurrent || owner.Host is not { } host)
                return false;
            using WindowHost.HandlingScope handling = owner.EnterNativeReport(host, out _, out _);
            if (IsCurrent)
                owner.OnNativeFocusChanged(focused);
            return IsCurrent && owner.IsFocused == focused;
        }

        public bool OnCompositionChanged(bool composing)
        {
            if (!IsCurrent || owner.Host is not { } host)
                return false;
            using WindowHost.HandlingScope handling = owner.EnterNativeReport(host, out string? replaced, out _);
            if (IsCurrent && !(composing && replaced is not null))
                owner.OnNativeCompositionChanged(composing);
            return IsCurrent && owner._nativeComposing == composing;
        }

        public void OnPaste()
        {
            if (!IsCurrent || owner.Host is not { } host)
                return;
            using WindowHost.HandlingScope handling = owner.EnterNativeReport(host, out _, out _);
            if (!IsCurrent || !owner.IsEffectivelyEnabled || owner._nativeComposing)
                return;
            host.ObserveCommand(TextCommand.Paste);
            owner.RequestPaste();
        }
    }
}
