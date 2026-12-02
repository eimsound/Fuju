using System.Runtime.InteropServices;
using Fuju.Web.Interop;

namespace Fuju.Web.Graphics.WebGl;

/// <summary>
/// Hand-written OpenGL ES 3.0 bindings, called straight into Emscripten's WebGL 2 implementation
/// (<c>library_webgl.js</c>, linked with <c>-sMIN_WEBGL_VERSION=2 -sMAX_WEBGL_VERSION=2 -lGL</c>). The declarations
/// are the GLES 3 C prototypes; Emscripten maps the integer object names to WebGL objects. Only what the renderer
/// calls is declared. Every call is one WebAssembly import into JavaScript, which calls the WebGL method.
/// </summary>
internal static unsafe class Gl
{
    private const string Lib = Libraries.Browser;

    public const uint COLOR_BUFFER_BIT = 0x4000;
    public const uint TRIANGLE_STRIP = 0x0005;
    public const uint TRIANGLES = 0x0004;
    public const uint BLEND = 0x0BE2;
    public const uint DITHER = 0x0BD0;
    public const uint ONE = 1;
    public const uint ONE_MINUS_SRC_ALPHA = 0x0303;
    public const uint VERTEX_SHADER = 0x8B31;
    public const uint FRAGMENT_SHADER = 0x8B30;
    public const uint COMPILE_STATUS = 0x8B81;
    public const uint LINK_STATUS = 0x8B82;
    public const uint UNIFORM_BUFFER = 0x8A11;
    public const uint DYNAMIC_DRAW = 0x88E8;
    public const uint TEXTURE_2D = 0x0DE1;
    public const uint TEXTURE0 = 0x84C0;
    public const uint TEXTURE_MIN_FILTER = 0x2801;
    public const uint TEXTURE_MAG_FILTER = 0x2800;
    public const uint TEXTURE_WRAP_S = 0x2802;
    public const uint TEXTURE_WRAP_T = 0x2803;
    public const uint NEAREST = 0x2600;
    public const uint CLAMP_TO_EDGE = 0x812F;
    public const uint TEXTURE_MAX_LEVEL = 0x813D;
    public const uint RGBA32UI = 0x8D70;
    public const uint RGBA_INTEGER = 0x8D99;
    public const uint UNSIGNED_INT = 0x1405;
    public const uint RGBA = 0x1908;
    public const uint RGBA8 = 0x8058;
    public const uint R8 = 0x8229;
    public const uint RED = 0x1903;
    public const uint RG8 = 0x822B;
    public const uint RG = 0x8227;
    public const uint UNSIGNED_BYTE = 0x1401;
    public const uint PACK_ALIGNMENT = 0x0D05;
    public const uint UNPACK_ALIGNMENT = 0x0CF5;
    public const uint UNPACK_ROW_LENGTH = 0x0CF2;
    public const uint MAX_TEXTURE_SIZE = 0x0D33;
    public const uint FRAMEBUFFER = 0x8D40;
    public const uint READ_FRAMEBUFFER = 0x8CA8;
    public const uint COLOR_ATTACHMENT0 = 0x8CE0;
    public const uint FRAMEBUFFER_COMPLETE = 0x8CD5;
    public const uint VENDOR = 0x1F00;
    public const uint RENDERER = 0x1F01;
    public const uint VERSION = 0x1F02;
    public const uint INVALID_INDEX = 0xFFFFFFFF;
    public const uint NO_ERROR = 0;
    public const uint LINEAR = 0x2601;
    public const uint LINEAR_MIPMAP_LINEAR = 0x2703;
    public const uint ACTIVE_UNIFORM_BLOCKS = 0x8A36;
    public const uint TEXTURE_2D_ARRAY = 0x8C1A;
    public const uint RENDERBUFFER = 0x8D41;
    public const uint DEPTH24_STENCIL8 = 0x88F0;
    public const uint DEPTH_STENCIL_ATTACHMENT = 0x821A;
    public const uint DRAW_FRAMEBUFFER = 0x8CA9;
    public const uint STENCIL_BUFFER_BIT = 0x0400;
    public const uint STENCIL_TEST = 0x0B90;
    public const uint SCISSOR_TEST = 0x0C11;
    public const uint ALWAYS = 0x0207;
    public const uint NOTEQUAL = 0x0205;
    public const uint KEEP = 0x1E00;
    public const uint ZERO = 0;
    public const uint INVERT = 0x150A;
    public const uint INCR_WRAP = 0x8507;
    public const uint DECR_WRAP = 0x8508;
    public const uint FRONT = 0x0404;
    public const uint BACK = 0x0405;
    public const uint CONSTANT_COLOR = 0x8001;
    public const uint ONE_MINUS_CONSTANT_COLOR = 0x8002;
    public const uint ARRAY_BUFFER = 0x8892;
    public const uint FLOAT = 0x1406;
    public const uint UNIFORM_BUFFER_OFFSET_ALIGNMENT = 0x8A34;

