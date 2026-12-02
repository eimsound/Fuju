using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>The common item dialogs (<c>IFileOpenDialog</c>, <c>IFileSaveDialog</c>), owned by the window.</summary>
internal sealed partial class Win32Window : IPlatformFileDialogs
{
    /// <inheritdoc />
    /// <remarks>
    /// The dialog is created and shown from a posted action, because <c>IModalWindow::Show</c> runs a modal loop until
    /// the dialog closes: the call returns at once, and the loop, which pumps messages, keeps frames and posted work
    /// going. The owner is disabled while the dialog is up. Cancelling the token posts <c>IFileDialog::Close</c>, which
    /// ends the loop as a cancel would. Paths come from <c>SIGDN_FILESYSPATH</c>, and <c>FOS_FORCEFILESYSTEM</c> keeps
    /// the user to items that have one.
    /// </remarks>
    public Task<FileItem[]?> ShowFileDialogAsync(FileDialogKind kind, bool allowsMultiple, FileDialogOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<FileItem[]?>(cancellationToken);
        var dialog = new Win32FileDialog(_platform, this, kind, allowsMultiple, options, cancellationToken);
        _platform.Post(dialog.Run);
        return dialog.Task;
    }
}

/// <summary>One file dialog: its settings, copied when it was asked for, the COM object while it is up, and the result.</summary>
internal sealed unsafe class Win32FileDialog
{
    private readonly WindowsPlatform _platform;
    private readonly Win32Window? _owner;
    private readonly FileDialogKind _kind;
    private readonly bool _multiple;
    private readonly string? _title;
    private readonly FileFilter[] _filters;
    private readonly string? _folder;
    private readonly string? _name;
    private readonly bool _confirmOverwrite;
    private readonly CancellationToken _token;
    private readonly TaskCompletionSource<FileItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private void* _dialog;

    /// <summary>A dialog owned by a window; without one (tests in session 0) it has no owner.</summary>
    public Win32FileDialog(WindowsPlatform platform, Win32Window? owner, FileDialogKind kind, bool multiple, FileDialogOptions options, CancellationToken token)
    {
        _platform = platform;
        _owner = owner;
        _kind = kind;
        _multiple = multiple && kind != FileDialogKind.Save;
        _title = options.Title;
        _filters = kind == FileDialogKind.Folder ? [] : (FileFilter[])options.Filters.Clone();
        _folder = options.Folder;
        _name = options.DefaultName;
        _confirmOverwrite = options.ConfirmOverwrite;
        _token = token;
    }

    public Task<FileItem[]?> Task => _result.Task;

    /// <summary>Creates, configures and shows the dialog, then completes the task. Runs from the message loop.</summary>
    public void Run()
    {
        nint owner = _owner?.NativeWindow ?? 0;
        if (_token.IsCancellationRequested || (_owner is not null && owner == 0))
        {
            _result.TrySetCanceled(_token.IsCancellationRequested ? _token : new CancellationToken(canceled: true));
            return;
        }

        CancellationTokenRegistration registration = default;
        try
        {
            OleThread.EnsureInitialized();
            _dialog = Create(_kind);
            Configure(_dialog);
            // The token may be cancelled on any thread; the dialog is closed on the UI thread.
            registration = _token.Register(static state =>
            {
                var self = (Win32FileDialog)state!;
                self._platform.Post(self.Close);
            }, this);
            int hr = ((delegate* unmanaged[Stdcall]<void*, nint, int>)Com.Slot(_dialog, OleSlots.IModalWindow_Show))(_dialog, owner);
            registration.Dispose();
            if (_token.IsCancellationRequested)
                _result.TrySetCanceled(_token);
            else if (hr == Ole.HResultCancelled)
                _result.TrySetResult(null);
            else
            {
                Com.Check(hr, "IModalWindow::Show");
                _result.TrySetResult(Results(_dialog));
            }
        }
        catch (Exception e)
        {
            registration.Dispose();
            _result.TrySetException(e);
        }
        finally
        {
            void* dialog = _dialog;
            _dialog = null;
            Com.Release(dialog);
        }
    }

    /// <summary>Whether the dialog is up: created and not yet closed, for tests.</summary>
    internal bool IsShowing => _dialog != null;

