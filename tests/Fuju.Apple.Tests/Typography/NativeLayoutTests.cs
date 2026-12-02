using System.Diagnostics;
using Fuju.Apple.Typography.Interop;

namespace Fuju.Apple.Tests.Typography;

/// <summary>
/// Checks every hand-written struct layout and constant of the text interop against the SDK headers.
/// </summary>
/// <remarks>
/// A small C program is compiled with the SDK's clang (<c>xcrun clang</c>) and prints the sizes, offsets and
/// values as the headers define them; the managed side is compared with that output. The data-symbol keys are
/// compared by their string contents, which proves that the <c>dlsym</c> lookups dereference correctly.
/// </remarks>
[TestClass]
public sealed unsafe class NativeLayoutTests
{
    private const string ProbeSource = """
        #include <CoreText/CoreText.h>
        #include <CoreGraphics/CoreGraphics.h>
        #include <dlfcn.h>
        #include <libproc.h>
        #include <malloc/malloc.h>
        #include <stddef.h>
        #include <stdio.h>
        #include <sys/resource.h>

        // Not in the public headers; these are the declarations from Clang's ARC specification, "Runtime support".
        // Linking with them proves libobjc exports them with C linkage.
        void *objc_autoreleasePoolPush(void);
        void objc_autoreleasePoolPop(void *pool);

        static void str(const char *name, CFStringRef s) {
            char buffer[256];
            CFStringGetCString(s, buffer, sizeof buffer, kCFStringEncodingUTF8);
            printf("%s=%s\n", name, buffer);
        }

        #define V(x) printf(#x "=%lld\n", (long long)(x))

        int main(void) {
            V(sizeof(CGFloat)); V(sizeof(CFIndex)); V(sizeof(CGGlyph)); V(sizeof(UniChar)); V(sizeof(Boolean)); V(sizeof(bool));
            V(sizeof(CGPoint)); V(offsetof(CGPoint, y));
            V(sizeof(CGSize)); V(offsetof(CGSize, height));
            V(sizeof(CGRect)); V(offsetof(CGRect, size));
            V(sizeof(CFRange)); V(offsetof(CFRange, length));
            V(sizeof(CGAffineTransform)); V(offsetof(CGAffineTransform, d)); V(offsetof(CGAffineTransform, tx)); V(offsetof(CGAffineTransform, ty));
            V(sizeof(CTFontUIFontType)); V(sizeof(CTFontOrientation)); V(sizeof(CTFontSymbolicTraits)); V(sizeof(CTRunStatus)); V(sizeof(CGBitmapInfo)); V(sizeof(CFNumberType));
            V(kCTFontUIFontSystem); V(kCTFontOrientationHorizontal);
            V(kCTFontTraitItalic); V(kCTFontTraitBold); V(kCTFontTraitColorGlyphs); V(kCTRunStatusRightToLeft);
            V(kCGImageAlphaOnly);
            V(kCFNumberSInt32Type); V(kCFNumberSInt64Type); V(kCFNumberDoubleType);
            V(RTLD_LAZY);
            V(RUSAGE_INFO_V0); V(sizeof(struct rusage_info_v0)); V(offsetof(struct rusage_info_v0, ri_phys_footprint));
            V(sizeof(malloc_statistics_t)); V(offsetof(malloc_statistics_t, blocks_in_use)); V(offsetof(malloc_statistics_t, size_in_use));
            str("kCTFontAttributeName", kCTFontAttributeName);
            str("kCTFontFamilyNameAttribute", kCTFontFamilyNameAttribute);
            str("kCTFontTraitsAttribute", kCTFontTraitsAttribute);
            str("kCTFontWeightTrait", kCTFontWeightTrait);
            str("kCTLanguageAttributeName", kCTLanguageAttributeName);
            str("kCTFontSymbolicTrait", kCTFontSymbolicTrait);
            str("kCFPreferencesAnyApplication", kCFPreferencesAnyApplication);
            V(kCFTypeDictionaryKeyCallBacks.version); V(kCFTypeDictionaryValueCallBacks.version); V(kCFTypeSetCallBacks.version);
            void *pool = objc_autoreleasePoolPush();
            objc_autoreleasePoolPop(pool);
            printf("autoreleasePoolToken=%d\n", pool != NULL);
            return 0;
        }
        """;

