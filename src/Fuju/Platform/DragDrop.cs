namespace Fuju.Platform;

/// <summary>What dropping does with the dragged data, as the source allows it and the target chooses it.</summary>
/// <remarks>
/// A source allows a combination; a target chooses one. <see cref="Move"/> asks the source to remove the original once
/// the drop has succeeded, which the source does when its drag ends with that effect.
/// </remarks>
[Flags]
public enum DragEffects : byte
{
    /// <summary>Nothing: the target refuses the drop, or the drag was cancelled.</summary>
    None = 0,

    /// <summary>The target makes a copy.</summary>
    Copy = 1,

    /// <summary>The target takes the data and the source removes the original.</summary>
    Move = 2,

    /// <summary>The target makes a link, shortcut or alias to the original.</summary>
    Link = 4,
}

/// <summary>Which kind of data a <see cref="DataFormat"/> names.</summary>
public enum DataFormatKind : byte
{
    /// <summary>Plain text, read as a <see cref="string"/>.</summary>
    Text,

    /// <summary>A URL, read as a <see cref="string"/>.</summary>
    Url,

    /// <summary>Files and folders, read as <see cref="StorageItem"/>s (<see cref="FileItem"/> and <see cref="FolderItem"/>).</summary>
    Files,

    /// <summary>A format the application defines, named by <see cref="DataFormat.Name"/>.</summary>
    Custom,
}

/// <summary>A kind of data that a drag can carry: text, a URL, files, or a format the application defines.</summary>
/// <remarks>
/// <para>
/// A custom format is named by a reverse-DNS identifier (<c>com.example.card</c>), which a platform passes to the
/// system as the name of the format: the pasteboard type on macOS, a registered clipboard format on Windows. Within
/// one process a custom format carries the application's own object, never serialised; to other processes it
/// carries the bytes the drag source's serialiser produced, if it has one (see <see cref="Fuju.Input.DragContent"/>).
/// </para>
/// <para>Formats compare by kind and, for custom formats, by name (ordinal).</para>
/// </remarks>
public readonly struct DataFormat : IEquatable<DataFormat>
{
    private DataFormat(DataFormatKind kind, string? name)
    {
        Kind = kind;
        Name = name;
    }

    /// <summary>Plain text.</summary>
    public static DataFormat Text => new(DataFormatKind.Text, null);

    /// <summary>A URL.</summary>
    public static DataFormat Url => new(DataFormatKind.Url, null);

    /// <summary>Files and folders.</summary>
    public static DataFormat Files => new(DataFormatKind.Files, null);

    /// <summary>A format the application defines.</summary>
    /// <param name="name">A reverse-DNS identifier, such as <c>com.example.card</c>.</param>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public static DataFormat Custom(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new DataFormat(DataFormatKind.Custom, name);
    }

    /// <summary>The kind of data.</summary>
    public DataFormatKind Kind { get; }

    /// <summary>The name of a custom format; <see langword="null"/> for the others.</summary>
    public string? Name { get; }

    /// <inheritdoc/>
    public bool Equals(DataFormat other) => Kind == other.Kind && string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DataFormat other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Name is null ? 0 : string.GetHashCode(Name, StringComparison.Ordinal));

    /// <summary>Whether two formats are the same.</summary>
    public static bool operator ==(DataFormat left, DataFormat right) => left.Equals(right);

    /// <summary>Whether two formats differ.</summary>
    public static bool operator !=(DataFormat left, DataFormat right) => !left.Equals(right);
}

