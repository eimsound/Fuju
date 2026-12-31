using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.Interop
{
    internal static unsafe partial class Msg
    {
        /// <summary><c>void (CGRect, id)</c> — <c>v@:{CGRect=…}@</c> (<c>-[NSDraggingItem setDraggingFrame:contents:]</c>).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Void(nint self, nint sel, CGRect a, nint b) =>
            ((delegate* unmanaged<nint, nint, CGRect, nint, void>)s_send)(self, sel, a, b);

        /// <summary><c>id (CGImageRef, CGSize)</c> — <c>@@:^{CGImage=}{CGSize=dd}</c> (<c>-[NSImage initWithCGImage:size:]</c>).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static nint Id(nint self, nint sel, nint a, CGSize b) =>
            ((delegate* unmanaged<nint, nint, nint, CGSize, nint>)s_send)(self, sel, a, b);

        /// <summary><c>id (const void *, NSUInteger)</c> — <c>@@:r^vQ</c> (<c>+[NSData dataWithBytes:length:]</c>).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static nint Id(nint self, nint sel, void* a, nuint b) =>
            ((delegate* unmanaged<nint, nint, void*, nuint, nint>)s_send)(self, sel, a, b);
    }
}

namespace Fuju.Apple.MacOS
{
    /// <summary>
    /// The AppKit pieces of drag and drop and the file dialogs: selectors, constants, pasteboard types, and the
    /// Objective-C methods defined at run time. Nothing here is touched before an application uses one of those features.
    /// </summary>
    internal static unsafe class MacDesktop
    {
        /// <summary>Selectors both features use: collections, strings, URLs, data, pasteboards, content types.</summary>
        internal static class Sel
        {
            internal static readonly nint Types = ObjC.Sel("types"u8);
            internal static readonly nint PasteboardItems = ObjC.Sel("pasteboardItems"u8);
            internal static readonly nint StringForType = ObjC.Sel("stringForType:"u8);
            internal static readonly nint DataForType = ObjC.Sel("dataForType:"u8);
            internal static readonly nint SetStringForType = ObjC.Sel("setString:forType:"u8);
            internal static readonly nint SetDataForType = ObjC.Sel("setData:forType:"u8);
            internal static readonly nint PasteboardWithUniqueName = ObjC.Sel("pasteboardWithUniqueName"u8);
            internal static readonly nint ReleaseGlobally = ObjC.Sel("releaseGlobally"u8);
            internal static readonly nint WriteObjects = ObjC.Sel("writeObjects:"u8);
            internal static readonly nint Count = ObjC.Sel("count"u8);
            internal static readonly nint ObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
            internal static readonly nint AddObject = ObjC.Sel("addObject:"u8);
            internal static readonly nint URLWithString = ObjC.Sel("URLWithString:"u8);
            internal static readonly nint FileURLWithPath = ObjC.Sel("fileURLWithPath:"u8);
            internal static readonly nint FilePathURL = ObjC.Sel("filePathURL"u8);
            internal static readonly nint AbsoluteString = ObjC.Sel("absoluteString"u8);
            internal static readonly nint Path = ObjC.Sel("path"u8);
            internal static readonly nint Bytes = ObjC.Sel("bytes"u8);
            internal static readonly nint DataWithBytesLength = ObjC.Sel("dataWithBytes:length:"u8);
            internal static readonly nint TypeWithFilenameExtension = ObjC.Sel("typeWithFilenameExtension:"u8);
            internal static readonly nint TypeWithMIMEType = ObjC.Sel("typeWithMIMEType:"u8);
            internal static readonly nint TypeWithIdentifier = ObjC.Sel("typeWithIdentifier:"u8);
            internal static readonly nint PreferredFilenameExtension = ObjC.Sel("preferredFilenameExtension"u8);
        }

