using Fuju;
using Fuju.Animation;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Skills.FujuUi;

// The skill's example of a design system of one's own, a sketch of Material 3: its tokens, its design, its installation
// and one control. The values are illustrative.

// snippet: tokens
/// <summary>The design's colour roles: light and dark values, and the system colour each takes in high contrast.</summary>
public static class M3Colors
{
    public static readonly ColorToken Primary = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.Highlight);
    public static readonly ColorToken OnPrimary = ColorToken.Define(Color.Hex(0xFFFFFF), Color.Hex(0x381E72), HighContrastRole.HighlightText);
    public static readonly ColorToken Surface = ColorToken.Define(Color.Hex(0xFEF7FF), Color.Hex(0x141218), HighContrastRole.Window);
    public static readonly ColorToken SurfaceContainer = ColorToken.Define(Color.Hex(0xF3EDF7), Color.Hex(0x211F26), HighContrastRole.Window);
    public static readonly ColorToken OnSurface = ColorToken.Define(Color.Hex(0x1D1B20), Color.Hex(0xE6E0E9), HighContrastRole.WindowText);
    public static readonly ColorToken Outline = ColorToken.Define(Color.Hex(0x79747E), Color.Hex(0x938F99), HighContrastRole.WindowText);

    /// <summary>The state layer over a primary container: its content colour at 8% under the pointer, 10% pressed.</summary>
    public static readonly ColorToken OnPrimaryHover = ColorToken.Define(Color.Argb(0x14FFFFFF), Color.Argb(0x14381E72), HighContrastRole.Transparent);
    public static readonly ColorToken OnPrimaryPressed = ColorToken.Define(Color.Argb(0x1AFFFFFF), Color.Argb(0x1A381E72), HighContrastRole.Transparent);
}

public static class M3Metrics
{
    public static readonly MetricToken FullRadius = MetricToken.Define(20);
}

public static class M3Motion
{
    public static readonly MotionToken Short = MotionToken.Define(Motion.Milliseconds(150, Easing.FastOutSlowIn));
}
// endsnippet: tokens

// snippet: design
/// <summary>The design: its values for the core's tokens and the look of what the core draws.</summary>
public class M3Design : Design
{
    public static readonly M3Design Instance = new();

    private PopupPresenter? _popups;
    private MenuPresenter? _menus;

    protected M3Design()
    {
    }

    public override PopupPresenter Popups => _popups ??= new M3Popups();

    public override MenuPresenter Menus => _menus ??= new M3Menus();

    protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant)
    {
        theme.Set(ThemeMetrics.CornerRadius, 8);
        if (variant == ThemeVariant.HighContrast)
            return; // The core's colours take the user's system colours there.
        theme.Set(ThemeColors.WindowBackground, M3Colors.Surface)
            .Set(ThemeColors.Surface, M3Colors.SurfaceContainer)
            .Set(ThemeColors.Foreground, M3Colors.OnSurface)
            .Set(ThemeColors.Accent, M3Colors.Primary)
            .Set(ThemeColors.Divider, M3Colors.Outline);
    }
}

/// <summary>Menus, flyouts and tooltips on the design's container colour, with square-ish corners.</summary>
public class M3Popups : PopupPresenter
{
    private Style? _surface;

    public override Style Surface => _surface ??= Frozen(new Style()
        .Background(M3Colors.SurfaceContainer)
        .Foreground(M3Colors.OnSurface)
        .CornerRadius(4)
        .Elevation(ThemeElevation.Popup));
}

/// <summary>Menu items 48 high across the whole menu.</summary>
public class M3Menus : MenuPresenter
{
    protected override Insets ItemPadding => new(12, 0, 12, 0);

    protected override Insets ItemMargin => default;

    protected override float ItemMinHeight => 48;
}
// endsnippet: design

public sealed class M3App : App
{
    // snippet: install
    protected override Window MainWindow()
    {
        AppTheme.Design = M3Design.Instance; // Before the first window, so every theme starts from it.
        return Window("Material", () => M3Sample.Page());
    }
    // endsnippet: install
}

// snippet: control
/// <summary>The design's shared styles, each built once on first use and frozen.</summary>
public static class M3ButtonStyles
{
    private static Style? s_filled;
    private static Style? s_stateLayer;

    /// <summary>A filled button: the primary colour, a pill, the label in the colour on primary.</summary>
    public static Style Filled => s_filled ??= Freeze(new Style()
        .Background(M3Colors.Primary)
        .Foreground(M3Colors.OnPrimary)
        .CornerRadius(M3Metrics.FullRadius)
        .Padding(new Insets(24, 10, 24, 10))
        .Disabled(static s => s.Opacity(0.38f))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Material's state layer: transparent at rest, the content colour faintly over the container on hover and press.</summary>
    public static Style StateLayer => s_stateLayer ??= Freeze(new Style()
        .CornerRadius(M3Metrics.FullRadius)
        .Transition(StyleProperties.Background, M3Motion.Short)
        .Hover(static s => s.Background(M3Colors.OnPrimaryHover))
        .Pressed(static s => s.Background(M3Colors.OnPrimaryPressed)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The design's factories, imported as the core's are: <c>using static Skills.FujuUi.M3UI;</c>.</summary>
public static class M3UI
{
    /// <summary>A filled button: clickable, focusable, a button to assistive technology, named by its label.</summary>
    public static StackLayout FilledButton(string label, Action onClick)
    {
        StackLayout layer = Stack().Style(M3ButtonStyles.StateLayer);
        StackLayout button = Stack(layer, Text(label).TextStyle(ThemeTextStyles.Default))
            .AlignItems(Align.Center)
            .Style(M3ButtonStyles.Filled)
            .MinHeight(40)
            .Clickable(onClick);
        layer.AlignSelf(Align.Stretch).InteractionStateFrom(button); // The layer shows the button's hover and press.
        return button;
    }
}
// endsnippet: control

public static class M3Sample
{
    public static Node Page() =>
        Column(
            M3UI.FilledButton("Save", () => { }).TestId("save"),
            Stack(Text("More")).Padding(8).TestId("more").MenuFlyout(MenuFlyoutItem("Archive", () => { }), MenuFlyoutItem("Delete", () => { }))
        ).Gap(12).Padding(16);
}
