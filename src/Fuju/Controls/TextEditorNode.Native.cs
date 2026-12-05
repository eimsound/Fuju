using Fuju.Editing;
using Fuju.Graphics;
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

    /// <summary>Whether this editor is backed by a platform native text field instead of Fuju's drawn viewport.</summary>
    internal bool IsNativeTextField => _nativeField is not null;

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
        if (_editor.IsComposing)
            return true;
        if (!EditingKeyBindings.For(host.Input.PrimaryModifier).TryMatch(keyEvent, out EditBinding binding))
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
        if (_nativeField is not null || _nativeFieldChecked || !IsMounted || Host is not { UsesPaintSink: true, PlatformWindow: { } window })
            return;
        _nativeFieldChecked = true;
        if (window is not IPlatformNativeTextFields provider)
            return;
        if (provider.CreateTextField(_nativeClient ??= new NativeClient(this)) is not { } field)
            return;

        _nativeField = field;
        _viewport.IsVisible = false;
        ClearChunksForNativeMode();
        _blinker.Stop();
        PushNativeTextAndSelection();
        if (IsFocused)
            field.SetFocused(true);
    }

    private void DisposeNativeTextField()
    {
        if (_nativeField is { } field)
        {
            _nativeField = null;
            _hasNativeState = false;
            _viewport.IsVisible = true;
            field.Dispose();
        }

        _nativeFieldChecked = false;
    }

    private void ClearChunksForNativeMode()
    {
        for (int i = 0; i < _chunks.Count; i++)
            _viewport.Remove(_chunks[i]);
        _chunks.Clear();
    }

    private void PushNativeTextAndSelection()
    {
        if (_nativeField is not { } field)
            return;
        field.SetText(_editor.Text);
        field.SetSelection(_editor.Anchor, _editor.Caret);
    }

    private void SyncNativeState(IPlatformNativeTextField field)
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        Theme theme = environment.Theme;
        if (!_fontResolved && Host is { } host)
        {
            _textSystem = host.TextSystem;
            (_font, _size, _lineHeight) = TextFonts.Resolve(this, _textSystem);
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
            Foreground = foreground,
            SelectionBackground = selectionBackground,
            CaretColor = foreground,
            Alignment = TextAlignment.Start,
        };
        if (!_hasNativeState || state != _lastNativeState)
        {
            _hasNativeState = true;
            _lastNativeState = state;
            field.Update(in state);
        }
    }

    private void OnNativeTextReplaced(int start, int length, ReadOnlySpan<char> text)
    {
        if (!IsMounted || _nativeField is null)
            return;
        if (!IsEffectivelyEnabled || _editor.IsReadOnly)
        {
            PushNativeTextAndSelection();
            return;
        }

        int beforeLength = _editor.Document.Length;
        int clampedStart = Math.Clamp(start, 0, beforeLength);
        int clampedLength = Math.Clamp(length, 0, beforeLength - clampedStart);
        int expectedLength = beforeLength - clampedLength + text.Length;
        bool hasSingleLineBreak = !_editor.IsMultiline && text.IndexOfAny('\r', '\n') >= 0;

        _fromNativeEdit = true;
        _nativeCorrected = false;
        try
        {
            PrepareForInput();
            bool changed = _editor.ReplaceFromInputMethod(clampedStart, clampedStart + clampedLength, text);
            if (_nativeCorrected ||
                hasSingleLineBreak ||
                _editor.Document.Length != expectedLength ||
                (!changed && (clampedLength > 0 || !text.IsEmpty)))
            {
                PushNativeTextAndSelection();
            }
        }
        finally
        {
            _fromNativeEdit = false;
            _nativeCorrected = false;
        }
    }

    private void OnNativeSelectionChanged(int anchor, int caret)
    {
        if (!IsMounted || _nativeField is null)
            return;
        _fromNativeSelection = true;
        try
        {
            PrepareForInput();
            _editor.SelectFromInputMethod(anchor, caret);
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
    private sealed class NativeClient(TextEditorNode owner) : INativeTextFieldClient
    {
        public void OnTextReplaced(int start, int length, ReadOnlySpan<char> text) => owner.OnNativeTextReplaced(start, length, text);

        public void OnSelectionChanged(int anchor, int caret) => owner.OnNativeSelectionChanged(anchor, caret);

        public void OnFocusChanged(bool focused) => owner.OnNativeFocusChanged(focused);
    }
}
