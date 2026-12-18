using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Frost Nova VFX: condenses an imploding glacial orb with inward-pulling snow sparkles,
/// detonates into twin expanding frost shock rings, 12 radially erupting crystal spikes,
/// a wide crystalline frost ground mark, and glittering diamond dust before cracking away.
/// </summary>
[VfxSpell("frost_nova")]
public partial class FrostNovaVfx : VfxBaseEffect
{
    private const int SpikeCount = 12;
    private const int InnerSpikeCount = 6;
    private const int MaxSecondaryTileRings = 12;
    private const float WaveStartTime = 0.35f;
    private const float CrackStartTime = 1.30f;

    private static readonly Color DeepSapphireSecondary = new(0.05f, 0.18f, 0.56f, 1.0f);

    private readonly MeshInstance3D[] _spikes = new MeshInstance3D[SpikeCount];
    private readonly Material[] _spikeMaterials = new Material[SpikeCount];
    private readonly Vector3[] _radialDirs = new Vector3[SpikeCount];
    private readonly Vector3[] _spikeTiltDirs = new Vector3[SpikeCount];
    private readonly float[] _spikeHeightScales = new float[SpikeCount];
    private readonly float[] _spikeRolls = new float[SpikeCount];
    private readonly MeshInstance3D[] _innerSpikes = new MeshInstance3D[InnerSpikeCount];
    private readonly Material[] _innerSpikeMaterials = new Material[InnerSpikeCount];
    private readonly Vector3[] _innerRadialDirs = new Vector3[InnerSpikeCount];
    private readonly Vector3[] _innerTiltDirs = new Vector3[InnerSpikeCount];
    private readonly float[] _innerHeightScales = new float[InnerSpikeCount];
    private readonly float[] _innerRolls = new float[InnerSpikeCount];
    private readonly List<MeshInstance3D> _tileRings = new();

    private float _scale;
    private MeshInstance3D? _condenseOrb;
    private MeshInstance3D? _chargeSeal;
    private MeshInstance3D? _frostMark;
    private MeshInstance3D? _innerWaveRing;
    private MeshInstance3D? _outerWaveRing;
    private CpuParticles3D? _inwardSparkles;
    private CpuParticles3D? _diamondDust;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 1.9f;
        ImpactTime = 0.58f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        _condenseOrb = VfxPrimitives.CreateEnergySphere(0.42f * _scale, Palette, emission: 3.0f, displaceAmp: 0.06f);
        _condenseOrb.Position = Context.TargetPos + Vector3.Up * (0.7f * _scale);
        AddChild(_condenseOrb);

