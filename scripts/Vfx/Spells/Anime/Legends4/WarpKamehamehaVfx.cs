using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Instant Transmission (Warp) Kamehameha VFX:
/// Phase 1 (0.0–0.55s): Faceted cyan-gold ki charge core forms at CasterPos (0.0–0.40s), then at 0.40s
/// Instant Transmission triggers: vertical golden-white teleport vanish rings and flash lines collapse at
/// CasterPos while matching golden-cyan arrival rings materialize at point-blank offset
/// (TargetPos - forward * 1.45f + Up * 0.95f).
/// Phase 2 (0.55–1.95s): At ImpactTime = 0.95s, a colossal point-blank azure-and-white Kamehameha plasma
/// cone (white core r = 0.30f inside electric-cerulean sheath r = 0.72f -> 1.15f, plus 3 spiraling energy
/// wind ribbons) blasts from the warp point through TargetPos, shattering concentric cyan-gold shock rings,
/// scorched earth (patternType = 0), flying dark rock chunks, and electric-blue spark bursts across GetImpactPoints().
/// Phase 3 (1.95–2.55s): Plasma beam pinches down to a crisp azure thread and dissolves into starlight motes.
/// </summary>
[VfxSpell("warp_kamehameha")]
public sealed partial class WarpKamehamehaVfx : VfxBaseEffect
{
    private const float WarpTime = 0.40f;
    private const float Phase1End = 0.55f;
    private const float Phase3Start = 1.95f;
    private const int TeleportRingCount = 3;
    private const int TeleportLineCount = 6;
    private const int ChargeLightningCount = 4;
    private const int ChargeLightningSamples = 9;
    private const int SpiralRibbonCount = 3;
    private const int SpiralSamples = 24;
    private const int BeamRingCount = 3;
    private const int RockChunkCount = 10;

    private static readonly Color DeepNavyGroundColor = new(0.02f, 0.05f, 0.14f, 1.0f);

    private static readonly VfxPalette KamehamehaAzurePalette = new(
        Core: new Color(0.92f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.14f, 0.72f, 1.00f, 1.0f),
        Secondary: new Color(0.04f, 0.28f, 0.88f, 1.0f),
        DarkAccent: new Color(0.02f, 0.07f, 0.24f, 1.0f),
        LightColor: new Color(0.36f, 0.84f, 1.00f, 1.0f));

    private static readonly VfxPalette CoreWhiteCyanPalette = new(
        Core: new Color(1.00f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.76f, 0.96f, 1.00f, 1.0f),
        Secondary: new Color(0.24f, 0.80f, 1.00f, 1.0f),
        DarkAccent: new Color(0.06f, 0.20f, 0.42f, 1.0f),
        LightColor: new Color(0.84f, 0.97f, 1.00f, 1.0f));

