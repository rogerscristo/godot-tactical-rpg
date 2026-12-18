using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Espada Ultimate VFX — Gran Rey Cero (Space-Warping Royal Cero):
/// Phase 1 (0.0-0.70s): blazing royal-crimson and electric-blue dual-tone charge sphere condenses
/// at CasterPos surrounded by 3 skewed space-distortion hexagonal rings (CreateShieldDome rings
/// warping and wobbling) pulling royal-crimson lightning inward.
/// Phase 2 (0.70-1.85s): colossal royal crimson-blue Cero beam (incandescent white-blue core cylinder +
/// vivid royal-crimson outer cylinder + 4 wildly twisting space-warp distortion ribbons) tears across
/// the battlefield, warping space with consecutive skewed distortion shock rings along the beam line
/// and detonating a blazing crimson-blue supernova at 0.95s.
/// Phase 3 (1.85-2.5s): space seams snap shut in a flash of crimson star-sparks.
/// </summary>
[VfxSpell("gran_rey_cero")]
public partial class GranReyCeroVfx : VfxBaseEffect
{
    private const int HexRingCount = 3;
    private const int IntakeBoltCount = 6;
    private const int IntakeSamples = 12;
    private const int TwistRibbonCount = 4;
    private const int TwistSamples = 44;
    private const int BeamShockRingCount = 5;

    private const float BeamFireStart = 0.70f;
    private const float SnapShutStart = 1.85f;

    private static readonly VfxPalette RoyalCrimsonPalette = new(
        Core: new Color(1.00f, 0.84f, 0.90f, 1.0f),
        Primary: new Color(0.96f, 0.08f, 0.30f, 1.0f),
        Secondary: new Color(0.52f, 0.02f, 0.22f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.06f, 1.0f),
        LightColor: new Color(1.00f, 0.18f, 0.38f, 1.0f));

    private static readonly VfxPalette ElectricBluePalette = new(
        Core: Colors.White,
        Primary: new Color(0.08f, 0.52f, 1.00f, 1.0f),
        Secondary: new Color(0.03f, 0.14f, 0.68f, 1.0f),
        DarkAccent: new Color(0.01f, 0.04f, 0.20f, 1.0f),
        LightColor: new Color(0.24f, 0.68f, 1.00f, 1.0f));

    private static readonly VfxPalette SupernovaPalette = new(
        Core: Colors.White,
        Primary: new Color(0.26f, 0.72f, 1.00f, 1.0f),
        Secondary: new Color(0.03f, 0.14f, 0.68f, 1.0f),
        DarkAccent: new Color(0.02f, 0.05f, 0.22f, 1.0f),
        LightColor: new Color(0.38f, 0.78f, 1.00f, 1.0f));

