using System.Diagnostics;
using Fuju.Apple.Interop;
using Fuju.Apple.Tests.Typography;
using CF = Fuju.Apple.Typography.Interop.CF;

namespace Fuju.Apple.Tests.Imaging;

/// <summary>
/// Checks the constants of the image decoder's bindings (<see cref="ImageIO"/>) against the SDK headers, and the
/// data symbols it reads with <c>dlsym</c> by their string contents, as <c>NativeLayoutTests</c> does for the text
/// system: a C program compiled with the SDK's clang prints the headers' values.
/// </summary>
[TestClass]
public sealed unsafe class ImageIOLayoutTests
{
    private const string ProbeSource = """
        #include <ImageIO/ImageIO.h>
        #include <CoreGraphics/CoreGraphics.h>
        #include <stdio.h>

        static void str(const char *name, CFStringRef s) {
            char buffer[256];
            CFStringGetCString(s, buffer, sizeof buffer, kCFStringEncodingUTF8);
            printf("%s=%s\n", name, buffer);
        }

        #define V(x) printf(#x "=%lld\n", (long long)(x))
        #define S(x) str(#x, x)

        int main(void) {
            V(kCGImageAlphaPremultipliedLast); V(kCGBitmapByteOrder32Big); V(kCGBlendModeCopy); V(kCGInterpolationHigh);
            V(kCGImageStatusComplete); V(kCGImageStatusIncomplete); V(kCFNumberSInt32Type); V(kCFNumberDoubleType);
            V(sizeof(CGImageSourceStatus)); V(sizeof(CGBitmapInfo)); V(sizeof(CGBlendMode)); V(sizeof(CGInterpolationQuality));
            S(kCGColorSpaceSRGB);
            S(kCGImageSourceShouldCache); S(kCGImageSourceShouldCacheImmediately);
            S(kCGImageSourceCreateThumbnailFromImageAlways); S(kCGImageSourceCreateThumbnailWithTransform);
            S(kCGImageSourceThumbnailMaxPixelSize); S(kCGImageSourceDecodeRequest); S(kCGImageSourceDecodeToSDR);
            S(kCGImagePropertyPixelWidth); S(kCGImagePropertyPixelHeight); S(kCGImagePropertyOrientation);
            S(kCGImagePropertyGIFDictionary); S(kCGImagePropertyGIFLoopCount); S(kCGImagePropertyGIFDelayTime); S(kCGImagePropertyGIFUnclampedDelayTime);
            S(kCGImagePropertyPNGDictionary); S(kCGImagePropertyAPNGLoopCount); S(kCGImagePropertyAPNGDelayTime); S(kCGImagePropertyAPNGUnclampedDelayTime);
            S(kCGImagePropertyWebPDictionary); S(kCGImagePropertyWebPLoopCount); S(kCGImagePropertyWebPDelayTime); S(kCGImagePropertyWebPUnclampedDelayTime);
            S(kCGImagePropertyHEICSDictionary); S(kCGImagePropertyHEICSLoopCount); S(kCGImagePropertyHEICSDelayTime); S(kCGImagePropertyHEICSUnclampedDelayTime);
            printf("allocatorNull=%d\n", kCFAllocatorNull != NULL);
            printf("booleans=%d\n", CFBooleanGetValue(kCFBooleanTrue) && !CFBooleanGetValue(kCFBooleanFalse));
            return 0;
        }
        """;

    private static Dictionary<string, string>? s_probe;

    [TestMethod]
    public void ConstantsMatchHeaders()
    {
        Dictionary<string, string> p = Probe();
        Expect(p, "kCGImageAlphaPremultipliedLast", ImageIO.kCGImageAlphaPremultipliedLast);
        Expect(p, "kCGBitmapByteOrder32Big", ImageIO.kCGBitmapByteOrder32Big);
        Expect(p, "kCGBlendModeCopy", ImageIO.kCGBlendModeCopy);
        Expect(p, "kCGInterpolationHigh", ImageIO.kCGInterpolationHigh);
        Expect(p, "kCGImageStatusComplete", ImageIO.kCGImageStatusComplete);
        Expect(p, "kCGImageStatusIncomplete", -1);
        Expect(p, "kCFNumberSInt32Type", ImageIO.kCFNumberSInt32Type);
        Expect(p, "kCFNumberDoubleType", ImageIO.kCFNumberDoubleType);
        // The managed declarations pass these as 32-bit values.
        Expect(p, "sizeof(CGImageSourceStatus)", sizeof(int));
        Expect(p, "sizeof(CGBitmapInfo)", sizeof(uint));
        Expect(p, "sizeof(CGBlendMode)", sizeof(int));
        Expect(p, "sizeof(CGInterpolationQuality)", sizeof(int));
        Expect(p, "allocatorNull", 1);
        Expect(p, "booleans", 1);
    }

