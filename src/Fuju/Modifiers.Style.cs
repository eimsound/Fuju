using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// Visual modifiers: decoration, colours, text, opacity and paint-time transforms, state styles, transitions,
/// themes, and enter and exit animations.
/// </summary>
/// <remarks>
/// <para>
/// Every colour, border, radius, text style, motion and elevation can be given as a fixed value, a tracked
/// function, a signal, or a <i>theme token</i> (<c>FluentColors</c>, <c>FluentStrokes</c>,
/// <see cref="ThemeMetrics"/>, <c>FluentTextStyles</c>, <c>FluentMotion</c>,
/// <c>FluentElevation</c>, or an application's own). A node keeps the token and resolves it against the
/// theme in effect when it paints, so switching theme repaints without rebuilding or re-running bindings.
/// </para>
/// <para>
/// <b>State styles</b> (<c>.Hover</c>, <c>.Pressed</c>, <c>.Focused</c>, <c>.FocusVisible</c>, <c>.DragOver</c>,
/// <c>.Disabled</c>) list the paint properties to override while a state holds. They combine per property in that
/// order, later ones winning: pressed over hover, focused over pressed, focus-visible over focused, drag-over over
/// all of them. While the node or an ancestor is disabled only <c>.Disabled</c> applies. They are evaluated when a state or an input changes, never
/// per frame, and only repaint.
/// </para>
/// <para>
/// <b>Inherited properties.</b> The foreground colour and the text properties (family, size, weight, slant, line
/// height, text style) apply to text in the node's subtree that does not set its own. Changing a text property of
/// a mounted node lays out the text that inherits it; changing the foreground only repaints.
/// </para>
/// <para>
/// <b>Transitions</b> (<c>.Transition(...)</c>) animate a property whenever its value changes, including through a
/// state style, so hover and press fade as WinUI's do. Paint properties animate without layout. Layout properties
/// (sizes, padding) are animated by binding them to an <see cref="Animated{T}"/>, which lays out every frame.
/// </para>
/// </remarks>
public static partial class Modifiers
{
    // ---- Decoration ----

    /// <summary>Sets the background colour.</summary>
    [Modifier]
    public static T Background<T>(this T node, Color color)
        where T : Node
    {
        node.BackgroundColor = color;
        return node;
    }

