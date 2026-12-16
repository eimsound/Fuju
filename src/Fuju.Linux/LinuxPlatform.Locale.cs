using Fuju.Platform;

namespace Fuju.Linux;

public sealed partial class LinuxPlatform : IPlatformLocale
{
    /// <summary>The desktop's preferred message languages and the independent LC_TIME locale.</summary>
    public UiLocale Locale
    {
        get
        {
            string? all = Variable("LC_ALL");
            string? fallback = Variable("LANG");
            string? messages = all ?? Variable("LC_MESSAGES") ?? fallback;
            string? time = all ?? Variable("LC_TIME") ?? fallback;
            var languages = new List<string>();
            if (messages is not ("C" or "POSIX") && Variable("LANGUAGE") is { } list)
                languages.AddRange(list.Split(':', StringSplitOptions.RemoveEmptyEntries));
            if (messages is not null)
                languages.Add(messages);
            return UiLocale.FromPreferences(languages.ToArray(), time, AppearanceSource.Use24HourClock);
        }
    }

    private static string? Variable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
