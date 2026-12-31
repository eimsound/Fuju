# Styling and themes

This page covers how nodes get their look: visual modifiers, shared `Style` objects, the styles of interaction
states (hover, pressed, focus, disabled), theme tokens and themes, following the system's appearance, shadows and
opacity, and how to build a control of your own from these parts. Read [Layout](layout.md) first; the controls
themselves are described in [Controls](controls/README.md).

## Modifiers are how you style

Every visual property is set with a modifier on the node, the same way as layout: `.Background(...)`,
`.Border(width, colour)`, `.CornerRadius(...)`, `.Foreground(...)`, `.Opacity(...)`, `.Elevation(...)`,
`.FontSize(...)`, `.TextStyle(...)`. There is no separate style sheet and no template to replace.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#card -->
```csharp
public static Node StorageCard() =>
    Column(
        Text("Storage").TextStyle(FluentTextStyles.Subtitle),
        Text("12 GB of 64 GB used").Foreground(FluentColors.TextFillColorSecondary)
    ).Gap(4).Padding(16)
        .Background(FluentColors.CardBackgroundFillColorDefault)
        .Border(1, FluentColors.CardStrokeColorDefault)
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .TestId("card");
```
<!-- endsnippet -->

Each of these modifiers takes a fixed value, a *theme token* (below), or, like every modifier, a lambda that is
re-run when the state it reads changes: `.Background(() => IsSelected ? selected : normal)`. Changing a paint
property (colours, border, radii, opacity, shadow, translation, scale) only repaints the node. Changing a text
property (font, size, weight, line height) lays out the text that uses it. Borders are drawn inside the node and
take no layout space ([Layout](layout.md#borders-take-no-layout-space)).

`.BorderStyle(...)` draws the border in dashes or dots, as CSS's `border-style` does, on every side that has a width
and round the corners:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#border-style -->
```csharp
public static Node DropZone() =>
    Stack(Text("Drop files here"))
        .Padding(24)
        .Border(1, FluentColors.ControlStrongStrokeColorDefault)
        .BorderStyle(BorderStyle.Dashed)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .DragOver(s => s.BorderStyle(BorderStyle.Solid))
        .TestId("drop-zone");
```
<!-- endsnippet -->

`BorderStyle.Dashed` and `BorderStyle.Dotted` take their lengths from the border's width and fit them to each side, so
that the corners match. For lengths of your own, make a style from a `DashPattern` in logical pixels and a cap:
`new BorderStyle(new DashPattern([6, 3]), StrokeCap.Round)`. The style can also be a `ThemeToken<BorderStyle>`. The gaps
show the node's background; with `.BackgroundInsideBorder()` they show what is behind the node.

The tokens are in `Fuju.Theming` and the `Style` type in `Fuju.Styling`; add `using Fuju.Theming;` and
`using Fuju.Styling;` where you use them.

## Theme tokens and fixed values

A *theme token* names a value that each theme defines, such as `FluentColors.TextFillColorPrimary` or
`FluentMetrics.ControlCornerRadius`. A node keeps the token, not the colour, and looks it up in the theme in effect
when it paints. Switching the theme therefore repaints the node in the new theme's value, without rebuilding
anything or running any of your code. A fixed value (`Color.Hex(0xFFF4CE)`) stays the same in every theme.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#fixed -->
```csharp
public static Node Swatches() =>
    Row(
        Stack().Width(40).Height(40).Background(FluentColors.SystemFillColorCautionBackground).TestId("token"),
        Stack().Width(40).Height(40).Background(Color.Hex(0xFFF4CE)).TestId("fixed")
    ).Gap(8);
```
<!-- endsnippet -->

In the dark theme the first square turns dark and the second stays light yellow. Use tokens for anything that
should look right in light, dark and high contrast; that is nearly everything.

The built-in token classes are named after WinUI's resource keys:

| Class | Kind | Examples |
|---|---|---|
| `FluentColors` | `ColorToken` | `TextFillColorPrimary`, `ControlFillColorDefault`, `AccentFillColorDefault`, `CardBackgroundFillColorDefault`, the button family's `ButtonBackground`... |
| `FluentStrokes` | `StrokeToken` | `ControlElevationBorder` (a border with a different bottom edge), the button borders |
| `FluentMetrics` | `MetricToken` | `ControlCornerRadius` (4), `OverlayCornerRadius` (8), the focus visual's widths |
| `FluentTextStyles` | `TextStyleToken` | `Caption`, `Body`, `BodyStrong`, `Subtitle`, `Title`, `Display`, `Code` |
| `FluentMotion` | `MotionToken` | `ControlFaster` (83 ms), `ControlFast` (167 ms), `ControlNormal` (250 ms) |
| `FluentElevation` | `ElevationToken` | `Card`, `Tooltip`, `Flyout`, `Dialog` |

Every built-in visual value comes from a published source: WinUI 3's own resource files and code at a pinned
commit, and Microsoft's design documentation. `src/Fuju.Fluent/Theming/FluentTokens.md` records which file and line each
table was read from, and lists the few values that no published source covers, with the reason for each. The
framework holds itself to this with a build check (FUJU0400) on its own controls. When you add colours or sizes of
your own, the same habit helps: take them from the design you follow and alias the Fluent tokens they belong with.

## Inherited properties

The foreground colour and the text properties (font family, size, weight, italic, line height, text style) set on
a node apply to every text inside it that does not set its own:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#inherit -->
```csharp
public static Node Heading() =>
    Column(
        Text("Holiday photos").TestId("title"),
        Text("214 items").FontSize(12).TestId("count")
    ).FontSize(20).Foreground(FluentColors.AccentTextFillColorPrimary);
```
<!-- endsnippet -->

Both texts are in the accent colour; the first is 20 pixels high and the second, which sets its own size, 12.
Text that sets nothing uses `FluentTextStyles.Default` (14 pixels, regular) and `FluentColors.TextFillColorPrimary`.
This is how a button's label follows the button's state: the button's state style changes its foreground, and the
label inherits it. Other properties (background, border, opacity) are not inherited.

## Interaction states

A *state style* lists the paint properties to change while the node is in a state:

| Modifier | Applies while |
|---|---|
| `.Hover(...)` | the pointer is over the node; a pointer that stays still is hit-tested again after a layout or a scroll, so hover follows the content that moves under it |
| `.Pressed(...)` | the node is pressed, by the pointer or by `Space` or `Enter` |
| `.Focused(...)` | the node has the keyboard focus and its window is active |
| `.FocusVisible(...)` | the node has focus that arrived by keyboard (`Tab`): the usual condition for a focus ring |
| `.DragOver(...)` | a drag the node accepts is over it ([Desktop integration](desktop-integration.md)) |
| `.Disabled(...)` | the node or one of its ancestors is disabled (`.Enabled(false)`) |

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/States.cs#states -->
```csharp
public static Node ListRow(string label, Action open) =>
    Stack(Text(label))
        .Padding(12, 6)
        .Background(FluentColors.SubtleFillColorTransparent)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
        .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary))
        .FocusVisible(s => s.FocusVisual())
        .Disabled(s => s.Foreground(FluentColors.TextFillColorDisabled))
        .Clickable(open)
        .TestId("row");
```
<!-- endsnippet -->

The states combine property by property, in the order of the table: pressed wins over hover, focused over pressed,
focus-visible over focused, drag-over over all of them. While the node is disabled only `.Disabled(...)` applies.
`s.FocusVisual()` draws Fluent's two-band focus ring, outside the node and following its corner radii.

States change only how a node is painted. A state style may therefore set only paint properties: colours, border
colour and widths, corner radii, opacity, translation, scale, ring and shadow. Text properties, padding and the
cursor change layout or input, and setting one in a state style throws an `InvalidOperationException` when the
modifier runs:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/States.cs#paint-only -->
```csharp
// Wrong: a state style may set only paint properties. This throws InvalidOperationException.
public static Node Jumpy() =>
    Stack(Text("Bigger on hover"))
        .Hover(s => s.Padding(new Insets(16)));
```
<!-- endsnippet -->

Entering or leaving a state is not a per-frame cost: the node works out its look again only when its state, its
own properties or its theme change, and keeps the result. To fade between states, add a transition
([Animation](animation.md)).

## Shared styles

A `Style` holds a set of properties, state styles and transitions that many nodes share. Build it once, in a static
property, and apply it with `.Style(...)`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/States.cs#shared -->
```csharp
public static class TagStyles
{
    private static Style? s_default;

    public static Style Default => s_default ??= new Style()
        .Background(FluentColors.ControlFillColorSecondary)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(8, 2))
        .Hover(static s => s.Background(FluentColors.ControlFillColorTertiary));
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/States.cs#use-shared -->
```csharp
public static Node Labels() =>
    Row(
        Stack(Text("draft")).Style(TagStyles.Default).TestId("draft"),
        Stack(Text("urgent")).Style(TagStyles.Default).Background(FluentColors.SystemFillColorCriticalBackground)
    ).Gap(4);
```
<!-- endsnippet -->

`.Style(...)` applies the style's properties as if their modifiers were written there, so modifiers after it win,
as the second tag's background does. Its padding and cursor are applied to the node once. Its state styles and
transitions are shared, not copied, which is why a style is **frozen the first time a node uses it**: changing it
afterwards throws `InvalidOperationException`. Build a new style instead. Building it on first use, as above, means
an application that never shows a tag never builds its style. The built-in buttons are made this way
(`ButtonStyles`).

A control whose look depends on its value picks one of several styles with a lambda:
`.Style(() => IsChecked ? CheckedStyle : UncheckedStyle)`. Such a style may set everything a shared style sets,
padding, text properties and the cursor included, so a control family keeps its whole look in its styles; the whole
style is swapped when the lambda picks another. What the node sets itself (`.Padding(...)`, `.Cursor(...)`, a
fixed `.Style(style)`, any paint modifier) wins over the picked style. Paint properties animate between the two
styles if either declares a transition; padding and text change at once and lay the node out again.

## Themes

A `Theme` is one complete set of token values. Every token carries its own value in each variant, so the themes
`Theme.Light`, `Theme.Dark` and `Theme.HighContrast` show every token as it was defined: the Fluent tokens as Fluent,
an application's own as it defined them. A theme is immutable: `theme.With(b => b.Set(token, value))` returns a new
one with some tokens changed, `theme.WithAccent(colour)` one with another accent colour, and
`Theme.Create(variant, accent, highContrast)` makes one from parts (a `HighContrastColors` palette for the last). Creating a theme computes its values once;
do it at start-up, not per frame.

The core draws a few things itself, whatever design the controls follow, and takes them from the tokens of
`ThemeColors` (`Foreground` for text and icons that set no colour, `WindowBackground`, the focus visual's colours, the
colours of selected text), `ThemeMetrics` (the focus visual's widths and margin), `ThemeTextStyles.Default` and
`ThemeMotion` (how `.Enter` and `.Exit` move when they name no motion). Their defaults are Fluent's; a theme of another
design sets them. Where Fluent has a name for one of them, such as `TextFillColorPrimary` or
`SolidBackgroundFillColorBase`, it is the same token.

`AppTheme` holds the application's choices, which every window follows:

| Setting | Meaning |
|---|---|
| `AppTheme.Mode` | `ThemeMode.System` (the default) follows the system; `Light`, `Dark` and `HighContrast` force one. |
| `AppTheme.Light`, `.Dark`, `.HighContrast` | The theme used for each variant; Fluent's by default. |
| `AppTheme.Accent` | The accent colour, or `null` (the default) for the system's. |
| `AppTheme.ReducesMotion` | Whether animations jump to their end, or `null` to follow the system ([Animation](animation.md#reduced-motion)). |
| `AppTheme.ReducesTransparency` | Whether translucent surfaces fall back to solid fills, or `null` to follow the system. |
| `AppTheme.ScrollBars` | How scroll bars are shown, or `null` to follow the system ([Layout](layout.md#scrolling)). |
| `AppTheme.Transition` | How open windows animate when the theme changes ([Animation](animation.md#theme-changes)). |
| `AppTheme.Design` | The design the themes start from ([Designs](#designs)). |

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Themes.cs#app-theme -->
```csharp
protected override Window MainWindow()
{
    AppTheme.Accent = Color.Hex(0x6B2FBA);
    AppTheme.Light = Theme.Light.With(b => b.Set(FluentColors.SolidBackgroundFillColorBase, Color.Hex(0xFAF7FF)));
    return Window("Brand", () => new Settings());
}
```
<!-- endsnippet -->

Changing a setting at run time repaints every window. Nothing is rebuilt, and layout runs again only where a
length or the type ramp differs between the themes.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Themes.cs#mode -->
```csharp
public sealed partial class Settings : Component
{
    protected override Node Build() =>
        Column(
            Button("Light", () => AppTheme.Mode = ThemeMode.Light),
            Button("Dark", () => AppTheme.Mode = ThemeMode.Dark),
            Button("Follow the system", () => AppTheme.Mode = ThemeMode.System)
        ).Gap(8).Padding(16);
}
```
<!-- endsnippet -->

The accent colour comes with six shades (three lighter, three darker), which the accent tokens use: light themes
fill with a darker shade and dark themes with a lighter one, as WinUI does. Where the system provides the whole
palette (Windows does), Fuju uses it as it is. Where it provides one colour, or where you set `AppTheme.Accent`,
Fuju derives the shades from it (`AccentPalette.Derive`). Windows has no published algorithm for its shades, so a
derived palette is close to Windows' own but not identical; `src/Fuju.Fluent/Theming/FluentTokens.md` gives the measured
differences.

### A different theme for a subtree

`.Theme(...)` on a node makes it and everything inside it use another theme: `.Theme(ThemeVariant.Dark)` for a
dark panel in a light window (keeping the accent and your changes), `.Theme(someTheme)` for a theme of your own,
or `.Theme(t => t.With(...))` to change a few tokens for that part of the window.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Themes.cs#subtree -->
```csharp
public static Node Player() =>
    Column(
        Text("Now playing"),
        Column(Text("Track 3"), Button("Pause", () => { }))
            .Padding(16)
            .Background(FluentColors.SolidBackgroundFillColorBase)
            .Theme(ThemeVariant.Dark)
            .TestId("dark-panel")
    ).Gap(8);
```
<!-- endsnippet -->

The panel's own background is resolved in the dark theme too, so the panel, its text and its button are dark.

`node.EffectiveTheme` is the theme a node paints with, every `.Theme(...)` above it applied: read a token there with
`node.EffectiveTheme.Get(token)` where code needs its value outside painting. A dialog or another overlay is a tree of
its own, not inside the subtree that opened it; `WindowHost.ShowOverlay(root, modal, origin)` with the node that opened it
makes the overlay inherit that node's theme, language, direction and provided values, and follow later changes of them,
while the overlay's own `.Theme(...)` still applies. A menu, a flyout and a tooltip take their anchor's theme in the same
way. Fluent's content dialog is the window's: it has the window's theme, and takes only the language and the layout
direction of the node it is shown from.

### Following the system's appearance

With `ThemeMode.System`, each window uses the high-contrast theme while the system's high-contrast mode is on,
otherwise the dark or the light theme as the system is set, with the system's accent colour. It follows changes
while the application runs. What each system reports:

| | Windows | macOS | Linux |
|---|---|---|---|
| Light or dark | "Choose your app mode" (`AppsUseLightTheme`) | The application's effective appearance (Dark Aqua) | The desktop portal's `color-scheme` |
| Accent | The whole accent palette from the shell | `controlAccentColor`; the shades are derived | The portal's `accent-color`, where the desktop sets one; the shades are derived |
| High contrast | High-contrast mode, with the contrast theme's system colours | "Increase contrast"; macOS reports no colours, so Windows 11's default high-contrast colours are used | The portal's `contrast`; no colours, so Windows 11's default high-contrast colours are used |
| Reduced motion | "Animation effects" off | "Reduce motion" | GNOME's `enable-animations` off, KDE's animation speed at zero |
| Changes followed | Yes | Yes | Yes, through the portal's change signal |

| | Web | Android | iOS |
|---|---|---|---|
| Light or dark | `prefers-color-scheme` | The configuration's night mode | The interface style (dark mode) |
| Accent | The CSS `AccentColor` where the browser knows it (Chrome does not); the shades are derived | The system's accent (`system_accent1_500`) from Android 12; the shades are derived | The window's tint colour; the shades are derived |
| High contrast | `prefers-contrast: more` or `forced-colors: active`; under forced colours the CSS system colours, otherwise Windows 11's default high-contrast colours | Not reported | "Increase Contrast"; no colours, so Windows 11's default high-contrast colours are used |
| Reduced motion | `prefers-reduced-motion: reduce` | Animations removed (an animator duration scale of zero) | "Reduce Motion" |
| Changes followed | Yes, through the media queries' change events | On a configuration change | Yes |

Note what high contrast means where the system reports no colours (macOS, iOS, and a browser without forced colours):
the system's setting switches Fuju to its high-contrast theme, which draws with the eight system colours of Windows'
high-contrast themes, by default Windows 11's "Aquatic" (white text on a near-black background). These systems have
no such palette to report. An application that prefers its normal theme there sets `AppTheme.Mode` itself or replaces
`AppTheme.HighContrast`.

Tests choose the appearance the system reports with `UITest.Appearance`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/StylingTests.cs#follow-system -->
```csharp
[TestMethod]
public void TheThemeFollowsTheSystemUnlessTheApplicationChooses()
{
    using var ui = UITest.Mount(() => new Settings());
    Assert.AreEqual(ThemeVariant.Light, ui.Theme.Variant);

    ui.Appearance = new SystemAppearance(IsDark: true);
    Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);

    ui.Appearance = new SystemAppearance(IsDark: false, IsHighContrast: true);
    Assert.AreEqual(ThemeVariant.HighContrast, ui.Theme.Variant);

    ui.Click(ui.FindByText("Light"));
    Assert.AreEqual(ThemeVariant.Light, ui.Theme.Variant, "the application's choice wins");
}
```
<!-- endsnippet -->

## Tokens of your own

An application defines its own tokens once each, in static fields:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Themes.cs#define -->
```csharp
public static class BrandColors
{
    /// <summary>The brand's own colour, with a system colour in high contrast.</summary>
    public static readonly ColorToken Brand = ColorToken.Define(Color.Hex(0x6B2FBA), Color.Hex(0xB38CEB), HighContrastRole.Highlight);

    /// <summary>The panel behind the brand's content: Fluent's layer fill, the user's window colour in high contrast.</summary>
    public static readonly ColorToken Panel = ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);
}
```
<!-- endsnippet -->

- `ColorToken.Define(light, dark)` gives fixed colours for light and dark themes. A third colour sets the
  high-contrast value; without one it is the dark value. A fixed colour ignores the user's contrast theme, so for
  anything drawn in high contrast prefer the next form.
- `ColorToken.Define(light, dark, HighContrastRole)` takes one of the user's high-contrast system colours in high
  contrast. The roles (`Window`, `WindowText`, `ButtonFace`, `ButtonText`, `Highlight`, `HighlightText`,
  `GrayText`, `Hotlight`, and `Transparent` for parts not drawn in high contrast) are the pairs WinUI's
  high-contrast resources use.
- `ColorToken.DefineAlias(token)` follows another token in every variant, and `DefineAlias(token, role)` follows it
  in light and dark and takes a system colour in high contrast. An alias follows the accent and every change a
  theme makes to the token it aliases, exactly as the built-in controls' tokens do. The token it follows must be
  defined first: in one static class, declare it above the alias (static fields are initialised in the order they
  are written), or the class fails to initialise with an `ArgumentException` that says so.
- `MetricToken.Define`, `TextStyleToken.Define` and `MotionToken.Define` do the same for lengths, type ramp entries
  and motions, with one value for every variant or one each for light, dark and high contrast
  (`MetricToken.Define(1, 1, 2)` for a border WinUI thickens in high contrast); a theme switch between variants whose
  lengths or type ramp differ lays the window out again. `new ThemeToken<T>(light, dark, highContrast)` covers any
  other type, read with `theme.Get(token)`.

A theme can then change your token like any other: `theme.With(b => b.Set(BrandColors.Brand, colour))`. Each call
of `Define` makes a new token, so call it once and keep the result. A token class that nothing references is never
initialised and, under Native AOT, not included in the application.

## Shadows

`.Elevation(token)` casts the shadow Fluent gives a surface at a depth: `FluentElevation.Card`, `Tooltip`,
`Flyout` or `Dialog`. `Layer` and `Control` cast none; controls show depth with their elevation border
(`FluentStrokes.ControlElevationBorder`) instead.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#elevation -->
```csharp
public static Node Toast() =>
    Stack(Text("Saved"))
        .Padding(12)
        .Background(FluentColors.SolidBackgroundFillColorQuarternary)
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .Elevation(FluentElevation.Flyout)
        .TestId("toast");
