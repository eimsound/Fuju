using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

// The validation a button-shaped picker or a combo box shows, as a text box does: the message below its frame and, for an
// error, a red border. The control is the button itself, so the message is its child: it draws its frame in FrameOf, lays
// its parts out with Arrange, anchors its popup to the frame, opens only for a click that Opens takes and describes itself
// with Describe.
internal sealed class PickerValidation(Layout picker, Action<Node> add, Action<ColorToken?> setErrorBorder)
{
    private readonly Scope? _owner = Scope.Current;
    private readonly Signal<Validation> _status = new(Validation.None);
    private RowLayout? _message;
    private float _band; // What the message takes below the frame, as last laid out.
    private bool _pressedMessage;

    // The message row, once there has been a message; for tests.
    public RowLayout? Row => _message;

    public Validation Status
    {
        get => _status.Peek();
        set
        {
            if (value == Status)
                return;
            _status.Value = value;
            if (_message is null && value.State != ValidationState.None)
                new Scope(_owner is { IsDisposed: false } ? _owner : picker.WindowHost?.RootScope, picker).Run(AddMessage);
            setErrorBorder(value.State == ValidationState.Error ? AppTheme.Design.TextFields.ErrorBorder : null);
            picker.InvalidateSemantics();
        }
    }

    // The message describes the control, and one with an error is invalid. What the application relates or says applies after.
    public void Describe(SemanticsBuilder semantics)
    {
        if (_message is { IsVisible: true } message)
            semantics.DescribedBy(message);
        if (Status.State == ValidationState.Error)
            semantics.Invalid();
    }

    // Whether a click or a key press on the picker is the picker's: one on the message below it is the message's.
    public bool Opens()
    {
        bool pressedMessage = _pressedMessage;
        _pressedMessage = false;
        return !pressedMessage;
    }

    public Rect FrameOf(float width, float height) => new(0, 0, width, Math.Max(0, height - _band));

    public Size Arrange(LayoutChildren children, in Constraints constraints)
    {
        LayoutChild row = children[0];
        // A hidden message is not among the children.
        if (children.Count == 1)
        {
            _band = 0;
            Size only = row.Measure(constraints);
            row.Place(0, 0);
            return constraints.Constrain(only);
        }

        // As a text box: the message wraps in the width the picker may take, and the frame keeps its least height above it.
        float gap = AppTheme.Design.TextFields.ValidationGap;
        LayoutChild message = children[1];
        Size said = message.Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
        _band = said.Height + gap;
        float maxHeight = Math.Max(0, constraints.MaxHeight - _band);
        float minHeight = Math.Min(Math.Max(0, constraints.MinHeight - _band), maxHeight);
        float width = constraints.Constrain(new Size(said.Width, 0)).Width;
        Size frame = row.Measure(new Constraints(width, constraints.MaxWidth, minHeight, maxHeight));
        row.Place(0, 0);
        message.Place(picker.ResolvedDirection == LayoutDirection.RightToLeft ? frame.Width - said.Width : 0, frame.Height + gap);
        return constraints.Constrain(new Size(frame.Width, frame.Height + _band));
    }

    private void AddMessage()
    {
        RowLayout message = UI.ValidationMessage(() => _status.Value);
        _message = message;
        add(message);
        picker.OnPointerPressed(e => _pressedMessage = e.Target is { } target && message.IsAncestorOrSelf(target));
        picker.OnControlKeyDown(_ => _pressedMessage = false); // A press that ended elsewhere takes no key press with it.
    }
}
