using Fuju.Controls;
using System.Globalization;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>Where a <see cref="NumberBoxNode"/> places its increment and decrement spin buttons.</summary>
public enum NumberBoxSpinButtonPlacement : byte
{
    /// <summary>No spin buttons are shown; the value is edited by typing, arrow/page keys or the scroll wheel.</summary>
    Hidden,

    /// <summary>A floating popup with stacked up and down buttons appears beside the box's end edge while focused.</summary>
    Compact,

    /// <summary>Up and down repeat buttons sit inline beside the box's end edge.</summary>
    Inline,
}

/// <summary>The looks and geometry of a <see cref="NumberBoxNode"/>'s spin buttons, from WinUI's <c>NumberBox_themeresources.xaml</c>.</summary>
public static class NumberBoxStyles
{
    private static Style? s_spinButton;

    /// <summary>The width of an inline spin button, in logical pixels (matching <see cref="TextFieldButton"/>).</summary>
    public const float SpinButtonWidth = 30;

    /// <summary>The gap between the up and down spin buttons, in logical pixels.</summary>
    public const float SpinButtonGap = 2;

    /// <summary>The gap between the text field and inline spin buttons, in logical pixels.</summary>
    public const float InlineGap = 4;

    /// <summary>The width of each button in the compact spin popup, in logical pixels.</summary>
    public const float CompactButtonWidth = 34;

    /// <summary>The height of each button in the compact spin popup, in logical pixels.</summary>
    public const float CompactButtonHeight = 28;

    /// <summary>The padding inside the compact spin popup presenter, in logical pixels.</summary>
    public const float CompactPopupPadding = 4;

    /// <summary>The side length of the chevron glyph inside a spin button, in logical pixels.</summary>
    public const float GlyphSize = 12;

    /// <summary>Spin button glyph colour at rest: <c>TextFillColorSecondary</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken SpinButtonForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText);

    /// <summary>Spin button glyph colour under the pointer: <c>TextFillColorSecondary</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken SpinButtonForegroundPointerOver =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText);

    /// <summary>Spin button glyph colour while pressed: <c>TextFillColorTertiary</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken SpinButtonForegroundPressed =
        ColorToken.DefineAlias(FluentColors.TextFillColorTertiary, HighContrastRole.HighlightText);

