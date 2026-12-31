using Fuju.Controls;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Where a window's toasts are: the corner or the middle of an edge. See <see cref="Toast.Position"/>.</summary>
public enum ToastPosition : byte
{
    /// <summary>The bottom edge's end corner.</summary>
    BottomEnd,

    /// <summary>The bottom edge's start corner.</summary>
    BottomStart,

    /// <summary>The middle of the bottom edge.</summary>
    Bottom,

    /// <summary>The top edge's end corner.</summary>
    TopEnd,

    /// <summary>The top edge's start corner.</summary>
    TopStart,

    /// <summary>The middle of the top edge.</summary>
    Top, // The last one: ToastStack sizes by it.
}

/// <summary>A toast that was shown, to dismiss or change it; returned by <see cref="Toast.Show(ContentSlot, InfoBarSeverity, int, bool, ContentSlot?, ContentSlot?)"/>.</summary>
/// <remarks>Use it on the UI thread.</remarks>
public sealed class ToastHandle
{
    private readonly ToastStack.Item? _item; // None when the window had closed: nothing was shown.
    private InfoBarSeverity _severity;

    internal ToastHandle(ToastStack.Item? item, InfoBarSeverity severity)
    {
        _item = item;
        _severity = severity;
    }

    /// <summary>Whether the toast has gone, or is on its way out.</summary>
    public bool IsDismissed => _item is null || _item.IsDismissed;

    /// <summary>Its severity; setting it changes the icon and how a screen reader announces the toast.</summary>
    public InfoBarSeverity Severity
    {
        get => _severity;
        set
        {
            _severity = value;
            if (_item is { IsDismissed: false })
                _item.SetSeverity(value);
        }
    }

    /// <summary>Takes the toast away, or out of the queue if it is still waiting. Does nothing once it has gone.</summary>
    public void Dismiss()
    {
        if (_item is { IsDismissed: false })
            _item.Stack.Dismiss(_item);
    }
}

/// <summary>
/// Transient messages over a window that go away by themselves: <c>Toast.Show("Saved")</c>.
/// </summary>
/// <remarks>
/// <para>
/// WinUI has no toast control (its toasts are the system's notifications). This follows Fluent 2's written guidance for
/// Toast and, where the guidance is silent, the official implementation, Fluent UI React v9's <c>Toaster</c> and
/// <c>Toast</c>; where the two differ the guidance wins (sources and differences in <c>FluentTokens.md</c>, "Toast").
/// </para>
/// <para>
/// At the window's bottom end corner (or where <see cref="Position"/> says), 20 px from the side edge and 16 px from the
/// bottom or top; the newest at the edge, pushing the older ones towards the centre, 16 px apart; at most four shown (see
/// <see cref="Limit"/>), the rest waiting in order; each stays seven seconds,
/// counted from the end of its entrance while the window has keyboard focus and neither the pointer is over it nor
/// keyboard focus is inside it. A toast opens its space over 200 ms and then fades in over 400 ms; it leaves by fading
/// out over 400 ms and then closing its space over 200 ms. It is a neutral surface 292 px wide at the card's depth, with
/// the message semibold beside an icon in the severity's colour, and no close button unless asked for. Below the message
/// there may be a body (6 px below) and a footer of actions (16 px below, 14 px apart).
/// </para>
/// <para>
/// A toast is in an overlay of the window, not modal: presses beside it reach the window. It never takes focus itself
/// (toasts without actions are not keyboard stops, as the guidance says), though any focusable control inside it pauses
/// its timer while focused, and while focus is inside a toast <c>Delete</c> dismisses that toast and <c>Escape</c>
/// dismisses all toasts. A toast shown from a node, or from a handler, reads in the language and direction there.
/// Accessibility: each toast is a status announced when it appears, politely for information and
/// assertively for the other severities.
/// </para>
/// </remarks>
public static class Toast
{
    /// <summary>
    /// How long a toast stays, in milliseconds, by default. Source: Fluent 2's Toast guidance, "Timed dismissal" (seven seconds;
    /// Fluent UI's code defaults to 3000).
    /// </summary>
    public const int DefaultDurationMilliseconds = 7000;

    /// <summary>How many toasts are shown at once; the rest wait (Fluent 2's guidance: "Don't show more than four toasts in a toaster").</summary>
    public const int MaxShown = 4;

    private static int s_limit = MaxShown;

    /// <summary>Where toasts that say no place of their own are shown, in every window; <see cref="ToastPosition.BottomEnd"/> by default.</summary>
    public static ToastPosition Position { get; set; }

