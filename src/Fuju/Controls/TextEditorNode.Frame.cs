using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// What a text box has around its text: the header above its frame and the description below it, as WinUI's
/// <c>TextBox</c> template has (<c>HeaderContentPresenter</c>, <c>DescriptionPresenter</c>), and a text area's scroll bar,
/// the Windows 11 auto-hiding bar of <see cref="Scroller"/>, inside the border at the end edge.
/// </summary>
public sealed partial class TextEditorNode : IScrollBarSource
{
    private TextNode? _header;
    private TextNode? _description;
    private float _headerBand;
    private float _descriptionBand;
    private float _validationBand;
    private ScrollBar? _verticalBar;

    /// <summary>The text shown above the field, which also names it for assistive technology; empty for none.</summary>
    public string HeaderText
    {
        get => _header?.Content ?? "";
        set => SetBand(ref _header, value, Look.Header);
    }

    /// <summary>The text shown below the field, which also describes it for assistive technology; empty for none.</summary>
    public string DescriptionText
    {
        get => _description?.Content ?? "";
        set => SetBand(ref _description, value, Look.Description);
    }

    /// <summary>The text area's vertical scroll bar; none for a single-line field.</summary>
    public ScrollBar? VerticalBar => _verticalBar;

    private void SetBand(ref TextNode? node, string? text, Style style)
    {
        text ??= "";
        if (node is null)
        {
            if (text.Length == 0)
                return;
            node = new TextNode { Content = text, Wrapping = TextWrapping.Wrap };
            node.Style(style);
            AddChild(node);
        }

        node.Content = text;
        node.IsVisible = text.Length > 0;
        InvalidateLayout();
    }

    /// <summary>A text area's scroll bar, created with it.</summary>
    private void CreateBar()
    {
        _verticalBar = new ScrollBar(this, vertical: true);
        AddChild(_verticalBar);
    }

    /// <inheritdoc/>
    protected internal override Rect FrameBounds => new(0, _headerBand, Size.Width, Math.Max(0, Size.Height - _headerBand - _validationBand - _descriptionBand));

    /// <summary>Where the frame's padding starts: below the header.</summary>
    private float FrameTop => _headerBand;

    /// <summary>Measures the header and the description at the width the box may take, and leaves room for them.</summary>
    private Constraints MeasureBands(LayoutPass pass, in Constraints constraints, in Edges padding, out float naturalWidth)
    {
        float width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth + padding.Horizontal : float.PositiveInfinity;
        naturalWidth = 0;
        _headerBand = Band(pass, _header, width, Look.HeaderGap, ref naturalWidth);
        _validationBand = Band(pass, _validationRow, width, Look.ValidationGap, ref naturalWidth);
        _descriptionBand = Band(pass, _description, width, 0, ref naturalWidth);
        float bands = _headerBand + _validationBand + _descriptionBand;
        if (bands == 0)
            return constraints;

        // The frame keeps the box's least height; the header and description come on top of it.
        float minHeight = Math.Max(Math.Max(0, constraints.MinHeight - bands), Math.Max(0, MinimumHeight - padding.Vertical));
        float maxHeight = Math.Max(0, constraints.MaxHeight - bands);
        return pass.Grid.Round(new Constraints(constraints.MinWidth, constraints.MaxWidth, Math.Min(minHeight, maxHeight), maxHeight));
    }

    private static float Band(LayoutPass pass, Node? node, float width, float gap, ref float naturalWidth)
    {
        if (node is not { IsVisible: true })
            return 0;
        node.Measure(pass, new Constraints(0, width, 0, float.PositiveInfinity));
        naturalWidth = Math.Max(naturalWidth, node.Size.Width);
        return node.Size.Height + pass.Grid.Round(gap);
    }

    /// <summary>Places the header, the description and the scroll bar once the field has its size.</summary>
    private void PlaceExtras(LayoutPass pass, Size field, in Edges padding)
    {
        float nodeWidth = field.Width + padding.Horizontal;
        float frameHeight = field.Height + padding.Vertical;
        if (_header is { IsVisible: true })
            _header.SetPosition(new Point(pass.RightToLeft ? nodeWidth - _header.Size.Width : 0, 0));
        if (_validationRow is { IsVisible: true } validation)
            validation.SetPosition(new Point(pass.RightToLeft ? nodeWidth - validation.Size.Width : 0, _headerBand + frameHeight + Look.ValidationGap));
        if (_description is { IsVisible: true })
            _description.SetPosition(new Point(pass.RightToLeft ? nodeWidth - _description.Size.Width : 0, _headerBand + frameHeight + _validationBand));
        if (_verticalBar is not { } bar)
            return;

        // Inside the border (the template's ScrollViewer has the border thickness as its margin), at the end edge.
        // A bar whose space MeasureField kept (_besideKept) stays visible even if lazy shaping later adjusts TotalHeight.
        const float Border = 1;
        const float M = ScrollBar.EdgeMargin;
        bool overflows = (_besideKept || _editor.Layout.TotalHeight > _contentSize.Height + 0.5f) && IsEffectivelyEnabled;
        bar.IsVisible = overflows;
        if (!overflows)
            return;
        float length = Math.Max(0, frameHeight - (2 * Border) - (2 * M));
        bar.Measure(pass, Constraints.Tight(new Size(bar.Thickness, length)));
        float x = pass.RightToLeft ? Border + M : nodeWidth - Border - M - bar.Thickness;
        bar.SetPosition(new Point(x, _headerBand + Border + M));
        bar.ApplyMode(Host?.ScrollBars ?? ScrollBarMode.AutoHide); // "Always show scroll bars" (ScrollBar.Mode.cs).
    }

    /// <summary>The text scrolled: the bar's thumb follows and its indicator shows.</summary>
    private void OnScrolled()
    {
        if (_verticalBar is { IsVisible: true } bar)
        {
            bar.PlaceThumb();
            bar.ShowIndicator();
        }
    }

    Size IScrollBarSource.ViewportSizeUntracked => _contentSize;

    Size IScrollBarSource.ContentSizeUntracked => new(_contentSize.Width, (float)Math.Min(float.MaxValue, _editor.Layout.TotalHeight));

    Point IScrollBarSource.CurrentOffsetUntracked => new(0, (float)_scrollY);

    void IScrollBarSource.ScrollBy(float dx, float dy) => ScrollTo(_scrollX, _scrollY + dy);

    void IScrollBarSource.ScrollTo(float x, float y) => ScrollTo(_scrollX, y);

    void IScrollBarSource.ShowScrollIndicators() => _verticalBar?.ShowIndicator();
}

public static partial class TextModifiers
{
    /// <summary>
    /// Shows a header above the field, as WinUI's <c>TextBox.Header</c>: body text in the design's header style (<see cref="TextFieldPresenter.Header"/>),
    /// wrapping, 8 px above the frame. It is also the field's accessible name.
    /// </summary>
    [Modifier]
    public static TextEditorNode Header(this TextEditorNode node, string text)
    {
        node.HeaderText = text;
        return node;
    }

    /// <summary>
    /// Shows a description below the field, as WinUI's <c>TextBox.Description</c>: body text in
    /// the design's description style (<see cref="TextFieldPresenter.Description"/>), wrapping. It is also the field's accessible description.
    /// </summary>
    /// <remarks>
    /// Not named <c>Description</c>, as WinUI's property is, because <see cref="WindowNode.Description"/> holds that name
    /// and a modifier may not share a name with a node property.
    /// </remarks>
    [Modifier]
    public static TextEditorNode HelpText(this TextEditorNode node, string text)
    {
        node.DescriptionText = text;
        return node;
    }
}
