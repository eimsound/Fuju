using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>How serious an info bar's or a toast's message is; it picks the colours and the icon.</summary>
public enum InfoBarSeverity : byte
{
    /// <summary>Information: the accent colour.</summary>
    Informational,

    /// <summary>Success: green.</summary>
    Success,

    /// <summary>A warning: amber.</summary>
    Warning,

    /// <summary>An error: red.</summary>
    Error,
}

/// <summary>The looks of info bars, from WinUI's <c>InfoBar_themeresources.xaml</c>.</summary>
public static class InfoBarStyles
{
    private static Style? s_close;

    /// <summary><c>InfoBarBorderBrush</c>: <c>CardStrokeColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>The title and message: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The glyph on the icon's circle: <c>TextFillColorInverse</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken IconGlyph = ColorToken.DefineAlias(FluentColors.TextFillColorInverse, HighContrastRole.HighlightText);

    /// <summary>Backgrounds per severity (<c>SystemFillColor*Background</c>), Window in high contrast.</summary>
    public static readonly ColorToken InformationalBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorAttentionBackground, HighContrastRole.Window);

    /// <inheritdoc cref="InformationalBackground"/>
    public static readonly ColorToken SuccessBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorSuccessBackground, HighContrastRole.Window);

    /// <inheritdoc cref="InformationalBackground"/>
    public static readonly ColorToken WarningBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorCautionBackground, HighContrastRole.Window);

    /// <inheritdoc cref="InformationalBackground"/>
    public static readonly ColorToken ErrorBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorCriticalBackground, HighContrastRole.Window);

    /// <summary>The icon's circle per severity (<c>SystemFillColorAttention</c>, <c>Success</c>, <c>Caution</c>, <c>Critical</c>), Highlight in high contrast.</summary>
    public static readonly ColorToken InformationalIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorAttention, HighContrastRole.Highlight);

    /// <inheritdoc cref="InformationalIcon"/>
    public static readonly ColorToken SuccessIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorSuccess, HighContrastRole.Highlight);

    /// <inheritdoc cref="InformationalIcon"/>
    public static readonly ColorToken WarningIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorCaution, HighContrastRole.Highlight);

    /// <inheritdoc cref="InformationalIcon"/>
    public static readonly ColorToken ErrorIcon = ColorToken.DefineAlias(FluentColors.SystemFillColorCritical, HighContrastRole.Highlight);

    /// <summary>The background for a severity.</summary>
    public static ColorToken Background(InfoBarSeverity severity) => severity switch
    {
        InfoBarSeverity.Success => SuccessBackground,
        InfoBarSeverity.Warning => WarningBackground,
        InfoBarSeverity.Error => ErrorBackground,
        _ => InformationalBackground,
    };

    /// <summary>The icon's circle for a severity.</summary>
    public static ColorToken IconBackground(InfoBarSeverity severity) => severity switch
    {
        InfoBarSeverity.Success => SuccessIcon,
        InfoBarSeverity.Warning => WarningIcon,
        InfoBarSeverity.Error => ErrorIcon,
        _ => InformationalIcon,
    };

    /// <summary>The close button: 38 x 38, the subtle button's fills.</summary>
    public static Style CloseButton => s_close ??= ButtonStyles.Subtle;
}

/// <summary>
/// The severity badges, drawn as WinUI layers them: WinUI draws a circle (Segoe Fluent Icons U+F136, StatusCircleOuter)
/// in the severity's colour under a glyph (U+F13F info, F13E check mark, F13C exclamation mark, F13D cross) in the
/// glyph colour, at 16 px. The official icons are the circle with the symbol cut out (<see cref="Glyphs.InfoBadge"/> and
/// the others), so the badge is drawn in the severity's colour over a smaller disc in the glyph colour, which shows
/// through the cut-out symbol and is hidden under the circle's edge.
/// </summary>
internal static class InfoBarGlyphs
{
    /// <summary>The badge's side, in logical pixels: WinUI's <c>InfoBarIconFontSize</c>.</summary>
    public const float Size = 16;

    /// <summary>The disc under the badge: 12 px, inside the official badges' 14 px circle.</summary>
    public const float DiscSize = 12;