    /// <summary>How many toasts a window shows at once; <see cref="MaxShown"/> by default.</summary>
    public static int Limit
    {
        get => s_limit;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            s_limit = value;
        }
    }

    /// <summary>Shows a toast in the window whose code is running (a click handler's).</summary>
    /// <remarks>After an <c>await</c>, the toast goes to the original window if it is still open.
    /// If that window has closed, nothing is shown.</remarks>
    /// <returns>The toast, to dismiss or change it.</returns>
    /// <param name="message">The message.</param>
    /// <param name="severity">Its severity.</param>
    /// <param name="durationMilliseconds">How long it stays once shown.</param>
    /// <param name="closable">Whether it has a close button.</param>
    /// <param name="body">More text or content below the message, if any.</param>
    /// <param name="footer">
    /// Actions below the body, if any: content such as buttons, which a handler dismisses the toast from through the
    /// handle. A row of several keeps them 14 px apart with <c>.Gap(14)</c>.
    /// </param>
    /// <exception cref="InvalidOperationException">No window's code is running.</exception>
    public static ToastHandle Show(ContentSlot message, InfoBarSeverity severity = InfoBarSeverity.Informational, int durationMilliseconds = DefaultDurationMilliseconds,
        bool closable = false, ContentSlot? body = null, ContentSlot? footer = null) =>
        ShowHere(message, null, severity, durationMilliseconds, closable, body, footer);

    private static ToastHandle ShowHere(ContentSlot message, ToastPosition? position, InfoBarSeverity severity, int durationMilliseconds, bool closable,
        ContentSlot? body, ContentSlot? footer)
    {
        if (WindowHost.Current is not { } host)
        {
            if (Scope.CurrentScope is { IsDisposed: true })
                return new ToastHandle(null, severity);
            throw new InvalidOperationException("A toast is shown from code that runs in a window, such as a click handler; use Show(node, ...) elsewhere.");
        }

        return Show(host, host.FocusedNode ?? host.LastFocused, message, position, severity, durationMilliseconds, closable, body, footer);
    }

    /// <summary>Shows a toast in the window whose code is running, at a place of its own instead of <see cref="Position"/>.</summary>
    /// <returns>The toast, to dismiss or change it.</returns>
    /// <param name="message">The message.</param>
    /// <param name="position">Where it is shown. The toasts of each place stack there; <see cref="Limit"/> counts all of them.</param>
    /// <param name="severity">Its severity.</param>
    /// <param name="durationMilliseconds">How long it stays once shown.</param>
    /// <param name="closable">Whether it has a close button.</param>
    /// <param name="body">More text or content below the message, if any.</param>
    /// <param name="footer">Actions below the body, if any.</param>
    /// <exception cref="InvalidOperationException">No window's code is running.</exception>
    /// <example><c>Toast.Show("Copied", ToastPosition.Top)</c></example>
    public static ToastHandle Show(ContentSlot message, ToastPosition position, InfoBarSeverity severity = InfoBarSeverity.Informational,
        int durationMilliseconds = DefaultDurationMilliseconds, bool closable = false, ContentSlot? body = null, ContentSlot? footer = null) =>
        ShowHere(message, position, severity, durationMilliseconds, closable, body, footer);

    /// <summary>Shows a toast in the window a node is in.</summary>
    /// <returns>The toast, to dismiss or change it.</returns>
    public static ToastHandle Show(Node node, ContentSlot message, InfoBarSeverity severity = InfoBarSeverity.Informational, int durationMilliseconds = DefaultDurationMilliseconds,
        bool closable = false, ContentSlot? body = null, ContentSlot? footer = null) =>
        Show(HostOf(node), node, message, null, severity, durationMilliseconds, closable, body, footer);

    /// <summary>Shows a toast in the window a node is in, at a place of its own instead of <see cref="Position"/>.</summary>
    /// <returns>The toast, to dismiss or change it.</returns>
    public static ToastHandle Show(Node node, ContentSlot message, ToastPosition position, InfoBarSeverity severity = InfoBarSeverity.Informational,
        int durationMilliseconds = DefaultDurationMilliseconds, bool closable = false, ContentSlot? body = null, ContentSlot? footer = null) =>
        Show(HostOf(node), node, message, position, severity, durationMilliseconds, closable, body, footer);

    private static WindowHost HostOf(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.WindowHost ?? throw new InvalidOperationException("The node is in no window.");
    }

    private static ToastHandle Show(WindowHost host, Node? opener, ContentSlot message, ToastPosition? position, InfoBarSeverity severity, int durationMilliseconds, bool closable,
        ContentSlot? body, ContentSlot? footer)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMilliseconds);
        host = host.TopLevel;
        ToastStack stack = ToastStack.GetOrCreate(host);
        ToastStack.Item item = stack.Enqueue(
            new ToastStack.Item(stack, message, severity, durationMilliseconds * TimeSpan.TicksPerMillisecond, closable) { Body = body, Footer = footer, Position = position }, opener);
        return new ToastHandle(item, severity);
    }
}

