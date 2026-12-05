using System.Diagnostics.CodeAnalysis;

namespace Fuju.Graphics;

/// <summary>Trimming switch controlling whether scene-based rendering and atlases are compiled into the binary.</summary>
internal static class SceneRendering
{
    internal const string SwitchName = "Fuju.SceneRendering.IsSupported";

    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => Switch.Enabled;

    // Read only through IsSupported, whose body the trimmer replaces with a constant when the switch is set,
    // so this class and its static constructor go with it. Otherwise the value is read once and folded into
    // the compiled code, so a paint call costs no lookup.
    private static class Switch
    {
        public static readonly bool Enabled = !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;
    }
}
