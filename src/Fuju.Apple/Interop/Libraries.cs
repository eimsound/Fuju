namespace Fuju.Apple.Interop;

/// <summary>
/// The system libraries this assembly binds to. Every native import names one of these constants.
/// </summary>
/// <remarks>
/// Full paths are used so that imports resolve on the JIT runtime without a custom resolver.
/// For Native AOT the same strings are listed in <c>build/Fuju.Apple.targets</c>, which makes the
/// imports bind directly at link time instead of lazily at run time. Keep the two in sync.
/// </remarks>
internal static class Libraries
{
    public const string System = "/usr/lib/libSystem.B.dylib";
    public const string ObjC = "/usr/lib/libobjc.A.dylib";
    public const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    public const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    public const string CoreText = "/System/Library/Frameworks/CoreText.framework/CoreText";
    public const string Foundation = "/System/Library/Frameworks/Foundation.framework/Foundation";
    public const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";
    public const string Metal = "/System/Library/Frameworks/Metal.framework/Metal";
    public const string ImageIO = "/System/Library/Frameworks/ImageIO.framework/ImageIO";
    public const string QuartzCore = "/System/Library/Frameworks/QuartzCore.framework/QuartzCore";

    /// <summary>Loaded at run time by the first system notification (<c>MacOS/MacNotifications.cs</c>); nothing imports from it.</summary>
    public const string UserNotifications = "/System/Library/Frameworks/UserNotifications.framework/UserNotifications";
}