    public static VectorPath For(InfoBarSeverity severity) => severity switch
    {
        InfoBarSeverity.Success => Glyphs.SuccessBadge,
        InfoBarSeverity.Warning => Glyphs.WarningBadge,
        InfoBarSeverity.Error => Glyphs.ErrorBadge,
        _ => Glyphs.InfoBadge,
    };

    /// <summary>The badge of a severity: the disc in the glyph colour under the badge in the severity's colour.</summary>
    public static StackLayout Badge(InfoBarSeverity severity) => UI.Stack(
            UI.Stack().Width(DiscSize).Height(DiscSize).CornerRadius(DiscSize / 2).Background(InfoBarStyles.IconGlyph),
            UI.Icon(For(severity)).Width(Size).Height(Size).Color(InfoBarStyles.IconBackground(severity)))
        .AlignItems(Align.Center).Width(Size).Height(Size);
}

/// <summary>
/// An info bar: WinUI's <c>InfoBar</c>, an inline message of a severity with a title, a message, an optional action and
/// a close button. Made by <see cref="FluentUI.InfoBar(InfoBarSeverity, ContentSlot?, ContentSlot?, Func{bool}?, Action?, Node?, IconSlot?, bool)"/>.
/// </summary>
/// <remarks>
/// Accessibility: role status (WinUI's peer is a status bar), or alert for an error; named by its title (by its
/// message if it has no title), with the message as its description when it has a title.
/// </remarks>
public sealed partial class InfoBarNode : Layout
{
    private readonly IconNode? _badge;

    internal InfoBarNode(InfoBarSeverity severity, ContentSlot? title, ContentSlot? message, Node? action, Action? close,
        IconSlot? icon = null, bool isIconVisible = true)
    {
        Severity = severity;
        TitleContent = title;
        MessageContent = message;
        IconContent = icon;
        Node? circle = null;
        if (isIconVisible && icon is not null)
        {
            circle = UI.Icon(icon).Width(InfoBarGlyphs.Size).Height(InfoBarGlyphs.Size);
        }
        else if (isIconVisible)
        {
            StackLayout badge = InfoBarGlyphs.Badge(severity);
            _badge = (IconNode)badge.Children[1];
            circle = badge;
        }

        var panel = new InfoBarPanel();
        Node? titled = null, said = null;
        if (!FeedbackSlots.IsBlank(title))
        {
            titled = title!.ToNode(static t => t.Wrap());
            if (!title.IsText)
                titled = UI.Stack(titled);
            panel.Add(titled.FontWeight(600), default);
        }

        if (!FeedbackSlots.IsBlank(message))
        {
            said = message!.ToNode(static t => t.Wrap());
            panel.Add(said, new Point(12, 4));
        }

        if (action is not null)
        {
            // Shown again through its isOpen, a new bar takes the action from the closed one.
            if (action.Parent is InfoBarPanel { IsMounted: false } previous)
                previous.Release(action);
            panel.Add(action, new Point(16, 12));
        }

        var row = new RowLayout();
        if (circle is not null)
            row.Add(UI.Stack(circle).Padding(0, 16, 14, 16));
        row.Add(panel.Grow());
        if (close is not null)
        {
            // Named as in WinUI (the resource InfoBarCloseButtonName, "Close"; FluentTokens.md).
            StackLayout button = UI.Stack(UI.Icon(Glyphs.Close)).AlignItems(Align.Center).Width(38).Height(38)
                .Style(InfoBarStyles.CloseButton).Clickable(close).Semantics(static s => s.Name(ControlStrings.Current.Close));
            button.ContentPadding = default;
            row.Add(UI.Stack(button).Padding(5).AlignSelf(Align.Start)); // In the corner, not on the title's line.
        }

        // The icon's 48 px cell centred on the first line of the title or message.
        row.AlignItems(Align.Baseline).Padding(start: 16).MinHeight(48);
        AddChild(row);
        this.Background(InfoBarStyles.Background(severity)).Border(1, InfoBarStyles.Border).CornerRadius(FluentMetrics.ControlCornerRadius)
            .Foreground(InfoBarStyles.Foreground).FontSize(14);
        this.BackgroundInsideBorder();
        SemanticBehaviour = this;

        // A status takes its name and description from its title and message, not from all it holds.
        FeedbackSlots.NameBy(this, titled is null ? message : title, titled ?? said);
        if (titled is not null && said is not null && (message!.IsText || message.Name is not null))
            Binding<string>.Start(this, () => message.Name!, static (n, v) => ((Node)n).AccessibleDescription(v));
    }