    private static readonly VfxPalette InstantTransmissionGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.84f, 1.0f),
        Primary: new Color(1.00f, 0.80f, 0.22f, 1.0f),
        Secondary: new Color(0.28f, 0.86f, 1.00f, 1.0f),
        DarkAccent: new Color(0.12f, 0.08f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.48f, 1.0f));

    private sealed class RockShardSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 Origin { get; init; }
        public required Vector3 Velocity { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinRate { get; init; }
        public required float BaseScale { get; init; }
    }

    private sealed class RingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float HeightOffset { get; init; }
    }

    private readonly List<RingSlot> _vanishRings = new();
    private readonly List<RingSlot> _arrivalRings = new();
    private readonly List<MeshInstance3D> _vanishFlashLines = new();
    private readonly List<MeshInstance3D> _arrivalFlashLines = new();
    private readonly List<MeshInstance3D> _chargeLightning = new();
    private readonly List<MeshInstance3D> _spiralRibbons = new();
    private readonly List<MeshInstance3D> _beamShockRings = new();
    private readonly List<StandardMaterial3D> _beamShockMats = new();
    private readonly List<MeshInstance3D> _extraScorchMarks = new();
    private readonly List<RockShardSpec> _rockShards = new();

    private readonly Vector3[] _chargeBoltBuffer = new Vector3[ChargeLightningSamples];
    private readonly Vector3[] _spiralBuffer = new Vector3[SpiralSamples];
    private readonly Vector3[] _lineBuffer = new Vector3[2];

    private float _scale;
    private float _beamLength;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _chargePos;
    private Vector3 _warpPos;
    private Vector3 _beamDir;
    private Vector3 _beamRight;
    private Vector3 _beamUp;

    private Node3D? _casterChargeRoot;
    private MeshInstance3D? _casterChargeShell;
    private MeshInstance3D? _casterChargeRingA;
    private MeshInstance3D? _casterChargeRingB;

    private Node3D? _warpChargeRoot;
    private MeshInstance3D? _warpChargeShell;
    private MeshInstance3D? _warpCollarRing;
    private StandardMaterial3D? _warpCollarMat;

    private Node3D? _beamPivot;
    private Node3D? _beamScalePivot;
    private MeshInstance3D? _beamOuterSheath;
    private MeshInstance3D? _beamMidCone;
    private MeshInstance3D? _beamInnerCore;

    private MeshInstance3D? _groundShadowRibbon;
    private MeshInstance3D? _groundScorchMark;
    private MeshInstance3D? _groundShockRing;
    private StandardMaterial3D? _groundShockMat;
    private MeshInstance3D? _groundGoldTorus;
    private StandardMaterial3D? _groundGoldTorusMat;

    private CpuParticles3D? _chargeMotes;
    private CpuParticles3D? _starlightMotes;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _beamLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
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

        _right = VfxKit.HorizontalPerpendicular(_forward);
        _chargePos = _casterPos + _forward * (0.45f * _scale) + Vector3.Up * (0.95f * _scale);
        _warpPos = _targetPos - _forward * (1.45f * _scale) + Vector3.Up * (0.95f * _scale);

        // Gently angled slightly upward (+0.08 rad) so the 1.15m outer plasma cone stays strictly above Y = 0.0
        _beamDir = (_forward + Vector3.Up * 0.08f).Normalized();
        _beamRight = _right;
        _beamUp = _beamRight.Cross(_beamDir).Normalized();
        _beamLength = 3.65f * _scale;

        SetupChargeAndTeleport();
        SetupKamehamehaBeam();
        SetupImpactGroundAndDebris();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.56f, 0.44f, -3.4f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            bool isCenter = points[i].DistanceSquaredTo(_targetPos) < 0.09f;
            CpuParticles3D blueSparks = VfxPrimitives.CreateParticleBurst(
                count: isCenter ? 58 : 18,
                lifetime: isCenter ? 0.88f : 0.65f,
                speedMin: 3.2f * _scale,
                speedMax: (isCenter ? 9.4f : 5.2f) * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.24f * _scale,
                startColor: CoreWhiteCyanPalette.Core,
                endColor: KamehamehaAzurePalette.Primary,
                gravity: new Vector3(0.0f, -2.0f, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            blueSparks.Position = points[i] + Vector3.Up * (0.78f * _scale);
            AddChild(blueSparks);
        }

        CpuParticles3D azureBurst = VfxPrimitives.CreateParticleBurst(
            count: 32,
            lifetime: 0.76f,
            speedMin: 2.2f * _scale,
            speedMax: 6.0f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: KamehamehaAzurePalette.Primary,
            endColor: InstantTransmissionGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: true);
        azureBurst.Position = _targetPos + Vector3.Up * (0.95f * _scale);
        AddChild(azureBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateChargeAndTeleport(t);
        UpdateKamehamehaBeam(t);
        UpdateImpactGroundAndDebris(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupChargeAndTeleport()
    {
        // Faceted turbulent charge core at CasterPos (NO smooth sphere balls)
        _casterChargeRoot = new Node3D { Position = _chargePos };

        _casterChargeShell = VfxPrimitives.CreateEnergySphere(0.40f * _scale, KamehamehaAzurePalette, emission: 1.78f, displaceAmp: 0.14f);
        VfxPrimitives.SetShaderParam(_casterChargeShell, "hollow_center", 0.45f);
        _casterChargeRoot.AddChild(_casterChargeShell);

        MeshInstance3D innerCrystal = new()
        {
            Mesh = VfxPrimitives.CreateCrystalSpikeMesh(0.24f * _scale, 0.46f * _scale, 4),
            MaterialOverride = VfxPrimitives.CreateCrystalMaterial(CoreWhiteCyanPalette, alpha: 0.94f, emission: 1.80f),
            Position = new Vector3(0.0f, -0.23f * _scale, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _casterChargeRoot.AddChild(innerCrystal);

        _casterChargeRingA = VfxPrimitives.CreateTorusRing(0.56f * _scale, 0.035f * _scale, InstantTransmissionGoldPalette, emission: 1.65f);
        _casterChargeRingB = VfxPrimitives.CreateTorusRing(0.52f * _scale, 0.032f * _scale, KamehamehaAzurePalette, emission: 1.65f);
        _casterChargeRoot.AddChild(_casterChargeRingA);
        _casterChargeRoot.AddChild(_casterChargeRingB);
        AddChild(_casterChargeRoot);

        for (int i = 0; i < ChargeLightningCount; i++)
        {
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(
                i % 2 == 0 ? CoreWhiteCyanPalette : InstantTransmissionGoldPalette,
                emission: 1.78f,
                jitterAmp: 0.16f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(bolt, "fade_ends", 0.12f);
            AddChild(bolt);
            _chargeLightning.Add(bolt);
        }

        // Instant Transmission vanish rings + vertical flash lines at CasterPos
        for (int i = 0; i < TeleportRingCount; i++)
        {
            float h = (0.35f + i * 0.62f) * _scale;
            MeshInstance3D vRing = VfxPrimitives.CreateTorusRing(0.88f * _scale, 0.042f * _scale, InstantTransmissionGoldPalette, emission: 1.75f);
            StandardMaterial3D? vMat = vRing.MaterialOverride as StandardMaterial3D;
            vRing.Position = _casterPos + Vector3.Up * h;
            vRing.Visible = false;
            AddChild(vRing);
            _vanishRings.Add(new RingSlot { Ring = vRing, Material = vMat!, HeightOffset = h });

            MeshInstance3D aRing = VfxPrimitives.CreateTorusRing(0.88f * _scale, 0.042f * _scale, i == 1 ? KamehamehaAzurePalette : InstantTransmissionGoldPalette, emission: 1.75f);
            StandardMaterial3D? aMat = aRing.MaterialOverride as StandardMaterial3D;
            aRing.Position = new Vector3(_warpPos.X, _targetPos.Y + h, _warpPos.Z);
            aRing.Visible = false;
            AddChild(aRing);
            _arrivalRings.Add(new RingSlot { Ring = aRing, Material = aMat!, HeightOffset = h });
        }

        for (int i = 0; i < TeleportLineCount; i++)
        {
            MeshInstance3D vLine = VfxPrimitives.CreateDynamicRibbon(InstantTransmissionGoldPalette, emission: 1.78f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(vLine, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(vLine, "fade_ends", 0.15f);
            vLine.Visible = false;
            AddChild(vLine);
            _vanishFlashLines.Add(vLine);

            MeshInstance3D aLine = VfxPrimitives.CreateDynamicRibbon(i % 2 == 0 ? InstantTransmissionGoldPalette : CoreWhiteCyanPalette, emission: 1.78f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(aLine, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(aLine, "fade_ends", 0.15f);
            aLine.Visible = false;
            AddChild(aLine);
            _arrivalFlashLines.Add(aLine);
        }

        // Point-blank warp charge core + warp base collar ring at _warpPos
        _warpChargeRoot = new Node3D { Position = _warpPos, Visible = false };
        _warpChargeShell = VfxPrimitives.CreateEnergySphere(0.46f * _scale, CoreWhiteCyanPalette, emission: 1.80f, displaceAmp: 0.15f);
        VfxPrimitives.SetShaderParam(_warpChargeShell, "hollow_center", 0.35f);
        _warpChargeRoot.AddChild(_warpChargeShell);
        AddChild(_warpChargeRoot);

        _warpCollarRing = VfxPrimitives.CreateTorusRing(0.95f * _scale, 0.05f * _scale, InstantTransmissionGoldPalette, emission: 1.75f);
        _warpCollarMat = _warpCollarRing.MaterialOverride as StandardMaterial3D;
        _warpCollarRing.Position = _warpPos;
        _warpCollarRing.Basis = SafeLookAt(_beamDir, Vector3.Up) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
        _warpCollarRing.Visible = false;
        AddChild(_warpCollarRing);
    }

    private void SetupKamehamehaBeam()
    {
        _beamPivot = new Node3D
        {
            Position = _warpPos,
            Basis = SafeLookAt(_beamDir, Vector3.Up),
            Visible = false
        };
        _beamScalePivot = new Node3D();
        _beamPivot.AddChild(_beamScalePivot);

        Basis cylRot = new(Vector3.Right, -Mathf.Pi * 0.5f);
        Vector3 cylOffset = new(0.0f, 0.0f, -_beamLength * 0.5f);

        // Outer electric-cerulean plasma cone sheath (r = 0.72 -> 1.15, emission <= 1.8f)
        _beamOuterSheath = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.15f * _scale,
            bottomRadius: 0.72f * _scale,
            height: _beamLength,
            palette: KamehamehaAzurePalette,
            emission: 1.76f,
            scroll: new Vector2(0.0f, -3.4f));
        VfxPrimitives.SetShaderParam(_beamOuterSheath, "hollow_center", 0.54f);
        VfxPrimitives.SetShaderParam(_beamOuterSheath, "vertical_fade", 0.14f);
        _beamOuterSheath.Basis = cylRot;
        _beamOuterSheath.Position = cylOffset;
        _beamScalePivot.AddChild(_beamOuterSheath);

        // Mid azure turbulence sleeve
        _beamMidCone = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.74f * _scale,
            bottomRadius: 0.48f * _scale,
            height: _beamLength,
            palette: KamehamehaAzurePalette,
            emission: 1.72f,
            scroll: new Vector2(0.45f, -4.4f));
        VfxPrimitives.SetShaderParam(_beamMidCone, "hollow_center", 0.62f);
        VfxPrimitives.SetShaderParam(_beamMidCone, "vertical_fade", 0.12f);
        _beamMidCone.Basis = cylRot;
        _beamMidCone.Position = cylOffset;
        _beamScalePivot.AddChild(_beamMidCone);

        // Inner white-cyan Kamehameha core (r = 0.30f -> 0.38f, emission = 2.1f)
        _beamInnerCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.36f * _scale,
            bottomRadius: 0.30f * _scale,
            height: _beamLength,
            palette: CoreWhiteCyanPalette,
            emission: 2.10f,
            scroll: new Vector2(0.0f, -5.2f));
        VfxPrimitives.SetShaderParam(_beamInnerCore, "vertical_fade", 0.10f);
        if (_beamInnerCore.MaterialOverride is Material coreMat)
        {
            coreMat.RenderPriority = 1;
        }
        _beamInnerCore.Basis = cylRot;
        _beamInnerCore.Position = cylOffset;
        _beamScalePivot.AddChild(_beamInnerCore);

        AddChild(_beamPivot);

        // 3 spiraling energy wind ribbons corkscrewing around the plasma cone
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            MeshInstance3D spiral = VfxPrimitives.CreateDynamicRibbon(
                i == 0 ? InstantTransmissionGoldPalette : CoreWhiteCyanPalette,
                emission: 1.78f,
                jitterAmp: 0.05f);
            VfxPrimitives.SetShaderParam(spiral, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(spiral, "fade_ends", 0.08f);
            if (spiral.MaterialOverride is Material sMat)
            {
                sMat.RenderPriority = 1;
            }
            spiral.Visible = false;
            AddChild(spiral);
            _spiralRibbons.Add(spiral);
        }

        // Concentric cyan-gold shock rings stacked along the beam axis
        for (int i = 0; i < BeamRingCount; i++)
        {
            float distFrac = 0.18f + i * 0.28f;
            float baseRadius = Mathf.Lerp(0.75f, 1.08f, distFrac) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                baseRadius * 0.55f,
                baseRadius * 1.15f,
                i % 2 == 0 ? KamehamehaAzurePalette : InstantTransmissionGoldPalette,
                emission: 1.75f);
            StandardMaterial3D? rMat = ring.MaterialOverride as StandardMaterial3D;
            ring.Position = _warpPos + _beamDir * (_beamLength * distFrac);
            ring.Basis = SafeLookAt(_beamDir, Vector3.Up) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
            ring.Visible = false;
            AddChild(ring);
            _beamShockRings.Add(ring);
            _beamShockMats.Add(rMat!);
        }
    }

    private void SetupImpactGroundAndDebris()
    {
        // Subtle dark-navy floor contrast shadow under the plasma beam
        _groundShadowRibbon = VfxPrimitives.CreateDynamicRibbon(KamehamehaAzurePalette, emission: 0.0f, jitterAmp: 0.0f);
        StandardMaterial3D shadowMat = VfxPrimitives.CreateDarkCoreMaterial(DeepNavyGroundColor, KamehamehaAzurePalette.Primary, alpha: 0.72f);
        shadowMat.RenderPriority = 0;
        shadowMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _groundShadowRibbon.MaterialOverride = shadowMat;
        Vector3[] shadowPts =
        {
            new Vector3(_warpPos.X, _targetPos.Y + 0.052f, _warpPos.Z),
            _targetPos + _forward * (2.2f * _scale) + Vector3.Up * 0.052f
        };
        VfxPrimitives.UpdateRibbon(_groundShadowRibbon, shadowPts, 1.15f * _scale, 1.75f * _scale);
        _groundShadowRibbon.Visible = false;
        AddChild(_groundShadowRibbon);

        _groundScorchMark = VfxPrimitives.CreateGroundMark(
            radius: 2.75f * _scale,
            palette: KamehamehaAzurePalette,
            patternType: 0,
            emission: 1.72f);
        _groundScorchMark.Position = _targetPos + Vector3.Up * 0.048f;
        _groundScorchMark.Visible = false;
        AddChild(_groundScorchMark);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(_targetPos) < 0.09f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                radius: 1.25f * _scale,
                palette: KamehamehaAzurePalette,
                patternType: 0,
                emission: 1.45f);
            mark.Position = points[i] + Vector3.Up * 0.044f;
            mark.Visible = false;
            AddChild(mark);
            _extraScorchMarks.Add(mark);
        }

        _groundShockRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 1.38f * _scale, KamehamehaAzurePalette, emission: 1.76f);
        _groundShockMat = _groundShockRing.MaterialOverride as StandardMaterial3D;
        _groundShockRing.Position = _targetPos + Vector3.Up * 0.085f;
        _groundShockRing.Visible = false;
        AddChild(_groundShockRing);

        _groundGoldTorus = VfxPrimitives.CreateTorusRing(1.05f * _scale, 0.055f * _scale, InstantTransmissionGoldPalette, emission: 1.70f);
        _groundGoldTorusMat = _groundGoldTorus.MaterialOverride as StandardMaterial3D;
        _groundGoldTorus.Position = _targetPos + Vector3.Up * 0.13f;
        _groundGoldTorus.Scale = new Vector3(1.0f, 0.30f, 1.0f);
        _groundGoldTorus.Visible = false;
        AddChild(_groundGoldTorus);

        StandardMaterial3D rockMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.08f, 0.09f, 0.13f, 1.0f),
            KamehamehaAzurePalette.Primary,
            alpha: 0.98f);
        rockMat.RenderPriority = 2;

        for (int i = 0; i < RockChunkCount; i++)
        {
            float angle = (i / (float)RockChunkCount) * Mathf.Tau + VfxKit.Hash(i, 19) * 0.42f;
            float speedH = (2.2f + 2.5f * VfxKit.Hash(i, 29)) * _scale;
            float speedY = (3.6f + 2.3f * VfxKit.Hash(i, 37)) * _scale;
            Vector3 radial = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            MeshInstance3D rock = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(0.17f * _scale, seed: 80 + i),
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rock);

            _rockShards.Add(new RockShardSpec
            {
                Node = rock,
                Origin = _targetPos + radial * (0.38f * _scale) + Vector3.Up * (0.10f * _scale),
                Velocity = radial * speedH + Vector3.Up * speedY,
                SpinAxis = new Vector3(VfxKit.Hash(i, 41) - 0.5f, VfxKit.Hash(i, 43), VfxKit.Hash(i, 47) - 0.5f).Normalized(),
                SpinRate = 4.8f + 5.2f * VfxKit.Hash(i, 59),
                BaseScale = 0.78f + 0.55f * VfxKit.Hash(i, 61)
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _chargeMotes = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.45f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: InstantTransmissionGoldPalette.Core,
            endColor: KamehamehaAzurePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargeMotes.Position = _chargePos;
        AddChild(_chargeMotes);

        _starlightMotes = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.85f,
            speedMin: 0.8f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: CoreWhiteCyanPalette.Core,
            endColor: KamehamehaAzurePalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 95.0f,
            starSprite: true,
            additive: true);
        _starlightMotes.Position = _targetPos + Vector3.Up * (0.85f * _scale);
        _starlightMotes.Emitting = false;
        AddChild(_starlightMotes);

        _casterLight = VfxPrimitives.CreateDynamicLight(KamehamehaAzurePalette.LightColor, energy: 0.0f, range: 5.0f * _scale);
        _casterLight.Position = _chargePos;
        AddChild(_casterLight);

        _beamLight = VfxPrimitives.CreateDynamicLight(KamehamehaAzurePalette.LightColor, energy: 0.0f, range: 7.2f * _scale);
        _beamLight.Position = _targetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_beamLight);
    }

    private void UpdateChargeAndTeleport(float t)
    {
        // Phase 1a (0.0-0.40s): Charge orb & lightning at CasterPos
        bool chargeVisible = t < WarpTime + 0.06f;
        if (_casterChargeRoot is not null)
        {
            _casterChargeRoot.Visible = chargeVisible;
            if (chargeVisible)
            {
                float grow = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.28f));
                float vanishCollapse = 1.0f - VfxKit.SmoothStep(WarpTime - 0.04f, WarpTime + 0.06f, t);
                float s = grow * vanishCollapse;
                _casterChargeRoot.Scale = Vector3.One * Mathf.Max(0.01f, s);
                _casterChargeRoot.Basis = new Basis(Vector3.Up, t * 4.5f);
                if (_casterChargeRingA is not null)
                {
                    _casterChargeRingA.Basis = new Basis(Vector3.Right, t * 6.5f) * new Basis(Vector3.Forward, 0.55f);
                }
                if (_casterChargeRingB is not null)
                {
                    _casterChargeRingB.Basis = new Basis(Vector3.Forward, -t * 5.8f) * new Basis(Vector3.Right, -0.48f);
                }
            }
        }

        for (int i = 0; i < _chargeLightning.Count; i++)
        {
            MeshInstance3D bolt = _chargeLightning[i];
            bolt.Visible = chargeVisible;
            if (!chargeVisible)
            {
                continue;
            }

            Vector3 orbPos = _chargePos;
            float baseAng = (i / (float)ChargeLightningCount) * Mathf.Tau + t * 5.5f;
            float rOuter = 0.85f * _scale;
            for (int k = 0; k < ChargeLightningSamples; k++)
            {
                float u = k / (float)(ChargeLightningSamples - 1);
                float r = Mathf.Lerp(0.18f * _scale, rOuter, u);
                float jitter = Mathf.Sin(u * 12.0f - t * 24.0f + i * 2.1f) * 0.14f * _scale;
                _chargeBoltBuffer[k] = orbPos + new Vector3(
                    Mathf.Cos(baseAng + u * 1.4f) * r,
                    (u - 0.5f) * 0.65f * _scale + jitter,
                    Mathf.Sin(baseAng + u * 1.4f) * r);
            }
            VfxPrimitives.UpdateRibbon(bolt, _chargeBoltBuffer, 0.12f * _scale, 0.04f * _scale);
        }

        // Instant Transmission vanish at CasterPos (0.36-0.58s)
        float vanishAge = t - (WarpTime - 0.04f);
        const float vanishDur = 0.24f;
        bool vanishActive = vanishAge >= 0.0f && vanishAge <= vanishDur;
        for (int i = 0; i < _vanishRings.Count; i++)
        {
            RingSlot slot = _vanishRings[i];
            slot.Ring.Visible = vanishActive;
            if (vanishActive)
            {
                float u = VfxKit.Clamp01(vanishAge / vanishDur);
                float s = Mathf.Lerp(1.15f, 0.08f, VfxKit.EaseInCubic(u));
                slot.Ring.Scale = new Vector3(s, 0.35f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.45f, 1.0f, u);
                Color c = InstantTransmissionGoldPalette.Primary;
                slot.Material.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }
        for (int i = 0; i < _vanishFlashLines.Count; i++)
        {
            MeshInstance3D line = _vanishFlashLines[i];
            line.Visible = vanishActive;
            if (vanishActive)
            {
                float u = VfxKit.Clamp01(vanishAge / vanishDur);
                float angle = (i / (float)TeleportLineCount) * Mathf.Tau;
                float r = Mathf.Lerp(0.62f, 0.06f, u) * _scale;
                Vector3 offset = new(Mathf.Cos(angle) * r, 0.0f, Mathf.Sin(angle) * r);
                _lineBuffer[0] = _casterPos + offset + Vector3.Up * (0.12f * _scale);
                _lineBuffer[1] = _casterPos + offset + Vector3.Up * (2.55f * _scale);
                VfxPrimitives.UpdateRibbon(line, _lineBuffer, 0.09f * _scale, 0.04f * _scale);
                VfxPrimitives.SetShaderParam(line, "alpha_scale", 1.0f - u * 0.8f);
            }
        }

        // Instant Transmission arrival at _warpPos (0.38-0.78s)
        float arriveAge = t - (WarpTime - 0.02f);
        const float arriveDur = 0.42f;
        bool arriveActive = arriveAge >= 0.0f && arriveAge <= arriveDur;
        for (int i = 0; i < _arrivalRings.Count; i++)
        {
            RingSlot slot = _arrivalRings[i];
            slot.Ring.Visible = arriveActive;
            if (arriveActive)
            {
                float u = VfxKit.Clamp01(arriveAge / arriveDur);
                float s = Mathf.Lerp(0.22f, 1.25f, VfxKit.EaseOutCubic(u));
                slot.Ring.Scale = new Vector3(s, 0.35f, s);
                float a = VfxKit.SmoothStep(0.0f, 0.12f, u) * (1.0f - VfxKit.SmoothStep(0.45f, 1.0f, u));
                Color c = i == 1 ? KamehamehaAzurePalette.Primary : InstantTransmissionGoldPalette.Primary;
                slot.Material.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }
        for (int i = 0; i < _arrivalFlashLines.Count; i++)
        {
            MeshInstance3D line = _arrivalFlashLines[i];
            line.Visible = arriveActive;
            if (arriveActive)
            {
                float u = VfxKit.Clamp01(arriveAge / arriveDur);
                float angle = (i / (float)TeleportLineCount) * Mathf.Tau;
                float r = Mathf.Lerp(0.18f, 0.68f, VfxKit.EaseOutCubic(u)) * _scale;
                Vector3 offset = new(Mathf.Cos(angle) * r, 0.0f, Mathf.Sin(angle) * r);
                Vector3 warpFloor = new(_warpPos.X, _targetPos.Y, _warpPos.Z);
                _lineBuffer[0] = warpFloor + offset + Vector3.Up * (0.12f * _scale);
                _lineBuffer[1] = warpFloor + offset + Vector3.Up * (2.60f * _scale);
                VfxPrimitives.UpdateRibbon(line, _lineBuffer, 0.09f * _scale, 0.04f * _scale);
                VfxPrimitives.SetShaderParam(line, "alpha_scale", 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u));
            }
        }

        // Point-blank warp charge core + warp collar ring at _warpPos
        float warpOrbEnv = VfxKit.Span(t, WarpTime - 0.02f, Phase3Start + 0.15f, 0.10f);
        if (_warpChargeRoot is not null)
        {
            _warpChargeRoot.Visible = warpOrbEnv > 0.02f;
            float pinch = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.12f, t);
            float pulse = (0.85f + 0.25f * VfxKit.SmoothStep(Phase1End, ImpactTime, t)) * pinch;
            _warpChargeRoot.Scale = Vector3.One * Mathf.Max(0.05f, pulse);
            _warpChargeRoot.Basis = new Basis(Vector3.Up, t * 7.2f);
        }

        if (_warpCollarRing is not null && _warpCollarMat is not null)
        {
            float collarEnv = VfxKit.Span(t, WarpTime, 1.45f, 0.14f);
            _warpCollarRing.Visible = collarEnv > 0.02f;
            if (_warpCollarRing.Visible)
            {
                float s = 0.85f + 0.35f * VfxKit.EaseOutCubic(VfxKit.Clamp01((t - WarpTime) / 0.35f));
                _warpCollarRing.Scale = new Vector3(s, 0.35f, s);
                Color c = InstantTransmissionGoldPalette.Primary;
                _warpCollarMat.AlbedoColor = new Color(c.R, c.G, c.B, 0.90f * collarEnv);
            }
        }
    }

    private void UpdateKamehamehaBeam(float t)
    {
        bool beamActive = t >= Phase1End && t <= Duration - 0.06f;
        if (_beamPivot is not null)
        {
            _beamPivot.Visible = beamActive;
        }

        if (!beamActive)
        {
            for (int i = 0; i < _spiralRibbons.Count; i++)
            {
                _spiralRibbons[i].Visible = false;
            }
            for (int i = 0; i < _beamShockRings.Count; i++)
            {
                _beamShockRings[i].Visible = false;
            }
            return;
        }

        // Phase 2 surge (0.55-0.95s -> full blast through 1.95s), Phase 3 pinch (1.95-2.49s)
        float lenExtend = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - Phase1End) / 0.24f));
        float radialSurge = Mathf.Lerp(0.42f, 1.0f, VfxKit.SmoothStep(Phase1End, ImpactTime, t));
        float pinchFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.08f, t);
        float radialScale = Mathf.Max(0.05f, radialSurge * pinchFade);

        if (_beamScalePivot is not null)
        {
            _beamScalePivot.Scale = new Vector3(radialScale, radialScale, Mathf.Max(0.05f, lenExtend));
        }

        float alpha = VfxKit.SmoothStep(Phase1End, Phase1End + 0.12f, t) * (1.0f - VfxKit.SmoothStep(Phase3Start + 0.20f, Duration - 0.06f, t));
        VfxPrimitives.SetShaderParam(_beamOuterSheath, "alpha_scale", 0.84f * alpha);
        VfxPrimitives.SetShaderParam(_beamMidCone, "alpha_scale", 0.78f * alpha);
        VfxPrimitives.SetShaderParam(_beamInnerCore, "alpha_scale", 0.96f * alpha);

        // 3 spiraling energy wind ribbons corkscrewing along the Kamehameha cone
        for (int i = 0; i < _spiralRibbons.Count; i++)
        {
            MeshInstance3D spiral = _spiralRibbons[i];
            spiral.Visible = alpha > 0.04f;
            if (!spiral.Visible)
            {
                continue;
            }

            float phaseOffset = (i / (float)SpiralRibbonCount) * Mathf.Tau;
            for (int k = 0; k < SpiralSamples; k++)
            {
                float u = (k / (float)(SpiralSamples - 1)) * lenExtend;
                float dist = u * _beamLength;
                float r = Mathf.Lerp(0.76f, 1.24f, u) * _scale * radialScale;
                float angle = phaseOffset + u * Mathf.Tau * 2.15f - t * 9.5f;
                Vector3 radialOffset = _beamRight * (Mathf.Cos(angle) * r) + _beamUp * (Mathf.Sin(angle) * r);
                Vector3 pt = _warpPos + _beamDir * dist + radialOffset;
                pt.Y = Mathf.Max(_targetPos.Y + 0.06f, pt.Y);
                _spiralBuffer[k] = pt;
            }

            VfxPrimitives.UpdateRibbon(spiral, _spiralBuffer, 0.28f * _scale * radialScale, 0.14f * _scale * radialScale);
            VfxPrimitives.SetShaderParam(spiral, "alpha_scale", alpha);
        }

        // Concentric cyan-gold shock rings pulsing down the beam
        for (int i = 0; i < _beamShockRings.Count; i++)
        {
            MeshInstance3D ring = _beamShockRings[i];
            StandardMaterial3D rMat = _beamShockMats[i];
            ring.Visible = alpha > 0.04f;
            if (!ring.Visible)
            {
                continue;
            }

            float cycle = ((t - Phase1End) * 1.85f + i * 0.33f) % 1.0f;
            float distFrac = Mathf.Lerp(0.10f, 0.88f, cycle);
            Vector3 center = _warpPos + _beamDir * (_beamLength * distFrac * lenExtend);
            float pulseScale = Mathf.Lerp(0.72f, 1.38f, cycle) * radialScale;
            // Clamp ring radius so tilted bottom stays above ground Y = 0
            float maxSafeRadius = Mathf.Max(0.25f, (center.Y - _targetPos.Y - 0.04f) / Mathf.Max(0.01f, _scale));
            float clampedS = Mathf.Min(pulseScale, maxSafeRadius);

            ring.Position = center;
            ring.Scale = new Vector3(clampedS, 1.0f, clampedS);
            float ringAlpha = (1.0f - VfxKit.SmoothStep(0.55f, 1.0f, cycle)) * alpha;
            Color c = i % 2 == 0 ? KamehamehaAzurePalette.Primary : InstantTransmissionGoldPalette.Primary;
            rMat.AlbedoColor = new Color(c.R, c.G, c.B, ringAlpha);
        }
    }

    private void UpdateImpactGroundAndDebris(float t)
    {
        float groundSpan = VfxKit.Span(t, Phase1End + 0.06f, Duration - 0.08f, 0.24f);
        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (ImpactTime - 0.12f)) / 0.30f));

        if (_groundShadowRibbon is not null)
        {
            _groundShadowRibbon.Visible = groundSpan > 0.02f;
            if (_groundShadowRibbon.MaterialOverride is StandardMaterial3D sMat)
            {
                sMat.AlbedoColor = new Color(DeepNavyGroundColor.R, DeepNavyGroundColor.G, DeepNavyGroundColor.B, 0.72f * groundSpan);
            }
        }

        if (_groundScorchMark is not null)
        {
            _groundScorchMark.Visible = groundSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_groundScorchMark, "progress", spread);
            VfxPrimitives.SetShaderParam(_groundScorchMark, "fade", groundSpan);
        }

        for (int i = 0; i < _extraScorchMarks.Count; i++)
        {
            _extraScorchMarks[i].Visible = groundSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_extraScorchMarks[i], "progress", spread);
            VfxPrimitives.SetShaderParam(_extraScorchMarks[i], "fade", groundSpan * 0.85f);
        }

        float ringAge = t - ImpactTime;
        if (_groundShockRing is not null && _groundShockMat is not null)
        {
            bool vis = ringAge >= 0.0f && ringAge <= 0.75f;
            _groundShockRing.Visible = vis;
            if (vis)
            {
                float u = VfxKit.Clamp01(ringAge / 0.75f);
                float s = Mathf.Lerp(0.38f, 2.55f, VfxKit.EaseOutCubic(u));
                _groundShockRing.Scale = new Vector3(s, 1.0f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, u);
                Color c = KamehamehaAzurePalette.Primary;
                _groundShockMat.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }

        if (_groundGoldTorus is not null && _groundGoldTorusMat is not null)
        {
            bool vis = ringAge >= 0.0f && ringAge <= 0.82f;
            _groundGoldTorus.Visible = vis;
            if (vis)
            {
                float u = VfxKit.Clamp01(ringAge / 0.82f);
                float s = Mathf.Lerp(0.45f, 2.75f, VfxKit.EaseOutCubic(u));
                _groundGoldTorus.Scale = new Vector3(s, 0.30f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.28f, 1.0f, u);
                Color c = InstantTransmissionGoldPalette.Primary;
                _groundGoldTorusMat.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }

        const float gravity = 11.8f;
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

    private void UpdateParticlesAndLights(float t)
    {
        if (_chargeMotes is not null)
        {
            _chargeMotes.Emitting = t <= WarpTime;
        }

        if (_starlightMotes is not null)
        {
            _starlightMotes.Emitting = t >= Phase3Start - 0.10f && t <= Duration - 0.18f;
        }

        if (_casterLight is not null)
        {
            float env = VfxKit.Span(t, 0.0f, WarpTime + 0.16f, 0.12f);
            _casterLight.LightEnergy = Mathf.Min(4.2f, 2.8f * env);
        }

        if (_beamLight is not null)
        {
            float rise = VfxKit.SmoothStep(WarpTime, ImpactTime + 0.05f, t);
            float fade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _beamLight.LightEnergy = Mathf.Min(4.2f, 4.0f * rise * fade);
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
