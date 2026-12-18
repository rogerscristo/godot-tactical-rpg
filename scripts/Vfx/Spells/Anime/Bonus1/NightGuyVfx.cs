using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Naruto Shippuden VFX — Might Guy's Eighth Gate: Night Guy (Crimson Vapor Dragon):
/// Phase 1 (0.0-0.60s): Blazing blood-crimson Eight Gates steam vortex (CreateEnergyCylinder crimson-scarlet,
/// emission = 1.6f) erupts furiously around CasterPos bending the air with crimson shock rings.
/// Phase 2 (0.60-1.75s): A colossal roaring Crimson Blood-Vapor Dragon (thick blazing scarlet-crimson
/// serpentine body ribbon + twin roaring crimson mane/flame ribbons + fierce glowing fiery dragon-head
/// core) charges horizontally straight from CasterPos crashing explosively through TargetPos at 1.05s,
/// ripping a glowing crimson-orange shock cone, magma floor cracks (patternType = 2), and roaring
/// blood-red spark storm.
/// Phase 3 (1.75-2.5s): Crimson vapor dragon disperses into rising scarlet steam and embers.
/// </summary>
[VfxSpell("night_guy")]
public partial class NightGuyVfx : VfxBaseEffect
{
    private const int BodySamples = 26;
    private const int ManeSamples = 16;
    private const int GateRingCount = 3;
    private const int PathCrackCount = 4;

    private const float ChargeStart = 0.60f;
    private const float Phase3Start = 1.75f;

    private static readonly VfxPalette BloodSteamPalette = new(
        Core: new Color(1.00f, 0.36f, 0.14f, 1.0f),
        Primary: new Color(0.92f, 0.08f, 0.10f, 1.0f),
        Secondary: new Color(0.36f, 0.02f, 0.04f, 1.0f),
        DarkAccent: new Color(0.06f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.22f, 0.14f, 1.0f));

    private static readonly VfxPalette DragonCrimsonPalette = new(
        Core: new Color(1.00f, 0.44f, 0.16f, 1.0f),
        Primary: new Color(0.94f, 0.07f, 0.12f, 1.0f),
        Secondary: new Color(0.34f, 0.01f, 0.04f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.26f, 0.16f, 1.0f));

    private static readonly VfxPalette DragonManePalette = new(
        Core: new Color(1.00f, 0.56f, 0.22f, 1.0f),
        Primary: new Color(0.96f, 0.14f, 0.10f, 1.0f),
        Secondary: new Color(0.45f, 0.02f, 0.04f, 1.0f),
        DarkAccent: new Color(0.05f, 0.01f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.32f, 0.18f, 1.0f));

    private static readonly VfxPalette DragonHornPalette = new(
        Core: new Color(1.00f, 0.46f, 0.16f, 1.0f),
        Primary: new Color(0.94f, 0.10f, 0.14f, 1.0f),
        Secondary: new Color(0.06f, 0.01f, 0.02f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.24f, 0.16f, 1.0f));

    private static readonly VfxPalette MagmaCrackPalette = new(
        Core: new Color(1.00f, 0.54f, 0.18f, 1.0f),
        Primary: new Color(0.95f, 0.14f, 0.08f, 1.0f),
        Secondary: new Color(0.42f, 0.04f, 0.04f, 1.0f),
        DarkAccent: new Color(0.06f, 0.02f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.32f, 0.14f, 1.0f));

    private readonly MeshInstance3D[] _gateRings = new MeshInstance3D[GateRingCount];
    private readonly StandardMaterial3D?[] _gateRingMats = new StandardMaterial3D?[GateRingCount];
    private readonly Basis[] _gateRingRotations = new Basis[GateRingCount];
    private readonly List<MeshInstance3D> _pathMagmaMarks = new();

    private readonly Vector3[] _bodyBuffer = new Vector3[BodySamples];
    private readonly Vector3[] _leftManeBuffer = new Vector3[ManeSamples];
    private readonly Vector3[] _rightManeBuffer = new Vector3[ManeSamples];

    private float _scale;
    private float _chargeDist;
    private float _chargeYaw;
    private Vector3 _chargeDir;
    private Vector3 _chargePerp;
    private Vector3 _chargeStartPos;
    private Vector3 _chargeHitPos;
    private Vector3 _chargeFollowPos;

