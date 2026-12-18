using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Dragon Fist (Ryuken — Golden Shenron) VFX:
/// Phase 1 (0.0-0.75s): blazing Super Saiyan golden-amber ki aura cylinder (hollow_center = 0.78)
/// and jagged golden lightning ribbons erupt around CasterPos, condensing into an incandescent
/// golden fist-sphere at CasterPos + forward * 0.55m + Up * 0.95m.
/// Phase 2 (0.75-2.05s): at ImpactTime = 1.10s, a colossal serpentine Golden Shenron Dragon
/// bursts out of the caster's fist through TargetPos and coils majestically upward around the
/// target (Y = 0.4..4.3m) with an undulating tapered golden body ribbon, 1.7x sculpted horned
/// dragon head with ruby-red eyes and flowing whiskers, 10 spine-tracking dorsal fin spikes,
/// shattering golden shock rings, magma ground cracks, and starlight embers.
/// Phase 3 (2.05-2.75s): Golden Shenron soars higher and dissolves into golden star motes.
/// </summary>
[VfxSpell("dragon_fist")]
public sealed partial class DragonFistVfx : VfxBaseEffect
{
    private const float Phase1End = 0.75f;
    private const float Phase2End = 2.05f;
    private const int LightningCount = 5;
    private const int LightningSamples = 11;
    private const int FrontBodySamples = 14;
    private const int RearBodySamples = 18;
    private const int TotalBodySamples = FrontBodySamples + RearBodySamples - 1;
    private const int DorsalFinCount = 10;
    private const int WhiskerSamples = 9;
    private const int ShockRingCount = 3;

    private static readonly VfxPalette SuperSaiyanGoldPalette = new(
        Core: new Color(1.00f, 0.97f, 0.84f, 1.0f),      // #FFF8D6 incandescent gold
        Primary: new Color(1.00f, 0.83f, 0.22f, 1.0f),   // #FFD438 Super Saiyan gold
        Secondary: new Color(1.00f, 0.60f, 0.00f, 1.0f), // #FF9900 fiery amber
        DarkAccent: new Color(0.28f, 0.14f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.86f, 0.36f, 1.0f));

