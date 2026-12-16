namespace Fuju;

public abstract partial class Node
{
    internal void TrackMount() => Track(ref _host);

    internal void ApplyLocale(UiLocale locale)
    {
        if (Extras.Locale?.Language == locale.Language)
            return;
        Typography.TextLanguage.Use();
        Extras.Locale = locale;
        InvalidateInheritedText();
        InvalidateLayout();
    }
}
