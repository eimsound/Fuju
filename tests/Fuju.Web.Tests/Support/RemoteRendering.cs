using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;

namespace Fuju.Web.Tests.Support;

/// <summary>An 8-bit RGBA pixel.</summary>
internal readonly record struct Rgba(byte R, byte G, byte B, byte A)
{
    public static Rgba Of(Color color) => new(
        (byte)MathF.Round(color.R * color.A * 255),
        (byte)MathF.Round(color.G * color.A * 255),
        (byte)MathF.Round(color.B * color.A * 255),
        (byte)MathF.Round(color.A * 255));

    public int MaxDifference(Rgba other) => Math.Max(
        Math.Max(Math.Abs(R - other.R), Math.Abs(G - other.G)),
        Math.Max(Math.Abs(B - other.B), Math.Abs(A - other.A)));

    public override string ToString() => "(" + R + ", " + G + ", " + B + ", " + A + ")";
}

/// <summary>Read-back pixels: rows top to bottom, red, green, blue, alpha, premultiplied (the Windows tests' class).</summary>
internal sealed class Image(int width, int height, byte[] rgba)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Bytes { get; } = rgba;

    /// <summary>The number of batches the scene was drawn in, as the page's scene counted them.</summary>
    public int Batches { get; init; }

    public Rgba this[int x, int y]
    {
        get
        {
            int i = (y * Width + x) * 4;
            return new Rgba(Bytes[i], Bytes[i + 1], Bytes[i + 2], Bytes[i + 3]);
        }
    }

    public void AssertPixel(int x, int y, Rgba expected, int tolerance = 0, string? what = null)
    {
        Rgba actual = this[x, y];
        if (actual.MaxDifference(expected) > tolerance)
        {
            Assert.Fail((what is null ? "" : what + ": ") + "pixel (" + x + ", " + y + ") is " + actual +
                ", expected " + expected + (tolerance > 0 ? " within " + tolerance : ""));
        }
    }

    public void AssertPixel(int x, int y, Color expected, int tolerance = 0, string? what = null) =>
        AssertPixel(x, y, Rgba.Of(expected), tolerance, what);

    public int CountBetween(int x0, int y0, int x1, int y1, Rgba a, Rgba b)
    {
        int count = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                Rgba p = this[x, y];
                if (p.MaxDifference(a) > 1 && p.MaxDifference(b) > 1)
                    count++;
            }
        }
        return count;
    }
}

/// <summary>
/// A scene built in the test process and replayed in the page: the same calls as <see cref="Scene"/>, recorded in
/// order (draw orders are assigned on insertion, so the page must add the primitives as they were added here).
/// </summary>
internal sealed class SceneScript
{
    private readonly List<byte[]> _operations = [];
    private uint _clips = 1;

    public uint AddClip(in ClipRect clip)
    {
        _operations.Add(Op(4, clip));
        return _clips++;
    }

    public void Add(Quad quad) => _operations.Add(Op(5, quad));

    public void Add(MonoSprite sprite) => _operations.Add(Op(6, sprite));

    public void Add(ShadowPrimitive shadow) => _operations.Add(Op(7, shadow));

    public void Add(Underline underline) => _operations.Add(Op(8, underline));

    public void Add(PolySprite sprite) => _operations.Add(Op(9, sprite));

    public void PushLayer(in LayerOptions options) => _operations.Add(Op(10, options));

    public void PopLayer() => _operations.Add([11]);

    public IReadOnlyList<byte[]> Operations => _operations;

    private static byte[] Op<T>(byte kind, T value) where T : unmanaged
    {
        byte[] bytes = new byte[1 + System.Runtime.CompilerServices.Unsafe.SizeOf<T>()];
        bytes[0] = kind;
        MemoryMarshal.Write(bytes.AsSpan(1), in value);
        return bytes;
    }
}

/// <summary>
/// One of the page's offscreen renderers, seen from the tests: texture calls are queued and sent with the next
/// render. Texture ids are the test's own; the page maps them to its renderer's.
/// </summary>
internal sealed class RemoteRenderer(BrowserSession session, string backend)
{
    private readonly List<byte[]> _pending = [];
    private int _nextTexture = 1;

    public BrowserSession Session { get; } = session;

