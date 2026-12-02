using Fuju.Linux.Platform;

namespace Fuju.Linux.X11;

/// <summary>The window's blur region through KWin's <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>; see <see cref="LinuxWindow"/>'s material part.</summary>
internal sealed unsafe partial class X11Window
{
    /// <summary>The factory the transparent-surface code sets (<see cref="LinuxWindow.Materials"/>); not created before it.</summary>
    private sealed class BlurProperties(X11Window window) : MaterialFactory
    {
        public override MaterialPart Create() => new BlurProperty(window);
    }

    /// <summary>The window's property, in window pixels: the request's logical pixels times the window's scale.</summary>
    private sealed class BlurProperty : MaterialPart
    {
        private readonly X11Window _window;
        private readonly X11Display.KdeBlur _blur;
        private readonly Action _changed;

        public BlurProperty(X11Window window)
        {
            _window = window;
            _changed = () => window.Events.OnMaterialSupportChanged();
            _blur = window._display.GetKdeBlur();
            _blur.Watch(_changed);
        }

        public override bool CompositorBlurs => _blur.CanBlur;

        public override void Apply(Rect bounds, CornerRadii radii)
        {
            float s = _window.Scale;
            _blur.SetRegion(_window.Id, new Rect(bounds.X * s, bounds.Y * s, bounds.Width * s, bounds.Height * s),
                new CornerRadii(radii.TopLeft * s, radii.TopRight * s, radii.BottomRight * s, radii.BottomLeft * s));
            _window._display.Flush();
        }

        public override void Release()
        {
            _blur.Unwatch(_changed);
            _blur.SetRegion(_window.Id, default, default);
        }
    }
}
