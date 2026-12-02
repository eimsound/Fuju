using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Web.Graphics.WebGl;
using Fuju.Web.Graphics.WebGpu;

namespace Fuju.Web.TestApp;

/// <summary>
/// What the tests call in the page (<c>globalThis.fujuTest</c> in wwwroot/test.js forwards to these). Results are
/// text: JSON objects written by hand, base64 for pixels.
/// </summary>
internal static partial class TestApi
{
    /// <summary>
    /// Frames before an allocation measurement. The interpreter (RunAOTCompilation=false) allocates once when it
    /// tiers a method up after many calls; enough warm-up puts that before the measurement.
    /// </summary>
    private const int WarmUp = 300;

    private static WebGpuRenderer? s_gpuRenderer;
    private static WebGlRenderer? s_glRenderer;
    private static readonly Dictionary<int, TextureId> s_gpuTextures = [];
    private static readonly Dictionary<int, TextureId> s_glTextures = [];

    /// <summary>The platform's state as JSON.</summary>
    [JSExport]
    public static string Info()
    {
        WebPlatform platform = Program.Platform;
        IPlatformWindow? window = Program.Events?.Window ?? Program.Host?.Window;
        var json = new Json();
        json.Field("backend", platform.Backend == WebBackend.WebGpu ? "webgpu" : platform.Backend == WebBackend.WebGl ? "webgl" : "none");
        json.Field("reason", platform.BackendReason);
        json.Field("secure", platform.IsSecureContext);
        json.Field("primary", platform.PrimaryModifier == KeyModifiers.Meta ? "meta" : "control");
        json.Field("adapter", platform.Gpu?.AdapterDescription ?? "");
        json.Field("gpuErrors", platform.Gpu?.ErrorCount ?? 0);
        json.Field("gpuLastError", platform.Gpu?.LastError ?? "");
        if (window is not null)
        {
            json.Field("width", window.Size.Width);
            json.Field("height", window.Size.Height);
            json.Field("scale", window.Scale);
            json.Field("pixelWidth", window.PixelSize.Width);
            json.Field("pixelHeight", window.PixelSize.Height);
            json.Field("focused", window.IsFocused);
            if (window is WebWindow web)
            {
                json.Field("canvas", web.CanvasId);
                json.Field("windowBackend", web.Backend == WebBackend.WebGpu ? "webgpu" : "webgl");
                if (web.Renderer is WebGlRenderer gl)
                {
                    json.Field("dualSource", gl.HasDualSourceBlending);
                    json.Field("glRenderer", gl.RendererName);
                    json.Field("contextLost", gl.IsLost);
                }
            }
        }
        json.Field("frames", Program.Events?.Frames ?? 0);
        json.Field("resizes", Program.Events?.Resizes ?? 0);
        json.Field("startedAt", Program.StartedAt);
        return json.ToString();
    }

    /// <summary>The platform's appearance as JSON; the first call starts observing it (each change logs "appearance").</summary>
    [JSExport]
    public static string Appearance()
    {
        WebPlatform platform = Program.Platform;
        if (!s_observing)
        {
            s_observing = true;
            platform.ObserveAppearance(() => Program.Events?.Log("appearance"));
        }
        SystemAppearance a = platform.Appearance;
        var json = new Json();
        json.Field("dark", a.IsDark);
        json.Field("highContrast", a.IsHighContrast);
        json.Field("reducesMotion", a.ReducesMotion);
        json.Field("accent", a.AccentColor is Color c ? Hex(c) : "");
        json.Field("window", a.HighContrastColors is { } p ? Hex(p.Window) : "");
        json.Field("windowText", a.HighContrastColors is { } q ? Hex(q.WindowText) : "");
        json.Field("highlight", a.HighContrastColors is { } r ? Hex(r.Highlight) : "");
        return json.ToString();
    }

    private static bool s_observing;

