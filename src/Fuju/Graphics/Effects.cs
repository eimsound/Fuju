using System.Numerics;
using System.Runtime.CompilerServices;

namespace Fuju.Graphics;

/// <summary>
/// A custom fragment shader attached to an <see cref="EffectPass"/>, holding source code for each GPU backend against a
/// versioned host shader contract. An instance is typically stored in a <c>static readonly</c> field by a library.
/// </summary>
public sealed class EffectShader
{
    /// <summary>The current version of the host shader contract (<c>EffectInput</c>, <c>fuju_input0</c>, <c>fuju_input1</c>, <c>fuju_param</c>, <c>fuju_effect</c>).</summary>
    public const int CurrentContract = 1;

    private static long s_nextId;

    private readonly byte[] _wgsl;
    private readonly byte[] _msl;
    private readonly byte[] _hlsl;

    /// <summary>Creates a custom fragment shader from UTF-8 source bytes for each GPU shading language.</summary>
    /// <param name="contract">The host shader contract version the sources target; see <see cref="CurrentContract"/>.</param>
    /// <param name="wgsl">The WGSL fragment function body implementing <c>fuju_effect</c> (used by wgpu and WebGPU).</param>
    /// <param name="msl">The Metal Shading Language fragment function body implementing <c>fuju_effect</c>.</param>
    /// <param name="hlsl">The HLSL fragment function body implementing <c>fuju_effect</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="contract"/> is not positive.</exception>
    public EffectShader(int contract, ReadOnlySpan<byte> wgsl, ReadOnlySpan<byte> msl, ReadOnlySpan<byte> hlsl)
    {
        if (contract <= 0)
            throw new ArgumentOutOfRangeException(nameof(contract), contract, "Contract version must be positive.");
        Contract = contract;
        Id = (ulong)Interlocked.Increment(ref s_nextId);
        _wgsl = wgsl.IsEmpty ? [] : wgsl.ToArray();
        _msl = msl.IsEmpty ? [] : msl.ToArray();
        _hlsl = hlsl.IsEmpty ? [] : hlsl.ToArray();
    }

    /// <summary>A process-unique identifier for caching compiled shader pipelines.</summary>
    public ulong Id { get; }

    /// <summary>The host shader contract version this shader was authored against.</summary>
    public int Contract { get; }

    /// <summary>The WGSL fragment source bytes.</summary>
    public ReadOnlySpan<byte> Wgsl => _wgsl;

    /// <summary>The Metal Shading Language fragment source bytes.</summary>
    public ReadOnlySpan<byte> Msl => _msl;

    /// <summary>The HLSL fragment source bytes.</summary>
    public ReadOnlySpan<byte> Hlsl => _hlsl;
}

