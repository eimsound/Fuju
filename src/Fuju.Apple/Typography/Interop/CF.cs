using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary><c>CFRange</c>: a location and a length, both <c>CFIndex</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CFRange
{
    public nint Location;
    public nint Length;

    public CFRange(nint location, nint length)
    {
        Location = location;
        Length = length;
    }
}

/// <summary>
/// The Core Foundation functions the text system needs beyond the shared ones in
/// <see cref="Fuju.Apple.Interop.CoreFoundation"/>.
/// </summary>
/// <remarks>
/// Kept in a separate class so that this file never conflicts with additions to the shared one.
/// <c>Boolean</c> results are declared as <see cref="byte"/> so that no marshalling code is generated.
/// </remarks>
internal static unsafe partial class CF
{
    /// <summary><c>kCFNumberSInt32Type</c>.</summary>
    public const nint kCFNumberSInt32Type = 3;

    /// <summary><c>kCFNumberSInt64Type</c>.</summary>
    public const nint kCFNumberSInt64Type = 4;

    /// <summary><c>kCFNumberFloat32Type</c>.</summary>
    public const nint kCFNumberFloat32Type = 5;

    /// <summary><c>kCFNumberDoubleType</c>.</summary>
    public const nint kCFNumberDoubleType = 13;

    /// <summary>Releases a reference unless it is null, which <c>CFRelease</c> itself does not allow.</summary>
    public static void Release(void* cf)
    {
        if (cf != null)
        {
            CoreFoundation.CFRelease(cf);
        }
    }

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial byte CFEqual(void* cf1, void* cf2);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFHash(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFGetTypeID(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nint CFGetRetainCount(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFStringCreateWithCharacters(void* allocator, char* characters, nint length);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nint CFStringGetLength(void* str);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void CFStringGetCharacters(void* str, CFRange range, char* buffer);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFAttributedStringCreate(void* allocator, void* str, void* attributes);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFAttributedStringCreateMutableCopy(void* allocator, nint maxLength, void* attributedString);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void CFAttributedStringSetAttribute(void* attributedString, CFRange range, void* attributeName, void* value);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDictionaryCreate(void* allocator, void** keys, void** values, nint count, void* keyCallBacks, void* valueCallBacks);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDictionaryCreateMutableCopy(void* allocator, nint capacity, void* dictionary);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDictionaryGetValue(void* dictionary, void* key);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void CFDictionaryRemoveValue(void* dictionary, void* key);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nint CFDictionaryGetCount(void* dictionary);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFSetCreate(void* allocator, void** values, nint count, void* callBacks);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFNumberCreate(void* allocator, nint type, void* value);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial byte CFNumberGetValue(void* number, nint type, void* value);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFNumberGetTypeID();

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nint CFArrayGetCount(void* array);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFArrayGetValueAtIndex(void* array, nint index);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFArrayCreate(void* allocator, void** values, nint count, void* callBacks);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFPreferencesCopyAppValue(void* key, void* applicationId);

    /// <summary>Creates a <c>CFString</c> from UTF-16 text. The caller releases it.</summary>
    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDataCreate(void* allocator, byte* bytes, nint length);

    public static void* CreateString(ReadOnlySpan<char> text)
    {
        fixed (char* p = text)
        {
            return CFStringCreateWithCharacters(null, p, text.Length);
        }
    }

    /// <summary>Copies a <c>CFString</c> into a managed string. Allocates; not for per-frame paths.</summary>
    public static string ToManagedString(void* str)
    {
        if (str == null)
        {
            return string.Empty;
        }

        nint length = CFStringGetLength(str);
        return string.Create((int)length, (nint)str, static (span, s) =>
        {
            fixed (char* p = span)
            {
                CFStringGetCharacters((void*)s, new CFRange(0, span.Length), p);
            }
        });
    }
}