    private static string Hex(Color c) =>
        ((int)MathF.Round(c.R * 255)).ToString("x2") + ((int)MathF.Round(c.G * 255)).ToString("x2") + ((int)MathF.Round(c.B * 255)).ToString("x2");

    /// <summary>The events recorded since the last call, one per line.</summary>
    [JSExport]
    public static string Events() => Program.Events?.TakeLog() ?? "";

    /// <summary>Asks the window for a frame.</summary>
    [JSExport]
    public static void RequestFrame()
    {
        Program.Events?.Window?.RequestFrame();
        Program.Host?.Window.RequestFrame();
    }

    /// <summary>Draws the event window's scene into its canvas now (the page then reads the canvas in the same task).</summary>
    [JSExport]
    public static void RenderNow()
    {
        EventWindow? window = Program.Events;
        window?.Window?.Renderer.Render(window.BuildScene(), new Color(0.12f, 0.125f, 0.16f, 1));
    }

    /// <summary>Sets the text input state of the event window.</summary>
    [JSExport]
    public static void SetTextInput(bool active, int purpose, double x, double y, double width, double height) =>
        Program.Events?.Window?.SetTextInput(new TextInputState(active, new Rect((float)x, (float)y, (float)width, (float)height), (TextInputPurpose)purpose));

    /// <summary>Sets the cursor of the event window.</summary>
    [JSExport]
    public static void SetCursor(int shape) => Program.Events?.Window?.SetCursor((CursorShape)shape);

    /// <summary>Opens a second window (an in-page window) and returns its canvas id.</summary>
    [JSExport]
    public static string OpenSecondWindow()
    {
        var second = new EventWindow(Program.Platform);
        second.Open(inactive: true);
        return ((WebWindow)second.Window!).CanvasId;
    }

    /// <summary>Closes the event window.</summary>
    [JSExport]
    public static void CloseWindow() => Program.Events?.Window?.Close();

    /// <summary>Ends the application.</summary>
    [JSExport]
    public static void Quit() => Program.Platform.Quit();

    /// <summary>Posts actions from inside a posted action and records the order they run in.</summary>
    [JSExport]
    public static void PostOrder()
    {
        WebPlatform platform = Program.Platform;
        EventWindow? log = Program.Events;
        log?.Log("post-begin");
        platform.Post(() =>
        {
            log?.Log("post 1");
            platform.Post(() => log?.Log("post 3"));
        });
        platform.Post(() => log?.Log("post 2"));
        log?.Log("post-end");
    }

    /// <summary>Destroys the WebGPU device as a GPU reset would.</summary>
    [JSExport]
    public static void SimulateGpuLoss() => Program.Platform.Gpu?.SimulateLoss();

    /// <summary>Throws from a posted action, to check the exception boundary.</summary>
    [JSExport]
    public static void ThrowFromCallback() => Program.Platform.Post(() => throw new InvalidOperationException("Thrown on purpose by the test."));

    /// <summary>The checks that must run inside the WebAssembly process, as JSON.</summary>
    [JSExport]
    public static string RunChecks()
    {
        var json = new Json();
        (List<string> failures, int count) = AbiChecks.Run();
        json.Field("abiCount", count);
        json.Field("abiFailures", string.Join("; ", failures));
        json.Field("frameAllocationBytes", MeasureFrameAllocations());
        json.Field("renderAllocationBytes", MeasureRenderAllocations());
        json.Field("process64", Environment.Is64BitProcess);
        json.Field("pointerSize", IntPtr.Size);
        json.Field("dynamicCode", System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported);
        return json.ToString();
    }

