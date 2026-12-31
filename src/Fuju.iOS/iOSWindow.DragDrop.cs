extern alias ios;

using MainThreadQueue = Fuju.Apple.Interop.MainThreadQueue;
using Fuju.Platform;
using ios::CoreGraphics;
using ios::Foundation;
using ios::ObjCRuntime;
using ios::UIKit;
using ios::UniformTypeIdentifiers;
using FujuPoint = Fuju.Point;

namespace Fuju.iOS;

/// <summary>
/// UIKit drag and drop for the window: a <c>UIDropInteraction</c> on the view when the core's first drop target mounts,
/// and a <c>UIDragInteraction</c> when its first drag source mounts. Nothing of it is set up before then.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> A drag's formats are read from its items' registered types: text and a URL where an item has them,
/// files where an item offers a file (one that can be opened in place, or content that is not text or a URL), and
/// every type an application declares as a custom format. Files offered in place are the originals, read and written
/// through security-scoped items; any other file is given only for the duration of the call that loads it, so it is
/// copied into the application's temporary folder and the item is read-only. A drag this application started is
/// recognised by its local context. iOS has no link, and offers a move only within the application.
/// </para>
/// <para>
/// <b>Dragging.</b> The system starts drags with its own gesture (a long press of a finger, or a press that moves with a
/// pointer), not past a distance: when it lifts, the core starts the pressed drag source's drag, and the drag carries one
/// item with text, the URL and the custom formats that can leave the application, registered lazily, then one item per
/// file. A drag with nothing that can leave is restricted to the application. On iPhone the interaction is off unless
/// enabled, so it is enabled.
/// </para>
/// </remarks>
internal sealed partial class iOSWindow : IPlatformDragDrop
{
    private IDropEvents? _dropEvents;
    private DropDelegate? _dropDelegate;
    private DragDelegate? _dragDelegate;

    /// <inheritdoc/>
    /// <remarks>UIKit has no setting; 4 points, as on macOS. It is used by what follows the pointer within the window, not by system drags, which the system's gesture starts.</remarks>
    public float DragThreshold => 4;

    /// <inheritdoc/>
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_dropEvents is not null || _closed)
            return;
        _dropEvents = events;
        _dropDelegate = new DropDelegate(this);
        _view.AddInteraction(new UIDropInteraction(_dropDelegate));
    }

    /// <inheritdoc/>
    public bool EnableDragGesture(Action<FujuPoint> start)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (_dragDelegate is not null || _closed)
            return _dragDelegate is not null;
        _dragDelegate = new DragDelegate(this, start);
        // Off by default on iPhone, where it would otherwise never lift.
        _view.AddInteraction(new UIDragInteraction(_dragDelegate) { Enabled = true });
        return true;
    }

    /// <inheritdoc/>
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_dragDelegate is null || _closed || !_dragDelegate.Begin(source, image))
            source.Ended(DragEffects.None); // Only the system's gesture can start a drag.
    }

    internal FujuPoint DropPosition(IUIDragDropSession session)
    {
        CGPoint point = session.LocationInView(_view);
        return new FujuPoint((float)point.X, (float)point.Y);
    }

    internal IDropEvents? DropEvents => _closed ? null : _dropEvents;

    internal UIView View => _view;

    internal bool IsClosed => _closed;

    internal static DragEffects ToEffects(IUIDragDropSession session) =>
        session.AllowsMoveOperation ? DragEffects.Copy | DragEffects.Move : DragEffects.Copy;

    internal static UIDropOperation ToOperation(DragEffects effect) =>
        (effect & DragEffects.Move) != 0 ? UIDropOperation.Move
        : (effect & DragEffects.Copy) != 0 ? UIDropOperation.Copy
        : UIDropOperation.Cancel;

    internal static DragEffects ToEffect(UIDropOperation operation) => operation switch
    {
        UIDropOperation.Copy => DragEffects.Copy,
        UIDropOperation.Move => DragEffects.Move,
        _ => DragEffects.None,
    };
}

