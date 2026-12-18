using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach — Hihio Zabimaru (Segmented Bone-Blade Snake Whip) VFX:
/// Phase 1 (0.0–0.60s): Crimson spiritual pressure ring (6-point seal) and scarlet-gold aura flares
/// erupt around CasterPos as a segmented whip-blade begins unfurling.
/// Phase 2 (0.60–1.75s): A colossal articulated 12-segment bone-and-crimson snake-blade whip snakes
/// along a sweeping S-curve from CasterPos + Up * 1.0f to coil and bite TargetPos at 0.95s:
/// a glowing scarlet spiritual chain ribbon threads through 12 sculpted jagged ivory-bone / dark-steel
/// blade segments culminating in an oversized fanged crimson-bone serpent-blade head, shattering floor
/// magma cracks, flying dark rock chunks, and scarlet reiatsu sparks.
/// Phase 3 (1.75–2.40s): Segments retract smoothly toward the caster as crimson spiritual lightning fades.
/// </summary>
[VfxSpell("shikai_zabimaru")]
public sealed partial class ShikaiZabimaruVfx : VfxBaseEffect
{
    private const float Phase1End = 0.60f;
    private const float Phase3Start = 1.75f;
    private const int SegmentCount = 12;
    private const int WhipSamples = 32;
    private const int CasterLightningCount = 4;
    private const int CasterLightningSamples = 10;
    private const int RockChunkCount = 10;

    private static readonly Color IvoryBoneColor = new(0.93f, 0.89f, 0.78f, 1.0f);
    private static readonly Color DarkSteelColor = new(0.08f, 0.06f, 0.09f, 1.0f);

    private static readonly VfxPalette CrimsonReiatsuPalette = new(
        Core: new Color(1.00f, 0.90f, 0.84f, 1.0f),
        Primary: new Color(0.94f, 0.14f, 0.22f, 1.0f),
        Secondary: new Color(0.56f, 0.04f, 0.12f, 1.0f),
        DarkAccent: new Color(0.09f, 0.02f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.28f, 0.26f, 1.0f));

    private static readonly VfxPalette ScarletGoldPalette = new(
        Core: new Color(1.00f, 0.95f, 0.76f, 1.0f),
        Primary: new Color(0.98f, 0.60f, 0.14f, 1.0f),
        Secondary: new Color(0.80f, 0.12f, 0.10f, 1.0f),
        DarkAccent: new Color(0.14f, 0.04f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.68f, 0.22f, 1.0f));

    private sealed class RockShardSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 Origin { get; init; }
        public required Vector3 Velocity { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinRate { get; init; }
        public required float BaseScale { get; init; }
    }