    private sealed class SkewHexRing
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 BaseTilt { get; init; }
        public required float BaseRadius { get; init; }
        public required float WobbleSpeed { get; init; }
        public required float Phase { get; init; }
    }

    private sealed class IntakeLightning
    {
        public required MeshInstance3D Node { get; init; }
        public required float Azimuth { get; init; }
        public required float Elevation { get; init; }
        public required float Phase { get; init; }
    }

    private sealed class BeamShockRing
    {
        public required MeshInstance3D Node { get; init; }
        public required float FractionAlongBeam { get; init; }
        public required Vector3 SkewRot { get; init; }
        public required float TriggerTime { get; init; }
    }

    private readonly List<SkewHexRing> _hexRings = new();
    private readonly List<IntakeLightning> _intakeBolts = new();
    private readonly List<MeshInstance3D> _twistRibbons = new();
    private readonly List<BeamShockRing> _beamShockRings = new();
    private readonly List<MeshInstance3D> _groundRiftMarks = new();
    private readonly Vector3[] _intakeBuffer = new Vector3[IntakeSamples];
    private readonly Vector3[] _twistBuffer = new Vector3[TwistSamples];

    private float _scale;
    private Vector3 _muzzlePos;
    private Vector3 _impactPoint;
    private Vector3 _beamDir;
    private Vector3 _beamRight;
    private Vector3 _beamUp;
    private float _beamLength;
    private Basis _beamBasis;
    private bool _snapSparkTriggered;

    private MeshInstance3D? _chargeBlueCore;
    private MeshInstance3D? _chargeCrimsonShell;
    private MeshInstance3D? _beamWhiteBlueCore;
    private MeshInstance3D? _beamCrimsonOuter;
    private MeshInstance3D? _supernovaSphere;
    private MeshInstance3D? _supernovaRingA;
    private MeshInstance3D? _supernovaRingB;

    private CpuParticles3D? _chargePullSparks;
    private CpuParticles3D? _beamWarpSparks;
    private OmniLight3D? _muzzleLight;
    private OmniLight3D? _supernovaLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.5f;
        ImpactTime = 0.95f;
        _snapSparkTriggered = false;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        Vector3 horizontalDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;

        Vector3 originBase = flat.LengthSquared() > 0.04f
            ? Context.CasterPos
            : Context.TargetPos - horizontalDir * (4.6f * _scale);

        _muzzlePos = originBase + Vector3.Up * (1.20f * _scale) + horizontalDir * (0.45f * _scale);
        _impactPoint = Context.TargetPos + Vector3.Up * (0.85f * _scale);

        Vector3 beamVec = _impactPoint - _muzzlePos;
        float distToTarget = beamVec.Length();
        _beamDir = distToTarget > 0.05f ? beamVec / distToTarget : horizontalDir;
        _beamLength = Mathf.Max(distToTarget + 3.5f * _scale, 9.5f * _scale);

        _beamRight = _beamDir.Cross(Vector3.Up);
        _beamRight = _beamRight.LengthSquared() > 1e-5f ? _beamRight.Normalized() : VfxKit.HorizontalPerpendicular(_beamDir);
        _beamUp = _beamRight.Cross(_beamDir).Normalized();
        // CylinderMesh aligns along +Y; orient +Y along _beamDir
        _beamBasis = new Basis(_beamRight, _beamDir, _beamUp);

        SetupChargeAndWarpRings();
        SetupCeroBeamAndSupernova();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Blazing crimson-blue supernova explosion
        CpuParticles3D supernovaSparks = VfxPrimitives.CreateParticleBurst(
            count: 86,
            lifetime: 0.88f,
            speedMin: 3.5f * _scale,
            speedMax: 10.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: ElectricBluePalette.Core,
            endColor: RoyalCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        supernovaSparks.Position = _impactPoint;
        AddChild(supernovaSparks);

        CpuParticles3D blueFlares = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.72f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.32f * _scale,
            startColor: ElectricBluePalette.Primary,
            endColor: RoyalCrimsonPalette.Secondary,
            gravity: Vector3.Zero,
            spread: 160.0f,
            starSprite: false,
            additive: true);
        blueFlares.Position = _impactPoint;
        AddChild(blueFlares);

        // Secondary crimson-blue flashes across affected tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.56f,
                speedMin: 1.6f * _scale,
                speedMax: 4.4f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: RoyalCrimsonPalette.Primary,
                endColor: ElectricBluePalette.Primary,
                gravity: new Vector3(0.0f, -1.2f, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= SnapShutStart + 0.18f && !_snapSparkTriggered)
        {
            _snapSparkTriggered = true;
            SpawnSpaceSnapBurst();
        }
        else if (t < SnapShutStart + 0.18f)
        {
            _snapSparkTriggered = false;
        }

        UpdateChargeAndHexRings(t);
        UpdateIntakeLightning(t);
        UpdateCeroBeamAndWarp(t);
        UpdateSupernovaAndGround(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupChargeAndWarpRings()
    {
        // Dual-tone electric royal blue charge sphere
        _chargeBlueCore = VfxPrimitives.CreateEnergySphere(0.62f * _scale, ElectricBluePalette, emission: 4.2f, displaceAmp: 0.06f);
        _chargeBlueCore.Position = _muzzlePos;
        AddChild(_chargeBlueCore);

        _chargeCrimsonShell = VfxPrimitives.CreateEnergySphere(0.88f * _scale, ElectricBluePalette, emission: 2.6f, displaceAmp: 0.10f);
        _chargeCrimsonShell.Position = _muzzlePos;
        VfxPrimitives.SetShaderParam(_chargeCrimsonShell, "fresnel_power", 1.8f);
        AddChild(_chargeCrimsonShell);

        // 3 skewed space-distortion hexagonal rings (CreateShieldDome rings warping and wobbling)
        _hexRings.Clear();
        for (int i = 0; i < HexRingCount; i++)
        {
            MeshInstance3D domeRing = VfxPrimitives.CreateShieldDome(1.0f, ElectricBluePalette, hexScale: 7.5f + i * 2.0f, emission: 2.6f);
            domeRing.Position = _muzzlePos;
            domeRing.Visible = false;
            AddChild(domeRing);

            _hexRings.Add(new SkewHexRing
            {
                Node = domeRing,
                BaseTilt = new Vector3(
                    Mathf.DegToRad(26.0f + i * 32.0f),
                    Mathf.DegToRad(i * 48.0f),
                    Mathf.DegToRad(-24.0f + i * 28.0f)),
                BaseRadius = (1.15f + i * 0.44f) * _scale,
                WobbleSpeed = 3.2f + i * 1.15f,
                Phase = i * 1.45f
            });
        }

        // 6 lightning bolts pulling inward during Phase 1
        _intakeBolts.Clear();
        for (int i = 0; i < IntakeBoltCount; i++)
        {
            float az = (i / (float)IntakeBoltCount) * Mathf.Tau;
            float el = Mathf.DegToRad(-22.0f + 44.0f * VfxKit.Hash(i, 13, 29));
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(ElectricBluePalette, emission: 3.4f, jitterAmp: 0.24f);
            VfxPrimitives.SetShaderParam(bolt, "scroll_speed", 8.2f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.20f);
            bolt.Visible = false;
            AddChild(bolt);

            _intakeBolts.Add(new IntakeLightning
            {
                Node = bolt,
                Azimuth = az,
                Elevation = el,
                Phase = VfxKit.Hash(i, 37, 61) * Mathf.Tau
            });
        }
    }

    private void SetupCeroBeamAndSupernova()
    {
        // Colossal Grimmjow Electric Royal Blue Cero beam
        _beamWhiteBlueCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.34f * _scale,
            bottomRadius: 0.28f * _scale,
            height: _beamLength,
            palette: ElectricBluePalette,
            emission: 4.8f,
            scroll: new Vector2(0.0f, -6.5f));
        _beamWhiteBlueCore.Visible = false;
        AddChild(_beamWhiteBlueCore);

        _beamCrimsonOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.58f * _scale,
            bottomRadius: 0.48f * _scale,
            height: _beamLength,
            palette: ElectricBluePalette,
            emission: 3.4f,
            scroll: new Vector2(1.2f, -4.8f));
        VfxPrimitives.SetShaderParam(_beamCrimsonOuter, "fresnel_power", 1.65f);
        _beamCrimsonOuter.Visible = false;
        AddChild(_beamCrimsonOuter);

        // 4 sharp crimson space-rift lightning ribbons spiraling around the Electric Royal Blue Cero beam
        _twistRibbons.Clear();
        for (int i = 0; i < TwistRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(RoyalCrimsonPalette, emission: 4.2f, jitterAmp: 0.22f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 8.6f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.22f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _twistRibbons.Add(ribbon);
        }

        // Consecutive skewed space-distortion shock rings along the beam line
        _beamShockRings.Clear();
        for (int i = 0; i < BeamShockRingCount; i++)
        {
            float frac = 0.16f + (i / (float)(BeamShockRingCount - 1)) * 0.68f;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.56f, 1.0f, ElectricBluePalette, emission: 3.8f);
            ring.Visible = false;
            AddChild(ring);

            _beamShockRings.Add(new BeamShockRing
            {
                Node = ring,
                FractionAlongBeam = frac,
                SkewRot = new Vector3(
                    Mathf.DegToRad(72.0f + 22.0f * (VfxKit.Hash(i, 5, 11) - 0.5f)),
                    Mathf.DegToRad(26.0f * (VfxKit.Hash(i, 17, 23) - 0.5f)),
                    Mathf.DegToRad(34.0f * (VfxKit.Hash(i, 31, 41) - 0.5f))),
                TriggerTime = BeamFireStart + 0.05f + i * 0.065f
            });
        }

        // Supernova explosion sphere (capped at 1.45f radius, emission 2.2f) + shockwaves + per-tile 0.85m ground marks
        _supernovaSphere = VfxPrimitives.CreateEnergySphere(1.0f, SupernovaPalette, emission: 2.2f, displaceAmp: 0.10f);
        _supernovaSphere.Position = _impactPoint;
        _supernovaSphere.Visible = false;
        AddChild(_supernovaSphere);

        _supernovaRingA = VfxPrimitives.CreateShockRing(0.50f, 1.0f, ElectricBluePalette, emission: 4.2f);
        _supernovaRingA.Position = Context.TargetPos + new Vector3(0.0f, 0.11f, 0.0f);
        _supernovaRingA.Visible = false;
        AddChild(_supernovaRingA);

        _supernovaRingB = VfxPrimitives.CreateShockRing(0.58f, 1.0f, SupernovaPalette, emission: 3.6f);
        _supernovaRingB.Position = Context.TargetPos + new Vector3(0.0f, 0.16f, 0.0f);
        _supernovaRingB.Visible = false;
        AddChild(_supernovaRingB);

        _groundRiftMarks.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int markCap = Mathf.Min(impactPoints.Count, 12);
        for (int i = 0; i < markCap; i++)
        {
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(0.85f * _scale, ElectricBluePalette, patternType: 5, emission: 2.4f);
            mark.Position = impactPoints[i] + new Vector3(0.0f, 0.048f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _groundRiftMarks.Add(mark);
        }
    }

    private void SetupParticlesAndLights()
    {
        _chargePullSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.45f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: RoyalCrimsonPalette.Core,
            endColor: ElectricBluePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargePullSparks.Position = _muzzlePos;
        _chargePullSparks.Emitting = false;
        AddChild(_chargePullSparks);

        _beamWarpSparks = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.65f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: ElectricBluePalette.Core,
            endColor: RoyalCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            direction: _beamDir,
            spread: 75.0f,
            starSprite: true,
            additive: true);
        _beamWarpSparks.Position = _muzzlePos.Lerp(_impactPoint, 0.5f);
        _beamWarpSparks.Emitting = false;
        AddChild(_beamWarpSparks);

        _muzzleLight = VfxPrimitives.CreateDynamicLight(ElectricBluePalette.LightColor, energy: 0.0f, range: 12.0f * _scale);
        _muzzleLight.Position = _muzzlePos;
        AddChild(_muzzleLight);

        _supernovaLight = VfxPrimitives.CreateDynamicLight(ElectricBluePalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _supernovaLight.Position = _impactPoint;
        AddChild(_supernovaLight);
    }

    private void SpawnSpaceSnapBurst()
    {
        CpuParticles3D snapMuzzle = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.45f,
            speedMin: 2.0f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: RoyalCrimsonPalette.Core,
            endColor: RoyalCrimsonPalette.Primary,
            gravity: Vector3.Zero,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        snapMuzzle.Position = _muzzlePos;
        AddChild(snapMuzzle);

        CpuParticles3D snapImpact = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.48f,
            speedMin: 2.4f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: RoyalCrimsonPalette.Primary,
            gravity: Vector3.Zero,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        snapImpact.Position = _impactPoint;
        AddChild(snapImpact);
    }

    private void UpdateChargeAndHexRings(float t)
    {
        float chargeIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / BeamFireStart));
        float snapOut = 1.0f - VfxKit.SmoothStep(SnapShutStart, Duration - 0.15f, t);
        float pulse = 1.0f + 0.12f * Mathf.Sin(t * 28.0f);

        float orbScale = Mathf.Lerp(0.18f, 1.15f, chargeIn) * pulse;
        if (t >= BeamFireStart)
        {
            orbScale *= Mathf.Lerp(1.0f, 0.08f, VfxKit.SmoothStep(SnapShutStart, Duration - 0.15f, t));
        }

        bool orbActive = snapOut > 0.02f;
        if (_chargeBlueCore is not null)
        {
            _chargeBlueCore.Visible = orbActive;
            _chargeBlueCore.Scale = Vector3.One * orbScale;
            VfxPrimitives.SetShaderParam(_chargeBlueCore, "alpha_scale", snapOut);
            VfxPrimitives.SetShaderParam(_chargeBlueCore, "emission_strength", 4.6f + 2.2f * chargeIn);
        }

        if (_chargeCrimsonShell is not null)
        {
            _chargeCrimsonShell.Visible = orbActive;
            _chargeCrimsonShell.Scale = Vector3.One * (orbScale * (1.0f + 0.08f * Mathf.Cos(t * 22.0f)));
            VfxPrimitives.SetShaderParam(_chargeCrimsonShell, "alpha_scale", 0.88f * snapOut);
            VfxPrimitives.SetShaderParam(_chargeCrimsonShell, "emission_strength", 3.4f + 2.4f * chargeIn);
        }

        // 3 skewed space-distortion hexagonal rings (oblate CreateShieldDome shells warping and wobbling)
        float ringFade = 1.0f - VfxKit.SmoothStep(SnapShutStart, Duration - 0.18f, t);
        for (int i = 0; i < _hexRings.Count; i++)
        {
            SkewHexRing hr = _hexRings[i];
            if (ringFade <= 0.01f)
            {
                hr.Node.Visible = false;
                continue;
            }

            hr.Node.Visible = true;
            float appear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.08f) / 0.30f));
            float pinch = t >= SnapShutStart
                ? Mathf.Lerp(1.0f, 0.02f, VfxKit.EaseInCubic(VfxKit.Clamp01((t - SnapShutStart) / 0.42f)))
                : 1.0f;

            float warpX = 1.0f + 0.22f * Mathf.Sin(t * hr.WobbleSpeed + hr.Phase);
            float warpZ = 1.0f + 0.22f * Mathf.Cos(t * hr.WobbleSpeed * 1.15f + hr.Phase);
            float r = hr.BaseRadius * appear * pinch;

            // Flatten along local Y so the hexagonal dome reads as a skewed warping space-distortion ring
            hr.Node.Scale = new Vector3(r * warpX, r * 0.18f, r * warpZ);
            hr.Node.Rotation = hr.BaseTilt + new Vector3(
                0.32f * Mathf.Sin(t * 2.7f + hr.Phase),
                t * (1.5f + i * 0.55f),
                0.28f * Mathf.Cos(t * 2.3f + hr.Phase));

            VfxPrimitives.SetShaderParam(hr.Node, "alpha_scale", 0.84f * ringFade);
            VfxPrimitives.SetShaderParam(hr.Node, "emission_strength", 2.8f + 1.8f * chargeIn);
        }
    }

    private void UpdateIntakeLightning(float t)
    {
        float fadeIn = VfxKit.Clamp01((t - 0.05f) / 0.15f);
        float fadeOut = 1.0f - VfxKit.SmoothStep(BeamFireStart, BeamFireStart + 0.16f, t);
        float alpha = fadeIn * fadeOut;

        for (int i = 0; i < _intakeBolts.Count; i++)
        {
            IntakeLightning b = _intakeBolts[i];
            if (t < 0.05f || alpha <= 0.01f)
            {
                b.Node.Visible = false;
                continue;
            }

            b.Node.Visible = true;
            float orbit = b.Azimuth + t * 2.8f;
            float reach = Mathf.Lerp(2.8f, 1.35f, VfxKit.Clamp01(t / BeamFireStart)) * _scale;
            Vector3 outerPos = _muzzlePos
                + (_beamRight * Mathf.Cos(orbit) + _beamUp * Mathf.Sin(orbit) * Mathf.Cos(b.Elevation) - _beamDir * Mathf.Sin(b.Elevation)) * reach;
            Vector3 ctrl = _muzzlePos
                + (_beamRight * Mathf.Cos(orbit + 0.9f) + _beamUp * Mathf.Sin(orbit + 0.9f)) * (reach * 0.55f);

            for (int s = 0; s < IntakeSamples; s++)
            {
                float u = s / (float)(IntakeSamples - 1);
                Vector3 pt = VfxKit.BezierQuad(outerPos, ctrl, _muzzlePos, u);
                float zap = Mathf.Sin(u * 14.0f + t * 32.0f + b.Phase) * 0.16f * _scale * Mathf.Sin(u * Mathf.Pi);
                _intakeBuffer[s] = pt + _beamUp * zap;
            }

            VfxPrimitives.UpdateRibbon(b.Node, _intakeBuffer, 0.06f * _scale * alpha, 0.22f * _scale * alpha);
            VfxPrimitives.SetShaderParam(b.Node, "alpha_scale", alpha);
        }
    }

    private void UpdateCeroBeamAndWarp(float t)
    {
        if (_beamWhiteBlueCore is null || _beamCrimsonOuter is null)
        {
            return;
        }

        if (t < BeamFireStart || t >= Duration - 0.10f)
        {
            _beamWhiteBlueCore.Visible = false;
            _beamCrimsonOuter.Visible = false;
            for (int i = 0; i < _twistRibbons.Count; i++) _twistRibbons[i].Visible = false;
            for (int i = 0; i < _beamShockRings.Count; i++) _beamShockRings[i].Node.Visible = false;
            return;
        }

        float fireU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - BeamFireStart) / 0.14f));
        float snapU = VfxKit.SmoothStep(SnapShutStart, Duration - 0.12f, t);
        float beamAlpha = 1.0f - VfxKit.SmoothStep(SnapShutStart + 0.10f, Duration - 0.12f, t);

        float curLen = _beamLength * fireU;
        Vector3 center = _muzzlePos + _beamDir * (curLen * 0.5f);
        float pulse = 1.0f + 0.10f * Mathf.Sin(t * 36.0f);
        float widthMul = Mathf.Lerp(0.55f, 1.15f, fireU) * pulse * Mathf.Lerp(1.0f, 0.02f, VfxKit.EaseInCubic(snapU));

        _beamWhiteBlueCore.Visible = beamAlpha > 0.01f;
        _beamWhiteBlueCore.Transform = new Transform3D(
            new Basis(_beamBasis.X * widthMul, _beamBasis.Y * fireU, _beamBasis.Z * widthMul),
            center);
        VfxPrimitives.SetShaderParam(_beamWhiteBlueCore, "alpha_scale", beamAlpha);
        VfxPrimitives.SetShaderParam(_beamWhiteBlueCore, "emission_strength", 5.8f * (1.0f - 0.3f * snapU));

        _beamCrimsonOuter.Visible = beamAlpha > 0.01f;
        _beamCrimsonOuter.Transform = new Transform3D(
            new Basis(_beamBasis.X * (widthMul * 1.08f), _beamBasis.Y * fireU, _beamBasis.Z * (widthMul * 1.08f)),
            center);
        VfxPrimitives.SetShaderParam(_beamCrimsonOuter, "alpha_scale", 0.90f * beamAlpha);
        VfxPrimitives.SetShaderParam(_beamCrimsonOuter, "dissolve", snapU * 0.92f);

        // 4 wildly twisting space-warp distortion ribbons spiraling along the beam
        for (int i = 0; i < _twistRibbons.Count; i++)
        {
            MeshInstance3D rib = _twistRibbons[i];
            if (beamAlpha <= 0.01f)
            {
                rib.Visible = false;
                continue;
            }

            rib.Visible = true;
            float basePhase = (i / (float)TwistRibbonCount) * Mathf.Tau;
            float spin = basePhase + t * (i % 2 == 0 ? 7.5f : -6.8f);
            float spiralRadius = (1.15f + 0.38f * Mathf.Sin(t * 14.0f + i)) * _scale * Mathf.Lerp(1.0f, 0.08f, snapU);

            for (int s = 0; s < TwistSamples; s++)
            {
                float u = s / (float)(TwistSamples - 1);
                float dist = u * curLen;
                float theta = spin + u * Mathf.Tau * 2.6f;
                float wobble = 1.0f + 0.28f * Mathf.Sin(u * 12.0f - t * 18.0f + i);
                Vector3 radial = (_beamRight * Mathf.Cos(theta) + _beamUp * Mathf.Sin(theta)) * (spiralRadius * wobble * Mathf.Sin(u * Mathf.Pi * 0.85f + 0.15f));
                _twistBuffer[s] = _muzzlePos + _beamDir * dist + radial;
            }

            float w = 0.28f * _scale * beamAlpha * Mathf.Lerp(1.0f, 0.15f, snapU);
            VfxPrimitives.UpdateRibbon(rib, _twistBuffer, w * 0.7f, w * 1.15f);
            VfxPrimitives.SetShaderParam(rib, "alpha_scale", beamAlpha);
        }

        // Consecutive skewed distortion shock rings along the beam line
        for (int i = 0; i < _beamShockRings.Count; i++)
        {
            BeamShockRing sr = _beamShockRings[i];
            float age = t - sr.TriggerTime;
            float dur = 0.95f;
            if (age < 0.0f || age >= dur || snapU > 0.85f)
            {
                sr.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / dur);
            float radius = Mathf.Lerp(0.85f, 3.1f, VfxKit.EaseOutCubic(u)) * _scale;
            float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * beamAlpha;

            sr.Node.Visible = alpha > 0.01f;
            sr.Node.Position = _muzzlePos + _beamDir * (_beamLength * sr.FractionAlongBeam);
            sr.Node.Rotation = sr.SkewRot + new Vector3(0.0f, t * 1.2f + i, 0.22f * Mathf.Sin(t * 8.0f + i));
            sr.Node.Scale = new Vector3(radius, 1.0f, radius * 1.25f);
            if (sr.Node.MaterialOverride is StandardMaterial3D std)
            {
                Color tint = ElectricBluePalette.Primary;
                std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
                std.EmissionEnergyMultiplier = 4.0f * alpha;
            }
        }
    }

    private void UpdateSupernovaAndGround(float t)
    {
        if (_supernovaSphere is not null)
        {
            float age = t - ImpactTime;
            float dur = 1.10f;
            if (age < 0.0f || age >= dur)
            {
                _supernovaSphere.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / dur);
                float radius = Mathf.Lerp(0.38f, 1.45f, VfxKit.EaseOutCubic(u)) * _scale;
                float dissolve = VfxKit.SmoothStep(0.45f, dur, age);
                float alpha = (1.0f - dissolve) * 0.84f;

                _supernovaSphere.Visible = alpha > 0.01f;
                _supernovaSphere.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_supernovaSphere, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_supernovaSphere, "dissolve", dissolve * 0.92f);
                VfxPrimitives.SetShaderParam(_supernovaSphere, "emission_strength", 2.2f * (1.0f - 0.5f * dissolve));
            }
        }

        UpdateGroundShockRing(_supernovaRingA, t - ImpactTime, 0.82f, 4.8f * _scale, ElectricBluePalette.Primary, 4.2f);
        UpdateGroundShockRing(_supernovaRingB, t - (ImpactTime + 0.10f), 0.92f, 5.4f * _scale, SupernovaPalette.Primary, 3.6f);

        float markProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.25f));
        float markFade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);
        bool markVisible = t >= ImpactTime && markFade > 0.01f;
        for (int i = 0; i < _groundRiftMarks.Count; i++)
        {
            MeshInstance3D mark = _groundRiftMarks[i];
            mark.Visible = markVisible;
            VfxPrimitives.SetShaderParam(mark, "progress", markProg);
            VfxPrimitives.SetShaderParam(mark, "fade", markFade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_chargePullSparks is not null)
        {
            _chargePullSparks.Emitting = t >= 0.04f && t < BeamFireStart + 0.05f;
        }

        if (_beamWarpSparks is not null)
        {
            _beamWarpSparks.Emitting = t >= BeamFireStart && t < SnapShutStart;
        }

        if (_muzzleLight is not null)
        {
            float charge = VfxKit.Span(t, 0.04f, SnapShutStart + 0.2f, 0.16f) * 4.8f;
            float fireFlash = VfxKit.Bell(t - BeamFireStart, 0.04f, 0.42f) * 5.5f;
            float tail = 1.0f - VfxKit.SmoothStep(SnapShutStart, Duration, t);
            _muzzleLight.LightEnergy = (charge + fireFlash) * tail;
        }

        if (_supernovaLight is not null)
        {
            float boom = VfxKit.Bell(t - ImpactTime, 0.04f, 0.56f) * 11.5f;
            float tail = 1.0f - VfxKit.SmoothStep(SnapShutStart, Duration, t);
            _supernovaLight.LightEnergy = boom * tail;
        }
    }

    private static void UpdateGroundShockRing(MeshInstance3D? ring, float age, float dur, float maxRadius, Color tint, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= dur)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / dur);
        float radius = Mathf.Lerp(0.45f, maxRadius, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Scale = new Vector3(radius, 1.0f, radius);
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }
}
