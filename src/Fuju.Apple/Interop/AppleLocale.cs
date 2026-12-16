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
        void* template = CF.CreateString("j");
        void* hour = CFDateFormatterCreateDateFormatFromTemplate(null, template, 0, current);
        try
        {
            string[] languages = new string[preferred == null ? 0 : (int)CF.CFArrayGetCount(preferred)];
            for (int i = 0; i < languages.Length; i++)
                languages[i] = CF.ToManagedString(CF.CFArrayGetValueAtIndex(preferred, i));

            string? region = current == null ? null : CF.ToManagedString(CFLocaleGetIdentifier(current));
            string pattern = CF.ToManagedString(hour);
            bool? clock = pattern.AsSpan().IndexOfAny('H', 'k') >= 0 ? true : pattern.AsSpan().IndexOfAny('h', 'K') >= 0 ? false : null;
            return UiLocale.FromPreferences(languages, region, clock);
        }
        finally
        {
            if (hour != null)
                CoreFoundation.CFRelease(hour);
            CoreFoundation.CFRelease(template);
            if (preferred != null)
                CoreFoundation.CFRelease(preferred);
            if (current != null)
                CoreFoundation.CFRelease(current);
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
