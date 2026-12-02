using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>
/// The Unicode Consortium's conformance test files, kept Brotli-compressed in <c>Data/</c> next to these tests. The test
/// project copies them into <c>data/unicode/</c> next to the test assembly (JIT) or executable (Native AOT), where they
/// are read: they stay files beside the tests, so neither the test assembly nor the framework carries them.
/// </summary>
/// <remarks>Regenerated with the tables by <c>tools/unicode/GenerateUnicodeData.cs</c>.</remarks>
internal static class UnicodeTestData
{
    /// <summary>The lines of a test file, such as <c>LineBreakTest.txt</c>.</summary>
    public static string[] ReadLines(string fileName)
    {
        string path = System.IO.Path.Combine(FindDirectory(), fileName + ".br");
        using var file = File.OpenRead(path);
        using var brotli = new BrotliStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(brotli, Encoding.UTF8);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines.ToArray();
    }

    /// <summary>Parses hexadecimal code points separated by spaces into UTF-16, recording where each code point starts.</summary>
    public static string ToUtf16(ReadOnlySpan<string> hex, List<int>? starts = null)
    {
        var builder = new StringBuilder();
        foreach (string h in hex)
        {
            starts?.Add(builder.Length);
            builder.Append(char.ConvertFromUtf32(int.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
        }

        return builder.ToString();
    }

    private static string FindDirectory()
    {
        string directory = System.IO.Path.Combine(AppContext.BaseDirectory, "data", "unicode");
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"The Unicode test files were not found at {directory}; the test project copies them there when it builds.");
        }

        return directory;
    }
}