    /// <summary>The severity.</summary>
    public InfoBarSeverity Severity { get; private set; }

    /// <summary>The title's text, or the name given with other content, if any.</summary>
    public string? Title => TitleContent?.Name;

    /// <summary>What the bar shows as its title, if anything.</summary>
    public ContentSlot? TitleContent { get; }

    /// <summary>The message's text, or the name given with other content, if any.</summary>
    public string? Message => MessageContent?.Name;

    /// <summary>What the bar shows as its message, if anything.</summary>
    public ContentSlot? MessageContent { get; }

    /// <summary>The icon given in place of the severity's badge, if any.</summary>
    public IconSlot? IconContent { get; }

    internal void SetSeverity(InfoBarSeverity severity)
    {
        if (severity == Severity)
            return;
        Severity = severity;
        if (_badge is not null)
        {
            _badge.IconPath = InfoBarGlyphs.For(severity);
            _badge.Color(InfoBarStyles.IconBackground(severity));
        }

        this.Background(InfoBarStyles.Background(severity));
        InvalidateSemantics();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, constraints.MinHeight, constraints.MaxHeight));
        row.Place(0, 0);
        return constraints.Constrain(size);
    }
}

/// <summary>
/// The info bar's text and action: in a row (title, message 12 px after, action 16 px after) when they fit beside each
/// other and none is taller than one line, else stacked (message 4 px and action 12 px below), as WinUI's
/// <c>InfoBarPanel</c> decides. Padding 14 above and 18 below in a column, 14 above and 18 below in a row too (WinUI's
/// vertical padding), 16 after.
/// </summary>
internal sealed class InfoBarPanel : Layout
{
    private readonly List<Point> _margins = []; // x: before the child in a row, y: above it in a column.

    /// <summary>Whether the last layout stacked the children, for tests.</summary>
    internal bool IsVertical { get; private set; }

    public void Add(Node child, Point margin)
    {
        AddChild(child);
        _margins.Add(margin);
    }

