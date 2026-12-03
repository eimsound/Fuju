using System.Runtime.CompilerServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Interop;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// The C# instance structs and the structs of the compiled shaders agree, and the shaders the renderer
/// embeds are the ones whose layouts are checked.
/// </summary>
/// <remarks>
/// fxc has no static assertions, so the shader side is read back from the compiled bytecode through
/// shader reflection (<c>D3DReflect</c>). The renderer embeds bytecode without reflection data; the
/// tests build the same source once more with it kept (<see cref="ReflectedShaderBytecode"/>) and
/// check that the shader code of the two is byte for byte the same.
/// </remarks>
[TestClass]
public sealed unsafe class LayoutTests
{
    private static int Offset<TStruct, TField>(ref TStruct owner, ref TField field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.As<TStruct, byte>(ref owner), ref Unsafe.As<TField, byte>(ref field));

    /// <summary>Byte offsets of the public members of each instance struct, by shader member name.</summary>
    private static Dictionary<string, int> QuadOffsets()
    {
        Quad q = default;
        return new()
        {
            ["order"] = Offset(ref q, ref q.Order),
            ["clip"] = Offset(ref q, ref q.Clip),
            ["bounds"] = Offset(ref q, ref q.Bounds),
            ["background"] = Offset(ref q, ref q.Background),
            ["border_color"] = Offset(ref q, ref q.BorderColor),
            ["corner_radii"] = Offset(ref q, ref q.CornerRadii),
            ["border_widths"] = Offset(ref q, ref q.BorderWidths),
        };
    }

    private static Dictionary<string, int> MonoSpriteOffsets()
    {
        MonoSprite s = default;
        return new()
        {
            ["order"] = Offset(ref s, ref s.Order),
            ["clip"] = Offset(ref s, ref s.Clip),
            // "texture" is a reserved word in HLSL.
            ["texture_id"] = Offset(ref s, ref s.Texture),
            ["bounds"] = Offset(ref s, ref s.Bounds),
            ["color"] = Offset(ref s, ref s.Color),
            ["source"] = Offset(ref s, ref s.Source),
        };
    }

    private static Dictionary<string, int> ClipOffsets()
    {
        ClipRect c = default;
        return new()
        {
            ["bounds"] = Offset(ref c, ref c.Bounds),
            ["corner_radii"] = Offset(ref c, ref c.CornerRadii),
            ["transform"] = Offset(ref c, ref c.Transform),
        };
    }

    private static Dictionary<string, int> UniformOffsets()
    {
        D3D11Renderer.Uniforms u = default;
        return new()
        {
            ["viewport"] = Offset(ref u, ref u.ViewportWidth),
            ["clip_count"] = Offset(ref u, ref u.ClipCount),
            ["origin"] = Offset(ref u, ref u.OriginX),
        };
    }

    private static Dictionary<string, int> ShadowOffsets()
    {
        ShadowPrimitive s = default;
        return new()
        {
            ["order"] = Offset(ref s, ref s.Order),
            ["clip"] = Offset(ref s, ref s.Clip),
            ["inset"] = Offset(ref s, ref s.Inset),
            ["bounds"] = Offset(ref s, ref s.Bounds),
            ["corner_radii"] = Offset(ref s, ref s.CornerRadii),
            ["shape_bounds"] = Offset(ref s, ref s.ShapeBounds),
            ["shape_radii"] = Offset(ref s, ref s.ShapeRadii),
            ["color"] = Offset(ref s, ref s.Color),
            ["sigma"] = Offset(ref s, ref s.Sigma),
        };
    }

    private static Dictionary<string, int> UnderlineOffsets()
    {
        Underline u = default;
        return new()
        {
            ["order"] = Offset(ref u, ref u.Order),
            ["clip"] = Offset(ref u, ref u.Clip),
            ["wavy"] = Offset(ref u, ref u.Wavy),
            ["bounds"] = Offset(ref u, ref u.Bounds),
            ["color"] = Offset(ref u, ref u.Color),
            ["thickness"] = Offset(ref u, ref u.Thickness),
            ["amplitude"] = Offset(ref u, ref u.Amplitude),
            ["wavelength"] = Offset(ref u, ref u.Wavelength),
        };
    }

