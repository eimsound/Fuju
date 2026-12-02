using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary><c>NSOpenPanel</c> and <c>NSSavePanel</c> as sheets of the window.</summary>
internal sealed partial class MacWindow : IPlatformFileDialogs
{
    /// <inheritdoc />
    /// <remarks>
    /// The panel is a sheet on the window (<c>beginSheetModalForWindow:completionHandler:</c>): the call returns at once,
    /// the window's frames and the run loop go on, and the completion handler, a block, completes the task. Cancelling
    /// the token sends the panel <c>cancel:</c>, which ends the sheet as the Cancel button does. The title is shown as the
    /// panel's message (a sheet has no title bar). Filters become the panel's allowed content types, the union of every
    /// filter's extensions: an open panel shows the files any filter allows; a save panel appends the first allowed
    /// type's extension. A save panel always asks before replacing a file: AppKit has no setting to turn that off.
    /// </remarks>
    public Task<FileItem[]?> ShowFileDialogAsync(FileDialogKind kind, bool allowsMultiple, FileDialogOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<FileItem[]?>(cancellationToken);
        if (_closed || _window == 0)
            return Task.FromCanceled<FileItem[]?>(new CancellationToken(canceled: true));
        var panel = new MacFilePanel(kind, allowsMultiple, options, cancellationToken);
        panel.Begin(_window);
        return panel.Task;
    }
}

/// <summary>One open or save panel shown as a sheet, from creation to its completion handler.</summary>
internal sealed unsafe class MacFilePanel
{
    private readonly FileDialogKind _kind;
    private readonly bool _multiple;
    private readonly FileDialogOptions _options;
    private readonly CancellationToken _token;
    private readonly TaskCompletionSource<FileItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenRegistration _registration;
    private nint _panel;

    public MacFilePanel(FileDialogKind kind, bool multiple, FileDialogOptions options, CancellationToken token)
    {
        _kind = kind;
        _multiple = multiple && kind != FileDialogKind.Save;
        _options = options;
        _token = token;
    }

    public Task<FileItem[]?> Task => _result.Task;

    /// <summary>The panel while it is up, for tests.</summary>
    internal nint Panel => _panel;

    /// <summary>Creates and configures the panel and begins it as a sheet of <paramref name="window"/>.</summary>
    public void Begin(nint window)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        _panel = ObjC.Retain(Create());
        Configure(_panel);
        void* block = Blocks.WithInteger(this, &Completed);
        try
        {
            Msg.Void(_panel, MacDesktop.PanelSel.BeginSheetModalForWindowCompletionHandler, window, (nint)block);
        }
        finally
        {
            Blocks.Release(block);
        }

