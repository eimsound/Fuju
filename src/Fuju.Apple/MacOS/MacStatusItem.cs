using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju.Apple.Interop
{
    internal static unsafe partial class Msg
    {
        /// <summary><c>id (CGFloat)</c> — <c>@@:d</c> (<c>-[NSStatusBar statusItemWithLength:]</c>).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static nint Id(nint self, nint sel, double a) =>
            ((delegate* unmanaged<nint, nint, double, nint>)s_send)(self, sel, a);
    }
}

namespace Fuju.Apple.MacOS
{
    /// <summary>
    /// A tray icon (<see cref="IPlatformTrayIcon"/>): a status item in the menu bar (<c>NSStatusItem</c>), with the image,
    /// title, tool tip and menu on its button.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The status item exists while the icon has an image or a title: it is created, at the end of the status items the
    /// system orders, when the first of them is set, and removed when both are none or the icon is disposed. The title
    /// is the button's (<c>setTitle:</c>), drawn after the image (<c>NSImageLeading</c>), or alone (<c>NSNoImage</c>). The
    /// image is an <c>NSImage</c> of the decoded pixels whose size in points is the image's natural size, scaled down to
    /// <see cref="MaxHeight"/> points tall if it is taller; the pixels are decoded for the main screen's scale, so the
    /// image is sharp there. A template image (<c>setTemplate:</c>) is drawn by the system in the menu bar's colour.
    /// </para>
    /// <para>
    /// With a menu, the status item has it as its menu (<c>setMenu:</c>), and AppKit opens it below the item on a
    /// click, as for the system's own status items; the menu is a <see cref="MacMenu"/>, so the entries' state is read
    /// each time it opens and a chosen entry is reported through <see cref="ITrayIconEvents.OnMenuEntryChosen"/>.
    /// Without one, a click on the button sends its action to a <c>FujuStatusItemTarget</c>, which reports
    /// <see cref="ITrayIconEvents.OnActivated"/>.
    /// </para>
    /// </remarks>
    internal sealed unsafe class MacStatusItem : IPlatformTrayIcon
    {
        internal static class Sel
        {
            internal static readonly nint SystemStatusBar = ObjC.Sel("systemStatusBar"u8);
            internal static readonly nint StatusItemWithLength = ObjC.Sel("statusItemWithLength:"u8);
            internal static readonly nint RemoveStatusItem = ObjC.Sel("removeStatusItem:"u8);
            internal static readonly nint Button = ObjC.Sel("button"u8);
            internal static readonly nint SetMenu = ObjC.Sel("setMenu:"u8);
            internal static readonly nint SetImage = ObjC.Sel("setImage:"u8);
            internal static readonly nint SetImageScaling = ObjC.Sel("setImageScaling:"u8);
            internal static readonly nint SetToolTip = ObjC.Sel("setToolTip:"u8);
            internal static readonly nint SetTitle = ObjC.Sel("setTitle:"u8);
            internal static readonly nint SetImagePosition = ObjC.Sel("setImagePosition:"u8);
            internal static readonly nint SetAction = ObjC.Sel("setAction:"u8);
            internal static readonly nint SetTemplate = ObjC.Sel("setTemplate:"u8);
            internal static readonly nint MainScreen = ObjC.Sel("mainScreen"u8);
            internal static readonly nint Clicked = ObjC.Sel("fujuStatusItemClicked:"u8);
        }

        /// <summary><c>NSVariableStatusItemLength</c>: the item is as wide as its button's content.</summary>
        private const double VariableLength = -1;

        /// <summary><c>NSImageScaleProportionallyDown</c>.</summary>
        private const nuint ImageScaleProportionallyDown = 0;

        /// <summary><c>NSNoImage</c>: the title alone.</summary>
        internal const nuint NoImage = 0;

        /// <summary><c>NSImageOnly</c>: the image alone.</summary>
        internal const nuint ImageOnly = 1;

        /// <summary><c>NSImageLeading</c>: the image, then the title.</summary>
        internal const nuint ImageLeading = 7;

        /// <summary>
        /// The tallest image, in points.
        /// </summary>
        /// <remarks>
        /// Ours: leaves above and below the image the margin the system's own status items have in the menu bar, which
        /// is 22 or 24 points tall.
        /// </remarks>
        internal const double MaxHeight = 18;

        /// <summary>
        /// How many times wider than <see cref="MaxHeight"/> an image is decoded for. Ours: a status item may be wider
        /// than tall (a symbol beside a short text); four heights covers the shapes status items have.
        /// </summary>
        internal const int MaxAspect = 4;

        private static nint s_targetClass;
        private static nint s_ownerOffset;

        private readonly ITrayIconEvents _events;
        private GCHandle _self;
        private nint _target;
        private nint _item;
        private nint _image;
        private MacMenu? _menu;
        private nint _nsMenu;
        private string? _toolTip;
        private string? _title;
        private bool _template;
        private bool _rightToLeft;
        private MenuEntry[]? _entries;
        private bool _disposed;

