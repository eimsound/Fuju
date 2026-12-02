using System.Runtime.InteropServices;

namespace Fuju.Android.Interop;

/// <summary>
/// Android NDK logging (<c>liblog.so</c>) and <c>ANativeWindow</c> entry points resolved once from
/// <c>libandroid.so</c> through <c>libdl.so</c>, avoiding a link-time dependency on NDK sysroot libraries.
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
    }

    [LibraryImport(Log)]
    public static partial int __android_log_write(int prio, byte* tag, byte* text);

    [LibraryImport(Dl)]
    private static partial nint dlopen(byte* filename, int flag);

    [LibraryImport(Dl)]
    private static partial void* dlsym(nint handle, byte* symbol);
}
