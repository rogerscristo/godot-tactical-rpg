using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Odin Summon — Gungnir VFX:
/// opens a royal violet-silver 8-point rune gate high diagonally above the target while a
/// colossal silver-violet spear charges with crackling lightning ribbons, plunges at blinding
/// speed into the battlefield with a diagonal shockwave, twin crossed crescent slashes,
/// cracked glowing impact crater, and violet lightning forks, then gleams and dissolves.
/// </summary>
[VfxSpell("odin_gungnir")]
public partial class OdinGungnirVfx : VfxBaseEffect
{
    private const int ChargeBoltCount = 3;
    private const int ForkBoltCount = 5;
    private const int BoltSamples = 14;
    private const int CometSamples = 12;
    private const float BoltFrameRate = 24.0f;

    private const float DiveStart = 0.65f;
    private const float DissolveStart = 1.60f;

    private static readonly VfxPalette RoyalVioletPalette = new(
        Core: new Color(0.96f, 0.94f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.42f, 1.00f, 1.0f),
        Secondary: new Color(0.30f, 0.12f, 0.64f, 1.0f),
        DarkAccent: new Color(0.08f, 0.03f, 0.18f, 1.0f),
        LightColor: new Color(0.80f, 0.64f, 1.00f, 1.0f));

    private static readonly VfxPalette SilverSteelPalette = new(
        Core: new Color(0.98f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.76f, 0.84f, 0.98f, 1.0f),
        Secondary: new Color(0.36f, 0.24f, 0.72f, 1.0f),
        DarkAccent: new Color(0.10f, 0.07f, 0.22f, 1.0f),
        LightColor: new Color(0.88f, 0.92f, 1.00f, 1.0f));

    private readonly Vector3[] _boltBuffer = new Vector3[BoltSamples];
    private readonly Vector3[] _cometBuffer = new Vector3[CometSamples];
    private readonly MeshInstance3D[] _chargeBolts = new MeshInstance3D[ChargeBoltCount];
    private readonly ForkBolt[] _forkBolts = new ForkBolt[ForkBoltCount];

    private float _scale;
    private Vector3 _gatePos;
    private Vector3 _diveDir;
    private Vector3 _spearStartCenter;
    private Vector3 _spearEmbedCenter;
    private Basis _spearAlignBasis;
    private Basis _gateBasis;

    private MeshInstance3D? _skyRuneGate;
    private MeshInstance3D? _floorTargetSeal;
    private Node3D? _spearRoot;
    private Material? _spearSilverMat;
    private Material? _spearBladeMat;
    private MeshInstance3D? _spearChargeSheath;
    private MeshInstance3D? _cometRibbon;
    private MeshInstance3D? _diagShockRing;
    private MeshInstance3D? _groundShockRing;
    private MeshInstance3D? _slashCrossA;
    private MeshInstance3D? _slashCrossB;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _embeddedSparks;
    private OmniLight3D? _gateLight;
    private OmniLight3D? _impactLight;

    private sealed class ForkBolt
    {
        public MeshInstance3D Ribbon = null!;
        public Vector3 EndPos;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _gatePos = Context.TargetPos + new Vector3(-2.1f, 4.1f, -1.5f) * _scale;
        _diveDir = (Context.TargetPos - _gatePos).Normalized();

        _spearStartCenter = _gatePos - _diveDir * (0.35f * _scale);
        _spearEmbedCenter = Context.TargetPos - _diveDir * (1.28f * _scale);

        _spearAlignBasis = BuildForwardBasis(_diveDir);
        _gateBasis = BuildUpBasis(-_diveDir);

        SetupGatesAndCrater();
        SetupGungnirSpear();
        SetupChargeAndForkLightning();
        SetupImpactRingsAndSlashes();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.52f, 0.38f, -3.0f);

