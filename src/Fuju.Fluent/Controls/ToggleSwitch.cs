using Fuju.Theming;
using Fuju.Controls;
using Fuju.Accessibility;
using System.Numerics;
using System.Runtime.CompilerServices;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>A toggle switch bound to a value, with WinUI's default "On" and "Off" labels: <c>ToggleSwitch(() =&gt; Wifi, v =&gt; Wifi = v)</c>.</summary>
    /// <param name="isOn">Reads the value; tracked.</param>
    /// <param name="setOn">Writes the new value.</param>
    /// <remarks><inheritdoc cref="ToggleSwitch(string, Func{bool}, Action{bool}, string, string)" path="/remarks"/></remarks>
    public static ColumnLayout ToggleSwitch(Func<bool> isOn, Action<bool> setOn) => ToggleSwitch(null, isOn, setOn);

    /// <summary>
    /// A toggle switch: WinUI's <c>ToggleSwitch</c>, a 40 x 20 track whose knob slides between off and on, with an
    /// optional header above and the state's label after it.
    /// </summary>
    /// <param name="header">The header above the switch, 4 px from it; <see langword="null"/> for none.</param>
    /// <param name="isOn">Reads the value; tracked.</param>
    /// <param name="setOn">Writes the new value.</param>
    /// <param name="onContent">The label shown while on, 12 px after the track; <see langword="null"/> uses <see cref="ControlStrings.ToggleOn"/>.</param>
    /// <param name="offContent">The label shown while off; <see langword="null"/> uses <see cref="ControlStrings.ToggleOff"/>.</param>
    /// <remarks>
    /// <para>
    /// The knob is 12 px, 14 px under the pointer and 17 x 14 px while pressed (83 ms, <c>cubic-bezier(0, 0, 0, 1)</c>);
    /// it slides 20 px between off and on. The off track's colours fade over 83 ms.
    /// </para>
    /// <para>
    /// A click on the switch or its label, or <c>Space</c> (released), toggles it; <c>Enter</c> and the arrows do
    /// nothing, as in WinUI. Dragging the knob moves it with the pointer; released past halfway the switch takes the
    /// other state, else it springs back. The colours stay those of the starting state until the release. Mirrored in
    /// right-to-left layout: off is at the right.
    /// </para>
    /// <para>
    /// Accessibility: the returned node is a switch (UI Automation's button with the localized type
    /// <see cref="ControlStrings.ToggleSwitchRole"/> and the Toggle pattern; NSAccessibility's switch) that is on or off,
    /// header included, as WinUI's control is; <c>.AccessibleName</c>, <c>.TestId</c> and the other accessibility
    /// modifiers put on it are the switch's. Its name is the header, or <c>.AccessibleName</c> when there is no header, and
    /// does not change with the state: the "On" and "Off" label beside it is the state's text (its state description),
    /// not part of the name. Focus is on the area that takes the pointer and is reported on the switch.
    /// </para>
    /// </remarks>
    [OverloadResolutionPriority(1)] // Null header and labels are this form's.
    public static ColumnLayout ToggleSwitch(string? header, Func<bool> isOn, Action<bool> setOn, string? onContent = null, string? offContent = null)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(setOn);

        string StateText() => isOn() ? (onContent ?? ControlStrings.Current.ToggleOn) : (offContent ?? ControlStrings.Current.ToggleOff);
        ColumnLayout toggle = SwitchNode(isOn, setOn, Text(StateText), StateText, header is null ? null : Text(header).AccessibilityHidden());
        return header is null ? toggle : toggle.AccessibleName(header);
    }

    /// <summary>A toggle switch whose header and state labels follow the state they read, such as the application's language.</summary>
    /// <param name="header">Reads the header above the switch; tracked. <see langword="null"/> for none.</param>
    /// <param name="isOn">Reads the value; tracked.</param>
    /// <param name="setOn">Writes the new value.</param>
    /// <param name="onContent">Reads the label shown while on; <see langword="null"/> uses <see cref="ControlStrings.ToggleOn"/>.</param>
    /// <param name="offContent">Reads the label shown while off; <see langword="null"/> uses <see cref="ControlStrings.ToggleOff"/>.</param>
    /// <remarks><inheritdoc cref="ToggleSwitch(string, Func{bool}, Action{bool}, string, string)" path="/remarks"/></remarks>
    public static ColumnLayout ToggleSwitch(Func<string>? header, Func<bool> isOn, Action<bool> setOn, Func<string>? onContent = null, Func<string>? offContent = null)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(setOn);

        string StateText() => isOn() ? (onContent?.Invoke() ?? ControlStrings.Current.ToggleOn) : (offContent?.Invoke() ?? ControlStrings.Current.ToggleOff);
        ColumnLayout toggle = SwitchNode(isOn, setOn, Text(StateText), StateText, header is null ? null : Text(header).AccessibilityHidden());
        return header is null ? toggle : toggle.AccessibleName(header);
    }

    /// <summary>A toggle switch whose header and state labels are any content.</summary>
    /// <param name="header">The content above the switch, as WinUI's <c>Header</c>; <see langword="null"/> for none.</param>
    /// <param name="isOn">Reads the value; tracked.</param>
    /// <param name="setOn">Writes the new value.</param>
    /// <param name="onContent">The content shown while on, as WinUI's <c>OnContent</c>; <see langword="null"/> for the "On" text.</param>
    /// <param name="offContent">The content shown while off; <see langword="null"/> for the "Off" text.</param>
    /// <remarks>
    /// The switch is named by the text inside <paramref name="header"/>. The on and off content is what is seen: to
    /// assistive technologies the state is <see cref="ControlStrings.ToggleOn"/> or <see cref="ControlStrings.ToggleOff"/>.
    /// A click on it toggles the switch. Otherwise as <see cref="ToggleSwitch(string, Func{bool}, Action{bool}, string, string)"/>.
    /// </remarks>
    public static ColumnLayout ToggleSwitch(Node? header, Func<bool> isOn, Action<bool> setOn, Node? onContent = null, Node? offContent = null)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(setOn);

        StackLayout state = Stack(
            Stack(onContent ?? Text(static () => ControlStrings.Current.ToggleOn)).Visible(() => isOn()),
            Stack(offContent ?? Text(static () => ControlStrings.Current.ToggleOff)).Visible(() => !isOn()));
        string StateText() => isOn() ? ControlStrings.Current.ToggleOn : ControlStrings.Current.ToggleOff;
        if (header is null)
            return SwitchNode(isOn, setOn, state, StateText, header: null);
        StackLayout above = Stack(header);
        return SwitchNode(isOn, setOn, state, StateText, above).LabelledBy(above);
    }

    private static ColumnLayout SwitchNode(Func<bool> isOn, Action<bool> setOn, Node state, Func<string> stateText, Node? header)
    {
        var knob = new StackLayout();
        knob.CornerRadius(7).Style(() => isOn() ? ToggleSwitchStyles.KnobOn : ToggleSwitchStyles.KnobOff);
        var track = new ToggleSwitchTrack(knob, isOn);
        track.Width(ToggleSwitchStyles.TrackWidth).Height(ToggleSwitchStyles.TrackHeight)
            .CornerRadius(ToggleSwitchStyles.TrackHeight / 2)
            .Style(() => isOn() ? ToggleSwitchStyles.TrackOn : ToggleSwitchStyles.TrackOff);
        track.BorderWidths = new Insets(1);

        RowLayout area = Row(track, state.Padding(start: 12))
            .AlignItems(Align.Baseline) // The track centred on the letters of the On/Off text.
            .Padding(0, 10)
            .MinWidth(ToggleSwitchStyles.MinWidth)
            .Style(ToggleSwitchStyles.Area)
            .Checkable(isOn, setOn, keypad: false)
            .Draggable(track.OnDrag, threshold: 1, axis: Orientation.Horizontal);
        track.InteractionStateFrom(area);
        knob.InteractionStateFrom(area);
        track.Area = area;

        // The returned node is the switch for assistive technologies and UI automation, as WinUI's whole ToggleSwitch is
        // its automation element: named by the header, and taking .AccessibleName, .TestId and the other modifiers an
        // application puts on what it got. The area inside takes the pointer, the keyboard and focus, which the tree
        // reports on the switch; it, its track and its "On"/"Off" text are no elements of their own.
        area.AccessibilityHidden();
        var semantics = new ToggleSwitchSemantics(area, isOn, stateText);
        return header is null
            ? Column(area).Semantics(semantics)
            : Column(header.Padding(bottom: 4).Style(ToggleSwitchStyles.Header), area).Semantics(semantics);
    }
}

