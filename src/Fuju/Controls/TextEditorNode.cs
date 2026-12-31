using Fuju.Animation;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// The editor behind <c>UI.TextField</c>, <c>UI.TextArea</c> and <c>UI.PasswordBox</c>.
/// It takes focus, typed text and input-method compositions, draws its text, selection, composition and a blinking
/// caret, scrolls to keep the caret in view, and handles the platform's editing keys, the pointer and the clipboard.
/// </summary>
/// <remarks>
/// <para>
/// The node is the control: its padding, background, border and state styles are the field's frame. Inside, a
/// <see cref="Scroller"/> of its own scrolls a clipping viewport, which holds the text in chunks of paragraphs, each its own node, and the caret, its own node, so that
/// a blinking caret repaints the caret alone, a keystroke repaints the chunk it changed, a moving selection repaints
/// the chunks whose selected range changed, and chunks scrolled out of view are not painted at all.
/// </para>
/// <para>
/// The caret blinks on the window's animation clock (the system's caret blink time on and off, else 500 ms each) only while it is
/// shown: the node focused in a focused window, with no selection. Each edit or caret movement shows it solid again.
/// </para>
/// </remarks>
public sealed partial class TextEditorNode : Node, ITextInputTarget, IPointerTracker
{
    /// <summary>Paragraphs per chunk node.</summary>
    internal const int ChunkSize = 64;

    private readonly TextEditor _editor;
    private readonly ViewportNode _viewport;
    private readonly CaretNode _caret;
    private readonly List<ChunkNode> _chunks = [];
    private readonly CaretBlinker _blinker;
    private string _placeholder = "";
    private float _placeholderOpacity = 1;
    private TextAlignment _alignment;
    private Color _caretColor;
    private int _caretToken; // A ColorToken's id; zero when the caret has a colour of its own or none.
    private bool _hasCaretColor;
    private byte _masking; // A PasswordMasking: FUJU0204.
    private bool _revealHeld; // The password is revealed by the reveal button being held.
    private RevealTimer? _revealTimer;
    private bool _wraps;
    private FontId _font;
    private string? _language;
    private float _size = TextNode.DefaultFontSize;
    private FontFeatures? _features;
    private float _letterSpacing;
    private TextSpacingTrim _spacingTrim;
    private float _lineHeight = float.NaN;
    private bool _fontResolved;
    private ITextSystem? _textSystem;
    private int _paintedSelectionStart;
    private int _paintedSelectionEnd;
    private int _paintedCompositionStart = -1;
    private int _paintedCompositionEnd = -1;
    private int _granularity; // 1 character, 2 word, 3 paragraph, 4 token: what a drag extends by.
    private int _dragAnchorStart;
    private int _dragAnchorEnd;
    private bool _dragging;
    private bool _pushing;
    private string? _lastPushed;
    private Action<string>? _onChanged;
    private Func<string>? _boundText;
    private TextInputPurpose _purpose;
    private Size _contentSize;
    private readonly TextFieldButton? _button;

    /// <summary>How the field looks: the design's, when the node was made.</summary>
    internal readonly TextFieldPresenter Look = AppTheme.Design.TextFields;
    private List<TextFieldButton>? _endButtons;
    private bool _innerButtonHidden;
    private bool _revealInAncestors;
    private bool _revealBoxInAncestors;
    private float _reservedEnd;
    private float _lineOffset;
    private float _lastFieldMaxWidth;

    internal TextEditorNode(bool multiline, bool password, TextDocument? document = null)
    {
        _external = document is not null;
        _editor = new TextEditor(password, document) { IsMultiline = multiline };
        _wraps = multiline;
        _purpose = password ? TextInputPurpose.Password : multiline ? TextInputPurpose.MultilineText : TextInputPurpose.Text;
        _editor.TextChanged = OnEditorTextChanged;
        if (password)
            _editor.RevealsTypedCharacter = RevealsTypedCharacter;
        _editor.SelectionChanged = OnEditorSelectionChanged;
        _editor.ParagraphsReplaced = OnParagraphsReplaced;
        _viewport = new ViewportNode();
        _caret = new CaretNode(this);
        _blinker = new CaretBlinker(_caret, () => CaretShown);
        _view = new TextScroller(this, _viewport);
        AddChild(_view);
        _viewport.Add(_caret);
        if (!multiline)
        {
            _button = password
                ? new TextFieldButton(Look, Glyphs.Reveal, null, RevealWhileHeld)
                : new TextFieldButton(Look, Glyphs.Clear, ClearText, null);
            AddChild(_button);
        }

        NodeInput input = NodeInput.Of(this);
        NodeInput.AddBehaviorKeyDown(this, OnKeyDown);
        input.FocusChanged += OnFocusChanged;
        input.WindowFocusChanged += OnWindowFocusChanged;
        input.HasCursor = true;
        input.Cursor = CursorShape.Text;
        _ownerScope = Scope.Current;
        _editMenuHandler = OnContextRequested;
        input.ContextRequested += _editMenuHandler;
        ContextRequests.Install();
    }

    /// <summary>
    /// The text, with <c>\n</c> between lines. Setting it from code replaces the text, clears the undo history and
    /// puts the caret at the end, without calling the binding's change handler; a single-line field drops the line
    /// breaks of text set this way. In an <see cref="InlineDocument"/> each token reads as U+FFFC.
    /// Use <see cref="InlineDocument.ToPlainText"/> to expand the tokens.
    /// </summary>
    /// <exception cref="InvalidOperationException">Setting text on an inline editor. Use <see cref="InlineDocument.TryReset"/>.</exception>
    public string Text
    {
        get => _editor.Text;
        set
        {
            RequirePlainText();
            SetTextFromOutside(value ?? "");
        }
    }

    /// <summary>Text shown while the field is empty.</summary>
    public string PlaceholderText
    {
        get => _placeholder;
        set
        {
            value ??= "";
            if (string.Equals(value, _placeholder, StringComparison.Ordinal))
                return;
            _placeholder = value;
            InvalidatePaint();
        }
    }

    /// <summary>
    /// How opaque the placeholder is, from 0 to 1 (the default): a design fades it in as a floating label makes room
    /// for it. Repaints only.
    /// </summary>
    public float PlaceholderOpacity
    {
        get => _placeholderOpacity;
        set
        {
            value = float.IsNaN(value) ? 1 : Math.Clamp(value, 0, 1);
            if (value == _placeholderOpacity)
                return;
            _placeholderOpacity = value;
            InvalidatePaint();
        }
    }

    /// <summary>
    /// How lines are placed across the field: at its start (the default), centred, or at its end, start and end being
    /// those of the field's layout direction. The caret, the selection, where a click lands, the input method's
    /// candidates and the placeholder follow the text. A line wider than the field scrolls as it does at the start.
    /// <see cref="TextAlignment.Justify"/> places lines as <see cref="TextAlignment.Start"/> does. A native text field
    /// is given the alignment and places the text itself.
    /// </summary>
    public TextAlignment TextAlignment
    {
        get => _alignment;
        set
        {
            if (value == _alignment)
                return;
            _alignment = value;
            InvalidateAllChunks();
            InvalidateLayout();
            InvalidatePaint(); // The placeholder, and a native field's state.
        }
    }

    /// <summary>Where lines go: <see cref="TextAlignment.Justify"/> is placed as the start is, in an editor.</summary>
    private TextAlignment LineAlignment => _alignment == TextAlignment.Justify ? TextAlignment.Start : _alignment;

    /// <summary>Draws the caret in a colour of its own, instead of the text's.</summary>
    public void SetCaretColor(Color color)
    {
        if (_hasCaretColor && _caretToken == 0 && color == _caretColor)
            return;
        _hasCaretColor = true;
        _caretColor = color;
        _caretToken = 0;
        OnCaretColorChanged();
    }

    /// <summary>Draws the caret in a theme colour, resolved in the theme the field paints with.</summary>
    public void SetCaretColor(ColorToken token)
    {
        if (!token.IsDefined)
            throw new ArgumentException("The token is not defined.", nameof(token));
        if (_hasCaretColor && _caretToken == token.Id)
            return;
        _hasCaretColor = true;
        _caretToken = token.Id;
        OnCaretColorChanged();
    }

    /// <summary>Draws the caret in the text's colour again, the default.</summary>
    public void ClearCaretColor()
    {
        if (!_hasCaretColor)
            return;
        _hasCaretColor = false;
        _caretToken = 0;
        OnCaretColorChanged();
    }

    private void OnCaretColorChanged()
    {
        _caret.InvalidateOwnPaint();
        if (_nativeField is not null)
            InvalidatePaint();
    }

