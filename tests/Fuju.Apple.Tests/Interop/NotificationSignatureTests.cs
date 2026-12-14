using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors system notifications send, the delegate's methods, and those the notification tests read with.</summary>
public sealed partial class SignatureTests
{
    [TestMethod]
    public void NotificationSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        LibSystem.LoadFramework(Libraries.UserNotifications);
        nint bundle = ObjC.Class("NSBundle"u8);
        nint center = ObjC.Class("UNUserNotificationCenter"u8);
        nint content = ObjC.Class("UNMutableNotificationContent"u8);
        nint sound = ObjC.Class("UNNotificationSound"u8);
        nint request = ObjC.Class("UNNotificationRequest"u8);
        nint response = ObjC.Class("UNNotificationResponse"u8);
        nint notification = ObjC.Class("UNNotification"u8);

        Check(f, "NSBundle", bundle, "mainBundle", "@@:", classMethod: true);
        Check(f, "NSBundle", bundle, "bundleIdentifier", "@@:");
        Check(f, "NSBundle", bundle, "bundlePath", "@@:");
        Check(f, "UNUserNotificationCenter", center, "currentNotificationCenter", "@@:", classMethod: true);
        Check(f, "UNUserNotificationCenter", center, "setDelegate:", "v@:@");
        Check(f, "UNUserNotificationCenter", center, "requestAuthorizationWithOptions:completionHandler:", "v@:Q@?");
        Check(f, "UNUserNotificationCenter", center, "addNotificationRequest:withCompletionHandler:", "v@:@@?");
        Check(f, "UNUserNotificationCenter", center, "removeDeliveredNotificationsWithIdentifiers:", "v@:@");
        Check(f, "UNUserNotificationCenter", center, "removePendingNotificationRequestsWithIdentifiers:", "v@:@");
        Check(f, "UNMutableNotificationContent", content, "setTitle:", "v@:@");
        Check(f, "UNMutableNotificationContent", content, "setBody:", "v@:@");
        Check(f, "UNMutableNotificationContent", content, "setSound:", "v@:@");
        Check(f, "UNNotificationSound", sound, "defaultSound", "@@:", classMethod: true);
        Check(f, "UNNotificationRequest", request, "requestWithIdentifier:content:trigger:", "@@:@@@", classMethod: true);
        Check(f, "UNNotificationRequest", request, "identifier", "@@:");
        Check(f, "UNNotificationResponse", response, "actionIdentifier", "@@:");
        Check(f, "UNNotificationResponse", response, "notification", "@@:");
        Check(f, "UNNotification", notification, "request", "@@:");
        Check(f, "NSArray", ObjC.Class("NSArray"u8), "arrayWithObject:", "@@:@", classMethod: true);
        Check(f, "UNUserNotificationCenter", center, "getNotificationSettingsWithCompletionHandler:", "v@:@?");
        Check(f, "UNNotificationSettings", ObjC.Class("UNNotificationSettings"u8), "authorizationStatus", "q@:");

        nint handler = MacNotifications.DelegateClass;
        CheckProtocol(f, handler, "UNUserNotificationCenterDelegate"u8, "userNotificationCenter:willPresentNotification:withCompletionHandler:");
        CheckProtocol(f, handler, "UNUserNotificationCenterDelegate"u8, "userNotificationCenter:didReceiveNotificationResponse:withCompletionHandler:");

        // Used only by the tests, to read the content back.
        Check(f, "UNMutableNotificationContent", content, "title", "@@:");
        Check(f, "UNMutableNotificationContent", content, "body", "@@:");
        Check(f, "UNMutableNotificationContent", content, "sound", "@@:");

        Report(f);
    }

    [TestMethod]
    public void PermissionSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        LibSystem.LoadFramework(MacPermissions.AVFoundation);
        LibSystem.LoadFramework(AppleLocationPermission.CoreLocation);
        nint device = ObjC.Class("AVCaptureDevice"u8);
        nint manager = ObjC.Class("CLLocationManager"u8);
        Check(f, "NSBundle", ObjC.Class("NSBundle"u8), "objectForInfoDictionaryKey:", "@@:@");
        Check(f, "AVCaptureDevice", device, "authorizationStatusForMediaType:", "q@:@", classMethod: true);
        Check(f, "AVCaptureDevice", device, "requestAccessForMediaType:completionHandler:", "v@:@@?", classMethod: true);
        Check(f, "CLLocationManager", manager, "authorizationStatus", "i@:");
        Check(f, "CLLocationManager", manager, "requestWhenInUseAuthorization", "v@:");
        Check(f, "CLLocationManager", manager, "setDelegate:", "v@:@");
        // The quit event's reason, read when the system asks the application to quit.
        Check(f, "NSAppleEventManager", ObjC.Class("NSAppleEventManager"u8), "sharedAppleEventManager", "@@:", classMethod: true);
        Check(f, "NSAppleEventManager", ObjC.Class("NSAppleEventManager"u8), "currentAppleEvent", "@@:");
        Check(f, "NSAppleEventDescriptor", ObjC.Class("NSAppleEventDescriptor"u8), "attributeDescriptorForKeyword:", "@@:I");
        Check(f, "NSAppleEventDescriptor", ObjC.Class("NSAppleEventDescriptor"u8), "enumCodeValue", "I@:");
        Report(f);
    }
}
