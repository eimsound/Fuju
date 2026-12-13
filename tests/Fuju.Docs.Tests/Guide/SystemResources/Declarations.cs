using Fuju.Platform;

// What a camera component declares for the systems; in a test project nothing reads them.
// snippet: declarations
[assembly: AppleUsageDescription("NSCameraUsageDescription")]   // Info.plist on macOS and iOS
[assembly: MacEntitlement("com.apple.security.device.camera")]  // the hardened runtime's entitlement
[assembly: AppleFramework("AVFoundation")]                     // bound and linked under Native AOT
[assembly: FlatpakPermission("--device=all")]                  // the Flatpak manifest's finish-args
// endsnippet: declarations