        // The token may be cancelled on any thread; the panel is cancelled on the main thread.
        _registration = _token.Register(static state => MainThreadQueue.Post(((MacFilePanel)state!).Cancel), this);
    }

    /// <summary>An open panel (also for folders) or a save panel, autoreleased.</summary>
    internal nint Create()
    {
        AppKit.EnsureLoaded();
        return _kind == FileDialogKind.Save
            ? Msg.Id(ObjC.Class("NSSavePanel"u8), MacDesktop.PanelSel.SavePanel)
            : Msg.Id(ObjC.Class("NSOpenPanel"u8), MacDesktop.PanelSel.OpenPanel);
    }

    /// <summary>Applies the options; separate from <see cref="Begin"/> for tests, which read them back.</summary>
    internal void Configure(nint panel)
    {
        if (_kind != FileDialogKind.Save)
        {
            Msg.Void(panel, MacDesktop.PanelSel.SetCanChooseFiles, _kind == FileDialogKind.Open ? (byte)1 : (byte)0);
            Msg.Void(panel, MacDesktop.PanelSel.SetCanChooseDirectories, _kind == FileDialogKind.Folder ? (byte)1 : (byte)0);
            Msg.Void(panel, MacDesktop.PanelSel.SetAllowsMultipleSelection, _multiple ? (byte)1 : (byte)0);
        }

        Msg.Void(panel, MacDesktop.PanelSel.SetCanCreateDirectories, _kind == FileDialogKind.Open ? (byte)0 : (byte)1);
        if (_options.Title is { Length: > 0 } title)
            SetString(panel, MacDesktop.PanelSel.SetMessage, title);
        if (_options.Folder is { Length: > 0 } folder)
            Msg.Void(panel, MacDesktop.PanelSel.SetDirectoryURL, MacDesktop.FileUrl(folder));
        if (_options.DefaultName is { Length: > 0 } name && _kind == FileDialogKind.Save)
            SetString(panel, MacDesktop.PanelSel.SetNameFieldStringValue, name);
        nint types = _kind == FileDialogKind.Folder ? 0 : ContentTypes();
        if (types != 0)
        {
            Msg.Void(panel, MacDesktop.PanelSel.SetAllowedContentTypes, types);
            ObjC.Release(types);
        }
    }

    /// <summary>The content types of every filter's extensions, or null when any filter allows every file.</summary>
    private nint ContentTypes()
    {
        FileFilter[] filters = _options.Filters;
        if (filters.Length == 0)
            return 0;
        nint array = Msg.Id(Msg.Id(ObjC.Class("NSMutableArray"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        foreach (FileFilter filter in filters)
        {
            foreach (string extension in filter.Extensions ?? [])
            {
                string trimmed = extension.TrimStart('.');
                if (trimmed.Length == 0 || trimmed == "*")
                {
                    ObjC.Release(array);
                    return 0;
                }

                nint type = MacDesktop.ContentType(trimmed);
                if (type != 0)
                    Msg.Void(array, MacDesktop.Sel.AddObject, type);
            }
        }

        if (Msg.UInt(array, MacDesktop.Sel.Count) == 0)
        {
            ObjC.Release(array);
            return 0;
        }

        return array;
    }

    private static void SetString(nint panel, nint selector, string value)
    {
        nint text = Foundation.NewString(value);
        Msg.Void(panel, selector, text);
        ObjC.Release(text);
    }

    /// <summary>Ends the sheet as Cancel does, if it is still up.</summary>
    internal void Cancel()
    {
        if (_panel != 0)
            Msg.Void(_panel, MacDesktop.PanelSel.Cancel, 0);
    }

    private static void Completed(object state, nint response) => ((MacFilePanel)state).Finish(response);

    private void Finish(nint response)
    {
        nint panel = _panel;
        _panel = 0;
        _registration.Dispose();
        try
        {
            if (_token.IsCancellationRequested)
                _result.TrySetCanceled(_token);
            else if (response != MacDesktop.ModalResponseOK)
                _result.TrySetResult(null);
            else
                _result.TrySetResult(Results(panel));
        }
        catch (Exception e)
        {
            _result.TrySetException(e);
        }
        finally
        {
            ObjC.Release(panel);
        }
    }

    private FileItem[]? Results(nint panel)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        if (_kind == FileDialogKind.Save)
            return MacDesktop.PathOfUrl(Msg.Id(panel, MacDesktop.PanelSel.URL)) is { } path ? [new FileItem(path)] : null;
        nint urls = Msg.Id(panel, MacDesktop.PanelSel.URLs);
        nuint count = urls == 0 ? 0 : Msg.UInt(urls, MacDesktop.Sel.Count);
        var items = new List<FileItem>((int)count);
        for (nuint i = 0; i < count; i++)
        {
            if (MacDesktop.PathOfUrl(Msg.Id(urls, MacDesktop.Sel.ObjectAtIndex, i)) is { Length: > 0 } path)
                items.Add(new FileItem(path));
        }

        return items.Count == 0 ? null : [.. items];
    }
}

/// <summary>Core Graphics images from premultiplied RGBA pixels, for drag images.</summary>
internal static unsafe partial class MacImages
{
    private const uint ImageAlphaPremultipliedLast = 1;

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial nint CGColorSpaceCreateWithName(nint name);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGColorSpaceRelease(nint space);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial nint CGDataProviderCreateWithCFData(nint data);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGDataProviderRelease(nint provider);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial nint CGImageCreate(nuint width, nuint height, nuint bitsPerComponent, nuint bitsPerPixel, nuint bytesPerRow,
        nint space, uint bitmapInfo, nint provider, double* decode, byte shouldInterpolate, int intent);

    [LibraryImport(Libraries.CoreGraphics)]
    internal static partial void CGImageRelease(nint image);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFDataCreate(nint allocator, byte* bytes, nint length);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRelease(nint cf);

    /// <summary>An sRGB image of premultiplied RGBA pixels, copied; 0 on failure. The caller releases it.</summary>
    internal static nint CreateImage(byte[] rgba, int width, int height)
    {
        nint data;
        fixed (byte* p = rgba)
            data = CFDataCreate(0, p, width * height * 4);
        if (data == 0)
            return 0;
        nint provider = CGDataProviderCreateWithCFData(data);
        CFRelease(data);
        nint space = CGColorSpaceCreateWithName(LibSystem.PointerSymbol("kCGColorSpaceSRGB"u8));
        try
        {
            if (provider == 0 || space == 0)
                return 0;
            return CGImageCreate((nuint)width, (nuint)height, 8, 32, (nuint)(width * 4), space, ImageAlphaPremultipliedLast, provider, null, 0, 0);
        }
        finally
        {
            if (provider != 0)
                CGDataProviderRelease(provider);
            if (space != 0)
                CGColorSpaceRelease(space);
        }
    }
}