/// <summary>Identifies a texture input slot of an <see cref="EffectPass"/>.</summary>
public readonly struct EffectSource : IEquatable<EffectSource>
{
    private const byte NoneCode = 0;
    private const byte BackdropCode = 1;
    private const byte ContentCode = 2;
    private const byte PreviousCode = 3;
    private const byte PassBase = 16;

    private readonly byte _code;

    private EffectSource(byte code) => _code = code;

    internal byte Code => _code;

    /// <summary>No input texture; sampling this slot yields transparent black.</summary>
    public static EffectSource None => default;

    /// <summary>The unblurred contents already drawn behind the layer in the enclosing layer.</summary>
    public static EffectSource Backdrop => new(BackdropCode);

    /// <summary>The layer's own child content drawn between <c>PushLayer</c> and <c>PopLayer</c>.</summary>
    public static EffectSource Content => new(ContentCode);

    /// <summary>The output of the immediately preceding pass in the same effect chain.</summary>
    public static EffectSource Previous => new(PreviousCode);

    /// <summary>The output of an earlier pass in the same effect chain by zero-based index.</summary>
    /// <param name="index">Zero-based pass index (from <c>0</c> to <see cref="EffectPass.MaxPasses"/> minus one).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is outside the valid pass range.</exception>
    public static EffectSource Pass(int index)
    {
        if ((uint)index >= EffectPass.MaxPasses)
            throw new ArgumentOutOfRangeException(nameof(index), index, "Pass index must be less than EffectPass.MaxPasses.");
        return new EffectSource((byte)(PassBase + index));
    }

    /// <summary>Whether this source reads nothing.</summary>
    public bool IsNone => _code == NoneCode;

    /// <summary>Whether this source reads the enclosing layer's backdrop.</summary>
    public bool IsBackdrop => _code == BackdropCode;

    /// <summary>Whether this source reads the layer's own content.</summary>
    public bool IsContent => _code == ContentCode;

    /// <summary>Whether this source refers to the immediately preceding pass.</summary>
    public bool IsPrevious => _code == PreviousCode;

    /// <summary>Returns whether this source refers to an indexed pass in the chain, and its index.</summary>
    public bool TryGetPass(out int index)
    {
        if (_code >= PassBase)
        {
            index = _code - PassBase;
            return true;
        }

        index = -1;
        return false;
    }

    /// <inheritdoc/>
    public bool Equals(EffectSource other) => _code == other._code;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EffectSource other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _code;

    /// <summary>Checks whether two effect sources are equal.</summary>
    public static bool operator ==(EffectSource left, EffectSource right) => left.Equals(right);

    /// <summary>Checks whether two effect sources differ.</summary>
    public static bool operator !=(EffectSource left, EffectSource right) => !left.Equals(right);
}

/// <summary>The kind of step represented by an <see cref="EffectPass"/>.</summary>
public enum EffectPassKind : byte
{
    /// <summary>Blends layer content and backdrop with opacity and rounded-shape coverage.</summary>
    Composite = 0,

    /// <summary>Applies a separable Gaussian blur.</summary>
    Blur = 1,

    /// <summary>Executes a custom <see cref="EffectShader"/>.</summary>
    Shader = 2,
}

