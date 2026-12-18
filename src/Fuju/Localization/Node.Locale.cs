namespace Fuju;

public abstract partial class Node
{
    internal void TrackMount() => Track(ref _host);

    internal void ApplyLocale(UiLocale locale)
    {
        if (Extras.Locale is { } current && current.Language == locale.Language && current.Direction == locale.Direction)
            return;
        Typography.TextLanguage.Use();
        Extras.Locale = locale;
        InvalidateInheritedText();
        InvalidateLayout();
    }
}