    private static Dictionary<string, string>? s_probe;

    [TestMethod]
    public void PrimitiveSizesMatchHeaders()
    {
        Dictionary<string, string> p = Probe();
        Expect(p, "sizeof(CGFloat)", sizeof(double));
        Expect(p, "sizeof(CFIndex)", sizeof(nint));
        Expect(p, "sizeof(CGGlyph)", sizeof(ushort));
        Expect(p, "sizeof(UniChar)", sizeof(char));
        Expect(p, "sizeof(Boolean)", sizeof(byte));
        Expect(p, "sizeof(bool)", sizeof(byte));
        Expect(p, "sizeof(CTFontUIFontType)", sizeof(uint));
        Expect(p, "sizeof(CTFontOrientation)", sizeof(uint));
        Expect(p, "sizeof(CTFontSymbolicTraits)", sizeof(uint));
        Expect(p, "sizeof(CTRunStatus)", sizeof(uint));
        Expect(p, "sizeof(CGBitmapInfo)", sizeof(uint));
        Expect(p, "sizeof(CFNumberType)", sizeof(nint));
    }

    [TestMethod]
    public void StructLayoutsMatchHeaders()
    {
        Dictionary<string, string> p = Probe();
        CGPoint point = default;
        CGSize size = default;
        CGRect rect = default;
        CFRange range = default;
        CGAffineTransform transform = default;

        Expect(p, "sizeof(CGPoint)", sizeof(CGPoint));
        Expect(p, "offsetof(CGPoint, y)", (byte*)&point.Y - (byte*)&point);
        Expect(p, "sizeof(CGSize)", sizeof(CGSize));
        Expect(p, "offsetof(CGSize, height)", (byte*)&size.Height - (byte*)&size);
        Expect(p, "sizeof(CGRect)", sizeof(CGRect));
        Expect(p, "offsetof(CGRect, size)", (byte*)&rect.Size - (byte*)&rect);
        Expect(p, "sizeof(CFRange)", sizeof(CFRange));
        Expect(p, "offsetof(CFRange, length)", (byte*)&range.Length - (byte*)&range);
        Expect(p, "sizeof(CGAffineTransform)", sizeof(CGAffineTransform));
        Expect(p, "offsetof(CGAffineTransform, d)", (byte*)&transform.D - (byte*)&transform);
        Expect(p, "offsetof(CGAffineTransform, tx)", (byte*)&transform.Tx - (byte*)&transform);
        Expect(p, "offsetof(CGAffineTransform, ty)", (byte*)&transform.Ty - (byte*)&transform);

        ProcessMemory.RusageInfoV0 rusage = default;
        ProcessMemory.MallocStatistics stats = default;
        Expect(p, "RUSAGE_INFO_V0", ProcessMemory.RUSAGE_INFO_V0);
        Expect(p, "sizeof(struct rusage_info_v0)", sizeof(ProcessMemory.RusageInfoV0));
        Expect(p, "offsetof(struct rusage_info_v0, ri_phys_footprint)", (byte*)&rusage.PhysFootprint - (byte*)&rusage);
        Expect(p, "sizeof(malloc_statistics_t)", sizeof(ProcessMemory.MallocStatistics));
        Expect(p, "offsetof(malloc_statistics_t, blocks_in_use)", (byte*)&stats.BlocksInUse - (byte*)&stats);
        Expect(p, "offsetof(malloc_statistics_t, size_in_use)", (byte*)&stats.SizeInUseRaw - (byte*)&stats);
    }