/// <summary>The window's <c>UIDropInteractionDelegate</c>: a drag over the view, reported to the core.</summary>
internal sealed class DropDelegate(iOSWindow window) : UIDropInteractionDelegate
{
    private nint _inside; // The session over the view, by its native handle: each callback may wrap it anew.
    private DragEffects _effect;

    public override bool CanHandleSession(UIDropInteraction interaction, IUIDropSession session) => true;

    public override void SessionDidEnter(UIDropInteraction interaction, IUIDropSession session)
    {
        if (window.DropEvents is not { } events)
            return;
        _inside = session.Handle;
        var data = new iOSDragData(session);
        _effect = events.DragEnter(data, window.DropPosition(session), iOSWindow.ToEffects(session), KeyModifiers.None);
    }

    public override UIDropProposal SessionDidUpdate(UIDropInteraction interaction, IUIDropSession session)
    {
        if (window.DropEvents is { } events && _inside == session.Handle)
            _effect = events.DragOver(window.DropPosition(session), iOSWindow.ToEffects(session), KeyModifiers.None);
        else
            _effect = DragEffects.None;
        return new UIDropProposal(iOSWindow.ToOperation(_effect));
    }

    public override void SessionDidExit(UIDropInteraction interaction, IUIDropSession session) => Leave(session);

    public override void SessionDidEnd(UIDropInteraction interaction, IUIDropSession session) => Leave(session);

    public override void PerformDrop(UIDropInteraction interaction, IUIDropSession session)
    {
        if (_inside != session.Handle)
            return;
        _inside = 0;
        // The reads the drop handler starts load from the session's item providers, which UIKit allows from here on.
        window.DropEvents?.Drop(window.DropPosition(session), iOSWindow.ToEffects(session), KeyModifiers.None);
    }

    private void Leave(IUIDropSession session)
    {
        if (_inside != session.Handle)
            return;
        _inside = 0;
        window.DropEvents?.DragLeave();
    }
}

/// <summary>
/// The data of a drag over the window: its formats from the items' registered types, read after the drop from their
/// item providers.
/// </summary>
internal sealed class iOSDragData : IPlatformDragData
{
    private const string FileUrlType = "public.file-url";
    private UIDragItem[]? _items;

    public iOSDragData(IUIDropSession session)
    {
        _items = session.Items;
        LocalSource = (session.LocalDragSession?.LocalContext as DragMarker)?.Source;
        Formats = LocalSource?.Formats ?? ReadFormats(_items);
    }

    public DataFormat[] Formats { get; }

    public IPlatformDragSource? LocalSource { get; }

    public void Dispose() => _items = null;

    /// <summary>The formats of the items: files, a URL and text where an item has them, then every application type.</summary>
    private static DataFormat[] ReadFormats(UIDragItem[] items)
    {
        bool files = false, url = false, text = false;
        var custom = new List<string>();
        foreach (UIDragItem item in items)
        {
            NSItemProvider provider = item.ItemProvider;
            if (IsFile(provider))
            {
                files = true;
                continue;
            }

            foreach (string type in provider.RegisteredTypeIdentifiers ?? [])
            {
                if (Conforms(type, UTTypes.Url))
                    url = true;
                else if (Conforms(type, UTTypes.PlainText))
                    text = true;
                else if (IsApplicationType(type) && !custom.Contains(type))
                    custom.Add(type);
            }
        }

        var formats = new DataFormat[(files ? 1 : 0) + (url ? 1 : 0) + (text ? 1 : 0) + custom.Count];
        int n = 0;
        if (files)
            formats[n++] = DataFormat.Files;
        if (url)
            formats[n++] = DataFormat.Url;
        if (text)
            formats[n++] = DataFormat.Text;
        foreach (string type in custom)
            formats[n++] = DataFormat.Custom(type);
        return formats;
    }

    /// <summary>
    /// Whether an item is a file: one that can be opened in place (from Files), or one whose types include content that
    /// is neither text nor a URL (a photo, a PDF).
    /// </summary>
    internal static bool IsFile(NSItemProvider provider)
    {
        if (provider.RegisteredContentTypesForOpenInPlace is { Length: > 0 })
            return true;
        foreach (string type in provider.RegisteredTypeIdentifiers ?? [])
        {
            if (FileType(type))
                return true;
        }

        return false;
    }

