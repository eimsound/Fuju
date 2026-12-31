# Styling, themes, animation and controls

This file states how nodes get their look and motion (styles, state layers, inheritance, theme tokens, themes and the
system's appearance, opacity, shadows, animation) and how the built-in controls are made from nodes, styles and
behaviours: how to add one and where its design values must come from. It is part of the architecture document; the
principles, the coding rules and the map of where each part of the design is described are in
[`../architecture.md`](../architecture.md). How an application uses all this is in the guide:
[Styling and themes](../guide/styling.md), [Animation](../guide/animation.md) and
[Controls](../guide/controls/README.md). Nodes, behaviours and enter and exit are in [`ui-model.md`](ui-model.md);
retained paint, layers and the shadow primitive in [`graphics.md`](graphics.md); what each platform reports about its
appearance in [`platforms.md`](platforms.md) ("The system appearance and its settings").

## Styling, themes and animation

The default look is Fluent Design 2 (WinUI 3, Windows 11) on every platform, in light, dark and high contrast. Every
measurement, colour and motion of it comes from the published sources recorded in `src/Fuju.Fluent/Theming/FluentTokens.md`;
a value added later must come from those sources too, and the file must say from where (see "Design values and their
sources" below, and FUJU0400, which enforces it for durations, easings and colours in the framework's own assemblies).

### Styles

- **Storage.** A node's visual properties live in a `NodeStyle` (`src/Fuju/Styling/NodeStyle.cs`), allocated by the
  first visual modifier in `NodeExtras.Style`; a node without styling carries one null field. `NodeStyle.Local` is a
  `Style` holding what the node's own modifiers set. Text nodes keep their own colour and font in the node
  (`TextNode.SetColor`).
- **`Style`** (`src/Fuju/Styling/Style.cs`) is a set of property values, each a fixed value or a theme token, with
  optional state layers and transitions. Properties are flags of `StyleProperties` (`src/Fuju/Styling/StyleValues.cs`):
  paint properties in the low 16 bits (`StyleProperties.Paint` = `0xFFFF`: background, border colour and widths, corner
  radii, foreground, opacity, translation, scale, ring, shadow, background sizing), inherited text properties above
  (`StyleProperties.Text`: family, size, weight, italic, line height, text style, language).
- **Shared styles.** `.Style(shared)` (`Modifiers.Style.cs`) merges the style's properties into the node's own as if
  their modifiers were written there (later modifiers win), applies its padding and cursor to the node once, and shares
  its state layers and transitions instead of copying them. A style is frozen the first time a node uses it
  (`Style.Freeze`); changing a frozen style throws `InvalidOperationException`. Adding a layer to a node whose layer is
  shared merges into a frozen copy (`Modifiers.Combine`; `ResolutionTests.AddingToASharedLayerCopiesItInsteadOfChangingIt`).
  The built-in families build their styles on first read of a static property (`s_standard ??= Build(...)` in
  `ButtonStyles.cs`), so an application that never shows a control never builds its style.
- **Styles picked by a function.** `.Style(() => on ? A : B)` (`Controls/Modifiers.Behaviours.cs`) sets the node's
  *variant* style (`NodeStyle.Variant`), replaced as a whole when the function picks another: how a checkbox's look
  follows its value. It lies under the node's own properties and layers, which win where both set something. It may set
  everything a shared style sets: paint properties, layers and transitions, and also padding, text properties and the
  cursor, which lie under the node's own as paint does and change at once when the pick changes (padding and text lay
  the node out again). A paint property that changes with the swap animates if either style declares a transition for
  it.
- **State layers.** `.Hover`, `.Pressed` (pointer or `Space`/`Enter` held), `.Focused` (focus while the window has
  keyboard focus), `.FocusVisible` (keyboard focus), `.DragOver` (a drag the node accepts as `.DropTarget` is over it,
  `Modifiers.DragDrop.cs`) and `.Disabled` list the paint properties to override while the state holds. They apply per
  property in that order over the base, later ones winning, so drag-over wins over everything but disabled. While the
  node or an ancestor is disabled only the base and `.Disabled` apply. Within each state the variant's layer applies
  first and the node's own after it (`NodeStyle.Resolve`). Layers may set only paint properties: `Style.CheckPaintOnly`
  throws for text properties, padding, the cursor or nested layers. Tests: `tests/Fuju.Tests/Styling/ResolutionTests.cs`.
- **A part shows its control's state.** `.InteractionStateFrom(control)` makes a part's state layers follow another
  node's hover, press, focus and drag-over (`Interaction.StateSource`, read in `NodeStyle.StateOf`); disabled still
  comes from the part and its ancestors. The source keeps a list of followers, and a change of its state repaints them.
- **Resolution** happens when a property, a layer, the state flags or the theme change, never per frame: `Prepare`
  keeps the result (`NodeStyle.Target`) and resolves again only when one of those inputs differs. Tokens resolve
  against the theme in effect at the node. `NodeStyle.Resolutions` counts it
  (`ResolutionTests.ResolutionHappensOnlyWhenAnInputChangesNeverPerFrame`).
- **Inheritance.** The foreground colour flows down at paint time through the window's `PaintEnvironment`
  (`StylePainter.cs`); text that sets none uses `ThemeColors.Foreground` (Fluent's `TextFillColorPrimary`). The text
  properties are resolved at layout by walking the ancestors, the nearest level that sets each property winning and a
  level's text style token filling what that level does not set (`src/Fuju/Styling/TextInheritance.cs`); the language
  is the nearest one set, else the window's (`Node.LanguageAt`). Changing a text property lays out the
  text that inherits it (`Node.InvalidateInheritedText`); changing the foreground only repaints. Tests:
  `InheritanceTests.cs`.
- **Direction.** Padding and border widths are `Insets` (start and end). Corner radii can be physical (`CornerRadii`)
  or start/end (`RelativeCornerRadii`, `src/Fuju/Layout/RelativeCornerRadii.cs`, with `Start(r)` and `End(r)` for
  segmented shapes); start/end radii are resolved when the node paints, from its direction, for the fill, border, inner
  fill, clip, shadow, focus ring and images (`ResolvedStyle.RadiiFor`). A transition between radii runs in
  the target's own terms, so a direction change mid-transition mirrors it. `Node.CornerRadii` reads the corners as they
  resolve in the node's direction. `.Translate` is physical and does not mirror.
  Tests: `RetainedStyleTests.Radii.cs`.
- **Opacity is a layer.** `.Opacity(x)` (`Node.GroupOpacity` reads and writes the same style value) below 1 draws the
  node, its shadow, decoration, content, children and ring into one offscreen layer composited at that opacity
  (`Node.PaintStyled`, `Node.PushLayer`); at 1 it draws directly; at 0 or below nothing is drawn, not even the layer.
  There is no per-primitive alpha. A layer costs an offscreen pass in every frame drawn while the opacity stays below 1, so many fading items cost as many
  passes. A frame that changes something else pays it too: a renderer draws every layer whole, whatever
  the frame's damage, and a change inside a layer is not patched in place (see "Patched frames" in
  [`graphics.md`](graphics.md)).
- **Elevation and shadows.** `.Elevation(FluentElevation.Flyout)` and `Style.Shadow(Elevation)` cast WinUI's shadows,
  drawn with the scene's shadow primitive (`StylePainter.PaintShadows`, `PaintContext.DrawShadow`). The recipe is
  `Elevation.ForDepth` (`src/Fuju/Theming/Values.cs`), after WinUI's `DropShadowRecipe.h` as `HWCompNodeWinRT.cpp`
  hands it to the composition shadow: `e = min(64, depth / 2)`, nothing below 2, one directional shadow up to 16 and an
  ambient one as well above, blur `e + 1` (ambient `e / 3 + 1`), opacity rounded down to a byte, deeper in dark themes,
  cast by a shape 1 px smaller than the node. A shadow is cut out under the node and takes no layout space. WinUI's
  blur is a composition `BlurRadius`, whose Gaussian has a standard deviation of a third of it; the scene's shadow
  primitive takes a CSS blur, twice the deviation, so the blur passed on is two thirds of WinUI's
  (`StylePainter.CssBlurOf`).
- **The focus ring.** `Style.FocusVisual()` draws Fluent's two-band focus visual outside the bounds, following the
  corner radii, with the theme's widths and margin; `FocusVisual(horizontal, vertical)` takes a control's own
  `FocusVisualMargin` per axis (`RingValue`, `StylePainter.PaintRing`). `Style.Ring` draws a one-colour ring.
- **Border styles.** `BorderStyle` (whole, `Dashed`, `Dotted`, or a `DashPattern` with a cap) is a paint property with a
  value or a `ThemeToken<BorderStyle>`, and changes at once. A border that is not whole is drawn by
  `PaintContext.DrawBorder`: `BorderDasher` cuts the quad's border shape (snapped widths, corner radii, corners that
  narrow towards a side without a width) into one contour per dash, drawn as one path, so every renderer and paint sink
  draws it as it draws any path. The keywords fit a whole number of dashes between the middles of a side's corners; a
  pattern runs on round them in its own lengths.
