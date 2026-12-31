# The parts, and where each is documented

The public API a design or a control is made of. Guide pages explain each part with examples; the API reference lists
every member: [`docs/reference`](https://github.com/eimsound/Fuju/tree/main/docs/reference) (one page per namespace,
`Fuju.md` and `Fuju.Fluent.md` above all). Fluent's sources, [`src/Fuju.Fluent`](https://github.com/eimsound/Fuju/tree/main/src/Fuju.Fluent),
use each part below.

## Rules every part follows

- **Native AOT.** No reflection, no members found by name, nothing generated at run time.
- **Pay for use.** A style or token class is a static class whose members are built on first read (`s_x ??= ...`,
  `static readonly` fields); nothing is registered globally, so an application that never shows a control carries none
  of it.
- **Tokens, not values.** Every colour a control draws is a token with a high-contrast role; lengths, motions and text
  styles are tokens where the design has one.
- **Steady frames allocate nothing.** Hover, press, animation and repaint frames run without allocating; build nodes,
  styles and paths once.
- **Mirrored.** Start and end, not left and right: `Insets`, `RelativeCornerRadii`, `pass.IsRightToLeft`, `IsRightToLeft`.

## Nodes and layout

`using static Fuju.UI;` gives the factories: `Column`, `Row`, `Stack` (children on top of each other), `Grid`, `Wrap`,
`Spacer`, `ScrollView`, `List`, `Text`, `Icon`, `Show`, `For`, `Dynamic`, `Await`. Modifiers set a node's properties and
return it, as a fixed value or a tracked `Func`: `.Padding`, `.Gap`, `.Width`, `.MinHeight`, `.Grow`, `.AlignItems`,
`.AlignSelf`, `.Background`, `.TestId`.
A control that moves a scrolling container itself (a carousel, a flip view, a wizard's pages) gives it
`.UserScrollEnabled(false)` and moves it with `ScrollTo`, `ScrollIntoView` or `ScrollToIndex`: the wheel, a pan, the
keys and assistive technologies then pass it by to the container around it, and its bars are hidden; it writes no key
table or input filter of its own.
A lazy list's `MaterializedNode(index)` is an item's node while it is built (`null` otherwise), the pinned header's
with `PinnedHeaderIndex`: read its bounds from it instead of searching the list's children.
For interactive mentions, use `TextArea(draft, render)` with an `InlineDocument`, or `TextField` with a single-line
one. Render a fresh node per `InlineTokenContext`. `box.TryReplaceToken(start, end, token)` accepts a suggestion in
one edit. Send `draft.GetFragment().Segments` and show a snapshot with `Text(fragment, render)`. Keep candidate
keys with the input method while `draft.IsComposing` is true.
Text properties are inherited by the text inside a node: `.TextStyle`, `.Font(FontFamily)`, `.FontSize`, `.FontWeight`,
`.Italic`, `.LineHeight`, `.LetterSpacing(em)`, `.FontFeatures(...)`, `.FontVariations(...)`, `.OpticalSizing(...)`;
features and axes add up per tag down the tree. A control that shows numbers which change in place or line up (a
count, a time, a value, an axis's labels) sets `.FontFeatures(FontFeatures.TabularFigures)` on those texts, as the
Fluent controls do; code takes `FontFeatures.NoLigatures` where ligatures would hide the characters typed, and a
family list ending in `"monospace"`. A text node's `.TextStroke(new TextStroke(color, width))` strokes its glyphs'
outlines under the fill (a halo over a map or a photograph) or over it (`overFill: true`), sharp or blurred (`.Blurred(sigma)`, a soft halo); it is paint only and not
inherited, and a span's `.Stroke(...)` replaces it. Text as a shape comes from `TextLayout.AppendOutline` or, glyph by
glyph, `ITextSystem.AppendGlyphOutline`; a font named by family and style ("Roboto", "Bold Italic") from
`FontDescriptor.FromStyleName`, with `TryResolveFont` saying whether the family was there.
A glyph beside a label (a check box's box and its text, an icon and a caption) goes in
`Row(glyph, label).AlignItems(Align.Baseline)`: the label's first line decides, the glyph is centred on its letters, and
it is right with every system's fonts, where a top padding measured for one font is not. Use it in place of
`Align.Center` too: a row taller than the glyph and label (a fixed or minimum height, a 36-pixel item) centres them as a
group, so a single line stays centred and the glyph sits on the letters rather than on the line box's middle. A group
that must stay at the top beside something taller (a close button in a header) goes in a row of its own with
`.AlignSelf(Align.Start)`. A button or a stack around a label passes the label's line on, so "label + field + button"
rows align the same way; in a `Grid` (`.AlignItems(Align.Start, Align.Baseline)`) each row's label and field do. A
control that places children itself aligns them with `BaselineGroup`, as `Row` does.
Guide: [mental model](https://github.com/eimsound/Fuju/blob/main/docs/guide/mental-model.md),
[layout](https://github.com/eimsound/Fuju/blob/main/docs/guide/layout.md),
[state](https://github.com/eimsound/Fuju/blob/main/docs/guide/state.md).

## Tokens and themes

- Define, once, in a static field: `ColorToken.Define(light, dark, HighContrastRole)`,
  `ColorToken.DefineAlias(token, HighContrastRole)` (follows another token in light and dark),
  `ColorToken.DefineAccent(AccentShade, AccentShade, HighContrastRole, opacity)` (follows the accent colour),
  `MetricToken.Define`, `TextStyleToken.Define`, `MotionToken.Define`, `StrokeToken.Define`, `ElevationToken.Define`;
  a design's springs are `new ThemeToken<Spring>(spring)`, which `.Transition`, `Style.Transition`, `.Enter`, `.Exit`,
  `.EnterTiming` and `.ExitTiming` take and resolve in the node's theme.
  A token may follow only one defined before it. `StateTokens` holds the four state colours of one part.
- The core's own tokens, which a design gives its values: `ThemeColors` (`Foreground`, `ForegroundSecondary`,
  `ForegroundDisabled`, `WindowBackground`, `Surface`, `SurfaceBorder`, `HoverFill`, `PressedFill`, `HoverForeground`,
  `Divider`, `StrongBorder`, `StrongFill*`, `Accent`, `AccentDisabled`, `OnAccent`, `OnAccentDisabled`, `Link*`, `Selection*`,
  `Focus*`, `Critical`, `Caution`, `Success`), `ThemeMetrics`, `ThemeTextStyles`, `ThemeMotion`, `ThemeElevation`:
  [`ThemeTokens.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Theming/ThemeTokens.cs).
- Themes: `Theme.Light`, `Theme.Dark`, `Theme.HighContrast`, `Theme.Create(variant, accent)`;
  `theme.With(b => b.Set(token, value))` or `b.Set(token, tokenItFollows)`. The application's: `AppTheme.Light`,
  `.Dark`, `.HighContrast`, `.Mode`, `.Accent`, `.Design`. A subtree: `.Theme(t => t.With(...))`.

Guide: [styling and themes](https://github.com/eimsound/Fuju/blob/main/docs/guide/styling.md), the "Tokens of your own"
and "Designs" sections.

## Styles

`new Style()` with `.Background`, `.Foreground`, `.Border`, `.BorderStyle` (whole, dashed, dotted or a
`DashPattern`), `.CornerRadius`, `.Padding`, `.TextStyle`, `.FontSize`,
`.FontFeatures`, `.LetterSpacing`,
`.Cursor`, `.Elevation`, `.BackgroundInsideBorder()`, `.FocusVisual()`; state layers `.Hover`, `.Pressed`,
`.Disabled`, `.FocusVisible`, `.Focused`, `.DragOver` (paint properties only); `.Transition(StyleProperties.X,
motionToken)`. A style is frozen at its first use; build each in a static property. On a node: `.Style(shared)` (its
properties as if written there, later modifiers win), `.Style(() => pick)` (swapped as a whole when the pick changes),
`.Enter(...)` and `.Exit(...)` for appearing and leaving.
Guide: [styling](https://github.com/eimsound/Fuju/blob/main/docs/guide/styling.md),
[animation](https://github.com/eimsound/Fuju/blob/main/docs/guide/animation.md).

## Behaviours

`.Clickable(action)`, `.ClicksOnEnter()`, `.Checkable(isChecked, setChecked, keypad)` (and three-state),
`.Selectable(isSelected, select)`, `RadioGroup.Add(node, isSelected, select)`,
`FocusGroup.Add(node)` (one `Tab` stop, arrows, `Home` and `End` among nodes placed anywhere),
`SelectionIndicator(content)` (a bar that slides to the selected `.Selectable` node), `.Adjustable(value, setValue, ...)`,
`.OnStep(handler)` (an application takes a control's steps from its setter; a control with stepping of its own calls
`node.InvokeStep(amount)` before it works out a value, and sets nothing if that returns true),
`.Repeating(...)`, `.Draggable(onDrag, threshold, systemMultiple)`, `.DragSource`/`.DropTarget`, `.Focusable()`,
`.TabStop(...)`, `.OnControlKeyDown(handler, first)` (a control's own keys, after the application's `.OnKeyDown`),
`.OnScroll(handler, first)`, `.OnFocusChanged`/`.RemoveFocusChanged`, `.OnHoverChanged`/`.RemoveHoverChanged`, `.InteractionStateFrom(control)`,
`node.AddInteractionFollower(node)`, `node.GetInteraction()`. Each behaviour also tells assistive technology what the
node is; `.Role`, `.AccessibleName`, `.Semantics(...)` and `node.SemanticBehaviour` describe the rest.
`AppWindow.Current.HasAssistiveTechnology` (tracked) says that something reads the window; always false in a browser.
Guide: [accessibility](https://github.com/eimsound/Fuju/blob/main/docs/guide/accessibility.md),
[controls](https://github.com/eimsound/Fuju/blob/main/docs/guide/controls/README.md).

## Popups and overlays

`.Flyout(content)`, `.MenuFlyout(entries)` or `.MenuFlyout(() => entries)`, `.ContextMenu(...)`, `.ToolTip(...)`,
`MenuFlyoutItem`, `ToggleMenuFlyoutItem`, `RadioMenuFlyoutItem`, `MenuFlyoutSubItem`, `MenuFlyoutSeparator`,
`MenuFlyoutHeader`, `UI.ShowPopup(...)`. In-window overlays (a dialog, a toast): `WindowHost.Current`, `host.TopLevel`, `host.ShowOverlay(root, modal, origin)` (the overlay inherits the origin node's theme, language, direction and provided values), `node.EffectiveTheme`, `host.SetOverlayPassive`,
`host.RemoveOverlay`, `host.LastFocused`.
One part of the window over the whole screen (a picture, a canvas, a chart): `FullScreenArea(() => Full, v => Full = v, content)`; the content keeps its state, `Esc` leaves, and a touch screen needs a button in the content. The whole window: `AppWindow.Current.ToggleFullScreen()`.
Guide: [overlays](https://github.com/eimsound/Fuju/blob/main/docs/guide/controls/overlays.md).

## Designs and presenters

`Design`: `SetTokens(ThemeBuilder, ThemeVariant)` (skip high contrast to keep the user's system colours), `Popups`,
`Menus`, `TextFields`, `ScrollBars`, `LoadingIndicator(size)`; `Design.Plain` is the core's own. `PopupPresenter`: `Surface`,
`Flyout(content)`, `ToolTip(content)`, `AnimateFlyout`, `AnimateMenu`, `AnimateToolTip` (`.Enter`/`.Exit` on the surface, on a
motion or a spring; a popup closes when the surface's exit settles), the backdrops, `TargetGap`,
`ShadowMargin`. `MenuPresenter`: `Surface(scroll, entries)`, `Item(entry, checkColumn, iconColumn)` (returns the row
the core makes clickable and the node placed in the menu), `Group(entries, index, count)` (wraps the entries between
separators, told which group of how many; returns the column by default; drawn menus only; a wrapped group's own shadow
shows in `ShadowMargin` beside every edge the entries are not scrolled past), `Separator()`, `Header(entry)` (how a header's words look;
the core makes its text the name of its group), the item styles and spacings, `SubMenuGap`, `SubMenuOffset`,
`BarItem(open)`. `TextFieldPresenter`: `Field`, `Header`, `Description`, `ValidationText`, the
validation colours, `InnerButton` and its sizes. `ScrollBarPresenter`: `Thickness`, `EdgeMargin`, `ArrowLength` (zero:
no arrows), `MinimumThumbLength`, `CollapsedThumbThickness`, `ExpandedThumbThickness`, `ThumbMargin`, the delays and
motions, `PaintTrack`, `PaintArrow`, `PaintThumb`. Each member that a presenter leaves alone keeps the core's plain look.
`FluentDesign` and `FluentPopupPresenter`, `FluentMenuPresenter`, `FluentTextFieldPresenter` are open for deriving.
Source: [`Presenters.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Controls/Presenters.cs),
[`FluentPresenters.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju.Fluent/Controls/FluentPresenters.cs).

## Nodes of one's own

Derive from `Node` (or `Layout`, whose `Arrange` places children). Override `MeasureContent(pass, constraints,
padding)`: measure each child with `child.Measure(pass, constraints)`, place it with `child.SetPosition(point)`, return
the content's size; `PaintContent(context)` and `PaintChildren(context)`: `context.FillRect`, `FillQuad`, `FillPath`,
`StrokePath`, `PushClip`/`PopClip`, `PushTransform`/`PopTransform`, `context.Theme`, `context.Foreground`,
`context.IsDisabled`; `HitsContent`, `HitTestChildren`; `SemanticRoleHint`, `DescribeSemantics`,
`PerformSemanticAction`; `OnMount`, `OnUnmount`, `OnStateSourceChanged`. Children: `AddChild`, `InsertChild`,
`RemoveChildAt`, `ReplaceChildren`. `PushTransform` takes any `AffineTransform` (a turn, a skew, a mirror) and only
draws: hit testing and `PointFromWindow` follow a node's own transform (`.Translate`, `.Scale`, `.Rotate`,
`.Transform`), so a node that turns a child gives the child the transform rather than pushing it around the child.
Invalidation: `InvalidateLayout`, `InvalidatePaint`, `InvalidateSemantics`. Values
that change: `Binding<T>.Start(node, value, static (n, v) => ...)`, `Effect.Start(...)`. State: `Bounds`,
`IsRightToLeft`, `IsEffectivelyEnabled`, `WindowHost`. A node that draws text itself overrides `GetFirstLine` to report
where its first line is, and `GetLastLine` its last, so that rows align by it. Something attached without being a child (a popup, a probe):
`AttachFragment`.

## Motion and waits

`Animated<T>` (`AnimateTo`, `Play`, `Repeat`, `SnapTo`), bound with `() => value.Value`; for a node that animates its
own drawing, a `Track` advanced by an `IAnimator` added to `node.WindowHost.Clock` (return false from `Tick` when done;
honour `reduceMotion`); a wait: `host.WakeAt(animator, moment)`. Guide:
[animation](https://github.com/eimsound/Fuju/blob/main/docs/guide/animation.md).

## Per-window state

`static readonly WindowExtensionSlot<T> s_slot = new();` and `host.GetOrCreateExtension(s_slot, h => ...)`; a
`WindowExtension` also hears the window's frames and life, and every press and key down in it before any node, handled
or not (`OnPointerPressed`, `OnKeyDown`): what a control that closes on a press outside it or a key listens to. A
`WindowInputObserver` is one that hears everything the user does in the window, each input once and nothing the program
does: the pointer, scrolling, a pinch, keys, that text was entered (not which), a composition's start and end, a drop,
and an assistive technology's action. A popup is a window of its own (`host.OpenPopupHosts`).

## Testing

`Fuju.Testing`: `UITest.Mount(() => node, size)`, `Click`, `Type`, `Press`, `FindByText`, `FindByTestId`,
`FindAccessible(role, name)`, `SetThemeMode`, `Capture`, `RunUntilIdle`. Guide:
[testing](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md).
