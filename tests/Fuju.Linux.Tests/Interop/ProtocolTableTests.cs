using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Tests.Interop;

/// <summary>
/// The Wayland interface tables that <see cref="WaylandProtocols"/> lays out at run time from the generated
/// description equal wayland-scanner's tables for the same pinned XML, message by message: names, signatures (with
/// their version prefixes and nullable markers), and the interface of every argument.
/// </summary>
[TestClass]
public sealed unsafe class ProtocolTableTests
{
    [TestMethod]
    public void TheExtensionTablesEqualWaylandScannersOutput()
    {
        Assert.IsTrue(ScannerTables.Lines.Length > 0, "wayland-scanner's tables were not built (Interop/ProtocolTables.targets needs wayland-scanner and cc)");
        Assert.IsNull(WaylandClient.Load(), "libwayland-client could not be loaded");

        List<string> ours = [];
        for (int i = WaylandProtocols.CoreCount; i < WaylandProtocols.InterfaceCount; i++)
        {
            WlInterface* iface = WaylandProtocols.All[i];
            Lines(ours, iface, "request", iface->MethodCount, iface->Methods);
            Lines(ours, iface, "event", iface->EventCount, iface->Events);
        }

        // cursor-shape-v1 names tablet-v2's tool, which is not generated: that one type is null on our side.
        List<string> scanner = [];
        foreach (string line in ScannerTables.Lines)
        {
            if (line.Length > 0)
                scanner.Add(line.Replace("zwp_tablet_tool_v2", "-", StringComparison.Ordinal));
        }
        ours.Sort(StringComparer.Ordinal);
        scanner.Sort(StringComparer.Ordinal);
        CollectionAssert.AreEqual(scanner, ours, "first difference: " + FirstDifference(scanner, ours));
    }

    private static void Lines(List<string> lines, WlInterface* iface, string kind, int count, WlMessage* messages)
    {
        for (int m = 0; m < count; m++)
        {
            WlMessage* message = &messages[m];
            string signature = Marshal.PtrToStringUTF8((nint)message->Signature)!;
            StringBuilder line = new StringBuilder()
                .Append(Marshal.PtrToStringUTF8((nint)iface->Name)).Append('|').Append(iface->Version).Append('|')
                .Append(iface->MethodCount).Append('|').Append(iface->EventCount).Append('|').Append(kind).Append('|').Append(m).Append('|')
                .Append(Marshal.PtrToStringUTF8((nint)message->Name)).Append('|').Append(signature).Append('|');
            int types = 0;
            foreach (char c in signature)
            {
                if (c != '?' && !char.IsAsciiDigit(c))
                    types++;
            }
            for (int t = 0; t < types; t++)
            {
                WlInterface* type = message->Types[t];
                line.Append(t > 0 ? "," : "").Append(type == null ? "-" : Marshal.PtrToStringUTF8((nint)type->Name));
            }
            lines.Add(line.ToString());
        }
    }

    private static string FirstDifference(List<string> expected, List<string> actual)
    {
        for (int i = 0; i < Math.Min(expected.Count, actual.Count); i++)
        {
            if (expected[i] != actual[i])
                return "scanner '" + expected[i] + "', ours '" + actual[i] + "'";
        }
        return "counts " + expected.Count + " and " + actual.Count;
    }
}
