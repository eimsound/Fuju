using System.Runtime.CompilerServices;
using System.Text;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Imaging;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>
/// The looks and metrics of <see cref="FluentUI.PersonPicture(string?, ImageSource?, string?, float, InfoBadgeNode?)"/>,
/// following Fluent 2 / WinUI's <c>PersonPicture_themeresources.xaml</c>.
/// </summary>
public static class PersonPictureStyles
{
    private static Style? s_circle;

    /// <summary>The default diameter of the avatar circle, in logical pixels.</summary>
    public const float DefaultSize = 48;

    /// <summary>The 1 px circular border thickness around the avatar.</summary>
    public const float BorderWidth = 1;

    /// <summary>The overlay offset between the avatar outer bounds and the optional badge.</summary>
    public const float BadgeSpacing = 0;

    /// <summary>The minimum font size of fallback initials, in logical pixels.</summary>
    public const float MinimumInitialsFontSize = 10;

    /// <summary>The initials font size multiplier relative to <see cref="PersonPictureNode.AvatarSize"/>.</summary>
    public const float InitialsFontScale = 0.4f;

    /// <summary>The semibold font weight of fallback initials.</summary>
    public const int InitialsFontWeight = 600;

    /// <summary>The fallback person glyph size multiplier relative to <see cref="PersonPictureNode.AvatarSize"/>.</summary>
    public const float FallbackIconScale = 0.55f;

