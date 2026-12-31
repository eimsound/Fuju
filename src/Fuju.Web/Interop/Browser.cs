using System.Runtime.InteropServices;

namespace Fuju.Web.Interop;

/// <summary>
/// The functions of <c>js/fuju_web.lib.js</c>, Fuju's JavaScript side of the page.
/// </summary>
/// <remarks>
/// Every function takes and returns numbers only. Strings go out as a pointer to UTF-16 and a length in
/// UTF-16 code units, valid during the call; strings come back through the scratch buffer registered with
/// <see cref="fuju_web_init"/>. Calls are direct WebAssembly imports (see <see cref="Libraries"/>).
/// </remarks>
internal static unsafe class Browser
{
    /// <summary>Flags returned by <see cref="fuju_web_init"/>.</summary>
    [Flags]
    public enum PageFlags
    {
        None = 0,

        /// <summary>The page is a secure context (HTTPS or localhost).</summary>
        SecureContext = 1,

        /// <summary><c>navigator.gpu</c> exists.</summary>
        NavigatorGpu = 2,

        /// <summary>The user agent runs on an Apple system: shortcuts use Command.</summary>
        ApplePlatform = 4,

        /// <summary>The page is hidden (<c>document.visibilityState</c> is <c>hidden</c>) as it starts.</summary>
        Hidden = 8,
    }

    /// <summary>
    /// Registers the callbacks (an array of <see cref="Callbacks.Count"/> function pointers in the order of
    /// <see cref="Callbacks"/>) and the scratch buffer.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern PageFlags fuju_web_init(void** callbacks, int count, char* scratch, int scratchChars);

    /// <summary>0: choose; 1: WebGPU only; 2: WebGL 2 only (the <c>fuju-backend</c> query parameter or the host element's <c>data-fuju-backend</c>).</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_backend_preference();

    /// <summary>Tells the page which backend is active (1 WebGPU, 2 WebGL 2) and why.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_report_backend(int backend, char* reason, int reasonLength);

