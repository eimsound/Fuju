namespace Fuju.iOS;

/// <summary>
/// Maps iOS <c>UIContentSizeCategory</c> preferred content size category names to <see cref="Fuju.Platform.SystemAppearance.TextScale"/>
/// relative to iOS's default <c>Large</c> body size (17 pt). Returns 0 for <c>Large</c> or unknown categories ("as designed").
/// </summary>
internal static class iOSDynamicType
{
    private const float DefaultBodyPoints = 17f;

    /// <summary>
    /// Returns the text scale factor for an iOS <c>UIContentSizeCategory</c> identifier, or 0 for default / unknown.
    /// Non-zero results are clamped to <c>[0.5, 4.0]</c>.
    /// </summary>
    internal static float TextScaleForCategory(string? category)
    {
        if (string.IsNullOrEmpty(category))
            return 0f;

        float points = category switch
        {
            "UICTContentSizeCategoryXS" or "UIContentSizeCategoryExtraSmall" => 14f,
            "UICTContentSizeCategoryS" or "UIContentSizeCategorySmall" => 15f,
            "UICTContentSizeCategoryM" or "UIContentSizeCategoryMedium" => 16f,
            "UICTContentSizeCategoryL" or "UIContentSizeCategoryLarge" => DefaultBodyPoints,
            "UICTContentSizeCategoryXL" or "UIContentSizeCategoryExtraLarge" => 19f,
            "UICTContentSizeCategoryXXL" or "UIContentSizeCategoryExtraExtraLarge" => 21f,
            "UICTContentSizeCategoryXXXL" or "UIContentSizeCategoryExtraExtraExtraLarge" => 23f,
            "UICTContentSizeCategoryAccessibilityM" or "UIContentSizeCategoryAccessibilityMedium" => 28f,
            "UICTContentSizeCategoryAccessibilityL" or "UIContentSizeCategoryAccessibilityLarge" => 33f,
            "UICTContentSizeCategoryAccessibilityXL" or "UIContentSizeCategoryAccessibilityExtraLarge" => 40f,
            "UICTContentSizeCategoryAccessibilityXXL" or "UIContentSizeCategoryAccessibilityExtraExtraLarge" => 47f,
            "UICTContentSizeCategoryAccessibilityXXXL" or "UIContentSizeCategoryAccessibilityExtraExtraExtraLarge" => 53f,
            _ => 0f,
        };

        if (points <= 0f || points == DefaultBodyPoints)
            return 0f;

        return Math.Clamp(points / DefaultBodyPoints, 0.5f, 4f);
    }
}