    /// <summary>A declared type of content that is neither text nor a URL, or a file URL.</summary>
    private static bool FileType(string type)
    {
        if (type == FileUrlType)
            return true;
        if (UTType.CreateFromIdentifier(type) is not { Dynamic: false } content)
            return false;
        return (content.ConformsTo(UTTypes.Data) || content.ConformsTo(UTTypes.Directory)) &&
            !content.ConformsTo(UTTypes.Text) && !content.ConformsTo(UTTypes.Url) && !IsApplicationType(type);
    }

    private static bool Conforms(string type, UTType to) =>
        type != FileUrlType && UTType.CreateFromIdentifier(type) is { } content && content.ConformsTo(to);

    /// <summary>
    /// Whether a type is an application's own: dotted, without spaces, outside the system's domains, and declared by no
    /// one but its application.
    /// </summary>
    internal static bool IsApplicationType(string type) =>
        type.Contains('.') && !type.Contains(' ') &&
        !type.StartsWith("public.", StringComparison.Ordinal) && !type.StartsWith("com.apple.", StringComparison.Ordinal) &&
        !type.StartsWith("dyn.", StringComparison.Ordinal);

    public ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<object?>(cancellationToken);
        UIDragItem[] items = _items ?? throw new ObjectDisposedException(nameof(iOSDragData));
        return format.Kind switch
        {
            DataFormatKind.Text => new ValueTask<object?>(LoadString(items, UTTypes.PlainText, "NSString")),
            DataFormatKind.Url => new ValueTask<object?>(LoadString(items, UTTypes.Url, "NSURL")),
            DataFormatKind.Files => new ValueTask<object?>(DroppedFiles(items)),
            _ => new ValueTask<object?>(LoadBytes(items, format.Name!)),
        };
    }

    /// <summary>Text or a URL, from the first item that has it, as a string; null when none has.</summary>
    private static Task<object?> LoadString(UIDragItem[] items, UTType type, string objectClass)
    {
        foreach (UIDragItem item in items)
        {
            NSItemProvider provider = item.ItemProvider;
            if (IsFile(provider) || !HasType(provider, type))
                continue;
            var result = new TaskCompletionSource<object?>();
            provider.LoadObject(new Class(objectClass), (value, error) =>
            {
                string? text = value switch
                {
                    NSUrl url => url.AbsoluteString,
                    NSString s => s.ToString(),
                    _ => null,
                };
                MainThreadQueue.Post(() => result.TrySetResult(text));
            });
            return result.Task;
        }

        return Task.FromResult<object?>(null);
    }

    private static bool HasType(NSItemProvider provider, UTType type)
    {
        foreach (string registered in provider.RegisteredTypeIdentifiers ?? [])
        {
            if (Conforms(registered, type))
                return true;
        }

        return false;
    }

    /// <summary>A custom format's bytes, from the first item that has it.</summary>
    private static Task<object?> LoadBytes(UIDragItem[] items, string type)
    {
        foreach (UIDragItem item in items)
        {
            NSItemProvider provider = item.ItemProvider;
            if (!provider.HasItemConformingTo(type))
                continue;
            var result = new TaskCompletionSource<object?>();
            provider.LoadDataRepresentation(type, (data, error) =>
            {
                byte[]? bytes = data?.ToArray();
                MainThreadQueue.Post(() => result.TrySetResult(bytes));
            });
            return result.Task;
        }

        return Task.FromResult<object?>(null);
    }

    private static async Task<object?> DroppedFiles(UIDragItem[] items) =>
        await LoadFiles(Array.FindAll(Array.ConvertAll(items, item => item.ItemProvider), IsFile)).ConfigureAwait(true);

    /// <summary>
    /// The files of item providers that are files, each as a <see cref="StorageItem"/>: the original where it is offered in
    /// place, else a read-only copy; null when none could be loaded.
    /// </summary>
    internal static async Task<StorageItem[]?> LoadFiles(NSItemProvider[] providers)
    {
        var loads = new List<Task<StorageItem?>>(providers.Length);
        foreach (NSItemProvider provider in providers)
            loads.Add(LoadFile(provider));

        var files = new List<StorageItem>(loads.Count);
        foreach (Task<StorageItem?> load in loads)
        {
            if (await load.ConfigureAwait(true) is { } file)
                files.Add(file);
        }

        return files.Count == 0 ? null : files.ToArray();
    }

    private static Task<StorageItem?> LoadFile(NSItemProvider provider)
    {
        var result = new TaskCompletionSource<StorageItem?>();
        void Complete(StorageItem? item) => MainThreadQueue.Post(() => result.TrySetResult(item));
        if (provider.RegisteredContentTypesForOpenInPlace is [var inPlace, ..])
        {
            provider.LoadInPlaceFileRepresentation(inPlace.Identifier, (url, isInPlace, error) =>
                Complete(url is null ? null : isInPlace ? iOSStorage.ItemFor(url, url) : Copy(url)));
        }
        else if (FirstFileType(provider) is { } type)
        {
            provider.LoadFileRepresentation(type, (url, error) => Complete(url is null ? null : Copy(url)));
        }
        else
        {
            Complete(null);
        }

        return result.Task;
    }

    private static string? FirstFileType(NSItemProvider provider)
    {
        foreach (string type in provider.RegisteredTypeIdentifiers ?? [])
        {
            if (FileType(type))
                return type;
        }

        return null;
    }

    /// <summary>
    /// Copies a file the system gives only for the duration of the call into the temporary folder, read-only; null if it
    /// cannot be copied.
    /// </summary>
    internal static StorageItem? Copy(NSUrl url)
    {
        if (url.Path is not { Length: > 0 } source)
            return null;
        try
        {
            string folder = Path.Join(Path.GetTempPath(), "Drops", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string target = Path.Join(folder, iOSStorage.NameOf(url));
            if (Directory.Exists(source))
            {
                CopyFolder(source, target);
                return FolderItem.FromPath(target);
            }

            File.Copy(source, target);
            File.SetAttributes(target, FileAttributes.ReadOnly);
            return FileItem.FromPath(target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Join(target, Path.GetFileName(file)));
        foreach (string folder in Directory.EnumerateDirectories(source))
            CopyFolder(folder, Path.Join(target, Path.GetFileName(folder)));
    }
}

/// <summary>The local context of a drag this application started, by which a drop recognises it.</summary>
internal sealed class DragMarker(IPlatformDragSource source) : NSObject
{
    public IPlatformDragSource Source { get; } = source;
}

/// <summary>
/// The window's <c>UIDragInteractionDelegate</c>: when the system lifts, asks the core for the pressed drag source's
/// drag, and reports its end.
/// </summary>
internal sealed class DragDelegate(iOSWindow window, Action<FujuPoint> start) : UIDragInteractionDelegate
{
    private IPlatformDragSource? _pending;
    private DragImage _image;
    private bool _asking;
    private IPlatformDragSource? _source;
    private CGPoint _liftedAt;

    /// <summary>The core started a drag; true while the delegate is asking for one, the only time a drag can start.</summary>
    public bool Begin(IPlatformDragSource source, in DragImage image)
    {
        if (!_asking)
            return false;
        _pending = source;
        _image = image;
        return true;
    }

    public override UIDragItem[] GetItemsForBeginningSession(UIDragInteraction interaction, IUIDragSession session)
    {
        if (window.IsClosed || _source is not null)
            return [];
        _liftedAt = session.LocationInView(window.View);
        _pending = null;
        _asking = true;
        try
        {
            start(new FujuPoint((float)_liftedAt.X, (float)_liftedAt.Y));
        }
        finally
        {
            _asking = false;
        }

        if (_pending is not { } source)
            return [];
        _pending = null;
        _source = source;
        session.LocalContext = new DragMarker(source);
        return Items(source);
    }

    /// <summary>One item with text, the URL and the custom formats that can leave, provided lazily; one item per file.</summary>
    private static UIDragItem[] Items(IPlatformDragSource source)
    {
        var provider = new NSItemProvider();
        var items = new List<UIDragItem> { new(provider) };
        foreach (DataFormat format in source.Formats)
        {
            switch (format.Kind)
            {
                case DataFormatKind.Text:
                    provider.RegisterObject(new Class("NSString"), NSItemProviderRepresentationVisibility.All, completion =>
                    {
                        // Called on the main thread, where the source's providers run.
                        completion((source.Provide(format) is string text ? new NSString(text) : null)!, null!);
                        return null!;
                    });
                    break;
                case DataFormatKind.Url:
                    provider.RegisterObject(new Class("NSURL"), NSItemProviderRepresentationVisibility.All, completion =>
                    {
                        completion((source.Provide(format) is string url ? NSUrl.FromString(url) : null)!, null!);
                        return null!;
                    });
                    break;
                case DataFormatKind.Files:
                    if (source.Provide(format) is string[] paths)
                    {
                        foreach (string path in paths)
                        {
                            if (File.Exists(path) || Directory.Exists(path))
                                items.Add(new UIDragItem(new NSItemProvider(NSUrl.CreateFileUrl(path))));
                        }
                    }

                    break;
                case DataFormatKind.Custom when source.IsExportable(format):
                    provider.RegisterDataRepresentation(format.Name!, NSItemProviderRepresentationVisibility.All, completion =>
                    {
                        completion((source.Provide(format) is byte[] bytes ? NSData.FromArray(bytes) : null)!, null!);
                        return null!;
                    });
                    break;
            }
        }

        return [.. items];
    }

    public override UITargetedDragPreview? GetPreviewForLiftingItem(UIDragInteraction interaction, UIDragItem item, IUIDragSession session)
    {
        UIView picture = Picture(_image);
        // The picture's centre, placed so that the point pressed stays under the finger.
        var centre = new CGPoint(
            _liftedAt.X - _image.Hotspot.X + picture.Bounds.Width / 2,
            _liftedAt.Y - _image.Hotspot.Y + picture.Bounds.Height / 2);
        var parameters = new UIDragPreviewParameters { BackgroundColor = UIColor.Clear };
        return new UITargetedDragPreview(picture, parameters, new UIDragPreviewTarget(window.View, _image.IsEmpty ? _liftedAt : centre));
    }

    /// <summary>The rendered node as an image view sized in points; an empty view of one point for no image.</summary>
    private static UIView Picture(in DragImage image)
    {
        if (image.IsEmpty)
            return new UIView(new CGRect(0, 0, 1, 1)) { BackgroundColor = UIColor.Clear };
        using var space = CGColorSpace.CreateSrgb();
        using var provider = new CGDataProvider(image.Pixels);
        using var cgImage = new CGImage(image.Size.Width, image.Size.Height, 8, 32, image.Size.Width * 4, space,
            CGImageAlphaInfo.PremultipliedLast, provider, null, false, CGColorRenderingIntent.Default);
        var picture = UIImage.FromImage(cgImage, image.Scale, UIImageOrientation.Up);
        return new UIImageView(picture)
        {
            Frame = new CGRect(0, 0, image.Size.Width / image.Scale, image.Size.Height / image.Scale),
        };
    }

    public override bool SessionAllowsMoveOperation(UIDragInteraction interaction, IUIDragSession session) =>
        _source is { } source && (source.AllowedEffects & DragEffects.Move) != 0;

    public override bool SessionIsRestrictedToDraggingApplication(UIDragInteraction interaction, IUIDragSession session)
    {
        if (_source is not { } source)
            return true;
        foreach (DataFormat format in source.Formats)
        {
            if (format.Kind != DataFormatKind.Custom || source.IsExportable(format))
                return false;
        }

        return true;
    }

    public override void SessionDidEnd(UIDragInteraction interaction, IUIDragSession session, UIDropOperation operation)
    {
        IPlatformDragSource? source = _source;
        _source = null;
        _image = default;
        source?.Ended(iOSWindow.ToEffect(operation));
    }
}
