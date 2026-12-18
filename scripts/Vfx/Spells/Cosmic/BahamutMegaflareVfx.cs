using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Bahamut Summon — Megaflare VFX: colossal crimson-gold draconic sky portal,
/// 6 converging plasma intake ribbons feeding a high-altitude charge sphere, a devastating orbital Megaflare
/// laser column, scorching crater and triple orbital shockwaves, tapering into raining embers.
/// </summary>
[VfxSpell("bahamut_megaflare")]
public partial class BahamutMegaflareVfx : VfxBaseEffect
{
    private const int RibbonCount = 6;
    private const int RibbonSamples = 12;
    private const int ShockwaveCount = 3;
    private const float BeamFireTime = 1.05f;

    private static readonly VfxPalette BahamutCrimsonPalette = new(
        Core: new Color(1.00f, 0.98f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.24f, 0.12f, 1.0f),
        Secondary: new Color(0.68f, 0.04f, 0.10f, 1.0f),
        DarkAccent: new Color(0.14f, 0.03f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.22f, 1.0f));

    private static readonly VfxPalette BahamutGoldCorePalette = new(
        Core: new Color(1.00f, 1.00f, 0.96f, 1.0f),
        Primary: new Color(1.00f, 0.72f, 0.22f, 1.0f),
        Secondary: new Color(1.00f, 0.26f, 0.10f, 1.0f),
        DarkAccent: new Color(0.22f, 0.05f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.80f, 0.42f, 1.0f));

    private readonly struct RibbonSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 StartOffset;
        public readonly float PhaseAngle;