/// <summary>
/// The data of a drag that is over a window, as the platform gives it to the core. One object per drag over a window:
/// it lives from <see cref="IDropEvents.DragEnter"/> until the core disposes it, after the drag has left or the drop
/// handler has finished.
/// </summary>
/// <remarks>
/// <para>
/// <b>Formats are visible while the drag hovers; data is read only after the drop.</b> The core calls
/// <see cref="ReadAsync"/> only once <see cref="IDropEvents.Drop"/> has been called, never during hover, because some
/// systems refuse it (a browser's <c>dataTransfer</c> is protected until the drop). A read the core starts inside the
/// drop may complete after <see cref="IDropEvents.Drop"/> has returned, so the platform keeps what it needs (the
/// <c>IDataObject</c>, the pasteboard, the Wayland offer) until <see cref="IDisposable.Dispose"/>.
/// </para>
/// <para>
/// <b>Drags within the process.</b> When the drag was started by this process through
/// <see cref="IPlatformDragDrop.BeginDrag"/>, <see cref="LocalSource"/> returns the source object the core passed
/// there, and the core reads from that object directly: nothing is serialised and <see cref="ReadAsync"/> is not
/// called. A platform recognises its own drags by their native objects (its own <c>IDataObject</c> on Windows, the
/// dragging source on macOS).
/// </para>
/// </remarks>
public interface IPlatformDragData : IDisposable
{
    /// <summary>
    /// The formats the drag offers, fixed for the drag: <see cref="DataFormat.Text"/>, <see cref="DataFormat.Url"/> and
    /// <see cref="DataFormat.Files"/> where the system's own formats for them are present, then every other format
    /// the system can name, as a custom format.
    /// </summary>
    DataFormat[] Formats { get; }

    /// <summary>The source object passed to <see cref="IPlatformDragDrop.BeginDrag"/>, when this process started the drag; otherwise <see langword="null"/>.</summary>
    IPlatformDragSource? LocalSource { get; }

    /// <summary>Reads one format, after the drop. The task completes on the UI thread.</summary>
    /// <param name="format">One of <see cref="Formats"/>.</param>
    /// <param name="cancellationToken">Cancels a read that has not completed.</param>
    /// <returns>
    /// A <see cref="string"/> for text and URLs, a <see cref="StorageItem"/> array for files and folders, a <see cref="byte"/> array
    /// for a custom format; <see langword="null"/> if the format is not there or could not be read.
    /// </returns>
    ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken);
}

/// <summary>
/// A window's drop targets as the platform sees them: the core implements it and passes it to
/// <see cref="IPlatformDropTarget.EnableDrop"/>. All calls arrive on the UI thread.
/// </summary>
/// <remarks>
/// <para>
/// A drag over the window runs <see cref="DragEnter"/>, any number of <see cref="DragOver"/>, and then either
/// <see cref="DragLeave"/> (it left the window or was cancelled) or <see cref="Drop"/>. Positions are in logical pixels
/// relative to the top-left of the window's content.
/// </para>
/// <para>
/// Each call answers with the one effect the drop would have there (or <see cref="DragEffects.None"/>), synchronously,
/// because every system asks for it synchronously: the platform shows it in the cursor and passes it on to the source.
/// </para>
/// <para>
/// <b>Allowed effects and modifier keys.</b> The platform passes the effects the source allows narrowed by the
/// system's convention for modifier keys, so the core chooses only among what the user asked for: on macOS the
/// system has already masked the source's operations; on Windows the platform applies the shell's rule
/// (<c>Ctrl</c> copies, <c>Shift</c> moves, <c>Ctrl</c>+<c>Shift</c> or <c>Alt</c> links) when one of those is held and
/// the source allows it; on Linux the platform applies GTK's convention to a drag of its own process, and passes
/// another client's actions as they are, its modifiers unknown (Wayland keeps the keyboard focus with the source; X11
/// follows the source's chosen action). The modifiers are passed as well, for targets that have rules of their own.
/// </para>
/// </remarks>
public interface IDropEvents
{
    /// <summary>A drag entered the window.</summary>
    /// <param name="data">The drag's data; the core owns it from now on and disposes it.</param>
    /// <param name="position">Where the pointer is.</param>
    /// <param name="allowed">The effects the source allows, narrowed by the modifier keys held.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    /// <returns>The effect a drop would have there.</returns>
    DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers);

    /// <summary>The drag moved within the window, or the modifier keys changed.</summary>
    /// <returns>The effect a drop would have there.</returns>
    DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers);

    /// <summary>The drag left the window, or was cancelled over it.</summary>
    void DragLeave();

    /// <summary>The drag was dropped on the window.</summary>
    /// <returns>The effect of the drop, which the platform reports to the source; <see cref="DragEffects.None"/> if nothing took it.</returns>
    DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers);
}

