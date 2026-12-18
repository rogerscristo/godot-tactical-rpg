using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Classic Final Fantasy Flare Star Blue Magic VFX:
/// 8 blazing miniature solar orbs materialize in a wide hovering star-ring above TargetPos,
/// spinning faster and leaving 8 curved golden-crimson orbital trail ribbons as they spiral
/// tightly inward to collide at ImpactTime (1.15s), unleashing a crimson-orange-gold star-burst
/// explosion with nested sculpted plasma domes, 3 tilted solar flare rings, scorching radial
/// ground mark, blazing star sparks, and golden-red embers.
/// </summary>
[VfxSpell("flare_star")]
public partial class FlareStarVfx : VfxBaseEffect
{
    private const int SolarOrbCount = 8;
    private const int TrailSampleCount = 14;
    private const int SolarFlareRingCount = 3;
    private const int MaxScorchTiles = 7;
    private const int StarCoronaSpikeCount = 8;

    private static readonly VfxPalette SolarGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.74f, 1.0f),
        Primary: new Color(1.00f, 0.72f, 0.14f, 1.0f),
        Secondary: new Color(0.86f, 0.34f, 0.05f, 1.0f),
        DarkAccent: new Color(0.24f, 0.06f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.78f, 0.28f, 1.0f));

    private static readonly VfxPalette SolarCrimsonPalette = new(
        Core: new Color(1.00f, 0.88f, 0.62f, 1.0f),
        Primary: new Color(0.96f, 0.30f, 0.08f, 1.0f),
        Secondary: new Color(0.64f, 0.06f, 0.08f, 1.0f),
        DarkAccent: new Color(0.18f, 0.02f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.16f, 1.0f));

    private sealed class SolarOrbSpec
    {
        public required MeshInstance3D OrbMesh { get; init; }
        public required MeshInstance3D TrailRibbon { get; init; }
        public required float BaseAngle { get; init; }
        public required float HeightJitter { get; init; }
        public required float BaseScale { get; init; }
    }

    private sealed class FlareRingSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 TiltDeg { get; init; }
        public required float SpinSpeedDeg { get; init; }
        public required float MaxExpand { get; init; }
        public required VfxPalette Palette { get; init; }
    }

    private readonly List<SolarOrbSpec> _solarOrbs = new();
    private readonly List<FlareRingSpec> _flareRings = new();
    private readonly List<MeshInstance3D> _scorchMarks = new();
    private readonly MeshInstance3D[] _starCoronaSpikes = new MeshInstance3D[StarCoronaSpikeCount];
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSampleCount];

    private float _scale = 1.0f;
    private Vector3 _starRingCenter;
    private Vector3 _collisionCenter;

    private Node3D? _starCoronaRoot;
    private Material? _starCoronaGoldMat;
    private Material? _starCoronaCrimsonMat;
    private MeshInstance3D? _innerPlasmaDome;
    private MeshInstance3D? _outerPlasmaDome;
    private CpuParticles3D? _solarEmbers;
    private OmniLight3D? _solarLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _starRingCenter = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        _collisionCenter = Context.TargetPos + Vector3.Up * (1.45f * _scale);

        SetupSolarOrbs();
        SetupStarCoronaSpikes();
        SetupExplosionDomesAndRings();
        SetupScorchGroundMarks();
        SetupEmbersAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.38f, -2.8f);

        // Primary blazing star-burst sparks
        CpuParticles3D starSparks = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.85f,
            speedMin: 2.8f * _scale,
            speedMax: 7.5f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: SolarGoldPalette.Core,
            endColor: SolarCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f * _scale, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        starSparks.Position = _collisionCenter;
        AddChild(starSparks);

        // Secondary crimson-orange embers
        CpuParticles3D crimsonEmbers = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.95f,
            speedMin: 2.0f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: SolarGoldPalette.Primary,
            endColor: SolarCrimsonPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f * _scale, 0.0f),
            spread: 170.0f,
            starSprite: false,
            additive: true);
        crimsonEmbers.Position = _collisionCenter;
        AddChild(crimsonEmbers);

        // Dark crimson heat-smoke rim for 3-value contrast
        CpuParticles3D heatSmoke = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 0.90f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.26f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(0.26f, 0.05f, 0.04f, 0.72f),
            endColor: new Color(0.10f, 0.02f, 0.02f, 0.0f),
            gravity: new Vector3(0.0f, 1.15f * _scale, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(heatSmoke);
        heatSmoke.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(heatSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSolarOrbs(t);
        UpdateStarCoronaSpikes(t);
        UpdatePlasmaDomes(t);
        UpdateFlareRings(t);
        UpdateScorchMarks(t);
        UpdateEmbersAndLight(t);
    }

    private void SetupSolarOrbs()
    {
        for (int i = 0; i < SolarOrbCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? SolarGoldPalette : SolarCrimsonPalette;
            MeshInstance3D orb = VfxPrimitives.CreateEnergySphere(
                0.22f * _scale,
                pal,
                emission: 1.95f,
                displaceAmp: 0.025f * _scale);
            VfxPrimitives.SetShaderParam(orb, "noise_scale", 4.5f);
            VfxPrimitives.SetShaderParam(orb, "fresnel_power", 1.8f);
            VfxPrimitives.SetShaderParam(orb, "time_offset", i * 0.65f);
            VfxPrimitives.SetShaderParam(orb, "alpha_scale", 0.0f);
            orb.Visible = false;
            AddChild(orb);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                i % 2 == 0 ? SolarCrimsonPalette : SolarGoldPalette,
                emission: 1.80f,
                jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.25f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 4.8f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _solarOrbs.Add(new SolarOrbSpec
            {
                OrbMesh = orb,
                TrailRibbon = ribbon,
                BaseAngle = (i / (float)SolarOrbCount) * Mathf.Tau,
                HeightJitter = ((i % 2 == 0) ? 0.14f : -0.14f) * _scale,
                BaseScale = 0.92f + 0.18f * VfxKit.Hash(i, 13, 7)
            });
        }
    }

    private void SetupStarCoronaSpikes()
    {
        _starCoronaRoot = new Node3D
        {
            Position = _collisionCenter,
            Visible = false
        };
        AddChild(_starCoronaRoot);

        ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.16f * _scale, 2.30f * _scale, sides: 4);
        _starCoronaGoldMat = VfxPrimitives.CreateCrystalMaterial(SolarGoldPalette, alpha: 0.94f, emission: 1.45f);
        _starCoronaCrimsonMat = VfxPrimitives.CreateCrystalMaterial(SolarCrimsonPalette, alpha: 0.92f, emission: 1.35f);

        for (int i = 0; i < StarCoronaSpikeCount; i++)
        {
            float angle = (i / (float)StarCoronaSpikeCount) * Mathf.Tau;
            float pitchRad = Mathf.DegToRad((i % 2 == 0) ? 10.0f : 22.0f);
            Vector3 radialDir = new Vector3(
                Mathf.Cos(angle) * Mathf.Cos(pitchRad),
                Mathf.Sin(pitchRad),
                Mathf.Sin(angle) * Mathf.Cos(pitchRad)).Normalized();

            Vector3 refVec = Mathf.Abs(radialDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Forward : Vector3.Up;
            Vector3 xAxis = radialDir.Cross(refVec).Normalized();
            Vector3 zAxis = xAxis.Cross(radialDir).Normalized();

            MeshInstance3D spike = new()
            {
                Mesh = spikeMesh,
                MaterialOverride = i % 2 == 0 ? _starCoronaGoldMat : _starCoronaCrimsonMat,
                Basis = new Basis(xAxis, radialDir, zAxis),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _starCoronaRoot.AddChild(spike);
            _starCoronaSpikes[i] = spike;
        }
    }

    private void SetupExplosionDomesAndRings()
    {
        // Inner sculpted golden-orange plasma core
        _innerPlasmaDome = VfxPrimitives.CreateEnergySphere(
            0.76f * _scale,
            SolarGoldPalette,
            emission: 1.45f,
            displaceAmp: 0.08f * _scale);
        _innerPlasmaDome.Position = _collisionCenter;
        VfxPrimitives.SetShaderParam(_innerPlasmaDome, "noise_scale", 3.8f);
        VfxPrimitives.SetShaderParam(_innerPlasmaDome, "scroll_speed", new Vector2(0.6f, -1.5f));
        VfxPrimitives.SetShaderParam(_innerPlasmaDome, "fresnel_power", 1.85f);
        VfxPrimitives.SetShaderParam(_innerPlasmaDome, "hollow_center", 0.78f);
        VfxPrimitives.SetShaderParam(_innerPlasmaDome, "alpha_scale", 0.0f);
        _innerPlasmaDome.Visible = false;
        AddChild(_innerPlasmaDome);

        // Outer sculpted crimson-orange plasma dome
        _outerPlasmaDome = VfxPrimitives.CreateEnergySphere(
            1.18f * _scale,
            SolarCrimsonPalette,
            emission: 1.25f,
            displaceAmp: 0.11f * _scale);
        _outerPlasmaDome.Position = _collisionCenter;
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "noise_scale", 3.2f);
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "scroll_speed", new Vector2(-0.5f, -1.2f));
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "fresnel_power", 2.15f);
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "hollow_center", 0.78f);
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "time_offset", 1.4f);
        VfxPrimitives.SetShaderParam(_outerPlasmaDome, "alpha_scale", 0.0f);
        _outerPlasmaDome.Visible = false;
        AddChild(_outerPlasmaDome);

        // 3 tilted solar flare rings
        Vector3[] tilts =
        {
            new(18.0f, 0.0f, -24.0f),
            new(-46.0f, 0.0f, 34.0f),
            new(54.0f, 0.0f, 58.0f)
        };
        float[] spinSpeeds = { 165.0f, -195.0f, 225.0f };
        float[] maxExpands = { 2.85f, 2.55f, 2.25f };

        for (int r = 0; r < SolarFlareRingCount; r++)
        {
            VfxPalette pal = r == 1 ? SolarGoldPalette : SolarCrimsonPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.55f * _scale,
                0.90f * _scale,
                pal,
                emission: 1.95f);
            ring.Position = _collisionCenter;
            ring.Visible = false;
            AddChild(ring);

            _flareRings.Add(new FlareRingSpec
            {
                Mesh = ring,
                TiltDeg = tilts[r],
                SpinSpeedDeg = spinSpeeds[r],
                MaxExpand = maxExpands[r],
                Palette = pal
            });
        }
    }

    private void SetupScorchGroundMarks()
    {
        List<Vector3> scorchPositions = new() { Context.TargetPos };
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && scorchPositions.Count < MaxScorchTiles; i++)
        {
            Vector3 candidate = impactPoints[i];
            bool duplicate = false;
            for (int j = 0; j < scorchPositions.Count; j++)
            {
                if (scorchPositions[j].DistanceSquaredTo(candidate) < 0.04f)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                scorchPositions.Add(candidate);
            }
        }

        for (int i = 0; i < scorchPositions.Count; i++)
        {
            float radius = (i == 0 ? 2.15f : 1.15f) * _scale;
            VfxPalette pal = i == 0 ? SolarCrimsonPalette : SolarGoldPalette;
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                radius,
                pal,
                patternType: 2,
                emission: i == 0 ? 1.80f : 1.50f);
            mark.Position = scorchPositions[i] + new Vector3(0.0f, 0.048f, 0.0f);
            VfxPrimitives.SetShaderParam(mark, "fade", 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _scorchMarks.Add(mark);
        }
    }

    private void SetupEmbersAndLight()
    {
        _solarEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.95f,
            speedMin: 0.85f * _scale,
            speedMax: 2.35f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: SolarGoldPalette.Core,
            endColor: SolarCrimsonPalette.Secondary,
            gravity: new Vector3(0.0f, 1.85f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _solarEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _solarEmbers.EmissionSphereRadius = 1.65f * _scale;
        _solarEmbers.Position = Context.TargetPos + new Vector3(0.0f, 0.55f * _scale, 0.0f);
        _solarEmbers.Emitting = false;
        AddChild(_solarEmbers);

        _solarLight = VfxPrimitives.CreateDynamicLight(
            SolarGoldPalette.LightColor,
            energy: 0.0f,
            range: 9.2f * _scale);
        _solarLight.Position = _collisionCenter + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(_solarLight);
    }

    private Vector3 EvaluateOrbPosition(SolarOrbSpec spec, float time)
    {
        if (time <= ImpactTime)
        {
            float clampedT = Mathf.Clamp(time, 0.0f, ImpactTime);
            float norm = clampedT / ImpactTime;

            // Wide hovering star-ring (radius = 2.8f) through Phase 1, spiraling tightly inward to collide at 1.15s
            float spiralU = VfxKit.SmoothStep(0.32f, 1.0f, norm);
            float radius = Mathf.Lerp(2.8f, 0.0f, VfxKit.EaseInCubic(spiralU)) * _scale;

            // Spin accelerates quadratically as orbs draw inward
            float spinAngle = spec.BaseAngle + (clampedT * 1.85f) + (norm * norm * 5.8f);
            Vector3 center = _starRingCenter.Lerp(_collisionCenter, VfxKit.EaseInCubic(spiralU));
            float verticalWave = spec.HeightJitter * (1.0f - spiralU) * Mathf.Cos(clampedT * 4.5f + spec.BaseAngle);

            return center + new Vector3(
                Mathf.Cos(spinAngle) * radius,
                verticalWave,
                Mathf.Sin(spinAngle) * radius);
        }

        // Post-impact radial starburst outward from _collisionCenter
        const float burstDur = 0.65f;
        float bu = VfxKit.Clamp01((time - ImpactTime) / burstDur);
        float impactAngle = spec.BaseAngle + (ImpactTime * 1.85f) + 5.8f;
        float burstRadius = Mathf.Lerp(0.0f, 3.10f, VfxKit.EaseOutCubic(bu)) * _scale;
        float burstAngle = impactAngle + bu * 0.35f;
        float arcY = spec.HeightJitter * 1.6f * bu + Mathf.Sin(bu * Mathf.Pi) * 0.32f * _scale;

        return _collisionCenter + new Vector3(
            Mathf.Cos(burstAngle) * burstRadius,
            arcY,
            Mathf.Sin(burstAngle) * burstRadius);
    }

    private void UpdateSolarOrbs(float t)
    {
        const float burstDur = 0.65f;
        float orbEnd = ImpactTime + burstDur;
        float orbSpan = VfxKit.Span(t, 0.0f, orbEnd, 0.14f);
        float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.18f, ImpactTime + 0.62f, t);

        for (int i = 0; i < _solarOrbs.Count; i++)
        {
            SolarOrbSpec spec = _solarOrbs[i];

            if (t <= orbEnd && orbSpan > 0.01f)
            {
                float appearU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.03f) / 0.26f));
                float burstFade = t > ImpactTime ? 1.0f - VfxKit.SmoothStep(ImpactTime + 0.22f, orbEnd, t) : 1.0f;
                float scaleMod = t <= ImpactTime
                    ? 1.0f - 0.25f * VfxKit.SmoothStep(ImpactTime - 0.10f, ImpactTime, t)
                    : Mathf.Lerp(0.95f, 0.38f, VfxKit.Clamp01((t - ImpactTime) / burstDur));

                spec.OrbMesh.Visible = appearU > 0.01f && burstFade > 0.01f;
                spec.OrbMesh.Position = EvaluateOrbPosition(spec, t);
                spec.OrbMesh.Scale = Vector3.One * (spec.BaseScale * Mathf.Max(0.05f, appearU) * scaleMod);
                VfxPrimitives.SetShaderParam(spec.OrbMesh, "alpha_scale", 0.90f * orbSpan * burstFade);
                VfxPrimitives.SetShaderParam(spec.OrbMesh, "emission_strength", 1.75f * orbSpan * burstFade);
            }
            else
            {
                spec.OrbMesh.Visible = false;
            }

            if (t >= 0.05f && trailFade > 0.01f)
            {
                const float trailDuration = 0.34f;
                float headT = Mathf.Min(t, ImpactTime + 0.60f);
                float tailT = Mathf.Max(0.0f, t - trailDuration);

                if (headT - tailT > 0.015f)
                {
                    for (int s = 0; s < TrailSampleCount; s++)
                    {
                        float frac = s / (float)(TrailSampleCount - 1);
                        float sampleTime = Mathf.Lerp(tailT, headT, frac);
                        _trailBuffer[s] = EvaluateOrbPosition(spec, sampleTime);
                    }

                    spec.TrailRibbon.Visible = true;
                    float wStart = 0.04f * _scale * trailFade;
                    float wEnd = 0.22f * _scale * trailFade;
                    VfxPrimitives.UpdateRibbon(spec.TrailRibbon, _trailBuffer, wStart, wEnd);
                    VfxPrimitives.SetShaderParam(spec.TrailRibbon, "alpha_scale", 0.85f * trailFade);
                    VfxPrimitives.SetShaderParam(spec.TrailRibbon, "emission_strength", 1.65f * trailFade);
                }
                else
                {
                    spec.TrailRibbon.Visible = false;
                }
            }
            else
            {
                spec.TrailRibbon.Visible = false;
            }
        }
    }

    private void UpdateStarCoronaSpikes(float t)
    {
        if (_starCoronaRoot is null)
        {
            return;
        }

        float age = t - ImpactTime;
        const float coronaDur = 0.55f;
        if (age < 0.0f || age >= coronaDur)
        {
            _starCoronaRoot.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / coronaDur);
        float shootOut = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.25f));
        float dissolve = VfxKit.SmoothStep(0.45f, 1.0f, u);
        float fade = 1.0f - dissolve;

        _starCoronaRoot.Visible = fade > 0.01f;
        _starCoronaRoot.Rotation = new Vector3(0.0f, age * 0.42f, 0.0f);

        for (int i = 0; i < StarCoronaSpikeCount; i++)
        {
            float lengthMul = (i % 2 == 0) ? 1.0f : 0.78f;
            float radialThick = 1.0f - 0.35f * u;
            _starCoronaSpikes[i].Scale = new Vector3(radialThick, Mathf.Lerp(0.12f, lengthMul, shootOut), radialThick);
        }

        if (_starCoronaGoldMat is ShaderMaterial goldSm)
        {
            goldSm.SetShaderParameter("alpha_val", 0.94f * fade);
            goldSm.SetShaderParameter("dissolve", dissolve);
            goldSm.SetShaderParameter("emission_strength", 1.45f * fade);
        }

        if (_starCoronaCrimsonMat is ShaderMaterial crimSm)
        {
            crimSm.SetShaderParameter("alpha_val", 0.92f * fade);
            crimSm.SetShaderParameter("dissolve", dissolve);
            crimSm.SetShaderParameter("emission_strength", 1.35f * fade);
        }
    }

    private void UpdatePlasmaDomes(float t)
    {
        float age = t - ImpactTime;
        if (age < -0.10f || t >= Duration)
        {
            if (_innerPlasmaDome is not null) _innerPlasmaDome.Visible = false;
            if (_outerPlasmaDome is not null) _outerPlasmaDome.Visible = false;
            return;
        }

        // Pre-collision core flash builds tightly at 1.05s..1.15s, then detonates cleanly
        float preCharge = VfxKit.SmoothStep(ImpactTime - 0.12f, ImpactTime, t);
        float expandU = age > 0.0f
            ? VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.36f))
            : 0.0f;
        float dissolve = VfxKit.SmoothStep(1.68f, 2.38f, t);
        float alphaEnvelope = age <= 0.0f
            ? preCharge * 0.45f
            : 1.0f - VfxKit.SmoothStep(1.78f, 2.42f, t);

        if (_innerPlasmaDome is not null)
        {
            _innerPlasmaDome.Visible = alphaEnvelope > 0.01f && dissolve < 0.995f;
            float innerScale = age <= 0.0f
                ? Mathf.Lerp(0.10f, 0.28f, preCharge)
                : Mathf.Lerp(0.28f, 1.00f, expandU) * (1.0f + 0.08f * dissolve);
            _innerPlasmaDome.Scale = Vector3.One * innerScale;
            _innerPlasmaDome.Rotation = new Vector3(0.0f, t * 1.4f, 0.0f);

            VfxPrimitives.SetShaderParam(_innerPlasmaDome, "alpha_scale", 0.36f * alphaEnvelope);
            VfxPrimitives.SetShaderParam(_innerPlasmaDome, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_innerPlasmaDome, "emission_strength", 1.45f * alphaEnvelope);
        }

        if (_outerPlasmaDome is not null)
        {
            _outerPlasmaDome.Visible = age > 0.0f && alphaEnvelope > 0.01f && dissolve < 0.995f;
            float outerScale = Mathf.Lerp(0.32f, 1.00f, expandU) * (1.0f + 0.10f * dissolve);
            _outerPlasmaDome.Scale = Vector3.One * outerScale;
            _outerPlasmaDome.Rotation = new Vector3(0.0f, -t * 1.05f, 0.0f);

            VfxPrimitives.SetShaderParam(_outerPlasmaDome, "alpha_scale", 0.42f * alphaEnvelope);
            VfxPrimitives.SetShaderParam(_outerPlasmaDome, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_outerPlasmaDome, "emission_strength", 1.25f * alphaEnvelope);
        }
    }

    private void UpdateFlareRings(float t)
    {
        float age = t - ImpactTime;
        const float ringDuration = 1.32f;

        for (int i = 0; i < _flareRings.Count; i++)
        {
            FlareRingSpec spec = _flareRings[i];
            float localAge = age - i * 0.06f;
            if (localAge <= 0.0f || localAge >= ringDuration)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(localAge / ringDuration);
            float expand = Mathf.Lerp(1.35f, spec.MaxExpand, VfxKit.EaseOutCubic(u));
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, 0.14f) * (1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u));

            spec.Mesh.Visible = alpha > 0.01f;
            spec.Mesh.Scale = new Vector3(expand, 1.0f, expand);
            spec.Mesh.RotationDegrees = new Vector3(
                spec.TiltDeg.X,
                t * spec.SpinSpeedDeg,
                spec.TiltDeg.Z);

            if (spec.Mesh.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(spec.Palette.Primary.R, spec.Palette.Primary.G, spec.Palette.Primary.B, alpha);
                mat.EmissionEnergyMultiplier = 1.95f * alpha;
            }
        }
    }

    private void UpdateScorchMarks(float t)
    {
        float openU = VfxKit.SmoothStep(ImpactTime - 0.04f, ImpactTime + 0.25f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.85f, 2.50f, t);
        float emberPulse = 0.90f + 0.10f * Mathf.Sin(t * 9.0f);

        for (int i = 0; i < _scorchMarks.Count; i++)
        {
            MeshInstance3D mark = _scorchMarks[i];
            float visibility = openU * fadeOut;
            mark.Visible = visibility > 0.01f;
            if (!mark.Visible)
            {
                continue;
            }

            mark.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.05f, openU);
            VfxPrimitives.SetShaderParam(mark, "progress", openU);
            VfxPrimitives.SetShaderParam(mark, "fade", fadeOut * emberPulse);
            VfxPrimitives.SetShaderParam(mark, "emission_strength", (i == 0 ? 1.80f : 1.50f) * fadeOut * emberPulse);
        }
    }

    private void UpdateEmbersAndLight(float t)
    {
        if (_solarEmbers is not null)
        {
            _solarEmbers.Emitting = t >= ImpactTime && t <= 2.15f;
        }

        if (_solarLight is not null)
        {
            float chargeGlow = 0.90f * VfxKit.Span(t, 0.08f, ImpactTime, 0.25f);
            float burstGlow = 1.5f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f);
            float afterGlow = 0.70f * VfxKit.Span(t, ImpactTime, 2.40f, 0.35f);
            _solarLight.LightColor = SolarGoldPalette.LightColor.Lerp(
                SolarCrimsonPalette.LightColor,
                0.35f + 0.25f * Mathf.Sin(t * 6.5f));
            _solarLight.LightEnergy = Mathf.Min(1.5f, chargeGlow + burstGlow + afterGlow);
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
