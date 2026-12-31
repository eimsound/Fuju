using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>
/// A set of visual properties, each a value or a theme token, with optional state layers and transitions. Used in
/// two ways: as the overrides of a state style, written in place (<c>.Hover(s =&gt; s.Background(...))</c>), and as a
/// shared, named style built once and applied to many nodes with <c>.Style(...)</c>, which is how controls get
/// their look (see <c>ButtonStyles</c>).
/// </summary>
/// <remarks>
/// <para>
/// A style is mutable while it is being written and frozen once a node uses it, so that a shared style can be
/// referenced rather than copied: every button shares one set of state layers. Changing a frozen style throws.
/// </para>
/// <para>
/// State layers may set only paint properties (<see cref="StyleProperties.Paint"/>): entering or leaving a state
/// repaints and never lays out. Text and padding belong to the base style.
/// </para>
/// <para>
/// A control family's shared style is built from its tokens; <see cref="ColorToken"/> describes the whole recipe, with an
/// example.
/// </para>
/// </remarks>
public sealed class Style
{
    internal StyleProperties Set;
    internal ColorValue BackgroundValue;
    internal StrokeValue BorderValue;
    internal Insets BorderWidthsValue;
    internal RadiiValue RadiiValue;
    internal ColorValue ForegroundValue;
    internal float OpacityValue = 1;
    internal Point TranslationValue;
    internal float ScaleXValue = 1;
    internal float ScaleYValue = 1;
    internal float RotationValue;
    internal AffineTransform MatrixValue = AffineTransform.Identity;
    internal Point OriginValue = new(0.5f, 0.5f);
    internal RingValue RingValue;
    internal ShadowValue ShadowValue;
    internal bool InsideBorder;
    internal BorderStyleValue BorderStyleValue;

    internal FontFamily? FontFamilyValue;
    internal float FontSizeValue;
    internal int FontWeightValue;
    internal bool ItalicValue;
    internal float LineHeightValue;
    internal int TextStyleToken;
    internal string? LanguageValue;
    internal Typography.FontFeatures? FontFeaturesValue;
    internal Typography.FontVariations? FontVariationsValue;
    internal float LetterSpacingValue;
    internal byte OpticalSizingValue;
    internal byte TextSpacingTrimValue;
    internal byte TextTopEdgeValue;
    internal byte TextBottomEdgeValue;

    // Applied to the node when the style is: they belong to layout and input, not to this storage.
    internal Insets? PaddingValue;
    internal CursorShape? CursorValue;

    internal Style? HoverLayer;
    internal Style? PressedLayer;
    internal Style? FocusedLayer;
    internal Style? FocusVisibleLayer;
    internal Style? DisabledLayer;
    internal Style? DragOverLayer;
    internal TransitionSpec[]? Transitions;

    private bool _frozen;

    /// <summary>Creates an empty style.</summary>
    public Style()
    {
    }

    /// <summary>Whether the style can no longer change: a node uses it.</summary>
    public bool IsFrozen => _frozen;

    /// <summary>The properties this style sets, not counting its state layers.</summary>
    public StyleProperties Properties => Set;

    // ---- Paint properties ----

    /// <summary>Sets the background colour.</summary>
    public Style Background(Color color) => SetBackground(ColorValue.Of(color));

    /// <summary>Sets the background colour to a theme token.</summary>
    public Style Background(ColorToken token) => SetBackground(ColorValue.Of(token));

    /// <summary>Sets the border colour.</summary>
    public Style BorderColor(Color color) => SetBorder(new StrokeValue { Color = ColorValue.Of(color) });

    /// <summary>Sets the border colour to a theme token.</summary>
    public Style BorderColor(ColorToken token) => SetBorder(new StrokeValue { Color = ColorValue.Of(token) });

    /// <summary>Sets the border to a theme stroke, such as Fluent's elevation borders.</summary>
    public Style BorderColor(StrokeToken token) => SetBorder(new StrokeValue { StrokeToken = token.Id });

    /// <summary>Sets the same border width on every side. Borders are drawn inside the bounds and take no layout space.</summary>
    public Style BorderWidth(float width) => BorderWidth(new Insets(width));