    private MeshInstance3D? _steamDarkCoreCyl;
    private StandardMaterial3D? _steamDarkCoreMat;
    private MeshInstance3D? _steamVortexCyl;

    private MeshInstance3D? _dragonBodyRibbon;
    private MeshInstance3D? _dragonManeLeft;
    private MeshInstance3D? _dragonManeRight;
    private Node3D? _dragonHeadNode;
    private MeshInstance3D? _dragonHeadCore;
    private MeshInstance3D? _dragonInnerSkull;
    private StandardMaterial3D? _dragonSkullMat;
    private readonly List<MeshInstance3D> _dragonEyes = new();
    private readonly List<StandardMaterial3D> _dragonEyeMats = new();

    private MeshInstance3D? _impactShockCone;
    private MeshInstance3D? _impactShockRing;
    private StandardMaterial3D? _impactShockMat;
    private MeshInstance3D? _targetMagmaMark;

    private CpuParticles3D? _casterSteamParticles;
    private CpuParticles3D? _sparkStormParticles;
    private CpuParticles3D? _dispersingSteamParticles;
    private OmniLight3D? _gatesLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.5f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        _chargeDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _chargePerp = VfxKit.HorizontalPerpendicular(_chargeDir);
        _chargeYaw = Mathf.Atan2(_chargeDir.X, _chargeDir.Z);

        float rawDist = flat.Length();
        _chargeDist = Mathf.Max(3.6f * _scale, rawDist);
        Vector3 originBase = rawDist > 0.45f ? Context.CasterPos : Context.TargetPos - _chargeDir * _chargeDist;

        _chargeStartPos = originBase + Vector3.Up * (1.15f * _scale);
        _chargeHitPos = Context.TargetPos + Vector3.Up * (0.98f * _scale);
        _chargeFollowPos = _chargeHitPos + _chargeDir * (1.45f * _scale);