/// <summary>One step in a layer's 2D effect chain passed to <see cref="PaintContext.PushLayer(Rect, CornerRadii, ReadOnlySpan{EffectPass}, ReadOnlySpan{Vector4}, float)"/>.</summary>
public readonly struct EffectPass : IEquatable<EffectPass>
{
    /// <summary>The maximum number of caller-supplied passes in one layer effect chain.</summary>
    public const int MaxPasses = 8;

    /// <summary>The maximum number of <see cref="Vector4"/> parameters read by one custom shader pass (1 KB).</summary>
    public const int MaxParameters = 64;

    internal const byte KindComposite = (byte)EffectPassKind.Composite;
    internal const byte KindBlur = (byte)EffectPassKind.Blur;
    internal const byte KindShader = (byte)EffectPassKind.Shader;

    internal readonly byte KindCode;
    internal readonly byte ScaleDivisor;
    internal readonly EffectSource Input0;
    internal readonly EffectSource Input1;
    internal readonly float Value;
    internal readonly int ParamOffset;
    internal readonly int ParamCount;
    internal readonly EffectShader? ShaderRef;

    /// <summary>Whether the pass's output replaces what is behind the layer instead of being drawn over it (see <see cref="LayerOperators"/>).</summary>
    internal readonly bool ReplacesBackdrop;

    private EffectPass(byte kind, byte scaleDivisor, EffectSource input0, EffectSource input1, float value,
        int paramOffset, int paramCount, EffectShader? shaderRef, bool replacesBackdrop = false)
    {
        ReplacesBackdrop = replacesBackdrop;
        KindCode = kind;
        ScaleDivisor = scaleDivisor;
        Input0 = input0;
        Input1 = input1;
        Value = value;
        ParamOffset = paramOffset;
        ParamCount = paramCount;
        ShaderRef = shaderRef;
    }

    /// <summary>The kind of pass.</summary>
    public EffectPassKind Kind => (EffectPassKind)KindCode;

    /// <summary>For a <see cref="EffectPassKind.Blur"/> pass, the standard deviation in logical pixels.</summary>
    public float BlurRadius => KindCode == KindBlur ? Value : 0;

    /// <summary>The first input source: the content of a composite pass, what a blur pass blurs, or the source bound to <c>fuju_input0</c> on a shader pass.</summary>
    public EffectSource Input => Input0;

    /// <summary>The second input source: the backdrop of a composite pass, or the source bound to <c>fuju_input1</c> on a shader pass.</summary>
    public EffectSource SecondInput => Input1;

    /// <summary>For a <see cref="EffectPassKind.Shader"/> pass, the custom shader; otherwise <see langword="null"/>.</summary>
    public EffectShader? CustomShader => ShaderRef;

    /// <summary>For a <see cref="EffectPassKind.Shader"/> pass, the starting offset in the parameters span.</summary>
    public int ParameterOffset => ParamOffset;

    /// <summary>For a <see cref="EffectPassKind.Shader"/> pass, the number of <see cref="Vector4"/> parameters read.</summary>
    public int ParameterCount => ParamCount;

    /// <summary>
    /// Creates a separable Gaussian blur pass of standard deviation <paramref name="radius"/> (in logical pixels) over
    /// <paramref name="input"/>. Zero radius copies the input without blurring.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative, NaN or infinite.</exception>
    /// <exception cref="ArgumentException"><paramref name="input"/> is <see cref="EffectSource.None"/>.</exception>
    public static EffectPass Blur(float radius, EffectSource input)
    {
        if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "Blur radius must be finite and non-negative.");
        if (input.IsNone)
            throw new ArgumentException("Blur pass requires a non-empty input source.", nameof(input));
        return new EffectPass(KindBlur, 1, input, EffectSource.None, radius, 0, 0, null);
    }

    /// <summary>Creates a custom fragment shader pass using up to two texture inputs and a slice of <see cref="Vector4"/> parameters.</summary>
    /// <param name="shader">The custom fragment shader to run.</param>
    /// <param name="paramOffset">The starting index in the parameter span passed to <c>PushLayer</c>.</param>
    /// <param name="paramCount">The number of <see cref="Vector4"/> parameters read by this pass (at most <see cref="MaxParameters"/>).</param>
    /// <param name="input0">The source bound to <c>fuju_input0</c>.</param>
    /// <param name="input1">The source bound to <c>fuju_input1</c>.</param>
    /// <param name="sampleReach">The farthest distance, in logical pixels outside a fragment, that this pass samples from its inputs.</param>
    /// <param name="scaleDivisor">Resolution divisor for an intermediate pass (<c>1</c>, <c>2</c>, <c>4</c> or <c>8</c>).</param>
    public static EffectPass Shader(
        EffectShader shader,
        int paramOffset = 0,
        int paramCount = 0,
        EffectSource input0 = default,
        EffectSource input1 = default,
        float sampleReach = 0,
        int scaleDivisor = 1)
    {
        ArgumentNullException.ThrowIfNull(shader);
        if (paramOffset < 0)
            throw new ArgumentOutOfRangeException(nameof(paramOffset), paramOffset, "Parameter offset cannot be negative.");
        if ((uint)paramCount > MaxParameters)
            throw new ArgumentOutOfRangeException(nameof(paramCount), paramCount, "Parameter count exceeds EffectPass.MaxParameters.");
        if (float.IsNaN(sampleReach) || float.IsInfinity(sampleReach) || sampleReach < 0)
            throw new ArgumentOutOfRangeException(nameof(sampleReach), sampleReach, "Sample reach must be finite and non-negative.");
        if (scaleDivisor is not (1 or 2 or 4 or 8))
            throw new ArgumentOutOfRangeException(nameof(scaleDivisor), scaleDivisor, "Scale divisor must be 1, 2, 4 or 8.");
        return new EffectPass(KindShader, (byte)scaleDivisor, input0, input1, sampleReach, paramOffset, paramCount, shader);
    }

    /// <summary>
    /// Creates a shader pass whose output replaces what is behind the layer, within the layer's shape and at its
    /// opacity: <c>mix(backdrop, output, opacity · coverage)</c>, drawn without blending.
    /// </summary>
    internal static EffectPass ReplacingShader(EffectShader shader, int paramOffset, int paramCount,
        EffectSource input0, EffectSource input1) =>
        new(KindShader, 1, input0, input1, 0, paramOffset, paramCount, shader, replacesBackdrop: true);

    /// <summary>
    /// Creates the built-in rounded-shape composite pass: <c>(content + backdrop * (1 - content.a)) * opacity * coverage</c>.
    /// Valid only as the final pass in a chain.
    /// </summary>
    public static EffectPass Composite(EffectSource content, EffectSource backdrop) =>
        new(KindComposite, 1, content, backdrop, 0, 0, 0, null);

    /// <summary>
    /// Checks the passes of a non-empty chain against each other and against <paramref name="parameters"/>, throwing
    /// what a layer given an invalid chain throws.
    /// </summary>
    /// <returns>Whether a pass reads the backdrop.</returns>
    internal static bool ValidateChain(ReadOnlySpan<EffectPass> passes, ReadOnlySpan<Vector4> parameters)
    {
        bool readsBackdrop = false;
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly EffectPass p = ref passes[i];
            if (p.KindCode == KindComposite && i != passes.Length - 1)
                throw new ArgumentException("A composite pass must be the last pass in the effect chain.", nameof(passes));
            if (p.KindCode == KindShader)
            {
                if (p.ShaderRef is null)
                    throw new ArgumentException("Shader pass requires a non-null EffectShader.", nameof(passes));
                if ((long)p.ParamOffset + p.ParamCount > parameters.Length)
                    throw new ArgumentOutOfRangeException(nameof(parameters), "Pass parameter slice exceeds the provided parameters span.");
            }

            ValidateSource(p.Input0, i);
            ValidateSource(p.Input1, i);
            if (p.Input0.IsBackdrop || p.Input1.IsBackdrop)
                readsBackdrop = true;
        }

        return readsBackdrop;

        static void ValidateSource(EffectSource source, int index)
        {
            if (source.IsPrevious && index == 0)
                throw new ArgumentException("EffectSource.Previous cannot be used on the first pass.", nameof(passes));
            if (source.TryGetPass(out int target) && target >= index)
                throw new ArgumentException("EffectSource.Pass index must refer to an earlier pass.", nameof(passes));
        }
    }

    /// <inheritdoc/>
    public bool Equals(EffectPass other) =>
        KindCode == other.KindCode &&
        ScaleDivisor == other.ScaleDivisor &&
        Input0 == other.Input0 &&
        Input1 == other.Input1 &&
        Value.Equals(other.Value) &&
        ParamOffset == other.ParamOffset &&
        ParamCount == other.ParamCount &&
        ReferenceEquals(ShaderRef, other.ShaderRef) &&
        ReplacesBackdrop == other.ReplacesBackdrop;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EffectPass other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(KindCode);
        hash.Add(ScaleDivisor);
        hash.Add(Input0.Code);
        hash.Add(Input1.Code);
        hash.Add(Value);
        hash.Add(ParamOffset);
        hash.Add(ParamCount);
        hash.Add(ShaderRef?.Id ?? 0UL);
        hash.Add(ReplacesBackdrop);
        return hash.ToHashCode();
    }

    /// <summary>Checks whether two effect passes are equal.</summary>
    public static bool operator ==(EffectPass left, EffectPass right) => left.Equals(right);

    /// <summary>Checks whether two effect passes differ.</summary>
    public static bool operator !=(EffectPass left, EffectPass right) => !left.Equals(right);
}