    /// <summary>Spin button glyph colour while disabled: <c>TextFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken SpinButtonForegroundDisabled =
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>Spin button background at rest: <c>SubtleFillColorTransparent</c>, Transparent in high contrast.</summary>
    public static readonly ColorToken SpinButtonBackground =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>Spin button background under the pointer: <c>SubtleFillColorSecondary</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SpinButtonBackgroundPointerOver =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight);

    /// <summary>Spin button background while pressed: <c>SubtleFillColorTertiary</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SpinButtonBackgroundPressed =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight);

    /// <summary>Spin button background while disabled: <c>SubtleFillColorTransparent</c>, Transparent in high contrast.</summary>
    public static readonly ColorToken SpinButtonBackgroundDisabled =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>The subtle button style used by inline and compact spin buttons.</summary>
    public static Style SpinButton => s_spinButton ??= BuildSpinButtonStyle();

    private static Style BuildSpinButtonStyle()
    {
        Style style = new Style()
            .Background(SpinButtonBackground)
            .Foreground(SpinButtonForeground)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .BackgroundInsideBorder(true)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(static s => s.Background(SpinButtonBackgroundPointerOver).Foreground(SpinButtonForegroundPointerOver))
            .Pressed(static s => s.Background(SpinButtonBackgroundPressed).Foreground(SpinButtonForegroundPressed))
            .Disabled(static s => s.Background(SpinButtonBackgroundDisabled).Foreground(SpinButtonForegroundDisabled));
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A numeric input box: WinUI's <c>NumberBox</c>, supporting formatted display, clamping, optional arithmetic
/// expressions, keyboard stepping, mouse-wheel stepping, and inline or compact spin buttons. Made by
/// <see cref="FluentUI.NumberBox(Func{double}, Action{double}, double, double, double, double, string?, NumberBoxSpinButtonPlacement, bool, string?)"/>.
/// </summary>
/// <remarks>
/// Accessibility: <see cref="Field"/> has role <see cref="SemanticRole.SpinButton"/> with the RangeValue pattern
/// (<see cref="Value"/>, <see cref="Minimum"/>, <see cref="Maximum"/>, <see cref="SmallChange"/>,
/// <see cref="LargeChange"/>; Increment, Decrement and SetValue actions) alongside its text-editing capabilities, and
/// without a name of its own it is named or labelled as the number box is (<c>.AccessibleName</c>, <c>.LabelledBy</c>);
/// spin buttons are named from <see cref="ControlStrings.Increase"/> and <see cref="ControlStrings.Decrease"/>. The
/// field stands for the number box (<see cref="Node.SemanticStandIn"/>): it reports the box's <c>.TestId</c>.
/// </remarks>
public sealed partial class NumberBoxNode : Layout, ISemanticBehaviour
{
    private readonly Func<double> _value;
    private readonly Action<double> _onChanged;
    private readonly Signal<bool> _compactOpen = new(false);
    private readonly StackLayout? _upButton;
    private readonly StackLayout? _downButton;
    private bool _suppressFieldChange;
    private bool _isEditing;
    private bool _fieldFocused;
    private bool _compactHovered;

    internal NumberBoxNode(
        Func<double> value,
        Action<double> onChanged,
        double minimum,
        double maximum,
        double smallChange,
        double largeChange,
        string? numberFormat,
        NumberBoxSpinButtonPlacement spinButtonPlacement,
        bool acceptsExpression,
        string? placeholder)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(onChanged);
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        if (!(smallChange > 0 && double.IsFinite(smallChange)))
            throw new ArgumentOutOfRangeException(nameof(smallChange), "SmallChange must be a positive finite number.");
        if (!(largeChange > 0 && double.IsFinite(largeChange)))
            throw new ArgumentOutOfRangeException(nameof(largeChange), "LargeChange must be a positive finite number.");

        _value = value;
        _onChanged = onChanged;
        Minimum = minimum;
        Maximum = maximum;
        SmallChange = smallChange;
        LargeChange = largeChange;
        NumberFormat = numberFormat;
        SpinButtonPlacement = spinButtonPlacement;
        AcceptsExpression = acceptsExpression;

        Field = UI.TextField("").FontFeatures(FontFeatures.TabularFigures);
        // A decimal pad lacks the operators and parentheses accepted by the expression editor.
        if (!acceptsExpression)
            Field.InputPurpose = TextInputPurpose.Number;
        if (placeholder is not null)
            Field.PlaceholderText = placeholder;
        Field.Role(SemanticRole.SpinButton);
        Field.SemanticBehaviour = this;
        SemanticStandIn = Field;
        Field.OnTextChanged(OnFieldTextChanged);
        Field.OnFocusChanged(OnFieldFocusChanged);

        // Run number stepping / Enter commit before TextEditorNode's arrow-key behavior, while still letting
        // application-level Field.OnKeyDown handlers intercept first.
        Field.OnControlKeyDown(OnFieldKeyDown, first: true);

        // Handle vertical wheel stepping when focused even if the formatted number overflows horizontally.
        Field.OnScroll(OnScrollWheel, first: true);

        AddChild(Field);
        this.OnControlKeyDown(OnSelfKeyDown);
        this.OnScroll(OnScrollWheel);

        if (spinButtonPlacement == NumberBoxSpinButtonPlacement.Inline)
        {
            _upButton = CreateSpinButton(Glyphs.ChevronUp, isUp: true);
            _downButton = CreateSpinButton(Glyphs.ChevronDown, isUp: false);
            AddChild(_upButton);
            AddChild(_downButton);
        }
        else if (spinButtonPlacement == NumberBoxSpinButtonPlacement.Compact)
        {
            var options = new PopupOptions
            {
                Direction = PopupDirection.End,
                Align = PopupAlign.Center,
                Gap = FlyoutStyles.TargetGap,
                Margin = FlyoutStyles.SurfaceMargin,
                Anchor = Field,
                TakesKeyboard = false,
                LightDismiss = false,
                Adjustments = PopupAdjustments.Slide | PopupAdjustments.Flip,
                Backdrop = FlyoutStyles.FlyoutBackdrop,
            };
            Popup = UI.ShowPopup(() => _compactOpen.Value, BuildCompactPopup, options);
            AttachFragment(Popup);
        }

        Binding<double>.Start(this, value, static (n, v) => ((NumberBoxNode)n).OnBoundValueChanged(v));
    }

    /// <summary>The current numeric value; reading it is tracked.</summary>
    public double Value => _value();

    /// <summary>The smallest allowed value.</summary>
    public double Minimum { get; }

    /// <summary>The largest allowed value.</summary>
    public double Maximum { get; }

    /// <summary>The increment or decrement applied by spin buttons, arrow keys and the scroll wheel.</summary>
    public double SmallChange { get; }

    /// <summary>The increment or decrement applied by <c>Page Up</c> and <c>Page Down</c>.</summary>
    public double LargeChange { get; }

    /// <summary>The standard or custom numeric format string applied with <see cref="CultureInfo.InvariantCulture"/>, or <see langword="null"/> for general formatting.</summary>
    public string? NumberFormat { get; }

    /// <summary>Where the spin buttons are placed.</summary>
    public NumberBoxSpinButtonPlacement SpinButtonPlacement { get; }

    /// <summary>Whether arithmetic expressions (such as <c>2 * (3 + 4)</c>) are evaluated when committed.</summary>
    public bool AcceptsExpression { get; }

    /// <summary>The underlying single-line text field.</summary>
    public TextEditorNode Field { get; }

    /// <summary>The floating spin-button popup in <see cref="NumberBoxSpinButtonPlacement.Compact"/> mode, or <see langword="null"/> otherwise.</summary>
    public PopupNode? Popup { get; }

    /// <summary>The inline increment button in <see cref="NumberBoxSpinButtonPlacement.Inline"/> mode, or <see langword="null"/> otherwise.</summary>
    public Node? UpButton => _upButton;

    /// <summary>The inline decrement button in <see cref="NumberBoxSpinButtonPlacement.Inline"/> mode, or <see langword="null"/> otherwise.</summary>
    public Node? DownButton => _downButton;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (SpinButtonPlacement != NumberBoxSpinButtonPlacement.Inline || _upButton is null || _downButton is null)
        {
            LayoutChild single = children[0];
            Size fieldOnly = single.Measure(constraints);
            single.Place(0, 0);
            return constraints.Constrain(fieldOnly);
        }

        float spinArea = NumberBoxStyles.InlineGap + (2 * NumberBoxStyles.SpinButtonWidth) + NumberBoxStyles.SpinButtonGap;
        float maxFieldWidth = float.IsFinite(constraints.MaxWidth)
            ? MathF.Max(0, constraints.MaxWidth - spinArea)
            : float.PositiveInfinity;
        float minFieldWidth = MathF.Min(maxFieldWidth, MathF.Max(0, constraints.MinWidth - spinArea));

        LayoutChild fieldChild = children[0];
        LayoutChild upChild = children[1];
        LayoutChild downChild = children[2];

        Size fieldSize = fieldChild.Measure(new Constraints(minFieldWidth, maxFieldWidth, constraints.MinHeight, constraints.MaxHeight));
        float buttonHeight = MathF.Max(TextFieldStyles.MinHeight, fieldSize.Height);
        Size upSize = upChild.Measure(Constraints.Tight(new Size(NumberBoxStyles.SpinButtonWidth, buttonHeight)));
        Size downSize = downChild.Measure(Constraints.Tight(new Size(NumberBoxStyles.SpinButtonWidth, buttonHeight)));

        fieldChild.Place(0, 0);
        float buttonsX = fieldSize.Width + NumberBoxStyles.InlineGap;
        upChild.Place(buttonsX, 0);
        downChild.Place(buttonsX + upSize.Width + NumberBoxStyles.SpinButtonGap, 0);

        float totalWidth = buttonsX + upSize.Width + NumberBoxStyles.SpinButtonGap + downSize.Width;
        float totalHeight = MathF.Max(fieldSize.Height, MathF.Max(upSize.Height, downSize.Height));
        return constraints.Constrain(new Size(totalWidth, totalHeight));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _fieldFocused = false;
        _compactHovered = false;
        _compactOpen.Value = false;
    }

    private StackLayout CreateSpinButton(VectorPath glyph, bool isUp) =>
        UI.Stack(UI.Icon(glyph).Width(NumberBoxStyles.GlyphSize).Height(NumberBoxStyles.GlyphSize))
            .AlignItems(Align.Center)
            .Style(NumberBoxStyles.SpinButton)
            .Repeating(() => Step(isUp ? SmallChange : -SmallChange))
            .Focusable(false)
            .Semantics(isUp
                ? static s => s.Name(ControlStrings.Current.Increase)
                : static s => s.Name(ControlStrings.Current.Decrease));

    private Node BuildCompactPopup()
    {
        StackLayout up = CreateSpinButton(Glyphs.ChevronUp, isUp: true)
            .Width(NumberBoxStyles.CompactButtonWidth)
            .Height(NumberBoxStyles.CompactButtonHeight);
        StackLayout down = CreateSpinButton(Glyphs.ChevronDown, isUp: false)
            .Width(NumberBoxStyles.CompactButtonWidth)
            .Height(NumberBoxStyles.CompactButtonHeight);
        ColumnLayout column = UI.Column(up, down)
            .Gap(NumberBoxStyles.SpinButtonGap)
            .Padding(NumberBoxStyles.CompactPopupPadding);
        StackLayout root = UI.Stack(column).Style(FlyoutStyles.Presenter);
        var probe = new CompactHoverProbe(this, root);
        root.AttachFragment(probe);
        probe.InteractionStateFrom(root);
        return root;
    }

    private void OnBoundValueChanged(double value)
    {
        if (_isEditing && Field.IsFocused)
            return;
        _isEditing = false;
        SetFieldText(FormatValue(value));
    }

    private void OnFieldTextChanged(string _)
    {
        if (_suppressFieldChange)
            return;
        _isEditing = true;
    }

    private void OnFieldFocusChanged(bool focused)
    {
        _fieldFocused = focused;
        if (!focused)
            Commit();
        UpdateCompactOpen();
    }

    private void UpdateCompactOpen()
    {
        if (SpinButtonPlacement != NumberBoxSpinButtonPlacement.Compact)
            return;
        _compactOpen.Value = IsEffectivelyEnabled && !Field.IsReadOnly && (_fieldFocused || _compactHovered);
    }

    private void OnSelfKeyDown(KeyEventArgs e)
    {
        if (e.Target == this)
            OnFieldKeyDown(e);
    }

    private void OnFieldKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || Field.IsComposing)
            return;
        if (!IsEffectivelyEnabled || Field.IsReadOnly)
            return;

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (mods != KeyModifiers.None)
            return;

        switch (e.Key.Named)
        {
            case NamedKey.Enter:
                Commit();
                e.Handled = true;
                break;
            case NamedKey.Escape when _isEditing:
                _isEditing = false;
                SetFieldText(FormatValue(Reactive.Untracked(_value)));
                e.Handled = true;
                break;
            case NamedKey.ArrowUp:
                Step(SmallChange);
                e.Handled = true;
                break;
            case NamedKey.ArrowDown:
                Step(-SmallChange);
                e.Handled = true;
                break;
            case NamedKey.PageUp:
                Step(LargeChange);
                e.Handled = true;
                break;
            case NamedKey.PageDown:
                Step(-LargeChange);
                e.Handled = true;
                break;
        }
    }

    private void OnScrollWheel(ScrollEventArgs e)
    {
        if (e.Handled || !Field.IsFocused || e.DeltaY == 0 || !IsEffectivelyEnabled || Field.IsReadOnly)
            return;
        Step(e.DeltaY < 0 ? SmallChange : -SmallChange);
        e.Handled = true;
    }

    private void Commit()
    {
        if (Field.IsReadOnly)
        {
            _isEditing = false;
            SetFieldText(FormatValue(Reactive.Untracked(_value)));
            return;
        }

        _isEditing = false;
        if (TryParseText(Field.Text, out double parsed))
        {
            double clamped = Math.Clamp(parsed, Minimum, Maximum);
            WriteValue(clamped);
        }

        SetFieldText(FormatValue(Reactive.Untracked(_value)));
    }

    private void Step(double delta)
    {
        if (!IsEffectivelyEnabled || Field.IsReadOnly)
            return;

        double edited = 0;
        bool typed = _isEditing && TryParseText(Field.Text, out edited);
        _isEditing = false;

        // A step from a number typed and not committed names a value, the user's own, and is set. Any other goes to the
        // .OnStep handler, if there is one, before the value is read.
        if (typed || !InvokeStep(delta))
        {
            double baseValue = typed ? Math.Clamp(edited, Minimum, Maximum) : Reactive.Untracked(_value);
            if (!double.IsFinite(baseValue))
                baseValue = Math.Clamp(0d, Minimum, Maximum);
            WriteValue(Math.Clamp(AddStepping(baseValue, delta), Minimum, Maximum));
        }

        SetFieldText(FormatValue(Reactive.Untracked(_value)));
    }

    private void WriteValue(double value)
    {
        if (value == 0)
            value = 0; // Normalize -0.0 to +0.0.
        double current = Reactive.Untracked(_value);
        if (double.IsNaN(current) || current != value)
            _onChanged(value);
    }

    private void SetFieldText(string text)
    {
        if (string.Equals(Field.Text, text, StringComparison.Ordinal))
            return;
        _suppressFieldChange = true;
        try
        {
            Field.Text = text;
        }
        finally
        {
            _suppressFieldChange = false;
        }
    }

    private string FormatValue(double value)
    {
        if (double.IsNaN(value))
            return string.Empty;
        if (value == 0)
            value = 0;
        string? format = string.IsNullOrEmpty(NumberFormat) ? null : NumberFormat;
        return value.ToString(format, CultureInfo.InvariantCulture);
    }

    private bool TryParseText(string text, out double value)
    {
        value = 0;
        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.IsEmpty)
            return false;

        if (AcceptsExpression)
        {
            var parser = new ExpressionParser(span);
            return parser.TryEvaluate(out value);
        }

        return TryParseNumber(span, out value);
    }

    private static bool TryParseNumber(ReadOnlySpan<char> number, out double value)
    {
        value = 0;
        return HasWholeGroups(number)
            && double.TryParse(number, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    // Whether every comma in the integer part separates groups of digits as NumberFormat's "N" writes them: a first
    // group of one to three digits, then groups of three. NumberStyles.AllowThousands drops a comma anywhere there, which
    // would read "1,5" as 15.
    private static bool HasWholeGroups(ReadOnlySpan<char> number)
    {
        if (number.Length > 0 && number[0] is '+' or '-')
            number = number.Slice(1);
        int end = number.IndexOfAny('.', 'e', 'E');
        if (end >= 0)
            number = number.Slice(0, end);
        if (!number.Contains(','))
            return true;

        int run = 0;
        bool first = true;
        foreach (char ch in number)
        {
            if (ch != ',')
            {
                run++;
                continue;
            }

            if (first ? run is < 1 or > 3 : run != 3)
                return false;
            first = false;
            run = 0;
        }

        return run == 3;
    }

    private static double AddStepping(double value, double delta)
    {
        // Use decimal addition when both operands represent exact finite decimals so 0.1 + 0.2 yields 0.3.
        if (Math.Abs(value) <= 1e15 && Math.Abs(delta) <= 1e15)
        {
            decimal dv = (decimal)value;
            decimal dd = (decimal)delta;
            if ((double)dv == value && (double)dd == delta)
                return (double)(dv + dd);
        }

        return value + delta;
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        semantics.Range(Value, Minimum, Maximum, SmallChange, LargeChange);
        if (IsEffectivelyEnabled && !Field.IsReadOnly)
            semantics.Actions(SemanticActions.Increment | SemanticActions.Decrement);
        else
            semantics.RemoveActions(SemanticActions.Increment | SemanticActions.Decrement);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (!IsEffectivelyEnabled || Field.IsReadOnly)
            return false;

        switch (request.Action)
        {
            case SemanticAction.Increment:
                Step(SmallChange);
                return true;
            case SemanticAction.Decrement:
                Step(-SmallChange);
                return true;
            case SemanticAction.SetValue when request.Text is null && double.IsFinite(request.Number):
                _isEditing = false;
                WriteValue(Math.Clamp(request.Number, Minimum, Maximum));
                SetFieldText(FormatValue(Reactive.Untracked(_value)));
                return true;
            default:
                return false;
        }
    }

    private sealed class CompactHoverProbe : Node
    {
        private readonly NumberBoxNode _owner;
        private readonly Node _popupRoot;

        public CompactHoverProbe(NumberBoxNode owner, Node popupRoot)
        {
            _owner = owner;
            _popupRoot = popupRoot;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnStateSourceChanged()
        {
            _owner._compactHovered = _popupRoot.IsHovered;
            _owner.UpdateCompactOpen();
        }

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            _owner._compactHovered = false;
            _owner.UpdateCompactOpen();
        }
    }

    private ref struct ExpressionParser(ReadOnlySpan<char> text)
    {
        private const int MaxDepth = 64;
        private readonly ReadOnlySpan<char> _text = text;
        private int _pos = 0;

        public bool TryEvaluate(out double value)
        {
            if (!TryParseExpression(0, out value))
                return false;
            SkipWhitespace();
            return _pos == _text.Length && double.IsFinite(value);
        }

        private bool TryParseExpression(int depth, out double value)
        {
            value = 0;
            if (depth > MaxDepth || !TryParseTerm(depth, out value))
                return false;

            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length)
                    return true;
                char op = _text[_pos];
                if (op is not ('+' or '-'))
                    return true;
                _pos++;
                if (!TryParseTerm(depth, out double rhs))
                    return false;
                value = op == '+' ? value + rhs : value - rhs;
            }
        }

        private bool TryParseTerm(int depth, out double value)
        {
            value = 0;
            if (!TryParseUnary(depth, out value))
                return false;

            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length)
                    return true;
                char op = _text[_pos];
                if (op is not ('*' or '/'))
                    return true;
                _pos++;
                if (!TryParseUnary(depth, out double rhs))
                    return false;
                value = op == '*' ? value * rhs : value / rhs;
            }
        }

        private bool TryParseUnary(int depth, out double value)
        {
            SkipWhitespace();
            if (_pos < _text.Length)
            {
                char ch = _text[_pos];
                if (ch is '+' or '-')
                {
                    _pos++;
                    if (!TryParseUnary(depth + 1, out double inner))
                    {
                        value = 0;
                        return false;
                    }

                    value = ch == '-' ? -inner : inner;
                    return true;
                }
            }

            return TryParsePrimary(depth, out value);
        }

        private bool TryParsePrimary(int depth, out double value)
        {
            SkipWhitespace();
            if (_pos >= _text.Length)
            {
                value = 0;
                return false;
            }

            if (_text[_pos] == '(')
            {
                _pos++;
                if (!TryParseExpression(depth + 1, out value))
                    return false;
                SkipWhitespace();
                if (_pos >= _text.Length || _text[_pos] != ')')
                    return false;
                _pos++;
                return true;
            }

            return TryParseNumber(out value);
        }

        private bool TryParseNumber(out double value)
        {
            value = 0;
            int start = _pos;
            bool hasDigits = false;
            bool hasDot = false;

            while (_pos < _text.Length)
            {
                char ch = _text[_pos];
                if ((uint)(ch - '0') <= 9)
                {
                    hasDigits = true;
                    _pos++;
                }
                else if (ch == '.' && !hasDot)
                {
                    hasDot = true;
                    _pos++;
                }
                else if (ch == ',' && !hasDot && hasDigits && _pos + 1 < _text.Length && (uint)(_text[_pos + 1] - '0') <= 9)
                {
                    _pos++;
                }
                else
                {
                    break;
                }
            }

            if (!hasDigits)
                return false;

            if (_pos < _text.Length && _text[_pos] is 'e' or 'E')
            {
                int expStart = _pos;
                _pos++;
                if (_pos < _text.Length && _text[_pos] is '+' or '-')
                    _pos++;
                int digitsStart = _pos;
                while (_pos < _text.Length && (uint)(_text[_pos] - '0') <= 9)
                    _pos++;
                if (_pos == digitsStart)
                {
                    _pos = expStart;
                    return false;
                }
            }

            return NumberBoxNode.TryParseNumber(_text.Slice(start, _pos - start), out value);
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
                _pos++;
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A numeric input box: WinUI's <c>NumberBox</c>, bound two ways to a <see cref="double"/> value.
    /// </summary>
    /// <param name="value">Reads the current value; tracked.</param>
    /// <param name="onChanged">Called when a valid value is committed or stepped; <see cref="Modifiers.OnStep{T}"/> takes the steps from it.</param>
    /// <param name="minimum">The smallest allowed value; <see cref="double.NegativeInfinity"/> by default.</param>
    /// <param name="maximum">The largest allowed value; <see cref="double.PositiveInfinity"/> by default.</param>
    /// <param name="smallChange">The step for spin buttons, arrow keys and the scroll wheel; 1 by default.</param>
    /// <param name="largeChange">The step for <c>Page Up</c> and <c>Page Down</c>; 10 by default.</param>
    /// <param name="numberFormat">Optional .NET numeric format string applied with <see cref="CultureInfo.InvariantCulture"/>.</param>
    /// <param name="spinButtonPlacement">Where the spin buttons appear; <see cref="NumberBoxSpinButtonPlacement.Inline"/> by default.</param>
    /// <param name="acceptsExpression">Whether arithmetic expressions such as <c>2 * (3 + 4)</c> are evaluated on commit.</param>
    /// <param name="placeholder">Text shown while the field is empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> or <paramref name="onChanged"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="maximum"/> is less than <paramref name="minimum"/> or either is <see cref="double.NaN"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="smallChange"/> or <paramref name="largeChange"/> is not positive and finite.</exception>
    public static NumberBoxNode NumberBox(
        Func<double> value,
        Action<double> onChanged,
        double minimum = double.NegativeInfinity,
        double maximum = double.PositiveInfinity,
        double smallChange = 1,
        double largeChange = 10,
        string? numberFormat = null,
        NumberBoxSpinButtonPlacement spinButtonPlacement = NumberBoxSpinButtonPlacement.Inline,
        bool acceptsExpression = false,
        string? placeholder = null) =>
        new(value, onChanged, minimum, maximum, smallChange, largeChange, numberFormat, spinButtonPlacement, acceptsExpression, placeholder);

    /// <summary>
    /// A numeric input box holding its own value, starting at <paramref name="initialValue"/> clamped to
    /// [<paramref name="minimum"/>, <paramref name="maximum"/>].
    /// </summary>
    /// <param name="initialValue">The initial value; 0 by default.</param>
    /// <param name="minimum">The smallest allowed value; <see cref="double.NegativeInfinity"/> by default.</param>
    /// <param name="maximum">The largest allowed value; <see cref="double.PositiveInfinity"/> by default.</param>
    /// <param name="smallChange">The step for spin buttons, arrow keys and the scroll wheel; 1 by default.</param>
    /// <param name="largeChange">The step for <c>Page Up</c> and <c>Page Down</c>; 10 by default.</param>
    /// <param name="numberFormat">Optional .NET numeric format string applied with <see cref="CultureInfo.InvariantCulture"/>.</param>
    /// <param name="spinButtonPlacement">Where the spin buttons appear; <see cref="NumberBoxSpinButtonPlacement.Inline"/> by default.</param>
    /// <param name="acceptsExpression">Whether arithmetic expressions such as <c>2 * (3 + 4)</c> are evaluated on commit.</param>
    /// <param name="placeholder">Text shown while the field is empty.</param>
    /// <exception cref="ArgumentException"><paramref name="maximum"/> is less than <paramref name="minimum"/> or either is <see cref="double.NaN"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="smallChange"/> or <paramref name="largeChange"/> is not positive and finite.</exception>
    public static NumberBoxNode NumberBox(
        double initialValue = 0,
        double minimum = double.NegativeInfinity,
        double maximum = double.PositiveInfinity,
        double smallChange = 1,
        double largeChange = 10,
        string? numberFormat = null,
        NumberBoxSpinButtonPlacement spinButtonPlacement = NumberBoxSpinButtonPlacement.Inline,
        bool acceptsExpression = false,
        string? placeholder = null)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        double clamped = double.IsNaN(initialValue) ? initialValue : Math.Clamp(initialValue, minimum, maximum);
        var current = new Signal<double>(clamped);
        return NumberBox(() => current.Value, v => current.Value = v, minimum, maximum, smallChange, largeChange, numberFormat, spinButtonPlacement, acceptsExpression, placeholder);
    }
}