        CpuParticles3D silverBurst = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.78f,
            speedMin: 3.2f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: SilverSteelPalette.Core,
            endColor: RoyalVioletPalette.Primary,
            gravity: new Vector3(0.0f, -3.8f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        silverBurst.Position = Context.TargetPos + Vector3.Up * (0.40f * _scale);
        AddChild(silverBurst);

        // Secondary bursts across extra AoE targets
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 12,
                lifetime: 0.56f,
                speedMin: 1.6f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: SilverSteelPalette.Core,
                endColor: RoyalVioletPalette.Primary,
                gravity: new Vector3(0.0f, -2.5f, 0.0f),
                spread: 145.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = Mathf.FloorToInt(Mathf.Max(0.0f, t) * BoltFrameRate);

        UpdateGates(t);
        UpdateGungnirSpear(t);
        UpdateChargeLightning(t, frame);
        UpdateImpactEffects(t, frame);
        UpdateParticlesAndLights(t);
    }

    private void SetupGatesAndCrater()
    {
        // Royal violet-silver rune gate (starPoints = 8) framed cleanly inside camera frustum
        _skyRuneGate = VfxPrimitives.CreateRuneSeal(1.65f * _scale, RoyalVioletPalette, starPoints: 8, spinSpeed: 1.25f, emission: 1.85f);
        _skyRuneGate.Position = _gatePos;
        _skyRuneGate.Basis = _gateBasis;
        VfxPrimitives.SetShaderParam(_skyRuneGate, "ring_count", 3.0f);
        VfxPrimitives.SetShaderParam(_skyRuneGate, "progress", 0.0f);
        AddChild(_skyRuneGate);

        // Ground lock-on target seal
        _floorTargetSeal = VfxPrimitives.CreateRuneSeal(1.65f * _scale, SilverSteelPalette, starPoints: 8, spinSpeed: -1.35f, emission: 1.55f);
        _floorTargetSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_floorTargetSeal, "progress", 0.0f);
        _floorTargetSeal.Visible = false;
        AddChild(_floorTargetSeal);

