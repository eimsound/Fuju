using System.Text;
using System.Text.RegularExpressions;
using Fuju.Graphics;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// The struct layouts the shaders read match the C# structs the renderer uploads. WGSL has no static assertions and
/// wgpu's C interface no shader reflection, so the test lays out the shader's own struct declarations (the embedded
/// source the GPU compiles) by WGSL's alignment rules and compares every member's offset with the C# side.
/// </summary>
[TestClass]
public sealed unsafe partial class LayoutTests
{
    private sealed record Member(string Name, int Offset, int Size);

    private static string Source(ReadOnlySpan<byte> utf8) => Encoding.UTF8.GetString(utf8);

    /// <summary>WGSL's (size, alignment) of a member type the shaders use.</summary>
    private static (int Size, int Align) TypeLayout(string type)
    {
        // A fixed-size array: the element's stride (its size rounded up to its alignment) times the count.
        Match array = Regex.Match(type, @"^array<(?<element>[\w<>]+), (?<count>\d+)>$");
        if (array.Success)
        {
            (int size, int align) = TypeLayout(array.Groups["element"].Value);
            int stride = (size + align - 1) / align * align;
            return (stride * int.Parse(array.Groups["count"].Value), align);
        }
        return type switch
        {
            "u32" or "i32" or "f32" => (4, 4),
            "vec2<f32>" or "vec2<u32>" => (8, 8),
            "vec4<f32>" or "vec4<u32>" or "vec4<i32>" => (16, 16),
            _ => throw new InvalidOperationException("No layout rule for " + type),
        };
    }

    /// <summary>The members of a struct declared in the shader source, laid out by WGSL's rules, and the struct's size.</summary>
    private static (List<Member> Members, int Size) Layout(string source, string name)
    {
        Match declaration = Regex.Match(source, @"struct " + name + @" \{(?<body>[^}]*)\}");
        Assert.IsTrue(declaration.Success, "struct " + name + " is declared in the shader");
        List<Member> members = [];
        int offset = 0;
        int align = 1;
        foreach (Match m in Regex.Matches(declaration.Groups["body"].Value, @"(?<name>\w+)\s*:\s*(?<type>array<[\w<>]+, \d+>|[\w<>]+)\s*,"))
        {
            (int size, int memberAlign) = TypeLayout(m.Groups["type"].Value);
            offset = (offset + memberAlign - 1) / memberAlign * memberAlign;
            members.Add(new Member(m.Groups["name"].Value, offset, size));
            offset += size;
            align = Math.Max(align, memberAlign);
        }
        return (members, (offset + align - 1) / align * align);
    }

    private static void AssertLayout(string source, string name, int csharpSize, params (string Member, int Offset)[] csharp)
    {
        (List<Member> members, int size) = Layout(source, name);
        Assert.AreEqual(csharpSize, size, name + ": size");
        Assert.AreEqual(csharp.Length, members.Count, name + ": member count");
        for (int i = 0; i < csharp.Length; i++)
        {
            Assert.AreEqual(csharp[i].Member, members[i].Name, name + ": member " + i);
            Assert.AreEqual(csharp[i].Offset, members[i].Offset, name + "." + members[i].Name + ": offset");
        }
    }

    private static int At(void* owner, void* field) => (int)((byte*)field - (byte*)owner);

    [TestMethod]
    public void TheShaderStructsMatchTheCSharpStructs()
    {
        string source = Source(ShaderSource.Common);
        Quad quad = default;
        uint* q = (uint*)&quad;
        AssertLayout(source, "Quad", sizeof(Quad),
            ("order", At(&quad, &quad.Order)), ("clip", At(&quad, &quad.Clip)), ("reserved0", At(&quad, q + 2)), ("reserved1", At(&quad, q + 3)),
            ("bounds", At(&quad, &quad.Bounds)), ("background", At(&quad, &quad.Background)), ("border_color", At(&quad, &quad.BorderColor)),
            ("corner_radii", At(&quad, &quad.CornerRadii)), ("border_widths", At(&quad, &quad.BorderWidths)));

        MonoSprite sprite = default;
        uint* s = (uint*)&sprite;
        AssertLayout(source, "MonoSprite", sizeof(MonoSprite),
            ("order", At(&sprite, &sprite.Order)), ("clip", At(&sprite, &sprite.Clip)), ("texture_id", At(&sprite, &sprite.Texture)),
            ("reserved0", At(&sprite, s + 3)), ("bounds", At(&sprite, &sprite.Bounds)), ("color", At(&sprite, &sprite.Color)),
            ("source", At(&sprite, &sprite.Source)));

        ClipRect clip = default;
        AssertLayout(source, "ClipRect", sizeof(ClipRect),
            ("bounds", At(&clip, &clip.Bounds)), ("corner_radii", At(&clip, &clip.CornerRadii)), ("transform", At(&clip, &clip.Transform)),
            ("transform_offset", At(&clip, &clip.Transform.OffsetX)), ("shape", At(&clip, &clip.Shape)), ("frame", At(&clip, &clip.Frame)),
            ("frame_offset", At(&clip, &clip.Frame.OffsetX)), ("outer", At(&clip, &clip.Outer)), ("reserved0", At(&clip, &clip.Outer + 1)),
            ("reserved1", At(&clip, &clip.Outer + 2)), ("reserved2", At(&clip, &clip.Outer + 3)));

        WgpuRenderer.Uniforms uniforms = default;
        AssertLayout(source, "Uniforms", sizeof(WgpuRenderer.Uniforms),
            ("viewport", At(&uniforms, &uniforms.ViewportWidth)), ("clip_count", At(&uniforms, &uniforms.ClipCount)), ("reserved", At(&uniforms, &uniforms.Reserved)),
            ("origin", At(&uniforms, &uniforms.OriginX)), ("reserved1", At(&uniforms, &uniforms.Reserved1)));

        Assert.AreEqual(WgpuRenderer.QuadStride, sizeof(Quad));
        Assert.AreEqual(WgpuRenderer.MonoSpriteStride, sizeof(MonoSprite));
        Assert.AreEqual(WgpuRenderer.ClipStride, sizeof(ClipRect));
    }

