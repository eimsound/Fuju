using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>
/// Collects a text node's font properties from itself, its ancestors and its theme: for each property the
/// nearest level that sets it wins, and a level's text style token fills what that level does not set itself.
/// </summary>
internal struct TextInheritance
{
    private const int HasFamily = 1, HasSize = 2, HasWeight = 4, HasItalic = 8, HasLineHeight = 16, All = 31;

    public FontFamily? Family;
    public float Size;
    public int Weight;
    public bool Italic;
    public float LineHeight;
    private int _has;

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
    }
}