/// <summary>
/// The looks of toasts. Fluent UI's toast is drawn with its web tokens; WinUI has none for a toast, so each is the WinUI
/// token of the same role (the mapping is Fuju's own; <c>FluentTokens.md</c>, "Toast").
/// </summary>
public static class ToastStyles
{
    private static Style? s_closeButton;

    /// <summary>The surface: <c>colorNeutralBackground1</c> (#FFFFFF, #292929) as <c>SolidBackgroundFillColorQuarternary</c> (#FFFFFF, #2C2C2C), Window in high contrast.</summary>
    public static readonly ColorToken Background = ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorQuarternary, HighContrastRole.Window);

    /// <summary>The 1 px border: <c>colorTransparentStroke</c>, transparent except in high contrast, where it is the text colour.</summary>
    public static readonly ColorToken Border = ColorToken.Define(Color.Transparent, Color.Transparent, HighContrastRole.WindowText);

    /// <summary>The message: <c>colorNeutralForeground1</c> as <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The close button: the action slot's <c>colorBrandForeground1</c> as <c>AccentTextFillColorPrimary</c>, Hotlight in high contrast.</summary>
    public static readonly ColorToken Action = ColorToken.DefineAlias(FluentColors.AccentTextFillColorPrimary, HighContrastRole.Hotlight);

    /// <summary>The informational icon: <c>colorNeutralForeground2</c> as <c>TextFillColorSecondary</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken InformationalIcon = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.Highlight);

    /// <summary>The success icon: <c>colorStatusSuccessForeground1</c> as <c>SystemFillColorSuccess</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SuccessIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorSuccess, HighContrastRole.Highlight);

    /// <summary>The warning icon: <c>colorStatusWarningForeground1</c> as <c>SystemFillColorCaution</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken WarningIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorCaution, HighContrastRole.Highlight);

    /// <summary>The error icon: <c>colorStatusDangerForeground1</c> as <c>SystemFillColorCritical</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken ErrorIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorCritical, HighContrastRole.Highlight);

    /// <summary>The icon's colour for a severity.</summary>
    public static ColorToken Icon(InfoBarSeverity severity) => severity switch
    {
        InfoBarSeverity.Success => SuccessIcon,
        InfoBarSeverity.Warning => WarningIcon,
        InfoBarSeverity.Error => ErrorIcon,
        _ => InformationalIcon,
    };

    internal static Style CloseButtonStyle => s_closeButton ??= FlyoutStyles.Freeze(new Style()
        .Background(FluentColors.SubtleFillColorTransparent)
        .Foreground(Action)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(FluentColors.SubtleFillColorSecondary))
        .Pressed(static s => s.Background(FluentColors.SubtleFillColorTertiary))
        .FocusVisible(static s => s.FocusVisual()));
}

/// <summary>
/// One toast's surface: Fluent UI's <c>Toast</c> with a <c>ToastTitle</c> (<c>useToastStyles.styles.ts</c>,
/// <c>useToastTitleStyles.styles.ts</c>): padding 12, radius 4 (<c>borderRadiusMedium</c>), a 1 px border, the card's
/// depth for <c>shadow8</c>; the 16 px icon 2 px down with 8 px after it, the message 14 / 20 semibold, the close button
/// 12 px after it.
/// </summary>
internal sealed class ToastNode : Layout
{
    private readonly Node? _closeButton;
    private readonly IconNode _icon;

