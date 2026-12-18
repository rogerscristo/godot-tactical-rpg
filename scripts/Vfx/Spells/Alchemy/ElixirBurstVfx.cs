using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Chemist Hi-Potion / Elixir VFX: sparkling emerald-gold crystal flask arcing with a
/// shimmering gold ribbon tail, bursting into double concentric splash shock rings, a radiant healing
/// column, and swirling emerald-white star-sparkle fountains.
/// </summary>
[VfxSpell("elixir_burst")]
public partial class ElixirBurstVfx : VfxBaseEffect
{
    private const int TrailSampleCount = 12;
    private const int HelixSampleCount = 14;
    private const int MaxHealTargets = 6;

    private sealed class HealColumnSpec
    {
        public required MeshInstance3D OuterColumn { get; init; }
        public required MeshInstance3D InnerColumn { get; init; }
        public required MeshInstance3D EmeraldRing { get; init; }
        public required MeshInstance3D GoldRing { get; init; }
        public required Vector3 UnitPos { get; init; }
        public required float ScaleFactor { get; init; }
    }

    private static readonly VfxPalette EmeraldCrystalPalette = new(
        Core: new Color(0.96f, 1.00f, 0.92f, 1.0f),
        Primary: new Color(0.24f, 0.96f, 0.56f, 1.0f),
        Secondary: new Color(0.10f, 0.72f, 0.44f, 1.0f),
        DarkAccent: new Color(0.04f, 0.24f, 0.14f, 1.0f),
        LightColor: new Color(0.62f, 1.00f, 0.72f, 1.0f));

