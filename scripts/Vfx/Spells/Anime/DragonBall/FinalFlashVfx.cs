using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Dragon Ball Final Flash VFX: fierce Super Saiyan golden-yellow aura and crackling 24 Hz
/// lightning arcs flare around the caster as twin golden plasma spheres pull together from outstretched
/// hands and fuse into a blinding gold-white core, firing an ultra-wide solar-gold beam wrapped in
/// two violent 24 Hz spiraling lightning coils into a towering golden mushroom detonation and scorching crater.
/// </summary>
[VfxSpell("final_flash")]
public partial class FinalFlashVfx : VfxBaseEffect
{
    private const float ChargeEndTime = 0.85f;
    private const float FuseStartTime = 0.55f;
    private const float CollapseStartTime = 2.10f;
    private const int AuraArcCount = 4;
    private const int AuraArcSamples = 9;
    private const int CoilCount = 2;
    private const int CoilSamples = 26;
    private const int ShockwaveCount = 3;

    private static readonly VfxPalette GoldCorePalette = new(
        Core: Colors.White,
        Primary: new Color(1.00f, 0.94f, 0.52f, 1.0f),
        Secondary: new Color(1.00f, 0.72f, 0.08f, 1.0f),
        DarkAccent: new Color(0.30f, 0.16f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.44f, 1.0f));

    private static readonly VfxPalette SolarGoldPalette = new(
        Core: new Color(1.00f, 0.82f, 0.25f, 1.0f),
        Primary: new Color(1.00f, 0.56f, 0.02f, 1.0f),
        Secondary: new Color(0.76f, 0.22f, 0.01f, 1.0f),
        DarkAccent: new Color(0.28f, 0.11f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.84f, 0.24f, 1.0f));

    private readonly List<MeshInstance3D> _auraArcs = new();
    private readonly List<MeshInstance3D> _lightningCoils = new();
    private readonly List<MeshInstance3D> _shockwaves = new();
    private readonly Vector3[] _arcBuffer = new Vector3[AuraArcSamples];
    private readonly Vector3[] _coilBuffer = new Vector3[CoilSamples];

    private float _scale = 1.0f;
    private Vector3 _muzzlePos;
    private Vector3 _targetCenterPos;
    private Vector3 _aimDir;
    private Vector3 _beamRight;
    private Vector3 _beamUp;
    private float _distToTarget;
    private float _beamMaxLength;

    private MeshInstance3D? _casterAuraColumn;
    private MeshInstance3D? _casterAuraRing;
    private MeshInstance3D? _leftHandSphere;
    private MeshInstance3D? _rightHandSphere;
    private MeshInstance3D? _fusedCoreSphere;
    private MeshInstance3D? _beamCore;
    private MeshInstance3D? _beamOuter;
    private MeshInstance3D? _mushroomBaseDome;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _auraSparks;
    private CpuParticles3D? _collapseSparks;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.7f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 casterAnchor = Context.CasterPos + Vector3.Up * (0.95f * _scale);
        _targetCenterPos = Context.TargetPos + Vector3.Up * (0.95f * _scale);

        Vector3 delta = _targetCenterPos - casterAnchor;
        if (delta.LengthSquared() < 0.04f)
        {
            _aimDir = Vector3.Forward;
            _muzzlePos = casterAnchor + _aimDir * (0.55f * _scale);
            _distToTarget = 4.2f * _scale;
            _targetCenterPos = _muzzlePos + _aimDir * _distToTarget;
        }
        else
        {
            _aimDir = delta.Normalized();
            _muzzlePos = casterAnchor + _aimDir * (0.55f * _scale);
            _distToTarget = Mathf.Max(0.4f * _scale, (_targetCenterPos - _muzzlePos).Length());
        }

        _beamMaxLength = _distToTarget + 0.45f * _scale;
        Basis aligned = BuildAlignedYBasis(_aimDir);
        _beamRight = aligned.X;
        _beamUp = aligned.Z;