    /// <summary>The caret's colour in a theme, given the text's.</summary>
    internal Color CaretColorIn(Theme theme, Color text) =>
        !_hasCaretColor ? text : _caretToken != 0 ? theme.Get(new ColorToken(_caretToken)) : _caretColor;

    /// <summary>
    /// How a password box masks what is typed: every character at once (<see cref="Fuju.PasswordMasking.All"/>, the
    /// default), the last character typed shown for a moment, or as the system does. Does nothing to another field.
    /// </summary>
    public PasswordMasking PasswordMasking
    {
        get => (PasswordMasking)_masking;
        set
        {
            if ((byte)value == _masking)
                return;
            if (value > PasswordMasking.System)
                throw new ArgumentOutOfRangeException(nameof(value));
            _masking = (byte)value;
            if (value == PasswordMasking.All)
                HideTypedCharacter();
        }
    }

    /// <summary>
    /// Whether a password box shows its whole text instead of masking it. The reveal button sets it while it is held; a
    /// design with a reveal toggle of its own sets and clears it. Setting it on another field does nothing.
    /// </summary>
    public bool IsPasswordRevealed
    {
        get => _editor.RevealsPassword;
        set
        {
            _revealHeld = false;
            Reveal(value);
        }
    }

    private bool RevealsTypedCharacter() => _nativeField is null && (PasswordMasking == PasswordMasking.RevealLastTyped ||
        (PasswordMasking == PasswordMasking.System && Host is { } host && host.SystemAppearance.ShowsTypedPasswordCharacters));

    /// <summary>Masks the character just typed again, if one is shown.</summary>
    private void HideTypedCharacter()
    {
        if (!_editor.HideTypedCharacter())
            return;
        InvalidateAllChunks();
        InvalidateLayout();
        InvalidateSemantics();
    }

    /// <summary>Masks a typed character again after a moment, on the window's delays.</summary>
    private sealed class RevealTimer(TextEditorNode owner) : IAnimator
    {
        // Source: BasicSecureTextField.kt, LAST_TYPED_CHARACTER_REVEAL_DURATION_MILLIS (1500, adopted from Android's PasswordTransformationMethod).
        private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(1500);
        private long _due;

        public void Start(WindowHost host)
        {
            _due = host.Delays.After(Duration);
            host.Delays.WakeAt(this, _due);
        }

        bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
        {
            if (now.Ticks >= _due)
                owner.HideTypedCharacter();
            else if (owner.Host is { } host)
                host.Delays.WakeAt(this, _due);
            return false;
        }
    }

    /// <summary>Whether the text can be selected and copied but not changed.</summary>
    public bool IsReadOnly
    {
        get => _editor.IsReadOnly;
        set
        {
            if (value == _editor.IsReadOnly)
                return;
            _editor.IsReadOnly = value;
            if (_inlineView is { } view)
                view.PasteGeneration++;
            _inlineView?.UpdateCanEdit();
            OnCommandsChanged();
            UpdateButton(); // The clear button has nothing to do.
            InvalidateSemantics();
            if (_nativeField is not null)
                InvalidatePaint();
        }
    }

    /// <summary>The most UTF-16 code units the text may hold; zero, the default, for no limit.</summary>
    public int LengthLimit
    {
        get => _editor.MaxLength;
        set
        {
            int limit = Math.Max(0, value);
            if (limit == _editor.MaxLength)
                return;
            _editor.MaxLength = limit;
            if (_nativeField is not null)
                InvalidatePaint();
        }
    }

    /// <summary>
    /// What filters or rewrites the user's edits before they change the text (<see cref="TextInputTransformation"/>);
    /// <see langword="null"/>, the default, for none.
    /// </summary>
    /// <exception cref="InvalidOperationException">Setting a transformation on an inline editor.</exception>
    public TextInputTransformation? InputTransformation
    {
        get => _editor.InputTransformation;
        set
        {
            if (value is not null)
                RequirePlainText();
            _editor.InputTransformation = value;
        }
    }

    /// <summary>
    /// What changes how a single-line field shows its text without changing it (<see cref="TextOutputTransformation"/>);
    /// <see langword="null"/>, the default, for none.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field is a text area, a password box or an inline editor.</exception>
    public TextOutputTransformation? OutputTransformation
    {
        get => _editor.OutputTransformation;
        set
        {
            if (ReferenceEquals(value, _editor.OutputTransformation))
                return;
            if (value is not null)
                RequirePlainText();
            _editor.OutputTransformation = value;
            OnShownTextChanged();
        }
    }

    /// <summary>
    /// Runs the <see cref="OutputTransformation"/> again: for one whose result depends on state other than the text (a
    /// date pattern that follows the language), when that state changes.
    /// </summary>
    public void InvalidateOutput()
    {
        if (!_editor.TransformsOutput)
            return;
        _editor.InvalidateOutput();
        OnShownTextChanged();
    }

    private void OnShownTextChanged()
    {
        InvalidateChunks(0, int.MaxValue);
        InvalidateLayout();
        InvalidatePaint();
        InvalidateSemantics();
    }

    /// <summary>Whether lines wrap at the field's width; only a multi-line field wraps. On by default for one.</summary>
    public bool WrapsLines
    {
        get => _wraps;
        set
        {
            if (value == _wraps)
                return;
            _wraps = value;
            _besideKept = false;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The keyboard and input method hint. A single-line text field accepts text, numbers, phone numbers, email,
    /// URLs and search queries. This does not validate or filter the text. A password box and a text area keep
    /// their respective purposes.
    /// </summary>
    public TextInputPurpose InputPurpose
    {
        get => _purpose;
        set
        {
            if (value == _purpose)
                return;
            if (IsPassword || IsMultiline || value is TextInputPurpose.Password or TextInputPurpose.MultilineText
                || value > TextInputPurpose.Search)
                throw new ArgumentOutOfRangeException(nameof(value), "The input purpose must match the kind of text field.");
            _purpose = value;
            // A native field gets its state in paint, and the focused drawn field reports its purpose after the frame.
            if (_nativeField is not null || IsFocused)
                InvalidatePaint();
        }
    }

    /// <summary>Whether the field takes several lines.</summary>
    public bool IsMultiline => _editor.IsMultiline;

    /// <summary>Whether the field masks its text.</summary>
    public bool IsPassword => _editor.IsPassword;

    /// <summary>The selection: where it started and where the caret is, in UTF-16 code units.</summary>
    public (int Anchor, int Caret) Selection => (_editor.Anchor, _editor.Caret);

    /// <summary>Selects a range; the caret goes to <paramref name="caret"/>.</summary>
    public void Select(int anchor, int caret) => _editor.Select(anchor, caret);

    /// <summary>Selects all the text.</summary>
    public void SelectAll() => _editor.SelectAll();

    /// <summary>The editing core, for tests and for the controls.</summary>
    internal TextEditor Editor => _editor;

    internal CaretNode CaretLayer => _caret;

    internal IReadOnlyList<ChunkNode> Chunks => _chunks;

    internal ViewportNode Viewport => _viewport;

    /// <summary>Whether an input method is composing text in the field: keys then belong to the input method.</summary>
    public bool IsComposing => _editor.IsComposing;

    /// <summary>Called with the text after each change made by the user (not by <see cref="Text"/>).</summary>
    internal Action<string>? OnChanged
    {
        get => _onChanged;
        set => _onChanged = value;
    }

    /// <summary>The binding's getter, read again after each push so that a setter that changes the value is shown.</summary>
    internal Func<string>? BoundText
    {
        get => _boundText;
        set => _boundText = value;
    }

    /// <summary>Whether the caret's blink sleeps until its next toggle, for tests.</summary>
    internal bool IsCaretBlinkSleeping => _blinker.IsSleeping;

    /// <summary>Whether the caret is drawn now (focused, no selection, blink phase on).</summary>
    internal bool CaretVisible => _blinker.IsOn && CaretShown;

    internal bool CaretShown =>
        _nativeField is null && Host is { IsFocused: true } && IsFocused && !_editor.HasSelection && IsEffectivelyEnabled && !_editor.IsReadOnly;

    /// <summary>
    /// Starts the blink if the caret is shown and not blinking: called when the caret paints, which a change of the
    /// window's focus causes (the field's focus style repaints the window).
    /// </summary>
    internal void EnsureBlinking()
    {
        if (CaretShown && !_blinker.IsRunning)
            _blinker.Start();
    }

    /// <summary>
    /// The text from a binding: applied unless it is what the user just typed, alone or with what the input method has
    /// composed since (the binding runs at the next frame, after a commit and the composition that followed it). It
    /// replaces the whole text.
    /// </summary>
    internal void SetBoundText(string value)
    {
        value ??= "";
        if (string.Equals(value, _lastPushed, StringComparison.Ordinal) &&
            (string.Equals(value, _editor.Text, StringComparison.Ordinal) || IsTextAroundComposition(value)))
            return;
        _lastPushed = null;
        SetTextFromOutside(value);
    }

    /// <summary>Whether <paramref name="value"/> is the text without what the input method composes now, which is in the box alone.</summary>
    private bool IsTextAroundComposition(string value) =>
        _editor.IsComposing && string.Equals(value, _editor.CommittedText, StringComparison.Ordinal);

    /// <summary>
    /// Replaces the text from code: the caret goes to the end (where typing continues), but the view stays at the top,
    /// so that a text area given a document shows its beginning.
    /// </summary>
    private void SetTextFromOutside(string value)
    {
        // Replacing the document still refreshes the viewport, selection and native field. Only a user edit
        // belongs in the change handler. A setter may itself set Text, so preserve the outer edit's guard.
        bool pushing = _pushing;
        _pushing = true;
        try
        {
            _editor.SetText(value);
        }
        finally
        {
            _pushing = pushing;
        }

        _besideKept = false;
        _revealCaret = false;
        _view.StopGlide();
        _scrollX = 0;
        _scrollY = 0;
    }

    // ---- ITextInputTarget ----

    TextInputPurpose ITextInputTarget.Purpose => _purpose;

    Rect ITextInputTarget.CaretBounds
    {
        get
        {
            Rect caret = CaretRectInView();
            Edges padding = ResolvedPadding;
            return new Rect(ViewportLeft(padding, IsRightToLeft) + caret.X, TextTop(padding) + caret.Y, Math.Max(1, caret.Width), caret.Height);
        }
    }

    void ITextInputTarget.OnTextInput(ReadOnlySpan<char> text)
    {
        if (!IsEffectivelyEnabled || _nativeField is not null)
            return;
        PrepareForInput();
        _editor.Insert(text);
    }

    void ITextInputTarget.OnCompositionStart()
    {
        if (_nativeField is not null)
            return;
        PrepareForInput();
        _editor.StartComposition();
    }

    /// <summary>
    /// Lays the text out with the window's text system if no layout pass has yet, so that input arriving before the
    /// first frame (a key, a click, a composition) finds the caret geometry it needs.
    /// </summary>
    private void PrepareForInput()
    {
        if (_textSystem is not null || Host is not { } host)
            return;
        _textSystem = host.TextSystem;
        ApplyFont(TextFonts.Resolve(this, _textSystem));
        _language = TextFonts.Language(this);
        _fontResolved = true;
        _editor.LayOut(_textSystem, new TextLayoutOptions(_font, _size)
        {
            IsRightToLeft = IsRightToLeft,
            Features = _features,
            LetterSpacing = _letterSpacing,
            SpacingTrim = _spacingTrim,
            Language = _language,
            LineHeight = _lineHeight,
            PixelScale = host.Scale,
        });
    }

    void ITextInputTarget.OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        if (_nativeField is not null)
            return;
        _editor.UpdateComposition(text, selectionStart, selectionLength);
    }

    void ITextInputTarget.OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        if (_nativeField is not null)
            return;
        _editor.UpdateComposition(text, selectionStart, selectionLength, clauses);
    }

