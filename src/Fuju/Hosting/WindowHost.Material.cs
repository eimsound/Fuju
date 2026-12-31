using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>A system material behind a popup's content (see <see cref="PopupOptions.Backdrop"/>).</summary>
/// <remarks>
/// An application that never asks for a material pays for none of this: the host calls the abstract
/// <see cref="HostMaterial"/>, whose one implementation only <see cref="PopupOptions.Backdrop"/>'s setter reaches.
/// </remarks>
public sealed partial class WindowHost
{
    /// <summary>The node whose background the material replaces while it is shown, painted with <see cref="MaterialFill"/> instead.</summary>
    internal Node? MaterialNode => _extensions?.MaterialNode;

    /// <summary>What <see cref="MaterialNode"/> paints instead of its background: nothing, or the tint over a bare blur.</summary>
    internal Color MaterialFill => _extensions?.MaterialFill ?? default;

    /// <summary>The material request last sent to the platform, for tests and tools; default when none was.</summary>
    internal MaterialRequest SentMaterial => _extensions?.SentMaterial ?? default;

    internal void SetMaterial(HostMaterial? material)
    {
        if (material is not null)
            EnsureExtensions().Material = material;
    }

    internal void AttachBackdrop(in Backdrop backdrop) => EnsureExtensions().Backdrop = new WindowBackdrop(backdrop);

    /// <inheritdoc/>
    public void OnMaterialSupportChanged()
    {
        if (_closed)
            return;
        _extensions?.OnMaterialSupportChanged();
        InvalidatePaint();
    }

    /// <summary>Changes the backdrop of an open window; see <see cref="AppWindow.Backdrop"/>.</summary>
    internal void SetBackdrop(in Backdrop backdrop)
    {
        if (_closed || IsPopup || _window is not { } window)
            return;
        window.SetBackdrop(backdrop);
        EnsureExtensions().SetBackdrop(backdrop);
        InvalidatePaint();
        RequestFrame();
    }

    /// <summary>
    /// Tells a window's platform whether its theme is dark (see <see cref="IPlatformWindow.SetAppearance"/>): when the
    /// window opens and whenever the system's appearance or the application's theme settings change, even if the theme's
    /// darkness did not, since what the platform does may depend on the system's (macOS follows the system where the two
    /// agree).
    /// </summary>
    private void SendAppearance(bool dark) => _window?.SetAppearance(dark);

    /// <summary>
    /// What the window clears to: its background colour, unless the backdrop is transparent or the platform shows the
    /// material stated for its system, which shows where the content does not paint.
    /// </summary>
    private Color ClearColor(WindowExtensions? ext)
    {
        if (_description.Background is { } background)
            return background;
        if (ext is not null && ext.TryGetClearColor(out Color color))
            return color;
        return PaintTheme.Get(ThemeColors.WindowBackground);
    }

    /// <summary>What a non-popup window with a non-solid backdrop does for its clear colour.</summary>
    internal abstract class HostBackdrop
    {
        public abstract void Set(in Backdrop backdrop);

        public abstract void OnSupportChanged();

        public abstract Color ClearColor(WindowHost host);
    }

    private sealed class WindowBackdrop(Backdrop backdrop) : HostBackdrop
    {
        private Backdrop _backdrop = backdrop;
        private byte _shown; // 0 not asked yet, 1 none, 2 the whole material, 3 a bare blur.

        public override void Set(in Backdrop backdrop)
        {
            _backdrop = backdrop;
            _shown = 0;
        }

        public override void OnSupportChanged() => _shown = 0;