```
<!-- endsnippet -->

A shadow follows the node's corner radii, is cut out under the node (so a translucent background does not show it)
and takes no layout space; it is painted outside the node's bounds, so leave room for it. The shadows are computed
from WinUI's shadow recipe for each depth, deeper in dark themes, with the blur radius taken as three standard
deviations of the Gaussian, as Windows draws composition shadows. Windows draws them slightly lighter than a
full-opacity Gaussian; Fuju does not reproduce that. `Style.Shadow(Elevation)` casts explicit shadows.

## Opacity

`.Opacity(value)` fades a node and everything inside it as one group: the node's subtree is drawn into an offscreen
layer, which is then composited at that opacity, so overlapping children do not show through one another.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#opacity -->
```csharp
public static Node Faded() =>
    Stack(Text("Offline"))
        .Padding(12)
        .Background(Color.Hex(0x000000))
        .Opacity(0.5f)
        .TestId("faded");
```
<!-- endsnippet -->

What it costs: at opacity 1 nothing extra is drawn, and at 0 the node draws nothing at all. Anywhere in between,
every frame that paints the node pays an offscreen pass for it, for as long as the opacity stays below 1. That is
cheap for a few surfaces and noticeable for hundreds, such as every row of a long list fading in at once. To make a
single colour translucent, use a colour with alpha (`colour.WithAlpha(0.5f)`) instead, which costs nothing.

## Transforms

A node can be moved, scaled, turned, mirrored and skewed after layout: `.Translate(x, y)`, `.Scale(s)` or `.Scale(x, y)`
(a negative scale mirrors), `.Rotate(degrees)` (clockwise), and `.Transform(matrix)` for any `AffineTransform`, a skew
for example. They turn and scale about the node's centre, or about the point `.TransformOrigin(x, y)` gives as a
fraction of its box (`(0, 0)` is the top-left corner). However they are written, they apply in one order: the matrix,
then the scale, then the turn, then the translation. A transform takes no part in layout: the node keeps its place and
its neighbours do not move. It is drawn and hit where the transform puts it, and its children with it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Basics.cs#transforms -->
```csharp
public static Node Badge(Func<bool> open) =>
    Row(
        Text("Downloads"),
        Text("›")
            .Rotate(() => open() ? 90 : 0)
            .Transition(StyleProperties.Rotation, FluentMotion.ControlNormal)
            .TestId("chevron"))
        .Gap(8);
