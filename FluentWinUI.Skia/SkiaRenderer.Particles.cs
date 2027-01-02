using System.Runtime.CompilerServices;
using FluentWinUI.Core;
using SkiaSharp;

[assembly: InternalsVisibleTo("FluentWinUI.Hosting.WinUI")]
[assembly: InternalsVisibleTo("FluentWinUI")]

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Neither an instance per particle nor a texture. Constant work per fragment, one shape
    // per cell. The 256-cell period allows the CPU's phase to wrap without a visual jump.
    private const string ParticleSkSL = """
        uniform float4 tint;
        float hash(float2 p) {
            return fract(dot(p, float2(0.1031, 0.11369)) * dot(p + 19.19, p.yx + 3.17));
        }
        half4 main(float2 p) {
            float2 cell = floor(p);
            cell = cell - floor(cell / 256.0) * 256.0;
            float rnd = hash(cell);
            float2 center = 0.24 + 0.52 * float2(rnd, hash(cell + float2(37, 17)));
            float d = length(fract(p) - center);
            float radius = 0.025 + rnd * 0.035;
            float core = 1.0 - smoothstep(radius * 0.6, radius + 0.025, d);
            float glow = 1.0 - smoothstep(radius, radius + 0.10, d);
            float alpha = tint.a * (0.45 + rnd * 0.55) * max(core, glow * glow * 0.28);
            return half4(tint.rgb * alpha, alpha);
        }
        """;

    private const string WaveSkSL = """
        uniform float4 tint;
        half4 main(float2 p) {
            float flow = p.y * 0.5 + 0.26 * sin(p.x * 1.5707963) + 0.18 * sin(p.x * 0.78539816 + 1.2);
            float band = 1.0 - smoothstep(0.08, 0.5, abs(fract(flow) - 0.5));
            float a = tint.a * band * band;
            return half4(tint.rgb * a, a);
        }
        """;
    private const string SweepSkSL = """
        uniform float4 tint;
        half4 main(float2 p) {
            float distance = abs(fract((p.y + p.x * 0.5) * 0.25) - 0.5);
            float band = 1.0 - smoothstep(0.035, 0.31, distance);
            float edge = 1.0 - smoothstep(0.008, 0.05, distance);
            float a = tint.a * (0.65 * band * band + 0.35 * edge);
            return half4(tint.rgb * a, a);
        }
        """;

    private SKRuntimeEffect?[]? _particleEffects;
    private LruCache<(ProceduralKind Kind, UiColor Color), SKPaint>? _particlePaints;
    private uint _particleCompileFailures;
    private bool _drawGpuParticles;
    private bool _particleSurfaceVerified;
    private bool _particleHostFrame;

    /// <summary>Opt in from a known hardware GPU host in Performance mode. Raster surfaces still
    /// refuse the effect. Leave false on software GL backends and snapshot renderers.</summary>
    public bool AllowGpuParticles
    {
        get => field;
        set
        {
            if (field == value) return;
            field = value;
            if (!value)
            {
                _drawGpuParticles = false;
                ReleaseParticles();
            }
        }
    }
    /// <summary>Accepted procedural decorations on the most recent full draw (at most four).</summary>
    public int ParticleLayersDrawn { get; private set; }
    /// <summary>Conservative device-pixel work requested by accepted layers, not allocated bytes.</summary>
    public long ParticlePixelsDrawn { get; private set; }
    /// <summary>Number of cached kind/color shaders. Independent of particle count and animation time.</summary>
    public int ParticleShadersCached => _particlePaints?.Count ?? 0;
    public string? ParticleShaderError { get; private set; }

    // WinUI may draw a background and foreground scene on the same surface. Count both
    // under the same cap and release the color cache only after both have drawn.
    internal void BeginParticleHostFrame()
    {
        _particleHostFrame = true;
        BeginBackdropFrame();
        _alphaUsed=false;
        ParticleLayersDrawn = 0;
        ParticlePixelsDrawn = 0;
    }

    internal void EndParticleHostFrame()
    {
        _particleHostFrame = false;
        EndParticles();
        EndBackdropFrame();
    }

    private void BeginParticles(RenderScene scene, bool capture)
    {
        if (!_particleHostFrame)
        {
            _alphaUsed=false;
            ParticleLayersDrawn = 0;
            ParticlePixelsDrawn = 0;
        }
        _drawGpuParticles = !capture && AllowGpuParticles &&
            scene.PaintMotionEnabled && !scene.Palette.IsHighContrast;
        _particleSurfaceVerified = false;
    }

    private SKPaint? ParticlePaint(ParticleField field)
    {
        var key=(field.Kind,field.Color);
        int index=(int)field.Kind;
        uint failed=1u<<index;
        if ((_particleCompileFailures & failed)!=0) return null;
        if (_particlePaints?.TryGetValue(key, out var cached) == true) return cached;
        var effects=_particleEffects??=new SKRuntimeEffect?[3];
        var effect=effects[index];
        if (effect is null)
        {
            string source=field.Kind switch
            {
                ProceduralKind.AuroraWaves=>WaveSkSL,
                ProceduralKind.LightSweep=>SweepSkSL,
                _=>ParticleSkSL
            };
            effect=SKRuntimeEffect.CreateShader(source, out var error);
            if (effect is null)
            {
                ParticleShaderError = error ?? "Shader unavailable";
                _particleCompileFailures |= failed;
                return null;
            }
            effects[index]=effect;
        }
        using var uniforms = new SKRuntimeEffectUniforms(effect);
        var color=field.Color;
        uniforms["tint"] = new float[] { color.Red / 255f, color.Green / 255f, color.Blue / 255f, color.Alpha / 255f };
        using var shader = effect.ToShader(uniforms);
        if (shader is null)
        {
            ParticleShaderError = "Shader uniforms unavailable";
            _particleCompileFailures |= failed;
            return null;
        }
        var paint = new SKPaint { Shader = shader, IsAntialias = false };
        _particlePaints ??= new(4, static p => p.Dispose());
        _particlePaints.Add(key, paint);
        return paint;
    }

    private void DrawParticles(SKCanvas canvas, in LayoutBox box, RenderScene scene, SKRect rect, ElementStyle style)
    {
        if (!_drawGpuParticles || !scene.PaintMotionEnabled || scene.Palette.IsHighContrast || ParticleLayersDrawn >= 4 || box.Node.Particles is not { } field ||
            !scene.IsParticleVisible(box)) return;
        var device = SKRect.Intersect(canvas.TotalMatrix.MapRect(rect), (SKRect)canvas.DeviceClipBounds);
        double pixels = Math.Ceiling(device.Width + 2) * Math.Ceiling(device.Height + 2);
        if (device.IsEmpty || !double.IsFinite(pixels) || pixels > 1_048_576 ||
            pixels > 2_097_152 - ParticlePixelsDrawn) return;
        if (!_particleSurfaceVerified)
        {
            _particleSurfaceVerified = true;
            if (canvas.Surface?.Context is not GRContext { IsAbandoned: false })
            {
                _drawGpuParticles = false;
                return;
            }
        }

        var paint = ParticlePaint(field);
        if (paint is null) return;
        double elapsed = scene.ParticleTime(box);
        float phase = (float)((elapsed * field.Speed / field.Spacing) % 256.0);
        int save = canvas.Save();
        try
        {
            ClipOutline(canvas, rect, style.Corners);
            canvas.Translate(rect.Left, rect.Top);
            canvas.Scale(field.Spacing);
            canvas.Translate(0, phase);
            canvas.DrawRect(SKRect.Create(0, -phase, rect.Width / field.Spacing, rect.Height / field.Spacing), paint);
            ParticleLayersDrawn++;
            ParticlePixelsDrawn += (long)pixels;
        }
        finally { canvas.RestoreToCount(save); }
    }

    private void EndParticles()
    {
        _drawGpuParticles = false;
        if (!_particleHostFrame)
        {
            if (ParticleLayersDrawn == 0) ReleaseParticles();
            if (!_alphaUsed || _releaseAlphaPending) ReleaseAlphaMasks();
        }
    }

    private void ReleaseParticles()
    {
        _particlePaints?.Clear();
        _particlePaints = null;
        if (_particleEffects!=null)
            foreach(var effect in _particleEffects) effect?.Dispose();
        _particleEffects=null;
    }
}
