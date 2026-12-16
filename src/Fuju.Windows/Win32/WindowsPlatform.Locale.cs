using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows;

public sealed unsafe partial class WindowsPlatform : IPlatformLocale
{
    /// <summary>Preferred display languages in order, and regional settings including custom short dates and clock.</summary>
    public UiLocale Locale
    {
        get
        {
            const uint LocaleShortDate = 0x1f, LocaleTime = 0x23, LocaleCalendarType = 0x1009;
            char* buffer = stackalloc char[85]; // LOCALE_NAME_MAX_LENGTH
            int length = Kernel32.GetUserDefaultLocaleName(buffer, 85);
            string? region = length > 1 ? new string(buffer, 0, length - 1) : null;
            bool? clock = Setting(LocaleTime) switch { "1" => true, "0" => false, _ => null };
            string? date = Setting(LocaleCalendarType) is "1" or "2" or "9" or "10" or "11" or "12"
                ? Setting(LocaleShortDate) : null;
            return UiLocale.FromPreferences(Languages(), region, clock, date);
        }
    }

    private static string? Setting(uint setting)
    {
        char* value = stackalloc char[128];
        int length = Kernel32.GetLocaleInfoEx(null, setting, value, 128);
        return length > 1 ? new string(value, 0, length - 1) : null;
    }

    private static string[] Languages()
    {
        const uint LanguageName = 0x8; // MUI_LANGUAGE_NAME
        uint length = 0, count;
        Kernel32.GetUserPreferredUILanguages(LanguageName, &count, null, &length);
        if (length == 0)
            return [];
        fixed (char* buffer = new char[length])
        {
            if (Kernel32.GetUserPreferredUILanguages(LanguageName, &count, buffer, &length) == 0)
                return [];
            return new string(buffer, 0, (int)length).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
