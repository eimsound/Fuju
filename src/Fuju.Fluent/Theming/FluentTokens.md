# Fluent 2 tokens: sources and derived tables

The default look reproduces the WinUI 3 (Windows 11) look. Every value in `FluentColors.cs`, the token classes in
`Fluent.cs` (`FluentStrokes`, `FluentMetrics`, `FluentTextStyles`, `FluentMotion`, `FluentElevation`), the core's
defaults in `ThemeTokens.cs` and `ButtonStyles` (`src/Fuju.Fluent/Styling/ButtonStyles.cs`) comes from the sources below; this note records where each
table was read and what had to be decided where WinUI expresses something the renderer cannot draw.

## Sources

- `microsoft/microsoft-ui-xaml`, branch `main` at commit `104537a2afa95b43b5b1346036dcfed392e3c8f4`:
  - `controls/dev/CommonStyles/Common_themeresources_any.xaml`: every colour key (`Light`, `Default` = dark,
    `HighContrast`), the accent brushes, the elevation border brushes, and the motion strings
    (`ControlFastOutSlowInKeySpline`, `Control{Normal,Fast,Faster}AnimationDuration`).
  - `controls/dev/CommonStyles/Common_themeresources.xaml`: focus visual brushes
    (`SystemControlFocusVisualPrimaryBrush` -> `FocusStrokeColorOuterBrush`, secondary -> `FocusStrokeColorInnerBrush`).
  - `controls/dev/CommonStyles/Button_themeresources.xaml`: `DefaultButtonStyle`, `AccentButtonStyle`,
    `SubtleButtonStyle`, `ButtonPadding = 11,5,11,6`, `ButtonBorderThemeThickness = 1`, the 83 ms `BrushTransition`.
  - `controls/dev/CommonStyles/CornerRadius_themeresources.xaml`: `ControlCornerRadius = 4`, `OverlayCornerRadius = 8`.
  - `controls/dev/CommonStyles/TextBlock_themeresources.xaml`: the type ramp sizes and weights.
  - `dxaml/xcp/components/DependencyObject/DependencyProperty.cpp`: focus visual thicknesses 2 (primary) and 1 (secondary).
  - `dxaml/xcp/components/theminginterop/SystemThemingInterop.cpp`: the default-blue accent shades.
  - `dxaml/xcp/components/graphics/inc/DropShadowRecipe.h`, `dxaml/xcp/dxaml/lib/ElevationHelper.cpp`: shadows per depth.
- Microsoft Learn (`MicrosoftDocs/windows-dev-docs`, branch `docs` at `a3812316d9d6678be4e526ffb4b1c4f3958d956d`):
  `design/signature-experiences/typography` (line heights), `.../geometry` (corner radii), `.../layering` (elevation
  per surface), `.../motion` and `design/motion/timing-and-easing` (curves), `design/basics/content-basics` (spacing),
  `develop/ui/shadows` (shadow depths).

## Colours

`FluentColors.cs` defines each token with one 32-bit ARGB value per variant, written exactly as the XAML writes them
(`Color.Argb(0xE4000000)` is `#E4000000`, black at alpha 0xE4). The token names are the WinUI keys without
`Color`/`Brush` suffixes being changed: `FluentColors.ControlFillColorDefault` is `ControlFillColorDefault`. That file
is the authoritative copy; a few representative rows:

| Token | Light | Dark |
|---|---|---|
| TextFillColorPrimary | #E4000000 | #FFFFFFFF |
| TextFillColorSecondary | #9E000000 | #C5FFFFFF |
| TextFillColorDisabled | #5C000000 | #5DFFFFFF |
| ControlFillColorDefault | #B3FFFFFF | #0FFFFFFF |
| ControlFillColorSecondary | #80F9F9F9 | #15FFFFFF |
| ControlFillColorTertiary | #4DF9F9F9 | #08FFFFFF |
| ControlFillColorDisabled | #4DF9F9F9 | #0BFFFFFF |
| ControlStrokeColorDefault | #0F000000 | #12FFFFFF |
| ControlStrokeColorSecondary | #29000000 | #18FFFFFF |
| FocusStrokeColorOuter | #E4000000 | #FFFFFFFF |
| FocusStrokeColorInner | #B3FFFFFF | #B3000000 |
| SolidBackgroundFillColorBase | #F3F3F3 | #202020 |

### Accent

WinUI has no colour keys for the accent fills; the brushes reference the system accent shades:

| Token | Light | Dark |
|---|---|---|
| AccentFillColorDefault | AccentDark1 | AccentLight2 |
| AccentFillColorSecondary | AccentDark1 at opacity 0.9 | AccentLight2 at 0.9 |
| AccentFillColorTertiary | AccentDark1 at 0.8 | AccentLight2 at 0.8 |
| AccentTextFillColorPrimary | AccentDark2 | AccentLight3 |
| AccentTextFillColorSecondary | AccentDark3 | AccentLight3 |
| AccentTextFillColorTertiary | AccentDark1 | AccentLight2 |
| AccentFillColorSelectedTextBackground | Accent | Accent |
| SystemFillColorAttention | Accent | AccentLight2 |

The table above is WinUI's: `Common_themeresources_any.xaml` at `104537a2`, lines 93-95, 124-127 and 165 (the `Default`
dictionary, dark) and 297-299, 328-331 and 369 (`Light`), each brush naming a `SystemAccentColor*` resource.
The `ColorToken.DefineAccent` calls in `FluentColors.cs` encode exactly those references; `AccentPaletteTests` checks them against a palette.

**Where the shades come from.** WinUI takes all seven from the system: `SystemThemingInterop::GetSystemVariantAccentColor`
(`dxaml/xcp/components/theminginterop/SystemThemingInterop.cpp`) asks `UISettings.GetColorValue` for `Accent`,
`AccentLight1..3` and `AccentDark1..3`. On Windows the platform reads the same shades from the registry value
`HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent\AccentPalette`: eight 4-byte entries, Light3, Light2,
Light1, Accent, Dark1, Dark2, Dark3 and an unrelated eighth colour. Entries 0 to 6 equal `UISettings`' seven values;
the eighth is not a shade. The platform reports them as `SystemAppearance.AccentPalette` and the
theme uses them as they are (`Theme.WithAccent(AccentPalette)`); a change of accent at run time repaints without building
or laying out anything, as a theme switch does.

**Deriving them from one colour.** macOS (`NSColor.controlAccentColor`), the Linux portal (`accent-color`) and an
application's `AppTheme.Accent` give one colour. Windows' algorithm is not published, so `AccentPalette.Derive` (in
`AccentShades`) derives the shades in OKLab from the default blue's: each shade keeps the accent's hue, moves its
lightness by the offset the corresponding default shade has from `#0078D4` and scales its chroma by that shade's chroma
ratio, then clips chroma back into sRGB. The default blue (`AccentPalette.Default`)
uses Windows 11's own default-blue palette (`#99EBFF #4CC2FF #0091F8 #0078D4 #0067C0 #003E92 #001A68`: Light3 to
Dark3, published in many Windows 11 registry exports) as both the built-in theme palette and the OKLab derivation
reference.

**The derivation against Windows' own palettes.** Using Windows 11's default blue as the reference keeps the Windows 11 mean around 5.7 ΔE × 100 (Dark1 within
0.4 to 4.4) and the Windows 10 mean around 6.4 (where 1 is just noticeable and 2 to 3 is visible side by side).

Sources of the published palettes (registry exports whose `AccentColorMenu`/`StartColorMenu` agree with their entries 4
and 5): Windows 11 — `GrzegorzKozub/pwsh` (`blue.reg`, `orange.reg`), `26zl/PleaseTweakWindows`, `OgnitorenKs12/Toolbox`,
`benallred/configs` (commit "Update to match Windows 11"), `Bolle1987/Unattended_Installation`,
`sabneet-bains/PowerShell-Automation`, `KindThinker/TweakTimeSaver` (under its Windows 11 branch),
`switala-cloud/Win11Theme`, `synoxvf/NOVA`, and valer100's `winaccent` colour page ("generated on a Windows 11 machine");
Windows 10 — `slorelee/wimbuilder2` (`theme.bat`, labelled by position in the Settings colour grid) and
`aaronparker/defaults`. Microsoft publishes no table of shade values.

### High contrast

The WinUI high-contrast dictionary defines brushes only; each references one of the user's system colours
(`SystemColorWindowColor`, `WindowTextColor`, `ButtonFaceColor`, `ButtonTextColor`, `HighlightColor`,
`HighlightTextColor`, `GrayTextColor`, `HotlightColor`). Each token in `FluentColors.cs` names its role exactly as the XAML
does; the colours themselves come from `SystemAppearance.HighContrastColors` when the
platform reports them, else from Windows 11's default high-contrast theme ("Aquatic": window `#202020`, text
`#FFFFFF`, highlight `#8EE3F0` with text `#263B50`, hot light `#75E9FC`, grey text `#A6A6A6`, button face `#202020`,
button text `#FFFFFF`).

## Elevation borders

`ControlElevationBorderBrush` is a linear gradient over the bottom 3 px of the control (absolute mapping,
`EndPoint 0,3`, flipped with `ScaleY=-1` in light): `ControlStrokeColorSecondary` up to offset 0.33, blending to
`ControlStrokeColorDefault` at 1. With a 1 px border the bottom edge sits entirely in the first third, so it is
`ControlStrokeColorSecondary`; the other edges are `ControlStrokeColorDefault`. In the dark variant WinUI does not
flip the gradient, so there the secondary stroke is on the top edge. The scene has no gradient strokes, so these
brushes are *stroke tokens* (`StrokeToken`, `FluentStrokes`): a theme resolves one to a main colour, an edge colour
and the side the edge colour is on, and the border is drawn as two quads. The 3 px blend on the ends of the side
edges is not reproduced. `AccentControlElevationBorderBrush` is the same shape with
`ControlStrokeColorOnAccentSecondary` / `ControlStrokeColorOnAccentDefault`, flipped in both variants.
`TextControlElevationBorderBrush` spans 2 px with the strong stroke (`ControlStrongStrokeColorDefault`) on the
bottom edge in every variant. In high contrast all of them are solid `WindowTextColor`.

## Buttons