    /// <summary>Sets a border width per side, in direction-relative terms (start and end follow the layout direction).</summary>
    public Style BorderWidth(Insets widths)
    {
        Change(StyleProperties.BorderWidths);
        BorderWidthsValue = widths;
        return this;
    }

    /// <summary>Sets a border of one width and colour.</summary>
    public Style Border(float width, Color color) => BorderWidth(width).BorderColor(color);

    /// <summary>Sets a border of one width and a colour token.</summary>
    public Style Border(float width, ColorToken token) => BorderWidth(width).BorderColor(token);

    /// <summary>Sets a border of one width and a theme stroke.</summary>
    public Style Border(float width, StrokeToken token) => BorderWidth(width).BorderColor(token);

    /// <summary>
    /// Draws the border whole, dashed or dotted (CSS <c>border-style</c>), on every side that has a width, round the corners
    /// and in whatever colour it has.
    /// </summary>
    public Style BorderStyle(BorderStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        Change(StyleProperties.BorderStyle);
        BorderStyleValue = new BorderStyleValue { Style = style };
        return this;
    }

    /// <summary>Draws the border in a style the theme gives.</summary>
    public Style BorderStyle(ThemeToken<BorderStyle> token)
    {
        ArgumentNullException.ThrowIfNull(token);
        Change(StyleProperties.BorderStyle);
        BorderStyleValue = new BorderStyleValue { Token = token };
        return this;
    }

    /// <summary>Rounds every corner by the same radius.</summary>
    public Style CornerRadius(float radius) => CornerRadius(new CornerRadii(radius));

    /// <summary>Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.</summary>
    public Style CornerRadius(CornerRadii radii)
    {
        Change(StyleProperties.CornerRadii);
        RadiiValue = new RadiiValue { Radii = radii };
        return this;
    }

    /// <summary>
    /// Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout:
    /// <c>.CornerRadius(RelativeCornerRadii.Start(4))</c> for the first part of a segmented control.
    /// </summary>
    public Style CornerRadius(RelativeCornerRadii radii)
    {
        Change(StyleProperties.CornerRadii);
        RadiiValue = new RadiiValue { Radii = radii.Resolve(rightToLeft: false), Relative = true };
        return this;
    }

    /// <summary>Rounds every corner by a theme metric, such as <see cref="ThemeMetrics.CornerRadius"/>.</summary>
    public Style CornerRadius(MetricToken token)
    {
        Change(StyleProperties.CornerRadii);
        RadiiValue = new RadiiValue { Token = token.Id };
        return this;
    }

    /// <summary>Sets the foreground colour: the colour of text in this node and its descendants that set none.</summary>
    public Style Foreground(Color color) => SetForeground(ColorValue.Of(color));

    /// <summary>Sets the foreground colour to a theme token.</summary>
    public Style Foreground(ColorToken token) => SetForeground(ColorValue.Of(token));

    /// <summary>Sets the text colour; the same as <see cref="Foreground(Fuju.Color)"/>.</summary>
    public Style Color(Color color) => Foreground(color);

    /// <summary>Sets the text colour to a theme token; the same as <see cref="Foreground(ColorToken)"/>.</summary>
    public Style Color(ColorToken token) => Foreground(token);

    /// <summary>
    /// Sets the opacity of the node and its subtree as one group, from 0 to 1: below one, the subtree is
    /// composited through an offscreen layer (see <see cref="Node.GroupOpacity"/>).
    /// </summary>
    public Style Opacity(float opacity)
    {
        Change(StyleProperties.Opacity);
        OpacityValue = Math.Clamp(opacity, 0, 1);
        return this;
    }

    /// <summary>
    /// Moves the node and its subtree, without layout: where it is drawn, hit and reported to accessibility. The offset is
    /// physical: a positive x moves right in right-to-left layout too.
    /// </summary>
    public Style Translate(float x, float y)
    {
        Change(StyleProperties.Translation);
        TranslationValue = new Point(x, y);
        return this;
    }

    /// <summary>
    /// Scales the node and its subtree about its transform origin (its centre unless <see cref="TransformOrigin"/> says
    /// otherwise), without layout: where it is drawn, hit and reported to accessibility.
    /// </summary>
    public Style Scale(float scale) => Scale(scale, scale);

