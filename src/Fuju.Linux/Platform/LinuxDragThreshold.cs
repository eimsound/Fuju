namespace Fuju.Linux.Platform;

/// <summary>The drag threshold where the window system has no setting of its own.</summary>
internal static class LinuxDragThreshold
{
    /// <summary>
    /// Eight logical pixels: GTK's default <c>gtk-dnd-drag-threshold</c> and the default of GNOME's <c>drag-threshold</c>
    /// setting, which is what most applications on a Linux desktop use (Qt's default is 10).
    /// </summary>
    public const float Default = 8;
}
