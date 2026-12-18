using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Archer Charge / Solar Snipe VFX: twin golden targeting sun-rings lock and spin
/// in front of the caster while pulling solar-gold sparks into a hyper-charged oversized radiant
/// spear-arrow, firing it dead-straight wrapped in two counter-twisting helical light ribbons and a
/// glowing solar beam wake, culminating in a blinding solar starburst nova.
/// </summary>
[VfxSpell("solar_arrow")]
public partial class SolarArrowVfx : VfxBaseEffect
{
    private const float ChargeEnd = 0.55f;
    private const int HelixSamples = 16;

    private static readonly VfxPalette SolarPalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.18f, 1.0f),
        Secondary: new Color(1.00f, 0.44f, 0.06f, 1.0f),
        DarkAccent: new Color(0.32f, 0.12f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.46f, 1.0f));

    private static readonly VfxPalette SolarHelixPalette = new(
        Core: new Color(1.00f, 0.94f, 0.68f, 1.0f),
        Primary: new Color(1.00f, 0.60f, 0.10f, 1.0f),
        Secondary: new Color(0.94f, 0.30f, 0.04f, 1.0f),
        DarkAccent: new Color(0.28f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.72f, 0.26f, 1.0f));

    private static readonly VfxPalette SolarWakePalette = new(
        Core: new Color(1.00f, 0.84f, 0.32f, 1.0f),
        Primary: new Color(0.96f, 0.56f, 0.08f, 1.0f),
        Secondary: new Color(0.72f, 0.24f, 0.02f, 1.0f),
        DarkAccent: new Color(0.24f, 0.08f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.72f, 0.24f, 1.0f));

    private readonly Vector3[] _helixBufferA = new Vector3[HelixSamples];
    private readonly Vector3[] _helixBufferB = new Vector3[HelixSamples];

    private float _scale;
    private Vector3 _launchPos;
    private Vector3 _hitPos;
    private Vector3 _aimDir;
    private Vector3 _localRight;
    private Vector3 _localUp;
    private float _flightDist;

    private MeshInstance3D? _outerTargetSeal;
    private MeshInstance3D? _innerTargetRing;
    private MeshInstance3D? _spearArrow;
    private StandardMaterial3D? _arrowMaterial;
    private MeshInstance3D? _chargeCore;
    private MeshInstance3D? _helixRibbonA;
    private MeshInstance3D? _helixRibbonB;
    private MeshInstance3D? _solarBeamWake;
    private MeshInstance3D? _impactShockRing;
    private MeshInstance3D? _impactStarRing;
    private MeshInstance3D? _impactNovaSphere;
    private MeshInstance3D? _impactScorchMark;
    private CpuParticles3D? _chargeSparks;
    private OmniLight3D? _solarLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _hitPos = Context.TargetPos + Vector3.Up * (0.78f * _scale);
        _launchPos = Context.CasterPos + Vector3.Up * (1.05f * _scale);

        Vector3 delta = _hitPos - _launchPos;
        if (delta.LengthSquared() < 0.09f)
        {
            _aimDir = Vector3.Forward;
            _launchPos = _hitPos - _aimDir * (3.6f * _scale);
            delta = _hitPos - _launchPos;
        }

        _flightDist = Mathf.Max(0.3f, delta.Length());
        _aimDir = delta / _flightDist;
        _localRight = VfxKit.HorizontalPerpendicular(_aimDir);
        _localUp = _localRight.Cross(_aimDir).Normalized();

        SetupPhase1TargetingAndArrow();
        SetupPhase2HelicesAndBeam();
        SetupPhase3Impact();

        _solarLight = VfxPrimitives.CreateDynamicLight(
            SolarPalette.LightColor,
            energy: 1.5f,
            range: 8.5f * _scale);
        _solarLight.Position = _launchPos;
        AddChild(_solarLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.28f, -2.2f);

        CpuParticles3D starNova = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 0.72f,
            speedMin: 2.8f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SolarPalette.Core,
            endColor: SolarPalette.Secondary,
            gravity: new Vector3(0.0f, -2.0f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        starNova.Position = _hitPos;
        AddChild(starNova);

        CpuParticles3D flareGlow = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.65f,
            speedMin: 1.4f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.46f * _scale,
            startColor: new Color(SolarPalette.Primary.R, SolarPalette.Primary.G, SolarPalette.Primary.B, 0.75f),
            endColor: new Color(SolarPalette.Secondary.R, SolarPalette.Secondary.G, SolarPalette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.5f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: true);
        flareGlow.Position = _hitPos;
        AddChild(flareGlow);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1TargetingAndCharge(t);
        UpdatePhase2ArrowHelicesAndBeam(t);
        UpdatePhase3SolarStarburst(t);
        UpdateLight(t);
    }

    private void SetupPhase1TargetingAndArrow()
    {
        Basis ringBasis = BuildAlignedYBasis(_aimDir);

        _outerTargetSeal = VfxPrimitives.CreateRuneSeal(
            0.78f * _scale,
            SolarPalette,
            starPoints: 8,
            spinSpeed: 2.8f,
            emission: 3.1f);
        _outerTargetSeal.Transform = new Transform3D(ringBasis, _launchPos + _aimDir * (0.85f * _scale));
        AddChild(_outerTargetSeal);

        _innerTargetRing = VfxPrimitives.CreateShockRing(
            0.36f * _scale,
            0.52f * _scale,
            SolarPalette,
            emission: 3.8f);
        _innerTargetRing.Transform = new Transform3D(ringBasis, _launchPos + _aimDir * (0.94f * _scale));
        AddChild(_innerTargetRing);

        _arrowMaterial = VfxPrimitives.CreateEmissiveMaterial(
            SolarPalette.Core,
            emissionEnergy: 3.8f,
            additive: true,
            unshaded: true);
        _spearArrow = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateArrowMesh(1.8f * _scale),
            MaterialOverride = _arrowMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_spearArrow);

        _chargeCore = VfxPrimitives.CreateEnergySphere(
            0.18f * _scale,
            SolarPalette,
            emission: 3.8f,
            displaceAmp: 0.04f);
        _chargeCore.Position = _launchPos + _aimDir * (0.45f * _scale);
        AddChild(_chargeCore);

        // Inward-converging solar sparks pulled into the charging spear-arrow.
        _chargeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.34f,
            speedMin: 0.25f * _scale,
            speedMax: 0.75f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: SolarPalette.Core,
            endColor: SolarPalette.Secondary,
            gravity: Vector3.Zero,
            direction: _aimDir,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargeSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _chargeSparks.EmissionRingRadius = 1.15f * _scale;
        _chargeSparks.EmissionRingInnerRadius = 0.72f * _scale;
        _chargeSparks.EmissionRingHeight = 0.35f * _scale;
        _chargeSparks.EmissionRingAxis = _aimDir;
        _chargeSparks.RadialAccelMin = -9.5f * _scale;
        _chargeSparks.RadialAccelMax = -5.5f * _scale;
        _chargeSparks.Position = _launchPos + _aimDir * (0.48f * _scale);
        _chargeSparks.Emitting = true;
        AddChild(_chargeSparks);
    }

    private void SetupPhase2HelicesAndBeam()
    {
        _helixRibbonA = VfxPrimitives.CreateDynamicRibbon(SolarHelixPalette, emission: 3.9f, jitterAmp: 0.025f);
        _helixRibbonA.Visible = false;
        VfxPrimitives.SetShaderParam(_helixRibbonA, "scroll_speed", 7.0f);
        AddChild(_helixRibbonA);

        _helixRibbonB = VfxPrimitives.CreateDynamicRibbon(SolarHelixPalette, emission: 3.9f, jitterAmp: 0.025f);
        _helixRibbonB.Visible = false;
        VfxPrimitives.SetShaderParam(_helixRibbonB, "scroll_speed", 7.0f);
        VfxPrimitives.SetShaderParam(_helixRibbonB, "time_offset", 1.7f);
        AddChild(_helixRibbonB);

        _solarBeamWake = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.06f * _scale,
            bottomRadius: 0.11f * _scale,
            height: _flightDist,
            palette: SolarWakePalette,
            emission: 2.0f,
            scroll: new Vector2(0.0f, -5.2f));
        _solarBeamWake.Visible = false;
        AddChild(_solarBeamWake);
    }

    private void SetupPhase3Impact()
    {
        _impactShockRing = VfxPrimitives.CreateShockRing(
            0.46f * _scale,
            0.96f * _scale,
            SolarPalette,
            emission: 4.2f);
        _impactShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _impactStarRing = VfxPrimitives.CreateShockRing(
            0.34f * _scale,
            0.72f * _scale,
            SolarPalette,
            emission: 4.0f);
        _impactStarRing.Transform = new Transform3D(BuildAlignedYBasis(_aimDir), _hitPos);
        _impactStarRing.Visible = false;
        AddChild(_impactStarRing);

        _impactNovaSphere = VfxPrimitives.CreateEnergySphere(
            0.54f * _scale,
            SolarPalette,
            emission: 4.6f,
            displaceAmp: 0.12f);
        _impactNovaSphere.Position = _hitPos;
        _impactNovaSphere.Visible = false;
        AddChild(_impactNovaSphere);

        _impactScorchMark = VfxPrimitives.CreateGroundMark(
            1.45f * _scale,
            SolarPalette,
            patternType: 0,
            emission: 2.6f);
        _impactScorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _impactScorchMark.Visible = false;
        AddChild(_impactScorchMark);
    }

    private void UpdatePhase1TargetingAndCharge(float t)
    {
        float chargeU = VfxKit.Clamp01(t / ChargeEnd);
        float lockPulse = VfxKit.Bell(t - 0.48f, 0.03f, 0.14f);
        float ringFade = 1.0f - VfxKit.SmoothStep(0.55f, 0.80f, t);

        Basis baseBasis = BuildAlignedYBasis(_aimDir);

        if (_outerTargetSeal is not null)
        {
            _outerTargetSeal.Visible = ringFade > 0.01f;
            float s = Mathf.Lerp(1.45f, 0.90f, VfxKit.EaseOutBack(chargeU)) + 0.18f * lockPulse;
            Basis b = baseBasis.Rotated(_aimDir, t * 2.8f);
            _outerTargetSeal.Transform = new Transform3D(
                new Basis(b.X * s, b.Y * s, b.Z * s),
                _launchPos + _aimDir * (0.85f * _scale));
            VfxPrimitives.SetShaderParam(_outerTargetSeal, "progress", VfxKit.Clamp01(t / 0.22f));
            VfxPrimitives.SetShaderParam(_outerTargetSeal, "primary_color", new Color(
                SolarPalette.Primary.R,
                SolarPalette.Primary.G,
                SolarPalette.Primary.B,
                ringFade));
            VfxPrimitives.SetShaderParam(_outerTargetSeal, "emission_strength", (3.1f + 1.8f * lockPulse) * ringFade);
        }

        if (_innerTargetRing is not null)
        {
            _innerTargetRing.Visible = ringFade > 0.01f;
            float s = Mathf.Lerp(1.85f, 0.78f, VfxKit.EaseOutCubic(chargeU)) + 0.25f * lockPulse;
            Basis b = baseBasis.Rotated(_aimDir, -t * 4.4f);
            _innerTargetRing.Transform = new Transform3D(
                new Basis(b.X * s, b.Y * s, b.Z * s),
                _launchPos + _aimDir * (0.94f * _scale));
            ApplyRingAlpha(_innerTargetRing, SolarPalette.Core, ringFade, 3.8f + 2.2f * lockPulse);
        }

        if (_chargeCore is not null)
        {
            bool charging = t < 0.60f;
            _chargeCore.Visible = charging;
            if (charging)
            {
                float grow = VfxKit.EaseOutCubic(chargeU) * (1.0f - VfxKit.SmoothStep(0.54f, 0.60f, t));
                float flicker = 0.88f + 0.24f * VfxKit.Flicker(t, 24.0f);
                _chargeCore.Scale = Vector3.One * (grow * (0.95f + 0.35f * lockPulse) * flicker);
                VfxPrimitives.SetShaderParam(_chargeCore, "emission_strength", 3.5f + 2.2f * chargeU);
            }
        }

        if (_chargeSparks is not null)
        {
            _chargeSparks.Emitting = t >= 0.01f && t <= 0.50f;
        }
    }

    private void UpdatePhase2ArrowHelicesAndBeam(float t)
    {
        float flyU = VfxKit.Clamp01((t - ChargeEnd) / (ImpactTime - ChargeEnd));
        float accelU = Mathf.Lerp(flyU, flyU * flyU, 0.35f);
        Vector3 arrowUp = Mathf.Abs(_aimDir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        Basis arrowBasis = Basis.LookingAt(_aimDir, arrowUp);

        if (_spearArrow is not null && _arrowMaterial is not null)
        {
            if (t < ChargeEnd)
            {
                float chargeU = VfxKit.Clamp01(t / ChargeEnd);
                float drawBack = Mathf.Lerp(0.0f, -0.24f * _scale, VfxKit.EaseOutCubic(chargeU));
                float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.16f));
                Vector3 scale = new(appear, appear, appear * (0.85f + 0.22f * chargeU));
                Basis b = new(arrowBasis.X * scale.X, arrowBasis.Y * scale.Y, arrowBasis.Z * scale.Z);

                _spearArrow.Visible = true;
                _spearArrow.Transform = new Transform3D(b, _launchPos + _aimDir * drawBack);
                _arrowMaterial.AlbedoColor = SolarPalette.Core;
                _arrowMaterial.EmissionEnergyMultiplier = 2.6f + 2.4f * chargeU;
            }
            else if (t <= ImpactTime + 0.07f)
            {
                Vector3 pos = _launchPos.Lerp(_hitPos, accelU);
                float impactShrink = t > ImpactTime
                    ? 1.0f - VfxKit.Clamp01((t - ImpactTime) / 0.07f)
                    : 1.0f;

                Basis b = arrowBasis.Rotated(_aimDir, (t - ChargeEnd) * 16.0f);
                Vector3 stretch = new(impactShrink, impactShrink, 1.18f * impactShrink);
                _spearArrow.Visible = impactShrink > 0.02f;
                _spearArrow.Transform = new Transform3D(
                    new Basis(b.X * stretch.X, b.Y * stretch.Y, b.Z * stretch.Z),
                    pos);
                _arrowMaterial.AlbedoColor = new Color(SolarPalette.Core.R, SolarPalette.Core.G, SolarPalette.Core.B, impactShrink);
                _arrowMaterial.EmissionEnergyMultiplier = 4.6f * impactShrink;
            }
            else
            {
                _spearArrow.Visible = false;
            }
        }

        // Two counter-twisting helical golden light ribbons wrapping the flying arrow.
        UpdateHelices(t, accelU);

        // Glowing solar beam cylinder wake behind the arrow.
        if (_solarBeamWake is not null)
        {
            if (t < ChargeEnd || t > 1.32f)
            {
                _solarBeamWake.Visible = false;
            }
            else
            {
                float beamFrac = t < ImpactTime ? Mathf.Max(0.05f, accelU) : 1.0f;
                float wakeFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.04f, 1.32f, t);
                if (wakeFade <= 0.01f)
                {
                    _solarBeamWake.Visible = false;
                }
                else
                {
                    _solarBeamWake.Visible = true;
                    Vector3 curEnd = _launchPos.Lerp(_hitPos, beamFrac);
                    Vector3 mid = _launchPos.Lerp(curEnd, 0.5f);
                    Basis cylBasis = BuildAlignedYBasis(_aimDir);
                    float radiusScale = Mathf.Lerp(0.18f, 1.12f, wakeFade);
                    _solarBeamWake.Transform = new Transform3D(
                        new Basis(cylBasis.X * radiusScale, cylBasis.Y * beamFrac, cylBasis.Z * radiusScale),
                        mid);
                    VfxPrimitives.SetShaderParam(_solarBeamWake, "alpha_scale", wakeFade * 0.90f);
                    VfxPrimitives.SetShaderParam(_solarBeamWake, "emission_strength", 2.0f * wakeFade);
                }
            }
        }
    }

    private void UpdateHelices(float t, float headFrac)
    {
        if (_helixRibbonA is null || _helixRibbonB is null)
        {
            return;
        }

        if (t < ChargeEnd || t > 1.12f)
        {
            _helixRibbonA.Visible = false;
            _helixRibbonB.Visible = false;
            return;
        }

        float fade = t <= ImpactTime
            ? 1.0f
            : 1.0f - VfxKit.SmoothStep(ImpactTime, 1.12f, t);

        if (fade <= 0.02f)
        {
            _helixRibbonA.Visible = false;
            _helixRibbonB.Visible = false;
            return;
        }

        float tailFrac = t <= ImpactTime
            ? Mathf.Max(0.0f, headFrac - 0.56f)
            : Mathf.Lerp(0.44f, 1.0f, VfxKit.Clamp01((t - ImpactTime) / 0.34f));

        if (headFrac - tailFrac < 0.03f)
        {
            _helixRibbonA.Visible = false;
            _helixRibbonB.Visible = false;
            return;
        }

        int count = HelixSamples;
        float twistSpin = (t - ChargeEnd) * 18.0f;

        for (int i = 0; i < count; i++)
        {
            float frac = i / (float)(count - 1);
            float u = Mathf.Lerp(tailFrac, headFrac, frac);
            Vector3 spine = _launchPos.Lerp(_hitPos, u);

            float taper = Mathf.Sin(frac * Mathf.Pi * 0.85f + 0.15f);
            float helixR = (0.36f * _scale) * taper * (0.45f + 0.55f * fade);
            float angleA = u * Mathf.Tau * 3.2f + twistSpin;
            float angleB = -angleA + Mathf.Pi;

            _helixBufferA[i] = spine + (_localRight * Mathf.Cos(angleA) + _localUp * Mathf.Sin(angleA)) * helixR;
            _helixBufferB[i] = spine + (_localRight * Mathf.Cos(angleB) + _localUp * Mathf.Sin(angleB)) * helixR;
        }

        _helixRibbonA.Visible = true;
        _helixRibbonB.Visible = true;

        float width = 0.11f * _scale * fade;
        VfxPrimitives.UpdateRibbon(_helixRibbonA, _helixBufferA, width * 0.35f, width);
        VfxPrimitives.UpdateRibbon(_helixRibbonB, _helixBufferB, width * 0.35f, width);
        VfxPrimitives.SetShaderParam(_helixRibbonA, "alpha_scale", fade);
        VfxPrimitives.SetShaderParam(_helixRibbonB, "alpha_scale", fade);
    }

    private void UpdatePhase3SolarStarburst(float t)
    {
        if (t < ImpactTime)
        {
            if (_impactShockRing is not null) _impactShockRing.Visible = false;
            if (_impactStarRing is not null) _impactStarRing.Visible = false;
            if (_impactNovaSphere is not null) _impactNovaSphere.Visible = false;
            if (_impactScorchMark is not null) _impactScorchMark.Visible = false;
            return;
        }

        float postT = t - ImpactTime;

        if (_impactShockRing is not null)
        {
            float u = VfxKit.Clamp01(postT / 0.78f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.45f, 4.15f, VfxKit.EaseOutCubic(u));
            _impactShockRing.Visible = u < 0.99f;
            _impactShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_impactShockRing, SolarPalette.Core, alpha, 4.2f);
        }

        if (_impactStarRing is not null)
        {
            float u = VfxKit.Clamp01(postT / 0.62f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.35f, 3.25f, VfxKit.EaseOutCubic(u));
            Basis b = BuildAlignedYBasis(_aimDir).Rotated(_aimDir, postT * 2.2f);
            _impactStarRing.Visible = u < 0.99f;
            _impactStarRing.Transform = new Transform3D(new Basis(b.X * s, b.Y * s, b.Z * s), _hitPos);
            ApplyRingAlpha(_impactStarRing, SolarPalette.Primary, alpha, 4.0f);
        }

        if (_impactNovaSphere is not null)
        {
            float u = VfxKit.Clamp01(postT / 0.48f);
            float alpha = 1.0f - VfxKit.EaseOutCubic(u);
            float s = Mathf.Lerp(0.28f, 2.35f, VfxKit.EaseOutCubic(u));
            _impactNovaSphere.Visible = u < 0.98f;
            _impactNovaSphere.Scale = Vector3.One * s;
            VfxPrimitives.SetShaderParam(_impactNovaSphere, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_impactNovaSphere, "dissolve", u * 0.85f);
            VfxPrimitives.SetShaderParam(_impactNovaSphere, "emission_strength", 4.6f * alpha);
        }

        if (_impactScorchMark is not null)
        {
            float prog = VfxKit.Clamp01(postT / 0.25f);
            float fade = 1.0f - VfxKit.SmoothStep(1.30f, Duration, t);
            _impactScorchMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_impactScorchMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_impactScorchMark, "fade", fade);
        }
    }

    private void UpdateLight(float t)
    {
        if (_solarLight is null)
        {
            return;
        }

        if (t < ChargeEnd)
        {
            float chargeU = VfxKit.Clamp01(t / ChargeEnd);
            _solarLight.Position = _launchPos + _aimDir * (0.45f * _scale);
            _solarLight.LightEnergy = Mathf.Lerp(0.8f, 3.6f, chargeU);
        }
        else if (t < ImpactTime)
        {
            float flyU = VfxKit.Clamp01((t - ChargeEnd) / (ImpactTime - ChargeEnd));
            _solarLight.Position = _launchPos.Lerp(_hitPos, flyU);
            _solarLight.LightEnergy = 4.2f;
        }
        else
        {
            _solarLight.Position = _hitPos;
            float novaFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.34f) * 7.6f;
            float tailFade = 1.0f - VfxKit.SmoothStep(1.35f, Duration, t);
            _solarLight.LightEnergy = novaFlash * tailFade;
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
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
