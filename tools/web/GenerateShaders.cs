// Generates src/Fuju.Web/Graphics/Shaders.g.cs from the WGSL sources in shaders/wgsl/web.
//
//   dotnet run --file tools/web/GenerateShaders.cs -- <shader dir> <naga executable> <output .cs> <this file>
//
// The build runs this (src/Fuju.Web/Fuju.Web.csproj, target FujuWebGenerateShaders) only when the hashes
// recorded in the generated file no longer match the inputs; the generated file is committed, so a build
// without naga works as long as nobody has changed a shader. naga is a build-time tool only: nothing of it
// is shipped (tools/web/install-naga.sh installs the pinned version).
//
// What it does:
//   1. Concatenates fuju_common.wgsl with each transport file: transport_storage.wgsl (WebGPU) and
//      transport_texture.wgsl (WebGL 2), and validates both with naga; the texture variant with the empty
//      capability set and without any storage declaration, as Zed's tests do for its WebGL variant.
//   2. Validates blur.wgsl (backdrop blur and mipmap passes) and readback.wgsl (the WebGPU renderer's
//      synchronous read-back pass).
//   3. Translates each entry point of the texture variant and of blur.wgsl to GLSL ES 3.00 (naga --profile
//      es300 --keep-coordinate-space: the renderer draws into the canvas's own framebuffer, so naga's Y flip,
//      which assumes a flip at presentation, must not be applied).
//   4. Reads the constant instance_texture_width from the texture transport.
//   5. Writes the WGSL (comments and indentation removed: they are shipped in the application) and the GLSL
//      as UTF-8 literals, with the hash of every input in the header. Uniform blocks and samplers are bound by
//      the renderer by name at link time (naga's names follow the struct, group and binding).

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

if (args.Length != 4)
{
    Console.Error.WriteLine("usage: GenerateShaders.cs <shader dir> <naga executable> <output .cs> <this file>");
    return 2;
}

string shaderDir = Path.GetFullPath(args[0]);
string naga = args[1];
string output = Path.GetFullPath(args[2]);
string self = Path.GetFullPath(args[3]);
string[] inputNames = ["fuju_common.wgsl", "transport_storage.wgsl", "transport_texture.wgsl", "blur.wgsl", "readback.wgsl", "yuv.wgsl"];

string Read(string name) => File.ReadAllText(Path.Combine(shaderDir, name)).Replace("\r\n", "\n");

string common = Read("fuju_common.wgsl");
string storage = common + "\n" + Read("transport_storage.wgsl");
string texture = common + "\n" + Read("transport_texture.wgsl");
string blurSource = Read("blur.wgsl");
string readback = Read("readback.wgsl");
string yuvSource = Read("yuv.wgsl");