        /// <summary>
        /// The selectors of drag and drop only, in a class of their own so that an application with file dialogs and no
        /// drag and drop does not register them (each class registers its selectors in its static constructor).
        /// </summary>
        internal static class DragSel
        {
            internal static readonly nint DraggingEntered = ObjC.Sel("draggingEntered:"u8);
            internal static readonly nint DraggingUpdated = ObjC.Sel("draggingUpdated:"u8);
            internal static readonly nint DraggingExited = ObjC.Sel("draggingExited:"u8);
            internal static readonly nint PrepareForDragOperation = ObjC.Sel("prepareForDragOperation:"u8);
            internal static readonly nint PerformDragOperation = ObjC.Sel("performDragOperation:"u8);
            internal static readonly nint WantsPeriodicDraggingUpdates = ObjC.Sel("wantsPeriodicDraggingUpdates"u8);
            internal static readonly nint SourceOperationMaskForDraggingContext = ObjC.Sel("draggingSession:sourceOperationMaskForDraggingContext:"u8);
            internal static readonly nint EndedAtPointOperation = ObjC.Sel("draggingSession:endedAtPoint:operation:"u8);
            internal static readonly nint ProvideDataForType = ObjC.Sel("pasteboard:item:provideDataForType:"u8);
            internal static readonly nint PasteboardFinishedWithDataProvider = ObjC.Sel("pasteboardFinishedWithDataProvider:"u8);
            internal static readonly nint DraggingPasteboard = ObjC.Sel("draggingPasteboard"u8);
            internal static readonly nint DraggingSource = ObjC.Sel("draggingSource"u8);
            internal static readonly nint DraggingSourceOperationMask = ObjC.Sel("draggingSourceOperationMask"u8);
            internal static readonly nint DraggingLocation = ObjC.Sel("draggingLocation"u8);
            internal static readonly nint RegisterForDraggedTypes = ObjC.Sel("registerForDraggedTypes:"u8);
            internal static readonly nint BeginDraggingSession = ObjC.Sel("beginDraggingSessionWithItems:event:source:"u8);
            internal static readonly nint CurrentEvent = ObjC.Sel("currentEvent"u8);
            internal static readonly nint ModifierFlags = ObjC.Sel("modifierFlags"u8);
            internal static readonly nint SetDataProviderForTypes = ObjC.Sel("setDataProvider:forTypes:"u8);
            internal static readonly nint InitWithPasteboardWriter = ObjC.Sel("initWithPasteboardWriter:"u8);
            internal static readonly nint SetDraggingFrameContents = ObjC.Sel("setDraggingFrame:contents:"u8);
            internal static readonly nint ReadableDraggedTypes = ObjC.Sel("readableDraggedTypes"u8);
            internal static readonly nint ArrayWithObject = ObjC.Sel("arrayWithObject:"u8);
            internal static readonly nint CanReadObjectForClasses = ObjC.Sel("canReadObjectForClasses:options:"u8);
            internal static readonly nint ReadObjectsForClasses = ObjC.Sel("readObjectsForClasses:options:"u8);
            internal static readonly nint ReceivePromisedFiles = ObjC.Sel("receivePromisedFilesAtDestination:options:operationQueue:reader:"u8);
            internal static readonly nint FileNames = ObjC.Sel("fileNames"u8);
            internal static readonly nint Dictionary = ObjC.Sel("dictionary"u8);
            internal static readonly nint InitWithCGImageSize = ObjC.Sel("initWithCGImage:size:"u8);
        }

        /// <summary>The selectors of the open and save panels only.</summary>
        internal static class PanelSel
        {
            internal static readonly nint OpenPanel = ObjC.Sel("openPanel"u8);
            internal static readonly nint SavePanel = ObjC.Sel("savePanel"u8);
            internal static readonly nint SetCanChooseFiles = ObjC.Sel("setCanChooseFiles:"u8);
            internal static readonly nint SetCanChooseDirectories = ObjC.Sel("setCanChooseDirectories:"u8);
            internal static readonly nint SetAllowsMultipleSelection = ObjC.Sel("setAllowsMultipleSelection:"u8);
            internal static readonly nint SetCanCreateDirectories = ObjC.Sel("setCanCreateDirectories:"u8);
            internal static readonly nint SetMessage = ObjC.Sel("setMessage:"u8);
            internal static readonly nint SetDirectoryURL = ObjC.Sel("setDirectoryURL:"u8);
            internal static readonly nint SetNameFieldStringValue = ObjC.Sel("setNameFieldStringValue:"u8);
            internal static readonly nint SetAllowedContentTypes = ObjC.Sel("setAllowedContentTypes:"u8);
            internal static readonly nint BeginSheetModalForWindowCompletionHandler = ObjC.Sel("beginSheetModalForWindow:completionHandler:"u8);
            internal static readonly nint Cancel = ObjC.Sel("cancel:"u8);
            internal static readonly nint URLs = ObjC.Sel("URLs"u8);
            internal static readonly nint URL = ObjC.Sel("URL"u8);
            internal static readonly nint Message = ObjC.Sel("message"u8);
            internal static readonly nint DirectoryURL = ObjC.Sel("directoryURL"u8);
            internal static readonly nint NameFieldStringValue = ObjC.Sel("nameFieldStringValue"u8);
            internal static readonly nint AllowsMultipleSelection = ObjC.Sel("allowsMultipleSelection"u8);
            internal static readonly nint CanChooseDirectories = ObjC.Sel("canChooseDirectories"u8);
            internal static readonly nint CanChooseFiles = ObjC.Sel("canChooseFiles"u8);
            internal static readonly nint AllowedContentTypes = ObjC.Sel("allowedContentTypes"u8);
        }