    [DllImport(Lib)] public static extern uint glCreateShader(uint type);
    [DllImport(Lib)] public static extern void glShaderSource(uint shader, int count, byte** strings, int* lengths);
    [DllImport(Lib)] public static extern void glCompileShader(uint shader);
    [DllImport(Lib)] public static extern void glGetShaderiv(uint shader, uint pname, int* value);
    [DllImport(Lib)] public static extern void glGetShaderInfoLog(uint shader, int bufSize, int* length, byte* log);
    [DllImport(Lib)] public static extern void glDeleteShader(uint shader);
    [DllImport(Lib)] public static extern uint glCreateProgram();
    [DllImport(Lib)] public static extern void glAttachShader(uint program, uint shader);
    [DllImport(Lib)] public static extern void glLinkProgram(uint program);
    [DllImport(Lib)] public static extern void glGetProgramiv(uint program, uint pname, int* value);
    [DllImport(Lib)] public static extern void glGetProgramInfoLog(uint program, int bufSize, int* length, byte* log);
    [DllImport(Lib)] public static extern void glDeleteProgram(uint program);
    [DllImport(Lib)] public static extern void glUseProgram(uint program);
    [DllImport(Lib)] public static extern uint glGetUniformBlockIndex(uint program, byte* name);
    [DllImport(Lib)] public static extern void glUniformBlockBinding(uint program, uint blockIndex, uint blockBinding);
    [DllImport(Lib)] public static extern int glGetUniformLocation(uint program, byte* name);
    [DllImport(Lib)] public static extern void glUniform1i(int location, int v0);
    [DllImport(Lib)] public static extern void glUniform1ui(int location, uint v0);

    [DllImport(Lib)] public static extern void glGenBuffers(int n, uint* buffers);
    [DllImport(Lib)] public static extern void glDeleteBuffers(int n, uint* buffers);
    [DllImport(Lib)] public static extern void glBindBuffer(uint target, uint buffer);
    [DllImport(Lib)] public static extern void glBufferData(uint target, nint size, void* data, uint usage);
    [DllImport(Lib)] public static extern void glBufferSubData(uint target, nint offset, nint size, void* data);
    [DllImport(Lib)] public static extern void glBindBufferBase(uint target, uint index, uint buffer);
    [DllImport(Lib)] public static extern void glBindBufferRange(uint target, uint index, uint buffer, nint offset, nint size);

    [DllImport(Lib)] public static extern void glGenTextures(int n, uint* textures);
    [DllImport(Lib)] public static extern void glDeleteTextures(int n, uint* textures);
    [DllImport(Lib)] public static extern void glActiveTexture(uint texture);
    [DllImport(Lib)] public static extern void glBindTexture(uint target, uint texture);
    [DllImport(Lib)] public static extern void glTexParameteri(uint target, uint pname, int param);
    [DllImport(Lib)] public static extern void glTexStorage2D(uint target, int levels, uint internalformat, int width, int height);
    [DllImport(Lib)] public static extern void glTexStorage3D(uint target, int levels, uint internalformat, int width, int height, int depth);
    [DllImport(Lib)] public static extern void glTexSubImage2D(uint target, int level, int xoffset, int yoffset, int width, int height, uint format, uint type, void* pixels);
    [DllImport(Lib)] public static extern void glPixelStorei(uint pname, int param);

