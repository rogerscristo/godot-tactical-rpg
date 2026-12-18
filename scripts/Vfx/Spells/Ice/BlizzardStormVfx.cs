using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// FFT Blizzaga-inspired AoE blizzard VFX: opens a hexagram glacial seal and frost rime
/// under an overhead vortex cone, rains 14 jagged icicle spears with streak ribbons and
/// per-impact frost shock rings inside a swirling blizzard funnel, then dissipates cleanly.
/// </summary>
[VfxSpell("blizzard_storm")]
public partial class BlizzardStormVfx : VfxBaseEffect
{
    private const int IcicleCount = 20;
    private const int WindRibbonCount = 4;
    private const int WindRibbonSamples = 20;
    private const int TrailSamples = 7;
    private const int MaxTileMarks = 16;

    private readonly MeshInstance3D[] _icicles = new MeshInstance3D[IcicleCount];
    private readonly Material[] _icicleMaterials = new Material[IcicleCount];
    private readonly MeshInstance3D[] _trails = new MeshInstance3D[IcicleCount];
    private readonly MeshInstance3D[] _impactRings = new MeshInstance3D[IcicleCount];
    private readonly MeshInstance3D[] _windRibbons = new MeshInstance3D[WindRibbonCount];
    private readonly Vector3[] _windRibbonBuffer = new Vector3[WindRibbonSamples];
    private readonly Vector3[] _dropOrigins = new Vector3[IcicleCount];
    private readonly Vector3[] _impaleBases = new Vector3[IcicleCount];
    private readonly Vector3[] _dropDirs = new Vector3[IcicleCount];
    private readonly float[] _dropStarts = new float[IcicleCount];
    private readonly float[] _rolls = new float[IcicleCount];
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];
    private readonly List<MeshInstance3D> _tileFrostMarks = new();

    private float _scale;
    private MeshInstance3D? _runeSeal;
    private MeshInstance3D? _mainFrostMark;
    private MeshInstance3D? _mistCylinder;
    private CpuParticles3D? _diamondDust;
    private CpuParticles3D? _snowVeil;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.90f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        _runeSeal = VfxPrimitives.CreateRuneSeal(1.85f * _scale, Palette, starPoints: 6, spinSpeed: 1.6f, emission: 2.8f);
        _runeSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_runeSeal, "progress", 0.0f);
        AddChild(_runeSeal);

        _mainFrostMark = VfxPrimitives.CreateGroundMark(2.30f * _scale, Palette, patternType: 1, emission: 2.0f);
        _mainFrostMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_mainFrostMark, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_mainFrostMark, "fade", 1.0f);
        AddChild(_mainFrostMark);

        _tileFrostMarks.Clear();
        if (impactPoints.Count > 1)
        {
            int tileCount = Mathf.Min(impactPoints.Count, MaxTileMarks);
            for (int i = 0; i < tileCount; i++)
            {
                Vector3 tilePos = impactPoints[i];
                if (tilePos.DistanceSquaredTo(Context.TargetPos) < 0.05f)
                {
                    continue;
                }

                MeshInstance3D tileMark = VfxPrimitives.CreateGroundMark(0.85f * _scale, Palette, patternType: 1, emission: 1.7f);
                tileMark.Position = tilePos + new Vector3(0.0f, 0.042f, 0.0f);
                VfxPrimitives.SetShaderParam(tileMark, "progress", 0.0f);
                VfxPrimitives.SetShaderParam(tileMark, "fade", 1.0f);
                AddChild(tileMark);
                _tileFrostMarks.Add(tileMark);
            }
        }

        VfxPalette cobaltMistPalette = new(
            Core: Palette.Primary,
            Primary: new Color(0.10f, 0.30f, 0.78f, 1.0f),
            Secondary: new Color(0.04f, 0.12f, 0.42f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: Palette.LightColor);

        _mistCylinder = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 2.35f * _scale,
            bottomRadius: 1.95f * _scale,
            height: 3.15f * _scale,
            cobaltMistPalette,
            emission: 0.95f,
            scroll: new Vector2(1.85f, -1.6f));
        _mistCylinder.Position = Context.TargetPos + new Vector3(0.0f, 1.58f * _scale, 0.0f);
        VfxPrimitives.SetShaderParam(_mistCylinder, "vertical_fade", 0.35f);
        VfxPrimitives.SetShaderParam(_mistCylinder, "alpha_scale", 0.0f);
        AddChild(_mistCylinder);

        for (int i = 0; i < WindRibbonCount; i++)
        {
            MeshInstance3D windRibbon = VfxPrimitives.CreateDynamicRibbon(cobaltMistPalette, emission: 1.45f, jitterAmp: 0.04f);
            VfxPrimitives.SetShaderParam(windRibbon, "scroll_speed", 5.8f + i * 0.45f);
            windRibbon.Visible = false;
            AddChild(windRibbon);
            _windRibbons[i] = windRibbon;
        }

        ArrayMesh icicleMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.115f * _scale,
            height: 1.22f * _scale,
            sides: 5);

        for (int i = 0; i < IcicleCount; i++)
        {
            Vector3 tileCenter = impactPoints[i % impactPoints.Count];
            float angle = VfxKit.Hash(i, 17, 5) * Mathf.Tau;
            float spreadR = (0.18f + 0.56f * VfxKit.Hash(i, 31, 9)) * _scale;
            Vector3 landing = tileCenter + new Vector3(
                Mathf.Cos(angle) * spreadR,
                -0.08f * _scale,
                Mathf.Sin(angle) * spreadR);

            float tiltX = 0.55f + (VfxKit.Hash(i, 47, 11) - 0.5f) * 0.18f;
            float tiltZ = (VfxKit.Hash(i, 59, 13) - 0.5f) * 0.24f;
            Vector3 fallDir = new Vector3(tiltX, -1.0f, tiltZ).Normalized();

            _dropDirs[i] = fallDir;
            _impaleBases[i] = landing - fallDir * (1.08f * _scale);
            _dropOrigins[i] = _impaleBases[i] - fallDir * (4.4f * _scale);
            _dropStarts[i] = 0.48f + (i / (float)(IcicleCount - 1)) * 0.86f;
            _rolls[i] = VfxKit.Hash(i, 83, 23) * Mathf.Tau;

            Material mat = VfxPrimitives.CreateCrystalMaterial(Palette, alpha: 0.92f, emission: 0.90f);
            _icicleMaterials[i] = mat;

            MeshInstance3D icicle = new()
            {
                Mesh = icicleMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(icicle);
            _icicles[i] = icicle;

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 3.1f, jitterAmp: 0.02f);
            trail.Visible = false;
            AddChild(trail);
            _trails[i] = trail;

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.14f * _scale, 0.30f * _scale, Palette, emission: 2.7f);
            ring.Position = new Vector3(landing.X, tileCenter.Y + 0.055f, landing.Z);
            ring.Visible = false;
            AddChild(ring);
            _impactRings[i] = ring;
        }

        _diamondDust = VfxPrimitives.CreateContinuousParticles(
            count: 52,
            lifetime: 0.85f,
            speedMin: 1.1f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -1.35f, 0.0f),
            direction: new Vector3(0.35f, -0.8f, 0.25f),
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _diamondDust.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _diamondDust.EmissionSphereRadius = 2.05f * _scale;
        _diamondDust.Position = Context.TargetPos + new Vector3(0.0f, 1.95f * _scale, 0.0f);
        _diamondDust.Emitting = false;
        AddChild(_diamondDust);

        _snowVeil = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.95f,
            speedMin: 0.8f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.26f * _scale,
            scaleMax: 0.54f * _scale,
            startColor: new Color(Palette.Core.R, Palette.Core.G, Palette.Core.B, 0.32f),
            endColor: new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, -0.45f, 0.0f),
            direction: Vector3.Down,
            spread: 120.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_snowVeil);
        _snowVeil.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _snowVeil.EmissionRingRadius = 1.95f * _scale;
        _snowVeil.EmissionRingInnerRadius = 0.65f * _scale;
        _snowVeil.Position = Context.TargetPos + new Vector3(0.0f, 1.85f * _scale, 0.0f);
        _snowVeil.Emitting = false;
        AddChild(_snowVeil);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.5f, range: 7.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + new Vector3(0.0f, 1.6f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.30f, 0.28f, -1.6f);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int burstCount = Mathf.Min(impactPoints.Count, 6);
        for (int i = 0; i < burstCount; i++)
        {
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: 18,
                lifetime: 0.58f,
                speedMin: 1.5f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.17f * _scale,
                startColor: Palette.Core,
                endColor: Palette.Secondary,
                gravity: new Vector3(0.0f, -3.5f, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            burst.Position = impactPoints[i] + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            AddChild(burst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSealAndFrost(t);
        UpdateVortexAndFunnel(t);
        UpdateIcicles(t);
        UpdateParticles(t);
        UpdateLight(t);
    }

    private void UpdateSealAndFrost(float t)
    {
        if (_runeSeal is not null)
        {
            float open = VfxKit.Clamp01(t / 0.35f);
            float fade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            _runeSeal.Visible = fade > 0.01f;
            _runeSeal.Scale = Vector3.One * VfxKit.EaseOutBack(open);
            VfxPrimitives.SetShaderParam(_runeSeal, "progress", open * fade);
            VfxPrimitives.SetShaderParam(_runeSeal, "emission_strength", 2.8f * fade);
        }

        float rimeSpread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.06f) / 0.52f));
        float rimeFade = 1.0f - VfxKit.SmoothStep(1.68f, Duration, t);

        if (_mainFrostMark is not null)
        {
            _mainFrostMark.Visible = rimeFade > 0.01f;
            VfxPrimitives.SetShaderParam(_mainFrostMark, "progress", rimeSpread);
            VfxPrimitives.SetShaderParam(_mainFrostMark, "fade", rimeFade);
        }

        for (int i = 0; i < _tileFrostMarks.Count; i++)
        {
            MeshInstance3D mark = _tileFrostMarks[i];
            mark.Visible = rimeFade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", rimeSpread);
            VfxPrimitives.SetShaderParam(mark, "fade", rimeFade * 0.88f);
        }
    }

    private void UpdateVortexAndFunnel(float t)
    {
        float liftOut = VfxKit.SmoothStep(1.65f, Duration, t);
        float mistEnv = VfxKit.Span(t, 0.18f, 2.22f, soft: 0.34f);
        float ribbonEnv = VfxKit.Span(t, 0.12f, 2.25f, soft: 0.32f);

        if (_mistCylinder is not null)
        {
            _mistCylinder.Visible = mistEnv > 0.01f;
            float openScale = Mathf.Lerp(0.55f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.18f) / 0.36f)));
            float ascend = liftOut * 1.45f * _scale;
            _mistCylinder.Position = Context.TargetPos + new Vector3(0.0f, 1.58f * _scale + ascend, 0.0f);
            _mistCylinder.Rotation = new Vector3(0.0f, -t * 3.8f, 0.0f);
            _mistCylinder.Scale = new Vector3(openScale * (1.0f + liftOut * 0.20f), 1.0f + liftOut * 0.30f, openScale * (1.0f + liftOut * 0.20f));
            VfxPrimitives.SetShaderParam(_mistCylinder, "alpha_scale", 0.42f * mistEnv);
            VfxPrimitives.SetShaderParam(_mistCylinder, "dissolve", liftOut * 0.95f);
        }

        float formU = VfxKit.SmoothStep(0.12f, 0.48f, t);
        float radiusScale = Mathf.Lerp(0.45f, 1.0f, formU) * (1.0f + liftOut * 0.22f);
        float ascendY = liftOut * 1.65f * _scale;

        for (int r = 0; r < WindRibbonCount; r++)
        {
            MeshInstance3D ribbon = _windRibbons[r];
            if (ribbonEnv <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float basePhase = (r / (float)WindRibbonCount) * Mathf.Tau;
            float spinRate = 7.4f + r * 0.65f;
            float turns = 1.45f * Mathf.Tau;
            float tiltAngle = 0.28f * ((r % 2 == 0) ? 1.0f : -0.8f);

            for (int p = 0; p < WindRibbonSamples; p++)
            {
                float frac = p / (float)(WindRibbonSamples - 1);
                float y = ascendY + Mathf.Lerp(0.22f, 3.35f, frac) * _scale;
                float rad = Mathf.Lerp(1.25f, 2.55f, frac) * _scale * radiusScale;
                float angle = basePhase + frac * turns - t * spinRate;
                float diagonalShift = (frac - 0.5f) * tiltAngle * 1.35f * _scale;

                _windRibbonBuffer[p] = Context.TargetPos + new Vector3(
                    Mathf.Cos(angle) * rad + diagonalShift,
                    y + Mathf.Sin(angle) * 0.24f * _scale,
                    Mathf.Sin(angle) * rad);
            }

            float wStart = 0.36f * _scale * ribbonEnv;
            float wEnd = 0.58f * _scale * ribbonEnv;
            VfxPrimitives.UpdateRibbon(ribbon, _windRibbonBuffer, wStart, wEnd);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", 0.62f * ribbonEnv);
        }
    }

    private void UpdateIcicles(float t)
    {
        const float dropDur = 0.19f;
        float globalDissolve = VfxKit.SmoothStep(1.65f, 2.22f, t);

        for (int i = 0; i < IcicleCount; i++)
        {
            float dropStart = _dropStarts[i];
            float dropEnd = dropStart + dropDur;

            MeshInstance3D icicle = _icicles[i];
            MeshInstance3D trail = _trails[i];
            MeshInstance3D ring = _impactRings[i];

            if (t < dropStart || globalDissolve >= 0.995f)
            {
                icicle.Visible = false;
                trail.Visible = false;
                ring.Visible = false;
                continue;
            }

            icicle.Visible = true;
            if (t < dropEnd)
            {
                float u = VfxKit.EaseInCubic((t - dropStart) / dropDur);
                Vector3 pos = _dropOrigins[i].Lerp(_impaleBases[i], u);
                icicle.Transform = BuildCrystalTransform(pos, _dropDirs[i], new Vector3(0.95f, 1.25f, 0.95f), _rolls[i] + t * 5.0f);
                UpdateIcicleShader(_icicleMaterials[i], 1.10f, 0.94f, 0.0f);

                float tailU = Mathf.Max(0.0f, u - 0.65f);
                UpdateTrailRibbon(trail, _dropOrigins[i], _impaleBases[i], u, tailU, fade: 1.0f);
                ring.Visible = false;
            }
            else
            {
                float age = t - dropEnd;
                float impactFlash = VfxKit.Bell(age, 0.02f, 0.12f);
                float squash = 1.0f + 0.16f * impactFlash;
                icicle.Transform = BuildCrystalTransform(_impaleBases[i], _dropDirs[i], new Vector3(squash, 1.0f, squash), _rolls[i]);

                float emission = (0.90f + 1.8f * impactFlash) * (1.0f - globalDissolve * 0.6f);
                UpdateIcicleShader(_icicleMaterials[i], emission, 0.92f * (1.0f - globalDissolve * 0.3f), globalDissolve);

                float trailFade = 1.0f - VfxKit.Clamp01(age / 0.14f);
                if (trailFade > 0.02f)
                {
                    UpdateTrailRibbon(trail, _dropOrigins[i], _impaleBases[i], 1.0f, Mathf.Lerp(0.35f, 1.0f, 1.0f - trailFade), trailFade);
                }
                else
                {
                    trail.Visible = false;
                }

                float ringU = VfxKit.Clamp01(age / 0.44f);
                if (ringU < 0.98f)
                {
                    ring.Visible = true;
                    float ringScale = Mathf.Lerp(0.3f, 2.35f * _scale, VfxKit.EaseOutCubic(ringU));
                    ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
                    FadeShockRing(ring, Palette.Primary, 2.7f, 1.0f - VfxKit.EaseOutQuad(ringU));
                }
                else
                {
                    ring.Visible = false;
                }
            }
        }
    }

    private void UpdateTrailRibbon(MeshInstance3D trail, Vector3 start, Vector3 end, float headU, float tailU, float fade)
    {
        if (headU - tailU < 0.02f || fade <= 0.02f)
        {
            trail.Visible = false;
            return;
        }

        trail.Visible = true;
        for (int s = 0; s < TrailSamples; s++)
        {
            float frac = s / (float)(TrailSamples - 1);
            _trailBuffer[s] = start.Lerp(end, Mathf.Lerp(headU, tailU, frac));
        }

        VfxPrimitives.UpdateRibbon(trail, _trailBuffer, 0.15f * _scale * fade, 0.02f * _scale * fade);
    }

    private void UpdateParticles(float t)
    {
        bool stormActive = t >= 0.20f && t <= 1.65f;
        if (_diamondDust is not null)
        {
            _diamondDust.Emitting = stormActive;
        }

        if (_snowVeil is not null)
        {
            _snowVeil.Emitting = stormActive;
        }
    }

    private void UpdateLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float envelope = VfxKit.Span(t, 0.05f, Duration, soft: 0.35f);
        float barrageFlicker = 0.82f + 0.36f * VfxKit.Flicker(t, 14.0f);
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.06f, 0.35f);
        _dynamicLight.LightEnergy = (2.1f * barrageFlicker + 2.6f * impactSpike) * envelope;
    }

    private void UpdateIcicleShader(Material mat, float emission, float alpha, float dissolve)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, alpha * (1.0f - dissolve));
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static void FadeShockRing(MeshInstance3D ring, Color color, float baseEmission, float alpha)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh q && q.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }

    private static Transform3D BuildCrystalTransform(Vector3 origin, Vector3 yDir, Vector3 localScale, float roll)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        Basis b = new(x, y, z);
        if (Mathf.Abs(roll) > 1e-5f)
        {
            b = b.Rotated(y, roll);
        }

        return new Transform3D(new Basis(b.X * localScale.X, b.Y * localScale.Y, b.Z * localScale.Z), origin);
    }
}
