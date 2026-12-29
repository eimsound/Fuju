using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Where a targeted <see cref="TeachingTipNode"/> opens relative to its target.</summary>
public enum TeachingTipPlacement : byte
{
    /// <summary>Chooses a placement automatically (above the target by default, flipping if needed).</summary>
    Auto,

    /// <summary>Above the target, centred horizontally.</summary>
    Top,

    /// <summary>Below the target, centred horizontally.</summary>
    Bottom,

    /// <summary>On the start side of the target, centred vertically.</summary>
    Start,

    /// <summary>On the end side of the target, centred vertically.</summary>
    End,

    /// <summary>Above the target, aligned with its start edge.</summary>
    TopStart,

    /// <summary>Above the target, aligned with its end edge.</summary>
    TopEnd,

    /// <summary>Below the target, aligned with its start edge.</summary>
    BottomStart,

    /// <summary>Below the target, aligned with its end edge.</summary>
    BottomEnd,
}

/// <summary>Whether a targeted <see cref="TeachingTipNode"/> displays a directional tail pointing towards its target.</summary>
public enum TeachingTipTailVisibility : byte
{
    /// <summary>Shown when targeted and collapsed when untargeted.</summary>
    Auto,

    /// <summary>Shown when targeted (ignored when untargeted).</summary>
    Visible,

    /// <summary>Always hidden.</summary>
    Collapsed,
}

/// <summary>
/// The looks, dimensions and tokens of <see cref="FluentUI.TeachingTip"/>, matching WinUI 3's <c>TeachingTip</c>.
/// </summary>
public static class TeachingTipStyles
{
    private static Style? s_presenter;

    /// <summary>The minimum width of a teaching tip card, in logical pixels.</summary>
    public const float MinWidth = 320;

    /// <summary>The maximum width of a teaching tip card, in logical pixels.</summary>
    public const float MaxWidth = 336;

    /// <summary>The base width of the directional tail, in logical pixels.</summary>
    public const float TailWidth = 14;

    /// <summary>The protrusion height of the directional tail, in logical pixels.</summary>
    public const float TailHeight = 8;

    /// <summary>The side length of the subtle header close button, in logical pixels.</summary>
    public const float CloseButtonSize = 32;

    /// <summary>The side length of the leading icon, in logical pixels.</summary>
    public const float IconSize = 20;

    /// <summary>The inner padding of the teaching tip body, in logical pixels.</summary>
    public const float ContentPadding = 16;

    /// <summary>The margin from the bottom edge of the host window when untargeted, in logical pixels.</summary>
    public const float UntargetedMargin = 16;

    /// <summary>The teaching tip surface background (<see cref="FlyoutStyles.Background"/>).</summary>
    public static readonly ColorToken Background = FlyoutStyles.Background;

    /// <summary>The teaching tip 1 px border (<see cref="FlyoutStyles.Border"/>).</summary>
    public static readonly ColorToken Border = FlyoutStyles.Border;

    /// <summary>The teaching tip primary text (<see cref="FlyoutStyles.Foreground"/>).</summary>
    public static readonly ColorToken Foreground = FlyoutStyles.Foreground;

    /// <summary>The subtitle text colour: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SubtitleForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>The teaching tip card style: flyout fill, 1 px border, overlay corner radius (8) and flyout elevation.</summary>
    public static Style Presenter => s_presenter ??= FlyoutStyles.Freeze(new Style()
        .Background(Background)
        .Border(1, Border)
        .Foreground(Foreground)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .Elevation(FluentElevation.Flyout));

    /// <summary>The subtle close button style in the top-end corner (<see cref="ButtonStyles.Subtle"/>).</summary>
    public static Style CloseButton => ButtonStyles.Subtle;
}

