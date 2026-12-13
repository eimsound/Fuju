using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
using Fuju.Animation;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>
/// The Fluent border brushes. The elevation borders are WinUI's gradient brushes reduced to a main colour and one
/// edge (see <c>FluentTokens.md</c>); the control-family ones are the brushes each button state uses.
/// </summary>
public static class FluentStrokes
{
    /// <summary><c>ControlElevationBorderBrush</c>: ControlStrokeColorDefault, with ControlStrokeColorSecondary on the bottom edge (top in dark).</summary>
    public static readonly StrokeToken ControlElevationBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Top), new(FluentColors.TextFillColorPrimary));

    /// <summary><c>CircleElevationBorderBrush</c>: ControlStrokeColorDefault, with ControlStrokeColorSecondary at the bottom.</summary>
    public static readonly StrokeToken CircleElevationBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Bottom), new(FluentColors.TextFillColorPrimary));

    /// <summary><c>AccentControlElevationBorderBrush</c>: ControlStrokeColorOnAccentDefault, with ControlStrokeColorOnAccentSecondary at the bottom.</summary>
    public static readonly StrokeToken AccentControlElevationBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.TextFillColorPrimary));

    /// <summary><c>TextControlElevationBorderBrush</c>: ControlStrokeColorDefault, with ControlStrongStrokeColorDefault at the bottom.</summary>
    public static readonly StrokeToken TextControlElevationBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrongStrokeColorDefault, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrongStrokeColorDefault, StrokeEdge.Bottom), new(FluentColors.TextFillColorPrimary));

    /// <summary><c>TextControlElevationBorderFocusedBrush</c>: ControlStrokeColorDefault, with the accent fill at the bottom.</summary>
    public static readonly StrokeToken TextControlElevationBorderFocused = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.AccentFillColorDefault, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.AccentFillColorDefault, StrokeEdge.Bottom), new(FluentColors.TextFillColorPrimary, FluentColors.SystemAccentColor, StrokeEdge.Bottom));

    /// <summary>A standard button's border at rest.</summary>
    public static readonly StrokeToken ButtonBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Top), new(FluentColors.ControlStrokeColorDefault));

    /// <summary>A standard button's border under the pointer.</summary>
    public static readonly StrokeToken ButtonBorderPointerOver = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorDefault, FluentColors.ControlStrokeColorSecondary, StrokeEdge.Top), new(FluentColors.SystemAccentColor));

    /// <summary>A standard button's border while pressed.</summary>
    public static readonly StrokeToken ButtonBorderPressed = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault), new(FluentColors.ControlStrokeColorDefault), new(FluentColors.ButtonBackgroundPointerOver));

    /// <summary>A standard button's border while disabled.</summary>
    public static readonly StrokeToken ButtonBorderDisabled = StrokeToken.Define(new(FluentColors.ControlStrokeColorDefault), new(FluentColors.ControlStrokeColorDefault), new(FluentColors.TextFillColorDisabled));

    /// <summary>An accent button's border at rest.</summary>
    public static readonly StrokeToken AccentButtonBorder = StrokeToken.Define(new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.SystemAccentColor));

    /// <summary>An accent button's border under the pointer.</summary>
    public static readonly StrokeToken AccentButtonBorderPointerOver = StrokeToken.Define(new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.ControlStrokeColorOnAccentDefault, FluentColors.ControlStrokeColorOnAccentSecondary, StrokeEdge.Bottom), new(FluentColors.SystemAccentColor));

    /// <summary>An accent button's border while pressed.</summary>
    public static readonly StrokeToken AccentButtonBorderPressed = StrokeToken.Define(new(FluentColors.ControlFillColorTransparent), new(FluentColors.ControlFillColorTransparent), new(FluentColors.ButtonBackgroundPointerOver));

    /// <summary>An accent button's border while disabled.</summary>
    public static readonly StrokeToken AccentButtonBorderDisabled = StrokeToken.Define(new(FluentColors.ControlFillColorTransparent), new(FluentColors.ControlFillColorTransparent), new(FluentColors.TextFillColorDisabled));

    /// <summary>A subtle button's border at rest.</summary>
    public static readonly StrokeToken SubtleButtonBorder = StrokeToken.Define(new(FluentColors.SubtleButtonBackground), new(FluentColors.SubtleButtonBackground), new(FluentColors.ControlFillColorTransparent));

    /// <summary>A subtle button's border under the pointer.</summary>
    public static readonly StrokeToken SubtleButtonBorderPointerOver = StrokeToken.Define(new(FluentColors.SubtleButtonBackgroundPointerOver), new(FluentColors.SubtleButtonBackgroundPointerOver), new(FluentColors.SystemAccentColor));

    /// <summary>A subtle button's border while pressed.</summary>
    public static readonly StrokeToken SubtleButtonBorderPressed = StrokeToken.Define(new(FluentColors.SubtleButtonBackgroundPressed), new(FluentColors.SubtleButtonBackgroundPressed), new(FluentColors.ButtonBackgroundPointerOver));

    /// <summary>A subtle button's border while disabled.</summary>
    public static readonly StrokeToken SubtleButtonBorderDisabled = StrokeToken.Define(new(FluentColors.SubtleButtonBackgroundDisabled), new(FluentColors.SubtleButtonBackgroundDisabled), new(FluentColors.ControlFillColorTransparent));
}