/// <summary>
/// A toggle switch to assistive technologies: a switch, on or off, whose state text ("On", "Off") is its state
/// description; a click toggles it as a click on its area does, and focus goes to the area.
/// </summary>
internal sealed class ToggleSwitchSemantics(Node area, Func<bool> isOn, Func<string> stateText) : ISemanticBehaviour
{
    public void Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Switch) // WinUI: a button, "toggle switch", with the Toggle pattern.
            .RoleDescription(ControlStrings.Current.ToggleSwitchRole)
            .Toggled(isOn())
            .StateDescription(stateText())
            .Actions(SemanticActions.Click | SemanticActions.Focus);

    public bool Perform(Node node, in SemanticActionRequest request) => request.Action switch
    {
        SemanticAction.Click => area.InvokeClick(),
        SemanticAction.Focus => area.Focus(),
        _ => false,
    };
}

/// <summary>
/// The switch's track: lays out the knob from its animated size and position, which follow the switch's value and its
/// interaction state (hover, press, drag) and are retargeted when the track repaints for a change of either.
/// </summary>
internal sealed class ToggleSwitchTrack : Layout, IAnimator
{
    private static readonly Motion Resize = Motion.Milliseconds(83, Easing.FastOutSlowIn); // Source: ToggleSwitch_themeresources.xaml, the knob size storyboards (ControlFasterAnimationDuration).
    private static readonly Motion ResizeDisabled = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: ToggleSwitch_themeresources.xaml, the disabled knob storyboard (ControlNormalAnimationDuration).
    private static readonly Motion Slide = Motion.Milliseconds(367, Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1)); // Source: ToggleSwitch_themeresources.xaml 376-425, RepositionThemeAnimation on the knob: Windows' TAS_REPOSITION.

    private readonly StackLayout _knob;
    private readonly Func<bool> _isOn;
    private Track _size; // x: width, y: height.
    private Track _slide; // x: the knob's slot from the start edge, 0 (off) to 20 (on).
    private Vector4 _sizeTarget = new(12, 12, 0, 0);
    private float _slideTarget = float.NaN;
    private bool _dragging;
    private float _dragX;
    private AnimationClock? _clock;

    public ToggleSwitchTrack(StackLayout knob, Func<bool> isOn)
    {
        _knob = knob;
        _isOn = isOn;
        _size.Value = _sizeTarget;
        _slideTarget = Untracked() ? 20 : 0;
        _slide.Value = new Vector4(_slideTarget, 0, 0, 0);
        AddChild(knob);
        Binding<bool>.Start(this, isOn, static (n, _) => ((ToggleSwitchTrack)n).Retarget());
    }

    /// <summary>The node whose state the knob shows and that is dragged.</summary>
    public Node? Area { get; set; }

    /// <summary>The knob's size now, for tests.</summary>
    internal Size KnobSize => new(_size.Value.X, _size.Value.Y);

    /// <summary>The knob's slot from the start edge now, for tests.</summary>
    internal float KnobOffset => _slide.Value.X;


    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size own = constraints.Constrain(new Size(ToggleSwitchStyles.TrackWidth, ToggleSwitchStyles.TrackHeight));
        float w = _size.Value.X, h = _size.Value.Y;
        float slot = _slide.Value.X;
        bool on = Untracked();
        bool pressed = IsPressedNow;

        // The knob's centre is 9.5 px into its 20 px slot; pressed, it widens away from the end it rests against.
        float start = pressed ? (on ? slot + 17 - w : slot + 3) : slot + 9.5f - (w / 2);
        LayoutChild knob = children[0];
        knob.Measure(Constraints.Tight(new Size(w, h)));
        knob.Place(start, (own.Height - h) / 2); // Mirrored with the rest of the layout in right-to-left.
        return own;
    }

    /// <inheritdoc/>
    protected override void OnStateSourceChanged()
    {
        base.OnStateSourceChanged();
        Retarget();
    }

    /// <summary>Called when the switch's value or its interaction state changes: moves the knob's targets.</summary>
    private void Retarget()
    {
        bool on = Untracked();
        bool disabled = !IsEffectivelyEnabled;
        bool pressed = IsPressedNow;
        bool hovered = Area?.GetInteraction() is { IsHovered: true };
        Vector4 size = disabled ? new Vector4(12, 12, 0, 0) : pressed ? new Vector4(17, 14, 0, 0) : hovered ? new Vector4(14, 14, 0, 0) : new Vector4(12, 12, 0, 0);
        float slide = _dragging ? Math.Clamp(_dragX, 0, 20) : on ? 20 : 0;
        AnimationClock? clock = WindowHost is { IsShowing: true } host ? host.Clock : null;
        bool start = false;
        if (size != _sizeTarget)
        {
            _sizeTarget = size;
            if (clock is null || clock.ReducesMotion)
            {
                _size.Stop();
                _size.Value = size;
                InvalidateLayout();
            }
            else
            {
                _size.StartTween(_size.Value, size, disabled ? ResizeDisabled : Resize); // From the next frame.
                start = true;
            }
        }

        if (slide != _slideTarget)
        {
            _slideTarget = slide;
            if (_dragging || clock is null || clock.ReducesMotion)
            {
                _slide.Stop();
                _slide.Value = new Vector4(slide, 0, 0, 0);
                InvalidateLayout();
            }
            else
            {
                _slide.StartTween(_slide.Value, new Vector4(slide, 0, 0, 0), Slide);
                start = true;
            }
        }

        if (start)
        {
            _clock = clock;
            clock!.Add(this);
        }
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _size.Advance(now, reduceMotion) | _slide.Advance(now, reduceMotion);
        InvalidateLayout();
        if (!running)
            _knob.InvalidatePaint();
        return running;
    }

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        float marginY = (Bounds.Size.Height - _size.Value.Y) * 0.5f * context.Scale;
        bool fractionalMarginY = MathF.Abs(marginY - MathF.Round(marginY)) > 1e-3f;
        bool subpixel = _size.IsActive || _slide.IsActive || _dragging || fractionalMarginY;
        PaintContext.TransformState saved = context.PushAlignedVerticalCenter(Bounds.Size.Height, subpixel);
        base.PaintChildren(context);
        context.PopTransform(saved);
    }

    /// <summary>The drag behaviour of the switch's area: the knob follows the pointer; the release decides the value.</summary>
    internal void OnDrag(DragEventArgs e)
    {
        bool on = Untracked();
        float dx = IsRightToLeft ? -e.Total.X : e.Total.X;
        float x = (on ? 20 : 0) + dx;
        switch (e.Phase)
        {
            case DragPhase.Started:
            case DragPhase.Moved:
                _dragging = true;
                _dragX = x;
                Retarget();
                break;
            case DragPhase.Ended:
                _dragging = false;
                if (on ? x <= 10 : x >= 10)
                    (Area?.SemanticBehaviour as CheckableBehaviour)?.Toggle();
                break;
            default:
                _dragging = false;
                break;
        }

        Retarget();
    }

    /// <summary>Pressed, by the pointer or <c>Space</c>, or dragged: WinUI shows the pressed knob while dragging.</summary>
    private bool IsPressedNow => _dragging || Area?.GetInteraction() is { IsPressed: true } or { IsKeyPressed: true };

    private bool Untracked() => Reactive.Untracked(_isOn);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _size.Stop();
        _slide.Stop();
        _size.Value = _sizeTarget;
        _dragging = false;
        base.OnUnmount();
    }
}