| Style | State | Background | Foreground | Border |
|---|---|---|---|---|
| Standard | rest | ControlFillColorDefault | TextFillColorPrimary | ControlElevationBorder |
| | hover | ControlFillColorSecondary | TextFillColorPrimary | ControlElevationBorder |
| | pressed | ControlFillColorTertiary | TextFillColorSecondary | ControlStrokeColorDefault |
| | disabled | ControlFillColorDisabled | TextFillColorDisabled | ControlStrokeColorDefault |
| Accent | rest | AccentFillColorDefault | TextOnAccentFillColorPrimary | AccentControlElevationBorder |
| | hover | AccentFillColorSecondary | TextOnAccentFillColorPrimary | AccentControlElevationBorder |
| | pressed | AccentFillColorTertiary | TextOnAccentFillColorSecondary | ControlFillColorTransparent |
| | disabled | AccentFillColorDisabled | TextOnAccentFillColorDisabled | ControlFillColorTransparent |
| Subtle | rest | SubtleFillColorTransparent | TextFillColorPrimary | SubtleFillColorTransparent |
| | hover | SubtleFillColorSecondary | TextFillColorPrimary | SubtleFillColorSecondary |
| | pressed | SubtleFillColorTertiary | TextFillColorSecondary | SubtleFillColorTertiary |
| | disabled | SubtleFillColorTransparent | TextFillColorDisabled | SubtleFillColorTransparent |

Standard and subtle buttons draw their background inside the border (`BackgroundSizing="InnerBorderEdge"`); the
accent button under it (`OuterBorderEdge`). Only the background animates between states, over 83 ms
(`BrushTransition Duration="0:0:0.083"`, linear); border and foreground switch at once. Corner radius 4. Padding
`11,5,11,6` plus the 1 px border, which in WinUI takes layout space and here does not, gives `12,6,12,7` around a
content box whose height is the font's natural line height, as WinUI's `ContentPresenter` uses. Focus visual: 2 px
`FocusStrokeColorOuter` outside a 1 px `FocusStrokeColorInner`, 3 px outside the bounds (`FocusVisualMargin=-3`),
shown only for keyboard focus.

## Type ramp

Family `Segoe UI Variable` (WinUI's `XamlAutoFontFamily` on Windows 11, `Segoe UI` on Windows 10). Where neither is
installed the platform's interface font is used (San Francisco on Apple systems), resolved through
`ITextSystem.ResolveFont`: a family the text system does not have resolves to the same face as no family.

| Style | Size / line height | Weight |
|---|---|---|
| Caption | 12 / 16 | 400 |
| Body | 14 / 20 | 400 |
| BodyStrong | 14 / 20 | 600 |
| BodyLarge | 18 / 24 | 400 |
| BodyLargeStrong | 18 / 24 | 600 |
| Subtitle | 20 / 28 | 600 |
| Title | 28 / 36 | 600 |
| TitleLarge | 40 / 52 | 600 |
| Display | 68 / 92 | 600 |

The line heights are from the typography page; WinUI's XAML styles leave `LineHeight` unset. Text without a style
uses 14 px at the font's natural line height, as a WinUI `TextBlock` does.

The ramp has no style for code. `FluentTextStyles.Code` is ours, the core's `ThemeTextStyles.Code`: Body's 14 / 20
at 400 in the system's monospaced family (`FontFamily.Monospace`: Cascadia Mono, else Consolas, on Windows, as Windows
Terminal and Visual Studio use; SF Mono on Apple systems). Fluent 2's web tokens name Consolas first
(`fontFamilyMonospace`), which the generic family reaches where Cascadia Mono is not installed.

## Metrics, motion and elevation

- Corner radius: `ControlCornerRadius` 4 (in-page controls, tooltips, bars), `OverlayCornerRadius` 8 (windows,
  flyouts, dialogs, teaching tips).
- Stroke 1; focus visual 2 + 1, margin 3 (`FocusVisualMargin="-3"`, `Button_themeresources.xaml` 167) unless the
  control's style sets another: checkbox, radio button and toggle switch -7,-3,-7,-3 (`CheckBox_themeresources.xaml` 275,
  `RadioButton_themeresources.xaml` 196, `ToggleSwitch_themeresources.xaml` 200), slider -7,0,-7,0
  (`Slider_themeresources.xaml` 184).
- Spacing (content-basics): 8 between buttons, 8 between a control and its header, 12 between a control and its
  label and between content areas, 16 from a surface's edge to text.
- Durations: `ControlFasterAnimationDuration` 83 ms, `ControlFastAnimationDuration` 167 ms,
  `ControlNormalAnimationDuration` 250 ms (`design/motion/timing-and-easing.md` 29-31), plus 333 ms from the motion
  page (`design/signature-experiences/motion.md` 89-90).
- Curves: fast-out-slow-in `cubic-bezier(0,0,0,1)` (entrances, direct exits), slow-out-fast-in `(1,0,1,1)` (gentle
  exits), point-to-point `(0.55,0.55,0,1)` (existing elements moving), linear for 83 ms opacity changes (`motion.md`
  89-93, `timing-and-easing.md` 46, 67).
- Elevation (layering page): control 2, card 8, tooltip 16, flyout 32, dialog and window 128. Shadows follow
  `DropShadowRecipe.h` (`GetDropShadowRecipe`): with `e = min(64, depth / 2)`, nothing below 2; up to 16 a directional
  shadow only, recipe blur `e`, offset `e / 2`, alpha `min(e / 100 + 0.06, 0.14)` light and 0.26 dark; above 16 also an
  ambient shadow, recipe blur `e / 3`, offset 2, with alphas 0.15 / 0.19 (light, ambient / directional) and 0.37 / 0.37
  (dark). The alphas are stored as bytes (`wu::Color{uint8_t(opacity * 255)}`, lines 150 and 153), so 0.14 is 35/255.
  `HWCompNodeWinRT.cpp` builds the composition shadows from the recipe with the blur radius plus 1 (lines 1703, 1715)
  and casts them from a shape 1 px smaller on every side than the element (`roundedRectSizeSmaller`, 1644-1649, with
  the element's own corner radii); Fuju does the same. How composition's `DropShadow.BlurRadius` maps to a Gaussian's
  standard deviation is not in the sources (`winrt-api` `dropshadow_blurradius.md` says only "the radius of the Gaussian
  blur"); Composition's Gaussian drop shadow sigma is a third of the blur radius (measured against Windows' rendered
  output rather than half, the CSS convention). Composition draws its shadows
  slightly lighter than a full-opacity Gaussian; Fuju does not reproduce that (see "Values that are our own").

## Controls

The basic controls, containers and scroll bars (`src/Fuju.Fluent/Controls`, `src/Fuju/Controls`, `src/Fuju/Layout/ScrollBar.cs`) take their
values from the same commit of `microsoft/microsoft-ui-xaml` (`104537a2`):

- `controls/dev/CommonStyles/<Control>_themeresources.xaml` for CheckBox, RadioButton, ToggleSwitch, ToggleButton,
  HyperlinkButton, RepeatButton, Slider, ScrollBar and ScrollViewer. The `*_perf2026.xaml` variants, which the
  repository also carries, were not used.
- `controls/dev/{ProgressBar,ProgressRing,TabView,Expander,RadioButtons}` (templates, theme resources and C++), and
  `ProgressRing/AnimatedVisuals/ProgressRing{Determinate,Indeterminate}.cpp` for the rings' Lottie timelines.
- `dxaml/xcp/dxaml/lib/*_Partial.cpp` for behaviour: keys, press or release, three-state order, drag rules
  (`ButtonBase`, `ToggleButton`, `CheckBox`, `RadioButton`, `ToggleSwitch`, `RepeatButton`, `Slider`, `RangeBase`,
  `ScrollBar`, `ScrollViewer`), `dxaml/xcp/components/controls/KeyDownUp/inc/*KeyProcess.h` and
  `dxaml/xcp/components/DependencyObject/DependencyProperty.cpp` for defaults (RepeatButton `Delay` 500 ms and
  `Interval` 33 ms; Slider `Maximum` 100, `SmallChange` 1, `LargeChange` 10, `StepFrequency` 1).
- `dxaml/xcp/dxaml/themes/generic.xaml`, high-contrast dictionary (lines 1970-3931), to resolve the
  `SystemControl*Brush` keys the controls' high-contrast dictionaries name into system colours (for example
  `SystemControlForegroundAccentBrush` is ButtonText, `SystemControlHighlightAccentBrush` Highlight,
  `SystemControlHyperlinkTextBrush` Hotlight, `SystemControlDisabledChromeDisabledHighBrush` GrayText).

**Control-family tokens.** Each control defines its own colour tokens (`CheckBoxTokens`, `RadioButtonTokens`,
`ToggleSwitchTokens`, `SliderTokens`, `ProgressTokens`, `ScrollBarColors`, `HyperlinkButtonStyles`, `ExpanderStyles`,
`TabViewStyles`, `SelectorBarStyles`, `SplitViewStyles`, `PagerControlStyles`) in a static class of its own, so that an application carries only the tokens of the controls it uses.
In light and dark a token aliases the global token WinUI's key references (it follows the accent and theme overrides
of that token); in high contrast it takes the system colour WinUI's high-contrast dictionary gives that key, which
often differs from the global token's own high-contrast role (`ColorToken.DefineAlias`).