        // NSDragOperation
        internal const nuint DragOperationNone = 0;
        internal const nuint DragOperationCopy = 1;
        internal const nuint DragOperationLink = 2;
        internal const nuint DragOperationGeneric = 4;
        internal const nuint DragOperationMove = 16;
        internal const nuint DragOperationDelete = 32;

        /// <summary><c>NSModalResponseOK</c>.</summary>
        internal const nint ModalResponseOK = 1;

        // Pasteboard types (UTIs).
        internal const string TypeFileUrl = "public.file-url";
        internal const string TypeUrl = "public.url";
        internal const string TypeText = "public.utf8-plain-text";

        /// <summary>A type every drag this process starts carries, so that every Fuju view registered for drops sees it.</summary>
        internal const string TypeFujuDrag = "dev.fuju.drag";

        /// <summary>The UTType class's framework; its classes are only looked up by name, so it is loaded explicitly.</summary>
        internal const string UniformTypeIdentifiers ="/System/Library/Frameworks/UniformTypeIdentifiers.framework/UniformTypeIdentifiers";

        private static bool s_viewExtended;
        private static nint s_viewOwnerOffset;
        private static nint s_dragSourceClass;
        private static nint s_dragSourceOwnerOffset;
        private static bool s_typesLoaded;

        /// <summary>The effects of an <c>NSDragOperation</c> mask: generic and delete count as move.</summary>
        internal static DragEffects ToEffects(nuint operations)
        {
            DragEffects effects = DragEffects.None;
            if ((operations & DragOperationCopy) != 0)
                effects |= DragEffects.Copy;
            if ((operations & DragOperationLink) != 0)
                effects |= DragEffects.Link;
            if ((operations & (DragOperationMove | DragOperationGeneric | DragOperationDelete)) != 0)
                effects |= DragEffects.Move;
            return effects;
        }

        /// <summary>
        /// The <c>NSDragOperation</c> of one effect, given what the source offers: move is the source's
        /// <c>NSDragOperationMove</c> if it has it, else its generic operation (Finder offers generic for a move).
        /// </summary>
        internal static nuint ToOperation(DragEffects effect, nuint offered) => effect switch
        {
            DragEffects.Copy => DragOperationCopy,
            DragEffects.Link => DragOperationLink,
            DragEffects.Move => (offered & DragOperationMove) != 0 || (offered & DragOperationGeneric) == 0 ? DragOperationMove : DragOperationGeneric,
            _ => DragOperationNone,
        };

        /// <summary>The operations a source with these effects offers; a move is offered as move and generic.</summary>
        internal static nuint ToOperations(DragEffects effects)
        {
            nuint operations = 0;
            if ((effects & DragEffects.Copy) != 0)
                operations |= DragOperationCopy;
            if ((effects & DragEffects.Link) != 0)
                operations |= DragOperationLink;
            if ((effects & DragEffects.Move) != 0)
                operations |= DragOperationMove | DragOperationGeneric;
            return operations;
        }

        /// <summary>The pasteboard type of a format.</summary>
        internal static string TypeOf(DataFormat format) => format.Kind switch
        {
            DataFormatKind.Text => TypeText,
            DataFormatKind.Url => TypeUrl,
            DataFormatKind.Files => TypeFileUrl,
            _ => format.Name!,
        };