- **Background inside the border.** `Style.BackgroundInsideBorder()` is WinUI's `BackgroundSizing = InnerBorderEdge`:
  the fill stops at the border, which then shows what is behind the node (`StylePainter.PaintDecoration`). A
  `StrokeToken` can give one edge (top or bottom) its own colour, as Fluent's elevation borders do.
- **Transforms.** `.Translate`, `.Scale` (one or two axes), `.Rotate`, `.Transform` (a matrix) and `.TransformOrigin`
  take no part in layout; the node is drawn and hit through them. The node's subtree is painted at the transform's
  target (the value a running transition ends at) and shown at its current value: while it animates, the renderer draws
  what the subtree painted through a transform of the scene's, and the subtree replays instead of painting and
  rasterising again. A translation with one scale is painted in place; any other map is painted upright and drawn
  through it (see [Transforms](transforms.md)).
- **Retained paint.** A style change, a state layer, a transition frame, enter and exit and a theme override mark only
  their own node (`NodeStyle.Touch`); a styled node compares what it passes to its subtree (theme, foreground, disabled,
  painted scale) with what it passed last time and repaints the whole subtree when it differs
  (`NodeStyle.TakePaintChange`); followers repaint when their source's state changes; a picked style repaints its node.
  The full list of what stops a replay is at the top of `src/Fuju/Nodes/Node.Graphics.cs` and in
  [`graphics.md`](graphics.md). `tests/Fuju.Tests/Styling/RetainedStyleTests.cs` and its partial files compare the
  frames of a container's hover fade that recolours the text inside it, an opacity animation, fractional and
  whole-pixel translations, a scale transition, and start/end radii across a change of direction and in a transition,
  with a full repaint at the same timestamp (`TestWindow.FrameAtSameTime`), and check how many nodes painted and
  replayed.

