namespace Fuju.Platform;

// What a component needs the application to declare to a system, said once in the component's assembly. Fuju's build
// file reads these attributes from every assembly an executable references, by package or by project, and writes them
// where each system reads them (src/Fuju/build/Fuju.Declarations.targets). Nothing reads them at run time.
// docs/architecture/system-resources.md describes the mechanism; docs/guide/permissions.md shows a component's use.

/// <summary>
/// Says that the component uses something Apple's systems ask the user about, and that the application's Info.plist
/// must therefore say why under <paramref name="key"/> (<c>NSCameraUsageDescription</c>,
/// <c>NSMicrophoneUsageDescription</c>, <c>NSLocationWhenInUseUsageDescription</c>): without it, macOS and iOS end the
/// process when the component asks. The application gives the sentence, which the system shows in its question, with a
/// <c>FujuUsageDescription</c> item; a macOS bundle or an iOS application that references the component and gives none
/// stops its build with an error naming the key and the component.
/// </summary>
/// <param name="key">The Info.plist key.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class AppleUsageDescriptionAttribute(string key) : Attribute
{
    /// <summary>The Info.plist key.</summary>
    public string Key { get; } = key;
}

/// <summary>
/// Says that the component needs the macOS entitlement <paramref name="key"/>, a Boolean set to true, in the
/// application's signature: <c>com.apple.security.device.camera</c>, <c>com.apple.security.device.audio-input</c>
/// and <c>com.apple.security.personal-information.location</c> for what the hardened runtime, with which a packaged
/// application is signed, refuses without them. Merged into the application's own entitlements
/// (<c>FujuCodesignEntitlements</c>), where its value wins.
/// </summary>
/// <param name="key">The entitlement.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class MacEntitlementAttribute(string key) : Attribute
{
    /// <summary>The entitlement.</summary>
    public string Key { get; } = key;
}

/// <summary>
/// Says that the component needs the iOS entitlement <paramref name="key"/>, a Boolean set to true, in the
/// application's signature (<c>com.apple.developer.healthkit</c>), which its provisioning profile must also allow.
/// Added to the iOS build's <c>CustomEntitlements</c>, unless the application sets the entitlement itself.
/// </summary>
/// <param name="key">The entitlement.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class iOSEntitlementAttribute(string key) : Attribute
{
    /// <summary>The entitlement.</summary>
    public string Key { get; } = key;
}

/// <summary>
/// Says that the component's native imports call into the Apple system framework <paramref name="name"/>
/// (<c>CoreMedia</c>, <c>AVFoundation</c>): a Native AOT executable for macOS or iOS binds them directly
/// (<c>DirectPInvoke</c> of <c>/System/Library/Frameworks/&lt;name&gt;.framework/&lt;name&gt;</c>) and links the
/// framework (<c>-framework &lt;name&gt;</c>).
/// </summary>
/// <param name="name">The framework's name, without <c>.framework</c>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class AppleFrameworkAttribute(string name) : Attribute
{
    /// <summary>The framework's name.</summary>
    public string Name { get; } = name;
}

/// <summary>
/// Says that the component needs a permission of Flatpak's sandbox on Linux: <paramref name="finishArgument"/> as
/// <c>flatpak-builder</c> takes it in a manifest's <c>finish-args</c> (<c>--device=all</c> for cameras,
/// <c>--system-talk-name=org.freedesktop.login1</c>). Added to the Flatpak manifest Fuju's packaging writes.
/// </summary>
/// <param name="finishArgument">The finish argument.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class FlatpakPermissionAttribute(string finishArgument) : Attribute
{
    /// <summary>The finish argument.</summary>
    public string FinishArgument { get; } = finishArgument;
}
