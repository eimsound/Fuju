using System.Runtime.CompilerServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// The C# instance structs, the shader structs and the hand-written native structs agree.
/// </summary>
/// <remarks>
/// The shader side states the same offsets in static assertions, which fail the shader build. These
/// tests check the C# side, and then read the layout the Metal compiler actually produced back
/// through pipeline reflection, so the two sides are compared with each other rather than each with
/// a copy of the numbers.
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
            ["texture"] = Offset(ref s, ref s.Texture),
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
            ["transform_offset"] = Offset(ref c, ref c.Transform.OffsetX),
            ["shape"] = Offset(ref c, ref c.Shape),
            ["frame"] = Offset(ref c, ref c.Frame),
            ["frame_offset"] = Offset(ref c, ref c.Frame.OffsetX),
            ["outer"] = Offset(ref c, ref c.Outer),
        };
    }

    private static Dictionary<string, int> UniformOffsets()
    {
        MetalRenderer.Uniforms u = default;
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

    private static Dictionary<string, int> PolySpriteOffsets()
    {
        PolySprite p = default;
        return new()
        {
            ["order"] = Offset(ref p, ref p.Order),
            ["clip"] = Offset(ref p, ref p.Clip),
            ["texture"] = Offset(ref p, ref p.Texture),
            ["bounds"] = Offset(ref p, ref p.Bounds),
            ["source"] = Offset(ref p, ref p.Source),
            ["corner_radii"] = Offset(ref p, ref p.CornerRadii),
            ["tint"] = Offset(ref p, ref p.Tint),
            ["nearest"] = Offset(ref p, ref p.Nearest),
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
            ["backdrop_sigma"] = Offset(ref c, ref c.BackdropReach),
            ["flags"] = Offset(ref c, ref c.Flags),
        };
    }

    private static Dictionary<string, int> CompositeUniformOffsets()
    {
        MetalRenderer.CompositeUniforms u = default;
        return new()
        {
            ["content_rect"] = Offset(ref u, ref u.ContentX),
            ["backdrop_rect"] = Offset(ref u, ref u.BackdropX),
            ["backdrop_size"] = Offset(ref u, ref u.BackdropWidth),
            ["mask_offset"] = Offset(ref u, ref u.MaskOffsetX),
            ["mask_layer"] = Offset(ref u, ref u.MaskLayer),
        };
    }

    private static Dictionary<string, int> BlurUniformOffsets()
    {
        MetalRenderer.BlurUniforms u = default;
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

    [TestMethod]
    public void TheRendererStridesAreTheStructSizes()
    {
        // The strides the renderer sizes its buffers with: a stale one reads every entry after the first from the wrong place.
        Assert.AreEqual(MetalRenderer.QuadStride, Unsafe.SizeOf<Quad>(), "quads");
        Assert.AreEqual(MetalRenderer.MonoSpriteStride, Unsafe.SizeOf<MonoSprite>(), "mono sprites");
        Assert.AreEqual(MetalRenderer.ShadowStride, Unsafe.SizeOf<ShadowPrimitive>(), "shadows");
        Assert.AreEqual(MetalRenderer.UnderlineStride, Unsafe.SizeOf<Underline>(), "underlines");
        Assert.AreEqual(MetalRenderer.PolySpriteStride, Unsafe.SizeOf<PolySprite>(), "colour sprites");
        Assert.AreEqual(MetalRenderer.CompositeStride, Unsafe.SizeOf<LayerComposite>(), "composites");
        Assert.AreEqual(MetalRenderer.ClipStride, Unsafe.SizeOf<ClipRect>(), "clips");
        Assert.AreEqual(MetalRenderer.PathStride, Unsafe.SizeOf<PathFill>(), "paths");
    }

    [TestMethod]
    public void CompiledShadersOfTheNewPrimitivesUseTheCSharpLayouts()
    {
        Dictionary<string, (int Size, Dictionary<string, int> Members)> structs = [];
        CollectBufferStructs("shadow_vertex\0"u8, "shadow_fragment\0"u8, structs);
        CollectBufferStructs("underline_vertex\0"u8, "underline_fragment\0"u8, structs);
        CollectBufferStructs("poly_sprite_vertex\0"u8, "poly_sprite_fragment\0"u8, structs);
        CollectBufferStructs("path_vertex\0"u8, "path_fragment\0"u8, structs);
        CollectBufferStructs("composite_vertex\0"u8, "composite_fragment\0"u8, structs);
        CollectBufferStructs("fullscreen_vertex\0"u8, "blur_fragment\0"u8, structs);

        AssertStruct(structs, "shadows", sizeof(ShadowPrimitive), ShadowOffsets());
        AssertStruct(structs, "underlines", sizeof(Underline), UnderlineOffsets());
        AssertStruct(structs, "poly_sprites", sizeof(PolySprite), PolySpriteOffsets());
        AssertStruct(structs, "paths", sizeof(PathFill), PathOffsets());
        AssertStruct(structs, "composites", sizeof(LayerComposite), CompositeOffsets());
        AssertStruct(structs, "clips", sizeof(ClipRect), ClipOffsets());
        AssertStruct(structs, "uniforms", sizeof(MetalRenderer.Uniforms), UniformOffsets());
        AssertStruct(structs, "layer", sizeof(MetalRenderer.CompositeUniforms), CompositeUniformOffsets());
        AssertStruct(structs, "blur", sizeof(MetalRenderer.BlurUniforms), BlurUniformOffsets());
    }

    [TestMethod]
    public void CompiledShadersUseTheCSharpLayouts()
    {
        Dictionary<string, (int Size, Dictionary<string, int> Members)> structs = [];
        CollectBufferStructs("quad_vertex\0"u8, "quad_fragment\0"u8, structs);
        CollectBufferStructs("mono_sprite_vertex\0"u8, "mono_sprite_fragment\0"u8, structs);

        AssertStruct(structs, "quads", sizeof(Quad), QuadOffsets());
        AssertStruct(structs, "sprites", sizeof(MonoSprite), MonoSpriteOffsets());
        AssertStruct(structs, "clips", sizeof(ClipRect), ClipOffsets());
        AssertStruct(structs, "uniforms", sizeof(MetalRenderer.Uniforms), UniformOffsets());
    }

    private static void AssertStruct(Dictionary<string, (int Size, Dictionary<string, int> Members)> structs, string binding, int size, Dictionary<string, int> expected)
    {
        Assert.IsTrue(structs.TryGetValue(binding, out (int Size, Dictionary<string, int> Members) actual), "the shaders have no buffer named " + binding);
        Assert.AreEqual(size, actual.Size, binding + ": element size");
        foreach ((string member, int offset) in expected)
        {
            Assert.IsTrue(actual.Members.TryGetValue(member, out int shaderOffset), binding + ": the shader struct has no member " + member);
            Assert.AreEqual(offset, shaderOffset, binding + "." + member);
        }
    }

    private static readonly nint SelCount = ObjC.Sel("count"u8);
    private static readonly nint SelObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
    private static readonly nint SelName = ObjC.Sel("name"u8);
    private static readonly nint SelType = ObjC.Sel("type"u8);
    private static readonly nint SelBufferStructType = ObjC.Sel("bufferStructType"u8);
    private static readonly nint SelBufferDataSize = ObjC.Sel("bufferDataSize"u8);
    private static readonly nint SelMembers = ObjC.Sel("members"u8);
    private static readonly nint SelOffset = ObjC.Sel("offset"u8);

    /// <summary>Reads the buffer bindings of one pipeline through <c>MTLRenderPipelineReflection</c>.</summary>
    private static void CollectBufferStructs(ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment, Dictionary<string, (int, Dictionary<string, int>)> structs)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        MetalContext context = MetalContext.Shared;
        nint descriptor = context.NewPipelineDescriptor(vertex, fragment, "reflection"u8);
        nint reflection = 0;
        nint error = 0;
        const nuint argumentAndBufferTypeInfo = 1 | 2; // MTLPipelineOptionArgumentInfo | MTLPipelineOptionBufferTypeInfo
        nint pipeline = MetalMsg.Id(context.Device, MetalContext.Sel.NewRenderPipelineStateWithDescriptorOptionsReflectionError,
            descriptor, argumentAndBufferTypeInfo, &reflection, &error);
        ObjC.Release(descriptor);
        Assert.AreNotEqual((nint)0, pipeline, Foundation.Describe(error));
        Assert.AreNotEqual((nint)0, reflection);

        foreach (ReadOnlySpan<byte> property in new[] { "vertexBindings\0"u8.ToArray(), "fragmentBindings\0"u8.ToArray() })
        {
            nint bindings = Msg.Id(reflection, ObjC.Sel(property));
            nuint count = Msg.UInt(bindings, SelCount);
            for (nuint i = 0; i < count; i++)
            {
                nint binding = Msg.Id(bindings, SelObjectAtIndex, i);
                if (Msg.Int(binding, SelType) != 0) // MTLBindingTypeBuffer
                    continue;
                string name = Foundation.ToManaged(Msg.Id(binding, SelName))!;
                nint structType = Msg.Id(binding, SelBufferStructType);
                if (structType == 0)
                    continue;
                int size = (int)Msg.UInt(binding, SelBufferDataSize);
                Dictionary<string, int> members = [];
                nint memberArray = Msg.Id(structType, SelMembers);
                nuint memberCount = Msg.UInt(memberArray, SelCount);
                for (nuint m = 0; m < memberCount; m++)
                {
                    nint member = Msg.Id(memberArray, SelObjectAtIndex, m);
                    members[Foundation.ToManaged(Msg.Id(member, SelName))!] = (int)Msg.UInt(member, SelOffset);
                }

                if (structs.TryGetValue(name, out (int Size, Dictionary<string, int> Members) existing))
                {
                    Assert.AreEqual(existing.Size, size, name + " differs between stages");
                    CollectionAssert.AreEquivalent(existing.Members, members, name + " differs between stages");
                }
                structs[name] = (size, members);
            }
        }

        ObjC.Release(pipeline); // The reflection object is autoreleased.
    }
}