    void ITextInputTarget.OnCompositionEnd()
    {
        if (_nativeField is not null)
            return;
        _editor.EndComposition();
    }

    // ---- The clear and reveal button ----

    /// <summary>
    /// Whether the field shows its built-in button: the clear button of a text field, the reveal button of a password
    /// box. On by default; a text area has none.
    /// </summary>
    public bool ShowsInnerButton
    {
        get => _button is not null && !_innerButtonHidden;
        set
        {
            if (_button is null || value != _innerButtonHidden)
                return;
            _innerButtonHidden = !value;
            UpdateButton();
        }
    }

    /// <summary>The number of buttons added at the field's end with <c>.EndButton(...)</c>.</summary>
    public int EndButtonCount => _endButtons?.Count ?? 0;

    /// <summary>Adds a button at the field's end, after the built-in one: always shown, never focused.</summary>
    internal void AddEndButton(TextFieldButton button)
    {
        if (_editor.IsMultiline)
            throw new InvalidOperationException("A text area has no buttons at its end; place a button beside it.");
        (_endButtons ??= []).Add(button);
        button.IsVisible = true;
        AddChild(button);
        InvalidateLayout();
    }

    /// <summary>The button added at the field's end with <c>.EndButton(...)</c> at an index, from the first added.</summary>
    public Node EndButtonAt(int index) => _endButtons![index];

    /// <summary>Shows the button while the field has focus and text, as WinUI's <c>ButtonVisible</c> state does.</summary>
    private void UpdateButton()
    {
        if (_button is null)
            return;
        bool visible = !_innerButtonHidden && IsFocused && _editor.Document.Length > 0 && IsEffectivelyEnabled && (_editor.IsPassword || !_editor.IsReadOnly);
        if (!visible && _revealHeld)
            RevealWhileHeld(false);
        _button.IsVisible = visible;
    }

    private void ClearText()
    {
        if (!_editor.IsReadOnly)
            _editor.Replace(0, _editor.Document.Length, default, EditKind.Other);
    }

    private void RevealWhileHeld(bool held)
    {
        if (!held && !_revealHeld)
            return;
        _revealHeld = held;
        Reveal(held);
    }

    private void Reveal(bool reveal)
    {
        if (!_editor.IsPassword || reveal == _editor.RevealsPassword)
            return;
        _editor.SetRevealsPassword(reveal);
        if (_nativeField is not null)
        {
            InvalidatePaint();
            return;
        }

        InvalidateAllChunks();
        InvalidateLayout();
    }

    /// <summary>The clear or reveal button, for tests.</summary>
    internal Node? Button => _button;

    // ---- Editor callbacks ----

    /// <summary>The text shown changed; the change handler hears of it if the document did.</summary>
    private void OnEditorTextChanged(bool document)
    {
        _inlineView?.Update();
        if (_editor.IsRevealingTypedCharacter && Host is { } revealHost)
            (_revealTimer ??= new RevealTimer(this)).Start(revealHost);
        HideHandles();
        InvalidateLayout();
        UpdateButton();
        _revealCaret = true;
        if (_nativeField is not null && !_fromNativeEdit && !KeepsNativeComposition())
            PushNativeTextAndSelection();
        if (document && !_pushing && _onChanged is { } changed)
        {
            string text = _editor.CommittedText;
            _lastPushed = text;
            _pushing = true;
            try
            {
                changed(text);

                // A setter that filters or rewrites the value (v => Digits = OnlyDigits(v)) may leave the state as it
                // was, so the binding never runs again; read it back now and show what it holds.
                if (_boundText is { } read && Reactive.Untracked(read) is { } bound && !string.Equals(bound, text, StringComparison.Ordinal))
                    ShowCorrectedText(text, bound);
            }
            finally
            {
                _pushing = false;
            }
        }
    }

    /// <summary>
    /// Whether the native field keeps its own text for now: the document was edited elsewhere while the field composes,
    /// and giving it the text would end its composition. It is given the text when that ends; until then its positions
    /// are read where the edit moved the composition to.
    /// </summary>
    private bool KeepsNativeComposition()
    {
        if (!_nativeComposing || !_editor.IsComposing)
            return false;
        _nativePushPending = true;
        _nativeShift -= _editor.CompositionStart - _paintedCompositionStart; // Painted: where it was before the edit.
        return true;
    }

    /// <summary>
    /// Replaces what the user's edit produced with the value the setter left, keeping the caret as far from the end
    /// as it was (a rejected character takes the caret back to where it was typed) and the view where it is.
    /// </summary>
    private void ShowCorrectedText(string edited, string bound)
    {
        int fromEnd = edited.Length - _editor.Caret;
        _lastPushed = bound;
        _editor.SetText(bound);
        int caret = Math.Clamp(_editor.Text.Length - fromEnd, 0, _editor.Text.Length);
        _editor.Select(caret, caret);
        _nativeCorrected = true;
    }

    /// <summary>Repaints the chunks that hold the changed paragraphs, and every later one if paragraphs were added or removed.</summary>
    private void OnParagraphsReplaced(int first, int removed, int inserted)
    {
        int last = removed == inserted ? (first + inserted - 1) / ChunkSize : int.MaxValue;
        InvalidateChunks(first / ChunkSize, last);
        if (_editor.Document.Length == 0 || removed != inserted || first == 0)
            InvalidatePaint(); // The placeholder may show or hide.
    }