**Adding a style property** (`src/Fuju/Styling/StyleValues.cs`): a `StyleProperties` bit (paint below `0x10000`, text
above), the value and its setter in `Style`, a branch in `Style.MergeFrom`, a field in `ResolvedStyle` and a branch in
`NodeStyle.Apply`, the modifier in `Modifiers.Style.cs` (a `[Modifier]` fixed-value form). To animate it, a transition
track: `NodeStyle.TrackCount` (14: the border and ring colours take two tracks each and the shadow three; background
sizing has none and changes at once), `PropertyOf`, `Read` and `Write`, and an `AnimationConverter` of at most four
floats if its type is new. A text property must call `InvalidateInheritedText` and be handled in `TextInheritance`.
It must invalidate exactly its node's paint and come with a replay test in `RetainedStyleTests`.

### Themes and tokens

- **Tokens, not values.** Colours, strokes, metrics, text styles, motions and elevations can be given as tokens. A
  node keeps the token and resolves it against the theme in effect when it paints (text metrics: when it is laid out).
  The token types are plain structs holding an integer id that indexes an array in `Theme`
  (`src/Fuju/Theming/Tokens.cs`, `Theme.cs`); reading one is an array access and nothing is looked up by string.
- **Every token is defined.** There are no built-in tables: the core's tokens and a design system's are defined alike,
  in static fields, through the public `Define` methods, and each carries its value in every variant (`CustomTokens`).
  A token's id is the order it was defined in, from 1. A theme sizes its arrays to the tokens defined when it is
  created. The first time it is asked for a colour, stroke or elevation token defined later, it rebuilds that array to
  take in every token of the kind defined since, so the lookup stays an array access whenever a class of tokens is
  first read; a metric, text style or motion token defined later resolves to its defined value for the theme's variant
  (`Theme.Get`).
- **The core's tokens** are what the core draws itself (`src/Fuju/Theming/ThemeTokens.cs`), named for their use:
  `ThemeColors` (text: `Foreground`, `ForegroundSecondary`, `ForegroundDisabled`; `WindowBackground`; the focus visual's
  `FocusOuter` and `FocusInner`; selected text; links; a popup's `Surface` and `SurfaceBorder`; `HoverFill`,
  `PressedFill` and the `HoverForeground` on them; `Divider`, `StrongBorder`, `StrongFill`, `StrongFillDisabled`; `Accent`, `AccentDisabled`, `OnAccent`,
  `OnAccentDisabled`; `Critical`, `Caution`, `Success`), `ThemeMetrics` (`CornerRadius` and the focus visual's metrics),
  `ThemeTextStyles` (`Default`, `Small`, `Code`), `ThemeMotion` (`Enter`, `Exit`, `StateChange`) and `ThemeElevation.Popup`. The
  scroll bar's own tokens (`ScrollBarColors`) are WinUI's values as fixed colours in light and dark (one follows
  `ThemeColors.Foreground`), with a system colour each in high contrast. The core's drawn parts (menus, flyouts,
  tooltips, text fields, list views, tables, trees, grid views, split panels, links) take their colours from these
  alone, so a design that sets them restyles all of them. A design sets a token to a colour or makes it follow one of
  its own (`ThemeBuilder.Set(token, follows)`): a theme resolves each colour once, after the token it follows, whichever
  was defined first.