/// <summary>
/// A drag this process started, as the platform sees it: the core implements it and passes it to
/// <see cref="IPlatformDragDrop.BeginDrag"/>. All calls arrive on the UI thread.
/// </summary>
/// <remarks>
/// Data is provided lazily and synchronously: the platform calls <see cref="Provide"/> when a target in another process
/// reads a format, which may be never, or several times. Every system that a drag can leave this process through asks
/// for data synchronously (an <c>IDataObject::GetData</c> call, a pasteboard data provider); a platform on which data
/// must be supplied up front (the web's <c>dataTransfer.setData</c> in <c>dragstart</c>) calls <see cref="Provide"/>
/// for every format when the drag starts. <see cref="Provide"/> never throws: the core reports a failing provider
/// through <see cref="App.OnUnhandledException"/> and returns <see langword="null"/>.
/// </remarks>
public interface IPlatformDragSource
{
    /// <summary>The formats the drag offers, in the source's order of preference.</summary>
    DataFormat[] Formats { get; }

    /// <summary>The effects the source allows.</summary>
    DragEffects AllowedEffects { get; }

    /// <summary>The data of one format, for a target in another process.</summary>
    /// <returns>
    /// A <see cref="string"/> for text and URLs, a <see cref="string"/> array of paths for files, a <see cref="byte"/>
    /// array for a custom format; <see langword="null"/> if there is none (a custom format without a serialiser is only
    /// offered within the process, and a platform should not announce it to others).
    /// </returns>
    object? Provide(DataFormat format);

    /// <summary>Whether a custom format can leave the process: the source has a serialiser for it.</summary>
    bool IsExportable(DataFormat format);

    /// <summary>
    /// The drag ended: dropped with <paramref name="effect"/>, or cancelled (or refused by the target) with
    /// <see cref="DragEffects.None"/>. Called once; after it the platform drops its references to this object.
    /// </summary>
    void Ended(DragEffects effect);
}

/// <summary>The picture that follows the pointer during a drag: a rendered node.</summary>
public readonly struct DragImage
{
    /// <summary>Creates a drag image.</summary>
    /// <param name="Pixels">The pixels: rows top to bottom, RGBA with premultiplied alpha, <c>Size.Width * Size.Height * 4</c> bytes.</param>
    /// <param name="Size">The size in device pixels.</param>
    /// <param name="Scale">Device pixels per logical pixel, the window's scale when it was rendered.</param>
    /// <param name="Hotspot">Where the pointer is on the image, in logical pixels from its top-left corner.</param>
    public DragImage(byte[] Pixels, PixelSize Size, float Scale, Point Hotspot)
    {
        this.Pixels = Pixels;
        this.Size = Size;
        this.Scale = Scale;
        this.Hotspot = Hotspot;
    }

    /// <summary>The pixels: rows top to bottom, RGBA with premultiplied alpha. Empty when there is no image.</summary>
    public byte[] Pixels { get => field ?? []; }

    /// <summary>The size in device pixels.</summary>
    public PixelSize Size { get; }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale { get; }

    /// <summary>Where the pointer is on the image, in logical pixels from its top-left corner.</summary>
    public Point Hotspot { get; }

    /// <summary>Whether there is a picture.</summary>
    public bool IsEmpty => Pixels.Length == 0 || Size.Width <= 0 || Size.Height <= 0;
}

