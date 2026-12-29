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
    private readonly ContentSlot? _content;
    private readonly IconSlot? _icon;

    private Validation(ValidationState state, ContentSlot message, IconSlot? icon)
    {
        ArgumentNullException.ThrowIfNull(message);
        _state = (byte)state;
        _content = message;
        _icon = icon;
    }

    /// <summary>No validation message: the box looks as it does without one.</summary>
    public static Validation None => default;

    /// <summary>The state.</summary>
    public ValidationState State => (ValidationState)_state;

    /// <summary>The message; empty for <see cref="None"/> and for content without a name.</summary>
    public string Message => _content?.Name ?? "";

    /// <summary>What is shown as the message: a text or other content; <see langword="null"/> for <see cref="None"/>.</summary>
    public ContentSlot? MessageContent => _content;

    /// <summary>The icon before the message, or <see langword="null"/> for the state's own.</summary>
    public IconSlot? Icon => _icon;

    /// <summary>An error: the value is not acceptable, for the reason the message gives.</summary>
    /// <param name="message">
    /// The message: a text, or other content in its style, such as a text with a link. Content is made anew for each
    /// validation given; keep one in a field where it must not be.
    /// </param>
    /// <param name="icon">The icon before it, 12 by 12, or <see langword="null"/> for the state's own.</param>
    public static Validation Error(ContentSlot message, IconSlot? icon = null) => new(ValidationState.Error, message, icon);

    /// <summary>A warning about an acceptable value.</summary>
    /// <inheritdoc cref="Error" path="/param"/>
    public static Validation Warning(ContentSlot message, IconSlot? icon = null) => new(ValidationState.Warning, message, icon);

    /// <summary>A confirmation that the value is good.</summary>
    /// <inheritdoc cref="Error" path="/param"/>
    public static Validation Success(ContentSlot message, IconSlot? icon = null) => new(ValidationState.Success, message, icon);

    /// <summary>Whether the message is a text that does not change by itself.</summary>
    internal bool IsFixedText => _content is null or { IsText: true, TrackedName: null };

    /// <summary>Whether there is a message to show: a state, and a text that is not empty or other content.</summary>
    internal bool IsShown => State != ValidationState.None && (_content is { IsText: false } || Message.Length > 0);

    /// <inheritdoc/>
    public bool Equals(Validation other) =>
        _state == other._state && ReferenceEquals(_icon, other._icon) &&
        (ReferenceEquals(_content, other._content) || (IsFixedText && other.IsFixedText && string.Equals(Message, other.Message, StringComparison.Ordinal)));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Validation other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_state, IsFixedText ? Message : (object?)_content);

    /// <summary>Whether two validations are equal.</summary>
    public static bool operator ==(Validation left, Validation right) => left.Equals(right);

    /// <summary>Whether two validations differ.</summary>
    public static bool operator !=(Validation left, Validation right) => !left.Equals(right);
}

/// <summary>
/// The row that shows a <see cref="Validation"/>: the icon of its state and its message, in the design's look
/// (<see cref="TextFieldPresenter"/>). A text box has one, and <c>UI.ValidationMessage</c> is one by itself.
/// </summary>
internal sealed class ValidationMessageView(TextFieldPresenter look, Scope? owner)
{
    private Scope? _contentScope;
    private TextNode? _text; // The nodes of a fixed text and the state's own icon, which are kept from message to message.
    private IconNode? _glyph;

    /// <summary>The row, hidden while there is no message.</summary>
    public RowLayout Row { get; } = new RowLayout { IsVisible = false }.Gap(4).AlignItems(Align.Center);

    /// <summary>What shows the message.</summary>
    public Node? MessageNode { get; private set; }

    /// <summary>The message, where it is the application's own content.</summary>
    public Node? CustomContent { get; private set; }

    public void Show(in Validation validation)
    {
        bool shown = validation.IsShown;
        Row.IsVisible = shown;
        if (!shown)
            return;
        if (validation.IsFixedText && validation.Icon is null)
            ShowText(validation);
        else
            ShowContent(validation);
    }

    private void ShowText(in Validation validation)
    {
        if (_text is null || _glyph is null || MessageNode != _text)
        {
            _glyph = new IconNode().Width(12).Height(12);
            _text = new TextNode { Wrapping = TextWrapping.Wrap };
            _text.Style(look.ValidationText);
            Place(_glyph, _text);
            _contentScope?.Dispose();
            _contentScope = null;
        }

        _text.Content = validation.Message;
        _text.Color(look.ValidationMessageColor(validation.State));
        _glyph.IconPath = GlyphOf(validation.State);
        _glyph.Color(look.ValidationIconColor(validation.State));
    }