    /// <summary>Managed bytes allocated by 100 frames of the event window (scene building and rendering), after warm-up.</summary>
    private static long MeasureFrameAllocations()
    {
        EventWindow? window = Program.Events;
        if (window?.Window is null)
            return -1;
        IRenderer renderer = window.Window.Renderer;
        var clear = new Color(0.1f, 0.1f, 0.1f, 1);
        for (int i = 0; i < WarmUp; i++)
            renderer.Render(window.BuildScene(), clear);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
            renderer.Render(window.BuildScene(), clear);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>Managed bytes allocated by 100 renders of a scene with quads, sprites and a rounded clip, after warm-up.</summary>
    private static long MeasureRenderAllocations()
    {
        EventWindow? window = Program.Events;
        if (window?.Window is null)
            return -1;
        IRenderer renderer = window.Window.Renderer;
        TextureId texture = renderer.CreateTexture(new PixelSize(16, 16), TextureFormat.Alpha8);
        byte[] coverage = new byte[256];
        coverage.AsSpan().Fill(200);
        renderer.UpdateTexture(texture, 0, 0, 16, 16, coverage);
        var scene = new Scene();
        void Build()
        {
            scene.Clear();
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(10, 10, 200, 200), CornerRadii = new CornerRadii(20, 20, 20, 20) });
            for (int i = 0; i < 50; i++)
            {
                scene.Add(new Quad { Bounds = new Rect(i * 3, i * 2, 40, 30), Background = new Color(1, 0, 0, 0.5f), Clip = clip, CornerRadii = new CornerRadii(4, 4, 4, 4) });
                scene.Add(new MonoSprite { Texture = texture, Bounds = new Rect(i * 4, 100, 16, 16), Source = new Rect(0, 0, 16, 16), Color = new Color(0, 0, 1, 1), Clip = clip });
            }
            scene.Finish();
        }
        var clear = new Color(1, 1, 1, 1);
        for (int i = 0; i < WarmUp; i++)
        {
            Build();
            renderer.Render(scene, clear);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            Build();
            renderer.Render(scene, clear);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        renderer.DestroyTexture(texture);
        return allocated;
    }