        internal MacStatusItem(ITrayIconEvents events)
        {
            _events = events;
            EnsureClass();
            _self = GCHandle.Alloc(this);
            _target = Msg.Id(Msg.Id(s_targetClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
            *(nint*)(_target + s_ownerOffset) = GCHandle.ToIntPtr(_self);
        }

        /// <summary>The target class, <c>FujuStatusItemTarget</c>; for the signature tests.</summary>
        internal static nint TargetClass
        {
            get
            {
                EnsureClass();
                return s_targetClass;
            }
        }

        /// <summary>The scale the image is decoded for: the main screen's backing scale factor, 2 if there is no screen.</summary>
        internal static float Scale
        {
            get
            {
                nint screen = Msg.Id(ObjC.Class("NSScreen"u8), Sel.MainScreen);
                double scale = screen == 0 ? 2 : Msg.Double(screen, AppKit.Sel.BackingScaleFactor);
                return scale > 0 ? (float)scale : 2;
            }
        }

        /// <summary>The pixels an image is decoded to cover: <see cref="MaxHeight"/> tall, up to <see cref="MaxAspect"/> times as wide.</summary>
        internal static PixelSize PixelSize
        {
            get
            {
                int height = (int)Math.Ceiling(MaxHeight * Scale);
                return new PixelSize(height * MaxAspect, height);
            }
        }

        /// <summary>The <c>NSStatusItem</c>, while the icon is shown; for tests.</summary>
        internal nint Item => _item;

        /// <summary>The icon's <c>NSMenu</c>, while it has a menu; for tests, which perform its items' actions.</summary>
        internal nint NativeMenu => _nsMenu;

        /// <summary>The status item's button, while the icon is shown; for tests.</summary>
        internal nint Button => _item == 0 ? 0 : Msg.Id(_item, Sel.Button);

        /// <inheritdoc/>
        public void SetImage(DecodedImage? image, Size size)
        {
            if (_disposed)
                return;
            using (ObjC.AutoreleasePool())
            {
                if (image is null)
                {
                    ReleaseImage();
                    if (_title is null)
                    {
                        RemoveItem();
                    }
                    else if (_item != 0)
                    {
                        Msg.Void(Button, Sel.SetImage, (nint)0);
                        ApplyTitle();
                    }

                    return;
                }

                nint nsImage = CreateImage(image, size);
                if (nsImage == 0)
                    return;
                ReleaseImage();
                _image = nsImage;
                if (_item == 0)
                {
                    CreateItem();
                }
                else
                {
                    Msg.Void(Button, Sel.SetImage, _image);
                    ApplyTitle();
                }
            }
        }

        /// <inheritdoc/>
        public void SetTitle(string? text)
        {
            _title = string.IsNullOrEmpty(text) ? null : text;
            if (_disposed)
                return;
            using (ObjC.AutoreleasePool())
            {
                if (_item == 0)
                {
                    if (_title is not null)
                        CreateItem();
                }
                else if (_title is null && _image == 0)
                {
                    RemoveItem();
                }
                else
                {
                    ApplyTitle();
                }
            }
        }

        /// <inheritdoc/>
        public void SetToolTip(string? text)
        {
            _toolTip = string.IsNullOrEmpty(text) ? null : text;
            if (_disposed || _item == 0)
                return;
            using (ObjC.AutoreleasePool())
                ApplyToolTip();
        }

        /// <inheritdoc/>
        public void SetMenu(MenuEntry[]? items)
        {
            if (_disposed)
                return;
            _entries = items;
            using (ObjC.AutoreleasePool())
            {
                MacMenu? old = _menu;
                nint oldMenu = _nsMenu;
                _menu = null;
                _nsMenu = 0;
                if (items is not null)
                {
                    _menu = new MacMenu(_events.OnMenuEntryChosen);
                    _nsMenu = _menu.Build(string.Empty, items, _rightToLeft);
                }

                if (_item != 0)
                    Msg.Void(_item, Sel.SetMenu, _nsMenu);
                if (oldMenu != 0)
                    ObjC.Release(oldMenu);
                old?.Dispose();
            }
        }

        /// <inheritdoc/>
        /// <remarks>AppKit takes a menu's direction with the menu, so the menu is built again.</remarks>
        public void SetMenuDirection(LayoutDirection direction)
        {
            bool rightToLeft = direction == LayoutDirection.RightToLeft;
            if (_rightToLeft == rightToLeft)
                return;
            _rightToLeft = rightToLeft;
            if (_entries is not null)
                SetMenu(_entries);
        }

        /// <inheritdoc/>
        public void SetTemplate(bool template)
        {
            if (_template == template)
                return;
            _template = template;
            if (_disposed || _image == 0)
                return;
            Msg.Void(_image, Sel.SetTemplate, template ? (byte)1 : (byte)0);
            if (_item != 0)
                Msg.Void(Button, Sel.SetImage, _image); // The button draws the image again, tinted or not.
        }

        /// <summary>Removes the status item and stops answering its clicks and its menu.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            using (ObjC.AutoreleasePool())
                RemoveItem();
            ReleaseImage();
            if (_nsMenu != 0)
                ObjC.Release(_nsMenu);
            _nsMenu = 0;
            _menu?.Dispose();
            _menu = null;
            *(nint*)(_target + s_ownerOffset) = 0;
            ObjC.Release(_target);
            _target = 0;
            _self.Free();
        }

        private void CreateItem()
        {
            nint bar = Msg.Id(ObjC.Class("NSStatusBar"u8), Sel.SystemStatusBar);
            _item = ObjC.Retain(Msg.Id(bar, Sel.StatusItemWithLength, VariableLength));
            nint button = Button;
            Msg.Void(button, Sel.SetImageScaling, ImageScaleProportionallyDown);
            Msg.Void(button, Sel.SetImage, _image);
            Msg.Void(button, MacMenu.Sel.SetTarget, _target);
            Msg.Void(button, Sel.SetAction, Sel.Clicked);
            ApplyTitle();
            ApplyToolTip();
            if (_nsMenu != 0)
                Msg.Void(_item, Sel.SetMenu, _nsMenu);
            MacApplication.Instance.StatusItemCount++;
        }

        private void RemoveItem()
        {
            if (_item == 0)
                return;
            nint bar = Msg.Id(ObjC.Class("NSStatusBar"u8), Sel.SystemStatusBar);
            Msg.Void(_item, Sel.SetMenu, (nint)0);
            Msg.Void(bar, Sel.RemoveStatusItem, _item);
            ObjC.Release(_item);
            _item = 0;
            MacApplication.Instance.StatusItemCount--;
        }

        private void ApplyToolTip()
        {
            nint text = _toolTip is null ? 0 : Foundation.NewString(_toolTip);
            Msg.Void(Button, Sel.SetToolTip, text);
            if (text != 0)
                ObjC.Release(text);
        }

        /// <summary>Gives the button the title, or an empty one, and places the image beside it, alone or not at all.</summary>
        private void ApplyTitle()
        {
            nint button = Button;
            nint text = Foundation.NewString(_title ?? string.Empty); // The button's title is never nil.
            Msg.Void(button, Sel.SetTitle, text);
            ObjC.Release(text);
            Msg.Void(button, Sel.SetImagePosition, _image == 0 ? NoImage : _title is null ? ImageOnly : ImageLeading);
        }

        private void ReleaseImage()
        {
            if (_image != 0)
                ObjC.Release(_image);
            _image = 0;
        }

        /// <summary>An <c>NSImage</c> of the first frame, <paramref name="size"/> points (at most <see cref="MaxHeight"/> tall), with a +1 reference.</summary>
        private nint CreateImage(DecodedImage image, Size size)
        {
            nint cgImage = MacImages.CreateImage(image.Frames[0].Pixels, image.Width, image.Height);
            if (cgImage == 0)
                return 0;
            double width = size.Width > 0 ? size.Width : image.Width;
            double height = size.Height > 0 ? size.Height : image.Height;
            if (height > MaxHeight)
            {
                width *= MaxHeight / height;
                height = MaxHeight;
            }

            nint nsImage = Msg.Id(Msg.Id(ObjC.Class("NSImage"u8), Foundation.Sel.Alloc), MacDesktop.DragSel.InitWithCGImageSize,
                cgImage, new CGSize(width, height));
            MacImages.CGImageRelease(cgImage);
            if (nsImage != 0 && _template)
                Msg.Void(nsImage, Sel.SetTemplate, (byte)1);
            return nsImage;
        }

        private static MacStatusItem? Owner(nint target)
        {
            nint handle = *(nint*)(target + s_ownerOffset);
            return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as MacStatusItem;
        }

        private static void EnsureClass()
        {
            if (s_targetClass != 0)
                return;
            AppKit.EnsureLoaded();
            ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuStatusItemTarget"u8);
            builder.AddPointerIvar("fujuOwner"u8);
            builder.AddMethod(Sel.Clicked, (delegate* unmanaged<nint, nint, nint, void>)&Clicked, "v@:@"u8);
            s_targetClass = builder.Register();
            s_ownerOffset = ObjC.IvarOffset(s_targetClass, "fujuOwner"u8);
        }

        /// <summary>The button's action: a click on an item without a menu.</summary>
        internal void OnClicked()
        {
            if (!_disposed && _nsMenu == 0)
                _events.OnActivated();
        }

        [UnmanagedCallersOnly]
        private static void Clicked(nint self, nint cmd, nint sender)
        {
            try
            {
                Owner(self)?.OnClicked();
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }
    }
}