    public ToastNode(InfoBarSeverity severity, ContentSlot message, ContentSlot? body, ContentSlot? footer, Action? close)
    {
        MessageContent = message;
        // Source: Fluent UI's ToastTitle (react-toast), the intent's icon at fontSize 16 in the intent's colour: InfoFilled,
        // CheckmarkCircleFilled, WarningFilled and DiamondDismissFilled (the official 20 px drawings, as Fluent UI's
        // resizable icons are), their cut-outs showing the toast's surface.
        _icon = UI.Icon(ToastGlyph(severity)).Width(16).Height(16);
        SetSeverity(severity);
        var row = new RowLayout();
        row.Add(UI.Stack(_icon).Padding(end: 8));
        Node title = Shown(message, FluentTextStyles.BodyStrong);
        Node? detail = null;
        if (body is null && footer is null)
        {
            row.Add(title.Grow());
        }
        else
        {
            // Source: Fluent UI's useToastBodyStyles and useToastFooterStyles: under the title, the body 6 px below, 14 px
            // regular; the footer 16 px below that.
            var column = new ColumnLayout();
            column.AlignItems(Align.Stretch);
            column.Add(title);
            if (body is not null)
            {
                detail = Shown(body, FluentTextStyles.Body);
                column.Add(UI.Stack(detail).Padding(top: 6));
            }

            if (footer is not null)
                column.Add(UI.Row(footer.ToNode()).Gap(14).Padding(top: 16));
            row.Add(column.Grow());
        }

        if (close is not null)
        {
            // Ours: Fluent UI's dismissal is an application-provided action in the title's action slot; a close glyph the
            // height of the title's line stands in for it.
            StackLayout button = UI.Stack(UI.Icon(Glyphs.Close)).AlignItems(Align.Center).Width(20).Height(20)
                .Style(ToastStyles.CloseButtonStyle)
                .Clickable(close)
                .Semantics(static s => s.Name(ControlStrings.Current.Close));
            _closeButton = button;
            row.Add(UI.Stack(button).Padding(start: 12));
        }

        row.AlignItems(Align.Baseline).Padding(12); // The icon and the close glyph centred on the title's first line.
        AddChild(row);
        this.Background(ToastStyles.Background).Border(1, ToastStyles.Border).CornerRadius(FluentMetrics.ControlCornerRadius)
            .Elevation(FluentElevation.Card).Foreground(ToastStyles.Foreground);
        this.BackgroundInsideBorder();
        this.OnControlKeyDown(OnKeyDown);

        // A status is not named by its content, and the announcement takes its name and description.
        FeedbackSlots.NameBy(this, message, title);
        if (body is not null && (body.IsText || body.Name is not null))
            Binding<string>.Start(this, () => body.Name!, static (n, v) => ((Node)n).AccessibleDescription(v));
    }

    private static Node Shown(ContentSlot slot, TextStyleToken style)
    {
        Node node = slot.ToNode(static t => t.Wrap());
        if (!slot.IsText)
            node = UI.Stack(node); // Its own styles stay: the toast's are those it inherits.
        return node.TextStyle(style);
    }

    /// <summary>The severity.</summary>
    public InfoBarSeverity Severity { get; private set; }

    internal void SetSeverity(InfoBarSeverity severity)
    {
        Severity = severity;
        _icon.IconPath = ToastGlyph(severity);
        _icon.Color(ToastStyles.Icon(severity));
    }

    /// <summary>The toast's icon for a severity: Fluent UI's, not the info bar's badge.</summary>
    internal static VectorPath ToastGlyph(InfoBarSeverity severity) => severity switch
    {
        InfoBarSeverity.Success => Glyphs.ToastSuccess,
        InfoBarSeverity.Warning => Glyphs.ToastWarning,
        InfoBarSeverity.Error => Glyphs.ToastError,
        _ => Glyphs.ToastInfo,
    };

    /// <summary>The message's text, or the name given with other content; empty for content without one.</summary>
    public string Message => MessageContent.Name ?? "";

    /// <summary>What the toast shows as its message.</summary>
    public ContentSlot MessageContent { get; }

    internal ToastStack.Item? StackItem { get; set; }

    internal void DisableFocusOnLeave()
    {
        this.Focusable(false);
        _closeButton?.Focusable(false);
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0)
            return;
        if (StackItem is not { IsLeaving: false } item)
            return;
        if (e.Key.Named == NamedKey.Delete)
        {
            item.Stack.Dismiss(item);
            e.Handled = true;
        }
        else if (e.Key.Named == NamedKey.Escape)
        {
            item.Stack.DismissAll();
            e.Handled = true;
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        StackItem?.SyncFocusWatchers();
        LayoutChild row = children[0];
        Size size = row.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, constraints.MinHeight, constraints.MaxHeight));
        row.Place(0, 0);
        return constraints.Constrain(size);
    }
}