    [TestMethod]
    public void DataSymbolsHoldTheHeadersStrings()
    {
        Dictionary<string, string> p = Probe();
        Key(p, "kCGColorSpaceSRGB", ImageIO.Keys.kCGColorSpaceSRGB);
        Key(p, "kCGImageSourceShouldCache", ImageIO.Keys.kCGImageSourceShouldCache);
        Key(p, "kCGImageSourceShouldCacheImmediately", ImageIO.Keys.kCGImageSourceShouldCacheImmediately);
        Key(p, "kCGImageSourceCreateThumbnailFromImageAlways", ImageIO.Keys.kCGImageSourceCreateThumbnailFromImageAlways);
        Key(p, "kCGImageSourceCreateThumbnailWithTransform", ImageIO.Keys.kCGImageSourceCreateThumbnailWithTransform);
        Key(p, "kCGImageSourceThumbnailMaxPixelSize", ImageIO.Keys.kCGImageSourceThumbnailMaxPixelSize);
        Key(p, "kCGImageSourceDecodeRequest", ImageIO.Keys.kCGImageSourceDecodeRequest);
        Key(p, "kCGImageSourceDecodeToSDR", ImageIO.Keys.kCGImageSourceDecodeToSDR);
        Key(p, "kCGImagePropertyPixelWidth", ImageIO.Keys.kCGImagePropertyPixelWidth);
        Key(p, "kCGImagePropertyPixelHeight", ImageIO.Keys.kCGImagePropertyPixelHeight);
        Key(p, "kCGImagePropertyOrientation", ImageIO.Keys.kCGImagePropertyOrientation);
        Key(p, "kCGImagePropertyGIFDictionary", ImageIO.Keys.kCGImagePropertyGIFDictionary);
        Key(p, "kCGImagePropertyGIFLoopCount", ImageIO.Keys.kCGImagePropertyGIFLoopCount);
        Key(p, "kCGImagePropertyGIFDelayTime", ImageIO.Keys.kCGImagePropertyGIFDelayTime);
        Key(p, "kCGImagePropertyGIFUnclampedDelayTime", ImageIO.Keys.kCGImagePropertyGIFUnclampedDelayTime);
        Key(p, "kCGImagePropertyPNGDictionary", ImageIO.Keys.kCGImagePropertyPNGDictionary);
        Key(p, "kCGImagePropertyAPNGLoopCount", ImageIO.Keys.kCGImagePropertyAPNGLoopCount);
        Key(p, "kCGImagePropertyAPNGDelayTime", ImageIO.Keys.kCGImagePropertyAPNGDelayTime);
        Key(p, "kCGImagePropertyAPNGUnclampedDelayTime", ImageIO.Keys.kCGImagePropertyAPNGUnclampedDelayTime);
        Key(p, "kCGImagePropertyWebPDictionary", ImageIO.Keys.kCGImagePropertyWebPDictionary);
        Key(p, "kCGImagePropertyWebPLoopCount", ImageIO.Keys.kCGImagePropertyWebPLoopCount);
        Key(p, "kCGImagePropertyWebPDelayTime", ImageIO.Keys.kCGImagePropertyWebPDelayTime);
        Key(p, "kCGImagePropertyWebPUnclampedDelayTime", ImageIO.Keys.kCGImagePropertyWebPUnclampedDelayTime);
        Key(p, "kCGImagePropertyHEICSDictionary", ImageIO.Keys.kCGImagePropertyHEICSDictionary);
        Key(p, "kCGImagePropertyHEICSLoopCount", ImageIO.Keys.kCGImagePropertyHEICSLoopCount);
        Key(p, "kCGImagePropertyHEICSDelayTime", ImageIO.Keys.kCGImagePropertyHEICSDelayTime);
        Key(p, "kCGImagePropertyHEICSUnclampedDelayTime", ImageIO.Keys.kCGImagePropertyHEICSUnclampedDelayTime);
    }

    private static void Expect(Dictionary<string, string> probe, string name, long actual) =>
        Assert.AreEqual(probe[name], actual.ToString(System.Globalization.CultureInfo.InvariantCulture), name);

    private static void Key(Dictionary<string, string> probe, string name, void* key) =>
        Assert.AreEqual(probe[name], CF.ToManagedString(key), name);

    private static Dictionary<string, string> Probe()
    {
        if (s_probe != null)
            return s_probe;

        string dir = Path.Combine(TextTestSupport.SamplesDirectory, "..", "imageio-probe");
        Directory.CreateDirectory(dir);
        string source = Path.Combine(dir, "probe.c");
        string binary = Path.Combine(dir, "probe");
        File.WriteAllText(source, ProbeSource);
        Run("/usr/bin/xcrun", ["clang", "-Wall", "-Werror", source, "-o", binary,
            "-framework", "ImageIO", "-framework", "CoreGraphics", "-framework", "CoreFoundation"]);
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
        var info = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);
        using Process process = Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, file + " failed: " + error);
        return output;
    }
}
