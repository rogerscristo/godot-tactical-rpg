using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Jajanken: Scissors (Blazing Golden Transmuter Nen Blade) VFX:
/// Phase 1 (0.0–0.55s): Fiery golden-orange Enhancer/Transmuter Nen aura cylinder (hollow_center = 0.80)
/// surges around CasterPos as a sleek blazing golden-amber energy saber (3.4m) telescopes outward from
/// the caster's hand toward TargetPos.
/// Phase 2 (0.55–1.65s): At ImpactTime = 0.88s, the golden Nen blade cleaves decisively through TargetPos
/// in twin intersecting horizontal and shallow-diagonal blazing golden-orange crescent arcs (pitch in
/// [-0.25, +0.25], each backed by a Mix-blended dark-burnt-amber slash arc), carving a glowing scorched
/// slash trench on the ground and showering amber-gold Nen sparks.
/// Phase 3 (1.65–2.30s): Saber retracts and glowing golden arcs dissolve into rising embers.
/// </summary>
[VfxSpell("jajanken_scissors")]
public sealed partial class JajankenScissorsVfx : VfxBaseEffect
{
    private const float Phase1End = 0.55f;
    private const float Phase3Start = 1.65f;
    private const int CasterFlameCount = 4;
    private const int CasterFlameSamples = 10;
    private const int BladeTrailSamples = 12;

    private static readonly Color DarkBurntAmberColor = new(0.14f, 0.045f, 0.008f, 1.0f);