/// <summary>A window's toasts: the overlay they are in, the ones shown and the ones waiting.</summary>
/// <remarks>
/// Values from Fluent UI React v9 (<c>microsoft/fluentui</c> at <c>bf336f64</c>, <c>packages/react-components/react-toast</c>)
/// unless Fluent 2's guidance says otherwise; see <c>FluentTokens.md</c>, "Toast".
/// </remarks>
internal sealed partial class ToastStack : Layout, IAnimator
{
    // Source: getPositionStyles.ts, the offset defaults for a corner position (horizontal 20, vertical 16).
    private const float HorizontalOffset = 20, VerticalOffset = 16;

    // Source: useToasterStyles.styles.ts, the toaster's width.
    private const float Width = 292;

    // Source: Fluent 2's guidance ("keep 16 pixels of space between them") and useToastContainerStyles.styles.ts (marginTop 16).
    private const float Gap = 16;

    // Source: CollapseDelayed (react-motion-components-preview Collapse.ts) with motionTokens.ts: the size over durationNormal
    // (200 ms), the opacity over durationSlower (400 ms) after durationNormal on entrance; the opacity first and the size
    // after durationSlower on exit; curveEasyEase for both.
    private const long SizeTicks = 200 * TimeSpan.TicksPerMillisecond, FadeTicks = 400 * TimeSpan.TicksPerMillisecond;
    private const long EnterFadeDelay = SizeTicks, ExitSizeDelay = FadeTicks, MotionTicks = SizeTicks + FadeTicks;
    private static readonly Easing EasyEase = Easing.CubicBezier(0.33f, 0, 0.67f, 1); // Source: motionTokens.ts, curveEasyEase.

    private const byte Entering = 0, Shown = 1, Leaving = 2;

    private static readonly WindowExtensionSlot<ToastStack> s_slot = new();
    private static readonly WindowExtensionSlot<HostHook> s_hookSlot = new();

    private readonly WindowHost _host;
    private readonly List<Item> _waiting = [];
    private readonly List<Item> _shown = [];
    private bool _windowBlurred;

    public static ToastStack? Find(WindowHost host) => host.GetExtension(s_slot);

    public static ToastStack GetOrCreate(WindowHost host) => host.GetOrCreateExtension(s_slot, static h => new ToastStack(h));

    public ToastStack(WindowHost host)
    {
        _host = host;
        _windowBlurred = !host.IsFocused;
        host.SetExtension(s_hookSlot, new HostHook(this));
        host.ShowOverlay(this, modal: false);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _host.CancelWake(this);
        _host.Clock.Remove(this);
        _host.SetExtension(s_hookSlot, null);
        _windowBlurred = false;
        for (int i = 0; i < _shown.Count; i++)
        {
            Item item = _shown[i];
            item.UnwatchAll();
            item.Scope?.Dispose();
            item.Hovered = false;
            item.FocusWithin = false;
            item.TimerPaused = false;
            item.Phase = Leaving;
        }

        foreach (Item item in _waiting)
            item.Phase = Leaving;
        _shown.Clear();
        _waiting.Clear();
    }

    /// <summary>The toasts shown now (including those entering and leaving), oldest first, for tests.</summary>
    internal int ShownCount => _shown.Count;

    /// <summary>The toasts waiting, for tests.</summary>
    internal int WaitingCount => _waiting.Count;


    public Item Enqueue(Item item, Node? opener)
    {
        item.Follow(opener);
        _waiting.Add(item);
        Pump();
        return item;
    }

    /// <summary>Shows waiting toasts while fewer than <see cref="Toast.Limit"/> are shown (Fluent UI's <c>createToaster</c>: a slot frees when a toast is removed).</summary>
    private void Pump()
    {
        bool added = false;
        while (_shown.Count < Toast.Limit && _waiting.Count > 0)
        {
            Item shown = _waiting[0];
            _waiting.RemoveAt(0);
            // The toast can outlive the caller or be requested after the caller has unmounted.
            shown.Scope = new Scope(_host.RootScope);
            ToastNode toast = shown.Scope.Run(shown.Build);
            toast.StackItem = shown;
            var probe = new HoverProbe(shown);
            toast.AttachFragment(probe);
            probe.InteractionStateFrom(toast);
            toast.SemanticBehaviour = shown;
            if (shown.Direction != LayoutDirection.Inherit)
                toast.Direction(shown.Direction);
            if (shown.Opener is { IsMounted: true } from)
            {
                Item item = shown;
                toast.Provide(UiLocale.Key, () => from.IsMounted ? UiLocale.At(from) : item.Language);
            }
            else if (shown.Opener is not null)
            {
                Item item = shown;
                toast.Provide(UiLocale.Key, () => item.Language);
            }
            shown.Node = toast;
            shown.Phase = Entering;
            shown.Start = -1;
            _shown.Add(shown);
            AddChild(toast);
            shown.SyncFocusWatchers();
            SyncFocusWithin(shown);
            added = true;
        }

        if (added)
            _host.Clock.Add(this);
    }