    /// <summary>
    /// Replays a scene script from the tests with one renderer, offscreen, and returns the pixels (base64 RGBA,
    /// rows top to bottom, premultiplied), or a message starting with "error:".
    /// </summary>
    /// <remarks>
    /// The script (little-endian): width, height, clear colour (4 floats), operation count, then operations, each a
    /// byte and its data: 1 create texture (host id, width, height, format byte, mipmapped byte), 2 update texture
    /// (host id, x, y, width, height, byte count, bytes), 3 destroy texture (host id), 4 add clip (32 bytes), 5 add
    /// quad (96 bytes), 6 add sprite (64 bytes, texture = host id), 7 add shadow (112 bytes), 8 add underline (64
    /// bytes), 9 add colour sprite (96 bytes, texture = host id), 10 push layer (LayerOptions), 11 pop layer.
    /// Textures persist across calls, per renderer.
    /// </remarks>
    [JSExport]
    public static string Render(string backend, string script)
    {
        try
        {
            IRenderer renderer;
            Dictionary<int, TextureId> textures;
            if (backend == "webgpu")
            {
                WebGpuDevice gpu = Program.Platform.Gpu ?? throw new InvalidOperationException("WebGPU is not active in this page.");
                renderer = s_gpuRenderer ??= WebGpuRenderer.CreateOffscreen(gpu);
                textures = s_gpuTextures;
            }
            else
            {
                renderer = s_glRenderer ??= WebGlRenderer.ForCanvas(Page.GlCanvas(), default, hasSurface: false, out string reason)
                    ?? throw new InvalidOperationException(reason);
                textures = s_glTextures;
            }

            byte[] data = Convert.FromBase64String(script);
            var reader = new Reader(data);
            int width = reader.Int();
            int height = reader.Int();
            var clear = new Color(reader.Float(), reader.Float(), reader.Float(), reader.Float());
            int count = reader.Int();
            var scene = new Scene();
            for (int i = 0; i < count; i++)
            {
                switch (reader.Byte())
                {
                    case 1:
                    {
                        int id = reader.Int();
                        int w = reader.Int();
                        int h = reader.Int();
                        var format = (TextureFormat)reader.Byte();
                        textures[id] = renderer.CreateTexture(new PixelSize(w, h), format, mipmapped: reader.Byte() != 0);
                        break;
                    }
                    case 2:
                    {
                        int id = reader.Int();
                        int x = reader.Int();
                        int y = reader.Int();
                        int w = reader.Int();
                        int h = reader.Int();
                        int bytes = reader.Int();
                        renderer.UpdateTexture(textures[id], x, y, w, h, reader.Bytes(bytes));
                        break;
                    }
                    case 3:
                    {
                        int id = reader.Int();
                        renderer.DestroyTexture(textures[id]);
                        textures.Remove(id);
                        break;
                    }
                    case 4:
                        scene.AddClip(MemoryMarshal.Read<ClipRect>(reader.Bytes(32)));
                        break;
                    case 5:
                        scene.Add(MemoryMarshal.Read<Quad>(reader.Bytes(96)));
                        break;
                    case 6:
                    {
                        MonoSprite sprite = MemoryMarshal.Read<MonoSprite>(reader.Bytes(64));
                        sprite.Texture = textures.TryGetValue((int)sprite.Texture.Value, out TextureId real) ? real : new TextureId(9999);
                        scene.Add(sprite);
                        break;
                    }
                    case 7:
                        scene.Add(MemoryMarshal.Read<ShadowPrimitive>(reader.Bytes(Unsafe.SizeOf<ShadowPrimitive>())));
                        break;
                    case 8:
                        scene.Add(MemoryMarshal.Read<Underline>(reader.Bytes(Unsafe.SizeOf<Underline>())));
                        break;
                    case 9:
                    {
                        PolySprite sprite = MemoryMarshal.Read<PolySprite>(reader.Bytes(Unsafe.SizeOf<PolySprite>()));
                        sprite.Texture = textures.TryGetValue((int)sprite.Texture.Value, out TextureId real) ? real : new TextureId(9999);
                        scene.Add(sprite);
                        break;
                    }
                    case 10:
                        scene.PushLayer(MemoryMarshal.Read<LayerOptions>(reader.Bytes(Unsafe.SizeOf<LayerOptions>())));
                        break;
                    case 11:
                        scene.PopLayer();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown operation.");
                }
            }

            if (width == 0)
                return "";
            scene.Finish();
            byte[] pixels = new byte[width * height * 4];
            renderer.RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
            return scene.Batches.Length.ToString() + "|" + Convert.ToBase64String(pixels);
        }
        catch (Exception e)
        {
            return "error: " + e.GetType().Name + ": " + e.Message;
        }
    }

