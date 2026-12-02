namespace Fuju.Controls;

/// <summary>Colour arithmetic the controls' painting shares.</summary>
internal static class ColorFade
{
    /// <summary>The colour with its alpha multiplied by a factor from 0 to 1.</summary>
    public static Color Faded(this Color color, float factor) => color.WithAlpha(color.A * factor);
}