        public RibbonSpec(MeshInstance3D node, Vector3 startOffset, float phaseAngle)
        {
            Node = node;
            StartOffset = startOffset;
            PhaseAngle = phaseAngle;
        }
    }

    private readonly List<RibbonSpec> _plasmaRibbons = new();
    private readonly List<MeshInstance3D> _shockwaves = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[RibbonSamples];

    private float _scale;
    private Vector3 _portalPos;
    private Vector3 _chargePos;
    private Basis _beamBasis;
    private float _beamLength;
    private Vector3 _wingRight;

    private MeshInstance3D? _skyPortal;
    private MeshInstance3D? _skyHaloRing;
    private MeshInstance3D? _leftWingRibbon;
    private MeshInstance3D? _rightWingRibbon;
    private MeshInstance3D? _chargeSphere;
    private MeshInstance3D? _targetWarningSeal;
    private MeshInstance3D? _beamCore;
    private MeshInstance3D? _beamSheath;
    private MeshInstance3D? _scorchingDome;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _intakeSparks;
    private CpuParticles3D? _emberRain;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _groundLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.75f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _portalPos = Context.TargetPos + new Vector3(-2.6f, 3.8f, -1.8f) * _scale;
        Vector3 toTarget = Context.TargetPos - _portalPos;
        _beamLength = Mathf.Max(0.5f, toTarget.Length());
        Vector3 beamDir = toTarget / _beamLength;
        _beamBasis = BuildAlignedYBasis(-beamDir);
        _chargePos = _portalPos + beamDir * (0.72f * _scale);
        _wingRight = VfxKit.HorizontalPerpendicular(beamDir);

        SetupSkyPortalAndCharge();
        SetupOrbitalBeamAndImpact();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Blistering Megaflare ground detonation burst
        CpuParticles3D blastSparks = VfxPrimitives.CreateParticleBurst(
            count: 78,
            lifetime: 0.85f,
            speedMin: 3.2f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: BahamutGoldCorePalette.Core,
            endColor: BahamutCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        blastSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(blastSparks);

        CpuParticles3D plasmaPlume = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.78f,
            speedMin: 1.8f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.20f * _scale,
            scaleMax: 0.45f * _scale,
            startColor: BahamutCrimsonPalette.Primary,
            endColor: BahamutCrimsonPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 120.0f,
            starSprite: false,
            additive: true);
        plasmaPlume.Position = Context.TargetPos + new Vector3(0.0f, 0.30f * _scale, 0.0f);
        AddChild(plasmaPlume);

        // Secondary bursts on AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileFlare = VfxPrimitives.CreateParticleBurst(
                count: 12,
                lifetime: 0.58f,
                speedMin: 1.5f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: BahamutGoldCorePalette.Primary,
                endColor: BahamutCrimsonPalette.Primary,
                gravity: new Vector3(0.0f, -1.6f, 0.0f),
                spread: 115.0f,
                starSprite: true,
                additive: true);
            tileFlare.Position = points[i] + new Vector3(0.0f, 0.25f * _scale, 0.0f);
            AddChild(tileFlare);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSkyPortalAndCharge(t);
        UpdatePlasmaRibbons(t);
        UpdateOrbitalBeam(t);
        UpdateImpactDomeAndCrater(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupSkyPortalAndCharge()
    {
        _skyPortal = VfxPrimitives.CreateRuneSeal(
            2.45f * _scale,
            BahamutCrimsonPalette,
            starPoints: 8,
            spinSpeed: 1.35f,
            emission: 2.8f);
        _skyPortal.Position = _portalPos;
        _skyPortal.Basis = _beamBasis;
        AddChild(_skyPortal);

        _skyHaloRing = VfxPrimitives.CreateShockRing(2.15f * _scale, 2.65f * _scale, BahamutGoldCorePalette, emission: 2.6f);
        _skyHaloRing.Position = _portalPos - _beamBasis.Y * (0.06f * _scale);
        _skyHaloRing.Basis = _beamBasis;
        _skyHaloRing.Visible = false;
        AddChild(_skyHaloRing);

        _leftWingRibbon = VfxPrimitives.CreateDynamicRibbon(BahamutCrimsonPalette, emission: 2.9f, jitterAmp: 0.08f);
        _leftWingRibbon.Visible = false;
        AddChild(_leftWingRibbon);

        _rightWingRibbon = VfxPrimitives.CreateDynamicRibbon(BahamutCrimsonPalette, emission: 2.9f, jitterAmp: 0.08f);
        _rightWingRibbon.Visible = false;
        AddChild(_rightWingRibbon);

        _chargeSphere = VfxPrimitives.CreateEnergySphere(1.0f, BahamutGoldCorePalette, emission: 4.5f, displaceAmp: 0.08f);
        _chargeSphere.Position = _chargePos;
        _chargeSphere.Visible = false;
        AddChild(_chargeSphere);

        _plasmaRibbons.Clear();
        for (int i = 0; i < RibbonCount; i++)
        {
            float angle = (i / (float)RibbonCount) * Mathf.Tau;
            float ringR = 2.45f * _scale;
            Vector3 startOffset = (_beamBasis.X * Mathf.Cos(angle) + _beamBasis.Z * Mathf.Sin(angle)) * ringR
                + _beamBasis.Y * ((0.20f + 0.25f * Mathf.Sin(i * 1.7f)) * _scale);

            VfxPalette ribbonPal = i % 2 == 0 ? BahamutCrimsonPalette : BahamutGoldCorePalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(ribbonPal, emission: 3.6f, jitterAmp: 0.14f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _plasmaRibbons.Add(new RibbonSpec(ribbon, startOffset, angle));
        }

        _targetWarningSeal = VfxPrimitives.CreateRuneSeal(
            1.65f * _scale,
            BahamutCrimsonPalette,
            starPoints: 8,
            spinSpeed: -1.1f,
            emission: 2.2f);
        _targetWarningSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        _targetWarningSeal.Visible = false;
        AddChild(_targetWarningSeal);
    }

    private void SetupOrbitalBeamAndImpact()
    {
        _beamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.30f * _scale,
            bottomRadius: 0.92f * _scale,
            height: _beamLength,
            palette: BahamutGoldCorePalette,
            emission: 2.4f,
            scroll: new Vector2(0.0f, -5.5f));
        _beamCore.Position = _portalPos.Lerp(Context.TargetPos, 0.5f);
        _beamCore.Basis = _beamBasis;
        _beamCore.Visible = false;
        AddChild(_beamCore);

        _beamSheath = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.55f * _scale,
            bottomRadius: 1.75f * _scale,
            height: _beamLength,
            palette: BahamutCrimsonPalette,
            emission: 1.6f,
            scroll: new Vector2(0.45f, -4.0f));
        _beamSheath.Position = _portalPos.Lerp(Context.TargetPos, 0.5f);
        _beamSheath.Basis = _beamBasis;
        _beamSheath.Visible = false;
        AddChild(_beamSheath);

        // Unit radius dome scaled at impact
        _scorchingDome = VfxPrimitives.CreateEnergySphere(1.0f, BahamutCrimsonPalette, emission: 3.4f, displaceAmp: 0.11f);
        _scorchingDome.Position = Context.TargetPos + new Vector3(0.0f, 0.2f * _scale, 0.0f);
        _scorchingDome.Visible = false;
        AddChild(_scorchingDome);

        _shockwaves.Clear();
        for (int i = 0; i < ShockwaveCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.65f, 1.0f, BahamutGoldCorePalette, emission: 4.0f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.10f + i * 0.18f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockwaves.Add(ring);
        }

        _craterMark = VfxPrimitives.CreateGroundMark(3.0f * _scale, BahamutCrimsonPalette, patternType: 2, emission: 2.8f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);
    }

    private void SetupParticlesAndLights()
    {
        _intakeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.52f,
            speedMin: 1.5f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: BahamutGoldCorePalette.Core,
            endColor: BahamutCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -2.5f, 0.0f),
            direction: Vector3.Down,
            spread: 55.0f,
            starSprite: true,
            additive: true);
        _intakeSparks.Position = _portalPos;
        _intakeSparks.Emitting = false;
        AddChild(_intakeSparks);

        _emberRain = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.95f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: BahamutGoldCorePalette.Primary,
            endColor: BahamutCrimsonPalette.Secondary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            direction: Vector3.Down,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        _emberRain.Position = Context.TargetPos + new Vector3(0.0f, 3.6f * _scale, 0.0f);
        _emberRain.Emitting = false;
        AddChild(_emberRain);

        _skyLight = VfxPrimitives.CreateDynamicLight(BahamutCrimsonPalette.LightColor, energy: 0.0f, range: 12.0f * _scale);
        _skyLight.Position = _chargePos;
        AddChild(_skyLight);

        _groundLight = VfxPrimitives.CreateDynamicLight(BahamutGoldCorePalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _groundLight.Position = Context.TargetPos + new Vector3(0.0f, 1.3f * _scale, 0.0f);
        AddChild(_groundLight);
    }

    private void UpdateSkyPortalAndCharge(float t)
    {
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float close = 1.0f - VfxKit.SmoothStep(1.90f, 2.50f, t);
        float portalAlpha = open * close;

        if (_skyPortal is not null)
        {
            _skyPortal.Visible = portalAlpha > 0.01f;
            _skyPortal.Basis = _beamBasis * new Basis(Vector3.Up, t * 0.9f);
            _skyPortal.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.0f, open);

            Color primary = new(BahamutCrimsonPalette.Primary.R, BahamutCrimsonPalette.Primary.G, BahamutCrimsonPalette.Primary.B, portalAlpha);
            VfxPrimitives.SetShaderParam(_skyPortal, "progress", open);
            VfxPrimitives.SetShaderParam(_skyPortal, "primary_color", primary);
            VfxPrimitives.SetShaderParam(_skyPortal, "emission_strength", 2.8f * portalAlpha);
        }

        if (_skyHaloRing is not null)
        {
            _skyHaloRing.Visible = portalAlpha > 0.01f;
            _skyHaloRing.Basis = _beamBasis * new Basis(Vector3.Up, -t * 1.4f);
            _skyHaloRing.Scale = Vector3.One * (Mathf.Lerp(0.45f, 1.05f, open) + 0.06f * Mathf.Sin(t * 9.0f));
            ApplyShockRingAlpha(_skyHaloRing, BahamutGoldCorePalette.Primary, portalAlpha * 0.85f, 2.6f);
        }

        UpdatePortalWingCrest(_leftWingRibbon, -_wingRight, open, portalAlpha, t);
        UpdatePortalWingCrest(_rightWingRibbon, _wingRight, open, portalAlpha, t);

        if (_targetWarningSeal is not null)
        {
            float warnIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.15f) / 0.35f));
            float warnOut = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.30f, t);
            float warnAlpha = warnIn * warnOut;
            _targetWarningSeal.Visible = t >= 0.15f && warnAlpha > 0.01f;
            _targetWarningSeal.Rotation = new Vector3(0.0f, -t * 1.15f, 0.0f);
            VfxPrimitives.SetShaderParam(_targetWarningSeal, "progress", warnIn);
            VfxPrimitives.SetShaderParam(_targetWarningSeal, "emission_strength", 2.2f * warnAlpha);
        }

        if (_chargeSphere is not null)
        {
            float chargeIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.18f) / 0.78f));
            float chargeFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.25f, t);
            bool active = t >= 0.18f && chargeFade > 0.01f;
            _chargeSphere.Visible = active;
            if (active)
            {
                float pulse = 1.0f + 0.12f * Mathf.Sin(t * 24.0f);
                float radius = Mathf.Lerp(0.22f, 1.18f, chargeIn) * pulse * _scale;
                if (t >= BeamFireTime)
                {
                    radius *= Mathf.Lerp(1.0f, 0.35f, VfxKit.SmoothStep(BeamFireTime, 2.25f, t));
                }

                _chargeSphere.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_chargeSphere, "emission_strength", (3.6f + 2.8f * chargeIn) * chargeFade);
                VfxPrimitives.SetShaderParam(_chargeSphere, "alpha_scale", 0.96f * chargeFade);
            }
        }
    }

    private void UpdatePlasmaRibbons(float t)
    {
        float fadeIn = VfxKit.Clamp01((t - 0.14f) / 0.24f);
        float fadeOut = 1.0f - VfxKit.SmoothStep(BeamFireTime, BeamFireTime + 0.22f, t);
        float alpha = fadeIn * fadeOut;

        for (int i = 0; i < _plasmaRibbons.Count; i++)
        {
            RibbonSpec r = _plasmaRibbons[i];
            if (t < 0.14f || alpha <= 0.01f)
            {
                r.Node.Visible = false;
                continue;
            }

            r.Node.Visible = true;
            float orbit = t * 1.65f + r.PhaseAngle;
            float radius = 2.45f * _scale;
            Vector3 startPos = _portalPos
                + (_beamBasis.X * Mathf.Cos(orbit) + _beamBasis.Z * Mathf.Sin(orbit)) * radius
                + _beamBasis.Y * r.StartOffset.Y;
            Vector3 ctrl = _chargePos
                + (_beamBasis.X * Mathf.Cos(orbit + 0.55f) + _beamBasis.Z * Mathf.Sin(orbit + 0.55f)) * (1.25f * _scale)
                + _beamBasis.Y * (0.45f * _scale);

            for (int s = 0; s < RibbonSamples; s++)
            {
                float u = s / (float)(RibbonSamples - 1);
                _ribbonBuffer[s] = VfxKit.BezierQuad(startPos, ctrl, _chargePos, u);
            }

            float wStart = 0.08f * _scale * alpha;
            float wEnd = 0.28f * _scale * alpha;
            VfxPrimitives.UpdateRibbon(r.Node, _ribbonBuffer, wStart, wEnd);
            VfxPrimitives.SetShaderParam(r.Node, "alpha_scale", alpha);
        }
    }

    private void UpdateOrbitalBeam(float t)
    {
        if (_beamCore is null || _beamSheath is null)
        {
            return;
        }

        if (t < BeamFireTime || t >= 2.40f)
        {
            _beamCore.Visible = false;
            _beamSheath.Visible = false;
            return;
        }

        float slamU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - BeamFireTime) / 0.10f));
        float razorU = VfxKit.SmoothStep(1.92f, 2.38f, t);

        // Diagonal Megaflare beam shooting straight from _portalPos into TargetPos
        Vector3 beamDir = (Context.TargetPos - _portalPos).Normalized();
        float currentLen = _beamLength * slamU;
        Vector3 centerPos = _portalPos + beamDir * (currentLen * 0.5f);

        float widthMul = (1.0f + 0.08f * Mathf.Sin(t * 36.0f)) * Mathf.Lerp(1.0f, 0.05f, razorU);
        float sheathMul = Mathf.Lerp(1.0f, 0.0f, VfxKit.SmoothStep(1.88f, 2.25f, t));
        float beamAlpha = 1.0f - VfxKit.SmoothStep(2.15f, 2.40f, t);

        _beamCore.Visible = beamAlpha > 0.01f;
        _beamCore.Position = centerPos;
        _beamCore.Basis = _beamBasis;
        _beamCore.Scale = new Vector3(widthMul, slamU, widthMul);
        VfxPrimitives.SetShaderParam(_beamCore, "alpha_scale", 0.96f * beamAlpha);
        VfxPrimitives.SetShaderParam(_beamCore, "emission_strength", 2.4f * (1.0f - 0.35f * razorU));

        _beamSheath.Visible = sheathMul > 0.01f;
        _beamSheath.Position = centerPos;
        _beamSheath.Basis = _beamBasis;
        _beamSheath.Scale = new Vector3(sheathMul, slamU, sheathMul);
        VfxPrimitives.SetShaderParam(_beamSheath, "alpha_scale", 0.78f * sheathMul);
        VfxPrimitives.SetShaderParam(_beamSheath, "emission_strength", 1.6f * sheathMul);
        VfxPrimitives.SetShaderParam(_beamSheath, "dissolve", (1.0f - sheathMul) * 0.9f);
    }

    private void UpdateImpactDomeAndCrater(float t)
    {
        float impactTrigger = BeamFireTime + 0.04f;
        if (_scorchingDome is not null)
        {
            float age = t - impactTrigger;
            if (age < 0.0f || age >= 1.15f)
            {
                _scorchingDome.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / 1.15f);
                float radius = Mathf.Lerp(0.4f, 3.0f, VfxKit.EaseOutCubic(u)) * _scale;
                float dissolve = VfxKit.SmoothStep(0.55f, 1.12f, age);
                float alpha = (1.0f - dissolve) * 0.72f;

                _scorchingDome.Visible = alpha > 0.01f;
                _scorchingDome.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_scorchingDome, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_scorchingDome, "dissolve", dissolve * 0.92f);
                VfxPrimitives.SetShaderParam(_scorchingDome, "emission_strength", 2.8f * (1.0f - 0.55f * dissolve));
            }
        }

        for (int i = 0; i < _shockwaves.Count; i++)
        {
            float delay = impactTrigger + i * 0.09f;
            float age = t - delay;
            MeshInstance3D ring = _shockwaves[i];
            if (age < 0.0f || age >= 0.78f)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / 0.78f);
            float scale = Mathf.Lerp(0.45f, 4.4f - i * 0.45f, VfxKit.EaseOutCubic(u)) * _scale;
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            Color tint = i == 0 ? BahamutGoldCorePalette.Core : BahamutCrimsonPalette.Primary;

            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(scale, 1.0f, scale);
            ApplyShockRingAlpha(ring, tint, alpha, 4.0f);
        }

        if (_craterMark is not null)
        {
            float prog = VfxKit.Clamp01((t - ImpactTime) / 0.22f);
            float fade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);
            _craterMark.Visible = t >= ImpactTime && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_intakeSparks is not null)
        {
            _intakeSparks.Emitting = t >= 0.10f && t < BeamFireTime;
        }

        if (_emberRain is not null)
        {
            _emberRain.Emitting = t >= 1.45f && t < 2.50f;
        }

        if (_skyLight is not null)
        {
            float build = VfxKit.Span(t, 0.05f, 2.10f, 0.25f) * 5.2f;
            float flare = VfxKit.Bell(t - BeamFireTime, 0.05f, 0.45f) * 6.0f;
            _skyLight.LightEnergy = build + flare;
        }

        if (_groundLight is not null)
        {
            float beamHeat = VfxKit.Span(t, BeamFireTime, 2.20f, 0.12f) * 2.4f;
            float detonation = VfxKit.Bell(t - ImpactTime, 0.04f, 0.55f) * 3.8f;
            float tailFade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);
            _groundLight.LightEnergy = Mathf.Min(5.2f, beamHeat + detonation) * tailFade;
        }
    }

    private void UpdatePortalWingCrest(
        MeshInstance3D? ribbon,
        Vector3 wingDir,
        float open,
        float portalAlpha,
        float t)
    {
        if (ribbon is null)
        {
            return;
        }

        if (portalAlpha <= 0.01f)
        {
            ribbon.Visible = false;
            return;
        }

        float flare = 1.0f + 0.08f * Mathf.Sin(t * 7.5f);
        float span = 3.25f * _scale * Mathf.Lerp(0.35f, 1.0f, open) * flare;
        Vector3 root = _portalPos + wingDir * (1.35f * _scale);
        Vector3 ctrl = _portalPos + wingDir * (span * 0.62f) + Vector3.Up * (1.55f * _scale * open) + _beamBasis.Y * (0.45f * _scale);
        Vector3 tip = _portalPos + wingDir * span + Vector3.Up * (2.15f * _scale * open) + _beamBasis.Y * (0.85f * _scale);

        for (int s = 0; s < RibbonSamples; s++)
        {
            float u = s / (float)(RibbonSamples - 1);
            _ribbonBuffer[s] = VfxKit.BezierQuad(root, ctrl, tip, u);
        }

        ribbon.Visible = true;
        VfxPrimitives.UpdateRibbon(ribbon, _ribbonBuffer, 0.52f * _scale * portalAlpha, 0.08f * _scale * portalAlpha);
        VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", portalAlpha * 0.92f);
        VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 2.9f * portalAlpha);
    }

    private static Basis BuildAlignedYBasis(Vector3 yDir)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }
}
