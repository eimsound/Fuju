using System.Diagnostics.CodeAnalysis;

namespace Fuju.Graphics;

/// <summary>Trimming switch controlling whether scene-based rendering and atlases are compiled into the binary.</summary>
internal static class SceneRendering
{
    internal const string SwitchName = "Fuju.SceneRendering.IsSupported";

    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;
}