    /// <summary>
    /// The Direct3D renderer's texture test (TexturesOfBothFormatsCanBeCreatedUpdatedAndDestroyed), run on a web
    /// renderer in the page; returns the failures, empty when there are none.
    /// </summary>
    [JSExport]
    public static string TextureChecks(string backend)
    {
        Render(backend, Convert.ToBase64String(new byte[28]));
        IRenderer? renderer = backend == "webgpu" ? s_gpuRenderer : s_glRenderer;
        if (renderer is null)
            return "no renderer";
        var failures = new List<string>();
        void Expect(bool condition, string what)
        {
            if (!condition)
                failures.Add(what);
        }
        void Throws<T>(Action action, string what) where T : Exception
        {
            try
            {
                action();
                failures.Add(what + ": no exception");
            }
            catch (T e) when (e.GetType() == typeof(T))
            {
            }
            catch (Exception e)
            {
                failures.Add(what + ": " + e.GetType().Name);
            }
        }

        int max = renderer.MaxTextureSize;
        Expect(backend == "webgpu" ? max == 8192 : max >= 2048, "MaxTextureSize " + max.ToString());
        TextureId alpha = renderer.CreateTexture(new PixelSize(3, 5), TextureFormat.Alpha8);
        TextureId rgba = renderer.CreateTexture(new PixelSize(3, 5), TextureFormat.Rgba8);
        Expect(alpha.Value != 0, "alpha id is not zero");
        Expect(alpha != rgba, "ids differ");
        renderer.UpdateTexture(alpha, 0, 0, 3, 5, new byte[15]);
        renderer.UpdateTexture(rgba, 1, 1, 2, 4, new byte[2 * 4 * 4]);
        Throws<ArgumentOutOfRangeException>(() => renderer.UpdateTexture(rgba, 2, 0, 2, 1, new byte[8]), "update outside");
        Throws<ArgumentException>(() => renderer.UpdateTexture(rgba, 0, 0, 2, 1, new byte[7]), "update too short");
        Throws<ArgumentOutOfRangeException>(() => renderer.CreateTexture(new PixelSize(0, 4), TextureFormat.Alpha8), "empty size");
        Throws<ArgumentOutOfRangeException>(() => renderer.CreateTexture(new PixelSize(max + 1, 4), TextureFormat.Alpha8), "too large");
        TextureId largest = renderer.CreateTexture(new PixelSize(max, 1), TextureFormat.Alpha8);
        renderer.DestroyTexture(largest);
        renderer.DestroyTexture(alpha);
        renderer.DestroyTexture(rgba);
        Throws<ArgumentException>(() => renderer.DestroyTexture(alpha), "destroy twice");
        TextureId again = renderer.CreateTexture(new PixelSize(1, 1), TextureFormat.Alpha8);
        Expect(again == alpha || again == rgba || again == largest, "ids are reused");
        renderer.DestroyTexture(again);
        Throws<ArgumentOutOfRangeException>(() => renderer.RenderToPixels(new Scene(), new PixelSize(0, 1), default, new byte[4]), "read-back of no area");
        Throws<ArgumentException>(() => renderer.RenderToPixels(new Scene(), new PixelSize(2, 2), default, new byte[15]), "read-back buffer too short");
        Throws<InvalidOperationException>(() => renderer.Render(new Scene(), default), "Render without a surface");
        return string.Join("; ", failures);
    }

    /// <summary>The maximum texture size of a renderer.</summary>
    [JSExport]
    public static int MaxTextureSize(string backend)
    {
        Render(backend, Convert.ToBase64String(new byte[28]));
        return backend == "webgpu" ? s_gpuRenderer?.MaxTextureSize ?? 0 : s_glRenderer?.MaxTextureSize ?? 0;
    }

