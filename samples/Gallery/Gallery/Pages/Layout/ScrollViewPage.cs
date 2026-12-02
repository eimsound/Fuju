using System.Globalization;
using Fuju.Input;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("scroll-view", "Scroll view", PageGroup.Layout, Icon = nameof(FluentIcons.ArrowSort20Regular), Order = 3,
    Description = "ScrollView shows part of larger content, vertically, horizontally or both, with the wheel, the trackpad and its momentum, the keyboard (when focused) and scroll bars. Scrolling never lays out. The scroll bars follow the system's setting, or Settings > Scroll bars.",
    Keywords = "scroll scrollview scroller scrollbar overflow wheel trackpad momentum nested scrollto smooth onscroll keyboard page")]
public sealed partial class ScrollViewPage : Component
{
    protected override Node Build() => Column(
            Example<Vertical>("scroll-vertical", "Vertical", "Click inside and use the arrows, Page Up and Down, Home and End, or Space. The second has its scroll bars turned off."),
            Example<BothAxes>("scroll-both", "Both axes", "Content wider and taller than its box; Shift with the wheel scrolls across."),
            Example<Nested>("scroll-nested", "Nested", "An inner scroller takes the wheel until it reaches its edge, then the outer one moves; a gesture and its momentum stay with the one that took it."),
            Example<FromCode>("scroll-code", "From code", "ScrollTo and ScrollBy, at once or smoothly; ScrollOffset and MaxScrollOffset are tracked state."),
            Example<Events>("scroll-events", "Scroll events and hidden bars", "OnScroll sees every wheel and trackpad event over a node; this box handles them itself and has no scroll bars."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Vertical : Component
    {
        protected override Node Build() => Row(
            ScrollView(Column(For(() => Enumerable.Range(1, 30), i => i, i => Text("Line " + i.ToString(CultureInfo.InvariantCulture)))).Gap(6).Padding(12))
                .Height(200).Width(200)
                .Area(),
            ScrollView(Column(For(() => Enumerable.Range(1, 30), i => i, i => Text("No bars, line " + i.ToString(CultureInfo.InvariantCulture)))).Gap(6).Padding(12))
                .ScrollBars(false)
                .Height(200).Width(200)
                .Area())
            .Gap(16);
    }

    [Example]
    public sealed partial class BothAxes : Component
    {
        protected override Node Build() =>
            ScrollView(
                Grid([96, 96, 96, 96, 96, 96, 96, 96],
                    For(() => Enumerable.Range(0, 64), i => i, i => Box(i.ToString(CultureInfo.InvariantCulture), i % 3).Height(64)))
                .Gap(8)
                .Padding(8),
                ScrollAxes.Vertical | ScrollAxes.Horizontal)
            .Width(420).Height(220)
            .Area();
    }

    [Example]
    public sealed partial class Nested : Component
    {
        protected override Node Build() =>
            ScrollView(Column(
                    Text("Outer content above"),
                    ScrollView(Column(For(() => Enumerable.Range(1, 20), i => i, i => Text("Inner line " + i.ToString(CultureInfo.InvariantCulture)))).Gap(6).Padding(8))
                        .Height(120)
                        .Background(FluentColors.SubtleFillColorSecondary),
                    Column(For(() => Enumerable.Range(1, 12), i => i, i => Text("Outer line " + i.ToString(CultureInfo.InvariantCulture)))).Gap(6))
                .Gap(8).Padding(12))
            .Height(240)
            .Area();
    }

    [Example]
    public sealed partial class FromCode : Component
    {
        private readonly ScrollViewNode _scroller = ScrollView(Column(For(() => Enumerable.Range(1, 100), i => i, i => Text("Item " + i.ToString(CultureInfo.InvariantCulture)))).Gap(6).Padding(12));

        protected override Node Build() => Column(
            Row(
                Button("Top", () => _scroller.ScrollTo(0, 0, animate: true)),
                Button("Down a page", () => _scroller.ScrollBy(0, _scroller.ViewportSize.Height, animate: true)),
                Button("Bottom, at once", () => _scroller.ScrollTo(0, _scroller.MaxScrollOffset.Y))).Gap(8),
            Text(() => "Offset " + _scroller.ScrollOffset.Y.ToString("0", CultureInfo.InvariantCulture) + " of " + _scroller.MaxScrollOffset.Y.ToString("0", CultureInfo.InvariantCulture))
                .TestId("scroll-offset"),
            _scroller.Height(180).Area())
            .Gap(12);
    }

    [Example]
    public sealed partial class Events : Component
    {
        [State] public partial float Zoom { get; set; } = 1;

        protected override Node Build() =>
            Stack(
                Text(() => "Zoom " + Zoom.ToString("0.00", CultureInfo.InvariantCulture) + " (scroll here)").FontSize(() => 14 * Zoom))
                .AlignItems(Align.Center)
                .Height(120)
                .Area()
                .Clip()
                .OnScroll(e =>
                {
                    Zoom = Math.Clamp(Zoom * (1 - e.DeltaY / 400), 0.5f, 2.5f);
                    e.Handled = true;
                })
                .TestId("scroll-zoom");
    }
}
