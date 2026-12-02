using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// The button inside a text box's end: the clear button of a <c>TextField</c> (WinUI's <c>DeleteButton</c>) and the
/// reveal button of a <c>PasswordBox</c> (WinUI's <c>RevealButton</c>). It never takes focus, so the field keeps it.
/// </summary>
/// <remarks>
/// Its width and style are the design's (<see cref="TextFieldPresenter.InnerButton"/>); the glyph is 12 px
/// (<see cref="Glyphs.Clear"/>, <see cref="Glyphs.Reveal"/>).
/// </remarks>
internal sealed partial class TextFieldButton : Node, IPointerTracker
{
    private readonly IconNode _glyph;
    private readonly Action<bool>? _pressed;
    private readonly float _width;

    /// <param name="look">How the field's buttons look.</param>
    /// <param name="glyph">The glyph.</param>
    /// <param name="onClick">What a click does (the clear button), or null.</param>
    /// <param name="pressed">Called when a press starts and ends (the reveal button shows the password while held), or null.</param>
    public TextFieldButton(TextFieldPresenter look, VectorPath glyph, Action? onClick, Action<bool>? pressed)
    {
        _pressed = pressed;
        _width = look.InnerButtonWidth;
        _glyph = UI.Icon(glyph).Width(12).Height(12);
        AddChild(_glyph);
        this.Style(look.InnerButton);
        NodeInput.Of(this).Focusability = Focusability.NotFocusable;
        if (onClick is not null)
            this.Clickable(onClick);
        else
            Interaction.Click = static () => { }; // Pressable, so its pressed style shows.
        IsVisible = false;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = constraints.Constrain(new Size(_width, constraints.MaxHeight));
        Size glyph = _glyph.Measure(pass, Constraints.Loose(size));
        _glyph.SetPosition(new Point((size.Width - glyph.Width) / 2, (size.Height - glyph.Height) / 2));
        return size;
    }

    bool IPointerTracker.TracksPointer => true; // Also keeps a press on the clear button from moving the field's caret.

    void IPointerTracker.PointerPressed(Point position) => _pressed?.Invoke(true);

    void IPointerTracker.PointerMoved(Point position)
    {
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        _pressed?.Invoke(false);
        return false;
    }

    void IPointerTracker.PointerCancelled() => _pressed?.Invoke(false);
}