    [TestMethod]
    public void TheShaderStructsOfTheNewPrimitivesAndPassesMatchTheCSharpStructs()
    {
        string source = Source(ShaderSource.Common);

        ShadowPrimitive shadow = default;
        uint* sh = (uint*)&shadow;
        AssertLayout(source, "Shadow", sizeof(ShadowPrimitive),
            ("order", At(&shadow, &shadow.Order)), ("clip", At(&shadow, &shadow.Clip)), ("layer", At(&shadow, sh + 2)), ("inset", At(&shadow, &shadow.Inset)),
            ("bounds", At(&shadow, &shadow.Bounds)), ("corner_radii", At(&shadow, &shadow.CornerRadii)), ("shape_bounds", At(&shadow, &shadow.ShapeBounds)),
            ("shape_radii", At(&shadow, &shadow.ShapeRadii)), ("color", At(&shadow, &shadow.Color)), ("sigma", At(&shadow, &shadow.Sigma)),
            ("reserved0", 100), ("reserved1", 104), ("reserved2", 108));

        Underline underline = default;
        uint* u = (uint*)&underline;
        AssertLayout(source, "Underline", sizeof(Underline),
            ("order", At(&underline, &underline.Order)), ("clip", At(&underline, &underline.Clip)), ("wavy", At(&underline, &underline.Wavy)), ("layer", At(&underline, u + 3)),
            ("bounds", At(&underline, &underline.Bounds)), ("color", At(&underline, &underline.Color)), ("thickness", At(&underline, &underline.Thickness)),
            ("amplitude", At(&underline, &underline.Amplitude)), ("wavelength", At(&underline, &underline.Wavelength)), ("reserved0", 60));

        PolySprite sprite = default;
        uint* p = (uint*)&sprite;
        AssertLayout(source, "PolySprite", sizeof(PolySprite),
            ("order", At(&sprite, &sprite.Order)), ("clip", At(&sprite, &sprite.Clip)), ("texture_id", At(&sprite, &sprite.Texture)), ("layer", At(&sprite, p + 3)),
            ("bounds", At(&sprite, &sprite.Bounds)), ("source", At(&sprite, &sprite.Source)), ("corner_radii", At(&sprite, &sprite.CornerRadii)),
            ("tint", At(&sprite, &sprite.Tint)), ("nearest", At(&sprite, &sprite.Nearest)), ("orientation", At(&sprite, &sprite.Orientation)), ("alpha", At(&sprite, &sprite.Alpha)),
            ("reserved0", 92));

        LayerComposite composite = default;
        uint* c = (uint*)&composite;
        AssertLayout(source, "LayerComposite", sizeof(LayerComposite),
            ("order", At(&composite, &composite.Order)), ("clip", At(&composite, &composite.Clip)), ("layer", At(&composite, c + 2)), ("source", At(&composite, &composite.Source)),
            ("bounds", At(&composite, &composite.Bounds)), ("corner_radii", At(&composite, &composite.CornerRadii)), ("content_bounds", At(&composite, &composite.ContentBounds)),
            ("opacity", At(&composite, &composite.Opacity)), ("backdrop_sigma", At(&composite, &composite.BackdropReach)), ("flags", At(&composite, &composite.Flags)), ("reserved0", At(&composite, &composite.Effect)));

        PathFill path = default;
        uint* pf = (uint*)&path;
        AssertLayout(source, "PathFill", sizeof(PathFill),
            ("order", At(&path, &path.Order)), ("clip", At(&path, &path.Clip)), ("piece_count", At(&path, &path.PieceCount)), ("layer", At(&path, pf + 3)),
            ("bounds", At(&path, &path.Bounds)), ("color", At(&path, &path.Color)),
            // A renderer's copy holds whether it is a colour path in place of PieceStart, its layer in place of
            // VertexStart, and its offset in place of PaintStart and the word after.
            ("is_color", At(&path, &path.PieceStart)), ("coverage_layer", At(&path, &path.VertexStart)),
            ("coverage_offset", At(&path, &path.PaintStart)));

        PathPaintUniforms paint = default;
        AssertLayout(source, "PathPaintUniforms", sizeof(PathPaintUniforms),
            ("kind", At(&paint, &paint.Kind)), ("stop_count", At(&paint, &paint.StopCount)), ("radius", At(&paint, &paint.Radius)),
            ("layer", At(&paint, &paint.Layer)), ("color", At(&paint, &paint.Color)), ("map0", At(&paint, &paint.Map0)), ("map1", At(&paint, &paint.Map1)),
            ("region", At(&paint, &paint.RegionX)), ("shift", At(&paint, &paint.Shift)), ("blur", At(&paint, &paint.Blur)),
            ("stop_offsets", At(&paint, &paint.StopOffsets)), ("stop_colors", At(&paint, &paint.StopColors)));

        WgpuRenderer.CompositeUniforms layer = default;
        AssertLayout(source, "CompositeUniforms", sizeof(WgpuRenderer.CompositeUniforms),
            ("content_rect", At(&layer, &layer.ContentX)), ("backdrop_rect", At(&layer, &layer.BackdropX)), ("backdrop_size", At(&layer, &layer.BackdropWidth)),
            ("mask_offset", At(&layer, &layer.MaskOffsetX)), ("mask_layer", At(&layer, &layer.MaskLayer)), ("flip_y", At(&layer, &layer.FlipY)),
            ("reserved", At(&layer, &layer.Reserved1)));

        WgpuRenderer.BlurUniforms blur = default;
        AssertLayout(source, "BlurUniforms", sizeof(WgpuRenderer.BlurUniforms),
            ("source_offset", At(&blur, &blur.SourceOffsetX)), ("source_scale", At(&blur, &blur.SourceScaleX)), ("inverse_source_size", At(&blur, &blur.InverseSourceWidth)),
            ("direction", At(&blur, &blur.DirectionX)), ("tap_count", At(&blur, &blur.TapCount)), ("reserved0", At(&blur, &blur.Reserved0)),
            ("reserved1", At(&blur, &blur.Reserved1)), ("reserved2", At(&blur, &blur.Reserved2)), ("taps", At(&blur, &blur.Taps[0])));
        StringAssert.Contains(source, "const max_blur_taps: u32 = " + WgpuRenderer.MaxBlurTaps + "u;");
        StringAssert.Contains(source, "taps: array<vec4<f32>, " + WgpuRenderer.MaxBlurTaps + ">,");

        Assert.AreEqual(WgpuRenderer.ShadowStride, sizeof(ShadowPrimitive));
        Assert.AreEqual(WgpuRenderer.UnderlineStride, sizeof(Underline));
        Assert.AreEqual(WgpuRenderer.PolySpriteStride, sizeof(PolySprite));
        Assert.AreEqual(WgpuRenderer.CompositeStride, sizeof(LayerComposite));
        Assert.AreEqual(WgpuRenderer.PathStride, sizeof(PathFill));
    }