- **The Fluent tokens** (`FluentColors`, `FluentStrokes`, `FluentMetrics`, `FluentTextStyles`, `FluentMotion`,
  `FluentElevation`; `src/Fuju.Fluent/Theming/Fluent.cs`, `FluentColors.cs`) are defined the same way, with WinUI's
  values: a fixed colour per variant as WinUI writes it with the system colour it takes in high contrast, an accent
  shade (`ColorToken.DefineAccent`), or for a control token an alias of a global one. Where Fluent names what the core
  draws (the primary, secondary and disabled text fills, the accent text fills the links use,
  `SolidBackgroundFillColorBase`, the focus strokes, the selected-text colours, `ControlCornerRadius`, the focus
  visual's metrics, the default text style, `ControlFaster`) the Fluent token is the core's token itself, so setting
  either sets both.
- **Application tokens** (`ColorToken`'s remarks are the recipe, with a full example):
  - `ColorToken.Define(light, dark, highContrast?)`: fixed colours; high contrast defaults to the dark value.
  - `ColorToken.Define(light, dark, HighContrastRole)`: fixed colours in light and dark, one of the user's system
    colours in high contrast.
  - `ColorToken.DefineAlias(token)`: follows another token in every variant; `DefineAlias(token, role)` and
    `DefineAlias(light, dark, role)` follow tokens in light and dark and take a system colour in high contrast.
  - `HighContrastRole` (`Window`, `WindowText`, `ButtonFace`, `ButtonText`, `Highlight`, `HighlightText`, `GrayText`,
    `Hotlight`, `Transparent`; 1 to 9, no zero) names the pairs WinUI's high-contrast resources use. An undefined token
    or a role outside 1 to 9 throws.
  - `MetricToken.Define`, `TextStyleToken.Define` and `MotionToken.Define` take one value for every variant or one per
    variant; `StrokeToken.Define` and `ElevationToken.Define` take one per variant. `new ThemeToken<T>(light, dark,
    highContrast)` (or `new ThemeToken<T>(value)`) is a class for any other type, resolved through an `object` slot
    with `theme.Get(token)`.
  - Every call defines a new token, so each is defined once, in a static field. Ids follow the order of definition
    (`CustomTokens`, a static table on the UI thread). A theme created before a token was defined still resolves it
    with the values it was defined with (`Theme.Get`). An alias may only follow a token defined before it: one not yet
    defined has no id, and `DefineAlias` throws. A theme resolves each colour once, after the token it follows
    (`Theme.BuildColors`). An alias follows the accent and every override a theme makes to the token it follows
    (`ControlFamilyTests.AliasesFollowTheAccentAndThemeChangesOfTheirToken` in `tests/Fuju.Testing.Tests`).
  - A token class nothing references is never initialised and is left out of a Native AOT binary. That the public
    route is enough for a family's tokens is shown by a family's tokens compiled outside the core, in a project that
    does not see the core's internals (`tests/Fuju.Testing.Tests/ControlFamilyTests.cs`); that it is enough for whole
    controls, by `Fuju.Fluent` (below).
- **Designs.** A `Design` (`src/Fuju/Theming/Design.cs`) is a design system as the core sees it: the values it gives the
  core's tokens (`SetTokens`, per variant) and the presenters of what the core draws itself
  (`src/Fuju/Controls/Presenters.cs`): `PopupPresenter` (a flyout's, a menu's and a tooltip's surface, the target gap,
  the room for the shadow, each popup's material, the entrance and exit), `MenuPresenter` (a menu's surface, headers,
  items and separators, where a submenu opens, a menu bar's items, the edit bar a finger opens on text) and
  `TextFieldPresenter` (a text field's frame, header, description, validation message and inner buttons; a
  `TextEditorNode` keeps the presenter of the design it was made under, `TextEditorNode.Look`), and `ListPresenter`
  (`src/Fuju/Controls/ListPresenter.cs`: the rows of list views and trees, which a list can also be given itself), and `ScrollBarPresenter`
  (`src/Fuju/Layout/ScrollBarPresenter.cs`: a scroll bar's sizes, timing, track, arrows and thumb; a bar keeps the presenter
  of the design it was made under). The core keeps the
  behaviour: placement, dismissal, focus, the keyboard and type-ahead, submenu timing, the system's own menus and
  accessibility; the design only builds nodes and styles. `AppTheme.Design` is the application's; every theme starts
  from its token values for the theme's variant (`Theme._effective`: the design's values with the application's changes
  over them), and changing it forgets the built-in themes and repaints. `Design.Plain` is the core's own look, from the
  core tokens' own values; Fluent is `FluentDesign`, which makes the core's tokens follow Fluent's, with
  `FluentPopupPresenter`, `FluentMenuPresenter`, `FluentTextFieldPresenter` and a progress ring as its loading
  indicator. `DesignTests` in `tests/Fuju.Testing.Tests` is a design written with the public API only.
- **Themes.** `Theme.Light`, `Theme.Dark` and `Theme.HighContrast`, and `Theme.Create(variant, accent,
  highContrastColours)`. A theme is immutable: `With(b => b.Set(token, value))`, `WithAccent(colour)`,
  `WithAccent(AccentPalette)`, `WithVariant` and `WithHighContrastColors` return new ones and carry the others'
  choices. Creating a theme computes the value of every token defined so far once; it is not done per frame.
- **`AppTheme`** (`src/Fuju/Theming/AppTheme.cs`) holds the application-wide settings, all on the UI thread: `Mode`
  (`ThemeMode.System`, `Light`, `Dark`, `HighContrast`), the three themes, `Accent`, `ReducesMotion`,
  `ReducesTransparency` and `ScrollBars` (each null to follow the system). A subtree overrides the theme with
  `.Theme(theme)`, `.Theme(ThemeVariant.Dark)` (keeping the inherited accent and overrides) or `.Theme(t => ...)`,
  which runs again only when the inherited theme changes. A popup takes its owner's theme, reduced-motion and
  reduced-transparency settings (`WindowHost.Popups.cs`).
- **A theme switch only repaints.** Nodes hold no subscriptions; each window subscribes once to `AppTheme.Changed`
  (`WindowHost.UpdateTheme`), lays text out again only if the type ramp or a length differs (`Theme.HasSameMetrics`),
  and repaints. By default (`AppTheme.Transition`, 250 ms `FastOutSlowIn`), light, dark and accent changes cross-fade
  via ping-pong blend buffers without rebuilding or laying out; setting `AppTheme.Transition` to `default` (zero
  duration), high contrast, or reduced motion changes at once. The window's clear colour is `Window.Background`, else
  what a non-solid backdrop asks for (transparent where it is transparent or the system shows its whole material, the
  theme's tint over a bare blur), else the paint theme's `ThemeColors.WindowBackground`
  (Fluent's `SolidBackgroundFillColorBase`; `WindowHost.ClearColor`). Tests:
  `ThemeTests.SwitchingThemeRepaintsWithoutRebuildingOrLayingOut`,
  `VariantTokenTests.ASwitchBetweenVariantsWhoseMetricsDifferLaysOutAgain`, `ThemeTransitionTests`,
  `TransitionTests.AThemeSwitchFollowsAppThemeTransitionInsteadOfNodeTransition`.
- **The system appearance.** Each platform's `IPlatform.Appearance` (a `SystemAppearance`) is read once per platform
  and followed through `ObserveAppearance` (`AppearanceMonitor` in `AppTheme.cs`); a report equal to the last is
  ignored. `AppTheme.Resolve` turns it into a window's theme: in `System` mode high contrast if it is on, else dark or
  light; in high contrast the system's colours when it reports them and the application has not replaced the
  high-contrast theme (otherwise `HighContrastColors.Default`, Windows 11's "Aquatic"); and the accent by this
  precedence: `AppTheme.Accent`, then the system's whole palette (`SystemAppearance.AccentPalette`, which only Windows
  reports), then the shades derived from the system's single colour (`AccentPalette.Derive`, in OKLCh,
  `AccentShades.cs`), then the theme's own (`AccentPalette.Default`, WinUI's hard-coded shades of `#0078D4`). Reduced
  motion is `AppTheme.ReducesMotion ?? appearance.ReducesMotion`, given to the window's clock. Reduced
  transparency is `AppTheme.ReducesTransparency ?? appearance.ReducesTransparency`, exposed on
  `WindowHost.ReducesTransparency`, `PaintContext.ReducesTransparency` and `CanvasContext.ReducesTransparency`, and
  toggling it invalidates retained paint. What each platform (macOS, Windows, Linux, iOS, Android and the web) reads for
  each member is tabled in [`platforms.md`](platforms.md). Tests:
  `ThemeTests.TheWindowFollowsTheSystemAppearanceAndItsChanges`,
  `ThemeTests.ReducesTransparencyFollowsAppearanceOverridesAndInvalidatesRetainedPaint`,
  `AccentPaletteTests.OneColourIsDerivedAndTheApplicationsAccentWins` (a single colour derived, the system's palette
  used as it is, the application's accent over both). The derivation's distance from Windows' own palettes is recorded
  in `FluentTokens.md` ("Accent").
- **Adding a `SystemAppearance` member**: a partial file of its own (`src/Fuju/Platform/SystemAppearance.*.cs`) with the
  member and an equality hook called from `SystemAppearance.Equals`. An enum member takes no part in the hash code,
  because hashing or boxing an enum keeps `Enum`'s formatting in the binary (`SystemAppearance.ScrollBars.cs`).
- **The scroll-bar setting.** `SystemAppearance.ScrollBars` (`ScrollBarMode`: `AutoHide`, `AlwaysShown`, `AlwaysBeside`;
  `src/Fuju/Layout/ScrollBarMode.cs` says what each platform reports), overridden by `AppTheme.ScrollBars`, is
  window-wide (`WindowHost.ScrollBars`; a popup uses its owner's). A bar that never hides is shown expanded at once and
  does not contract (`ScrollBar.ApplyMode`). In `AlwaysBeside` a bar the content needs takes its thickness and margins
  (12 + 2 × 1 = 14 logical pixels, `Scroller.BesideSpace`) from the viewport at the end edge (the left in right-to-left
  layout) and at the bottom, in `ScrollView`, `List`, `TableView` (its header stays aligned) and `TreeView`; a container
  sized by its content grows by the bar instead. A text area takes the vertical bar's space from its end side, narrowing
  its wrapped lines, and starts from the previous pass's decision. Deciding that in a container needs a second measure
  of the content, the one exception to the measure-once rule (`LayoutPass.AllowRemeasure`, at most three measures per
  pass; see [`layout-and-input.md`](layout-and-input.md)). A change of setting lays out every node with bars through
  `WindowHost.ScrollBarsChanged`, a static hook the first `ScrollBar` sets, so an application without scrolling carries
  none of that walk; the platform starts watching the setting only when a scroll bar first asks
  (`IPlatformScrollBarWatch`, implemented by `ApplePlatform` and `WindowsPlatform`). Tests:
  `tests/Fuju.Tests/Layout/ScrollBarModeTests.cs`.
- **Pay for use.** A class of tokens is initialised, and its tokens defined, only when something reads one of them; an
  application links only the tokens and styles it reaches; each control family's tokens are a static class of its own,
  linked only with that control; there is no registry of themes or controls.

### Animation

- **One clock per window** (`src/Fuju/Animation/AnimationClock.cs`, `WindowHost.Clock`), advanced at the start of each
  frame. Animations are computed from frame timestamps, not counted in frames. An animation starts at the first frame
  after it was started and shows its start value in that frame; it ends exactly on its target in the first frame at or
  after its end. The clock asks for frames only while something runs; an idle window requests none.
- **Waits** (a scroll bar hiding two seconds after scrolling, a repeat button's next repeat, the caret's blink)
  sleep in the window's `WindowDelays` (`src/Fuju/Hosting/WindowDelays.cs`, created on first use) and go back on the
  clock in the first frame at or after their moment; the window asks its platform for that frame with
  `IPlatformWindow.RequestFrameAfter`, which every platform implements with a one-shot timer (`MacWindow.Delay.cs`,
  `Win32Window.Delay.cs`, `LinuxWindow.cs`, `iOSWindow.Delay.cs`, `AndroidWindow.cs`, `WebWindow.cs`). Not timers on
  the thread pool: `TimeProvider` timers would bring the thread pool.
- **Transitions** (`.Transition(StyleProperties.Background, FluentMotion.ControlFaster)`, also with a `Motion`, a
  `Spring` or a `TimeSpan` for a linear change) animate a style property whenever its resolved value changes, including
  through a state layer or a picked style. They are advanced by the node's own tracks (`NodeStyle`, `Track.cs`) and
  re-run no binding; a frame repaints only the node. A later transition for the same property wins. A change in
  mid-flight starts from the current value. A transition declared inside a hover, pressed, focused, focus-visible,
  drag-over or disabled layer times only the changes into that state, as a XAML visual state's storyboard does, and wins
  there over the node's own (`NodeStyle.FindInto`; own layer before variant at each state).
- **`Animated<T>`** (`src/Fuju/Animation/Animated.cs`) is the explicit counterpart: tracked state whose `Value` a
  binding reads, so the binding runs once per frame while the value moves (the one exception to "animations run no
  application code"). A paint property then repaints; a layout property lays out
  its relayout boundary. Layout properties are animated this way, not by transitions. `AnimateTo` starts from the
  current value; a spring keeps its velocity when retargeted; `Play(Keyframes<T>)`, `Repeat(Keyframes<T>)` (cycles
  counted from the start, each after the first from the last keyframe; under reduced motion it ends on the last
  keyframe), `SnapTo` and `Stop`. Each start returns a `Task<bool>` (true if it reached its target) from a new `TaskCompletionSource`. An `Animated<T>` takes the
  clock of the window whose scope created it, or the one given; without either it jumps to its end.
  `Animated.Create` exists for `float`, `Color`, `Point`, `Size`, `Insets`, `Edges`, `CornerRadii` and
  `RelativeCornerRadii`.
- **Motion** is a duration and an easing (`Motion`, `Easing`: `Linear`, `FastOutSlowIn`, `SlowOutFastIn`,
  `PointToPoint`, `CubicBezier`; `src/Fuju/Animation/Easing.cs`), a spring (`Spring.cs`) or keyframes (`Keyframes<T>`,
  `Track.cs`). `Motion` stores ticks, not a `TimeSpan` field (see the constructs table in
  [`../architecture.md`](../architecture.md)). Colours interpolate in premultiplied sRGB, as the renderer blends
  (`AnimationConverters`, `AnimationConverter<T>`'s remarks). A new animatable type needs an
  `AnimationConverter<T>` of at most four floats and an `Animated.Create` overload.
- **Reduced motion** (`AnimationClock.ReducesMotion`, from the system or `AppTheme.ReducesMotion`): transitions,
  `Animated<T>`, springs, keyframes and enter and exit end at the next frame.
- **Enter and exit** (`.Enter`, `.Exit`, with `ThemeMotion.Enter`, 250 ms fast out slow in, and `ThemeMotion.Exit`,
  167 ms, by default) are described
  under "Nodes" in [`ui-model.md`](ui-model.md). `.EnterTiming(properties, motion, delay)` and `.ExitTiming` time some
  properties differently, with an optional delay, as a storyboard times its animations (popups slide over 367 ms while
  they fade in over 83 ms after 83 ms).
- **Allocation.** Animation and transition frames allocate nothing
  (`TransitionTests.OpacityAndInheritedForegroundFramesAllocateNothing`,
  `StateTransitionLayersTests.SharedStyleAndFollowersHonorStateLayerTransitionsAndAllocateNothing`). Starting an
  `Animated<T>` allocates its task.

## Controls

### How controls are built

There is no template mechanism. The controls are in two places:

- **The core** (`src/Fuju/Controls/`) has what every application needs whatever its design, as behaviour with a look
  the design supplies: menus and the menu bar (also the drawn fallback for the system's menus), flyouts, tooltips,
  text fields, links, images, scroll bars, list views, tables, trees, grid views, split panels and selection areas.
  Their factories are in `UI`; they draw with the core's tokens (`ThemeColors` and the others) and ask the design
  (`AppTheme.Design`) for what differs in structure: `PopupPresenter`, `MenuPresenter`, `TextFieldPresenter`, `ListPresenter`, `ScrollBarPresenter`, `Design.LoadingIndicator`.
- **`Fuju.Fluent`** (`src/Fuju.Fluent/`, namespace `Fuju.Fluent`) has the Fluent tokens, `FluentDesign` and its
  presenters, and the Fluent controls (buttons, checkbox, radio buttons, toggle switch, slider, progress bar and ring,
  combo box, number box, auto-suggest box, calendar view, date, time and colour pickers, tabs, navigation view, split
  view, selector bar, command bar and command bar flyout, breadcrumb bar, pips pager, pager control, info bar and badge,
  teaching tip, content dialog, toast, expander, settings card and settings expander, segmented control, split button,
  tag, person picture, title bar, semantic zoom, annotated scroll bar, separator). Their factories are in `FluentUI` and
  their modifiers in `FluentModifiers`, which an application reaches through the usings the package adds
  (`build/Fuju.Fluent.targets`). It is built on the core's public API alone, as a third party's design system would be
  (`InternalsAccessTests`): a node of its own (`Node`'s protected layout, paint, hit-test and semantics members,
  `LayoutPass`), frame animation (`IAnimator`, `Track`), per-window state and overlays (`WindowExtensionSlot<T>`,
  `WindowHost.ShowOverlay`), and the behaviours.

A control builds ordinary nodes once, applies the family's shared style with `.Style(...)` (and a picked style for a
value, `.Style(() => ...)`), adds behaviours, and links parts that show the whole control's state with
`.InteractionStateFrom(...)`. The checkbox is the shortest complete example (`src/Fuju.Fluent/Controls/CheckBox.cs`,
`CheckBoxStyles.cs`). The parts an application has are the same parts the framework uses; the guide's "Building your
own control" ([Styling and themes](../guide/styling.md)) builds one.

- **Behaviours** are public modifiers that carry interaction, keyboard handling and accessibility together:
  `.Clickable`, `.Checkable` (two- and three-state), `.Selectable(isSelected, select)`, `.Adjustable`, `.Repeating`,
  `.Draggable`, `.DragSource`, `.DropTarget`, `.TabStop`, `.OnContextRequested` (listed under "Nodes" in
  [`ui-model.md`](ui-model.md)). A node follows the pointer with one behaviour at a time: the last of `.Draggable`,
  `.Repeating` and `.DragSource` replaces the others (`Interaction.Tracker`).
- **Keys.** A control's own key handling goes in the node's behaviour slot (`NodeInput.AddBehaviorKeyDown`), which runs
  only after the application's `.OnKeyDown` handlers on that node left the key unhandled; the routing rule is in
  [`layout-and-input.md`](layout-and-input.md). The built-in controls use it (no control file of the core or of
  `Fuju.Fluent` calls `.OnKeyDown`); where the behaviour sits on an inner node (a combo box's open list, a menu column, a dialog's
  backdrop, a split panel's divider), it runs before a handler on the outer control by ordinary bubbling.
- **Accessibility.** A behaviour stores an `ISemanticBehaviour` (`src/Fuju/Accessibility/SemanticsBuilder.cs`) in
  `Interaction.Semantics`, and a popup attached to a node (tooltip, flyout, menu) adds one beside it with
  `Node.AddSemanticBehaviour`; the semantic tree calls their `Describe` (tracked, run only while an assistive technology
  is attached) and routes actions to their `Perform` (`SemanticTree.cs`, `SemanticActionRouter.cs`). Each control's XML
  remarks state its role, pattern and states. `ControlSemanticsTests.EveryBuiltInControlIsExposedWithItsRoleNameAndState`
  covers the built-in ones; the tree itself is in [`layout-and-input.md`](layout-and-input.md).
- **Glyphs** are icons of Microsoft's Fluent UI System Icons, generated into `src/Fuju/Glyphs.cs` by
  `tools/icons/fluent-icons.cs` and drawn as paths (`UI.Icon`; see "Vector paths and icons" in
  [`graphics.md`](graphics.md)). Glyphs that move (the checkbox's check mark, the expander's chevron) derive from
  `AnimatedGlyphNode` (`src/Fuju.Fluent/Controls/AnimatedGlyphs.cs`), which draws as `UI.Icon` would while nothing moves.
- **Popups and overlays.** The tooltip, flyout, menu and combo box attach their popup to their node without making
  it a child (`Node.AttachFragment`: mounted and unmounted with the node, never laid out, painted or hit as its child)
  and open a platform popup (see "Popups" in [`platforms.md`](platforms.md)). The content dialog and toasts are
  in-window overlays (`WindowHost.OverlayRoots`), opened by `Dialog.Show` and `Toast.Show`. A full-screen area
  (`src/Fuju/Layout/FullScreenAreaNode.cs`) is one too, with a difference: its content moves into the overlay and back
  without being unmounted (`Node.GiveUpChild`, `Node.AdoptChild`), since unmounting would dispose its scopes, and the
  overlay's root stands at the area for everything inherited (`Node.InheritsTextFromOrigin`; text colour and the enabled
  state are followed each frame). It goes just above the tree the area is in, so what is shown over that tree stays above it.
- **Waits** use `WindowDelays` (above), never timers.
- **Size traps met by controls**, listed in the constructs table of [`../architecture.md`](../architecture.md): a delegate
  over an enum or `TimeSpan`, an enum compared through `EqualityComparer<T>.Default` (`PopupNode.Side` is a byte), a
  `TaskCompletionSource<enum>` (`ContentDialogResult` is a struct, and `Dialog.Show` returns its own awaitable), any
  `Task`, `IReadOnlyList<T>` interface calls. FUJU0204 and FUJU0205 report the first two.

The families and their guide pages:

| Family | Files | Guide |
|---|---|---|
| Buttons, toggle, hyperlink and repeat buttons, check box, radio buttons, toggle switch, slider, progress bar and ring, separator | `src/Fuju.Fluent/Controls`: `CheckBox.cs`, `RadioButton.cs`, `ToggleSwitch.cs`, `Slider.cs`, `ProgressBar.cs`, `ProgressRing.cs`, ...; buttons in `src/Fuju.Fluent/Styling/ButtonStyles.cs` | [basic](../guide/controls/basic.md) |
| Tooltip | `src/Fuju/Controls/ToolTip.cs`; Fluent's look in `src/Fuju.Fluent/Controls/ToolTipStyles.cs` | [basic](../guide/controls/basic.md) |
| Tab view (fixed and keyed), expander, settings card and expander | `src/Fuju.Fluent/Controls`: `TabViewBase.cs` (what both tab views share), `TabView.cs`, `KeyedTabView.cs`, `Expander.cs`, `SettingsCard.cs` | [containers](../guide/controls/containers.md) |
| Split panel, collapsible area, scroll view | `src/Fuju/Controls/SplitPanel.cs`, `src/Fuju/Controls/Collapsible.cs`, `src/Fuju/Layout/ScrollBar.cs` | [containers](../guide/controls/containers.md) |
| Flyout, menu and context menu | `src/Fuju/Controls`: `Flyout.cs`, `Menu.cs`, `MenuBar.cs`, `Presenters.cs`; Fluent's look in `src/Fuju.Fluent/Controls/FluentPresenters.cs` | [overlays](../guide/controls/overlays.md) |
| Combo box, content dialog, info bar, toast | `src/Fuju.Fluent/Controls`: `ComboBox.cs`, `ContentDialog.cs`, `InfoBar.cs`, `Toast.cs` | [overlays](../guide/controls/overlays.md) |
| List view, table view, tree view, grid view | `src/Fuju/Controls`: `ListView*.cs`, `TableView*.cs`, `TreeView*.cs`, `GridView.cs`, `DataStyles.cs` | [data](../guide/controls/data.md) |
| Text field, text area, password box | `src/Fuju/Controls`: `TextControls.cs`, `TextEditorNode*.cs`; see [`text.md`](text.md) | [text input](../guide/controls/text-input.md) |

### Control tokens

Each family has a public token class and a public style class (`CheckBoxTokens` and `CheckBoxStyles`,
`RadioButtonStyles`, `ToggleSwitchStyles`, `SliderStyles`, `ProgressTokens`, `TabViewStyles`, `ExpanderStyles`,
`ScrollBarColors`, `TableViewStyles`, `TreeViewStyles`, `TextFieldStyles`, `ToastStyles` and the others). The rules:

- A colour a Fluent control draws is a token of its family, defined as an alias of the global token WinUI's
  `*_themeresources.xaml` names for it, with the high-contrast system colour WinUI's high-contrast dictionary gives
  (`ColorToken.DefineAlias(token, role)`). A colour a core control draws is a token of its family that aliases one of
  the core's tokens, or is transparent in light and dark; the scroll bar's track, a colour no other part has, carries
  its own values. A theme restyles a family by setting its tokens, and every family that follows a global token by
  setting that one.
- The four interaction states of one part are a `StateTokens` (`src/Fuju/Controls/StateTokens.cs`).
- Lengths, motions and text styles come from the theme's metric, motion and text-style tokens where Fluent has one;
  other control geometry is a named constant in the control's style class with its source (below).
- Anything that should mirror uses `Insets` and `RelativeCornerRadii`. In the pinned WinUI only `SplitButton` uses
  left/right corner filters (`FluentTokens.md`, "Direction-relative corners"); Fuju's split button rounds its primary
  part at the start and its secondary part at the end (`SplitButton.cs`), and the navigation view's overlay pane and
  content frame use start/end radii too (`NavigationViewStyles.cs`).
- Scroll bars take their colours from tokens too (`ScrollBarColors`, `src/Fuju/Layout/ScrollBar.cs`).

### Adding a control

1. **Files.** A Fluent control: the factory (in `FluentUI`) and any node classes in `src/Fuju.Fluent/Controls/<Name>.cs`;
   a control every design needs goes in `src/Fuju/Controls/<Name>.cs`, draws with the core's tokens and asks the
   design for what differs in structure. The tokens and the shared style in `<Name>Styles.cs` (or `<Name>Tokens.cs`),
   static classes whose styles are built on first read. Nothing may be
   registered globally, and a static constructor must not root other controls.
2. **Structure, style and behaviour** as above: basic nodes, one shared style per look with its state layers and
   transitions, behaviours for interaction, `InteractionStateFrom` for parts, key handling through the behaviour slot,
   waits through `WindowDelays`, layout written in start/end terms.
3. **Semantics.** An `ISemanticBehaviour` for any role and pattern a behaviour does not already give, and the role,
   pattern and states in the factory's XML remarks; add the control to `ControlSemanticsTests`.
4. **Design values.** Every colour from a token, every duration, curve and size from the sources in `FluentTokens.md`,
   with a new section there for the control (what was read from which file and line, and what was decided). FUJU0400
   must be clean (below).
5. **Tests**, under JIT and in the Native AOT test executable:
   - control-unique behaviour, state contracts and edge cases in `tests/Fuju.Tests/Controls/` (mechanism-level replay,
     right-to-left mirroring and steady-state allocation live in those mechanisms' suites rather than being duplicated
     per control, and pixels are not compared in CI);
   - the guide page and its snippet tests in `tests/Fuju.Docs.Tests`.

### Design values and their sources

- **`src/Fuju.Fluent/Theming/FluentTokens.md`** is the record: the pinned sources (`microsoft/microsoft-ui-xaml` at
  `104537a2`, `MicrosoftDocs/windows-dev-docs` at `a3812316`, Fluent UI React v9 at `bf336f64` for the toast, the menu
  header and text-box validation, Fluent 2's unversioned Toast usage page with the sentences used quoted), then a
  section per area (colours, accent, high contrast, elevation borders, buttons, type ramp, metrics and motion,
  controls, overlays, system settings, toast, data controls, materials, text boxes, the names the framework gives,
  inline code, scroll bars that never hide, direction-relative corners) and "Values that are our own", which lists
  every value no source gives, with the reason. Where Microsoft's guidance and
  its implementation disagree (the toast), the guidance wins and the file says so.
- **Theme transitions** in WinUI take their timings from Windows' animation data (uxtheme's storyboards), not from
  WinUI's code. Fuju's are Windows 11's, recorded in `FluentTokens.md` ("Overlays", "Theme animations"), and are
  constants in the code: they do not follow a Windows version that changes them.
- **System settings** a control follows: hover time, menu show delay and caret blink are `SystemAppearance` members
  with WinUI's defaults when a platform reports none (`SystemAppearance.Settings.cs`, `FluentTokens.md` "System
  settings"); the drag threshold is the platform's (`DragThreshold` in `src/Fuju/Platform/DragDrop.cs`), doubled for
  tab drags as WinUI does.
- **FUJU0400** (`src/Fuju.Generators/Analyzers/DesignValueAnalyzer.cs`): in the framework's own assemblies
  (`FujuFrameworkAssembly=true`), anywhere in them and nowhere else, it reports a numeric literal passed to
  `Motion.Milliseconds`, `new Motion`, `TimeSpan.FromMilliseconds`/`FromSeconds`/`FromTicks` or `Easing.CubicBezier`;
  a colour written with `Color.Rgb`/`Rgba`/`Hex` or `new Color` whose arguments are all literals (a colour computed from
  others is not a written one); a literal multiplied by `TimeSpan.TicksPerMillisecond` or
  `TicksPerSecond`; and a constant or static read-only number whose name says it is a time (`Millisecond`, `Ticks`,
  `Delay`, `Duration`, `Interval`, `Timeout`) initialised with a literal. A comment with `Source:` (where it was read)
  or `Ours:` (why no source applies) on the declaration or statement silences it. Sizes and offsets are not checked;
  for them the rule holds by review. Warnings are errors, so an unmarked value fails the build.
