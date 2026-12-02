using Fuju.Graphics;

namespace Fuju.Tests.DamagePixels;

/// <summary>
/// The platform's GPU renderer drawing only what a frame damages (<see cref="IRenderer.Render(Scene, Color, FrameDamage)"/>)
/// over the frame it keeps gives exactly the pixels of drawing the frame whole: random scenes of every primitive kind,
/// layers, backdrop blurs and rounded clips, changed at random frame after frame (textures too), damage worked out by the
/// core's <see cref="DamageTracker"/>. Shared source: each platform test project supplies
/// <see cref="CreateRenderer"/> and <see cref="RenderKept"/> for its renderer.
/// </summary>
[TestClass]
public sealed partial class DamageRenderingTests
{
    private const int Width = 320, Height = 240;

    /// <summary>The platform's offscreen GPU renderer.</summary>
    private static partial IRenderer CreateRenderer();

    /// <summary>Draws a frame into the renderer's kept offscreen frame (whole if <paramref name="damage"/> is empty) and reads it back.</summary>
    private static partial void RenderKept(IRenderer renderer, Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba);

    private enum Kind
    {
        Quad,
        Shadow,
        Glyph,
        Image,
        Wave,
        FadeStart,
        BlurStart,
        ClipStart,
        End,
    }

    private struct Item
    {
        public Kind Kind;
        public Rect Bounds;
        public Color Color;
        public float Radius;
        public float Value; // Border width, sigma, opacity or blur.
        public int Texel; // A sprite's source column in its texture.
    }

    private sealed class World(int seed)
    {
        public readonly Random Random = new(seed);
        public readonly List<Item> Items = [];

        public Color Colour() => new(Random.NextSingle(), Random.NextSingle(), Random.NextSingle(), Random.Next(3) == 0 ? 1 : 0.3f + 0.6f * Random.NextSingle());

        private float Coordinate(float extent) => Random.Next(3) switch
        {
            0 => Random.NextSingle() * extent,
            _ => MathF.Round(Random.NextSingle() * extent),
        };

        public Item Leaf()
        {
            var bounds = new Rect(Coordinate(Width - 20), Coordinate(Height - 20), 4 + Random.Next(90), 4 + Random.Next(70));
            Kind kind = (Kind)Random.Next(5);
            return new Item
            {
                Kind = kind,
                Bounds = kind is Kind.Glyph ? bounds with { Width = 12, Height = 14 } : kind is Kind.Wave ? bounds with { Height = 6 } : bounds,
                Color = Colour(),
                Radius = Random.Next(3) == 0 ? Random.Next(12) : 0,
                Value = kind == Kind.Shadow ? 1 + Random.Next(12) : Random.Next(4) == 0 ? 1 + Random.Next(3) : 0,
                Texel = Random.Next(4) * 16,
            };
        }

        public void Build(int count)
        {
            for (int i = 0; i < count; i++)
                Insert();
        }

        /// <summary>Inserts a leaf, or a group of leaves: faded, blurring its backdrop, or clipped.</summary>
        public void Insert()
        {
            int at = Random.Next(Items.Count + 1);
            int depth = 0;
            for (int i = 0; i < at; i++)
                depth += Items[i].Kind is Kind.FadeStart or Kind.BlurStart or Kind.ClipStart ? 1 : Items[i].Kind == Kind.End ? -1 : 0;
            if (Random.Next(4) != 0 || depth > 1)
            {
                Items.Insert(at, Leaf());
                return;
            }

            Item leaf = Leaf();
            Kind group = (Kind)((int)Kind.FadeStart + Random.Next(3));
            var start = new Item
            {
                Kind = group,
                Bounds = leaf.Bounds with { Width = leaf.Bounds.Width + 30, Height = leaf.Bounds.Height + 20 },
                Radius = Random.Next(10),
                Value = group == Kind.BlurStart ? 2 + Random.Next(14) : 0.3f + 0.6f * Random.NextSingle(),
                Color = new Color(1, 1, 1, 0.3f),
            };
            Items.InsertRange(at, [start, leaf, Leaf(), new Item { Kind = Kind.End }]);
        }