```
<!-- endsnippet -->

Each is a property a state style can set and a transition can animate (`StyleProperties.Translation`, `Scale`,
`Rotation`, `Matrix`, `TransformOrigin`, or all of them as `Transform`). An animated transform is cheap: the node and
its subtree paint once and are drawn through the changing transform. A node that is turned or skewed is painted upright
at twice its scale and drawn through the transform, so its text stays sharp at any angle; quarter turns and mirrors are
drawn exactly. `Node.BoundsInWindow` is the upright rectangle around the node as it is drawn, and
`Node.PointFromWindow` takes a point of the window into the node's own coordinates, through every transform around it.

## Building your own control

Fuju has no templates. The built-in controls are made of public parts, and so are yours:

1. **Basic nodes** for the structure: `Stack`, `Row`, `Text`, `Icon`.
2. **Tokens** for the colours: the control's own names, aliasing the Fluent tokens they come from, so that a theme
   can restyle the control on its own.
3. **A shared style** with the base look, the state styles and the transitions.
4. **Behaviours**, modifiers that make a node interactive and bring keyboard handling, focus and accessibility with
   them: `.Clickable(action)`, `.Checkable(...)`, `.Selectable(...)`, `.Adjustable(...)`, `.Draggable(...)`,
   `.Focusable()`, and `.InteractionStateFrom(node)` for a part that should show the state of the whole control.

Here is a tag: a small button with the standard button's colours under names of its own.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Tag.cs#tag-tokens -->
```csharp
/// <summary>The tag's colours: its own names for the standard button's, so that a theme can restyle tags alone.</summary>
public static class TagTokens
{
    public static readonly StateTokens Fill = new(
        ColorToken.DefineAlias(FluentColors.ButtonBackground),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundPointerOver),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundPressed),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundDisabled));

    public static readonly ColorToken Text = ColorToken.DefineAlias(FluentColors.ButtonForeground);

    public static readonly ColorToken TextDisabled = ColorToken.DefineAlias(FluentColors.ButtonForegroundDisabled);
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Tag.cs#tag-style -->
```csharp
public static class TagStyle
{
    private static Style? s_default;

    public static Style Default => s_default ??= new Style()
        .Background(TagTokens.Fill.Rest)
        .Foreground(TagTokens.Text)
        .Border(1, FluentStrokes.ButtonBorder)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(12, 4))
        .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
        .Hover(static s => s.Background(TagTokens.Fill.Hover))
        .Pressed(static s => s.Background(TagTokens.Fill.Pressed))
        .Disabled(static s => s.Background(TagTokens.Fill.Disabled).Foreground(TagTokens.TextDisabled))
        .FocusVisible(static s => s.FocusVisual());
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Tag.cs#tag -->
```csharp
/// <summary>A tag that does something when clicked.</summary>
public static StackLayout Tag(string label, Action onClick) =>
    Stack(Text(label))
        .AlignItems(Align.Center)
        .Style(TagStyle.Default)
        .Clickable(onClick);