        /// <summary>Creates an <c>NSMutableArray</c> of new strings; the caller releases it.</summary>
        internal static nint NewStringArray(ReadOnlySpan<string> strings)
        {
            nint array = Msg.Id(Msg.Id(ObjC.Class("NSMutableArray"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
            foreach (string s in strings)
            {
                nint value = Foundation.NewString(s);
                Msg.Void(array, Sel.AddObject, value);
                ObjC.Release(value);
            }

            return array;
        }

        /// <summary>The managed contents of an <c>NSString</c>; null for nil.</summary>
        internal static string? String(nint nsString)
        {
            if (nsString == 0)
                return null;
            char[] buffer = [];
            int length = Foundation.ReadCharacters(nsString, ref buffer);
            return new string(buffer, 0, length);
        }

        /// <summary>The path of a file URL, or null.</summary>
        internal static string? PathOfUrl(nint url)
        {
            if (url == 0)
                return null;
            nint fileUrl = Msg.Id(url, Sel.FilePathURL); // Resolves file reference URLs (file:///.file/id=…).
            return String(Msg.Id(fileUrl != 0 ? fileUrl : url, Sel.Path));
        }

        /// <summary>A file URL for a path, autoreleased.</summary>
        internal static nint FileUrl(string path)
        {
            nint text = Foundation.NewString(path);
            nint url = Msg.Id(ObjC.Class("NSURL"u8), Sel.FileURLWithPath, text);
            ObjC.Release(text);
            return url;
        }

        /// <summary>The <c>UTType</c> of a filename extension, or nil; autoreleased.</summary>
        internal static nint ContentType(string extension) => TypeWith(Sel.TypeWithFilenameExtension, extension);

        /// <summary>
        /// The <c>UTType</c> of a media type, autoreleased; a family (<c>image/*</c>) is the family's abstract type
        /// (<c>public.image</c>). 0 when the system knows none.
        /// </summary>
        internal static nint ContentTypeOfMediaType(string mediaType)
        {
            if (!mediaType.EndsWith("/*", StringComparison.Ordinal))
                return TypeWith(Sel.TypeWithMIMEType, mediaType);
            string? family = mediaType[..^2] switch
            {
                "image" => "public.image",
                "audio" => "public.audio",
                "video" => "public.movie",
                "text" => "public.text",
                _ => null,
            };
            return family is null ? 0 : TypeWith(Sel.TypeWithIdentifier, family);
        }

        private static nint TypeWith(nint selector, string value)
        {
            if (!s_typesLoaded)
            {
                LibSystem.LoadFramework(UniformTypeIdentifiers);
                s_typesLoaded = true;
            }

            nint text = Foundation.NewString(value);
            nint type = Msg.Id(ObjC.Class("UTType"u8), selector, text);
            ObjC.Release(text);
            return type;
        }

        // ---- Classes defined at run time ----

        /// <summary>The owner of a FujuView instance, read from the view's own instance variable.</summary>
        internal static MacWindow? WindowOfView(nint view)
        {
            nint handle = *(nint*)(view + s_viewOwnerOffset);
            return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as MacWindow;
        }

        /// <summary>Adds <c>NSDraggingDestination</c> to the content view class, once, the first time a window takes drops.</summary>
        internal static void ExtendViewForDrops()
        {
            if (s_viewExtended)
                return;
            nint view = MacClasses.View;
            s_viewOwnerOffset = ObjC.IvarOffset(view, "fujuOwner"u8);
            var builder = new ObjC.ClassBuilder(view);
            builder.AddMethod(DragSel.DraggingEntered, (delegate* unmanaged<nint, nint, nint, nuint>)&DraggingEntered, "Q@:@"u8);
            builder.AddMethod(DragSel.DraggingUpdated, (delegate* unmanaged<nint, nint, nint, nuint>)&DraggingUpdated, "Q@:@"u8);
            builder.AddMethod(DragSel.DraggingExited, (delegate* unmanaged<nint, nint, nint, void>)&DraggingExited, "v@:@"u8);
            builder.AddMethod(DragSel.PrepareForDragOperation, (delegate* unmanaged<nint, nint, nint, byte>)&PrepareForDragOperation, "B@:@"u8);
            builder.AddMethod(DragSel.PerformDragOperation, (delegate* unmanaged<nint, nint, nint, byte>)&PerformDragOperation, "B@:@"u8);
            builder.AddMethod(DragSel.WantsPeriodicDraggingUpdates, (delegate* unmanaged<nint, nint, byte>)&WantsPeriodicDraggingUpdates, "B@:"u8);
            builder.AddProtocol("NSDraggingDestination"u8);
            s_viewExtended = true;
        }

        /// <summary>The class of drag sources, <c>FujuDragSource</c>: <c>NSDraggingSource</c> and the pasteboard items' data provider.</summary>
        internal static nint DragSourceClass
        {
            get
            {
                if (s_dragSourceClass != 0)
                    return s_dragSourceClass;
                ObjC.ClassBuilder source = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuDragSource"u8);
                source.AddPointerIvar("fujuOwner"u8);
                source.AddMethod(DragSel.SourceOperationMaskForDraggingContext, (delegate* unmanaged<nint, nint, nint, nint, nuint>)&SourceOperationMask, "Q@:@q"u8);
                source.AddMethod(DragSel.EndedAtPointOperation, (delegate* unmanaged<nint, nint, nint, CGPoint, nuint, void>)&EndedAtPoint, "v@:@{CGPoint=dd}Q"u8);
                source.AddMethod(DragSel.ProvideDataForType, (delegate* unmanaged<nint, nint, nint, nint, nint, void>)&ProvideData, "v@:@@@"u8);
                source.AddMethod(DragSel.PasteboardFinishedWithDataProvider, (delegate* unmanaged<nint, nint, nint, void>)&PasteboardFinished, "v@:@"u8);
                source.AddProtocol("NSDraggingSource"u8);
                source.AddProtocol("NSPasteboardItemDataProvider"u8);
                s_dragSourceClass = source.Register();
                s_dragSourceOwnerOffset = ObjC.IvarOffset(s_dragSourceClass, "fujuOwner"u8);
                return s_dragSourceClass;
            }
        }

        internal static void SetDragSourceOwner(nint instance, nint handle) => *(nint*)(instance + s_dragSourceOwnerOffset) = handle;

        /// <summary>The managed session of a FujuDragSource instance, or null for any other object.</summary>
        internal static MacDragSession? SessionOf(nint source)
        {
            if (source == 0 || s_dragSourceClass == 0 || ObjC.object_getClass(source) != s_dragSourceClass)
                return null;
            nint handle = *(nint*)(source + s_dragSourceOwnerOffset);
            return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as MacDragSession;
        }

        [UnmanagedCallersOnly]
        private static nuint DraggingEntered(nint self, nint cmd, nint info)
        {
            try
            {
                return WindowOfView(self)?.OnDraggingEntered(info) ?? DragOperationNone;
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
                return DragOperationNone;
            }
        }

        [UnmanagedCallersOnly]
        private static nuint DraggingUpdated(nint self, nint cmd, nint info)
        {
            try
            {
                return WindowOfView(self)?.OnDraggingUpdated(info) ?? DragOperationNone;
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
                return DragOperationNone;
            }
        }

        [UnmanagedCallersOnly]
        private static void DraggingExited(nint self, nint cmd, nint info)
        {
            try
            {
                WindowOfView(self)?.OnDraggingExited();
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }

        [UnmanagedCallersOnly]
        private static byte PrepareForDragOperation(nint self, nint cmd, nint info) => 1;

        [UnmanagedCallersOnly]
        private static byte PerformDragOperation(nint self, nint cmd, nint info)
        {
            try
            {
                return WindowOfView(self)?.OnPerformDragOperation(info) == true ? (byte)1 : (byte)0;
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
                return 0;
            }
        }

        /// <summary>Updates only when the pointer moves or the modifier keys change, not periodically.</summary>
        [UnmanagedCallersOnly]
        private static byte WantsPeriodicDraggingUpdates(nint self, nint cmd) => 0;

        [UnmanagedCallersOnly]
        private static nuint SourceOperationMask(nint self, nint cmd, nint session, nint context)
        {
            try
            {
                return SessionOf(self) is { } owner ? ToOperations(owner.Source.AllowedEffects) : DragOperationNone;
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
                return DragOperationNone;
            }
        }

        [UnmanagedCallersOnly]
        private static void EndedAtPoint(nint self, nint cmd, nint session, CGPoint point, nuint operation)
        {
            try
            {
                SessionOf(self)?.OnEnded(operation);
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }

        [UnmanagedCallersOnly]
        private static void ProvideData(nint self, nint cmd, nint pasteboard, nint item, nint type)
        {
            try
            {
                SessionOf(self)?.Provide(item, type);
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }

        [UnmanagedCallersOnly]
        private static void PasteboardFinished(nint self, nint cmd, nint pasteboard)
        {
            try
            {
                SessionOf(self)?.OnPasteboardFinished();
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }
    }

    /// <summary>
    /// The data of a drag over a window, read from the drag's pasteboard, which is retained until the core disposes this
    /// object. Reads are synchronous pasteboard calls (another application's promised data is produced while the read
    /// waits), so their tasks complete at once, except for promised files. A drag this process started reports its source
    /// and is never read here.
    /// </summary>
    /// <remarks>
    /// <b>Promised files.</b> A source without files on the disk (a mail's attachment, a picture in a library or on a web
    /// page) promises them. Where no item has a file URL, <c>NSFilePromiseReceiver</c> has the source write them to a
    /// temporary folder (<see cref="DroppedFiles"/>), off the main thread; the read completes once each is written or
    /// refused. AppKit lets a promise be called in only while the window performs the drop, so one no handler has read by
    /// then is called in when the handler is still running (<see cref="EndDrop"/>), for the read that may follow.
    /// </remarks>
    internal sealed unsafe class MacDragData : IPlatformDragData
    {
        private nint _pasteboard;
        private Task<object?>? _promised;
        private bool _dropping;

        public MacDragData(nint pasteboard, IPlatformDragSource? local)
        {
            _pasteboard = ObjC.Retain(pasteboard);
            LocalSource = local;
            Formats = local?.Formats ?? ReadFormats(pasteboard);
        }

        public DataFormat[] Formats { get; }

        public IPlatformDragSource? LocalSource { get; }

        public ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<object?>(cancellationToken);
            ObjectDisposedException.ThrowIf(_pasteboard == 0, this);
            object? read = Read(_pasteboard, format);
            if (read is not null || format.Kind != DataFormatKind.Files)
                return new ValueTask<object?>(read);
            CallInPromises();
            if (_promised is not { } promised)
                return new ValueTask<object?>((object?)null);
            return new ValueTask<object?>(cancellationToken.CanBeCanceled ? promised.WaitAsync(cancellationToken) : promised);
        }

        /// <summary>The window performs the drop: promises can be called in until <see cref="EndDrop"/>.</summary>
        internal void BeginDrop() => _dropping = true;

        /// <summary>The window has performed the drop; a handler that is still running may yet read the files.</summary>
        internal void EndDrop()
        {
            if (_pasteboard != 0 && Array.IndexOf(Formats, DataFormat.Files) >= 0 && Read(_pasteboard, DataFormat.Files) is null)
                CallInPromises();
            _dropping = false;
        }

        private void CallInPromises()
        {
            if (!_dropping || _promised is not null || LocalSource is not null || !HasPromises(_pasteboard))
                return;
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            _promised = FilePromises.Receive(Msg.Id(_pasteboard, MacDesktop.DragSel.ReadObjectsForClasses, FilePromises.Classes, 0));
        }

        /// <summary>Whether the source promises files.</summary>
        private static bool HasPromises(nint pasteboard) =>
            Msg.Bool(pasteboard, MacDesktop.DragSel.CanReadObjectForClasses, FilePromises.Classes, 0) != 0;

        public void Dispose()
        {
            nint pasteboard = _pasteboard;
            _pasteboard = 0;
            ObjC.Release(pasteboard);
        }

        /// <summary>
        /// The formats on a pasteboard: files, URL and text where their types are present, then every application type
        /// (<see cref="IsApplicationType"/>) as a custom format.
        /// </summary>
        internal static DataFormat[] ReadFormats(nint pasteboard)
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            nint types = Msg.Id(pasteboard, MacDesktop.Sel.Types);
            nuint count = types == 0 ? 0 : Msg.UInt(types, MacDesktop.Sel.Count);
            bool files = false, url = false, text = false;
            // Arrays rather than List<DataFormat>, whose instantiation over a struct would be code of its own.
            var custom = new DataFormat[(int)count];
            int customCount = 0;
            for (nuint i = 0; i < count; i++)
            {
                string? type = MacDesktop.String(Msg.Id(types, MacDesktop.Sel.ObjectAtIndex, i));
                switch (type)
                {
                    case null:
                        break;
                    case MacDesktop.TypeFileUrl:
                        files = true;
                        break;
                    case MacDesktop.TypeUrl:
                        url = true;
                        break;
                    case MacDesktop.TypeText:
                        text = true;
                        break;
                    default:
                        if (IsApplicationType(type) && !custom.AsSpan(0, customCount).Contains(DataFormat.Custom(type)))
                            custom[customCount++] = DataFormat.Custom(type);
                        break;
                }
            }

            if (!files && count > 0)
                files = HasPromises(pasteboard);
            var formats = new DataFormat[(files ? 1 : 0) + (url ? 1 : 0) + (text ? 1 : 0) + customCount];
            int n = 0;
            if (files)
                formats[n++] = DataFormat.Files;
            if (url)
                formats[n++] = DataFormat.Url;
            if (text)
                formats[n++] = DataFormat.Text;
            custom.AsSpan(0, customCount).CopyTo(formats.AsSpan(n));
            return formats;
        }

        /// <summary>
        /// Whether a pasteboard type is an application's own: a uniform type identifier (dotted, no spaces) outside the
        /// system's domains. The pasteboard also lists legacy types it synthesises (<c>CorePasteboardFlavorType …</c>,
        /// <c>Apple URL pasteboard type</c>, <c>NSFilenamesPboardType</c>) and dynamic ones (<c>dyn.…</c>).
        /// </summary>
        internal static bool IsApplicationType(string type) =>
            type.Contains('.') && !type.Contains(' ') && type != MacDesktop.TypeFujuDrag &&
            !type.StartsWith("public.", StringComparison.Ordinal) && !type.StartsWith("com.apple.", StringComparison.Ordinal) &&
            !type.StartsWith("dyn.", StringComparison.Ordinal) && !type.StartsWith("NS", StringComparison.Ordinal);

        /// <summary>Reads one format from a pasteboard: text, a URL, the files of every item, or a custom type's bytes.</summary>
        internal static object? Read(nint pasteboard, DataFormat format)
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            switch (format.Kind)
            {
                case DataFormatKind.Text:
                case DataFormatKind.Url:
                {
                    nint type = Foundation.NewString(MacDesktop.TypeOf(format));
                    string? value = MacDesktop.String(Msg.Id(pasteboard, MacDesktop.Sel.StringForType, type));
                    ObjC.Release(type);
                    return value;
                }

                case DataFormatKind.Files:
                {
                    nint items = Msg.Id(pasteboard, MacDesktop.Sel.PasteboardItems);
                    nuint count = items == 0 ? 0 : Msg.UInt(items, MacDesktop.Sel.Count);
                    nint type = Foundation.NewString(MacDesktop.TypeFileUrl);
                    var files = new List<StorageItem>((int)count);
                    nint urlClass = ObjC.Class("NSURL"u8);
                    for (nuint i = 0; i < count; i++)
                    {
                        nint item = Msg.Id(items, MacDesktop.Sel.ObjectAtIndex, i);
                        nint text = Msg.Id(item, MacDesktop.Sel.StringForType, type);
                        if (text == 0)
                            continue;
                        if (MacDesktop.PathOfUrl(Msg.Id(urlClass, MacDesktop.Sel.URLWithString, text)) is { Length: > 0 } path)
                            files.Add(StorageItem.FromPath(path));
                    }

                    ObjC.Release(type);
                    return files.Count == 0 ? null : files.ToArray();
                }

                default:
                {
                    nint type = Foundation.NewString(format.Name!);
                    nint data = Msg.Id(pasteboard, MacDesktop.Sel.DataForType, type);
                    ObjC.Release(type);
                    if (data == 0)
                        return null;
                    int length = (int)Msg.UInt(data, Foundation.Sel.Length);
                    byte* bytes = (byte*)Msg.Id(data, MacDesktop.Sel.Bytes);
                    return length == 0 || bytes == null ? [] : new ReadOnlySpan<byte>(bytes, length).ToArray();
                }
            }
        }
    }

    /// <summary>The files a drop's source promised, while it writes them. Main thread, but for <see cref="OnFile"/>.</summary>
    internal sealed unsafe class FilePromises
    {
        private readonly TaskCompletionSource<object?> _completion = new();
        private readonly List<StorageItem> _items = [];
        private nint _receivers;
        private nint _queue;
        private int _left;

        private FilePromises()
        {
        }

        /// <summary>An array with the receiver's class, autoreleased.</summary>
        public static nint Classes =>
            Msg.Id(ObjC.Class("NSArray"u8), MacDesktop.DragSel.ArrayWithObject, ObjC.Class("NSFilePromiseReceiver"u8));

        /// <summary>Has the source write what it promised to an array of receivers; the files, or null when it wrote none.</summary>
        public static Task<object?> Receive(nint receivers)
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            nuint count = receivers == 0 ? 0 : Msg.UInt(receivers, MacDesktop.Sel.Count);
            if (count == 0)
                return Task.FromResult<object?>(null);

            var promises = new FilePromises
            {
                _receivers = ObjC.Retain(receivers),
                _queue = Msg.Id(Msg.Id(ObjC.Class("NSOperationQueue"u8), Foundation.Sel.Alloc), Foundation.Sel.Init),
            };
            nint folder = MacDesktop.FileUrl(DroppedFiles.NewFolder());
            nint options = Msg.Id(ObjC.Class("NSDictionary"u8), MacDesktop.DragSel.Dictionary);
            void* reader = Blocks.WithObjects(promises, &OnFile);
            for (nuint i = 0; i < count; i++)
            {
                nint receiver = Msg.Id(receivers, MacDesktop.Sel.ObjectAtIndex, i);
                Msg.Void(receiver, MacDesktop.DragSel.ReceivePromisedFiles, folder, options, promises._queue, (nint)reader);
                // Known from here on: an older source promises several files with one item.
                nint names = Msg.Id(receiver, MacDesktop.DragSel.FileNames);
                promises._left += Math.Max(1, names == 0 ? 0 : (int)Msg.UInt(names, MacDesktop.Sel.Count));
            }

            Blocks.Release(reader);
            return promises._completion.Task;
        }

        /// <summary>A promised file is written, or refused with an error. On a thread of the queue.</summary>
        private static void OnFile(object state, nint url, nint error)
        {
            string? path = error == 0 ? MacDesktop.PathOfUrl(url) : null;
            if (path is not null)
                DroppedFiles.Take(path);
            MainThreadQueue.Post(() => ((FilePromises)state).Add(path));
        }

        private void Add(string? path)
        {
            if (path is not null)
                _items.Add(StorageItem.FromPath(path));
            if (--_left != 0)
                return;
            ObjC.Release(_receivers);
            ObjC.Release(_queue);
            _receivers = _queue = 0;
            _completion.TrySetResult(_items.Count == 0 ? null : _items.ToArray());
        }
    }

    /// <summary>
    /// A drag this process started on macOS: the <c>FujuDragSource</c> object that is its <c>NSDraggingSource</c> and the
    /// data provider of its pasteboard items, and the core's source behind it.
    /// </summary>
    /// <remarks>
    /// The first pasteboard item promises every exportable format but files through the data provider, so text, URLs and
    /// custom formats are produced only when a target in another process asks; files are written when the drag starts,
    /// one item per file, as AppKit wants them. Every drag also carries <see cref="MacDesktop.TypeFujuDrag"/>, which
    /// Fuju views register for, so that a drag within the process reaches any Fuju drop target whatever its formats. The
    /// object lives until both the drag has ended and the pasteboard has finished with the provider.
    /// </remarks>
    internal sealed unsafe class MacDragSession
    {
        private GCHandle _self;
        private nint _native;
        private bool _ended;
        private bool _finished;
        private string[] _promisedTypes = [];
        private DataFormat[] _promisedFormats = [];

        public MacDragSession(IPlatformDragSource source)
        {
            Source = source;
            _self = GCHandle.Alloc(this);
            _native = Msg.Id(Msg.Id(MacDesktop.DragSourceClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
            MacDesktop.SetDragSourceOwner(_native, GCHandle.ToIntPtr(_self));
        }

        public IPlatformDragSource Source { get; }

        /// <summary>The <c>FujuDragSource</c> instance.</summary>
        public nint Native => _native;

        /// <summary>The pasteboard writers of the drag: autoreleased <c>NSPasteboardItem</c>s.</summary>
        public nint[] CreateItems()
        {
            nint first = NewItem();

            DataFormat[] offered = Source.Formats;
            var types = new string[offered.Length + 1];
            var formats = new DataFormat[offered.Length + 1];
            int count = 0;
            types[count++] = MacDesktop.TypeFujuDrag;
            foreach (DataFormat format in offered)
            {
                if (format.Kind == DataFormatKind.Files || !Source.IsExportable(format))
                    continue;
                string type = MacDesktop.TypeOf(format);
                if (Array.IndexOf(types, type, 0, count) >= 0)
                    continue;
                formats[count] = format;
                types[count++] = type;
            }

            _promisedTypes = types.AsSpan(0, count).ToArray();
            _promisedFormats = formats.AsSpan(0, count).ToArray();
            nint typeArray = MacDesktop.NewStringArray(_promisedTypes);
            Msg.Bool(first, MacDesktop.DragSel.SetDataProviderForTypes, _native, typeArray);
            ObjC.Release(typeArray);

            if (!Source.IsExportable(DataFormat.Files) || Source.Provide(DataFormat.Files) is not string[] { Length: > 0 } paths)
                return [first];

            var items = new nint[paths.Length];
            nint fileType = Foundation.NewString(MacDesktop.TypeFileUrl);
            for (int i = 0; i < paths.Length; i++)
            {
                nint item = i == 0 ? first : NewItem();
                items[i] = item;
                nint url = Msg.Id(MacDesktop.FileUrl(paths[i]), MacDesktop.Sel.AbsoluteString);
                Msg.Bool(item, MacDesktop.Sel.SetStringForType, url, fileType);
            }

            ObjC.Release(fileType);
            return items;
        }

        private static nint NewItem()
        {
            nint item = Msg.Id(Msg.Id(ObjC.Class("NSPasteboardItem"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
            return Msg.Id(item, AppKit.Sel.Autorelease);
        }

        /// <summary>A target asked for a promised type: the source provides it now.</summary>
        internal void Provide(nint item, nint type)
        {
            string? name = MacDesktop.String(type);
            if (name is null)
                return;
            if (name == MacDesktop.TypeFujuDrag)
            {
                Msg.Bool(item, MacDesktop.Sel.SetDataForType, Msg.Id(ObjC.Class("NSData"u8), MacDesktop.Sel.DataWithBytesLength, (void*)null, 0), type);
                return;
            }

            int index = Array.IndexOf(_promisedTypes, name);
            if (index < 0)
                return;
            DataFormat format = _promisedFormats[index];
            switch (Source.Provide(format))
            {
                case string text:
                {
                    nint value = Foundation.NewString(text);
                    Msg.Bool(item, MacDesktop.Sel.SetStringForType, value, type);
                    ObjC.Release(value);
                    break;
                }

                case byte[] bytes:
                    fixed (byte* p = bytes)
                        Msg.Bool(item, MacDesktop.Sel.SetDataForType, Msg.Id(ObjC.Class("NSData"u8), MacDesktop.Sel.DataWithBytesLength, p, (nuint)bytes.Length), type);
                    break;
            }
        }

        internal void OnEnded(nuint operation)
        {
            if (_ended)
                return;
            _ended = true;
            DragEffects effects = MacDesktop.ToEffects(operation);
            DragEffects effect = (effects & DragEffects.Move) != 0 ? DragEffects.Move : (effects & DragEffects.Copy) != 0 ? DragEffects.Copy : effects & DragEffects.Link;
            try
            {
                Source.Ended(effect);
            }
            finally
            {
                FreeIfDone();
            }
        }

        internal void OnPasteboardFinished()
        {
            _finished = true;
            FreeIfDone();
        }

        /// <summary>A drag that could not start: ends it as cancelled and frees everything.</summary>
        internal void Abandon()
        {
            _finished = true;
            OnEnded(MacDesktop.DragOperationNone);
        }

        private void FreeIfDone()
        {
            if (!_ended || !_finished || _native == 0)
                return;
            MacDesktop.SetDragSourceOwner(_native, 0);
            ObjC.Release(_native);
            _native = 0;
            _self.Free();
        }
    }
}