    private void OnEditorSelectionChanged()
    {
        if (_inlineView is { } view)
            view.PasteGeneration++;
        _inlineView?.UpdateCanEdit(); // A composition may have started or ended.
        if (!_editor.HasSelection)
            HideHandles();
        if (_draggedHandle is null)
            _editBar?.Close(); // A finger's command opens it again.
        _blinker.Restart();
        if (!_selectsAtEdge)
            _revealCaret = true; // While a drag scrolls the text on, the caret is at the edge and the view is the scroll's.
        InvalidateSelectionChunks();
        InvalidateOwnLayout(); // Places the caret node; nothing is shaped again and the size cannot change.
        UpdateBlinking();
        if (_nativeField is { } nativeField && !_fromNativeSelection && !_fromNativeEdit && !_nativePushPending)
            PushNativeSelection(nativeField);

        // Scrolling containers around the field follow the caret too (a text area taller than the page it is on),
        // once layout has placed it.
        _revealInAncestors |= IsFocused;
    }

    /// <summary>
    /// The window's insets changed (an on-screen keyboard came up, the content shrank above it): once layout has placed
    /// the caret, the scrolling containers around the box bring it into sight.
    /// </summary>
    internal void RevealCaretAfterLayout()
    {
        _revealInAncestors = true;
        _revealBoxInAncestors = true;
        InvalidateOwnLayout();
    }

    /// <summary>Repaints the chunks whose selected or composing range changed.</summary>
    private void InvalidateSelectionChunks()
    {
        bool focused = IsFocused;
        int start = focused ? _editor.SelectionStart : 0;
        int end = focused ? _editor.SelectionEnd : 0;
        InvalidateRangeChange(_paintedSelectionStart, _paintedSelectionEnd, start, end);
        _paintedSelectionStart = start;
        _paintedSelectionEnd = end;
        _inlineView?.ShowSelection(start, end);
        int cStart = _editor.IsComposing ? _editor.CompositionStart : -1;
        int cEnd = _editor.IsComposing ? _editor.CompositionStart + _editor.CompositionLength : -1;
        if (cStart != _paintedCompositionStart || cEnd != _paintedCompositionEnd)
        {
            InvalidateRange(Math.Min(Math.Max(cStart, 0), Math.Max(_paintedCompositionStart, 0)), Math.Max(cEnd, _paintedCompositionEnd));
            _paintedCompositionStart = cStart;
            _paintedCompositionEnd = cEnd;
        }
    }

    private void InvalidateRangeChange(int oldStart, int oldEnd, int newStart, int newEnd)
    {
        if (oldStart == newStart && oldEnd == newEnd)
            return;
        if (oldStart == oldEnd)
        {
            InvalidateRange(newStart, newEnd);
            return;
        }

        if (newStart == newEnd)
        {
            InvalidateRange(oldStart, oldEnd);
            return;
        }

        // Only the ends that moved.
        if (oldStart != newStart)
            InvalidateRange(Math.Min(oldStart, newStart), Math.Max(oldStart, newStart));
        if (oldEnd != newEnd)
            InvalidateRange(Math.Min(oldEnd, newEnd), Math.Max(oldEnd, newEnd));
    }

    private void InvalidateRange(int start, int end)
    {
        if (end < start || _chunks.Count == 0)
            return;
        EditorText document = _editor.Document;
        int first = document.ParagraphOf(Math.Clamp(start, 0, document.Length)) / ChunkSize;
        int last = document.ParagraphOf(Math.Clamp(end, 0, document.Length)) / ChunkSize;
        InvalidateChunks(first, last);
    }

    // ---- Layout ----

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Constraints field = MeasureBands(pass, constraints, padding, out float bandWidth);
        if (bandWidth > 0)
        {
            // A header or description wider than the text widens the frame, as WinUI's template grid does.
            float least = Math.Min(field.MaxWidth, Math.Max(field.MinWidth, bandWidth - padding.Horizontal));
            field = new Constraints(least, field.MaxWidth, field.MinHeight, field.MaxHeight);
        }