    /// <summary>
    /// Scales the node and its subtree on each axis about its transform origin, without layout; a negative scale mirrors
    /// it. See <see cref="Scale(float)"/>.
    /// </summary>
    public Style Scale(float x, float y)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y))
            throw new ArgumentOutOfRangeException(float.IsFinite(x) ? nameof(y) : nameof(x));
        Change(StyleProperties.Scale);
        ScaleXValue = x;
        ScaleYValue = y;
        return this;
    }

    /// <summary>
    /// Turns the node and its subtree about its transform origin by an angle in degrees, clockwise on screen, without
    /// layout: where it is drawn, hit and reported to accessibility. A transition turns it through the angles between, so
    /// that 0 to 360 is a whole turn.
    /// </summary>
    public Style Rotate(float degrees)
    {
        if (!float.IsFinite(degrees))
            throw new ArgumentOutOfRangeException(nameof(degrees));
        Change(StyleProperties.Rotation);
        RotationValue = degrees;
        return this;
    }

    /// <summary>
    /// Maps the node and its subtree by an affine matrix, after its scale and turn, about its transform origin, without
    /// layout: a skew, or a map given whole. A transition moves each of its six numbers on its own.
    /// </summary>
    public Style Transform(in AffineTransform matrix)
    {
        if (!float.IsFinite(matrix.M11) || !float.IsFinite(matrix.M12) || !float.IsFinite(matrix.M21) || !float.IsFinite(matrix.M22) ||
            !float.IsFinite(matrix.OffsetX) || !float.IsFinite(matrix.OffsetY))
            throw new ArgumentOutOfRangeException(nameof(matrix));
        Change(StyleProperties.Matrix);
        MatrixValue = matrix;
        return this;
    }

    /// <summary>
    /// The point the node scales and turns about, as a fraction of its box: (0, 0) its top-left corner, (0.5, 0.5) its
    /// centre, the default. Physical, as the translation is.
    /// </summary>
    public Style TransformOrigin(float x, float y)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y))
            throw new ArgumentOutOfRangeException(float.IsFinite(x) ? nameof(y) : nameof(x));
        Change(StyleProperties.TransformOrigin);
        OriginValue = new Point(x, y);
        return this;
    }

    /// <summary>
    /// Draws a ring around the outside of the node, above its content, such as a focus ring. It takes no layout
    /// space and follows the node's corner radii.
    /// </summary>
    /// <param name="color">The ring's colour.</param>
    /// <param name="width">The ring's width, in logical pixels.</param>
    /// <param name="offset">The gap between the node's edge and the ring, in logical pixels.</param>
    public Style Ring(Color color, float width = 2, float offset = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        Change(StyleProperties.Ring);
        RingValue = new RingValue { Outer = ColorValue.Of(color), OuterWidth = width, Margin = offset + width };
        return this;
    }

    /// <summary>
    /// Draws Fluent's focus visual: an outer band of <see cref="ThemeColors.FocusOuter"/> around an
    /// inner one of <see cref="ThemeColors.FocusInner"/>, with the widths and margin of
    /// <see cref="ThemeMetrics"/> (2, 1 and 3).
    /// </summary>
    public Style FocusVisual() => FocusVisual(ThemeColors.FocusOuter, ThemeColors.FocusInner);

    /// <summary>
    /// Draws Fluent's focus visual with a control's own <c>FocusVisualMargin</c>: it starts
    /// <paramref name="horizontal"/> outside the bounds at the sides and <paramref name="vertical"/> above and below
    /// (WinUI's <c>FocusVisualMargin="-7,-3,-7,-3"</c> is 7 and 3).
    /// </summary>
    public Style FocusVisual(float horizontal, float vertical)
    {
        Change(StyleProperties.Ring);
        RingValue = new RingValue
        {
            Outer = ColorValue.Of(ThemeColors.FocusOuter),
            Inner = ColorValue.Of(ThemeColors.FocusInner),
            ThemeMetrics = true,
            HasOwnMargin = true,
            MarginX = horizontal,
            MarginY = vertical,
        };
        return this;
    }

    /// <summary>Draws a two-band focus visual in theme colours, with Fluent's widths and margin.</summary>
    public Style FocusVisual(ColorToken outer, ColorToken inner)
    {
        Change(StyleProperties.Ring);
        RingValue = new RingValue { Outer = ColorValue.Of(outer), Inner = ColorValue.Of(inner), ThemeMetrics = true };
        return this;
    }

    /// <summary>
    /// Casts the shadow of a depth, drawn with the scene's shadow primitive under the node's rounded bounds and cut
    /// out where the node is, so a translucent background does not show it.
    /// </summary>
    public Style Elevation(ElevationToken token)
    {
        Change(StyleProperties.Shadow);
        ShadowValue = new ShadowValue { Token = token.Id };
        return this;
    }

    /// <summary>Casts explicit shadows.</summary>
    public Style Shadow(Elevation elevation)
    {
        Change(StyleProperties.Shadow);
        ShadowValue = new ShadowValue { Elevation = elevation };
        return this;
    }

    /// <summary>
    /// Draws the background inside the border (WinUI's <c>BackgroundSizing="InnerBorderEdge"</c>) rather than under
    /// it, so that a translucent border shows what is behind the node rather than the background.
    /// </summary>
    public Style BackgroundInsideBorder(bool inside = true)
    {
        Change(StyleProperties.BackgroundSizing);
        InsideBorder = inside;
        return this;
    }

    // ---- Text (base styles only) ----

    /// <summary>Sets the font family list, inherited by text in the subtree.</summary>
    public Style Font(FontFamily family)
    {
        ArgumentNullException.ThrowIfNull(family);
        Change(StyleProperties.FontFamily);
        FontFamilyValue = family;
        return this;
    }

    /// <summary>Sets the font size in logical pixels, inherited by text in the subtree.</summary>
    public Style FontSize(float size)
    {
        if (!(size > 0))
            throw new ArgumentOutOfRangeException(nameof(size));
        Change(StyleProperties.FontSize);
        FontSizeValue = size;
        return this;
    }

    /// <summary>Sets the font weight (100 to 900), inherited by text in the subtree.</summary>
    public Style FontWeight(int weight)
    {
        Change(StyleProperties.FontWeight);
        FontWeightValue = weight;
        return this;
    }

    /// <summary>Sets whether text in the subtree is italic.</summary>
    public Style Italic(bool italic = true)
    {
        Change(StyleProperties.Italic);
        ItalicValue = italic;
        return this;
    }

    /// <summary>
    /// Sets the language of the text in the subtree, as a BCP 47 tag (<c>"ja"</c>, <c>"zh-Hans"</c>, <c>"en-GB"</c>);
    /// <see langword="null"/> inherits it from the parent, and at the root from <see cref="Window.Language"/>. See
    /// <see cref="Modifiers.Language{T}(T, string?)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The tag has characters other than ASCII letters, digits, hyphens and underscores.</exception>
    public Style Language(string? language)
    {
        Change(StyleProperties.Language);
        LanguageValue = Typography.TextLanguage.Normalize(language);
        return this;
    }

    /// <summary>Sets the line height in logical pixels, inherited; <see cref="float.NaN"/> for the font's own.</summary>
    public Style LineHeight(float height)
    {
        Change(StyleProperties.LineHeight);
        LineHeightValue = height;
        return this;
    }

    /// <summary>Sets an entry of the theme's type ramp, inherited, such as <c>FluentTextStyles.Body</c>.</summary>
    public Style TextStyle(TextStyleToken token)
    {
        Change(StyleProperties.TextStyle);
        TextStyleToken = token.Id;
        return this;
    }

    /// <summary>
    /// Sets OpenType feature settings, such as <see cref="Typography.FontFeatures.TabularFigures"/>, inherited by text in
    /// the subtree and combined per feature with those its ancestors set: the nearer setting of a feature wins.
    /// </summary>
    public Style FontFeatures(Typography.FontFeatures features)
    {
        ArgumentNullException.ThrowIfNull(features);
        Change(StyleProperties.FontFeatures);
        FontFeaturesValue = features;
        return this;
    }

    /// <summary>
    /// Sets variable font axis settings, such as <c>FontVariations.Width(85)</c>, inherited by text in the subtree and
    /// combined per axis with those its ancestors set: the nearer setting of an axis wins.
    /// </summary>
    public Style FontVariations(Typography.FontVariations variations)
    {
        ArgumentNullException.ThrowIfNull(variations);
        Change(StyleProperties.FontVariations);
        FontVariationsValue = variations;
        return this;
    }

    /// <summary>
    /// Sets the space added after each character, in ems (fractions of the font size: 0.05 adds a twentieth of it),
    /// inherited by text in the subtree; negative tightens.
    /// </summary>
    public Style LetterSpacing(float em)
    {
        if (!float.IsFinite(em))
            throw new ArgumentOutOfRangeException(nameof(em));
        Change(StyleProperties.LetterSpacing);
        LetterSpacingValue = em;
        return this;
    }

    /// <summary>Sets whether a variable font's optical size follows the font size, inherited by text in the subtree.</summary>
    public Style OpticalSizing(Typography.OpticalSizing sizing)
    {
        Change(StyleProperties.OpticalSizing);
        OpticalSizingValue = (byte)sizing;
        return this;
    }

    /// <summary>
    /// Sets whether adjacent full-width Chinese and Japanese punctuation marks give up the blank between them
    /// (<see cref="Typography.TextSpacingTrim.Normal"/>, the default), inherited by text in the subtree.
    /// </summary>
    public Style TextSpacingTrim(Typography.TextSpacingTrim trim)
    {
        Change(StyleProperties.TextSpacingTrim);
        TextSpacingTrimValue = (byte)trim;
        return this;
    }

    /// <summary>
    /// Sets where a text's box starts above its first line and ends below its last
    /// (the <c>.TextEdges(...)</c> modifier), inherited by text in the subtree.
    /// </summary>
    public Style TextEdges(Typography.TextTopEdge top, Typography.TextBottomEdge bottom)
    {
        Change(StyleProperties.TextEdges);
        TextTopEdgeValue = (byte)top;
        TextBottomEdgeValue = (byte)bottom;
        return this;
    }

    // ---- Applied to the node ----

    /// <summary>
    /// Sets the padding the node gets when the style is applied to it, in direction-relative terms (start and end
    /// follow the layout direction). A fixed value: padding belongs to layout.
    /// </summary>
    public Style Padding(Insets padding)
    {
        ThrowIfFrozen();
        PaddingValue = padding;
        return this;
    }

    /// <summary>Sets the cursor the node gets when the style is applied to it.</summary>
    public Style Cursor(CursorShape cursor)
    {
        ThrowIfFrozen();
        CursorValue = cursor;
        return this;
    }

    // ---- State layers and transitions ----

    /// <summary>Overrides paint properties while the pointer is over the node.</summary>
    public Style Hover(Action<Style> layer) => Layer(ref HoverLayer, layer);

    /// <summary>Overrides paint properties while the node is pressed. Takes precedence over hover.</summary>
    public Style Pressed(Action<Style> layer) => Layer(ref PressedLayer, layer);

    /// <summary>Overrides paint properties while the node has focus. Takes precedence over hover and pressed.</summary>
    public Style Focused(Action<Style> layer) => Layer(ref FocusedLayer, layer);

    /// <summary>Overrides paint properties while the node has keyboard focus. Takes precedence over <see cref="Focused"/>.</summary>
    public Style FocusVisible(Action<Style> layer) => Layer(ref FocusVisibleLayer, layer);

    /// <summary>Overrides paint properties while the node or an ancestor is disabled; the other states then do not apply.</summary>
    public Style Disabled(Action<Style> layer) => Layer(ref DisabledLayer, layer);

    /// <summary>
    /// Overrides paint properties while a compatible drag is over the node and the node is its drop target (see
    /// <c>.DropTarget(...)</c>). Takes precedence over every other state but disabled, as the node modifier
    /// <c>.DragOver(...)</c> does; in a style picked by a function it is that style's drag-over look.
    /// </summary>
    public Style DragOver(Action<Style> layer) => Layer(ref DragOverLayer, layer);

    /// <summary>Animates changes of some properties over a duration and curve, including those caused by state changes.</summary>
    /// <remarks>
    /// Declared inside a state's layer (hover, pressed, focused, focus-visible, drag-over or disabled), it times only the
    /// changes into that state (as a XAML visual state's storyboard does) and takes precedence there over the style's own
    /// transitions, even where the style declares none; of the states a node is in, the layer that takes precedence and
    /// times the property decides. Every paint property animates (the shadow too, both of an elevation's shadows) but
    /// <see cref="StyleProperties.BackgroundSizing"/> and <see cref="StyleProperties.BorderStyle"/>, switches, which change at once; the text properties change layout
    /// and change at once. Naming one is reported (FUJU0107).
    /// </remarks>
    public Style Transition(StyleProperties properties, Motion motion) =>
        AddTransition(new TransitionSpec { Properties = properties, Motion = motion });

    /// <summary>Animates changes of some properties with a theme motion, such as <see cref="ThemeMotion.StateChange"/>.</summary>
    public Style Transition(StyleProperties properties, MotionToken motion) =>
        AddTransition(new TransitionSpec { Properties = properties, MotionToken = motion.Id });

    /// <summary>Animates changes of some properties on a spring.</summary>
    public Style Transition(StyleProperties properties, Spring spring) =>
        AddTransition(new TransitionSpec { Properties = properties, IsSpring = true, Spring = spring });

    /// <summary>
    /// Animates changes of some properties on a spring each theme defines: a design's spring tokens, set per theme
    /// with <see cref="ThemeBuilder.Set{T}(ThemeToken{T}, T)"/>.
    /// </summary>
    public Style Transition(StyleProperties properties, ThemeToken<Spring> spring)
    {
        ArgumentNullException.ThrowIfNull(spring);
        return AddTransition(new TransitionSpec { Properties = properties, IsSpring = true, SpringToken = spring });
    }

    // ---- Internals ----

    /// <summary>
    /// Freezes the style, as its first use by a node does: from then on it can be shared and not changed. A style built
    /// once in a static property is frozen there, so that a mistake shows at once.
    /// </summary>
    public void Freeze()
    {
        if (_frozen)
            return;
        _frozen = true;
        HoverLayer?.Freeze();
        PressedLayer?.Freeze();
        FocusedLayer?.Freeze();
        FocusVisibleLayer?.Freeze();
        DisabledLayer?.Freeze();
        DragOverLayer?.Freeze();
    }

    internal bool HasLayers => HoverLayer is not null || PressedLayer is not null || FocusedLayer is not null || FocusVisibleLayer is not null || DisabledLayer is not null ||
        DragOverLayer is not null;

    /// <summary>A mutable copy of this style's own properties (not its layers or transitions).</summary>
    internal Style CopyProperties()
    {
        var copy = new Style();
        copy.MergeFrom(this);
        return copy;
    }

    /// <summary>Copies every property <paramref name="other"/> sets, replacing this style's values.</summary>
    internal void MergeFrom(Style other)
    {
        StyleProperties set = other.Set;
        if ((set & StyleProperties.Background) != 0)
            BackgroundValue = other.BackgroundValue;
        if ((set & StyleProperties.BorderColor) != 0)
            BorderValue = other.BorderValue;
        if ((set & StyleProperties.BorderWidths) != 0)
            BorderWidthsValue = other.BorderWidthsValue;
        if ((set & StyleProperties.CornerRadii) != 0)
            RadiiValue = other.RadiiValue;
        if ((set & StyleProperties.Foreground) != 0)
            ForegroundValue = other.ForegroundValue;
        if ((set & StyleProperties.Opacity) != 0)
            OpacityValue = other.OpacityValue;
        if ((set & StyleProperties.Translation) != 0)
            TranslationValue = other.TranslationValue;
        if ((set & StyleProperties.Scale) != 0)
        {
            ScaleXValue = other.ScaleXValue;
            ScaleYValue = other.ScaleYValue;
        }

        if ((set & StyleProperties.Rotation) != 0)
            RotationValue = other.RotationValue;
        if ((set & StyleProperties.Matrix) != 0)
            MatrixValue = other.MatrixValue;
        if ((set & StyleProperties.TransformOrigin) != 0)
            OriginValue = other.OriginValue;
        if ((set & StyleProperties.Ring) != 0)
            RingValue = other.RingValue;
        if ((set & StyleProperties.Shadow) != 0)
            ShadowValue = other.ShadowValue;
        if ((set & StyleProperties.BackgroundSizing) != 0)
            InsideBorder = other.InsideBorder;
        if ((set & StyleProperties.BorderStyle) != 0)
            BorderStyleValue = other.BorderStyleValue;
        if ((set & StyleProperties.FontFamily) != 0)
            FontFamilyValue = other.FontFamilyValue;
        if ((set & StyleProperties.FontSize) != 0)
            FontSizeValue = other.FontSizeValue;
        if ((set & StyleProperties.FontWeight) != 0)
            FontWeightValue = other.FontWeightValue;
        if ((set & StyleProperties.Italic) != 0)
            ItalicValue = other.ItalicValue;
        if ((set & StyleProperties.LineHeight) != 0)
            LineHeightValue = other.LineHeightValue;
        if ((set & StyleProperties.TextStyle) != 0)
            TextStyleToken = other.TextStyleToken;
        if ((set & StyleProperties.Language) != 0)
            LanguageValue = other.LanguageValue;
        if ((set & StyleProperties.FontFeatures) != 0)
            FontFeaturesValue = other.FontFeaturesValue;
        if ((set & StyleProperties.FontVariations) != 0)
            FontVariationsValue = other.FontVariationsValue;
        if ((set & StyleProperties.LetterSpacing) != 0)
            LetterSpacingValue = other.LetterSpacingValue;
        if ((set & StyleProperties.OpticalSizing) != 0)
            OpticalSizingValue = other.OpticalSizingValue;
        if ((set & StyleProperties.TextSpacingTrim) != 0)
            TextSpacingTrimValue = other.TextSpacingTrimValue;
        if ((set & StyleProperties.TextEdges) != 0)
        {
            TextTopEdgeValue = other.TextTopEdgeValue;
            TextBottomEdgeValue = other.TextBottomEdgeValue;
        }

        Set |= set;
    }

    internal Style SetBackground(ColorValue value)
    {
        Change(StyleProperties.Background);
        BackgroundValue = value;
        return this;
    }

    internal Style SetBorder(StrokeValue value)
    {
        Change(StyleProperties.BorderColor);
        BorderValue = value;
        return this;
    }

    internal Style SetForeground(ColorValue value)
    {
        Change(StyleProperties.Foreground);
        ForegroundValue = value;
        return this;
    }

    internal void Clear(StyleProperties properties)
    {
        ThrowIfFrozen();
        Set &= ~properties;
    }

    internal void AppendTransitions(TransitionSpec[]? specs)
    {
        if (specs is null)
            return;
        foreach (TransitionSpec spec in specs)
            AddTransition(spec);
    }

    internal Style AddTransition(TransitionSpec spec)
    {
        ThrowIfFrozen();
        int count = Transitions?.Length ?? 0;
        TransitionSpec[] specs = new TransitionSpec[count + 1];
        Transitions?.CopyTo(specs, 0);
        specs[count] = spec;
        Transitions = specs;
        return this;
    }

    private Style Layer(ref Style? slot, Action<Style> layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        ThrowIfFrozen();
        slot ??= new Style();
        layer(slot);
        slot.CheckPaintOnly();
        return this;
    }

    internal void CheckPaintOnly()
    {
        if ((Set & ~StyleProperties.Paint) != 0 || PaddingValue is not null || CursorValue is not null || HasLayers)
            throw new InvalidOperationException("A state style may only set paint properties: no text, padding, cursor or nested states.");
    }

    private void Change(StyleProperties property)
    {
        ThrowIfFrozen();
        Set |= property;
    }

    private void ThrowIfFrozen()
    {
        if (_frozen)
            throw new InvalidOperationException("The style is in use by a node and can no longer change. Build a new one.");
    }
}
