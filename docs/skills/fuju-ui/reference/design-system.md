# A design system on Fuju

A design system is a package beside `Fuju.Fluent`, built the same way. Read Fluent's as the model while writing each
step: [`src/Fuju.Fluent`](https://github.com/eimsound/Fuju/tree/main/src/Fuju.Fluent) (`Theming/` for tokens and the
design, `Controls/` for the controls and presenters, `build/Fuju.Fluent.targets` for what referencing it gives an
application). The examples here sketch Material 3; their values are illustrative.

## 1. Gather the design's sources

Collect the design's published values: colour roles in light and dark (and what each becomes in high contrast), shape
(corner radii), type scale, motion (durations, curves), elevation, and each control's anatomy and states. Keep where
each value came from beside the code that uses it (a `Source:` comment, or a notes file like Fluent's
`FluentTokens.md`). Done when every value the next steps use has a source or is marked as the package's own choice.

## 2. Tokens

One static class per kind, every token defined once in a static field. Accent-coloured roles follow the accent
(`DefineAccent`), so the user's or application's accent colour carries through; each colour names the system colour it
takes in high contrast.

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Design.cs#tokens -->
```csharp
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
```
<!-- endsnippet -->

Done when every colour, radius, size, duration and text style of step 1 is a token.

## 3. The design

A `Design` subclass. `SetTokens` gives the core's tokens the design's values, mostly by making them follow the design's
own (so a theme that changes `M3Colors.Primary` changes the core's accent with it); presenters give what the core draws
the design's look. Override only what differs; the rest keeps the core's plain look.

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Design.cs#design -->
```csharp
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
```
<!-- endsnippet -->

Leave the class open (`public class`, protected constructor), as `FluentDesign` is, so that an application can derive
from it and change one presenter. Done when menus, flyouts, tooltips and text fields shown under the design look like
the design's, in light, dark and high contrast.

## 4. Installing it

An application installs the design before its first window:

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Design.cs#install -->
```csharp
protected override Window MainWindow()
{
    AppTheme.Design = M3Design.Instance; // Before the first window, so every theme starts from it.
    return Window("Material", () => M3Sample.Page());
}
```
<!-- endsnippet -->

A package can do it for the application, as Fuju.Fluent does: a build file under `build/`, shipped as
`buildTransitive/<PackageId>.targets`, that adds the usings (`<Using Include="My.Design" />`,
`<Using Include="My.Design.MyUI" Static="true" />`) and, in an application (an executable, or an Android application,
which builds as a library), writes a module initializer calling the design's `Install()` before any of the
application's code runs. Copy `src/Fuju.Fluent/build/Fuju.Fluent.targets` and change the names. An
application that references Fuju.Fluent too installs whichever design runs last; one with only yours sets
`FujuFluent` to `false`.

## 5. Controls

Each control of the design is branch 2B of the skill: a token class, a style class and a factory, in the design's
namespace. Factories go in one static class of the package (`M3UI`, as Fluent's are in `FluentUI`): a class cannot be
split across assemblies, so they cannot join the core's `UI`. Modifiers go in a static class of extension methods.
Material's state layer is a part that follows the control's state, as below; a control that draws itself (a progress
indicator, a switch's thumb) is a node of its own (`parts.md`, "Nodes of one's own").

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Design.cs#control -->
```csharp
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
```
<!-- endsnippet -->

Reuse the core's behaviours for everything they cover; Fluent's controls show how each kind is put together (a combo
box from `.Flyout` and a list, a toggle switch from `.Checkable` and a node that animates its thumb, a slider from
`.Adjustable`, tabs from `.Selectable`, a `FocusGroup` and a `SelectionIndicator`).

## Checklist

- Every value has a source or is marked as the package's choice.
- Tokens cover every value; controls hold no literal colour, radius, duration or text style.
- The design sets the core's tokens and the presenters it needs; menus, flyouts, tooltips, text fields and a tree's
  loading row look like the design's.
- Each control passes the skill's verification (behaviour, accessibility, three variants, right to left, no
  allocation per frame).
- An application made from the template with the package installed (and `FujuFluent` false) starts in the design.
