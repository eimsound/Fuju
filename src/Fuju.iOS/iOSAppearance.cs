using Foundation;
using Fuju.Platform;
using UIKit;
using FujuColor = Fuju.Color;

namespace Fuju.iOS;

/// <summary>
/// Reads and observes iOS user appearance settings: dark mode, contrast, reduced motion, reduce transparency,
/// tint/accent colour and Dynamic Type text scaling.
/// </summary>
internal static class iOSAppearance
{
    internal static SystemAppearance Read(UITraitCollection? traits, UIWindow? window)
    {
        UITraitCollection current = traits ?? UITraitCollection.CurrentTraitCollection;
        bool isDark = (int)current.UserInterfaceStyle == (int)UIUserInterfaceStyle.Dark;
        bool highContrast = (int)current.AccessibilityContrast == (int)UIUserInterfaceContrast.High;
        bool reduceMotion = UIAccessibility.IsReduceMotionEnabled;
        bool reduceTransparency = UIAccessibility.IsReduceTransparencyEnabled;

        FujuColor? accent = null;
        if (window?.TintColor is { } tint)
        {
            tint.GetRGBA(out nfloat r, out nfloat g, out nfloat b, out _);
            accent = new FujuColor((float)r, (float)g, (float)b, 1f);
        }

        string? category = CategoryName((int)current.PreferredContentSizeCategory);
        float textScale = iOSDynamicType.TextScaleForCategory(category);

        return new SystemAppearance(isDark, highContrast, reduceMotion, accent)
        {
            ReducesTransparency = reduceTransparency,
            TextScale = textScale,
        };
    }

    internal static IDisposable[] Observe(Action notify)
    {
        return
        [
            UIApplication.Notifications.ObserveContentSizeCategoryChanged((_, _) => notify()),
            UIAccessibility.Notifications.ObserveReduceMotionStatusDidChange((_, _) => notify()),
            UIAccessibility.Notifications.ObserveDarkerSystemColorsStatusDidChange((_, _) => notify()),
            UIAccessibility.Notifications.ObserveReduceTransparencyStatusDidChange((_, _) => notify()),
        ];
    }

    private static string? CategoryName(int category) => category switch
    {
        (int)UIContentSizeCategory.ExtraSmall => "UIContentSizeCategoryExtraSmall",
        (int)UIContentSizeCategory.Small => "UIContentSizeCategorySmall",
        (int)UIContentSizeCategory.Medium => "UIContentSizeCategoryMedium",
        (int)UIContentSizeCategory.Large => "UIContentSizeCategoryLarge",
        (int)UIContentSizeCategory.ExtraLarge => "UIContentSizeCategoryExtraLarge",
        (int)UIContentSizeCategory.ExtraExtraLarge => "UIContentSizeCategoryExtraExtraLarge",
        (int)UIContentSizeCategory.ExtraExtraExtraLarge => "UIContentSizeCategoryExtraExtraExtraLarge",
        (int)UIContentSizeCategory.AccessibilityMedium => "UIContentSizeCategoryAccessibilityMedium",
        (int)UIContentSizeCategory.AccessibilityLarge => "UIContentSizeCategoryAccessibilityLarge",
        (int)UIContentSizeCategory.AccessibilityExtraLarge => "UIContentSizeCategoryAccessibilityExtraLarge",
        (int)UIContentSizeCategory.AccessibilityExtraExtraLarge => "UIContentSizeCategoryAccessibilityExtraExtraLarge",
        (int)UIContentSizeCategory.AccessibilityExtraExtraExtraLarge => "UIContentSizeCategoryAccessibilityExtraExtraExtraLarge",
        _ => null,
    };
}
