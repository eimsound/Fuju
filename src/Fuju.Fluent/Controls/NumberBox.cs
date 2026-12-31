using Fuju.Controls;
using System.Globalization;
using System.Text;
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
/// A numeric input box: WinUI's <c>NumberBox</c>, writing and reading numbers as the window's region does
/// (<see cref="UiLocale.Numbers"/>; <see cref="NumberBoxNode.Formatter"/> replaces it), supporting formatted display, clamping, optional arithmetic
/// expressions, keyboard stepping, mouse-wheel stepping, and inline or compact spin buttons. Made by
/// <see cref="FluentUI.NumberBox(Func{double}, Action{double}, double, double, double, double, string?, NumberBoxSpinButtonPlacement, bool, ContentSlot?)"/>.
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
    private StackLayout? _upButton;
    private StackLayout? _downButton;
    private readonly Signal<Func<double>> _minimum;
    private readonly Signal<Func<double>> _maximum;
    private readonly Signal<Func<double>> _smallChange;
    private readonly Signal<Func<double>> _largeChange;
    private readonly Signal<Func<string?>> _numberFormat;
    private readonly Signal<(Func<double, string> Format, Func<string, double?> Parse)?> _formatter = new(null);
    private readonly Signal<byte> _placement;
    private readonly Signal<bool> _expressions;
    private bool _suppressFieldChange;
    private string _written = string.Empty;
    private Shown _shown = new(0, null!);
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
        ContentSlot? placeholder)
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
        _minimum = new(() => minimum);
        _maximum = new(() => maximum);
        _smallChange = new(() => smallChange);
        _largeChange = new(() => largeChange);
        _numberFormat = new(() => numberFormat);
        _placement = new((byte)spinButtonPlacement);
        _expressions = new(acceptsExpression);

        Field = UI.TextField("").FontFeatures(FontFeatures.TabularFigures);
        // A decimal pad lacks the operators and parentheses accepted by the expression editor.
        if (!acceptsExpression)
            Field.InputPurpose = TextInputPurpose.Number;
        // A field's hint is text: other content shows as the name given with it.
        if (placeholder is not null)
            Binding<string>.Start(this, () => placeholder.Name ?? "", static (n, v) => ((NumberBoxNode)n).Field.PlaceholderText = v);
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

        CreateSpinParts(spinButtonPlacement);

        Binding<Shown>.Start(this, () =>
        {
            double current = _value();
            return new Shown(current, FormatValue(current));
        }, static (n, v) => ((NumberBoxNode)n).OnBoundValueChanged(v));
    }

    // The value as well as the text: a new value is written again even where it reads as the old one did.
    private readonly struct Shown(double value, string text) : IEquatable<Shown>
    {
        public readonly double Value = value;
        public readonly string Text = text;

        public bool Equals(Shown other) => Value.Equals(other.Value) && string.Equals(Text, other.Text, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is Shown other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Value, Text);
    }

    private void CreateSpinParts(NumberBoxSpinButtonPlacement placement)
    {
        if (placement == NumberBoxSpinButtonPlacement.Inline && _upButton is null)
        {
            _upButton = CreateSpinButton(Glyphs.ChevronUp, isUp: true);
            _downButton = CreateSpinButton(Glyphs.ChevronDown, isUp: false);
            AddChild(_upButton);
            AddChild(_downButton);
        }
        else if (placement == NumberBoxSpinButtonPlacement.Compact && Popup is null)
        {
            PopupPresenter look = AppTheme.Design.Popups;
            var options = new PopupOptions
            {
                Direction = PopupDirection.End,
                Align = PopupAlign.Center,
                Gap = look.TargetGap,
                Margin = look.ShadowMargin,
                Anchor = Field,
                TakesKeyboard = false,
                LightDismiss = false,
                Adjustments = PopupAdjustments.Slide | PopupAdjustments.Flip,
                Backdrop = look.FlyoutBackdrop,
            };
            Popup = UI.ShowPopup(() => _compactOpen.Value, () => BuildCompactPopup(look), options);
            AttachFragment(Popup);
        }
    }

    /// <summary>The current numeric value; reading it is tracked.</summary>
    public double Value => _value();

    /// <summary>The smallest allowed value; tracked.</summary>
    public double Minimum => _minimum.Value();

    /// <summary>The largest allowed value; tracked.</summary>
    public double Maximum => _maximum.Value();

    /// <summary>The increment or decrement applied by spin buttons, arrow keys and the scroll wheel; tracked.</summary>
    public double SmallChange => _smallChange.Value();

    /// <summary>The increment or decrement applied by <c>Page Up</c> and <c>Page Down</c>; tracked.</summary>
    public double LargeChange => _largeChange.Value();

    /// <summary>
    /// The standard or custom numeric format string applied with the region's separators and digits
    /// (<see cref="UiLocale.Numbers"/>), or <see langword="null"/> for general formatting; tracked.
    /// </summary>
    public string? NumberFormat => _numberFormat.Value();

    /// <summary>Where the spin buttons are placed; tracked, and may be set while the box is shown.</summary>
    public NumberBoxSpinButtonPlacement SpinButtonPlacement
    {
        get => (NumberBoxSpinButtonPlacement)_placement.Value;
        set => ApplyPlacement(value);
    }

    /// <summary>Whether arithmetic expressions (such as <c>2 * (3 + 4)</c>) are evaluated when committed; tracked.</summary>
    public bool AcceptsExpression => _expressions.Value;

    /// <summary>
    /// Bounds the value by two functions, read again when what they read changes. A value the application holds outside
    /// the new bounds is shown as it is; the next step or typed number lands inside them.
    /// </summary>
    /// <param name="minimum">Reads the smallest allowed value; tracked.</param>
    /// <param name="maximum">Reads the largest allowed value; tracked.</param>
    public NumberBoxNode Limits(Func<double> minimum, Func<double> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        _minimum.Value = minimum;
        _maximum.Value = maximum;
        return this;
    }

    /// <summary>Takes the small and large changes from two functions, read again when what they read changes.</summary>
    /// <param name="smallChange">Reads the step for spin buttons, arrow keys and the wheel; tracked.</param>
    /// <param name="largeChange">Reads the step for <c>Page Up</c> and <c>Page Down</c>; tracked.</param>
    public NumberBoxNode Changes(Func<double> smallChange, Func<double> largeChange)
    {
        ArgumentNullException.ThrowIfNull(smallChange);
        ArgumentNullException.ThrowIfNull(largeChange);
        _smallChange.Value = smallChange;
        _largeChange.Value = largeChange;
        return this;
    }

    /// <summary>Takes the numeric format string from a function; the text is written again when what it reads changes.</summary>
    /// <param name="numberFormat">Reads the format, <see langword="null"/> for general formatting; tracked.</param>
    public NumberBoxNode Format(Func<string?> numberFormat)
    {
        ArgumentNullException.ThrowIfNull(numberFormat);
        _numberFormat.Value = numberFormat;
        return this;
    }

    /// <summary>
    /// Replaces how the number is written and read, as WinUI's <c>NumberBox.NumberFormatter</c> does: for a unit, a
    /// percentage or a currency. Both functions are used as they are, so read <see cref="UiLocale.Current"/> in them for
    /// the region's separators. <see cref="NumberFormat"/> is not applied to what <paramref name="format"/> returns.
    /// </summary>
    /// <param name="format">Writes a value; what it reads is tracked.</param>
    /// <param name="parse">
    /// Reads the user's text, trimmed, returning <see langword="null"/> for text it does not take. With
    /// <see cref="AcceptsExpression"/>, such text is then evaluated as an expression of plain numbers.
    /// </param>
    public NumberBoxNode Formatter(Func<double, string> format, Func<string, double?> parse)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(parse);
        _formatter.Value = (format, parse);
        return this;
    }

    /// <summary>Turns arithmetic expressions on and off as a function says.</summary>
    /// <param name="accepts">Reads whether expressions are evaluated; tracked.</param>
    public NumberBoxNode AcceptsExpressions(Func<bool> accepts)
    {
        ArgumentNullException.ThrowIfNull(accepts);
        Binding<bool>.Start(this, accepts, static (n, v) =>
        {
            var box = (NumberBoxNode)n;
            box._expressions.Value = v;
            box.Field.InputPurpose = v ? TextInputPurpose.Text : TextInputPurpose.Number;
        });
        return this;
    }

    private void ApplyPlacement(NumberBoxSpinButtonPlacement placement)
    {
        if (_placement.Peek() == (byte)placement)
            return;
        _placement.Value = (byte)placement;
        CreateSpinParts(placement);
        if (_upButton is not null)
            _upButton.IsVisible = _downButton!.IsVisible = placement == NumberBoxSpinButtonPlacement.Inline;
        if (placement == NumberBoxSpinButtonPlacement.Compact)
            UpdateCompactOpen();
        else
            _compactOpen.Value = false;
        InvalidateLayout();
    }

    /// <summary>The box's validation, shown below its field; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => Field.ValidationStatus;
        set => Field.ValidationStatus = value;
    }

    /// <summary>The underlying single-line text field.</summary>
    public TextEditorNode Field { get; }

    /// <summary>The floating spin-button popup in <see cref="NumberBoxSpinButtonPlacement.Compact"/> mode, or <see langword="null"/> otherwise.</summary>
    public PopupNode? Popup { get; private set; }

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
        fieldChild.Place(0, 0);
        // Beside the field's frame, not its header, description or validation message.
        Rect frame = Field.FrameArea;
        float buttonHeight = MathF.Max(TextFieldStyles.MinHeight, frame.Height);
        Size upSize = upChild.Measure(Constraints.Tight(new Size(NumberBoxStyles.SpinButtonWidth, buttonHeight)));
        Size downSize = downChild.Measure(Constraints.Tight(new Size(NumberBoxStyles.SpinButtonWidth, buttonHeight)));

        float buttonsX = fieldSize.Width + NumberBoxStyles.InlineGap;
        upChild.Place(buttonsX, frame.Y);
        downChild.Place(buttonsX + upSize.Width + NumberBoxStyles.SpinButtonGap, frame.Y);

        float totalWidth = buttonsX + upSize.Width + NumberBoxStyles.SpinButtonGap + downSize.Width;
        float totalHeight = MathF.Max(fieldSize.Height, frame.Y + MathF.Max(upSize.Height, downSize.Height));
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

    private Node BuildCompactPopup(PopupPresenter look)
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
        return UI.Stack(column).Style(look.Surface).OnHoverChanged(over =>
        {
            _compactHovered = over;
            UpdateCompactOpen();
        });
    }

    private void OnBoundValueChanged(Shown shown)
    {
        // Run again with nothing changed, as when the box is mounted and reads its region: what the field holds stays.
        if (shown.Equals(_shown) || (_isEditing && Field.IsFocused))
            return;
        _isEditing = false;
        SetFieldText(shown.Text);
        _shown = shown;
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
        if (_placement.Peek() != (byte)NumberBoxSpinButtonPlacement.Compact)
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

        // Text set by code raises no change, so what the box last wrote tells whether it is still there.
        bool edited = !string.Equals(Field.Text, _written, StringComparison.Ordinal);
        _isEditing = false;
        if (TryParseText(Field.Text, out double parsed))
            WriteValue(Clamp(parsed));
        else if (edited && Field.Text.AsSpan().Trim().IsEmpty)
            WriteValue(double.NaN); // Cleared, as WinUI's ValidateInput does: the box has no value.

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
            double baseValue = typed ? Clamp(edited) : Reactive.Untracked(_value);
            if (!double.IsFinite(baseValue))
                baseValue = Clamp(0d);
            WriteValue(Clamp(AddStepping(baseValue, delta)));
        }

        SetFieldText(FormatValue(Reactive.Untracked(_value)));
    }

    private void WriteValue(double value)
    {
        if (value == 0)
            value = 0; // Normalize -0.0 to +0.0.
        double current = Reactive.Untracked(_value);
        if (double.IsNaN(value) ? !double.IsNaN(current) : double.IsNaN(current) || current != value)
            _onChanged(value);
    }

    private void SetFieldText(string text)
    {
        _written = text;
        _shown = new(0, null!); // Written from elsewhere too: the next run of the binding writes again.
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

    // Bounds read from functions can pass through an inverted state, which Math.Clamp refuses.
    private double Clamp(double value) => Math.Min(Math.Max(value, Reactive.Untracked(() => Minimum)), Reactive.Untracked(() => Maximum));

    private UiLocale Locale => IsMounted ? UiLocale.At(this) : UiLocale.Current;

    private string FormatValue(double value)
    {
        if (double.IsNaN(value))
            return string.Empty;
        if (value == 0)
            value = 0;
        if (_formatter.Value is { } formatter)
            return formatter.Format(value);
        string? format = string.IsNullOrEmpty(NumberFormat) ? null : NumberFormat;
        UiLocale locale = Locale;
        return locale.FormatNumber(value, format);
    }

    private bool TryParseText(string text, out double value)
    {
        value = 0;
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
            return false;

        if (_formatter.Peek() is { } formatter)
        {
            if (formatter.Parse(trimmed) is { } parsed && double.IsFinite(parsed))
            {
                value = parsed;
                return true;
            }

            if (!_expressions.Peek())
                return false;
        }

        // A percentage reads back as it is written: 46% is 0.46. A number without the sign is the value itself.
        bool percent = Reactive.Untracked(() => NumberFormat) is ['P' or 'p', ..] && WithoutPercentSign(ref trimmed);
        NumberFormatInfo numbers = Reactive.Untracked(() => Locale.Numbers);
        ReadOnlySpan<char> span = ToInvariant(trimmed, numbers);
        if (_expressions.Peek())
        {
            var parser = new ExpressionParser(span, numbers.NumberGroupSizes);
            if (!parser.TryEvaluate(out value))
                return false;
        }
        else if (!TryParseNumber(span, numbers.NumberGroupSizes, out value))
        {
            return false;
        }

        if (percent)
        {
            // Moves the decimal point, so that 1.1% is the 0.011 a user would type: 1.1 / 100 is not.
            string written = value.ToString(CultureInfo.InvariantCulture);
            value = written.Contains('E') ? value / 100 : double.Parse(written + "E-2", CultureInfo.InvariantCulture);
        }

        return true;
    }

    private static bool WithoutPercentSign(ref string text)
    {
        int at = text.AsSpan().IndexOfAny('%', '\u066a');
        if (at < 0)
            return false;
        text = text.Remove(at, 1).Trim().Trim('\u200e', '\u200f', '\u061c').Trim();
        return true;
    }

    // Writes text in the region's digits and separators with '.' for the decimal point and ',' between groups. A '.'
    // that the region uses for neither stays a decimal point, as a numeric keypad types it.
    private static string ToInvariant(string text, NumberFormatInfo numbers)
    {
        char point = numbers.NumberDecimalSeparator[0];
        char group = numbers.NumberGroupSeparator[0];
        bool spaced = char.IsWhiteSpace(group);
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length;)
        {
            Rune.DecodeFromUtf16(text.AsSpan(i), out Rune rune, out int length);
            if (Rune.IsDigit(rune))
                result.Append((char)('0' + (int)Rune.GetNumericValue(rune)));
            else if (rune.Value is 0x200E or 0x200F or 0x061C)
            {
                // Direction marks, which come with a signed number copied from right-to-left text.
            }
            else if (rune.Value == 0x2212)
                result.Append('-');
            else if (rune.Value == point)
                result.Append('.');
            else if (spaced && char.IsWhiteSpace(text[i]))
            {
                bool between = i > 0 && char.IsDigit(text[i - 1]) && i + 1 < text.Length && char.IsDigit(text[i + 1]);
                result.Append(between ? ',' : ' ');
            }
            else if (rune.Value == group || (group == '\u2019' && rune.Value == '\''))
                result.Append(',');
            else if (rune.Value == ',')
                result.Append('?'); // A comma the region does not write is not a number.
            else
                result.Append(text, i, length);
            i += length;
        }

        return result.ToString();
    }

    private static bool TryParseNumber(ReadOnlySpan<char> number, int[] groupSizes, out double value)
    {
        value = 0;
        return (HasWholeGroups(number, groupSizes) || HasWholeGroups(number, s_thousands))
            && double.TryParse(number, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    // Thousands are read everywhere, beside the region's own groups (12,34,567).
    private static readonly int[] s_thousands = [3];

    // Whether every comma in the integer part separates groups of digits as NumberFormat's "N" writes them: the last
    // group has the first of the sizes, each one before it the next, the last size again for all the rest, and the first
    // group has at most its size. NumberStyles.AllowThousands drops a comma anywhere there, which would read "1,5" as 15.
    private static bool HasWholeGroups(ReadOnlySpan<char> number, int[] sizes)
    {
        if (number.Length > 0 && number[0] is '+' or '-')
            number = number.Slice(1);
        int end = number.IndexOfAny('.', 'e', 'E');
        if (end >= 0)
            number = number.Slice(0, end);
        if (!number.Contains(','))
            return true;

        int run = 0, group = 0;
        for (int i = number.Length - 1; i >= 0; i--)
        {
            if (number[i] != ',')
            {
                run++;
                continue;
            }

            if (run != sizes[group])
                return false;
            group = Math.Min(group + 1, sizes.Length - 1);
            run = 0;
        }

        return run >= 1 && run <= sizes[group];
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
                WriteValue(Clamp(request.Number));
                SetFieldText(FormatValue(Reactive.Untracked(_value)));
                return true;
            default:
                return false;
        }
    }

    private ref struct ExpressionParser(ReadOnlySpan<char> text, int[] groupSizes)
    {
        private const int MaxDepth = 64;
        private readonly ReadOnlySpan<char> _text = text;
        private readonly int[] _groupSizes = groupSizes;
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

            return NumberBoxNode.TryParseNumber(_text.Slice(start, _pos - start), _groupSizes, out value);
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
    /// <param name="numberFormat">Optional .NET numeric format string applied with the region's separators and digits.</param>
    /// <param name="spinButtonPlacement">Where the spin buttons appear; <see cref="NumberBoxSpinButtonPlacement.Inline"/> by default.</param>
    /// <param name="acceptsExpression">Whether arithmetic expressions such as <c>2 * (3 + 4)</c> are evaluated on commit.</param>
    /// <param name="placeholder">Text shown while the field is empty; a text that may follow what it reads. Of other content the field shows the name.</param>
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
        ContentSlot? placeholder = null) =>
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
    /// <param name="numberFormat">Optional .NET numeric format string applied with the region's separators and digits.</param>
    /// <param name="spinButtonPlacement">Where the spin buttons appear; <see cref="NumberBoxSpinButtonPlacement.Inline"/> by default.</param>
    /// <param name="acceptsExpression">Whether arithmetic expressions such as <c>2 * (3 + 4)</c> are evaluated on commit.</param>
    /// <param name="placeholder">Text shown while the field is empty; a text that may follow what it reads. Of other content the field shows the name.</param>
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
        ContentSlot? placeholder = null)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        double clamped = double.IsNaN(initialValue) ? initialValue : Math.Clamp(initialValue, minimum, maximum);
        var current = new Signal<double>(clamped);
        return NumberBox(() => current.Value, v => current.Value = v, minimum, maximum, smallChange, largeChange, numberFormat, spinButtonPlacement, acceptsExpression, placeholder);
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows a validation message below the box, after an icon of its state, and with an error turns the field's border
    /// red, as a text box's <c>.Validation(...)</c> does; <see cref="Validation.None"/> removes it.
    /// </summary>
    /// <example><c>NumberBox(() =&gt; Guests, v =&gt; Guests = v).Validation(() =&gt; Guests &gt; 8 ? Validation.Error("At most 8") : Validation.None)</c></example>
    [Modifier]
    public static NumberBoxNode Validation(this NumberBoxNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }
}