    /// <summary>Closes the dialog as a cancel would, if it is still up.</summary>
    /// <summary>
    /// Closes the dialog as a cancel would, if it is still up. <c>IFileDialog::Close</c> alone does not end
    /// <c>Show</c>'s loop when it is called from outside the dialog's own callbacks, so the
    /// dialog's window, found through <c>IOleWindow</c>, is also sent <c>WM_CLOSE</c>, which the dialog treats as Cancel.
    /// </summary>
    internal void Close()
    {
        if (_dialog == null)
            return;
        ((delegate* unmanaged[Stdcall]<void*, int, int>)Com.Slot(_dialog, OleSlots.IFileDialog_Close))(_dialog, Ole.HResultCancelled);
        void* oleWindow = Com.Query(_dialog, OleIids.IOleWindow);
        if (oleWindow == null)
            return;
        nint window = 0;
        int hr = ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(oleWindow, OleSlots.IOleWindow_GetWindow))(oleWindow, &window);
        Com.Release(oleWindow);
        if (hr >= 0 && window != 0)
            User32.PostMessageW(window, User32.WM_CLOSE, 0, 0);
    }

    /// <summary>Creates the open dialog (also for folders) or the save dialog.</summary>
    internal static void* Create(FileDialogKind kind)
    {
        Guid clsid = kind == FileDialogKind.Save ? OleIids.FileSaveDialog : OleIids.FileOpenDialog;
        Guid iid = kind == FileDialogKind.Save ? OleIids.IFileSaveDialog : OleIids.IFileOpenDialog;
        void* dialog = null;
        Com.Check(Ole.CoCreateInstance(&clsid, null, Ole.CLSCTX_INPROC_SERVER, &iid, &dialog), "CoCreateInstance(FileDialog)");
        return dialog;
    }

    /// <summary>Applies the options, filters, title, folder and name. Separate from <see cref="Run"/> for tests, which read them back.</summary>
    internal void Configure(void* dialog)
    {
        uint options;
        Com.Check(((delegate* unmanaged[Stdcall]<void*, uint*, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetOptions))(dialog, &options), "IFileDialog::GetOptions");
        options |= Ole.FOS_FORCEFILESYSTEM | Ole.FOS_NOCHANGEDIR | Ole.FOS_PATHMUSTEXIST;
        switch (_kind)
        {
            case FileDialogKind.Open:
                options |= Ole.FOS_FILEMUSTEXIST;
                break;
            case FileDialogKind.Folder:
                options |= Ole.FOS_PICKFOLDERS;
                break;
            case FileDialogKind.Save:
                options = _confirmOverwrite ? options | Ole.FOS_OVERWRITEPROMPT : options & ~Ole.FOS_OVERWRITEPROMPT;
                break;
        }

        if (_multiple)
            options |= Ole.FOS_ALLOWMULTISELECT;
        Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, int>)Com.Slot(dialog, OleSlots.IFileDialog_SetOptions))(dialog, options), "IFileDialog::SetOptions");

        if (_title is { Length: > 0 } title)
            CallWithString(dialog, OleSlots.IFileDialog_SetTitle, title, "IFileDialog::SetTitle");
        if (_filters.Length > 0)
            SetFilters(dialog);
        if (_kind == FileDialogKind.Save && DefaultExtension() is { } extension)
            CallWithString(dialog, OleSlots.IFileDialog_SetDefaultExtension, extension, "IFileDialog::SetDefaultExtension");
        if (_folder is { Length: > 0 } folder)
            SetFolder(dialog, folder);
        if (_name is { Length: > 0 } name)
            CallWithString(dialog, OleSlots.IFileDialog_SetFileName, name, "IFileDialog::SetFileName");
    }

    /// <summary>The first filter's first extension, which a save dialog appends to a name typed without one.</summary>
    private string? DefaultExtension()
    {
        foreach (FileFilter filter in _filters)
        {
            foreach (string extension in filter.Extensions ?? [])
            {
                string trimmed = extension.TrimStart('.');
                return trimmed.Length == 0 || trimmed == "*" ? null : trimmed;
            }
        }

        return null;
    }

    private void SetFilters(void* dialog)
    {
        int count = _filters.Length;
        var specs = new COMDLG_FILTERSPEC[count];
        var pins = new GCHandle[count * 2];
        try
        {
            for (int i = 0; i < count; i++)
            {
                FileFilter filter = _filters[i];
                string spec = Pattern(filter.Extensions);
                string name = filter.Name ?? spec;
                pins[2 * i] = GCHandle.Alloc(name, GCHandleType.Pinned);
                pins[2 * i + 1] = GCHandle.Alloc(spec, GCHandleType.Pinned);
                specs[i] = new COMDLG_FILTERSPEC { Name = (char*)pins[2 * i].AddrOfPinnedObject(), Spec = (char*)pins[2 * i + 1].AddrOfPinnedObject() };
            }

            fixed (COMDLG_FILTERSPEC* p = specs)
            {
                Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, COMDLG_FILTERSPEC*, int>)Com.Slot(dialog, OleSlots.IFileDialog_SetFileTypes))(dialog, (uint)count, p),
                    "IFileDialog::SetFileTypes");
            }

            Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, int>)Com.Slot(dialog, OleSlots.IFileDialog_SetFileTypeIndex))(dialog, 1), "IFileDialog::SetFileTypeIndex");
        }
        finally
        {
            foreach (GCHandle pin in pins)
            {
                if (pin.IsAllocated)
                    pin.Free();
            }
        }
    }

    /// <summary>The dialog's pattern for some extensions: <c>*.png;*.jpg</c>, or <c>*.*</c> for every file.</summary>
    internal static string Pattern(string[]? extensions)
    {
        if (extensions is null || extensions.Length == 0)
            return "*.*";
        string pattern = "";
        foreach (string extension in extensions)
        {
            string trimmed = extension.TrimStart('.');
            string part = trimmed.Length == 0 || trimmed == "*" ? "*.*" : "*." + trimmed;
            pattern = pattern.Length == 0 ? part : pattern + ";" + part;
        }

        return pattern;
    }

    private static void SetFolder(void* dialog, string folder)
    {
        Guid iid = OleIids.IShellItem;
        void* item = null;
        int hr;
        fixed (char* path = folder)
            hr = Ole.SHCreateItemFromParsingName(path, null, &iid, &item);
        if (hr < 0 || item == null)
            return; // A folder that does not exist: the dialog starts where it would have.
        try
        {
            ((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(dialog, OleSlots.IFileDialog_SetFolder))(dialog, item);
        }
        finally
        {
            Com.Release(item);
        }
    }

    private static void CallWithString(void* dialog, int slot, string value, string what)
    {
        fixed (char* text = value)
            Com.Check(((delegate* unmanaged[Stdcall]<void*, char*, int>)Com.Slot(dialog, slot))(dialog, text), what);
    }

    /// <summary>What the user chose: every item of an open dialog's selection, or the one result.</summary>
    private FileItem[]? Results(void* dialog)
    {
        if (_kind != FileDialogKind.Save && _multiple)
        {
            void* array = null;
            Com.Check(((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(dialog, OleSlots.IFileOpenDialog_GetResults))(dialog, &array), "IFileOpenDialog::GetResults");
            try
            {
                uint count;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, uint*, int>)Com.Slot(array, OleSlots.IShellItemArray_GetCount))(array, &count), "IShellItemArray::GetCount");
                var items = new List<FileItem>((int)count);
                for (uint i = 0; i < count; i++)
                {
                    void* item = null;
                    if (((delegate* unmanaged[Stdcall]<void*, uint, void**, int>)Com.Slot(array, OleSlots.IShellItemArray_GetItemAt))(array, i, &item) < 0 || item == null)
                        continue;
                    try
                    {
                        if (PathOf(item) is { } path)
                            items.Add(new FileItem(path));
                    }
                    finally
                    {
                        Com.Release(item);
                    }
                }

                return items.Count == 0 ? null : [.. items];
            }
            finally
            {
                Com.Release(array);
            }
        }

        void* result = null;
        Com.Check(((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetResult))(dialog, &result), "IFileDialog::GetResult");
        try
        {
            return PathOf(result) is { } single ? [new FileItem(single)] : null;
        }
        finally
        {
            Com.Release(result);
        }
    }

    /// <summary>An item's file system path, or null if it has none.</summary>
    internal static string? PathOf(void* item)
    {
        char* name = null;
        int hr = ((delegate* unmanaged[Stdcall]<void*, int, char**, int>)Com.Slot(item, OleSlots.IShellItem_GetDisplayName))(item, Ole.SIGDN_FILESYSPATH, &name);
        if (hr < 0 || name == null)
            return null;
        try
        {
            return new string(name);
        }
        finally
        {
            Ole.CoTaskMemFree(name);
        }
    }
}