    /// <summary>Sets the background colour to a theme token, resolved when the node paints.</summary>
    [Modifier]
    public static T Background<T>(this T node, ColorToken color)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.SetBackground(ColorValue.Of(color));
        style.Touch();
        return node;
    }

    /// <summary>Sets a border of the same width on every side. It is drawn inside the node and takes no layout space.</summary>
    [Modifier]
    public static T Border<T>(this T node, float width, Color color)
        where T : Node
    {
        node.BorderWidths = new Insets(width);
        node.BorderColor = color;
        return node;
    }

    /// <summary>
    /// Sets a border with a width per side, in direction-relative terms: the start width is on the left in
    /// left-to-right layout and on the right in right-to-left layout.
    /// </summary>
    [Modifier]
    public static T Border<T>(this T node, Insets widths, Color color)
        where T : Node
    {
        node.BorderWidths = widths;
        node.BorderColor = color;
        return node;
    }

    /// <summary>Sets a border of one width in a theme colour.</summary>
    [Modifier]
    public static T Border<T>(this T node, float width, ColorToken color)
        where T : Node => SetBorder(node, new Insets(width), new StrokeValue { Color = ColorValue.Of(color) });

    /// <summary>Sets a border with a width per side in a theme colour.</summary>
    [Modifier]
    public static T Border<T>(this T node, Insets widths, ColorToken color)
        where T : Node => SetBorder(node, widths, new StrokeValue { Color = ColorValue.Of(color) });

    /// <summary>Sets a border of one width in a theme stroke, such as <c>FluentStrokes.ControlElevationBorder</c>.</summary>
    [Modifier]
    public static T Border<T>(this T node, float width, StrokeToken stroke)
        where T : Node => SetBorder(node, new Insets(width), new StrokeValue { StrokeToken = stroke.Id });

    /// <summary>Sets a border with a width per side in a theme stroke.</summary>
    [Modifier]
    public static T Border<T>(this T node, Insets widths, StrokeToken stroke)
        where T : Node => SetBorder(node, widths, new StrokeValue { StrokeToken = stroke.Id });

    /// <summary>
    /// Draws the node's border whole, dashed or dotted, as CSS's <c>border-style</c> does, on every side it has a width on:
    /// <c>.Border(1, color).BorderStyle(BorderStyle.Dashed)</c>, or by a pattern in logical pixels,
    /// <c>.BorderStyle(new BorderStyle(new DashPattern([6, 3])))</c>.
    /// </summary>
    [Modifier]
    public static T BorderStyle<T>(this T node, BorderStyle style)
        where T : Node
    {
        NodeStyle data = node.StyleData;
        data.Local.BorderStyle(style);
        data.Touch();
        return node;
    }

    /// <summary>Draws the node's border in a style the theme gives.</summary>
    [Modifier]
    public static T BorderStyle<T>(this T node, ThemeToken<BorderStyle> style)
        where T : Node
    {
        NodeStyle data = node.StyleData;
        data.Local.BorderStyle(style);
        data.Touch();
        return node;
    }

    /// <summary>Rounds every corner by the same radius.</summary>
    [Modifier]
    public static T CornerRadius<T>(this T node, float radius)
        where T : Node
    {
        node.CornerRadii = new CornerRadii(radius);
        return node;
    }

    /// <summary>Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.</summary>
    [Modifier]
    public static T CornerRadius<T>(this T node, CornerRadii radii)
        where T : Node
    {
        node.CornerRadii = radii;
        return node;
    }

    /// <summary>
    /// Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout:
    /// <c>.CornerRadius(RelativeCornerRadii.Start(4))</c> rounds the left corners in left-to-right layout and the
    /// right ones in right-to-left layout. The clip, shadow and focus visual follow.
    /// </summary>
    [Modifier]
    public static T CornerRadius<T>(this T node, RelativeCornerRadii radii)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        RadiiValue current = style.Local.RadiiValue;
        if ((style.Local.Set & StyleProperties.CornerRadii) != 0 && current.Relative && current.Token == 0 && current.Radii == radii.Resolve(rightToLeft: false))
            return node;
        style.Local.CornerRadius(radii);
        style.Touch();
        return node;
    }

    /// <summary>Rounds every corner by a theme metric, such as <see cref="ThemeMetrics.CornerRadius"/>.</summary>
    [Modifier]
    public static T CornerRadius<T>(this T node, MetricToken radius)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.CornerRadius(radius);
        style.Touch();
        return node;
    }

    /// <summary>Confines the node's descendants to its bounds, for painting and hit testing.</summary>
    public static T Clip<T>(this T node)
        where T : Node
    {
        node.ClipsContent = true;
        return node;
    }

    /// <summary>
    /// Confines the node's background, border, content and descendants (leaving outer shadows and focus rings
    /// unclipped) and hit testing to <paramref name="shape"/>; <see langword="null"/> removes the clip.
    /// </summary>
    [Modifier]
    public static T Clip<T>(this T node, IShape? shape)
        where T : Node
    {
        node.ClipShape = shape;
        return node;
    }

    /// <summary>
    /// Confines the node's background, border, content and descendants and hit testing to <paramref name="path"/>
    /// in logical coordinates; <see langword="null"/> removes the clip.
    /// </summary>
    [Modifier]
    public static T Clip<T>(this T node, VectorPath? path)
        where T : Node
    {
        node.ClipShape = path is null ? null : Shapes.Path(path);
        return node;
    }

    /// <summary>
    /// Confines the node's background, border, content and descendants and hit testing to contours built for its
    /// size; state reads inside <paramref name="build"/> are tracked automatically for repaint.
    /// </summary>
    public static T Clip<T>(this T node, Action<PathBuilder, Size> build)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(build);
        node.ClipShape = Shapes.Custom(build);
        return node;
    }

    /// <summary>Casts the shadow of a theme depth, such as <see cref="ThemeElevation.Popup"/>.</summary>
    [Modifier]
    public static T Elevation<T>(this T node, ElevationToken elevation)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.Elevation(elevation);
        style.Touch();
        return node;
    }

    /// <summary>
    /// Stops the node's background at the inside of its border, so that the border shows what is behind the node, as
    /// WinUI's <c>BackgroundSizing = InnerBorderEdge</c> does; <see langword="false"/> fills under the border again.
    /// </summary>
    public static T BackgroundInsideBorder<T>(this T node, bool inside = true)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.BackgroundInsideBorder(inside);
        style.Touch();
        return node;
    }

    // ---- Foreground and text ----

    /// <summary>
    /// Sets the foreground colour: the colour of the text in the node's subtree that sets none of its own. On a
    /// text node, its own colour.
    /// </summary>
    [Modifier]
    public static T Foreground<T>(this T node, Color color)
        where T : Node => SetForeground(node, ColorValue.Of(color));

    /// <summary>Sets the foreground colour to a theme token.</summary>
    [Modifier]
    public static T Foreground<T>(this T node, ColorToken color)
        where T : Node => SetForeground(node, ColorValue.Of(color));

    /// <summary>Sets the text colour.</summary>
    [Modifier]
    public static TextNode Color(this TextNode node, Color color)
    {
        node.TextColor = color;
        return node;
    }

    /// <summary>Sets the text colour to a theme token.</summary>
    [Modifier]
    public static TextNode Color(this TextNode node, ColorToken color)
    {
        node.SetColor(ColorValue.Of(color));
        return node;
    }

    /// <summary>Sets the font size, in logical pixels: a text node's own, or that inherited by the text in a subtree.</summary>
    [Modifier]
    public static T FontSize<T>(this T node, float size)
        where T : Node
    {
        if (node is TextNode text)
        {
            text.TextSize = size;
            return node;
        }

        return SetText(node, static (s, v) => s.FontSize(v), size);
    }

    /// <summary>
    /// Sets a text node's font to one face exactly: one family name, a weight and a slant, which replace what the node
    /// inherits; a <see langword="null"/> family is the system's interface font.
    /// </summary>
    /// <remarks>
    /// For application text, <see cref="Font{T}(T, FontFamily)"/> with <see cref="FontWeight{T}(T, int)"/> and
    /// <see cref="Italic{T}(T, bool)"/> say the same, take a list of families and work on containers too.
    /// </remarks>
    [Modifier]
    public static TextNode Font(this TextNode node, FontDescriptor font)
    {
        node.FontDescriptor = font;
        return node;
    }

    /// <summary>
    /// Sets the font family list: a text node's own, or that inherited by the text in a subtree. The first family the
    /// system has, or the application loaded (<see cref="FontFamily.FromResource"/>), is used.
    /// </summary>
    [Modifier]
    public static T Font<T>(this T node, FontFamily family)
        where T : Node => SetText(node, static (s, v) => s.Font(v), family);

    /// <summary>Sets the font weight (100 to 900) inherited by the text in a subtree.</summary>
    [Modifier]
    public static T FontWeight<T>(this T node, int weight)
        where T : Node => SetText(node, static (s, v) => s.FontWeight(v), weight);

    /// <summary>
    /// Makes text italic, or upright with <see langword="false"/>: a text node's own slant, or that inherited by the text
    /// in a subtree. Within the family the text system picks the italic face; where a family has none, DirectWrite and
    /// the Linux text system slant the upright one and Core Text uses the family's nearest face.
    /// </summary>
    [Modifier]
    public static T Italic<T>(this T node, bool italic)
        where T : Node => SetText(node, static (s, v) => s.Italic(v), italic);

    /// <summary>Makes text italic: a text node's own slant, or that inherited by the text in a subtree.</summary>
    public static T Italic<T>(this T node)
        where T : Node => node.Italic(true);

    /// <summary>
    /// Sets the language of the text in a subtree, or of a text node, as a BCP 47 tag such as <c>"ja"</c>,
    /// <c>"zh-Hans"</c>, <c>"zh-Hant"</c>, <c>"ko"</c> or <c>"en-GB"</c>; <see langword="null"/> inherits it from the
    /// parent, and at the root from <see cref="Window.Language"/>.
    /// </summary>
    /// <remarks>
    /// The language steers how the text system draws characters that several languages share: above all which face
    /// Chinese, Japanese and Korean ideographs come from (the same code point has a different form in each), and the
    /// language-specific forms a font has (OpenType <c>locl</c>). It translates nothing and changes neither direction,
    /// line breaking nor the text. Changing it lays the text out again. A screen reader is told it as well, and speaks the
    /// text with that language's voice and rules where the system passes it on.
    /// </remarks>
    /// <exception cref="ArgumentException">The tag has characters other than ASCII letters, digits, hyphens and underscores.</exception>
    [Modifier]
    public static T Language<T>(this T node, string? language)
        where T : Node => SetText(node, static (s, v) => s.Language(v), language);

    /// <summary>Sets the line height in logical pixels: a text node's own, or that inherited by the text in a subtree.</summary>
    [Modifier]
    public static T LineHeight<T>(this T node, float height)
        where T : Node
    {
        if (node is TextNode text)
        {
            text.TextLineHeight = height;
            return node;
        }

        return SetText(node, static (s, v) => s.LineHeight(v), height);
    }

    /// <summary>
    /// Sets an entry of the theme's type ramp, such as <c>FluentTextStyles.Subtitle</c>: a text node's own,
    /// or that inherited by the text in a subtree. Properties set directly still win over it.
    /// </summary>
    [Modifier]
    public static T TextStyle<T>(this T node, TextStyleToken style)
        where T : Node
    {
        if (node is TextNode text)
        {
            text.SetTextStyle(style);
            return node;
        }

        return SetText(node, static (s, v) => s.TextStyle(v), style);
    }

    /// <summary>
    /// Sets OpenType feature settings: a text node's own, or those inherited by the text in a subtree. They join the
    /// settings of the ancestors per feature, the nearer setting of a feature winning, and a span's join its text's.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Features choose among a font's glyphs: <see cref="Typography.FontFeatures.TabularFigures"/> for numbers that line
    /// up in columns and keep their place as they change, <see cref="Typography.FontFeatures.NoLigatures"/> for code,
    /// <see cref="Typography.FontFeatures.SmallCaps"/>, <see cref="Typography.FontFeatures.StylisticSet"/> and any other
    /// tag through <see cref="Typography.FontFeatures.Of(string, int)"/>. A feature the font lacks does nothing. Changing
    /// them lays the text out again.
    /// </para>
    /// </remarks>
    [Modifier]
    public static T FontFeatures<T>(this T node, Typography.FontFeatures features)
        where T : Node => SetText(node, static (s, v) => s.FontFeatures(v), features);

    /// <summary>
    /// Sets variable font axis settings: a text node's own, or those inherited by the text in a subtree, joined per axis
    /// with those of the ancestors. Each applies to a face that has the axis, clamped to its range; <c>wght</c> wins over
    /// the weight, <c>ital</c> and <c>slnt</c> over the slant, <c>opsz</c> over automatic optical sizing.
    /// </summary>
    [Modifier]
    public static T FontVariations<T>(this T node, Typography.FontVariations variations)
        where T : Node => SetText(node, static (s, v) => s.FontVariations(v), variations);

    /// <summary>
    /// Sets the space added after each character, in ems (fractions of the font size, so that it scales with the text):
    /// a text node's own, or that inherited by the text in a subtree. 0.05 adds a twentieth of the font size; negative
    /// values tighten. As with CSS's <c>letter-spacing</c>, a grapheme cluster counts as one character and text with
    /// spacing is shaped without its optional ligatures (<c>liga</c>, <c>clig</c>, <c>dlig</c>, <c>hlig</c>) unless
    /// <see cref="FontFeatures{T}(T, Typography.FontFeatures)"/> turns them on.
    /// </summary>
    [Modifier]
    public static T LetterSpacing<T>(this T node, float em)
        where T : Node => SetText(node, static (s, v) => s.LetterSpacing(v), em);

    /// <summary>
    /// Sets whether a variable font's optical size axis follows the font size (<see cref="Typography.OpticalSizing.Auto"/>,
    /// the default) or stays at the font's default: a text node's own, or that inherited by the text in a subtree.
    /// </summary>
    public static T OpticalSizing<T>(this T node, Typography.OpticalSizing sizing)
        where T : Node => SetText(node, static (s, v) => s.OpticalSizing((Typography.OpticalSizing)v), (byte)sizing);

    /// <summary>
    /// Sets whether adjacent full-width Chinese and Japanese punctuation marks give up the blank between them
    /// (<see cref="Typography.TextSpacingTrim.Normal"/>, the default) or keep their full width
    /// (<see cref="Typography.TextSpacingTrim.SpaceAll"/>, for text set on a grid): a text node's own, or that
    /// inherited by the text in a subtree.
    /// </summary>
    public static T TextSpacingTrim<T>(this T node, Typography.TextSpacingTrim trim)
        where T : Node => SetText(node, static (s, v) => s.TextSpacingTrim((Typography.TextSpacingTrim)v), (byte)trim);

    /// <summary>
    /// Sets where a text's box starts above its first line and ends below its last: a text node's own, or that inherited
    /// by the text nodes in a subtree. By default the box holds whole lines, and a font leaves more space above its
    /// letters than below them, so letters centred by their box stand a little low; a box from
    /// <see cref="TextTopEdge.CapHeight"/> to <see cref="TextBottomEdge.Baseline"/> is centred, padded and aligned by the
    /// capital letters themselves.
    /// </summary>
    /// <remarks>
    /// Only the box changes: the lines, the space between them, the selection's highlight and the glyphs stay as they
    /// were, and what is drawn above or below the box is not cut off. The letters measured are those of the text's own
    /// font at its size, not of spans in other fonts; the edges are on the device pixel grid. A text box and text a
    /// canvas draws keep whole lines.
    /// </remarks>
    [Modifier]
    public static T TextEdges<T>(this T node, TextTopEdge top, TextBottomEdge bottom)
        where T : Node => SetText(node, static (s, v) => s.TextEdges((TextTopEdge)(v >> 8), (TextBottomEdge)(v & 0xFF)), ((int)top << 8) | (int)bottom);

    // ---- Opacity and transforms ----

    /// <summary>
    /// Sets the opacity of the node and everything inside it as one group, from 0 to 1. Paint only. Below one,
    /// the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do
    /// not show through each other; one draws directly, without a layer. Can be animated and set by state styles,
    /// like every style property; the same value as <see cref="Node.GroupOpacity"/>.
    /// </summary>
    [Modifier]
    public static T Opacity<T>(this T node, float opacity)
        where T : Node => EditLocal(node, static (s, v) => s.Opacity(v), opacity);

    /// <summary>
    /// Moves the node and its subtree, without layout: where it is drawn, hit by the pointer and reported to accessibility.
    /// The offset is physical: a positive x moves right in right-to-left layout too.
    /// </summary>
    [Modifier]
    public static T Translate<T>(this T node, Point offset)
        where T : Node => EditLocal(node, static (s, v) => s.Translate(v.X, v.Y), offset);

    /// <summary>Moves the node and its subtree by a physical offset (see <see cref="Translate{T}(T, Point)"/>).</summary>
    public static T Translate<T>(this T node, float x, float y)
        where T : Node => node.Translate(new Point(x, y));

    /// <summary>
    /// Scales the node and its subtree about its transform origin (its centre by default), without layout: where it is
    /// drawn, hit by the pointer and reported to accessibility.
    /// </summary>
    [Modifier]
    public static T Scale<T>(this T node, float scale)
        where T : Node => EditLocal(node, static (s, v) => s.Scale(v), scale);

    /// <summary>
    /// Scales the node and its subtree on each axis about its transform origin; a negative scale mirrors it. See
    /// <see cref="Scale{T}(T, float)"/>.
    /// </summary>
    public static T Scale<T>(this T node, float x, float y)
        where T : Node => EditLocal(node, static (s, v) => s.Scale(v.X, v.Y), new Point(x, y));

    /// <summary>
    /// Turns the node and its subtree about its transform origin by an angle in degrees, clockwise on screen, without
    /// layout: where it is drawn, hit by the pointer and reported to accessibility.
    /// </summary>
    [Modifier]
    public static T Rotate<T>(this T node, float degrees)
        where T : Node => EditLocal(node, static (s, v) => s.Rotate(v), degrees);

    /// <summary>
    /// Maps the node and its subtree by an affine matrix, after its scale and turn, about its transform origin, without
    /// layout: a skew, or a map given whole.
    /// </summary>
    [Modifier]
    public static T Transform<T>(this T node, AffineTransform matrix)
        where T : Node => EditLocal(node, static (s, v) => s.Transform(v), matrix);

    /// <summary>
    /// The point the node scales and turns about, as a fraction of its box: (0, 0) its top-left corner, (0.5, 0.5) its
    /// centre, the default.
    /// </summary>
    [Modifier]
    public static T TransformOrigin<T>(this T node, Point origin)
        where T : Node => EditLocal(node, static (s, v) => s.TransformOrigin(v.X, v.Y), origin);

    /// <summary>The point the node scales and turns about (see <see cref="TransformOrigin{T}(T, Point)"/>).</summary>
    public static T TransformOrigin<T>(this T node, float x, float y)
        where T : Node => node.TransformOrigin(new Point(x, y));

    // ---- Shared styles and state styles ----

    /// <summary>
    /// Applies a shared style: its properties as if set by their modifiers here (later modifiers win), its state
    /// layers and transitions, its padding and cursor. The style is frozen and its layers are shared, not copied.
    /// </summary>
    public static T Style<T>(this T node, Style style)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(style);
        style.Freeze();
        NodeStyle data = node.StyleData;
        data.Local.MergeFrom(style);
        if (node is TextNode text && (style.Set & StyleProperties.Foreground) != 0)
            text.SetColor(style.ForegroundValue);
        data.Local.AppendTransitions(style.Transitions);
        if (style.HasLayers)
        {
            Interaction interaction = node.Interaction;
            interaction.Hover = Combine(interaction.Hover, style.HoverLayer);
            interaction.Pressed = Combine(interaction.Pressed, style.PressedLayer);
            interaction.Focused = Combine(interaction.Focused, style.FocusedLayer);
            interaction.FocusVisible = Combine(interaction.FocusVisible, style.FocusVisibleLayer);
            interaction.Disabled = Combine(interaction.Disabled, style.DisabledLayer);
            interaction.DragOver = Combine(interaction.DragOver, style.DragOverLayer);
        }

        if (style.PaddingValue is { } padding)
            node.ContentPadding = padding;
        if (style.CursorValue is { } cursor)
            node.Cursor(cursor);
        if ((style.Set & StyleProperties.Text) != 0)
            node.InvalidateInheritedText();
        data.Touch();
        return node;
    }

    /// <summary>Overrides paint properties while the pointer is over the node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides: <c>s =&gt; s.Background(...)</c>.</param>
    public static T Hover<T>(this T node, Action<Style> style)
        where T : Node => AddLayer(node, Layer(style), static (i, l) => i.Hover = Combine(i.Hover, l));

    /// <summary>Overrides paint properties while the pointer is over the node, with a shared style.</summary>
    public static T Hover<T>(this T node, Style style)
        where T : Node => AddLayer(node, Shared(style), static (i, l) => i.Hover = Combine(i.Hover, l));

    /// <summary>Overrides paint properties while the node is pressed. Takes precedence over <see cref="Hover{T}(T, Action{Style})"/>.</summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides: <c>s =&gt; s.Background(...)</c>.</param>
    public static T Pressed<T>(this T node, Action<Style> style)
        where T : Node => AddLayer(node, Layer(style), static (i, l) => i.Pressed = Combine(i.Pressed, l));

    /// <summary>Overrides paint properties while the node is pressed, with a shared style.</summary>
    public static T Pressed<T>(this T node, Style style)
        where T : Node => AddLayer(node, Shared(style), static (i, l) => i.Pressed = Combine(i.Pressed, l));

    /// <summary>
    /// Overrides paint properties while the node has focus and its window has keyboard focus. Takes precedence
    /// over hover and pressed styles.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides: <c>s =&gt; s.BorderColor(...)</c>.</param>
    public static T Focused<T>(this T node, Action<Style> style)
        where T : Node => AddLayer(node, Layer(style), static (i, l) => i.Focused = Combine(i.Focused, l));

    /// <summary>Overrides paint properties while the node has focus, with a shared style.</summary>
    public static T Focused<T>(this T node, Style style)
        where T : Node => AddLayer(node, Shared(style), static (i, l) => i.Focused = Combine(i.Focused, l));

    /// <summary>
    /// Overrides paint properties while the node has focus that arrived by keyboard (<c>Tab</c>), the usual
    /// condition for a focus visual: <c>s =&gt; s.FocusVisual()</c>. Takes precedence over every other state but
    /// disabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides.</param>
    public static T FocusVisible<T>(this T node, Action<Style> style)
        where T : Node => AddLayer(node, Layer(style), static (i, l) => i.FocusVisible = Combine(i.FocusVisible, l));

    /// <summary>Overrides paint properties while the node has keyboard focus, with a shared style.</summary>
    public static T FocusVisible<T>(this T node, Style style)
        where T : Node => AddLayer(node, Shared(style), static (i, l) => i.FocusVisible = Combine(i.FocusVisible, l));

    /// <summary>
    /// Overrides paint properties while the node or an ancestor is disabled. While it applies, no other state
    /// style does.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides: <c>s =&gt; s.Background(...)</c>.</param>
    public static T Disabled<T>(this T node, Action<Style> style)
        where T : Node => AddLayer(node, Layer(style), static (i, l) => i.Disabled = Combine(i.Disabled, l));

    /// <summary>Overrides paint properties while the node or an ancestor is disabled, with a shared style.</summary>
    public static T Disabled<T>(this T node, Style style)
        where T : Node => AddLayer(node, Shared(style), static (i, l) => i.Disabled = Combine(i.Disabled, l));

    // ---- Transitions ----

    /// <summary>
    /// Animates changes of paint properties over a duration and curve, including changes made by state styles.
    /// A later transition for the same property replaces an earlier one.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="properties">Which properties, such as <see cref="StyleProperties.Background"/>.</param>
    /// <param name="motion">The duration and curve.</param>
    public static T Transition<T>(this T node, StyleProperties properties, Motion motion)
        where T : Node => AddTransition(node, new TransitionSpec { Properties = properties, Motion = motion });

    /// <summary>Animates changes of paint properties with a theme motion, such as <see cref="ThemeMotion.StateChange"/>.</summary>
    public static T Transition<T>(this T node, StyleProperties properties, MotionToken motion)
        where T : Node => AddTransition(node, new TransitionSpec { Properties = properties, MotionToken = motion.Id });

    /// <summary>Animates changes of paint properties on a spring, which keeps its velocity when a change interrupts it.</summary>
    public static T Transition<T>(this T node, StyleProperties properties, Spring spring)
        where T : Node => AddTransition(node, new TransitionSpec { Properties = properties, IsSpring = true, Spring = spring });

    /// <summary>Animates changes of paint properties on a spring the theme defines (<see cref="ThemeToken{T}"/>).</summary>
    public static T Transition<T>(this T node, StyleProperties properties, ThemeToken<Spring> spring)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(spring);
        return AddTransition(node, new TransitionSpec { Properties = properties, IsSpring = true, SpringToken = spring });
    }

    /// <summary>Animates changes of paint properties over a duration, linearly.</summary>
    public static T Transition<T>(this T node, StyleProperties properties, TimeSpan duration)
        where T : Node => node.Transition(properties, new Motion(duration));

    // ---- Enter and exit ----

    /// <summary>
    /// Makes the node enter: when it is added to a window that is already showing (a <c>Show</c> branch, a
    /// <c>Dynamic</c> block's new subtree, a <c>For</c> or <c>List</c> item added to the source, or any insertion), it
    /// starts from the listed paint properties and animates to its own. A <c>List</c> item that is created because it
    /// scrolled into view does not enter.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="from">The values it enters from: <c>s =&gt; s.Opacity(0).Translate(0, 8)</c>.</param>
    /// <param name="motion">How; <see cref="ThemeMotion.Enter"/> (250 ms, fast out slow in) by default.</param>
    public static T Enter<T>(this T node, Action<Style> from, MotionToken motion = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Enter = Layer(from);
        style.EnterSpec = new TransitionSpec { MotionToken = (motion.IsDefined ? motion : ThemeMotion.Enter).Id };
        return node;
    }

    /// <summary>
    /// Makes the node exit: when its <c>Show</c> branch, <c>Dynamic</c> subtree, or <c>For</c> or <c>List</c> item is
    /// removed, it stays, painted but out of reach of input and focus, while it animates to the listed paint
    /// properties, and is removed after. A <c>List</c> item that scrolls out of view goes at once.
    /// </summary>
    /// <param name="node">The node: the root of the branch or item.</param>
    /// <param name="to">The values it exits to: <c>s =&gt; s.Opacity(0)</c>.</param>
    /// <param name="motion">How; <see cref="ThemeMotion.Exit"/> (167 ms) by default.</param>
    /// <remarks>
    /// The removed branch's scope is disposed at once, so its bindings stop and the node keeps its last values. If
    /// the window closes or an ancestor is removed first, the node goes without finishing its exit.
    /// </remarks>
    public static T Exit<T>(this T node, Action<Style> to, MotionToken motion = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Exit = Layer(to);
        style.ExitSpec = new TransitionSpec { MotionToken = (motion.IsDefined ? motion : ThemeMotion.Exit).Id };
        return node;
    }

    /// <summary>
    /// Makes the node enter on a spring (<see cref="Enter{T}(T, Action{Style}, MotionToken)"/>): the entrance has no
    /// duration and ends when the spring settles.
    /// </summary>
    public static T Enter<T>(this T node, Action<Style> from, Spring spring)
        where T : Node => SetEnter(node, from, new TransitionSpec { IsSpring = true, Spring = spring });

    /// <summary>Makes the node enter on a spring the theme defines.</summary>
    public static T Enter<T>(this T node, Action<Style> from, ThemeToken<Spring> spring)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(spring);
        return SetEnter(node, from, new TransitionSpec { IsSpring = true, SpringToken = spring });
    }

    /// <summary>
    /// Makes the node exit on a spring (<see cref="Exit{T}(T, Action{Style}, MotionToken)"/>). The exit ends, and the
    /// node goes, when every property it animates has settled: within the spring's threshold of its target and moving
    /// at less than ten times that per second. The node leaves focus and the semantic tree as the exit begins.
    /// </summary>
    public static T Exit<T>(this T node, Action<Style> to, Spring spring)
        where T : Node => SetExit(node, to, new TransitionSpec { IsSpring = true, Spring = spring });

    /// <summary>Makes the node exit on a spring the theme defines; see <see cref="Exit{T}(T, Action{Style}, Spring)"/>.</summary>
    public static T Exit<T>(this T node, Action<Style> to, ThemeToken<Spring> spring)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(spring);
        return SetExit(node, to, new TransitionSpec { IsSpring = true, SpringToken = spring });
    }

    private static T SetEnter<T>(T node, Action<Style> from, TransitionSpec spec)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Enter = Layer(from);
        style.EnterSpec = spec;
        return node;
    }

    private static T SetExit<T>(T node, Action<Style> to, TransitionSpec spec)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Exit = Layer(to);
        style.ExitSpec = spec;
        return node;
    }

    /// <summary>
    /// Times some properties of the entrance (<see cref="Enter{T}(T, Action{Style}, MotionToken)"/>) differently from the
    /// rest, as a storyboard times each of its animations: a popup slides over 367 ms while it fades in over 83 ms after
    /// 83 ms (<paramref name="delay"/>, a storyboard key frame's begin time). Later calls win for the properties they name.
    /// </summary>
    public static T EnterTiming<T>(this T node, StyleProperties properties, Motion motion, TimeSpan delay = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.EnterTimings = PropertyTimingTable.Add(style.EnterTimings, properties, motion, delay);
        return node;
    }

    /// <summary>Times some properties of the entrance on a spring that starts after <paramref name="delay"/>.</summary>
    public static T EnterTiming<T>(this T node, StyleProperties properties, Spring spring, TimeSpan delay = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.EnterTimings = PropertyTimingTable.Add(style.EnterTimings, properties, spring, null, delay);
        return node;
    }

    /// <summary>Times some properties of the entrance on a spring the theme defines, starting after <paramref name="delay"/>.</summary>
    public static T EnterTiming<T>(this T node, StyleProperties properties, ThemeToken<Spring> spring, TimeSpan delay = default)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(spring);
        NodeStyle style = node.StyleData;
        style.EnterTimings = PropertyTimingTable.Add(style.EnterTimings, properties, default, spring, delay);
        return node;
    }

    /// <summary>Times some properties of the exit (<see cref="Exit{T}(T, Action{Style}, MotionToken)"/>) differently from the rest.</summary>
    public static T ExitTiming<T>(this T node, StyleProperties properties, Motion motion, TimeSpan delay = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.ExitTimings = PropertyTimingTable.Add(style.ExitTimings, properties, motion, delay);
        return node;
    }

    /// <summary>Times some properties of the exit on a spring that starts after <paramref name="delay"/>.</summary>
    public static T ExitTiming<T>(this T node, StyleProperties properties, Spring spring, TimeSpan delay = default)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.ExitTimings = PropertyTimingTable.Add(style.ExitTimings, properties, spring, null, delay);
        return node;
    }

    /// <summary>Times some properties of the exit on a spring the theme defines, starting after <paramref name="delay"/>.</summary>
    public static T ExitTiming<T>(this T node, StyleProperties properties, ThemeToken<Spring> spring, TimeSpan delay = default)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(spring);
        NodeStyle style = node.StyleData;
        style.ExitTimings = PropertyTimingTable.Add(style.ExitTimings, properties, default, spring, delay);
        return node;
    }

    // ---- Themes ----

    /// <summary>Makes the node and its subtree use a theme.</summary>
    [Modifier]
    public static T Theme<T>(this T node, Theme theme)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(theme);
        return ChangeTheme(node, theme, static (s, t) => s.ThemeOverride = t);
    }

    /// <summary>Makes the node and its subtree use another variant of the theme they inherit: a dark panel in a light window.</summary>
    [Modifier]
    public static T Theme<T>(this T node, ThemeVariant variant)
        where T : Node => ChangeTheme(node, (byte)variant, static (s, v) => s.ForcedVariant = (ThemeVariant)v); // A byte: FUJU0205.

    /// <summary>
    /// Makes the node and its subtree use a theme derived from the one they inherit, to override tokens for a
    /// subtree: <c>.Theme(t =&gt; t.With(b =&gt; b.Set(FluentColors.AccentFillColorDefault, brand)))</c>. The
    /// derivation runs again only when the inherited theme changes.
    /// </summary>
    public static T Theme<T>(this T node, Func<Theme, Theme> derive)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(derive);
        return ChangeTheme(node, derive, static (s, d) => s.DeriveTheme = d);
    }

    // ---- Helpers ----

    private static T SetBorder<T>(T node, Insets widths, StrokeValue stroke)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.BorderWidth(widths);
        style.Local.SetBorder(stroke);
        style.Touch();
        return node;
    }

    private static T SetForeground<T>(T node, ColorValue color)
        where T : Node
    {
        if (node is TextNode text)
        {
            text.SetColor(color);
            return node;
        }

        NodeStyle style = node.StyleData;
        style.Local.SetForeground(color);
        style.Touch();
        return node;
    }

    private static T EditLocal<T, TValue>(T node, Action<Style, TValue> edit, TValue value)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        edit(style.Local, value);
        style.Touch();
        return node;
    }

    private static T SetText<T, TValue>(T node, Action<Style, TValue> edit, TValue value)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        edit(style.Local, value);
        node.InvalidateInheritedText();
        style.Touch();
        return node;
    }

    private static Style Layer(Action<Style> style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var layer = new Style();
        style(layer);
        layer.CheckPaintOnly();
        layer.Freeze();
        return layer;
    }

    private static Style Shared(Style style)
    {
        ArgumentNullException.ThrowIfNull(style);
        style.CheckPaintOnly();
        style.Freeze();
        return style;
    }

    private static T AddLayer<T>(T node, Style layer, Action<Interaction, Style> install)
        where T : Node
    {
        install(node.Interaction, layer);
        node.StyleData.Touch();
        return node;
    }

    /// <summary>A layer that has both: the existing one shared if there is nothing to add, else a merged copy.</summary>
    internal static Style? Combine(Style? existing, Style? added)
    {
        if (added is null)
            return existing;
        if (existing is null)
            return added;
        Style merged = existing.CopyProperties();
        merged.MergeFrom(added);
        merged.AppendTransitions(existing.Transitions); // The transitions into the state; later ones win.
        merged.AppendTransitions(added.Transitions);
        merged.Freeze();
        return merged;
    }

    private static T AddTransition<T>(T node, TransitionSpec spec)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        style.Local.AddTransition(spec);
        style.Touch();
        return node;
    }

    private static T ChangeTheme<T, TValue>(T node, TValue value, Action<NodeStyle, TValue> set)
        where T : Node
    {
        NodeStyle style = node.StyleData;
        if (!node.IsMounted)
        {
            set(style, value);
            style.Touch();
            return node;
        }

        Theming.Theme before = node.ThemeAt();
        set(style, value);
        Theming.Theme after = node.ThemeAt();
        if (!before.HasSameMetrics(after))
            node.InvalidateInheritedText();
        else
            node.Host!.OnSubtreeInheritedChanged(node, text: false);
        style.Touch();
        return node;
    }
}
