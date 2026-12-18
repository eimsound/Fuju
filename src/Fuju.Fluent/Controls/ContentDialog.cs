using Fuju.Controls;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Which button closed a dialog: <see cref="None"/>, <see cref="Primary"/> or <see cref="Secondary"/>.</summary>
/// <remarks>
/// A value type with three values rather than an enum. It was made one while <c>Dialog.Show</c> returned a task, because a
/// task of an enum made the enum reflectable under Native AOT, which kept <c>Enum</c>'s formatting and the reflection
/// metadata it reads (about 33 KB). <c>Dialog.Show</c> now returns its own awaitable, <see cref="ContentDialogOperation"/>.
/// Compare it with <c>==</c>.
/// </remarks>
public readonly struct ContentDialogResult : IEquatable<ContentDialogResult>
{
    private readonly byte _value;

    private ContentDialogResult(byte value) => _value = value;

    /// <summary>The close button, <c>Escape</c>, or the window closing.</summary>
    public static ContentDialogResult None => default;

    /// <summary>The primary button.</summary>
    public static ContentDialogResult Primary => new(1);

    /// <summary>The secondary button.</summary>
    public static ContentDialogResult Secondary => new(2);

    /// <inheritdoc/>
    public bool Equals(ContentDialogResult other) => _value == other._value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ContentDialogResult other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _value;

    /// <summary>Whether two results are the same.</summary>
    public static bool operator ==(ContentDialogResult left, ContentDialogResult right) => left._value == right._value;

    /// <summary>Whether two results differ.</summary>
    public static bool operator !=(ContentDialogResult left, ContentDialogResult right) => left._value != right._value;
}

/// <summary>Which of a dialog's buttons is its default: shown as the accent button and pressed by <c>Enter</c>.</summary>
public enum ContentDialogButton : byte
{
    /// <summary>None: <c>Enter</c> does nothing.</summary>
    None,

    /// <summary>The primary button.</summary>
    Primary,

    /// <summary>The secondary button.</summary>
    Secondary,

    /// <summary>The close button.</summary>
    Close,
}

/// <summary>What a dialog shows: WinUI's <c>ContentDialog</c> properties. Shown with <see cref="Dialog.Show(ContentDialog)"/>.</summary>
public sealed partial class ContentDialog
{
    /// <summary>The title, 20 px semibold, at most two lines; none if empty.</summary>
    public string? Title { get; init; }

    /// <summary>Creates the content below the title, each time the dialog is shown.</summary>
    public Func<Node>? Content { get; init; }

    /// <summary>The primary button's text; no primary button if empty.</summary>
    public string? PrimaryButtonText { get; init; }

    /// <summary>The secondary button's text; no secondary button if empty.</summary>
    public string? SecondaryButtonText { get; init; }

    /// <summary>The close button's text; no close button if empty (<c>Escape</c> still closes the dialog).</summary>
    public string? CloseButtonText { get; init; }

    internal bool LocalizeClose { get; init; }

    /// <summary>The default button. <see cref="ContentDialogButton.None"/> by default, as in WinUI.</summary>
    public ContentDialogButton DefaultButton { get; init; }

    /// <summary>Whether the primary button is enabled; tracked. Always, if <see langword="null"/>.</summary>
    public Func<bool>? IsPrimaryButtonEnabled { get; init; }

    /// <summary>Whether the secondary button is enabled; tracked. Always, if <see langword="null"/>.</summary>
    public Func<bool>? IsSecondaryButtonEnabled { get; init; }
}

/// <summary>The looks of dialogs, from WinUI's <c>ContentDialog_themeresources.xaml</c>.</summary>
public static class ContentDialogStyles
{
    private static Style? s_card, s_content, s_smoke;

    /// <summary><c>ContentDialogSmokeFill</c>: <c>SmokeFillColorDefault</c>; the window colour in high contrast (WinUI also makes it 80 % opaque there, which a system colour role cannot express).</summary>
    public static readonly ColorToken Smoke = ColorToken.DefineAlias(FluentColors.SmokeFillColorDefault, HighContrastRole.Window);