string temp = Path.Combine(Path.GetTempPath(), "fuju-shaders-" + Environment.ProcessId.ToString());
Directory.CreateDirectory(temp);
try
{
    string storagePath = Write("storage.wgsl", storage);
    string texturePath = Write("texture.wgsl", texture);
    string blurPath = Write("blur.wgsl", blurSource);
    string readbackPath = Write("readback.wgsl", readback);
    string yuvPath = Write("yuv.wgsl", yuvSource);

    Naga(storagePath);
    Naga("--capabilities", "none", texturePath);
    Naga("--capabilities", "none", blurPath);
    Naga(readbackPath);
    Naga("--capabilities", "none", yuvPath);
    if (StripComments(texture).Contains("var<storage", StringComparison.Ordinal))
        throw new InvalidOperationException("The texture transport variant declares a storage buffer.");

    // The stripped WGSL is what WebGPU compiles, so it is validated too.
    string storageShipped = StripComments(storage);
    string blurShipped = StripComments(blurSource);
    string readbackShipped = StripComments(readback);
    string yuvShipped = StripComments(yuvSource);
    Naga(Write("storage.min.wgsl", storageShipped));
    Naga(Write("blur.min.wgsl", blurShipped));
    Naga(Write("readback.min.wgsl", readbackShipped));
    Naga(Write("yuv.min.wgsl", yuvShipped));

    string Glsl(string module, string entryPoint, string extension)
    {
        string path = Path.Combine(temp, entryPoint + extension);
        Naga("--profile", "es300", "--entry-point", entryPoint, "--keep-coordinate-space", module, path);
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    // (property name, module, entry point, stage file extension)
    (string Name, string Module, string Entry, string Extension)[] glsl =
    [
        ("QuadVertexGlsl", texturePath, "quad_vertex", ".vert"),
        ("QuadFragmentGlsl", texturePath, "quad_fragment", ".frag"),
        ("MonoSpriteVertexGlsl", texturePath, "mono_sprite_vertex", ".vert"),
        ("MonoSpriteFragmentGlsl", texturePath, "mono_sprite_fragment", ".frag"),
        ("ShadowVertexGlsl", texturePath, "shadow_vertex", ".vert"),
        ("ShadowFragmentGlsl", texturePath, "shadow_fragment", ".frag"),
        ("UnderlineVertexGlsl", texturePath, "underline_vertex", ".vert"),
        ("UnderlineFragmentGlsl", texturePath, "underline_fragment", ".frag"),
        ("PolySpriteVertexGlsl", texturePath, "poly_sprite_vertex", ".vert"),
        ("PolySpriteFragmentGlsl", texturePath, "poly_sprite_fragment", ".frag"),
        ("CompositeVertexGlsl", texturePath, "composite_vertex", ".vert"),
        ("CompositeFragmentGlsl", texturePath, "composite_fragment", ".frag"),
        ("PathVertexGlsl", texturePath, "path_vertex", ".vert"),
        ("PathFragmentGlsl", texturePath, "path_fragment", ".frag"),
        ("PathCoverageVertexGlsl", texturePath, "path_coverage_vertex", ".vert"),
        ("PathStencilFragmentGlsl", texturePath, "path_stencil_fragment", ".frag"),
        ("PathCoverVertexGlsl", texturePath, "path_cover_vertex", ".vert"),
        ("PathCoverFragmentGlsl", texturePath, "path_cover_fragment", ".frag"),
        ("PathBlurFragmentGlsl", texturePath, "path_blur_fragment", ".frag"),
        ("PathPaintFragmentGlsl", texturePath, "path_paint_fragment", ".frag"),
        ("FullscreenVertexGlsl", blurPath, "fullscreen_vertex", ".vert"),
        ("BlurFragmentGlsl", blurPath, "blur_fragment", ".frag"),
        ("DownsampleFragmentGlsl", blurPath, "downsample_fragment", ".frag"),
        ("YuvVertexGlsl", yuvPath, "yuv_vertex", ".vert"),
        ("YuvFragmentGlsl", yuvPath, "yuv_fragment", ".frag"),
    ];

    Match width = Regex.Match(texture, @"const instance_texture_width: u32 = (\d+)u;");
    if (!width.Success)
        throw new InvalidOperationException("transport_texture.wgsl does not declare instance_texture_width.");

    string nagaVersion = Run(naga, ["--version"]).Trim();

    var sb = new StringBuilder();
    sb.Append("// <auto-generated/>\n");
    sb.Append("// Generated by tools/web/GenerateShaders.cs from shaders/wgsl/web with ").Append(nagaVersion).Append(". Do not edit:\n");
    sb.Append("// change the WGSL and build (the build regenerates this file when an input's hash changes).\n");
    foreach (string name in inputNames)
        sb.Append("// sha256 ").Append(Hash(Path.Combine(shaderDir, name))).Append(' ').Append(name).Append('\n');
    sb.Append("// sha256 ").Append(Hash(self)).Append(" GenerateShaders.cs\n");
    sb.Append("\nnamespace Fuju.Web.Graphics;\n\n");
    sb.Append("internal static partial class Shaders\n{\n");
    sb.Append("    /// <summary>Texels per row of the WebGL 2 instance textures (instance_texture_width in transport_texture.wgsl).</summary>\n");
    sb.Append("    public const int InstanceTextureWidth = ").Append(width.Groups[1].Value).Append(";\n\n");
    Literal(sb, "WebGpuWgsl", "fuju_common.wgsl with transport_storage.wgsl, for WebGPU.", storageShipped);
    Literal(sb, "BlurWgsl", "blur.wgsl: backdrop blur, downsampling, copies and mipmaps, for WebGPU.", blurShipped);
    Literal(sb, "ReadbackWgsl", "readback.wgsl: the WebGPU renderer's read-back pass.", readbackShipped);
    Literal(sb, "YuvWgsl", "yuv.wgsl: NV12 planes to opaque RGBA conversion pass, for WebGPU.", yuvShipped);
    foreach ((string name, string module, string entry, string extension) in glsl)
        Literal(sb, name, entry + " in GLSL ES 3.00.", Glsl(module, entry, extension));
    sb.Append("}\n");

    string text = sb.ToString();
    if (!File.Exists(output) || File.ReadAllText(output) != text)
        File.WriteAllText(output, text);
    Console.WriteLine("Generated " + output);
    return 0;
}
finally
{
    Directory.Delete(temp, recursive: true);
}

string Write(string name, string content)
{
    string path = Path.Combine(temp, name);
    File.WriteAllText(path, content);
    return path;
}

void Naga(params string[] arguments) => Run(naga, arguments);

static string Run(string file, string[] arguments)
{
    var info = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (string argument in arguments)
        info.ArgumentList.Add(argument);
    using Process process = Process.Start(info) ?? throw new InvalidOperationException("Could not start " + file);
    string stdout = process.StandardOutput.ReadToEnd();
    string stderr = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0)
        throw new InvalidOperationException("naga " + string.Join(' ', arguments) + " failed:\n" + stdout + stderr);
    return stdout;
}

static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

// Removes line comments, indentation and blank lines. WGSL has no string literals, so "//" always starts a comment.
static string StripComments(string wgsl)
{
    var sb = new StringBuilder();
    foreach (string raw in wgsl.Split('\n'))
    {
        string line = raw;
        int comment = line.IndexOf("//", StringComparison.Ordinal);
        if (comment >= 0)
            line = line.Substring(0, comment);
        line = line.Trim();
        if (line.Length > 0)
            sb.Append(line).Append('\n');
    }

    return sb.ToString();
}

static void Literal(StringBuilder sb, string name, string summary, string content)
{
    if (content.Contains("\"\"\"", StringComparison.Ordinal))
        throw new InvalidOperationException(name + " contains a triple quote.");
    sb.Append("    /// <summary>").Append(summary).Append(" UTF-8, not NUL-terminated.</summary>\n");
    sb.Append("    public static ReadOnlySpan<byte> ").Append(name).Append(" => \"\"\"\n");
    sb.Append(content.TrimEnd('\n')).Append('\n');
    sb.Append("\"\"\"u8;\n\n");
}
