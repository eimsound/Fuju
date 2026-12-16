using System.Runtime.InteropServices;
using Fuju.Apple.Typography.Interop;

namespace Fuju.Apple.Interop;

/// <summary>Core Foundation supplies the same preferences on macOS and iOS, including the user's clock override.</summary>
internal static unsafe partial class AppleLocale
{
    internal static UiLocale Read()
    {
        void* current = CFLocaleCopyCurrent();
        void* preferred = CFLocaleCopyPreferredLanguages();
        try
        {
            string[] languages = new string[preferred == null ? 0 : (int)CF.CFArrayGetCount(preferred)];
            for (int i = 0; i < languages.Length; i++)
                languages[i] = CF.ToManagedString(CF.CFArrayGetValueAtIndex(preferred, i));

            return Read(current, languages);
        }
        finally
        {
            if (preferred != null)
                CoreFoundation.CFRelease(preferred);
            if (current != null)
                CoreFoundation.CFRelease(current);
        }
    }

    internal static UiLocale Read(void* current, string[] languages)
    {
        string? region = current == null ? null : CF.ToManagedString(CFLocaleGetIdentifier(current));
        string hour = Pattern(current, "j");
        bool? clock = hour.AsSpan().IndexOfAny('H', 'k') >= 0 ? true : hour.AsSpan().IndexOfAny('h', 'K') >= 0 ? false : null;

        // A bundle's development language can change the identifier (zh_CN becomes en_CN). The user's
        // numeric date order still comes from the region, even for combinations absent from CLDR.
        return UiLocale.FromPreferences(languages, region, clock, Pattern(current, "yyyyMd"));
    }

    private static string Pattern(void* locale, ReadOnlySpan<char> fields)
    {
        void* template = CF.CreateString(fields);
        void* pattern = CFDateFormatterCreateDateFormatFromTemplate(null, template, 0, locale);
        try
        {
            return CF.ToManagedString(pattern);
        }
        finally
        {
            if (pattern != null)
                CoreFoundation.CFRelease(pattern);
            CoreFoundation.CFRelease(template);
        }
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFLocaleCopyPreferredLanguages();

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFLocaleCopyCurrent();

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFLocaleGetIdentifier(void* locale);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFDateFormatterCreateDateFormatFromTemplate(void* allocator, void* template,
        nuint options, void* locale);
}
