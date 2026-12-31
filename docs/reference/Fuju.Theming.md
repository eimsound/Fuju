# `Fuju.Theming`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AccentPalette`](#accentpalette) | The seven accent shades Fluent draws with: the accent itself, three lighter shades and three darker ones (WinUI's `SystemAccentColor`, `SystemAccentColorLight1` to `Light3` and `SystemAccentColorDark1` to `Dark3`). Light themes draw accent fills with `AccentPalette.Dark1` and accent text with `AccentPalette.Dark2` and `AccentPalette.Dark3`; dark themes use `AccentPalette.Light2` and `AccentPalette.Light3`. |
| [`AccentShade`](#accentshade) | One of the seven shades of a theme's accent palette (`Theming.AccentPalette`), which an accent token takes: `ColorToken.DefineAccent`. |
| [`AppTheme`](#apptheme) | The themes of the application's windows and how they follow the system. Every window follows these settings, and changing one repaints every window without rebuilding anything (and lays out again only where a length or the type ramp differs). A subtree can use another theme with the `.Theme(...)` modifier. |
| [`ColorToken`](#colortoken) | A colour that each theme defines, such as `ThemeColors.Foreground`. |
| [`Design`](#design) | A design system as the core sees it: the values it gives the core's own tokens (`Theming.ThemeColors` and the others) and how it draws what the core draws itself. The core keeps what these do (a menu's keyboard, its submenus, placement and dismissal, the system's own menus where there are any, accessibility) and asks the design how they look. The application's design is `AppTheme.Design`; a design package installs its own. |
| [`Elevation`](#elevation) | The shadows of one depth: an ambient one close to the shape and a directional one cast downwards. |
| [`ElevationToken`](#elevationtoken) | A depth whose shadow each theme defines, such as `ThemeElevation.Popup`. |
| [`FontFamily`](#fontfamily) | A list of font family names tried in order, ending in the platform's interface font. Resolved through `ITextSystem.ResolveFont`: a name the text system does not have resolves to the same face as no name, which is how a missing family is recognised. |
| [`HighContrastColors`](#highcontrastcolors) | The colours of the system's high-contrast theme, as the platform reports them (Windows' system colours). High-contrast Fluent tokens each take one of these. |
| [`HighContrastRole`](#highcontrastrole) | One of the user's high-contrast system colours (`Theming.HighContrastColors`), which WinUI's high-contrast resources reference directly: what a control-family token takes in a high-contrast theme (`ColorToken.DefineAlias`). |
| [`MetricToken`](#metrictoken) | A length in logical pixels that each theme defines, such as `ThemeMetrics.CornerRadius`. |
| [`MotionToken`](#motiontoken) | A duration and easing curve that each theme defines, such as `FluentMotion.ControlFast`. |
| [`Shadow`](#shadow) | One blurred shadow: an offset copy of a shape's outline in a translucent colour, as a theme's elevations describe it. The scene primitive that draws it is a different type, `Graphics.ShadowPrimitive`. |
| [`Stroke`](#stroke) | A border brush: one colour on every side except one edge, which has its own. Fluent's elevation borders are vertical gradients a few pixels tall; with a one-pixel border they reduce to this. |
| [`StrokeDefinition`](#strokedefinition) | What a border brush token is in one variant: `StrokeToken.Define`. |
| [`StrokeEdge`](#strokeedge) | Which edge of a `Theming.Stroke` is drawn in its edge colour. |
| [`StrokeToken`](#stroketoken) | A border brush that each theme defines: a main colour with one edge drawn in another, which is how the Fluent elevation borders are drawn (see `FluentStrokes`). |
| [`TextStyle`](#textstyle) | An entry of a type ramp: a font, a size and a line height, and optionally the letter spacing, OpenType features, variable axes and optical sizing the entry is set with. |
| [`TextStyleToken`](#textstyletoken) | An entry of the type ramp that each theme defines, such as `FluentTextStyles.Body`. |
| [`Theme`](#theme) | One set of token values: colours, border brushes, lengths, the type ramp, motion and elevation. Nodes refer to tokens, never to a theme's values, and resolve them when they paint (or, for text metrics, when they are laid out), so changing the theme of a window or a subtree repaints it without rebuilding anything; it lays out again only if a length or the type ramp differs. |
| [`ThemeBuilder`](#themebuilder) | Collects token changes for `Theme.With`. |
| [`ThemeColors`](#themecolors) | The colours the core draws with itself: text and icons that set no colour, the window behind its content, the focus visual and selected text. A design system's theme sets them; by default they are Fluent's. |
| [`ThemeElevation`](#themeelevation) | The shadows the core casts itself. By default they follow the shadow recipe of `Elevation.ForDepth`. |
| [`ThemeMetrics`](#thememetrics) | The lengths the core draws with itself: those of the focus visual. By default they are Fluent's. |
| [`ThemeMode`](#thememode) | Which variant the application's windows use. |
| [`ThemeMotion`](#thememotion) | The motion the core uses itself: how a node enters and exits when `.Enter` and `.Exit` name none. By default it is Fluent's. |
| [`ThemeTextStyles`](#themetextstyles) | The text styles that need no design system: that of text that sets none (by default Fluent's, Segoe UI Variable at 14 where the system has it), small text, and code. |
| [`ThemeToken<T>`](#themetokent) | An application token of any type, resolved by `Theme.Get`: for values the other token kinds do not cover. Define each one once, in a static field. |
| [`ThemeVariant`](#themevariant) | Which of a theme's variants a theme is: what system setting it answers. |

## AccentPalette

`readonly struct AccentPalette : IEquatable<AccentPalette>`

The seven accent shades Fluent draws with: the accent itself, three lighter shades and three darker ones (WinUI's `SystemAccentColor`, `SystemAccentColorLight1` to `Light3` and `SystemAccentColorDark1` to `Dark3`). Light themes draw accent fills with `AccentPalette.Dark1` and accent text with `AccentPalette.Dark2` and `AccentPalette.Dark3`; dark themes use `AccentPalette.Light2` and `AccentPalette.Light3`.

**Constructors**

- `AccentPalette(Color Accent, Color Light1, Color Light2, Color Light3, Color Dark1, Color Dark2, Color Dark3)`: Creates a palette from its seven shades, all opaque.

**Properties**

- `Color Accent { get; init; }`: The accent colour.
- `Color Dark1 { get; init; }`: `SystemAccentColorDark1`: accent fills in light themes.
- `Color Dark2 { get; init; }`: `SystemAccentColorDark2`: accent text in light themes.
- `Color Dark3 { get; init; }`: The darkest: `SystemAccentColorDark3`.
- `Color Light1 { get; init; }`: The lightest but two: `SystemAccentColorLight1`.
- `Color Light2 { get; init; }`: `SystemAccentColorLight2`: accent fills in dark themes.
- `Color Light3 { get; init; }`: The lightest: `SystemAccentColorLight3`, accent text in dark themes.
- `static AccentPalette Default { get; }`: The palette of Windows 11's default accent, `#0078D4`.

**Methods**

- `bool Equals(AccentPalette other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static AccentPalette Derive(Color accent)`: The palette of an accent colour where the system gives only that colour. For `AccentPalette.Default`'s accent it is `AccentPalette.Default`; for any other it moves each of the default palette's shades to the accent's hue in OKLab, keeping their lightness offsets from the accent and scaling their chroma, as `FluentTokens.md` describes and compares with Windows' own palettes.

**Operators**

- `static bool operator !=(AccentPalette left, AccentPalette right)`: Whether two palettes differ.
- `static bool operator ==(AccentPalette left, AccentPalette right)`: Whether two palettes are equal.


## AccentShade

`enum AccentShade : byte`

One of the seven shades of a theme's accent palette (`Theming.AccentPalette`), which an accent token takes: `ColorToken.DefineAccent`.

**Fields**

- `Accent = 0`: The accent colour itself.
- `Dark1 = 1`: `AccentPalette.Dark1`.
- `Dark2 = 2`: `AccentPalette.Dark2`.
- `Dark3 = 3`: `AccentPalette.Dark3`.
- `Light1 = 4`: `AccentPalette.Light1`.
- `Light2 = 5`: `AccentPalette.Light2`.
- `Light3 = 6`: `AccentPalette.Light3`.


## AppTheme

`static class AppTheme`

The themes of the application's windows and how they follow the system. Every window follows these settings, and changing one repaints every window without rebuilding anything (and lays out again only where a length or the type ramp differs). A subtree can use another theme with the `.Theme(...)` modifier.

**Properties**

- `static Color? Accent { get; set; }`: The accent colour, whose shades the theme derives, or `null` (the default) for the system's accent (its whole palette where the system publishes one), falling back to the theme's own (Windows' default blue for the Fluent themes) where the system has none.
- `static Design Design { get; set; }`: The design the application's themes start from and the core draws its own parts in (menus, flyouts, tooltips, text fields): `Design.Plain` unless a design package installed its own, as Fuju.Fluent does before the application starts. Set it at start-up, before a window opens; changing it later makes the themes again and repaints every window.
- `static Motion Transition { get; set; }`: How open windows animate when the theme changes (light, dark, or accent). Defaults to 250 ms `Easing.FastOutSlowIn`; set to `default` (zero duration) to change at once. Changes involving high contrast or reduced motion always change at once.
- `static ScrollBarMode? ScrollBars { get; set; }`: How scroll bars are shown, or `null` (the default) to follow the system's setting (`SystemAppearance.ScrollBars`): an application that wants bars that never hide sets `ScrollBarMode.AlwaysShown` or `ScrollBarMode.AlwaysBeside`.
- `static Theme Dark { get; set; }`: The dark theme; the design's (`Theme.Dark`) by default, and again when that is set.
- `static Theme HighContrast { get; set; }`: The high-contrast theme; the design's (`Theme.HighContrast`) by default, and again when that is set, with the system's high-contrast colours when it reports them.
- `static Theme Light { get; set; }`: The light theme; the design's (`Theme.Light`) by default, and again when that is set.
- `static ThemeMode Mode { get; set; }`: Which variant windows use. `ThemeMode.System`, the default, follows the system.
- `static bool? ReducesMotion { get; set; }`: Whether animations jump to their end, or `null` (the default) to follow the system's reduced-motion setting.
- `static bool? ReducesTransparency { get; set; }`: Whether translucent surfaces fall back to solid fills, or `null` (the default) to follow the system's reduced-transparency setting (`SystemAppearance.ReducesTransparency`).


## ColorToken

`readonly struct ColorToken : IEquatable<ColorToken>`

A colour that each theme defines, such as `ThemeColors.Foreground`.

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all; `default(ColorToken)` is not.

**Methods**

- `bool Equals(ColorToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static ColorToken Define(Color light, Color dark, Color? highContrast = null)`: Defines an application colour token with a value for each variant.
- `static ColorToken Define(Color light, Color dark, HighContrastRole highContrast)`: Defines an application colour token with fixed values in light and dark themes and one of the user's system colours in high contrast: `ColorToken.Define(brandLight, brandDark, HighContrastRole.Highlight)`.
- `static ColorToken DefineAccent(AccentShade light, AccentShade dark, HighContrastRole highContrast, float opacity = 1f)`: Defines a token that takes one of the accent palette's shades (`Theme.AccentPalette`) in light and dark themes, so that it follows the system's or the application's accent colour, and the user's system colour `highContrast` in high contrast: what a design system's accent fills and accent text are.
- `static ColorToken DefineAlias(ColorToken light, ColorToken dark, HighContrastRole highContrast)`: Defines a control-family token that follows one token in light themes and another in dark themes (WinUI's keys sometimes reference different global brushes in its `Light` and `Default` dictionaries), and takes the user's system colour `highContrast` in high contrast.
- `static ColorToken DefineAlias(ColorToken token)`: Defines a token that takes the value of `token` in every variant, high contrast included: a name of the family's own for a global token, which a theme can then set apart from it.
- `static ColorToken DefineAlias(ColorToken token, HighContrastRole highContrast)`: Defines a control-family token: in light and dark themes the value of `token` (so it follows the accent and every theme change made to that token), in high contrast the user's system colour `highContrast`, which is often not the one `token` itself takes there.

**Operators**

- `static bool operator !=(ColorToken left, ColorToken right)`: Whether two tokens differ.
- `static bool operator ==(ColorToken left, ColorToken right)`: Whether two tokens are the same token.


## Design

`abstract class Design`

A design system as the core sees it: the values it gives the core's own tokens (`Theming.ThemeColors` and the others) and how it draws what the core draws itself. The core keeps what these do (a menu's keyboard, its submenus, placement and dismissal, the system's own menus where there are any, accessibility) and asks the design how they look. The application's design is `AppTheme.Design`; a design package installs its own.

**Constructors**

- `protected Design()`: Creates a design.

**Properties**

- `static Design Plain { get; }`: The core's own design: the tokens' own values and a plain look for what the core draws, with no design system's character, for an application that draws its controls itself.
- `virtual GridViewPresenter Grids { get; }`: How the core's grid views' tiles look. `Fuju.GridViewStyles` by default.
- `virtual ListPresenter Lists { get; }`: How the rows of the core's list views and trees look. The core's look by default.
- `virtual MenuPresenter Menus { get; }`: How the core's drawn menus and menu bars look. The core's plain look by default.
- `virtual PopupPresenter Popups { get; }`: How the core's popups look: flyouts, menus' and tooltips' surfaces. The core's plain look by default.
- `virtual ScrollBarPresenter ScrollBars { get; }`: How scroll bars look and move: their size, thumb, track, arrows and expansion. The look of Windows 11 by default.
- `virtual SelectionIndicatorPresenter SelectionIndicator { get; }`: How the bar on the selected item of a sidebar or a strip looks and moves (`UI.SelectionIndicator(...)`). The core's plain look by default.
- `virtual TableViewPresenter Tables { get; }`: How the core's tables look: their frame, rows, grid lines, current cell and header. `Styling.TableViewStyles` by default.
- `virtual TextFieldPresenter TextFields { get; }`: How the core's text fields look: their frame, header, description, validation and inner buttons. The core's plain look by default.

**Methods**

- `protected virtual void SetTokens(ThemeBuilder theme, ThemeVariant variant)`: Sets the values this design gives tokens in a variant, such as `theme.Set(ThemeColors.Foreground, ...)`. Called once per variant, the first time a theme of it is created.
- `virtual Node LoadingIndicator(float size)`: What the core shows while something it draws is loading, such as a tree item's children: a node `size` square. The core's plain look is an ellipsis in `ThemeColors.ForegroundSecondary`.


## Elevation

`readonly struct Elevation : IEquatable<Elevation>`

The shadows of one depth: an ambient one close to the shape and a directional one cast downwards.

**Constructors**

- `Elevation(Shadow Ambient, Shadow Directional)`: Creates an elevation.

**Properties**

- `Shadow Ambient { get; init; }`: The ambient shadow.
- `Shadow Directional { get; init; }`: The directional shadow.
- `bool IsVisible { get; }`: Whether either shadow draws anything.

**Methods**

- `bool Equals(Elevation other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Elevation ForDepth(float depth, bool dark)`: The shadows WinUI casts at a depth (`DropShadowRecipe.h`, `GetDropShadowRecipe`): with `e = min(64, depth / 2)`, nothing below 2, a directional shadow up to 16 and both above. The blur is the recipe's plus 1, as `HWCompNodeWinRT.cpp` (1703, 1715) hands it to the composition drop shadow, and the opacity is the recipe's rounded down to a byte (`wu::Color{uint8_t(opacity * 255)}`, recipe lines 150, 153).

**Operators**

- `static bool operator !=(Elevation left, Elevation right)`: Whether two elevations differ.
- `static bool operator ==(Elevation left, Elevation right)`: Whether two elevations are equal.


## ElevationToken

`readonly struct ElevationToken : IEquatable<ElevationToken>`

A depth whose shadow each theme defines, such as `ThemeElevation.Popup`.

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all.

**Methods**

- `bool Equals(ElevationToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static ElevationToken Define(Elevation light, Elevation dark, Elevation highContrast)`: Defines an elevation token with the shadows it casts in each variant, such as `ElevationToken.Define(Elevation.ForDepth(32, false), Elevation.ForDepth(32, true), default)`.

**Operators**

- `static bool operator !=(ElevationToken left, ElevationToken right)`: Whether two tokens differ.
- `static bool operator ==(ElevationToken left, ElevationToken right)`: Whether two tokens are the same token.


## FontFamily

`sealed class FontFamily`

A list of font family names tried in order, ending in the platform's interface font. Resolved through `ITextSystem.ResolveFont`: a name the text system does not have resolves to the same face as no name, which is how a missing family is recognised.

**Constructors**

- `FontFamily(params string[] names)`: Creates a family list.

**Fields**

- `static readonly FontFamily System`: The platform's interface font and nothing else.

**Properties**

- `IReadOnlyList<string> Names { get; }`: The names, most preferred first.
- `static FontFamily Monospace { get; }`: The system's own monospaced family (the generic name `monospace`), for code and for text set in columns: SF Mono on Apple systems, Cascadia Mono (else Consolas) on Windows, what the font configuration names on Linux and Android, and on the web a monospaced font the application bundled. Put it last in a list of preferred families, `new FontFamily("JetBrains Mono", "monospace")`, so that text stays monospaced where none of them is found.
- `static FontFamily SansSerif { get; }`: The system's own sans-serif family (the generic name `sans-serif`): on most systems the interface font itself, on Linux and Android what their font configuration names.
- `static FontFamily Serif { get; }`: The system's own serif family (the generic name `serif`): New York on Apple systems, Times New Roman on Windows, what the font configuration names on Linux and Android, and on the web a serif font the application bundled.

**Methods**

- `static FontFamily FromBytes(ReadOnlySpan<byte> data)`: Loads a font of the application's own, an OpenType or TrueType file (`.otf`, `.ttf`) or a collection (`.ttc`, `.otc`), and returns its family, ready for `.Font(...)`.
- `static FontFamily FromFile(string path)`: Loads a font from a file (see `FontFamily.FromBytes`). Systems without files (the web) have none to read.
- `static FontFamily FromResource(Assembly assembly, string name)`: Loads a font embedded in an assembly as a manifest resource (see `FontFamily.FromBytes`).


## HighContrastColors

`readonly struct HighContrastColors : IEquatable<HighContrastColors>`

The colours of the system's high-contrast theme, as the platform reports them (Windows' system colours). High-contrast Fluent tokens each take one of these.

**Constructors**

- `HighContrastColors(Color Window, Color WindowText, Color ButtonFace, Color ButtonText, Color Highlight, Color HighlightText, Color GrayText, Color Hotlight)`: Creates a set of high-contrast colours.

**Properties**

- `Color ButtonFace { get; init; }`: The background of controls.
- `Color ButtonText { get; init; }`: Text and strokes on `HighContrastColors.ButtonFace`.
- `Color GrayText { get; init; }`: Disabled text.
- `Color Highlight { get; init; }`: The background of selected and hovered items.
- `Color HighlightText { get; init; }`: Text on `HighContrastColors.Highlight`.
- `Color Hotlight { get; init; }`: Links.
- `Color Window { get; init; }`: The background of windows.
- `Color WindowText { get; init; }`: Text on `HighContrastColors.Window`.
- `static HighContrastColors Default { get; }`: Windows 11's default high-contrast theme ("Aquatic"), used where the platform reports none.

**Methods**

- `bool Equals(HighContrastColors other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(HighContrastColors left, HighContrastColors right)`: Whether two sets differ.
- `static bool operator ==(HighContrastColors left, HighContrastColors right)`: Whether two sets are equal.


## HighContrastRole

`enum HighContrastRole : byte`

One of the user's high-contrast system colours (`Theming.HighContrastColors`), which WinUI's high-contrast resources reference directly: what a control-family token takes in a high-contrast theme (`ColorToken.DefineAlias`).

**Fields**

- `ButtonFace = 3`: `HighContrastColors.ButtonFace`: the background of controls.
- `ButtonText = 4`: `HighContrastColors.ButtonText`: text and strokes on `HighContrastRole.ButtonFace`.
- `GrayText = 7`: `HighContrastColors.GrayText`: disabled text.
- `Highlight = 5`: `HighContrastColors.Highlight`: the background of selected and hovered items.
- `HighlightText = 6`: `HighContrastColors.HighlightText`: text on `HighContrastRole.Highlight`.
- `Hotlight = 8`: `HighContrastColors.Hotlight`: links.
- `Transparent = 9`: No colour: the part is not drawn in high contrast.
- `Window = 1`: `HighContrastColors.Window`: the background of windows.
- `WindowText = 2`: `HighContrastColors.WindowText`: text on `HighContrastRole.Window`.


## MetricToken

`readonly struct MetricToken : IEquatable<MetricToken>`

A length in logical pixels that each theme defines, such as `ThemeMetrics.CornerRadius`.

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all.

**Methods**

- `bool Equals(MetricToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static MetricToken Define(float light, float dark, float highContrast)`: Defines an application metric token with a value for each variant: a border that is thicker in high contrast, as WinUI's are. A theme switch between variants whose values differ lays the window out again.
- `static MetricToken Define(float value)`: Defines an application metric token with one value in every variant. Call it once per token and keep the result.

**Operators**

- `static bool operator !=(MetricToken left, MetricToken right)`: Whether two tokens differ.
- `static bool operator ==(MetricToken left, MetricToken right)`: Whether two tokens are the same token.


## MotionToken

`readonly struct MotionToken : IEquatable<MotionToken>`

A duration and easing curve that each theme defines, such as `FluentMotion.ControlFast`.

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all.

**Methods**

- `bool Equals(MotionToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static MotionToken Define(Motion light, Motion dark, Motion highContrast)`: Defines an application motion token with a value for each variant.
- `static MotionToken Define(Motion value)`: Defines an application motion token with one value in every variant. Call it once per token and keep the result.

**Operators**

- `static bool operator !=(MotionToken left, MotionToken right)`: Whether two tokens differ.
- `static bool operator ==(MotionToken left, MotionToken right)`: Whether two tokens are the same token.


## Shadow

`readonly struct Shadow : IEquatable<Shadow>`

One blurred shadow: an offset copy of a shape's outline in a translucent colour, as a theme's elevations describe it. The scene primitive that draws it is a different type, `Graphics.ShadowPrimitive`.

**Constructors**

- `Shadow(float OffsetY, float Blur, Color Color)`: Creates a shadow.

**Properties**

- `Color Color { get; init; }`: The colour at the shadow's centre.
- `bool IsVisible { get; }`: Whether the shadow draws anything.
- `float Blur { get; init; }`: The blur radius, in logical pixels: three standard deviations of the Gaussian, as composition's `DropShadow.BlurRadius`.
- `float OffsetY { get; init; }`: How far down the shadow is moved, in logical pixels.

**Methods**

- `bool Equals(Shadow other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Shadow left, Shadow right)`: Whether two shadows differ.
- `static bool operator ==(Shadow left, Shadow right)`: Whether two shadows are equal.


## Stroke

`readonly struct Stroke : IEquatable<Stroke>`

A border brush: one colour on every side except one edge, which has its own. Fluent's elevation borders are vertical gradients a few pixels tall; with a one-pixel border they reduce to this.

**Constructors**

- `Stroke(Color Main, Color EdgeColor, StrokeEdge Edge)`: Creates a stroke.
- `Stroke(Color color)`: A one-colour stroke.

**Properties**

- `Color EdgeColor { get; init; }`: The colour of the edge.
- `Color Main { get; init; }`: The colour of every side but the edge.
- `StrokeEdge Edge { get; init; }`: Which side is the edge.
- `bool HasEdge { get; }`: Whether the edge is drawn differently from the other sides.

**Methods**

- `bool Equals(Stroke other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Stroke left, Stroke right)`: Whether two strokes differ.
- `static bool operator ==(Stroke left, Stroke right)`: Whether two strokes are equal.


## StrokeDefinition

`readonly struct StrokeDefinition : IEquatable<StrokeDefinition>`

What a border brush token is in one variant: `StrokeToken.Define`.

**Constructors**

- `StrokeDefinition(ColorToken Main, ColorToken EdgeColor = default, StrokeEdge Edge = StrokeEdge.None)`: Creates a definition.

**Properties**

- `ColorToken EdgeColor { get; }`: The colour of the edge.
- `ColorToken Main { get; }`: The colour of every side but the edge.
- `StrokeEdge Edge { get; }`: Which side is the edge.

**Methods**

- `bool Equals(StrokeDefinition other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(StrokeDefinition left, StrokeDefinition right)`: Whether two definitions differ.
- `static bool operator ==(StrokeDefinition left, StrokeDefinition right)`: Whether two definitions are equal.


## StrokeEdge

`enum StrokeEdge : byte`

Which edge of a `Theming.Stroke` is drawn in its edge colour.

**Fields**

- `Bottom = 2`: The bottom edge.
- `None = 0`: No edge: the stroke is one colour.
- `Top = 1`: The top edge.


## StrokeToken

`readonly struct StrokeToken : IEquatable<StrokeToken>`

A border brush that each theme defines: a main colour with one edge drawn in another, which is how the Fluent elevation borders are drawn (see `FluentStrokes`).

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all.

**Methods**

- `bool Equals(StrokeToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static StrokeToken Define(StrokeDefinition light, StrokeDefinition dark, StrokeDefinition highContrast)`: Defines a border brush token from colour tokens, one definition per variant, so that it follows the theme's colours: `StrokeToken.Define(new(stroke, strokeSecondary, StrokeEdge.Bottom), new(stroke, strokeSecondary, StrokeEdge.Top), new(windowText))`.

**Operators**

- `static bool operator !=(StrokeToken left, StrokeToken right)`: Whether two tokens differ.
- `static bool operator ==(StrokeToken left, StrokeToken right)`: Whether two tokens are the same token.


## TextStyle

`readonly struct TextStyle : IEquatable<TextStyle>`

An entry of a type ramp: a font, a size and a line height, and optionally the letter spacing, OpenType features, variable axes and optical sizing the entry is set with.

**Constructors**

- `TextStyle(FontFamily? Family, float Size, float LineHeight = float.NaN, int Weight = 400, bool Italic = false, float LetterSpacing = 0f, FontFeatures? Features = null, FontVariations? Variations = null, OpticalSizing? OpticalSizing = null)`: Creates a text style.

**Properties**

- `FontFamily? Family { get; init; }`: The family list; `null` for the platform's interface font.
- `FontFeatures? Features { get; init; }`: OpenType feature settings the style adds, or `null` for none.
- `FontVariations? Variations { get; init; }`: Variable font axis settings the style adds, or `null` for none.
- `OpticalSizing? OpticalSizing { get; init; }`: Whether a variable font's optical size follows the size, or `null` to leave it to the text (where nothing sets it, it follows). A ramp whose families name fixed optical sizes sets `OpticalSizing.None`.
- `bool Italic { get; init; }`: Whether the style is italic.
- `float LetterSpacing { get; init; }`: The space added after each character, in ems (fractions of the font size); zero for none.
- `float LineHeight { get; init; }`: The height of a line, in logical pixels; `Single.NaN` for the font's own.
- `float Size { get; init; }`: The font size, in logical pixels.
- `int Weight { get; init; }`: The weight, 100 to 900; 400 is regular.

**Methods**

- `bool Equals(TextStyle other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextStyle left, TextStyle right)`: Whether two styles differ.
- `static bool operator ==(TextStyle left, TextStyle right)`: Whether two styles are equal.


## TextStyleToken

`readonly struct TextStyleToken : IEquatable<TextStyleToken>`

An entry of the type ramp that each theme defines, such as `FluentTextStyles.Body`.

**Properties**

- `bool IsDefined { get; }`: Whether this is a token at all.

**Methods**

- `bool Equals(TextStyleToken other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static TextStyleToken Define(TextStyle light, TextStyle dark, TextStyle highContrast)`: Defines an application text style token with a value for each variant. A theme switch between variants whose values differ lays the window out again.
- `static TextStyleToken Define(TextStyle value)`: Defines an application text style token with one value in every variant. Call it once per token and keep the result.

**Operators**

- `static bool operator !=(TextStyleToken left, TextStyleToken right)`: Whether two tokens differ.
- `static bool operator ==(TextStyleToken left, TextStyleToken right)`: Whether two tokens are the same token.


## Theme

`sealed class Theme`

One set of token values: colours, border brushes, lengths, the type ramp, motion and elevation. Nodes refer to tokens, never to a theme's values, and resolve them when they paint (or, for text metrics, when they are laid out), so changing the theme of a window or a subtree repaints it without rebuilding anything; it lays out again only if a length or the type ramp differs.

**Constructors**

None that is public or protected.

**Properties**

- `AccentPalette AccentPalette { get; }`: The accent shades the accent tokens take (see `Theming.AccentPalette`).
- `Color Accent { get; }`: The accent colour: `Theme.AccentPalette`'s base shade.
- `HighContrastColors HighContrastColors { get; }`: The system colours a high-contrast theme takes.
- `ThemeVariant Variant { get; }`: Which variant this theme is.
- `bool IsDark { get; }`: Whether this is a dark theme (high contrast counts as dark when its window colour is).
- `static Theme Dark { get; }`: The dark theme with Windows' default accent.
- `static Theme HighContrast { get; }`: The high-contrast theme with Windows 11's default high-contrast colours.
- `static Theme Light { get; }`: The light theme with Windows' default accent.

**Methods**

- `Color Get(ColorToken token)`: Resolves a colour token; transparent for `default(ColorToken)`.
- `Elevation Get(ElevationToken token)`: Resolves an elevation token.
- `Motion Get(MotionToken token)`: Resolves a motion token.
- `Stroke Get(StrokeToken token)`: Resolves a stroke token.
- `T Get<T>(ThemeToken<T> token)`: Resolves an application token of any type.
- `TextStyle Get(TextStyleToken token)`: Resolves a text style token.
- `Theme With(Action<ThemeBuilder> change)`: Returns a theme with some tokens changed. Changes to global colours carry through to the tokens that alias them.
- `Theme WithAccent(AccentPalette palette)`: Returns this theme with another accent palette, such as the system's (`SystemAppearance.AccentPalette`), keeping every change made with `Theme.With`. The last result is kept, so asking again for the same palette costs nothing.
- `Theme WithAccent(Color accent)`: Returns this theme with a different accent colour, whose shades are derived from it (`AccentPalette.Derive`), keeping every change made with `Theme.With`. The same accent returns this theme.
- `Theme WithHighContrastColors(HighContrastColors colors)`: Returns this high-contrast theme with other system colours.
- `Theme WithVariant(ThemeVariant variant)`: Returns this theme in another variant, keeping its accent and every change made with `Theme.With`: what a subtree forced to dark or light gets. The result is cached.
- `float Get(MetricToken token)`: Resolves a metric token; zero for `default(MetricToken)`.
- `static Theme Create(ThemeVariant variant, Color? accent = null, HighContrastColors? highContrast = null)`: A theme of a variant, an accent colour and, for high contrast, a set of system colours.


## ThemeBuilder

`sealed class ThemeBuilder`

Collects token changes for `Theme.With`.

**Constructors**

None that is public or protected.

**Methods**

- `ThemeBuilder Set(ColorToken token, Color value)`: Sets a colour token.
- `ThemeBuilder Set(ColorToken token, ColorToken follows)`: Makes a colour token follow another in this theme, whichever of them was defined first: its value is the other's, with the accent and every change the theme makes to it. How a design gives the core's tokens its own: `theme.Set(ThemeColors.HoverFill, MyColors.HoverFill)`.
- `ThemeBuilder Set(ElevationToken token, Elevation value)`: Sets an elevation token.
- `ThemeBuilder Set(MetricToken token, float value)`: Sets a metric token.
- `ThemeBuilder Set(MotionToken token, Motion value)`: Sets a motion token.
- `ThemeBuilder Set(StrokeToken token, Stroke value)`: Sets a border brush token.
- `ThemeBuilder Set(TextStyleToken token, TextStyle value)`: Sets a text style token.
- `ThemeBuilder Set<T>(ThemeToken<T> token, T value)`: Sets an application token of any type.


## ThemeColors

`static class ThemeColors`

The colours the core draws with itself: text and icons that set no colour, the window behind its content, the focus visual and selected text. A design system's theme sets them; by default they are Fluent's.

**Fields**

- `static readonly ColorToken Accent`: The accent's fill, such as a focused field's border or a selection mark: a shade of the accent colour, Highlight in high contrast.
- `static readonly ColorToken AccentDisabled`: The accent's fill when disabled: `#37000000` light, `#28FFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken Caution`: What warns: amber, WindowText in high contrast.
- `static readonly ColorToken Critical`: What reports an error, such as a field's validation: red, WindowText in high contrast.
- `static readonly ColorToken Divider`: A line between groups, such as a menu separator: black at 12% light, white at 12% dark, WindowText in high contrast.
- `static readonly ColorToken FocusInner`: The inner band of the focus visual: `#B3FFFFFF` light, `#B3000000` dark, Window in high contrast.
- `static readonly ColorToken FocusOuter`: The outer band of the focus visual (`Style.FocusVisual()`): `#E4000000` light, white dark, WindowText in high contrast.
- `static readonly ColorToken Foreground`: Text and icons that set no colour: `#E4000000` light, white dark, WindowText in high contrast.
- `static readonly ColorToken ForegroundDisabled`: Text of a disabled control: `#5C000000` light, `#5DFFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken ForegroundSecondary`: Text of less importance, such as a text field's placeholder: `#9E000000` light, `#C5FFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken HoverFill`: The fill of an item under the pointer, such as a menu item: black at 6% light, white at 8% dark, Highlight in high contrast.
- `static readonly ColorToken HoverForeground`: Text on `ThemeColors.HoverFill` and `ThemeColors.PressedFill`: `ThemeColors.Foreground`, HighlightText in high contrast.
- `static readonly ColorToken Link`: A link in text (`UI.Hyperlink`): a shade of the accent colour, WindowText in high contrast.
- `static readonly ColorToken LinkDisabled`: A disabled link: `#5C000000` light, `#5DFFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken LinkPointerOver`: A link under the pointer.
- `static readonly ColorToken LinkPressed`: A link while pressed.
- `static readonly ColorToken OnAccent`: Text and glyphs on `ThemeColors.Accent`: white light, black dark, HighlightText in high contrast.
- `static readonly ColorToken OnAccentDisabled`: Text and glyphs on `ThemeColors.AccentDisabled`: white light, `#87FFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken PressedFill`: The fill of an item while pressed or open: black at 10% light, white at 5% dark, Highlight in high contrast.
- `static readonly ColorToken SelectionBackground`: The background of selected text: the accent colour, Window in high contrast.
- `static readonly ColorToken SelectionForeground`: Selected text: white, WindowText in high contrast.
- `static readonly ColorToken StrongBorder`: A line that must stand out, such as a column's resize line: `#72000000` light, `#8BFFFFFF` dark, Highlight in high contrast.
- `static readonly ColorToken StrongFill`: A fill that must stand out on any background, such as a scroll bar's thumb: `#72000000` light, `#8BFFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken StrongFillDisabled`: `ThemeColors.StrongFill` of a disabled part: `#51000000` light, `#3FFFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken Success`: What reports success: green, WindowText in high contrast.
- `static readonly ColorToken Surface`: The fill of a popup's surface (a flyout, a menu, a tooltip): white light, `#2B2B2B` dark, Window in high contrast.
- `static readonly ColorToken SurfaceBorder`: The border of a popup's surface: black at 12% light, white at 20% dark, WindowText in high contrast.
- `static readonly ColorToken WindowBackground`: The window behind its content where `Window.Background` sets none and no backdrop shows: `#F3F3F3` light, `#202020` dark, Window in high contrast.


## ThemeElevation

`static class ThemeElevation`

The shadows the core casts itself. By default they follow the shadow recipe of `Elevation.ForDepth`.

**Fields**

- `static readonly ElevationToken Popup`: A popup (a flyout, a menu, a tooltip): depth 16, none in high contrast.


## ThemeMetrics

`static class ThemeMetrics`

The lengths the core draws with itself: those of the focus visual. By default they are Fluent's.

**Fields**

- `static readonly MetricToken CornerRadius`: The corner radius of controls and the parts the core draws, such as a table's rows, 4.
- `static readonly MetricToken FocusInnerThickness`: The width of the focus visual's inner band, 1.
- `static readonly MetricToken FocusMargin`: How far outside a node its focus visual starts, 3.
- `static readonly MetricToken FocusOuterThickness`: The width of the focus visual's outer band, 2.


## ThemeMode

`enum ThemeMode : byte`

Which variant the application's windows use.

**Fields**

- `Dark = 2`: Always `AppTheme.Dark`.
- `HighContrast = 3`: Always `AppTheme.HighContrast`.
- `Light = 1`: Always `AppTheme.Light`.
- `System = 0`: Follow the system: high contrast when it is on, else dark or light as the system is. The default.


## ThemeMotion

`static class ThemeMotion`

The motion the core uses itself: how a node enters and exits when `.Enter` and `.Exit` name none. By default it is Fluent's.

**Fields**

- `static readonly MotionToken Enter`: Entering, 250 ms, fast out slow in.
- `static readonly MotionToken Exit`: Exiting, 167 ms, fast out slow in.
- `static readonly MotionToken StateChange`: A colour or opacity changing with a state, such as a row's fill under the pointer: 83 ms, linear.


## ThemeTextStyles

`static class ThemeTextStyles`

The text styles that need no design system: that of text that sets none (by default Fluent's, Segoe UI Variable at 14 where the system has it), small text, and code.

**Fields**

- `static readonly TextStyleToken Code`: Code, and text set in columns, as an editor or a terminal shows it: the system's monospaced family (`FontFamily.Monospace`), 14 on a 20 line, regular.
- `static readonly TextStyleToken Default`: Text without a style: 14 at the font's own line height, regular, in Segoe UI Variable where the system has it and the interface font elsewhere.
- `static readonly TextStyleToken Small`: Small text, such as a column's sort priority: 12 on a 16 line.


## ThemeToken<T>

`sealed class ThemeToken<T>`

An application token of any type, resolved by `Theme.Get`: for values the other token kinds do not cover. Define each one once, in a static field.

**Constructors**

- `ThemeToken(T light, T dark, T highContrast)`: Defines a token with a value for each variant.
- `ThemeToken(T value)`: Defines a token with the same value in every variant.


## ThemeVariant

`enum ThemeVariant : byte`

Which of a theme's variants a theme is: what system setting it answers.

**Fields**

- `Dark = 1`: Light content on a dark background.
- `HighContrast = 2`: The system's high-contrast colours.
- `Light = 0`: Dark content on a light background.
