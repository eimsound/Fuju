using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>KWin's blur behind windows on X11 (<c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>), for system materials.</summary>
/// <remarks>
/// <para>
/// <b>The property.</b> A window asks KWin's blur effect to blur what is behind it by setting
/// <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>, type <c>CARDINAL</c>, format 32, to a list of x, y, width, height
/// rectangles in window pixels (<c>src/plugins/blur/blur.cpp</c> of KWin 6.8.3 and kwin-x11 6.7.6). A property of
/// length 0 means the whole window, so an empty region deletes the property instead. There is no corner radius
/// (KWin rounds only server-side decorations): the corners are approximated (<see cref="MaterialRegion"/>), and there
/// is no tint, which the core paints (<c>MaterialSupport.Blur</c>).
/// </para>
/// <para>
/// <b>Detection.</b> While the blur effect is loaded, KWin announces it by an 8-bit property of the same name on the
/// root window (<c>EffectsHandler::announceSupportProperty</c>), and deletes it when the effect unloads; it is not in
/// <c>_NET_SUPPORTED</c>. The root's <c>PropertyNotify</c> for that atom (the root's property changes are already
/// selected for <c>RESOURCE_MANAGER</c>) tells the windows that asked. picom's released versions ignore the property.
/// </para>
/// <para>
/// <b>Pay for use.</b> The atom is interned and the root read only when a window first asks about a material.
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Display
{
    private RootWatch? _kdeBlur; // The event loop reaches it only through this abstract type.

    /// <summary>KWin's blur behind windows; created (with a round trip) on first use.</summary>
    internal KdeBlur GetKdeBlur() => (KdeBlur)(_kdeBlur ??= new KdeBlur(this));

    /// <summary>A property of the root changed: whether it is KWin's blur announcement.</summary>
    private void OnRootPropertyForMaterials(uint atom) => _kdeBlur?.OnRootProperty(atom);

    /// <summary>What the event loop tells a part that watches a property of the root.</summary>
    internal abstract class RootWatch
    {
        public abstract void OnRootProperty(uint atom);
    }

    internal sealed class KdeBlur : RootWatch
    {
        private readonly X11Display _display;
        private readonly List<Action> _changed = [];
        private bool _announced;

        public KdeBlur(X11Display display)
        {
            _display = display;
            ReadOnlySpan<byte> name = "_KDE_NET_WM_BLUR_BEHIND_REGION"u8;
            XcbGenericError* error = null;
            fixed (byte* p = name)
            {
                XcbInternAtomReply* reply = Xcb.InternAtomReply(display.Connection, Xcb.InternAtom(display.Connection, 0, (ushort)name.Length, p), &error);
                Atom = reply == null ? 0 : reply->Atom;
                Libc.free(reply);
                Libc.free(error);
            }

            _announced = ReadAnnouncement();
        }

        /// <summary>The atom <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>.</summary>
        public uint Atom { get; }

        /// <summary>Whether KWin's blur effect is loaded now.</summary>
        public bool CanBlur => _announced;

        public void Watch(Action changed) => _changed.Add(changed);

        public void Unwatch(Action changed) => _changed.Remove(changed);

        /// <summary>Blurs behind a rounded rectangle of a window, in window pixels, or stops (<paramref name="bounds"/> empty).</summary>
        public void SetRegion(uint window, Rect bounds, CornerRadii radii)
        {
            if (Atom == 0)
                return;
            float radius = Math.Max(Math.Max(radii.TopLeft, radii.TopRight), Math.Max(radii.BottomLeft, radii.BottomRight));
            int capacity = Math.Min(MaterialRegion.Capacity(radius), 512);
            Span<RegionRect> rects = stackalloc RegionRect[capacity];
            int count = bounds.Width > 0 && bounds.Height > 0 ? MaterialRegion.Build(bounds, radii, rects) : 0;
            if (count == 0)
            {
                Xcb.DeleteProperty(_display.Connection, window, Atom); // An empty property would blur the whole window.
                return;
            }

            uint* values = stackalloc uint[count * 4];
            for (int i = 0; i < count; i++)
            {
                values[4 * i] = (uint)rects[i].X;
                values[4 * i + 1] = (uint)rects[i].Y;
                values[4 * i + 2] = (uint)rects[i].Width;
                values[4 * i + 3] = (uint)rects[i].Height;
            }

            _display.SetProperty(window, Atom, Xcb.AtomCardinal, 32, (uint)(count * 4), values);
        }

        public override void OnRootProperty(uint atom)
        {
            if (atom == Atom)
                OnAnnouncementChanged();
        }

        public void OnAnnouncementChanged()
        {
            bool announced = ReadAnnouncement();
            if (announced == _announced)
                return;
            _announced = announced;
            foreach (Action changed in _changed.ToArray())
                changed();
        }

        private bool ReadAnnouncement() => Atom != 0 && _display.ReadProperty(_display.Root, Atom, Xcb.AtomAny, out _) is not null;
    }
}
