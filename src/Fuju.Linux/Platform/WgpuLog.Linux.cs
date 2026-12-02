using System.Runtime.InteropServices;
using Fuju.Wgpu.Interop;

namespace Fuju.Wgpu;

internal static unsafe partial class WgpuLog
{
    internal static partial void Write(WGPULogLevel level, WGPUStringView message)
    {
        // Straight to file descriptor 2: System.Console would be linked into every executable for a diagnostic switch.
        byte* prefix = stackalloc byte[16] { (byte)'w', (byte)'g', (byte)'p', (byte)'u', (byte)' ', (byte)'[', (byte)('0' + (uint)level % 10), (byte)']', (byte)' ', 0, 0, 0, 0, 0, 0, 0 };
        Fuju.Linux.Interop.Libc.write(2, prefix, 9);
        if (message.Data != null)
        {
            nuint length = message.Length == nuint.MaxValue
                ? (nuint)MemoryMarshal.CreateReadOnlySpanFromNullTerminated(message.Data).Length
                : message.Length;
            Fuju.Linux.Interop.Libc.write(2, message.Data, length);
        }

        byte newline = (byte)'\n';
        Fuju.Linux.Interop.Libc.write(2, &newline, 1);
    }
}