    [TestMethod]
    public void TheDataTextureLayoutMatchesTheRenderer()
    {
        // Each struct occupies size / 16 texels of 16 bytes, starting at index * (size / 16), in rows of texels_per_row.
        string texels = Source(ShaderSource.TexelAccess);
        Match perRow = Regex.Match(texels, @"const texels_per_row: u32 = (\d+)u;");
        Assert.IsTrue(perRow.Success, "texels_per_row is declared");
        Assert.AreEqual(WgpuRenderer.TexelsPerRow, int.Parse(perRow.Groups[1].Value));
        StringAssert.Contains(texels, "let base = index * " + sizeof(Quad) / 16 + "u;", "load_quad's stride");
        StringAssert.Contains(texels, "let base = index * " + sizeof(MonoSprite) / 16 + "u;", "load_sprite's stride");
        StringAssert.Contains(texels, "let base = index * " + sizeof(ClipRect) / 16 + "u;", "load_clip's stride");
        foreach ((string function, int size) in new[] { ("load_shadow", sizeof(ShadowPrimitive)), ("load_underline", sizeof(Underline)), ("load_poly_sprite", sizeof(PolySprite)), ("load_composite", sizeof(LayerComposite)), ("load_path", sizeof(PathFill)) })
        {
            Match body = Regex.Match(texels, "fn " + function + @"\(index: u32\) -> \w+ \{\s*let base = index \* (\d+)u;");
            Assert.IsTrue(body.Success, function + " is declared");
            Assert.AreEqual(size / 16, int.Parse(body.Groups[1].Value), function + "'s stride");
        }
    }
}
