using System.Runtime.InteropServices;

namespace Fuju.Android.Interop;

/// <summary>
/// Android NDK logging (<c>liblog.so</c>), and <c>ANativeWindow</c> and <c>AHardwareBuffer</c> entry points resolved
/// once from <c>libandroid.so</c> through <c>libdl.so</c>, avoiding a link-time dependency on NDK sysroot libraries.
/// </summary>
internal static unsafe partial class AndroidNative
{
    internal const string Log = "log";
    private const string Dl = "dl";

    // Bionic <dlfcn.h>: RTLD_LOCAL is 0; RTLD_NOW is 2 on LP64 and 0 on LP32.
    private static readonly int RtldNowLocal = sizeof(nint) == 8 ? 2 : 0;

    internal const int LogVerbose = 2;
    internal const int LogDebug = 3;
    internal const int LogInfo = 4;
    internal const int LogWarn = 5;
    internal const int LogError = 6;

    private static nint s_libAndroid;
    private static delegate* unmanaged<nint, nint, nint> s_fromSurface;
    private static delegate* unmanaged<nint, void> s_release;
    private static delegate* unmanaged<nint, HardwareBufferDesc*, void> s_describe;
    private static delegate* unmanaged<nint, float, sbyte, int> s_setFrameRate;

    // ANativeWindow_setFrameRate's compatibility (<android/native_window.h>).
    internal const sbyte FrameRateCompatibilityDefault = 0;
    internal const sbyte FrameRateCompatibilityFixedSource = 1;
    internal const sbyte FrameRateCompatibilityAtLeast = 2; // Android 16 (API 36) and later.

    /// <summary><c>AHardwareBuffer_Desc</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct HardwareBufferDesc
    {
        public uint Width, Height, Layers, Format;
        public ulong Usage;
        public uint Stride, Reserved0;
        public ulong Reserved1;
    }

    public static nint ANativeWindow_fromSurface(nint env, nint surface)
    {
        if (s_fromSurface == null)
            EnsureLibAndroid();
        return s_fromSurface != null ? s_fromSurface(env, surface) : 0;
    }

    public static void ANativeWindow_release(nint window)
    {
        if (window == 0)
            return;
        if (s_release == null)
            EnsureLibAndroid();
        if (s_release != null)
            s_release(window);
    }

    /// <summary>
    /// The frame rate a surface's content needs (Android 11, API 30): the display's refresh rate is chosen from every
    /// visible surface's. 0 takes the vote back, leaving the choice to the system. Returns 0 on success.
    /// </summary>
    public static int ANativeWindow_setFrameRate(nint window, float frameRate, sbyte compatibility)
    {
        if (window == 0)
            return -1;
        if (s_setFrameRate == null)
            EnsureLibAndroid();
        return s_setFrameRate != null ? s_setFrameRate(window, frameRate, compatibility) : -1;
    }

    /// <summary>The size of an <c>AHardwareBuffer</c>, or 0 by 0 (Android 8 and later have the function).</summary>
    public static void AHardwareBuffer_describe(nint buffer, out uint width, out uint height)
    {
        if (s_describe == null)
            EnsureLibAndroid();
        HardwareBufferDesc desc = default;
        if (s_describe != null && buffer != 0)
            s_describe(buffer, &desc);
        width = desc.Width;
        height = desc.Height;
    }

    private static void EnsureLibAndroid()
    {
        if (s_libAndroid == 0)
        {
            fixed (byte* name = "libandroid.so\0"u8)
                s_libAndroid = dlopen(name, RtldNowLocal);
            if (s_libAndroid == 0)
                throw new InvalidOperationException("Could not load libandroid.so via dlopen.");
        }

        if (s_fromSurface == null)
        {
            fixed (byte* sym = "ANativeWindow_fromSurface\0"u8)
                s_fromSurface = (delegate* unmanaged<nint, nint, nint>)dlsym(s_libAndroid, sym);
        }

        if (s_release == null)
        {
            fixed (byte* sym = "ANativeWindow_release\0"u8)
                s_release = (delegate* unmanaged<nint, void>)dlsym(s_libAndroid, sym);
        }

        if (s_setFrameRate == null)
        {
            fixed (byte* sym = "ANativeWindow_setFrameRate\0"u8)
                s_setFrameRate = (delegate* unmanaged<nint, float, sbyte, int>)dlsym(s_libAndroid, sym);
        }

        if (s_describe == null)
        {
            fixed (byte* sym = "AHardwareBuffer_describe\0"u8)
                s_describe = (delegate* unmanaged<nint, HardwareBufferDesc*, void>)dlsym(s_libAndroid, sym);
        }
    }

    [LibraryImport(Log)]
    public static partial int __android_log_write(int prio, byte* tag, byte* text);

    [LibraryImport(Dl)]
    private static partial nint dlopen(byte* filename, int flag);

    [LibraryImport(Dl)]
    private static partial void* dlsym(nint handle, byte* symbol);
}