    [TestMethod]
    public void ConstantsMatchHeaders()
    {
        Dictionary<string, string> p = Probe();
        Expect(p, "kCTFontUIFontSystem", CoreText.kCTFontUIFontSystem);
        Expect(p, "kCTFontOrientationHorizontal", CoreText.kCTFontOrientationHorizontal);
        Expect(p, "kCTFontTraitItalic", CoreText.kCTFontTraitItalic);
        Expect(p, "kCTFontTraitBold", CoreText.kCTFontTraitBold);
        Expect(p, "kCTFontTraitColorGlyphs", CoreText.kCTFontTraitColorGlyphs);
        Expect(p, "kCTRunStatusRightToLeft", CoreText.kCTRunStatusRightToLeft);
        Expect(p, "kCGImageAlphaOnly", CoreGraphics.kCGImageAlphaOnly);
        Expect(p, "kCFNumberSInt32Type", CF.kCFNumberSInt32Type);
        Expect(p, "kCFNumberSInt64Type", CF.kCFNumberSInt64Type);
        Expect(p, "kCFNumberDoubleType", CF.kCFNumberDoubleType);
        Expect(p, "RTLD_LAZY", DataSymbols.RTLD_LAZY);
    }

    [TestMethod]
    public void DataSymbolsMatchHeaders()
    {
        Dictionary<string, string> p = Probe();
        Assert.AreEqual(p["kCTFontAttributeName"], CF.ToManagedString(DataSymbols.kCTFontAttributeName));
        Assert.AreEqual(p["kCTFontFamilyNameAttribute"], CF.ToManagedString(DataSymbols.kCTFontFamilyNameAttribute));
        Assert.AreEqual(p["kCTFontTraitsAttribute"], CF.ToManagedString(DataSymbols.kCTFontTraitsAttribute));
        Assert.AreEqual(p["kCTFontWeightTrait"], CF.ToManagedString(DataSymbols.kCTFontWeightTrait));
        Assert.AreEqual(p["kCTLanguageAttributeName"], CF.ToManagedString(DataSymbols.kCTLanguageAttributeName));
        Assert.AreEqual(p["kCTFontSymbolicTrait"], CF.ToManagedString(DataSymbols.kCTFontSymbolicTrait));
        Assert.AreEqual(p["kCFPreferencesAnyApplication"], CF.ToManagedString(DataSymbols.kCFPreferencesAnyApplication));

        // The callback tables start with a CFIndex version field.
        Expect(p, "kCFTypeDictionaryKeyCallBacks.version", *(nint*)DataSymbols.kCFTypeDictionaryKeyCallBacks);
        Expect(p, "kCFTypeDictionaryValueCallBacks.version", *(nint*)DataSymbols.kCFTypeDictionaryValueCallBacks);
        Expect(p, "kCFTypeSetCallBacks.version", *(nint*)DataSymbols.kCFTypeSetCallBacks);
    }

    [TestMethod]
    public void AutoreleasePoolFunctionsExist()
    {
        Expect(Probe(), "autoreleasePoolToken", 1);
        using var pool = AutoreleasePool.Push();
    }

    private static void Expect(Dictionary<string, string> probe, string name, long actual)
    {
        Assert.IsTrue(probe.TryGetValue(name, out string? expected), $"The probe did not print {name}.");
        Assert.AreEqual(long.Parse(expected!, System.Globalization.CultureInfo.InvariantCulture), actual, name);
    }

    private static Dictionary<string, string> Probe()
    {
        if (s_probe != null)
        {
            return s_probe;
        }

        string dir = Path.Combine(TextTestSupport.SamplesDirectory, "..", "text-probe");
        Directory.CreateDirectory(dir);
        string source = Path.Combine(dir, "probe.c");
        string binary = Path.Combine(dir, "probe");
        File.WriteAllText(source, ProbeSource);

        Run("/usr/bin/xcrun", ["clang", "-Wall", "-Werror", "-Wno-deprecated-declarations", source, "-o", binary,
            "-framework", "CoreText", "-framework", "CoreGraphics", "-framework", "CoreFoundation", "-lobjc"]);
        string output = Run(binary, []);

        var values = new Dictionary<string, string>();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = line.IndexOf('=', StringComparison.Ordinal);
            values[line[..eq]] = line[(eq + 1)..];
        }

        s_probe = values;
        return values;
    }

    private static string Run(string file, string[] arguments)
    {
        var info = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, $"{file} failed: {error}");
        return output;
    }
}
