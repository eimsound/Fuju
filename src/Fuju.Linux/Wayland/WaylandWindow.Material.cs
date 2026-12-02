using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland;

/// <summary>The window's blur region through <c>ext_background_effect_surface_v1</c>; see <see cref="LinuxWindow"/>'s material part.</summary>
internal sealed unsafe partial class WaylandWindow
{
    /// <summary>The factory the transparent-surface code sets (<see cref="LinuxWindow.Materials"/>); not created before it.</summary>
    private sealed class BlurRegions(WaylandWindow window) : MaterialFactory
    {
        public override MaterialPart Create() => new BlurRegion(window);
    }

    /// <summary>The surface's effect object, in surface-local (logical) coordinates.</summary>
    private sealed class BlurRegion : MaterialPart
    {
        private readonly WaylandWindow _window;
        private readonly WaylandDisplay.BackgroundEffects? _effects;
        private readonly Action _changed;
        private nint _effect;

        public BlurRegion(WaylandWindow window)
        {
            _window = window;
            _changed = () => window.Events.OnMaterialSupportChanged();
            _effects = window._display.GetBackgroundEffects();
            if (_effects is null)
                return;
            _effect = _effects.ForSurface(window._surface);
            _effects.Watch(_changed);
        }

        public override bool CompositorBlurs => _effects?.CanBlur ?? false;

        public override void Apply(Rect bounds, CornerRadii radii) => _effects?.SetRegion(_effect, bounds, radii);

        public override void Release()
        {
            _effects?.Unwatch(_changed);
            if (_effect != 0)
                ExtBackgroundEffectSurfaceV1.Destroy(_effect);
            _effect = 0;
        }
    }
}
