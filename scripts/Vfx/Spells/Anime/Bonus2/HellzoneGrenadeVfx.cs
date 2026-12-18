using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Piccolo's Hellzone Grenade VFX:
/// 16 blazing golden-amber ki orbs fire rapidly from the caster in scattered curving trajectories and
/// hover motionless in a dramatic 360-degree spherical cage surrounding the target, flare bright
/// gold-white with targeting glint ribbons during a tense pause beat, then rocket simultaneously
/// straight into the target, detonating in an overlapping golden-orange fireworks dome, triple
/// shock rings, scorch crater, and showering golden star-sparks.
/// </summary>
[VfxSpell("hellzone_grenade")]
public partial class HellzoneGrenadeVfx : VfxBaseEffect
{
    private const int OrbCount = 16;
    private const int TrailSamples = 10;
    private const int GlintSamples = 6;
    private const int ShockRingCount = 3;
    private const int MaxTileMarks = 12;

    private const float Phase1End = 0.90f;
    private const float Phase2End = 1.16f;
    private const float ConvergeHitTime = 1.28f;

    private static readonly VfxPalette HellzoneGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.72f, 1.0f),
        Primary: new Color(1.00f, 0.70f, 0.10f, 1.0f),
        Secondary: new Color(0.94f, 0.34f, 0.04f, 1.0f),
        DarkAccent: new Color(0.24f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.76f, 0.24f, 1.0f));

    private static readonly VfxPalette FlareGoldWhitePalette = new(
        Core: new Color(1.00f, 0.99f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.28f, 1.0f),
        Secondary: new Color(0.98f, 0.48f, 0.08f, 1.0f),
        DarkAccent: new Color(0.26f, 0.10f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.46f, 1.0f));

    private sealed class KiOrbSlot
    {
        public required MeshInstance3D OrbMesh { get; init; }
        public required MeshInstance3D TrailRibbon { get; init; }
        public required MeshInstance3D GlintRibbon { get; init; }
        public required Vector3 CtrlA { get; init; }
        public required Vector3 CtrlB { get; init; }
        public required Vector3 CagePos { get; init; }
        public required float LaunchTime { get; init; }
        public required float ArriveTime { get; init; }
        public required float RushStartTime { get; init; }
        public required float ConvergeTime { get; init; }
    }

    private sealed class ShockRingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Mat { get; init; }
        public required Color Color { get; init; }
        public required float StartTime { get; init; }
        public required float Duration { get; init; }
        public required float MaxScale { get; init; }
    }

    private readonly List<KiOrbSlot> _orbs = new();
    private readonly List<ShockRingSlot> _shockRings = new();
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];
    private readonly Vector3[] _glintBuffer = new Vector3[GlintSamples];

    private float _scale;
    private Vector3 _casterHandPos;
    private Vector3 _cageCenter;
    private Vector3 _convergePoint;
    private float _cageRadius;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _blastCoreSphere;
    private MeshInstance3D? _blastOuterShell;
    private MeshInstance3D? _mainCraterMark;
    private CpuParticles3D? _cageAmbientSparks;
    private OmniLight3D? _cageLight;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.24f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterHandPos = Context.CasterPos + Vector3.Up * (1.15f * _scale);
        _cageCenter = Context.TargetPos + Vector3.Up * (1.15f * _scale);
        _convergePoint = Context.TargetPos + Vector3.Up * (0.90f * _scale);
        _cageRadius = 2.40f * _scale;

        SetupCasterAndOrbs();
        SetupDetonationAndCrater();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Showering golden fireworks star-sparks from the 16-orb convergence
        CpuParticles3D starFireworks = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 1.05f,
            speedMin: 3.4f * _scale,
            speedMax: 10.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: FlareGoldWhitePalette.Core,
            endColor: HellzoneGoldPalette.Secondary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        starFireworks.Position = _convergePoint;
        AddChild(starFireworks);

        // Overlapping golden-orange ember plume
        CpuParticles3D emberCloud = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.88f,
            speedMin: 2.0f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.40f * _scale,
            startColor: HellzoneGoldPalette.Primary,
            endColor: HellzoneGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: true);
        emberCloud.Position = Context.TargetPos + Vector3.Up * (0.40f * _scale);
        AddChild(emberCloud);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, MaxTileMarks);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.06f && cap > 1)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 12,
                lifetime: 0.68f,
                speedMin: 1.8f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: FlareGoldWhitePalette.Core,
                endColor: HellzoneGoldPalette.Primary,
                gravity: new Vector3(0.0f, -2.4f, 0.0f),
                spread: 125.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.28f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateKiOrbs(t);
        UpdateDetonation(t);
        UpdateCraterMarks(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupCasterAndOrbs()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.90f * _scale,
            HellzoneGoldPalette,
            starPoints: 6,
            spinSpeed: 2.0f,
            emission: 1.65f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        Vector3 aimDir = (_cageCenter - _casterHandPos);
        Vector3 horizAim = aimDir.LengthSquared() > 1e-4f ? aimDir.Normalized() : Vector3.Forward;
        Vector3 perp = VfxKit.HorizontalPerpendicular(horizAim);

        _orbs.Clear();
        const float goldenAngle = 2.39996323f;

        for (int i = 0; i < OrbCount; i++)
        {
            // Fibonacci 360-degree spherical cage around _cageCenter, lifted slightly so bottom orbs clear the floor
            float yUnit = 1.0f - 2.0f * ((i + 0.5f) / OrbCount);
            float rSlice = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - yUnit * yUnit));
            float theta = i * goldenAngle;

            Vector3 sphereDir = new(
                Mathf.Cos(theta) * rSlice,
                yUnit * 0.78f + 0.14f,
                Mathf.Sin(theta) * rSlice);
            sphereDir = sphereDir.Normalized();

            Vector3 cagePos = _cageCenter + sphereDir * _cageRadius;
            float minY = Context.TargetPos.Y + 0.42f * _scale;
            if (cagePos.Y < minY)
            {
                cagePos.Y = minY;
            }

            // Scattered curving trajectory control points out from Piccolo's hand
            float spreadSide = (VfxKit.Hash(i, 19, 7) - 0.5f) * 4.4f * _scale;
            float spreadUp = (0.75f + VfxKit.Hash(i, 31, 13) * 2.15f) * _scale;
            Vector3 ctrlA = _casterHandPos.Lerp(cagePos, 0.30f)
                + perp * spreadSide
                + Vector3.Up * spreadUp;
            Vector3 ctrlB = _casterHandPos.Lerp(cagePos, 0.72f)
                + (cagePos - _cageCenter).Normalized() * (1.25f * _scale)
                + perp * (spreadSide * 0.45f);

            float launchTime = i * 0.032f;
            float arriveTime = Mathf.Min(Phase1End - 0.02f, launchTime + 0.34f + 0.06f * VfxKit.Hash(i, 47, 5));
            float orbConvergeTime = 1.28f + (i % 6) * 0.055f;
            float rushStartTime = Mathf.Max(Phase2End, orbConvergeTime - 0.22f);

            MeshInstance3D orbMesh = VfxPrimitives.CreateEnergySphere(
                0.19f * _scale,
                HellzoneGoldPalette,
                emission: 1.65f,
                displaceAmp: 0.025f * _scale);
            orbMesh.Position = _casterHandPos;
            orbMesh.Visible = false;
            AddChild(orbMesh);

            MeshInstance3D trailRibbon = VfxPrimitives.CreateDynamicRibbon(
                HellzoneGoldPalette,
                emission: 1.60f,
                jitterAmp: 0.022f);
            VfxPrimitives.SetShaderParam(trailRibbon, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(trailRibbon, "fade_ends", 0.10f);
            trailRibbon.Visible = false;
            AddChild(trailRibbon);

            MeshInstance3D glintRibbon = VfxPrimitives.CreateDynamicRibbon(
                FlareGoldWhitePalette,
                emission: 1.65f,
                jitterAmp: 0.01f);
            VfxPrimitives.SetShaderParam(glintRibbon, "core_width", 0.40f);
            VfxPrimitives.SetShaderParam(glintRibbon, "fade_ends", 0.12f);
            glintRibbon.Visible = false;
            AddChild(glintRibbon);

            _orbs.Add(new KiOrbSlot
            {
                OrbMesh = orbMesh,
                TrailRibbon = trailRibbon,
                GlintRibbon = glintRibbon,
                CtrlA = ctrlA,
                CtrlB = ctrlB,
                CagePos = cagePos,
                LaunchTime = launchTime,
                ArriveTime = arriveTime,
                RushStartTime = rushStartTime,
                ConvergeTime = orbConvergeTime
            });
        }
    }

    private void SetupDetonationAndCrater()
    {
        _blastCoreSphere = VfxPrimitives.CreateEnergySphere(
            1.0f * _scale,
            FlareGoldWhitePalette,
            emission: 1.30f,
            displaceAmp: 0.09f * _scale);
        VfxPrimitives.SetShaderParam(_blastCoreSphere, "alpha_scale", 0.48f);
        _blastCoreSphere.Position = _convergePoint;
        _blastCoreSphere.Visible = false;
        AddChild(_blastCoreSphere);

        _blastOuterShell = VfxPrimitives.CreateEnergySphere(
            1.28f * _scale,
            HellzoneGoldPalette,
            emission: 1.50f,
            displaceAmp: 0.13f * _scale);
        VfxPrimitives.SetShaderParam(_blastOuterShell, "hollow_center", 0.78f);
        VfxPrimitives.SetShaderParam(_blastOuterShell, "alpha_scale", 0.62f);
        _blastOuterShell.Position = _convergePoint;
        _blastOuterShell.Visible = false;
        AddChild(_blastOuterShell);

        // Triple shockwave rings
        _shockRings.Clear();
        VfxPalette[] palettes = { FlareGoldWhitePalette, HellzoneGoldPalette, HellzoneGoldPalette };
        float[] maxScales = { 3.6f, 4.8f, 5.8f };
        for (int i = 0; i < ShockRingCount; i++)
        {
            VfxPalette pal = palettes[i];
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.56f * _scale,
                0.98f * _scale,
                pal,
                emission: 1.75f);
            ring.Position = Context.TargetPos + Vector3.Up * ((0.10f + i * 0.28f) * _scale);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(pal.Primary, 1.75f, additive: true, unshaded: true);
            ring.MaterialOverride = mat;

            _shockRings.Add(new ShockRingSlot
            {
                Ring = ring,
                Mat = mat,
                Color = pal.Primary,
                StartTime = ConvergeHitTime + i * 0.11f,
                Duration = 0.68f + i * 0.12f,
                MaxScale = maxScales[i]
            });
        }

        // Single magma crater (patternType = 2) at TargetPos
        _mainCraterMark = VfxPrimitives.CreateGroundMark(
            1.85f * _scale,
            HellzoneGoldPalette,
            patternType: 2,
            emission: 1.80f);
        _mainCraterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _mainCraterMark.Visible = false;
        AddChild(_mainCraterMark);
    }

    private void SetupParticlesAndLights()
    {
        _cageAmbientSparks = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.45f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: FlareGoldWhitePalette.Core,
            endColor: HellzoneGoldPalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _cageAmbientSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _cageAmbientSparks.EmissionSphereRadius = _cageRadius;
        _cageAmbientSparks.Position = _cageCenter;
        _cageAmbientSparks.Emitting = false;
        AddChild(_cageAmbientSparks);

        _cageLight = VfxPrimitives.CreateDynamicLight(HellzoneGoldPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _cageLight.Position = _cageCenter;
        AddChild(_cageLight);

        _detonationLight = VfxPrimitives.CreateDynamicLight(FlareGoldWhitePalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _detonationLight.Position = _convergePoint;
        AddChild(_detonationLight);
    }

    private Vector3 EvaluateOrbPosition(KiOrbSlot orb, float t)
    {
        if (t <= orb.LaunchTime)
        {
            return _casterHandPos;
        }

        if (t < orb.ArriveTime)
        {
            float flyU = VfxKit.EaseOutCubic((t - orb.LaunchTime) / Mathf.Max(0.05f, orb.ArriveTime - orb.LaunchTime));
            return VfxKit.BezierCubic(_casterHandPos, orb.CtrlA, orb.CtrlB, orb.CagePos, flyU);
        }

        if (t <= orb.RushStartTime)
        {
            // Hovering motionless in the spherical cage
            return orb.CagePos;
        }

        float rushU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - orb.RushStartTime) / Mathf.Max(0.05f, orb.ConvergeTime - orb.RushStartTime)));
        return orb.CagePos.Lerp(_convergePoint, rushU);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.16f));
        float fade = 1.0f - VfxKit.SmoothStep(0.60f, 1.05f, t);
        float prog = enter * fade;

        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * enter;
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
    }

    private void UpdateKiOrbs(float t)
    {
        for (int i = 0; i < _orbs.Count; i++)
        {
            KiOrbSlot orb = _orbs[i];
            float pauseFlare = VfxKit.Span(t, Phase1End, orb.ConvergeTime, 0.10f);
            float convergeFade = 1.0f - VfxKit.SmoothStep(orb.ConvergeTime, orb.ConvergeTime + 0.05f, t);

            if (t < orb.LaunchTime || convergeFade <= 0.01f)
            {
                orb.OrbMesh.Visible = false;
                orb.TrailRibbon.Visible = false;
                orb.GlintRibbon.Visible = false;
                continue;
            }

            Vector3 pos = EvaluateOrbPosition(orb, t);
            float scalePulse = 1.0f + 0.48f * pauseFlare + 0.08f * Mathf.Sin(t * 24.0f + i);
            float emission = (1.65f + 0.45f * pauseFlare) * convergeFade;

            orb.OrbMesh.Visible = true;
            orb.OrbMesh.Position = pos;
            orb.OrbMesh.Scale = Vector3.One * (scalePulse * convergeFade);
            orb.OrbMesh.Rotation = new Vector3(t * 2.5f + i, t * 3.8f, 0.0f);
            VfxPrimitives.SetShaderParam(orb.OrbMesh, "emission_strength", emission);
            VfxPrimitives.SetShaderParam(orb.OrbMesh, "alpha_scale", convergeFade);

            // Curving flight trail during Phase 1 launch and staggered converging rush
            bool showFlightTrail = t < orb.ArriveTime + 0.12f || t > orb.RushStartTime;
            if (showFlightTrail)
            {
                orb.TrailRibbon.Visible = true;
                float trailWindow = t > orb.RushStartTime ? 0.12f : 0.16f;
                for (int s = 0; s < TrailSamples; s++)
                {
                    float u = s / (float)(TrailSamples - 1);
                    float sampleT = Mathf.Max(orb.LaunchTime, t - (1.0f - u) * trailWindow);
                    _trailBuffer[s] = EvaluateOrbPosition(orb, sampleT);
                }

                float trailFade = t >= orb.ArriveTime && t <= orb.RushStartTime
                    ? 1.0f - VfxKit.SmoothStep(orb.ArriveTime, orb.ArriveTime + 0.12f, t)
                    : convergeFade;

                VfxPrimitives.UpdateRibbon(orb.TrailRibbon, _trailBuffer, 0.02f * _scale, 0.13f * _scale);
                VfxPrimitives.SetShaderParam(orb.TrailRibbon, "alpha_scale", 0.86f * trailFade);
            }
            else
            {
                orb.TrailRibbon.Visible = false;
            }

            // Thick golden targeting glint ribbons during Phase 2 cage & staggered convergence
            if (pauseFlare > 0.01f && t >= Phase1End && t <= orb.ConvergeTime + 0.04f)
            {
                orb.GlintRibbon.Visible = true;
                float beamExtend = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - Phase1End) / 0.16f));
                Vector3 beamEnd = pos.Lerp(_convergePoint, 0.88f * beamExtend);
                for (int s = 0; s < GlintSamples; s++)
                {
                    float u = s / (float)(GlintSamples - 1);
                    _glintBuffer[s] = pos.Lerp(beamEnd, u);
                }

                float glintAlpha = pauseFlare * convergeFade;
                VfxPrimitives.UpdateRibbon(orb.GlintRibbon, _glintBuffer, 0.09f * _scale, 0.03f * _scale);
                VfxPrimitives.SetShaderParam(orb.GlintRibbon, "alpha_scale", 0.85f * glintAlpha);
            }
            else
            {
                orb.GlintRibbon.Visible = false;
            }
        }
    }

    private void UpdateDetonation(float t)
    {
        float age = t - ConvergeHitTime;
        if (age <= 0.0f)
        {
            if (_blastCoreSphere is not null) _blastCoreSphere.Visible = false;
            if (_blastOuterShell is not null) _blastOuterShell.Visible = false;
            for (int i = 0; i < _shockRings.Count; i++)
            {
                _shockRings[i].Ring.Visible = false;
            }
            return;
        }

        if (_blastCoreSphere is not null)
        {
            float coreDur = 0.72f;
            float u = VfxKit.Clamp01(age / coreDur);
            float radiusScale = Mathf.Lerp(0.30f, 0.95f, VfxKit.EaseOutCubic(u));
            float fade = 1.0f - VfxKit.SmoothStep(0.28f, 1.0f, u);

            _blastCoreSphere.Visible = fade > 0.01f;
            _blastCoreSphere.Scale = Vector3.One * radiusScale;
            _blastCoreSphere.Rotation = new Vector3(t * 1.4f, t * 2.1f, 0.0f);
            VfxPrimitives.SetShaderParam(_blastCoreSphere, "emission_strength", 1.30f * fade);
            VfxPrimitives.SetShaderParam(_blastCoreSphere, "alpha_scale", 0.48f * fade);
            VfxPrimitives.SetShaderParam(_blastCoreSphere, "dissolve", VfxKit.SmoothStep(0.30f, 1.0f, u));
        }

        if (_blastOuterShell is not null)
        {
            float shellDur = 0.92f;
            float u = VfxKit.Clamp01(age / shellDur);
            float radiusScale = Mathf.Lerp(0.42f, 2.55f, VfxKit.EaseOutCubic(u));
            float fade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, u);

            _blastOuterShell.Visible = fade > 0.01f;
            _blastOuterShell.Scale = Vector3.One * radiusScale;
            _blastOuterShell.Rotation = new Vector3(-t * 1.1f, -t * 1.7f, 0.0f);
            VfxPrimitives.SetShaderParam(_blastOuterShell, "emission_strength", 1.50f * fade);
            VfxPrimitives.SetShaderParam(_blastOuterShell, "alpha_scale", 0.62f * fade);
            VfxPrimitives.SetShaderParam(_blastOuterShell, "dissolve", VfxKit.SmoothStep(0.34f, 1.0f, u));
        }

        for (int i = 0; i < _shockRings.Count; i++)
        {
            ShockRingSlot slot = _shockRings[i];
            float ringAge = t - slot.StartTime;
            if (ringAge <= 0.0f || ringAge >= slot.Duration)
            {
                slot.Ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(ringAge / slot.Duration);
            float scale = Mathf.Lerp(0.45f, slot.MaxScale, VfxKit.EaseOutCubic(u));
            float fade = 1.0f - VfxKit.SmoothStep(0.34f, 1.0f, u);

            slot.Ring.Visible = true;
            slot.Ring.Scale = new Vector3(scale, 1.0f, scale);
            slot.Mat.AlbedoColor = new Color(slot.Color.R, slot.Color.G, slot.Color.B, 0.85f * fade);
            slot.Mat.EmissionEnergyMultiplier = 1.75f * fade;
        }
    }

    private void UpdateCraterMarks(float t)
    {
        float age = t - ConvergeHitTime;
        if (age <= 0.0f || t >= Duration - 0.05f)
        {
            if (_mainCraterMark is not null) _mainCraterMark.Visible = false;
            return;
        }

        float enter = VfxKit.SmoothStep(0.0f, 0.14f, age);
        float exit = 1.0f - VfxKit.SmoothStep(Duration - 0.55f, Duration - 0.06f, t);
        float vis = enter * exit;

        if (_mainCraterMark is not null)
        {
            _mainCraterMark.Visible = vis > 0.01f;
            if (_mainCraterMark.Visible)
            {
                VfxPrimitives.SetShaderParam(_mainCraterMark, "progress", enter);
                VfxPrimitives.SetShaderParam(_mainCraterMark, "fade", exit);
                VfxPrimitives.SetShaderParam(_mainCraterMark, "emission_strength", 1.80f * vis);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_cageAmbientSparks is not null)
        {
            _cageAmbientSparks.Emitting = t >= 0.35f && t <= 1.50f;
        }

        if (_cageLight is not null)
        {
            float cageEnv = VfxKit.Span(t, 0.25f, 1.56f, 0.22f);
            float pauseBoost = 1.15f * VfxKit.Span(t, Phase1End, Phase2End + 0.08f, 0.08f);
            _cageLight.LightEnergy = (1.6f * cageEnv) + pauseBoost;
        }

        if (_detonationLight is not null)
        {
            float blastEnv = VfxKit.Bell(t - ConvergeHitTime, 0.06f, 0.58f);
            _detonationLight.LightEnergy = 1.7f * blastEnv;
        }
    }
}