        public override Color ClearColor(WindowHost host)
        {
            if (_backdrop.IsTransparent)
                return Color.Transparent;
            if (!_backdrop.IsSolid && !host.IsPopup && host._theme.Variant != ThemeVariant.HighContrast)
            {
                if (_shown == 0)
                {
                    _shown = host._window!.GetMaterialSupport(_backdrop) switch
                    {
                        MaterialSupport.Full => 2,
                        MaterialSupport.Blur => 3,
                        _ => 1,
                    };
                }

                if (_shown == 2)
                    return Color.Transparent;
                if (_shown == 3)
                {
                    // A bare blur (a compositor's): the tint of the theme over it, as behind a popup.
                    if (_backdrop.Windows.AcrylicTint is null && host.TryGetTransitionBlurTint(out Color blurTint))
                        return blurTint;
                    MaterialTint tint = _backdrop.Windows.AcrylicTint ?? FluentAcrylic.Tint(host._theme.IsDark);
                    return tint.TintColor.WithAlpha(tint.LuminosityOpacity);
                }
            }

            return host.PaintTheme.Get(ThemeColors.WindowBackground);
        }
    }

    /// <summary>What a host with a material does around painting.</summary>
    internal abstract class HostMaterial
    {
        public abstract Node? Node { get; }

        public abstract Color Fill { get; }

        public abstract MaterialRequest Sent { get; }

        /// <summary>Before the tree paints: decides what the content's root paints in place of its background.</summary>
        public abstract void BeforePaint();

        /// <summary>After the tree painted: sends the shape the root has now, if it changed.</summary>
        public abstract void AfterPaint();

        public abstract void OnSupportChanged();
    }

    /// <summary>Creates the material part of a popup host; see <see cref="PopupOptions.Backdrop"/>.</summary>
    internal static HostMaterial CreatePopupMaterial(WindowHost host, Backdrop backdrop) => new PopupMaterial(host, backdrop);

    /// <summary>
    /// The material behind a popup's content: the frame of the content's root, at its painted position (its translation while it
    /// slides in), inside its border when the background stops at the border, with its corner radii and its opacity.
    /// </summary>
    private sealed class PopupMaterial(WindowHost host, Backdrop backdrop) : HostMaterial
    {
        private Node? _node;
        private Color _fill;
        private MaterialSupport _support;
        private bool _supportKnown;
        private MaterialSupport _drawn; // What the root was painted for.
        private MaterialRequest _sent;

        public override Node? Node => _node;

        public override Color Fill => _fill;

        public override MaterialRequest Sent => _sent;

        public override void BeforePaint()
        {
            Theme theme = host._theme;
            MaterialSupport support = MaterialSupport.None;
            if (theme.Variant != ThemeVariant.HighContrast && host._window is { } window)
            {
                if (!_supportKnown)
                {
                    _support = window.GetMaterialSupport(backdrop);
                    _supportKnown = true;
                }

                support = _support;
            }

            _drawn = support;
            Node? root = host._root;
            switch (support)
            {
                case MaterialSupport.Full:
                    SetFill(root, Color.Transparent);
                    break;
                case MaterialSupport.Blur:
                    if (backdrop.Windows.AcrylicTint is null && host.TryGetTransitionBlurTint(out Color blurTint))
                    {
                        SetFill(root, blurTint);
                    }
                    else
                    {
                        MaterialTint tint = backdrop.Windows.AcrylicTint ?? FluentAcrylic.Tint(theme.IsDark);
                        SetFill(root, tint.TintColor.WithAlpha(tint.LuminosityOpacity));
                    }
                    break;
                default:
                    SetFill(null, default);
                    break;
            }
        }

        private void SetFill(Node? node, Color fill)
        {
            if (node == _node && fill == _fill)
                return;
            _node?.MarkPaintDirty();
            _node = node;
            _fill = fill;
            node?.MarkPaintDirty();
        }

        public override void AfterPaint()
        {
            MaterialRequest request = _drawn == MaterialSupport.None || host._root is not { } root ? default : Shape(root);
            if (request == _sent || host._window is not { } window)
                return;
            _sent = request;
            window.SetMaterial(request);
        }

        public override void OnSupportChanged() => _supportKnown = false;

