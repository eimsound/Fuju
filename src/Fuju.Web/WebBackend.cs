namespace Fuju.Web;

/// <summary>The graphics API a <see cref="WebPlatform"/> draws with.</summary>
public enum WebBackend : byte
{
    /// <summary>
    /// As a preference: WebGPU when the browser provides an adapter and a device, otherwise WebGL 2. As the
    /// active backend: none has been chosen yet (<see cref="WebPlatform.StartAsync"/> has not completed).
    /// </summary>
    Automatic,

    /// <summary>WebGPU, through emdawnwebgpu's <c>webgpu.h</c>.</summary>
    WebGpu,

    /// <summary>WebGL 2, the hand-written fallback.</summary>
    WebGl,
}
