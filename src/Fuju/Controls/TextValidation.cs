using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>What a text box's validation message says about its value; see <see cref="Validation"/>.</summary>
public enum ValidationState : byte
{
    /// <summary>No message.</summary>
    None,

    /// <summary>The value is not acceptable: the frame's border turns red and the message is red.</summary>
    Error,

    /// <summary>The value is acceptable but deserves a look.</summary>
    Warning,

    /// <summary>The value was checked and is good.</summary>
    Success,
}

/// <summary>
/// A text box's validation: a state and the message shown below the box, as Fluent 2's <c>Field</c> shows its
/// <c>validationMessage</c>. WinUI has no validation of its own; this is the Fluent 2 design.
/// </summary>
/// <example><c>TextField(() =&gt; Email, v =&gt; Email = v).Validation(() =&gt; IsEmail(Email) ? Validation.None : Validation.Error("Enter an email address"))</c></example>
/// <remarks>
/// <para>
/// From Fluent 2's <c>Field</c> and <c>Input</c> (microsoft/fluentui at <c>bf336f64</c>,
/// <c>react-field/library/src/components/Field/useFieldStyles.styles.ts</c> and <c>useField.tsx</c>,
/// <c>react-input/library/src/components/Input/useInputStyles.styles.ts</c>): the message sits 2 px below the box
/// (<c>spacingVerticalXXS</c>) in the caption style (12/16), after a 12 px icon and a 4 px gap
/// (<c>spacingHorizontalXS</c>): <c>DiamondDismiss12Filled</c> for an error, <c>Warning12Filled</c> for a warning,
/// <c>CheckmarkCircle12Filled</c> for success (<see cref="Glyphs.ValidationError"/> and the two beside it). An
/// error's message and icon are red; a warning's and a success's icons are orange and green, their text the
/// secondary text colour (<c>colorNeutralForeground3</c>). An error also turns the box's border red while it does
/// not have focus and is enabled (<c>colorPaletteRedBorder2</c> on <c>:not(:focus-within)</c>).
/// </para>
/// <para>
/// The colours are WinUI's status fills rather than Fluent 2 web's palette, so that the box matches the rest of the
/// WinUI look in light, dark and high contrast: <see cref="ThemeColors.Critical"/> for red,
/// <see cref="ThemeColors.Caution"/> for orange, <see cref="ThemeColors.Success"/>
/// for green, <see cref="ThemeColors.ForegroundSecondary"/> for the secondary text.
/// </para>
/// <para>
/// Accessibility: an error marks the box invalid (<c>aria-invalid</c>); the message describes the box, before the
/// help text if it has one.
/// </para>
/// </remarks>
public readonly struct Validation : IEquatable<Validation>
{
    private readonly byte _state;
    private readonly string? _message;

    private Validation(ValidationState state, string message)
    {
        _state = (byte)state;
        _message = message;
    }

    /// <summary>No validation message: the box looks as it does without one.</summary>
    public static Validation None => default;

    /// <summary>The state.</summary>
    public ValidationState State => (ValidationState)_state;

    /// <summary>The message; empty for <see cref="None"/>.</summary>
    public string Message => _message ?? "";

    /// <summary>An error: the value is not acceptable, for the reason the message gives.</summary>
    public static Validation Error(string message) => new(ValidationState.Error, Require(message));

    /// <summary>A warning about an acceptable value.</summary>
    public static Validation Warning(string message) => new(ValidationState.Warning, Require(message));

    /// <summary>A confirmation that the value is good.</summary>
    public static Validation Success(string message) => new(ValidationState.Success, Require(message));

    private static string Require(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message;
    }

    /// <inheritdoc/>
    public bool Equals(Validation other) => _state == other._state && string.Equals(Message, other.Message, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Validation other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_state, Message);

    /// <summary>Whether two validations are equal.</summary>
    public static bool operator ==(Validation left, Validation right) => left.Equals(right);

    /// <summary>Whether two validations differ.</summary>
    public static bool operator !=(Validation left, Validation right) => !left.Equals(right);
}

public sealed partial class TextEditorNode
{
    private Validation _validation;
    private RowLayout? _validationRow;
    private IconNode? _validationIcon;
    private TextNode? _validationText;
    private bool _validationBorder;
    private bool _restingBorderSet;
    private StrokeValue _restingBorder;

    /// <summary>The box's validation, shown below it; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _validation;
        set
        {
            if (value == _validation)
                return;
            _validation = value;
            UpdateValidation();
        }
    }

    /// <summary>The message row, for tests.</summary>
    internal RowLayout? ValidationRow => _validationRow;

    private void UpdateValidation()
    {
        Validation v = _validation;
        bool shown = v.State != ValidationState.None && v.Message.Length > 0;
        if (shown && _validationRow is null)
        {
            _validationIcon = new IconNode().Width(12).Height(12);
            _validationText = new TextNode { Wrapping = TextWrapping.Wrap };
            _validationText.Style(Look.ValidationText);
            _validationRow = new RowLayout();
            _validationRow.Add(_validationIcon);
            _validationRow.Add(_validationText.Grow());
            _validationRow.Gap(4).AlignItems(Align.Center);
            AddChild(_validationRow);
        }

        if (_validationRow is { } row)
        {
            row.IsVisible = shown;
            if (shown)
            {
                _validationText!.Content = v.Message;
                bool error = v.State == ValidationState.Error;
                _validationText.Color(Look.ValidationMessageColor(v.State));
                _validationIcon!.IconPath = v.State switch
                {
                    ValidationState.Error => Glyphs.ValidationError,
                    ValidationState.Warning => Glyphs.ValidationWarning,
                    _ => Glyphs.ValidationSuccess,
                };
                _validationIcon.Color(Look.ValidationIconColor(v.State));
            }
        }

        SetValidationBorder(v.State == ValidationState.Error);
        InvalidateLayout();
        InvalidateSemantics();
    }

    /// <summary>
    /// An error's red border, at rest and under the pointer: set on the node's own border colour, under its focused
    /// and disabled state styles, which keep their own. The colour it had before comes back when the error goes.
    /// </summary>
    private void SetValidationBorder(bool error)
    {
        if (error == _validationBorder)
            return;
        _validationBorder = error;
        NodeStyle style = StyleData;
        if (error)
        {
            _restingBorderSet = (style.Local.Set & StyleProperties.BorderColor) != 0;
            _restingBorder = style.Local.BorderValue;
            style.Local.SetBorder(new StrokeValue { Color = ColorValue.Of(Look.ErrorBorder) });
        }
        else if (_restingBorderSet)
        {
            style.Local.SetBorder(_restingBorder);
        }
        else
        {
            style.Local.Clear(StyleProperties.BorderColor);
        }

        style.Touch();
    }

    /// <summary>The validation message and the help text, as the box's accessible description.</summary>
    private string? ValidationDescription()
    {
        if (_validationRow is not { IsVisible: true })
            return null;
        string help = DescriptionText;
        return help.Length == 0 ? _validation.Message : _validation.Message + "\n" + help;
    }
}

public static partial class TextModifiers
{
    /// <summary>
    /// Shows a validation message below the box, after an icon of its state, and with an error turns the box's border
    /// red; <see cref="Validation.None"/> removes it. Usually given as a tracked function of the value:
    /// <c>.Validation(() =&gt; Email.Contains('@') ? Validation.None : Validation.Error("Enter an email address"))</c>.
    /// </summary>
    /// <remarks><inheritdoc cref="Fuju.Validation" path="/remarks"/></remarks>
    [Modifier]
    public static TextEditorNode Validation(this TextEditorNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }
}