        // Cracked glowing impact crater (patternType = 2)
        _craterMark = VfxPrimitives.CreateGroundMark(3.15f * _scale, RoyalVioletPalette, patternType: 2, emission: 1.70f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);
    }

    private void SetupGungnirSpear()
    {
        _spearRoot = new Node3D
        {
            Position = _spearStartCenter,
            Basis = _spearAlignBasis,
            Visible = false
        };
        AddChild(_spearRoot);

        // Colossal gleaming silver-violet spear (CreateArrowMesh(3.2f) pointing along -Z)
        ArrayMesh arrowMesh = VfxPrimitives.CreateArrowMesh(3.2f * _scale);
        _spearSilverMat = VfxPrimitives.CreateCrystalMaterial(SilverSteelPalette, alpha: 0.98f, emission: 1.65f);
        MeshInstance3D mainSpear = new()
        {
            Mesh = arrowMesh,
            MaterialOverride = _spearSilverMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _spearRoot.AddChild(mainSpear);

        // Crystal blade sheen sheathing the spearhead along -Z
        ArrayMesh crystalBladeMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.22f * _scale, height: 1.35f * _scale, sides: 4);
        _spearBladeMat = VfxPrimitives.CreateCrystalMaterial(RoyalVioletPalette, alpha: 0.78f, emission: 1.75f);
        MeshInstance3D bladeSheen = new()
        {
            Mesh = crystalBladeMesh,
            MaterialOverride = _spearBladeMat,
            Position = new Vector3(0.0f, 0.0f, -0.52f * _scale),
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _spearRoot.AddChild(bladeSheen);

        // 2 angled cross-guard lugs framing Gungnir's lance silhouette
        ArrayMesh guardLugMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.11f * _scale, height: 0.62f * _scale, sides: 4);
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D guardLug = new()
            {
                Mesh = guardLugMesh,
                MaterialOverride = _spearBladeMat,
                Position = new Vector3(side * 0.06f * _scale, 0.0f, -0.62f * _scale),
                Rotation = new Vector3(-Mathf.Pi * 0.5f, -side * Mathf.DegToRad(54.0f), 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _spearRoot.AddChild(guardLug);
        }

        // Sleek energy sheath wrapping the charging/plunging spear
        _spearChargeSheath = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.18f * _scale,
            bottomRadius: 0.10f * _scale,
            height: 3.1f * _scale,
            palette: RoyalVioletPalette,
            emission: 1.50f,
            scroll: new Vector2(1.8f, -4.4f));
        _spearChargeSheath.Rotation = new Vector3(-Mathf.Pi * 0.5f, 0.0f, 0.0f);
        _spearRoot.AddChild(_spearChargeSheath);

        _cometRibbon = VfxPrimitives.CreateDynamicRibbon(SilverSteelPalette, emission: 1.85f, jitterAmp: 0.05f);
        VfxPrimitives.SetShaderParam(_cometRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_cometRibbon, "scroll_speed", 5.5f);
        _cometRibbon.Visible = false;
        AddChild(_cometRibbon);
    }

    private void SetupChargeAndForkLightning()
    {
        for (int i = 0; i < ChargeBoltCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? RoyalVioletPalette : SilverSteelPalette;
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.85f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(bolt, "fade_ends", 0.08f);
            bolt.Visible = false;
            AddChild(bolt);
            _chargeBolts[i] = bolt;
        }

        List<Vector3> forkEnds = CollectForkTargets();
        for (int i = 0; i < ForkBoltCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? RoyalVioletPalette : SilverSteelPalette;
            MeshInstance3D fork = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.90f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(fork, "core_width", 0.38f);
            VfxPrimitives.SetShaderParam(fork, "fade_ends", 0.06f);
            fork.Visible = false;
            AddChild(fork);

            _forkBolts[i] = new ForkBolt
            {
                Ribbon = fork,
                EndPos = forkEnds[i]
            };
        }
    }

    private void SetupImpactRingsAndSlashes()
    {
        // Diagonal shockwave perpendicular to spear dive direction
        _diagShockRing = VfxPrimitives.CreateShockRing(0.86f, 1.0f, SilverSteelPalette, emission: 1.85f);
        _diagShockRing.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _diagShockRing.Basis = _gateBasis;
        _diagShockRing.Visible = false;
        AddChild(_diagShockRing);

        // Ground-level horizontal shockwave ring
        _groundShockRing = VfxPrimitives.CreateShockRing(0.45f, 1.0f, RoyalVioletPalette, emission: 1.75f);
        _groundShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.09f, 0.0f);
        _groundShockRing.Visible = false;
        AddChild(_groundShockRing);

        // Twin crossed crescent slashes (CreateSlashArc)
        _slashCrossA = VfxPrimitives.CreateSlashArc(2.35f * _scale, 210.0f, 0.56f * _scale, SilverSteelPalette, emission: 1.95f);
        _slashCrossA.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashCrossA.Visible = false;
        AddChild(_slashCrossA);

        _slashCrossB = VfxPrimitives.CreateSlashArc(2.25f * _scale, 210.0f, 0.52f * _scale, RoyalVioletPalette, emission: 1.85f);
        _slashCrossB.Position = Context.TargetPos + Vector3.Up * (1.05f * _scale);
        _slashCrossB.Visible = false;
        AddChild(_slashCrossB);
    }

    private void SetupParticlesAndLights()
    {
        _embeddedSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.72f,
            speedMin: 1.1f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: SilverSteelPalette.Core,
            endColor: RoyalVioletPalette.Primary,
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            direction: Vector3.Up,
            spread: 130.0f,
            starSprite: true,
            additive: true);
        _embeddedSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _embeddedSparks.EmissionSphereRadius = 0.85f * _scale;
        _embeddedSparks.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        _embeddedSparks.Emitting = false;
        AddChild(_embeddedSparks);

        _gateLight = VfxPrimitives.CreateDynamicLight(RoyalVioletPalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _gateLight.Position = _gatePos - _diveDir * (0.8f * _scale);
        AddChild(_gateLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(SilverSteelPalette.LightColor, energy: 0.0f, range: 13.5f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_impactLight);
    }

    private List<Vector3> CollectForkTargets()
    {
        List<Vector3> result = new();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count && result.Count < ForkBoltCount; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            result.Add(points[i]);
        }

        while (result.Count < ForkBoltCount)
        {
            int idx = result.Count;
            float angle = (idx / (float)ForkBoltCount) * Mathf.Tau + 0.3f;
            float dist = Mathf.Lerp(2.3f, 3.4f, VfxKit.Hash(idx, 19, 7)) * _scale;
            result.Add(Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.0f, Mathf.Sin(angle) * dist));
        }

        return result;
    }

    private void UpdateGates(float t)
    {
        if (_skyRuneGate is not null)
        {
            float gateEnv = VfxKit.Span(t, 0.0f, 1.38f, 0.18f);
            _skyRuneGate.Visible = gateEnv > 0.01f;
            if (_skyRuneGate.Visible)
            {
                float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.32f));
                _skyRuneGate.Basis = _gateBasis.Rotated(_diveDir, t * 1.35f);
                _skyRuneGate.Scale = Vector3.One * open;
                VfxPrimitives.SetShaderParam(_skyRuneGate, "progress", gateEnv);
                VfxPrimitives.SetShaderParam(_skyRuneGate, "emission_strength", 1.85f * gateEnv);
                VfxPrimitives.SetShaderParam(_skyRuneGate, "time_offset", t);
            }
        }

        if (_floorTargetSeal is not null)
        {
            float lockEnv = VfxKit.Span(t, 0.22f, 1.28f, 0.16f);
            _floorTargetSeal.Visible = lockEnv > 0.01f;
            if (_floorTargetSeal.Visible)
            {
                float tighten = Mathf.Lerp(1.22f, 0.85f, VfxKit.Clamp01((t - 0.22f) / 0.65f));
                _floorTargetSeal.Scale = new Vector3(tighten, 1.0f, tighten);
                _floorTargetSeal.Rotation = new Vector3(0.0f, -t * 2.1f, 0.0f);
                VfxPrimitives.SetShaderParam(_floorTargetSeal, "progress", lockEnv);
                VfxPrimitives.SetShaderParam(_floorTargetSeal, "emission_strength", 1.55f * lockEnv);
                VfxPrimitives.SetShaderParam(_floorTargetSeal, "time_offset", t);
            }
        }
    }

    private void UpdateGungnirSpear(float t)
    {
        if (_spearRoot is null || _spearChargeSheath is null || _cometRibbon is null)
        {
            return;
        }

        float dissolve = VfxKit.SmoothStep(DissolveStart, Duration - 0.04f, t);
        if (t < 0.08f || dissolve >= 0.99f)
        {
            _spearRoot.Visible = false;
            _cometRibbon.Visible = false;
            return;
        }

        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.08f) / 0.34f));
        float diveU = t <= DiveStart
            ? 0.0f
            : VfxKit.EaseInExpo(VfxKit.Clamp01((t - DiveStart) / (ImpactTime - DiveStart)));

        // Subtle recoil pull-back just before plunge
        float pullBack = t < DiveStart
            ? Mathf.Sin(VfxKit.Clamp01((t - 0.20f) / 0.45f) * Mathf.Pi) * 0.65f * _scale
            : 0.0f;

        Vector3 currentPos = _spearStartCenter.Lerp(_spearEmbedCenter, diveU) - _diveDir * pullBack;
        float rollAngle = t < ImpactTime ? t * 9.0f : ImpactTime * 9.0f;

        _spearRoot.Visible = true;
        _spearRoot.Position = currentPos;
        _spearRoot.Basis = _spearAlignBasis.Rotated(_diveDir, rollAngle);
        _spearRoot.Scale = Vector3.One * (appear * (1.0f - 0.10f * dissolve));

        float chargePulse = t < DiveStart ? 0.85f + 0.35f * VfxKit.Flicker(t, 14.0f) : 1.0f;
        float impactFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.20f);
        float gleam = 1.0f + 0.30f * VfxKit.Bell(t - 1.62f, 0.06f, 0.28f);

        if (_spearSilverMat is ShaderMaterial silverSm)
        {
            silverSm.SetShaderParameter("emission_strength", (1.65f * chargePulse * gleam + 0.9f * impactFlash) * (1.0f - 0.45f * dissolve));
            silverSm.SetShaderParameter("alpha_val", 0.98f * (1.0f - dissolve));
            silverSm.SetShaderParameter("dissolve", dissolve);
        }

        if (_spearBladeMat is ShaderMaterial bladeSm)
        {
            bladeSm.SetShaderParameter("emission_strength", (1.75f * chargePulse + 0.8f * impactFlash) * (1.0f - 0.45f * dissolve));
            bladeSm.SetShaderParameter("alpha_val", 0.78f * (1.0f - dissolve));
            bladeSm.SetShaderParameter("dissolve", dissolve);
        }

        // Energy sheath around spear during charge and dive, fading right on impact
        float sheathFade = 1.0f - VfxKit.SmoothStep(ImpactTime - 0.04f, ImpactTime + 0.03f, t);
        _spearChargeSheath.Visible = sheathFade > 0.01f;
        if (_spearChargeSheath.Visible)
        {
            float sheathScale = t < ImpactTime ? 1.0f : 1.0f + 0.45f * VfxKit.Clamp01((t - ImpactTime) / 0.22f);
            _spearChargeSheath.Scale = new Vector3(sheathScale, 1.0f, sheathScale);
            VfxPrimitives.SetShaderParam(_spearChargeSheath, "alpha_scale", 0.74f * sheathFade);
            VfxPrimitives.SetShaderParam(_spearChargeSheath, "dissolve", 1.0f - sheathFade);
            VfxPrimitives.SetShaderParam(_spearChargeSheath, "time_offset", t);
        }

        // Blinding comet wake ribbon from sky gate down to spear tail during plunge
        float cometEnv = VfxKit.Span(t, DiveStart, 1.35f, 0.12f);
        if (cometEnv > 0.01f)
        {
            _cometRibbon.Visible = true;
            Vector3 tailPos = currentPos - _diveDir * (1.45f * _scale);
            Vector3 startPos = _gatePos.Lerp(tailPos, VfxKit.SmoothStep(ImpactTime, 1.35f, t));
            Vector3 side = _spearAlignBasis.X;

            for (int i = 0; i < CometSamples; i++)
            {
                float u = i / (float)(CometSamples - 1);
                Vector3 pt = startPos.Lerp(tailPos, u);
                float flutter = Mathf.Sin(u * Mathf.Pi * 2.5f - t * 20.0f) * 0.09f * _scale * (1.0f - u);
                _cometBuffer[i] = pt + side * flutter;
            }

            VfxPrimitives.UpdateRibbon(_cometRibbon, _cometBuffer, 0.08f * _scale * cometEnv, 0.56f * _scale * cometEnv);
            VfxPrimitives.SetShaderParam(_cometRibbon, "alpha_scale", 0.90f * cometEnv);
            VfxPrimitives.SetShaderParam(_cometRibbon, "time_offset", t);
        }
        else
        {
            _cometRibbon.Visible = false;
        }
    }

    private void UpdateChargeLightning(float t, int frame)
    {
        float chargeEnv = VfxKit.Span(t, 0.10f, DiveStart + 0.12f, 0.10f);
        if (chargeEnv <= 0.01f)
        {
            for (int i = 0; i < ChargeBoltCount; i++)
            {
                _chargeBolts[i].Visible = false;
            }
            return;
        }

        Vector3 axisRight = _gateBasis.X;
        Vector3 axisForward = _gateBasis.Z;

        for (int b = 0; b < ChargeBoltCount; b++)
        {
            MeshInstance3D bolt = _chargeBolts[b];
            bolt.Visible = true;

            float baseAngle = (b / (float)ChargeBoltCount) * Mathf.Tau + t * 2.4f;
            Vector3 startPt = _gatePos + (axisRight * Mathf.Cos(baseAngle) + axisForward * Mathf.Sin(baseAngle)) * (1.45f * _scale);
            Vector3 endPt = _spearStartCenter + _diveDir * ((b - 1) * 0.75f * _scale);

            FillJaggedBolt(_boltBuffer, startPt, endPt, 0.42f * _scale, frame, b * 31 + 7);
            VfxPrimitives.UpdateRibbon(bolt, _boltBuffer, 0.10f * _scale * chargeEnv, 0.16f * _scale * chargeEnv);
            VfxPrimitives.SetShaderParam(bolt, "alpha_scale", 0.85f * chargeEnv);
        }
    }

    private void UpdateImpactEffects(float t, int frame)
    {
        // Cracked glowing impact crater (patternType = 2)
        if (_craterMark is not null)
        {
            float craterAge = t - ImpactTime;
            float fade = 1.0f - VfxKit.SmoothStep(DissolveStart + 0.15f, Duration, t);
            if (craterAge <= 0.0f || fade <= 0.01f)
            {
                _craterMark.Visible = false;
            }
            else
            {
                float expand = VfxKit.EaseOutCubic(VfxKit.Clamp01(craterAge / 0.24f));
                _craterMark.Visible = true;
                _craterMark.Scale = new Vector3(expand, 1.0f, expand);
                VfxPrimitives.SetShaderParam(_craterMark, "progress", expand);
                VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
                VfxPrimitives.SetShaderParam(_craterMark, "time_offset", t);
            }
        }

        // Diagonal silver-violet shockwave + ground shockwave
        UpdateRing(_diagShockRing, t - ImpactTime, 0.56f, 2.1f * _scale, SilverSteelPalette.Primary, 1.85f, _gateBasis);
        UpdateRing(_groundShockRing, t - (ImpactTime + 0.05f), 0.62f, 4.8f * _scale, RoyalVioletPalette.Primary, 1.75f, Basis.Identity);

        // Twin crossed crescent slashes
        UpdateCrossSlash(_slashCrossA, t - ImpactTime, 0.44f, +1.0f);
        UpdateCrossSlash(_slashCrossB, t - (ImpactTime + 0.06f), 0.44f, -1.0f);

        // Violet lightning forks radiating from impact
        float forkAge = t - ImpactTime;
        float forkEnv = VfxKit.Bell(forkAge, 0.02f, 0.28f);
        for (int i = 0; i < ForkBoltCount; i++)
        {
            ForkBolt fb = _forkBolts[i];
            if (forkAge < 0.0f || forkAge >= 0.68f || forkEnv <= 0.01f)
            {
                fb.Ribbon.Visible = false;
                continue;
            }

            fb.Ribbon.Visible = true;
            Vector3 origin = Context.TargetPos + Vector3.Up * (0.45f * _scale);
            Vector3 target = fb.EndPos + Vector3.Up * (0.20f * _scale);
            FillJaggedBolt(_boltBuffer, origin, target, 0.46f * _scale, frame, 500 + i * 29);
            VfxPrimitives.UpdateRibbon(fb.Ribbon, _boltBuffer, 0.22f * _scale * forkEnv, 0.05f * _scale * forkEnv);
            VfxPrimitives.SetShaderParam(fb.Ribbon, "alpha_scale", 0.90f * forkEnv);
        }
    }

    private void UpdateCrossSlash(MeshInstance3D? slash, float age, float dur, float sign)
    {
        if (slash is null)
        {
            return;
        }

        if (age < 0.0f || age >= dur)
        {
            slash.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / dur);
        float alpha = 1.0f - VfxKit.SmoothStep(0.45f, 1.0f, u);
        float scale = Mathf.Lerp(0.75f, 1.48f, VfxKit.EaseOutCubic(u));

        slash.Visible = alpha > 0.01f;
        slash.Scale = Vector3.One * scale;
        slash.Rotation = new Vector3(
            Mathf.DegToRad(38.0f * sign),
            sign * (0.45f + u * 2.2f),
            Mathf.DegToRad(32.0f * sign));
        VfxPrimitives.SetShaderParam(slash, "progress", u);
        VfxPrimitives.SetShaderParam(slash, "alpha_scale", alpha);
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_embeddedSparks is not null)
        {
            _embeddedSparks.Emitting = t >= ImpactTime && t <= DissolveStart + 0.40f;
        }

        if (_gateLight is not null)
        {
            float chargeGlow = VfxKit.Span(t, 0.0f, 1.25f, 0.16f) * 1.6f;
            _gateLight.LightEnergy = chargeGlow;
        }

        if (_impactLight is not null)
        {
            float impactFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.36f) * 1.60f;
            float gleam = VfxKit.Span(t, ImpactTime, DissolveStart + 0.35f, 0.16f) * 0.70f;
            float fade = 1.0f - VfxKit.SmoothStep(DissolveStart + 0.10f, Duration, t);
            _impactLight.LightEnergy = Mathf.Min(1.6f, (impactFlash + gleam) * fade);
        }
    }

    private static void FillJaggedBolt(Vector3[] buffer, Vector3 start, Vector3 end, float amp, int frame, int seed)
    {
        Vector3 dir = end - start;
        Vector3 perpA = VfxKit.HorizontalPerpendicular(dir);
        Vector3 fwd = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Down;
        Vector3 perpB = fwd.Cross(perpA);
        perpB = perpB.LengthSquared() > 1e-6f ? perpB.Normalized() : Vector3.Up;

        int n = buffer.Length;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1);
            float env = Mathf.Sin(u * Mathf.Pi);
            float jA = (VfxKit.Hash(frame, i, seed) - 0.5f) * 2.0f * amp * env;
            float jB = (VfxKit.Hash(frame, i, seed + 97) - 0.5f) * 2.0f * amp * env;
            buffer[i] = start.Lerp(end, u) + perpA * jA + perpB * jB;
        }
    }

    private static void UpdateRing(
        MeshInstance3D? ring,
        float age,
        float duration,
        float maxRadius,
        Color tint,
        float baseEmission,
        Basis baseBasis)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / duration);
        float scale = Mathf.Lerp(0.45f, maxRadius, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);

        ring.Visible = alpha > 0.01f;
        ring.Basis = baseBasis * Basis.FromScale(new Vector3(scale, 1.0f, scale));

        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }

    private static Basis BuildForwardBasis(Vector3 forward)
    {
        Vector3 fwd = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
        Vector3 upRef = Mathf.Abs(fwd.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 right = fwd.Cross(upRef).Normalized();
        Vector3 up = right.Cross(fwd).Normalized();
        return new Basis(right, up, -fwd);
    }

    private static Basis BuildUpBasis(Vector3 upVec)
    {
        Vector3 up = upVec.LengthSquared() > 1e-6f ? upVec.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(up.Dot(Vector3.Forward)) > 0.94f ? Vector3.Right : Vector3.Forward;
        Vector3 right = up.Cross(refVec).Normalized();
        Vector3 forward = right.Cross(up).Normalized();
        return new Basis(right, up, forward);
    }
}