    /// <summary>
    /// The Metal renderer's allocation tests of layers (RenderingWithLayersAndBackdropsAllocatesNothingAfterWarmUp and
    /// ABackdropBlurOnTheSurfaceGoesThroughAnIntermediateTarget) on a web renderer: managed bytes allocated by 30
    /// offscreen renders of nested layers with a backdrop blur after warm-up, whether the pooled targets were reused,
    /// and the bytes of 20 renders of a top-level backdrop blur into the event window's canvas, as JSON.
    /// </summary>
    [JSExport]
    public static string LayerChecks(string backend)
    {
        Render(backend, Convert.ToBase64String(new byte[28]));
        IRenderer renderer = (backend == "webgpu" ? (IRenderer?)s_gpuRenderer : s_glRenderer) ?? throw new InvalidOperationException("no renderer");
        var white = new Color(1, 1, 1, 1);
        var scene = new Scene();
        Pattern(scene, 100);
        scene.PushLayer(new LayerOptions { Opacity = 0.7f });
        scene.Add(new Quad { Bounds = new Rect(10, 10, 30, 30), Background = new Color(1, 0, 0, 1) });
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 20, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20, 20, 50, 50), CornerRadii = new CornerRadii(8, 8, 8, 8) } });
        scene.Add(new Quad { Bounds = new Rect(25, 25, 10, 10), Background = new Color(0, 0, 1, 1) });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();
        byte[] pixels = new byte[100 * 100 * 4];
        for (int i = 0; i < 5; i++)
            renderer.RenderToPixels(scene, new PixelSize(100, 100), white, pixels);
        int targets = PooledTargets(renderer);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++)
            renderer.RenderToPixels(scene, new PixelSize(100, 100), white, pixels);
        long offscreen = GC.GetAllocatedBytesForCurrentThread() - before;
        bool reused = targets == PooledTargets(renderer);

        long surface = -1;
        IRenderer? window = Program.Events?.Window?.Renderer;
        if (window is not null && (window is WebGpuRenderer) == (backend == "webgpu"))
        {
            var top = new Scene();
            Pattern(top, 80);
            top.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 5, HasShape = true, Shape = new ClipRect { Bounds = new Rect(10, 10, 50, 40) } });
            top.PopLayer();
            top.Finish();
            for (int i = 0; i < 5; i++)
                window.Render(top, white);
            before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                window.Render(top, white);
            surface = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        var json = new Json();
        json.Field("offscreenBytes", offscreen);
        json.Field("targetsReused", reused);
        json.Field("targets", targets);
        json.Field("surfaceBytes", surface);
        return json.ToString();
    }

    private static int PooledTargets(IRenderer renderer) => renderer switch
    {
        WebGpuRenderer gpu => gpu.PooledTargetCount,
        WebGlRenderer gl => gl.PooledTargetCount,
        _ => -1,
    };

    /// <summary>The Metal layer tests' AddPattern: stripes and squares of colour.</summary>
    private static void Pattern(Scene scene, int size)
    {
        scene.Add(new Quad { Bounds = new Rect(0, 0, size, size), Background = new Color(1, 1, 1, 1) });
        for (int i = 0; i < size / 6; i++)
            scene.Add(new Quad { Bounds = new Rect(i * 6, 0, 2, size), Background = new Color(0.1f, 0.2f, 0.9f, 1) });
        scene.Add(new Quad { Bounds = new Rect(size / 4, size / 3, size / 3, size / 4), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(size / 2, size / 2, size / 3, size / 3), Background = new Color(0.1f, 0.8f, 0.2f, 1), CornerRadii = new CornerRadii(8, 8, 8, 8) });
    }

    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private int _offset;

        public int Int()
        {
            int value = BinaryPrimitives.ReadInt32LittleEndian(_data.Slice(_offset));
            _offset += 4;
            return value;
        }

        public float Float()
        {
            float value = BinaryPrimitives.ReadSingleLittleEndian(_data.Slice(_offset));
            _offset += 4;
            return value;
        }

        public byte Byte() => _data[_offset++];

        public ReadOnlySpan<byte> Bytes(int count)
        {
            ReadOnlySpan<byte> value = _data.Slice(_offset, count);
            _offset += count;
            return value;
        }
    }

    /// <summary>A flat JSON object written by hand (no serializer in the test application either).</summary>
    private sealed class Json
    {
        private readonly StringBuilder _sb = new("{");

        public void Field(string name, string value)
        {
            Name(name);
            _sb.Append('"');
            foreach (char c in value)
            {
                if (c == '"' || c == '\\')
                    _sb.Append('\\').Append(c);
                else if (c < 0x20)
                    _sb.Append("\\u").Append(((int)c).ToString("x4"));
                else
                    _sb.Append(c);
            }
            _sb.Append('"');
        }

        public void Field(string name, bool value)
        {
            Name(name);
            _sb.Append(value ? "true" : "false");
        }

        public void Field(string name, double value)
        {
            Name(name);
            _sb.Append(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private void Name(string name)
        {
            if (_sb.Length > 1)
                _sb.Append(',');
            _sb.Append('"').Append(name).Append("\":");
        }

        public override string ToString() => _sb.ToString() + "}";
    }
}
