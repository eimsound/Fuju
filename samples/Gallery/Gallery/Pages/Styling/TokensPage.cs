using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("tokens", "Theme tokens", PageGroup.Styling, Icon = nameof(FluentIcons.Color20Regular), Order = 0,
    Description = "Fluent's design values as tokens: colours, the type ramp, metrics, strokes and elevations. A node keeps the token and resolves it against the theme in effect when it paints, so a theme switch only repaints.",
    Keywords = "token color colour palette type ramp text style metric corner radius stroke elevation shadow fluent")]
public sealed partial class TokensPage : Component
{
    protected override Node Build() => Column(
            Example<ColorTokens>("tokens-colors", "Colour tokens", "Each swatch paints its token; the values beside it are the Fluent light and dark themes' (Theme.Light.Get and Theme.Dark.Get)."),
            Example<TypeRamp>("tokens-type", "The type ramp", "FluentTextStyles: family, size, line height and weight as one token."),
            Example<Metrics>("tokens-metrics", "Corner radii and strokes", "FluentMetrics and FluentStrokes: the control and overlay corner radii, and the elevation borders that are lighter at one edge."),
            Example<Elevations>("tokens-elevation", "Elevations", "FluentElevation: WinUI's two-shadow recipe at each depth."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class ColorTokens : Component
    {
        private static readonly (string Family, (string Name, ColorToken Token)[] Tokens)[] Families =
        [
            ("Text", [("TextFillColorPrimary", FluentColors.TextFillColorPrimary), ("TextFillColorSecondary", FluentColors.TextFillColorSecondary),
                ("TextFillColorTertiary", FluentColors.TextFillColorTertiary), ("TextFillColorDisabled", FluentColors.TextFillColorDisabled),
                ("AccentTextFillColorPrimary", FluentColors.AccentTextFillColorPrimary)]),
            ("Fill", [("ControlFillColorDefault", FluentColors.ControlFillColorDefault), ("ControlFillColorSecondary", FluentColors.ControlFillColorSecondary),
                ("SubtleFillColorSecondary", FluentColors.SubtleFillColorSecondary), ("ControlStrongFillColorDefault", FluentColors.ControlStrongFillColorDefault),
                ("AccentFillColorDefault", FluentColors.AccentFillColorDefault), ("AccentFillColorSecondary", FluentColors.AccentFillColorSecondary)]),
            ("Stroke", [("ControlStrokeColorDefault", FluentColors.ControlStrokeColorDefault), ("CardStrokeColorDefault", FluentColors.CardStrokeColorDefault),
                ("DividerStrokeColorDefault", FluentColors.DividerStrokeColorDefault), ("FocusStrokeColorOuter", FluentColors.FocusStrokeColorOuter)]),
            ("Background", [("SolidBackgroundFillColorBase", FluentColors.SolidBackgroundFillColorBase), ("LayerFillColorDefault", FluentColors.LayerFillColorDefault),
                ("CardBackgroundFillColorDefault", FluentColors.CardBackgroundFillColorDefault), ("SmokeFillColorDefault", FluentColors.SmokeFillColorDefault)]),
            ("Signal", [("SystemFillColorSuccess", FluentColors.SystemFillColorSuccess), ("SystemFillColorCaution", FluentColors.SystemFillColorCaution),
                ("SystemFillColorCritical", FluentColors.SystemFillColorCritical), ("SystemFillColorAttention", FluentColors.SystemFillColorAttention)]),
        ];

        protected override Node Build()
        {
            ColumnLayout column = Column().Gap(16);
            foreach ((string family, (string Name, ColorToken Token)[] tokens) in Families)
            {
                ColumnLayout rows = Column(Text(family).TextStyle(FluentTextStyles.BodyStrong)).Gap(6);
                foreach ((string name, ColorToken token) in tokens)
                {
                    rows.Add(Row(
                            Stack().Width(32).Height(32).Background(token)
                                .Border(1, FluentColors.ControlStrokeColorDefault).CornerRadius(FluentMetrics.ControlCornerRadius),
                            Column(
                                Text(name),
                                Text("light " + Hex(Theme.Light.Get(token)) + "   dark " + Hex(Theme.Dark.Get(token)))
                                    .TextStyle(FluentTextStyles.Caption).Color(FluentColors.TextFillColorSecondary)))
                        .Gap(12)
                        .AlignItems(Align.Center));
                }

                column.Add(rows);
            }

            return column;
        }

        /// <summary>#AARRGGBB, as WinUI's resource dictionaries write colours.</summary>
        private static string Hex(Color c) =>
            "#" + ((uint)(c.A * 255 + 0.5f) << 24 | (uint)(c.R * 255 + 0.5f) << 16 | (uint)(c.G * 255 + 0.5f) << 8 | (uint)(c.B * 255 + 0.5f))
                .ToString("X8", CultureInfo.InvariantCulture);
    }

    [Example]
    public sealed partial class TypeRamp : Component
    {
        private static readonly (string Name, TextStyleToken Token)[] Ramp =
        [
            ("Caption", FluentTextStyles.Caption), ("Body", FluentTextStyles.Body), ("BodyStrong", FluentTextStyles.BodyStrong),
            ("BodyLarge", FluentTextStyles.BodyLarge), ("Subtitle", FluentTextStyles.Subtitle), ("Title", FluentTextStyles.Title),
            ("TitleLarge", FluentTextStyles.TitleLarge), ("Display", FluentTextStyles.Display),
        ];

        protected override Node Build()
        {
            ColumnLayout column = Column().Gap(8);
            foreach ((string name, TextStyleToken token) in Ramp)
            {
                TextStyle style = Theme.Light.Get(token);
                column.Add(Column(
                    Text(name).TextStyle(token),
                    Text(style.Size.ToString(CultureInfo.InvariantCulture) + " / " + style.LineHeight.ToString(CultureInfo.InvariantCulture)
                            + ", weight " + style.Weight.ToString(CultureInfo.InvariantCulture))
                        .TextStyle(FluentTextStyles.Caption).Color(FluentColors.TextFillColorSecondary)));
            }

            return column;
        }
    }

    [Example]
    public sealed partial class Metrics : Component
    {
        protected override Node Build() => Wrap(
                Sample("ControlCornerRadius", Stack().Width(96).Height(48).CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Background(FluentColors.ControlFillColorDefault).Border(1, FluentColors.ControlStrokeColorDefault)),
                Sample("OverlayCornerRadius", Stack().Width(96).Height(48).CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Background(FluentColors.CardBackgroundFillColorDefault).Border(1, FluentColors.CardStrokeColorDefault)),
                Sample("ControlElevationBorder", Stack().Width(96).Height(48).CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Background(FluentColors.ControlFillColorDefault).Border(1, FluentStrokes.ControlElevationBorder)),
                Sample("AccentControlElevationBorder", Stack().Width(96).Height(48).CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Background(FluentColors.AccentFillColorDefault).Border(1, FluentStrokes.AccentControlElevationBorder)),
                Sample("TextControlElevationBorder", Stack().Width(96).Height(48).CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Background(FluentColors.ControlFillColorDefault).Border(1, FluentStrokes.TextControlElevationBorder)))
            .Gap(24, 16);

        private static Node Sample(string name, Node shape) =>
            Column(shape, Text(name).TextStyle(FluentTextStyles.Caption)).Gap(6).Width(200);
    }

    [Example]
    public sealed partial class Elevations : Component
    {
        private static readonly (string Name, ElevationToken Token)[] Depths =
        [
            ("Layer", FluentElevation.Layer), ("Control", FluentElevation.Control), ("Card", FluentElevation.Card),
            ("Tooltip", FluentElevation.Tooltip), ("Flyout", FluentElevation.Flyout), ("Dialog", FluentElevation.Dialog),
        ];

        protected override Node Build()
        {
            WrapLayout wrap = Wrap().Gap(32, 32).Padding(16);
            foreach ((string name, ElevationToken token) in Depths)
            {
                wrap.Add(Stack(Text(name))
                    .AlignItems(Align.Center)
                    .Width(120).Height(72)
                    .Background(FluentColors.SolidBackgroundFillColorTertiary)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Elevation(token));
            }

            return wrap;
        }
    }
}
