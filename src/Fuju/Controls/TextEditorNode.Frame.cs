using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// What a text box has around its text: the header above its frame and the description below it, as WinUI's
/// <c>TextBox</c> template has (<c>HeaderContentPresenter</c>, <c>DescriptionPresenter</c>). A text area's scroll bar
/// is its scroller's (<c>TextEditorNode.Scrolling.cs</c>).
/// </summary>
public sealed partial class TextEditorNode
{
    private TextNode? _header;
    private TextNode? _description;
    private Node? _headerContent; // In the text's place, where it is not a text.
    private Node? _descriptionContent;
    private string? _headerName;
    private string? _descriptionName;
    private float _headerBand;
    private float _descriptionBand;
    private float _validationBand;

    /// <summary>
    /// The text shown above the field, which also names it for assistive technology; empty for none. Where
    /// <c>.Header(...)</c> was given content that is not a text, the name given with it; setting this puts a text in its place.
    /// </summary>
    public string HeaderText
    {
        get => _headerContent is null ? _header?.Content ?? "" : _headerName ?? "";
        set
        {
            ClearBand(ref _headerContent, ref _headerName);
            SetBand(ref _header, value, Look.Header);
        }
    }

    /// <summary>
    /// The text shown below the field, which also describes it for assistive technology; empty for none. Where
    /// <c>.HelpText(...)</c> was given content that is not a text, the name given with it; setting this puts a text in its place.
    /// </summary>
    public string DescriptionText
    {
        get => _descriptionContent is null ? _description?.Content ?? "" : _descriptionName ?? "";
        set
        {
            ClearBand(ref _descriptionContent, ref _descriptionName);
            SetBand(ref _description, value, Look.Description);
        }
    }

    /// <summary>What is shown above the frame, if anything: the text, or other content.</summary>
    private Node? HeaderNode => _headerContent ?? _header;

    /// <summary>What is shown below the frame and the validation message, if anything.</summary>
    private Node? DescriptionNode => _descriptionContent ?? _description;

    /// <summary>Shows a slot above the frame.</summary>
    internal void SetHeader(ContentSlot? slot)
    {
        if (slot?.IsText != false)
        {
            if (slot?.TrackedName is { } read)
                Binding<string>.Start(this, read, static (n, v) => ((TextEditorNode)n).HeaderText = v);
            else
                HeaderText = slot?.Name ?? "";
            return;
        }

        HeaderText = "";
        _headerContent = AddBandContent(slot, Look.Header);
        if (slot.TrackedName is { } name)
            Binding<string>.Start(this, name, static (n, v) => ((TextEditorNode)n).NameBand(ref ((TextEditorNode)n)._headerName, v));
        else
            NameBand(ref _headerName, slot.Name);
    }

    /// <summary>Shows a slot below the frame.</summary>
    internal void SetDescription(ContentSlot? slot)
    {
        if (slot?.IsText != false)
        {
            if (slot?.TrackedName is { } read)
                Binding<string>.Start(this, read, static (n, v) => ((TextEditorNode)n).DescriptionText = v);
            else
                DescriptionText = slot?.Name ?? "";
            return;
        }

        DescriptionText = "";
        _descriptionContent = AddBandContent(slot, Look.Description);
        if (slot.TrackedName is { } name)
            Binding<string>.Start(this, name, static (n, v) => ((TextEditorNode)n).NameBand(ref ((TextEditorNode)n)._descriptionName, v));
        else
            NameBand(ref _descriptionName, slot.Name);
    }

    private StackLayout AddBandContent(ContentSlot slot, Style style)
    {
        StackLayout content = UI.Stack(slot.ToNode()).AlignItems(Align.Start);
        content.Style(style).Cursor(CursorShape.Arrow); // Not the text's cursor, which the field has.
        AddChild(content);
        InvalidateLayout();
        return content;
    }

    private void NameBand(ref string? name, string? value)
    {
        name = value;
        InvalidateSemantics();
    }

    private void ClearBand(ref Node? content, ref string? name)
    {
        if (content is null)
            return;
        RemoveChildAt(IndexOfChild(content));
        content = null;
        name = null;
        InvalidateLayout();
        InvalidateSemantics();
    }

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

