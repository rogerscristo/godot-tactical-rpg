using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics <i>Hallowed Bolt / Judgment</i>-inspired sacred sky-lance VFX.
/// Opens mirrored golden-cyan seals in the sky and on the ground, plunges a massive vertical
/// spear of golden-electric light wrapped in 4 spiralling 24 Hz lightning ribbons that splits
/// into 4 cardinal floor fissures, then dissolves the pillar into rising golden-cyan star sparks.
/// </summary>
[VfxSpell("judgment_bolt")]
public partial class JudgmentBoltVfx : VfxBaseEffect
{
    private const float SkyHeight = 4.3f;
    private const float PlungeStartTime = 0.42f;
    private const float PlungeEndTime = 0.62f;
    private const int SpiralRibbonCount = 4;
    private const int SpiralPoints = 22;
    private const int FissureCount = 4;
    private const int FissurePoints = 11;
    private const int MaxSecondaryRings = 10;

    private static readonly Vector3[] CardinalAxes =
    {
        Vector3.Right,
        Vector3.Left,
        Vector3.Back,
        Vector3.Forward
    };

    private static readonly VfxPalette SacredBoltPalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.86f, 0.26f, 1.0f),
        Secondary: new Color(0.24f, 0.88f, 1.00f, 1.0f),
        DarkAccent: new Color(0.18f, 0.14f, 0.06f, 1.0f),
        LightColor: new Color(1.00f, 0.94f, 0.65f, 1.0f));

    private static readonly VfxPalette CyanAccentPalette = new(
        Core: new Color(0.98f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.30f, 0.90f, 1.00f, 1.0f),
        Secondary: new Color(1.00f, 0.82f, 0.24f, 1.0f),
        DarkAccent: new Color(0.06f, 0.14f, 0.24f, 1.0f),
        LightColor: new Color(0.75f, 0.96f, 1.00f, 1.0f));

    private readonly Vector3[] _spiralBuffer = new Vector3[SpiralPoints];
    private readonly Vector3[] _fissureBuffer = new Vector3[FissurePoints];
    private readonly List<MeshInstance3D> _spiralRibbons = new();
    private readonly List<MeshInstance3D> _fissureRibbons = new();
    private readonly List<MeshInstance3D> _secondaryRings = new();

    private Vector3 _skySealPos;
    private float _scale;

    private MeshInstance3D? _skySeal;
    private MeshInstance3D? _groundSeal;
    private MeshInstance3D? _pillarOuter;
    private MeshInstance3D? _pillarCore;
    private MeshInstance3D? _groundFissureMark;
    private MeshInstance3D? _impactRing;
    private OmniLight3D? _skyFlashLight;
    private OmniLight3D? _groundFlashLight;
    private CpuParticles3D? _risingStarSparks;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.1f;
        ImpactTime = 0.75f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _skySealPos = Context.TargetPos + Vector3.Up * SkyHeight;

        _spiralRibbons.Clear();
        _fissureRibbons.Clear();
        _secondaryRings.Clear();

        // Phase 1: Mirrored golden-cyan sacred seals high in the sky and on the ground
        _skySeal = VfxPrimitives.CreateRuneSeal(1.75f * _scale, SacredBoltPalette, starPoints: 8, spinSpeed: 1.25f, emission: 3.4f);
        _skySeal.Position = _skySealPos;
        AddChild(_skySeal);

        _groundSeal = VfxPrimitives.CreateRuneSeal(1.55f * _scale, SacredBoltPalette, starPoints: 8, spinSpeed: -1.25f, emission: 3.0f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_groundSeal);

        // Phase 2: Massive vertical spear of golden-electric light (outer aura + blinding inner core)
        _pillarOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.44f * _scale,
            bottomRadius: 0.30f * _scale,
            height: SkyHeight,
            palette: SacredBoltPalette,
            emission: 1.8f,
            scroll: new Vector2(0.45f, -3.2f));
        _pillarOuter.Visible = false;
        AddChild(_pillarOuter);

        _pillarCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.16f * _scale,
            bottomRadius: 0.12f * _scale,
            height: SkyHeight,
            palette: CyanAccentPalette,
            emission: 2.6f,
            scroll: new Vector2(-0.6f, -4.5f));
        _pillarCore.Visible = false;
        AddChild(_pillarCore);

        // 4 spiralling jagged lightning ribbons wrapping the vertical pillar
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            VfxPalette ribPal = (i % 2 == 0) ? SacredBoltPalette : CyanAccentPalette;
            MeshInstance3D spiral = VfxPrimitives.CreateDynamicRibbon(ribPal, emission: 4.8f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(spiral, coreWidth: 0.36f, fadeEnds: 0.02f);
            spiral.Visible = false;
            AddChild(spiral);
            _spiralRibbons.Add(spiral);
        }

        // 4 cardinal cross-shaped floor lightning fissures
        for (int i = 0; i < FissureCount; i++)
        {
            MeshInstance3D fissure = VfxPrimitives.CreateDynamicRibbon(SacredBoltPalette, emission: 4.4f, jitterAmp: 0.02f);
            LightningBoltBuilder.ConfigureBoltRibbon(fissure, coreWidth: 0.34f, fadeEnds: 0.04f);
            fissure.Visible = false;
            AddChild(fissure);
            _fissureRibbons.Add(fissure);
        }

        _groundFissureMark = VfxPrimitives.CreateGroundMark(1.90f * _scale, SacredBoltPalette, patternType: 2, emission: 2.8f);
        _groundFissureMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _groundFissureMark.Visible = false;
        AddChild(_groundFissureMark);

        _impactRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.62f * _scale, SacredBoltPalette, emission: 4.0f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.065f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int extraCount = Mathf.Min(impactPoints.Count, MaxSecondaryRings);
        for (int i = 0; i < extraCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D secRing = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.38f * _scale, CyanAccentPalette, emission: 3.0f);
            secRing.Position = pt + new Vector3(0.0f, 0.06f, 0.0f);
            secRing.Visible = false;
            AddChild(secRing);
            _secondaryRings.Add(secRing);
        }

        _skyFlashLight = VfxPrimitives.CreateDynamicLight(SacredBoltPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _skyFlashLight.Position = Context.TargetPos + Vector3.Up * 2.4f;
        AddChild(_skyFlashLight);

        _groundFlashLight = VfxPrimitives.CreateDynamicLight(CyanAccentPalette.LightColor, energy: 0.0f, range: 10.0f * _scale);
        _groundFlashLight.Position = Context.TargetPos + Vector3.Up * 0.8f;
        AddChild(_groundFlashLight);

        // Phase 3: Rising golden-cyan star sparks
        _risingStarSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.55f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: SacredBoltPalette.Core,
            endColor: SacredBoltPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 55.0f,
            starSprite: true,
            additive: true);
        _risingStarSparks.Position = Context.TargetPos + Vector3.Up * 0.6f;
        _risingStarSparks.Emitting = false;
        AddChild(_risingStarSparks);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.40f, 0.30f, -2.2f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 44,
            lifetime: 0.62f,
            speedMin: 2.6f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: SacredBoltPalette.Core,
            endColor: SacredBoltPalette.Secondary,
            gravity: new Vector3(0.0f, -4.4f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * 0.35f;
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = LightningBoltBuilder.QuantizeFrame(t);

        UpdateSacredSeals(t);
        UpdateSkyLanceAndSpirals(t, frame);
        UpdateFloorFissuresAndLights(t, frame);

        if (_risingStarSparks is not null)
        {
            _risingStarSparks.Emitting = t >= 1.40f && t <= 1.85f;
        }
    }

    private void UpdateSacredSeals(float t)
    {
        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.38f));
        float close = 1.0f - VfxKit.SmoothStep(1.55f, 1.98f, t);
        float prog = VfxKit.Clamp01(t / 0.42f) * close;

        if (_skySeal is not null)
        {
            _skySeal.Visible = prog > 0.01f;
            _skySeal.Scale = Vector3.One * open;
            _skySeal.Rotation = new Vector3(0.0f, t * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_skySeal, "progress", prog);
        }

        if (_groundSeal is not null)
        {
            _groundSeal.Visible = prog > 0.01f;
            _groundSeal.Scale = Vector3.One * open;
            _groundSeal.Rotation = new Vector3(0.0f, -t * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_groundSeal, "progress", prog);
        }
    }

    private void UpdateSkyLanceAndSpirals(float t, int frame)
    {
        if (t < PlungeStartTime)
        {
            if (_pillarOuter is not null)
            {
                _pillarOuter.Visible = false;
            }

            if (_pillarCore is not null)
            {
                _pillarCore.Visible = false;
            }

            for (int i = 0; i < _spiralRibbons.Count; i++)
            {
                _spiralRibbons[i].Visible = false;
            }

            return;
        }

        // Rapid plunge from SkyHeight down to ground finishing at 0.62s (< ImpactTime 0.75s)
        float plungeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - PlungeStartTime) / (PlungeEndTime - PlungeStartTime)));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, 1.92f, t);
        float dissolve = VfxKit.SmoothStep(1.55f, 1.92f, t);
        float radialScale = Mathf.Lerp(1.0f, 0.25f, dissolve) * (1.0f + 0.18f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.16f));

        float currentHeight = SkyHeight * Mathf.Max(0.02f, plungeU);
        Vector3 pillarCenter = Context.TargetPos + Vector3.Up * (SkyHeight - currentHeight * 0.5f);

        if (_pillarOuter is not null)
        {
            _pillarOuter.Visible = fadeOut > 0.01f;
            _pillarOuter.Position = pillarCenter;
            _pillarOuter.Scale = new Vector3(radialScale, Mathf.Max(0.02f, plungeU), radialScale);
            VfxPrimitives.SetShaderParam(_pillarOuter, "alpha_scale", fadeOut * 0.90f);
            VfxPrimitives.SetShaderParam(_pillarOuter, "dissolve", dissolve);
        }

        if (_pillarCore is not null)
        {
            _pillarCore.Visible = fadeOut > 0.01f;
            _pillarCore.Position = pillarCenter;
            _pillarCore.Scale = new Vector3(radialScale, Mathf.Max(0.02f, plungeU), radialScale);
            VfxPrimitives.SetShaderParam(_pillarCore, "alpha_scale", fadeOut);
            VfxPrimitives.SetShaderParam(_pillarCore, "dissolve", dissolve);
        }

        // 4 spiralling jagged lightning ribbons wrapping the pillar
        Vector3 currentTip = Context.TargetPos + Vector3.Up * (SkyHeight * (1.0f - plungeU));
        float spiralFlicker = t >= 1.55f ? (0.45f + 0.55f * VfxKit.Hash(frame, 17, 59)) : 1.0f;
        float spiralAlpha = fadeOut * spiralFlicker;
        float spiralRadius = 0.54f * _scale * Mathf.Lerp(1.0f, 1.35f, dissolve);

        for (int i = 0; i < _spiralRibbons.Count; i++)
        {
            MeshInstance3D spiral = _spiralRibbons[i];
            if (spiralAlpha <= 0.02f || plungeU < 0.08f)
            {
                spiral.Visible = false;
                continue;
            }

            spiral.Visible = true;
            float angleOffset = i * (Mathf.Tau / SpiralRibbonCount) + t * 5.8f;
            LightningBoltBuilder.FillSpiralBoltPoints(
                _spiralBuffer,
                _skySealPos,
                currentTip,
                spiralRadius,
                turns: 2.4f,
                angleOffset: angleOffset,
                jaggedness: 0.16f * _scale,
                frame: frame,
                seed: 2100 + i * 71);

            float ribWidth = 0.34f * _scale * fadeOut;
            VfxPrimitives.UpdateRibbon(spiral, _spiralBuffer, ribWidth, ribWidth * 0.75f);
            LightningBoltBuilder.SetRibbonIntensity(spiral, spiralAlpha, 4.8f * (0.7f + 0.5f * fadeOut));
        }
    }

    private void UpdateFloorFissuresAndLights(float t, int frame)
    {
        float strikeAge = t - PlungeEndTime;
        float phase3Fade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);

        if (strikeAge < 0.0f)
        {
            for (int i = 0; i < _fissureRibbons.Count; i++)
            {
                _fissureRibbons[i].Visible = false;
            }

            if (_groundFissureMark is not null)
            {
                _groundFissureMark.Visible = false;
            }

            if (_impactRing is not null)
            {
                _impactRing.Visible = false;
            }

            for (int i = 0; i < _secondaryRings.Count; i++)
            {
                _secondaryRings[i].Visible = false;
            }

            float preCharge = VfxKit.SmoothStep(0.05f, 0.58f, t);
            if (_skyFlashLight is not null)
            {
                _skyFlashLight.LightEnergy = 2.0f * preCharge;
            }

            if (_groundFlashLight is not null)
            {
                _groundFlashLight.LightEnergy = 1.6f * preCharge;
            }

            return;
        }

        // 4 cardinal cross-shaped lightning fissures across the floor
        float spreadU = VfxKit.EaseOutCubic(VfxKit.Clamp01(strikeAge / 0.18f));
        float fissureFade = 1.0f - VfxKit.SmoothStep(1.48f, 1.88f, t);
        float fissureFlicker = 0.72f + 0.28f * VfxKit.Hash(frame, 33, 107);
        float fissureLen = 2.65f * _scale * spreadU;

        for (int i = 0; i < _fissureRibbons.Count; i++)
        {
            MeshInstance3D fissure = _fissureRibbons[i];
            if (fissureFade <= 0.02f)
            {
                fissure.Visible = false;
                continue;
            }

            fissure.Visible = true;
            Vector3 fStart = Context.TargetPos + Vector3.Up * 0.08f;
            Vector3 fEnd = Context.TargetPos + CardinalAxes[i] * fissureLen + Vector3.Up * 0.08f;

            LightningBoltBuilder.FillBoltPoints(_fissureBuffer, fStart, fEnd, 0.22f * _scale, frame, 2600 + i * 47);
            float wStart = 0.18f * _scale * fissureFade;
            float wEnd = 0.03f * _scale;
            VfxPrimitives.UpdateRibbon(fissure, _fissureBuffer, wStart, wEnd);
            LightningBoltBuilder.SetRibbonIntensity(fissure, fissureFade * fissureFlicker, 4.4f);
        }

        if (_groundFissureMark is not null)
        {
            _groundFissureMark.Visible = phase3Fade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundFissureMark, "progress", spreadU);
            VfxPrimitives.SetShaderParam(_groundFissureMark, "fade", phase3Fade);
        }

        // Expanding shock rings
        float ringU = VfxKit.Clamp01(strikeAge / 0.72f);
        float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
        if (_impactRing is not null)
        {
            _impactRing.Visible = ringU < 0.99f;
            float ringScale = Mathf.Lerp(0.45f, 3.6f * _scale, VfxKit.EaseOutCubic(ringU));
            _impactRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            LightningBoltBuilder.SetRingColor(_impactRing, SacredBoltPalette.Primary, ringAlpha);
        }

        for (int i = 0; i < _secondaryRings.Count; i++)
        {
            MeshInstance3D sec = _secondaryRings[i];
            sec.Visible = ringU < 0.99f;
            float secScale = Mathf.Lerp(0.35f, 1.85f * _scale, VfxKit.EaseOutCubic(ringU));
            sec.Scale = new Vector3(secScale, 1.0f, secScale);
            LightningBoltBuilder.SetRingColor(sec, CyanAccentPalette.Primary, ringAlpha * 0.85f);
        }

        // Huge sky-flash light + ground flash light
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.28f);
        float sustain = VfxKit.Span(t, 0.68f, 1.68f, soft: 0.14f);
        float lightFlicker = 0.82f + 0.18f * VfxKit.Hash(frame, 9, 41);

        if (_skyFlashLight is not null)
        {
            _skyFlashLight.LightEnergy = (3.4f * sustain + 7.5f * impactSpike) * lightFlicker;
        }

        if (_groundFlashLight is not null)
        {
            _groundFlashLight.LightEnergy = (2.8f * sustain + 6.5f * impactSpike) * lightFlicker;
        }
    }
}
