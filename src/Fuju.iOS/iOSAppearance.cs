extern alias ios;

using ios::Foundation;
using Fuju.Platform;
using ios::UIKit;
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
        bool highContrast = current.AccessibilityContrast == UIAccessibilityContrast.High;
        bool reduceMotion = UIAccessibility.IsReduceMotionEnabled;
        bool reduceTransparency = UIAccessibility.IsReduceTransparencyEnabled;

        FujuColor? accent = null;
        if (window?.TintColor is { } tint)
        {
            tint.GetRGBA(out nfloat r, out nfloat g, out nfloat b, out _);
            accent = new FujuColor((float)r, (float)g, (float)b, 1f);
        }

        float textScale = iOSDynamicType.TextScaleForCategory(current.PreferredContentSizeCategory);

        return new SystemAppearance(isDark, highContrast, reduceMotion, accent)
        {
            ReducesTransparency = reduceTransparency,
            TextScale = textScale,
            ShowsTypedPasswordCharacters = true, // A secure text field shows each character typed for a moment; there is no setting.
        };
    }

    /// <summary>
    /// Observes the notifications of the settings <see cref="Read"/> reads. The scene's light or dark style, which a
    /// window's own traits stop showing once the window's style is overridden, is watched by each window
    /// (<see cref="ObserveStyle"/>).
    /// </summary>
    internal static IDisposable[] Observe(Action notify) =>
    [
        NSLocale.Notifications.ObserveCurrentLocaleDidChange((_, _) => notify()),
        UIApplication.Notifications.ObserveContentSizeCategoryChanged((_, _) => notify()),
        UIApplication.Notifications.ObserveReduceMotionStatusDidChange((_, _) => notify()),
        UIApplication.Notifications.ObserveDarkerSystemColorsStatusDidChange((_, _) => notify()),
        UIApplication.Notifications.ObserveReduceTransparencyStatusDidChange((_, _) => notify()),
    ];

    /// <summary>Observes a scene's light or dark style until disposed.</summary>
    internal static IDisposable ObserveStyle(UIWindowScene scene, Action notify) => new SceneStyleObserver(scene, notify);

    private sealed class SceneStyleObserver : IDisposable
    {
        private readonly UIWindowScene _scene;
        private IUITraitChangeRegistration? _registration;

        public SceneStyleObserver(UIWindowScene scene, Action notify)
        {
            _scene = scene;
            _registration = scene.RegisterForTraitChanges([typeof(UITraitUserInterfaceStyle)], (_, _) => notify());
        }

        public void Dispose()
        {
            if (_registration is { } registration)
                _scene.UnregisterForTraitChanges(registration);
            _registration = null;
        }
    }
}
