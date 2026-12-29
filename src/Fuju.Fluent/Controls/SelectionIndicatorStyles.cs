using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// Fluent's selection indicator: WinUI's <c>NavigationView</c>'s, a 3 by 16 px accent pill whose front end reaches the
/// new item before the other end follows, so that it stretches as it slides.
/// </summary>
public class FluentSelectionIndicatorPresenter : SelectionIndicatorPresenter
{
    // Source: WinUI NavigationView selection indicator animation (NavigationView.cpp).
    private static readonly Motion s_leading = Motion.Milliseconds(167, Easing.FastOutSlowIn);

    // Source: WinUI NavigationView selection indicator animation (NavigationView.cpp).
    private static readonly Motion s_trailing = Motion.Milliseconds(333, Easing.CubicBezier(0.25f, 0f, 0f, 1f));

    /// <inheritdoc/>
    public override float Thickness => NavigationViewStyles.PillThickness;

    /// <inheritdoc/>
    public override float Length(float itemLength) => NavigationViewStyles.PillLength;

    /// <inheritdoc/>
    public override float CornerRadius => NavigationViewStyles.PillRadius;

    /// <inheritdoc/>
    public override ColorToken Color(bool isEnabled) => NavigationViewStyles.SelectionIndicator;

    /// <inheritdoc/>
    public override Motion LeadingMotion(Theme theme) => s_leading;

    /// <inheritdoc/>
    public override Motion TrailingMotion(Theme theme) => s_trailing;
}