/// <summary>
/// A non-modal contextual callout or instructional tip: WinUI's <c>TeachingTip</c>, shown in an overlay popup
/// either pointing at a <see cref="Target"/> with an optional directional tail or anchored at the bottom centre of
/// the host window. Made by <see cref="FluentUI.TeachingTip"/> or <see cref="FluentModifiers.TeachingTip{T}"/>.
/// </summary>
public sealed partial class TeachingTipNode : Node
{
    private readonly Node? _heroContent;
    private readonly IconSlot? _icon;
    private readonly ContentSlot? _actionButtonContent;
    private readonly Action? _onActionClick;
    private readonly ContentSlot? _closeButtonContent;
    private readonly Action? _onCloseClick;
    private readonly Func<bool>? _isOpen;
    private readonly Action? _onClosed;
    private readonly Signal<bool> _ownOpen = new(false);
    private readonly Signal<bool> _dismissed = new(false);
    private readonly Signal<Rect> _untargetedAnchor = new(default);
    private bool _wasOpen;

    internal TeachingTipNode(
        Node? target,
        ContentSlot? title,
        ContentSlot? subtitle,
        Node? heroContent,
        IconSlot? icon,
        ContentSlot? actionButtonContent,
        Action? onActionClick,
        ContentSlot? closeButtonContent,
        Action? onCloseClick,
        TeachingTipPlacement placement,
        TeachingTipTailVisibility tailVisibility,
        bool isLightDismissEnabled,
        Func<bool>? isOpen,
        Action? onClosed)
    {
        Target = target;
        TitleContent = title;
        SubtitleContent = subtitle;
        _heroContent = heroContent;
        _icon = icon;
        _actionButtonContent = actionButtonContent;
        _onActionClick = onActionClick;
        _closeButtonContent = closeButtonContent;
        _onCloseClick = onCloseClick;
        Placement = placement;
        TailVisibility = tailVisibility;
        IsLightDismissEnabled = isLightDismissEnabled;
        _isOpen = isOpen;
        _onClosed = onClosed;

        MarkAsFragment();

        bool hasTail = target is not null && tailVisibility != TeachingTipTailVisibility.Collapsed;
        PopupOptions options;
        if (target is null)
        {
            options = new PopupOptions
            {
                Direction = PopupDirection.Above,
                Align = PopupAlign.Center,
                Gap = TeachingTipStyles.UntargetedMargin,
                Margin = FlyoutStyles.SurfaceMargin,
                Adjustments = PopupAdjustments.Slide | PopupAdjustments.Shrink,
                LightDismiss = isLightDismissEnabled,
                TakesKeyboard = isLightDismissEnabled,
                AnchorRect = () => _untargetedAnchor.Value,
                Offset = UntargetedOffset,
                Dismissed = OnPopupDismissed,
                Opened = OnPopupOpened,
                Backdrop = FlyoutStyles.FlyoutBackdrop,
            };
        }
        else
        {
            (PopupDirection direction, PopupAlign align) = MapPlacement(placement);
            options = new PopupOptions
            {
                Direction = direction,
                Align = align,
                Gap = hasTail ? 2 : FlyoutStyles.TargetGap,
                Margin = FlyoutStyles.SurfaceMargin,
                Adjustments = PopupAdjustments.All,
                LightDismiss = isLightDismissEnabled,
                TakesKeyboard = isLightDismissEnabled,
                Anchor = target,
                Dismissed = OnPopupDismissed,
                Opened = OnPopupOpened,
                Backdrop = hasTail ? Backdrop.Solid : FlyoutStyles.FlyoutBackdrop,
            };
        }

        Popup = UI.ShowPopup(ShouldBeOpen, BuildPopupRoot, options);
        Popup.Behaviour = this;
        AttachFragment(Popup);

        if (isOpen is not null)
            Binding<bool>.Start(this, isOpen, static (n, v) => ((TeachingTipNode)n).OnBoundOpenChanged(v));
    }

    /// <summary>
    /// Creates what the tip shows below its title and subtitle and above its buttons (WinUI's <c>Content</c>), each time
    /// it opens; nothing if <see langword="null"/>.
    /// </summary>
    public ContentSlot? Content { get; set; }