    private static Dictionary<string, int> PolySpriteOffsets()
    {
        PolySprite p = default;
        return new()
        {
            ["order"] = Offset(ref p, ref p.Order),
            ["clip"] = Offset(ref p, ref p.Clip),
            ["texture_id"] = Offset(ref p, ref p.Texture),
            ["bounds"] = Offset(ref p, ref p.Bounds),
            ["source"] = Offset(ref p, ref p.Source),
            ["corner_radii"] = Offset(ref p, ref p.CornerRadii),
            ["tint"] = Offset(ref p, ref p.Tint),
            ["nearest"] = Offset(ref p, ref p.Nearest),
        };
    }

    private static Dictionary<string, int> PathOffsets()
    {
        PathFill p = default;
        return new()
        {
            ["order"] = Offset(ref p, ref p.Order),
            ["clip"] = Offset(ref p, ref p.Clip),
            ["piece_count"] = Offset(ref p, ref p.PieceCount),
            ["bounds"] = Offset(ref p, ref p.Bounds),
            ["color"] = Offset(ref p, ref p.Color),
            // A renderer's copy holds whether it is a colour path in place of PieceStart, its layer in place of
            // VertexStart, and its offset in place of PaintStart and the word after.
            ["is_color"] = Offset(ref p, ref p.PieceStart),
            ["coverage_layer"] = Offset(ref p, ref p.VertexStart),
            ["coverage_offset"] = Offset(ref p, ref p.PaintStart),
        };
    }

    private static Dictionary<string, int> PathUniformOffsets()
    {
        D3D11Renderer.PathUniforms u = default;
        return new()
        {
            ["coverage_size"] = Offset(ref u, ref u.TargetWidth),
            ["piece_alpha"] = Offset(ref u, ref u.Alpha),
        };
    }

    private static Dictionary<string, int> PathPaintUniformOffsets()
    {
        PathPaintUniforms u = default;
        return new()
        {
            ["paint_kind"] = Offset(ref u, ref u.Kind),
            ["paint_stop_count"] = Offset(ref u, ref u.StopCount),
            ["paint_radius"] = Offset(ref u, ref u.Radius),
            ["paint_layer"] = Offset(ref u, ref u.Layer),
            ["paint_color"] = Offset(ref u, ref u.Color),
            ["paint_map0"] = Offset(ref u, ref u.Map0),
            ["paint_map1"] = Offset(ref u, ref u.Map1),
            ["paint_region"] = Offset(ref u, ref u.RegionX),
            ["paint_shift"] = Offset(ref u, ref u.Shift),
            ["paint_blur"] = Offset(ref u, ref u.Blur),
            ["paint_stop_offsets"] = Offset(ref u, ref u.StopOffsets),
            ["paint_stop_colors"] = Offset(ref u, ref u.StopColors),
        };
    }

    private static Dictionary<string, int> CompositeOffsets()
    {
        LayerComposite c = default;
        return new()
        {
            ["order"] = Offset(ref c, ref c.Order),
            ["clip"] = Offset(ref c, ref c.Clip),
            ["source"] = Offset(ref c, ref c.Source),
            ["bounds"] = Offset(ref c, ref c.Bounds),
            ["corner_radii"] = Offset(ref c, ref c.CornerRadii),
            ["content_bounds"] = Offset(ref c, ref c.ContentBounds),
            ["opacity"] = Offset(ref c, ref c.Opacity),
            ["backdrop_sigma"] = Offset(ref c, ref c.BackdropSigma),
            ["flags"] = Offset(ref c, ref c.Flags),
        };
    }

    private static Dictionary<string, int> CompositeUniformOffsets()
    {
        D3D11Renderer.CompositeUniforms u = default;
        return new()
        {
            ["content_rect"] = Offset(ref u, ref u.ContentX),
            ["backdrop_rect"] = Offset(ref u, ref u.BackdropX),
            ["backdrop_size"] = Offset(ref u, ref u.BackdropWidth),
        };
    }