    internal void Dismiss(Item item)
    {
        if (item.Phase == Leaving)
            return;
        if (_waiting.Remove(item))
        {
            item.Phase = Leaving;
            return;
        }

        BeginLeaving(item);
        // Scrub already-leaving siblings from focus history so restoring focus never returns to an exiting toast.
        for (int i = 0; i < _shown.Count; i++)
        {
            Item other = _shown[i];
            if (other != item && other.Phase == Leaving && other.Node is { IsMounted: true } leaving &&
                !(_host.FocusedNode is { } f && leaving.IsAncestorOrSelf(f)))
            {
                _host.ReleaseSubtree(leaving, this);
            }
        }

        if (item.Node is { IsMounted: true } node && _host.FocusedNode is { } focused && node.IsAncestorOrSelf(focused))
            _host.ReleaseSubtree(node, this);
        Schedule();
        _host.Clock.Add(this);
    }

    /// <summary>Dismisses all shown toasts and clears any waiting toasts.</summary>
    internal void DismissAll()
    {
        foreach (Item waiting in _waiting)
            waiting.Phase = Leaving;
        _waiting.Clear();
        bool changed = false;
        for (int i = 0; i < _shown.Count; i++)
        {
            Item item = _shown[i];
            if (item.Phase == Leaving)
                continue;
            BeginLeaving(item);
            changed = true;
        }

        if (!changed)
            return;
        if (_host.FocusedNode is { } focused && IsAncestorOrSelf(focused))
            _host.ReleaseSubtree(this, null);
        Schedule();
        _host.Clock.Add(this);
    }

    private static void BeginLeaving(Item item)
    {
        item.Phase = Leaving;
        item.Start = -1;
        item.Due = 0;
        item.Remaining = 0;
        item.FocusWithin = false;
        item.TimerPaused = false;
        if (item.Node is ToastNode toast)
            toast.DisableFocusOnLeave();
    }

    /// <summary>The host window gained or lost keyboard focus: pause or resume all shown toast timers.</summary>
    private void OnWindowFocusChanged(bool focused)
    {
        bool blurred = !focused;
        if (_windowBlurred == blurred)
            return;
        _windowBlurred = blurred;
        for (int i = 0; i < _shown.Count; i++)
            UpdatePause(_shown[i]);
    }

    /// <summary>The pointer came onto a toast or left it: its timer pauses or resumes with the time it had left.</summary>
    private void OnHover(Item item, bool hovered)
    {
        if (item.Hovered == hovered)
            return;
        item.Hovered = hovered;
        UpdatePause(item);
    }

    /// <summary>Updates whether keyboard focus is inside a toast (the toast itself or any descendant).</summary>
    private void SyncFocusWithin(Item item) => SyncFocusWithin(item, _host.FocusedNode);

    private void SyncFocusWithin(Item item, Node? focused)
    {
        if (item.Phase == Leaving || item.Node is not { } node)
            return;
        bool focusWithin = focused is not null && node.IsAncestorOrSelf(focused);
        if (item.FocusWithin == focusWithin)
            return;
        item.FocusWithin = focusWithin;
        UpdatePause(item);
    }

    private void SyncFocusWithinAll()
    {
        if (_shown.Count == 0)
            return;
        Node? focused = _host.FocusedNode;
        for (int i = 0; i < _shown.Count; i++)
            SyncFocusWithin(_shown[i], focused);
    }

    private void UpdatePause(Item item)
    {
        if (item.Phase != Shown)
            return;

        // The time left is taken at the next frame: between frames the clock still shows the last one's time, which
        // may be long past for a toast that has been sitting still.
        if (item.IsPaused != item.TimerPaused)
            _host.Clock.Add(this);
    }