        SetupEightGatesSteamVortex();
        SetupCrimsonVaporDragon();
        SetupImpactShockConeAndCracks();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.60f, 0.45f, -3.5f);

        // Explosive crimson-orange shock burst at TargetPos
        CpuParticles3D crimsonBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: new Color(1.00f, 0.56f, 0.20f, 0.96f),
            endColor: new Color(0.88f, 0.05f, 0.08f, 0.0f),
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        crimsonBurst.Position = _chargeHitPos;
        AddChild(crimsonBurst);

        // Heavy blood-vapor smoke blast (mix-blended dark crimson-charcoal)
        CpuParticles3D vaporBlast = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.92f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.40f * _scale,
            scaleMax: 0.88f * _scale,
            startColor: new Color(0.32f, 0.04f, 0.05f, 0.82f),
            endColor: new Color(0.08f, 0.02f, 0.02f, 0.0f),
            gravity: new Vector3(0.0f, 0.95f, 0.0f),
            spread: 170.0f,
            starSprite: false,
            additive: false);
        vaporBlast.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(vaporBlast);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateEightGatesSteamVortex(t);
        UpdateCrimsonVaporDragon(t);
        UpdateImpactShockConeAndCracks(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupEightGatesSteamVortex()
    {
        // Mix-blended dark blood-obsidian inner column for crisp crimson silhouette
        _steamDarkCoreMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.08f, 0.01f, 0.02f, 0.62f),
            emissionEnergy: 0.35f,
            additive: false,
            unshaded: true);
        _steamDarkCoreMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _steamDarkCoreCyl = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 1.05f * _scale,
                BottomRadius = 0.52f * _scale,
                Height = 3.2f * _scale,
                RadialSegments = 20,
                Rings = 2,
                CapTop = false,
                CapBottom = false
            },
            MaterialOverride = _steamDarkCoreMat,
            Position = Context.CasterPos + Vector3.Up * (1.6f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_steamDarkCoreCyl);

        // Blazing blood-crimson Eight Gates steam vortex (emission = 1.6f)
        _steamVortexCyl = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.55f * _scale,
            bottomRadius: 0.72f * _scale,
            height: 3.5f * _scale,
            BloodSteamPalette,
            emission: 1.60f,
            scroll: new Vector2(1.4f, -3.4f));
        _steamVortexCyl.Position = Context.CasterPos + Vector3.Up * (1.75f * _scale);
        VfxPrimitives.SetShaderParam(_steamVortexCyl, "fresnel_power", 1.75f);
        AddChild(_steamVortexCyl);

        for (int i = 0; i < GateRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.65f * _scale, 1.05f * _scale, BloodSteamPalette, emission: 1.65f);
            ring.Position = Context.CasterPos + Vector3.Up * ((0.55f + i * 0.48f) * _scale);
            ring.Visible = false;
            AddChild(ring);
            _gateRings[i] = ring;
            _gateRingMats[i] = ring.MaterialOverride as StandardMaterial3D;
            _gateRingRotations[i] = Basis.Identity
                .Rotated(Vector3.Right, (i - 1) * 0.28f)
                .Rotated(Vector3.Forward, (i % 2 == 0 ? 1.0f : -1.0f) * 0.24f);
        }
    }

    private void SetupCrimsonVaporDragon()
    {
        _dragonBodyRibbon = VfxPrimitives.CreateDynamicRibbon(DragonCrimsonPalette, emission: 1.75f, jitterAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "scroll_speed", 6.8f);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "fade_ends", 0.08f);
        _dragonBodyRibbon.Visible = false;
        AddChild(_dragonBodyRibbon);

        _dragonManeLeft = VfxPrimitives.CreateDynamicRibbon(DragonManePalette, emission: 1.55f, jitterAmp: 0.09f);
        VfxPrimitives.SetShaderParam(_dragonManeLeft, "scroll_speed", 7.4f);
        VfxPrimitives.SetShaderParam(_dragonManeLeft, "core_width", 0.26f);
        _dragonManeLeft.Visible = false;
        AddChild(_dragonManeLeft);

        _dragonManeRight = VfxPrimitives.CreateDynamicRibbon(DragonManePalette, emission: 1.55f, jitterAmp: 0.09f);
        VfxPrimitives.SetShaderParam(_dragonManeRight, "scroll_speed", 7.4f);
        VfxPrimitives.SetShaderParam(_dragonManeRight, "core_width", 0.26f);
        _dragonManeRight.Visible = false;
        AddChild(_dragonManeRight);

        // Fierce roaring dragon-head cluster (dark crimson-obsidian jaws + fiery core + horns)
        _dragonHeadNode = new Node3D { Visible = false };
        AddChild(_dragonHeadNode);

        _dragonHeadCore = VfxPrimitives.CreateEnergySphere(0.54f * _scale, DragonManePalette, emission: 1.85f, displaceAmp: 0.06f * _scale);
        VfxPrimitives.SetShaderParam(_dragonHeadCore, "fresnel_power", 1.85f);
        _dragonHeadNode.AddChild(_dragonHeadCore);

        // Mix-blended dark-obsidian inner skull so Dragon head silhouette stays sharp inside bright crimson flames
        _dragonSkullMat = VfxPrimitives.CreateDarkCoreMaterial(DragonCrimsonPalette.DarkAccent, DragonCrimsonPalette.Primary, alpha: 0.96f);
        _dragonInnerSkull = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.38f * _scale,
                Height = 0.76f * _scale,
                RadialSegments = 18,
                Rings = 12
            },
            MaterialOverride = _dragonSkullMat,
            Scale = new Vector3(0.92f, 0.88f, 1.18f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(_dragonInnerSkull);

        // Piercing glowing golden dragon eyes
        _dragonEyes.Clear();
        _dragonEyeMats.Clear();
        SphereMesh eyeMesh = new()
        {
            Radius = 0.09f * _scale,
            Height = 0.18f * _scale,
            RadialSegments = 12,
            Rings = 8
        };
        for (int side = -1; side <= 1; side += 2)
        {
            StandardMaterial3D eyeMat = VfxPrimitives.CreateEmissiveMaterial(
                new Color(1.00f, 0.86f, 0.22f, 1.0f),
                emissionEnergy: 2.2f,
                additive: false,
                unshaded: true);
            eyeMat.RenderPriority = 2;
            MeshInstance3D eye = new()
            {
                Mesh = eyeMesh,
                MaterialOverride = eyeMat,
                Position = new Vector3(side * 0.22f * _scale, 0.16f * _scale, 0.18f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadNode.AddChild(eye);
            _dragonEyes.Add(eye);
            _dragonEyeMats.Add(eyeMat);
        }

        Material jawMat = VfxPrimitives.CreateCrystalMaterial(DragonHornPalette, alpha: 0.96f, emission: 1.55f);
        if (jawMat is ShaderMaterial jawSm)
        {
            jawSm.SetShaderParameter("tip_glow", 0.85f);
            jawSm.SetShaderParameter("roughness_val", 0.24f);
        }

        // Upper snout spike (+Z in local space when rotated by LookAt / chargeYaw; CreateCrystalSpikeMesh points +Y, so rotate X +90deg to point +Z)
        ArrayMesh snoutMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.34f * _scale, 1.35f * _scale, sides: 6);
        MeshInstance3D upperJaw = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = jawMat,
            Position = new Vector3(0.0f, 0.24f * _scale, 0.05f * _scale),
            Rotation = new Vector3(Mathf.Pi * 0.48f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(upperJaw);

        MeshInstance3D lowerJaw = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = jawMat,
            Position = new Vector3(0.0f, -0.26f * _scale, 0.02f * _scale),
            Rotation = new Vector3(Mathf.Pi * 0.56f, 0.0f, 0.0f),
            Scale = new Vector3(0.84f, 0.82f, 0.78f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(lowerJaw);

        // Swept-back crimson dragon horns
        ArrayMesh hornMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.14f * _scale, 1.15f * _scale, sides: 5);
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D horn = new()
            {
                Mesh = hornMesh,
                MaterialOverride = jawMat,
                Position = new Vector3(side * 0.28f * _scale, 0.30f * _scale, -0.15f * _scale),
                Rotation = new Vector3(-Mathf.Pi * 0.38f, 0.0f, -side * 0.38f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadNode.AddChild(horn);
        }
    }

    private void SetupImpactShockConeAndCracks()
    {
        // Horizontal shock cone oriented along _chargeDir at TargetPos
        _impactShockCone = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.24f * _scale,
            bottomRadius: 0.88f * _scale,
            height: 2.0f * _scale,
            DragonManePalette,
            emission: 1.70f,
            scroll: new Vector2(0.0f, -4.2f));
        _impactShockCone.Position = _chargeHitPos;
        _impactShockCone.Basis = new Basis(Vector3.Up, _chargeYaw) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
        _impactShockCone.Visible = false;
        VfxPrimitives.SetShaderParam(_impactShockCone, "fresnel_power", 1.7f);
        VfxPrimitives.SetShaderParam(_impactShockCone, "hollow_center", 0.78f);
        VfxPrimitives.SetShaderParam(_impactShockCone, "alpha_scale", 0.45f);
        AddChild(_impactShockCone);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.86f * _scale, 1.0f * _scale, BloodSteamPalette, emission: 1.75f);
        _impactShockRing.Position = Context.TargetPos + Vector3.Up * (1.15f * _scale);
        _impactShockRing.Basis = new Basis(Vector3.Up, _chargeYaw) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
        _impactShockRing.Visible = false;
        _impactShockMat = _impactShockRing.MaterialOverride as StandardMaterial3D;
        AddChild(_impactShockRing);

        // Magma floor cracks (patternType = 2) at TargetPos and along the impact path
        _targetMagmaMark = VfxPrimitives.CreateGroundMark(3.6f * _scale, MagmaCrackPalette, patternType: 2, emission: 1.80f);
        _targetMagmaMark.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        _targetMagmaMark.Visible = false;
        AddChild(_targetMagmaMark);

        _pathMagmaMarks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < PathCrackCount; i++)
        {
            Vector3 pos;
            if (points.Count > 1 && i < points.Count)
            {
                pos = points[i];
            }
            else
            {
                float frac = (i + 1) / (float)(PathCrackCount + 1);
                pos = _chargeStartPos.Lerp(_chargeHitPos, frac);
                pos.Y = Context.TargetPos.Y;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(1.45f * _scale, MagmaCrackPalette, patternType: 2, emission: 1.55f);
            mark.Position = pos + new Vector3(0.0f, 0.043f + i * 0.001f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _pathMagmaMarks.Add(mark);
        }
    }

    private void SetupParticlesAndLights()
    {
        _casterSteamParticles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.65f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: new Color(0.92f, 0.12f, 0.10f, 0.85f),
            endColor: new Color(0.32f, 0.02f, 0.04f, 0.0f),
            gravity: new Vector3(0.0f, 2.4f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 52.0f,
            starSprite: false,
            additive: true);
        _casterSteamParticles.Position = Context.CasterPos + Vector3.Up * (0.4f * _scale);
        AddChild(_casterSteamParticles);

        _sparkStormParticles = VfxPrimitives.CreateContinuousParticles(
            count: 46,
            lifetime: 0.58f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: new Color(1.00f, 0.48f, 0.18f, 0.95f),
            endColor: new Color(0.86f, 0.06f, 0.10f, 0.0f),
            gravity: new Vector3(0.0f, -1.4f, 0.0f),
            direction: _chargeDir + Vector3.Up * 0.35f,
            spread: 110.0f,
            starSprite: true,
            additive: true);
        _sparkStormParticles.Position = _chargeHitPos;
        _sparkStormParticles.Emitting = false;
        AddChild(_sparkStormParticles);

        // Phase 3 rising scarlet steam & embers
        _dispersingSteamParticles = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.88f,
            speedMin: 0.9f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(0.75f, 0.10f, 0.12f, 0.65f),
            endColor: new Color(0.18f, 0.02f, 0.03f, 0.0f),
            gravity: new Vector3(0.0f, 1.6f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 85.0f,
            starSprite: false,
            additive: false);
        _dispersingSteamParticles.Position = _chargeHitPos;
        _dispersingSteamParticles.Emitting = false;
        AddChild(_dispersingSteamParticles);

        _gatesLight = VfxPrimitives.CreateDynamicLight(BloodSteamPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _gatesLight.Position = Context.CasterPos + Vector3.Up * (1.4f * _scale);
        AddChild(_gatesLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(DragonManePalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _impactLight.Position = _chargeHitPos;
        AddChild(_impactLight);
    }

    private void UpdateEightGatesSteamVortex(float t)
    {
        float vortexVis = VfxKit.Span(t, 0.0f, 0.92f, 0.18f);
        float swell = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));

        if (_steamDarkCoreCyl is not null)
        {
            _steamDarkCoreCyl.Visible = vortexVis > 0.01f;
            _steamDarkCoreCyl.Scale = new Vector3(0.65f + 0.45f * swell, 0.55f + 0.55f * swell, 0.65f + 0.45f * swell);
            _steamDarkCoreCyl.Rotation = new Vector3(0.0f, -t * 5.2f, 0.0f);
            if (_steamDarkCoreMat is not null)
            {
                _steamDarkCoreMat.AlbedoColor = new Color(0.08f, 0.01f, 0.02f, 0.62f * vortexVis);
            }
        }

        if (_steamVortexCyl is not null)
        {
            _steamVortexCyl.Visible = vortexVis > 0.01f;
            float pulse = 1.0f + 0.09f * Mathf.Sin(t * 22.0f);
            _steamVortexCyl.Scale = new Vector3((0.62f + 0.48f * swell) * pulse, 0.55f + 0.65f * swell, (0.62f + 0.48f * swell) * pulse);
            _steamVortexCyl.Rotation = new Vector3(0.0f, t * 6.5f, 0.0f);
            VfxPrimitives.SetShaderParam(_steamVortexCyl, "alpha_scale", 0.90f * vortexVis);
        }

        for (int i = 0; i < GateRingCount; i++)
        {
            float trigger = 0.08f + i * 0.14f;
            float ringU = VfxKit.Clamp01((t - trigger) / 0.42f);
            bool active = t >= trigger && ringU < 1.0f;
            _gateRings[i].Visible = active;
            if (active)
            {
                float s = Mathf.Lerp(0.55f, 2.55f, VfxKit.EaseOutCubic(ringU));
                _gateRings[i].Basis = _gateRingRotations[i] * Basis.FromScale(new Vector3(s, 1.0f, s));
                if (_gateRingMats[i] is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.25f, 1.0f, ringU);
                    _gateRingMats[i]!.AlbedoColor = new Color(BloodSteamPalette.Primary.R, BloodSteamPalette.Primary.G, BloodSteamPalette.Primary.B, a);
                    _gateRingMats[i]!.EmissionEnergyMultiplier = 1.65f * a;
                }
            }
        }
    }

    private void UpdateCrimsonVaporDragon(float t)
    {
        if (_dragonBodyRibbon is null || _dragonManeLeft is null || _dragonManeRight is null || _dragonHeadNode is null)
        {
            return;
        }

        if (t < ChargeStart || t > Phase3Start + 0.15f)
        {
            _dragonBodyRibbon.Visible = false;
            _dragonManeLeft.Visible = false;
            _dragonManeRight.Visible = false;
            _dragonHeadNode.Visible = false;
            return;
        }

        float chargeAge = t - ChargeStart;
        float preHitDuration = ImpactTime - ChargeStart;
        float headProgress;
        if (t <= ImpactTime)
        {
            headProgress = VfxKit.EaseInCubic(VfxKit.Clamp01(chargeAge / preHitDuration));
        }
        else
        {
            float postU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / (Phase3Start - ImpactTime)));
            headProgress = 1.0f + postU;
        }

        Vector3 headPos = EvaluateDragonPath(headProgress, t);
        Vector3 prevPos = EvaluateDragonPath(Mathf.Max(0.0f, headProgress - 0.04f), t);
        Vector3 tangent = (headPos - prevPos).LengthSquared() > 1e-5f
            ? (headPos - prevPos).Normalized()
            : _chargeDir;

        float fade = 1.0f - VfxKit.SmoothStep(1.48f, Phase3Start + 0.12f, t);
        float enterFade = VfxKit.SmoothStep(ChargeStart, ChargeStart + 0.10f, t);
        float alpha = enterFade * fade;

        // Position fierce dragon head aligned along tangent
        _dragonHeadNode.Visible = alpha > 0.01f;
        _dragonHeadNode.Position = headPos;
        _dragonHeadNode.Scale = Vector3.One * (0.88f + 0.24f * VfxKit.Clamp01(headProgress)) * (0.45f + 0.55f * fade);
        Vector3 lookUp = Mathf.Abs(tangent.Dot(Vector3.Up)) > 0.96f ? Vector3.Forward : Vector3.Up;
        _dragonHeadNode.LookAt(headPos - tangent, lookUp);

        if (_dragonHeadCore is not null)
        {
            VfxPrimitives.SetShaderParam(_dragonHeadCore, "alpha_scale", alpha);
        }

        if (_dragonSkullMat is not null)
        {
            _dragonSkullMat.AlbedoColor = new Color(
                DragonCrimsonPalette.DarkAccent.R,
                DragonCrimsonPalette.DarkAccent.G,
                DragonCrimsonPalette.DarkAccent.B,
                0.96f * alpha);
        }

        for (int i = 0; i < _dragonEyeMats.Count; i++)
        {
            _dragonEyeMats[i].AlbedoColor = new Color(1.00f, 0.86f, 0.22f, alpha);
            _dragonEyeMats[i].EmissionEnergyMultiplier = 2.2f * alpha;
        }

        // Serpentine body ribbon trailing behind dragon head
        float tailProgress = Mathf.Max(0.0f, headProgress - 0.88f);
        for (int i = 0; i < BodySamples; i++)
        {
            float u = i / (float)(BodySamples - 1);
            float pathU = Mathf.Lerp(tailProgress, headProgress, u);
            Vector3 p = EvaluateDragonPath(pathU, t);
            float wave = Mathf.Sin(u * 10.5f - t * 22.0f) * (1.0f - u * 0.65f) * 0.44f * _scale;
            float lift = Mathf.Cos(u * 8.5f - t * 18.0f) * (1.0f - u * 0.65f) * 0.24f * _scale;
            _bodyBuffer[i] = p + _chargePerp * wave + Vector3.Up * lift;
        }

        _dragonBodyRibbon.Visible = alpha > 0.01f;
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "alpha_scale", alpha);
        VfxPrimitives.UpdateRibbon(_dragonBodyRibbon, _bodyBuffer, 0.24f * _scale, 1.15f * _scale);

        // Twin roaring crimson mane/flame ribbons flaring from dragon head flanks
        Vector3 headRight = tangent.Cross(Vector3.Up);
        headRight = headRight.LengthSquared() > 1e-5f ? headRight.Normalized() : _chargePerp;
        Vector3 headUp = headRight.Cross(tangent).Normalized();

        for (int i = 0; i < ManeSamples; i++)
        {
            float u = i / (float)(ManeSamples - 1);
            float back = u * (2.6f * _scale);
            float spread = (0.30f + 0.72f * u) * _scale;
            float whip = Mathf.Sin(u * 9.0f - t * 26.0f) * 0.28f * u * _scale;
            float rise = (0.16f + 0.45f * u) * _scale;

            _leftManeBuffer[i] = headPos - tangent * back - headRight * (spread + whip) + headUp * rise;
            _rightManeBuffer[i] = headPos - tangent * back + headRight * (spread + whip) + headUp * rise;
        }

        _dragonManeLeft.Visible = alpha > 0.01f;
        _dragonManeRight.Visible = alpha > 0.01f;
        VfxPrimitives.SetShaderParam(_dragonManeLeft, "alpha_scale", alpha * 0.92f);
        VfxPrimitives.SetShaderParam(_dragonManeRight, "alpha_scale", alpha * 0.92f);
        VfxPrimitives.UpdateRibbon(_dragonManeLeft, _leftManeBuffer, 0.56f * _scale, 0.08f * _scale);
        VfxPrimitives.UpdateRibbon(_dragonManeRight, _rightManeBuffer, 0.56f * _scale, 0.08f * _scale);
    }

    private Vector3 EvaluateDragonPath(float progress, float t)
    {
        if (progress <= 1.0f)
        {
            Vector3 p = _chargeStartPos.Lerp(_chargeHitPos, progress);
            p.Y += Mathf.Sin(progress * Mathf.Pi) * (0.22f * _scale);
            return p;
        }

        float over = progress - 1.0f;
        return _chargeHitPos.Lerp(_chargeFollowPos, VfxKit.Clamp01(over))
            + Vector3.Up * (0.35f * over * _scale)
            + _chargePerp * (Mathf.Sin(t * 14.0f) * 0.12f * over * _scale);
    }

    private void UpdateImpactShockConeAndCracks(float t)
    {
        if (_impactShockCone is not null)
        {
            float coneU = VfxKit.Clamp01((t - ImpactTime) / 0.62f);
            float coneFade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, coneU);
            _impactShockCone.Visible = t >= ImpactTime && coneFade > 0.01f;
            if (_impactShockCone.Visible)
            {
                float s = 0.72f + 0.38f * VfxKit.EaseOutCubic(coneU);
                _impactShockCone.Scale = new Vector3(s, 0.85f + 0.35f * coneU, s);
                VfxPrimitives.SetShaderParam(_impactShockCone, "alpha_scale", 0.45f * coneFade);
            }
        }

        if (_impactShockRing is not null)
        {
            float ringU = VfxKit.Clamp01((t - ImpactTime) / 0.52f);
            _impactShockRing.Visible = t >= ImpactTime && ringU < 1.0f;
            if (_impactShockRing.Visible)
            {
                float s = Mathf.Lerp(0.75f, 1.40f, VfxKit.EaseOutCubic(ringU));
                _impactShockRing.Scale = new Vector3(s, 1.0f, s);
                if (_impactShockMat is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.22f, 1.0f, ringU);
                    _impactShockMat.AlbedoColor = new Color(BloodSteamPalette.Core.R, BloodSteamPalette.Core.G, BloodSteamPalette.Core.B, a);
                    _impactShockMat.EmissionEnergyMultiplier = 1.75f * a;
                }
            }
        }

        float crackFade = 1.0f - VfxKit.SmoothStep(1.90f, Duration, t);
        if (_targetMagmaMark is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.34f));
            _targetMagmaMark.Visible = t >= ImpactTime && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_targetMagmaMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_targetMagmaMark, "fade", crackFade);
        }

        for (int i = 0; i < _pathMagmaMarks.Count; i++)
        {
            float trigger = 0.78f + i * 0.07f;
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - trigger) / 0.30f));
            _pathMagmaMarks[i].Visible = t >= trigger && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_pathMagmaMarks[i], "progress", prog);
            VfxPrimitives.SetShaderParam(_pathMagmaMarks[i], "fade", crackFade * 0.88f);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_casterSteamParticles is not null)
        {
            _casterSteamParticles.Emitting = t < 0.85f;
        }

        if (_sparkStormParticles is not null)
        {
            _sparkStormParticles.Emitting = t >= ImpactTime && t < Phase3Start + 0.08f;
        }

        if (_dispersingSteamParticles is not null)
        {
            _dispersingSteamParticles.Emitting = t >= Phase3Start - 0.15f && t < Duration - 0.25f;
        }

        if (_gatesLight is not null)
        {
            _gatesLight.LightEnergy = VfxKit.Span(t, 0.0f, 0.95f, 0.18f) * 2.4f;
        }

        if (_impactLight is not null)
        {
            float dragonGlow = VfxKit.Span(t, ChargeStart, Phase3Start, 0.22f) * 0.8f;
            float crashFlash = VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f) * 1.0f;
            _impactLight.LightEnergy = Mathf.Min(1.8f, dragonGlow + crashFlash);
        }
    }
}