/// <summary>Describes one layer's effect chain inside a <see cref="Scene"/>, with device-pixel metrics.</summary>
public readonly struct LayerEffectData : IEquatable<LayerEffectData>
{
    /// <summary>Flag: at least one pass in the chain reads the enclosing layer's backdrop.</summary>
    public const byte ReadsBackdropFlag = 1;

    /// <summary>Flag: at least one pass in the chain reads the layer's own content.</summary>
    public const byte ReadsContentFlag = 2;

    /// <summary>Flag: at least one pass in the chain executes a custom <see cref="EffectShader"/>.</summary>
    public const byte HasCustomShaderFlag = 4;

    internal LayerEffectData(int passStart, int passCount, float backdropReach, float logicalScale, byte flags)
    {
        PassStart = passStart;
        PassCount = passCount;
        BackdropReach = backdropReach;
        LogicalScale = logicalScale;
        Flags = flags;
    }

    /// <summary>The starting index in <see cref="Scene.EffectPasses"/>.</summary>
    public int PassStart { get; }

    /// <summary>The number of passes in this chain.</summary>
    public int PassCount { get; }

    /// <summary>Total device-pixel margin beyond the layer's bounds read from the backdrop across the whole chain.</summary>
    public float BackdropReach { get; }

    /// <summary>The logical-to-device scale used when this chain was recorded.</summary>
    public float LogicalScale { get; }

    /// <summary>Capability flags (<see cref="ReadsBackdropFlag"/>, <see cref="ReadsContentFlag"/>, <see cref="HasCustomShaderFlag"/>).</summary>
    public byte Flags { get; }

    /// <summary>Whether any pass reads the enclosing layer's backdrop.</summary>
    public bool ReadsBackdrop => (Flags & ReadsBackdropFlag) != 0;

    /// <summary>Whether any pass reads the layer's own content.</summary>
    public bool ReadsContent => (Flags & ReadsContentFlag) != 0;

    /// <summary>Whether any pass uses a custom <see cref="EffectShader"/>.</summary>
    public bool HasCustomShader => (Flags & HasCustomShaderFlag) != 0;

    /// <summary>
    /// Returns the device-pixel blur standard deviation of the first pass chain step blurring the backdrop (including
    /// cascaded blurs), for backends or fallbacks that draw only built-in backdrop blur.
    /// </summary>
    public static bool TryGetBackdropBlurSigma(Scene scene, uint effectIndex, out float sigma)
    {
        sigma = 0;
        ReadOnlySpan<LayerEffectData> effects = scene.LayerEffects;
        if (effectIndex == 0 || effectIndex > (uint)effects.Length)
            return false;
        ref readonly LayerEffectData data = ref effects[(int)effectIndex - 1];
        if (!data.ReadsBackdrop)
            return false;

        ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(data.PassStart, data.PassCount);
        uint fromBackdropMask = 0;
        bool found = false;
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly SceneEffectPass p = ref passes[i];
            bool in0Backdrop = p.Input0.IsBackdrop || (p.Input0.TryGetPass(out int k0) && (fromBackdropMask & (1u << k0)) != 0);
            bool in1Backdrop = p.Input1.IsBackdrop || (p.Input1.TryGetPass(out int k1) && (fromBackdropMask & (1u << k1)) != 0);
            if (in0Backdrop || in1Backdrop)
                fromBackdropMask |= 1u << i;
            if (p.Kind == SceneEffectPass.BlurKind && in0Backdrop && p.Value > 0)
            {
                sigma = p.Value;
                found = true;
            }
        }

        return found;
    }

    /// <inheritdoc/>
    public bool Equals(LayerEffectData other) =>
        PassStart == other.PassStart &&
        PassCount == other.PassCount &&
        BackdropReach.Equals(other.BackdropReach) &&
        LogicalScale.Equals(other.LogicalScale) &&
        Flags == other.Flags;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is LayerEffectData other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PassStart, PassCount, BackdropReach, LogicalScale, Flags);

    /// <summary>Checks whether two layer effect entries are equal.</summary>
    public static bool operator ==(LayerEffectData left, LayerEffectData right) => left.Equals(right);

    /// <summary>Checks whether two layer effect entries differ.</summary>
    public static bool operator !=(LayerEffectData left, LayerEffectData right) => !left.Equals(right);
}

