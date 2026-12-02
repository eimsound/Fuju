using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland;

/// <summary>The compositor's background blur (<c>ext_background_effect_manager_v1</c>), for system materials.</summary>
/// <remarks>
/// <para>
/// <b>The protocol.</b> <c>ext-background-effect-v1</c> (wayland-protocols 1.45, staging; pinned at 1.50, where
/// <c>capability.blur</c> is 1): the manager's <c>capabilities</c> event says whether the compositor blurs, when the
/// global is bound and whenever that changes (KWin loads and unloads its blur effect; the global itself stays); a
/// surface's <c>ext_background_effect_surface_v1.set_blur_region</c> gives the region, double-buffered until the
/// surface's next commit. It has no tint and no corner radius: the core paints the tint (<c>MaterialSupport.Blur</c>)
/// and the region approximates the corners (<see cref="MaterialRegion"/>). Compositors that implement it: KWin 6.7,
/// Mutter 51, Hyprland 0.56 (popups only with <c>decoration:blur:popups</c>), niri 26.04, cosmic-comp epoch 1.3.
/// </para>
/// <para>
/// <b>Pay for use.</b> The registry only remembers the global's name; it is bound the first time a window asks whether
/// it can show a material, and its capabilities arrive with the next dispatch (until then there is no blur).
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandDisplay
{
    private const uint BackgroundEffectVersion = 1;

    private uint _backgroundEffectName;
    private uint _backgroundEffectOffered;
    private MaterialGlobal? _backgroundEffects; // The registry reaches it only through this abstract type.

    private void OnBackgroundEffectGlobal(uint name, uint version)
    {
        _backgroundEffectName = name;
        _backgroundEffectOffered = version;
    }

    private void OnBackgroundEffectGlobalRemoved(uint name)
    {
        if (name == 0 || name != _backgroundEffectName)
            return;
        _backgroundEffectName = 0;
        _backgroundEffects?.OnGlobalRemoved();
    }

    /// <summary>
    /// The compositor's background effects, bound on first use; <see langword="null"/> if the compositor offers no
    /// <c>ext_background_effect_manager_v1</c>.
    /// </summary>
    internal BackgroundEffects? GetBackgroundEffects()
    {
        if (_backgroundEffects is null && _backgroundEffectName != 0)
        {
            Bind(_backgroundEffectName, ExtBackgroundEffectManagerV1.Interface, _backgroundEffectOffered, BackgroundEffectVersion, out nint manager);
            _backgroundEffects = new BackgroundEffects(this, manager);
            Flush(); // The capabilities arrive in reply, with the next dispatch: no round trip, since this runs inside a frame.
        }

        return (BackgroundEffects?)_backgroundEffects;
    }

    /// <summary>What the registry tells a bound material global.</summary>
    internal abstract class MaterialGlobal(LinuxPlatform platform) : WaylandListener(platform)
    {
        public abstract void OnGlobalRemoved();
    }

    /// <summary>The bound manager, its capabilities, and the windows to tell when they change.</summary>
    internal sealed class BackgroundEffects : MaterialGlobal
    {
        private readonly WaylandDisplay _display;
        private readonly List<Action> _changed = [];
        private nint _manager;
        private uint _capabilities;

        public BackgroundEffects(WaylandDisplay display, nint manager)
            : base(display.Platform)
        {
            _display = display;
            _manager = manager;
            Listen(manager);
        }

        /// <summary>Whether the compositor blurs behind regions now.</summary>
        public bool CanBlur => _manager != 0 && (_capabilities & ExtBackgroundEffectManagerV1.Capability.Blur) != 0;

        /// <summary>Calls <paramref name="changed"/> whenever <see cref="CanBlur"/> may have changed.</summary>
        public void Watch(Action changed) => _changed.Add(changed);

        /// <summary>Stops calling <paramref name="changed"/>.</summary>
        public void Unwatch(Action changed) => _changed.Remove(changed);

        /// <summary>The effect object of a surface (one per surface), which the caller destroys before the surface.</summary>
        public nint ForSurface(nint surface) => _manager == 0 ? 0 : ExtBackgroundEffectManagerV1.GetBackgroundEffect(_manager, surface);

        /// <summary>
        /// Sets a surface's blur region to a rounded rectangle in surface-local coordinates, or removes it
        /// (<paramref name="bounds"/> empty); applied with the surface's next commit.
        /// </summary>
        public void SetRegion(nint effect, Rect bounds, CornerRadii radii)
        {
            if (effect == 0)
                return;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                ExtBackgroundEffectSurfaceV1.SetBlurRegion(effect, 0);
                return;
            }

            float radius = Math.Max(Math.Max(radii.TopLeft, radii.TopRight), Math.Max(radii.BottomLeft, radii.BottomRight));
            Span<RegionRect> rects = stackalloc RegionRect[Math.Min(MaterialRegion.Capacity(radius), 512)];
            int count = MaterialRegion.Build(bounds, radii, rects);
            nint region = WlCompositor.CreateRegion(_display.Compositor);
            for (int i = 0; i < count; i++)
                WlRegion.Add(region, rects[i].X, rects[i].Y, rects[i].Width, rects[i].Height);
            ExtBackgroundEffectSurfaceV1.SetBlurRegion(effect, region);
            WlRegion.Destroy(region); // set_blur_region copies it.
        }

        public override void OnGlobalRemoved()
        {
            if (_manager != 0)
                ExtBackgroundEffectManagerV1.Destroy(_manager);
            _manager = 0;
            Notify();
        }

        protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
        {
            if (opcode != ExtBackgroundEffectManagerV1.Events.Capabilities)
                return;
            uint capabilities = args[0].U;
            if (capabilities == _capabilities)
                return;
            _capabilities = capabilities;
            Notify();
        }

        private void Notify()
        {
            foreach (Action changed in _changed.ToArray())
                changed();
        }
    }
}
