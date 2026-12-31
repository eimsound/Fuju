using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors drag and drop and the file panels send, and the protocol methods they implement.</summary>
public sealed unsafe partial class SignatureTests
{
    [TestMethod]
    public void DragAndDropAndPanelSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint view = ObjC.Class("NSView"u8);
        nint pasteboard = ObjC.Class("NSPasteboard"u8);
        nint item = ObjC.Class("NSPasteboardItem"u8);
        nint draggingItem = ObjC.Class("NSDraggingItem"u8);
        nint image = ObjC.Class("NSImage"u8);
        nint url = ObjC.Class("NSURL"u8);
        nint data = ObjC.Class("NSData"u8);
        nint array = ObjC.Class("NSMutableArray"u8);
        nint open = ObjC.Class("NSOpenPanel"u8);
        nint save = ObjC.Class("NSSavePanel"u8);

        Check(f, "NSView", view, "registerForDraggedTypes:", "v@:@");
        Check(f, "NSView", view, "beginDraggingSessionWithItems:event:source:", "@@:@@@");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "currentEvent", "@@:");
        Check(f, "NSEvent", ObjC.Class("NSEvent"u8), "modifierFlags", "Q@:", classMethod: true);
        Check(f, "NSPasteboard", pasteboard, "types", "@@:");
        Check(f, "NSPasteboard", pasteboard, "pasteboardItems", "@@:");
        Check(f, "NSPasteboard", pasteboard, "dataForType:", "@@:@");
        Check(f, "NSPasteboard", pasteboard, "setData:forType:", "B@:@@");
        Check(f, "NSPasteboard", pasteboard, "pasteboardWithUniqueName", "@@:", classMethod: true);
        Check(f, "NSPasteboard", pasteboard, "releaseGlobally", "v@:");
        Check(f, "NSPasteboard", pasteboard, "writeObjects:", "B@:@");
        Check(f, "NSPasteboardItem", item, "stringForType:", "@@:@");
        Check(f, "NSPasteboardItem", item, "setString:forType:", "B@:@@");
        Check(f, "NSPasteboardItem", item, "setData:forType:", "B@:@@");
        Check(f, "NSPasteboardItem", item, "setDataProvider:forTypes:", "B@:@@");
        Check(f, "NSDraggingItem", draggingItem, "initWithPasteboardWriter:", "@@:@");
        Check(f, "NSDraggingItem", draggingItem, "setDraggingFrame:contents:", "v@:" + Rect + "@");
        Check(f, "NSImage", image, "initWithCGImage:size:", "@@:^{CGImage=}" + SizeType);
        Check(f, "NSURL", url, "URLWithString:", "@@:@", classMethod: true);
        Check(f, "NSURL", url, "fileURLWithPath:", "@@:@", classMethod: true);
        Check(f, "NSURL", url, "filePathURL", "@@:");
        Check(f, "NSURL", url, "absoluteString", "@@:");
        Check(f, "NSURL", url, "path", "@@:");
        Check(f, "NSData", data, "bytes", "^v@:");
        Check(f, "NSData", data, "length", "Q@:");
        Check(f, "NSData", data, "dataWithBytes:length:", "@@:^vQ", classMethod: true);
        Check(f, "NSArray", array, "count", "Q@:");
        Check(f, "NSArray", array, "objectAtIndex:", "@@:Q");
        Check(f, "NSMutableArray", array, "addObject:", "v@:@");

        nint receiver = ObjC.Class("NSFilePromiseReceiver"u8);
        Check(f, "NSFilePromiseReceiver", receiver, "readableDraggedTypes", "@@:", classMethod: true);
        Check(f, "NSFilePromiseReceiver", receiver, "fileNames", "@@:");
        Check(f, "NSFilePromiseReceiver", receiver, "receivePromisedFilesAtDestination:options:operationQueue:reader:", "v@:@@@@?");
        Check(f, "NSPasteboard", pasteboard, "canReadObjectForClasses:options:", "B@:@@");
        Check(f, "NSPasteboard", pasteboard, "readObjectsForClasses:options:", "@@:@@");
        Check(f, "NSArray", array, "arrayWithObject:", "@@:@", classMethod: true);
        Check(f, "NSDictionary", ObjC.Class("NSDictionary"u8), "dictionary", "@@:", classMethod: true);

        Check(f, "NSOpenPanel", open, "openPanel", "@@:", classMethod: true);
        Check(f, "NSSavePanel", save, "savePanel", "@@:", classMethod: true);
        Check(f, "NSOpenPanel", open, "setCanChooseFiles:", "v@:B");
        Check(f, "NSOpenPanel", open, "setCanChooseDirectories:", "v@:B");
        Check(f, "NSOpenPanel", open, "setAllowsMultipleSelection:", "v@:B");
        Check(f, "NSOpenPanel", open, "URLs", "@@:");
        Check(f, "NSSavePanel", save, "setCanCreateDirectories:", "v@:B");
        Check(f, "NSSavePanel", save, "setMessage:", "v@:@");
        Check(f, "NSSavePanel", save, "setDirectoryURL:", "v@:@");
        Check(f, "NSSavePanel", save, "setNameFieldStringValue:", "v@:@");
        Check(f, "NSSavePanel", save, "setAllowedContentTypes:", "v@:@");
        Check(f, "NSSavePanel", save, "beginSheetModalForWindow:completionHandler:", "v@:@@?");
        Check(f, "NSSavePanel", save, "cancel:", "v@:@");
        Check(f, "NSSavePanel", save, "URL", "@@:");

        MacDesktop.ContentType("png"); // Loads UniformTypeIdentifiers.
        nint type = ObjC.Class("UTType"u8);
        Check(f, "UTType", type, "typeWithFilenameExtension:", "@@:@", classMethod: true);
        Check(f, "UTType", type, "typeWithMIMEType:", "@@:@", classMethod: true); // The clipboard's types.
        Check(f, "UTType", type, "typeWithIdentifier:", "@@:@", classMethod: true);
        Check(f, "UTType", type, "identifier", "@@:");
        Check(f, "UTType", type, "isDynamic", "B@:");
        Report(f);
    }

    [TestMethod]
    public void TheDragDestinationAndSourceImplementTheirProtocols()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        MacDesktop.ExtendViewForDrops();
        nint view = MacClasses.View;
        CheckProtocol(f, view, "NSDraggingDestination"u8, "draggingEntered:");
        CheckProtocol(f, view, "NSDraggingDestination"u8, "draggingUpdated:");
        CheckProtocol(f, view, "NSDraggingDestination"u8, "draggingExited:");
        CheckProtocol(f, view, "NSDraggingDestination"u8, "prepareForDragOperation:");
        CheckProtocol(f, view, "NSDraggingDestination"u8, "performDragOperation:");
        CheckProtocol(f, view, "NSDraggingDestination"u8, "wantsPeriodicDraggingUpdates");

        nint source = MacDesktop.DragSourceClass;
        CheckProtocol(f, source, "NSDraggingSource"u8, "draggingSession:sourceOperationMaskForDraggingContext:", required: true);
        CheckProtocol(f, source, "NSDraggingSource"u8, "draggingSession:endedAtPoint:operation:");
        CheckProtocol(f, source, "NSPasteboardItemDataProvider"u8, "pasteboard:item:provideDataForType:", required: true);
        CheckProtocol(f, source, "NSPasteboardItemDataProvider"u8, "pasteboardFinishedWithDataProvider:");

        // The members of NSDraggingInfo the view calls on what AppKit passes it.
        InfoMember(f, "draggingPasteboard", "@@:");
        InfoMember(f, "draggingSource", "@@:");
        InfoMember(f, "draggingSourceOperationMask", "Q@:");
        InfoMember(f, "draggingLocation", PointType + "@:");
        Report(f);
    }

    private static void InfoMember(List<string> failures, string selector, string expected)
    {
        nint protocol;
        fixed (byte* p = "NSDraggingInfo"u8.ToArray())
            protocol = ObjC.objc_getProtocol(p);
        byte[] name = System.Text.Encoding.ASCII.GetBytes(selector + "\0");
        MethodDescription description = protocol_getMethodDescription(protocol, ObjC.Sel(name), 1, 1);
        string? actual = description.Types == null ? null : Utf8.ToString(description.Types);
        if (actual is null || Normalize(actual) != Normalize(expected))
            failures.Add("NSDraggingInfo -" + selector + ": protocol " + (actual ?? "(missing)") + ", code assumes " + expected);
    }
}