    private static readonly VfxPalette ShenronCorePalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.90f, 0.42f, 1.0f),
        Secondary: new Color(1.00f, 0.66f, 0.08f, 1.0f),
        DarkAccent: new Color(0.26f, 0.14f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.56f, 1.0f));

    private sealed class LightningSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float Angle { get; init; }
        public required float Radius { get; init; }
        public required float Seed { get; init; }
    }

    private sealed class ShockRingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float StartTime { get; init; }
        public required float MaxScale { get; init; }
    }

    private readonly List<LightningSpec> _auraLightning = new();
    private readonly List<MeshInstance3D> _dorsalFins = new();
    private readonly List<ShockRingSlot> _shockRings = new();
    private readonly Vector3[] _lightningBuffer = new Vector3[LightningSamples];
    private readonly Vector3[] _fullSpineBuffer = new Vector3[TotalBodySamples];
    private readonly Vector3[] _frontSpineBuffer = new Vector3[FrontBodySamples];
    private readonly Vector3[] _rearSpineBuffer = new Vector3[RearBodySamples];
    private readonly Vector3[] _whiskerLeftBuffer = new Vector3[WhiskerSamples];
    private readonly Vector3[] _whiskerRightBuffer = new Vector3[WhiskerSamples];

    private float _scale;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private Vector3 _forwardDir;
    private Vector3 _perpDir;
    private Vector3 _fistPos;

    private MeshInstance3D? _casterKiAura;
    private MeshInstance3D? _casterRuneSeal;
    private MeshInstance3D? _fistChargeSphere;
    private MeshInstance3D? _fistImpactRing;
    private StandardMaterial3D? _fistImpactRingMat;

    private MeshInstance3D? _dragonBodyFront;
    private MeshInstance3D? _dragonBodyRear;
    private MeshInstance3D? _dragonCoreFront;
    private MeshInstance3D? _dragonCoreRear;
    private Node3D? _dragonHeadRoot;
    private Material? _dragonHeadCrystalMat;
    private StandardMaterial3D? _dragonEyeMat;
    private MeshInstance3D? _whiskerLeft;
    private MeshInstance3D? _whiskerRight;

    private MeshInstance3D? _targetGroundMark;
    private CpuParticles3D? _chargeMotes;
    private CpuParticles3D? _dissolveStarMotes;
    private OmniLight3D? _fistLight;
    private OmniLight3D? _dragonLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.75f;
        ImpactTime = 1.10f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterPos = Context.CasterPos;
        _targetPos = Context.TargetPos;

        Vector3 flatDelta = new(_targetPos.X - _casterPos.X, 0.0f, _targetPos.Z - _casterPos.Z);
        if (flatDelta.LengthSquared() < 0.25f)
        {
            _forwardDir = Vector3.Forward;
            _casterPos = _targetPos - _forwardDir * (3.2f * _scale);
        }
        else
        {
            _forwardDir = flatDelta.Normalized();
        }

        _perpDir = VfxKit.HorizontalPerpendicular(_forwardDir);
        _fistPos = _casterPos + _forwardDir * (0.55f * _scale) + Vector3.Up * (0.95f * _scale);

        SetupPhase1AuraAndFist();
        SetupGoldenShenron();
        SetupImpactGroundAndParticles();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.56f, 0.44f, -3.4f);

        CpuParticles3D goldenStarBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.92f,
            speedMin: 3.2f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: ShenronCorePalette.Core,
            endColor: SuperSaiyanGoldPalette.Secondary,
            gravity: new Vector3(0.0f, -2.1f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        goldenStarBurst.Position = _targetPos + Vector3.Up * (0.85f * _scale);
        AddChild(goldenStarBurst);

        CpuParticles3D goldenFlare = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.80f,
            speedMin: 2.0f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.36f * _scale,
            startColor: SuperSaiyanGoldPalette.Primary,
            endColor: SuperSaiyanGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 135.0f,
            starSprite: false,
            additive: true);
        goldenFlare.Position = _targetPos + Vector3.Up * (0.65f * _scale);
        AddChild(goldenFlare);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1AuraAndFist(t);
        UpdateGoldenShenron(t);
        UpdateImpactGroundAndParticles(t);
        UpdateLights(t);
    }

    private void SetupPhase1AuraAndFist()
    {
        _casterRuneSeal = VfxPrimitives.CreateRuneSeal(
            1.15f * _scale,
            SuperSaiyanGoldPalette,
            starPoints: 6,
            spinSpeed: 2.0f,
            emission: 1.75f);
        _casterRuneSeal.Position = _casterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterRuneSeal);

        _casterKiAura = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.62f * _scale,
            bottomRadius: 0.88f * _scale,
            height: 2.35f * _scale,
            SuperSaiyanGoldPalette,
            emission: 1.78f,
            scroll: new Vector2(0.4f, -2.6f));
        VfxPrimitives.SetShaderParam(_casterKiAura, "hollow_center", 0.78f);
        _casterKiAura.Position = _casterPos + Vector3.Up * (1.175f * _scale);
        AddChild(_casterKiAura);

        _auraLightning.Clear();
        for (int i = 0; i < LightningCount; i++)
        {
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(
                ShenronCorePalette,
                emission: 1.8f,
                jitterAmp: 0.09f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(bolt, "scroll_speed", 7.5f);
            AddChild(bolt);

            _auraLightning.Add(new LightningSpec
            {
                Ribbon = bolt,
                Angle = (i / (float)LightningCount) * Mathf.Tau,
                Radius = (0.78f + 0.16f * (i % 2)) * _scale,
                Seed = i * 2.17f
            });
        }

        _fistChargeSphere = VfxPrimitives.CreateEnergySphere(
            0.34f * _scale,
            ShenronCorePalette,
            emission: 2.3f,
            displaceAmp: 0.05f * _scale);
        _fistChargeSphere.Position = _fistPos;
        AddChild(_fistChargeSphere);

        _fistImpactRing = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.78f * _scale,
            SuperSaiyanGoldPalette,
            emission: 1.78f);
        _fistImpactRingMat = _fistImpactRing.MaterialOverride as StandardMaterial3D;
        _fistImpactRing.Position = _fistPos;
        _fistImpactRing.Rotation = new Vector3(Mathf.Pi * 0.5f, Mathf.Atan2(_forwardDir.X, _forwardDir.Z), 0.0f);
        _fistImpactRing.Visible = false;
        AddChild(_fistImpactRing);
    }

    private void SetupGoldenShenron()
    {
        // Split body ribbon at midpoint so width tapers 0.65f (head/neck) -> 1.05f (torso) -> 0.30f (tail)
        _dragonBodyFront = VfxPrimitives.CreateDynamicRibbon(
            SuperSaiyanGoldPalette,
            emission: 1.8f,
            jitterAmp: 0.03f);
        VfxPrimitives.SetShaderParam(_dragonBodyFront, "core_width", 0.32f);
        VfxPrimitives.SetShaderParam(_dragonBodyFront, "fade_ends", 0.02f);
        VfxPrimitives.SetShaderParam(_dragonBodyFront, "scroll_speed", 4.2f);
        _dragonBodyFront.Visible = false;
        AddChild(_dragonBodyFront);

        _dragonBodyRear = VfxPrimitives.CreateDynamicRibbon(
            SuperSaiyanGoldPalette,
            emission: 1.8f,
            jitterAmp: 0.03f);
        VfxPrimitives.SetShaderParam(_dragonBodyRear, "core_width", 0.32f);
        VfxPrimitives.SetShaderParam(_dragonBodyRear, "fade_ends", 0.05f);
        VfxPrimitives.SetShaderParam(_dragonBodyRear, "scroll_speed", 4.2f);
        _dragonBodyRear.Visible = false;
        AddChild(_dragonBodyRear);

        _dragonCoreFront = VfxPrimitives.CreateDynamicRibbon(
            ShenronCorePalette,
            emission: 2.15f,
            jitterAmp: 0.015f);
        VfxPrimitives.SetShaderParam(_dragonCoreFront, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_dragonCoreFront, "fade_ends", 0.02f);
        _dragonCoreFront.Visible = false;
        AddChild(_dragonCoreFront);

        _dragonCoreRear = VfxPrimitives.CreateDynamicRibbon(
            ShenronCorePalette,
            emission: 2.15f,
            jitterAmp: 0.015f);
        VfxPrimitives.SetShaderParam(_dragonCoreRear, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_dragonCoreRear, "fade_ends", 0.06f);
        _dragonCoreRear.Visible = false;
        AddChild(_dragonCoreRear);

        // Sculpted 1.7x horned Golden Shenron Dragon Head pointing along local -Z
        _dragonHeadRoot = new Node3D
        {
            Visible = false,
            Scale = Vector3.One * (1.7f * _scale)
        };
        AddChild(_dragonHeadRoot);

        _dragonHeadCrystalMat = VfxPrimitives.CreateCrystalMaterial(
            SuperSaiyanGoldPalette,
            alpha: 0.96f,
            emission: 1.8f);

        MeshInstance3D cranium = VfxPrimitives.CreateEnergySphere(
            0.22f,
            ShenronCorePalette,
            emission: 2.0f,
            displaceAmp: 0.02f);
        cranium.Scale = new Vector3(1.05f, 0.88f, 1.35f);
        cranium.Position = new Vector3(0.0f, 0.04f, 0.02f);
        _dragonHeadRoot.AddChild(cranium);

        // Upper snout pointing forward (-Z)
        ArrayMesh snoutMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.15f, 0.56f, sides: 6);
        MeshInstance3D upperSnout = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = _dragonHeadCrystalMat,
            Position = new Vector3(0.0f, 0.03f, 0.04f),
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadRoot.AddChild(upperSnout);

        // Roaring lower jaw angled open
        ArrayMesh jawMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f, 0.44f, sides: 5);
        MeshInstance3D lowerJaw = new()
        {
            Mesh = jawMesh,
            MaterialOverride = _dragonHeadCrystalMat,
            Position = new Vector3(0.0f, -0.09f, 0.02f),
            Rotation = new Vector3(-Mathf.Pi * 0.5f - 0.24f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadRoot.AddChild(lowerJaw);

        // Twin swept golden Shenron antlers
        ArrayMesh antlerMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.055f, 0.58f, sides: 5);
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D antler = new()
            {
                Mesh = antlerMesh,
                MaterialOverride = _dragonHeadCrystalMat,
                Position = new Vector3(side * 0.11f, 0.16f, 0.08f),
                Rotation = new Vector3(Mathf.DegToRad(58.0f), 0.0f, side * Mathf.DegToRad(-24.0f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadRoot.AddChild(antler);
        }

        // Glowing ruby-red Shenron eyes
        SphereMesh eyeMesh = new()
        {
            Radius = 0.048f,
            Height = 0.096f,
            RadialSegments = 12,
            Rings = 8
        };
        _dragonEyeMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(1.00f, 0.08f, 0.12f, 1.0f),
            emissionEnergy: 2.4f,
            additive: false,
            unshaded: true);

        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D eye = new()
            {
                Mesh = eyeMesh,
                MaterialOverride = _dragonEyeMat,
                Position = new Vector3(side * 0.135f, 0.09f, -0.14f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadRoot.AddChild(eye);
        }

        // Flowing golden whiskers
        _whiskerLeft = VfxPrimitives.CreateDynamicRibbon(ShenronCorePalette, emission: 2.0f, jitterAmp: 0.025f);
        _whiskerRight = VfxPrimitives.CreateDynamicRibbon(ShenronCorePalette, emission: 2.0f, jitterAmp: 0.025f);
        _whiskerLeft.Visible = false;
        _whiskerRight.Visible = false;
        AddChild(_whiskerLeft);
        AddChild(_whiskerRight);

        // 10 golden dorsal fin spikes tracking along Shenron's spine
        _dorsalFins.Clear();
        ArrayMesh finMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f * _scale, 0.48f * _scale, sides: 4);
        for (int i = 0; i < DorsalFinCount; i++)
        {
            MeshInstance3D fin = new()
            {
                Mesh = finMesh,
                MaterialOverride = _dragonHeadCrystalMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(fin);
            _dorsalFins.Add(fin);
        }
    }

    private void SetupImpactGroundAndParticles()
    {
        _targetGroundMark = VfxPrimitives.CreateGroundMark(
            2.45f * _scale,
            SuperSaiyanGoldPalette,
            patternType: 2,
            emission: 1.65f);
        _targetGroundMark.Position = _targetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _targetGroundMark.Visible = false;
        AddChild(_targetGroundMark);

        _shockRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < ShockRingCount; i++)
        {
            float baseInner = 0.35f * _scale;
            float baseOuter = (0.72f + i * 0.12f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                baseInner,
                baseOuter,
                SuperSaiyanGoldPalette,
                emission: 1.78f - i * 0.10f);
            StandardMaterial3D? mat = ring.MaterialOverride as StandardMaterial3D;
            Vector3 center = i < points.Count ? points[i] : _targetPos;
            if (i == 0)
            {
                center = _targetPos;
            }

            ring.Position = center + new Vector3(0.0f, (0.08f + i * 0.03f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _shockRings.Add(new ShockRingSlot
            {
                Ring = ring,
                Material = mat!,
                StartTime = ImpactTime - 0.04f + i * 0.14f,
                MaxScale = (3.4f + i * 0.7f) * _scale / baseOuter
            });
        }

        _chargeMotes = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.65f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: ShenronCorePalette.Core,
            endColor: SuperSaiyanGoldPalette.Primary,
            gravity: new Vector3(0.0f, 2.8f, 0.0f),
            direction: Vector3.Up,
            spread: 50.0f,
            starSprite: true,
            additive: true);
        _chargeMotes.Position = _casterPos + Vector3.Up * (0.35f * _scale);
        _chargeMotes.Emitting = true;
        AddChild(_chargeMotes);

        _dissolveStarMotes = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.95f,
            speedMin: 0.8f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: ShenronCorePalette.Core,
            endColor: SuperSaiyanGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _dissolveStarMotes.Position = _targetPos + Vector3.Up * (2.6f * _scale);
        _dissolveStarMotes.Emitting = false;
        AddChild(_dissolveStarMotes);
    }

    private void SetupLights()
    {
        _fistLight = VfxPrimitives.CreateDynamicLight(
            SuperSaiyanGoldPalette.LightColor,
            energy: 0.0f,
            range: 5.5f * _scale);
        _fistLight.Position = _fistPos;
        AddChild(_fistLight);

        _dragonLight = VfxPrimitives.CreateDynamicLight(
            SuperSaiyanGoldPalette.LightColor,
            energy: 0.0f,
            range: 7.5f * _scale);
        _dragonLight.Position = _targetPos + Vector3.Up * (2.0f * _scale);
        AddChild(_dragonLight);
    }

    private void UpdatePhase1AuraAndFist(float t)
    {
        float auraSpan = VfxKit.Span(t, 0.0f, 1.20f, 0.16f);
        if (_casterRuneSeal is not null)
        {
            _casterRuneSeal.Visible = auraSpan > 0.01f;
            VfxPrimitives.SetShaderParam(_casterRuneSeal, "progress", VfxKit.SmoothStep(0.0f, 0.35f, t));
            VfxPrimitives.SetShaderParam(_casterRuneSeal, "emission_strength", 1.75f * auraSpan);
        }

        if (_casterKiAura is not null)
        {
            _casterKiAura.Visible = auraSpan > 0.01f;
            if (_casterKiAura.Visible)
            {
                float flare = 1.0f + 0.10f * Mathf.Sin(t * 16.0f);
                _casterKiAura.Scale = new Vector3(flare, 0.90f + 0.25f * auraSpan, flare);
                _casterKiAura.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
                VfxPrimitives.SetShaderParam(_casterKiAura, "alpha_scale", 0.88f * auraSpan);
            }
        }

        float boltVis = VfxKit.Span(t, 0.05f, 1.10f, 0.14f);
        for (int i = 0; i < _auraLightning.Count; i++)
        {
            LightningSpec spec = _auraLightning[i];
            spec.Ribbon.Visible = boltVis > 0.01f;
            if (!spec.Ribbon.Visible)
            {
                continue;
            }

            float baseAngle = spec.Angle + t * 2.4f;
            for (int p = 0; p < LightningSamples; p++)
            {
                float u = p / (float)(LightningSamples - 1);
                float a = baseAngle + u * 1.1f;
                float r = spec.Radius * (1.0f - 0.32f * u);
                float jag = Mathf.Sin(t * 26.0f + spec.Seed + u * 9.0f) * 0.16f * _scale * Mathf.Sin(u * Mathf.Pi);
                Vector3 pt = _casterPos + new Vector3(
                    Mathf.Cos(a) * (r + jag),
                    (0.15f + u * 2.15f) * _scale,
                    Mathf.Sin(a) * (r + jag));
                _lightningBuffer[p] = pt;
            }

            VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", boltVis);
            VfxPrimitives.UpdateRibbon(spec.Ribbon, _lightningBuffer, 0.10f * _scale, 0.04f * _scale);
        }

        if (_fistChargeSphere is not null)
        {
            float charge = VfxKit.SmoothStep(0.05f, Phase1End, t);
            float vanish = 1.0f - VfxKit.SmoothStep(Phase1End + 0.10f, Phase1End + 0.36f, t);
            bool vis = charge > 0.01f && vanish > 0.01f;
            _fistChargeSphere.Visible = vis;
            if (vis)
            {
                float s = Mathf.Lerp(0.25f, 1.15f, VfxKit.EaseOutBack(charge)) * (1.0f + 0.08f * Mathf.Sin(t * 24.0f));
                _fistChargeSphere.Scale = Vector3.One * s;
                VfxPrimitives.SetShaderParam(_fistChargeSphere, "alpha_scale", vanish);
            }
        }

        if (_fistImpactRing is not null && _fistImpactRingMat is not null)
        {
            float u = (t - (Phase1End - 0.03f)) / 0.36f;
            _fistImpactRing.Visible = u >= 0.0f && u <= 1.0f;
            if (_fistImpactRing.Visible)
            {
                float s = Mathf.Lerp(0.35f, 2.25f, VfxKit.EaseOutCubic(u));
                _fistImpactRing.Scale = new Vector3(s, 1.0f, s);
                Color c = SuperSaiyanGoldPalette.Primary;
                _fistImpactRingMat.AlbedoColor = new Color(c.R, c.G, c.B, 0.90f * (1.0f - u));
            }
        }
    }

    private Vector3 EvaluateDragonPath(float s, float t)
    {
        float u = VfxKit.Clamp01(s);
        float swayPhase = t * 7.5f - u * 12.0f;

        if (u <= 0.36f)
        {
            // Explosive Ryuken lunge straight out of caster's fist through TargetPos
            float k = u / 0.36f;
            Vector3 targetEntry = _targetPos + Vector3.Up * (0.78f * _scale);
            Vector3 basePt = _fistPos.Lerp(targetEntry, k);
            float wave = Mathf.Sin(k * Mathf.Pi) * 0.22f * _scale * Mathf.Sin(swayPhase);
            return basePt + _perpDir * wave;
        }

        // Majestic ascending helical coil around TargetPos inside Y = 0.4..4.3m
        float h = (u - 0.36f) / 0.64f;
        float theta = h * Mathf.Tau * 1.65f + Mathf.Atan2(_forwardDir.Z, _forwardDir.X);
        float coilRadius = Mathf.Lerp(1.22f, 0.84f, h) * _scale;
        float height = Mathf.Lerp(0.78f, 4.10f, VfxKit.EaseOutQuad(h)) * _scale;
        float radialWave = 0.10f * _scale * Mathf.Sin(swayPhase);

        return _targetPos + new Vector3(
            Mathf.Cos(theta) * (coilRadius + radialWave),
            Mathf.Clamp(height, 0.40f * _scale, 4.25f * _scale),
            Mathf.Sin(theta) * (coilRadius + radialWave));
    }

    private void UpdateGoldenShenron(float t)
    {
        float dissolve = VfxKit.SmoothStep(Phase2End, Duration - 0.08f, t);
        float dragonAlpha = VfxKit.SmoothStep(Phase1End - 0.02f, Phase1End + 0.08f, t) * (1.0f - dissolve);

        bool active = dragonAlpha > 0.01f && t >= Phase1End - 0.02f;
        if (!active)
        {
            SetDragonVisibility(false);
            return;
        }

        SetDragonVisibility(true);

        // Head progress: bursts from fist (0.0 at 0.75s) -> strikes TargetPos (0.42 at 1.05s) -> coils upward (0.70 at 1.24s) -> apex (1.0 at 2.05s)
        float flightU = VfxKit.Clamp01((t - Phase1End) / (Phase2End - Phase1End));
        float headS = Mathf.Lerp(0.06f, 1.00f, VfxKit.EaseOutQuad(flightU));
        float tailS = Mathf.Max(0.0f, headS - Mathf.Lerp(0.18f, 0.50f, VfxKit.SmoothStep(0.0f, 0.45f, flightU)));
        tailS = Mathf.Min(1.0f, tailS + dissolve * 0.35f);

        if (headS - tailS < 0.04f)
        {
            headS = Mathf.Min(1.0f, tailS + 0.04f);
        }

        // Sample spine from head (index 0) to tail (index TotalBodySamples - 1)
        for (int i = 0; i < TotalBodySamples; i++)
        {
            float frac = i / (float)(TotalBodySamples - 1);
            float s = Mathf.Lerp(headS, tailS, frac);
            _fullSpineBuffer[i] = EvaluateDragonPath(s, t);
        }

        Array.Copy(_fullSpineBuffer, 0, _frontSpineBuffer, 0, FrontBodySamples);
        Array.Copy(_fullSpineBuffer, FrontBodySamples - 1, _rearSpineBuffer, 0, RearBodySamples);

        // Body width: 0.65f (neck/head) -> 1.05f (muscular torso) -> 0.30f (tail tip)
        if (_dragonBodyFront is not null)
        {
            VfxPrimitives.SetShaderParam(_dragonBodyFront, "alpha_scale", dragonAlpha);
            VfxPrimitives.UpdateRibbon(_dragonBodyFront, _frontSpineBuffer, 0.65f * _scale, 1.05f * _scale);
        }

        if (_dragonBodyRear is not null)
        {
            VfxPrimitives.SetShaderParam(_dragonBodyRear, "alpha_scale", dragonAlpha);
            VfxPrimitives.UpdateRibbon(_dragonBodyRear, _rearSpineBuffer, 1.05f * _scale, 0.30f * _scale);
        }

        if (_dragonCoreFront is not null)
        {
            VfxPrimitives.SetShaderParam(_dragonCoreFront, "alpha_scale", dragonAlpha * 0.90f);
            VfxPrimitives.UpdateRibbon(_dragonCoreFront, _frontSpineBuffer, 0.24f * _scale, 0.40f * _scale);
        }

        if (_dragonCoreRear is not null)
        {
            VfxPrimitives.SetShaderParam(_dragonCoreRear, "alpha_scale", dragonAlpha * 0.90f);
            VfxPrimitives.UpdateRibbon(_dragonCoreRear, _rearSpineBuffer, 0.40f * _scale, 0.10f * _scale);
        }

        // Orient 1.7x sculpted dragon head at spine tip along forward tangent
        Vector3 headPos = _fullSpineBuffer[0];
        Vector3 headBack = _fullSpineBuffer[1];
        Vector3 headTangent = (headPos - headBack).LengthSquared() > 1e-6f
            ? (headPos - headBack).Normalized()
            : _forwardDir;

        if (_dragonHeadRoot is not null)
        {
            Basis headBasis = SafeLookAt(headTangent, Vector3.Up);
            _dragonHeadRoot.Transform = new Transform3D(headBasis, headPos);
            _dragonHeadRoot.Scale = Vector3.One * (1.7f * _scale * (1.0f - 0.35f * dissolve));

            if (_dragonHeadCrystalMat is ShaderMaterial csm)
            {
                csm.SetShaderParameter("dissolve", dissolve);
                csm.SetShaderParameter("alpha_val", 0.96f * dragonAlpha);
            }

            if (_dragonEyeMat is not null)
            {
                _dragonEyeMat.AlbedoColor = new Color(1.0f, 0.08f, 0.12f, dragonAlpha);
                _dragonEyeMat.EmissionEnergyMultiplier = 2.4f * dragonAlpha;
            }

            // Update flowing whiskers from head sides
            Vector3 headRight = headBasis.X;
            Vector3 headUp = headBasis.Y;
            UpdateWhisker(_whiskerLeft, _whiskerLeftBuffer, headPos, headTangent, headRight, headUp, -1.0f, t, dragonAlpha);
            UpdateWhisker(_whiskerRight, _whiskerRightBuffer, headPos, headTangent, headRight, headUp, 1.0f, t, dragonAlpha);
        }

        // Track 10 golden dorsal fin spikes along the spine
        for (int i = 0; i < _dorsalFins.Count; i++)
        {
            MeshInstance3D fin = _dorsalFins[i];
            float u = (i + 1) / (float)(DorsalFinCount + 2);
            float sampleF = u * (TotalBodySamples - 2);
            int idx = Mathf.Clamp(Mathf.FloorToInt(sampleF), 0, TotalBodySamples - 2);
            float frac = sampleF - idx;

            Vector3 p0 = _fullSpineBuffer[idx];
            Vector3 p1 = _fullSpineBuffer[idx + 1];
            Vector3 finPos = p0.Lerp(p1, frac);
            Vector3 tangent = (p0 - p1).LengthSquared() > 1e-6f ? (p0 - p1).Normalized() : Vector3.Up;

            // Point fin outward/upward from coil center
            Vector3 radialOut = new Vector3(finPos.X - _targetPos.X, 0.45f * _scale, finPos.Z - _targetPos.Z);
            Vector3 finDir = radialOut.LengthSquared() > 1e-4f
                ? (radialOut.Normalized() * 0.72f + Vector3.Up * 0.45f - tangent * 0.25f).Normalized()
                : Vector3.Up;

            Basis finBasis = SafeLookAt(finDir, tangent) * new Basis(Vector3.Right, -Mathf.Pi * 0.5f);
            float finSize = Mathf.Lerp(1.10f, 0.65f, u) * (1.0f - 0.35f * dissolve);
            fin.Transform = new Transform3D(finBasis, finPos);
            fin.Scale = Vector3.One * finSize;
        }
    }

    private void UpdateWhisker(
        MeshInstance3D? whisker,
        Vector3[] buffer,
        Vector3 headPos,
        Vector3 headTangent,
        Vector3 headRight,
        Vector3 headUp,
        float sideSign,
        float t,
        float alpha)
    {
        if (whisker is null)
        {
            return;
        }

        Vector3 anchor = headPos + headTangent * (0.45f * _scale) + headRight * (sideSign * 0.22f * _scale);
        for (int i = 0; i < buffer.Length; i++)
        {
            float u = i / (float)(buffer.Length - 1);
            float wave = Mathf.Sin(t * 14.0f - u * 4.5f + sideSign) * 0.14f * _scale * u;
            buffer[i] = anchor
                - headTangent * (u * 1.15f * _scale)
                + headRight * (sideSign * (0.20f + 0.52f * u) * _scale)
                + headUp * (wave + 0.12f * u * _scale);
        }

        VfxPrimitives.SetShaderParam(whisker, "alpha_scale", alpha);
        VfxPrimitives.UpdateRibbon(whisker, buffer, 0.085f * _scale, 0.02f * _scale);
    }

    private void SetDragonVisibility(bool visible)
    {
        if (_dragonBodyFront is not null) _dragonBodyFront.Visible = visible;
        if (_dragonBodyRear is not null) _dragonBodyRear.Visible = visible;
        if (_dragonCoreFront is not null) _dragonCoreFront.Visible = visible;
        if (_dragonCoreRear is not null) _dragonCoreRear.Visible = visible;
        if (_dragonHeadRoot is not null) _dragonHeadRoot.Visible = visible;
        if (_whiskerLeft is not null) _whiskerLeft.Visible = visible;
        if (_whiskerRight is not null) _whiskerRight.Visible = visible;
        for (int i = 0; i < _dorsalFins.Count; i++)
        {
            _dorsalFins[i].Visible = visible;
        }
    }

    private void UpdateImpactGroundAndParticles(float t)
    {
        if (_targetGroundMark is not null)
        {
            float open = VfxKit.SmoothStep(ImpactTime - 0.06f, ImpactTime + 0.14f, t);
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.10f, Duration, t);
            _targetGroundMark.Visible = open > 0.01f && fade > 0.01f;
            if (_targetGroundMark.Visible)
            {
                VfxPrimitives.SetShaderParam(_targetGroundMark, "progress", open);
                VfxPrimitives.SetShaderParam(_targetGroundMark, "fade", fade);
            }
        }

        for (int i = 0; i < _shockRings.Count; i++)
        {
            ShockRingSlot slot = _shockRings[i];
            float u = (t - slot.StartTime) / 0.62f;
            bool visible = u >= 0.0f && u <= 1.0f;
            slot.Ring.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float s = Mathf.Lerp(0.32f, slot.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u)) * VfxKit.SmoothStep(0.0f, 0.10f, u);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            Color c = SuperSaiyanGoldPalette.Primary;
            slot.Material.AlbedoColor = new Color(c.R, c.G, c.B, 0.90f * alpha);
        }

        if (_chargeMotes is not null)
        {
            _chargeMotes.Emitting = t <= Phase1End + 0.25f;
        }

        if (_dissolveStarMotes is not null)
        {
            _dissolveStarMotes.Emitting = t >= ImpactTime && t <= Duration - 0.22f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_fistLight is not null)
        {
            float charge = VfxKit.Span(t, 0.0f, Phase1End + 0.35f, 0.16f);
            _fistLight.LightEnergy = 2.8f * charge;
        }

        if (_dragonLight is not null)
        {
            float rise = VfxKit.SmoothStep(Phase1End, ImpactTime + 0.06f, t);
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration, t);
            _dragonLight.LightEnergy = Mathf.Min(4.2f, 4.0f * rise * fade);
            if (_dragonHeadRoot is not null && _dragonHeadRoot.Visible)
            {
                _dragonLight.Position = _dragonHeadRoot.Position.Lerp(_targetPos + Vector3.Up * (1.5f * _scale), 0.45f);
            }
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
