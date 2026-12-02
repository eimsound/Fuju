using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Linux.Interop;
using Fuju.Linux.Wayland.Interop;

namespace Fuju.Linux.Wayland.Protocols;

/// <summary>
/// Lays out the wl_interface tables described by <see cref="ExtensionTables"/> and reads the core ones from
/// libwayland-client (see <c>tools/linux/wayland/generate.cs</c>).
/// </summary>
internal static unsafe partial class WaylandProtocols
{
    /// <summary>Every interface table, in interface order; valid after <see cref="Load"/>.</summary>
    internal static WlInterface** All;

    /// <summary>Reads the core tables from <paramref name="library"/> and builds the others; returns why not, or null.</summary>
    internal static string? Load(ref SharedLibrary library)
    {
        WlInterface** all = (WlInterface**)NativeMemory.AllocZeroed((nuint)InterfaceCount, (nuint)sizeof(nint));

        // Core: NUL-separated symbol names.
        ReadOnlySpan<byte> symbols = CoreSymbols;
        for (int i = 0; i < CoreCount; i++)
        {
            int end = symbols.IndexOf((byte)0);
            all[i] = (WlInterface*)library.Symbol(symbols[..(end + 1)]);
            symbols = symbols[(end + 1)..];
        }
        if (!library.IsComplete)
        {
            NativeMemory.Free(all);
            return library.Error;
        }

        // Extensions: first the interface structs, so that type entries can point at any of them.
        for (int i = CoreCount; i < InterfaceCount; i++)
            all[i] = (WlInterface*)NativeMemory.AllocZeroed((nuint)sizeof(WlInterface));

        // The description lives in the executable's read-only data, so pointers into it stay valid.
        byte* p = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(ExtensionTables));
        byte* end2 = p + ExtensionTables.Length;
        for (int i = CoreCount; i < InterfaceCount; i++)
        {
            WlInterface* iface = all[i];
            iface->Name = p;
            p += Libc.strlen(p) + 1;
            iface->Version = *p++;
            iface->MethodCount = *p++;
            iface->EventCount = *p++;
            iface->Methods = Messages(ref p, iface->MethodCount, all);
            iface->Events = Messages(ref p, iface->EventCount, all);
        }
        if (p != end2)
            throw new InvalidOperationException("The Wayland protocol tables are inconsistent with their description.");

        All = all;
        Assign(all);
        return null;
    }

    private static WlMessage* Messages(ref byte* p, int count, WlInterface** all)
    {
        if (count == 0)
            return null;
        WlMessage* messages = (WlMessage*)NativeMemory.AllocZeroed((nuint)count, (nuint)sizeof(WlMessage));
        for (int m = 0; m < count; m++)
        {
            messages[m].Name = p;
            p += Libc.strlen(p) + 1;
            messages[m].Signature = p;
            p += Libc.strlen(p) + 1;
            int types = *p++;
            WlInterface** table = (WlInterface**)NativeMemory.AllocZeroed((nuint)Math.Max(types, 1), (nuint)sizeof(nint));
            for (int t = 0; t < types; t++)
            {
                int number = *p++;
                table[t] = number == 0 ? null : all[number - 1];
            }
            messages[m].Types = table;
        }
        return messages;
    }
}