    /// <summary>Avatar circle fill: <c>ControlFillColorSecondary</c>, ButtonFace in high contrast.</summary>
    public static readonly ColorToken CircleFill =
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.ButtonFace);

    /// <summary>Avatar circle 1 px border: <c>ControlStrokeColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken CircleBorder =
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>Avatar initials and glyph foreground: <c>TextFillColorPrimary</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken CircleForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText);

    /// <summary>Avatar initials and glyph foreground while disabled: <c>TextFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken CircleDisabledForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>The shared style applied to the circular avatar frame.</summary>
    public static Style Circle => s_circle ??= Freeze(new Style()
        .Background(CircleFill)
        .Border(BorderWidth, CircleBorder)
        .Foreground(CircleForeground)
        .BackgroundInsideBorder(true)
        .Disabled(static s => s.Foreground(CircleDisabledForeground)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A circular user avatar showing a profile picture, fallback initials, or a person silhouette glyph, with an optional
/// <see cref="InfoBadgeNode"/> overlaid at the bottom-end corner. Made by
/// <see cref="FluentUI.PersonPicture(string?, ImageSource?, string?, float, InfoBadgeNode?)"/> and its tracked overload.
/// </summary>
/// <remarks>
/// Accessibility: role image, with the accessible name taken from <see cref="DisplayName"/> or falling back to
/// <see cref="Initials"/>; internal fallback text, icon, and image elements are hidden from assistive technologies, while
/// an attached <see cref="Badge"/> remains exposed as its own status element.
/// </remarks>
public sealed partial class PersonPictureNode : Layout
{
    private readonly StackLayout _circle;
    private readonly TextNode? _text;
    private readonly IconNode? _glyph;
    private string? _initials; // As given, before falling back to the name's.

    internal PersonPictureNode(
        string? displayName,
        ImageSource? staticPicture,
        Func<ImageSource?>? reactivePicture,
        string? initials,
        float size,
        InfoBadgeNode? badge,
        Func<string?>? reactiveName = null,
        Func<string?>? reactiveInitials = null)
    {
        if (!float.IsFinite(size) || size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size), "PersonPicture size must be positive and finite.");

        AvatarSize = size;
        Badge = badge;

        // A name that may change needs both fallbacks; a fixed one only the one it shows.
        bool tracked = reactiveName is not null;
        Resolve(displayName, initials);
        if (tracked || Initials is not null)
        {
            float fontSize = MathF.Max(PersonPictureStyles.MinimumInitialsFontSize, size * PersonPictureStyles.InitialsFontScale);
            _text = UI.Text(Initials ?? string.Empty)
                .FontSize(fontSize)
                .FontWeight(PersonPictureStyles.InitialsFontWeight)
                .TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Baseline) // TextLineBounds="Tight" (PersonPicture.xaml).
                .MaxLines(1)
                .AccessibilityHidden();
        }

        if (tracked || Initials is null)
        {
            float iconSize = size * PersonPictureStyles.FallbackIconScale;
            _glyph = UI.Icon(Glyphs.Person)
                .Width(iconSize)
                .Height(iconSize)
                .AccessibilityHidden();
        }

        Node fallback = _text is not null && _glyph is not null
            ? UI.Stack(_text, _glyph).AlignItems(Align.Center)
            : (Node?)_text ?? _glyph!;

        ImageNode? image = null;
        if (reactivePicture is not null)
            image = UI.Image(reactivePicture);
        else if (staticPicture is not null)
            image = UI.Image(staticPicture);

        _circle = UI.Stack(fallback)
            .Width(size)
            .Height(size)
            .CornerRadius(size / 2)
            .Clip()
            .AlignItems(Align.Center)
            .Style(PersonPictureStyles.Circle);

        if (image is not null)
        {
            image.Width(size)
                .Height(size)
                .Stretch(Stretch.UniformToFill)
                .AlignSelf(Align.Stretch)
                .AccessibilityHidden();
            fallback.Visible(() => image.LoadState != ImageLoadState.Loaded);
            _circle.Add(image);
        }

        AddChild(_circle);
        if (badge is not null)
            AddChild(badge);

        this.Role(SemanticRole.Image);
        Show();
        if (reactiveName is not null)
        {
            Binding<string?>.Start(this, reactiveName, static (node, name) =>
            {
                var picture = (PersonPictureNode)node;
                picture.Resolve(name, picture._initials);
                picture.Show();
            });
        }

        if (reactiveInitials is not null)
        {
            Binding<string?>.Start(this, reactiveInitials, static (node, value) =>
            {
                var picture = (PersonPictureNode)node;
                picture.Resolve(picture.DisplayName, value);
                picture.Show();
            });
        }
    }

    private void Resolve(string? displayName, string? initials)
    {
        DisplayName = displayName;
        _initials = initials;
        string resolved = !string.IsNullOrEmpty(initials) ? initials : ExtractInitials(displayName);
        Initials = resolved.Length == 0 ? null : resolved;
    }

    private void Show()
    {
        if (_text is not null)
            _text.Content = Initials ?? string.Empty;

        // With one fallback, its visibility is the picture's: it hides behind a loaded image.
        if (_text is not null && _glyph is not null)
        {
            _text.Visible(Initials is not null);
            _glyph.Visible(Initials is null);
        }

        string? name = !string.IsNullOrEmpty(DisplayName) ? DisplayName : Initials;
        this.AccessibleName(name);
    }

    /// <summary>The diameter of the avatar circle, in logical pixels.</summary>
    public float AvatarSize { get; }

    /// <summary>The display name the control shows now, if any.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>The resolved initials (explicit <c>initials</c> or extracted from <see cref="DisplayName"/>), if any.</summary>
    public string? Initials { get; private set; }

    /// <summary>The optional status badge overlaid at the bottom-end corner outside the circular clip.</summary>
    public InfoBadgeNode? Badge { get; }

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.Image;

    /// <summary>
    /// Extracts up to two initials, the first code point of the first and of the last whitespace-delimited words of
    /// <paramref name="displayName"/> upper-cased by the invariant culture (for example, <c>"Ada Lovelace"</c> becomes
    /// <c>"AL"</c>, <c>"Fuju"</c> becomes <c>"F"</c>). A code point outside the BMP is taken whole, never half of it.
    /// </summary>
    /// <param name="displayName">The person's display name, or <see langword="null"/>.</param>
    /// <returns>One or two uppercase initials, or an empty string when <paramref name="displayName"/> contains no non-whitespace text.</returns>
    public static string ExtractInitials(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return string.Empty;

        ReadOnlySpan<char> span = displayName.AsSpan().Trim();
        int firstSep = -1;
        for (int i = 0; i < span.Length; i++)
        {
            if (char.IsWhiteSpace(span[i]))
            {
                firstSep = i;
                break;
            }
        }

        Span<char> initials = stackalloc char[4];
        int length = Initial(span, initials);
        if (firstSep < 0)
            return new string(initials[..length]);

        int lastStart = span.Length - 1;
        while (lastStart > firstSep && !char.IsWhiteSpace(span[lastStart - 1]))
            lastStart--;

        length += Initial(span[lastStart..], initials[length..]);
        return new string(initials[..length]);
    }

    /// <summary>
    /// Writes a word's first code point upper-cased by the invariant culture (U+FFFD for a lone surrogate) and returns
    /// its length in UTF-16 code units.
    /// </summary>
    private static int Initial(ReadOnlySpan<char> word, Span<char> destination)
    {
        Rune.DecodeFromUtf16(word, out Rune first, out _);
        return Rune.ToUpperInvariant(first).EncodeToUtf16(destination);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size avatar = constraints.Constrain(new Size(AvatarSize, AvatarSize));
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _circle)
            {
                child.Measure(Constraints.Tight(avatar));
                child.Place(0, 0);
            }
            else if (child.Node == Badge)
            {
                Size badgeSize = child.Measure(new Constraints(0, avatar.Width, 0, avatar.Height));
                float inset = PersonPictureStyles.BadgeSpacing;
                child.Place(
                    MathF.Max(0, avatar.Width - badgeSize.Width - inset),
                    MathF.Max(0, avatar.Height - badgeSize.Height - inset));
            }
        }

        return avatar;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A Fluent 2 / WinUI <c>PersonPicture</c> avatar displaying <paramref name="profilePicture"/> when available,
    /// otherwise <paramref name="initials"/> or initials extracted from <paramref name="displayName"/>, otherwise a
    /// person silhouette glyph, with an optional status <paramref name="badge"/> overlaid at the bottom-end corner.
    /// </summary>
    /// <param name="displayName">The person's display name, used for extracted initials and the accessible name.</param>
    /// <param name="profilePicture">The profile image source, or <see langword="null"/> for fallback content.</param>
    /// <param name="initials">Explicit initials overriding those extracted from <paramref name="displayName"/> when non-empty.</param>
    /// <param name="size">The avatar circle diameter in logical pixels; <c>48</c> by default.</param>
    /// <param name="badge">An optional <see cref="InfoBadgeNode"/> placed at the bottom-end corner outside the circular clip.</param>
    /// <remarks>Accessibility: role image with accessible name from <paramref name="displayName"/> or initials.</remarks>
    [OverloadResolutionPriority(2)] // PersonPicture(null) is this form's.
    public static PersonPictureNode PersonPicture(
        string? displayName = null,
        ImageSource? profilePicture = null,
        string? initials = null,
        float size = PersonPictureStyles.DefaultSize,
        InfoBadgeNode? badge = null) =>
        new(displayName, profilePicture, reactivePicture: null, initials, size, badge);

    /// <summary>
    /// A Fluent 2 / WinUI <c>PersonPicture</c> avatar whose image follows a tracked function <paramref name="profilePicture"/>,
    /// falling back smoothly to initials or a person glyph while the source is <see langword="null"/>, loading, or failed.
    /// </summary>
    /// <param name="profilePicture">Reads the current <see cref="ImageSource"/>; tracked.</param>
    /// <param name="displayName">The person's display name, used for extracted initials and the accessible name.</param>
    /// <param name="initials">Explicit initials overriding those extracted from <paramref name="displayName"/> when non-empty.</param>
    /// <param name="size">The avatar circle diameter in logical pixels; <c>48</c> by default.</param>
    /// <param name="badge">An optional <see cref="InfoBadgeNode"/> placed at the bottom-end corner outside the circular clip.</param>
    /// <remarks>Accessibility: role image with accessible name from <paramref name="displayName"/> or initials.</remarks>
    [OverloadResolutionPriority(1)] // PersonPicture(() => null) is this form's.
    public static PersonPictureNode PersonPicture(
        Func<ImageSource?> profilePicture,
        string? displayName = null,
        string? initials = null,
        float size = PersonPictureStyles.DefaultSize,
        InfoBadgeNode? badge = null)
    {
        ArgumentNullException.ThrowIfNull(profilePicture);
        return new PersonPictureNode(displayName, staticPicture: null, profilePicture, initials, size, badge);
    }

    /// <summary>
    /// A <c>PersonPicture</c> whose person follows the state its functions read, such as the account in use: the name,
    /// the initials, the accessible name and the picture change in place.
    /// </summary>
    /// <param name="displayName">Reads the person's display name; tracked.</param>
    /// <param name="profilePicture">Reads the current <see cref="ImageSource"/>; tracked. <see langword="null"/> for none.</param>
    /// <param name="initials">Reads initials overriding those extracted from the name when non-empty; tracked.</param>
    /// <param name="size">The avatar circle diameter in logical pixels; <c>48</c> by default.</param>
    /// <param name="badge">An optional <see cref="InfoBadgeNode"/> placed at the bottom-end corner outside the circular clip.</param>
    /// <remarks>Accessibility: role image with accessible name from the display name or initials.</remarks>
    public static PersonPictureNode PersonPicture(
        Func<string?> displayName,
        Func<ImageSource?>? profilePicture = null,
        Func<string?>? initials = null,
        float size = PersonPictureStyles.DefaultSize,
        InfoBadgeNode? badge = null)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        return new PersonPictureNode(null, staticPicture: null, profilePicture, null, size, badge, displayName, initials);
    }
}
