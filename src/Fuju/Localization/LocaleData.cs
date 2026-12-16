namespace Fuju;

internal static partial class LocaleData
{
    internal static string Primary(string tag)
    {
        int dash = tag.IndexOf('-');
        return dash < 0 ? tag : tag[..dash];
    }

    internal static string? ScriptParent(string tag)
    {
        int dash = tag.IndexOf('-');
        if (dash < 0 || tag.Length - dash > 4)
            return null;
        return Script(tag) ?? Script(tag[..dash]);
    }

    internal static bool IsRightToLeft(string tag)
    {
        int dash = tag.IndexOf('-');
        if (dash < 0)
            return RtlLanguage(tag);
        ReadOnlySpan<char> next = tag.AsSpan(dash + 1);
        int end = next.IndexOf('-');
        if (end >= 0)
            next = next[..end];
        if (next.Length == 4)
            return next is "Arab" or "Hebr" or "Syrc" or "Thaa" or "Nkoo" or "Adlm" or "Rohg";
        return Script(tag) is { } script ? IsRightToLeft(script) : RtlLanguage(tag[..dash]);
    }

    internal static string RegionOf(string tag)
    {
        int start = tag.IndexOf('-') + 1;
        while (start > 0)
        {
            int end = tag.IndexOf('-', start);
            int size = (end == -1 ? tag.Length : end) - start;
            if (size is 2 or 3)
                return tag.Substring(start, size);
            if (size == 1)
                break;
            start = end + 1;
        }
        return Territory(tag) ?? Territory(Primary(tag)) ?? "001";
    }
}