    /// <summary><c>ContentDialogBackground</c>: <c>SolidBackgroundFillColorBase</c>, Window in high contrast.</summary>
    public static readonly ColorToken Background = ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorBase, HighContrastRole.Window);

    /// <summary><c>ContentDialogTopOverlay</c>: <c>LayerFillColorAlt</c>, transparent in high contrast.</summary>
    public static readonly ColorToken TopOverlay = ColorToken.DefineAlias(FluentColors.LayerFillColorAlt, HighContrastRole.Transparent);

    /// <summary><c>ContentDialogBorderBrush</c>: <c>SurfaceStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary><c>ContentDialogSeparatorBorderBrush</c>: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Separator = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary><c>ContentDialogForeground</c>: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The smoke over the window.</summary>
    public static Style SmokeLayer => s_smoke ??= FlyoutStyles.Freeze(new Style().Background(Smoke));

    /// <summary>The dialog: its fill inside a 1 px border, radius 8, depth 128.</summary>
    public static Style Card => s_card ??= FlyoutStyles.Freeze(new Style()
        .Background(Background)
        .Border(1, Border)
        .Foreground(Foreground)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .Elevation(FluentElevation.Dialog));

    /// <summary>The content area: the top overlay fill, its 1 px bottom separator; the top corners rounded with the card's.</summary>
    public static Style ContentArea => s_content ??= FlyoutStyles.Freeze(new Style()
        .Background(TopOverlay)
        .BorderColor(Separator)
        .CornerRadius(new CornerRadii(7, 7, 0, 0)));
}

/// <summary>
/// Modal dialogs inside a window: <c>var result = await Dialog.Show(new ContentDialog { ... })</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where.</b> As in WinUI, a dialog is drawn inside its window, not as a window or popup of its own: it is an overlay
/// layer of the window (see <c>WindowHost</c>'s overlays) that covers the whole content with the smoke and centres the
/// dialog on it. It is confined to the window, moves and resizes with it, needs nothing from the platform beyond the
/// window itself (so it works where popups are unavailable, on Wayland and the web alike), and its modality is the
/// core's: every pointer event that reaches the window goes to the overlay, <c>Tab</c> cycles inside the dialog and the
/// window's shortcuts outside it are inactive. Popups the window has open stay above it.
/// </para>
/// <para>
/// <b>Look.</b> 320 to 548 px wide and 184 to 756 px high; the content area with 24 px padding and a separator below it;
/// the title 20 px semibold, 12 px above the content; the buttons in a 24 px padded command area, equal widths 8 px apart,
/// a single button in the end half; the default button in the accent style. It shows by scaling from 1.05 to 1 over
/// 250 ms (fast out slow in) while the smoke and dialog fade in over 83 ms, and hides by scaling to 1.05 over 167 ms
/// while fading out over 83 ms (WinUI's <c>DialogShowingStates</c>).
/// </para>
/// <para>
/// <b>Keyboard and focus.</b> Focus goes to the first focusable node of the content, else the default button, else the
/// first button, and comes back where it was when the dialog closes. <c>Enter</c> presses the default button if it is
/// enabled; <c>Escape</c> presses the close button, or closes with <see cref="ContentDialogResult.None"/>. One dialog at a
/// time per window, as in WinUI: showing a second while one is open fails.
/// </para>
/// <para>
/// Accessibility: the overlay is a dialog (role dialog, modal), named by its title; its buttons are buttons (Invoke);
/// the rest of the window is inert while it is shown.
/// </para>
/// </remarks>
public static class Dialog
{
    /// <summary>Shows a dialog in the window whose code is running (a click handler's), and completes when it closes.</summary>
    /// <remarks>After an <c>await</c>, the dialog goes to the original window. If that window has
    /// closed, the operation completes immediately with <see cref="ContentDialogResult.None"/>.</remarks>
    /// <exception cref="InvalidOperationException">No window's code is running, or the window shows a dialog already.</exception>
    public static ContentDialogOperation Show(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (WindowHost.Current is not { } host)
        {
            if (Scope.CurrentScope is { IsDisposed: true })
            {
                var closed = new ContentDialogOperation();
                closed.Complete(ContentDialogResult.None);
                return closed;
            }

            throw new InvalidOperationException("A dialog is shown from code that runs in a window, such as a click handler; use Show(node, dialog) elsewhere.");
        }

        return Show(host, dialog, host.FocusedNode ?? host.LastFocused);
    }

    /// <summary>Shows a dialog in the window a node is in.</summary>
    /// <exception cref="InvalidOperationException">The node is in no window, or the window shows a dialog already.</exception>
    public static ContentDialogOperation Show(Node node, ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(dialog);
        WindowHost host = node.WindowHost ?? throw new InvalidOperationException("The node is in no window.");
        return Show(host, dialog, node);
    }

    private const string DefaultCloseText = "\0";

    /// <summary>Shows a dialog with a title, a text and buttons. An omitted <paramref name="close"/> uses <see cref="ControlStrings.Close"/>.</summary>
    public static ContentDialogOperation Show(string title, string text, string? primary = null, string? secondary = null, string? close = DefaultCloseText,
        ContentDialogButton defaultButton = ContentDialogButton.None) =>
        Show(new ContentDialog
        {
            Title = title,
            Content = () => UI.Text(text).Wrap(),
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary,
            CloseButtonText = close,
            LocalizeClose = close == DefaultCloseText,
            DefaultButton = defaultButton,
        });