    private static Dictionary<string, int> BlurUniformOffsets()
    {
        D3D11Renderer.BlurUniforms u = default;
        return new()
        {
            ["source_offset"] = Offset(ref u, ref u.SourceOffsetX),
            ["source_scale"] = Offset(ref u, ref u.SourceScaleX),
            ["inverse_source_size"] = Offset(ref u, ref u.InverseSourceWidth),
            ["direction"] = Offset(ref u, ref u.DirectionX),
            ["tap_count"] = Offset(ref u, ref u.TapCount),
            ["taps"] = Offset(ref u, ref u.Taps[0]),
        };
    }

    private static Dictionary<string, int> FillUniformOffsets() => new() { ["fill_color"] = 0 };

    /// <summary>The stages of the new primitives and passes, with the buffers each reads.</summary>
    private static (string Stage, byte[] Code, string[] Buffers)[] NewStages() =>
    [
        ("shadow_vertex", ReflectedShaderBytecode.ShadowVertex.ToArray(), ["shadows", "clips", "Uniforms"]),
        ("shadow_fragment", ReflectedShaderBytecode.ShadowPixel.ToArray(), ["shadows", "clips", "Uniforms"]),
        ("underline_vertex", ReflectedShaderBytecode.UnderlineVertex.ToArray(), ["underlines", "clips", "Uniforms"]),
        ("underline_fragment", ReflectedShaderBytecode.UnderlinePixel.ToArray(), ["underlines", "clips", "Uniforms"]),
        ("poly_sprite_vertex", ReflectedShaderBytecode.PolySpriteVertex.ToArray(), ["poly_sprites", "clips", "Uniforms"]),
        ("poly_sprite_fragment", ReflectedShaderBytecode.PolySpritePixel.ToArray(), ["poly_sprites", "clips", "Uniforms"]),
        ("path_vertex", ReflectedShaderBytecode.PathVertex.ToArray(), ["paths", "clips", "Uniforms"]),
        ("path_fragment", ReflectedShaderBytecode.PathPixel.ToArray(), ["paths", "clips", "Uniforms"]),
        ("path_coverage_vertex", ReflectedShaderBytecode.PathCoverageVertex.ToArray(), ["PathUniforms"]),
        ("path_cover_fragment", ReflectedShaderBytecode.PathCoverPixel.ToArray(), ["PathUniforms"]),
        ("path_blur_fragment", ReflectedShaderBytecode.PathBlurPixel.ToArray(), ["PathPaintUniforms"]),
        ("path_paint_fragment", ReflectedShaderBytecode.PathPaintPixel.ToArray(), ["PathPaintUniforms"]),
        ("composite_vertex", ReflectedShaderBytecode.CompositeVertex.ToArray(), ["composites", "clips", "Uniforms"]),
        ("composite_fragment", ReflectedShaderBytecode.CompositePixel.ToArray(), ["composites", "clips", "Uniforms", "CompositeUniforms"]),
        ("blur_fragment", ReflectedShaderBytecode.BlurPixel.ToArray(), ["BlurUniforms"]),
        ("downsample_fragment", ReflectedShaderBytecode.DownsamplePixel.ToArray(), ["BlurUniforms"]),
        ("fill_fragment", ReflectedShaderBytecode.FillPixel.ToArray(), ["FillUniforms"]),
    ];