| Control | Geometry | States and motion |
|---|---|---|
| CheckBox | box 20, radius 4, stroke 1; label 8 after, top 5; row min 32 x 120; glyph `Glyphs.Checkmark` / `Dash` (the official 12 px icons) drawn 15 px wide, centred: 9.4 px span at a 1.25 px stroke (WinUI's check spans (5.35,10.57)-(8.47,13.68)-(14.70,7.40) of the box at stroke 1.225, its dash (6.40,9.96)-(13.64,9.96)) | fill/stroke/glyph per value and state, instant; the check draws on in 317 ms `0.55,0,0,1` (trim end) and off in 67 ms `0.167,0.167,0.833,0.833` (trim start), none to or from indeterminate (`AnimatedAcceptVisualSource`) |
| Radio button | circle 20, stroke 1; dot 12 (CheckGlyph); label 8 after, top 6; cell 32 high | dot 14 hover, 10 pressed, 14 disabled, 250 ms `0,0,0,1`; unselected pressed dot 4 to 10 in 167 ms |
| Toggle switch | track 40 x 20 radius 10; knob 12, 14 hover, 17 x 14 pressed, centre 9.5 into a 20 slot; travel 20; label 12 after; rows 10 above and below; min width 154 | knob size 83 ms `0,0,0,1` (250 disabled); off track colours 83 ms linear; the knob travels with `RepositionThemeAnimation` (lines 376-425), Windows' `TAS_REPOSITION`, 367 ms `0.1,0.9,0.2,1` |
| Toggle, hyperlink, repeat buttons | `ButtonPadding` 11,5,11,6 + border 1; radius 4 | background 83 ms (`BrushTransition`); toggle checked = accent button; hyperlink accent text, subtle fills, no underline (`HyperLinkButton_Partial.cpp` 207: underlined only in high contrast when `HyperlinkUnderlineVisible` is False; the high-contrast underline is not reproduced) |
| Icon buttons (ours) | icon 16 + padding 8 + border 1: a 32 square. WinUI has no icon-only button: an icon in a `Button` gets `ButtonPadding`, 40 x 29. 32 is Fluent 2's medium icon-only button and about the height of a button with a label | as the standard, subtle and toggle buttons; the name is the accessible name and the tooltip |
| Slider | 32 across; track 4 (HC 2), radius 2; thumb 18 laid out, 22 drawn, radius 11, elevation border; dot 12 x 0.86 / 1.167 / 0.71 | colours instant; dot scale per the thumb's own state: 250 ms into PointerOver and Pressed, 167 ms into Normal and Disabled, `0,0,0,1` (`Slider_themeresources.xaml` 206-250) |
| Progress bar | 3 high, radius 1.5; track 1, radius 0.5 | indeterminate: 40 % bar -0.4W to 1.2W over 0-1.5 s, 60 % bar -0.9W to 0.996W over 0.75-2 s, `0.4,0,0.6,1`, 2 s loop; a new value slides over Windows' `TAS_REPOSITION` (367 ms `0.1,0.9,0.2,1`; `ProgressBar.xaml` 20-22 `RepositionThemeAnimation`); paused / error colours (Caution / Critical) in 167 ms |
| Progress ring | 32 (min 16); indeterminate r 0.4375 S, stroke 0.09375 S; determinate r 0.4425 S, stroke 0.083 S | indeterminate 2 s: rotation 0-450-900 deg, head to 180 deg then tail, `0.167,0.167,0.833,0.833`; determinate increase linear 2 s per ring, decrease instant |
| Scroll bar | 12 thick, 1 in from the edges; arrows 12 long (8 px glyph box, 4 padding; the official 12 px carets drawn in a 14 px box on its centre, WinUI's footprint); thumb min 30; fill 2 collapsed, 6 expanded, 3 from the outer edge, radius half the width; track radius 6 | show at once; hide 2 s after activity (83 ms fade); expand 400 ms after the pointer rests (83 ms extras, 167 ms width `0,0,0,1`); contract 500 ms after it leaves; arrows 16 px, repeat 50 ms after 500 ms |
| TabView | strip 8 + 32; tab width (W - 8) / n in 100-240; padding 8,3,4,3 (8,3,8,3 without close); icon 16, 10 before the header (0 in a compact tab); close 32 x 24 radius 4; separators 1 x 16; selected top radius 8, border 1,1,1,0 | colours instant; scroll 50 px per click, repeat 100 ms after 50 ms |
| Expander | header min 48, padding start 16, chevron 32 with 20 before and 8 after, glyph 12; content padding 16, border 1,0,1,1 | expand 333 ms `0,0,0,1` from -height; collapse 167 ms `1,1,0,1`; chevron (`AnimatedChevronUpDownSmallVisualSource`, 48-unit design): pressed, nudged 2 units against its direction in 150 ms `0.167,0.167,0,1`; flip 317 ms from a press (8 units along its direction in 83 ms, `0.85,0,0.45,1` down or `0.85,0,0.75,1` up; a 180 degree turn over the next 167 ms `0.167,0.167,0,1`; back to the centre by 317 ms `0.35,0,0,1`), 483 ms without one (the nudge first, 167 ms) |
| Settings card as an item of a settings expander | min 52, 8 above and below, no border or corners (the Toolkit's `SettingsExpander.xaml`); start 52 and end 64 (clickable: 16), ours, which line up with the header's text after a 20 px icon and its inline content, as the Toolkit's 58 and 44 do with its own header | as the settings card |

**Smooth scrolling.** WinUI's `ScrollPresenter` times an animated `ScrollTo`/`ScrollBy` as `clamp(5 ms x distance,
50, 1000)` (`s_offsetsChangeMsPerUnit` 5, `s_offsetsChangeMinMs` 50, `s_offsetsChangeMaxMs` 1000 in
`controls/dev/ScrollPresenter/ScrollPresenter.h` 69-71; the clamp in `ScrollPresenter.cpp` 3269) with one key frame
inserted without an easing function (3268); Fuju uses cubic ease-out (`0.33, 1, 0.68, 1`). Discrete mouse-wheel
notches use `IPlatform.WheelScrollProfile` (inverse-delta duration scaling and C1 velocity-preserving cubic Hermite
deceleration matched to Windows Edge impulse, macOS short crisp wheel, and Linux GTK4 cubic ease-out), while
trackpads pass precise pixels directly with system momentum.

**Text.** `TextControlThemeMinHeight` 32 and `TextControlThemeMinWidth` 64 (`dxaml/xcp/dxaml/themes/generic.xaml`
96-97, 2875-2876, 4021-4022); `TextControlThemePadding` 10,5,6,6 (`Common_themeresources.xaml` 12, overriding
generic.xaml's 10,3,6,6); `TextControlBorderThemeThicknessFocused` 1,1,1,2 (lines 11, 25) and 2 in high contrast (line
39, not reproduced: a style's border widths do not vary by theme). Inline links are underlined at rest and, because
`Hyperlink_themeresources.xaml` sets `HyperlinkUnderlineVisible` False (line 20), not under the pointer or pressed
except in high contrast (`CHyperlink::UpdateUnderline`, `Hyperlink.cpp` 669). Selectable text is not a Tab stop: Fuju's
own choice, not a WinUI value.

**Glyphs.** The controls draw `Fuju.Glyphs` where WinUI draws Segoe Fluent Icons: CheckBox E73E / E9AE, Expander
E70D / E70E, TabView E711 (`Clear`, 12 px) and EDD9 / EDDA (`CaretStart` / `CaretEnd`, 8 px), ScrollBar EDDB, EDDC, EDD9,
EDDA (8 px), TextBox E894 (`Clear`) and PasswordBox F78D (`Reveal`) at 12 px (`TextBoxIconFontSize`,
`PasswordBoxIconFontSize`), InfoBar F13F / F13E / F13C / F13D on F136 (the badges, 16 px). Every glyph is an icon of
Microsoft's Fluent UI System Icons (1.1.347), generated by `tools/icons/fluent-icons.cs` at the size WinUI draws it; the
doc comment of each names its official file and the Segoe glyph it stands for. Microsoft documents no mapping between
the two sets: the pairs are by name and metaphor. The open set's carets fill half their box where the Segoe carets fill
most of their em, so they are drawn in a 14 px box where WinUI's glyph is 8 px. The animated check and chevron take
only their timings from WinUI's Lottie sources (`controls/dev/AnimatedIcon/AnimatedVisuals/AnimatedAcceptVisualSource.cpp`,
`AnimatedChevronUpDownSmallVisualSource.cpp`: the markers and key frames of the segments named in the table); their
moving frames stroke the centre lines `Glyphs.CheckmarkLine` and `ChevronDownLine`, which the generator derives from the
official outlines (each is a polyline stroked 1 unit wide with round caps and joins), so the last moving frame is the
glyph at rest to within a level. The chevron turns about `Glyphs.ChevronTurnCentre`.

The TabView's concave 4 px "ears" are the paths of `TabView.xaml`'s `LeftRadiusRenderArc` and `RightRadiusRenderArc`
(4 x 4, bottom-aligned, 4 px outside the selected item, `TabViewBorderBrush`). The selected item's background flare under
them is `SelectedBackgroundPath` (`TabViewItemHeaderBackgroundSelected`), whose geometry `TabViewItem.cpp`'s
`UpdateTabGeometry` builds: the tab's rounded top (`OverlayCornerRadius`, 8) widened by 4 px either side in its bottom
4 px, each side curving out concavely (`a 4,4 0 0 0 4,-4` and `a 4,4 0 0 0 4,4`, centred 4 px outside the item, 4 px above
its bottom). The header fills the tab itself; `TabViewBase` draws the two corner pieces outside it, under the ears, which
outline them, as well as the 1 x 16 px separators between unselected tabs. Not reproduced: WinUI's selected item has its side borders 1 px outside the item (`TabContainer` margin
-1,0,-1,1) and fading out over the bottom 4 px (`TabViewSelectedItemBorderBrush`), where Fuju's are inside the item and
run to its bottom.

**Reproduced details:** the scroll bar arrows' pressed scale (`ScrollBarButtonArrowScalePressed`, `0.875`) and pointer-over
and pressed colours (`ScrollBarColors.ArrowPointerOver`, `ArrowPressed`) are implemented (`ScrollBarArrowTests`). The
radio button's ellipses are drawn as rounded quads, which are exact circles.

## Overlays

The overlay controls (`src/Fuju/Controls/{Flyout,ToolTip,Menu}.cs`, `src/Fuju.Fluent/Controls/{ComboBox,ContentDialog,InfoBar,Toast,KeyedTabView}.cs`) take
their values from the same commit `104537a2`:

- `controls/dev/CommonStyles/{ToolTip,FlyoutPresenter,MenuFlyout,ContentDialog}_themeresources.xaml`,
  `controls/dev/ComboBox/ComboBox_themeresources.xaml`, `controls/dev/InfoBar/InfoBar{.xaml,_themeresources.xaml,.cpp,Panel.cpp}`,
  `controls/dev/TabView/TabView{.xaml,_themeresources.xaml,.cpp}` and `controls/dev/Materials/Acrylic/AcrylicBrush_themeresources.xaml`.
- `dxaml/xcp/dxaml/lib/{ToolTip,ToolTipService,FlyoutBase,MenuFlyout,MenuFlyoutPresenter,MenuFlyoutItem,MenuFlyoutSubItem,ComboBox,ContentDialog}_Partial.cpp`
  for behaviour: tooltip delays and placement, flyout placement and focus, menu focus cycling, the drop-down's placement
  over the selected item and its keys and text search, the dialog's keys, focus and result.

| Control | Geometry | States and motion |
|---|---|---|
| Acrylic (flyouts, menus, drop-downs, tooltips) | the system material behind the presenter (see "Materials" below); where the platform shows none, `AcrylicInAppFillColorDefaultBrush`'s `FallbackColor`: `#F9F9F9` light, `#2C2C2C` dark, Window in HC | — |
| Flyout | padding 16,15,16,17; width 96-456, height 40-758; radius 8; border 1 `SurfaceStrokeColorFlyout` (2 in HC: drawn 1); 4 px from the target; depth 32 | enters 50 px from the target (`g_entranceThemeOffset`): `PopupThemeTransition`, timed by Windows' `TAS_SHOWPOPUP`: slide 367 ms `0.1,0.9,0.2,1`, opacity 0 to 1 over 83 ms after 83 ms, linear (see "Theme animations") |
| Tooltip | padding 9,6,9,8; max width 320; 12 px text, wraps; radius 4; depth 16 | opens after 2 x 400 ms (pointer, keyboard), 1 x within 200 ms of the last closing (the "1.5x" cast to an integer); above a 40 x 40 square at the pointer or the owner grown by 12; fades in over 167 ms, linear (`FadeInThemeAnimation`, `TAS_FADEIN`); no timeout (`SPI_GETMESSAGEDURATION` is read but unused); the hover time is the system's (`SPI_GETMOUSEHOVERTIME`, `ToolTipService_Partial.cpp` 1807) |
| Menu | presenter padding 0,2,0,2, min 96 x 32; item margin 4,2,4,2, padding 11,4,11,5 (narrow), radius 4, 14 px text; check / icon columns 28; accelerator 12 px, 24 after; chevron 12, 24 after; separator 1 px with 1 above and below, full width; header (WinUI has none: Fluent 2's `MenuGroupHeader`, `react-menu`'s `useMenuGroupHeaderStyles.styles.ts` at `microsoft/fluentui` commit `bf336f64`) 12 px semibold, 32 high, centred, `colorNeutralForeground3` as `TextFillColorSecondary`, starting where an item's content starts | subtle fills per state, Highlight in HC; submenu open and close delay: the user's `MenuShowDelay` (`CascadingMenuHelper.cpp` 74-96), else 400 (`DefaultMenuShowDelay`, `MenuFlyout_Partial.h` 13); enters with `MenuPopupThemeTransition`'s slide, 250 ms `0,0,0,1`, without a fade (`s_OpenDuration`; the slide distance, half the menu's height under a clip in WinUI, is 50 px here) |
| Drop-down | box: padding 12,5,0,7, chevron 12 at 14 from the end, min 64 x 32; list: items 32 high, 2 px apart (margin 5,2,5,2), padding 11,5,11,7, radius 3, list margin 0,4, max 504 high; pill 3 x 16 radius 1.5 accent, 0.625 of its height while pressed (167 ms `0,0,0,1`) | over the box with the selected item's middle on the box's middle; appears at once, opaque, as `SplitOpenThemeAnimation` makes it (its 250 ms `0,0,0,1` growing clip, `SplitOpenThemeAnimation_Partial.h`, is not reproduced); closes with a fade over the last 83 of 167 ms (`SplitCloseThemeAnimation_Partial.h`); text search continues within 1 s (`ComboBox::HasSearchStringTimedOut`) |
| Dialog | width 320-548, height 184-756; radius 8; border 1; content padding 24 with a 1 px separator; title 20 semibold, 12 above the content; commands padding 24, gap 8; depth 128 | shows: scale 1.05 to 1 in 250 ms `0,0,0,1`, opacity 83 ms linear; hides: scale to 1.05 in 167 ms, opacity 83 ms (`ContentDialogOpenCloseThemeTransition_Partial.h`, `LayoutTransition_partial.cpp` 2350-2410: confirmed) |
| Info bar | min height 48; padding start 16; icon 16 at 0,16,14,16; title semibold 14; message 12 after (row) or 4 below (stacked); action 16 after or 12 below; close 38 x 38 at 5; radius 4; border 1 `CardStrokeColorDefault` | shows and hides at once (`InfoBar.xaml` has no transitions: confirmed) |
| TabView (keyed) | add button 32 x 24, radius 4, 12 px plus, 3 px after the tabs | dragged tab at 80 % opacity; a drag starts beyond twice the system's drag threshold (`TabViewItem::IsOutsideDragRectangle`, `SM_CXDRAG` x `c_tabViewItemMouseDragThresholdMultiplier` 2); tabs that make room or change places slide there (`FluentMotion.PointToPoint`), a new one fades in (`FluentMotion.ControlFaster`) |

**Theme animations.** WinUI's theme transitions and animations (`PopupThemeTransition`, `FadeInThemeAnimation`,
`ReorderThemeTransition`, `EntranceThemeTransition`, ...) carry no timings of their own: `ThemeGenerator.cpp` (727-728)
opens uxtheme's `Animations` and `timingfunction` classes and reads each storyboard with `GetThemeAnimationTransform`
(`WinTheme.cpp`). The timings are therefore Windows 11's own (ids from the SDK's `vsanimation.h`):

