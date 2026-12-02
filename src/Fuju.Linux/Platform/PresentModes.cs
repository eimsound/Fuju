using Fuju.Wgpu.Interop;

namespace Fuju.Linux.Platform;

/// <summary>The present mode each backend configures its windows' surfaces with.</summary>
/// <remarks>
/// <para>
/// <b>Wayland: mailbox.</b> Frames are paced by <c>wl_surface.frame</c> callbacks, so the swap chain only has to never
/// block. A frame is only presented after the previous one's callback, so FIFO would never have an image waiting
/// either; mailbox is chosen because it cannot wait in <c>vkQueuePresentKHR</c> even when a present does come early
/// (FIFO in Mesa's Wayland WSI waits there for a callback of its own, which a hidden window does not get).
/// </para>
/// <para>
/// <b>X11: mailbox, paced by Present.</b> Each frame asks the Present extension for a notification at the next
/// vertical blank and the next frame waits for it, the same scheme as Wayland's frame callbacks; the swap chain must
/// then not block. Without Present, FIFO's blocking present paces frames.
/// </para>
/// <para>
/// A mode the surface does not support falls back to FIFO, which every surface supports.
/// </para>
/// </remarks>
internal static class PresentModes
{
    /// <summary>The present mode for windows of <paramref name="backend"/>.</summary>
    /// <param name="backend">The window system.</param>
    /// <param name="pacedByPlatform">
    /// Whether the platform throttles frames itself (Wayland frame callbacks, X11 Present notifications), so that the
    /// swap chain must never block; otherwise (X11 without Present) FIFO's blocking present paces frames.
    /// </param>
    public static WGPUPresentMode For(LinuxBackend backend, bool pacedByPlatform = true) =>
        backend == LinuxBackend.Wayland || pacedByPlatform ? WGPUPresentMode.Mailbox : WGPUPresentMode.Fifo;
}