        Size size = MeasureField(pass, field, padding);
        PlaceExtras(pass, size, padding);
        return new Size(size.Width, size.Height + _headerBand + _validationBand + _descriptionBand);
    }

    private Size MeasureField(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        EnsureNativeTextField();
        ITextSystem textSystem = pass.TextSystem;
        if (!ReferenceEquals(textSystem, _textSystem) || !_fontResolved)
        {
            _textSystem = textSystem;
            ApplyFont(TextFonts.Resolve(this, textSystem));
            _language = TextFonts.Language(this);
            _fontResolved = true;
        }

        bool button = _button is { IsVisible: true };
        int buttons = (button ? 1 : 0) + (_endButtons?.Count ?? 0);
        float buttonsWidth = buttons == 0 ? 0 : (buttons * Look.InnerButtonWidth) + ((buttons - 1) * Look.InnerButtonGap) + Look.InnerButtonInset + 1;
        float buttonReserve = buttons > 0 ? Math.Max(0, buttonsWidth - (pass.RightToLeft ? padding.Left : padding.Right)) : 0;
        float slotHeight = 0;
        float startSpace = MeasureSlot(pass, _startContent, constraints.MaxWidth, ref slotHeight);
        float endSpace = MeasureSlot(pass, _endContent, constraints.MaxWidth, ref slotHeight);
        float buttonsAndGap = buttonReserve + (buttons > 0 && endSpace > 0 ? Look.InnerButtonGap : 0);
        float barSpace = IsEffectivelyEnabled ? _view.BesideSpace() : 0;
        if (constraints.MaxWidth > _lastFieldMaxWidth)
            _besideKept = false;
        _lastFieldMaxWidth = constraints.MaxWidth;

        bool wrap = _editor.IsMultiline && _wraps && float.IsFinite(constraints.MaxWidth);
        PixelGrid grid = pass.Grid;
        _editor.Convention = Host?.EditingConvention ?? TextEditingConvention.Windows;
        TextLayout layout = _editor.Layout;
        if (_editor.IsMultiline && float.IsFinite(constraints.MaxHeight) && !layout.IsLazy)
            layout.UseLazyShaping(); // A bounded text area shapes what it shows; one that grows with its text shapes it all.

        // Measure tokens once, reserving space for a scroll bar that may appear.
        _inlineView?.Measure(pass, wrap ? Math.Max(1, constraints.MaxWidth - grid.Round(buttonReserve + barSpace) - CaretWidth) : float.PositiveInfinity);

        // In AlwaysBeside, a vertical bar that overflows takes its space (bar thickness + both edge margins) from the
        // trailing side, narrowing wrapped lines so text never sits underneath it. Start from the previous pass's
        // decision so steady scrolling and typing lay out in one pass, and re-wrap only when overflow flips.
        bool beside = barSpace > 0 && _besideKept;
        float reserve;
        float lineHeight;
        Size size, view;
        for (int attempt = 0; ; attempt++)
        {
            reserve = grid.Round(buttonsAndGap + endSpace + (beside ? barSpace : 0));
            var parameters = new TextLayoutOptions(_font, _size)
            {
                IsRightToLeft = pass.RightToLeft,
                Features = _features,
                LetterSpacing = _letterSpacing,
                SpacingTrim = _spacingTrim,
                Language = _language,
                MaxWidth = wrap ? Math.Max(1, constraints.MaxWidth - reserve - CaretWidth) : float.PositiveInfinity,
                Wrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                LineHeight = _lineHeight,
                PixelScale = grid.Scale,
            };
            int anchor = -1;
            double anchorOffset = 0;
            if (layout.IsLazy && layout.ParagraphCount > 0 && !_revealCaret)
            {
                // Paragraphs shaped above the view may change height: keep the first one in view where it is.
                anchor = layout.ParagraphAtY(_scrollY);
                anchorOffset = _scrollY - layout.ParagraphTop(anchor);
            }

            layout.SetViewRange(_scrollY - ViewMargin, _scrollY + (float.IsFinite(constraints.MaxHeight) ? constraints.MaxHeight : 0) + ViewMargin);
            _editor.LayOut(textSystem, parameters);
            if (anchor >= 0 && anchor < layout.ParagraphCount)
                _scrollY = Math.Max(0, layout.ParagraphTop(anchor) + anchorOffset);

            lineHeight = layout.ParagraphCount > 0 && layout.Paragraph(0).LineCount > 0 ? layout.Paragraph(0).LineAt(0).Height : _size * 1.33f;
            _resolvedLineHeight = lineHeight;
            // A single-line field is as wide as its text unless stretched (WinUI's TextBox grows with its text); a multi-line one
            // takes the width it is given, which it wraps at.
            float width = _editor.IsMultiline && float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : layout.Width + CaretWidth + startSpace + reserve;
            float height = _editor.IsMultiline ? Math.Max((float)Math.Min(layout.TotalHeight, float.MaxValue), lineHeight) : Math.Max(lineHeight, slotHeight);
            size = constraints.Constrain(grid.RoundUp(new Size(width, height)));
            // The clear or reveal button, or a beside scroll bar, takes the end of the field.
            view = new Size(Math.Max(0, size.Width - startSpace - reserve), size.Height);
            if (barSpace <= 0)
            {
                _besideKept = false;
                break;
            }

            bool needed = layout.TotalHeight > view.Height + 0.5f;
            if (needed == beside || attempt == 2)
            {
                _besideKept = beside;
                break;
            }

            beside = attempt == 1 || needed;
        }

        _reservedStart = startSpace;
        _reservedEnd = reserve;
        _contentSize = view;
        // A single line is centred in a box taller than it (the least height is the design's, made for Segoe UI's taller
        // line; other faces' lines are shorter), as the button's label is, rather than left at the top.
        _lineOffset = _editor.IsMultiline ? 0 : Math.Max(0, grid.Round((view.Height - lineHeight) / 2));
        float alignWidth = _editor.IsMultiline ? view.Width - CaretWidth : Math.Max(view.Width - CaretWidth, layout.Width);
        TextAlignment alignment = LineAlignment;
        if (alignment != TextAlignment.Start && alignWidth != layout.AlignWidth)
            InvalidateAllChunks(); // The lines move across the new width, though the text is the same.
        layout.AlignWidth = alignWidth;
        layout.Alignment = alignment;

        bool revealing = _revealCaret;
        UpdateScroll(view);
        if (layout.IsLazy)
        {
            // The scroll may have moved to the caret: shape the range now in view, then the rest of its chunks. Lines
            // shaped above the caret may be taller than estimated and push it out of view again: reveal it again until
            // it stays (each round shapes what the last one scrolled to; two settle it in practice).
            for (int round = 0; round < 4; round++)
            {
                layout.SetViewRange(_scrollY, _scrollY + view.Height);
                _editor.EnsureLayout();
                ShapeVisibleChunks(view);
                if (!revealing)
                    break;
                double before = _scrollY;
                RevealCaret(view);
                if (Math.Abs(_scrollY - before) < 0.01)
                    break;
            }
        }

        ArrangeLayers(pass, padding, view, size);
        if (_startContent is not null || _endContent is not null)
        {
            float outer = size.Width + padding.Horizontal;
            float startWidth = _startContent?.Size.Width ?? 0, endWidth = _endContent?.Size.Width ?? 0;
            PlaceSlot(pass, _startContent, pass.RightToLeft ? outer - padding.Right - startWidth : padding.Left);
            PlaceSlot(pass, _endContent, pass.RightToLeft ? padding.Left + buttonsAndGap : outer - padding.Right - buttonsAndGap - endWidth);
        }

        if (buttons > 0)
        {
            // From the end edge inwards: the added buttons, the last added outermost, then the built-in one (as WinUI's
            // AutoSuggestBox puts its delete button before its query button).
            float nodeWidth = size.Width + padding.Horizontal;
            float buttonHeight = Math.Max(0, size.Height + padding.Vertical - 2 - (2 * Look.InnerButtonInset));
            float fromEnd = 1 + Look.InnerButtonInset;
            if (_endButtons is { } added)
            {
                for (int i = added.Count - 1; i >= 0; i--)
                {
                    PlaceButton(pass, added[i], nodeWidth, buttonHeight, fromEnd);
                    fromEnd += Look.InnerButtonWidth + Look.InnerButtonGap;
                }
            }

            if (button)
                PlaceButton(pass, _button!, nodeWidth, buttonHeight, fromEnd);
        }

        return size;
    }

    private void PlaceButton(LayoutPass pass, TextFieldButton button, float nodeWidth, float height, float fromEnd)
    {
        button.Measure(pass, Constraints.Tight(new Size(Look.InnerButtonWidth, height)));
        float x = pass.RightToLeft ? fromEnd : nodeWidth - fromEnd - Look.InnerButtonWidth;
        button.SetPosition(new Point(x, FrameTop + 1 + Look.InnerButtonInset));
    }

    /// <summary>The caret's width, which the text leaves room for at its end.</summary>
    internal const float CaretWidth = 1;

    /// <summary>How far beyond the view a lazily shaped area shapes paragraphs, so that a small scroll finds them ready.</summary>
    private const float ViewMargin = 200;

    /// <summary>Keeps the caret inside the viewport (when it moved or the text changed) and the offset in range.</summary>
    private void UpdateScroll(Size viewport)
    {
        TextLayout layout = _editor.Layout;
        float maxX = Math.Max(0, layout.AlignWidth + CaretWidth - viewport.Width);
        double maxY = Math.Max(0, layout.TotalHeight - viewport.Height);
        if (_firstScroll is { } first)
        {
            _firstScroll = null;
            _scrollX = IsRightToLeft ? maxX - first.X : first.X;
            _scrollY = first.Y;
            _revealCaret = false;
        }

        _scrollX = Math.Clamp(_scrollX, 0, maxX);
        _scrollY = Math.Clamp(_scrollY, 0, maxY);
        if (!_revealCaret)
            return;
        _revealCaret = false;
        float x = _scrollX;
        double y = _scrollY;
        RevealCaret(viewport);
        if (x != _scrollX || y != _scrollY)
            _view.StopGlide(); // The caret took the view elsewhere: a glide or a fling does not carry it off again.
    }

    private void RevealCaret(Size viewport)
    {
        TextLayout layout = _editor.Layout;
        float maxX = Math.Max(0, layout.AlignWidth + CaretWidth - viewport.Width);
        double maxY = Math.Max(0, layout.TotalHeight - viewport.Height);
        Rect caret = CaretRectInView(); // Relative to the current scroll.
        float x = _scrollX + caret.X;
        if (x < _scrollX)
            _scrollX = x;
        else if (x + CaretWidth > _scrollX + viewport.Width)
            _scrollX = x + CaretWidth - viewport.Width;
        if (caret.Y < 0)
            _scrollY += caret.Y;
        else if (caret.Bottom > viewport.Height)
            _scrollY += caret.Bottom - viewport.Height;
        _scrollX = Math.Clamp(_scrollX, 0, maxX);
        _scrollY = Math.Clamp(_scrollY, 0, maxY);
    }

    /// <summary>
    /// Shapes every paragraph of the chunks in view, so that painting a chunk shapes nothing (which would move what is
    /// below it after it was placed); the first paragraph in view, or the caret if it was being revealed, keeps its place.
    /// </summary>
    private void ShapeVisibleChunks(Size viewport)
    {
        TextLayout layout = _editor.Layout;
        int paragraphs = layout.ParagraphCount;
        if (paragraphs == 0)
            return;
        int anchor = layout.ParagraphAtY(_scrollY);
        double offset = _scrollY - layout.ParagraphTop(anchor);
        int c0 = anchor / ChunkSize;
        int c1 = layout.ParagraphAtY(_scrollY + viewport.Height) / ChunkSize;
        int end = Math.Min(paragraphs, (c1 + 1) * ChunkSize);
        for (int p = c0 * ChunkSize; p < end; p++)
            _ = layout.Paragraph(p);
        _scrollY = Math.Clamp(layout.ParagraphTop(anchor) + offset, 0, Math.Max(0, layout.TotalHeight - viewport.Height));
    }

    /// <summary>Where the text starts down the node: below the header and the padding, and centred if it is one line.</summary>
    private float TextTop(in Edges padding) => FrameTop + padding.Top + _lineOffset;

    /// <summary>
    /// The text's first line where it is when the text is not scrolled (below the header, centred in a single-line field),
    /// so that a label and a button beside a field align with its text, the placeholder's or the typed one's alike.
    /// </summary>
    protected override TextLine GetFirstLine()
    {
        TextLayout layout = _editor.Layout;
        if (_textSystem is not { } textSystem || layout.ParagraphCount == 0 || layout.Paragraph(0).LineCount == 0)
            return TextLine.None;
        float baseline = TextTop(ResolvedPadding) + layout.Paragraph(0).LineAt(0).Baseline;
        return new TextLine(baseline, baseline - ParagraphLayout.MiddleAboveBaseline(textSystem, _font, _size));
    }

    /// <summary>The text's last line; none where the text is taller than its view, since it then moves as it scrolls.</summary>
    protected override TextLine GetLastLine()
    {
        TextLayout layout = _editor.Layout;
        if (!_editor.IsMultiline || GetFirstLine().IsNone)
            return GetFirstLine();
        if (_textSystem is not { } textSystem || layout.TotalHeight > _viewport.Size.Height)
            return TextLine.None;
        int count = layout.ParagraphCount;
        ParagraphLayout last = layout.Paragraph(count - 1);
        float baseline = TextTop(ResolvedPadding) + (float)layout.ParagraphTop(count - 1) + last.LineAt(last.LineCount - 1).Baseline;
        return new TextLine(baseline, baseline - ParagraphLayout.MiddleAboveBaseline(textSystem, _font, _size));
    }

    internal float ViewportLeft(in Edges padding, bool rightToLeft) => padding.Left + (rightToLeft ? _reservedEnd : _reservedStart);

    private void ArrangeLayers(LayoutPass pass, in Edges padding, Size viewport, Size field)
    {
        _nativeViewportRect = new Rect(ViewportLeft(padding, pass.RightToLeft), TextTop(padding), viewport.Width, viewport.Height);
        if (_nativeField is not null)
        {
            if (_revealInAncestors)
            {
                _revealInAncestors = false;
                Scroller.BringIntoView(this);
            }

            _revealBoxInAncestors = false;
            return;
        }

        // The scroller fills the frame inside its border (the template's ScrollViewer has the border thickness as its
        // margin), so that its bar is at the frame's end edge; the viewport inside it is the content box.
        const float Border = 1;
        var box = new Size(Math.Max(0, field.Width + padding.Horizontal - (2 * Border)), Math.Max(0, field.Height + padding.Vertical - (2 * Border)));
        _view.SetPosition(new Point(Border, FrameTop + Border));
        if (_inlineView is null)
            _viewport.Measure(pass, Constraints.Tight(viewport));
        _viewport.SetPosition(new Point(ViewportLeft(padding, pass.RightToLeft) - Border, TextTop(padding) - FrameTop - Border));
        TextLayout layout = _editor.Layout;
        float width = Math.Max(viewport.Width, layout.AlignWidth + CaretWidth);
        RecordScroll();
        _view.PlaceBars(pass, box, _besideKept); // A bar whose space the field kept stays, even if lazy shaping has since made the text fit.
        int paragraphs = layout.ParagraphCount;

        // Only the chunks in view are nodes; they are reused as the view moves.
        int c0 = paragraphs == 0 ? 0 : layout.ParagraphAtY(_scrollY) / ChunkSize;
        int c1 = paragraphs == 0 ? 0 : Math.Max(c0, layout.ParagraphAtY(_scrollY + Math.Max(0, viewport.Height - 0.01f)) / ChunkSize);
        PlaceChunks(c0, c1);
        for (int i = 0; i < _chunks.Count; i++)
        {
            ChunkNode chunk = _chunks[i];
            int first = Math.Min(chunk.Index * ChunkSize, paragraphs);
            int last = Math.Min(first + ChunkSize, paragraphs);
            double top = layout.ParagraphTop(first);
            double bottom = layout.ParagraphTop(last);
            if (chunk.First != first || chunk.Last != last)
            {
                chunk.First = first;
                chunk.Last = last;
                chunk.InvalidateOwnPaint();
            }

            float y = (float)(top - _scrollY);
            chunk.Measure(pass, Constraints.Tight(new Size(width, (float)Math.Max(0, bottom - top))));
            // A move marks the viewport (SetPosition), whose range holds the chunks where they were; a chunk that only
            // moved replays, moved, with what its clip dropped (kept by the scene). A chunk that was out of view was not
            // painted at all, and paints when it comes into view (its range is incomplete).
            chunk.SetPosition(new Point(-_scrollX, y));
        }

        _inlineView?.Arrange(pass, viewport);
        Rect caret = CaretRectInView();
        _caret.Measure(pass, Constraints.Tight(new Size(CaretWidth, caret.Height)));
        _caret.SetPosition(new Point(caret.X, caret.Y));

        // Measure after adding chunks to clear the viewport's layout flag. Loose constraints
        // let a later change in token size reach the editor and reflow the surrounding text.
        if (_inlineView is not null)
            _viewport.Measure(pass, new Constraints(0, viewport.Width, 0, viewport.Height));

        // Last, so that what the bars and the chunks asked for while they were placed is settled. Not tight: a later
        // change inside the scroller (its bars' setting) lays the field out again.
        _view.Measure(pass, new Constraints(0, box.Width, 0, box.Height));
        if (_revealInAncestors)
        {
            _revealInAncestors = false;
            if (_revealBoxInAncestors && !_editor.IsMultiline)
                Scroller.BringIntoView(this); // The whole of a one-line box, as a phone shows it above its keyboard.
            else
                Scroller.BringIntoView(_caret);
        }

        _revealBoxInAncestors = false;

    }

    /// <summary>Makes the chunk nodes those of chunks <paramref name="c0"/> to <paramref name="c1"/>, in order, reusing nodes.</summary>
    private void PlaceChunks(int c0, int c1)
    {
        int needed = c1 - c0 + 1;
        bool inPlace = _chunks.Count == needed;
        for (int i = 0; inPlace && i < needed; i++)
            inPlace = _chunks[i].Index == c0 + i;
        if (inPlace)
            return;

        // Keep the nodes already showing a wanted chunk (no repaint), give the others the missing ones.
        _spareChunks.Clear();
        for (int i = 0; i < _chunks.Count; i++)
        {
            ChunkNode chunk = _chunks[i];
            if (chunk.Index < c0 || chunk.Index > c1)
                _spareChunks.Add(chunk);
        }

        for (int i = 0; i < _spareChunks.Count; i++)
            _chunks.Remove(_spareChunks[i]);
        for (int index = c0; index <= c1; index++)
        {
            int at = 0;
            while (at < _chunks.Count && _chunks[at].Index < index)
                at++;
            if (at < _chunks.Count && _chunks[at].Index == index)
                continue;
            ChunkNode chunk;
            if (_spareChunks.Count > 0)
            {
                chunk = _spareChunks[^1];
                _spareChunks.RemoveAt(_spareChunks.Count - 1);
            }
            else
            {
                chunk = new ChunkNode(this);
                _viewport.Insert(0, chunk);
            }

            chunk.Index = index;
            chunk.First = -1;
            chunk.InvalidateOwnPaint();
            _chunks.Insert(at, chunk);
        }

        for (int i = 0; i < _spareChunks.Count; i++)
            _viewport.Remove(_spareChunks[i]);
        _spareChunks.Clear();
    }

    private readonly List<ChunkNode> _spareChunks = [];

    /// <summary>Repaints the chunk nodes showing chunks <paramref name="first"/> to <paramref name="last"/>.</summary>
    private void InvalidateChunks(int first, int last)
    {
        for (int i = 0; i < _chunks.Count; i++)
        {
            ChunkNode chunk = _chunks[i];
            if (chunk.Index >= first && chunk.Index <= last)
                chunk.InvalidateOwnPaint();
        }
    }

    private void InvalidateAllChunks()
    {
        for (int i = 0; i < _chunks.Count; i++)
            _chunks[i].InvalidateOwnPaint();
    }

    /// <summary>The caret relative to the view's top-left corner (the scroll offset taken off, in double precision).</summary>
    private Rect CaretRectInView()
    {
        _editor.EnsureLayout();
        Rect caret = _editor.CaretRect(_editor.Caret, _editor.IsUpstream, _scrollY);
        return new Rect(caret.X - _scrollX, caret.Y, caret.Width, caret.Height);
    }

    // ---- Painting ----

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        EnsureNativeTextField();
        if (_nativeField is { } field)
        {
            SyncNativeState(field);
            if (_editor.Document.Length == 0 && !_editor.IsComposing && _placeholder.Length > 0 && _placeholderOpacity > 0)
                PaintPlaceholder(context);
            context.PlaceTextField(field, _nativeViewportRect);
            return;
        }

        if (_editor.Document.Length > 0 || _editor.IsComposing || _placeholder.Length == 0 || _placeholderOpacity <= 0)
            return;
        PaintPlaceholder(context);
    }

    private PlaceholderLayout? _placeholderLayout;

    private void PaintPlaceholder(PaintContext context)
    {
        ITextSystem? textSystem = _textSystem;
        if (textSystem is null)
            return;
        PaintEnvironment environment = Host!.PaintEnvironment;
        Theme theme = environment.Theme;
        _placeholderLayout ??= new PlaceholderLayout();
        TextLayout layout = _placeholderLayout.Layout(textSystem, _placeholder, _font, _size, _features, _letterSpacing, _spacingTrim, _lineHeight, IsRightToLeft, _contentSize.Width, LineAlignment, LayoutGrid.Scale);
        Color color = theme.Get(environment.DisabledDepth > 0 ? ThemeColors.ForegroundDisabled : ThemeColors.ForegroundSecondary);
        color = color.WithAlpha(color.A * _placeholderOpacity);
        Edges padding = ResolvedPadding;
        TextPainter.Paint(context, layout, new Point(ViewportLeft(padding, IsRightToLeft), TextTop(padding)), color, default, -1, -1, default, -1, -1, -1, 0);
    }

    /// <summary>Paints one chunk's paragraphs, relative to the chunk's top-left corner.</summary>
    internal void PaintChunk(PaintContext context, ChunkNode chunk)
    {
        TextLayout layout = _editor.Layout;
        if (chunk.First < 0 || chunk.First >= layout.ParagraphCount)
            return;
        PaintEnvironment environment = Host!.PaintEnvironment;
        Theme theme = environment.Theme;
        Color text = environment.HasForeground ? environment.Foreground : theme.Get(ThemeColors.Foreground);
        bool focused = IsFocused;
        int selectionStart = focused && _editor.HasSelection ? _editor.ToShown(_editor.SelectionStart) : -1;
        int selectionEnd = focused && _editor.HasSelection ? _editor.ToShown(_editor.SelectionEnd, end: true) : -1;
        Color selectionBackground = theme.Get(ThemeColors.SelectionBackground);
        Color selectedText = theme.Get(ThemeColors.SelectionForeground);
        double top = layout.ParagraphTop(chunk.First);
        int compositionStart = _editor.IsComposing ? _editor.CompositionStart : -1;
        int compositionEnd = compositionStart + _editor.CompositionLength;
        int targetStart = _editor.CompositionTargetLength > 0 ? _editor.CompositionTargetStart : -1;
        int targetLength = _editor.CompositionTargetLength;
        ReadOnlySpan<CompositionClause> clauses = _editor.CompositionClauses;
        if (_editor.TransformsOutput && compositionStart >= 0)
        {
            // In what is shown: the composition's underline takes in text shown inserted in it, without its clauses.
            int shownEnd = _editor.ToShown(compositionEnd, end: true);
            compositionStart = _editor.ToShown(compositionStart);
            compositionEnd = shownEnd;
            if (targetStart >= 0)
            {
                int shownTargetEnd = _editor.ToShown(targetStart + targetLength, end: true);
                targetStart = _editor.ToShown(targetStart);
                targetLength = shownTargetEnd - targetStart;
            }

            clauses = default;
        }

        if (_inlineView is { } inline && selectionStart >= 0)
        {
            inline.PaintHighlight(context, selectionBackground, selectionStart, selectionEnd, chunk.First, chunk.Last, top);
            selectionBackground = default;
        }

        TextPainter.Paint(context, layout, default, text, selectionBackground, selectionStart, selectionEnd, selectedText,
            compositionStart, compositionEnd, targetStart, targetLength, chunk.First, chunk.Last, -top, clauses);
    }

    // ---- Caret blink ----

    private void OnFocusChanged(bool focused)
    {
        if (!focused)
        {
            if (_inlineView is { } view)
                view.PasteGeneration++;
            HideHandles();
            HideTypedCharacter();
        }

        if (focused)
        {
            if (InteractionState is { IsFocusVisible: true } && !FocusCameFromInside)
                _editor.SelectAll();
        }

        InvalidateSelectionChunks();
        _blinker.Restart();
        UpdateBlinking();
        UpdateButton();
        _caret.InvalidateOwnPaint();
        InvalidatePaint();
        if (_nativeField is { } field && !_fromNativeFocus)
        {
            SetNativeFocused(field, focused);
            if (!focused)
                EndNativeCompositionHere(); // Taking the focus ends the field's composition, whether it reports so or not.
        }
    }

    /// <summary>
    /// The window gained or lost the focus while the field has it: the caret and the selection follow, and a native field
    /// has the keyboard focus again when the window is activated.
    /// </summary>
    private void OnWindowFocusChanged(bool focused)
    {
        InvalidateSelectionChunks();
        _blinker.Restart();
        UpdateBlinking();
        if (focused && _nativeField is { } field)
            SetNativeFocused(field, true);
    }

    /// <summary>Runs the blink animator while the caret is shown, and stops it otherwise.</summary>
    internal void UpdateBlinking()
    {
        if (Host is null)
            return;
        if (CaretShown)
            _blinker.Start();
        else
            _blinker.Stop();
        _caret.InvalidateOwnPaint();
    }

    /// <summary>An inherited font, size, line height, text style or theme metric changed: lay out and paint every chunk again.</summary>
    protected internal override void OnInheritedTextChanged()
    {
        _fontResolved = false;
        _besideKept = false;
        _editor.Layout.InvalidateAll();
        InvalidateAllChunks();
        InvalidateLayout();
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        FollowDocument(true);
        _inlineView?.Mount();
        EnsureNativeTextField();
        _caretTracker?.Attach(Host);
        UpdateBlinking();
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        if (_inlineView is { } view)
            view.PasteGeneration++;
        _caretTracker?.Detach();
        StopEdgeScrolling();
        _blinker.Stop();
        DisposeNativeTextField();
        _inlineView?.Unmount();
        FollowDocument(false);
    }

    // ---- Keyboard ----

    private void OnKeyDown(KeyEventArgs args)
    {
        if (args.Kind != KeyEventKind.Down || _editor.IsComposing || args.Handled || _nativeField is not null || !IsFocused)
            return; // Not focused: the press is of a node inside a token.
        HideHandles();
        _editor.Convention = args.EditingConvention;
        PrepareForInput();
        args.InterpretEditingKey(); // The commands arrive through OnTextCommand.
    }

    /// <summary>Runs an editing command from a key table, the system's key bindings or a menu action.</summary>
    /// <returns>Whether it applied here; one that did not leaves its key press to go on up the tree.</returns>
    private bool PerformCommand(TextCommand command, bool extend)
    {
        switch (command)
        {
            case TextCommand.Copy:
                return CopySelection();
            case TextCommand.Cut:
                return CutSelection();
            case TextCommand.Paste:
                return Paste(Host?.Clipboard);
            case TextCommand.InsertLineBreak when !_editor.IsMultiline:
                return false; // Enter in a single-line field is the form's.
            case TextCommand.Undo or TextCommand.Redo or TextCommand.InsertLineBreak when _editor.IsReadOnly:
                return false;
            case >= TextCommand.ScrollPageUp and <= TextCommand.CenterCaret:
                return ScrollCommand(command);
            default:
                return _editor.Execute(command, extend, _contentSize.Height);
        }
    }

    private bool CopySelection()
    {
        if (_editor.IsPassword || !_editor.HasSelection || Host?.Clipboard is not { } clipboard)
            return _editor.IsPassword;
        ClipboardContent.CaptureLocalCopy?.Invoke(clipboard)?.Forget(clipboard);
        if (_inlineView is { } view)
            view.Copy(clipboard);
        else
            _ = clipboard.SetTextAsync(_editor.SelectedText);
        return true;
    }

    private bool CutSelection()
    {
        if (_editor.IsPassword || _editor.IsReadOnly)
            return true;
        if (!CopySelection())
            return true;
        _editor.Replace(_editor.SelectionStart, _editor.SelectionEnd, default, EditKind.Other);
        return true;
    }

    /// <summary>Pastes from the given clipboard. A delayed read must still target the same edit.</summary>
    internal bool Paste(IClipboard? clipboard)
    {
        if (_editor.IsReadOnly || clipboard is null)
            return true;
        if (_inlineView is { } view)
        {
            view.Paste(clipboard);
            return true;
        }
        ValueTask<string?> read = clipboard.GetTextAsync();
        if (read.IsCompletedSuccessfully)
        {
            if (read.Result is { Length: > 0 } text)
                _editor.Insert(text, EditKind.Other);
        }
        else
        {
            _ = PasteLater(read);
        }

        return true;
    }

    private async Task PasteLater(ValueTask<string?> read)
    {
        string? text = await read;
        if (text is { Length: > 0 } && Scope.Current is not { IsDisposed: true } && IsMounted && !_editor.IsReadOnly)
            _editor.Insert(text, EditKind.Other);
    }

    // ---- Pointer ----

    bool IPointerTracker.TracksPointer => true;

    void IPointerTracker.PointerPressed(Point position)
    {
    }

    void IPointerTracker.PointerPressed(in PointerEvent pointerEvent)
    {
        if (_nativeField is not null || !IsEffectivelyEnabled || _editor.IsComposing)
            return;
        int token = TokenAt(pointerEvent.Position, out bool acts);
        if (acts || IsOnActingContent(pointerEvent.Position))
            return; // A button in a token or beside the text: the press is its own, and leaves the selection as it is.
        PrepareForInput();
        _touchPress = pointerEvent.PointerType == PointerType.Touch;
        _focusedAtPress = IsFocused;
        if (_touchPress && pointerEvent.ClickCount < 2)
            return; // A touch places the caret when it lifts as a tap; one that becomes a scroll changes nothing.
        HideHandles();
        Point local = ToView(pointerEvent.Position);
        int index = _editor.HitTest(local, out bool upstream, _scrollY);
        int clicks = Math.Max(1, pointerEvent.ClickCount);
        bool extend = (pointerEvent.Modifiers & KeyModifiers.Shift) != 0;
        _granularity = clicks >= 3 ? 3 : token >= 0 && !extend ? TokenGranularity : clicks;
        _dragging = true;
        if (_granularity == 1)
        {
            _editor.Select(extend ? _editor.Anchor : index, index, upstream);
            _dragAnchorStart = _dragAnchorEnd = _editor.Anchor;
            return;
        }

        (int start, int end) = _granularity switch
        {
            TokenGranularity => (token, token + 1),
            2 => _editor.WordAt(index),
            _ => ParagraphRange(index),
        };
        _dragAnchorStart = start;
        _dragAnchorEnd = end;
        _editor.Select(start, end);
        if (_touchPress)
        {
            // A finger's double tap selects the word; its handles, not the finger, change that.
            _dragging = false;
            _touchPress = false;
            ShowHandles();
            OpenEditBar();
        }
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        if (_dragging)
            DragSelectionTo(TrackEdge(position, _dragFollow ??= DragSelectionTo));
    }

    private Action<Point>? _dragFollow;
    private bool _selectsAtEdge;

    /// <summary>
    /// Extends the drag's selection to a window position: the pointer's, or, while the text scrolls on because the
    /// pointer is held beyond an edge, the edge's, where the selection ends at what is last in view.
    /// </summary>
    private void DragSelectionTo(Point position)
    {
        _selectsAtEdge = IsEdgeScrolling;
        Point local = ToView(position, _selectsAtEdge);
        int index = _editor.HitTest(local, out bool upstream, _scrollY);
        if (_granularity == 1)
        {
            _editor.Select(_dragAnchorStart, index, upstream);
        }
        else
        {
            (int start, int end) = _granularity switch
            {
                TokenGranularity => (index, index),
                2 => _editor.WordAt(index),
                _ => ParagraphRange(index),
            };
            if (index < _dragAnchorStart)
                _editor.Select(_dragAnchorEnd, start);
            else
                _editor.Select(_dragAnchorStart, Math.Max(end, _dragAnchorEnd));
        }

        _selectsAtEdge = false;
    }

    // Ours: a pen's tip selects in an editor, as the mouse does, where a finger scrolls its text; elsewhere it pans
    // (TouchScroll.Pans). It keeps the mouse's focus and hover too: what it presses is focused at the press.
    bool IPointerTracker.PreventsPan(PointerType pointer) => pointer == PointerType.Pen ? _dragging : _fingerDrags;

    bool IPointerTracker.PointerReleased(Point position)
    {
        if (_touchPress && !_dragging)
            TapAt(position);
        bool fingerDragged = _fingerDrags;
        _touchPress = _fingerDrags = false;
        _dragging = false;
        StopEdgeScrolling();
        return fingerDragged; // A mouse's selection drag still lets the release click, as before; a finger's long press clicks nothing.
    }

    void IPointerTracker.PointerCancelled()
    {
        _touchPress = _fingerDrags = false;
        _dragging = false;
        StopEdgeScrolling();
    }

    private (int Start, int End) ParagraphRange(int index) => _editor.IsMultiline ? _editor.ParagraphAt(index) : (0, _editor.Document.Length);

    /// <summary>A window position relative to the view: x in layout coordinates, y from the scroll offset.</summary>
    /// <param name="window">The position, in window coordinates.</param>
    /// <param name="inView">Whether to bring a position outside the view to its nearest point inside.</param>
    private Point ToView(Point window, bool inView = false)
    {
        Point local = PointerTracking.ToLocal(this, window);
        Edges padding = ResolvedPadding;
        float x = local.X - ViewportLeft(padding, IsRightToLeft), y = local.Y - TextTop(padding);
        if (inView)
        {
            x = Math.Clamp(x, 0, Math.Max(0, _contentSize.Width - CaretWidth));
            y = Math.Clamp(y, 0, Math.Max(0, _contentSize.Height - 1));
        }

        return new Point(x + _scrollX, y);
    }

    /// <summary>The viewport: clips the text to the content box and is never hit itself.</summary>
    internal sealed class ViewportNode : Node
    {
        public ViewportNode() => ClipsContent = true;

        public void Add(Node child) => AddChild(child);

        public void Insert(int index, Node child) => InsertChild(index, child);

        public void RemoveAt(int index) => RemoveChildAt(index);

        public void Remove(Node child) => RemoveChildAt(IndexOfChild(child));

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => new(constraints.MaxWidth, constraints.MaxHeight);
    }

    /// <summary>A run of paragraphs, painted on its own; clipped, so that a chunk out of view is not painted.</summary>
    internal sealed class ChunkNode : Node
    {
        private readonly TextEditorNode _owner;

        public ChunkNode(TextEditorNode owner)
        {
            _owner = owner;
            ClipsContent = true;
        }

        /// <summary>Which chunk of <see cref="ChunkSize"/> paragraphs the node shows.</summary>
        public int Index { get; set; }

        public int First { get; set; }

        public int Last { get; set; }

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            PaintCount++;
            _owner.PaintChunk(context, this);
        }

        /// <summary>The number of times it painted, for tests of what an edit or a selection repaints.</summary>
        internal int PaintCount { get; private set; }
    }

    /// <summary>The caret: a 1 px bar in the text colour, drawn only while it is shown and in its blink phase.</summary>
    internal sealed class CaretNode : Node
    {
        private readonly TextEditorNode _owner;

        public CaretNode(TextEditorNode owner) => _owner = owner;

        /// <summary>The number of times it painted, for tests of what a blink repaints.</summary>
        internal int PaintCount { get; private set; }

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            PaintCount++;
            _owner.EnsureBlinking();
            PaintEnvironment environment = Host!.PaintEnvironment;
            Color text = environment.HasForeground ? environment.Foreground : environment.Theme.Get(ThemeColors.Foreground);
            Color color = _owner.CaretColorIn(environment.Theme, text);

            // Hidden, it is drawn fully transparent rather than not at all: a blink then changes one colour, which a frame
            // writes over the last one in place (ScenePaintTarget.Patch.cs) instead of building the scene again.
            context.FillRectKeepingPlace(new Rect(0, 0, Size.Width, Size.Height), _owner.CaretVisible ? color : color.WithAlpha(0));
        }
    }

    /// <summary>Takes the font, size, line height, features and letter spacing the editor's text inherits.</summary>
    private void ApplyFont(in InheritedFont font)
    {
        _font = font.Font;
        _size = font.Size;
        _lineHeight = font.LineHeight;
        _features = font.Features;
        _letterSpacing = font.LetterSpacing;
        _spacingTrim = font.SpacingTrim;
    }

    /// <summary>The placeholder's own small layout.</summary>
    private sealed class PlaceholderLayout
    {
        private readonly StringTextSource _source = new();
        private readonly TextLayout _layout;
        private string? _text;

        public PlaceholderLayout() => _layout = new TextLayout(_source);

        public TextLayout Layout(ITextSystem textSystem, string text, FontId font, float size, FontFeatures? features, float letterSpacing, TextSpacingTrim spacingTrim,
            float lineHeight, bool rightToLeft, float width, TextAlignment alignment, float scale)
        {
            if (!ReferenceEquals(text, _text))
            {
                _text = text;
                _source.SetText(text);
                _layout.InvalidateAll();
            }

            _layout.Layout(textSystem, new TextLayoutOptions(font, size)
            {
                IsRightToLeft = rightToLeft,
                Features = features,
                LetterSpacing = letterSpacing,
                SpacingTrim = spacingTrim,
                MaxWidth = width,
                MaxLines = 1,
                Ellipsis = true,
                LineHeight = lineHeight,
                PixelScale = scale,
            });
            // Aligned as the text is, in the width the text's lines are aligned in (the caret's room kept at the end).
            _layout.AlignWidth = alignment == TextAlignment.Start ? width : Math.Max(0, width - CaretWidth);
            _layout.Alignment = alignment;
            return _layout;
        }
    }
}