    private void Schedule()
    {
        long earliest = long.MaxValue;
        for (int i = 0; i < _shown.Count; i++)
        {
            Item item = _shown[i];
            if (item.Phase == Shown && !item.IsPaused)
                earliest = Math.Min(earliest, item.Due);
        }

        if (earliest != long.MaxValue)
            _host.WakeAt(this, TimeSpan.FromTicks(earliest));
        else
            _host.CancelWake(this);
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        long ticks = now.Ticks;
        bool moving = false, removed = false;
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            Item item = _shown[i];
            if (item.Phase == Shown)
            {
                if (item.IsPaused != item.TimerPaused)
                {
                    item.TimerPaused = item.IsPaused;
                    if (item.TimerPaused)
                        item.Remaining = Math.Max(0, item.Due - ticks);
                    else
                        item.Due = ticks + item.Remaining;
                }

                if (item.IsPaused || item.Due > ticks)
                    continue;
                BeginLeaving(item);
            }

            if (item.Start < 0)
                item.Start = ticks;
            // Reduced motion: Fluent UI's motion atoms take 1 ms (useAnimateAtoms.ts), so the change is immediate.
            long t = reduceMotion ? MotionTicks : ticks - item.Start;
            if (item.Phase == Entering)
            {
                Set(item, Progress(t, 0, SizeTicks), Progress(t, EnterFadeDelay, FadeTicks));
                if (t >= MotionTicks)
                {
                    // Fluent UI starts the timer once the toast is fully animated in (useToastContainer.ts, onMotionFinish).
                    item.Phase = Shown;
                    item.Due = ticks + item.Duration;
                    item.Remaining = item.Duration;
                    item.TimerPaused = item.IsPaused;
                    continue;
                }
            }
            else
            {
                Set(item, 1 - Progress(t, ExitSizeDelay, SizeTicks), 1 - Progress(t, 0, FadeTicks));
                if (t >= MotionTicks)
                {
                    _shown.RemoveAt(i);
                    item.UnwatchAll();
                    RemoveChildAt(IndexOfChild(item.Node!));
                    item.Scope!.Dispose();
                    removed = true;
                    continue;
                }
            }

            moving = true;
        }