    private sealed class LightningSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float Angle { get; init; }
        public required float Radius { get; init; }
        public required float Seed { get; init; }
    }

    private readonly List<Node3D> _segments = new();
    private readonly List<LightningSpec> _casterLightning = new();
    private readonly List<RockShardSpec> _rockShards = new();
    private readonly List<MeshInstance3D> _extraMagmaMarks = new();
    private readonly Vector3[] _whipPoints = new Vector3[WhipSamples];
    private readonly Vector3[] _lightningBuffer = new Vector3[CasterLightningSamples];

    private float _scale;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private Vector3 _whipStart;
    private Vector3 _whipEnd;
    private Vector3 _forward;
    private Vector3 _right;
    private float _dist;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _casterAuraCyl;
    private MeshInstance3D? _chainRibbon;
    private MeshInstance3D? _chainDarkCoreRibbon;
    private Node3D? _serpentHeadRoot;
    private Node3D? _upperJawPivot;
    private Node3D? _lowerJawPivot;
    private MeshInstance3D? _biteSlashBacking;
    private MeshInstance3D? _biteSlashArc;
    private MeshInstance3D? _impactShockRing;
    private StandardMaterial3D? _impactShockMat;
    private MeshInstance3D? _impactTorusRing;
    private StandardMaterial3D? _impactTorusMat;
    private MeshInstance3D? _magmaGroundMark;

    private CpuParticles3D? _casterAuraMotes;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.40f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterPos = Context.CasterPos;
        _targetPos = Context.TargetPos;

        Vector3 flatDiff = new(_targetPos.X - _casterPos.X, 0.0f, _targetPos.Z - _casterPos.Z);
        if (flatDiff.LengthSquared() < 0.25f)
        {
            _forward = Vector3.Forward;
            _casterPos = _targetPos - _forward * (3.0f * _scale);
        }
        else
        {
            _forward = flatDiff.Normalized();
        }

        _dist = Mathf.Max(2.2f * _scale, (_targetPos - _casterPos).Length());
        _right = VfxKit.HorizontalPerpendicular(_forward);
        _whipStart = _casterPos + Vector3.Up * (1.0f * _scale);
        _whipEnd = _targetPos + Vector3.Up * (0.48f * _scale);

        SetupCasterPressure();
        SetupWhipAndSegments();
        SetupSerpentHeadAndSlash();
        SetupImpactGroundAndDebris();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.44f, 0.32f, -2.5f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            bool isCenter = points[i].DistanceSquaredTo(_targetPos) < 0.09f;
            CpuParticles3D reiatsuSparks = VfxPrimitives.CreateParticleBurst(
                count: isCenter ? 48 : 16,
                lifetime: isCenter ? 0.85f : 0.65f,
                speedMin: 2.6f * _scale,
                speedMax: (isCenter ? 7.8f : 4.8f) * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.22f * _scale,
                startColor: ScarletGoldPalette.Core,
                endColor: CrimsonReiatsuPalette.Primary,
                gravity: new Vector3(0.0f, -2.4f, 0.0f),
                spread: 155.0f,
                starSprite: true,
                additive: true);
            reiatsuSparks.Position = points[i] + Vector3.Up * (0.55f * _scale);
            AddChild(reiatsuSparks);
        }

        CpuParticles3D crimsonFlares = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.72f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: CrimsonReiatsuPalette.Primary,
            endColor: CrimsonReiatsuPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 140.0f,
            starSprite: false,
            additive: true);
        crimsonFlares.Position = _targetPos + Vector3.Up * (0.45f * _scale);
        AddChild(crimsonFlares);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterPressure(t);
        UpdateWhipAndSegments(t);
        UpdateImpactGroundAndDebris(t);
        UpdateLights(t);
    }

    private void SetupCasterPressure()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            radius: 1.35f * _scale,
            palette: CrimsonReiatsuPalette,
            starPoints: 6,
            spinSpeed: 1.35f,
            emission: 1.75f);
        _casterSeal.Position = _casterPos + Vector3.Up * 0.06f;
        AddChild(_casterSeal);

        _casterAuraCyl = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.78f * _scale,
            bottomRadius: 1.05f * _scale,
            height: 2.35f * _scale,
            palette: ScarletGoldPalette,
            emission: 1.65f,
            scroll: new Vector2(0.55f, -2.4f));
        VfxPrimitives.SetShaderParam(_casterAuraCyl, "hollow_center", 0.84f);
        _casterAuraCyl.Position = _casterPos + Vector3.Up * (1.18f * _scale);
        AddChild(_casterAuraCyl);

        for (int i = 0; i < CasterLightningCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                palette: i % 2 == 0 ? CrimsonReiatsuPalette : ScarletGoldPalette,
                emission: 1.75f,
                jitterAmp: 0.14f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.22f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.10f);
            AddChild(ribbon);

            _casterLightning.Add(new LightningSpec
            {
                Ribbon = ribbon,
                Angle = (i / (float)CasterLightningCount) * Mathf.Tau,
                Radius = (0.72f + 0.18f * (i % 2)) * _scale,
                Seed = i * 3.17f
            });
        }

        _casterAuraMotes = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.65f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ScarletGoldPalette.Core,
            endColor: CrimsonReiatsuPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 55.0f,
            starSprite: true,
            additive: true);
        _casterAuraMotes.Position = _casterPos + Vector3.Up * (0.4f * _scale);
        AddChild(_casterAuraMotes);
    }

    private void SetupWhipAndSegments()
    {
        // Glowing scarlet spiritual chain ribbon threading through all segments
        _chainRibbon = VfxPrimitives.CreateDynamicRibbon(CrimsonReiatsuPalette, emission: 2.2f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_chainRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_chainRibbon, "fade_ends", 0.04f);
        if (_chainRibbon.MaterialOverride is Material chainMat)
        {
            chainMat.RenderPriority = 1;
        }
        AddChild(_chainRibbon);

        // Dark crimson-steel spine backing for crisp contrast over sunlit terrain
        _chainDarkCoreRibbon = VfxPrimitives.CreateDynamicRibbon(CrimsonReiatsuPalette, emission: 0.0f, jitterAmp: 0.0f);
        StandardMaterial3D darkSpineMat = VfxPrimitives.CreateDarkCoreMaterial(DarkSteelColor, CrimsonReiatsuPalette.Primary, alpha: 0.92f);
        darkSpineMat.RenderPriority = 0;
        darkSpineMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _chainDarkCoreRibbon.MaterialOverride = darkSpineMat;
        AddChild(_chainDarkCoreRibbon);

        StandardMaterial3D boneMat = new()
        {
            AlbedoColor = IvoryBoneColor,
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.72f, 0.56f, 1.0f),
            EmissionEnergyMultiplier = 0.28f,
            Roughness = 0.34f,
            Metallic = 0.08f
        };
        StandardMaterial3D darkHousingMat = VfxPrimitives.CreateDarkCoreMaterial(DarkSteelColor, CrimsonReiatsuPalette.Primary, alpha: 0.98f);
        darkHousingMat.RenderPriority = 2;
        StandardMaterial3D crimsonEdgeMat = VfxPrimitives.CreateEmissiveMaterial(CrimsonReiatsuPalette.Primary, emissionEnergy: 1.72f, additive: true, unshaded: true);

        ArrayMesh mainBoneMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.18f * _scale, 0.65f * _scale, 4);
        ArrayMesh coreHousingMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.13f * _scale, 0.42f * _scale, 4);
        ArrayMesh edgeHighlightMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.10f * _scale, 0.54f * _scale, 4);

        for (int i = 0; i < SegmentCount; i++)
        {
            Node3D segRoot = new() { Visible = false };

            // Dark-steel spine housing pointing along whip direction (-Z)
            MeshInstance3D housing = new()
            {
                Mesh = coreHousingMesh,
                MaterialOverride = darkHousingMat,
                Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
                Position = new Vector3(0.0f, 0.0f, 0.18f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            segRoot.AddChild(housing);

            // Sculpted jagged ivory-bone dorsal blade jutting forward-upward
            float sideCant = (i % 2 == 0 ? 1.0f : -1.0f) * 0.28f;
            Basis bladeBasis = new Basis(Vector3.Forward, sideCant) * new Basis(Vector3.Right, -0.58f);
            MeshInstance3D boneBlade = new()
            {
                Mesh = mainBoneMesh,
                MaterialOverride = boneMat,
                Basis = bladeBasis,
                Position = new Vector3(0.0f, 0.02f * _scale, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            segRoot.AddChild(boneBlade);

            // Crimson reiatsu edge highlight tucked along the blade crest
            MeshInstance3D edgeBlade = new()
            {
                Mesh = edgeHighlightMesh,
                MaterialOverride = crimsonEdgeMat,
                Basis = bladeBasis,
                Position = new Vector3(0.0f, 0.06f * _scale, -0.06f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            segRoot.AddChild(edgeBlade);

            AddChild(segRoot);
            _segments.Add(segRoot);
        }
    }

    private void SetupSerpentHeadAndSlash()
    {
        _serpentHeadRoot = new Node3D { Visible = false };

        StandardMaterial3D boneHeadMat = new()
        {
            AlbedoColor = IvoryBoneColor,
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.72f, 0.56f, 1.0f),
            EmissionEnergyMultiplier = 0.34f,
            Roughness = 0.30f,
            Metallic = 0.10f
        };
        StandardMaterial3D darkSkullMat = VfxPrimitives.CreateDarkCoreMaterial(DarkSteelColor, CrimsonReiatsuPalette.Primary, alpha: 0.98f);
        darkSkullMat.RenderPriority = 2;
        StandardMaterial3D fangMat = new()
        {
            AlbedoColor = Colors.White,
            EmissionEnabled = true,
            Emission = CrimsonReiatsuPalette.Core,
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.25f
        };
        StandardMaterial3D eyeMat = VfxPrimitives.CreateEmissiveMaterial(CrimsonReiatsuPalette.Primary, emissionEnergy: 2.2f, additive: true, unshaded: true);

        ArrayMesh jawMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.28f * _scale, 1.08f * _scale, 4);
        ArrayMesh crestMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.18f * _scale, 0.86f * _scale, 4);
        ArrayMesh fangMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.055f * _scale, 0.28f * _scale, 4);

        // Upper jaw
        _upperJawPivot = new Node3D { Position = new Vector3(0.0f, 0.06f * _scale, 0.12f * _scale) };
        MeshInstance3D upperBone = new()
        {
            Mesh = jawMesh,
            MaterialOverride = boneHeadMat,
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f) * new Basis(Vector3.Up, Mathf.Pi * 0.25f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        MeshInstance3D upperSkull = new()
        {
            Mesh = crestMesh,
            MaterialOverride = darkSkullMat,
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
            Position = new Vector3(0.0f, 0.08f * _scale, 0.05f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _upperJawPivot.AddChild(upperBone);
        _upperJawPivot.AddChild(upperSkull);

        // Upper fangs
        for (int f = -1; f <= 1; f += 2)
        {
            MeshInstance3D fang = new()
            {
                Mesh = fangMesh,
                MaterialOverride = fangMat,
                Basis = new Basis(Vector3.Right, Mathf.Pi * 0.88f),
                Position = new Vector3(f * 0.12f * _scale, -0.04f * _scale, -0.78f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _upperJawPivot.AddChild(fang);
        }

        // Crimson serpent eyes
        SphereMesh eyeSphere = new() { Radius = 0.055f * _scale, Height = 0.11f * _scale, RadialSegments = 10, Rings = 6 };
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D eye = new()
            {
                Mesh = eyeSphere,
                MaterialOverride = eyeMat,
                Position = new Vector3(side * 0.16f * _scale, 0.12f * _scale, -0.34f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _upperJawPivot.AddChild(eye);
        }
        _serpentHeadRoot.AddChild(_upperJawPivot);

        // Lower jaw
        _lowerJawPivot = new Node3D { Position = new Vector3(0.0f, -0.05f * _scale, 0.12f * _scale) };
        MeshInstance3D lowerBone = new()
        {
            Mesh = jawMesh,
            MaterialOverride = boneHeadMat,
            Scale = new Vector3(0.84f, 0.90f, 0.84f),
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f) * new Basis(Vector3.Up, Mathf.Pi * 0.25f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _lowerJawPivot.AddChild(lowerBone);
        for (int f = -1; f <= 1; f += 2)
        {
            MeshInstance3D lowerFang = new()
            {
                Mesh = fangMesh,
                MaterialOverride = fangMat,
                Basis = new Basis(Vector3.Right, -0.18f),
                Position = new Vector3(f * 0.10f * _scale, 0.04f * _scale, -0.70f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _lowerJawPivot.AddChild(lowerFang);
        }
        _serpentHeadRoot.AddChild(_lowerJawPivot);

        AddChild(_serpentHeadRoot);

        // Bite slash arc at TargetPos with Mix-blended dark-crimson backing
        Basis slashBasis = SafeLookAt(_forward, Vector3.Up) * new Basis(Vector3.Forward, 0.28f);
        _biteSlashBacking = VfxPrimitives.CreateSlashArc(
            radius: 1.75f * _scale,
            arcAngleDeg: 155.0f,
            thickness: 0.72f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 0.0f);
        StandardMaterial3D darkSlashMat = VfxPrimitives.CreateDarkCoreMaterial(DarkSteelColor, CrimsonReiatsuPalette.Primary, alpha: 0.88f);
        darkSlashMat.RenderPriority = 0;
        darkSlashMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _biteSlashBacking.MaterialOverride = darkSlashMat;
        _biteSlashBacking.Basis = slashBasis;
        _biteSlashBacking.Position = _targetPos + Vector3.Up * (0.78f * _scale);
        _biteSlashBacking.Visible = false;
        AddChild(_biteSlashBacking);

        _biteSlashArc = VfxPrimitives.CreateSlashArc(
            radius: 1.75f * _scale,
            arcAngleDeg: 150.0f,
            thickness: 0.56f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 2.15f);
        if (_biteSlashArc.MaterialOverride is Material slashMat)
        {
            slashMat.RenderPriority = 1;
        }
        _biteSlashArc.Basis = slashBasis;
        _biteSlashArc.Position = _targetPos + Vector3.Up * (0.80f * _scale);
        _biteSlashArc.Visible = false;
        AddChild(_biteSlashArc);
    }

    private void SetupImpactGroundAndDebris()
    {
        _magmaGroundMark = VfxPrimitives.CreateGroundMark(
            radius: 2.45f * _scale,
            palette: CrimsonReiatsuPalette,
            patternType: 2,
            emission: 1.75f);
        _magmaGroundMark.Position = _targetPos + Vector3.Up * 0.05f;
        _magmaGroundMark.Visible = false;
        AddChild(_magmaGroundMark);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(_targetPos) < 0.09f)
            {
                continue;
            }

            MeshInstance3D extra = VfxPrimitives.CreateGroundMark(
                radius: 1.15f * _scale,
                palette: CrimsonReiatsuPalette,
                patternType: 2,
                emission: 1.45f);
            extra.Position = points[i] + Vector3.Up * 0.045f;
            extra.Visible = false;
            AddChild(extra);
            _extraMagmaMarks.Add(extra);
        }

        _impactShockRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 1.35f * _scale, CrimsonReiatsuPalette, emission: 1.75f);
        _impactShockMat = _impactShockRing.MaterialOverride as StandardMaterial3D;
        _impactShockRing.Position = _targetPos + Vector3.Up * 0.08f;
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _impactTorusRing = VfxPrimitives.CreateTorusRing(1.0f * _scale, 0.06f * _scale, ScarletGoldPalette, emission: 1.70f);
        _impactTorusMat = _impactTorusRing.MaterialOverride as StandardMaterial3D;
        _impactTorusRing.Position = _targetPos + Vector3.Up * 0.14f;
        _impactTorusRing.Scale = new Vector3(1.0f, 0.35f, 1.0f);
        _impactTorusRing.Visible = false;
        AddChild(_impactTorusRing);

        StandardMaterial3D rockMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.11f, 0.07f, 0.07f, 1.0f),
            CrimsonReiatsuPalette.Primary,
            alpha: 0.98f);
        rockMat.RenderPriority = 2;

        for (int i = 0; i < RockChunkCount; i++)
        {
            float angle = (i / (float)RockChunkCount) * Mathf.Tau + VfxKit.Hash(i, 11) * 0.45f;
            float speedH = (1.8f + 2.4f * VfxKit.Hash(i, 23)) * _scale;
            float speedY = (3.4f + 2.2f * VfxKit.Hash(i, 37)) * _scale;
            Vector3 radial = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            MeshInstance3D rock = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(0.16f * _scale, seed: 40 + i),
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rock);

            _rockShards.Add(new RockShardSpec
            {
                Node = rock,
                Origin = _targetPos + radial * (0.35f * _scale) + Vector3.Up * (0.10f * _scale),
                Velocity = radial * speedH + Vector3.Up * speedY,
                SpinAxis = new Vector3(VfxKit.Hash(i, 41) - 0.5f, VfxKit.Hash(i, 43), VfxKit.Hash(i, 47) - 0.5f).Normalized(),
                SpinRate = 4.5f + 5.0f * VfxKit.Hash(i, 59),
                BaseScale = 0.75f + 0.55f * VfxKit.Hash(i, 61)
            });
        }
    }

    private void SetupLights()
    {
        _casterLight = VfxPrimitives.CreateDynamicLight(CrimsonReiatsuPalette.LightColor, energy: 0.0f, range: 4.5f * _scale);
        _casterLight.Position = _casterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(CrimsonReiatsuPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _impactLight.Position = _targetPos + Vector3.Up * (1.1f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateCasterPressure(float t)
    {
        float sealAlpha = VfxKit.Span(t, 0.0f, 1.95f, 0.20f);
        if (_casterSeal is not null)
        {
            _casterSeal.Visible = sealAlpha > 0.01f;
            float s = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f)));
            _casterSeal.Scale = new Vector3(s, 1.0f, s);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", sealAlpha);
        }

        float auraEnvelope = VfxKit.Span(t, 0.0f, Phase1End + 0.45f, 0.18f);
        if (_casterAuraCyl is not null)
        {
            _casterAuraCyl.Visible = auraEnvelope > 0.01f;
            float flare = 0.85f + 0.25f * auraEnvelope;
            _casterAuraCyl.Scale = new Vector3(flare, 0.75f + 0.35f * auraEnvelope, flare);
            VfxPrimitives.SetShaderParam(_casterAuraCyl, "alpha_scale", 0.85f * auraEnvelope);
        }

        for (int i = 0; i < _casterLightning.Count; i++)
        {
            LightningSpec spec = _casterLightning[i];
            spec.Ribbon.Visible = auraEnvelope > 0.02f;
            if (!spec.Ribbon.Visible)
            {
                continue;
            }

            for (int k = 0; k < CasterLightningSamples; k++)
            {
                float u = k / (float)(CasterLightningSamples - 1);
                float theta = spec.Angle + t * 5.2f + u * 2.6f;
                float r = spec.Radius * (1.0f - 0.25f * u);
                float jitter = Mathf.Sin(u * 14.0f - t * 18.0f + spec.Seed) * 0.12f * _scale;
                _lightningBuffer[k] = _casterPos
                    + new Vector3(Mathf.Cos(theta) * r + jitter, (0.12f + u * 2.1f) * _scale, Mathf.Sin(theta) * r);
            }

            VfxPrimitives.UpdateRibbon(spec.Ribbon, _lightningBuffer, 0.14f * _scale, 0.04f * _scale);
            VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", 0.90f * auraEnvelope);
        }

        if (_casterAuraMotes is not null)
        {
            _casterAuraMotes.Emitting = t <= Phase1End + 0.20f;
        }
    }

    private Vector3 EvaluateWhipPoint(float u, float t, float extension)
    {
        float activeU = u * extension;
        Vector3 basePos = _whipStart.Lerp(_whipEnd, activeU);

        // Sweeping S-curve wave peaking inside Y = 0.0..4.5f
        float endDamp = Mathf.Sin(Mathf.Pi * activeU);
        float sWave = Mathf.Sin(activeU * Mathf.Tau * 1.10f - Mathf.Min(t, 1.35f) * 1.35f);
        float lateralAmp = _dist * 0.34f * endDamp;
        float arcHeight = Mathf.Clamp(1.95f * _scale * Mathf.Pow(endDamp, 0.85f), 0.0f, 3.1f);

        // Dramatic strike plunge near the target end during Phase 2
        float strikeCoil = VfxKit.SmoothStep(0.65f, 0.95f, t) * (1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t));
        float verticalWave = Mathf.Sin(activeU * Mathf.Pi * 2.0f) * 0.35f * _scale * strikeCoil;

        Vector3 pt = basePos + _right * (sWave * lateralAmp) + Vector3.Up * (arcHeight + verticalWave);
        float minFloorY = _targetPos.Y + 0.12f;
        float maxCeilY = _targetPos.Y + 4.25f;
        pt.Y = Mathf.Clamp(pt.Y, minFloorY, maxCeilY);
        return pt;
    }

    private void UpdateWhipAndSegments(float t)
    {
        float extend = VfxKit.SmoothStep(0.28f, ImpactTime, t);
        float retract = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.06f, t);
        float extension = VfxKit.Clamp01(extend * retract);

        bool whipActive = extension > 0.03f;
        if (_chainRibbon is not null)
        {
            _chainRibbon.Visible = whipActive;
        }
        if (_chainDarkCoreRibbon is not null)
        {
            _chainDarkCoreRibbon.Visible = whipActive;
        }

        if (!whipActive)
        {
            for (int i = 0; i < _segments.Count; i++)
            {
                _segments[i].Visible = false;
            }
            if (_serpentHeadRoot is not null)
            {
                _serpentHeadRoot.Visible = false;
            }
            if (_biteSlashBacking is not null)
            {
                _biteSlashBacking.Visible = false;
            }
            if (_biteSlashArc is not null)
            {
                _biteSlashArc.Visible = false;
            }
            return;
        }

        for (int k = 0; k < WhipSamples; k++)
        {
            float u = k / (float)(WhipSamples - 1);
            _whipPoints[k] = EvaluateWhipPoint(u, t, extension);
        }

        float fadeAlpha = VfxKit.SmoothStep(0.28f, 0.45f, t) * (1.0f - VfxKit.SmoothStep(Duration - 0.25f, Duration, t));
        if (_chainRibbon is not null)
        {
            VfxPrimitives.UpdateRibbon(_chainRibbon, _whipPoints, 0.22f * _scale, 0.16f * _scale);
            VfxPrimitives.SetShaderParam(_chainRibbon, "alpha_scale", fadeAlpha);
        }
        if (_chainDarkCoreRibbon is not null)
        {
            VfxPrimitives.UpdateRibbon(_chainDarkCoreRibbon, _whipPoints, 0.14f * _scale, 0.10f * _scale);
        }

        // Position 12 jagged ivory-bone / dark-steel blade segments along the S-curve
        for (int i = 0; i < _segments.Count; i++)
        {
            Node3D seg = _segments[i];
            float frac = (i + 0.65f) / (SegmentCount + 0.85f);
            bool segVisible = frac <= extension && fadeAlpha > 0.05f;
            seg.Visible = segVisible;
            if (!segVisible)
            {
                continue;
            }

            Vector3 pos = EvaluateWhipPoint(frac, t, extension);
            Vector3 ahead = EvaluateWhipPoint(Mathf.Min(1.0f, frac + 0.025f), t, extension);
            Vector3 behind = EvaluateWhipPoint(Mathf.Max(0.0f, frac - 0.025f), t, extension);
            Vector3 tangent = (ahead - behind).LengthSquared() > 1e-6f ? (ahead - behind).Normalized() : _forward;

            seg.Position = pos;
            seg.Basis = SafeLookAt(tangent, Vector3.Up);
            float segScale = Mathf.Lerp(0.82f, 1.18f, frac) * Mathf.Clamp(fadeAlpha * 1.25f, 0.2f, 1.0f);
            seg.Scale = Vector3.One * segScale;
        }

        // Oversized fanged serpent-blade head at whip tip
        if (_serpentHeadRoot is not null)
        {
            _serpentHeadRoot.Visible = fadeAlpha > 0.05f;
            Vector3 tipPos = _whipPoints[WhipSamples - 1];
            Vector3 prevTip = _whipPoints[WhipSamples - 2];
            Vector3 headTangent = (tipPos - prevTip).LengthSquared() > 1e-6f ? (tipPos - prevTip).Normalized() : _forward;

            _serpentHeadRoot.Position = tipPos;
            _serpentHeadRoot.Basis = SafeLookAt(headTangent, Vector3.Up);
            _serpentHeadRoot.Scale = Vector3.One * Mathf.Clamp(0.75f + 0.45f * extension, 0.5f, 1.25f);

            // Jaw opens wide right before ImpactTime, snaps down in fierce bite at 0.95s
            float preBite = VfxKit.Span(t, 0.55f, ImpactTime + 0.03f, 0.14f);
            float clampPulse = 0.08f + 0.34f * preBite;
            if (_upperJawPivot is not null)
            {
                _upperJawPivot.Basis = new Basis(Vector3.Right, clampPulse);
            }
            if (_lowerJawPivot is not null)
            {
                _lowerJawPivot.Basis = new Basis(Vector3.Right, -clampPulse * 0.95f);
            }
        }

        // Crimson bite slash arc flashing across TargetPos
        float biteSpan = VfxKit.Span(t, ImpactTime - 0.06f, ImpactTime + 0.46f, 0.12f);
        float biteProg = VfxKit.Clamp01((t - (ImpactTime - 0.06f)) / 0.46f);
        if (_biteSlashBacking is not null)
        {
            _biteSlashBacking.Visible = biteSpan > 0.01f;
            if (_biteSlashBacking.MaterialOverride is StandardMaterial3D darkMat)
            {
                darkMat.AlbedoColor = new Color(DarkSteelColor.R, DarkSteelColor.G, DarkSteelColor.B, 0.88f * biteSpan);
            }
        }
        if (_biteSlashArc is not null)
        {
            _biteSlashArc.Visible = biteSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_biteSlashArc, "progress", 0.15f + 0.85f * biteProg);
            VfxPrimitives.SetShaderParam(_biteSlashArc, "alpha_scale", biteSpan);
        }
    }

    private void UpdateImpactGroundAndDebris(float t)
    {
        float groundSpan = VfxKit.Span(t, ImpactTime - 0.04f, Duration - 0.12f, 0.22f);
        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (ImpactTime - 0.04f)) / 0.25f));
        if (_magmaGroundMark is not null)
        {
            _magmaGroundMark.Visible = groundSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_magmaGroundMark, "progress", spread);
            VfxPrimitives.SetShaderParam(_magmaGroundMark, "fade", groundSpan);
        }

        for (int i = 0; i < _extraMagmaMarks.Count; i++)
        {
            _extraMagmaMarks[i].Visible = groundSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_extraMagmaMarks[i], "progress", spread);
            VfxPrimitives.SetShaderParam(_extraMagmaMarks[i], "fade", groundSpan * 0.85f);
        }

        float ringAge = t - ImpactTime;
        if (_impactShockRing is not null && _impactShockMat is not null)
        {
            bool visible = ringAge >= 0.0f && ringAge <= 0.68f;
            _impactShockRing.Visible = visible;
            if (visible)
            {
                float u = VfxKit.Clamp01(ringAge / 0.68f);
                float s = Mathf.Lerp(0.35f, 2.25f, VfxKit.EaseOutCubic(u));
                _impactShockRing.Scale = new Vector3(s, 1.0f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, u);
                _impactShockMat.AlbedoColor = new Color(CrimsonReiatsuPalette.Primary.R, CrimsonReiatsuPalette.Primary.G, CrimsonReiatsuPalette.Primary.B, a);
            }
        }

        if (_impactTorusRing is not null && _impactTorusMat is not null)
        {
            bool visible = ringAge >= 0.0f && ringAge <= 0.78f;
            _impactTorusRing.Visible = visible;
            if (visible)
            {
                float u = VfxKit.Clamp01(ringAge / 0.78f);
                float s = Mathf.Lerp(0.45f, 2.55f, VfxKit.EaseOutCubic(u));
                _impactTorusRing.Scale = new Vector3(s, 0.32f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.25f, 1.0f, u);
                _impactTorusMat.AlbedoColor = new Color(ScarletGoldPalette.Primary.R, ScarletGoldPalette.Primary.G, ScarletGoldPalette.Primary.B, a);
            }
        }

        // Deterministic rock debris trajectories clamped above floor level
        const float gravity = 11.5f;
        for (int i = 0; i < _rockShards.Count; i++)
        {
            RockShardSpec shard = _rockShards[i];
            float age = t - ImpactTime;
            if (age < 0.0f || age > 0.92f)
            {
                shard.Node.Visible = false;
                continue;
            }

            Vector3 pos = shard.Origin + shard.Velocity * age + Vector3.Down * (0.5f * gravity * age * age);
            pos.Y = Mathf.Max(_targetPos.Y + 0.06f, pos.Y);
            float fade = 1.0f - VfxKit.SmoothStep(0.55f, 0.92f, age);

            shard.Node.Visible = fade > 0.02f;
            shard.Node.Position = pos;
            shard.Node.Basis = new Basis(shard.SpinAxis, shard.SpinRate * age);
            shard.Node.Scale = Vector3.One * (shard.BaseScale * fade);
        }
    }

    private void UpdateLights(float t)
    {
        if (_casterLight is not null)
        {
            float env = VfxKit.Span(t, 0.0f, Phase1End + 0.45f, 0.16f);
            _casterLight.LightEnergy = Mathf.Min(4.2f, 2.8f * env);
        }

        if (_impactLight is not null)
        {
            float env = VfxKit.Bell(t - (ImpactTime - 0.04f), 0.08f, 0.42f);
            _impactLight.LightEnergy = Mathf.Min(4.2f, 3.8f * env);
        }
    }

    private static Basis SafeLookAt(Vector3 forward, Vector3? preferredUp = null)
    {
        Vector3 dir = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
        Vector3 up = preferredUp.HasValue && preferredUp.Value.LengthSquared() > 1e-6f
            ? preferredUp.Value.Normalized()
            : Vector3.Up;

        if (Mathf.Abs(dir.Dot(up)) > 0.985f)
        {
            up = Mathf.Abs(dir.Dot(Vector3.Forward)) < 0.95f ? Vector3.Forward : Vector3.Right;
        }

        return Basis.LookingAt(dir, up);
    }
}