    private static ContentDialogOperation Show(WindowHost host, ContentDialog dialog, Node? opener)
    {
        host = host.TopLevel;
        if (host.IsClosed)
            throw new InvalidOperationException("The window is closed.");
        if (host.GetExtension(ShownDialog.Slot) is not null)
            throw new InvalidOperationException("The window shows a dialog already; WinUI allows one at a time.");
        var shown = new ShownDialog(host, dialog, opener);
        return shown.Operation;
    }
}

/// <summary>
/// A dialog being shown, to <c>await</c> for its result: <c>var result = await Dialog.Show(...)</c>. The code after the
/// <c>await</c> runs on the UI thread, after the event that closed the dialog.
/// </summary>
/// <remarks>
/// Its own awaitable rather than a <c>Task</c>, so that an application that shows dialogs from synchronous handlers does
/// not carry the task machinery (tasks bring the thread pool, about 200 KB under Native AOT); awaiting it from an
/// asynchronous method works as awaiting a task does. It can be awaited once.
/// </remarks>
public sealed class ContentDialogOperation
{
    private Action? _continuation;

    internal ContentDialogOperation()
    {
    }

    /// <summary>Whether the dialog has closed.</summary>
    public bool IsCompleted { get; private set; }

    /// <summary>The button that closed it; <see cref="ContentDialogResult.None"/> until it has.</summary>
    public ContentDialogResult Result { get; private set; }

    /// <summary>For <c>await</c>.</summary>
    public Awaiter GetAwaiter() => new(this);

    internal void Complete(ContentDialogResult result)
    {
        if (IsCompleted)
            return;
        Result = result;
        IsCompleted = true;
        Action? continuation = _continuation;
        _continuation = null;
        continuation?.Invoke();
    }

    /// <summary>What <c>await</c> uses.</summary>
    public readonly struct Awaiter : System.Runtime.CompilerServices.ICriticalNotifyCompletion
    {
        private readonly ContentDialogOperation _operation;

        internal Awaiter(ContentDialogOperation operation) => _operation = operation;

        /// <summary>Whether the dialog has closed.</summary>
        public bool IsCompleted => _operation.IsCompleted;

        /// <summary>The result.</summary>
        public ContentDialogResult GetResult() => _operation.Result;

        /// <inheritdoc/>
        public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

        /// <inheritdoc/>
        public void UnsafeOnCompleted(Action continuation)
        {
            if (_operation.IsCompleted)
            {
                continuation();
                return;
            }

            if (_operation._continuation is not null)
                throw new InvalidOperationException("A dialog's result can be awaited once.");

            // Resume through the original context even if the caller unmounted while the dialog was open.
            SynchronizationContext? context = SynchronizationContext.Current;
            _operation._continuation = context is null ? continuation : () => context.Post(static c => ((Action)c!)(), continuation);
        }
    }
}

/// <summary>One dialog on screen.</summary>
internal sealed class ShownDialog : IAnimator
{
    internal static readonly WindowExtensionSlot<ShownDialog> Slot = new();

    private static readonly Motion ShowScale = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: ContentDialogOpenCloseThemeTransition, s_OpenScaleDuration and cubic-bezier(0,0,0,1).

    private readonly WindowHost _host;
    private readonly ContentDialog _dialog;
    private readonly ContentDialogOperation _operation = new();
    private readonly Signal<bool> _closing = new(false);
    private readonly StackLayout _root;
    private readonly Scope _scope;
    private StackLayout? _primary, _secondary, _close;
    private bool _removed;
    private bool _completing;
    private long _removeAt;
    private readonly Node? _previousFocus;

    public ShownDialog(WindowHost host, ContentDialog dialog, Node? opener)
    {
        _host = host;
        _dialog = dialog;
        _previousFocus = host.FocusedNode ?? host.LastFocused; // A button whose handler awaits is disabled and has lost focus.
        _scope = new Scope(host.RootScope);
        // An overlay has no parent in the content tree. Follow the subtree that opened the dialog.
        Node? source = opener ?? host.Root;
        _root = _scope.Run(() =>
        {
            StackLayout root = Build();
            if (source is not null)
                root.Provide(UiLocale.Key, () => source.IsMounted ? UiLocale.At(source) : UiLocale.System);
            return root;
        });

        host.SetExtension(Slot, this);
        // The window's dialog, in the window's theme: of what opened it, it takes the language (above) and the direction.
        for (Node? node = source; node is not null; node = node.Parent)
        {
            if (node.FlowDirection != LayoutDirection.Inherit)
            {
                _root.Direction(node.FlowDirection);
                break;
            }
        }

        host.ShowOverlay(_root, modal: true);
        FocusFirst();
    }

