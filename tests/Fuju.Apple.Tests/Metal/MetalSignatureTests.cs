using Fuju.Apple.Interop;
using Fuju.Apple.Metal;

namespace Fuju.Apple.Tests.Interop;

// The selectors the renderer added for layers, blurs and mipmaps, checked like the others in SignatureTests.
public sealed unsafe partial class SignatureTests
{
    [TestMethod]
    public void MetalSelectorsOfLayersAndMipmapsMatchTheHeaders()
    {
        List<string> f = [];
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        MetalContext context = MetalContext.Shared;
        nint commandBuffer = Msg.Id(context.CommandQueue, ObjC.Sel("commandBuffer"u8));

        nint blit = Msg.Id(commandBuffer, ObjC.Sel("blitCommandEncoder"u8));
        Check(f, "MTLBlitCommandEncoder", ObjC.object_getClass(blit), "generateMipmapsForTexture:", "v@:@");
        Msg.Void(blit, ObjC.Sel("endEncoding"u8));

        nint descriptor = Msg.Id(ObjC.Class("MTLTextureDescriptor"u8), ObjC.Sel("texture2DDescriptorWithPixelFormat:width:height:mipmapped:"u8), MTL.PixelFormatBGRA8Unorm, (nuint)4, (nuint)4, (byte)0);
        Msg.Void(descriptor, ObjC.Sel("setUsage:"u8), MTL.TextureUsageRenderTarget);
        nint texture = Msg.Id(context.Device, ObjC.Sel("newTextureWithDescriptor:"u8), descriptor);
        nint pass = Msg.Id(ObjC.Class("MTLRenderPassDescriptor"u8), ObjC.Sel("renderPassDescriptor"u8));
        nint attachment = Msg.Id(Msg.Id(pass, ObjC.Sel("colorAttachments"u8)), ObjC.Sel("objectAtIndexedSubscript:"u8), (nuint)0);
        Msg.Void(attachment, ObjC.Sel("setTexture:"u8), texture);
        nint encoder = Msg.Id(commandBuffer, ObjC.Sel("renderCommandEncoderWithDescriptor:"u8), pass);
        Check(f, "MTLRenderCommandEncoder", ObjC.object_getClass(encoder), "setFragmentBytes:length:atIndex:", "v@:^vQQ");
        Msg.Void(encoder, ObjC.Sel("endEncoding"u8));
        ObjC.Release(texture);

        Report(f);
    }
}