    /// <summary>
    /// Creates a window's elements. <paramref name="flags"/>: 1 main window, 2 open without focus.
    /// <paramref name="metrics"/> receives CSS width and height, device-pixel width and height, devicePixelRatio
    /// and whether the window has the keyboard focus.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_create(int id, char* canvasId, int canvasIdLength, char* title, int titleLength,
        double width, double height, int flags, double* metrics);

    /// <summary>Registers a window or popup for file drops.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_enable_drop(int id);

    /// <summary>Replaces a window's canvas with a new element.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_replace_canvas(int id, char* canvasId, int canvasIdLength);

    /// <summary>Removes a window's elements. No further callbacks arrive for it.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_destroy(int id);

    /// <summary>Asks for one frame callback at the next animation frame.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_request_frame(int id);

    /// <summary>Asks for one frame callback no earlier than <paramref name="delayMs"/> milliseconds from now.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_request_frame_after(int id, double delayMs);

    /// <summary>
    /// Reads the owner surface's viewport rectangle and the viewport dimensions into six doubles:
    /// left, top, width, height, viewportWidth, viewportHeight.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_viewport_rect(int id, double* rect);

    /// <summary>Creates a fixed-position popup overlay element and canvas, initially hidden.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_popup_create(int id, int ownerId, char* canvasId, int canvasIdLength,
        double left, double top, double width, double height, int zIndex, double* metrics);

    /// <summary>Repositions and resizes a popup overlay element and canvas.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_popup_move(int id, double left, double top, double width, double height, double* metrics);

    /// <summary>Makes a popup visible after its first frame has been drawn.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_popup_show(int id);

    /// <summary>Removes a popup's elements from the page.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_popup_destroy(int id);

    /// <summary>
    /// Measures text in the browser's fonts at <paramref name="size"/> CSS pixels; <paramref name="metrics"/> receives the
    /// advance, the font's ascent and descent, and how far the ink reaches left of the origin, right of it, above the
    /// baseline and below it.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_text_measure(char* text, int length, char* family, int familyLength, char* language, int languageLength,
        int weight, int italic, int rightToLeft, double size, double* metrics);

    /// <summary>
    /// Draws text in black in the browser's fonts, its origin at (<paramref name="x"/>, <paramref name="y"/>) of a
    /// <paramref name="width"/> by <paramref name="height"/> image, into <paramref name="pixels"/> as unpremultiplied RGBA.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_text_draw(char* text, int length, char* family, int familyLength, char* language, int languageLength,
        int weight, int italic, int rightToLeft, double size, double x, double y, int width, int height, byte* pixels);

    /// <summary>Reads a setting from <c>localStorage</c> into scratch; returns char length or <c>-1</c>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_storage_get(char* key, int keyLength);

    /// <summary>Writes a setting into <c>localStorage</c>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_storage_set(char* key, int keyLength, char* value, int valueLength);

    /// <summary>Removes a setting from <c>localStorage</c>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_storage_remove(char* key, int keyLength);

    /// <summary>Reconciles the visually-hidden ARIA DOM mirror for a window from JSON.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_a11y_sync(int id, char* json, int jsonLength);

    /// <summary>Removes the ARIA DOM mirror for a window.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_a11y_destroy(int id);

    /// <summary>Copies a registered browser external visual source into a WebGPU destination texture.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_external_image_copy_webgpu(nint queuePtr, nint texturePtr, int sourceHandle, int width, int height);

    /// <summary>Uploads a registered browser external visual source into a mutable WebGL 2 texture.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_external_image_upload_webgl(uint glTextureId, int sourceHandle);

    /// <summary>Sets the title: the document's for the main window, an accessible label otherwise.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_set_title(int id, char* title, int titleLength);

    /// <summary>
    /// Makes the main window full screen (<see cref="WindowState.FullScreen"/>) or leaves full screen (any other state);
    /// the state the window ends up in arrives through <see cref="Callbacks.State"/>.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_set_state(int id, int state);

    /// <summary>Sets the CSS cursor, by <see cref="CursorShape"/> value.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_set_cursor(int id, int shape);

    /// <summary>
    /// Activates or deactivates text input and moves the text input element to the caret (CSS pixels). The selection
    /// (<paramref name="anchor"/>, <paramref name="caret"/>) and the text's <paramref name="length"/> are in UTF-16 code
    /// units, -1 when the element keeps its text to itself.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_window_set_text_input(int id, int active, int purpose, double x, double y, double width, double height,
        int anchor, int caret, int length);

    /// <summary>Queues one <see cref="Callbacks.Posted"/> callback as a new task.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_post_wake();

    /// <summary>Writes text to the clipboard: 1 done, 0 the result arrives through the clipboard callback, -1 failed.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_write(int request, char* text, int length);

    /// <summary>Writes text and HTML to the clipboard; returns as <see cref="fuju_web_clipboard_write"/> does.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_write_html(int request, char* text, int length, char* html, int htmlLength);

    /// <summary>Writes a PNG image (its bytes base64-encoded) to the clipboard; returns as <see cref="fuju_web_clipboard_write"/> does.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_write_image(int request, char* data, int length);

    /// <summary>Reads the clipboard: 0 the result arrives through the clipboard callback, -1 not possible now.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_read(int request);

    /// <summary>Reads the clipboard's image as base64-encoded PNG; 0 the result arrives through the clipboard callback, -1 not possible now.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_read_image(int request);

    /// <summary>
    /// Reads the clipboard's files from the paste event of the key being handled, answered as a file picker's items;
    /// 0 the result arrives through the clipboard callback, -1 not possible now.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_read_files(int request);

    /// <summary>
    /// Reads a format of the clipboard by MIME type, or with <paramref name="check"/> 1 only whether it is there (the
    /// result <c>"1"</c>, else empty); returns as <see cref="fuju_web_clipboard_read"/> does, the result empty where
    /// the clipboard has no such type.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_clipboard_read_format(int request, char* type, int length, int check);

    /// <summary>
    /// Opens a URI: an <c>http</c> or <c>https</c> one in a new tab without access to the page, any other through a
    /// hidden frame that hands it to the browser's handler for the scheme. 1 the browser was asked, 0 the call threw.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_open_uri(char* uri, int length);

    /// <summary>Tells the page the application ended (kind 0, with a code) or failed (kind 1, with a message).</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_report_exit(int kind, int code, char* message, int messageLength);

    /// <summary>Creates (or resizes) a hidden canvas for the WebGPU renderer's read-back.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_readback_canvas(char* canvasId, int canvasIdLength, int width, int height);

    /// <summary>Reads a read-back canvas of <c>2 * width</c> by <c>height</c> into <c>width * height</c> RGBA pixels. Returns 0 if the canvas is missing.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_readback_read(char* canvasId, int canvasIdLength, int width, int height, byte* rgba);

    /// <summary>
    /// Reads the user's appearance settings into <paramref name="values"/> (<see cref="AppearanceValues"/> doubles):
    /// flags (1 dark, 2 more contrast, 4 forced colours, 8 reduced motion, 16 an accent colour), then nine colours of
    /// four components (0..1, straight alpha): the accent, then the forced-colours palette Canvas, CanvasText,
    /// ButtonFace, ButtonText, Highlight, HighlightText, GrayText, LinkText.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_appearance(double* values);

    /// <summary>Writes formatting locale, hour cycle and preferred UI languages to scratch, comma separated.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_locale();

    /// <summary>The number of doubles <see cref="fuju_web_appearance"/> writes.</summary>
    public const int AppearanceValues = 1 + 9 * 4;

    /// <summary>
    /// Queries a permission by its Permissions API name and follows its changes: its state arrives through
    /// <see cref="Callbacks.Permission"/> with <paramref name="id"/>, now and on every change; prompt where the browser
    /// does not know the name.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_permission_watch(int id, char* name, int nameLength);

    /// <summary>Starts (1) or stops (0) the <see cref="Callbacks.Appearance"/> callback on changes of the appearance media queries.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_observe_appearance(int observe);

    /// <summary>Fetches a URL relative to the page as raw bytes; completes through <see cref="Callbacks.Fetch"/>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_fetch_bytes(int request, char* url, int urlLength);

    /// <summary>Reads the header of an encoded raster image in the browser; completes through <see cref="Callbacks.Image"/>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_image_info(int request, byte* data, int length);

    /// <summary>Decodes a raster image (single or multi-frame) in the browser; frames arrive through <see cref="Callbacks.Image"/>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_image_decode(int request, byte* data, int length, int desiredWidth, int desiredHeight);

    /// <summary>What the page offers for files: 1 <c>showOpenFilePicker</c>, 2 <c>showSaveFilePicker</c>, 4 <c>showDirectoryPicker</c>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_file_features();

    /// <summary>
    /// Shows a file picker (<paramref name="kind"/> 0 open, 1 save, 2 folder) before returning; the items arrive through
    /// <see cref="Callbacks.File"/>. <paramref name="options"/> are the File System Access API's, as JSON;
    /// <paramref name="accept"/> is the <c>accept</c> of the <c>&lt;input type="file"&gt;</c> used without it;
    /// <paramref name="startIn"/> is a handle's number, or 0.
    /// </summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_pick(int request, int kind, int multiple, char* options, int optionsLength,
        char* accept, int acceptLength, int startIn);

    /// <summary>Forgets a file request: its answer is dropped.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_cancel(int request);

    /// <summary>Lets go of a handle, a file or a writable held by number.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_release(int id);

    /// <summary>Reads a file into the page's memory; answers with the bytes' number and length, for <see cref="fuju_web_file_take"/>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_read(int request, int id);

    /// <summary>Copies the bytes of a read into <paramref name="destination"/> and lets go of them.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_take(int id, byte* destination, int length);

    /// <summary>Opens a file handle for writing; answers with the writable's number.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_write_open(int request, int id);

    /// <summary>Queues a copy of bytes to be written; request 0 asks for no answer.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_writable_write(int request, int id, byte* data, int length);

    /// <summary>Answers when every queued write is done.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_writable_flush(int request, int id);

    /// <summary>Closes a writable after its queued writes, saving the file; request 0 asks for no answer.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_writable_close(int request, int id);

    /// <summary>Lists a folder handle's entries; they arrive as items.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_folder_list(int request, int id);

    /// <summary>Gets or creates a file in a folder handle; it arrives as an item.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_folder_create_file(int request, int id, char* name, int nameLength);

    /// <summary>Stores a handle in the IndexedDB database <paramref name="database"/> under <paramref name="key"/>: 1 being stored, 0 nothing to store.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_file_remember(int id, char* key, int keyLength, char* database, int databaseLength);

    /// <summary>Answers with the handle stored under <paramref name="key"/> as an item, or with nothing.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_restore(int request, char* key, int keyLength, char* database, int databaseLength);

    /// <summary>Offers bytes as a download named <paramref name="name"/>.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_file_download(char* name, int nameLength, byte* data, int length);

    /// <summary>Writes to the browser console: 0 log, 1 warning, 2 error.</summary>
    [DllImport(Libraries.Browser)]
    public static extern void fuju_web_log(int level, char* text, int length);

    /// <summary>Writes a message to the browser console.</summary>
    public static void Log(int level, string message)
    {
        fixed (char* text = message)
            fuju_web_log(level, text, message.Length);
    }

    /// <summary>The order of the callbacks passed to <see cref="fuju_web_init"/>; mirrored in <c>fuju_web.lib.js</c>.</summary>
    public static class Callbacks
    {
        public const int Frame = 0;
        public const int Resize = 1;
        public const int Pointer = 2;
        public const int Wheel = 3;
        public const int Key = 4;
        public const int Text = 5;
        public const int Focus = 6;
        public const int Clipboard = 7;
        public const int Posted = 8;
        public const int Context = 9;
        public const int Scratch = 10;
        public const int Appearance = 11;
        public const int Fetch = 12;
        public const int Image = 13;
        public const int CloseRequested = 14;
        public const int SafeArea = 15;
        public const int Accessibility = 16;
        public const int State = 17;
        public const int File = 18;

        /// <summary>
        /// The page's lifecycle: (0, hidden) when its visibility changes, (1, suspended) when the browser freezes or
        /// resumes it, or keeps it in its back-forward cache and shows it again.
        /// </summary>
        public const int Lifecycle = 19;

        /// <summary>
        /// Safari's pinch or rotation on a trackpad: (id, phase, x, y, scale, rotation), the phase 0 started, 1 changed,
        /// 2 ended; the scale and the rotation (degrees clockwise) since it began.
        /// </summary>
        public const int Pinch = 20;

        /// <summary>A permission's state from the Permissions API: (number, state), the state 0 prompt, 1 granted, 2 denied, 3 the browser cannot query the name.</summary>
        public const int Permission = 21;
        /// <summary>A file drag (id, phase, x, y, allowed, modifiers, file list length). Returns the chosen effect.</summary>
        public const int Drop = 22;
        public const int Count = 23;
    }
}
