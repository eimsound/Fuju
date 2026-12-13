---
name: fuju-ui
description: Fuju UI on the core library. Use when building a design system (Material 3 or any other) on Fuju, adding a control in an existing design's style, writing a control of one's own, or restyling one or several of a design's controls.
---

# Building UI on Fuju

Fuju's core (`Fuju`) owns behaviour: input, focus, keyboard, accessibility, layout, popups, text editing. How things
look comes from a **design**, and a design package adds the controls in its style. Fluent (`Fuju.Fluent`) is one
design package and the default; it is built on the core's public API alone, so anything it does, a design of yours can
do. Its sources are the worked example for every branch below:
[`src/Fuju.Fluent`](https://github.com/eimsound/Fuju/tree/main/src/Fuju.Fluent).

Five parts make every control and every design. Think in them:

- **token**: a named value a theme resolves per variant (light, dark, high contrast): `ColorToken`, `MetricToken`,
  `TextStyleToken`, `MotionToken`, `StrokeToken`, `ElevationToken`. Controls hold tokens, never colours, so a theme
  switch only repaints.
- **style**: a shared, frozen `Style`: base properties, state layers (`.Hover`, `.Pressed`, `.Disabled`,
  `.FocusVisible`) and transitions. One per look, built once on first read.
- **behaviour**: a modifier that makes a node interactive and accessible: `.Clickable`, `.Checkable`, `.Selectable`,
  `.Adjustable`, `.Draggable`, `.InteractionStateFrom` for a part that shows the whole control's state.
- **presenter**: what a design supplies for a part the core draws itself (menus, flyouts, tooltips, text fields):
  `PopupPresenter`, `MenuPresenter`, `TextFieldPresenter`, through `Design`.
- **design**: a `Design` subclass: its values for the core's tokens (`ThemeColors`, `ThemeMetrics`, ...) and its
  presenters, installed in `AppTheme.Design` before the first window.

[`reference/parts.md`](reference/parts.md) lists the public API of each part with where it is documented; read it
before writing code in any branch.

## 1. Name the branch

| The request | Branch |
|---|---|
| A whole UI library in another design language (Material 3, an in-house system) | **A. Design system** |
| A control that should look like it belongs to an existing design (a chip in Fluent's style, a new control in your design) | **B. Control in a design's style** |
| A control for one application, styled as that application wants | **C. Control of one's own** |
| Change how existing controls of a design look: one instance, one family, everything following a colour, or a core-drawn part | **D. Restyle** |

A request that spans branches (a design system and restyling Fluent beside it) runs each branch in turn. Done when
every part of the request is assigned to a branch.

## 2A. Design system

Follow [`reference/design-system.md`](reference/design-system.md): tokens, design, installation, controls, package.
Done when the checklist at its end holds.

## 2B. Control in a design's style

1. Read how the design builds its closest existing control (for Fluent, the family in
   `src/Fuju.Fluent/Controls/<Name>.cs` and `<Name>Styles.cs`) and take the same shape.
2. **Tokens**: a static class of the control's own colour tokens, each an alias of the design's token for that role
   with the high-contrast system colour it takes (`ColorToken.DefineAlias(FluentColors.ControlFillColorDefault,
   HighContrastRole.ButtonFace)`); four states of one part as a `StateTokens`. Metrics, motion and text styles from the
   design's tokens (`FluentMetrics`, `FluentMotion`, `FluentTextStyles`).
3. **Style** and **factory** as in 2C below, reading only those tokens.
4. Contributing the control to `Fuju.Fluent` itself also needs a `Source:` or `Ours:` comment on every literal duration,
   curve or colour (diagnostic FUJU0400) and an entry in `src/Fuju.Fluent/Theming/FluentTokens.md`.

Done when the control uses no colour, radius, duration or text style the design does not name, and the verification
below passes.

## 2C. Control of one's own

1. **Tokens** for its colours: fixed per variant with a high-contrast role, or aliases of the design's or the core's
   tokens (`ThemeColors.Accent`, `ThemeColors.HoverFill`, ...) so that it follows whatever design the application uses.
2. **Style**: one frozen shared style per look, built in a static property on first read.
3. **Factory**: a static method that builds plain nodes once, applies the style, adds behaviours, and links parts that
   show the control's state with `.InteractionStateFrom(control)`. A control whose look depends on its value picks a
   style with `.Style(() => on ? OnStyle : OffStyle)`.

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

4. A control that draws or lays out what nodes cannot express derives from `Node` (or `Layout`) instead: override
   `MeasureContent`, `PaintContent` and the semantics members, and paint with the paint context's theme:

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Meter.cs#node -->
```csharp
/// <summary>A meter drawn by the node itself: a track and a fill, from the core's tokens, mirrored right to left.</summary>
public sealed class MeterNode : Node
{
    private double _value;

    public MeterNode(Func<double> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Binding<double>.Start(this, value, static (node, v) => ((MeterNode)node).Show(v));
    }

    private void Show(double value)
    {
        _value = Math.Clamp(value, 0, 1);
        InvalidatePaint(); // Paint only: the size does not depend on the value.
        InvalidateSemantics();
    }

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(160, 6));

    protected override void PaintContent(PaintContext context)
    {
        Size size = Bounds.Size;
        float filled = (float)(_value * size.Width);
        context.FillRect(new Rect(0, 0, size.Width, size.Height), context.Theme.Get(ThemeColors.Divider));
        float x = IsRightToLeft ? size.Width - filled : 0;
        context.FillRect(new Rect(x, 0, filled, size.Height), context.Theme.Get(ThemeColors.Accent));
    }

    protected override SemanticRole SemanticRoleHint => SemanticRole.Meter;

    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Range(_value, 0, 1);
}
```
<!-- endsnippet -->

   Layout lands on whole device pixels without code: `Measure` rounds a node's size and `SetPosition` (and `Place`)
   its position. A node that divides space between children rounds the running total with `pass.Grid` (or
   `children.Grid` in `Arrange`) so the parts still add up; what `PaintContent` draws is not layout and is snapped
   where it falls.

Done when the control is made of the five parts alone and the verification below passes.

## 2D. Restyle

Pick the narrowest scope that covers the request; each wider one changes more controls at once.

| Scope | How |
|---|---|
| One instance | A style or modifiers after the control's own: later ones win (`AccentButton(...).Style(Pill)`). |
| One family, everywhere | Set the family's tokens in the themes: `AppTheme.Light = Theme.Light.With(b => b.Set(FluentColors.AccentButtonBackground, ...))`. |
| Everything that follows a colour | Set the global token, or make it follow another: `b.Set(FluentColors.ControlFillColorDefault, FluentColors.LayerFillColorAlt)`. |
| One subtree | `.Theme(t => t.With(...))` on the subtree's root. |
| A core-drawn part's structure (menu items, flyout surface, tooltip, text field frame) | Derive the design and the presenter, override what changes, install the derived design. |

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Restyle.cs#restyle-tokens -->
```csharp
protected override Window MainWindow()
{
    AppTheme.Light = Theme.Light.With(b => b
        .Set(FluentColors.AccentButtonBackground, Color.Hex(0x6750A4))            // One family's token: accent buttons only.
        .Set(FluentColors.ControlFillColorDefault, FluentColors.LayerFillColorAlt)); // A global token: every control that follows it.
    return Window("Restyled", () => Restyle.Page());
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Restyle.cs#restyle-instance -->
```csharp
private static Style? s_pill;

/// <summary>A rounder button: applied after the button's own style, its properties win.</summary>
public static Style Pill => s_pill ??= new Style().CornerRadius(16).Padding(new Insets(20, 6, 20, 7));

public static Node Page() =>
    Row(
        Button("Cancel", () => { }),
        AccentButton("Save", () => { }).Style(Pill).TestId("save")
    ).Gap(8).Padding(16);
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuUi/Restyle.cs#restyle-presenter -->
```csharp
/// <summary>Fluent with taller menu items: every other part of Fluent's design as it is.</summary>
public sealed class RoomyFluent : FluentDesign
{
    private MenuPresenter? _menus;

    public override MenuPresenter Menus => _menus ??= new RoomyMenus();
}

public sealed class RoomyMenus : FluentMenuPresenter
{
    protected override float ItemMinHeight => 36;
}
```
<!-- endsnippet -->

Set every variant the change concerns: `AppTheme.Light`, `AppTheme.Dark`, and in high contrast leave the system
colours alone unless asked. The structure of a design's finished control (where Fluent's navigation view puts its
pane) is the control's own; a different structure is a new control (2B). Done when each requested change is made at
its scope and nothing outside the request changed.

## 3. Verify

Every branch ends here. With `Fuju.Testing` (`UITest.Mount`, `Click`, `Expect`, `Audit`, `SetThemeMode`,
`Capture`; the `fuju-testing` skill says how a test is written):

- the behaviour: pointer, keyboard (`Tab`, `Space`, `Enter`, arrows), disabled;
- assistive technology sees the role, name and state (`FindByRole(SemanticRole.Button, "Save")`,
  `Expect(node).HasName(...)`, `IsChecked()`, `HasValue(...)`), and `ui.Audit()` passes;
- light, dark and high contrast each resolve every token the control uses;
- right-to-left layout mirrors it;
- hover, press and steady frames allocate nothing (`Allocations.AssertNone` over the frames; never the counter read around them);
- the application starts and shows it.

Done when each item has a passing test or a run that showed it.