        SetupPhase1SuperSaiyanCharge();
        SetupPhase2BeamAndCoils();
        SetupPhase2MushroomDetonation();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.58f, 0.45f, -3.4f);

        CpuParticles3D goldenBurst = VfxPrimitives.CreateParticleBurst(
            count: 82,
            lifetime: 0.90f,
            speedMin: 3.6f * _scale,
            speedMax: 9.8f * _scale,
            scaleMin: 0.11f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: Colors.White,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f * _scale, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        goldenBurst.Position = _targetCenterPos;
        AddChild(goldenBurst);

        CpuParticles3D solarFlare = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.82f,
            speedMin: 2.0f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.54f * _scale,
            startColor: SolarGoldPalette.Primary,
            endColor: SolarGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f * _scale, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: true);
        solarFlare.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        AddChild(solarFlare);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.60f,
                speedMin: 1.6f * _scale,
                speedMax: 4.4f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.21f * _scale,
                startColor: GoldCorePalette.Core,
                endColor: SolarGoldPalette.Primary,
                gravity: new Vector3(0.0f, -1.6f * _scale, 0.0f),
                spread: 125.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.28f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1ChargeAndHands(t);
        UpdatePhase2BeamAndLightningCoils(t);
        UpdatePhase2MushroomDetonation(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupPhase1SuperSaiyanCharge()
    {
        _casterAuraColumn = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.35f * _scale,
            bottomRadius: 1.15f * _scale,
            height: 2.65f * _scale,
            palette: SolarGoldPalette,
            emission: 3.4f,
            scroll: new Vector2(0.4f, 4.2f));
        _casterAuraColumn.Position = Context.CasterPos + Vector3.Up * (1.30f * _scale);
        AddChild(_casterAuraColumn);

        _casterAuraRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.72f * _scale,
            outerRadius: 1.45f * _scale,
            palette: SolarGoldPalette,
            emission: 3.5f);
        _casterAuraRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_casterAuraRing);

        _leftHandSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.34f * _scale,
            palette: SolarGoldPalette,
            emission: 4.2f,
            displaceAmp: 0.05f);
        AddChild(_leftHandSphere);

        _rightHandSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.34f * _scale,
            palette: SolarGoldPalette,
            emission: 4.2f,
            displaceAmp: 0.05f);
        AddChild(_rightHandSphere);

        _fusedCoreSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.52f * _scale,
            palette: GoldCorePalette,
            emission: 5.8f,
            displaceAmp: 0.06f);
        _fusedCoreSphere.Position = _muzzlePos;
        _fusedCoreSphere.Visible = false;
        AddChild(_fusedCoreSphere);

        _auraArcs.Clear();
        for (int i = 0; i < AuraArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(GoldCorePalette, emission: 4.4f, jitterAmp: 0.02f);
            LightningBoltBuilder.ConfigureBoltRibbon(arc, coreWidth: 0.36f, fadeEnds: 0.04f);
            arc.Visible = false;
            AddChild(arc);
            _auraArcs.Add(arc);
        }
    }

    private void SetupPhase2BeamAndCoils()
    {
        _beamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.13f * _scale,
            bottomRadius: 0.13f * _scale,
            height: _beamMaxLength,
            palette: GoldCorePalette,
            emission: 2.2f,
            scroll: new Vector2(0.0f, -7.2f));
        VfxPrimitives.SetShaderParam(_beamCore, "fresnel_power", 1.1f);
        VfxPrimitives.SetShaderParam(_beamCore, "vertical_fade", 0.05f);
        _beamCore.Visible = false;
        AddChild(_beamCore);

        _beamOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.56f * _scale,
            bottomRadius: 0.56f * _scale,
            height: _beamMaxLength,
            palette: SolarGoldPalette,
            emission: 1.5f,
            scroll: new Vector2(0.45f, -5.6f));
        VfxPrimitives.SetShaderParam(_beamOuter, "alpha_scale", 0.85f);
        VfxPrimitives.SetShaderParam(_beamOuter, "fresnel_power", 1.35f);
        VfxPrimitives.SetShaderParam(_beamOuter, "vertical_fade", 0.05f);
        _beamOuter.Visible = false;
        AddChild(_beamOuter);

        _lightningCoils.Clear();
        for (int i = 0; i < CoilCount; i++)
        {
            MeshInstance3D coil = VfxPrimitives.CreateDynamicRibbon(SolarGoldPalette, emission: 2.1f, jitterAmp: 0.03f);
            LightningBoltBuilder.ConfigureBoltRibbon(coil, coreWidth: 0.34f, fadeEnds: 0.02f);
            VfxPrimitives.SetShaderParam(coil, "scroll_speed", 8.5f);
            coil.Visible = false;
            AddChild(coil);
            _lightningCoils.Add(coil);
        }
    }

    private void SetupPhase2MushroomDetonation()
    {
        _mushroomBaseDome = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: SolarGoldPalette,
            emission: 2.0f,
            displaceAmp: 0.10f);
        _mushroomBaseDome.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        _mushroomBaseDome.Visible = false;
        AddChild(_mushroomBaseDome);

        _shockwaves.Clear();
        for (int i = 0; i < ShockwaveCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.65f * _scale,
                outerRadius: 1.10f * _scale,
                palette: i == 0 ? GoldCorePalette : SolarGoldPalette,
                emission: 2.0f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.12f + i * 0.24f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockwaves.Add(ring);
        }

        _craterMark = VfxPrimitives.CreateGroundMark(
            radius: 2.2f * _scale,
            palette: SolarGoldPalette,
            patternType: 0,
            emission: 1.5f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);
    }

    private void SetupParticlesAndLights()
    {
        _auraSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.48f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: Colors.White,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, 4.2f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 42.0f,
            starSprite: true,
            additive: true);
        _auraSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _auraSparks.EmissionRingRadius = 1.15f * _scale;
        _auraSparks.EmissionRingInnerRadius = 0.45f * _scale;
        _auraSparks.EmissionRingHeight = 0.25f * _scale;
        _auraSparks.Position = Context.CasterPos + Vector3.Up * (0.18f * _scale);
        _auraSparks.Emitting = false;
        AddChild(_auraSparks);

        // Phase 3 (2.10-2.70s): beam collapses into glowing golden sparks drifting skyward
        _collapseSparks = VfxPrimitives.CreateContinuousParticles(
            count: 52,
            lifetime: 0.85f,
            speedMin: 0.6f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: GoldCorePalette.Core,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, 2.8f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _collapseSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _collapseSparks.EmissionBoxExtents = new Vector3(1.2f * _scale, 0.65f * _scale, (_distToTarget * 0.55f) + 1.2f * _scale);
        Vector3 upRef = Mathf.Abs(_aimDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        _collapseSparks.Transform = new Transform3D(
            Basis.LookingAt(_aimDir, upRef),
            _muzzlePos.Lerp(_targetCenterPos, 0.55f));
        _collapseSparks.Emitting = false;
        AddChild(_collapseSparks);

        _casterLight = VfxPrimitives.CreateDynamicLight(SolarGoldPalette.LightColor, energy: 0.0f, range: 12.0f * _scale);
        _casterLight.Position = _muzzlePos;
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(GoldCorePalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        AddChild(_impactLight);
    }

    private void UpdatePhase1ChargeAndHands(float t)
    {
        float chargeU = VfxKit.Clamp01(t / ChargeEndTime);
        float auraFade = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.14f))
            * (1.0f - VfxKit.SmoothStep(ChargeEndTime, ChargeEndTime + 0.35f, t));

        if (_casterAuraColumn is not null)
        {
            _casterAuraColumn.Visible = auraFade > 0.01f;
            if (auraFade > 0.01f)
            {
                float flare = 0.92f + 0.22f * Mathf.Sin(t * 28.0f);
                _casterAuraColumn.Scale = new Vector3(flare, Mathf.Lerp(0.55f, 1.15f, chargeU), flare);
                VfxPrimitives.SetShaderParam(_casterAuraColumn, "alpha_scale", 0.72f * auraFade);
                VfxPrimitives.SetShaderParam(_casterAuraColumn, "emission_strength", (3.2f + 2.0f * chargeU) * auraFade);
            }
        }

        if (_casterAuraRing is not null)
        {
            _casterAuraRing.Visible = auraFade > 0.01f;
            if (auraFade > 0.01f)
            {
                float ringExpand = Mathf.Lerp(0.75f, 1.40f, chargeU) * (0.94f + 0.14f * VfxKit.Flicker(t, 24.0f));
                _casterAuraRing.Scale = new Vector3(ringExpand, 1.0f, ringExpand);
                _casterAuraRing.Rotation = new Vector3(0.0f, t * 3.8f, 0.0f);
                ApplyRingAlpha(_casterAuraRing, SolarGoldPalette.Primary, auraFade, 3.5f);
            }
        }

        // Crackling 24 Hz yellow lightning arcs around caster
        int frame = LightningBoltBuilder.QuantizeFrame(t, 24.0f);
        for (int i = 0; i < _auraArcs.Count; i++)
        {
            MeshInstance3D arc = _auraArcs[i];
            if (auraFade <= 0.02f || t > ChargeEndTime + 0.15f)
            {
                arc.Visible = false;
                continue;
            }

            float angleA = VfxKit.Hash(frame, i, 101) * Mathf.Tau;
            float angleB = angleA + Mathf.Lerp(0.7f, 1.9f, VfxKit.Hash(frame, i, 211));
            float rA = (0.75f + 0.55f * VfxKit.Hash(frame, i, 307)) * _scale;
            float rB = (0.65f + 0.50f * VfxKit.Hash(frame, i, 409)) * _scale;
            float yA = Mathf.Lerp(0.15f, 1.15f, VfxKit.Hash(frame, i, 503)) * _scale;
            float yB = Mathf.Lerp(0.95f, 2.35f, VfxKit.Hash(frame, i, 607)) * _scale;

            Vector3 p0 = Context.CasterPos + new Vector3(Mathf.Cos(angleA) * rA, yA, Mathf.Sin(angleA) * rA);
            Vector3 p1 = Context.CasterPos + new Vector3(Mathf.Cos(angleB) * rB, yB, Mathf.Sin(angleB) * rB);
            LightningBoltBuilder.FillBoltPoints(_arcBuffer, p0, p1, 0.24f * _scale, frame, 900 + i * 73);

            arc.Visible = true;
            VfxPrimitives.UpdateRibbon(arc, _arcBuffer, 0.075f * _scale * auraFade, 0.045f * _scale * auraFade);
            LightningBoltBuilder.SetRibbonIntensity(arc, auraFade, 4.4f * auraFade);
        }

        // Two bright golden plasma spheres pull together from ±0.9f sides and fuse (0.55-0.85s)
        float pullU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - FuseStartTime) / (ChargeEndTime - FuseStartTime)));
        float sideDist = Mathf.Lerp(0.9f * _scale, 0.0f, pullU);
        float handFade = t <= ChargeEndTime ? (1.0f - VfxKit.SmoothStep(ChargeEndTime - 0.06f, ChargeEndTime, t)) : 0.0f;
        float handScale = Mathf.Lerp(0.25f, 1.05f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / FuseStartTime)))
            * (1.0f + 0.14f * Mathf.Sin(t * 32.0f));

        if (_leftHandSphere is not null && _rightHandSphere is not null)
        {
            bool showHands = handFade > 0.01f && t < ChargeEndTime;
            _leftHandSphere.Visible = showHands;
            _rightHandSphere.Visible = showHands;
            if (showHands)
            {
                _leftHandSphere.Position = _muzzlePos - _beamRight * sideDist;
                _rightHandSphere.Position = _muzzlePos + _beamRight * sideDist;
                _leftHandSphere.Scale = Vector3.One * handScale;
                _rightHandSphere.Scale = Vector3.One * handScale;
                VfxPrimitives.SetShaderParam(_leftHandSphere, "alpha_scale", handFade);
                VfxPrimitives.SetShaderParam(_rightHandSphere, "alpha_scale", handFade);
            }
        }

        if (_fusedCoreSphere is not null)
        {
            float fuseIn = VfxKit.SmoothStep(FuseStartTime + 0.10f, ChargeEndTime - 0.04f, t);
            float fuseOut = 1.0f - VfxKit.SmoothStep(ChargeEndTime, ChargeEndTime + 0.16f, t);
            float alpha = fuseIn * fuseOut;
            _fusedCoreSphere.Visible = alpha > 0.01f;
            if (alpha > 0.01f)
            {
                float s = Mathf.Lerp(0.45f, 1.55f, fuseIn) * (1.0f + 0.16f * Mathf.Sin(t * 44.0f)) * fuseOut;
                _fusedCoreSphere.Scale = Vector3.One * s;
                VfxPrimitives.SetShaderParam(_fusedCoreSphere, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_fusedCoreSphere, "emission_strength", 6.0f * alpha);
            }
        }
    }

    private void UpdatePhase2BeamAndLightningCoils(float t)
    {
        if (_beamCore is null || _beamOuter is null)
        {
            return;
        }

        if (t < ChargeEndTime || t >= Duration)
        {
            _beamCore.Visible = false;
            _beamOuter.Visible = false;
            for (int i = 0; i < _lightningCoils.Count; i++)
            {
                _lightningCoils[i].Visible = false;
            }
            return;
        }

        float fireAge = t - ChargeEndTime;
        float impactSpan = ImpactTime - ChargeEndTime;

        float currentLength;
        if (t <= ImpactTime)
        {
            float reachU = VfxKit.EaseOutCubic(VfxKit.Clamp01(fireAge / impactSpan));
            currentLength = Mathf.Lerp(0.30f * _scale, _distToTarget, reachU);
        }
        else
        {
            float overshootU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.18f));
            currentLength = Mathf.Lerp(_distToTarget, _beamMaxLength, overshootU);
        }

        float lengthFrac = VfxKit.Clamp01(currentLength / _beamMaxLength);

        float collapseU = VfxKit.Clamp01((t - CollapseStartTime) / (Duration - CollapseStartTime));
        float widthMul = Mathf.Lerp(1.0f, 0.04f, VfxKit.EaseInCubic(collapseU));
        float outerMul = Mathf.Lerp(1.0f, 0.06f, VfxKit.EaseOutCubic(collapseU));
        float coreFade = 1.0f - VfxKit.SmoothStep(Duration - 0.18f, Duration, t);
        float outerFade = 1.0f - VfxKit.SmoothStep(CollapseStartTime, Duration - 0.10f, t);

        float pulse = 0.94f + 0.12f * Mathf.Sin(t * 46.0f);
        Basis baseBasis = BuildAlignedYBasis(_aimDir);
        Vector3 mid = _muzzlePos + _aimDir * (currentLength * 0.5f);

        _beamCore.Visible = coreFade > 0.01f;
        _beamCore.Transform = new Transform3D(
            new Basis(baseBasis.X * (widthMul * pulse), baseBasis.Y * lengthFrac, baseBasis.Z * (widthMul * pulse)),
            mid);
        VfxPrimitives.SetShaderParam(_beamCore, "alpha_scale", 0.98f * coreFade);
        VfxPrimitives.SetShaderParam(_beamCore, "emission_strength", 2.2f * coreFade);

        _beamOuter.Visible = outerFade > 0.01f;
        _beamOuter.Transform = new Transform3D(
            new Basis(baseBasis.X * (outerMul * pulse), baseBasis.Y * lengthFrac, baseBasis.Z * (outerMul * pulse)),
            mid);
        VfxPrimitives.SetShaderParam(_beamOuter, "alpha_scale", 0.85f * outerFade);
        VfxPrimitives.SetShaderParam(_beamOuter, "dissolve", collapseU * 0.90f);
        VfxPrimitives.SetShaderParam(_beamOuter, "emission_strength", 1.5f * outerFade);

        // 2 jagged 24 Hz golden lightning coils clearly outside the 0.56f outer beam (radius: 0.82f)
        int frame = LightningBoltBuilder.QuantizeFrame(t, 24.0f);
        float coilFade = VfxKit.Clamp01(fireAge / 0.06f) * (1.0f - VfxKit.SmoothStep(CollapseStartTime, CollapseStartTime + 0.32f, t));

        for (int c = 0; c < _lightningCoils.Count; c++)
        {
            MeshInstance3D coil = _lightningCoils[c];
            if (coilFade <= 0.01f || currentLength < 0.25f * _scale)
            {
                coil.Visible = false;
                continue;
            }

            coil.Visible = true;
            float baseAngle = c * (Mathf.Tau / CoilCount) - (frame / 24.0f) * 18.0f;
            const float turns = 1.8f;

            for (int s = 0; s < CoilSamples; s++)
            {
                float u = s / (float)(CoilSamples - 1);
                float dist = u * currentLength;
                float envelope = Mathf.Sin(u * Mathf.Pi * 0.94f + 0.06f);
                float angle = baseAngle + u * turns * Mathf.Tau;

                float radialJitter = (VfxKit.Hash(frame, s, 400 + c * 97) * 2.0f - 1.0f) * (0.20f * _scale) * envelope;
                float tangentJitter = (VfxKit.Hash(frame, s, 700 + c * 97) * 2.0f - 1.0f) * (0.14f * _scale) * envelope;
                float r = Mathf.Max(0.45f * _scale, (0.82f * _scale * outerMul) * (0.72f + 0.28f * envelope) + radialJitter);

                Vector3 radialDir = _beamRight * Mathf.Cos(angle) + _beamUp * Mathf.Sin(angle);
                Vector3 tangentDir = -_beamRight * Mathf.Sin(angle) + _beamUp * Mathf.Cos(angle);
                _coilBuffer[s] = _muzzlePos + _aimDir * dist + radialDir * r + tangentDir * tangentJitter;
            }

            VfxPrimitives.UpdateRibbon(coil, _coilBuffer, 0.055f * _scale * coilFade, 0.085f * _scale * coilFade);
            LightningBoltBuilder.SetRibbonIntensity(coil, coilFade, 2.1f * coilFade);
        }
    }

    private void UpdatePhase2MushroomDetonation(float t)
    {
        if (t < ImpactTime)
        {
            if (_mushroomBaseDome is not null) _mushroomBaseDome.Visible = false;
            if (_craterMark is not null) _craterMark.Visible = false;
            for (int i = 0; i < _shockwaves.Count; i++)
            {
                _shockwaves[i].Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.55f));
        float dissolve = VfxKit.SmoothStep(0.75f, 1.45f, age);
        float alpha = (1.0f - dissolve) * 0.88f;

        if (_mushroomBaseDome is not null)
        {
            float r = Mathf.Lerp(0.45f, 1.35f, riseU) * _scale;
            _mushroomBaseDome.Visible = alpha > 0.01f;
            _mushroomBaseDome.Scale = new Vector3(r, r * 0.72f, r);
            VfxPrimitives.SetShaderParam(_mushroomBaseDome, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_mushroomBaseDome, "dissolve", dissolve * 0.90f);
            VfxPrimitives.SetShaderParam(_mushroomBaseDome, "emission_strength", 2.0f * (1.0f - 0.45f * dissolve));
        }

        for (int i = 0; i < _shockwaves.Count; i++)
        {
            MeshInstance3D ring = _shockwaves[i];
            float rAge = age - i * 0.10f;
            const float rSpan = 0.82f;
            if (rAge <= 0.0f || rAge >= rSpan)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(rAge / rSpan);
            float expand = Mathf.Lerp(0.55f, 4.7f - i * 0.45f, VfxKit.EaseOutCubic(u));
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(u);
            Color tint = i == 0 ? GoldCorePalette.Core : SolarGoldPalette.Primary;

            ring.Visible = ringAlpha > 0.01f;
            ring.Scale = new Vector3(expand, 1.0f, expand);
            ApplyRingAlpha(ring, tint, ringAlpha, 2.0f);
        }

        if (_craterMark is not null)
        {
            float prog = VfxKit.Clamp01(age / 0.24f);
            float fade = 1.0f - VfxKit.SmoothStep(CollapseStartTime, Duration, t);
            _craterMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_auraSparks is not null)
        {
            _auraSparks.Emitting = t >= 0.02f && t < ChargeEndTime + 0.10f;
        }

        if (_collapseSparks is not null)
        {
            _collapseSparks.Emitting = t >= CollapseStartTime - 0.05f && t < Duration - 0.12f;
        }

        if (_casterLight is not null)
        {
            if (t < ChargeEndTime)
            {
                float u = VfxKit.Clamp01(t / ChargeEndTime);
                _casterLight.LightEnergy = Mathf.Lerp(0.8f, 2.2f, u) * (0.82f + 0.18f * VfxKit.Flicker(t, 26.0f));
            }
            else
            {
                float fade = 1.0f - VfxKit.SmoothStep(CollapseStartTime, Duration, t);
                _casterLight.LightEnergy = 2.0f * fade;
            }
        }

        if (_impactLight is not null)
        {
            if (t < ImpactTime)
            {
                _impactLight.LightEnergy = 0.0f;
            }
            else
            {
                float spike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.58f) * 4.2f;
                float fade = 1.0f - VfxKit.SmoothStep(CollapseStartTime, Duration, t);
                _impactLight.LightEnergy = spike * fade;
            }
        }
    }

    private static Basis BuildAlignedYBasis(Vector3 yDir)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void ApplyRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }
}
