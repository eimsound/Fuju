using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju.Platform;

/// <summary>
/// Optional on a window (<see cref="IPlatformWindow"/>) that paints into a sink: provides platform-native
/// text fields that take over editing inside <see cref="TextEditorNode"/>.
/// </summary>
/// <remarks>
/// <b>Keyboard routing.</b> Key events on a native text field must still be delivered through
/// <see cref="IWindowEvents.OnKey"/> before the platform control acts on them. When the core returns
/// <see langword="true"/> (handled, such as <c>Enter</c> submission, <c>Tab</c> focus navigation, <c>Escape</c>,
/// or an application shortcut), the platform prevents the native control's default behaviour; otherwise the native
/// control performs its own editing (arrows, backspace, selection, copy/paste, undo/redo, IME composition).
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
    void SetText(ReadOnlySpan<char> text);

    /// <summary>Sets the selection in UTF-16 code units; equal indices place the caret.</summary>
    void SetSelection(int anchor, int caret);

    /// <summary>Gives keyboard focus to the platform field or takes it away.</summary>
    void SetFocused(bool focused);
}

/// <summary>Callbacks raised by an <see cref="IPlatformNativeTextField"/> to synchronize user changes back to Fuju.</summary>
public interface INativeTextFieldClient
{
    /// <summary>Reports that the user replaced <paramref name="length"/> UTF-16 code units starting at <paramref name="start"/> with <paramref name="text"/>.</summary>
    void OnTextReplaced(int start, int length, ReadOnlySpan<char> text);

    /// <summary>Reports that the user moved the caret or selection, in UTF-16 code units.</summary>
    void OnSelectionChanged(int anchor, int caret);

    /// <summary>Reports that the platform control gained or lost keyboard focus due to user action.</summary>
    void OnFocusChanged(bool focused);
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

    /// <summary>The resolved text foreground colour.</summary>
    public Color Foreground { get; init; }

    /// <summary>The highlight colour behind selected text.</summary>
    public Color SelectionBackground { get; init; }

    /// <summary>The caret colour.</summary>
    public Color CaretColor { get; init; }

    /// <summary>The horizontal alignment of lines within the viewport.</summary>
    public TextAlignment Alignment { get; init; }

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
        Foreground == other.Foreground &&
        SelectionBackground == other.SelectionBackground &&
        CaretColor == other.CaretColor &&
        Alignment == other.Alignment;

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
        hash.Add(Foreground);
        hash.Add(SelectionBackground);
        hash.Add(CaretColor);
        hash.Add((byte)Alignment);
        return hash.ToHashCode();
    }

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(NativeTextFieldState left, NativeTextFieldState right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(NativeTextFieldState left, NativeTextFieldState right) => !left.Equals(right);
}