    public string Backend { get; } = backend;

    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped = false)
    {
        int id = _nextTexture++;
        byte[] op = new byte[1 + 12 + 2];
        op[0] = 1;
        BitConverter.TryWriteBytes(op.AsSpan(1), id);
        BitConverter.TryWriteBytes(op.AsSpan(5), size.Width);
        BitConverter.TryWriteBytes(op.AsSpan(9), size.Height);
        op[13] = (byte)format;
        op[14] = mipmapped ? (byte)1 : (byte)0;
        _pending.Add(op);
        return new TextureId((uint)id);
    }

    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        byte[] op = new byte[1 + 24 + pixels.Length];
        op[0] = 2;
        BitConverter.TryWriteBytes(op.AsSpan(1), (int)texture.Value);
        BitConverter.TryWriteBytes(op.AsSpan(5), x);
        BitConverter.TryWriteBytes(op.AsSpan(9), y);
        BitConverter.TryWriteBytes(op.AsSpan(13), width);
        BitConverter.TryWriteBytes(op.AsSpan(17), height);
        BitConverter.TryWriteBytes(op.AsSpan(21), pixels.Length);
        pixels.CopyTo(op.AsSpan(25));
        _pending.Add(op);
    }

    public void DestroyTexture(TextureId texture)
    {
        byte[] op = new byte[5];
        op[0] = 3;
        BitConverter.TryWriteBytes(op.AsSpan(1), (int)texture.Value);
        _pending.Add(op);
    }

    /// <summary>Sends the queued texture calls and the scene, renders offscreen and returns the pixels.</summary>
    public Image Render(SceneScript scene, int width, int height, Color clear) =>
        RenderAsync(scene, width, height, clear).GetAwaiter().GetResult();

    public async Task<Image> RenderAsync(SceneScript scene, int width, int height, Color clear)
    {
        var stream = new MemoryStream();
        Span<byte> head = stackalloc byte[28];
        BitConverter.TryWriteBytes(head, width);
        BitConverter.TryWriteBytes(head[4..], height);
        BitConverter.TryWriteBytes(head[8..], clear.R);
        BitConverter.TryWriteBytes(head[12..], clear.G);
        BitConverter.TryWriteBytes(head[16..], clear.B);
        BitConverter.TryWriteBytes(head[20..], clear.A);
        BitConverter.TryWriteBytes(head[24..], _pending.Count + scene.Operations.Count);
        stream.Write(head);
        foreach (byte[] op in _pending)
            stream.Write(op);
        foreach (byte[] op in scene.Operations)
            stream.Write(op);
        _pending.Clear();

        string script = Convert.ToBase64String(stream.ToArray());
        string result = await Session.EvaluateAsync("fujuTest.render('" + Backend + "', '" + script + "')").ConfigureAwait(false);
        string text = Unquote(result);
        if (text.StartsWith("error:", StringComparison.Ordinal))
            Assert.Fail(Session.Name + "/" + Backend + ": " + text);
        int bar = text.IndexOf('|', StringComparison.Ordinal);
        return new Image(width, height, Convert.FromBase64String(text.Substring(bar + 1)))
        {
            Batches = int.Parse(text.AsSpan(0, bar), System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    private static string Unquote(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return document.RootElement.GetString() ?? "";
    }
}

/// <summary>The page's offscreen renderers: one per browser and backend, on a page opened once per browser.</summary>
internal static class OffscreenRenderer
{
    private static readonly Dictionary<string, RemoteRenderer> s_renderers = [];
    private static readonly Dictionary<string, BrowserSession> s_pages = [];

    /// <summary>The renderer of a backend ("webgpu" or "webgl") in a browser; inconclusive when unavailable there.</summary>
    public static RemoteRenderer For(string browser, string backend)
    {
        string key = browser + "/" + backend;
        if (s_renderers.TryGetValue(key, out RemoteRenderer? renderer))
            return renderer;

        if (!s_pages.TryGetValue(browser, out BrowserSession? session))
        {
            session = WebTests.Open(browser, "app=events").GetAwaiter().GetResult();
            s_pages[browser] = session;
        }
        if (backend == "webgpu")
        {
            string active = session.EvaluateAsync("fujuTest.info().backend").GetAwaiter().GetResult();
            if (active != "\"webgpu\"")
                Assert.Inconclusive(browser + " provides no WebGPU adapter here (" + session.EvaluateAsync("fujuTest.info().reason").GetAwaiter().GetResult() + ").");
        }
        renderer = new RemoteRenderer(session, backend);
        s_renderers[key] = renderer;
        return renderer;
    }

    /// <summary>Forgets the pages, for tests that navigated a browser elsewhere.</summary>
    public static void Forget(string browser)
    {
        s_pages.Remove(browser);
        s_renderers.Remove(browser + "/webgpu");
        s_renderers.Remove(browser + "/webgl");
    }

    public static Image Render(RemoteRenderer renderer, SceneScript scene, int width, int height, Color clear) =>
        renderer.Render(scene, width, height, clear);

    public static Image Render(string browser, string backend, SceneScript scene, int width, int height, Color clear) =>
        For(browser, backend).Render(scene, width, height, clear);
}

/// <summary>Shorthands for building primitives (the Windows tests').</summary>
internal static class Prim
{
    public static Quad Quad(float x, float y, float w, float h, Color background, uint clip = 0) => new()
    {
        Bounds = new Rect(x, y, w, h),
        Background = background,
        Clip = clip,
    };

    public static Quad Rounded(float x, float y, float w, float h, Color background, CornerRadii radii)
    {
        Quad quad = Quad(x, y, w, h, background);
        quad.CornerRadii = radii;
        return quad;
    }

    public static Quad Bordered(float x, float y, float w, float h, Color background, Color border, Edges widths, CornerRadii radii = default)
    {
        Quad quad = Quad(x, y, w, h, background);
        quad.BorderColor = border;
        quad.BorderWidths = widths;
        quad.CornerRadii = radii;
        return quad;
    }

    public static MonoSprite Sprite(TextureId texture, Rect bounds, Rect source, Color color, uint clip = 0) => new()
    {
        Texture = texture,
        Bounds = bounds,
        Source = source,
        Color = color,
        Clip = clip,
    };
}
