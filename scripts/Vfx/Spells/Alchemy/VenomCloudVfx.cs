using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Bio / Bioga Chemist VFX: spinning chartreuse-green alchemical vial arcing with a toxic
/// ribbon trail, shattering into layered deep necrotic bruise-purple and toxic chartreuse particle
/// plumes plus displaced toxic wisps over a bubbling acid pool.
/// </summary>
[VfxSpell("venom_cloud")]
public partial class VenomCloudVfx : VfxBaseEffect
{
    private const int ToxicWispCount = 4;
    private const int AcidBubbleCount = 6;
    private const int TrailSampleCount = 12;

    private sealed class ToxicWispSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 BasePos { get; init; }
        public required float BaseScale { get; init; }
        public required float Delay { get; init; }
        public required float RiseHeight { get; init; }
        public required float BobPhase { get; init; }
        public required Vector3 DriftOffset { get; init; }
    }

    private sealed class AcidBubbleSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 BasePos { get; init; }
        public required float PhaseOffset { get; init; }
        public required float CycleDuration { get; init; }
        public required float RiseHeight { get; init; }
    }

    private static readonly VfxPalette VialPalette = new(
        Core: new Color(0.94f, 1.00f, 0.72f, 1.0f),
        Primary: new Color(0.58f, 0.98f, 0.14f, 1.0f),
        Secondary: new Color(0.24f, 0.74f, 0.10f, 1.0f),
        DarkAccent: new Color(0.08f, 0.18f, 0.04f, 1.0f),
        LightColor: new Color(0.68f, 1.00f, 0.24f, 1.0f));

    private static readonly VfxPalette ToxicChartreusePalette = new(
        Core: new Color(0.90f, 1.00f, 0.66f, 1.0f),
        Primary: new Color(0.56f, 0.96f, 0.16f, 1.0f),
        Secondary: new Color(0.48f, 0.14f, 0.72f, 1.0f),
        DarkAccent: new Color(0.08f, 0.14f, 0.05f, 1.0f),
        LightColor: new Color(0.64f, 1.00f, 0.24f, 1.0f));

    private static readonly VfxPalette ToxicVioletPalette = new(
        Core: new Color(0.84f, 0.98f, 0.64f, 1.0f),
        Primary: new Color(0.62f, 0.22f, 0.84f, 1.0f),
        Secondary: new Color(0.38f, 0.86f, 0.16f, 1.0f),
        DarkAccent: new Color(0.10f, 0.06f, 0.16f, 1.0f),
        LightColor: new Color(0.66f, 0.96f, 0.26f, 1.0f));

    private readonly List<ToxicWispSpec> _toxicWisps = new();
    private readonly List<AcidBubbleSpec> _acidBubbles = new();
    private readonly Vector3[] _trailPoints = new Vector3[TrailSampleCount];

    private float _scale;
    private float _arcHeight;
    private Vector3 _flightStart;
    private Vector3 _flightEnd;

    private Node3D? _vialRoot;
    private MeshInstance3D? _vialTrailRibbon;
    private MeshInstance3D? _acidPoolMark;
    private MeshInstance3D? _shatterRing;
    private CpuParticles3D? _risingBubbles;
    private CpuParticles3D? _necroticBaseCloud;
    private CpuParticles3D? _toxicMistClouds;
    private OmniLight3D? _acidLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.3f;
        ImpactTime = 0.68f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _flightEnd = Context.TargetPos + new Vector3(0.0f, 0.22f * _scale, 0.0f);

        float horizDistSq = new Vector2(
            Context.TargetPos.X - Context.CasterPos.X,
            Context.TargetPos.Z - Context.CasterPos.Z).LengthSquared();
        _flightStart = horizDistSq < 0.06f
            ? Context.TargetPos + new Vector3(-0.75f * _scale, 1.05f * _scale, -0.45f * _scale)
            : Context.CasterPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        _arcHeight = 2.2f * _scale;

        SetupAlchemicalVial();
        SetupAcidPoolAndRing();
        SetupToxicWispsAndBubbles();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.24f, 0.22f, -1.2f);

        CpuParticles3D shatterSparks = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.56f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: ToxicChartreusePalette.Core,
            endColor: ToxicChartreusePalette.Secondary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        shatterSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.32f * _scale, 0.0f);
        AddChild(shatterSparks);

        CpuParticles3D toxicSplash = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.78f,
            speedMin: 1.0f * _scale,
            speedMax: 3.1f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.48f * _scale,
            startColor: new Color(0.52f, 0.98f, 0.16f, 0.86f),
            endColor: new Color(0.24f, 0.10f, 0.36f, 0.0f),
            gravity: new Vector3(0.0f, 0.95f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(toxicSplash);
        toxicSplash.Position = Context.TargetPos + new Vector3(0.0f, 0.26f * _scale, 0.0f);
        AddChild(toxicSplash);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateVialAndTrail(t);
        UpdateAcidPoolAndRing(t);
        UpdateToxicWispsAndBubbles(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupAlchemicalVial()
    {
        _vialRoot = new Node3D
        {
            Position = _flightStart
        };
        AddChild(_vialRoot);

        MeshInstance3D bulb = VfxPrimitives.CreateEnergySphere(
            0.16f * _scale,
            VialPalette,
            emission: 2.9f,
            displaceAmp: 0.015f);
        bulb.Scale = new Vector3(1.0f, 1.12f, 1.0f);
        VfxPrimitives.SetShaderParam(bulb, "alpha_scale", 0.95f);
        _vialRoot.AddChild(bulb);

        MeshInstance3D neck = VfxPrimitives.CreateEnergyCylinder(
            0.052f * _scale,
            0.078f * _scale,
            0.16f * _scale,
            VialPalette,
            emission: 2.6f,
            scroll: new Vector2(0.0f, -1.2f));
        neck.Position = new Vector3(0.0f, 0.19f * _scale, 0.0f);
        _vialRoot.AddChild(neck);

        MeshInstance3D corkRim = VfxPrimitives.CreateEnergyCylinder(
            0.068f * _scale,
            0.062f * _scale,
            0.045f * _scale,
            ToxicVioletPalette,
            emission: 2.2f);
        corkRim.Position = new Vector3(0.0f, 0.27f * _scale, 0.0f);
        _vialRoot.AddChild(corkRim);

        _vialTrailRibbon = VfxPrimitives.CreateDynamicRibbon(VialPalette, emission: 2.8f, jitterAmp: 0.05f);
        AddChild(_vialTrailRibbon);
    }

    private void SetupAcidPoolAndRing()
    {
        _acidPoolMark = VfxPrimitives.CreateGroundMark(
            2.2f * _scale,
            ToxicChartreusePalette,
            patternType: 3,
            emission: 2.1f);
        _acidPoolMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _acidPoolMark.Visible = false;
        AddChild(_acidPoolMark);

        _shatterRing = VfxPrimitives.CreateShockRing(
            0.22f * _scale,
            0.46f * _scale,
            ToxicChartreusePalette,
            emission: 3.1f);
        _shatterRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _shatterRing.Visible = false;
        AddChild(_shatterRing);
    }

    private void SetupToxicWispsAndBubbles()
    {
        _toxicWisps.Clear();
        _acidBubbles.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < ToxicWispCount; i++)
        {
            Vector3 anchor = i == 0 ? Context.TargetPos : impactPoints[i % impactPoints.Count];
            float angle = (i / (float)ToxicWispCount) * Mathf.Tau + 0.35f + VfxKit.Hash(i, 17, 3) * 0.45f;
            float radialDist = i == 0
                ? 0.0f
                : (0.45f + 0.42f * VfxKit.Hash(i, 29, 11)) * _scale;

            Vector3 basePos = anchor + new Vector3(
                Mathf.Cos(angle) * radialDist,
                (0.42f + 0.30f * VfxKit.Hash(i, 41, 7)) * _scale,
                Mathf.Sin(angle) * radialDist);

            float radius = (i == 0 ? 0.62f : Mathf.Lerp(0.48f, 0.58f, VfxKit.Hash(i, 53, 19))) * _scale;
            VfxPalette wispPalette = (i % 2 == 0) ? ToxicVioletPalette : ToxicChartreusePalette;
            MeshInstance3D wisp = VfxPrimitives.CreateEnergySphere(
                radius,
                wispPalette,
                emission: 1.4f,
                displaceAmp: 0.24f);
            VfxPrimitives.SetShaderParam(wisp, "noise_scale", 3.2f);
            VfxPrimitives.SetShaderParam(wisp, "dissolve", 0.32f);
            VfxPrimitives.SetShaderParam(wisp, "fresnel_power", 2.8f);
            VfxPrimitives.SetShaderParam(wisp, "alpha_scale", 0.55f);
            VfxPrimitives.SetShaderParam(wisp, "time_offset", i * 1.85f);
            wisp.Position = basePos;
            wisp.Visible = false;
            AddChild(wisp);

            _toxicWisps.Add(new ToxicWispSpec
            {
                Mesh = wisp,
                BasePos = basePos,
                BaseScale = 0.88f + 0.24f * VfxKit.Hash(i, 61, 2),
                Delay = i == 0 ? 0.0f : 0.03f + i * 0.035f,
                RiseHeight = (0.68f + 0.40f * VfxKit.Hash(i, 71, 5)) * _scale,
                BobPhase = i * 1.35f,
                DriftOffset = new Vector3(
                    Mathf.Cos(angle) * 0.28f * _scale,
                    0.0f,
                    Mathf.Sin(angle) * 0.28f * _scale)
            });
        }

        // Popping bright acid-green bubble spheres over the toxic pool
        for (int b = 0; b < AcidBubbleCount; b++)
        {
            float angle = (b / (float)AcidBubbleCount) * Mathf.Tau + 0.4f;
            float dist = (0.22f + 0.55f * VfxKit.Hash(b, 97, 5)) * _scale;
            float r = (0.08f + 0.06f * VfxKit.Hash(b, 103, 11)) * _scale;
            MeshInstance3D bubble = VfxPrimitives.CreateEnergySphere(
                r,
                VialPalette,
                emission: 2.2f,
                displaceAmp: 0.01f);
            bubble.Visible = false;
            AddChild(bubble);

            _acidBubbles.Add(new AcidBubbleSpec
            {
                Mesh = bubble,
                BasePos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.10f * _scale, Mathf.Sin(angle) * dist),
                PhaseOffset = b * 0.11f,
                CycleDuration = 0.36f + 0.12f * VfxKit.Hash(b, 113, 3),
                RiseHeight = (0.42f + 0.28f * VfxKit.Hash(b, 127, 7)) * _scale
            });
        }
    }

    private void SetupParticlesAndLight()
    {
        _necroticBaseCloud = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 1.02f,
            speedMin: 0.45f * _scale,
            speedMax: 1.35f * _scale,
            scaleMin: 0.65f * _scale,
            scaleMax: 1.25f * _scale,
            startColor: new Color(0.28f, 0.06f, 0.38f, 0.85f),
            endColor: new Color(0.14f, 0.04f, 0.22f, 0.0f),
            gravity: new Vector3(0.0f, 0.58f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_necroticBaseCloud);
        _necroticBaseCloud.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _necroticBaseCloud.EmissionSphereRadius = 0.85f * _scale;
        _necroticBaseCloud.Position = Context.TargetPos + new Vector3(0.0f, 0.32f * _scale, 0.0f);
        _necroticBaseCloud.Emitting = false;
        AddChild(_necroticBaseCloud);

        _toxicMistClouds = VfxPrimitives.CreateContinuousParticles(
            count: 44,
            lifetime: 0.92f,
            speedMin: 0.62f * _scale,
            speedMax: 1.75f * _scale,
            scaleMin: 0.45f * _scale,
            scaleMax: 0.90f * _scale,
            startColor: new Color(0.52f, 0.98f, 0.14f, 0.68f),
            endColor: new Color(0.28f, 0.06f, 0.38f, 0.0f),
            gravity: new Vector3(0.0f, 0.88f, 0.0f),
            direction: Vector3.Up,
            spread: 125.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_toxicMistClouds);
        _toxicMistClouds.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _toxicMistClouds.EmissionSphereRadius = 0.95f * _scale;
        _toxicMistClouds.Position = Context.TargetPos + new Vector3(0.0f, 0.38f * _scale, 0.0f);
        _toxicMistClouds.Emitting = false;
        AddChild(_toxicMistClouds);

        _risingBubbles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.85f,
            speedMin: 0.55f * _scale,
            speedMax: 1.55f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: new Color(0.72f, 1.00f, 0.34f, 0.90f),
            endColor: new Color(0.56f, 0.20f, 0.82f, 0.0f),
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            direction: Vector3.Up,
            spread: 68.0f,
            starSprite: false,
            additive: true);
        _risingBubbles.Position = Context.TargetPos + new Vector3(0.0f, 0.12f, 0.0f);
        _risingBubbles.Emitting = false;
        AddChild(_risingBubbles);

        _acidLight = VfxPrimitives.CreateDynamicLight(
            ToxicChartreusePalette.LightColor,
            energy: 1.8f,
            range: 6.8f * _scale);
        _acidLight.Position = _flightStart;
        AddChild(_acidLight);
    }

    private void UpdateVialAndTrail(float t)
    {
        bool airborne = t < ImpactTime;
        float flightU = VfxKit.Clamp01(t / ImpactTime);

        if (_vialRoot is not null)
        {
            _vialRoot.Visible = airborne;
            if (airborne)
            {
                _vialRoot.Position = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
                _vialRoot.Rotation = new Vector3(
                    flightU * 11.5f,
                    flightU * 7.8f,
                    flightU * 9.2f);
            }
        }

        if (_vialTrailRibbon is not null)
        {
            float headU = VfxKit.Clamp01(t / ImpactTime);
            float tailU = VfxKit.Clamp01((t - 0.18f) / ImpactTime);
            float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime - 0.16f, ImpactTime - 0.06f, t);

            if (t >= ImpactTime - 0.06f || trailFade <= 0.01f || headU - tailU <= 0.015f)
            {
                _vialTrailRibbon.Visible = false;
            }
            else
            {
                _vialTrailRibbon.Visible = true;
                for (int i = 0; i < TrailSampleCount; i++)
                {
                    float frac = i / (float)(TrailSampleCount - 1);
                    float sampleU = Mathf.Lerp(tailU, headU, frac);
                    _trailPoints[i] = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, sampleU);
                }

                VfxPrimitives.UpdateRibbon(
                    _vialTrailRibbon,
                    _trailPoints,
                    0.03f * _scale * trailFade,
                    0.18f * _scale * trailFade);
                VfxPrimitives.SetShaderParam(_vialTrailRibbon, "alpha_scale", trailFade);
            }
        }
    }

    private void UpdateAcidPoolAndRing(float t)
    {
        if (_acidPoolMark is not null)
        {
            if (t < ImpactTime)
            {
                _acidPoolMark.Visible = false;
            }
            else
            {
                float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.28f));
                float fade = 1.0f - VfxKit.SmoothStep(1.70f, Duration, t);
                _acidPoolMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_acidPoolMark, "progress", reveal);
                VfxPrimitives.SetShaderParam(_acidPoolMark, "fade", fade);
            }
        }

        if (_shatterRing is not null)
        {
            if (t < ImpactTime)
            {
                _shatterRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.52f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float ringScale = Mathf.Lerp(0.45f, 4.2f, VfxKit.EaseOutCubic(u));
                _shatterRing.Visible = u < 0.99f;
                _shatterRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyShockRingAlpha(_shatterRing, ToxicChartreusePalette.Primary, alpha, 3.1f);
            }
        }
    }

    private void UpdateToxicWispsAndBubbles(float t)
    {
        float preSeepStart = ImpactTime - 0.10f;
        float dissolveU = VfxKit.SmoothStep(1.70f, Duration, t);

        for (int i = 0; i < _toxicWisps.Count; i++)
        {
            ToxicWispSpec wisp = _toxicWisps[i];
            float startT = wisp.Delay <= 0.0f ? preSeepStart : ImpactTime + wisp.Delay;
            float localT = t - startT;
            if (localT <= 0.0f || dissolveU >= 0.99f)
            {
                wisp.Mesh.Visible = false;
                continue;
            }

            float swellU = VfxKit.EaseOutBack(VfxKit.Clamp01(localT / 0.30f));
            float organicPulse = 1.0f + 0.09f * Mathf.Sin(t * 4.2f + wisp.BobPhase);
            float phase3Rise = VfxKit.EaseInOutSine(dissolveU);

            wisp.Mesh.Visible = true;
            wisp.Mesh.Position = wisp.BasePos
                + wisp.DriftOffset * VfxKit.EaseOutCubic(VfxKit.Clamp01(localT / 0.95f))
                + Vector3.Up * (wisp.RiseHeight * phase3Rise + 0.08f * _scale * Mathf.Sin(t * 3.1f + wisp.BobPhase));

            float scaleFactor = wisp.BaseScale * Mathf.Clamp(swellU, 0.10f, 1.22f) * organicPulse * (1.0f + 0.25f * phase3Rise);
            wisp.Mesh.Scale = new Vector3(scaleFactor * 1.15f, scaleFactor * 0.90f, scaleFactor * 1.15f);
            wisp.Mesh.Rotation = new Vector3(0.0f, t * 0.55f + wisp.BobPhase, 0.0f);

            float fadeAlpha = 0.55f * VfxKit.Clamp01(localT / 0.14f) * (1.0f - VfxKit.EaseInCubic(dissolveU));
            VfxPrimitives.SetShaderParam(wisp.Mesh, "alpha_scale", fadeAlpha);
            VfxPrimitives.SetShaderParam(wisp.Mesh, "dissolve", Mathf.Lerp(0.32f, 0.98f, dissolveU));
            VfxPrimitives.SetShaderParam(wisp.Mesh, "emission_strength", 1.4f * (1.0f - 0.55f * dissolveU));
        }

        for (int b = 0; b < _acidBubbles.Count; b++)
        {
            AcidBubbleSpec bubble = _acidBubbles[b];
            float activeT = t - (ImpactTime + bubble.PhaseOffset);
            if (activeT < 0.0f || dissolveU >= 0.92f)
            {
                bubble.Mesh.Visible = false;
                continue;
            }

            float cycleU = (activeT % bubble.CycleDuration) / bubble.CycleDuration;
            float popAlpha = (1.0f - VfxKit.SmoothStep(0.72f, 1.0f, cycleU)) * (1.0f - dissolveU);
            if (popAlpha <= 0.02f)
            {
                bubble.Mesh.Visible = false;
                continue;
            }

            bubble.Mesh.Visible = true;
            bubble.Mesh.Position = bubble.BasePos + Vector3.Up * (bubble.RiseHeight * cycleU);
            bubble.Mesh.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.35f, VfxKit.EaseOutBack(cycleU));
            VfxPrimitives.SetShaderParam(bubble.Mesh, "alpha_scale", popAlpha * 0.90f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        float mistStart = ImpactTime - 0.10f;
        if (_necroticBaseCloud is not null)
        {
            _necroticBaseCloud.Emitting = t >= mistStart && t <= 1.78f;
        }

        if (_toxicMistClouds is not null)
        {
            _toxicMistClouds.Emitting = t >= mistStart && t <= 1.78f;
        }

        if (_risingBubbles is not null)
        {
            _risingBubbles.Emitting = t >= mistStart && t <= 1.78f;
        }

        if (_acidLight is not null)
        {
            if (t < ImpactTime)
            {
                float flightU = VfxKit.Clamp01(t / ImpactTime);
                _acidLight.Position = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
                _acidLight.LightEnergy = 1.6f * VfxKit.Span(t, 0.0f, ImpactTime + 0.05f, 0.08f);
            }
            else
            {
                _acidLight.Position = Context.TargetPos + new Vector3(0.0f, 1.05f * _scale, 0.0f);
                float shatterSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f) * 1.8f;
                float cloudGlow = VfxKit.Span(t, ImpactTime, 1.75f, 0.16f) * 1.3f;
                float fadeOut = 1.0f - VfxKit.SmoothStep(1.70f, Duration, t);
                _acidLight.LightEnergy = Mathf.Min(2.4f, shatterSpike + cloudGlow) * fadeOut;
            }
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
