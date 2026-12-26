using System.Buffers.Binary;
using Fuju.Imaging.Png;

namespace Fuju.Tests.Imaging;

/// <summary>Locates the PNG corpus and repairs checksums after changes to the test input.</summary>
internal static class PngTestSupport
{
    private static string? s_data;

    /// <summary>
    /// The test data: the part of tests/data that the test project copies into data/ next to the test assembly (JIT)
    /// or the Native AOT test executable.
    /// </summary>
    public static string DataDirectory => s_data ??= Find();

    private static string Find()
    {
        string directory = System.IO.Path.Combine(AppContext.BaseDirectory, "data");
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"The test data was not found at {directory}; the test project copies it there when it builds.");
        return directory;
    }

    /// <summary>Recomputes every chunk's CRC that the chunk lengths still reach.</summary>
    public static void FixCrcs(byte[] data)
    {
        int at = 8;
        while (at + 12 <= data.Length)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            if (length > (uint)(data.Length - at - 12))
                return;
            uint crc = PngCrc.Compute(data.AsSpan(at + 4, (int)length + 4));
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(at + 8 + (int)length), crc);
            at += 12 + (int)length;
        }
    }
}