        /// <summary>One random change.</summary>
        public string Mutate()
        {
            if (Items.Count == 0)
            {
                Insert();
                return "add";
            }

            int i = Random.Next(Items.Count);
            Item item = Items[i];
            switch (Random.Next(7))
            {
                case 0:
                    item.Color = Colour();
                    Items[i] = item;
                    return "colour";
                case 1:
                    item.Bounds = item.Bounds.Offset(Random.Next(-12, 13), Random.Next(-12, 13) + (Random.Next(4) == 0 ? 0.5f : 0));
                    Items[i] = item;
                    return "move";
                case 2:
                    Insert();
                    return "add";
                case 3 when item.Kind is not (Kind.FadeStart or Kind.BlurStart or Kind.ClipStart or Kind.End):
                    Items.RemoveAt(i);
                    return "remove";
                case 4 when i + 1 < Items.Count:
                    (Items[i], Items[i + 1]) = (Items[i + 1], Items[i]);
                    return Balanced() ? "swap" : Undo(i);
                case 5:
                    item.Value = item.Kind == Kind.BlurStart ? 2 + Random.Next(14) : item.Kind == Kind.FadeStart ? 0.3f + 0.6f * Random.NextSingle() : item.Value;
                    item.Radius = Random.Next(10);
                    Items[i] = item;
                    return "value";
                default:
                    item.Bounds = item.Bounds with { Width = Math.Max(2, item.Bounds.Width + Random.Next(-20, 21)) };
                    Items[i] = item;
                    return "resize";
            }
        }

        private string Undo(int i)
        {
            (Items[i], Items[i + 1]) = (Items[i + 1], Items[i]);
            return "nothing";
        }

        private bool Balanced()
        {
            int depth = 0;
            foreach (Item item in Items)
            {
                depth += item.Kind is Kind.FadeStart or Kind.BlurStart or Kind.ClipStart ? 1 : item.Kind == Kind.End ? -1 : 0;
                if (depth < 0)
                    return false;
            }

            return depth == 0;
        }