    /// <summary>Gives a child back (an action an earlier, closed bar held), so that a new bar can take it.</summary>
    public void Release(Node child)
    {
        int index = IndexOfChild(child);
        if (index < 0)
            return;
        RemoveChildAt(index);
        _margins.RemoveAt(index);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        const float top = 14, bottom = 18, end = 16, minHeight = 48;
        float available = constraints.HasBoundedWidth ? Math.Max(0, constraints.MaxWidth - end) : float.PositiveInfinity;

        // Each child is measured once, as wide as it may be: one that fits keeps its natural width, so a row of them
        // can be told from their sum; one that wraps is taller than a line and stacks them.
        Span<Size> sizes = children.Count <= 8 ? stackalloc Size[children.Count] : new Size[children.Count];
        float total = 0, tallest = 0;
        for (int i = 0; i < children.Count; i++)
        {
            Size s = children[i].Measure(new Constraints(0, available, 0, float.PositiveInfinity));
            sizes[i] = s;
            total += s.Width + (i > 0 ? _margins[i].X : 0);
            tallest = Math.Max(tallest, s.Height);
        }

        // WinUI: stacked when only one child is shown, when they do not fit side by side, or when the tallest (with its
        // 14 px top margin) is taller than the bar's 48 px minimum, as a wrapping title is.
        IsVertical = children.Count <= 1 || total > available + 0.01f || tallest + top > minHeight;
        if (IsVertical)
        {
            float width = 0, y = top;
            for (int i = 0; i < children.Count; i++)
            {
                if (i > 0)
                    y += _margins[i].Y;
                children[i].Place(0, y); // Arranged left to right; the container mirrors it.
                y += sizes[i].Height;
                width = Math.Max(width, sizes[i].Width);
            }

            return constraints.Constrain(new Size(width + end, y + bottom));
        }

        float x = 0;
        for (int i = 0; i < children.Count; i++)
        {
            if (i > 0)
                x += _margins[i].X;
            children[i].Place(x, top);
            x += sizes[i].Width;
        }

        return constraints.Constrain(new Size(x + end, top + tallest + bottom));
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// An info bar: WinUI's <c>InfoBar</c>. Shown while <paramref name="isOpen"/> holds (always, if it is
    /// <see langword="null"/>); its close button, if <paramref name="closed"/> is given, calls it so that the application
    /// closes it (WinUI sets <c>IsOpen</c> to false; here the application's state does).
    /// </summary>
    /// <param name="severity">The severity: colours and icon.</param>
    /// <param name="title">The title, semibold; none if empty.</param>
    /// <param name="message">The message; none if empty.</param>
    /// <param name="isOpen">Whether it is shown; tracked.</param>
    /// <param name="closed">Called when the close button is clicked; without it there is no close button.</param>
    /// <param name="action">A button after the message, if any.</param>
    /// <remarks>
    /// <para>
    /// Geometry from WinUI: at least 48 px high, 16 px before a 16 px icon (its severity glyph on a circle of the
    /// severity's colour, 16 px above and below, 14 px after), the 14 px title and message, a 38 x 38 close button 5 px
    /// from the corner, radius 4, a 1 px card border; the title and message in a row while they fit on one line, else
    /// stacked. It shows and hides at once, as in WinUI.
    /// </para>
    /// <para>The icons are the official Fluent badges (<see cref="Glyphs.InfoBadge"/> and the others), not WinUI's Segoe Fluent Icons font glyphs.</para>
    /// </remarks>
    /// <param name="icon">An icon in place of the severity's badge (WinUI's <c>IconSource</c>), if any.</param>
    /// <param name="isIconVisible">Whether it has an icon (WinUI's <c>IsIconVisible</c>).</param>
    public static Node InfoBar(InfoBarSeverity severity, ContentSlot? title, ContentSlot? message, Func<bool>? isOpen = null, Action? closed = null, Node? action = null,
        IconSlot? icon = null, bool isIconVisible = true)
    {
        if (isOpen is null)
            return new InfoBarNode(severity, title, message, action, closed, icon, isIconVisible);
        return Show(isOpen, () => new InfoBarNode(severity, title, message, action, closed, icon, isIconVisible));
    }

    /// <summary>
    /// An info bar whose severity follows a condition; otherwise
    /// <see cref="InfoBar(InfoBarSeverity, ContentSlot?, ContentSlot?, Func{bool}?, Action?, Node?, IconSlot?, bool)"/>.
    /// </summary>
    /// <param name="when">The condition; tracked.</param>
    /// <param name="severity">The severity while the condition holds.</param>
    /// <param name="otherwise">The severity while it does not.</param>
    /// <param name="title">The title, semibold; none if empty.</param>
    /// <param name="message">The message; none if empty.</param>
    /// <param name="isOpen">Whether it is shown; tracked.</param>
    /// <param name="closed">Called when the close button is clicked; without it there is no close button.</param>
    /// <param name="action">A button after the message, if any.</param>
    /// <param name="icon">An icon in place of the severity's badge, if any.</param>
    /// <param name="isIconVisible">Whether it has an icon.</param>
    public static Node InfoBar(Func<bool> when, InfoBarSeverity severity, InfoBarSeverity otherwise, ContentSlot? title, ContentSlot? message,
        Func<bool>? isOpen = null, Action? closed = null, Node? action = null, IconSlot? icon = null, bool isIconVisible = true)
    {
        ArgumentNullException.ThrowIfNull(when);
        InfoBarNode Make()
        {
            var bar = new InfoBarNode(Reactive.Untracked(when) ? severity : otherwise, title, message, action, closed, icon, isIconVisible);
            Binding<bool>.Start(bar, when, (n, v) => ((InfoBarNode)n).SetSeverity(v ? severity : otherwise));
            return bar;
        }

        return isOpen is null ? Make() : Show(isOpen, Make);
    }
}
