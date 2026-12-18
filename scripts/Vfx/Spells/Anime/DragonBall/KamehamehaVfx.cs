using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Dragon Ball Kamehameha VFX: intense azure-white plasma charge sphere at the caster's hands
/// with inward-streaming ki sparks and ground-shaking aura ring, erupting into a colossal multi-layered
/// electric-blue and pure-white ki wave with spiraling wind ribbons and backward muzzle shock rings,
/// slamming the target into an expanding blue-white detonation dome, scorch trench, and roaring spark blast.
/// </summary>
[VfxSpell("kamehameha")]
public partial class KamehamehaVfx : VfxBaseEffect
{
    private const float ChargeEndTime = 0.78f;
    private const float PinchStartTime = 2.05f;
    private const int WindRibbonCount = 3;
    private const int WindRibbonSamples = 22;
    private const int MuzzleRingCount = 3;

    private static readonly VfxPalette KamehamehaCorePalette = new(
        Core: Colors.White,
        Primary: new Color(0.84f, 0.97f, 1.00f, 1.0f),
        Secondary: new Color(0.24f, 0.74f, 1.00f, 1.0f),
        DarkAccent: new Color(0.03f, 0.14f, 0.36f, 1.0f),
        LightColor: new Color(0.56f, 0.90f, 1.00f, 1.0f));

    private static readonly VfxPalette KamehamehaAzurePalette = new(
        Core: new Color(0.25f, 0.72f, 1.00f, 1.0f),
        Primary: new Color(0.02f, 0.38f, 0.98f, 1.0f),
        Secondary: new Color(0.01f, 0.14f, 0.72f, 1.0f),
        DarkAccent: new Color(0.02f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.26f, 0.78f, 1.00f, 1.0f));

    private readonly List<MeshInstance3D> _windRibbons = new();
    private readonly List<MeshInstance3D> _muzzleRings = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[WindRibbonSamples];

    private float _scale = 1.0f;
    private Vector3 _muzzlePos;
    private Vector3 _targetCenterPos;
    private Vector3 _aimDir;
    private Vector3 _beamRight;
    private Vector3 _beamUp;
    private float _distToTarget;
    private float _beamMaxLength;

    private MeshInstance3D? _chargeOuterSphere;
    private MeshInstance3D? _chargeInnerCore;
    private MeshInstance3D? _casterAuraRing;
    private MeshInstance3D? _beamCore;
    private MeshInstance3D? _beamOuter;
    private MeshInstance3D? _muzzleFlare;
    private MeshInstance3D? _muzzleFlareCore;
    private MeshInstance3D? _detonationDome;
    private MeshInstance3D? _detonationInnerFlash;
    private MeshInstance3D? _scorchTrench;
    private CpuParticles3D? _inwardSparks;
    private CpuParticles3D? _casterDust;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 casterAnchor = Context.CasterPos + Vector3.Up * (0.85f * _scale);
        _targetCenterPos = Context.TargetPos + Vector3.Up * (0.9f * _scale);

        Vector3 delta = _targetCenterPos - casterAnchor;
        if (delta.LengthSquared() < 0.04f)
        {
            _aimDir = Vector3.Forward;
            _muzzlePos = casterAnchor + _aimDir * (0.58f * _scale);
            _distToTarget = 4.0f * _scale;
            _targetCenterPos = _muzzlePos + _aimDir * _distToTarget;
        }
        else
        {
            _aimDir = delta.Normalized();
            _muzzlePos = casterAnchor + _aimDir * (0.58f * _scale);
            _distToTarget = Mathf.Max(0.4f * _scale, (_targetCenterPos - _muzzlePos).Length());
        }

        _beamMaxLength = _distToTarget + 0.35f * _scale;
        Basis aligned = BuildAlignedYBasis(_aimDir);
        _beamRight = aligned.X;
        _beamUp = aligned.Z;