        public Scene Scene(Scene scene, TextureId mask, TextureId image)
        {
            scene.Clear();
            scene.Add(new Quad { Bounds = new Rect(0, 0, Width, Height), Background = new Color(0.95f, 0.95f, 0.96f, 1) });
            var clips = new Stack<uint>();
            var kinds = new Stack<Kind>();
            uint clip = 0;
            foreach (Item item in Items)
            {
                switch (item.Kind)
                {
                    case Kind.Quad:
                        scene.Add(new Quad
                        {
                            Clip = clip,
                            Bounds = item.Bounds,
                            Background = item.Color,
                            BorderColor = Color.Black.WithAlpha(0.7f),
                            BorderWidths = new Edges(item.Value),
                            CornerRadii = new CornerRadii(item.Radius),
                        });
                        break;
                    case Kind.Shadow:
                        scene.Add(new ShadowPrimitive
                        {
                            Clip = clip,
                            Bounds = item.Bounds,
                            CornerRadii = new CornerRadii(item.Radius),
                            ShapeBounds = item.Bounds.Offset(0, 3),
                            ShapeRadii = new CornerRadii(item.Radius),
                            Color = item.Color.WithAlpha(0.4f),
                            Sigma = item.Value,
                        });
                        break;
                    case Kind.Glyph:
                        scene.Add(new MonoSprite { Clip = clip, Bounds = item.Bounds, Texture = mask, Source = new Rect(item.Texel, 0, 12, 14), Color = item.Color });
                        break;
                    case Kind.Image:
                        scene.Add(new PolySprite
                        {
                            Clip = clip,
                            Bounds = item.Bounds,
                            Texture = image,
                            Source = new Rect(item.Texel, 0, 32, 32),
                            Tint = Color.White.WithAlpha(item.Color.A),
                            CornerRadii = new CornerRadii(item.Radius),
                        });
                        break;
                    case Kind.Wave:
                        scene.Add(new Underline { Clip = clip, Bounds = item.Bounds, Color = item.Color, Wavy = 1, Thickness = 1.2f, Amplitude = 1.5f, Wavelength = 6 });
                        break;
                    case Kind.FadeStart:
                        scene.PushLayer(new LayerOptions { Clip = clip, Opacity = item.Value });
                        kinds.Push(item.Kind);
                        break;
                    case Kind.BlurStart:
                        scene.PushLayer(new LayerOptions
                        {
                            Clip = clip,
                            Opacity = 1,
                            BackdropSigma = item.Value,
                            HasShape = true,
                            Shape = new ClipRect { Bounds = item.Bounds, CornerRadii = new CornerRadii(item.Radius) },
                        });
                        scene.Add(new Quad { Clip = clip, Bounds = item.Bounds, Background = item.Color, CornerRadii = new CornerRadii(item.Radius) });
                        kinds.Push(item.Kind);
                        break;
                    case Kind.ClipStart:
                        clips.Push(clip);
                        clip = scene.AddClip(new ClipRect { Bounds = item.Bounds, CornerRadii = new CornerRadii(item.Radius) });
                        kinds.Push(item.Kind);
                        break;
                    case Kind.End:
                        if (kinds.Pop() == Kind.ClipStart)
                            clip = clips.Pop();
                        else
                            scene.PopLayer();
                        break;
                }
            }

            scene.Finish();
            return scene;
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void RandomFramesDrawnOnlyWhereDamagedEqualFullFrames(int seed)
    {
        using IRenderer renderer = CreateRenderer();
        long kept = 0; // The number of the frame the renderer's kept offscreen frame holds.
        Run(seed, 40, renderer, (Scene scene, Color clear, FrameDamage damage, Span<byte> rgba) =>
        {
            if (damage.Frame != 0 && damage.Frame == kept)
                return false;
            if (kept > 0 && damage.TryGetSince(kept, out ReadOnlySpan<PixelRect> rects) && !rects.IsEmpty)
                RenderKept(renderer, scene, new PixelSize(Width, Height), clear, rects, rgba);
            else
                RenderKept(renderer, scene, new PixelSize(Width, Height), clear, default, rgba);
            kept = damage.Frame;
            return true;
        });
    }

    /// <summary>Draws a frame with its damage and copies out what the surface shows after it; false if it drew nothing.</summary>
    private delegate bool Draw(Scene scene, Color clear, FrameDamage damage, Span<byte> rgba);

    private static void Run(int seed, int frames, IRenderer renderer, Draw draw)
    {
        var size = new PixelSize(Width, Height);
        TextureId mask = renderer.CreateTexture(new PixelSize(64, 16), TextureFormat.Alpha8);
        TextureId image = renderer.CreateTexture(new PixelSize(96, 32), TextureFormat.Rgba8Premultiplied);
        var random = new Random(seed * 31);
        byte[] maskTexels = new byte[64 * 16];
        byte[] imageTexels = new byte[96 * 32 * 4];
        random.NextBytes(maskTexels);
        for (int i = 0; i < imageTexels.Length; i += 4)
        {
            byte a = (byte)random.Next(256);
            imageTexels[i] = (byte)(random.Next(256) * a / 255);
            imageTexels[i + 1] = (byte)(random.Next(256) * a / 255);
            imageTexels[i + 2] = (byte)(random.Next(256) * a / 255);
            imageTexels[i + 3] = a;
        }

        renderer.UpdateTexture(mask, 0, 0, 64, 16, maskTexels);
        renderer.UpdateTexture(image, 0, 0, 96, 32, imageTexels);

        var world = new World(seed);
        world.Build(14);
        var damage = new DamageTracker();
        var scene = new Scene();
        byte[] shown = new byte[Width * Height * 4];
        byte[] full = new byte[Width * Height * 4];
        int partial = 0;
        Color clear = Color.White;
        for (int frame = 0; frame < frames; frame++)
        {
            string what = $"seed {seed}, frame {frame}: ";
            int changes = 1 + world.Random.Next(3);
            for (int c = 0; c < changes; c++)
                what += world.Mutate() + "; ";
            if (world.Random.Next(5) == 0)
            {
                // Texels change under some sprites: a glyph slot redrawn, an image updated in place.
                byte[] slot = new byte[12 * 14];
                world.Random.NextBytes(slot);
                int column = world.Random.Next(4) * 16;
                renderer.UpdateTexture(mask, column, 0, 12, 14, slot);
                damage.TextureChanged(mask, new PixelRect(column, 0, 12, 14));
                what += "glyph texels; ";
            }

            world.Scene(scene, mask, image);
            if (damage.Compute(scene, size, clear) == DamageKind.Partial)
                partial++;
            draw(scene, clear, new FrameDamage(damage), shown);

            renderer.RenderToPixels(scene, size, clear, full);
            for (int i = 0; i < full.Length; i++)
            {
                if (full[i] != shown[i])
                {
                    int pixel = i / 4;
                    Assert.Fail($"{what}the pixel at ({pixel % Width}, {pixel / Width}) channel {i % 4} is {shown[i]} drawn where damaged and {full[i]} drawn whole");
                }
            }
        }

        Assert.IsTrue(partial > frames / 2, "most frames changed only some rectangles: " + partial);
    }
}