    /// <summary>
    /// The action button's look (WinUI's <c>ActionButtonStyle</c>), <see cref="ButtonStyles.Accent"/> if
    /// <see langword="null"/>; taken when the tip opens.
    /// </summary>
    public Style? ActionButtonStyle { get; set; }

    /// <summary>The bottom close button's look (WinUI's <c>CloseButtonStyle</c>); as <see cref="ActionButtonStyle"/>.</summary>
    public Style? CloseButtonStyle { get; set; }

    /// <summary>Whether the action button is enabled; tracked. Always, if <see langword="null"/>. Taken when the tip opens.</summary>
    public Func<bool>? IsActionButtonEnabled { get; set; }

    /// <summary>The popup node owned by this teaching tip.</summary>
    public PopupNode Popup { get; }

    /// <summary>The target node this teaching tip points at, or <see langword="null"/> when untargeted.</summary>
    public Node? Target { get; }

    /// <summary>The title's text, or the name given with other content, if any.</summary>
    public string? Title => TitleContent?.Name;

    /// <summary>What the tip shows as its title, if anything.</summary>
    public ContentSlot? TitleContent { get; }

    /// <summary>The subtitle's text, or the name given with other content, if any.</summary>
    public string? Subtitle => SubtitleContent?.Name;

    /// <summary>What the tip shows as its subtitle, if anything.</summary>
    public ContentSlot? SubtitleContent { get; }

    /// <summary>The requested placement relative to <see cref="Target"/>.</summary>
    public TeachingTipPlacement Placement { get; }

    /// <summary>The directional tail visibility mode.</summary>
    public TeachingTipTailVisibility TailVisibility { get; }

    /// <summary>Whether pressing outside or pressing <c>Escape</c> automatically dismisses the teaching tip.</summary>
    public bool IsLightDismissEnabled { get; }

    /// <summary>Whether the teaching tip is currently open; reading it is tracked.</summary>
    public bool IsOpen => ShouldBeOpen();

    /// <summary>Returns the <see cref="TeachingTipNode"/> attached to <paramref name="target"/> via <see cref="FluentModifiers.TeachingTip{T}"/>, if any.</summary>
    public static TeachingTipNode? Of(Node target)
    {
        ArgumentNullException.ThrowIfNull(target);
        for (Node? n = target.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is TeachingTipNode tip)
                return tip;
        }