    [TestMethod]
    public void NewInstanceStructsHaveTheSharedLayout()
    {
        Assert.AreEqual(D3D11Renderer.ShadowStride, sizeof(ShadowPrimitive));
        Assert.AreEqual(D3D11Renderer.UnderlineStride, sizeof(Underline));
        Assert.AreEqual(D3D11Renderer.PolySpriteStride, sizeof(PolySprite));
        Assert.AreEqual(D3D11Renderer.PathStride, sizeof(PathFill));
        Assert.AreEqual(16, sizeof(PathPiece));
        Assert.AreEqual(16, sizeof(D3D11Renderer.PathUniforms));
        Assert.AreEqual(432, sizeof(PathPaintUniforms));
        Assert.AreEqual(D3D11Renderer.CompositeStride, sizeof(LayerComposite));
        Assert.AreEqual(48, sizeof(D3D11Renderer.CompositeUniforms));
        Assert.AreEqual(48 + 16 * D3D11Renderer.MaxBlurTaps, sizeof(D3D11Renderer.BlurUniforms));

        // Every four-float member starts at a multiple of 16 bytes (the first 16 bytes are single values).
        foreach (Dictionary<string, int> offsets in new[] { ShadowOffsets(), UnderlineOffsets(), PolySpriteOffsets(), PathOffsets(), CompositeOffsets() })
        {
            foreach ((string name, int offset) in offsets)
            {
                if (offset >= 16 && name is "bounds" or "corner_radii" or "shape_bounds" or "shape_radii" or "color" or "source" or "tint" or "content_bounds")
                    Assert.AreEqual(0, offset % 16, name);
            }
        }
    }

    [TestMethod]
    public void CompiledShadersOfTheNewPrimitivesUseTheCSharpLayouts()
    {
        foreach ((string stage, byte[] code, string[] buffers) in NewStages())
        {
            ID3D11ShaderReflection* reflection = ShaderReflectionLibrary.Reflect(code);
            try
            {
                foreach (string buffer in buffers)
                {
                    (int size, Dictionary<string, int> members) = ReadBuffer(reflection, buffer, stage);
                    (int expectedSize, Dictionary<string, int> expected) = buffer switch
                    {
                        "shadows" => (sizeof(ShadowPrimitive), ShadowOffsets()),
                        "underlines" => (sizeof(Underline), UnderlineOffsets()),
                        "poly_sprites" => (sizeof(PolySprite), PolySpriteOffsets()),
                        "paths" => (sizeof(PathFill), PathOffsets()),
                        "composites" => (sizeof(LayerComposite), CompositeOffsets()),
                        "clips" => (sizeof(ClipRect), ClipOffsets()),
                        "Uniforms" => (sizeof(D3D11Renderer.Uniforms), UniformOffsets()),
                        "CompositeUniforms" => (sizeof(D3D11Renderer.CompositeUniforms), CompositeUniformOffsets()),
                        "PathUniforms" => (sizeof(D3D11Renderer.PathUniforms), PathUniformOffsets()),
                        "PathPaintUniforms" => (sizeof(PathPaintUniforms), PathPaintUniformOffsets()),
                        "FillUniforms" => (16, FillUniformOffsets()),
                        _ => (sizeof(D3D11Renderer.BlurUniforms), BlurUniformOffsets()),
                    };
                    AssertStruct(stage, buffer, expectedSize, expected, size, members);
                }
            }
            finally
            {
                Fuju.Windows.Interop.Com.Release(reflection);
            }
        }
    }

