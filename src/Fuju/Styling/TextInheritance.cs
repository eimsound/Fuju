using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Styling;

/// <summary>
/// Collects a text node's font properties from itself, its ancestors and its theme: for each property the
/// nearest level that sets it wins, and a level's text style token fills what that level does not set itself.
/// Feature and axis settings are combined across every level instead, per feature and per axis, the nearest
/// setting of each winning.
/// </summary>
internal struct TextInheritance
{
    private const int HasFamily = 1, HasSize = 2, HasWeight = 4, HasItalic = 8, HasLineHeight = 16, HasLetterSpacing = 32, HasOpticalSizing = 64,
        HasSpacingTrim = 128, HasEdges = 256, All = 511;

    public FontFamily? Family;
    public float Size;
    public int Weight;
    public bool Italic;
    public float LineHeight;

    /// <summary>The letter spacing, in ems.</summary>
    public float LetterSpacing;
    public OpticalSizing OpticalSizing;
    public TextSpacingTrim SpacingTrim;
    public TextTopEdge TopEdge;
    public TextBottomEdge BottomEdge;

    /// <summary>The feature settings of every level, the nearest winning per feature; null for none.</summary>
    public FontFeatures? Features;

    /// <summary>The axis settings of every level, the nearest winning per axis; null for none.</summary>
    public FontVariations? Variations;
    private int _has;

    /// <summary>Whether every property that one level sets whole is set; features and axes still gather from farther levels.</summary>
    public readonly bool IsComplete => _has == All;

    public void TakeFamily(FontFamily? family)
    {
        if ((_has & HasFamily) != 0)
            return;
        Family = family;
        _has |= HasFamily;
    }

    public void TakeSize(float size)
    {
        if ((_has & HasSize) != 0)
            return;
        Size = size;
        _has |= HasSize;
    }

    public void TakeWeight(int weight)
    {
        if ((_has & HasWeight) != 0)
            return;
        Weight = weight;
        _has |= HasWeight;
    }

    public void TakeItalic(bool italic)
    {
        if ((_has & HasItalic) != 0)
            return;
        Italic = italic;
        _has |= HasItalic;
    }

    public void TakeLineHeight(float height)
    {
        if ((_has & HasLineHeight) != 0)
            return;
        LineHeight = height;
        _has |= HasLineHeight;
    }

    public void TakeLetterSpacing(float em)
    {
        if ((_has & HasLetterSpacing) != 0)
            return;
        LetterSpacing = em;
        _has |= HasLetterSpacing;
    }

    public void TakeOpticalSizing(OpticalSizing sizing)
    {
        if ((_has & HasOpticalSizing) != 0)
            return;
        OpticalSizing = sizing;
        _has |= HasOpticalSizing;
    }

    public void TakeSpacingTrim(TextSpacingTrim trim)
    {
        if ((_has & HasSpacingTrim) != 0)
            return;
        SpacingTrim = trim;
        _has |= HasSpacingTrim;
    }

    public void TakeEdges(TextTopEdge top, TextBottomEdge bottom)
    {
        if ((_has & HasEdges) != 0)
            return;
        TopEdge = top;
        BottomEdge = bottom;
        _has |= HasEdges;
    }

    /// <summary>Adds a farther level's feature settings: those already taken win.</summary>
    public void AddFeatures(FontFeatures? features)
    {
        if (features is null || features.IsEmpty)
            return;
        Features = Features is null ? features : features.With(Features);
    }

    /// <summary>Adds a farther level's axis settings: those already taken win.</summary>
    public void AddVariations(FontVariations? variations)
    {
        if (variations is null || variations.IsEmpty)
            return;
        Variations = Variations is null ? variations : variations.With(Variations);
    }

    /// <summary>
    /// Takes what <paramref name="start"/> and its ancestors set, nearest first: at each node its own style, then the
    /// style its state picked, then (at <paramref name="start"/>) <paramref name="ownTextStyle"/>; then the theme's
    /// default text style for whatever none of them sets. Every text resolves its font through this one walk: text
    /// nodes, text editors and canvas text.
    /// </summary>
    /// <param name="start">The node whose text is resolved.</param>
    /// <param name="theme">The theme that holds the tokens.</param>
    /// <param name="ownTextStyle">A text style token of the node's own (<see cref="TextNode"/>'s <c>.TextStyle(...)</c>), or zero.</param>
    public void Collect(Node start, Theme theme, int ownTextStyle = 0)
    {
        // To the root, whatever is complete: feature and axis settings gather from every level.
        for (Node? node = start; node is not null; node = node.TextParent)
        {
            if (node.StyleDataOrNull is { } style)
            {
                Add(style.Local, theme);
                if (style.Variant is { } picked)
                    Add(picked, theme); // Under the node's own, as the picked style's paint is.
            }

            if (node == start && ownTextStyle != 0)
                Add(theme.Get(new TextStyleToken(ownTextStyle)));
        }

        Add(theme.Get(ThemeTextStyles.Default));
    }

    /// <summary>Takes what a node's own style sets.</summary>
    public void Add(Style local, Theme theme)
    {
        StyleProperties set = local.Set;
        if ((set & StyleProperties.Text) == 0)
            return;
        if ((set & StyleProperties.FontFamily) != 0)
            TakeFamily(local.FontFamilyValue);
        if ((set & StyleProperties.FontSize) != 0)
            TakeSize(local.FontSizeValue);
        if ((set & StyleProperties.FontWeight) != 0)
            TakeWeight(local.FontWeightValue);
        if ((set & StyleProperties.Italic) != 0)
            TakeItalic(local.ItalicValue);
        if ((set & StyleProperties.LineHeight) != 0)
            TakeLineHeight(local.LineHeightValue);
        if ((set & StyleProperties.LetterSpacing) != 0)
            TakeLetterSpacing(local.LetterSpacingValue);
        if ((set & StyleProperties.OpticalSizing) != 0)
            TakeOpticalSizing((OpticalSizing)local.OpticalSizingValue);
        if ((set & StyleProperties.TextSpacingTrim) != 0)
            TakeSpacingTrim((TextSpacingTrim)local.TextSpacingTrimValue);
        if ((set & StyleProperties.TextEdges) != 0)
            TakeEdges((TextTopEdge)local.TextTopEdgeValue, (TextBottomEdge)local.TextBottomEdgeValue);
        if ((set & StyleProperties.FontFeatures) != 0)
            AddFeatures(local.FontFeaturesValue);
        if ((set & StyleProperties.FontVariations) != 0)
            AddVariations(local.FontVariationsValue);
        if ((set & StyleProperties.TextStyle) != 0)
            Add(theme.Get(new TextStyleToken(local.TextStyleToken)));
    }

    /// <summary>Takes what a text style sets, for the properties not set yet.</summary>
    public void Add(in TextStyle style)
    {
        TakeFamily(style.Family);
        TakeSize(style.Size);
        TakeWeight(style.Weight);
        TakeItalic(style.Italic);
        TakeLineHeight(style.LineHeight);
        TakeLetterSpacing(style.LetterSpacing);
        if (style.OpticalSizing is { } sizing)
            TakeOpticalSizing(sizing);
        AddFeatures(style.Features);
        AddVariations(style.Variations);
    }
}
