using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// How <see cref="D3D11Renderer"/> imports the shared NV12 and YUY2 textures of a camera or a decoder: converted when
/// they are imported or replaced, to what <see cref="SoftwareRenderer"/> draws from the same samples written to a video texture.
/// </summary>
[TestClass]
public sealed unsafe class D3D11ExternalYuvTests
{
    private const int Size = 32;

    // Even, as the formats require.
    private const int Width = 14, Height = 10;

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ASharedNv12OrYuy2TextureIsConvertedWhenImportedOrReplacedFromAPool(string adapter)
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(adapter);
        using var reference = new SoftwareRenderer();
        var colorimetry = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Limited);
        foreach (ExternalTexturePixelFormat format in new[] { ExternalTexturePixelFormat.Nv12, ExternalTexturePixelFormat.Yuy2 })
        {
            var textures = new void*[3];
            var handles = new nint[3];
            byte[][] samples = new byte[3][];
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    samples[i] = Samples(format, i + 1);
                    textures[i] = CreateShared((void*)renderer.NativeDevice.Handle, format, samples[i], out handles[i]);
                }

                TextureId texture = renderer.ImportExternalTexture(Describe(handles[0], format, colorimetry));
                Check(renderer, reference, texture, format, samples[0], colorimetry, "imported");

                // A pool of three: each is opened once, and found again after; the same one again converts it again.
                foreach (int i in new[] { 1, 2, 0, 1, 1, 2, 0 })
                {
                    renderer.ReplaceExternalTexture(texture, Describe(handles[i], format, colorimetry));
                    Check(renderer, reference, texture, format, samples[i], colorimetry, $"replaced by surface {i}");
                }

                renderer.DestroyTexture(texture);
            }
            finally
            {
                for (int i = 0; i < 3; i++)
                    Com.Release(textures[i]);
            }
        }
    }

    private static ExternalTextureDescriptor Describe(nint handle, ExternalTexturePixelFormat format, VideoColorimetry colorimetry) =>
        new(ExternalTextureKind.D3D11SharedHandle, handle, Width, Height, format, colorimetry: colorimetry);

    /// <summary>Samples over the range of a limited-range video, no two alike: NV12's planes one after the other, or YUY2's pairs.</summary>
    private static byte[] Samples(ExternalTexturePixelFormat format, int seed)
    {
        int length = format == ExternalTexturePixelFormat.Nv12 ? Width * Height * 3 / 2 : Width * 2 * Height;
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++)
            data[i] = (byte)(16 + ((i * 53 + (i / Width) * 91 + seed * 37 + 11) % 220));
        return data;
    }

    /// <summary>A shared texture holding the samples, and its legacy shared handle.</summary>
    private static void* CreateShared(void* device, ExternalTexturePixelFormat format, byte[] samples, out nint handle)
    {
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = Width,
            Height = Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = format == ExternalTexturePixelFormat.Nv12 ? D3D.DXGI_FORMAT_NV12 : D3D.DXGI_FORMAT_YUY2,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE,
            MiscFlags = D3D.D3D11_RESOURCE_MISC_SHARED,
        };
        void* texture = null;
        fixed (byte* bytes = samples)
        {
            D3D11_SUBRESOURCE_DATA data = new() { SysMem = bytes, SysMemPitch = (uint)(format == ExternalTexturePixelFormat.Nv12 ? Width : Width * 2) };
            Assert.AreEqual(0, ((ID3D11Device*)device)->CreateTexture2D(&desc, &data, &texture), "CreateTexture2D(shared video)");
        }

        // IDXGIResource::GetSharedHandle, the ninth slot of its table.
        Guid resourceIid = new(0x035f3ab4, 0x482e, 0x4e50, 0xb4, 0x1f, 0x8a, 0x7f, 0x8b, 0xd8, 0x96, 0x0b);
        void* resource = null;
        Assert.AreEqual(0, Com.QueryInterface(texture, &resourceIid, &resource), "QueryInterface(IDXGIResource)");
        nint shared = 0;
        int hr = ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(resource, 8))(resource, &shared);
        Com.Release(resource);
        Assert.AreEqual(0, hr, "GetSharedHandle");
        handle = shared;
        return texture;
    }

    private static void Check(D3D11Renderer renderer, SoftwareRenderer reference, TextureId texture, ExternalTexturePixelFormat format, byte[] samples,
        VideoColorimetry colorimetry, string what)
    {
        TextureId expected;
        if (format == ExternalTexturePixelFormat.Nv12)
        {
            expected = reference.CreateVideoTexture(new PixelSize(Width, Height), VideoPixelFormat.Nv12);
            reference.UpdateVideoTexture(expected, samples.AsSpan(0, Width * Height), Width, samples.AsSpan(Width * Height), Width, colorimetry);
        }
        else
        {
            expected = reference.CreateVideoTexture(new PixelSize(Width, Height), VideoPixelFormat.Yuy2);
            reference.UpdateVideoTexture(expected, samples, Width * 2, colorimetry);
        }

        byte[] want = Render(reference, expected), got = Render(renderer, texture);
        reference.DestroyTexture(expected);
        for (int i = 0; i < want.Length; i++)
        {
            if (Math.Abs(want[i] - got[i]) > 3)
                Assert.Fail($"{format} {what}: pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {got[i]}, the software conversion gives {want[i]}");
        }
    }

    private static byte[] Render(IRenderer renderer, TextureId texture)
    {
        var scene = new Scene();
        scene.Add(new PolySprite
        {
            Texture = texture, Bounds = new Rect(3, 2, Width, Height), Source = new Rect(0, 0, Width, Height),
            Tint = Color.White, Nearest = 1, Alpha = TextureAlpha.Opaque,
        });
        scene.Finish();
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }
}
