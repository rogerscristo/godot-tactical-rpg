using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Final Getsuga Tensho VFX — Mugetsu:
/// Phase 1 (0.0-0.75s): pitch-black vertical spiritual veil rises around CasterPos, wrapped in
/// smoky indigo-violet &amp; crimson-black rim ribbons and drifting black soot puffs.
/// Phase 2 (0.75-1.95s): a towering obsidian-black sky-cleaving slash wall (crossed vertical
/// pitch-black slash arcs + tall dark monolith blade ribbon, ~4.2m) sweeps straight from
/// CasterPos through TargetPos and across the AoE line, bordered by thin violet-indigo &amp;
/// blood-crimson outer edge ribbons, carving a black-violet void trench across the floor.
/// Phase 3 (1.95-2.65s): obsidian curtain breaks upward into dissolving black smoke wisps and
/// fading indigo rings.
/// </summary>
[VfxSpell("mugetsu")]
public sealed partial class MugetsuVfx : VfxBaseEffect
{
    private const int VeilRibbonCount = 4;
    private const int VeilRibbonSamples = 14;
    private const int SootPuffCount = 7;
    private const int EdgeRibbonSamples = 14;
    private const int TrenchSamples = 16;
    private const int FadingRingCount = 3;

    private const float Phase2Start = 0.75f;
    private const float Phase3Start = 1.95f;

    private static readonly Color PitchBlackColor = new(0.014f, 0.008f, 0.022f, 1.0f);
    private static readonly Color SootBodyColor = new(0.04f, 0.025f, 0.055f, 1.0f);

    private static readonly VfxPalette IndigoRimPalette = new(
        Core: new Color(0.84f, 0.70f, 1.00f, 1.0f),
        Primary: new Color(0.44f, 0.22f, 0.96f, 1.0f),
        Secondary: new Color(0.14f, 0.05f, 0.42f, 1.0f),
        DarkAccent: new Color(0.02f, 0.01f, 0.04f, 1.0f),
        LightColor: new Color(0.54f, 0.34f, 1.00f, 1.0f));

    private static readonly VfxPalette CrimsonBlackPalette = new(
        Core: new Color(0.98f, 0.56f, 0.64f, 1.0f),
        Primary: new Color(0.76f, 0.08f, 0.18f, 1.0f),
        Secondary: new Color(0.18f, 0.02f, 0.05f, 1.0f),
        DarkAccent: new Color(0.02f, 0.008f, 0.015f, 1.0f),
        LightColor: new Color(0.86f, 0.16f, 0.26f, 1.0f));

    private static readonly VfxPalette VoidTrenchPalette = new(
        Core: new Color(0.62f, 0.36f, 0.98f, 1.0f),
        Primary: new Color(0.32f, 0.12f, 0.72f, 1.0f),
        Secondary: new Color(0.08f, 0.02f, 0.18f, 1.0f),
        DarkAccent: new Color(0.012f, 0.006f, 0.020f, 1.0f),
        LightColor: new Color(0.48f, 0.24f, 0.88f, 1.0f));