    [TestMethod]
    public void CompiledShadersOfTheNewPrimitivesUseTheRendererRegisters()
    {
        (byte[] Code, (string Name, uint Register)[] Bindings)[] stages =
        [
            (ReflectedShaderBytecode.ShadowPixel.ToArray(), [("shadows", D3D11Renderer.SlotShadows), ("clips", D3D11Renderer.SlotClips), ("Uniforms", D3D11Renderer.RegisterUniforms)]),
            (ReflectedShaderBytecode.UnderlinePixel.ToArray(), [("underlines", D3D11Renderer.SlotUnderlines), ("clips", D3D11Renderer.SlotClips)]),
            (ReflectedShaderBytecode.PolySpriteVertex.ToArray(), [("poly_sprites", D3D11Renderer.SlotPolySprites), ("clips", D3D11Renderer.SlotClips)]),
            (ReflectedShaderBytecode.PolySpritePixel.ToArray(), [("poly_sprites", D3D11Renderer.SlotPolySprites), ("image", D3D11Renderer.SlotImage), ("linear_sampler", 0)]),
            (ReflectedShaderBytecode.PathVertex.ToArray(), [("paths", D3D11Renderer.SlotPaths), ("clips", D3D11Renderer.SlotClips), ("Uniforms", D3D11Renderer.RegisterUniforms)]),
            (ReflectedShaderBytecode.PathPixel.ToArray(), [("paths", D3D11Renderer.SlotPaths), ("clips", D3D11Renderer.SlotClips), ("path_coverage", D3D11Renderer.SlotPathCoverage), ("path_color", D3D11Renderer.SlotPathColor)]),
            (ReflectedShaderBytecode.PathCoverageVertex.ToArray(), [("PathUniforms", D3D11Renderer.RegisterPathUniforms)]),
            (ReflectedShaderBytecode.PathCoverPixel.ToArray(), [("PathUniforms", D3D11Renderer.RegisterPathUniforms)]),
            (ReflectedShaderBytecode.PathBlurPixel.ToArray(), [("path_coverage", D3D11Renderer.SlotPathCoverage), ("PathPaintUniforms", D3D11Renderer.RegisterPathPaintUniforms)]),
            (ReflectedShaderBytecode.PathPaintPixel.ToArray(), [("path_blur", D3D11Renderer.SlotPathBlur), ("PathPaintUniforms", D3D11Renderer.RegisterPathPaintUniforms)]),
            (ReflectedShaderBytecode.CompositePixel.ToArray(), [("composites", D3D11Renderer.SlotComposites), ("image", D3D11Renderer.SlotImage), ("backdrop", D3D11Renderer.SlotBackdrop), ("CompositeUniforms", D3D11Renderer.RegisterCompositeUniforms)]),
            (ReflectedShaderBytecode.BlurPixel.ToArray(), [("image", D3D11Renderer.SlotImage), ("BlurUniforms", D3D11Renderer.RegisterBlurUniforms), ("linear_sampler", 0)]),
            (ReflectedShaderBytecode.DownsamplePixel.ToArray(), [("image", D3D11Renderer.SlotImage), ("BlurUniforms", D3D11Renderer.RegisterBlurUniforms)]),
            (ReflectedShaderBytecode.FillPixel.ToArray(), [("FillUniforms", D3D11Renderer.RegisterFillUniforms)]),
        ];
        AssertBindings(stages);
    }

    [TestMethod]
    public void InstanceStructsHaveTheSharedLayout()
    {
        Assert.AreEqual(96, sizeof(Quad));
        Assert.AreEqual(64, sizeof(MonoSprite));
        Assert.AreEqual(48, sizeof(ClipRect));
        Assert.AreEqual(32, sizeof(D3D11Renderer.Uniforms));
        Assert.AreEqual(D3D11Renderer.QuadStride, sizeof(Quad));
        Assert.AreEqual(D3D11Renderer.MonoSpriteStride, sizeof(MonoSprite));
        Assert.AreEqual(D3D11Renderer.ClipStride, sizeof(ClipRect));

        CollectionAssert.AreEquivalent(
            new Dictionary<string, int> { ["order"] = 0, ["clip"] = 4, ["bounds"] = 16, ["background"] = 32, ["border_color"] = 48, ["corner_radii"] = 64, ["border_widths"] = 80 },
            QuadOffsets());
        CollectionAssert.AreEquivalent(
            new Dictionary<string, int> { ["order"] = 0, ["clip"] = 4, ["texture_id"] = 8, ["bounds"] = 16, ["color"] = 32, ["source"] = 48 },
            MonoSpriteOffsets());
        CollectionAssert.AreEquivalent(new Dictionary<string, int> { ["bounds"] = 0, ["corner_radii"] = 16, ["transform"] = 32 }, ClipOffsets());

        // Every four-float member starts at a multiple of 16 bytes.
        foreach (Dictionary<string, int> offsets in new[] { QuadOffsets(), MonoSpriteOffsets(), ClipOffsets() })
        {
            foreach ((string name, int offset) in offsets)
            {
                if (name is not ("order" or "clip" or "texture_id"))
                    Assert.AreEqual(0, offset % 16, name);
            }
        }
    }

