using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The kernel32 functions used by this assembly. All arguments are blittable.</summary>
internal static unsafe partial class Kernel32
{
    internal const uint INFINITE = 0xFFFFFFFF;
    internal const uint WT_EXECUTEDEFAULT = 0;
    internal const nint INVALID_HANDLE_VALUE = -1;
    internal const uint WAIT_OBJECT_0 = 0;
    internal const uint WAIT_TIMEOUT = 0x102;
    internal const uint WAIT_FAILED = 0xFFFFFFFF;

    [LibraryImport(Libraries.Kernel32)]
    internal static partial nint GetModuleHandleW(char* moduleName);

    /// <summary>The process's package's family name, where it runs from a package (MSIX); <c>APPMODEL_ERROR_NO_PACKAGE</c> where it does not. Returns a Win32 error code.</summary>
    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GetCurrentPackageFamilyName(uint* length, char* name);

    /// <summary>Searches only the system directory: a system library cannot be replaced by a file beside the executable.</summary>
    internal const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800;

    /// <summary>Loads a library, or returns the module if the process has already loaded it; 0 on failure.</summary>
    [LibraryImport(Libraries.Kernel32)]
    internal static partial nint LoadLibraryExW(char* fileName, nint file, uint flags);

    /// <summary>The address of an exported function, or 0 if the module does not export it. The name is ANSI, null-terminated.</summary>
    [LibraryImport(Libraries.Kernel32)]
    internal static partial void* GetProcAddress(nint module, byte* procName);

    /// <summary><c>SYSTEM_POWER_STATUS</c>; bit 0 of <c>SystemStatusFlag</c> is "battery saver is on".</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GetSystemPowerStatus(SYSTEM_POWER_STATUS* status);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial uint GetCurrentThreadId();

    [LibraryImport(Libraries.Kernel32)]
    internal static partial uint GetModuleFileNameW(nint module, char* fileName, uint size);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial uint GetCurrentProcessId();

    /// <summary>Creates an event. <paramref name="manualReset"/> and <paramref name="initialState"/> are Win32 BOOLs.</summary>
    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    internal static partial nint CreateEventW(void* attributes, int manualReset, int initialState, char* name);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int SetEvent(nint handle);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int CloseHandle(nint handle);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    /// <summary>Calls <paramref name="callback"/> on a system thread-pool thread each time <paramref name="handle"/> is signalled. Returns a BOOL.</summary>
    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    internal static partial int RegisterWaitForSingleObject(nint* wait, nint handle, delegate* unmanaged[Stdcall]<nint, byte, void> callback, nint context, uint milliseconds, uint flags);

    /// <summary>Cancels a wait; with <c>INVALID_HANDLE_VALUE</c> it returns once a running callback has finished.</summary>
    [LibraryImport(Libraries.Kernel32)]
    internal static partial int UnregisterWaitEx(nint wait, nint completion);

    /// <summary>
    /// An event signalled while available physical memory is low (<paramref name="type"/> 0) or high (1); 0 on failure.
    /// </summary>
    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    internal static partial nint CreateMemoryResourceNotification(int type);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial uint WaitForMultipleObjects(uint count, nint* handles, int waitAll, uint milliseconds);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial void Sleep(uint milliseconds);

    internal const int THREAD_PRIORITY_ABOVE_NORMAL = 1;

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    internal static partial nint CreateThread(void* attributes, nuint stackSize, delegate* unmanaged<void*, uint> start, void* parameter, uint flags, uint* threadId);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int SetThreadPriority(nint thread, int priority);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int SetThreadDescription(nint thread, char* description);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GetUserDefaultLocaleName(char* localeName, int length);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GetUserPreferredUILanguages(uint flags, uint* count, char* languages, uint* length);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GetLocaleInfoEx(char* localeName, uint type, char* value, int length);

    // Global memory, for the clipboard.
    internal const uint GMEM_MOVEABLE = 0x0002;

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    internal static partial nint GlobalAlloc(uint flags, nuint bytes);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial nint GlobalFree(nint memory);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial void* GlobalLock(nint memory);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial int GlobalUnlock(nint memory);

    [LibraryImport(Libraries.Kernel32)]
    internal static partial nuint GlobalSize(nint memory);
}