    private static readonly VfxPalette RadiantGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.28f, 1.0f),
        Secondary: new Color(0.32f, 0.94f, 0.54f, 1.0f),
        DarkAccent: new Color(0.24f, 0.18f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.56f, 1.0f));

    private readonly List<HealColumnSpec> _healTargets = new();
    private readonly List<CpuParticles3D> _fountains = new();
    private readonly Vector3[] _trailPoints = new Vector3[TrailSampleCount];
    private readonly Vector3[] _helixPointsA = new Vector3[HelixSampleCount];
    private readonly Vector3[] _helixPointsB = new Vector3[HelixSampleCount];

    private float _scale;
    private float _arcHeight;
    private Vector3 _flightStart;
    private Vector3 _flightEnd;

    private Node3D? _flaskRoot;
    private MeshInstance3D? _goldTailRibbon;
    private MeshInstance3D? _lotusSeal;
    private CpuParticles3D? _flightSparkles;
    private CpuParticles3D? _emeraldShimmer;
    private MeshInstance3D? _swirlRibbonA;
    private MeshInstance3D? _swirlRibbonB;
    private OmniLight3D? _healLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.65f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _flightEnd = Context.TargetPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);

        float horizDistSq = new Vector2(
            Context.TargetPos.X - Context.CasterPos.X,
            Context.TargetPos.Z - Context.CasterPos.Z).LengthSquared();
        _flightStart = horizDistSq < 0.06f
            ? Context.TargetPos + new Vector3(-0.68f * _scale, 1.10f * _scale, -0.42f * _scale)
            : Context.CasterPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        _arcHeight = 2.05f * _scale;

        SetupCrystalFlask();
        SetupHealColumnsAndRings();
        SetupSwirlRibbonsAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.16f, 0.20f, -1.0f);

        IReadOnlyList<Vector3> unitPositions = GetHealTargetPositions();
        for (int i = 0; i < unitPositions.Count; i++)
        {
            CpuParticles3D splashBurst = VfxPrimitives.CreateParticleBurst(
                count: i == 0 ? 32 : 18,
                lifetime: 0.72f,
                speedMin: 1.5f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: EmeraldCrystalPalette.Core,
                endColor: RadiantGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.4f, 0.0f),
                spread: 145.0f,
                starSprite: true,
                additive: true);
            splashBurst.Position = unitPositions[i] + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            AddChild(splashBurst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateFlaskAndTail(t);
        UpdateColumnsAndRings(t);
        UpdateSwirlRibbons(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupCrystalFlask()
    {
        _flaskRoot = new Node3D
        {
            Position = _flightStart
        };
        AddChild(_flaskRoot);

        MeshInstance3D crystalBody = VfxPrimitives.CreateEnergySphere(
            0.16f * _scale,
            EmeraldCrystalPalette,
            emission: 2.8f,
            displaceAmp: 0.01f);
        crystalBody.Scale = new Vector3(1.05f, 1.15f, 1.05f);
        _flaskRoot.AddChild(crystalBody);

        MeshInstance3D goldCore = VfxPrimitives.CreateEnergySphere(
            0.09f * _scale,
            RadiantGoldPalette,
            emission: 3.4f,
            displaceAmp: 0.01f);
        _flaskRoot.AddChild(goldCore);

        MeshInstance3D goldNeck = VfxPrimitives.CreateEnergyCylinder(
            0.048f * _scale,
            0.075f * _scale,
            0.15f * _scale,
            RadiantGoldPalette,
            emission: 2.9f);
        goldNeck.Position = new Vector3(0.0f, 0.19f * _scale, 0.0f);
        _flaskRoot.AddChild(goldNeck);

        MeshInstance3D gemStopper = new()
        {
            Mesh = VfxPrimitives.CreateCrystalSpikeMesh(0.055f * _scale, 0.12f * _scale, sides: 6),
            MaterialOverride = VfxPrimitives.CreateCrystalMaterial(RadiantGoldPalette, alpha: 0.95f, emission: 2.4f),
            Position = new Vector3(0.0f, 0.25f * _scale, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _flaskRoot.AddChild(gemStopper);

        _goldTailRibbon = VfxPrimitives.CreateDynamicRibbon(RadiantGoldPalette, emission: 3.2f, jitterAmp: 0.04f);
        AddChild(_goldTailRibbon);

        _flightSparkles = VfxPrimitives.CreateContinuousParticles(
            count: 20,
            lifetime: 0.48f,
            speedMin: 0.35f * _scale,
            speedMax: 1.05f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: RadiantGoldPalette.Core,
            endColor: EmeraldCrystalPalette.Primary,
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            direction: Vector3.Up,
            spread: 130.0f,
            starSprite: true,
            additive: true);
        _flightSparkles.Position = _flightStart;
        AddChild(_flightSparkles);
    }

    private void SetupHealColumnsAndRings()
    {
        _healTargets.Clear();
        _fountains.Clear();

        IReadOnlyList<Vector3> unitPositions = GetHealTargetPositions();
        for (int i = 0; i < unitPositions.Count; i++)
        {
            Vector3 unitPos = unitPositions[i];
            float unitScale = i == 0 ? 1.0f : 0.78f;

            MeshInstance3D outerColumn = VfxPrimitives.CreateEnergyCylinder(
                0.78f * _scale * unitScale,
                0.68f * _scale * unitScale,
                2.55f * _scale * unitScale,
                EmeraldCrystalPalette,
                emission: 2.2f,
                scroll: new Vector2(0.35f, -1.35f));
            VfxPrimitives.SetShaderParam(outerColumn, "fresnel_power", 2.5f);
            VfxPrimitives.SetShaderParam(outerColumn, "alpha_scale", 0.0f);
            outerColumn.Position = unitPos + new Vector3(0.0f, 1.25f * _scale * unitScale, 0.0f);
            outerColumn.Visible = false;
            AddChild(outerColumn);

            MeshInstance3D innerColumn = VfxPrimitives.CreateEnergyCylinder(
                0.42f * _scale * unitScale,
                0.48f * _scale * unitScale,
                2.25f * _scale * unitScale,
                RadiantGoldPalette,
                emission: 2.6f,
                scroll: new Vector2(-0.45f, -1.85f));
            VfxPrimitives.SetShaderParam(innerColumn, "fresnel_power", 2.8f);
            VfxPrimitives.SetShaderParam(innerColumn, "alpha_scale", 0.0f);
            innerColumn.Position = unitPos + new Vector3(0.0f, 1.15f * _scale * unitScale, 0.0f);
            innerColumn.Visible = false;
            AddChild(innerColumn);

            MeshInstance3D emeraldRing = VfxPrimitives.CreateShockRing(
                0.22f * _scale * unitScale,
                0.46f * _scale * unitScale,
                EmeraldCrystalPalette,
                emission: 3.1f);
            emeraldRing.Position = unitPos + new Vector3(0.0f, 0.07f, 0.0f);
            emeraldRing.Visible = false;
            AddChild(emeraldRing);

            MeshInstance3D goldRing = VfxPrimitives.CreateShockRing(
                0.16f * _scale * unitScale,
                0.34f * _scale * unitScale,
                RadiantGoldPalette,
                emission: 3.3f);
            goldRing.Position = unitPos + new Vector3(0.0f, 0.09f, 0.0f);
            goldRing.Visible = false;
            AddChild(goldRing);

            _healTargets.Add(new HealColumnSpec
            {
                OuterColumn = outerColumn,
                InnerColumn = innerColumn,
                EmeraldRing = emeraldRing,
                GoldRing = goldRing,
                UnitPos = unitPos,
                ScaleFactor = unitScale
            });

            CpuParticles3D fountain = VfxPrimitives.CreateContinuousParticles(
                count: i == 0 ? 34 : 18,
                lifetime: 0.78f,
                speedMin: 1.8f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.19f * _scale,
                startColor: EmeraldCrystalPalette.Core,
                endColor: RadiantGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.9f, 0.0f),
                direction: Vector3.Up,
                spread: 38.0f,
                starSprite: true,
                additive: true);
            fountain.Position = unitPos + new Vector3(0.0f, 0.18f, 0.0f);
            fountain.Emitting = false;
            AddChild(fountain);
            _fountains.Add(fountain);
        }
    }

    private void SetupSwirlRibbonsAndLight()
    {
        _lotusSeal = VfxPrimitives.CreateRuneSeal(
            1.35f * _scale,
            EmeraldCrystalPalette,
            starPoints: 6,
            spinSpeed: 0.85f,
            emission: 1.8f);
        _lotusSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        _lotusSeal.Visible = false;
        AddChild(_lotusSeal);

        _emeraldShimmer = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.85f,
            speedMin: 0.65f * _scale,
            speedMax: 1.65f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: EmeraldCrystalPalette.Core,
            endColor: RadiantGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.25f, 0.0f),
            direction: Vector3.Up,
            spread: 52.0f,
            starSprite: true,
            additive: true);
        _emeraldShimmer.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _emeraldShimmer.Emitting = false;
        AddChild(_emeraldShimmer);

        _swirlRibbonA = VfxPrimitives.CreateDynamicRibbon(EmeraldCrystalPalette, emission: 2.9f, jitterAmp: 0.03f);
        _swirlRibbonA.Visible = false;
        AddChild(_swirlRibbonA);

        _swirlRibbonB = VfxPrimitives.CreateDynamicRibbon(RadiantGoldPalette, emission: 3.1f, jitterAmp: 0.03f);
        _swirlRibbonB.Visible = false;
        AddChild(_swirlRibbonB);

        _healLight = VfxPrimitives.CreateDynamicLight(
            RadiantGoldPalette.LightColor,
            energy: 1.5f,
            range: 6.5f * _scale);
        _healLight.Position = _flightStart;
        AddChild(_healLight);
    }

    private IReadOnlyList<Vector3> GetHealTargetPositions()
    {
        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            int count = Mathf.Min(unitTargets.Count, MaxHealTargets);
            List<Vector3> list = new(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(unitTargets[i]);
            }
            return list;
        }

        IReadOnlyList<Vector3> affected = GetImpactPoints();
        int cap = Mathf.Min(affected.Count, MaxHealTargets);
        List<Vector3> fallback = new(cap);
        for (int i = 0; i < cap; i++)
        {
            fallback.Add(affected[i]);
        }
        return fallback;
    }

    private void UpdateFlaskAndTail(float t)
    {
        bool airborne = t < ImpactTime;
        float flightU = VfxKit.Clamp01(t / ImpactTime);

        if (_flaskRoot is not null)
        {
            _flaskRoot.Visible = airborne;
            if (airborne)
            {
                Vector3 pos = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
                _flaskRoot.Position = pos;
                _flaskRoot.Rotation = new Vector3(
                    flightU * 8.5f,
                    flightU * 10.5f,
                    flightU * 6.5f);

                if (_flightSparkles is not null)
                {
                    _flightSparkles.Position = pos;
                }
            }
        }

        if (_flightSparkles is not null)
        {
            _flightSparkles.Emitting = airborne;
        }

        if (_goldTailRibbon is not null)
        {
            float headU = VfxKit.Clamp01(t / ImpactTime);
            float tailU = VfxKit.Clamp01((t - 0.22f) / ImpactTime);
            float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime - 0.14f, ImpactTime - 0.04f, t);

            if (t >= ImpactTime - 0.04f || trailFade <= 0.01f || headU - tailU <= 0.015f)
            {
                _goldTailRibbon.Visible = false;
            }
            else
            {
                _goldTailRibbon.Visible = true;
                for (int i = 0; i < TrailSampleCount; i++)
                {
                    float frac = i / (float)(TrailSampleCount - 1);
                    float sampleU = Mathf.Lerp(tailU, headU, frac);
                    _trailPoints[i] = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, sampleU);
                }

                VfxPrimitives.UpdateRibbon(
                    _goldTailRibbon,
                    _trailPoints,
                    0.025f * _scale * trailFade,
                    0.16f * _scale * trailFade);
                VfxPrimitives.SetShaderParam(_goldTailRibbon, "alpha_scale", trailFade);
            }
        }
    }

    private void UpdateColumnsAndRings(float t)
    {
        if (_lotusSeal is not null)
        {
            float sealReveal = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.25f) / 0.30f));
            float sealFade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            float sealAlpha = sealReveal * sealFade;
            _lotusSeal.Visible = t >= 0.25f && sealAlpha > 0.01f;
            if (_lotusSeal.Visible)
            {
                _lotusSeal.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.0f, sealReveal);
                _lotusSeal.Rotation = new Vector3(0.0f, t * 0.75f, 0.0f);
                VfxPrimitives.SetShaderParam(_lotusSeal, "progress", sealReveal);
                VfxPrimitives.SetShaderParam(_lotusSeal, "primary_color", new Color(
                    EmeraldCrystalPalette.Primary.R,
                    EmeraldCrystalPalette.Primary.G,
                    EmeraldCrystalPalette.Primary.B,
                    sealAlpha));
                VfxPrimitives.SetShaderParam(_lotusSeal, "emission_strength", 1.8f * sealAlpha);
            }
        }

        float contactTime = ImpactTime - 0.06f;
        bool postImpact = t >= contactTime;
        float postT = t - contactTime;
        float phase3Fade = 1.0f - VfxKit.SmoothStep(1.50f, Duration, t);
        float columnEnter = VfxKit.EaseOutCubic(VfxKit.Clamp01(postT / 0.22f));
        float dissolveU = VfxKit.SmoothStep(1.50f, Duration, t);

        for (int i = 0; i < _healTargets.Count; i++)
        {
            HealColumnSpec spec = _healTargets[i];

            if (!postImpact || phase3Fade <= 0.01f)
            {
                spec.OuterColumn.Visible = false;
                spec.InnerColumn.Visible = false;
            }
            else
            {
                float breath = 1.0f + 0.06f * Mathf.Sin(t * 5.2f + i);
                float liftY = 0.45f * _scale * VfxKit.EaseInOutSine(dissolveU);
                float sXZ = Mathf.Lerp(0.75f, 1.05f, columnEnter) * breath * (1.0f + 0.15f * dissolveU);
                float sY = Mathf.Lerp(0.25f, 1.0f, columnEnter) * (1.0f + 0.25f * dissolveU);

                spec.OuterColumn.Visible = true;
                spec.OuterColumn.Position = spec.UnitPos + new Vector3(0.0f, 1.25f * _scale * spec.ScaleFactor + liftY, 0.0f);
                spec.OuterColumn.Scale = new Vector3(sXZ, sY, sXZ);
                VfxPrimitives.SetShaderParam(spec.OuterColumn, "alpha_scale", 0.56f * columnEnter * phase3Fade);
                VfxPrimitives.SetShaderParam(spec.OuterColumn, "dissolve", dissolveU * 0.92f);

                spec.InnerColumn.Visible = true;
                spec.InnerColumn.Position = spec.UnitPos + new Vector3(0.0f, 1.15f * _scale * spec.ScaleFactor + liftY * 1.15f, 0.0f);
                spec.InnerColumn.Scale = new Vector3(sXZ * 0.95f, sY, sXZ * 0.95f);
                VfxPrimitives.SetShaderParam(spec.InnerColumn, "alpha_scale", 0.50f * columnEnter * phase3Fade);
                VfxPrimitives.SetShaderParam(spec.InnerColumn, "dissolve", dissolveU * 0.95f);
            }

            UpdateSplashRing(spec.EmeraldRing, postT, duration: 0.62f, maxScale: 3.4f, EmeraldCrystalPalette.Primary, 3.1f);
            UpdateSplashRing(spec.GoldRing, postT - 0.07f, duration: 0.62f, maxScale: 3.9f, RadiantGoldPalette.Primary, 3.3f);
        }
    }

    private void UpdateSwirlRibbons(float t)
    {
        if (_swirlRibbonA is null || _swirlRibbonB is null)
        {
            return;
        }

        float contactTime = ImpactTime - 0.06f;
        if (t < contactTime || t >= Duration - 0.04f)
        {
            _swirlRibbonA.Visible = false;
            _swirlRibbonB.Visible = false;
            return;
        }

        float postU = VfxKit.Clamp01((t - contactTime) / (Duration - contactTime));
        float ribbonAlpha = VfxKit.Span(t, contactTime, Duration, soft: 0.22f) * (1.0f - VfxKit.SmoothStep(1.50f, Duration, t));
        if (ribbonAlpha <= 0.01f)
        {
            _swirlRibbonA.Visible = false;
            _swirlRibbonB.Visible = false;
            return;
        }

        float radius = Mathf.Lerp(0.82f, 0.56f, postU) * _scale;
        float baseHeight = Mathf.Lerp(0.15f, 1.65f, VfxKit.EaseOutCubic(postU)) * _scale;
        float ribbonHeight = 1.15f * _scale;
        float spin = t * 5.8f;

        for (int i = 0; i < HelixSampleCount; i++)
        {
            float frac = i / (float)(HelixSampleCount - 1);
            float angleA = spin + frac * Mathf.Tau * 0.85f;
            float angleB = angleA + Mathf.Pi;
            float y = baseHeight + frac * ribbonHeight;
            float r = radius * (1.0f - 0.18f * frac);

            _helixPointsA[i] = Context.TargetPos + new Vector3(Mathf.Cos(angleA) * r, y, Mathf.Sin(angleA) * r);
            _helixPointsB[i] = Context.TargetPos + new Vector3(Mathf.Cos(angleB) * r, y, Mathf.Sin(angleB) * r);
        }

        _swirlRibbonA.Visible = true;
        _swirlRibbonB.Visible = true;
        VfxPrimitives.UpdateRibbon(_swirlRibbonA, _helixPointsA, 0.06f * _scale * ribbonAlpha, 0.28f * _scale * ribbonAlpha);
        VfxPrimitives.UpdateRibbon(_swirlRibbonB, _helixPointsB, 0.06f * _scale * ribbonAlpha, 0.28f * _scale * ribbonAlpha);
        VfxPrimitives.SetShaderParam(_swirlRibbonA, "alpha_scale", ribbonAlpha * 0.9f);
        VfxPrimitives.SetShaderParam(_swirlRibbonB, "alpha_scale", ribbonAlpha * 0.9f);
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_emeraldShimmer is not null)
        {
            _emeraldShimmer.Emitting = t >= 0.25f && t <= 1.75f;
        }

        bool fountainActive = t >= ImpactTime - 0.06f && t <= 1.62f;
        for (int i = 0; i < _fountains.Count; i++)
        {
            _fountains[i].Emitting = fountainActive;
        }

        if (_healLight is not null)
        {
            if (t < ImpactTime)
            {
                float flightU = VfxKit.Clamp01(t / ImpactTime);
                _healLight.Position = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
                _healLight.LightEnergy = 1.6f * VfxKit.Span(t, 0.0f, ImpactTime + 0.05f, 0.08f);
            }
            else
            {
                _healLight.Position = Context.TargetPos + new Vector3(0.0f, 1.15f * _scale, 0.0f);
                float splashSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.25f) * 3.0f;
                float warmGlow = VfxKit.Span(t, ImpactTime, 1.65f, 0.18f) * 2.4f;
                float fadeOut = 1.0f - VfxKit.SmoothStep(1.50f, Duration, t);
                _healLight.LightEnergy = (splashSpike + warmGlow) * fadeOut;
            }
        }
    }

    private static void UpdateSplashRing(
        MeshInstance3D ring,
        float localT,
        float duration,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (localT <= 0.0f || localT >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(localT / duration);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float ringScale = Mathf.Lerp(0.4f, maxScale, VfxKit.EaseOutCubic(u));

        ring.Visible = true;
        ring.Scale = new Vector3(ringScale, 1.0f, ringScale);

        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }
}