    private void ShowContent(in Validation validation)
    {
        Scope? before = _contentScope;
        _contentScope = new Scope(owner);
        Scope.Activation activation = _contentScope.Enter();
        try
        {
            ContentSlot content = validation.MessageContent!;
            Node icon = UI.Icon(validation.Icon ?? GlyphOf(validation.State)).Width(12).Height(12).Foreground(look.ValidationIconColor(validation.State));
            StackLayout message = UI.Stack(content.ToNode(static text => text.Wrap())).AlignItems(Align.Start);
            message.Style(look.ValidationText).Foreground(look.ValidationMessageColor(validation.State));
            Place(icon, message);
            CustomContent = content.IsText ? null : message;
        }
        finally
        {
            Scope.Exit(activation);
            before?.Dispose();
        }
    }

    private void Place(Node icon, Node message)
    {
        Row.ReplaceChildren([icon, message.Grow()]);
        MessageNode = message;
        CustomContent = null;
    }

    private static VectorPath GlyphOf(ValidationState state) => state switch
    {
        ValidationState.Error => Glyphs.ValidationError,
        ValidationState.Warning => Glyphs.ValidationWarning,
        _ => Glyphs.ValidationSuccess,
    };
}

public sealed partial class TextEditorNode
{
    private Validation _validationStatus;
    private ValidationMessageView? _validation;

    /// <summary>The box's validation, shown below it; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _validationStatus;
        set
        {
            if (value == _validationStatus)
                return;
            _validationStatus = value;
            UpdateValidation();
        }
    }

    /// <summary>The message row, for tests.</summary>
    internal RowLayout? ValidationRow => _validation?.Row;

    private void UpdateValidation()
    {
        Validation v = _validationStatus;
        if (_validation is null && v.IsShown)
        {
            _validation = new ValidationMessageView(Look, _ownerScope);
            AddChild(_validation.Row);
        }

        _validation?.Show(v);
        SetErrorBorder(v.State == ValidationState.Error ? Look.ErrorBorder : null);
        InvalidateLayout();
        InvalidateSemantics();
    }
}

public partial class Node
{
    /// <summary>
    /// Shows an error by the node's border, for a control that shows a <see cref="Validation"/>: the border takes the
    /// colour at rest and under the pointer, on the node's own border colour, under its focused and disabled state styles,
    /// which keep their own. <see langword="null"/> brings back the colour the border had before.
    /// </summary>
    /// <param name="color">The colour, usually the design's <see cref="TextFieldPresenter.ErrorBorder"/>; <see langword="null"/> for none.</param>
    protected void SetErrorBorder(ColorToken? color)
    {
        NodeStyle style = StyleData;
        if (color is { } error)
        {
            if (!style.ShowsErrorBorder)
            {
                style.ShowsErrorBorder = true;
                style.HadBorderColor = (style.Local.Set & StyleProperties.BorderColor) != 0;
                style.RestingBorder = style.Local.BorderValue;
            }

            style.Local.SetBorder(new StrokeValue { Color = ColorValue.Of(error) });
        }
        else if (style.ShowsErrorBorder)
        {
            style.ShowsErrorBorder = false;
            if (style.HadBorderColor)
                style.Local.SetBorder(style.RestingBorder);
            else
                style.Local.Clear(StyleProperties.BorderColor);
        }
        else
        {
            return;
        }

        style.Touch();
    }
}

public static partial class UI
{
    /// <summary>
    /// A validation message by itself, for a control other than a text box: the row a box shows below it with
    /// <c>.Validation(...)</c>, an icon of the state and the message. It takes no room for <see cref="Validation.None"/>.
    /// </summary>
    /// <param name="validation">The tracked validation.</param>
    /// <remarks>Tell assistive technologies which control it is about: <c>picker.DescribedBy(message)</c>.</remarks>
    /// <example><c>Column(picker, ValidationMessage(() =&gt; Colour is null ? Validation.Error("Choose a colour") : Validation.None)).Gap(2)</c></example>
    public static RowLayout ValidationMessage(Func<Validation> validation)
    {
        ArgumentNullException.ThrowIfNull(validation);
        var view = new ValidationMessageView(AppTheme.Design.TextFields, Scope.Current);
        Binding<Validation>.Start(view, validation, static (v, value) => ((ValidationMessageView)v).Show(value));
        return view.Row;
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