    public ContentDialogOperation Operation => _operation;


    private StackLayout Build()
    {
        ContentDialog d = _dialog;
        var content = new ColumnLayout();
        if (!string.IsNullOrEmpty(d.Title))
            content.Add(UI.Stack(UI.Text(d.Title).FontSize(20).FontWeight(600).Wrap().MaxLines(2)).Padding(bottom: 12));
        if (d.Content is { } make)
            content.Add(make() ?? throw new InvalidOperationException("A dialog's content was null."));
        content.Padding(24).FontSize(14).AlignItems(Align.Stretch).Grow();

        ScrollViewNode scroll = UI.ScrollView(content);
        scroll.Style(ContentDialogStyles.ContentArea);
        Node? commands = Commands();
        if (commands is not null)
            scroll.BorderWidths = new Insets(0, 0, 0, 1);
        else
            scroll.CornerRadii = new CornerRadii(7, 7, 7, 7);

        var card = new CardLayout();
        card.ClipsContent = true;
        card.Add(scroll);
        if (commands is not null)
            card.Add(commands);
        card.Style(ContentDialogStyles.Card)
            .MinWidth(320).MaxWidth(548).MinHeight(184).MaxHeight(756)
            .Enter(static s => s.Scale(1.05f), FluentMotion.ControlNormal)
            .Scale(() => _closing.Value ? 1.05f : 1)
            .Transition(StyleProperties.Scale, FluentMotion.ControlFast);
        ((Node)card).Focusable(false);

        StackLayout root = UI.Stack(card).AlignItems(Align.Center).Style(ContentDialogStyles.SmokeLayer)
            .Enter(static s => s.Opacity(0), FluentMotion.ControlFaster)
            .Opacity(() => _closing.Value ? 0 : 1)
            .Transition(StyleProperties.Opacity, FluentMotion.ControlFaster)
            .Focusable().TabStop(false)
            .FocusScope(contain: true);
        root.OnControlKeyDown(OnKey);
        var probe = new UnmountProbe(this);
        root.AttachFragment(probe);
        root.SemanticBehaviour = _dialog;
        return root;
    }

    private Node? Commands()
    {
        ContentDialog d = _dialog;
        if (!string.IsNullOrEmpty(d.PrimaryButtonText))
            _primary = CommandButton(d.PrimaryButtonText, ContentDialogButton.Primary, ContentDialogResult.Primary, d.IsPrimaryButtonEnabled);
        if (!string.IsNullOrEmpty(d.SecondaryButtonText))
            _secondary = CommandButton(d.SecondaryButtonText, ContentDialogButton.Secondary, ContentDialogResult.Secondary, d.IsSecondaryButtonEnabled);
        if (!string.IsNullOrEmpty(d.CloseButtonText))
            _close = CommandButton(d.CloseButtonText, ContentDialogButton.Close, ContentDialogResult.None, null);

        var row = new RowLayout();
        int count = (_primary is null ? 0 : 1) + (_secondary is null ? 0 : 1) + (_close is null ? 0 : 1);
        if (count == 0)
            return null;
        if (count == 1)
            row.Add(UI.Spacer().Grow()); // A single button sits in the end half.
        if (_primary is not null)
            row.Add(_primary.Grow());
        if (_secondary is not null)
            row.Add(_secondary.Grow());
        if (_close is not null)
            row.Add(_close.Grow());
        return row.Gap(8).Padding(24).AlignItems(Align.Stretch);
    }

    private StackLayout CommandButton(string text, ContentDialogButton which, ContentDialogResult result, Func<bool>? enabled)
    {
        TextNode label = which == ContentDialogButton.Close && _dialog.LocalizeClose
            ? UI.Text(static () => ControlStrings.Current.Close) : UI.Text(text);
        StackLayout button = UI.Stack(label)
            .AlignItems(Align.Center)
            .Style(_dialog.DefaultButton == which ? ButtonStyles.Accent : ButtonStyles.Standard)
            .Clickable(() => Close(result));
        if (enabled is not null)
            button.Enabled(enabled);
        return button;
    }

    private StackLayout? DefaultButtonNode => _dialog.DefaultButton switch
    {
        ContentDialogButton.Primary => _primary,
        ContentDialogButton.Secondary => _secondary,
        ContentDialogButton.Close => _close,
        _ => null,
    };

