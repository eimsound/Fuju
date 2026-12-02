using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>System materials (<see cref="IPlatformWindow.SetMaterial"/>): the compositor's blur behind a region.</summary>
/// <remarks>
/// <para>
/// The window reads only <see cref="Backdrop.Linux"/>. No Linux compositor offers a material with a tint; the ones that blur do it behind a region the client gives
/// (Wayland: <c>ext-background-effect-v1</c>, see <c>WaylandDisplay.Materials.cs</c>; X11: KWin's
/// <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>, see <c>X11Display.Materials.cs</c>). So the support is
/// <see cref="MaterialSupport.Blur"/> where the compositor blurs now and the surface has alpha, and the core paints the
/// acrylic tint over it; otherwise <see cref="MaterialSupport.None"/> and the core paints the solid fallback colour.
/// </para>
/// <para>
/// A compositor cannot fade its blur: the region is set while the request's opacity is above zero and removed at zero,
/// so the blur appears at once while the content fades in over it. The request is applied with the window's next
/// commit (Wayland) or at once (X11).
/// </para>
/// </remarks>
internal abstract partial class LinuxWindow
{
    private MaterialPart? _material;

    /// <summary>
    /// Makes the window's blur part; set by the backend when the window's surface has alpha that the compositor composes
    /// (a popup that is not opaque, a window with a backdrop), and null until then: materials need such a surface. Only
    /// that code creates a factory, so that applications without materials keep none of the blur code.
    /// </summary>
    private protected MaterialFactory? Materials { get; set; }

    /// <summary>Creates a window's blur part.</summary>
    private protected abstract class MaterialFactory
    {
        public abstract MaterialPart Create();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The first question creates the window's blur part, which binds or reads what the compositor offers without a
    /// round trip (this runs inside a frame) and from then on tells the core when that changes; until the compositor's
    /// answer arrives the support is <see cref="MaterialSupport.None"/>.
    /// </remarks>
    public MaterialSupport GetMaterialSupport(in Backdrop backdrop)
    {
        if (IsClosed || Materials is not { } materials || backdrop.Linux != LinuxBackdrop.Blur)
            return MaterialSupport.None;
        return (_material ??= materials.Create()).CompositorBlurs ? MaterialSupport.Blur : MaterialSupport.None;
    }

    /// <inheritdoc />
    public void SetMaterial(in MaterialRequest request)
    {
        if (IsClosed || Materials is not { } materials)
            return;
        if (_material is null)
        {
            if (request.Backdrop.Linux != LinuxBackdrop.Blur)
                return;
            _material = materials.Create();
        }

        bool shown = request.Backdrop.Linux == LinuxBackdrop.Blur && request.Opacity > 0;
        _material.Apply(shown ? request.Bounds : default, request.Radii);
    }

    /// <summary>A window's blur region, and the watch on what the compositor offers.</summary>
    private protected abstract class MaterialPart
    {
        /// <summary>Whether the compositor blurs behind regions now.</summary>
        public abstract bool CompositorBlurs { get; }

        /// <summary>Blurs behind a rounded rectangle in logical pixels of the surface, or nothing (an empty rectangle).</summary>
        public abstract void Apply(Rect bounds, CornerRadii radii);

        /// <summary>Removes the region and the watch; the window is closing.</summary>
        public abstract void Release();
    }
}