    private sealed class SootPuffSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float BaseHeight { get; init; }
        public required float BaseScale { get; init; }
        public required float Phase { get; init; }
    }

    private sealed class VeilRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required float BaseAngle { get; init; }
        public required float HeightBias { get; init; }
    }

    private readonly List<VeilRibbonSpec> _veilRibbons = new();
    private readonly List<SootPuffSpec> _casterSootPuffs = new();
    private readonly List<SootPuffSpec> _dissolveSmokeWisps = new();
    private readonly List<MeshInstance3D> _trenchMarks = new();
    private readonly List<MeshInstance3D> _fadingIndigoRings = new();

    private readonly Vector3[] _veilBuffer = new Vector3[VeilRibbonSamples];
    private readonly Vector3[] _leadingEdgeBuffer = new Vector3[EdgeRibbonSamples];
    private readonly Vector3[] _trailingEdgeBuffer = new Vector3[EdgeRibbonSamples];
    private readonly Vector3[] _trenchBuffer = new Vector3[TrenchSamples];

    private float _scale;
    private float _targetDist;
    private float _sweepDist;
    private Vector3 _forward;
    private Vector3 _right;
    private float _attackYaw;

    // Phase 1: Pitch-black veil & rim shells around CasterPos
    private MeshInstance3D? _veilDarkCore;
    private StandardMaterial3D? _veilDarkMat;
    private MeshInstance3D? _veilIndigoRim;
    private MeshInstance3D? _veilCrimsonRim;
    private MeshInstance3D? _casterVoidMark;

    // Phase 2: Sky-cleaving obsidian slash wall & void trench
    private Node3D? _wallPivot;
    private MeshInstance3D? _wallSlashBlackMain;
    private MeshInstance3D? _wallSlashBlackCross;
    private StandardMaterial3D? _wallSlashBlackMat;
    private MeshInstance3D? _wallSlashIndigoRim;
    private MeshInstance3D? _wallSlashCrimsonRim;

    private MeshInstance3D? _monolithBladeCore;
    private StandardMaterial3D? _monolithBladeMat;
    private MeshInstance3D? _monolithEdgeIndigo;
    private MeshInstance3D? _monolithEdgeCrimson;

    private MeshInstance3D? _floorTrenchCore;
    private StandardMaterial3D? _floorTrenchCoreMat;
    private MeshInstance3D? _floorTrenchBorder;

    private CpuParticles3D? _casterSootParticles;
    private CpuParticles3D? _darkInkSparks;
    private CpuParticles3D? _dissolveWispParticles;
    private OmniLight3D? _indigoLight;
    private OmniLight3D? _crimsonLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _targetDist = flatDiff.Length();
        _forward = _targetDist > 0.04f ? flatDiff / _targetDist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);
        _attackYaw = Mathf.Atan2(_forward.X, -_forward.Z);

        float maxProj = _targetDist;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 delta = points[i] - Context.CasterPos;
            float proj = delta.X * _forward.X + delta.Z * _forward.Z;
            if (proj > maxProj)
            {
                maxProj = proj;
            }
        }
        _sweepDist = Mathf.Max(maxProj + 1.85f * _scale, 4.8f * _scale);

        SetupPhase1Veil();
        SetupPhase2SlashWall();
        SetupPhase2FloorTrench();
        SetupPhase3WispsAndRings();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Dark floating ink sparks (mix-blended, additive: false)
        CpuParticles3D inkBurst = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.95f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.36f * _scale,
            startColor: new Color(0.03f, 0.015f, 0.04f, 0.94f),
            endColor: new Color(0.24f, 0.10f, 0.48f, 0.0f),
            gravity: new Vector3(0.0f, 0.75f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(inkBurst);
        inkBurst.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        AddChild(inkBurst);

        // Crisp indigo-violet & crimson rim glints along the cleave line
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            CpuParticles3D inkTile = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.78f,
                speedMin: 1.0f * _scale,
                speedMax: 3.2f * _scale,
                scaleMin: 0.12f * _scale,
                scaleMax: 0.28f * _scale,
                startColor: new Color(0.04f, 0.02f, 0.06f, 0.92f),
                endColor: new Color(0.45f, 0.10f, 0.25f, 0.0f),
                gravity: new Vector3(0.0f, 0.55f, 0.0f),
                spread: 140.0f,
                starSprite: false,
                additive: false);
            ApplySmokeTexture(inkTile);
            inkTile.Position = points[i] + Vector3.Up * (0.45f * _scale);
            AddChild(inkTile);

            CpuParticles3D edgeGlint = VfxPrimitives.CreateParticleBurst(
                count: 8,
                lifetime: 0.52f,
                speedMin: 1.4f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: i % 2 == 0 ? IndigoRimPalette.Primary : CrimsonBlackPalette.Primary,
                endColor: VoidTrenchPalette.Secondary,
                gravity: new Vector3(0.0f, 0.9f, 0.0f),
                spread: 130.0f,
                starSprite: true,
                additive: true);
            edgeGlint.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(edgeGlint);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1Veil(t);
        UpdatePhase2SlashWall(t);
        UpdatePhase2FloorTrench(t);
        UpdatePhase3Dissolve(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupPhase1Veil()
    {
        float veilHeight = 3.55f * _scale;

        _veilDarkMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, IndigoRimPalette.Primary, alpha: 0.96f);
        _veilDarkMat.RenderPriority = 2;
        _veilDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _veilDarkCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.88f * _scale,
            bottomRadius: 1.12f * _scale,
            height: veilHeight,
            palette: VoidTrenchPalette,
            emission: 0.2f);
        _veilDarkCore.MaterialOverride = _veilDarkMat;
        _veilDarkCore.Position = Context.CasterPos + Vector3.Up * (veilHeight * 0.5f);
        _veilDarkCore.Visible = false;
        AddChild(_veilDarkCore);

        // Outer hollow-center indigo-violet & crimson-black spiritual pressure frames (RenderPriority = 1)
        _veilIndigoRim = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.16f * _scale,
            bottomRadius: 1.38f * _scale,
            height: veilHeight * 1.04f,
            palette: IndigoRimPalette,
            emission: 1.65f,
            scroll: new Vector2(0.85f, -2.6f));
        if (_veilIndigoRim.MaterialOverride is Material indMat)
        {
            indMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_veilIndigoRim, "hollow_center", 0.90f);
        VfxPrimitives.SetShaderParam(_veilIndigoRim, "fresnel_power", 2.4f);
        _veilIndigoRim.Position = Context.CasterPos + Vector3.Up * (veilHeight * 0.52f);
        _veilIndigoRim.Visible = false;
        AddChild(_veilIndigoRim);

        _veilCrimsonRim = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.24f * _scale,
            bottomRadius: 1.44f * _scale,
            height: veilHeight * 0.96f,
            palette: CrimsonBlackPalette,
            emission: 1.50f,
            scroll: new Vector2(-1.1f, -3.1f));
        if (_veilCrimsonRim.MaterialOverride is Material crimMat)
        {
            crimMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_veilCrimsonRim, "hollow_center", 0.90f);
        VfxPrimitives.SetShaderParam(_veilCrimsonRim, "fresnel_power", 2.8f);
        _veilCrimsonRim.Position = Context.CasterPos + Vector3.Up * (veilHeight * 0.48f);
        _veilCrimsonRim.Visible = false;
        AddChild(_veilCrimsonRim);

        _casterVoidMark = VfxPrimitives.CreateGroundMark(2.25f * _scale, VoidTrenchPalette, patternType: 5, emission: 1.55f);
        _casterVoidMark.Position = Context.CasterPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterVoidMark, "progress", 0.0f);
        _casterVoidMark.Visible = false;
        AddChild(_casterVoidMark);

        // 4 smoky indigo-violet & crimson-black rim ribbons spiralling around the dark veil
        _veilRibbons.Clear();
        for (int i = 0; i < VeilRibbonCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? IndigoRimPalette : CrimsonBlackPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.75f, jitterAmp: 0.09f);
            if (ribbon.MaterialOverride is Material ribMat)
            {
                ribMat.RenderPriority = 1;
            }
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 4.8f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _veilRibbons.Add(new VeilRibbonSpec
            {
                Node = ribbon,
                BaseAngle = (i / (float)VeilRibbonCount) * Mathf.Tau,
                HeightBias = 0.85f + 0.25f * VfxKit.Hash(i, 11, 29)
            });
        }

        // Drifting black soot puffs (CreateSmokePuffMaterial, mix-blended)
        _casterSootPuffs.Clear();
        for (int i = 0; i < SootPuffCount; i++)
        {
            Color rim = i % 2 == 0 ? IndigoRimPalette.Primary * 0.55f : CrimsonBlackPalette.Primary * 0.55f;
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(SootBodyColor, rim, alpha: 0.84f);
            SphereMesh sphere = new()
            {
                Radius = 0.42f * _scale,
                Height = 0.78f * _scale,
                RadialSegments = 16,
                Rings = 10
            };

            MeshInstance3D puff = new()
            {
                Mesh = sphere,
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _casterSootPuffs.Add(new SootPuffSpec
            {
                Node = puff,
                Material = puffMat,
                BaseAngle = (i / (float)SootPuffCount) * Mathf.Tau + 0.3f,
                Radius = Mathf.Lerp(0.85f, 1.55f, VfxKit.Hash(i, 17, 43)) * _scale,
                BaseHeight = Mathf.Lerp(0.28f, 1.65f, VfxKit.Hash(i, 31, 59)) * _scale,
                BaseScale = Mathf.Lerp(0.75f, 1.25f, VfxKit.Hash(i, 71, 13)),
                Phase = VfxKit.Hash(i, 83, 19) * Mathf.Tau
            });
        }
    }

    private void SetupPhase2SlashWall()
    {
        _wallPivot = new Node3D
        {
            Position = Context.CasterPos,
            Visible = false
        };
        AddChild(_wallPivot);

        // Tall dark monolith blade ribbon (height ~ 4.2m inside Y=0..4.5f)
        _monolithBladeMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, IndigoRimPalette.Primary, alpha: 0.96f);
        _monolithBladeMat.RenderPriority = 2;
        _monolithBladeMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _monolithBladeCore = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = _monolithBladeMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_monolithBladeCore);

        // Thin vivid violet-indigo & blood-crimson outer edge ribbons bordering the monolith wall
        _monolithEdgeIndigo = VfxPrimitives.CreateDynamicRibbon(IndigoRimPalette, emission: 1.80f, jitterAmp: 0.05f);
        if (_monolithEdgeIndigo.MaterialOverride is Material edgeIndMat)
        {
            edgeIndMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_monolithEdgeIndigo, "core_width", 0.24f);
        VfxPrimitives.SetShaderParam(_monolithEdgeIndigo, "fade_ends", 0.08f);
        _monolithEdgeIndigo.Visible = false;
        AddChild(_monolithEdgeIndigo);

        _monolithEdgeCrimson = VfxPrimitives.CreateDynamicRibbon(CrimsonBlackPalette, emission: 1.78f, jitterAmp: 0.06f);
        if (_monolithEdgeCrimson.MaterialOverride is Material edgeCrimMat)
        {
            edgeCrimMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_monolithEdgeCrimson, "core_width", 0.22f);
        VfxPrimitives.SetShaderParam(_monolithEdgeCrimson, "fade_ends", 0.08f);
        _monolithEdgeCrimson.Visible = false;
        AddChild(_monolithEdgeCrimson);

        // Crossed vertical pitch-black slash arcs oriented vertically along the sweep plane
        _wallSlashBlackMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, CrimsonBlackPalette.Primary, alpha: 0.96f);
        _wallSlashBlackMat.RenderPriority = 2;
        _wallSlashBlackMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        // Vertical orientation: CreateSlashArc lies in XZ with arc centered around -Z (Forward).
        // Rotating +90 deg around Z places the arc plane vertically along YZ (facing _forward = -Z).
        Basis verticalArcBasis = new Basis(Vector3.Forward, Mathf.Pi * 0.5f);
        Basis crossArcBasis = new Basis(Vector3.Forward, Mathf.Pi * 0.5f) * new Basis(Vector3.Up, 0.34f);

        _wallSlashBlackMain = VfxPrimitives.CreateSlashArc(
            radius: 1.95f * _scale,
            arcAngleDeg: 146.0f,
            thickness: 1.05f * _scale,
            palette: VoidTrenchPalette,
            emission: 0.0f);
        _wallSlashBlackMain.MaterialOverride = _wallSlashBlackMat;
        _wallSlashBlackMain.Transform = new Transform3D(verticalArcBasis, Vector3.Up * (2.10f * _scale));
        _wallPivot.AddChild(_wallSlashBlackMain);

        _wallSlashBlackCross = VfxPrimitives.CreateSlashArc(
            radius: 1.82f * _scale,
            arcAngleDeg: 132.0f,
            thickness: 0.88f * _scale,
            palette: VoidTrenchPalette,
            emission: 0.0f);
        _wallSlashBlackCross.MaterialOverride = _wallSlashBlackMat;
        _wallSlashBlackCross.Transform = new Transform3D(crossArcBasis, Vector3.Up * (2.05f * _scale));
        _wallPivot.AddChild(_wallSlashBlackCross);

        // Outer framing additive slash rims (RenderPriority = 1, emission <= 1.8f)
        _wallSlashIndigoRim = VfxPrimitives.CreateSlashArc(
            radius: 2.04f * _scale,
            arcAngleDeg: 158.0f,
            thickness: 1.24f * _scale,
            palette: IndigoRimPalette,
            emission: 1.75f);
        if (_wallSlashIndigoRim.MaterialOverride is Material indSlashMat)
        {
            indSlashMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_wallSlashIndigoRim, "trail_length", 0.65f);
        _wallSlashIndigoRim.Transform = new Transform3D(verticalArcBasis, Vector3.Up * (2.10f * _scale));
        _wallPivot.AddChild(_wallSlashIndigoRim);

        _wallSlashCrimsonRim = VfxPrimitives.CreateSlashArc(
            radius: 1.96f * _scale,
            arcAngleDeg: 148.0f,
            thickness: 1.06f * _scale,
            palette: CrimsonBlackPalette,
            emission: 1.70f);
        if (_wallSlashCrimsonRim.MaterialOverride is Material crimSlashMat)
        {
            crimSlashMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_wallSlashCrimsonRim, "trail_length", 0.62f);
        _wallSlashCrimsonRim.Transform = new Transform3D(crossArcBasis, Vector3.Up * (2.05f * _scale));
        _wallPivot.AddChild(_wallSlashCrimsonRim);
    }

    private void SetupPhase2FloorTrench()
    {
        _floorTrenchCoreMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, IndigoRimPalette.Primary, alpha: 0.96f);
        _floorTrenchCoreMat.RenderPriority = 2;
        _floorTrenchCoreMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _floorTrenchCore = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = _floorTrenchCoreMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_floorTrenchCore);

        _floorTrenchBorder = VfxPrimitives.CreateDynamicRibbon(VoidTrenchPalette, emission: 1.75f, jitterAmp: 0.05f);
        if (_floorTrenchBorder.MaterialOverride is Material borderMat)
        {
            borderMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_floorTrenchBorder, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_floorTrenchBorder, "fade_ends", 0.06f);
        _floorTrenchBorder.Visible = false;
        AddChild(_floorTrenchBorder);

        // Black-violet void trench ground marks (patternType = 5) along the line and AoE tiles
        _trenchMarks.Clear();
        const int lineSamples = 4;
        for (int i = 0; i < lineSamples; i++)
        {
            float frac = (i + 1) / (float)(lineSamples + 0.5f);
            Vector3 pos = Context.CasterPos + _forward * (_sweepDist * frac);
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(1.75f * _scale, VoidTrenchPalette, patternType: 5, emission: 1.65f);
            mark.Position = new Vector3(pos.X, 0.048f, pos.Z);
            mark.Visible = false;
            AddChild(mark);
            _trenchMarks.Add(mark);
        }

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            MeshInstance3D aoeMark = VfxPrimitives.CreateGroundMark(1.55f * _scale, VoidTrenchPalette, patternType: 5, emission: 1.55f);
            aoeMark.Position = impactPoints[i] + new Vector3(0.0f, 0.049f, 0.0f);
            aoeMark.Visible = false;
            AddChild(aoeMark);
            _trenchMarks.Add(aoeMark);
        }
    }

    private void SetupPhase3WispsAndRings()
    {
        _dissolveSmokeWisps.Clear();
        for (int i = 0; i < 8; i++)
        {
            Color rim = i % 2 == 0 ? IndigoRimPalette.Primary * 0.50f : CrimsonBlackPalette.Primary * 0.45f;
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(SootBodyColor, rim, alpha: 0.80f);
            SphereMesh sphere = new()
            {
                Radius = 0.50f * _scale,
                Height = 0.96f * _scale,
                RadialSegments = 14,
                Rings = 10
            };

            MeshInstance3D puff = new()
            {
                Mesh = sphere,
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _dissolveSmokeWisps.Add(new SootPuffSpec
            {
                Node = puff,
                Material = puffMat,
                BaseAngle = (i / 8.0f) * Mathf.Tau,
                Radius = Mathf.Lerp(0.45f, 1.85f, VfxKit.Hash(i, 19, 37)) * _scale,
                BaseHeight = Mathf.Lerp(0.55f, 2.25f, VfxKit.Hash(i, 41, 61)) * _scale,
                BaseScale = Mathf.Lerp(0.85f, 1.45f, VfxKit.Hash(i, 53, 73)),
                Phase = VfxKit.Hash(i, 23, 89) * Mathf.Tau
            });
        }

        _fadingIndigoRings.Clear();
        for (int i = 0; i < FadingRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.55f * _scale,
                0.98f * _scale,
                IndigoRimPalette,
                emission: 1.55f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.14f + i * 0.55f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _fadingIndigoRings.Add(ring);
        }
    }

    private void SetupParticlesAndLights()
    {
        _casterSootParticles = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.72f,
            speedMin: 0.6f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: new Color(0.03f, 0.015f, 0.04f, 0.90f),
            endColor: new Color(0.22f, 0.10f, 0.44f, 0.0f),
            gravity: new Vector3(0.0f, 1.6f, 0.0f),
            direction: Vector3.Up,
            spread: 45.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_casterSootParticles);
        _casterSootParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _casterSootParticles.EmissionRingRadius = 1.25f * _scale;
        _casterSootParticles.EmissionRingInnerRadius = 0.45f * _scale;
        _casterSootParticles.Position = Context.CasterPos + Vector3.Up * (0.20f * _scale);
        _casterSootParticles.Emitting = false;
        AddChild(_casterSootParticles);

        _darkInkSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.75f,
            speedMin: 0.7f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: new Color(0.025f, 0.01f, 0.035f, 0.92f),
            endColor: new Color(0.32f, 0.12f, 0.56f, 0.0f),
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_darkInkSparks);
        _darkInkSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _darkInkSparks.EmissionBoxExtents = new Vector3(0.45f * _scale, 1.6f * _scale, 0.45f * _scale);
        _darkInkSparks.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        _darkInkSparks.Emitting = false;
        AddChild(_darkInkSparks);

        _dissolveWispParticles = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.85f,
            speedMin: 0.5f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.36f * _scale,
            startColor: new Color(0.04f, 0.02f, 0.06f, 0.85f),
            endColor: new Color(0.18f, 0.08f, 0.36f, 0.0f),
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_dissolveWispParticles);
        _dissolveWispParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _dissolveWispParticles.EmissionRingRadius = 1.6f * _scale;
        _dissolveWispParticles.EmissionRingInnerRadius = 0.25f * _scale;
        _dissolveWispParticles.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        _dissolveWispParticles.Emitting = false;
        AddChild(_dissolveWispParticles);

        _indigoLight = VfxPrimitives.CreateDynamicLight(IndigoRimPalette.LightColor, energy: 0.0f, range: 10.5f * _scale);
        _indigoLight.Position = Context.CasterPos + Vector3.Up * (1.8f * _scale);
        AddChild(_indigoLight);

        _crimsonLight = VfxPrimitives.CreateDynamicLight(CrimsonBlackPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _crimsonLight.Position = Context.TargetPos + Vector3.Up * (1.6f * _scale);
        AddChild(_crimsonLight);
    }

    private void UpdatePhase1Veil(float t)
    {
        float enter = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.26f));
        float exit = 1.0f - VfxKit.SmoothStep(Phase2Start - 0.06f, Phase2Start + 0.16f, t);
        bool active = t <= Phase2Start + 0.16f && exit > 0.01f;

        if (_veilDarkCore is not null && _veilDarkMat is not null)
        {
            _veilDarkCore.Visible = active;
            if (active)
            {
                float hScale = Mathf.Lerp(0.18f, 1.05f, enter);
                float rPulse = 1.0f + 0.06f * Mathf.Sin(t * 22.0f);
                _veilDarkCore.Scale = new Vector3(enter * rPulse, hScale, enter * rPulse);
                _veilDarkCore.Position = Context.CasterPos + Vector3.Up * (3.55f * _scale * 0.5f * hScale);
                _veilDarkMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * exit);
            }
        }

        if (_veilIndigoRim is not null)
        {
            _veilIndigoRim.Visible = active;
            if (active)
            {
                float hScale = Mathf.Lerp(0.18f, 1.06f, enter);
                _veilIndigoRim.Scale = new Vector3(enter, hScale, enter);
                _veilIndigoRim.Position = Context.CasterPos + Vector3.Up * (3.55f * _scale * 0.52f * hScale);
                _veilIndigoRim.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
                VfxPrimitives.SetShaderParam(_veilIndigoRim, "alpha_scale", 0.92f * exit);
            }
        }

        if (_veilCrimsonRim is not null)
        {
            _veilCrimsonRim.Visible = active;
            if (active)
            {
                float hScale = Mathf.Lerp(0.16f, 1.04f, enter);
                _veilCrimsonRim.Scale = new Vector3(enter, hScale, enter);
                _veilCrimsonRim.Position = Context.CasterPos + Vector3.Up * (3.55f * _scale * 0.48f * hScale);
                _veilCrimsonRim.Rotation = new Vector3(0.0f, -t * 3.0f, 0.0f);
                VfxPrimitives.SetShaderParam(_veilCrimsonRim, "alpha_scale", 0.86f * exit);
            }
        }

        if (_casterVoidMark is not null)
        {
            float markFade = 1.0f - VfxKit.SmoothStep(1.45f, Phase3Start + 0.15f, t);
            _casterVoidMark.Visible = markFade > 0.01f;
            VfxPrimitives.SetShaderParam(_casterVoidMark, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f)));
            VfxPrimitives.SetShaderParam(_casterVoidMark, "fade", markFade);
        }

        for (int i = 0; i < _veilRibbons.Count; i++)
        {
            VeilRibbonSpec spec = _veilRibbons[i];
            if (!active)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float spin = spec.BaseAngle + t * 4.4f;
            for (int s = 0; s < VeilRibbonSamples; s++)
            {
                float u = s / (float)(VeilRibbonSamples - 1);
                float angle = spin + u * Mathf.Tau * 1.1f;
                float r = Mathf.Lerp(1.36f, 0.92f, u) * _scale * enter;
                float y = (0.08f + u * 3.65f * spec.HeightBias * enter) * _scale;
                _veilBuffer[s] = Context.CasterPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }
            VfxPrimitives.UpdateRibbon(spec.Node, _veilBuffer, 0.22f * _scale * exit, 0.06f * _scale * exit);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", exit * 0.95f);
        }

        for (int i = 0; i < _casterSootPuffs.Count; i++)
        {
            SootPuffSpec puff = _casterSootPuffs[i];
            if (!active)
            {
                puff.Node.Visible = false;
                continue;
            }

            puff.Node.Visible = true;
            float cycle = (t * 0.85f + puff.Phase / Mathf.Tau) % 1.0f;
            float angle = puff.BaseAngle + t * 1.4f;
            float r = puff.Radius * (0.75f + 0.35f * cycle);
            float y = Mathf.Min(puff.BaseHeight + cycle * 1.35f * _scale, 3.8f * _scale);
            puff.Node.Position = Context.CasterPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            float puffAlpha = exit * Mathf.Sin(Mathf.Pi * cycle) * 0.86f;
            puff.Node.Scale = Vector3.One * (puff.BaseScale * (0.65f + 0.55f * cycle));
            puff.Material.AlbedoColor = new Color(SootBodyColor.R, SootBodyColor.G, SootBodyColor.B, puffAlpha);
        }
    }

    private void UpdatePhase2SlashWall(float t)
    {
        if (_wallPivot is null || _monolithBladeCore is null || _monolithBladeMat is null || _wallSlashBlackMat is null)
        {
            return;
        }

        if (t < Phase2Start)
        {
            _wallPivot.Visible = false;
            _monolithBladeCore.Visible = false;
            if (_monolithEdgeIndigo is not null) _monolithEdgeIndigo.Visible = false;
            if (_monolithEdgeCrimson is not null) _monolithEdgeCrimson.Visible = false;
            return;
        }

        float sweepU = VfxKit.Clamp01((t - Phase2Start) / 0.88f);
        float sweepEased = 0.35f * sweepU + 0.65f * VfxKit.EaseOutCubic(sweepU);
        float currentDist = Mathf.Lerp(0.35f * _scale, _sweepDist, sweepEased);

        float enter = VfxKit.SmoothStep(Phase2Start, Phase2Start + 0.09f, t);
        float breakUpU = VfxKit.SmoothStep(Phase3Start, Phase3Start + 0.45f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(Phase3Start + 0.10f, Phase3Start + 0.50f, t);
        float alpha = enter * fadeOut;

        if (alpha <= 0.01f)
        {
            _wallPivot.Visible = false;
            _monolithBladeCore.Visible = false;
            if (_monolithEdgeIndigo is not null) _monolithEdgeIndigo.Visible = false;
            if (_monolithEdgeCrimson is not null) _monolithEdgeCrimson.Visible = false;
            return;
        }

        // Sweep wall center along CasterPos -> TargetPos -> AoE line; lift upward slightly in Phase 3 breakup
        Vector3 wallPos = Context.CasterPos + _forward * currentDist + Vector3.Up * (breakUpU * 0.65f * _scale);
        _wallPivot.Visible = true;
        _wallPivot.Position = wallPos;
        _wallPivot.Rotation = new Vector3(0.0f, _attackYaw, 0.0f);
        _wallPivot.Scale = new Vector3(1.0f, 1.0f - breakUpU * 0.28f, 1.0f);

        _wallSlashBlackMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * alpha);
        float arcSweep = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - Phase2Start) / 0.34f));
        float rimProgress = Mathf.Lerp(0.35f, 0.88f, arcSweep);
        VfxPrimitives.SetShaderParam(_wallSlashIndigoRim, "progress", rimProgress);
        VfxPrimitives.SetShaderParam(_wallSlashIndigoRim, "alpha_scale", alpha * 0.92f);
        VfxPrimitives.SetShaderParam(_wallSlashCrimsonRim, "progress", rimProgress);
        VfxPrimitives.SetShaderParam(_wallSlashCrimsonRim, "alpha_scale", alpha * 0.88f);

        // Tall dark monolith blade ribbon (~4.2m inside Y=0..4.5f) with sweeping profile
        _monolithBladeCore.Visible = true;
        _monolithBladeMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * alpha);

        float wallHeight = Mathf.Lerp(1.6f, 4.25f, enter) * (1.0f - breakUpU * 0.35f) * _scale;
        float wallLength = Mathf.Lerp(0.9f, 2.35f, Mathf.Sin(Mathf.Pi * Mathf.Clamp(sweepU, 0.08f, 0.92f))) * _scale;
        float baseLift = (0.06f + breakUpU * 0.95f) * _scale;

        RebuildMonolithBladeMesh(_monolithBladeCore, wallPos, wallHeight, wallLength, baseLift, alpha);

        // Bordering thin vivid violet-indigo (leading edge) & blood-crimson (trailing spine) ribbons
        if (_monolithEdgeIndigo is not null)
        {
            _monolithEdgeIndigo.Visible = true;
            for (int i = 0; i < EdgeRibbonSamples; i++)
            {
                float u = i / (float)(EdgeRibbonSamples - 1);
                float y = baseLift + u * wallHeight;
                float curve = Mathf.Sin(Mathf.Pi * u) * (0.48f * _scale);
                float flutter = Mathf.Sin(u * 9.0f - t * 14.0f) * 0.05f * _scale;
                _leadingEdgeBuffer[i] = wallPos + _forward * (curve + 0.08f * _scale) + _right * flutter + Vector3.Up * y;
            }
            VfxPrimitives.UpdateRibbon(_monolithEdgeIndigo, _leadingEdgeBuffer, 0.10f * _scale * alpha, 0.22f * _scale * alpha);
            VfxPrimitives.SetShaderParam(_monolithEdgeIndigo, "alpha_scale", alpha * 0.95f);
        }

        if (_monolithEdgeCrimson is not null)
        {
            _monolithEdgeCrimson.Visible = true;
            for (int i = 0; i < EdgeRibbonSamples; i++)
            {
                float u = i / (float)(EdgeRibbonSamples - 1);
                float y = baseLift + u * wallHeight * 0.96f;
                float backOffset = -wallLength * (0.55f + 0.45f * Mathf.Sin(Mathf.Pi * u));
                float flutter = Mathf.Cos(u * 8.0f - t * 12.0f) * 0.06f * _scale;
                _trailingEdgeBuffer[i] = wallPos + _forward * backOffset + _right * flutter + Vector3.Up * y;
            }
            VfxPrimitives.UpdateRibbon(_monolithEdgeCrimson, _trailingEdgeBuffer, 0.16f * _scale * alpha, 0.08f * _scale * alpha);
            VfxPrimitives.SetShaderParam(_monolithEdgeCrimson, "alpha_scale", alpha * 0.90f);
        }
    }

    private void RebuildMonolithBladeMesh(
        MeshInstance3D meshNode,
        Vector3 wallPos,
        float wallHeight,
        float wallLength,
        float baseLift,
        float alpha)
    {
        if (meshNode.Mesh is not ImmediateMesh imm)
        {
            return;
        }

        imm.ClearSurfaces();
        const int slices = 12;

        // Vertical obsidian blade curtain + slight perpendicular fin for 3D solidity from all camera angles
        for (int pass = 0; pass < 2; pass++)
        {
            imm.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            float lateralHalf = pass == 0 ? 0.0f : 0.16f * _scale;
            for (int i = 0; i <= slices; i++)
            {
                float u = i / (float)slices;
                float y = baseLift + u * wallHeight;
                float belly = Mathf.Sin(Mathf.Pi * Mathf.Clamp(u, 0.04f, 0.98f));
                float frontShift = belly * (0.44f * _scale);
                float backShift = -wallLength * (0.38f + 0.62f * belly);

                Vector3 frontPt = pass == 0
                    ? wallPos + _forward * frontShift + Vector3.Up * y
                    : wallPos + _forward * (frontShift * 0.65f) - _right * (lateralHalf * belly) + Vector3.Up * y;
                Vector3 backPt = pass == 0
                    ? wallPos + _forward * backShift + Vector3.Up * y
                    : wallPos + _forward * (frontShift * 0.65f) + _right * (lateralHalf * belly) + Vector3.Up * y;

                Color col = new(1.0f, 1.0f, 1.0f, alpha);
                imm.SurfaceSetColor(col);
                imm.SurfaceSetUV(new Vector2(0.0f, u));
                imm.SurfaceAddVertex(frontPt);

                imm.SurfaceSetColor(col);
                imm.SurfaceSetUV(new Vector2(1.0f, u));
                imm.SurfaceAddVertex(backPt);
            }
            imm.SurfaceEnd();
        }
    }

    private void UpdatePhase2FloorTrench(float t)
    {
        if (t < Phase2Start + 0.04f)
        {
            if (_floorTrenchCore is not null) _floorTrenchCore.Visible = false;
            if (_floorTrenchBorder is not null) _floorTrenchBorder.Visible = false;
            for (int i = 0; i < _trenchMarks.Count; i++)
            {
                _trenchMarks[i].Visible = false;
            }
            return;
        }

        float carveU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - Phase2Start) / 0.62f));
        float fade = 1.0f - VfxKit.SmoothStep(1.88f, Duration, t);

        if (_floorTrenchCore is not null && _floorTrenchCoreMat is not null && _floorTrenchBorder is not null)
        {
            bool showTrench = fade > 0.01f;
            _floorTrenchCore.Visible = showTrench;
            _floorTrenchBorder.Visible = showTrench;
            if (showTrench)
            {
                float currentLen = Mathf.Lerp(0.4f * _scale, _sweepDist, carveU);
                for (int i = 0; i < TrenchSamples; i++)
                {
                    float u = i / (float)(TrenchSamples - 1);
                    float jag = Mathf.Sin(u * 15.0f) * 0.06f * _scale;
                    _trenchBuffer[i] = Context.CasterPos
                        + _forward * (currentLen * u)
                        + _right * jag
                        + new Vector3(0.0f, 0.055f, 0.0f);
                }

                // Mix-blended obsidian trench floor gash (RenderPriority = 2)
                RebuildFloorTrenchQuad(_floorTrenchCore, _trenchBuffer, 0.44f * _scale * fade);
                _floorTrenchCoreMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * fade);

                // Outer indigo-violet trench border ribbon (RenderPriority = 1)
                VfxPrimitives.UpdateRibbon(_floorTrenchBorder, _trenchBuffer, 0.72f * _scale * fade, 0.62f * _scale * fade, Vector3.Up * 10.0f);
                VfxPrimitives.SetShaderParam(_floorTrenchBorder, "alpha_scale", fade * 0.88f);
            }
        }

        for (int i = 0; i < _trenchMarks.Count; i++)
        {
            MeshInstance3D mark = _trenchMarks[i];
            float delay = i < 4 ? Phase2Start + i * 0.10f : ImpactTime + (i - 4) * 0.03f;
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - delay) / 0.35f));
            bool visible = t >= delay && fade > 0.01f;
            mark.Visible = visible;
            if (visible)
            {
                VfxPrimitives.SetShaderParam(mark, "progress", prog);
                VfxPrimitives.SetShaderParam(mark, "fade", fade);
            }
        }
    }

    private void RebuildFloorTrenchQuad(MeshInstance3D meshNode, ReadOnlySpan<Vector3> pts, float halfWidth)
    {
        if (meshNode.Mesh is not ImmediateMesh imm)
        {
            return;
        }

        imm.ClearSurfaces();
        if (pts.Length < 2)
        {
            return;
        }

        imm.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i < pts.Length; i++)
        {
            float u = i / (float)(pts.Length - 1);
            float taper = Mathf.Sin(Mathf.Pi * Mathf.Clamp(u, 0.05f, 0.95f));
            float w = halfWidth * (0.45f + 0.55f * taper);
            Color col = new(1.0f, 1.0f, 1.0f, 1.0f);

            imm.SurfaceSetColor(col);
            imm.SurfaceSetUV(new Vector2(u, 0.0f));
            imm.SurfaceAddVertex(pts[i] - _right * w);

            imm.SurfaceSetColor(col);
            imm.SurfaceSetUV(new Vector2(u, 1.0f));
            imm.SurfaceAddVertex(pts[i] + _right * w);
        }
        imm.SurfaceEnd();
    }

    private void UpdatePhase3Dissolve(float t)
    {
        float wispSpan = VfxKit.Span(t, Phase3Start - 0.12f, Duration, soft: 0.24f);
        float riseU = VfxKit.Clamp01((t - (Phase3Start - 0.12f)) / (Duration - (Phase3Start - 0.12f)));

        for (int i = 0; i < _dissolveSmokeWisps.Count; i++)
        {
            SootPuffSpec wisp = _dissolveSmokeWisps[i];
            if (wispSpan <= 0.01f)
            {
                wisp.Node.Visible = false;
                continue;
            }

            wisp.Node.Visible = true;
            float angle = wisp.BaseAngle + riseU * 1.4f;
            float r = wisp.Radius * (0.75f + 0.65f * riseU);
            float y = Mathf.Min(wisp.BaseHeight + riseU * 1.65f * _scale, 4.25f * _scale);
            wisp.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            wisp.Node.Scale = Vector3.One * (wisp.BaseScale * (0.70f + 0.65f * riseU));
            wisp.Material.AlbedoColor = new Color(SootBodyColor.R, SootBodyColor.G, SootBodyColor.B, 0.82f * wispSpan);
        }

        for (int i = 0; i < _fadingIndigoRings.Count; i++)
        {
            MeshInstance3D ring = _fadingIndigoRings[i];
            float startT = Phase3Start - 0.08f + i * 0.12f;
            float u = VfxKit.Clamp01((t - startT) / 0.65f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.82f : 0.0f;
            ring.Visible = alpha > 0.01f;
            if (ring.Visible)
            {
                float s = Mathf.Lerp(0.85f, 3.2f, VfxKit.EaseOutCubic(u));
                ring.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(ring, IndigoRimPalette.Primary, alpha, 1.55f);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_casterSootParticles is not null)
        {
            _casterSootParticles.Emitting = t >= 0.02f && t <= Phase2Start + 0.08f;
        }

        if (_darkInkSparks is not null)
        {
            bool active = t >= Phase2Start + 0.06f && t <= Phase3Start + 0.15f;
            _darkInkSparks.Emitting = active;
            if (active)
            {
                float sweepU = VfxKit.Clamp01((t - Phase2Start) / 0.88f);
                float dist = Mathf.Lerp(0.4f * _scale, _sweepDist, 0.35f * sweepU + 0.65f * VfxKit.EaseOutCubic(sweepU));
                _darkInkSparks.Position = Context.CasterPos + _forward * dist + Vector3.Up * (1.85f * _scale);
            }
        }

        if (_dissolveWispParticles is not null)
        {
            _dissolveWispParticles.Emitting = t >= Phase3Start - 0.08f && t <= Duration - 0.18f;
        }

        if (_indigoLight is not null)
        {
            float veilGlow = VfxKit.Span(t, 0.02f, Phase2Start + 0.20f, 0.18f) * 2.1f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.05f, 0.32f) * 3.4f;
            float fade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _indigoLight.LightEnergy = Mathf.Min(3.8f, (veilGlow + impactSpike) * fade);

            float sweepU = VfxKit.Clamp01((t - Phase2Start) / 0.88f);
            float dist = t >= Phase2Start ? Mathf.Lerp(0.0f, _sweepDist, VfxKit.EaseOutCubic(sweepU)) : 0.0f;
            _indigoLight.Position = Context.CasterPos + _forward * dist + Vector3.Up * (1.9f * _scale);
        }

        if (_crimsonLight is not null)
        {
            float sweepGlow = VfxKit.Span(t, Phase2Start, Phase3Start + 0.12f, 0.18f) * 1.9f;
            float impactFlash = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 2.4f;
            _crimsonLight.LightEnergy = Mathf.Min(3.4f, sweepGlow + impactFlash);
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
