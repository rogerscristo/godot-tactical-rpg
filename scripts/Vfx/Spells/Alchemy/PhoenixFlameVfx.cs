using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Phoenix Down / Phoenix Summon VFX: 8-point golden-crimson sun sigil, two majestic
/// flapping phoenix wings built from 6 symmetrical pairs of sweeping dynamic feather ribbons around
/// an incandescent rebirth sun-flare sphere, showering star-sparks and golden light over the party.
/// </summary>
[VfxSpell("phoenix_flame")]
public partial class PhoenixFlameVfx : VfxBaseEffect
{
    private const int WingFeatherPairs = 6;
    private const int TailPlumeCount = 3;
    private const int FeatherSampleCount = 12;
    private const int MaxPartyTargets = 8;

    private sealed class WingPairSpec
    {
        public required MeshInstance3D LeftRibbon { get; init; }
        public required MeshInstance3D RightRibbon { get; init; }
        public required float Span { get; init; }
        public required float ArchLift { get; init; }
        public required float BackSweep { get; init; }
        public required float RootHeight { get; init; }
        public required float WidthRoot { get; init; }
        public required float WidthTip { get; init; }
        public required float PhaseLag { get; init; }
        public required float BaseEmission { get; init; }
    }

    private static readonly VfxPalette PhoenixGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.64f, 0.14f, 1.0f),
        Secondary: new Color(0.92f, 0.18f, 0.06f, 1.0f),
        DarkAccent: new Color(0.24f, 0.05f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.80f, 0.36f, 1.0f));

    private static readonly VfxPalette PhoenixCrimsonPalette = new(
        Core: new Color(1.00f, 0.95f, 0.76f, 1.0f),
        Primary: new Color(0.98f, 0.36f, 0.08f, 1.0f),
        Secondary: new Color(0.84f, 0.10f, 0.05f, 1.0f),
        DarkAccent: new Color(0.20f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.68f, 0.24f, 1.0f));

    private readonly List<WingPairSpec> _wingPairs = new();
    private readonly List<MeshInstance3D> _tailPlumes = new();
    private readonly List<MeshInstance3D> _partySeals = new();
    private readonly List<CpuParticles3D> _partyEmberEmitters = new();
    private readonly Vector3[] _leftFeatherPoints = new Vector3[FeatherSampleCount];
    private readonly Vector3[] _rightFeatherPoints = new Vector3[FeatherSampleCount];
    private readonly Vector3[] _tailPlumePoints = new Vector3[FeatherSampleCount];

    private float _scale;
    private Vector3 _wingRight;
    private Vector3 _wingBack;

    private MeshInstance3D? _sunSigil;
    private MeshInstance3D? _phoenixHeadOrb;
    private MeshInstance3D? _phoenixCrestRibbon;
    private MeshInstance3D? _sunFlareSphere;
    private MeshInstance3D? _sunCoreFlash;
    private MeshInstance3D? _goldenShockRing;
    private MeshInstance3D? _crimsonShockRing;
    private CpuParticles3D? _soaringEmbers;
    private OmniLight3D? _phoenixLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.5f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        if (flatDelta.LengthSquared() < 0.06f)
        {
            // 3/4 orientation so wingspan reads clearly against tactical isometric cameras
            _wingRight = new Vector3(0.86f, 0.0f, 0.51f).Normalized();
            _wingBack = new Vector3(-0.51f, 0.0f, 0.86f).Normalized();
        }
        else
        {
            Vector3 forward = flatDelta.Normalized();
            _wingRight = VfxKit.HorizontalPerpendicular(forward);
            _wingBack = -forward;
        }

        SetupSunSigils();
        SetupPhoenixWings();
        SetupRebirthSunFlare();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.28f, -2.0f);

        IReadOnlyList<Vector3> partyPositions = GetPartyTargetPositions();
        for (int i = 0; i < partyPositions.Count; i++)
        {
            CpuParticles3D rebirthSparks = VfxPrimitives.CreateParticleBurst(
                count: i == 0 ? 44 : 24,
                lifetime: 0.92f,
                speedMin: 2.0f * _scale,
                speedMax: 5.4f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.23f * _scale,
                startColor: PhoenixGoldPalette.Core,
                endColor: PhoenixCrimsonPalette.Primary,
                gravity: new Vector3(0.0f, 1.85f, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            rebirthSparks.Position = partyPositions[i] + new Vector3(0.0f, 0.55f * _scale, 0.0f);
            AddChild(rebirthSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSunSigils(t);
        UpdatePhoenixWings(t);
        UpdateRebirthSunFlare(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupSunSigils()
    {
        _sunSigil = VfxPrimitives.CreateRuneSeal(
            1.65f * _scale,
            PhoenixGoldPalette,
            starPoints: 8,
            spinSpeed: 0.85f,
            emission: 2.9f);
        _sunSigil.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_sunSigil);

        _partySeals.Clear();
        IReadOnlyList<Vector3> partyPositions = GetPartyTargetPositions();
        for (int i = 0; i < partyPositions.Count; i++)
        {
            Vector3 pos = partyPositions[i];
            if (pos.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D secSeal = VfxPrimitives.CreateRuneSeal(
                0.95f * _scale,
                PhoenixCrimsonPalette,
                starPoints: 8,
                spinSpeed: 1.05f,
                emission: 2.4f);
            secSeal.Position = pos + new Vector3(0.0f, 0.055f, 0.0f);
            AddChild(secSeal);
            _partySeals.Add(secSeal);
        }
    }

    private void SetupPhoenixWings()
    {
        _wingPairs.Clear();
        _tailPlumes.Clear();

        for (int i = 0; i < WingFeatherPairs; i++)
        {
            float frac = i / (float)(WingFeatherPairs - 1);
            bool useCrimsonTip = i >= 3;
            VfxPalette ribbonPalette = useCrimsonTip ? PhoenixCrimsonPalette : PhoenixGoldPalette;
            float emission = Mathf.Lerp(3.1f, 2.5f, frac);

            MeshInstance3D leftRibbon = VfxPrimitives.CreateDynamicRibbon(ribbonPalette, emission: emission, jitterAmp: 0.045f);
            leftRibbon.Visible = false;
            AddChild(leftRibbon);

            MeshInstance3D rightRibbon = VfxPrimitives.CreateDynamicRibbon(ribbonPalette, emission: emission, jitterAmp: 0.045f);
            rightRibbon.Visible = false;
            AddChild(rightRibbon);

            _wingPairs.Add(new WingPairSpec
            {
                LeftRibbon = leftRibbon,
                RightRibbon = rightRibbon,
                Span = Mathf.Lerp(3.65f, 1.85f, frac) * _scale,
                ArchLift = Mathf.Lerp(2.60f, 0.45f, frac) * _scale,
                BackSweep = Mathf.Lerp(-0.30f, 1.80f, frac) * _scale,
                RootHeight = Mathf.Lerp(0.55f, 0.05f, frac) * _scale,
                WidthRoot = Mathf.Lerp(0.65f, 0.48f, frac) * _scale,
                WidthTip = Mathf.Lerp(0.18f, 0.13f, frac) * _scale,
                PhaseLag = i * 0.20f,
                BaseEmission = emission
            });
        }

        // Soaring fiery phoenix head/crest orb + sweeping crown plume
        _phoenixHeadOrb = VfxPrimitives.CreateEnergySphere(
            0.24f * _scale,
            PhoenixGoldPalette,
            emission: 2.5f,
            displaceAmp: 0.03f * _scale);
        _phoenixHeadOrb.Visible = false;
        AddChild(_phoenixHeadOrb);

        _phoenixCrestRibbon = VfxPrimitives.CreateDynamicRibbon(PhoenixGoldPalette, emission: 2.8f, jitterAmp: 0.04f);
        _phoenixCrestRibbon.Visible = false;
        AddChild(_phoenixCrestRibbon);

        // 3 sweeping golden-crimson tail plumes
        for (int tIdx = 0; tIdx < TailPlumeCount; tIdx++)
        {
            VfxPalette tailPal = tIdx == 1 ? PhoenixGoldPalette : PhoenixCrimsonPalette;
            MeshInstance3D tail = VfxPrimitives.CreateDynamicRibbon(tailPal, emission: 2.6f, jitterAmp: 0.05f);
            tail.Visible = false;
            AddChild(tail);
            _tailPlumes.Add(tail);
        }
    }

    private void SetupRebirthSunFlare()
    {
        _sunFlareSphere = VfxPrimitives.CreateEnergySphere(
            0.46f * _scale,
            PhoenixGoldPalette,
            emission: 2.2f,
            displaceAmp: 0.08f * _scale);
        _sunFlareSphere.Position = Context.TargetPos + new Vector3(0.0f, 0.85f * _scale, 0.0f);
        _sunFlareSphere.Visible = false;
        AddChild(_sunFlareSphere);

        _sunCoreFlash = VfxPrimitives.CreateEnergySphere(
            0.55f * _scale,
            PhoenixGoldPalette,
            emission: 2.1f,
            displaceAmp: 0.03f * _scale);
        _sunCoreFlash.Position = Context.TargetPos + new Vector3(0.0f, 1.05f * _scale, 0.0f);
        _sunCoreFlash.Visible = false;
        AddChild(_sunCoreFlash);

        _goldenShockRing = VfxPrimitives.CreateShockRing(
            0.30f * _scale,
            0.66f * _scale,
            PhoenixGoldPalette,
            emission: 3.6f);
        _goldenShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _goldenShockRing.Visible = false;
        AddChild(_goldenShockRing);

        _crimsonShockRing = VfxPrimitives.CreateShockRing(
            0.22f * _scale,
            0.48f * _scale,
            PhoenixCrimsonPalette,
            emission: 3.1f);
        _crimsonShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _crimsonShockRing.Visible = false;
        AddChild(_crimsonShockRing);
    }

    private void SetupParticlesAndLight()
    {
        _partyEmberEmitters.Clear();
        IReadOnlyList<Vector3> partyPositions = GetPartyTargetPositions();

        for (int i = 0; i < partyPositions.Count; i++)
        {
            CpuParticles3D embers = VfxPrimitives.CreateContinuousParticles(
                count: i == 0 ? 32 : 16,
                lifetime: 0.88f,
                speedMin: 1.2f * _scale,
                speedMax: 3.2f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: PhoenixGoldPalette.Core,
                endColor: PhoenixCrimsonPalette.Primary,
                gravity: new Vector3(0.0f, 1.95f, 0.0f),
                direction: Vector3.Up,
                spread: 52.0f,
                starSprite: true,
                additive: true);
            embers.Position = partyPositions[i] + new Vector3(0.0f, 0.16f, 0.0f);
            AddChild(embers);
            _partyEmberEmitters.Add(embers);
        }

        _soaringEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.95f,
            speedMin: 1.6f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: PhoenixGoldPalette.Core,
            endColor: PhoenixGoldPalette.Primary,
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            direction: Vector3.Up,
            spread: 85.0f,
            starSprite: true,
            additive: true);
        _soaringEmbers.Position = Context.TargetPos + new Vector3(0.0f, 1.0f * _scale, 0.0f);
        _soaringEmbers.Emitting = false;
        AddChild(_soaringEmbers);

        _phoenixLight = VfxPrimitives.CreateDynamicLight(
            PhoenixGoldPalette.LightColor,
            energy: 0.0f,
            range: 9.5f * _scale);
        _phoenixLight.Position = Context.TargetPos + new Vector3(0.0f, 1.45f * _scale, 0.0f);
        AddChild(_phoenixLight);
    }

    private IReadOnlyList<Vector3> GetPartyTargetPositions()
    {
        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            int count = Mathf.Min(unitTargets.Count, MaxPartyTargets);
            List<Vector3> list = new(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(unitTargets[i]);
            }
            return list;
        }

        IReadOnlyList<Vector3> affected = GetImpactPoints();
        int cap = Mathf.Min(affected.Count, MaxPartyTargets);
        List<Vector3> fallback = new(cap);
        for (int i = 0; i < cap; i++)
        {
            fallback.Add(affected[i]);
        }
        return fallback;
    }

    private void UpdateSunSigils(float t)
    {
        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.36f));
        float fade = 1.0f - VfxKit.SmoothStep(1.80f, Duration, t);
        float alpha = reveal * fade;
        float burstPulse = 1.0f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.30f);

        UpdateSingleSeal(_sunSigil, PhoenixGoldPalette.Primary, reveal, alpha, 2.9f * burstPulse, t * 0.85f);

        for (int i = 0; i < _partySeals.Count; i++)
        {
            UpdateSingleSeal(_partySeals[i], PhoenixCrimsonPalette.Primary, reveal, alpha * 0.88f, 2.4f * burstPulse, t * 1.05f);
        }
    }

    private static void UpdateSingleSeal(
        MeshInstance3D? seal,
        Color basePrimary,
        float reveal,
        float alpha,
        float emission,
        float yaw)
    {
        if (seal is null)
        {
            return;
        }

        seal.Visible = alpha > 0.01f;
        seal.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.0f, reveal);
        seal.Rotation = new Vector3(0.0f, yaw, 0.0f);

        VfxPrimitives.SetShaderParam(seal, "progress", reveal);
        VfxPrimitives.SetShaderParam(seal, "primary_color", new Color(basePrimary.R, basePrimary.G, basePrimary.B, alpha));
        VfxPrimitives.SetShaderParam(seal, "emission_strength", emission * alpha);
    }

    private void UpdatePhoenixWings(float t)
    {
        const float wingStart = 0.60f;
        if (t < wingStart)
        {
            for (int i = 0; i < _wingPairs.Count; i++)
            {
                _wingPairs[i].LeftRibbon.Visible = false;
                _wingPairs[i].RightRibbon.Visible = false;
            }
            if (_phoenixHeadOrb is not null) _phoenixHeadOrb.Visible = false;
            if (_phoenixCrestRibbon is not null) _phoenixCrestRibbon.Visible = false;
            for (int i = 0; i < _tailPlumes.Count; i++) _tailPlumes[i].Visible = false;
            return;
        }

        float wingAge = t - wingStart;
        float unfurlU = VfxKit.EaseOutCubic(VfxKit.Clamp01(wingAge / 0.38f));
        float soarU = VfxKit.Clamp01(wingAge / (Duration - wingStart));
        float phase3U = VfxKit.SmoothStep(1.80f, Duration, t);
        float wingAlpha = VfxKit.Span(t, wingStart, Duration, soft: 0.16f) * (1.0f - VfxKit.EaseInCubic(phase3U));

        if (wingAlpha <= 0.01f)
        {
            for (int i = 0; i < _wingPairs.Count; i++)
            {
                _wingPairs[i].LeftRibbon.Visible = false;
                _wingPairs[i].RightRibbon.Visible = false;
            }
            if (_phoenixHeadOrb is not null) _phoenixHeadOrb.Visible = false;
            if (_phoenixCrestRibbon is not null) _phoenixCrestRibbon.Visible = false;
            for (int i = 0; i < _tailPlumes.Count; i++) _tailPlumes[i].Visible = false;
            return;
        }

        float bodyRise = (0.35f + 1.55f * VfxKit.EaseOutCubic(soarU) + 1.45f * VfxKit.EaseInCubic(phase3U)) * _scale;
        float impactGlow = 1.0f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f);

        for (int i = 0; i < _wingPairs.Count; i++)
        {
            WingPairSpec spec = _wingPairs[i];
            float flapWave = Mathf.Sin(wingAge * 6.6f - spec.PhaseLag);
            float flapLift = flapWave * 0.46f * _scale * unfurlU;

            float spanNow = spec.Span * Mathf.Lerp(0.22f, 1.0f, unfurlU) * (1.0f + 0.14f * phase3U);
            float archNow = spec.ArchLift * Mathf.Lerp(0.45f, 1.0f, unfurlU) + phase3U * 0.65f * _scale;
            float backNow = spec.BackSweep * Mathf.Lerp(0.35f, 1.0f, unfurlU);
            float rootY = bodyRise + spec.RootHeight;

            BuildWingFeatherArc(_leftFeatherPoints, -_wingRight, rootY, spanNow, archNow, backNow, flapLift);
            BuildWingFeatherArc(_rightFeatherPoints, _wingRight, rootY, spanNow, archNow, backNow, flapLift);

            float wRoot = spec.WidthRoot * wingAlpha;
            float wTip = spec.WidthTip * wingAlpha;

            spec.LeftRibbon.Visible = true;
            spec.RightRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(spec.LeftRibbon, _leftFeatherPoints, wRoot, wTip);
            VfxPrimitives.UpdateRibbon(spec.RightRibbon, _rightFeatherPoints, wRoot, wTip);

            float emissionNow = spec.BaseEmission * impactGlow * (1.0f - 0.35f * phase3U);
            VfxPrimitives.SetShaderParam(spec.LeftRibbon, "alpha_scale", wingAlpha);
            VfxPrimitives.SetShaderParam(spec.RightRibbon, "alpha_scale", wingAlpha);
            VfxPrimitives.SetShaderParam(spec.LeftRibbon, "emission_strength", emissionNow);
            VfxPrimitives.SetShaderParam(spec.RightRibbon, "emission_strength", emissionNow);
        }

        Vector3 wingForward = -_wingBack;
        Vector3 headPos = Context.TargetPos
            + Vector3.Up * (bodyRise + 0.92f * _scale)
            + wingForward * (0.72f * _scale * unfurlU);

        if (_phoenixHeadOrb is not null)
        {
            _phoenixHeadOrb.Visible = true;
            _phoenixHeadOrb.Position = headPos;
            _phoenixHeadOrb.Scale = Vector3.One * (Mathf.Lerp(0.45f, 1.15f, unfurlU) * (1.0f + 0.08f * Mathf.Sin(t * 11.0f)));
            VfxPrimitives.SetShaderParam(_phoenixHeadOrb, "alpha_scale", wingAlpha * 0.95f);
            VfxPrimitives.SetShaderParam(_phoenixHeadOrb, "emission_strength", 2.4f * impactGlow * (1.0f - 0.4f * phase3U));
        }

        if (_phoenixCrestRibbon is not null)
        {
            Vector3 crestCtrl = headPos + Vector3.Up * (0.75f * _scale) + _wingBack * (0.65f * _scale);
            Vector3 crestTip = headPos + Vector3.Up * (0.55f * _scale) + _wingBack * (1.55f * _scale * unfurlU);
            for (int s = 0; s < FeatherSampleCount; s++)
            {
                float u = s / (float)(FeatherSampleCount - 1);
                _tailPlumePoints[s] = VfxKit.BezierQuad(headPos, crestCtrl, crestTip, u);
            }

            _phoenixCrestRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(_phoenixCrestRibbon, _tailPlumePoints, 0.30f * _scale * wingAlpha, 0.05f * _scale * wingAlpha);
            VfxPrimitives.SetShaderParam(_phoenixCrestRibbon, "alpha_scale", wingAlpha);
        }

        Vector3 tailBase = Context.TargetPos + Vector3.Up * (bodyRise + 0.12f * _scale);
        for (int tIdx = 0; tIdx < _tailPlumes.Count; tIdx++)
        {
            float sideOffset = (tIdx - 1) * 0.68f;
            float plumeLen = (tIdx == 1 ? 2.75f : 2.25f) * _scale * Mathf.Lerp(0.35f, 1.0f, unfurlU);
            float undulate = Mathf.Sin(wingAge * 7.2f + tIdx * 1.1f) * 0.28f * _scale;

            Vector3 p1 = tailBase + _wingBack * (plumeLen * 0.35f) + _wingRight * (sideOffset * 0.35f * _scale) - Vector3.Up * (0.28f * _scale);
            Vector3 p2 = tailBase + _wingBack * (plumeLen * 0.72f) + _wingRight * (sideOffset * 0.78f * _scale) + Vector3.Up * (undulate - 0.18f * _scale);
            Vector3 tip = tailBase + _wingBack * plumeLen + _wingRight * (sideOffset * _scale) + Vector3.Up * (undulate * 1.3f - 0.08f * _scale);

            for (int s = 0; s < FeatherSampleCount; s++)
            {
                float u = s / (float)(FeatherSampleCount - 1);
                _tailPlumePoints[s] = VfxKit.BezierCubic(tailBase, p1, p2, tip, u);
            }

            MeshInstance3D plume = _tailPlumes[tIdx];
            plume.Visible = true;
            VfxPrimitives.UpdateRibbon(plume, _tailPlumePoints, 0.36f * _scale * wingAlpha, 0.05f * _scale * wingAlpha);
            VfxPrimitives.SetShaderParam(plume, "alpha_scale", wingAlpha);
            VfxPrimitives.SetShaderParam(plume, "emission_strength", 2.6f * impactGlow * (1.0f - 0.35f * phase3U));
        }
    }

    private void BuildWingFeatherArc(
        Vector3[] buffer,
        Vector3 sideDir,
        float rootY,
        float span,
        float archLift,
        float backSweep,
        float flapLift)
    {
        Vector3 root = Context.TargetPos + sideDir * (0.14f * _scale) + Vector3.Up * rootY;
        Vector3 p1 = Context.TargetPos
            + sideDir * (span * 0.36f)
            + _wingBack * (backSweep * 0.22f)
            + Vector3.Up * (rootY + archLift * 0.92f + flapLift * 0.35f);
        Vector3 p2 = Context.TargetPos
            + sideDir * (span * 0.74f)
            + _wingBack * (backSweep * 0.62f)
            + Vector3.Up * (rootY + archLift * 0.72f + flapLift * 0.85f);
        Vector3 tip = Context.TargetPos
            + sideDir * span
            + _wingBack * backSweep
            + Vector3.Up * (rootY + archLift * 0.96f + flapLift * 1.15f);

        for (int s = 0; s < FeatherSampleCount; s++)
        {
            float u = s / (float)(FeatherSampleCount - 1);
            buffer[s] = VfxKit.BezierCubic(root, p1, p2, tip, u);
        }
    }

    private void UpdateRebirthSunFlare(float t)
    {
        const float wingStart = 0.60f;
        float phase3Dissolve = VfxKit.SmoothStep(1.80f, Duration, t);

        if (_sunFlareSphere is not null)
        {
            if (t < wingStart || phase3Dissolve >= 0.99f)
            {
                _sunFlareSphere.Visible = false;
            }
            else
            {
                float enterU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - wingStart) / 0.45f));
                float soarY = (0.78f + 1.55f * VfxKit.Clamp01((t - wingStart) / (Duration - wingStart))) * _scale;
                float rebirthSurge = 1.0f + 0.55f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f);
                float pulse = 1.0f + 0.07f * Mathf.Sin(t * 7.5f);

                _sunFlareSphere.Visible = true;
                _sunFlareSphere.Position = Context.TargetPos + new Vector3(0.0f, soarY, 0.0f);
                _sunFlareSphere.Scale = Vector3.One * (Mathf.Lerp(0.35f, 1.15f, enterU) * rebirthSurge * pulse);

                float alpha = enterU * (1.0f - VfxKit.EaseInCubic(phase3Dissolve));
                VfxPrimitives.SetShaderParam(_sunFlareSphere, "alpha_scale", alpha * 0.92f);
                VfxPrimitives.SetShaderParam(_sunFlareSphere, "dissolve", phase3Dissolve * 0.95f);
                VfxPrimitives.SetShaderParam(_sunFlareSphere, "emission_strength", (2.1f + 1.2f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.25f)) * (1.0f - 0.5f * phase3Dissolve));
            }
        }

        if (_sunCoreFlash is not null)
        {
            float postT = t - ImpactTime;
            if (postT < 0.0f || postT > 0.34f)
            {
                _sunCoreFlash.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(postT / 0.34f);
                float flashEnv = VfxKit.Bell(postT, 0.03f, 0.09f);
                _sunCoreFlash.Visible = flashEnv > 0.01f;
                _sunCoreFlash.Position = Context.TargetPos + new Vector3(0.0f, 1.18f * _scale, 0.0f);
                _sunCoreFlash.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.35f, VfxKit.EaseOutCubic(u));
                VfxPrimitives.SetShaderParam(_sunCoreFlash, "alpha_scale", flashEnv * 0.85f);
                VfxPrimitives.SetShaderParam(_sunCoreFlash, "emission_strength", 2.1f * flashEnv);
                VfxPrimitives.SetShaderParam(_sunCoreFlash, "dissolve", VfxKit.EaseInCubic(u) * 0.85f);
            }
        }

        float postImpact = t - ImpactTime;
        UpdateShockRing(_goldenShockRing, postImpact, duration: 0.68f, maxScale: 4.8f, PhoenixGoldPalette.Primary, 3.6f);
        UpdateShockRing(_crimsonShockRing, postImpact - 0.08f, duration: 0.64f, maxScale: 3.7f, PhoenixCrimsonPalette.Primary, 3.1f);
    }

    private void UpdateParticlesAndLight(float t)
    {
        bool embersActive = t >= 0.05f && t <= 2.15f;
        for (int i = 0; i < _partyEmberEmitters.Count; i++)
        {
            _partyEmberEmitters[i].Emitting = embersActive;
        }

        if (_soaringEmbers is not null)
        {
            bool soarActive = t >= 0.62f && t <= 2.25f;
            float soarFrac = VfxKit.Clamp01((t - 0.62f) / 1.60f);
            _soaringEmbers.Position = Context.TargetPos + new Vector3(0.0f, (0.75f + 1.85f * soarFrac) * _scale, 0.0f);
            _soaringEmbers.Emitting = soarActive;
        }

        if (_phoenixLight is not null)
        {
            float sigilGlow = VfxKit.SmoothStep(0.0f, 0.55f, t) * 2.0f;
            float wingsGlow = VfxKit.Span(t, 0.60f, 1.95f, soft: 0.22f) * 3.2f;
            float rebirthSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.26f) * 4.8f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.80f, Duration, t);

            float soarFrac = VfxKit.Clamp01((t - 0.60f) / 1.85f);
            _phoenixLight.Position = Context.TargetPos + new Vector3(0.0f, (0.95f + 1.35f * soarFrac) * _scale, 0.0f);
            _phoenixLight.LightEnergy = (sigilGlow + wingsGlow + rebirthSpike) * fadeOut;
        }
    }

    private static void UpdateShockRing(
        MeshInstance3D? ring,
        float localT,
        float duration,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (localT <= 0.0f || localT >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(localT / duration);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float ringScale = Mathf.Lerp(0.45f, maxScale, VfxKit.EaseOutCubic(u));

        ring.Visible = true;
        ring.Scale = new Vector3(ringScale, 1.0f, ringScale);

        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }
}