        SetupPhase1Charge();
        SetupPhase2WaveAndDetonation();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.45f, -3.2f);

        CpuParticles3D sparkBlast = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 0.85f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.11f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: Colors.White,
            endColor: KamehamehaAzurePalette.Primary,
            gravity: new Vector3(0.0f, -2.6f * _scale, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        sparkBlast.Position = _targetCenterPos;
        AddChild(sparkBlast);

        CpuParticles3D plasmaRoar = VfxPrimitives.CreateParticleBurst(
            count: 40,
            lifetime: 0.78f,
            speedMin: 2.0f * _scale,
            speedMax: 6.0f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.50f * _scale,
            startColor: KamehamehaAzurePalette.Primary,
            endColor: KamehamehaAzurePalette.Secondary,
            gravity: new Vector3(0.0f, 1.2f * _scale, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: true);
        plasmaRoar.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        AddChild(plasmaRoar);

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
                lifetime: 0.55f,
                speedMin: 1.6f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.19f * _scale,
                startColor: KamehamehaCorePalette.Core,
                endColor: KamehamehaAzurePalette.Primary,
                gravity: new Vector3(0.0f, -1.8f * _scale, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.28f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1Charge(t);
        UpdatePhase2BeamAndRibbons(t);
        UpdatePhase2MuzzleShockRings(t);
        UpdatePhase2DetonationAndScorch(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupPhase1Charge()
    {
        _chargeOuterSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.42f * _scale,
            palette: KamehamehaAzurePalette,
            emission: 3.8f,
            displaceAmp: 0.07f);
        _chargeOuterSphere.Position = _muzzlePos;
        AddChild(_chargeOuterSphere);

        _chargeInnerCore = VfxPrimitives.CreateEnergySphere(
            radius: 0.22f * _scale,
            palette: KamehamehaCorePalette,
            emission: 5.5f,
            displaceAmp: 0.025f);
        _chargeInnerCore.Position = _muzzlePos;
        AddChild(_chargeInnerCore);

        _casterAuraRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.58f * _scale,
            outerRadius: 1.15f * _scale,
            palette: KamehamehaAzurePalette,
            emission: 3.4f);
        _casterAuraRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_casterAuraRing);
    }

    private void SetupPhase2WaveAndDetonation()
    {
        _beamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.11f * _scale,
            bottomRadius: 0.11f * _scale,
            height: _beamMaxLength,
            palette: KamehamehaCorePalette,
            emission: 2.2f,
            scroll: new Vector2(0.0f, -6.5f));
        VfxPrimitives.SetShaderParam(_beamCore, "fresnel_power", 1.1f);
        VfxPrimitives.SetShaderParam(_beamCore, "vertical_fade", 0.05f);
        _beamCore.Visible = false;
        AddChild(_beamCore);

        _beamOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.50f * _scale,
            bottomRadius: 0.50f * _scale,
            height: _beamMaxLength,
            palette: KamehamehaAzurePalette,
            emission: 1.6f,
            scroll: new Vector2(0.35f, -5.2f));
        VfxPrimitives.SetShaderParam(_beamOuter, "alpha_scale", 0.82f);
        VfxPrimitives.SetShaderParam(_beamOuter, "fresnel_power", 1.3f);
        VfxPrimitives.SetShaderParam(_beamOuter, "vertical_fade", 0.05f);
        _beamOuter.Visible = false;
        AddChild(_beamOuter);

        _muzzleFlare = VfxPrimitives.CreateEnergySphere(
            radius: 0.28f * _scale,
            palette: KamehamehaAzurePalette,
            emission: 1.85f,
            displaceAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_muzzleFlare, "fresnel_power", 1.7f);
        _muzzleFlare.Position = _muzzlePos;
        _muzzleFlare.Visible = false;
        AddChild(_muzzleFlare);

        _muzzleFlareCore = VfxPrimitives.CreateEnergySphere(
            radius: 0.13f * _scale,
            palette: KamehamehaCorePalette,
            emission: 2.2f,
            displaceAmp: 0.02f);
        _muzzleFlareCore.Position = _muzzlePos;
        _muzzleFlareCore.Visible = false;
        AddChild(_muzzleFlareCore);

        _windRibbons.Clear();
        for (int i = 0; i < WindRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(KamehamehaAzurePalette, emission: 2.0f, jitterAmp: 0.06f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 7.2f);
            VfxPrimitives.SetShaderParam(ribbon, "time_offset", i * 1.1f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _windRibbons.Add(ribbon);
        }

        _muzzleRings.Clear();
        for (int i = 0; i < MuzzleRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.35f * _scale,
                outerRadius: 0.60f * _scale,
                palette: i == 0 ? KamehamehaCorePalette : KamehamehaAzurePalette,
                emission: 2.4f);
            ring.Visible = false;
            AddChild(ring);
            _muzzleRings.Add(ring);
        }

        // Unit sphere capped cleanly at radius = 1.4f * _scale on detonation
        _detonationDome = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: KamehamehaAzurePalette,
            emission: 2.2f,
            displaceAmp: 0.10f);
        _detonationDome.Position = Context.TargetPos + Vector3.Up * (0.28f * _scale);
        _detonationDome.Visible = false;
        AddChild(_detonationDome);

        _detonationInnerFlash = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: KamehamehaCorePalette,
            emission: 2.8f,
            displaceAmp: 0.04f);
        _detonationInnerFlash.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _detonationInnerFlash.Visible = false;
        AddChild(_detonationInnerFlash);

        _scorchTrench = VfxPrimitives.CreateGroundMark(
            radius: 2.35f * _scale,
            palette: KamehamehaAzurePalette,
            patternType: 0,
            emission: 2.8f);
        _scorchTrench.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _scorchTrench.Visible = false;
        AddChild(_scorchTrench);
    }

    private void SetupParticlesAndLights()
    {
        _inwardSparks = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.36f,
            speedMin: 0.3f * _scale,
            speedMax: 0.9f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: Colors.White,
            endColor: KamehamehaAzurePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _inwardSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _inwardSparks.EmissionSphereRadius = 1.65f * _scale;
        _inwardSparks.RadialAccelMin = -11.0f * _scale;
        _inwardSparks.RadialAccelMax = -6.5f * _scale;
        _inwardSparks.Position = _muzzlePos;
        _inwardSparks.Emitting = false;
        AddChild(_inwardSparks);

        _casterDust = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.45f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: new Color(0.75f, 0.92f, 1.00f, 0.72f),
            endColor: new Color(0.20f, 0.65f, 0.98f, 0.0f),
            gravity: new Vector3(0.0f, 1.8f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 95.0f,
            starSprite: false,
            additive: true);
        _casterDust.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _casterDust.EmissionRingRadius = 1.15f * _scale;
        _casterDust.EmissionRingInnerRadius = 0.55f * _scale;
        _casterDust.EmissionRingHeight = 0.15f * _scale;
        _casterDust.Position = Context.CasterPos + new Vector3(0.0f, 0.10f * _scale, 0.0f);
        _casterDust.Emitting = false;
        AddChild(_casterDust);

        _casterLight = VfxPrimitives.CreateDynamicLight(KamehamehaAzurePalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _casterLight.Position = _muzzlePos;
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(KamehamehaCorePalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _impactLight.Position = _targetCenterPos;
        AddChild(_impactLight);
    }

    private void UpdatePhase1Charge(float t)
    {
        float chargeU = VfxKit.Clamp01(t / ChargeEndTime);
        float pulse = 1.0f + 0.18f * Mathf.Sin(t * 36.0f) + 0.10f * (VfxKit.Flicker(t, 28.0f) - 0.5f);

        if (_chargeOuterSphere is not null && _chargeInnerCore is not null)
        {
            float postFade = 1.0f - VfxKit.SmoothStep(ChargeEndTime, ChargeEndTime + 0.14f, t);
            bool visible = postFade > 0.01f;
            _chargeOuterSphere.Visible = visible;
            _chargeInnerCore.Visible = visible;

            if (visible)
            {
                float buildScale = Mathf.Lerp(0.35f, 1.38f, VfxKit.EaseOutCubic(chargeU)) * pulse * postFade;
                _chargeOuterSphere.Scale = Vector3.One * buildScale;
                _chargeInnerCore.Scale = Vector3.One * (buildScale * (1.0f + 0.25f * chargeU));
                VfxPrimitives.SetShaderParam(_chargeOuterSphere, "emission_strength", (3.2f + 2.8f * chargeU) * postFade);
                VfxPrimitives.SetShaderParam(_chargeOuterSphere, "alpha_scale", 0.92f * postFade);
                VfxPrimitives.SetShaderParam(_chargeInnerCore, "emission_strength", (4.8f + 3.0f * chargeU) * postFade);
                VfxPrimitives.SetShaderParam(_chargeInnerCore, "alpha_scale", postFade);
            }
        }

        if (_casterAuraRing is not null)
        {
            float ringIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.16f));
            float ringOut = 1.0f - VfxKit.SmoothStep(ChargeEndTime + 0.10f, ChargeEndTime + 0.40f, t);
            float alpha = ringIn * ringOut;
            _casterAuraRing.Visible = alpha > 0.01f;
            if (alpha > 0.01f)
            {
                float jitter = 0.92f + 0.22f * VfxKit.Flicker(t, 26.0f);
                float expand = Mathf.Lerp(0.6f, 1.35f, chargeU) * jitter;
                _casterAuraRing.Scale = new Vector3(expand, 1.0f, expand);
                _casterAuraRing.Rotation = new Vector3(
                    0.06f * (VfxKit.Flicker(t + 0.3f, 22.0f) - 0.5f),
                    t * 4.5f,
                    0.06f * (VfxKit.Flicker(t + 0.7f, 22.0f) - 0.5f));
                ApplyRingAlpha(_casterAuraRing, KamehamehaAzurePalette.Primary, alpha, 3.4f);
            }
        }
    }

    private void UpdatePhase2BeamAndRibbons(float t)
    {
        if (_beamCore is null || _beamOuter is null)
        {
            return;
        }

        if (t < ChargeEndTime || t >= Duration)
        {
            _beamCore.Visible = false;
            _beamOuter.Visible = false;
            if (_muzzleFlare is not null)
            {
                _muzzleFlare.Visible = false;
            }
            if (_muzzleFlareCore is not null)
            {
                _muzzleFlareCore.Visible = false;
            }
            for (int i = 0; i < _windRibbons.Count; i++)
            {
                _windRibbons[i].Visible = false;
            }
            return;
        }

        float fireAge = t - ChargeEndTime;
        float impactSpan = ImpactTime - ChargeEndTime;

        float currentLength;
        if (t <= ImpactTime)
        {
            float reachU = VfxKit.EaseOutCubic(VfxKit.Clamp01(fireAge / impactSpan));
            currentLength = Mathf.Lerp(0.25f * _scale, _distToTarget, reachU);
        }
        else
        {
            float overshootU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.18f));
            currentLength = Mathf.Lerp(_distToTarget, _beamMaxLength, overshootU);
        }

        float lengthFrac = VfxKit.Clamp01(currentLength / _beamMaxLength);

        // Phase 3 (2.05-2.65s): pinch thin to a razor white thread and fade out cleanly
        float pinchU = VfxKit.Clamp01((t - PinchStartTime) / (Duration - PinchStartTime));
        float coreRadiusMul = Mathf.Lerp(1.0f, 0.045f, VfxKit.EaseInCubic(pinchU));
        float outerRadiusMul = Mathf.Lerp(1.0f, 0.08f, VfxKit.EaseOutCubic(pinchU));
        float coreFade = 1.0f - VfxKit.SmoothStep(Duration - 0.16f, Duration, t);
        float outerFade = 1.0f - VfxKit.SmoothStep(PinchStartTime, Duration - 0.10f, t);

        float pulse = 0.94f + 0.10f * Mathf.Sin(t * 42.0f) + 0.06f * (VfxKit.Flicker(t, 26.0f) - 0.5f);
        Basis baseBasis = BuildAlignedYBasis(_aimDir);
        Vector3 mid = _muzzlePos + _aimDir * (currentLength * 0.5f);

        _beamCore.Visible = coreFade > 0.01f;
        _beamCore.Transform = new Transform3D(
            new Basis(baseBasis.X * (coreRadiusMul * pulse), baseBasis.Y * lengthFrac, baseBasis.Z * (coreRadiusMul * pulse)),
            mid);
        VfxPrimitives.SetShaderParam(_beamCore, "alpha_scale", 0.98f * coreFade);
        VfxPrimitives.SetShaderParam(_beamCore, "emission_strength", Mathf.Lerp(2.2f, 1.6f, pinchU) * coreFade);

        _beamOuter.Visible = outerFade > 0.01f;
        _beamOuter.Transform = new Transform3D(
            new Basis(baseBasis.X * (outerRadiusMul * pulse), baseBasis.Y * lengthFrac, baseBasis.Z * (outerRadiusMul * pulse)),
            mid);
        VfxPrimitives.SetShaderParam(_beamOuter, "alpha_scale", 0.82f * outerFade);
        VfxPrimitives.SetShaderParam(_beamOuter, "dissolve", VfxKit.SmoothStep(PinchStartTime + 0.08f, Duration - 0.10f, t) * 0.92f);
        VfxPrimitives.SetShaderParam(_beamOuter, "emission_strength", 1.6f * outerFade);

        if (_muzzleFlare is not null)
        {
            float flareFade = 1.0f - VfxKit.SmoothStep(PinchStartTime, PinchStartTime + 0.35f, t);
            _muzzleFlare.Visible = flareFade > 0.01f;
            float flareScale = (0.85f + 0.20f * VfxKit.Flicker(t, 30.0f)) * flareFade;
            _muzzleFlare.Scale = Vector3.One * flareScale;
            VfxPrimitives.SetShaderParam(_muzzleFlare, "alpha_scale", 0.90f * flareFade);
            VfxPrimitives.SetShaderParam(_muzzleFlare, "emission_strength", 1.85f * flareFade);

            if (_muzzleFlareCore is not null)
            {
                _muzzleFlareCore.Visible = flareFade > 0.01f;
                _muzzleFlareCore.Scale = Vector3.One * flareScale;
                VfxPrimitives.SetShaderParam(_muzzleFlareCore, "alpha_scale", flareFade);
                VfxPrimitives.SetShaderParam(_muzzleFlareCore, "emission_strength", 2.2f * flareFade);
            }
        }

        // 3 spiraling energy wind ribbons wrapping the beam
        float ribbonFade = (1.0f - VfxKit.SmoothStep(PinchStartTime - 0.05f, PinchStartTime + 0.30f, t))
            * VfxKit.Clamp01(fireAge / 0.08f);

        for (int r = 0; r < _windRibbons.Count; r++)
        {
            MeshInstance3D ribbon = _windRibbons[r];
            if (ribbonFade <= 0.01f || currentLength < 0.2f * _scale)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float basePhase = (r / (float)_windRibbons.Count) * Mathf.Tau - fireAge * 14.0f;
            float helixTurns = 2.6f;

            for (int s = 0; s < WindRibbonSamples; s++)
            {
                float u = s / (float)(WindRibbonSamples - 1);
                float dist = u * currentLength;
                float envelope = Mathf.Sin(u * Mathf.Pi * 0.92f + 0.08f);
                float radius = (0.62f * _scale) * (0.45f + 0.55f * envelope) * outerRadiusMul;
                float angle = basePhase + u * helixTurns * Mathf.Tau;

                Vector3 offset = (_beamRight * Mathf.Cos(angle) + _beamUp * Mathf.Sin(angle)) * radius;
                _ribbonBuffer[s] = _muzzlePos + _aimDir * dist + offset;
            }

            float wStart = 0.07f * _scale * ribbonFade;
            float wEnd = 0.11f * _scale * ribbonFade;
            VfxPrimitives.UpdateRibbon(ribbon, _ribbonBuffer, wStart, wEnd);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", ribbonFade);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 2.0f * ribbonFade);
        }
    }

    private void UpdatePhase2MuzzleShockRings(float t)
    {
        Basis ringBasis = BuildAlignedYBasis(_aimDir);
        const float ringLife = 0.52f;

        for (int i = 0; i < _muzzleRings.Count; i++)
        {
            MeshInstance3D ring = _muzzleRings[i];
            float start = ChargeEndTime + i * 0.08f;
            float age = t - start;
            if (age <= 0.0f || age >= ringLife)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / ringLife);
            float easeU = VfxKit.EaseOutCubic(u);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float scale = Mathf.Lerp(0.42f, 1.30f, easeU);
            // Blast backward around caster along -_aimDir
            Vector3 pos = _muzzlePos - _aimDir * (Mathf.Lerp(0.05f, 1.15f, easeU) * _scale);

            ring.Visible = alpha > 0.01f;
            ring.Transform = new Transform3D(
                new Basis(ringBasis.X * scale, ringBasis.Y, ringBasis.Z * scale),
                pos);
            ApplyRingAlpha(ring, i == 0 ? KamehamehaCorePalette.Core : KamehamehaAzurePalette.Primary, alpha, 2.4f);
        }
    }

    private void UpdatePhase2DetonationAndScorch(float t)
    {
        if (_detonationDome is not null && _detonationInnerFlash is not null)
        {
            if (t < ImpactTime || t >= Duration)
            {
                _detonationDome.Visible = false;
                _detonationInnerFlash.Visible = false;
            }
            else
            {
                float age = t - ImpactTime;
                float swellU = VfxKit.Clamp01(age / 0.95f);
                float dissolve = VfxKit.SmoothStep(0.75f, 1.45f, age);
                float alpha = (1.0f - dissolve) * 0.85f;
                float radius = Mathf.Lerp(0.35f, 1.40f, VfxKit.EaseOutCubic(swellU)) * _scale;

                _detonationDome.Visible = alpha > 0.01f;
                _detonationDome.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_detonationDome, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_detonationDome, "dissolve", dissolve * 0.90f);
                VfxPrimitives.SetShaderParam(_detonationDome, "emission_strength", 2.2f * (1.0f - 0.5f * dissolve));

                float flashAlpha = 1.0f - VfxKit.SmoothStep(0.18f, 0.78f, age);
                _detonationInnerFlash.Visible = flashAlpha > 0.01f;
                _detonationInnerFlash.Scale = Vector3.One * (radius * 0.55f);
                VfxPrimitives.SetShaderParam(_detonationInnerFlash, "alpha_scale", flashAlpha);
                VfxPrimitives.SetShaderParam(_detonationInnerFlash, "emission_strength", 2.8f * flashAlpha);
            }
        }

        if (_scorchTrench is not null)
        {
            if (t < ImpactTime)
            {
                _scorchTrench.Visible = false;
            }
            else
            {
                float age = t - ImpactTime;
                float prog = VfxKit.Clamp01(age / 0.25f);
                float fade = 1.0f - VfxKit.SmoothStep(PinchStartTime, Duration, t);
                _scorchTrench.Visible = fade > 0.01f;

                Vector3 flatDir = new(_aimDir.X, 0.0f, _aimDir.Z);
                float yaw = flatDir.LengthSquared() > 1e-5f
                    ? Mathf.Atan2(flatDir.X, flatDir.Z)
                    : 0.0f;
                _scorchTrench.Rotation = new Vector3(0.0f, yaw, 0.0f);
                _scorchTrench.Scale = new Vector3(1.0f, 1.0f, 1.55f);

                VfxPrimitives.SetShaderParam(_scorchTrench, "progress", prog);
                VfxPrimitives.SetShaderParam(_scorchTrench, "fade", fade);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_inwardSparks is not null)
        {
            _inwardSparks.Emitting = t >= 0.02f && t < ChargeEndTime;
        }

        if (_casterDust is not null)
        {
            _casterDust.Emitting = t >= 0.04f && t < ChargeEndTime + 0.18f;
        }

        if (_casterLight is not null)
        {
            if (t < ChargeEndTime)
            {
                float u = VfxKit.Clamp01(t / ChargeEndTime);
                float flicker = 0.72f + 0.28f * VfxKit.Flicker(t, 28.0f);
                _casterLight.LightEnergy = Mathf.Lerp(0.8f, 2.2f, u) * flicker;
            }
            else
            {
                float waveFade = 1.0f - VfxKit.SmoothStep(PinchStartTime, Duration, t);
                _casterLight.LightEnergy = 2.0f * waveFade * (0.85f + 0.15f * VfxKit.Flicker(t, 24.0f));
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
                float spike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.55f) * 4.0f;
                float fade = 1.0f - VfxKit.SmoothStep(PinchStartTime, Duration, t);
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