    [TestMethod]
    public void CompiledShadersUseTheCSharpLayouts()
    {
        (string Stage, byte[] Code, string[] Buffers)[] stages =
        [
            ("quad_vertex", ReflectedShaderBytecode.QuadVertex.ToArray(), ["quads", "clips", "Uniforms"]),
            ("quad_fragment", ReflectedShaderBytecode.QuadPixel.ToArray(), ["quads", "clips"]),
            ("mono_sprite_vertex", ReflectedShaderBytecode.MonoSpriteVertex.ToArray(), ["sprites", "clips", "Uniforms"]),
            ("mono_sprite_fragment", ReflectedShaderBytecode.MonoSpritePixel.ToArray(), ["sprites", "clips"]),
        ];

        foreach ((string stage, byte[] code, string[] buffers) in stages)
        {
            ID3D11ShaderReflection* reflection = ShaderReflectionLibrary.Reflect(code);
            try
            {
                foreach (string buffer in buffers)
                {
                    (int size, Dictionary<string, int> members) = ReadBuffer(reflection, buffer, stage);
                    switch (buffer)
                    {
                        case "quads":
                            AssertStruct(stage, buffer, sizeof(Quad), QuadOffsets(), size, members);
                            break;
                        case "sprites":
                            AssertStruct(stage, buffer, sizeof(MonoSprite), MonoSpriteOffsets(), size, members);
                            break;
                        case "clips":
                            AssertStruct(stage, buffer, sizeof(ClipRect), ClipOffsets(), size, members);
                            break;
                        default:
                            AssertStruct(stage, buffer, sizeof(D3D11Renderer.Uniforms), UniformOffsets(), size, members);
                            break;
                    }
                }
            }
            finally
            {
                Fuju.Windows.Interop.Com.Release(reflection);
            }
        }
    }

    [TestMethod]
    public void CompiledShadersUseTheRendererRegisters()
    {
        (byte[] Code, (string Name, uint Register)[] Bindings)[] stages =
        [
            (ReflectedShaderBytecode.QuadVertex.ToArray(), [("quads", D3D11Renderer.SlotQuads), ("clips", D3D11Renderer.SlotClips), ("Uniforms", 0)]),
            (ReflectedShaderBytecode.QuadPixel.ToArray(), [("quads", D3D11Renderer.SlotQuads), ("clips", D3D11Renderer.SlotClips)]),
            (ReflectedShaderBytecode.MonoSpriteVertex.ToArray(), [("sprites", D3D11Renderer.SlotSprites), ("clips", D3D11Renderer.SlotClips), ("Uniforms", 0)]),
            (ReflectedShaderBytecode.MonoSpritePixel.ToArray(), [("sprites", D3D11Renderer.SlotSprites), ("clips", D3D11Renderer.SlotClips), ("mask", D3D11Renderer.SlotMask)]),
        ];
        AssertBindings(stages);
    }

    private static void AssertBindings((byte[] Code, (string Name, uint Register)[] Bindings)[] stages)
    {
        foreach ((byte[] code, (string Name, uint Register)[] bindings) in stages)
        {
            ID3D11ShaderReflection* reflection = ShaderReflectionLibrary.Reflect(code);
            try
            {
                foreach ((string name, uint register) in bindings)
                {
                    D3D11_SHADER_INPUT_BIND_DESC desc;
                    byte[] utf8 = Encoding.ASCII.GetBytes(name + "\0");
                    fixed (byte* p = utf8)
                        Assert.IsTrue(reflection->GetResourceBindingDescByName(p, &desc) >= 0, name + " is bound");
                    Assert.AreEqual(register, desc.BindPoint, name);
                }
            }
            finally
            {
                Fuju.Windows.Interop.Com.Release(reflection);
            }
        }
    }