/// <summary>A resolved pass of a layer effect chain in <see cref="Scene.EffectPasses"/>, in device pixels.</summary>
public readonly struct SceneEffectPass : IEquatable<SceneEffectPass>
{
    /// <summary>Pass kind: built-in rounded composite.</summary>
    public const byte CompositeKind = EffectPass.KindComposite;

    /// <summary>Pass kind: separable Gaussian blur.</summary>
    public const byte BlurKind = EffectPass.KindBlur;

    /// <summary>Pass kind: custom fragment shader.</summary>
    public const byte ShaderKind = EffectPass.KindShader;

    internal SceneEffectPass(byte kind, byte scaleDivisor, EffectSource input0, EffectSource input1, float value,
        float outputMargin, EffectShader? shader, int paramStart, int paramCount, bool replacesBackdrop = false)
    {
        ReplacesBackdrop = replacesBackdrop;
        Kind = kind;
        ScaleDivisor = scaleDivisor;
        Input0 = input0;
        Input1 = input1;
        Value = value;
        OutputMargin = outputMargin;
        Shader = shader;
        ParamStart = paramStart;
        ParamCount = paramCount;
    }

    /// <summary>The pass kind (<see cref="CompositeKind"/>, <see cref="BlurKind"/> or <see cref="ShaderKind"/>).</summary>
    public byte Kind { get; }

    /// <summary>Resolution divisor (<c>1</c>, <c>2</c>, <c>4</c> or <c>8</c>) for intermediate targets.</summary>
    public byte ScaleDivisor { get; }

    /// <summary>Resolved input 0 (<see cref="EffectSource.Previous"/> has been resolved to a concrete pass index).</summary>
    public EffectSource Input0 { get; }

    /// <summary>Resolved input 1 (<see cref="EffectSource.Previous"/> has been resolved to a concrete pass index).</summary>
    public EffectSource Input1 { get; }

    /// <summary>For <see cref="BlurKind"/>, the Gaussian standard deviation in device pixels; for <see cref="ShaderKind"/>, the sample reach in device pixels.</summary>
    public float Value { get; }

    /// <summary>Device pixels outside the layer's bounds needed in this pass's output by downstream passes.</summary>
    public float OutputMargin { get; }

    /// <summary>The custom shader for <see cref="ShaderKind"/>; <see langword="null"/> otherwise.</summary>
    public EffectShader? Shader { get; }

    /// <summary>The starting index in <see cref="Scene.EffectParameters"/>.</summary>
    public int ParamStart { get; }

    /// <summary>The number of <see cref="Vector4"/> parameters for this pass.</summary>
    public int ParamCount { get; }

    /// <summary>
    /// Whether this final <see cref="ShaderKind"/> pass replaces what is behind the layer instead of being drawn over
    /// it. A renderer draws it without blending, and writes <c>mix(backdrop, output, k)</c> where <c>k</c> is the
    /// layer's opacity times its shape and clip coverage, reading the backdrop as the pass's second input.
    /// </summary>
    public bool ReplacesBackdrop { get; }

    /// <inheritdoc/>
    public bool Equals(SceneEffectPass other) =>
        Kind == other.Kind &&
        ScaleDivisor == other.ScaleDivisor &&
        Input0 == other.Input0 &&
        Input1 == other.Input1 &&
        Value.Equals(other.Value) &&
        OutputMargin.Equals(other.OutputMargin) &&
        ReferenceEquals(Shader, other.Shader) &&
        ParamStart == other.ParamStart &&
        ParamCount == other.ParamCount &&
        ReplacesBackdrop == other.ReplacesBackdrop;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SceneEffectPass other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(ScaleDivisor);
        hash.Add(Input0.Code);
        hash.Add(Input1.Code);
        hash.Add(Value);
        hash.Add(OutputMargin);
        hash.Add(Shader?.Id ?? 0UL);
        hash.Add(ParamStart);
        hash.Add(ParamCount);
        hash.Add(ReplacesBackdrop);
        return hash.ToHashCode();
    }

    /// <summary>Checks whether two scene effect passes are equal.</summary>
    public static bool operator ==(SceneEffectPass left, SceneEffectPass right) => left.Equals(right);

    /// <summary>Checks whether two scene effect passes differ.</summary>
    public static bool operator !=(SceneEffectPass left, SceneEffectPass right) => !left.Equals(right);
}