```
<!-- endsnippet -->

`.Clickable(...)` gives the tag everything a button needs: it takes focus with `Tab`, runs its action on a click and
on `Space` or `Enter`, shows the pressed state, stops responding while disabled, and is a button named "Photos" to
screen readers, which take the name from the text inside it. `StateTokens` groups the four state colours of one
part. The tag's padding (12 by 4) is this example's own choice, not a Fluent value.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Tag.cs#tag-use -->
```csharp
public sealed partial class Filters : Component
{
    [State] public partial int Applied { get; set; }

    [State] public partial bool CanFilter { get; set; } = true;

    protected override Node Build() =>
        Row(
            Tags.Tag("Photos", () => Applied++).TestId("photos"),
            Tags.Tag("Documents", () => Applied++).Enabled(() => CanFilter).TestId("documents")
        ).Gap(8).Padding(16);
}
```
<!-- endsnippet -->

The tests check what a user and a theme would see:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/TagTests.cs#tag-tests -->
```csharp
[TestClass]
public sealed class TagTests
{
    [TestMethod]
    public void ClickingATagRunsItsAction()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.Click(ui.FindByTestId("photos"));
        Assert.AreEqual(1, ui.Find<Filters>().Applied);
    }

    [TestMethod]
    public void TheKeyboardReachesAndActivatesATag()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.Tab();
        Assert.AreEqual(ui.FindByTestId("photos"), ui.FocusedNode);
        Assert.IsTrue(ui.FocusedNode!.IsFocusVisible, "focus by keyboard shows the focus visual");
        ui.Press(Key.Space);
        Assert.AreEqual(1, ui.Find<Filters>().Applied);
    }

    [TestMethod]
    public void ADisabledTagIgnoresClicksAndLooksDisabled()
    {
        using var ui = UITest.Mount(() => new Filters());
        Filters filters = ui.Find<Filters>();
        filters.CanFilter = false;
        ui.RunAnimations(); // The background fades into the disabled colour over 83 ms.

        ui.Click(ui.FindByTestId("documents"));
        Assert.AreEqual(0, filters.Applied);
        StylingTests.AssertNear(StylingTests.Painted(ui, TagTokens.Fill.Disabled), StylingTests.At(ui, "documents", 4, 10));
    }

    [TestMethod]
    public void InTheDarkThemeATagTakesTheDarkButtonColours()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunAnimations();
        StylingTests.AssertNear(
            StylingTests.Over(Theme.Dark.Get(FluentColors.ButtonBackground), Theme.Dark.Get(FluentColors.SolidBackgroundFillColorBase)),
            StylingTests.At(ui, "photos", 4, 10));
    }

    [TestMethod]
    public void AScreenReaderSeesAButtonNamedByItsLabel()
    {
        using var ui = UITest.Mount(() => new Filters());
        ui.FindAccessible(SemanticRole.Button, "Photos");
    }
}
```
<!-- endsnippet -->

The pixel checks capture the window with the software renderer and compare a pixel inside the tag's padding with the
token's colour composited over the window's background (`StylingTests.Painted` and `Over` are small helpers in
the same folder). [Testing](testing.md) describes capturing and reference images.

A control that is not a button needs to tell assistive technologies what it is: a behaviour does this for you
(`.Checkable` is a check box, `.Adjustable` a slider), and `.Role(...)`, `.AccessibleName(...)` and
`.Semantics(...)` describe anything else. [Accessibility](accessibility.md) explains them. For larger examples,
read the built-in families in `src/Fuju.Fluent/Controls` (`CheckBoxStyles`, `ButtonStyles`) and `src/Fuju/Controls`
(`TableViewStyles`, `TreeViewStyles`); the remarks on `ColorToken` (`src/Fuju/Theming/Tokens.cs`) describe the recipe step by
step. Every built-in control is shown with its code in the gallery application, [`samples/Gallery`](../../samples/Gallery).

## Designs

Fluent is a design, not part of the core. The core draws a few things itself, whatever design an application's
controls follow: menus and the menu bar (also where the system has no menus of its own, as on Linux), flyouts,
tooltips, text fields, links, scroll bars, tables, trees and split panels. It keeps what they do (the keyboard,
placement, dismissal, editing, accessibility) and takes their look from the application's design,
`AppTheme.Design`:

- **The core's tokens.** `ThemeColors` (text, the window, the focus visual, selected text, links, a popup's surface,
  hover and pressed fills, dividers, the accent, and the error, warning and success colours), `ThemeMetrics`
  (`CornerRadius` and the focus visual), `ThemeTextStyles`, `ThemeMotion` and `ThemeElevation`. A design gives them
  its values, or makes them follow tokens of its own: `theme.Set(ThemeColors.HoverFill, MyColors.Hover)`.
- **Presenters** for what differs in structure: `Popups` (a flyout's, a menu's and a tooltip's surface, the material
  behind them, how they enter; the pickers' flyouts, a number box's buttons and a teaching tip take theirs from it too), `Menus` (a menu's items, separators, headers, groups and surface, a menu bar's items; `Group(entries, index, count)` wraps
the entries between two separators, told which group of how many, for menus whose groups are surfaces of their own), `TextFields`
  (a text field's frame, header, help text, validation message and inner buttons), `SelectionIndicator` (the bar on a
  selected item), `Lists` (the rows of list views and trees, their group headers and the insertion line of a drag), `ScrollBars` (the size of a scroll
  bar, its thumb, track and arrows, and when and how it expands and fades; an `ArrowLength` of zero leaves the arrows
  out) and `LoadingIndicator`. Each is a
  class whose members a design overrides; what it leaves alone keeps the core's plain look.

By default, `Fuju.Sdk` references `Fuju.Fluent`. The package imports `Fuju.Fluent` and the static factories of
`Fuju.Fluent.FluentUI` and installs the Fluent design before the application starts.

Set `<FujuFluent>false</FujuFluent>` in the project file to omit the SDK's direct reference, the implicit usings
and the automatic installation. The core draws in `Design.Plain` until the application chooses a design.
If another package depends on `Fuju.Fluent`, the assembly remains available. The application can import
`Fuju.Fluent` explicitly and call `FluentDesign.Install()` to select Fluent.

Here is a design of the application's own.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Designs.cs#design -->
```csharp
/// <summary>A design of the application's own: its colours for what the core draws, and roomier menus.</summary>
public sealed class PaperDesign : Design
{
    public static readonly PaperDesign Instance = new();