    /// <inheritdoc/>
    protected internal override Rect FrameBounds => new(0, _headerBand, Size.Width, Math.Max(0, Size.Height - _headerBand - _validationBand - _descriptionBand));

    /// <summary>Where the frame's padding starts: below the header.</summary>
    private float FrameTop => _headerBand;

    /// <summary>Measures the header and the description at the width the box may take, and leaves room for them.</summary>
    private Constraints MeasureBands(LayoutPass pass, in Constraints constraints, in Edges padding, out float naturalWidth)
    {
        float width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth + padding.Horizontal : float.PositiveInfinity;
        naturalWidth = 0;
        _headerBand = Band(pass, HeaderNode, width, Look.HeaderGap, ref naturalWidth);
        _validationBand = Band(pass, _validation?.Row, width, Look.ValidationGap, ref naturalWidth);
        _descriptionBand = Band(pass, DescriptionNode, width, 0, ref naturalWidth);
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

    /// <summary>Places the header, the validation message and the description once the field has its size.</summary>
    private void PlaceExtras(LayoutPass pass, Size field, in Edges padding)
    {
        float nodeWidth = field.Width + padding.Horizontal;
        float frameHeight = field.Height + padding.Vertical;
        if (HeaderNode is { IsVisible: true } header)
            header.SetPosition(new Point(pass.RightToLeft ? nodeWidth - header.Size.Width : 0, 0));
        if (_validation?.Row is { IsVisible: true } validation)
            validation.SetPosition(new Point(pass.RightToLeft ? nodeWidth - validation.Size.Width : 0, _headerBand + frameHeight + Look.ValidationGap));
        if (DescriptionNode is { IsVisible: true } description)
            description.SetPosition(new Point(pass.RightToLeft ? nodeWidth - description.Size.Width : 0, _headerBand + frameHeight + _validationBand));
    }
}

public static partial class TextModifiers
{
    /// <summary>
    /// Shows a header above the field, as WinUI's <c>TextBox.Header</c>: body text in the design's header style (<see cref="TextFieldPresenter.Header"/>),
    /// wrapping, 8 px above the frame. It is also the field's accessible name.
    /// </summary>
    /// <param name="node">The field.</param>
    /// <param name="text">
    /// The text, or other content in its style, such as a label with a help button beside it. The field is then named by the
    /// name given with the content, or else by the text inside it.
    /// </param>
    /// <example><c>.Header(Slot(() =&gt; Row(Text("Email"), Text("*").Foreground(ThemeColors.Critical)).Gap(4), "Email, required"))</c></example>
    public static TextEditorNode Header(this TextEditorNode node, ContentSlot text)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetHeader(text);
        return node;
    }

    /// <summary>Shows a header whose text follows a tracked function; empty for none.</summary>
    public static TextEditorNode Header(this TextEditorNode node, Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return node.Header((ContentSlot)text);
    }

    /// <summary>Shows a header whose text follows a signal; empty for none.</summary>
    public static TextEditorNode Header(this TextEditorNode node, Signal<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return node.Header(() => text.Value);
    }

    /// <summary>
    /// Shows a description below the field, as WinUI's <c>TextBox.Description</c>: body text in
    /// the design's description style (<see cref="TextFieldPresenter.Description"/>), wrapping. It is also the field's accessible description.
    /// </summary>
    /// <remarks>
    /// Not named <c>Description</c>, as WinUI's property is, because <see cref="WindowNode.Description"/> holds that name
    /// and a modifier may not share a name with a node property.
    /// </remarks>
    /// <param name="node">The field.</param>
    /// <param name="text">
    /// The text, or other content in its style, such as a text with a link. The name given with the content, or else the
    /// text inside it, describes the field.
    /// </param>
    public static TextEditorNode HelpText(this TextEditorNode node, ContentSlot text)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetDescription(text);
        return node;
    }

    /// <summary>Shows a description whose text follows a tracked function; empty for none.</summary>
    public static TextEditorNode HelpText(this TextEditorNode node, Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return node.HelpText((ContentSlot)text);
    }

    /// <summary>Shows a description whose text follows a signal; empty for none.</summary>
    public static TextEditorNode HelpText(this TextEditorNode node, Signal<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return node.HelpText(() => text.Value);
    }
}