    private static readonly VfxPalette NenGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.78f, 1.0f),
        Primary: new Color(1.00f, 0.66f, 0.12f, 1.0f),
        Secondary: new Color(0.92f, 0.34f, 0.04f, 1.0f),
        DarkAccent: new Color(0.16f, 0.05f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.76f, 0.24f, 1.0f));

    private static readonly VfxPalette TransmuterAmberPalette = new(
        Core: new Color(1.00f, 0.92f, 0.68f, 1.0f),
        Primary: new Color(0.98f, 0.46f, 0.06f, 1.0f),
        Secondary: new Color(0.74f, 0.18f, 0.02f, 1.0f),
        DarkAccent: new Color(0.12f, 0.04f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.58f, 0.14f, 1.0f));

    private sealed class FlameRibbonSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float Speed { get; init; }
    }

    private readonly List<FlameRibbonSpec> _casterFlames = new();
    private readonly List<MeshInstance3D> _extraScorchMarks = new();
    private readonly Vector3[] _flameBuffer = new Vector3[CasterFlameSamples];
    private readonly Vector3[] _bladeTrailBuffer = new Vector3[BladeTrailSamples];
    private readonly Vector3[] _trenchPts = new Vector3[8];

    private float _scale;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _handOrigin;
    private Vector3 _cleaveOrigin;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _casterNenAura;
    private Node3D? _saberPivot;
    private Node3D? _saberExtensionNode;
    private MeshInstance3D? _saberOuterMesh;
    private MeshInstance3D? _saberInnerCoreMesh;
    private MeshInstance3D? _saberTrailRibbon;

    private MeshInstance3D? _slashBackingA;
    private StandardMaterial3D? _slashBackingMatA;
    private MeshInstance3D? _slashArcA;
    private MeshInstance3D? _slashBackingB;
    private StandardMaterial3D? _slashBackingMatB;
    private MeshInstance3D? _slashArcB;

    private MeshInstance3D? _groundScorchMark;
    private MeshInstance3D? _trenchDarkRibbon;
    private MeshInstance3D? _trenchGlowRibbon;
    private MeshInstance3D? _impactShockRing;
    private StandardMaterial3D? _impactShockMat;

    private CpuParticles3D? _risingEmbers;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _cleaveLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.30f;
        ImpactTime = 0.88f;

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
        _handOrigin = _casterPos + _right * (0.34f * _scale) + Vector3.Up * (1.05f * _scale);
        _cleaveOrigin = _targetPos - _forward * (1.95f * _scale) + Vector3.Up * (1.02f * _scale);

        SetupCasterNenAura();
        SetupGoldenNenSaber();
        SetupCrescentSlashArcs();
        SetupGroundTrenchAndParticles();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.44f, 0.32f, -2.4f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            bool isCenter = points[i].DistanceSquaredTo(_targetPos) < 0.09f;
            CpuParticles3D nenSparks = VfxPrimitives.CreateParticleBurst(
                count: isCenter ? 54 : 16,
                lifetime: isCenter ? 0.84f : 0.62f,
                speedMin: 2.8f * _scale,
                speedMax: (isCenter ? 8.2f : 4.8f) * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.22f * _scale,
                startColor: NenGoldPalette.Core,
                endColor: TransmuterAmberPalette.Primary,
                gravity: new Vector3(0.0f, -2.2f, 0.0f),
                spread: 160.0f,
                starSprite: true,
                additive: true);
            nenSparks.Position = points[i] + Vector3.Up * (0.85f * _scale);
            AddChild(nenSparks);
        }

        CpuParticles3D amberFlares = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.72f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.32f * _scale,
            startColor: NenGoldPalette.Primary,
            endColor: TransmuterAmberPalette.Secondary,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            spread: 135.0f,
            starSprite: false,
            additive: true);
        amberFlares.Position = _targetPos + Vector3.Up * (0.95f * _scale);
        AddChild(amberFlares);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterNenAura(t);
        UpdateGoldenNenSaber(t);
        UpdateCrescentSlashArcs(t);
        UpdateGroundTrenchAndLights(t);
    }

    private void SetupCasterNenAura()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            radius: 1.18f * _scale,
            palette: TransmuterAmberPalette,
            starPoints: 4,
            spinSpeed: 1.55f,
            emission: 1.65f);
        _casterSeal.Position = _casterPos + Vector3.Up * 0.06f;
        AddChild(_casterSeal);

        _casterNenAura = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.85f * _scale,
            bottomRadius: 1.14f * _scale,
            height: 2.35f * _scale,
            palette: NenGoldPalette,
            emission: 1.75f,
            scroll: new Vector2(0.45f, -2.6f));
        VfxPrimitives.SetShaderParam(_casterNenAura, "hollow_center", 0.80f);
        _casterNenAura.Position = _casterPos + Vector3.Up * (1.18f * _scale);
        AddChild(_casterNenAura);

        for (int i = 0; i < CasterFlameCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                i % 2 == 0 ? NenGoldPalette : TransmuterAmberPalette,
                emission: 1.74f,
                jitterAmp: 0.10f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.10f);
            AddChild(ribbon);

            _casterFlames.Add(new FlameRibbonSpec
            {
                Ribbon = ribbon,
                BaseAngle = (i / (float)CasterFlameCount) * Mathf.Tau,
                Radius = (0.76f + 0.16f * (i % 2)) * _scale,
                Speed = 4.5f + i * 0.55f
            });
        }
    }

    private void SetupGoldenNenSaber()
    {
        _saberPivot = new Node3D
        {
            Position = _handOrigin,
            Visible = false
        };
        _saberExtensionNode = new Node3D();
        _saberPivot.AddChild(_saberExtensionNode);

        // Sleek 3.4m blazing golden-amber energy saber + dark burnt-amber core fuller for razor contrast
        ArrayMesh outerBladeMesh = VfxPrimitives.CreateSwordMesh(3.4f * _scale, 0.36f * _scale);
        Material outerCrystalMat = VfxPrimitives.CreateCrystalMaterial(NenGoldPalette, alpha: 0.92f, emission: 1.75f);

        _saberOuterMesh = new MeshInstance3D
        {
            Mesh = outerBladeMesh,
            MaterialOverride = outerCrystalMat,
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _saberExtensionNode.AddChild(_saberOuterMesh);

        ArrayMesh innerCoreMesh = VfxPrimitives.CreateSwordMesh(3.15f * _scale, 0.17f * _scale);
        StandardMaterial3D innerDarkMat = VfxPrimitives.CreateDarkCoreMaterial(DarkBurntAmberColor, NenGoldPalette.Primary, alpha: 0.95f);
        innerDarkMat.RenderPriority = 2;

        _saberInnerCoreMesh = new MeshInstance3D
        {
            Mesh = innerCoreMesh,
            MaterialOverride = innerDarkMat,
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
            Position = new Vector3(0.0f, 0.0f, -0.05f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _saberExtensionNode.AddChild(_saberInnerCoreMesh);

        AddChild(_saberPivot);

        _saberTrailRibbon = VfxPrimitives.CreateDynamicRibbon(NenGoldPalette, emission: 1.78f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_saberTrailRibbon, "core_width", 0.30f);
        VfxPrimitives.SetShaderParam(_saberTrailRibbon, "fade_ends", 0.08f);
        _saberTrailRibbon.Visible = false;
        AddChild(_saberTrailRibbon);
    }

    private void SetupCrescentSlashArcs()
    {
        Basis lookBasis = SafeLookAt(_forward, Vector3.Up);
        // Pitch strictly inside [-0.25, +0.25] rad for clean tactical horizontal + shallow-diagonal cleave
        Basis basisA = lookBasis * new Basis(Vector3.Forward, 0.14f);
        Basis basisB = lookBasis * new Basis(Vector3.Forward, -0.22f);

        // Arc A: Primary horizontal-tilted golden crescent with Mix-blended dark-burnt-amber backing
        _slashBackingA = VfxPrimitives.CreateSlashArc(
            radius: 2.6f * _scale,
            arcAngleDeg: 170.0f,
            thickness: 1.04f * _scale,
            palette: TransmuterAmberPalette,
            emission: 0.0f);
        _slashBackingMatA = VfxPrimitives.CreateDarkCoreMaterial(DarkBurntAmberColor, NenGoldPalette.Primary, alpha: 0.88f);
        _slashBackingMatA.RenderPriority = 0;
        _slashBackingMatA.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _slashBackingA.MaterialOverride = _slashBackingMatA;
        _slashBackingA.Position = _targetPos + Vector3.Up * (1.00f * _scale);
        _slashBackingA.Basis = basisA;
        _slashBackingA.Visible = false;
        AddChild(_slashBackingA);

        _slashArcA = VfxPrimitives.CreateSlashArc(
            radius: 2.6f * _scale,
            arcAngleDeg: 165.0f,
            thickness: 0.82f * _scale,
            palette: NenGoldPalette,
            emission: 2.3f);
        if (_slashArcA.MaterialOverride is Material matA)
        {
            matA.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_slashArcA, "trail_length", 0.58f);
        _slashArcA.Position = _targetPos + Vector3.Up * (1.03f * _scale);
        _slashArcA.Basis = basisA;
        _slashArcA.Visible = false;
        AddChild(_slashArcA);

        // Arc B: Intersecting shallow-diagonal golden-orange crescent with Mix-blended dark-burnt-amber backing
        _slashBackingB = VfxPrimitives.CreateSlashArc(
            radius: 2.5f * _scale,
            arcAngleDeg: 160.0f,
            thickness: 0.96f * _scale,
            palette: TransmuterAmberPalette,
            emission: 0.0f);
        _slashBackingMatB = VfxPrimitives.CreateDarkCoreMaterial(DarkBurntAmberColor, TransmuterAmberPalette.Primary, alpha: 0.86f);
        _slashBackingMatB.RenderPriority = 0;
        _slashBackingMatB.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _slashBackingB.MaterialOverride = _slashBackingMatB;
        _slashBackingB.Position = _targetPos + Vector3.Up * (1.06f * _scale);
        _slashBackingB.Basis = basisB;
        _slashBackingB.Visible = false;
        AddChild(_slashBackingB);

        _slashArcB = VfxPrimitives.CreateSlashArc(
            radius: 2.5f * _scale,
            arcAngleDeg: 155.0f,
            thickness: 0.76f * _scale,
            palette: TransmuterAmberPalette,
            emission: 2.25f);
        if (_slashArcB.MaterialOverride is Material matB)
        {
            matB.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_slashArcB, "trail_length", 0.58f);
        _slashArcB.Position = _targetPos + Vector3.Up * (1.09f * _scale);
        _slashArcB.Basis = basisB;
        _slashArcB.Visible = false;
        AddChild(_slashArcB);
    }

    private void SetupGroundTrenchAndParticles()
    {
        _groundScorchMark = VfxPrimitives.CreateGroundMark(
            radius: 2.40f * _scale,
            palette: TransmuterAmberPalette,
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
                radius: 1.15f * _scale,
                palette: TransmuterAmberPalette,
                patternType: 0,
                emission: 1.45f);
            mark.Position = points[i] + Vector3.Up * 0.044f;
            mark.Visible = false;
            AddChild(mark);
            _extraScorchMarks.Add(mark);
        }

        // Scorched floor slash trench along the cleave line
        for (int i = 0; i < _trenchPts.Length; i++)
        {
            float frac = (i / (float)(_trenchPts.Length - 1)) * 2.0f - 1.0f;
            _trenchPts[i] = _targetPos + _right * (frac * 2.35f * _scale) + _forward * (frac * 0.32f * _scale) + Vector3.Up * 0.068f;
        }

        _trenchDarkRibbon = VfxPrimitives.CreateDynamicRibbon(TransmuterAmberPalette, emission: 0.0f, jitterAmp: 0.0f);
        StandardMaterial3D darkTrenchMat = VfxPrimitives.CreateDarkCoreMaterial(DarkBurntAmberColor, TransmuterAmberPalette.Primary, alpha: 0.90f);
        darkTrenchMat.RenderPriority = 0;
        darkTrenchMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _trenchDarkRibbon.MaterialOverride = darkTrenchMat;
        VfxPrimitives.UpdateRibbon(_trenchDarkRibbon, _trenchPts, 0.34f * _scale, 0.34f * _scale);
        _trenchDarkRibbon.Visible = false;
        AddChild(_trenchDarkRibbon);

        _trenchGlowRibbon = VfxPrimitives.CreateDynamicRibbon(NenGoldPalette, emission: 1.78f, jitterAmp: 0.03f);
        if (_trenchGlowRibbon.MaterialOverride is Material trenchGlowMat)
        {
            trenchGlowMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_trenchGlowRibbon, "core_width", 0.28f);
        VfxPrimitives.SetShaderParam(_trenchGlowRibbon, "fade_ends", 0.14f);
        VfxPrimitives.UpdateRibbon(_trenchGlowRibbon, _trenchPts, 0.20f * _scale, 0.20f * _scale);
        _trenchGlowRibbon.Visible = false;
        AddChild(_trenchGlowRibbon);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.40f * _scale, 1.25f * _scale, NenGoldPalette, emission: 1.74f);
        _impactShockMat = _impactShockRing.MaterialOverride as StandardMaterial3D;
        _impactShockRing.Position = _targetPos + Vector3.Up * 0.09f;
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _risingEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.85f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: NenGoldPalette.Core,
            endColor: TransmuterAmberPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 55.0f,
            starSprite: true,
            additive: true);
        _risingEmbers.Position = _targetPos + Vector3.Up * (0.45f * _scale);
        _risingEmbers.Emitting = false;
        AddChild(_risingEmbers);

        _casterLight = VfxPrimitives.CreateDynamicLight(NenGoldPalette.LightColor, energy: 0.0f, range: 4.5f * _scale);
        _casterLight.Position = _casterPos + Vector3.Up * (1.25f * _scale);
        AddChild(_casterLight);

        _cleaveLight = VfxPrimitives.CreateDynamicLight(NenGoldPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _cleaveLight.Position = _targetPos + Vector3.Up * (1.25f * _scale);
        AddChild(_cleaveLight);
    }

    private void UpdateCasterNenAura(float t)
    {
        float sealAlpha = VfxKit.Span(t, 0.0f, Phase3Start + 0.15f, 0.18f);
        if (_casterSeal is not null)
        {
            _casterSeal.Visible = sealAlpha > 0.01f;
            float s = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.30f)));
            _casterSeal.Scale = new Vector3(s, 1.0f, s);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", sealAlpha);
        }

        float auraEnv = VfxKit.Span(t, 0.0f, Phase1End + 0.40f, 0.16f);
        if (_casterNenAura is not null)
        {
            _casterNenAura.Visible = auraEnv > 0.01f;
            float radPulse = 0.88f + 0.18f * auraEnv;
            _casterNenAura.Scale = new Vector3(radPulse, 0.78f + 0.32f * auraEnv, radPulse);
            VfxPrimitives.SetShaderParam(_casterNenAura, "alpha_scale", 0.88f * auraEnv);
        }

        for (int i = 0; i < _casterFlames.Count; i++)
        {
            FlameRibbonSpec spec = _casterFlames[i];
            spec.Ribbon.Visible = auraEnv > 0.02f;
            if (!spec.Ribbon.Visible)
            {
                continue;
            }

            for (int k = 0; k < CasterFlameSamples; k++)
            {
                float u = k / (float)(CasterFlameSamples - 1);
                float angle = spec.BaseAngle + t * spec.Speed + u * 2.1f;
                float r = spec.Radius * (1.0f - 0.28f * u);
                float y = (0.12f + u * 2.15f) * _scale;
                _flameBuffer[k] = _casterPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }

            VfxPrimitives.UpdateRibbon(spec.Ribbon, _flameBuffer, 0.18f * _scale, 0.05f * _scale);
            VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", auraEnv);
        }
    }

    private void UpdateGoldenNenSaber(float t)
    {
        if (_saberPivot is null || _saberExtensionNode is null)
        {
            return;
        }

        float extend = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f) / 0.38f));
        float retract = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.10f, t);
        float telescope = VfxKit.Clamp01(extend * retract);

        bool visible = telescope > 0.02f;
        _saberPivot.Visible = visible;
        if (!visible)
        {
            if (_saberTrailRibbon is not null)
            {
                _saberTrailRibbon.Visible = false;
            }
            return;
        }

        // Lunge smoothly from caster hand into cleave position during Phase 2, then pull back in Phase 3
        float lunge = VfxKit.SmoothStep(Phase1End, 0.78f, t) * (1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.10f, t));
        _saberPivot.Position = _handOrigin.Lerp(_cleaveOrigin, lunge);

        // Swing yaw: wind back right -> cleave A (-1.15 -> +1.15) -> cleave B (+1.15 -> -0.95) -> settle
        float yaw;
        float pitch;
        if (t < Phase1End)
        {
            yaw = Mathf.Lerp(0.18f, -1.15f, VfxKit.SmoothStep(0.32f, Phase1End, t));
            pitch = 0.08f;
        }
        else if (t < 0.98f)
        {
            float u = VfxKit.EaseInOutSine((t - Phase1End) / (0.98f - Phase1End));
            yaw = Mathf.Lerp(-1.15f, 1.15f, u);
            pitch = 0.14f;
        }
        else if (t < 1.32f)
        {
            float u = VfxKit.EaseOutCubic((t - 0.98f) / 0.34f);
            yaw = Mathf.Lerp(1.15f, -0.95f, u);
            pitch = Mathf.Lerp(0.14f, -0.22f, u);
        }
        else
        {
            float u = VfxKit.SmoothStep(1.32f, Phase3Start + 0.35f, t);
            yaw = Mathf.Lerp(-0.95f, 0.05f, u);
            pitch = Mathf.Lerp(-0.22f, 0.0f, u);
        }

        Basis aimBasis = SafeLookAt(_forward, Vector3.Up);
        _saberPivot.Basis = aimBasis * new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, pitch);
        _saberExtensionNode.Scale = new Vector3(1.0f, 1.0f, telescope);

        // Blade tip ribbon wake during the double cleave
        if (_saberTrailRibbon is not null)
        {
            float trailEnv = VfxKit.Span(t, Phase1End + 0.05f, 1.48f, 0.12f);
            _saberTrailRibbon.Visible = trailEnv > 0.02f;
            if (_saberTrailRibbon.Visible)
            {
                float radius = 2.65f * _scale;
                for (int k = 0; k < BladeTrailSamples; k++)
                {
                    float frac = k / (float)(BladeTrailSamples - 1);
                    float trailYaw = Mathf.Lerp(yaw - 0.75f * Mathf.Sign(yaw == 0.0f ? 1.0f : yaw), yaw, frac);
                    Basis b = aimBasis * new Basis(Vector3.Up, trailYaw) * new Basis(Vector3.Right, pitch);
                    Vector3 tipDir = -b.Z;
                    _bladeTrailBuffer[k] = _saberPivot.Position + tipDir * (radius * telescope);
                }
                VfxPrimitives.UpdateRibbon(_saberTrailRibbon, _bladeTrailBuffer, 0.06f * _scale, 0.28f * _scale);
                VfxPrimitives.SetShaderParam(_saberTrailRibbon, "alpha_scale", trailEnv);
            }
        }
    }

    private void UpdateCrescentSlashArcs(float t)
    {
        // Arc A peaks around ImpactTime = 0.88s and stays crisp through Phase 2
        float ageA = t - 0.72f;
        const float durA = 0.96f;
        bool visA = ageA >= 0.0f && ageA <= durA;
        if (_slashBackingA is not null && _slashBackingMatA is not null && _slashArcA is not null)
        {
            _slashBackingA.Visible = visA;
            _slashArcA.Visible = visA;
            if (visA)
            {
                float u = VfxKit.Clamp01(ageA / durA);
                float fade = VfxKit.SmoothStep(0.0f, 0.10f, u) * (1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u));
                float prog = 0.18f + 0.82f * VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.36f));
                _slashBackingMatA.AlbedoColor = new Color(DarkBurntAmberColor.R, DarkBurntAmberColor.G, DarkBurntAmberColor.B, 0.88f * fade);
                VfxPrimitives.SetShaderParam(_slashArcA, "progress", prog);
                VfxPrimitives.SetShaderParam(_slashArcA, "alpha_scale", fade);
            }
        }

        // Arc B triggers immediately after ImpactTime so at ImpactTime + 0.14f both intersecting cuts blaze cleanly
        float ageB = t - 0.90f;
        const float durB = 0.95f;
        bool visB = ageB >= 0.0f && ageB <= durB;
        if (_slashBackingB is not null && _slashBackingMatB is not null && _slashArcB is not null)
        {
            _slashBackingB.Visible = visB;
            _slashArcB.Visible = visB;
            if (visB)
            {
                float u = VfxKit.Clamp01(ageB / durB);
                float fade = VfxKit.SmoothStep(0.0f, 0.10f, u) * (1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u));
                float prog = 0.18f + 0.82f * VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.34f));
                _slashBackingMatB.AlbedoColor = new Color(DarkBurntAmberColor.R, DarkBurntAmberColor.G, DarkBurntAmberColor.B, 0.86f * fade);
                VfxPrimitives.SetShaderParam(_slashArcB, "progress", prog);
                VfxPrimitives.SetShaderParam(_slashArcB, "alpha_scale", fade);
            }
        }
    }

    private void UpdateGroundTrenchAndLights(float t)
    {
        float groundSpan = VfxKit.Span(t, ImpactTime - 0.06f, Duration - 0.10f, 0.24f);
        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (ImpactTime - 0.06f)) / 0.26f));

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

        if (_trenchDarkRibbon is not null)
        {
            _trenchDarkRibbon.Visible = groundSpan > 0.02f;
            if (_trenchDarkRibbon.MaterialOverride is StandardMaterial3D darkMat)
            {
                darkMat.AlbedoColor = new Color(DarkBurntAmberColor.R, DarkBurntAmberColor.G, DarkBurntAmberColor.B, 0.90f * groundSpan);
            }
        }

        if (_trenchGlowRibbon is not null)
        {
            _trenchGlowRibbon.Visible = groundSpan > 0.02f;
            VfxPrimitives.SetShaderParam(_trenchGlowRibbon, "alpha_scale", groundSpan);
        }

        float ringAge = t - ImpactTime;
        if (_impactShockRing is not null && _impactShockMat is not null)
        {
            bool visible = ringAge >= 0.0f && ringAge <= 0.65f;
            _impactShockRing.Visible = visible;
            if (visible)
            {
                float u = VfxKit.Clamp01(ringAge / 0.65f);
                float s = Mathf.Lerp(0.35f, 2.35f, VfxKit.EaseOutCubic(u));
                _impactShockRing.Scale = new Vector3(s, 1.0f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, u);
                Color c = NenGoldPalette.Primary;
                _impactShockMat.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }

        if (_risingEmbers is not null)
        {
            _risingEmbers.Emitting = t >= ImpactTime && t <= Duration - 0.25f;
        }

        if (_casterLight is not null)
        {
            float env = VfxKit.Span(t, 0.0f, Phase1End + 0.35f, 0.16f);
            _casterLight.LightEnergy = Mathf.Min(4.2f, 2.8f * env);
        }

        if (_cleaveLight is not null)
        {
            float env = VfxKit.Bell(t - (ImpactTime - 0.08f), 0.10f, 0.45f);
            _cleaveLight.LightEnergy = Mathf.Min(4.2f, 3.8f * env);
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