/// <summary>The Fluent lengths, in logical pixels: corner radii, strokes, the focus visual and spacing.</summary>
public static class FluentMetrics
{
    /// <summary><c>ControlCornerRadius</c>, 4: buttons, text boxes, list items, tooltips, bars.</summary>
    public static readonly MetricToken ControlCornerRadius = ThemeMetrics.CornerRadius;

    /// <summary><c>OverlayCornerRadius</c>, 8: windows, flyouts, dialogs, teaching tips.</summary>
    public static readonly MetricToken OverlayCornerRadius = MetricToken.Define(8);

    /// <summary>The width of control borders, 1.</summary>
    public static readonly MetricToken ControlStrokeWidth = MetricToken.Define(1);

    /// <summary><c>FocusVisualPrimaryThickness</c>, 2: the outer ring of the focus visual.</summary>
    public static readonly MetricToken FocusVisualPrimaryThickness = ThemeMetrics.FocusOuterThickness;

    /// <summary><c>FocusVisualSecondaryThickness</c>, 1: the inner ring of the focus visual.</summary>
    public static readonly MetricToken FocusVisualSecondaryThickness = ThemeMetrics.FocusInnerThickness;

    /// <summary>How far outside a control its focus visual starts, 3 (WinUI's <c>FocusVisualMargin="-3"</c>).</summary>
    public static readonly MetricToken FocusVisualMargin = ThemeMetrics.FocusMargin;

    /// <summary>Space between buttons, 8.</summary>
    public static readonly MetricToken ButtonSpacing = MetricToken.Define(8);

    /// <summary>Space between a control and its header, 8.</summary>
    public static readonly MetricToken HeaderSpacing = MetricToken.Define(8);

    /// <summary>Space between a control and its label, 12.</summary>
    public static readonly MetricToken LabelSpacing = MetricToken.Define(12);

    /// <summary>Space between content areas, 12.</summary>
    public static readonly MetricToken ContentSpacing = MetricToken.Define(12);

    /// <summary>Space between a surface's edge and its text, 16.</summary>
    public static readonly MetricToken SurfacePadding = MetricToken.Define(16);

    /// <summary>The bottom border of a focused text box, 2 (<c>TextControlBorderThemeThicknessFocused</c>).</summary>
    public static readonly MetricToken TextControlFocusedBorderBottom = MetricToken.Define(2);
}

/// <summary>The Fluent type ramp (see <c>FluentTokens.md</c>).</summary>
public static class FluentTextStyles
{
    /// <summary>Segoe UI Variable's small optical size, then Segoe UI, then the interface font.</summary>
    public static readonly FontFamily SmallFamily = new("Segoe UI Variable Small", "Segoe UI Variable", "Segoe UI");

    /// <summary>Segoe UI Variable's text optical size, then Segoe UI, then the interface font.</summary>
    public static readonly FontFamily TextFamily = new("Segoe UI Variable Text", "Segoe UI Variable", "Segoe UI");

    /// <summary>Segoe UI Variable's display optical size, then Segoe UI, then the interface font.</summary>
    public static readonly FontFamily DisplayFamily = new("Segoe UI Variable Display", "Segoe UI Variable", "Segoe UI");

    // Each family names one of Segoe UI Variable's optical sizes, as WinUI's ramp does, so on Windows the optical size
    // stays the one named rather than following the size. Elsewhere the families fall back to the interface font, whose
    // optical size follows the size as the platform's own text does.
    internal static readonly OpticalSizing? NamedOpticalSize = OperatingSystem.IsWindows() ? OpticalSizing.None : null;

    /// <summary>Text without a style: 14 at the font's own line height, regular, as a WinUI <c>TextBlock</c>.</summary>
    public static readonly TextStyleToken Default = ThemeTextStyles.Default;

    /// <summary>Caption: 12/16 regular.</summary>
    public static readonly TextStyleToken Caption = TextStyleToken.Define(new TextStyle(SmallFamily, 12, 16, OpticalSizing: NamedOpticalSize));

    /// <summary>Body: 14/20 regular.</summary>
    public static readonly TextStyleToken Body = TextStyleToken.Define(new TextStyle(TextFamily, 14, 20, OpticalSizing: NamedOpticalSize));

    /// <summary>Body strong: 14/20 semibold.</summary>
    public static readonly TextStyleToken BodyStrong = TextStyleToken.Define(new TextStyle(TextFamily, 14, 20, 600, OpticalSizing: NamedOpticalSize));

    /// <summary>Body large: 18/24 regular.</summary>
    public static readonly TextStyleToken BodyLarge = TextStyleToken.Define(new TextStyle(TextFamily, 18, 24, OpticalSizing: NamedOpticalSize));

