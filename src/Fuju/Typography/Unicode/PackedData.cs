using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Typography.Unicode;

/// <summary>Reads the little-endian 16- and 32-bit values that the generated tables store as bytes.</summary>
/// <remarks>
/// The tables are <c>ReadOnlySpan&lt;byte&gt;</c> properties over static data. Wider element types would compile to
/// <c>RuntimeHelpers.CreateSpan</c>, which the unoptimised JIT used by Debug builds and Hot Reload calls instead of
/// expanding, allocating on every access. Reads do not check bounds: indexes come from the generated tables.
/// </remarks>
internal static class PackedData
{
    /// <summary>The 16-bit value at <paramref name="index"/> (counted in values, not bytes).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ushort Read16(ReadOnlySpan<byte> data, nint index)
    {
        ushort value = Unsafe.ReadUnaligned<ushort>(ref Unsafe.Add(ref MemoryMarshal.GetReference(data), index * 2));
        return BitConverter.IsLittleEndian ? value : BinaryPrimitives.ReverseEndianness(value);
    }

    /// <summary>The 32-bit value at <paramref name="index"/> (counted in values, not bytes).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Read32(ReadOnlySpan<byte> data, nint index)
    {
        uint value = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref MemoryMarshal.GetReference(data), index * 4));
        return BitConverter.IsLittleEndian ? value : BinaryPrimitives.ReverseEndianness(value);
    }

    /// <summary>Finds <paramref name="value"/> in ascending 16-bit values; returns its index, or -1.</summary>
    internal static int Search16(ReadOnlySpan<byte> data, uint value)
    {
        int low = 0, high = (data.Length / 2) - 1;
        while (low <= high)
        {
            int middle = (low + high) >>> 1;
            uint found = Read16(data, middle);
            if (found == value)
            {
                return middle;
            }

            if (found < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }

    /// <summary>Finds <paramref name="value"/> in ascending 32-bit values; returns its index, or -1.</summary>
    internal static int Search32(ReadOnlySpan<byte> data, uint value)
    {
        int low = 0, high = (data.Length / 4) - 1;
        while (low <= high)
        {
            int middle = (low + high) >>> 1;
            uint found = Read32(data, middle);
            if (found == value)
            {
                return middle;
            }

            if (found < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }
}