    private readonly PaperMenus _menus = new();

    private PaperDesign()
    {
    }

    public override MenuPresenter Menus => _menus;

    protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant)
    {
        theme.Set(ThemeMetrics.CornerRadius, 12);
        if (variant == ThemeVariant.HighContrast)
            return; // The core's tokens take the user's system colours there.
        bool dark = variant == ThemeVariant.Dark;
        theme.Set(ThemeColors.WindowBackground, dark ? Color.Hex(0x1C1B1F) : Color.Hex(0xFFFBFE))
            .Set(ThemeColors.Surface, dark ? Color.Hex(0x2B2930) : Color.Hex(0xF3EDF7));
    }
}

/// <summary>Menus with taller items and more room around their text.</summary>
public sealed class PaperMenus : MenuPresenter
{
    protected override Insets ItemPadding => new(16, 8, 16, 8);

    protected override float ItemMinHeight => 40;
}
```
<!-- endsnippet -->

Install it at start-up, before a window opens, so that every theme starts from it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Styling/Designs.cs#install -->
```csharp
protected override Window MainWindow()
{
    AppTheme.Design = PaperDesign.Instance;
    return Window("Paper", () => Designs.Editor());
}
```
<!-- endsnippet -->

Every theme (`Theme.Light`, `Theme.Dark`, `Theme.HighContrast`, `Theme.Create`) starts from the design's values for
its variant, and an application's own changes (`theme.With(...)`) apply over them. A design package does what
Fuju.Fluent does: its controls are nodes built from the same public parts as a control of one's own, and nodes that
draw or lay out themselves derive from `Node` (`MeasureContent`, `PaintContent`, `DescribeSemantics` and the other
protected members, an `IAnimator` on the window's clock for motion of their own).

An AI assistant that writes a design, a control or a restyle with you follows the skill
[`docs/skills/fuju-ui`](../skills/fuju-ui/SKILL.md): copy the folder into your project's skills directory
(`.claude/skills/fuju-ui` for Claude Code) and it loads when such work comes up.

Next: [Text](text.md), or [Animation](animation.md).
