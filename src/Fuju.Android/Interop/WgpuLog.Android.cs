using System.Runtime.InteropServices;
using Fuju.Android.Interop;
using Fuju.Wgpu.Interop;

namespace Fuju.Wgpu;

internal static unsafe partial class WgpuLog
{
    private static ReadOnlySpan<byte> Tag => "Fuju.Wgpu\0"u8;

    internal static partial void Write(WGPULogLevel level, WGPUStringView message)
    {
        int prio = level switch
        {
            WGPULogLevel.Error => AndroidNative.LogError,
            WGPULogLevel.Warn => AndroidNative.LogWarn,
            WGPULogLevel.Info => AndroidNative.LogInfo,
            WGPULogLevel.Debug => AndroidNative.LogDebug,
            _ => AndroidNative.LogVerbose,
        };

        byte* text = stackalloc byte[512];
        int copy = 0;
        if (message.Data != null)
        {
            int rawLength = message.Length == nuint.MaxValue
                ? MemoryMarshal.CreateReadOnlySpanFromNullTerminated(message.Data).Length
                : (int)Math.Min(message.Length, 511);
            copy = Math.Clamp(rawLength, 0, 511);
            if (copy > 0)
                Buffer.MemoryCopy(message.Data, text, 511, copy);
        }

        text[copy] = 0;
        fixed (byte* tag = Tag)
            AndroidNative.__android_log_write(prio, tag, text);
    }
}