        if (removed)
            Pump();
        for (int i = 0; i < _shown.Count && !moving; i++)
            moving = _shown[i].Phase != Shown;
        Schedule();
        return moving;
    }

    private static float Progress(long t, long delay, long duration) =>
        EasyEase.Evaluate(Math.Clamp((float)(t - delay) / duration, 0, 1));

    private void Set(Item item, float extent, float opacity)
    {
        if (item.Extent != extent)
        {
            item.Extent = extent;
            InvalidateLayout();
        }

        item.Opacity.Value = opacity;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size area = constraints.Constrain(new Size(constraints.MaxWidth, constraints.MaxHeight));
        float width = Math.Min(Width, Math.Max(0, area.Width - (2 * HorizontalOffset)));
        Span<float> taken = stackalloc float[(int)ToastPosition.Top + 1]; // From the edge inwards, at each place.
        for (int i = children.Count - 1; i >= 0; i--)
        {
            // The newest is last and nearest the window's edge. A toast entering or leaving takes only part of its height and
            // of the gap above it (Collapse animates the size and the whitespace together); it is transparent meanwhile.
            LayoutChild child = children[i];
            float extent = i < _shown.Count ? _shown[i].Extent : 1;
            ToastPosition position = (i < _shown.Count ? _shown[i].Position : null) ?? Toast.Position;
            bool top = position is ToastPosition.Top or ToastPosition.TopStart or ToastPosition.TopEnd;
            ref float used = ref taken[(int)position];
            Size s = child.Measure(new Constraints(width, width, 0, float.PositiveInfinity));
            float x = position switch // Start and end; the container mirrors them.
            {
                ToastPosition.TopStart or ToastPosition.BottomStart => HorizontalOffset,
                ToastPosition.Top or ToastPosition.Bottom => (area.Width - s.Width) / 2,
                _ => area.Width - HorizontalOffset - s.Width,
            };
            child.Place(x, top ? VerticalOffset + used : area.Height - VerticalOffset - used - s.Height);
            used += (s.Height + Gap) * extent;
        }

        return area;
    }

    /// <summary>Synchronises focus-within before the clock advances and tracks host window focus changes.</summary>
    private sealed class HostHook(ToastStack stack) : WindowExtension
    {
        public override void OnFrameStart(TimeSpan timestamp) => stack.SyncFocusWithinAll();

        public override void OnFocusChanged(bool focused) => stack.OnWindowFocusChanged(focused);
    }

    /// <summary>Follows a toast's hover state.</summary>
    private sealed class HoverProbe : Node
    {
        private readonly Item _item;

        public HoverProbe(Item item)
        {
            _item = item;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnStateSourceChanged() =>
            _item.Stack.OnHover(_item, Parent?.GetInteraction() is { IsHovered: true });
    }

    /// <summary>One toast.</summary>
    internal sealed partial class Item(ToastStack stack, ContentSlot message, InfoBarSeverity severity, long duration, bool closable)
    {
        private Action<bool>? _focusHandler;
        private Node? _watched0;
        private Node? _watched1;
        private List<Node>? _extraWatched;

        public ToastStack Stack { get; } = stack;

        public ContentSlot Message { get; } = message;

        public ContentSlot? Body { get; init; }

        public ContentSlot? Footer { get; init; }

        /// <summary>Its own place; the application's (<see cref="Toast.Position"/>) without one.</summary>
        public ToastPosition? Position { get; init; }

        public InfoBarSeverity Severity { get; private set; } = severity;

        public bool IsDismissed => Phase == Leaving;

        /// <summary>What it was shown from, whose language it follows.</summary>
        public Node? Opener { get; private set; }

        /// <summary>The language there when it was shown, for after the opener has gone.</summary>
        public UiLocale Language { get; private set; } = UiLocale.System;

        public LayoutDirection Direction { get; private set; }

        public void Follow(Node? opener)
        {
            if (opener is null)
                return;
            Opener = opener;
            Language = UiLocale.At(opener);
            for (Node? node = opener; node is not null; node = node.Parent)
            {
                if (node.FlowDirection != LayoutDirection.Inherit)
                {
                    Direction = node.FlowDirection;
                    break;
                }
            }
        }

        public void SetSeverity(InfoBarSeverity value)
        {
            Severity = value;
            if (Node is ToastNode toast)
            {
                toast.SetSeverity(value);
                toast.InvalidateSemantics();
            }
        }

        /// <summary>
        /// Whether a screen reader announces it assertively: every severity but information (Fluent 2's guidance, and
        /// Fluent UI's <c>intentPolitenessMap</c> in <c>useToastContainer.ts</c>).
        /// </summary>
        public bool IsAssertive => Severity != InfoBarSeverity.Informational;

        public long Duration { get; } = duration;

        public bool Closable { get; } = closable;

        public Signal<float> Opacity { get; } = new(0);

        public Scope? Scope { get; set; }

        public ToastNode Build() =>
            new ToastNode(Severity, Message, Body, Footer, Closable ? () => Stack.Dismiss(this) : null)
                .Opacity(() => Opacity.Value);

        public Node? Node { get; set; }

        public byte Phase { get; set; }

        public long Start { get; set; }

        public float Extent { get; set; }

        public long Due { get; set; }

        public long Remaining { get; set; }

        public bool Hovered { get; set; }

        public bool FocusWithin { get; set; }

        public bool IsLeaving => Phase == Leaving;

        public bool IsPaused => Hovered || FocusWithin || Stack._windowBlurred;

        /// <summary>Whether the timer's <see cref="Due"/> and <see cref="Remaining"/> were last frozen while paused.</summary>
        public bool TimerPaused { get; set; }

        private Action<bool> FocusHandler => _focusHandler ??= _ => Stack.SyncFocusWithin(this);

        public void SyncFocusWatchers()
        {
            if (Phase == Leaving || Node is not { } root)
                return;
            WatchSubtree(root);
        }

        public void UnwatchAll()
        {
            if (_focusHandler is not { } handler)
                return;
            Detach(_watched0, handler);
            Detach(_watched1, handler);
            _watched0 = null;
            _watched1 = null;
            if (_extraWatched is not null)
            {
                for (int i = 0; i < _extraWatched.Count; i++)
                    Detach(_extraWatched[i], handler);
                _extraWatched.Clear();
            }
        }

        private void WatchSubtree(Node node)
        {
            if (node == Node || node.IsFocusable)
                WatchNode(node);
            ReadOnlySpan<Node> children = node.Children;
            for (int i = 0; i < children.Length; i++)
                WatchSubtree(children[i]);
        }

        private void WatchNode(Node node)
        {
            if (node == _watched0 || node == _watched1)
                return;
            if (_extraWatched is not null)
            {
                for (int i = 0; i < _extraWatched.Count; i++)
                {
                    if (ReferenceEquals(_extraWatched[i], node))
                        return;
                }
            }

            if (_watched0 is null)
                _watched0 = node;
            else if (_watched1 is null)
                _watched1 = node;
            else
                (_extraWatched ??= []).Add(node);

            node.OnFocusChanged(FocusHandler);
        }

        private static void Detach(Node? node, Action<bool> handler)
        {
            node?.RemoveFocusChanged(handler);
        }
    }
}
