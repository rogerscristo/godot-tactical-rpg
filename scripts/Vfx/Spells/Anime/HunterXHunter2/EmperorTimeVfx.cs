using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Kurapika's Emperor Time (100% All-Category Nen Awakening) VFX:
/// a dramatic crimson-scarlet dual-ring hexagram eye seal expands beneath the caster while blazing
/// scarlet-gold Nen flames rise symmetrically around buffed units; 6 multi-colored Nen category orbs
/// (Enhancer green, Transmuter cyan, Emitter gold, Conjurer violet, Manipulator indigo, Specialist
/// scarlet) orbit rapidly in a glowing hexagram halo around TargetPos + Up * 1.3f, converging into
/// a radiant scarlet-gold crown shockwave &amp; ascending pillar of supreme aura before crimson-gold
/// sparks rise serenely around the empowered unit(s).
/// </summary>
[VfxSpell("emperor_time")]
public partial class EmperorTimeVfx : VfxBaseEffect
{
    private const int NenCategoryCount = 6;
    private const int MaxBuffedUnits = 9;
    private const int TriangleSamples = 4; // 3 vertices + close loop

    private static readonly VfxPalette ScarletGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.86f, 1.0f),
        Primary: new Color(0.98f, 0.16f, 0.24f, 1.0f),
        Secondary: new Color(1.00f, 0.78f, 0.20f, 1.0f),
        DarkAccent: new Color(0.24f, 0.02f, 0.05f, 1.0f),
        LightColor: new Color(1.00f, 0.36f, 0.28f, 1.0f));

    private static readonly VfxPalette GoldCrownPalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.22f, 1.0f),
        Secondary: new Color(0.96f, 0.22f, 0.24f, 1.0f),
        DarkAccent: new Color(0.28f, 0.12f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.44f, 1.0f));

    private static readonly VfxPalette[] NenCategoryPalettes =
    {
        // 0: Enhancer (Green)
        new(
            Core: new Color(0.90f, 1.00f, 0.92f, 1.0f),
            Primary: new Color(0.24f, 0.96f, 0.44f, 1.0f),
            Secondary: new Color(0.08f, 0.68f, 0.28f, 1.0f),
            DarkAccent: new Color(0.03f, 0.18f, 0.08f, 1.0f),
            LightColor: new Color(0.46f, 1.00f, 0.62f, 1.0f)),
        // 1: Transmuter (Cyan)
        new(
            Core: new Color(0.90f, 1.00f, 1.00f, 1.0f),
            Primary: new Color(0.24f, 0.92f, 1.00f, 1.0f),
            Secondary: new Color(0.08f, 0.56f, 0.88f, 1.0f),
            DarkAccent: new Color(0.03f, 0.16f, 0.26f, 1.0f),
            LightColor: new Color(0.52f, 0.96f, 1.00f, 1.0f)),
        // 2: Emitter (Gold)
        new(
            Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
            Primary: new Color(1.00f, 0.84f, 0.20f, 1.0f),
            Secondary: new Color(0.94f, 0.58f, 0.08f, 1.0f),
            DarkAccent: new Color(0.26f, 0.16f, 0.02f, 1.0f),
            LightColor: new Color(1.00f, 0.90f, 0.48f, 1.0f)),
        // 3: Conjurer (Violet)
        new(
            Core: new Color(0.96f, 0.90f, 1.00f, 1.0f),
            Primary: new Color(0.74f, 0.30f, 1.00f, 1.0f),
            Secondary: new Color(0.46f, 0.12f, 0.80f, 1.0f),
            DarkAccent: new Color(0.14f, 0.04f, 0.24f, 1.0f),
            LightColor: new Color(0.84f, 0.52f, 1.00f, 1.0f)),
        // 4: Manipulator (Indigo)
        new(
            Core: new Color(0.88f, 0.92f, 1.00f, 1.0f),
            Primary: new Color(0.32f, 0.38f, 1.00f, 1.0f),
            Secondary: new Color(0.16f, 0.18f, 0.72f, 1.0f),
            DarkAccent: new Color(0.05f, 0.06f, 0.24f, 1.0f),
            LightColor: new Color(0.52f, 0.58f, 1.00f, 1.0f)),
        // 5: Specialist (Scarlet)
        new(
            Core: new Color(1.00f, 0.88f, 0.90f, 1.0f),
            Primary: new Color(1.00f, 0.16f, 0.28f, 1.0f),
            Secondary: new Color(0.72f, 0.04f, 0.14f, 1.0f),
            DarkAccent: new Color(0.22f, 0.02f, 0.05f, 1.0f),
            LightColor: new Color(1.00f, 0.36f, 0.42f, 1.0f))
    };

    private sealed class BuffedUnitRig
    {
        public Vector3 BasePos;
        public MeshInstance3D ScarletFlame = null!;
        public MeshInstance3D GoldFlame = null!;
        public CpuParticles3D FlameSparks = null!;
        public CpuParticles3D SereneSparks = null!;
    }

    private readonly List<BuffedUnitRig> _unitRigs = new();
    private readonly MeshInstance3D[] _categoryOrbs = new MeshInstance3D[NenCategoryCount];
    private readonly MeshInstance3D[] _categoryTrails = new MeshInstance3D[NenCategoryCount];
    private readonly Vector3[] _hexTriA = new Vector3[TriangleSamples];
    private readonly Vector3[] _hexTriB = new Vector3[TriangleSamples];
    private readonly Vector3[] _orbTrailBuffer = new Vector3[6];

    private MeshInstance3D? _casterGroundMark;
    private MeshInstance3D? _casterOuterSeal;
    private MeshInstance3D? _casterInnerSeal;
    private MeshInstance3D? _casterEyeFlash;

    private MeshInstance3D? _hexagramSeal;
    private MeshInstance3D? _hexTriangleA;
    private MeshInstance3D? _hexTriangleB;
    private MeshInstance3D? _crownGroundRing;
    private MeshInstance3D? _crownHaloRing;
    private MeshInstance3D? _supremePillar;
    private MeshInstance3D? _supremeCorePillar;
    private MeshInstance3D? _awakeningCoreSphere;

    private OmniLight3D? _casterLight;
    private OmniLight3D? _haloLight;

    private Vector3 _haloCenter;
    private float _scale;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.3f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _haloCenter = Context.TargetPos + Vector3.Up * (1.3f * _scale);

        SetupPhase1CasterEyeSeal();
        SetupBuffedUnitFlames();
        SetupPhase2HexagramAndPillar();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.28f, -2.0f);

        CpuParticles3D crownBurst = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.72f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: GoldCrownPalette.Core,
            endColor: ScarletGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f * _scale, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        crownBurst.Position = _haloCenter;
        AddChild(crownBurst);

        // Multi-category Nen shimmer burst at each buffed unit
        for (int i = 0; i < _unitRigs.Count; i++)
        {
            CpuParticles3D unitPulse = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.65f,
                speedMin: 1.1f * _scale,
                speedMax: 2.9f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: ScarletGoldPalette.Core,
                endColor: GoldCrownPalette.Primary,
                gravity: new Vector3(0.0f, 1.6f * _scale, 0.0f),
                spread: 110.0f,
                starSprite: true,
                additive: true);
            unitPulse.Position = _unitRigs[i].BasePos + Vector3.Up * (0.75f * _scale);
            AddChild(unitPulse);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1CasterSeal(t);
        UpdateBuffedUnitFlamesAndSparks(t);
        UpdateHexagramAndCategoryOrbs(t);
        UpdateCrownAndSupremePillar(t);
        UpdateLights(t);
    }

    private void SetupPhase1CasterEyeSeal()
    {
        _casterGroundMark = VfxPrimitives.CreateGroundMark(1.65f * _scale, ScarletGoldPalette, patternType: 0, emission: 2.2f);
        _casterGroundMark.Position = Context.CasterPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_casterGroundMark);

        // Dual-ring crimson-scarlet eye seal (starPoints = 6, scarlet-gold)
        _casterOuterSeal = VfxPrimitives.CreateRuneSeal(1.60f * _scale, ScarletGoldPalette, starPoints: 6, spinSpeed: 1.05f, emission: 3.1f);
        _casterOuterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterOuterSeal, "ring_count", 2.0f);
        AddChild(_casterOuterSeal);

        _casterInnerSeal = VfxPrimitives.CreateRuneSeal(1.05f * _scale, GoldCrownPalette, starPoints: 6, spinSpeed: -1.65f, emission: 3.3f);
        _casterInnerSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.075f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterInnerSeal, "ring_count", 2.0f);
        AddChild(_casterInnerSeal);

        _casterEyeFlash = VfxPrimitives.CreateEnergySphere(0.36f * _scale, ScarletGoldPalette, emission: 4.2f, displaceAmp: 0.04f);
        _casterEyeFlash.Position = Context.CasterPos + Vector3.Up * (1.30f * _scale);
        AddChild(_casterEyeFlash);
    }

    private void SetupBuffedUnitFlames()
    {
        _unitRigs.Clear();
        List<Vector3> unitPositions = CollectUniqueBuffedPositions();
        int count = Mathf.Min(unitPositions.Count, MaxBuffedUnits);

        for (int i = 0; i < count; i++)
        {
            Vector3 pos = unitPositions[i];

            MeshInstance3D scarletFlame = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.56f * _scale,
                bottomRadius: 0.78f * _scale,
                height: 2.05f * _scale,
                palette: ScarletGoldPalette,
                emission: 2.5f,
                scroll: new Vector2(0.25f, -2.6f));
            scarletFlame.Position = pos + Vector3.Up * (1.02f * _scale);
            VfxPrimitives.SetShaderParam(scarletFlame, "fresnel_power", 1.55f);
            VfxPrimitives.SetShaderParam(scarletFlame, "alpha_scale", 0.0f);
            AddChild(scarletFlame);

            MeshInstance3D goldFlame = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.38f * _scale,
                bottomRadius: 0.54f * _scale,
                height: 1.85f * _scale,
                palette: GoldCrownPalette,
                emission: 2.8f,
                scroll: new Vector2(-0.25f, -3.1f));
            goldFlame.Position = pos + Vector3.Up * (0.92f * _scale);
            VfxPrimitives.SetShaderParam(goldFlame, "fresnel_power", 1.8f);
            VfxPrimitives.SetShaderParam(goldFlame, "alpha_scale", 0.0f);
            AddChild(goldFlame);

            CpuParticles3D flameSparks = VfxPrimitives.CreateContinuousParticles(
                count: 18,
                lifetime: 0.68f,
                speedMin: 1.2f * _scale,
                speedMax: 2.8f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: ScarletGoldPalette.Core,
                endColor: ScarletGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.8f * _scale, 0.0f),
                direction: Vector3.Up,
                spread: 24.0f,
                starSprite: true,
                additive: true);
            flameSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
            flameSparks.EmissionRingRadius = 0.62f * _scale;
            flameSparks.EmissionRingInnerRadius = 0.36f * _scale;
            flameSparks.EmissionRingHeight = 0.25f * _scale;
            flameSparks.Position = pos + Vector3.Up * (0.20f * _scale);
            flameSparks.Emitting = true;
            AddChild(flameSparks);

            CpuParticles3D sereneSparks = VfxPrimitives.CreateContinuousParticles(
                count: 14,
                lifetime: 0.90f,
                speedMin: 0.45f * _scale,
                speedMax: 1.15f * _scale,
                scaleMin: 0.05f * _scale,
                scaleMax: 0.13f * _scale,
                startColor: GoldCrownPalette.Core,
                endColor: ScarletGoldPalette.Primary,
                gravity: new Vector3(0.0f, 0.95f * _scale, 0.0f),
                direction: Vector3.Up,
                spread: 28.0f,
                starSprite: true,
                additive: true);
            sereneSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
            sereneSparks.EmissionRingRadius = 0.58f * _scale;
            sereneSparks.EmissionRingInnerRadius = 0.22f * _scale;
            sereneSparks.EmissionRingHeight = 0.35f * _scale;
            sereneSparks.Position = pos + Vector3.Up * (0.35f * _scale);
            sereneSparks.Emitting = false;
            AddChild(sereneSparks);

            _unitRigs.Add(new BuffedUnitRig
            {
                BasePos = pos,
                ScarletFlame = scarletFlame,
                GoldFlame = goldFlame,
                FlameSparks = flameSparks,
                SereneSparks = sereneSparks
            });
        }
    }

    private void SetupPhase2HexagramAndPillar()
    {
        _hexagramSeal = VfxPrimitives.CreateRuneSeal(1.42f * _scale, GoldCrownPalette, starPoints: 6, spinSpeed: 1.85f, emission: 3.4f);
        _hexagramSeal.Position = _haloCenter;
        VfxPrimitives.SetShaderParam(_hexagramSeal, "ring_count", 2.0f);
        _hexagramSeal.Visible = false;
        AddChild(_hexagramSeal);

        _hexTriangleA = VfxPrimitives.CreateDynamicRibbon(ScarletGoldPalette, emission: 3.0f, jitterAmp: 0.008f);
        _hexTriangleB = VfxPrimitives.CreateDynamicRibbon(GoldCrownPalette, emission: 3.0f, jitterAmp: 0.008f);
        VfxPrimitives.SetShaderParam(_hexTriangleA, "core_width", 0.45f);
        VfxPrimitives.SetShaderParam(_hexTriangleB, "core_width", 0.45f);
        _hexTriangleA.Visible = false;
        _hexTriangleB.Visible = false;
        AddChild(_hexTriangleA);
        AddChild(_hexTriangleB);

        for (int i = 0; i < NenCategoryCount; i++)
        {
            VfxPalette catPal = NenCategoryPalettes[i];
            MeshInstance3D orb = VfxPrimitives.CreateEnergySphere(0.24f * _scale, catPal, emission: 2.6f, displaceAmp: 0.02f);
            orb.Visible = false;
            AddChild(orb);
            _categoryOrbs[i] = orb;

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(catPal, emission: 2.6f, jitterAmp: 0.01f);
            trail.Visible = false;
            AddChild(trail);
            _categoryTrails[i] = trail;
        }

        _crownGroundRing = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.92f * _scale, ScarletGoldPalette, emission: 3.6f);
        _crownGroundRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _crownGroundRing.Visible = false;
        AddChild(_crownGroundRing);

        _crownHaloRing = VfxPrimitives.CreateShockRing(0.52f * _scale, 0.88f * _scale, GoldCrownPalette, emission: 3.8f);
        _crownHaloRing.Position = _haloCenter;
        _crownHaloRing.Visible = false;
        AddChild(_crownHaloRing);

        _supremePillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.58f * _scale,
            bottomRadius: 0.98f * _scale,
            height: 5.4f * _scale,
            palette: ScarletGoldPalette,
            emission: 2.9f,
            scroll: new Vector2(0.15f, -3.2f));
        _supremePillar.Position = Context.TargetPos + Vector3.Up * (2.70f * _scale);
        VfxPrimitives.SetShaderParam(_supremePillar, "fresnel_power", 1.55f);
        _supremePillar.Visible = false;
        AddChild(_supremePillar);

        _supremeCorePillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.24f * _scale,
            bottomRadius: 0.44f * _scale,
            height: 5.6f * _scale,
            palette: GoldCrownPalette,
            emission: 3.8f,
            scroll: new Vector2(-0.15f, -3.8f));
        _supremeCorePillar.Position = Context.TargetPos + Vector3.Up * (2.80f * _scale);
        _supremeCorePillar.Visible = false;
        AddChild(_supremeCorePillar);

        _awakeningCoreSphere = VfxPrimitives.CreateEnergySphere(0.32f * _scale, GoldCrownPalette, emission: 1.6f, displaceAmp: 0.03f);
        _awakeningCoreSphere.Position = _haloCenter;
        _awakeningCoreSphere.Visible = false;
        AddChild(_awakeningCoreSphere);
    }

    private void SetupLights()
    {
        _casterLight = VfxPrimitives.CreateDynamicLight(ScarletGoldPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.1f * _scale);
        AddChild(_casterLight);

        _haloLight = VfxPrimitives.CreateDynamicLight(GoldCrownPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _haloLight.Position = _haloCenter;
        AddChild(_haloLight);
    }

    private void UpdatePhase1CasterSeal(float t)
    {
        float sealFadeOut = 1.0f - VfxKit.SmoothStep(1.45f, 1.95f, t);
        float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));

        if (_casterGroundMark is not null)
        {
            _casterGroundMark.Visible = sealFadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_casterGroundMark, "progress", enter);
            VfxPrimitives.SetShaderParam(_casterGroundMark, "fade", sealFadeOut * 0.88f);
        }

        if (_casterOuterSeal is not null)
        {
            _casterOuterSeal.Visible = sealFadeOut > 0.01f;
            _casterOuterSeal.Scale = Vector3.One * enter;
            _casterOuterSeal.Rotation = new Vector3(0.0f, t * 1.1f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterOuterSeal, "progress", enter * sealFadeOut);
            VfxPrimitives.SetShaderParam(_casterOuterSeal, "emission_strength", 3.1f * sealFadeOut);
        }

        if (_casterInnerSeal is not null)
        {
            float innerEnter = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.06f) / 0.26f));
            _casterInnerSeal.Visible = t >= 0.06f && sealFadeOut > 0.01f;
            _casterInnerSeal.Scale = Vector3.One * innerEnter;
            _casterInnerSeal.Rotation = new Vector3(0.0f, -t * 1.75f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterInnerSeal, "progress", innerEnter * sealFadeOut);
            VfxPrimitives.SetShaderParam(_casterInnerSeal, "emission_strength", 3.3f * sealFadeOut);
        }

        if (_casterEyeFlash is not null)
        {
            float bell = VfxKit.Bell(t - 0.03f, 0.08f, 0.20f);
            float fade = 1.0f - VfxKit.SmoothStep(0.35f, 0.65f, t);
            float alpha = VfxKit.Clamp01(bell * 1.3f * fade);
            _casterEyeFlash.Visible = alpha > 0.01f;
            _casterEyeFlash.Scale = Vector3.One * (0.45f + 0.95f * bell);
            VfxPrimitives.SetShaderParam(_casterEyeFlash, "alpha_scale", alpha);
        }
    }

    private void UpdateBuffedUnitFlamesAndSparks(float t)
    {
        float flameAlpha = VfxKit.Span(t, 0.04f, 1.72f, soft: 0.22f);
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float dissolveU = VfxKit.SmoothStep(1.25f, 1.72f, t);

        for (int i = 0; i < _unitRigs.Count; i++)
        {
            BuffedUnitRig rig = _unitRigs[i];
            float pulse = 0.94f + 0.08f * Mathf.Sin(t * 12.0f + i * 1.1f);

            rig.ScarletFlame.Visible = flameAlpha > 0.01f;
            rig.ScarletFlame.Scale = new Vector3(pulse, riseU, pulse);
            VfxPrimitives.SetShaderParam(rig.ScarletFlame, "alpha_scale", flameAlpha * 0.78f);
            VfxPrimitives.SetShaderParam(rig.ScarletFlame, "dissolve", dissolveU * 0.90f);

            rig.GoldFlame.Visible = flameAlpha > 0.01f;
            rig.GoldFlame.Scale = new Vector3(pulse * 0.98f, riseU, pulse * 0.98f);
            VfxPrimitives.SetShaderParam(rig.GoldFlame, "alpha_scale", flameAlpha * 0.82f);
            VfxPrimitives.SetShaderParam(rig.GoldFlame, "dissolve", dissolveU * 0.90f);

            rig.FlameSparks.Emitting = t < 1.55f;
            rig.SereneSparks.Emitting = t >= 1.55f && t < Duration - 0.18f;
        }
    }

    private void UpdateHexagramAndCategoryOrbs(float t)
    {
        const float phase2Start = 0.65f;
        const float phase2End = 1.68f;
        if (t < phase2Start || t > phase2End)
        {
            if (_hexagramSeal is not null) _hexagramSeal.Visible = false;
            if (_hexTriangleA is not null) _hexTriangleA.Visible = false;
            if (_hexTriangleB is not null) _hexTriangleB.Visible = false;
            for (int i = 0; i < NenCategoryCount; i++)
            {
                _categoryOrbs[i].Visible = false;
                _categoryTrails[i].Visible = false;
            }
            return;
        }

        float phaseAlpha = VfxKit.Span(t, phase2Start, phase2End, soft: 0.16f);
        float expandU = VfxKit.Clamp01((t - phase2Start) / (ImpactTime - phase2Start));
        float postHoldU = VfxKit.Clamp01((t - ImpactTime) / (phase2End - ImpactTime));

        // Inverted orbit curve: 6 Nen category orbs expand outward to 1.45m (outside the pillar) at ImpactTime (0.90s)
        float orbRadius = t < ImpactTime
            ? Mathf.Lerp(0.24f, 1.45f, VfxKit.EaseOutCubic(expandU)) * _scale
            : Mathf.Lerp(1.45f, 1.56f, VfxKit.EaseOutQuad(postHoldU)) * _scale;

        float spinAngle = (t - phase2Start) * 5.2f + VfxKit.EaseOutCubic(expandU) * 1.4f;
        Basis tiltBasis = BuildCameraTiltBasis(25.0f);

        if (_hexagramSeal is not null)
        {
            float hexScale = Mathf.Max(0.22f, orbRadius / (1.42f * _scale));
            _hexagramSeal.Visible = phaseAlpha > 0.01f;
            _hexagramSeal.Transform = new Transform3D(
                tiltBasis.Rotated(tiltBasis.Y, spinAngle * 0.45f).Scaled(Vector3.One * hexScale),
                _haloCenter);
            VfxPrimitives.SetShaderParam(_hexagramSeal, "progress", phaseAlpha);
            VfxPrimitives.SetShaderParam(_hexagramSeal, "emission_strength", 2.8f * phaseAlpha);
        }

        for (int i = 0; i < NenCategoryCount; i++)
        {
            float angle = spinAngle + (i / (float)NenCategoryCount) * Mathf.Tau;
            float bob = Mathf.Sin(t * 11.0f + i * 1.05f) * (0.06f * _scale) * (1.0f - expandU * 0.35f);
            Vector3 localOrbOffset = new(
                Mathf.Cos(angle) * orbRadius,
                bob,
                Mathf.Sin(angle) * orbRadius);
            Vector3 orbPos = _haloCenter + tiltBasis * localOrbOffset;

            MeshInstance3D orb = _categoryOrbs[i];
            orb.Visible = phaseAlpha > 0.01f;
            orb.Position = orbPos;
            float orbScale = (0.95f + 0.16f * Mathf.Sin(t * 16.0f + i)) * phaseAlpha;
            orb.Scale = Vector3.One * orbScale;
            VfxPrimitives.SetShaderParam(orb, "alpha_scale", phaseAlpha);

            if (i % 2 == 0)
            {
                _hexTriA[i / 2] = orbPos;
            }
            else
            {
                _hexTriB[i / 2] = orbPos;
            }

            // Orbit motion arc trail behind each Nen category orb
            MeshInstance3D trail = _categoryTrails[i];
            if (orbRadius > 0.20f * _scale && phaseAlpha > 0.05f)
            {
                trail.Visible = true;
                for (int s = 0; s < _orbTrailBuffer.Length; s++)
                {
                    float frac = s / (float)(_orbTrailBuffer.Length - 1);
                    float trailAng = angle - (1.0f - frac) * 0.72f;
                    Vector3 localTrailOffset = new(
                        Mathf.Cos(trailAng) * orbRadius,
                        bob * frac,
                        Mathf.Sin(trailAng) * orbRadius);
                    _orbTrailBuffer[s] = _haloCenter + tiltBasis * localTrailOffset;
                }

                VfxPrimitives.UpdateRibbon(trail, _orbTrailBuffer, 0.02f * _scale * phaseAlpha, 0.14f * _scale * phaseAlpha);
                VfxPrimitives.SetShaderParam(trail, "alpha_scale", phaseAlpha * 0.85f);
            }
            else
            {
                trail.Visible = false;
            }
        }

        // Close hexagram triangle loops and draw glowing connecting hexagram ribbons
        _hexTriA[3] = _hexTriA[0];
        _hexTriB[3] = _hexTriB[0];

        if (_hexTriangleA is not null && _hexTriangleB is not null)
        {
            bool showHex = orbRadius > 0.22f * _scale && phaseAlpha > 0.05f;
            _hexTriangleA.Visible = showHex;
            _hexTriangleB.Visible = showHex;
            if (showHex)
            {
                float w = 0.085f * _scale * phaseAlpha;
                VfxPrimitives.UpdateRibbon(_hexTriangleA, _hexTriA, w, w);
                VfxPrimitives.UpdateRibbon(_hexTriangleB, _hexTriB, w, w);
                VfxPrimitives.SetShaderParam(_hexTriangleA, "alpha_scale", phaseAlpha * 0.92f);
                VfxPrimitives.SetShaderParam(_hexTriangleB, "alpha_scale", phaseAlpha * 0.92f);
            }
        }
    }

    private void UpdateCrownAndSupremePillar(float t)
    {
        if (t < ImpactTime)
        {
            if (_crownGroundRing is not null) _crownGroundRing.Visible = false;
            if (_crownHaloRing is not null) _crownHaloRing.Visible = false;
            if (_supremePillar is not null) _supremePillar.Visible = false;
            if (_supremeCorePillar is not null) _supremeCorePillar.Visible = false;
            if (_awakeningCoreSphere is not null) _awakeningCoreSphere.Visible = false;
            return;
        }

        float age = t - ImpactTime;

        if (_crownGroundRing is not null)
        {
            float u = VfxKit.Clamp01(age / 0.62f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.45f, 3.25f, VfxKit.EaseOutCubic(u));
            _crownGroundRing.Visible = u < 0.99f;
            _crownGroundRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_crownGroundRing, ScarletGoldPalette.Primary, alpha, 3.6f);
        }

        if (_crownHaloRing is not null)
        {
            float u = VfxKit.Clamp01(age / 0.72f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.35f, 2.75f, VfxKit.EaseOutCubic(u));
            _crownHaloRing.Visible = u < 0.99f;
            _crownHaloRing.Position = _haloCenter + Vector3.Up * (0.95f * u * _scale);
            _crownHaloRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_crownHaloRing, GoldCrownPalette.Core, alpha, 3.8f);
        }

        float pillarFade = VfxKit.Span(t, ImpactTime, 1.88f, soft: 0.24f);
        float pillarRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
        float pillarDissolve = VfxKit.SmoothStep(1.42f, 1.88f, t);

        if (_supremePillar is not null)
        {
            _supremePillar.Visible = pillarFade > 0.01f;
            _supremePillar.Scale = new Vector3(1.0f + 0.25f * pillarDissolve, pillarRise, 1.0f + 0.25f * pillarDissolve);
            VfxPrimitives.SetShaderParam(_supremePillar, "alpha_scale", pillarFade * 0.78f);
            VfxPrimitives.SetShaderParam(_supremePillar, "dissolve", pillarDissolve * 0.92f);
        }

        if (_supremeCorePillar is not null)
        {
            _supremeCorePillar.Visible = pillarFade > 0.01f;
            _supremeCorePillar.Scale = new Vector3(1.0f, pillarRise, 1.0f);
            VfxPrimitives.SetShaderParam(_supremeCorePillar, "alpha_scale", pillarFade * 0.92f);
            VfxPrimitives.SetShaderParam(_supremeCorePillar, "dissolve", pillarDissolve * 0.92f);
        }

        if (_awakeningCoreSphere is not null)
        {
            float bell = VfxKit.Bell(age, 0.05f, 0.26f);
            _awakeningCoreSphere.Visible = bell > 0.01f;
            _awakeningCoreSphere.Scale = Vector3.One * (0.55f + 0.55f * bell);
            VfxPrimitives.SetShaderParam(_awakeningCoreSphere, "alpha_scale", VfxKit.Clamp01(bell * 1.15f));
        }
    }

    private void UpdateLights(float t)
    {
        if (_casterLight is not null)
        {
            float eyeGlow = VfxKit.Bell(t, 0.08f, 0.24f) * 2.8f + VfxKit.Span(t, 0.0f, 1.50f, soft: 0.25f) * 1.4f;
            _casterLight.LightEnergy = eyeGlow * (1.0f - VfxKit.SmoothStep(1.45f, 1.95f, t));
        }

        if (_haloLight is not null)
        {
            float hexGlow = VfxKit.Span(t, 0.60f, 1.85f, soft: 0.20f) * 2.2f;
            float crownSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.30f) * 4.2f;
            float fade = 1.0f - VfxKit.SmoothStep(1.70f, Duration, t);
            _haloLight.LightEnergy = (hexGlow + crownSpike) * fade;
        }
    }

    private List<Vector3> CollectUniqueBuffedPositions()
    {
        List<Vector3> unique = new();
        IReadOnlyList<Vector3> source = Context.TargetUnitPositions is { Count: > 0 } unitTargets
            ? unitTargets
            : GetImpactPoints();

        for (int i = 0; i < source.Count; i++)
        {
            AddIfUnique(unique, source[i]);
        }

        // Also include CasterPos if no target units matched or caster is among the awakened
        if (unique.Count == 0)
        {
            unique.Add(Context.CasterPos);
        }

        return unique;
    }

    private static void AddIfUnique(List<Vector3> list, Vector3 pos)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].DistanceSquaredTo(pos) < 0.04f)
            {
                return;
            }
        }

        list.Add(pos);
    }

    private Basis BuildCameraTiltBasis(float tiltDegrees)
    {
        Vector3 toCam = new(0.0f, 0.0f, 1.0f);
        Camera3D? cam = GetViewport()?.GetCamera3D();
        if (cam is not null)
        {
            Vector3 delta = cam.GlobalPosition - _haloCenter;
            delta.Y = 0.0f;
            if (delta.LengthSquared() > 1e-4f)
            {
                toCam = delta.Normalized();
            }
        }

        Vector3 tiltAxis = Vector3.Up.Cross(toCam);
        if (tiltAxis.LengthSquared() < 1e-4f)
        {
            tiltAxis = Vector3.Right;
        }
        else
        {
            tiltAxis = tiltAxis.Normalized();
        }

        return new Basis(tiltAxis, Mathf.DegToRad(tiltDegrees));
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float c = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, c);
            std.EmissionEnergyMultiplier = baseEmission * c;
        }
    }
}
