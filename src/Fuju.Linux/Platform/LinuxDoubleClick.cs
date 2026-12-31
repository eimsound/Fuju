namespace Fuju.Linux.Platform;

/// <summary>What makes two presses of the mouse a double click where the desktop reports no setting.</summary>
internal static class LinuxDoubleClick
{
    /// <summary>The longest time between the presses, in milliseconds: the default of GTK, GNOME and KDE.</summary>
    public const int DefaultTime = 400;

    /// <summary>
    /// How far apart they may be, in logical pixels: GTK's default <c>gtk-double-click-distance</c>, which only XSETTINGS
    /// changes (<c>Net/DoubleClickDistance</c>); neither GNOME nor KDE has a setting of it.
    /// </summary>
    public const int DefaultDistance = 5;
}