    /// <summary>Subtitle: 20/28 semibold.</summary>
    public static readonly TextStyleToken Subtitle = TextStyleToken.Define(new TextStyle(DisplayFamily, 20, 28, 600, OpticalSizing: NamedOpticalSize));

    /// <summary>Title: 28/36 semibold.</summary>
    public static readonly TextStyleToken Title = TextStyleToken.Define(new TextStyle(DisplayFamily, 28, 36, 600, OpticalSizing: NamedOpticalSize));

    /// <summary>Title large: 40/52 semibold.</summary>
    public static readonly TextStyleToken TitleLarge = TextStyleToken.Define(new TextStyle(DisplayFamily, 40, 52, 600, OpticalSizing: NamedOpticalSize));

    /// <summary>Display: 68/92 semibold.</summary>
    public static readonly TextStyleToken Display = TextStyleToken.Define(new TextStyle(DisplayFamily, 68, 92, 600, OpticalSizing: NamedOpticalSize));

    /// <summary>
    /// Code: body's 14/20 regular in the system's monospaced family (Cascadia Mono, else Consolas, on Windows; SF Mono
    /// on Apple systems), as an editor or a terminal shows text. The type ramp has no code style; this is the core's.
    /// </summary>
    public static readonly TextStyleToken Code = ThemeTextStyles.Code;

    /// <summary>Body large strong: 18/24 semibold.</summary>
    public static readonly TextStyleToken BodyLargeStrong = TextStyleToken.Define(new TextStyle(TextFamily, 18, 24, 600, OpticalSizing: NamedOpticalSize));
}

/// <summary>The Fluent durations and curves (see <c>FluentTokens.md</c>).</summary>
public static class FluentMotion
{
    /// <summary><c>ControlFasterAnimationDuration</c>, 83 ms, linear: opacity and colour changes.</summary>
    public static readonly MotionToken ControlFaster = ThemeMotion.StateChange;

    /// <summary><c>ControlFastAnimationDuration</c>, 167 ms, fast out slow in.</summary>
    public static readonly MotionToken ControlFast = MotionToken.Define(Motion.Milliseconds(167, Easing.FastOutSlowIn)); // Source: FluentTokens.md, the motion tokens.

    /// <summary><c>ControlNormalAnimationDuration</c>, 250 ms, fast out slow in.</summary>
    public static readonly MotionToken ControlNormal = MotionToken.Define(Motion.Milliseconds(250, Easing.FastOutSlowIn)); // Source: FluentTokens.md, the motion tokens.

    /// <summary>333 ms, fast out slow in: larger entrances.</summary>
    public static readonly MotionToken ControlSlow = MotionToken.Define(Motion.Milliseconds(333, Easing.FastOutSlowIn)); // Source: FluentTokens.md, the motion tokens.

    /// <summary>A direct exit: 167 ms, fast out slow in, combined with a fade.</summary>
    public static readonly MotionToken DirectExit = MotionToken.Define(Motion.Milliseconds(167, Easing.FastOutSlowIn)); // Source: FluentTokens.md, the motion tokens.

    /// <summary>A gentle exit: 167 ms, slow out fast in.</summary>
    public static readonly MotionToken GentleExit = MotionToken.Define(Motion.Milliseconds(167, Easing.SlowOutFastIn)); // Source: FluentTokens.md, the motion tokens.

    /// <summary>An existing element moving: 250 ms, point to point.</summary>
    public static readonly MotionToken PointToPoint = MotionToken.Define(Motion.Milliseconds(250, Easing.PointToPoint)); // Source: FluentTokens.md, the motion tokens.

    /// <summary>A button's background between states: 83 ms, linear (WinUI's <c>BrushTransition</c>).</summary>
    public static readonly MotionToken ButtonBackground = MotionToken.Define(Motion.Milliseconds(83)); // Source: FluentTokens.md, the motion tokens.
}

/// <summary>The Fluent depths (the layering page): what casts which shadow.</summary>
public static class FluentElevation
{
    /// <summary>Layers, depth 1: no shadow.</summary>
    public static readonly ElevationToken Layer = Depth(1);

    /// <summary>Controls, depth 2: no shadow (the elevation border stands in for it).</summary>
    public static readonly ElevationToken Control = Depth(2);

    /// <summary>Cards, depth 8.</summary>
    public static readonly ElevationToken Card = Depth(8);

    /// <summary>Tooltips, depth 16.</summary>
    public static readonly ElevationToken Tooltip = Depth(16);

    /// <summary>Flyouts, menus, drop-downs and popups, depth 32.</summary>
    public static readonly ElevationToken Flyout = Depth(32);

    /// <summary>Dialogs and windows, depth 128.</summary>
    public static readonly ElevationToken Dialog = Depth(128);

    // No shadows in high contrast, where WinUI draws none.
    private static ElevationToken Depth(float depth) => ElevationToken.Define(Elevation.ForDepth(depth, false), Elevation.ForDepth(depth, true), default);
}
