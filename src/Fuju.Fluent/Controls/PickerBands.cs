using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

// What a button-shaped picker or a combo box shows around its frame, as a text box does: a title above, a validation message
// below, with a red border for an error, and a description under that. The control is the button itself, so these are its
// children: it draws its frame in FrameOf, lays its parts out with Arrange, opens only for a click that Opens takes and
// describes itself with Describe.
internal sealed class PickerBands(Layout picker, Node frame, Action<Node> add, Action<ColorToken?> setErrorBorder)
{
    private readonly Scope? _owner = Scope.Current;
    private readonly Signal<Validation> _status = new(Validation.None);
    private readonly Signal<ContentSlot?> _title = new(null);
    private readonly Signal<ContentSlot?> _help = new(null);
    private Node? _header;
    private Node? _description;
    private bool _listens;
    private float _above; // What the title takes above the frame, and the message and the description below it, as last laid out.
    private float _below;
    private bool _pressedBand;

    // The message row, once there has been a message; for tests.
    public RowLayout? Row { get; private set; }

    public ContentSlot? Header
    {
        get => _title.Value;
        set
        {
            _title.Value = value;
            if (_header is null && value is not null)
                _header = AddSlot(_title, AppTheme.Design.TextFields.Header);
            picker.InvalidateSemantics();
        }
    }

    public ContentSlot? HelpText
    {
        get => _help.Value;
        set
        {
            _help.Value = value;
            if (_description is null && value is not null)
                _description = AddSlot(_help, AppTheme.Design.TextFields.Description);
            picker.InvalidateSemantics();
        }
    }

    public Validation Status
    {
        get => _status.Peek();
        set
        {
            if (value == Status)
                return;
            _status.Value = value;
            if (Row is null && value.State != ValidationState.None)
                Build(() => Add(Row = UI.ValidationMessage(() => _status.Value)));
            setErrorBorder(value.State == ValidationState.Error ? AppTheme.Design.TextFields.ErrorBorder : null);
            picker.InvalidateSemantics();
        }
    }

    // The title names the control, unless it names itself, when the title describes it; the message and the description
    // describe it, and one with an error is invalid. What the application relates or says applies after.
    public void Describe(SemanticsBuilder semantics, bool namesItself = false)
    {
        Node? title = null;
        if (_title.Value is { } slot && _header is { IsVisible: true } header)
        {
            if (namesItself)
                title = header;
            else if (slot.IsText || slot.Name is not null)
                semantics.Name(slot.Name);
            else
                semantics.LabelledBy(header);
        }

        Node?[] all = [title, Row is { IsVisible: true } ? Row : null, _description is { IsVisible: true } ? _description : null];
        Node[] said = [.. all.OfType<Node>()];
        if (said.Length > 0)
            semantics.Relation(SemanticRelation.DescribedBy, said);
        if (Status.State == ValidationState.Error)
            semantics.Invalid();
    }

    // Whether a click or a key press on the picker is the picker's: one on what is around the frame is not.
    public bool Opens()
    {
        bool pressedBand = _pressedBand;
        _pressedBand = false;
        return !pressedBand;
    }

    public Rect FrameOf(float width, float height) => new(0, _above, width, Math.Max(0, height - _above - _below));

    public Size Arrange(LayoutChildren children, in Constraints constraints)
    {
        // As a text box: what is around the frame wraps in the width the picker may take, and the frame keeps its least height
        // between. A hidden part is not among the children.
        TextFieldPresenter look = AppTheme.Design.TextFields;
        var free = new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity);
        LayoutChild body = children[0];
        float width = constraints.MinWidth, messageBand = 0, helpBand = 0;
        _above = 0;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == frame)
            {
                body = child;
                continue;
            }

            Size size = child.Measure(free);
            width = Math.Max(width, size.Width);
            if (child.Node == _header)
                _above = size.Height + look.HeaderGap;
            else if (child.Node == Row)
                messageBand = size.Height + look.ValidationGap;
            else
                helpBand = size.Height;
        }

        _below = messageBand + helpBand;
        float maxHeight = Math.Max(0, constraints.MaxHeight - _above - _below);
        float minHeight = Math.Min(Math.Max(0, constraints.MinHeight - _above - _below), maxHeight);
        Size inner = body.Measure(new Constraints(Math.Min(width, constraints.MaxWidth), constraints.MaxWidth, minHeight, maxHeight));
        body.Place(0, _above);
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _header)
                child.Place(0, 0);
            else if (child.Node == Row)
                child.Place(0, _above + inner.Height + look.ValidationGap);
            else if (child.Node != frame)
                child.Place(0, _above + inner.Height + messageBand);
        }

        return constraints.Constrain(new Size(inner.Width, _above + inner.Height + _below));
    }

    private Node AddSlot(Signal<ContentSlot?> slot, Style style)
    {
        Node made = null!;
        Build(() =>
        {
            StackLayout band = UI.Stack(UI.Dynamic(() => slot.Value?.ToNode(static t => t.Wrap()))).AlignItems(Align.Start);
            band.Style(style);
            Binding<bool>.Start(band, () => !FeedbackSlots.IsBlank(slot.Value), (_, shown) =>
            {
                band.IsVisible = shown;
                picker.InvalidateSemantics();
            });
            Add(made = band);
        });
        return made;
    }

    private void Build(Action make) => new Scope(_owner is { IsDisposed: false } ? _owner : picker.WindowHost?.RootScope, picker).Run(make);

    private void Add(Node band)
    {
        add(band);
        if (_listens)
            return;
        _listens = true;
        picker.OnPointerPressed(e => _pressedBand = e.Target is { } target && !frame.IsAncestorOrSelf(target) && target != picker);
        picker.OnControlKeyDown(_ => _pressedBand = false); // A press that ended elsewhere takes no key press with it.
    }
}