    [TestMethod]
    public void EmbeddedShadersHaveTheCodeOfTheCheckedOnes()
    {
        (string Stage, byte[] Embedded, byte[] Reflected)[] stages =
        [
            ("quad_vertex", ShaderBytecode.QuadVertex.ToArray(), ReflectedShaderBytecode.QuadVertex.ToArray()),
            ("quad_fragment", ShaderBytecode.QuadPixel.ToArray(), ReflectedShaderBytecode.QuadPixel.ToArray()),
            ("mono_sprite_vertex", ShaderBytecode.MonoSpriteVertex.ToArray(), ReflectedShaderBytecode.MonoSpriteVertex.ToArray()),
            ("mono_sprite_fragment", ShaderBytecode.MonoSpritePixel.ToArray(), ReflectedShaderBytecode.MonoSpritePixel.ToArray()),
            ("shadow_vertex", ShaderBytecode.ShadowVertex.ToArray(), ReflectedShaderBytecode.ShadowVertex.ToArray()),
            ("shadow_fragment", ShaderBytecode.ShadowPixel.ToArray(), ReflectedShaderBytecode.ShadowPixel.ToArray()),
            ("underline_vertex", ShaderBytecode.UnderlineVertex.ToArray(), ReflectedShaderBytecode.UnderlineVertex.ToArray()),
            ("underline_fragment", ShaderBytecode.UnderlinePixel.ToArray(), ReflectedShaderBytecode.UnderlinePixel.ToArray()),
            ("poly_sprite_vertex", ShaderBytecode.PolySpriteVertex.ToArray(), ReflectedShaderBytecode.PolySpriteVertex.ToArray()),
            ("poly_sprite_fragment", ShaderBytecode.PolySpritePixel.ToArray(), ReflectedShaderBytecode.PolySpritePixel.ToArray()),
            ("composite_vertex", ShaderBytecode.CompositeVertex.ToArray(), ReflectedShaderBytecode.CompositeVertex.ToArray()),
            ("composite_fragment", ShaderBytecode.CompositePixel.ToArray(), ReflectedShaderBytecode.CompositePixel.ToArray()),
            ("fullscreen_vertex", ShaderBytecode.FullscreenVertex.ToArray(), ReflectedShaderBytecode.FullscreenVertex.ToArray()),
            ("blur_fragment", ShaderBytecode.BlurPixel.ToArray(), ReflectedShaderBytecode.BlurPixel.ToArray()),
            ("downsample_fragment", ShaderBytecode.DownsamplePixel.ToArray(), ReflectedShaderBytecode.DownsamplePixel.ToArray()),
            ("path_vertex", ShaderBytecode.PathVertex.ToArray(), ReflectedShaderBytecode.PathVertex.ToArray()),
            ("path_fragment", ShaderBytecode.PathPixel.ToArray(), ReflectedShaderBytecode.PathPixel.ToArray()),
            ("path_coverage_vertex", ShaderBytecode.PathCoverageVertex.ToArray(), ReflectedShaderBytecode.PathCoverageVertex.ToArray()),
            ("path_stencil_fragment", ShaderBytecode.PathStencilPixel.ToArray(), ReflectedShaderBytecode.PathStencilPixel.ToArray()),
            ("path_cover_vertex", ShaderBytecode.PathCoverVertex.ToArray(), ReflectedShaderBytecode.PathCoverVertex.ToArray()),
            ("path_cover_fragment", ShaderBytecode.PathCoverPixel.ToArray(), ReflectedShaderBytecode.PathCoverPixel.ToArray()),
            ("path_blur_fragment", ShaderBytecode.PathBlurPixel.ToArray(), ReflectedShaderBytecode.PathBlurPixel.ToArray()),
            ("path_paint_fragment", ShaderBytecode.PathPaintPixel.ToArray(), ReflectedShaderBytecode.PathPaintPixel.ToArray()),
        ];
        foreach ((string stage, byte[] embedded, byte[] reflected) in stages)
        {
            Assert.IsTrue(embedded.Length < reflected.Length, stage + ": the embedded bytecode is the stripped one");
            Assert.IsNull(Chunk(embedded, "RDEF"), stage + ": no reflection data is embedded");
            Assert.IsNotNull(Chunk(reflected, "RDEF"), stage + ": the checked bytecode has reflection data");
            foreach (string chunk in new[] { "SHEX", "ISGN", "OSGN" })
            {
                byte[]? a = Chunk(embedded, chunk);
                byte[]? b = Chunk(reflected, chunk);
                Assert.IsNotNull(a, stage + " has " + chunk);
                CollectionAssert.AreEqual(b, a, stage + ": " + chunk + " differs");
            }
        }
    }