    private void FocusFirst()
    {
        // The first focusable node of the content, else the default button, else the first button.
        Node? card = _root.Children[0];
        Node? content = card.Children[0];
        if (FirstFocusable(content) is { } first && first.Focus())
            return;
        if (DefaultButtonNode is { } button && button.Focus())
            return;
        foreach (StackLayout? b in new[] { _primary, _secondary, _close })
        {
            if (b is not null && b.Focus())
                return;
        }

        _root.Focus();
    }

    private static Node? FirstFocusable(Node node)
    {
        foreach (Node child in node.Children)
        {
            if (!child.IsVisible || !child.IsEnabled)
                continue;
            if (!child.IsFragment && child.IsTabStop)
                return child;
            if (FirstFocusable(child) is { } inner)
                return inner;
        }

        return null;
    }

    private void OnKey(KeyEventArgs e)
    {
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0 || e.IsRepeat)
            return;
        if (e.Key.Named == NamedKey.Escape)
        {
            Close(ContentDialogResult.None); // The close button's result, whether it is there, enabled or not.
            e.Handled = true;
        }
        else if (e.Key.Named == NamedKey.Enter && DefaultButtonNode is { } button)
        {
            if (button.IsEffectivelyEnabled)
                button.InvokeClick();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Closes the dialog with a result: the operation completes once the current event has been handled, and the dialog
    /// plays its exit and goes.
    /// </summary>
    public void Close(ContentDialogResult result)
    {
        if (_completing)
            return;
        _completing = true;
        _host.AppWindow.Post(() => _operation.Complete(result)); // The awaiting code goes on after this event, not inside it.
        _host.SetExtension(Slot, null);
        if (_removed)
            return;
        _host.SetOverlayPassive(_root);
        // Removed after its exit (or, without motion, at the next frame, by when the handler that showed it has finished
        // and its button can take focus again).
        bool still = _host.Clock.ReducesMotion;
        if (!still)
            _closing.Value = true;

        // The dialog stays on the clock until it goes, rather than sleeping: its exit is an animation, so the window draws
        // frames through it anyway, and whatever waits for animations to end (Fuju.Testing's RunAnimations) sees it out.
        _removeAt = _host.Clock.Now.Ticks + (TimeSpan.FromMilliseconds(still ? 0 : 167)).Ticks; // Source: s_CloseScaleDuration, the longest part of the close.
        _host.Clock.Add(this);
    }

    private void Remove()
    {
        if (_removed)
            return;
        _removed = true;
        _host.RemoveOverlay(_root);
        _scope.Dispose();

        // Focus goes back to what had it, as WinUI does, unless it has gone somewhere since; the history could not take it
        // there if it was disabled while the dialog was shown (an asynchronous button is, while its handler awaits).
        if (_previousFocus is { IsMounted: true } previous && (_host.FocusedNode is null || _host.FocusedNode == previous))
            previous.Focus();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (now.Ticks < _removeAt && !_removed)
            return true;
        Remove();
        return false;
    }

    /// <summary>
    /// The card: the scrolled content above the command area, as tall as both need between the card's minimum and maximum
    /// height (WinUI sizes a dialog to its content within <c>ContentDialogMinHeight</c> and <c>ContentDialogMaxHeight</c>).
    /// The command area takes its own height first; the content gets the rest, scrolling when it needs more, and any height
    /// the minimum adds goes to the content area, so the commands stay at the bottom. Both fill the card's width.
    /// </summary>
    private sealed class CardLayout : Layout
    {
        public void Add(Node child) => AddChild(child);

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            float width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : constraints.MinWidth;
            float commands = 0;
            if (children.Count > 1)
                commands = children[1].Measure(new Constraints(width, width, 0, float.PositiveInfinity)).Height;

            float max = MathF.Max(0, constraints.MaxHeight - commands);
            float min = MathF.Min(max, MathF.Max(0, constraints.MinHeight - commands));
            float content = children.Count > 0 ? children[0].Measure(new Constraints(width, width, min, max)).Height : 0;
            if (children.Count > 0)
                children[0].Place(0, 0);
            if (children.Count > 1)
                children[1].Place(0, content);
            return new Size(width, content + commands);
        }
    }

    /// <summary>The window closed under the dialog: it completes with <see cref="ContentDialogResult.None"/>.</summary>
    private sealed class UnmountProbe : Node
    {
        private readonly ShownDialog _dialog;

        public UnmountProbe(ShownDialog dialog)
        {
            _dialog = dialog;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            _dialog._removed = true;
            _dialog.Close(ContentDialogResult.None);
        }
    }
}