    [DllImport(Lib)] public static extern void glGenFramebuffers(int n, uint* framebuffers);
    [DllImport(Lib)] public static extern void glDeleteFramebuffers(int n, uint* framebuffers);
    [DllImport(Lib)] public static extern void glBindFramebuffer(uint target, uint framebuffer);
    [DllImport(Lib)] public static extern void glFramebufferTexture2D(uint target, uint attachment, uint textarget, uint texture, int level);
    [DllImport(Lib)] public static extern uint glCheckFramebufferStatus(uint target);
    [DllImport(Lib)] public static extern void glFramebufferTextureLayer(uint target, uint attachment, uint texture, int level, int layer);
    [DllImport(Lib)] public static extern void glBlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter);
    [DllImport(Lib)] public static extern void glGenRenderbuffers(int n, uint* renderbuffers);
    [DllImport(Lib)] public static extern void glDeleteRenderbuffers(int n, uint* renderbuffers);
    [DllImport(Lib)] public static extern void glBindRenderbuffer(uint target, uint renderbuffer);
    [DllImport(Lib)] public static extern void glRenderbufferStorageMultisample(uint target, int samples, uint internalformat, int width, int height);
    [DllImport(Lib)] public static extern void glFramebufferRenderbuffer(uint target, uint attachment, uint renderbuffertarget, uint renderbuffer);

    [DllImport(Lib)] public static extern void glGenVertexArrays(int n, uint* arrays);
    [DllImport(Lib)] public static extern void glDeleteVertexArrays(int n, uint* arrays);
    [DllImport(Lib)] public static extern void glBindVertexArray(uint array);
    [DllImport(Lib)] public static extern void glVertexAttribPointer(uint index, int size, uint type, byte normalized, int stride, void* pointer);
    [DllImport(Lib)] public static extern void glEnableVertexAttribArray(uint index);

    [DllImport(Lib)] public static extern void glViewport(int x, int y, int width, int height);
    [DllImport(Lib)] public static extern void glClearColor(float r, float g, float b, float a);
    [DllImport(Lib)] public static extern void glClear(uint mask);
    [DllImport(Lib)] public static extern void glEnable(uint cap);
    [DllImport(Lib)] public static extern void glDisable(uint cap);
    [DllImport(Lib)] public static extern void glBlendFunc(uint sfactor, uint dfactor);
    [DllImport(Lib)] public static extern void glBlendColor(float red, float green, float blue, float alpha);
    [DllImport(Lib)] public static extern void glColorMask(byte red, byte green, byte blue, byte alpha);
    [DllImport(Lib)] public static extern void glScissor(int x, int y, int width, int height);
    [DllImport(Lib)] public static extern void glClearStencil(int s);
    [DllImport(Lib)] public static extern void glStencilFunc(uint func, int reference, uint mask);
    [DllImport(Lib)] public static extern void glStencilOp(uint fail, uint zfail, uint zpass);
    [DllImport(Lib)] public static extern void glStencilOpSeparate(uint face, uint sfail, uint dpfail, uint dppass);
    [DllImport(Lib)] public static extern void glDrawArrays(uint mode, int first, int count);
    [DllImport(Lib)] public static extern void glDrawArraysInstanced(uint mode, int first, int count, int instanceCount);
    [DllImport(Lib)] public static extern void glReadPixels(int x, int y, int width, int height, uint format, uint type, void* pixels);
    [DllImport(Lib)] public static extern void glGetIntegerv(uint pname, int* data);
    [DllImport(Lib)] public static extern byte* glGetString(uint name);
    [DllImport(Lib)] public static extern uint glGetError();

    [DllImport(Lib)] public static extern void glGenerateMipmap(uint target);
    [DllImport(Lib)] public static extern void glGenSamplers(int n, uint* samplers);
    [DllImport(Lib)] public static extern void glDeleteSamplers(int n, uint* samplers);
    [DllImport(Lib)] public static extern void glBindSampler(uint unit, uint sampler);
    [DllImport(Lib)] public static extern void glSamplerParameteri(uint sampler, uint pname, int param);
    [DllImport(Lib)] public static extern void glGetActiveUniformBlockName(uint program, uint index, int bufSize, int* length, byte* name);
}

/// <summary>
/// <c>EmscriptenWebGLContextAttributes</c> of Emscripten 6.0.x (<c>html5_webgl.h</c>): <c>bool</c> is one byte, the enums
/// and ints four.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct EmscriptenWebGLContextAttributes
{
    public byte Alpha, Depth, Stencil, Antialias, PremultipliedAlpha, PreserveDrawingBuffer;
    public int PowerPreference;
    public byte FailIfMajorPerformanceCaveat;
    public int MajorVersion, MinorVersion;
    public byte EnableExtensionsByDefault, ExplicitSwapControl;
    public int ProxyContextToMainThread;
    public byte RenderViaOffscreenBackBuffer, Desynchronized;
}

/// <summary>Emscripten's <c>html5_webgl.h</c>: WebGL contexts on canvases.</summary>
internal static unsafe class EmscriptenGl
{
    private const string Lib = Libraries.Browser;

    [DllImport(Lib)] public static extern void emscripten_webgl_init_context_attributes(EmscriptenWebGLContextAttributes* attributes);

    /// <summary>Creates a context on the canvas found by a CSS selector (NUL-terminated UTF-8). Returns a handle, or zero or less on failure.</summary>
    [DllImport(Lib)] public static extern nint emscripten_webgl_create_context(byte* target, EmscriptenWebGLContextAttributes* attributes);

    [DllImport(Lib)] public static extern int emscripten_webgl_make_context_current(nint context);
    [DllImport(Lib)] public static extern int emscripten_webgl_destroy_context(nint context);

    /// <summary>C <c>bool</c>, an i32 at the WebAssembly boundary.</summary>
    [DllImport(Lib)] public static extern int emscripten_webgl_enable_extension(nint context, byte* extension);

    /// <summary>C <c>bool</c>: whether the context is lost now.</summary>
    [DllImport(Lib)] public static extern int emscripten_is_webgl_context_lost(nint context);
}