    /// <summary>The contents of one chunk of a DXBC container, or null.</summary>
    private static byte[]? Chunk(byte[] dxbc, string fourCc)
    {
        Assert.AreEqual("DXBC", Encoding.ASCII.GetString(dxbc, 0, 4));
        int count = BitConverter.ToInt32(dxbc, 28);
        for (int i = 0; i < count; i++)
        {
            int offset = BitConverter.ToInt32(dxbc, 32 + i * 4);
            if (Encoding.ASCII.GetString(dxbc, offset, 4) == fourCc)
            {
                int size = BitConverter.ToInt32(dxbc, offset + 4);
                return dxbc.AsSpan(offset + 8, size).ToArray();
            }
        }
        return null;
    }

    private static (int Size, Dictionary<string, int> Members) ReadBuffer(ID3D11ShaderReflection* reflection, string name, string stage)
    {
        byte[] utf8 = Encoding.ASCII.GetBytes(name + "\0");
        ID3D11ShaderReflectionConstantBuffer* buffer;
        fixed (byte* p = utf8)
            buffer = reflection->GetConstantBufferByName(p);
        D3D11_SHADER_BUFFER_DESC desc;
        Assert.IsTrue(buffer->GetDesc(&desc) >= 0, stage + " has no buffer named " + name);

        Dictionary<string, int> members = [];
        if (name is "Uniforms" or "CompositeUniforms" or "BlurUniforms" or "PathUniforms" or "PathPaintUniforms" or "FillUniforms")
        {
            // A constant buffer: its variables are the members.
            for (uint i = 0; i < desc.Variables; i++)
            {
                D3D11_SHADER_VARIABLE_DESC variable;
                Assert.IsTrue(buffer->GetVariableByIndex(i)->GetDesc(&variable) >= 0);
                members[Utf8(variable.Name)] = (int)variable.StartOffset;
            }
            return ((int)desc.Size, members);
        }

        // A structured buffer: one variable, "$Element", of the element's struct type.
        Assert.AreEqual(1u, desc.Variables, name);
        ID3D11ShaderReflectionVariable* element = buffer->GetVariableByIndex(0);
        D3D11_SHADER_VARIABLE_DESC elementDesc;
        Assert.IsTrue(element->GetDesc(&elementDesc) >= 0);
        ID3D11ShaderReflectionType* type = element->GetVariableType();
        D3D11_SHADER_TYPE_DESC typeDesc;
        Assert.IsTrue(type->GetDesc(&typeDesc) >= 0);
        for (uint i = 0; i < typeDesc.Members; i++)
        {
            D3D11_SHADER_TYPE_DESC member;
            Assert.IsTrue(type->GetMemberTypeByIndex(i)->GetDesc(&member) >= 0);
            members[Utf8(type->GetMemberTypeName(i))] = (int)member.Offset;
        }
        return ((int)elementDesc.Size, members);
    }

    private static void AssertStruct(string stage, string buffer, int size, Dictionary<string, int> expected, int actualSize, Dictionary<string, int> actual)
    {
        Assert.AreEqual(size, actualSize, stage + ": " + buffer + " element size");
        foreach ((string member, int offset) in expected)
        {
            Assert.IsTrue(actual.TryGetValue(member, out int shaderOffset), stage + ": the shader struct of " + buffer + " has no member " + member);
            Assert.AreEqual(offset, shaderOffset, stage + ": " + buffer + "." + member);
        }
    }

    private static string Utf8(byte* text) => System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)text) ?? "";
}