| Storyboard (target) | Transforms |
|---|---|
| `TAS_SHOWPOPUP` 18 (1) | translate 367 ms `0.1,0.9,0.2,1` from the caller's offset; opacity 0 to 1 from 83 ms for 83 ms, linear |
| `TAS_HIDEPOPUP` 19 (1) | opacity to 0 over 83 ms, linear |
| `TAS_FADEIN` 4 / `TAS_FADEOUT` 5 (1) | opacity over 167 ms, linear |
| `TAS_REPOSITION` 3 (1) | translate 367 ms `0.1,0.9,0.2,1`; stagger 33, cap 250 |
| `TAS_ADDTOGRID` 8 | added (1): scale 0.9 to 1 and opacity 0 to 1 from 166 ms for 333 ms, scale `0.1,0.9,0.2,1`, opacity linear; affected (2-4): translate 400 ms `0.1,0.9,0.2,1` |
| `TAS_DELETEFROMGRID` 9 | deleted (1): scale to 0.9 and opacity to 0 over 100 ms, scale `0.11,0.5,0.24,0.96`; remaining (2): translate 333 ms, (3-4) 400 ms, `0.1,0.9,0.2,1` |
| `TAS_ENTERPAGE` 32 (1) | translate and opacity 667 ms `0.1,0.9,0.2,1`; stagger 35, cap 333 |
| `TAS_POINTERDOWN` 20 / `TAS_POINTERUP` 21 (1) | scale to 0.975 / back to 1 over 167 ms `0.1,0.9,0.2,1` |

Other popups time their transitions with constants in the sources: `MenuPopupThemeTransition` (250 ms open,
`cubic-bezier(0,0,0,1)`; 83 ms opacity, of the menu only on closing), `SplitOpenThemeAnimation` (250 ms,
`0,0,0,1`, opaque at once; faceplate to 0.5 over 83 ms) and `SplitCloseThemeAnimation` (167 ms, its opacity over the
last 83 ms), `PickerFlyoutThemeTransition` (250 / 167 ms), `ContentDialogOpenCloseThemeTransition` (above). Popups
(`Flyout`, `Menu` and `ToolTip`) also play their closing fades (`TAS_HIDEPOPUP` / 83 ms menu and flyout fade, and 167 ms
tooltip `TAS_FADEOUT`), forwarding pointer input to the owner while fading (`PopupCloseAnimationTests`). Application theme transitions (`AppTheme.Transition`) default to a 250 ms `FastOutSlowIn` light/dark/accent colour
cross-fade (`WindowHost` ping-pong blend buffers, `ThemeTransitionTests`; high contrast and reduced motion always snap,
and setting `AppTheme.Transition = default` makes theme changes instant).

Severity colours of the info bar are the `SystemFillColor{Attention,Success,Caution,Critical}` and their `*Background`
keys; the icon is WinUI's coloured circle (U+F136) under a glyph (U+F13F, F13E, F13C, F13D) as the official badges
(`Glyphs.InfoBadge`, `SuccessBadge`, `WarningBadge`, `ErrorBadge`: the circle with the symbol cut out) in the severity's
colour over a 12 px disc in `TextFillColorInverse`, which shows through the cut-out. Toasts are in their own section below.

## System settings

Where WinUI reads a user setting of Windows instead of a constant, Fuju reads the same setting through the platform's
appearance report (`SystemAppearance`, re-read on every `WM_SETTINGCHANGE` on Windows and on the portal's
`SettingChanged` on Linux), and falls back to WinUI's own default where a platform has no such setting. iOS, Android and
the web report none of the first three; the fallback applies there:

| Setting | Windows | macOS | Linux | Fallback | Used by |
|---|---|---|---|---|---|
| `HoverTimeMilliseconds` | `SPI_GETMOUSEHOVERTIME` (`ToolTipService_Partial.cpp` 1807) | no documented setting found | none (GTK's `gtk-tooltip-timeout`: "Deprecated since: 3.10. This setting is ignored", docs.gtk.org) | 400 (`DEFAULT_SPI_GETMOUSEHOVERTIME`) | tooltip delay, 2x |
| `MenuShowDelayMilliseconds` | `SPI_GETMENUSHOWDELAY` (WinUI reads `MenuShowDelay`, `CascadingMenuHelper.cpp` 74-96) | none | none (`gtk-menu-popup-delay`: deprecated since 3.10 and ignored, docs.gtk.org) | 400 (`DefaultMenuShowDelay`) | submenu open and close delay |
| `CaretBlinkMilliseconds` | `GetCaretBlinkTime`, 0 when `SM_CARETBLINKINGENABLED` is off (`TextBoxHelpers.cpp` 55-90) | no documented setting found | GNOME `cursor-blink-time` / 2 ("Length of the cursor blink cycle", default 1200, `org.gnome.desktop.interface.gschema.xml`), 0 when `cursor-blink` is off; read through the settings portal | 500 (`DEFAULT_TEXTBOX_BLINK_TIME`) | the caret |
| drag threshold | `SM_CXDRAG` (`IPlatformDragDrop.DragThreshold`) | 4 pt (Fuju's own; iOS too) | Wayland: KDE's `StartDragDist`, else GNOME's `drag-threshold`, through the portal; X11: XSETTINGS `Net/DndDragThreshold` | 8 (Linux); Android: the system's touch slop | tab reordering, 2x (`TabViewItem.cpp` 466-478) |

Not read, though WinUI reads them: `SPI_GETMESSAGEDURATION` (WinUI computes a tooltip show duration from it and then
does not use it), `SPI_GETCARETWIDTH` (the caret's width; the text code's own), `SPI_GETHANDEDNESS` and
`SPI_GETMENUDROPALIGNMENT` (flyout placement for touch and left-handed users), `GetDoubleClickTime` and
`SM_CXDOUBLECLK` (the table's double-click; click counts come from the platform). WinUI also stops the caret blinking
after 5 s (`TextSelectionSettings.cpp` 39, `m_rCaretBlinkTimeout`, rounded down to whole periods); Fuju's caret blinks
for as long as it is shown.

## Toast

WinUI has no toast control. Two sources:

- **G**, the written guidance: Fluent 2's Toast usage page,
  <https://fluent2.microsoft.design/components/web/react/core/toast/usage>. The page carries no version; the sentences used
  are quoted below.
- **I**, the official implementation: Fluent UI React v9, `microsoft/fluentui` at
  `bf336f64eef56dee2760a3d9b5a5a6ae06280d00`, `packages/react-components/react-toast/library/src`
  (`state/vanilla/createToaster.ts`, `state/vanilla/getPositionStyles.ts`, `components/Toaster/useToasterStyles.styles.ts`,
  `components/ToastContainer/{useToastContainer.ts,useToastContainerStyles.styles.ts,renderToastContainer.tsx}`,
  `components/Toast/useToastStyles.styles.ts`, `components/ToastTitle/{useToastTitle.tsx,useToastTitleStyles.styles.ts}`),
  `react-motion-components-preview/library/src/components/Collapse/Collapse.ts`,
  `react-motion/library/src/motions/motionTokens.ts`, `react-motion/library/src/hooks/useAnimateAtoms.ts`, and the
  web tokens in `packages/tokens/src` (`alias/lightColor.ts`, `alias/darkColor.ts`, `global/borderRadius.ts`).

Where G and I differ, G wins.

| What | Fuju | Source | G and I |
|---|---|---|---|
| Duration | 7 s | G: "toast will time out after seven seconds" | **differ**: I defaults `timeout: 3000` |
| Pause on hover | yes; the timer keeps the time it had left | G: "pause the timer by hovering over the toast" | **differ** on paper: I documents `pauseOnHover` default `false`, but `useToastContainer.ts` pauses on every `mouseenter` and resumes on `mouseleave` regardless, so in practice they agree |
| When the timer starts | when the entrance has finished | I: `onMotionFinish` calls `play()` | G silent |
| How many at once | 4; the rest queue in order and show as slots free | G: "Don't show more than four toasts in a toaster" | **differ**: I's `limit` defaults to unlimited (a story uses 3); I's queue (`createToaster.ts`) |
| Order | newest at the edge, older pushed towards the centre | G: "New toasts always appear at the edge"; I renders bottom positions in arrival order | agree |
| Gap | 16 | G: "keep 16 pixels of space between them"; I: `marginTop: 16px` | agree |
| Placement | bottom end | I: `position: 'bottom-end'` | G: "usually the top-right or bottom-right" |
| Edge offsets | 20 from the end edge, 16 from the bottom | I: `getPositionStyles.ts`, `horizontal = 20`, `vertical = 16` | G silent |
| Width | 292 | I: the toaster's `width: 292px` | G silent |
| Surface | padding 12, radius 4, 1 px border, card depth (8) | I: `padding: 12px`, `borderRadiusMedium` (4px), `colorTransparentStroke`, `shadow8` | G silent |
| Content | 16 px icon, 2 px down, 8 px after; the message 14 / 20 semibold (`BodyStrong`); close button 12 px after | I: `ToastTitle` media `paddingTop: 2px`, `paddingRight: 8px`, `fontSize: 16px`; root 14 / 20 semibold; action `paddingLeft: 12px` | G silent |
| Entrance | the space opens over 200 ms, then the toast fades in over 400 ms, both `cubic-bezier(0.33,0,0.67,1)` | I: `CollapseDelayed` (`sizeDuration` `durationNormal` 200, `opacityDuration` `durationSlower` 400, `staggerDelay` 200, `curveEasyEase`) | G silent |
| Exit | fades out over 400 ms, then the space closes over 200 ms | I: `CollapseDelayed` (`exitOpacityDuration` 400, `exitStaggerDelay` 400, `exitSizeDuration` 200) | G silent |
| Reduced motion | entrance and exit immediate | I: a motion atom's reduced form lasts 1 ms (`useAnimateAtoms.ts`) | G silent |
| Keyboard | never focused | G: "toasts that don't include actions won't receive keyboard focus" | I makes every toast a Tab stop (`tabIndex: 0`) |
| Announcement | polite for information, assertive otherwise | G: "All feedback states except info have an assertive aria-live"; I: `intentPolitenessMap` | agree |
| Close button | only when asked for | G: "Include the Close button ... only if they can find that information again elsewhere" | I has none of its own |

Colours. I draws the toast with Fluent's web tokens; Fuju's theme has WinUI's. Each web token is replaced by the WinUI
token of the same role, which is Fuju's own mapping (see "Values that are our own"): `colorNeutralBackground1`
(#FFFFFF, #292929) by `SolidBackgroundFillColorQuarternary` (#FFFFFF, #2C2C2C, the nearest solid background);
`colorNeutralForeground1` by `TextFillColorPrimary`; the intent icon colours `colorNeutralForeground2`,
`colorStatusSuccessForeground1`, `colorStatusWarningForeground1`, `colorStatusDangerForeground1` by
`TextFillColorSecondary`, `SystemFillColorSuccess`, `SystemFillColorCaution`, `SystemFillColorCritical`; the action's
`colorBrandForeground1` by `AccentTextFillColorPrimary`; the transparent border stays transparent. In high contrast,
as I's own high-contrast tokens do, the surface is Window, the text and border WindowText (`hcCanvas`, `hcCanvasText`);
the icons take Highlight, as the info bar's do. The toast is not tinted by its severity (the info bar is): I tints only
the icon. I's icons are `InfoFilled`, `CheckmarkCircleFilled`, `WarningFilled` and `DiamondDismissFilled`: `Glyphs.ToastInfo`,
`ToastSuccess`, `ToastWarning` and `ToastError`, generated from the official 20 px drawings (Fluent UI's resizable icons
are the 20 px ones) and drawn 16 px wide in the intent's colour.

Reproduced (`ToastFocusPauseTests`): timers pause on hover, while focus is inside the
toast stack, and while the window is blurred (`_windowBlurred`); pressing `Delete` or `Escape` when focus is inside a
toast dismisses it. Not reproduced: I's clipping of the toast while its space opens (it is transparent then, so
nothing shows).

## Data controls

The table and the tree (`src/Fuju/Controls/TableView*.cs`, `TreeView*.cs`, `DataStyles.cs`, `TreeViewStyles.cs`) take their values
from the same `microsoft-ui-xaml` commit (`104537a2`). WinUI has a table there, `TableView` (`controls/dev/TableView`,
with `controls/dev/CommonStyles/TabularSurfaces_themeresources.xaml`, `controls/dev/SortIndicator` and
`controls/dev/ResizeGripper`), so the table follows it rather than ListView or Fluent UI's web table.

**TreeView** (`controls/dev/TreeView/TreeViewItem.xaml`, `TreeView_themeresources.xaml`, `TreeView.idl`, `TreeViewItem.cpp`):

| What | Value | Source |
|---|---|---|
| Item height | 28 min + 2 + 2 backplate margin = 32 | `TreeViewItemMinHeight`, `TreeViewItemPresenterMargin` 4,2 |
| Backplate | inset 4 at the sides, 2 above and below; `ControlCornerRadius` 4; padding 0,3,0,5; content min 20 | `TreeViewItemPresenterMargin`, `…PresenterPadding`, `…ContentHeight` |
| Indentation | 16 per level | `TreeViewItem::UpdateIndentation` (`depth * 16`) |
| Chevron | 12 box with 14 padding each side (40); glyph 8; E76C collapsed (`Glyphs.ChevronEnd`), E70D expanded (`Glyphs.ChevronDown`); hidden for a leaf | `ExpandCollapseChevron` `Padding="14,0"`, `CollapsedGlyph` `Width="12"`, `GlyphSize`, `GlyphOpacity` |
| Fills | transparent; `SubtleFillColorSecondary` hover; `…Tertiary` pressed; selected `…Secondary`, hover `…Tertiary`, pressed `…Secondary`; disabled `SubtleFillColorDisabled` | `TreeViewItemBackground*` |
| Text and chevron | `TextFillColorPrimary`; `…Secondary` pressed; `…Disabled` | `TreeViewItemForeground*`, `GlyphBrush` |
| Selection indicator | 3 × 16, `RadiusX="2"` (drawn 1.5, half the width), `AccentFillColorDefault`; disabled `TextFillColorDisabled` | `SelectionIndicator`, `TreeViewItemSelectionIndicatorForeground*` |
| Drop indicator | 2 px insertion line with 6 px start cap (`Before`/`After`) or 2 px `ControlCornerRadius` 4 backplate outline (`Into`), `AccentFillColorDefault` | `DropIndicator` (`TreeViewStyles.DropIndicator`) |
| High contrast | Window fill, ButtonText text, Highlight under the pointer and selected, 1 px border | the HighContrast dictionary |
| Keys | Left/Right collapse, parent, expand, first child, mirrored | `TreeViewItem::HandleExpandCollapse` |
| Motion | rows added or removed by expanding and collapsing appear and go at once | `TreeView.xaml` sets `ItemContainerTransitions` to `ContentThemeTransition`, `ReorderThemeTransition`, `EntranceThemeTransition IsStaggeringEnabled="False"`; in `dxaml/xcp/dxaml/lib/LayoutTransition_partial.cpp` Reorder runs only in reorder contexts, Content only in a content-transition context, Entrance only in the Entrance context (the first layout, `ItemsControl_Partial.cpp`), so none runs for an add or a delete |

Not reproduced: the Entrance of the rows a tree starts with (`EntranceThemeTransition`, from `FromVerticalOffset` 28
below, `DependencyProperty.cpp`, over Windows' `TAS_ENTERPAGE` storyboard, which uxtheme reports on Windows 11 26H2 as
translate and opacity over 667 ms, `cubic-bezier(0.1,0.9,0.2,1)`): Fuju's list gives no entrance to the rows it starts
with, and rows reordered through `.OnReorder(...)` snap to their new positions without a `ReorderThemeTransition`.

**TableView** (`controls/dev/TableView/{TableView.xaml,TableView_themeresources.xaml,TableViewFallbackMetrics.h,TableView.idl,TableView.cpp,TableView_Keyboard.cpp,TableView_Sort.cpp,TableViewRow.cpp,TableViewColumnHeader.cpp}`;
the light and dark values of the `TabularSurface*` brushes are literal colours whose comments name the WinUI token each
mirrors; Fuju uses that token):

| What | Value | Source |
|---|---|---|
| Row height | 32 | `TableViewRowMinHeightMedium` (`Density` `Standard`; 24 compact, 40 comfortable) |
| Cell padding | 12 at the sides (12,6,12,6; text 12,5,12,7) | `TableViewCellPaddingMedium`, `TableViewCellTextPaddingMedium` |
| Header | 32 high (padding 12,6,12,6 around a 20 px line), 14 px, normal weight | `TableViewHeaderCellPaddingMedium`, `TableViewHeaderFontSize`, `TableViewHeaderFontWeight` |
| Header text | `TextFillColorSecondary`; high contrast WindowText, ButtonText when sortable, HighlightText under the pointer and pressed | `TabularSurfaceHeaderForeground*`, `HighContrastSortable`, `HighContrastPointerOver` |
| Header fill | none at rest and under the pointer (`PointerOver` sets nothing), `SubtleFillColorTertiary` pressed; only sortable headers change state; high contrast ButtonFace, Highlight under the pointer and pressed | `TabularSurfaceHeaderBackgroundPressed`, `…Sortable`, `…PointerOver`; `TableViewColumnHeader::UpdateVisualStates` |
| Sort indicator | 16 px, `TextFillColorPrimary` (WindowText), at the header's end inside its padding, 4 px before it; the glyph is Fluent System Icons' Arrow Sort Up Lines 16 (the path in `SortIndicator.xaml`), flipped for descending, which is Arrow Sort Down Lines: `Glyphs.SortAscending` / `SortDescending` | `SortIndicatorSize`, `SortIndicatorGlyphSize`, `SortIndicatorForeground`, `PART_SortIndicatorHost` (`Padding="4,0,0,0"`, `HorizontalAlignment="Right"`) |
| Row backplate | inset 3,2,3,2 above the grid line, radius 4; transparent, `SubtleFillColorSecondary` hover, `…Tertiary` pressed; selected `…Secondary`, hover `…Tertiary`, pressed `…Secondary` | `PART_RootBorder`, `TableViewSelectionIndicatorMargin`, `TabularSurfaceRowBackground*` |
| Selection indicator | a 1 px `AccentFillColorDefault` outline of the backplate; disabled `AccentFillColorDisabled` | `PART_SelectionIndicator` (`BorderThickness="1"`), `TabularSurfaceSelectionIndicator*Brush` |
| Row text | `TextFillColorPrimary` in every state; disabled `TextFillColorDisabled` | `TabularSurfaceRowForeground*` |
| High contrast rows | Window fill and WindowText in every state; the outline Highlight under the pointer, pressed and selected, ButtonText when selected and under the pointer or pressed, GrayText selected and disabled | `HighContrastPointerOver`, `…Pressed`, `…Selected`, `…SelectedPointerOver`, `…SelectedPressed` |
| Grid lines | 1 px under each row, at each body cell's end edge (not the last one where it meets the edge), under the header, and a 1 px outer border rounded 4; `DividerStrokeColorDefault`, GrayText in high contrast | `GridLinesVisibility` default `All`; `TableViewRow::RefreshGridLines` (`s_verticalThickness` 0,0,1,0); `PART_HeaderGridLine`; `TableView` `BorderThickness` 1, `CornerRadius` `ControlCornerRadius`; `TabularSurfaceGridLineBrush`, `…HeaderSeparatorBrush`, `…OuterBorderBrush` |
| Resize gripper | 8 px at the header cell's end edge; its 1 px line (`ControlStrongStrokeColorDefault`, Highlight in high contrast) at its end edge only while pressed; double-click fits the column | `TableViewResizeGripperWidth`, `gripperVisual.HorizontalAlignment(Right)` (`TableView.cpp`), `ResizeGripper.xaml` states, `ResizeGripperSeparatorThickness`, `ResizeGripperSeparatorBrush`, `TableView::AutoFitColumn` |
| Keyboard resizing | `Alt`+Left/Right, 8 px, 32 with `Shift`, mirrored | `TableView::TryHandleHeaderColumnResizeKey`, `ResizeGripper::TryKeyboardStep`, `c_defaultKeyboardIncrement` 8, `c_largeIncrementMultiplier` 4 |
| Column minimum | 20 | `TableViewColumn.MinWidth` default (`TableView.idl`) |
| Focus visual | the system focus visual at the cell's bounds (margin 0) | `TableViewFocusVisualMargin` |

The double-click that fits a column is the click count the platform puts on the pointer event; WinUI reads
`GetDoubleClickTime` and `SM_CXDOUBLECLK` for the gripper itself (`TableView::DoubleClickSlop`), so a platform whose
click count follows the system's double-click time and distance matches it.

Differences from WinUI that remain (see "Values that are our own" for the ones that are Fuju's own):

- Sorting. WinUI's `TableView` sorts one column (`ApplySingleColumnSortState`, "v1 is single-column sort") and its default
  `SortCycle` is `AscendingDescending`: unsorted, ascending, descending, ascending (`TableView::ToggleSortDirection`).
  Fuju cycles ascending, descending, unsorted, and `Shift` adds a column with its priority shown beside the indicator.
- The keyboard model. WinUI's body navigation is two-level (the treegrid pattern: focus enters a row; Right drills
  into its first cell; Left from the first cell comes back to the row) and the table is one Tab stop whose entry lands
  on the header row. Fuju moves by cell (`focusMode` `cell`, Fluent UI's model) and enters the header with Up from the
  first row.
- Reproduced: the selection indicator's 83 ms linear fade-in (`Selected` storyboard); the
  header's 4 px top outer corner radii (`TableViewHeaderLeftCornerRadius` and its siblings, including RTL); and
  leaving out the row's bottom grid line on the last row where it meets the table's bottom edge
  (`SetTerminalGridLineSuppression`).
- Not reproduced: the vertical padding of cell text (5 above, 7 below: Fuju centres a cell's content in the row);
  the densities other than `Standard`; grouping, editing and column reordering (`Ctrl`+`Shift`+arrows).

## Materials

Which overlay has a material behind it, per system (`PopupOptions.Backdrop`; `FlyoutStyles.FlyoutBackdrop`,
`FlyoutStyles.MenuBackdrop`, `ToolTipStyles.Backdrop`). Fluent's geometry and colours stay everywhere; only the material
is the system's. Windows column from `microsoft/microsoft-ui-xaml` at commit `104537a2`; macOS from the macOS 27.2 SDK
(Xcode 27.2, `NSVisualEffectView.h`, `NSGlassEffectView.h`) and Apple's documentation (Human Interface Guidelines,
"Materials"; "Adopting Liquid Glass"); iOS from the iOS 27.2 SDK (`UIBlurEffect.h`, `UIGlassEffect.h`) and the same
documentation; Linux from `ext-background-effect-v1` (wayland-protocols 1.50).

| Overlay | Windows (WinUI) | macOS (AppKit) | iOS (UIKit) | Linux |
|---|---|---|---|---|
| Flyout | acrylic: `FlyoutPresenterBackground` = `AcrylicInAppFillColorDefaultBrush` (`FlyoutPresenter_themeresources.xaml`) | regular Liquid Glass: popovers adopt it ("Adopting Liquid Glass"); "use the regular variant ... such as alerts, sidebars, or popovers" (HIG) | regular Liquid Glass: popovers adopt it ("Adopting Liquid Glass") | blur |
| Menu, context menu, submenu | acrylic: `MenuFlyoutPresenterBackground` = `DesktopAcrylicTransparentBrush` (transparent) with `SystemBackdrop` = `MenuFlyoutSystemBackdrop` = `AcrylicBackgroundFillColorDefaultBackdrop`, a `DesktopAcrylicBackdrop` (`MenuFlyout_themeresources.xaml`, `AcrylicBrush_themeresources.xaml`) | regular Liquid Glass: "menus ... adopt Liquid Glass" ("Adopting Liquid Glass", "Menus and toolbars") | regular Liquid Glass: context and pop-up menus adopt it ("Adopting Liquid Glass") | blur |
| Drop-down list | acrylic: `ComboBoxDropDownBackground` = `AcrylicInAppFillColorDefaultBrush` (`ComboBox_themeresources.xaml`) | regular Liquid Glass (a pop-up list is a menu in AppKit) | regular Liquid Glass (a pop-up button's list is a menu in UIKit) | blur |
| Tooltip | acrylic: `ToolTipBackgroundBrush` = `AcrylicInAppFillColorDefaultBrush` in Light and Default, `SystemColorWindowColorBrush` in HighContrast (`ToolTip_themeresources.xaml`) | `NSVisualEffectMaterialToolTip`, "the material used as the background of tool tips"; Apple says nothing of glass for tooltips | regular Liquid Glass: ours; UIKit names no material for tooltips, and a tooltip floats over the content as menus do | blur |
| Dialog smoke, info bar, toast | not popups; solid | — | — | — |

Android and the web show no material: every overlay has the fallback fill.

Tint (`AcrylicBrush_themeresources.xaml`; `AcrylicInAppFillColorDefaultBrush` and `AcrylicBackgroundFillColorDefaultBrush`
have the same values): light `TintColor #FCFCFC`, `TintOpacity 0`, `TintLuminosityOpacity 0.85`, `FallbackColor #F9F9F9`;
dark `#2C2C2C`, `0.15`, `0.96`, `#2C2C2C`; high contrast a `SolidColorBrush` of `SystemColorWindowColor` (no material).
The defaults of `DesktopAcrylicController` (what WinUI's menus get) are not published: the Windows App SDK reference
(learn.microsoft.com, `Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController`, its `TintColor`,
`TintOpacity`, `LuminosityOpacity` and `FallbackColor` pages, and `DesktopAcrylicKind`) gives no
values, only that `ResetProperties` returns to "system defaults" and that `Kind.Default` lets "the system determine"
the variant. So menus use the `AcrylicBackgroundFillColorDefaultBrush` tint, the brush the backdrop resource stands in for.

Recipe (Windows; `controls/dev/Materials/Acrylic/AcrylicBrush.cpp` at `8b908ce2` and WinUI 2's
`dev/Materials/Acrylic/AcrylicBrush.cpp` on `winui2/main` at `ac134131`): over the shell's host backdrop, which is
already blurred ("the shell baked the blur into the backdrop brush, and we use it directly"), a luminosity blend with
the tint colour at `TintLuminosityOpacity` (an explicit luminosity opacity is used as is), then a colour blend with
the tint colour at `TintOpacity`, WinUI passing `BlendEffectMode::Color` for the first and `Luminosity` for the second
("the names ... are flipped"). Not reproduced: the 2 % noise (`sc_noiseOpacity`, a 256 x 256 texture). Policy
(`dev/Lights/MaterialHelper.h`, WinUI 2): no material when transparency effects are off or the energy saver is on.
The shape inside the border follows `CPopup::ApplyRootRoundedCornerClipToSystemBackdrop` (`dxaml/xcp/core/core/elements/Popup.cpp`
at `8b908ce2`): the backdrop is cut to the content's rounded corners and inset by a uniform border, "otherwise the
border will look too dark when blended with the backdrop"; Fuju insets it exactly where the fallback fill stops
(`BackgroundInsideBorder`), with the fill's inner radii. The backdrop moves and fades with the content's entrance
(the `ContentExternalOutputLink` copies the transform and opacity to the
system visual every frame).

## Text boxes: header, description and scroll bar

From `microsoft/microsoft-ui-xaml`, branch `main`: `controls/dev/CommonStyles/TextBox_themeresources.xaml`
(the `DefaultTextBoxStyle` template) and `dxaml/xcp/dxaml/themes/generic.xaml` (the theme resources it names):

- Header (`HeaderContentPresenter`, grid row 0 over both columns): `FontWeight="Normal"`, `TextWrapping="Wrap"`, margin
  `TextBoxTopHeaderMargin` = `0,0,0,8`; foreground `TextControlHeaderForeground` = `SystemControlForegroundBaseHighBrush`
  (`SystemBaseHighColor`: `#FF000000` light, `#FFFFFFFF` dark), disabled `TextControlHeaderForegroundDisabled` =
  `SystemControlDisabledBaseMediumLowBrush` (`SystemBaseMediumLowColor`: `#66000000`, `#66FFFFFF`). High contrast
  (`generic.xaml`'s `HighContrast` dictionary): `SystemColorButtonTextColor` and `SystemColorGrayTextColor`. Neither key
  is redefined in `TextBox_themeresources.xaml`, `Common_themeresources.xaml` or `Common_themeresources_any.xaml`.
- Description (`DescriptionPresenter`, grid row 2, no margin): foreground `SystemControlDescriptionTextForegroundBrush` =
  `SystemControlPageTextBaseMediumBrush` (`SystemBaseMediumColor`: `#99000000`, `#99FFFFFF`; `SystemColorWindowTextColor`
  in high contrast); no disabled state in the template. The modifier is `.HelpText(...)`, since `WindowNode.Description` holds WinUI's name.
- Scroll bar: the template's `ContentElement` `ScrollViewer` has the border thickness as its margin, so its bars lie
  inside the border; the bar is the existing `ScrollBar` (12 px, `ScrollViewerScrollBarMargin` 1 px; see "Controls").
  WinUI's style sets `ScrollViewer.VerticalScrollBarVisibility="Hidden"` by default; Fuju's text area shows the
  auto-hiding bar, as a `TextBox` with `VerticalScrollBarVisibility="Auto"` does: our choice, recorded as a question.

## Text boxes: validation and the buttons at the end

WinUI 3 has no input validation (the `InputValidation` work of WinUI 3 previews was removed before 1.0), so the
validation state follows Fluent 2's design, read from `microsoft/fluentui` at commit
`bf336f64eef56dee2760a3d9b5a5a6ae06280d00`:

- `packages/react-components/react-field/library/src/components/Field/useField.tsx`: the states `error`, `warning`,
  `success`, `none`, with the icons `DiamondDismiss12Filled`, `Warning12Filled` and `CheckmarkCircle12Filled`
  (`Glyphs.ValidationError`, `ValidationWarning`, `ValidationSuccess`, generated from the 12 px filled drawings).
- `.../Field/useFieldStyles.styles.ts`: the message below the control, `marginTop: spacingVerticalXXS` (2 px),
  `typographyStyles.caption1` (12/16, `FluentTextStyles.Caption`), colour `colorNeutralForeground3`, an error's
  `colorPaletteRedForeground1`; the icon 12 px with `spacingHorizontalXS` (4 px) before the text, coloured
  `colorPaletteRedForeground1`, `colorPaletteDarkOrangeForeground1` or `colorPaletteGreenForeground1`.
- `packages/react-components/react-input/library/src/components/Input/useInputStyles.styles.ts`: `invalid` sets the
  border to `colorPaletteRedBorder2` on `:not(:focus-within)` and `:hover:not(:focus-within)`, and not when disabled.
- Fluent 2 web's palette (`packages/tokens/src/alias/*ColorPalette.ts`, `global/colors.ts`): red border `#D13438`
  light, `#DC5E62` dark; red foreground `#BC2F32` / `#E37D80`; dark orange `#C43501` / `#E9835E`; green `#0E700E` /
  `#54B054`; all CanvasText in high contrast. Fuju uses WinUI's status fills instead, so that the box matches the
  rest of the WinUI look and its high-contrast mapping: `SystemFillColorCritical` (`#C42B1C` / `#FF99A4`) for red,
  `SystemFillColorCaution` (`#9D5D00` / `#FCE100`) for orange, `SystemFillColorSuccess` (`#0F7B0F` / `#6CCB5F`) for
  green, and `TextFillColorSecondary` for `colorNeutralForeground3`. Our choice, recorded as a question.

Buttons added at a field's end (`.EndButton(...)`) take the look of the field's own clear button (30 px, 12 px glyph,
see `TextFieldButton`), 2 px apart: `AutoSuggestBox_themeresources.xaml` (WinUI, the commit above) gives its query
button `Margin="2,0,0,0"` after the delete button, which is where the clear button stays.

## Names the framework gives

User-visible English strings the controls supply themselves, for screen readers and as default labels, each WinUI's
`en-us` resource (`controls/dev/<Control>/Strings/en-us/Resources.resw`, or `dxaml/xcp/dxaml/dllsrv/winrt/Microsoft.UI.Xaml.Common.rc`):

| String | Where | WinUI resource |
|---|---|---|
| "Close Tab" | the tabs' close buttons | `TabViewCloseButtonName` |
| "Add New Tab" | the keyed tabs' add button | `TabViewAddButtonName` |
| "Scroll tab list backward", "Scroll tab list forward" | the tabs' scroll buttons | `TabViewScrollDecreaseButtonTooltip`, `TabViewScrollIncreaseButtonTooltip` (WinUI shows them as the buttons' tool tips) |
| "Close" | the info bar's close button | `InfoBarCloseButtonName` |
| "Delete" | the text field's clear button | `UIA_TEXTBOX_DELETE` |
| "Show Password" | the password box's reveal button | `UIA_PASSWORDBOX_REVEAL` |
| "toggle switch" | the toggle switch's localized control type | `UIA_AP_TOGGLESWITCH` |
| "On", "Off" | the toggle switch's default labels | `TEXT_TOGGLESWITCH_ON`, `TEXT_TOGGLESWITCH_OFF` |
| "Paused", "Error", "Busy" | progress bar and ring status | `ProgressBarPausedStatus`, `ProgressBarErrorStatus`, `Progress{Bar,Ring}IndeterminateStatus` |
| "Sorted ascending", "Sorted descending" | a sorted column header's description | ours: WinUI announces "Sorted by %1!s! ascending." (`TableViewSortedAscending`) as a notification, which the adapters do not carry |
| "Moved to position 2 of 5" | said after the name of an item the user moved (a table's column) | ours |

They are the English defaults of `ControlStrings` (`src/Fuju/Localization/ControlStrings.cs`), which an application
replaces to translate them, with the controls' other names (the date and time pickers' accept button, the calendar date
picker's "Pick a date", the colour picker's inputs, the semantic zoom's role description). The calendar's and the
pickers' day and month names and AM and PM are part of the dates and times they show, which are formatted without a
culture: they are English and are not in `ControlStrings`.

## Values that are our own

Every value a control writes itself carries a `Source:` or an `Ours:` comment; the build checks the durations, curves
and colours (FUJU0400). These are the ones no published source covers, and why:

- **The toast's colours.** Fluent UI draws its toast with web tokens that WinUI's palette does not have; each is replaced
  by the WinUI token of the same role (`SolidBackgroundFillColorQuarternary` for the surface, the nearest solid
  background to `colorNeutralBackground1`; the `SystemFillColor*` keys for the intent icons; Highlight for the icons in
  high contrast). The mapping is ours.
- **The toast's close button**: a 20 x 20 close glyph 12 px after the message. Fluent UI leaves dismissal to an action
  the application puts in the title's action slot.
- **The long press**: 500 ms and 10 px. WinUI waits for the system gesture recogniser's hold, whose time and tolerance
  are neither in its sources nor documented; 500 ms is the extra wait WinUI adds on draggable elements.
- **The menu's slide distance**, 50 px. WinUI slides a menu by half its height (two thirds for a submenu) under a clip
  that keeps it inside its bounds; Fuju's entrance has no clip of its own, so it slides the flyout's distance and the
  surface clips it.
- **Type-ahead in menus and trees**, 1 s: WinUI's menus and tree have no type-ahead; the window is its combo box's.
- **The table's sort cycle, multi-column sort and its priority number, cell focus with the header in the arrow-key
  grid, the cell's inner focus outline, full-width rows, the 48 px kept scrollable beside frozen columns**, and the
  tree's `*` key (from the WAI-ARIA tree pattern): WinUI's `TableView` sorts one column, moves focus by row and has
  no frozen columns (see "Data controls").
- **The easing of smooth scrolling and of the wheel**, cubic ease-out (`0.33, 1, 0.68, 1`) for programmatic scrolls and
  platform-tuned cubic Hermite wheel glides (`IPlatform.WheelScrollProfile`). `ScrollPresenter` inserts its key frame
  without an easing, and Composition's default key-frame easing is documented nowhere read; the duration
  (`clamp(5 ms x distance, 50, 1000)`) is WinUI's for programmatic scrolls, while discrete wheel notches use the
  browser/OS-conventional impulse and ease-out durations.
- **The shadow's opacity at full strength.** The blur radius is settled by measurement (sigma = radius / 3, see
  Elevation), but composition's rendered drop shadow peaks at 0.91 to 0.92 of its colour's opacity, which no source
  explains; Fuju draws the recipe's opacity as it is.
- **The focus ring's corners when its side and top margins differ** (it grows by the smaller margin): WinUI's rule
  is in none of the sources read.
- **Fallbacks where a platform reports no setting** are WinUI's own defaults (see "System settings"), not ours; the
  tab drag's 8 px applies only where a platform has no drag and drop at all.

## Inline code

WinUI has no inline code key. The Windows Community Toolkit's `MarkdownTextBlock` (`CommunityToolkit/Labs-Windows`,
branch `main`, `components/MarkdownTextBlock/src/MarkdownThemes.cs`) draws inline code with
`InlineCodeBackground = CardBackgroundFillColorSecondaryBrush`, `InlineCodeForeground = TextFillColorPrimaryBrush`,
a 1 px `CardStrokeColorDefaultBrush` border, a corner radius of 2 and no padding.

- `FluentColors.InlineCodeForeground` is `TextFillColorPrimary` in light and dark, as there, and WindowText in high
  contrast.
- `FluentColors.InlineCodeBackground` is `SubtleFillColorSecondary` in light and dark, and Window in high contrast.
  This is ours: a span's background has no border, and `CardBackgroundFillColorSecondary` (`#80F6F6F6` in light) on
  a window background cannot be told from it without the Toolkit's border. `SubtleFillColorSecondary` is the fill
  WinUI gives a subtle control under the pointer, visible on every window and card background in both themes. High
  contrast has no fills: the code is the window's colours, set apart by its font.

## Scroll bars that never hide

`SystemAppearance.ScrollBars` (`Layout/ScrollBarMode.cs`) reports the system's "always show scroll bars" setting and
the system's own convention for where a bar that stays goes. Sources, per platform:

- **Windows.** WinUI reads `DynamicScrollbars` under `HKCU\Control Panel\Accessibility` (default: auto-hiding) and
  watches that key for changes (`dxaml/xcp/dxaml/lib/DXamlCore.cpp`, `ShouldUseDynamicScrollbars_CheckRegistryKey` and
  `RegisterForChangeVisualStateOnDynamicScrollbarsRegistryKeySettingChanged`, at `104537a2`); the platform does the same
  (`Win32/RegistryWatcher.cs`). When the setting is off (`!IsConscious()`), `ScrollViewer::ChangeVisualState` shows the
  indicators and `ScrollBar::ChangeVisualState` goes to `Expanded` and stays (`ScrollViewer_Partial.cpp`,
  `ScrollBar_Partial.cpp`). The `ScrollViewer` template (`ScrollViewer_themeresources.xaml`) puts the
  `ScrollContentPresenter` across both rows and columns (`Grid.RowSpan="2" Grid.ColumnSpan="2"`) with the bars in the
  second column and row, and no visual state changes those spans: the bars stay over the content. So Windows reports
  `AlwaysShown`: expanded bars over the content.
- **macOS.** AppKit resolves System Settings, Appearance, "Show scroll bars" (Automatically based on mouse or trackpad,
  When scrolling, Always) into `NSScroller.preferredScrollerStyle` and posts
  `NSPreferredScrollerStyleDidChangeNotification` when it changes, including when a mouse is connected under
  "Automatically" (Apple's `NSScroller` documentation, "Scroller styles"). With `NSScrollerStyleLegacy` an `NSScrollView`'s
  bars are always shown and its content view gives up their space (`NSScrollView` tiling); with `NSScrollerStyleOverlay`
  they are drawn over the content and hide. So macOS reports `AlwaysBeside` or `AutoHide`.
- **Linux.** GNOME's `org.gnome.desktop.interface` `overlay-scrolling` (Settings, Accessibility, "Always Show Scroll
  Bars"), which the desktop portal's `org.freedesktop.portal.Settings` exposes with the rest of that namespace (as the
  platform reads `enable-animations`); GTK's scrolled windows give their bars their own space when it is
  off (`GtkScrolledWindow`, `gtk-overlay-scrolling` / `overlay-scrolling`; GTK's documented behaviour). So Linux reports `AlwaysBeside` or `AutoHide`. KDE's portal exposes no such key: `AutoHide`.
- **iOS, Android and the web** report `AutoHide`.

The look of a bar that never hides is the expanded Fluent bar (track, arrows, 6 px thumb), as WinUI's `Expanded` state;
nothing of the platforms' own scroller looks is reproduced. A bar beside the content takes its thickness plus its 1 px
margin on both sides (14 px; our own choice, from WinUI's 12 px `ScrollBarSize` and 1 px `ScrollViewerScrollBarMargin`)
from the viewport, at the end edge (the left in right-to-left layout, as AppKit and GTK
mirror their scroll bars) and at the bottom; a container sized by its content (a drop-down, a menu) grows by it instead.
Our own rule, not from a source: a container measures without the bars first and adds each bar the result needs, keeping
a bar once given space within one layout so that a bar whose space makes the content overflow (or fit) cannot flip.
The text area's bar (see "Text boxes") follows the setting too: always shown and expanded when bars do not hide; beside
the text, which then wraps narrower, when they take space.

## Direction-relative corners

WinUI writes corners physically and mirrors the whole visual tree under `FlowDirection="RightToLeft"`, so a shape that
filters its corners with `LeftCornerRadiusFilterConverter` or `RightCornerRadiusFilterConverter`
(`CornerRadius_themeresources.xaml`) is rounded on its start or end side. In `controls/dev` at `104537a2` only
`SplitButton_themeresources.xaml` does (the primary part's left corners, the secondary part's right ones); the other
filters in use are `Top` and `Bottom` (TabView's tab container, the ComboBox and AutoSuggestBox drop-downs in
`ComboBoxHelper.cpp` and `AutoSuggestBoxHelper.cpp`, Expander), which are the same in both directions. Fuju's split
button rounds its primary part's start corners and its secondary part's end corners (`RelativeCornerRadii.Start` and
`.End` in `SplitButtonStyles`), so they follow the direction; its tabs (top corners), expander (top/bottom), dialog (top),
drop-down, menu, text box and its button (`TextBox`' `DeleteButton` takes the box's whole `CornerRadius`), slider, scroll
bars, table and tree (uniform radii, with their start-anchored selection pill and focus visual already placed from the
direction) need no change. `RelativeCornerRadii` serves the split button and applications' segmented shapes.

**`SelectorBar`, `SplitView` and `PagerControl`.** `SelectorBarStyles` draws transparent, secondary and tertiary subtle
item fills (`SubtleFillColor*`) with an `AccentFillColorDefault` bottom selection indicator pill that slides over
`FluentMotion.ControlNormal`. `SplitViewStyles` styles docked/compact panes with `LayerFillColorDefault` and a 1 px
`SurfaceStrokeColorDefault` divider border on the content-facing edge (`Insets` Start/End so RTL mirrors it), floating
overlay panes with `SolidBackgroundFillColorBase`, `SurfaceStrokeColorFlyout` and `FluentElevation.Flyout`, and an
optional `SmokeFillColorDefault` light-dismiss scrim that fades with the pane. Its motions are
`SplitView_themeresources.xaml`'s: over the content 350 ms open and 120 ms closed on `0.1,0.9 0.2,1`; beside it 200 ms
open and 100 ms closed on `0,0.35 0.15,1`; `CompactInline` closes to its strip in 200 ms at either edge (WinUI: 100 ms at
the right edge). `PagerControlStyles` pairs subtle icon navigation buttons with an
`Auto` threshold (`10` pages) between `ComboBox` and `NumberBox`, or `ButtonPanel` buttons highlighted with
`AccentFillColorDefault` and `TextOnAccentFillColorPrimary`.

**`CommandBarFlyout` and `ListView`.** `CommandBarFlyoutStyles` styles primary icon and toggle buttons with
`CommandBarStyles` (`36×32` px minimum buttons, `16` px icons on `FlyoutStyles.Presenter`) and secondary rows with
`MenuStyles.Item` and `DividerStrokeColorDefault`. `ListViewStyles` styles virtualized item backplates in rest,
hover, pressed and disabled states across light, dark and high contrast themes, pairing `ThemeColors.HoverFill` /
`PressedFill` (`HighContrastRole.Highlight` in high contrast) with `ThemeColors.Accent` for the selection pill and
2 px drag-reorder insertion indicator. The pill fades over 83 ms and grows over 167 ms when an item is selected, and is
6 px shorter while pressed (`ListViewBaseItemPresenter_Partial.cpp`, `ListViewBaseItemChrome.cpp`); a check box is 20 px, 14
from the start, and moves the content 28 (`s_multiSelectRounded*`). A drag scrolls within 100 px of an end at 1500 to
150 px/s after 50 ms (`ListViewBase_Partial_Reorder.cpp`); in a tree it expands the item it rests on after 1 s
(`TreeViewItem.cpp`, `c_dragOverInterval`). A group's header is `ListViewHeaderItem` (`generic.xaml`): 44 px, 20 px text, a hairline.

**`AnnotatedScrollBar` and `SemanticZoom`.** `AnnotatedScrollBarStyles` pairs a 12 px vertical track (`SubtleFillColorSecondary`,
4 px resting / 6 px active thumb pill with `ControlStrongFillColorDefault` and `AccentFillColorDefault`) beside a 48 px
interactive section label rail (`TextFillColorSecondary` and `AccentTextFillColorPrimary`) and a `FluentElevation.Tooltip`
floating detail callout on `ControlSolidFillColorDefault`. `SemanticZoomStyles` provides the 32×32 px `ControlFillColorDefault`
toggle button inset 12 px from the bottom-end corner, subtle clickable `GroupHeader` labels and bordered `CardBackgroundFillColorDefault`
`GroupTile` cards across light, dark and high contrast.