/// <summary>
/// A window that can receive drops, including a surface that cannot start a system drag, such as a web page.
/// The core registers it only when the first drop target mounts.
/// </summary>
public interface IPlatformDropTarget
{
    /// <summary>Makes the window a drop target; drags over it are reported to <paramref name="events"/>. Called at most once per window.</summary>
    void EnableDrop(IDropEvents events);

    /// <summary>
    /// Tells the platform which formats the window's drop targets accept, as targets mount: called after
    /// <see cref="EnableDrop"/> with each target's accepted formats (only when it names any). A system that delivers a
    /// drag only to windows registered for one of its types (macOS's <c>registerForDraggedTypes:</c>) registers the
    /// custom ones; the platform always registers text, URLs, files and its own drags itself. The default does nothing.
    /// </summary>
    void AddDropFormats(ReadOnlySpan<DataFormat> formats)
    {
    }
}

/// <summary>
/// The system's drag and drop for one window. A platform window implements it alongside
/// <see cref="IPlatformWindow"/>; the core finds it by a type test and uses nothing of it unless the application has a
/// drop target or a drag source in that window.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing happens before the first call.</b> A platform registers the window with the system
/// (<c>RegisterDragDrop</c>, <c>registerForDraggedTypes:</c>) in <see cref="IPlatformDropTarget.EnableDrop"/>, and initialises whatever the
/// system needs (OLE) on first use, so an application without drag and drop pays for none of it.
/// </para>
/// <para>
/// <b>Starting a drag.</b> The core calls <see cref="BeginDrag"/> from inside <see cref="IWindowEvents.OnPointer"/>,
/// while it handles the move that took a primary press past <see cref="DragThreshold"/> (or, where the system starts
/// drags with a gesture of its own, from the callback <see cref="EnableDragGesture"/> was given), and has already ended the
/// press on its side (it reported a <see cref="PointerEventKind.Cancel"/> to itself, so no click follows). The
/// platform starts the system's drag from that press. It may return before the drag ends (macOS's dragging sessions
/// do) or run the system's modal drag loop later, from its own message loop (Windows' <c>DoDragDrop</c>, which the
/// platform does not run inside the pointer callback). Either way it calls <see cref="IPlatformDragSource.Ended"/>
/// exactly once. A drag dropped on a window of this process arrives there through that window's
/// <see cref="IDropEvents"/> like any other, with <see cref="IPlatformDragData.LocalSource"/> set.
/// </para>
/// </remarks>
public interface IPlatformDragDrop : IPlatformDropTarget
{
    /// <summary>
    /// How far, in logical pixels, a primary press must move before it becomes a drag: the system's setting where it
    /// has one (<c>SM_CXDRAG</c> on Windows), otherwise the platform's choice.
    /// </summary>
    float DragThreshold { get; }

    /// <summary>
    /// Readies the system's own gesture for starting a drag, on a system that has one instead of a distance: iOS's drag
    /// interaction lifts what is under a long press of a finger, or under a press that moves with a pointer. The core
    /// calls it when the first drag source mounts in the window. A platform that readies one returns true and, when the
    /// system recognises the gesture during a primary press, calls <paramref name="start"/> with the press's position:
    /// the core then starts the drag of the drag source pressed, calling <see cref="BeginDrag"/> before
    /// <paramref name="start"/> returns, or does nothing when no drag source is pressed. In such a window a press that
    /// moves past <see cref="DragThreshold"/> starts no drag. The default returns false.
    /// </summary>
    bool EnableDragGesture(Action<Point> start) => false;

    /// <summary>Starts a system drag from the primary press in progress.</summary>
    /// <param name="source">What is dragged; also the object a drop in this process gets back as <see cref="IPlatformDragData.LocalSource"/>.</param>
    /// <param name="image">The picture under the pointer; may be empty.</param>
    void BeginDrag(IPlatformDragSource source, in DragImage image);
}