        private MaterialRequest Shape(Node root)
        {
            Rect frame = root.FrameBounds; // Where the root paints the background that the material replaces.
            Rect bounds = new(root.Position.X + frame.X, root.Position.Y + frame.Y, frame.Width, frame.Height);
            CornerRadii radii = default;
            float opacity = 1;
            Color fallback = default;
            if (root.StyleDataOrNull is { } style)
            {
                ref readonly ResolvedStyle r = ref style.Current;
                radii = r.RadiiFor(root.IsRightToLeft); // As painted: start and end resolved in the content's direction.
                opacity = r.Opacity;
                fallback = r.Background;
                if (r.InsideBorder)
                {
                    // As the fallback fill is painted (StylePainter.PaintDecoration): inside the border, with the radii reduced by it.
                    Edges widths = r.BorderWidths.Resolve(root.IsRightToLeft);
                    bounds = bounds.Deflate(widths);
                    radii = new CornerRadii(
                        MathF.Max(0, radii.TopLeft - MathF.Max(widths.Left, widths.Top)),
                        MathF.Max(0, radii.TopRight - MathF.Max(widths.Right, widths.Top)),
                        MathF.Max(0, radii.BottomRight - MathF.Max(widths.Right, widths.Bottom)),
                        MathF.Max(0, radii.BottomLeft - MathF.Max(widths.Left, widths.Bottom)));
                }

                if (r.HasTransform)
                {
                    // Where the root's transform draws its frame (the node's map, about its position); a material is an
                    // upright rectangle, so a turned or skewed root's covers the frame's bounds, with square corners.
                    var map = AffineTransform.CreateTranslation(-root.Position.X, -root.Position.Y)
                        * r.MapIn(root.Size, keepZeroScale: true)
                        * AffineTransform.CreateTranslation(root.Position.X, root.Position.Y);
                    bounds = map.MapBounds(bounds);
                    if (map.IsRectilinear)
                    {
                        float sx = MathF.Abs(map.M11 + map.M21), sy = MathF.Abs(map.M12 + map.M22);
                        float s = MathF.Min(sx, sy);
                        radii = new CornerRadii(radii.TopLeft * s, radii.TopRight * s, radii.BottomRight * s, radii.BottomLeft * s);
                    }
                    else
                    {
                        radii = default;
                    }
                }
            }

            return new MaterialRequest(backdrop, bounds, radii)
            {
                Opacity = opacity,
                IsDark = host._theme.IsDark,
                Fallback = fallback,
                Tint = backdrop.Windows.AcrylicTint ?? FluentAcrylic.Tint(host._theme.IsDark),
            };
        }
    }
}

/// <summary>
/// Fluent's acrylic tint: WinUI's <c>AcrylicInAppFillColorDefaultBrush</c> and <c>AcrylicBackgroundFillColorDefaultBrush</c>
/// (the same values; <c>controls/dev/Materials/Acrylic/AcrylicBrush_themeresources.xaml</c>, see <c>FluentTokens.md</c>).
/// </summary>
internal static class FluentAcrylic
{
    /// <summary>The tint in a light or dark theme: <c>#FCFCFC</c> at 0 with luminosity 0.85, or <c>#2C2C2C</c> at 0.15 with luminosity 0.96.</summary>
    public static MaterialTint Tint(bool dark) => dark
        ? new MaterialTint(Color.Rgb(0x2C, 0x2C, 0x2C), 0.15f, 0.96f) // Source: AcrylicBrush_themeresources.xaml (104537a2), Default dictionary: TintColor #2C2C2C, TintOpacity 0.15, TintLuminosityOpacity 0.96.
        : new MaterialTint(Color.Rgb(0xFC, 0xFC, 0xFC), 0f, 0.85f); // Source: AcrylicBrush_themeresources.xaml (104537a2), Light dictionary: TintColor #FCFCFC, TintOpacity 0, TintLuminosityOpacity 0.85.
}