        _chargeSeal = VfxPrimitives.CreateRuneSeal(1.15f * _scale, Palette, starPoints: 6, spinSpeed: -2.2f, emission: 2.3f);
        _chargeSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_chargeSeal, "progress", 0.0f);
        AddChild(_chargeSeal);

        VfxPalette deepFrostPalette = Palette with
        {
            Primary = Palette.Primary.Lerp(Palette.Secondary, 0.45f),
            Secondary = DeepSapphireSecondary
        };

        _frostMark = VfxPrimitives.CreateGroundMark(2.05f * _scale, deepFrostPalette, patternType: 1, emission: 1.15f);
        _frostMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "fade", 1.0f);
        _frostMark.Visible = false;
        AddChild(_frostMark);

        _innerWaveRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.58f * _scale, Palette, emission: 3.4f);
        _innerWaveRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _innerWaveRing.Visible = false;
        AddChild(_innerWaveRing);

        _outerWaveRing = VfxPrimitives.CreateShockRing(0.34f * _scale, 0.66f * _scale, Palette, emission: 3.0f);
        _outerWaveRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _outerWaveRing.Visible = false;
        AddChild(_outerWaveRing);

        _tileRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int tileCount = Mathf.Min(impactPoints.Count, MaxSecondaryTileRings);
        for (int i = 0; i < tileCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D tileRing = VfxPrimitives.CreateShockRing(0.18f * _scale, 0.36f * _scale, Palette, emission: 2.4f);
            tileRing.Position = pt + new Vector3(0.0f, 0.055f, 0.0f);
            tileRing.Visible = false;
            AddChild(tileRing);
            _tileRings.Add(tileRing);
        }

        ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.155f * _scale,
            height: 1.05f * _scale,
            sides: 6);

        VfxPalette spikePalette = Palette with { Secondary = DeepSapphireSecondary };

        for (int i = 0; i < SpikeCount; i++)
        {
            float angle = (i / (float)SpikeCount) * Mathf.Tau + (VfxKit.Hash(i, 19, 3) - 0.5f) * 0.12f;
            Vector3 radial = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            float outwardTilt = (i % 2 == 0 ? 0.62f : 0.78f) + 0.12f * VfxKit.Hash(i, 37, 7);

            _radialDirs[i] = radial;
            _spikeTiltDirs[i] = (radial * outwardTilt + Vector3.Up).Normalized();
            _spikeHeightScales[i] = (i % 2 == 0 ? 1.08f : 0.84f) + 0.16f * VfxKit.Hash(i, 53, 11);
            _spikeRolls[i] = VfxKit.Hash(i, 79, 13) * Mathf.Tau;

            Material mat = VfxPrimitives.CreateCrystalMaterial(spikePalette, alpha: 0.92f, emission: 0.80f);
            _spikeMaterials[i] = mat;

            MeshInstance3D spike = new()
            {
                Mesh = spikeMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(spike);
            _spikes[i] = spike;
        }

        ArrayMesh innerSpikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.185f * _scale,
            height: 1.55f * _scale,
            sides: 6);

        for (int i = 0; i < InnerSpikeCount; i++)
        {
            float angle = (i / (float)InnerSpikeCount) * Mathf.Tau + 0.26f + (VfxKit.Hash(i, 91, 5) - 0.5f) * 0.10f;
            Vector3 radial = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            float steepTilt = 0.24f + 0.08f * VfxKit.Hash(i, 107, 9);

            _innerRadialDirs[i] = radial;
            _innerTiltDirs[i] = (radial * steepTilt + Vector3.Up).Normalized();
            _innerHeightScales[i] = 0.92f + 0.16f * VfxKit.Hash(i, 127, 17);
            _innerRolls[i] = VfxKit.Hash(i, 149, 19) * Mathf.Tau;

            Material mat = VfxPrimitives.CreateCrystalMaterial(spikePalette, alpha: 0.94f, emission: 0.80f);
            _innerSpikeMaterials[i] = mat;

            MeshInstance3D innerSpike = new()
            {
                Mesh = innerSpikeMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(innerSpike);
            _innerSpikes[i] = innerSpike;
        }

        _inwardSparkles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.32f,
            speedMin: 0.10f * _scale,
            speedMax: 0.35f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.13f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _inwardSparkles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _inwardSparkles.EmissionSphereRadius = 1.55f * _scale;
        _inwardSparkles.RadialAccelMin = -9.5f * _scale;
        _inwardSparkles.RadialAccelMax = -5.5f * _scale;
        _inwardSparkles.Position = Context.TargetPos + Vector3.Up * (0.7f * _scale);
        _inwardSparkles.Emitting = true;
        AddChild(_inwardSparkles);

        _diamondDust = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.78f,
            speedMin: 0.55f * _scale,
            speedMax: 1.65f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Colors.White,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -0.55f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _diamondDust.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _diamondDust.EmissionSphereRadius = 2.25f * _scale;
        _diamondDust.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _diamondDust.Emitting = false;
        AddChild(_diamondDust);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.4f, range: 7.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.24f, -1.5f);

        CpuParticles3D novaBurst = VfxPrimitives.CreateParticleBurst(
            count: 40,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: Colors.White,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        novaBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(novaBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCondensingPhase(t);
        UpdateWaveAndGround(t);
        UpdateCrystalSpikes(t);
        UpdateParticles(t);
        UpdateLight(t);
    }

    private void UpdateCondensingPhase(float t)
    {
        if (_condenseOrb is not null)
        {
            if (t < WaveStartTime)
            {
                float u = VfxKit.Clamp01(t / WaveStartTime);
                float shrink = Mathf.Lerp(1.65f, 0.26f, VfxKit.EaseInCubic(u));
                _condenseOrb.Visible = true;
                _condenseOrb.Scale = Vector3.One * shrink;
                VfxPrimitives.SetShaderParam(_condenseOrb, "emission_strength", Mathf.Lerp(2.2f, 5.8f, u));
                VfxPrimitives.SetShaderParam(_condenseOrb, "alpha_scale", 0.92f);
                VfxPrimitives.SetShaderParam(_condenseOrb, "dissolve", 0.0f);
            }
            else if (t < WaveStartTime + 0.14f)
            {
                float popU = VfxKit.Clamp01((t - WaveStartTime) / 0.14f);
                _condenseOrb.Visible = true;
                _condenseOrb.Scale = Vector3.One * Mathf.Lerp(0.32f, 2.05f, VfxKit.EaseOutCubic(popU));
                VfxPrimitives.SetShaderParam(_condenseOrb, "emission_strength", Mathf.Lerp(6.2f, 2.0f, popU));
                VfxPrimitives.SetShaderParam(_condenseOrb, "alpha_scale", 1.0f - popU);
                VfxPrimitives.SetShaderParam(_condenseOrb, "dissolve", popU);
            }
            else
            {
                _condenseOrb.Visible = false;
            }
        }

        if (_chargeSeal is not null)
        {
            float open = VfxKit.Clamp01(t / 0.24f);
            float squeeze = t < WaveStartTime
                ? Mathf.Lerp(1.10f, 0.72f, VfxKit.EaseInCubic(t / WaveStartTime))
                : Mathf.Lerp(0.72f, 1.35f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - WaveStartTime) / 0.25f)));
            float fade = 1.0f - VfxKit.SmoothStep(0.42f, 0.72f, t);

            _chargeSeal.Visible = fade > 0.01f && t < 0.75f;
            _chargeSeal.Scale = Vector3.One * (VfxKit.EaseOutBack(open) * squeeze);
            VfxPrimitives.SetShaderParam(_chargeSeal, "progress", open * fade);
            VfxPrimitives.SetShaderParam(_chargeSeal, "emission_strength", 2.3f * fade);
        }
    }

    private void UpdateWaveAndGround(float t)
    {
        if (_frostMark is not null)
        {
            if (t < WaveStartTime)
            {
                _frostMark.Visible = false;
            }
            else
            {
                float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - WaveStartTime) / 0.36f));
                float recede = VfxKit.SmoothStep(CrackStartTime, Duration, t);
                float progress = spread * (1.0f - recede * 0.78f);
                float fade = 1.0f - recede;

                _frostMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_frostMark, "progress", progress);
                VfxPrimitives.SetShaderParam(_frostMark, "fade", fade);
            }
        }

        UpdateWaveRing(_innerWaveRing, t, start: WaveStartTime, duration: 0.72f, maxScale: 3.10f * _scale, Palette.Core, 3.4f);
        UpdateWaveRing(_outerWaveRing, t, start: WaveStartTime + 0.11f, duration: 0.78f, maxScale: 3.75f * _scale, Palette.Primary, 3.0f);

        for (int i = 0; i < _tileRings.Count; i++)
        {
            UpdateWaveRing(_tileRings[i], t, start: ImpactTime - 0.05f, duration: 0.56f, maxScale: 1.95f * _scale, Palette.Primary, 2.4f);
        }
    }

    private void UpdateCrystalSpikes(float t)
    {
        float crackFlash = VfxKit.Bell(t - CrackStartTime, 0.025f, 0.085f);
        float dissolve = VfxKit.SmoothStep(1.32f, 1.76f, t);

        for (int i = 0; i < SpikeCount; i++)
        {
            float stagger = (i % 2) * 0.045f + (i / (float)SpikeCount) * 0.06f;
            float spikeStart = WaveStartTime + stagger;
            MeshInstance3D spike = _spikes[i];

            if (t < spikeStart || dissolve >= 0.995f)
            {
                spike.Visible = false;
                continue;
            }

            spike.Visible = true;
            float eruptU = VfxKit.Clamp01((t - spikeStart) / 0.34f);
            float radius = Mathf.Lerp(0.80f, 2.10f, VfxKit.EaseOutCubic(eruptU)) * _scale;
            float heightPop = eruptU < 1.0f ? Mathf.Max(0.05f, VfxKit.EaseOutBack(eruptU)) : 1.0f;
            float widthPop = Mathf.Lerp(0.55f, 1.0f, VfxKit.EaseOutQuad(eruptU));

            Vector3 basePos = Context.TargetPos + _radialDirs[i] * radius + new Vector3(0.0f, -0.10f * _scale, 0.0f);
            Vector3 localScale = new(widthPop, _spikeHeightScales[i] * heightPop, widthPop);

            spike.Transform = BuildCrystalTransform(basePos, _spikeTiltDirs[i], localScale, _spikeRolls[i]);

            float impactGlint = VfxKit.Bell(t - (spikeStart + 0.16f), 0.02f, 0.14f);
            float emission = Mathf.Lerp(0.80f + 1.05f * impactGlint, 4.2f, crackFlash) * (1.0f - dissolve * 0.65f);
            UpdateCrystalShader(_spikeMaterials[i], emission, 0.92f * (1.0f - dissolve * 0.3f), dissolve, crackFlash);
        }

        for (int i = 0; i < InnerSpikeCount; i++)
        {
            float spikeStart = WaveStartTime + i * 0.018f;
            MeshInstance3D innerSpike = _innerSpikes[i];

            if (t < spikeStart || dissolve >= 0.995f)
            {
                innerSpike.Visible = false;
                continue;
            }

            innerSpike.Visible = true;
            float eruptU = VfxKit.Clamp01((t - spikeStart) / 0.28f);
            float radius = Mathf.Lerp(0.32f, 0.75f, VfxKit.EaseOutCubic(eruptU)) * _scale;
            float heightPop = eruptU < 1.0f ? Mathf.Max(0.05f, VfxKit.EaseOutBack(eruptU)) : 1.0f;
            float widthPop = Mathf.Lerp(0.55f, 1.0f, VfxKit.EaseOutQuad(eruptU));

            Vector3 basePos = Context.TargetPos + _innerRadialDirs[i] * radius + new Vector3(0.0f, -0.10f * _scale, 0.0f);
            Vector3 localScale = new(widthPop, _innerHeightScales[i] * heightPop, widthPop);

            innerSpike.Transform = BuildCrystalTransform(basePos, _innerTiltDirs[i], localScale, _innerRolls[i]);

            float impactGlint = VfxKit.Bell(t - (spikeStart + 0.14f), 0.02f, 0.14f);
            float emission = Mathf.Lerp(0.80f + 1.05f * impactGlint, 4.2f, crackFlash) * (1.0f - dissolve * 0.65f);
            UpdateCrystalShader(_innerSpikeMaterials[i], emission, 0.94f * (1.0f - dissolve * 0.3f), dissolve, crackFlash);
        }
    }

    private void UpdateParticles(float t)
    {
        if (_inwardSparkles is not null)
        {
            _inwardSparkles.Emitting = t < WaveStartTime;
        }

        if (_diamondDust is not null)
        {
            _diamondDust.Emitting = t >= WaveStartTime && t <= CrackStartTime + 0.04f;
        }
    }

    private void UpdateLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < WaveStartTime)
        {
            _dynamicLight.LightEnergy = Mathf.Lerp(1.0f, 2.8f, VfxKit.Clamp01(t / WaveStartTime));
        }
        else
        {
            float waveSpike = 4.2f * VfxKit.Bell(t - WaveStartTime, 0.04f, 0.22f);
            float impactSpike = 2.6f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.25f);
            float crackSpike = 2.8f * VfxKit.Bell(t - CrackStartTime, 0.025f, 0.16f);
            float tailFade = 1.0f - VfxKit.SmoothStep(1.42f, Duration, t);
            _dynamicLight.LightEnergy = (0.9f + waveSpike + impactSpike + crackSpike) * tailFade;
        }
    }

    private void UpdateCrystalShader(Material mat, float emission, float alpha, float dissolve, float flash)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", DeepSapphireSecondary.Lerp(Colors.White, flash * 0.85f));
            sm.SetShaderParameter("rim_color", Palette.Primary.Lerp(Colors.White, flash));
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            Color col = Palette.Primary.Lerp(Colors.White, flash);
            std.AlbedoColor = new Color(col.R, col.G, col.B, alpha * (1.0f - dissolve));
            std.Emission = col;
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static void UpdateWaveRing(
        MeshInstance3D? ring,
        float t,
        float start,
        float duration,
        float maxScale,
        Color color,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (t < start)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - start) / duration);
        if (u >= 0.99f)
        {
            ring.Visible = false;
            return;
        }

        ring.Visible = true;
        float s = Mathf.Lerp(0.35f, maxScale, VfxKit.EaseOutCubic(u));
        ring.Scale = new Vector3(s, 1.0f, s);

        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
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