        return null;
    }

    /// <summary>Opens the teaching tip.</summary>
    public void Open()
    {
        if (Target is null)
            RefreshUntargetedAnchor();

        if (_isOpen is null)
        {
            _wasOpen = true;
            _ownOpen.Value = true;
        }
        else
        {
            _dismissed.Value = false;
            if (Reactive.Untracked(_isOpen))
                _wasOpen = true;
        }
    }

    /// <summary>Closes the teaching tip and notifies <c>onClosed</c> if it was open.</summary>
    public void Close()
    {
        if (!IsOpenUntracked())
            return;

        _wasOpen = false;
        if (_isOpen is null)
            _ownOpen.Value = false;
        else
            _dismissed.Value = true;

        _onClosed?.Invoke();
    }

    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

    /// <inheritdoc/>
    protected override void OnMount()
    {
        if (Target is null)
            RefreshUntargetedAnchor();
        if (IsOpenUntracked())
            _wasOpen = true;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _wasOpen = false;
    }

    private bool ShouldBeOpen() => _isOpen is null ? _ownOpen.Value : _isOpen() && !_dismissed.Value;

    private bool IsOpenUntracked() => _isOpen is null ? _ownOpen.Peek() : Reactive.Untracked(_isOpen) && !_dismissed.Peek();

    private void OnBoundOpenChanged(bool boundOpen)
    {
        if (!boundOpen)
        {
            _dismissed.Value = false;
            if (_wasOpen)
            {
                _wasOpen = false;
                _onClosed?.Invoke();
            }

            return;
        }

        if (!_dismissed.Peek())
        {
            _wasOpen = true;
            if (Target is null)
                RefreshUntargetedAnchor();
        }
    }

    private void OnPopupDismissed() => Close();

    private void OnPopupOpened(WindowHost popupHost)
    {
        if (Target is null)
            RefreshUntargetedAnchor();
        if (IsLightDismissEnabled)
            popupHost.MoveFocus();
    }

    private void OnCloseButtonClicked()
    {
        _onCloseClick?.Invoke();
        Close();
    }

    private void RefreshUntargetedAnchor()
    {
        if (WindowHost is not { } host)
            return;
        Size size = host.TopLevel.Size;
        _untargetedAnchor.Value = new Rect(size.Width / 2f, size.Height, 0, 0);
    }

    private Point UntargetedOffset()
    {
        if (WindowHost is not { } host)
            return default;
        Size size = host.TopLevel.Size;
        Rect anchor = _untargetedAnchor.Peek();
        return new Point((size.Width / 2f) - anchor.X, size.Height - anchor.Y);
    }

    private Node BuildPopupRoot()
    {
        ColumnLayout card = BuildCard();
        bool hasTail = Target is not null && TailVisibility != TeachingTipTailVisibility.Collapsed;
        Node root = hasTail ? new TeachingTipSurface(this, card) : card;
        PopupPresenter presenter = AppTheme.Design.Popups;
        return presenter is FluentPopupPresenter fluent ? fluent.AnimateTeachingTip(root, Popup) : presenter.AnimateFlyout(root, Popup);
    }

    private ColumnLayout BuildCard()
    {
        var card = new ColumnLayout();
        card.AlignItems(Align.Stretch)
            .Style(TeachingTipStyles.Presenter)
            .FontSize(14)
            .MinWidth(TeachingTipStyles.MinWidth)
            .MaxWidth(TeachingTipStyles.MaxWidth)
            .Clip()
            .Role(SemanticRole.Dialog);

        if (_heroContent is not null)
        {
            if (_heroContent.Parent is HeroSlot { IsMounted: false } previous)
                previous.Release(_heroContent);
            card.Add(new HeroSlot(_heroContent).Padding(start: 1, top: 1, end: 1, bottom: 0));
        }

        var body = new ColumnLayout();
        body.Padding(TeachingTipStyles.ContentPadding)
            .Gap(12)
            .AlignItems(Align.Stretch);

        bool showHeaderClose = !IsLightDismissEnabled && FeedbackSlots.IsBlank(_closeButtonContent);
        bool hasTitle = !FeedbackSlots.IsBlank(TitleContent);
        bool hasSubtitle = !FeedbackSlots.IsBlank(SubtitleContent);

        if (_icon is not null || hasTitle || hasSubtitle || showHeaderClose)
        {
            var headerRow = new RowLayout();
            headerRow.Gap(12).AlignItems(Align.Start);

            // The icon centred on the title's first line, the two at the top beside the close button.
            var titleGroup = new RowLayout();
            titleGroup.Gap(12).AlignItems(Align.Baseline).Grow();
            if (_icon is not null)
            {
                titleGroup.Add(UI.Icon(_icon)
                    .Width(TeachingTipStyles.IconSize)
                    .Height(TeachingTipStyles.IconSize));
            }

            var textCol = new ColumnLayout();
            textCol.Gap(4).AlignItems(Align.Stretch).Grow();
            // The dialog is named by the title, or the subtitle without one, and described by the subtitle under a title.
            Node? heading = null, detail = null;
            if (hasTitle)
            {
                heading = Shown(TitleContent!);
                textCol.Add(heading.FontWeight(600));
            }

            if (hasSubtitle)
            {
                detail = Shown(SubtitleContent!);
                textCol.Add(detail.Foreground(TeachingTipStyles.SubtitleForeground));
            }

            FeedbackSlots.NameBy(card, hasTitle ? TitleContent : SubtitleContent, heading ?? detail);
            ContentSlot? described = hasTitle && hasSubtitle ? SubtitleContent : null;
            if (described is not null && (described.IsText || described.Name is not null))
                Binding<string>.Start(card, () => described.Name!, static (n, v) => ((Node)n).AccessibleDescription(v));
            titleGroup.Add(textCol);
            headerRow.Add(titleGroup);

            if (showHeaderClose)
            {
                StackLayout closeButton = UI.Stack(UI.Icon(Glyphs.Close))
                    .AlignItems(Align.Center)
                    .Width(TeachingTipStyles.CloseButtonSize)
                    .Height(TeachingTipStyles.CloseButtonSize)
                    .Style(TeachingTipStyles.CloseButton)
                    .Clickable(OnCloseButtonClicked)
                    .Semantics(static s => s.Name(ControlStrings.Current.Close));
                closeButton.ContentPadding = default;
                headerRow.Add(closeButton); // In the corner.
            }

            body.Add(headerRow);
        }

        if (Content is { } content)
            body.Add(content.ToNode(static t => t.Wrap()));

        bool hasActionButton = !FeedbackSlots.IsBlank(_actionButtonContent);
        bool hasCloseButton = !FeedbackSlots.IsBlank(_closeButtonContent);
        if (hasActionButton || hasCloseButton)
        {
            var buttonRow = new RowLayout();
            buttonRow.Gap(8).AlignItems(Align.Stretch);
            if (hasActionButton)
            {
                StackLayout action = TipButton(_actionButtonContent!, ActionButtonStyle ?? ButtonStyles.Accent, () => _onActionClick?.Invoke());
                if (IsActionButtonEnabled is { } enabled)
                    action.Enabled(enabled);
                buttonRow.Add(action.Grow());
            }

            if (hasCloseButton)
                buttonRow.Add(TipButton(_closeButtonContent!, CloseButtonStyle ?? ButtonStyles.Standard, OnCloseButtonClicked).Grow());
            body.Add(buttonRow);
        }

        if (body.Children.Length > 0)
            card.Add(body);

        return card;
    }

    private static Node Shown(ContentSlot slot)
    {
        Node node = slot.ToNode(static t => t.Wrap());
        if (!slot.IsText)
            node = UI.Stack(node); // Its own styles stay: the card's are those it inherits.
        return node;
    }

    private static StackLayout TipButton(ContentSlot label, Style style, Action onClick)
    {
        StackLayout button = UI.Stack(label.ToNode()).AlignItems(Align.Center).Style(style).Clickable(onClick);
        if (!label.IsText)
            button.AccessibleName(label);
        return button;
    }

    private static (PopupDirection Direction, PopupAlign Align) MapPlacement(TeachingTipPlacement placement) => placement switch
    {
        TeachingTipPlacement.Top => (PopupDirection.Above, PopupAlign.Center),
        TeachingTipPlacement.Bottom => (PopupDirection.Below, PopupAlign.Center),
        TeachingTipPlacement.Start => (PopupDirection.Start, PopupAlign.Center),
        TeachingTipPlacement.End => (PopupDirection.End, PopupAlign.Center),
        TeachingTipPlacement.TopStart => (PopupDirection.Above, PopupAlign.Start),
        TeachingTipPlacement.TopEnd => (PopupDirection.Above, PopupAlign.End),
        TeachingTipPlacement.BottomStart => (PopupDirection.Below, PopupAlign.Start),
        TeachingTipPlacement.BottomEnd => (PopupDirection.Below, PopupAlign.End),
        _ => (PopupDirection.Above, PopupAlign.Center),
    };

    private sealed class HeroSlot : Layout
    {
        public HeroSlot(Node content)
        {
            AddChild(content);
        }

        public void Release(Node child)
        {
            int index = IndexOfChild(child);
            if (index >= 0)
                RemoveChildAt(index);
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            if (children.Count == 0)
                return default;
            LayoutChild child = children[0];
            Size size = child.Measure(constraints);
            child.Place(0, 0);
            return constraints.Constrain(size);
        }
    }

    private sealed class TeachingTipSurface : Layout
    {
        private readonly TeachingTipNode _owner;
        private readonly ColumnLayout _card;
        private readonly CanvasNode _tail;
        private Effect? _tracker;

        public TeachingTipSurface(TeachingTipNode owner, ColumnLayout card)
        {
            _owner = owner;
            _card = card;
            _tail = UI.Canvas(PaintTail).AccessibilityHidden();
            AddChild(_card);
            AddChild(_tail);
        }

        /// <inheritdoc/>
        protected override void OnMount()
        {
            _tracker = WindowHost!.RootScope.Run(() => Effect.Start(TrackPlacement));
        }

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            _tracker?.Dispose();
            _tracker = null;
        }

        private PopupSide EffectiveSide()
        {
            PopupNode popup = _owner.Popup;
            if (!popup.Placement.IsEmpty)
                return popup.Side;

            bool rtl = popup.AnchorIsRightToLeft;
            return popup.OpeningDirection switch
            {
                PopupDirection.Above => PopupSide.Above,
                PopupDirection.Start => rtl ? PopupSide.Right : PopupSide.Left,
                PopupDirection.End => rtl ? PopupSide.Left : PopupSide.Right,
                _ => PopupSide.Below,
            };
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            PopupSide side = EffectiveSide();
            bool verticalSide = side is PopupSide.Below or PopupSide.Above;

            Constraints cardConstraints = verticalSide
                ? new Constraints(0, constraints.MaxWidth, 0, MathF.Max(0, constraints.MaxHeight - TeachingTipStyles.TailHeight))
                : new Constraints(0, MathF.Max(0, constraints.MaxWidth - TeachingTipStyles.TailHeight), 0, constraints.MaxHeight);

            LayoutChild cardChild = children[0];
            LayoutChild tailChild = children[1];

            Size cardSize = cardChild.Measure(cardConstraints);
            Size tailSize = verticalSide
                ? new Size(TeachingTipStyles.TailWidth, TeachingTipStyles.TailHeight + 1f)
                : new Size(TeachingTipStyles.TailHeight + 1f, TeachingTipStyles.TailWidth);
            tailChild.Measure(Constraints.Tight(tailSize));

            Size total = verticalSide
                ? new Size(cardSize.Width, cardSize.Height + TeachingTipStyles.TailHeight)
                : new Size(cardSize.Width + TeachingTipStyles.TailHeight, cardSize.Height);
            Size own = constraints.Constrain(total);

            Rect placed = _owner.Popup.Placement;
            Rect anchor = _owner.Popup.AnchorBounds();
            const float cornerClearance = 8f;

            float cardX, cardY, tailX, tailY;
            if (verticalSide)
            {
                float minCenter = MathF.Min(cardSize.Width / 2f, cornerClearance + (TeachingTipStyles.TailWidth / 2f));
                float maxCenter = MathF.Max(cardSize.Width / 2f, cardSize.Width - cornerClearance - (TeachingTipStyles.TailWidth / 2f));
                float desiredCenter = !placed.IsEmpty && anchor.Width > 0
                    ? (anchor.X + (anchor.Width / 2f)) - placed.X
                    : cardSize.Width / 2f;
                float centerX = Math.Clamp(desiredCenter, minCenter, maxCenter);
                tailX = centerX - (TeachingTipStyles.TailWidth / 2f);
                cardX = 0;

                if (side == PopupSide.Below)
                {
                    cardY = TeachingTipStyles.TailHeight;
                    tailY = 0;
                }
                else
                {
                    cardY = 0;
                    tailY = cardSize.Height - 1f;
                }
            }
            else
            {
                float minCenter = MathF.Min(cardSize.Height / 2f, cornerClearance + (TeachingTipStyles.TailWidth / 2f));
                float maxCenter = MathF.Max(cardSize.Height / 2f, cardSize.Height - cornerClearance - (TeachingTipStyles.TailWidth / 2f));
                float desiredCenter = !placed.IsEmpty && anchor.Height > 0
                    ? (anchor.Y + (anchor.Height / 2f)) - placed.Y
                    : cardSize.Height / 2f;
                float centerY = Math.Clamp(desiredCenter, minCenter, maxCenter);
                tailY = centerY - (TeachingTipStyles.TailWidth / 2f);
                cardY = 0;

                if (side == PopupSide.Right)
                {
                    cardX = TeachingTipStyles.TailHeight;
                    tailX = 0;
                }
                else
                {
                    cardX = 0;
                    tailX = cardSize.Width - 1f;
                }
            }

            bool rtl = children.Direction == LayoutDirection.RightToLeft;
            PlacePhysical(cardChild, cardX, cardY, cardSize.Width, own.Width, rtl);
            PlacePhysical(tailChild, tailX, tailY, tailSize.Width, own.Width, rtl);
            return own;
        }

        private static void PlacePhysical(LayoutChild child, float physicalX, float physicalY, float childWidth, float totalWidth, bool rtl) =>
            child.Place(rtl ? totalWidth - physicalX - childWidth : physicalX, physicalY);

        private void PaintTail(CanvasContext c)
        {
            PopupSide side = EffectiveSide();
            Color fill = c.Resolve(TeachingTipStyles.Background);
            Color border = c.Resolve(TeachingTipStyles.Border);
            float w = TeachingTipStyles.TailWidth;
            float h = TeachingTipStyles.TailHeight;

            PathBuilder fillPath = c.NewPath();
            PathBuilder strokePath = c.NewPath();

            switch (side)
            {
                case PopupSide.Below:
                    fillPath.MoveTo(0.5f, h + 1f).LineTo(w / 2f, 0.5f).LineTo(w - 0.5f, h + 1f).Close();
                    strokePath.MoveTo(0.5f, h + 0.5f).LineTo(w / 2f, 0.5f).LineTo(w - 0.5f, h + 0.5f);
                    break;
                case PopupSide.Above:
                    fillPath.MoveTo(0.5f, 0f).LineTo(w - 0.5f, 0f).LineTo(w / 2f, h + 0.5f).Close();
                    strokePath.MoveTo(0.5f, 0.5f).LineTo(w / 2f, h + 0.5f).LineTo(w - 0.5f, 0.5f);
                    break;
                case PopupSide.Right:
                    fillPath.MoveTo(h + 1f, 0.5f).LineTo(0.5f, w / 2f).LineTo(h + 1f, w - 0.5f).Close();
                    strokePath.MoveTo(h + 0.5f, 0.5f).LineTo(0.5f, w / 2f).LineTo(h + 0.5f, w - 0.5f);
                    break;
                default:
                    fillPath.MoveTo(0f, 0.5f).LineTo(h + 0.5f, w / 2f).LineTo(0f, w - 0.5f).Close();
                    strokePath.MoveTo(0.5f, 0.5f).LineTo(h + 0.5f, w / 2f).LineTo(0.5f, w - 0.5f);
                    break;
            }

            c.FillPath(fillPath, fill);
            c.StrokePath(strokePath, border, 1f, StrokeJoin.Miter, StrokeCap.Butt);
        }

        /// <summary>Lays the surface out again when the popup changes side or placement.</summary>
        private void TrackPlacement()
        {
            _ = _owner.Popup.Side;
            _ = _owner.Popup.Placement;
            if (!IsMounted)
                return;
            InvalidateLayout();
            _tail.Invalidate();
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A contextual teaching tip: WinUI's <c>TeachingTip</c>, shown in an overlay popup pointing at
    /// <paramref name="target"/> (or anchored at the bottom centre of the host window when <paramref name="target"/> is
    /// <see langword="null"/>).
    /// </summary>
    /// <param name="title">The semibold title, if any.</param>
    /// <param name="subtitle">The wrapping body text, if any.</param>
    /// <param name="target">The node to point at, or <see langword="null"/> for an untargeted tip.</param>
    /// <param name="heroContent">Optional hero content displayed across the top edge of the card.</param>
    /// <param name="icon">Optional leading icon beside the title and subtitle.</param>
    /// <param name="actionButtonContent">Label of the optional primary accent button.</param>
    /// <param name="onActionClick">Called when the primary action button is clicked.</param>
    /// <param name="closeButtonContent">Label of the optional bottom close button; hides the subtle header close button when provided.</param>
    /// <param name="onCloseClick">Called when a close button is clicked.</param>
    /// <param name="placement">Preferred placement relative to <paramref name="target"/>.</param>
    /// <param name="tailVisibility">Whether the directional tail is shown when targeted.</param>
    /// <param name="isLightDismissEnabled">Whether pressing outside or pressing <c>Escape</c> dismisses the tip.</param>
    /// <param name="isOpen">Optional tracked condition controlling whether the tip is open.</param>
    /// <param name="onClosed">Called when the tip closes.</param>
    public static TeachingTipNode TeachingTip(
        ContentSlot? title = null,
        ContentSlot? subtitle = null,
        Node? target = null,
        Node? heroContent = null,
        IconSlot? icon = null,
        ContentSlot? actionButtonContent = null,
        Action? onActionClick = null,
        ContentSlot? closeButtonContent = null,
        Action? onCloseClick = null,
        TeachingTipPlacement placement = TeachingTipPlacement.Auto,
        TeachingTipTailVisibility tailVisibility = TeachingTipTailVisibility.Auto,
        bool isLightDismissEnabled = false,
        Func<bool>? isOpen = null,
        Action? onClosed = null) =>
        new(target, title, subtitle, heroContent, icon, actionButtonContent, onActionClick,
            closeButtonContent, onCloseClick, placement, tailVisibility, isLightDismissEnabled, isOpen, onClosed);
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Attaches a <see cref="TeachingTipNode"/> to <paramref name="target"/>, mounted and unmounted with it without
    /// taking layout space. Retrieve it later with <see cref="TeachingTipNode.Of(Node)"/>.
    /// </summary>
    /// <typeparam name="T">The target node type.</typeparam>
    /// <param name="target">The node the teaching tip points at.</param>
    /// <param name="title">The semibold title, if any.</param>
    /// <param name="subtitle">The wrapping body text, if any.</param>
    /// <param name="heroContent">Optional hero content displayed across the top edge of the card.</param>
    /// <param name="icon">Optional leading icon beside the title and subtitle.</param>
    /// <param name="actionButtonContent">Label of the optional primary accent button.</param>
    /// <param name="onActionClick">Called when the primary action button is clicked.</param>
    /// <param name="closeButtonContent">Label of the optional bottom close button; hides the subtle header close button when provided.</param>
    /// <param name="onCloseClick">Called when a close button is clicked.</param>
    /// <param name="placement">Preferred placement relative to <paramref name="target"/>.</param>
    /// <param name="tailVisibility">Whether the directional tail is shown.</param>
    /// <param name="isLightDismissEnabled">Whether pressing outside or pressing <c>Escape</c> dismisses the tip.</param>
    /// <param name="isOpen">Optional tracked condition controlling whether the tip is open.</param>
    /// <param name="onClosed">Called when the tip closes.</param>
    public static T TeachingTip<T>(
        this T target,
        ContentSlot? title = null,
        ContentSlot? subtitle = null,
        Node? heroContent = null,
        IconSlot? icon = null,
        ContentSlot? actionButtonContent = null,
        Action? onActionClick = null,
        ContentSlot? closeButtonContent = null,
        Action? onCloseClick = null,
        TeachingTipPlacement placement = TeachingTipPlacement.Auto,
        TeachingTipTailVisibility tailVisibility = TeachingTipTailVisibility.Auto,
        bool isLightDismissEnabled = false,
        Func<bool>? isOpen = null,
        Action? onClosed = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(target);
        var tip = new TeachingTipNode(
            target, title, subtitle, heroContent, icon, actionButtonContent, onActionClick,
            closeButtonContent, onCloseClick, placement, tailVisibility, isLightDismissEnabled, isOpen, onClosed);
        target.AttachFragment(tip);
        return target;
    }
}
