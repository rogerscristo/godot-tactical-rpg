using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Killua Zoldyck's <i>Godspeed: Narukami (Thunderbolt)</i> VFX.
/// Phase 1 (0.0-0.45s): Electric silver-cyan Transmuter Nen aura wraps the caster with crackling
/// 24 Hz lightning filaments, then an electric afterimage streak shoots steeply into the sky (Y 0 -> 7.0).
/// Phase 2 (0.45-1.55s): High above the target (+6.5 Y), a blinding white-cyan electric orb snaps open
/// and hurls a colossal forked sky-to-ground lightning bolt (thick core ribbon + 4 jagged branches
/// redrawn at 24 Hz) onto the target at 0.88s, followed by crackling cyan paralysis lightning rings
/// pulsing tightly around all affected points.
/// Phase 3 (1.55-2.2s): Residual silver-blue static arcs snap out into ozone sparks.
/// </summary>
[VfxSpell("godspeed_narukami")]
public partial class GodspeedNarukamiVfx : VfxBaseEffect
{
    private const float SkyOrbHeight = 6.5f;
    private const float AfterimagePeakHeight = 7.0f;
    private const float BoltFps = 24.0f;
    private const int CasterFilamentCount = 4;
    private const int CasterFilamentSamples = 9;
    private const int SkyStreakSamples = 14;
    private const int MainBoltSamples = 17;
    private const int BranchCount = 4;
    private const int BranchSamples = 9;
    private const int MaxParalysisTargets = 1;

    private static readonly VfxPalette TransmuterCyanPalette = new(
        Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.22f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.46f, 0.66f, 1.00f, 1.0f),
        DarkAccent: new Color(0.04f, 0.12f, 0.28f, 1.0f),
        LightColor: new Color(0.64f, 0.94f, 1.00f, 1.0f));

    private static readonly VfxPalette NarukamiCorePalette = new(
        Core: new Color(0.95f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.12f, 0.82f, 1.00f, 1.0f),
        Secondary: new Color(0.04f, 0.36f, 0.96f, 1.0f),
        DarkAccent: new Color(0.06f, 0.14f, 0.34f, 1.0f),
        LightColor: new Color(0.56f, 0.92f, 1.00f, 1.0f));

    private readonly struct ParalysisTarget
    {
        public readonly Vector3 Position;
        public readonly MeshInstance3D InnerRing;
        public readonly StandardMaterial3D InnerMat;
        public readonly MeshInstance3D OuterRing;
        public readonly StandardMaterial3D OuterMat;
        public readonly MeshInstance3D StaticArc;

        public ParalysisTarget(
            Vector3 position,
            MeshInstance3D innerRing,
            StandardMaterial3D innerMat,
            MeshInstance3D outerRing,
            StandardMaterial3D outerMat,
            MeshInstance3D staticArc)
        {
            Position = position;
            InnerRing = innerRing;
            InnerMat = innerMat;
            OuterRing = outerRing;
            OuterMat = outerMat;
            StaticArc = staticArc;
        }
    }

    private readonly Vector3[] _filamentBuffer = new Vector3[CasterFilamentSamples];
    private readonly Vector3[] _skyStreakBuffer = new Vector3[SkyStreakSamples];
    private readonly Vector3[] _mainBoltBuffer = new Vector3[MainBoltSamples];
    private readonly Vector3[] _branchBuffer = new Vector3[BranchSamples];

    private readonly List<MeshInstance3D> _casterFilaments = new();
    private readonly List<MeshInstance3D> _branchRibbons = new();
    private readonly List<ParalysisTarget> _paralysisTargets = new();

    private float _scale;
    private Vector3 _skyOrbPos;
    private Vector3 _afterimageTopPos;

    private MeshInstance3D? _casterAuraCylinder;
    private MeshInstance3D? _casterBaseRing;
    private StandardMaterial3D? _casterBaseRingMat;
    private MeshInstance3D? _afterimageOrb;
    private MeshInstance3D? _skyStreakRibbon;

    private MeshInstance3D? _skyOrb;
    private MeshInstance3D? _skyOrbRing;
    private StandardMaterial3D? _skyOrbRingMat;
    private MeshInstance3D? _mainBoltRibbon;
    private MeshInstance3D? _groundScorchMark;
    private MeshInstance3D? _impactShockRing;
    private StandardMaterial3D? _impactShockMat;

    private CpuParticles3D? _ozoneSparks;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _groundLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.88f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _skyOrbPos = Context.TargetPos + Vector3.Up * (SkyOrbHeight * _scale);
        _afterimageTopPos = Context.CasterPos.Lerp(Context.TargetPos, 0.55f) + Vector3.Up * (AfterimagePeakHeight * _scale);

        _casterFilaments.Clear();
        _branchRibbons.Clear();
        _paralysisTargets.Clear();

        SetupPhase1Godspeed();
        SetupPhase2Narukami();
        SetupPhase3OzoneAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.32f, -2.5f);

        CpuParticles3D thunderBurst = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.65f,
            speedMin: 3.0f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: NarukamiCorePalette.Core,
            endColor: TransmuterCyanPalette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        thunderBurst.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(thunderBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = Mathf.FloorToInt(Mathf.Max(0.0f, t) * BoltFps);

        UpdatePhase1Godspeed(t, frame);
        UpdatePhase2Narukami(t, frame);
        UpdateParalysisRingsAndStatic(t, frame);
        UpdatePhase3OzoneAndLights(t, frame);
    }

    private void SetupPhase1Godspeed()
    {
        _casterAuraCylinder = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.68f * _scale,
            bottomRadius: 0.56f * _scale,
            height: 2.05f * _scale,
            palette: TransmuterCyanPalette,
            emission: 3.4f,
            scroll: new Vector2(0.8f, -4.6f));
        _casterAuraCylinder.Position = Context.CasterPos + Vector3.Up * (1.02f * _scale);
        VfxPrimitives.SetShaderParam(_casterAuraCylinder, "fresnel_power", 1.5f);
        AddChild(_casterAuraCylinder);

        _casterBaseRing = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.72f * _scale, TransmuterCyanPalette, emission: 3.2f);
        _casterBaseRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_casterBaseRing);
        _casterBaseRingMat = _casterBaseRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(TransmuterCyanPalette.Primary, 3.2f);
        _casterBaseRing.MaterialOverride = _casterBaseRingMat;

        for (int i = 0; i < CasterFilamentCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? NarukamiCorePalette : TransmuterCyanPalette;
            MeshInstance3D filament = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.8f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(filament, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(filament, "fade_ends", 0.04f);
            AddChild(filament);
            _casterFilaments.Add(filament);
        }

        // Electric afterimage shooting into the sky
        _afterimageOrb = VfxPrimitives.CreateEnergySphere(0.32f * _scale, NarukamiCorePalette, emission: 5.2f, displaceAmp: 0.09f);
        _afterimageOrb.Visible = false;
        AddChild(_afterimageOrb);

        _skyStreakRibbon = VfxPrimitives.CreateDynamicRibbon(TransmuterCyanPalette, emission: 5.0f, jitterAmp: 0.025f);
        VfxPrimitives.SetShaderParam(_skyStreakRibbon, "core_width", 0.38f);
        VfxPrimitives.SetShaderParam(_skyStreakRibbon, "fade_ends", 0.04f);
        _skyStreakRibbon.Visible = false;
        AddChild(_skyStreakRibbon);
    }

    private void SetupPhase2Narukami()
    {
        // High sky orb above TargetPos + Up * 6.5f
        _skyOrb = VfxPrimitives.CreateEnergySphere(0.82f * _scale, NarukamiCorePalette, emission: 5.4f, displaceAmp: 0.14f);
        _skyOrb.Position = _skyOrbPos;
        _skyOrb.Visible = false;
        AddChild(_skyOrb);

        _skyOrbRing = VfxPrimitives.CreateShockRing(0.85f * _scale, 1.38f * _scale, TransmuterCyanPalette, emission: 4.0f);
        _skyOrbRing.Position = _skyOrbPos;
        _skyOrbRing.Visible = false;
        AddChild(_skyOrbRing);
        _skyOrbRingMat = _skyOrbRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(TransmuterCyanPalette.Primary, 4.0f);
        _skyOrbRing.MaterialOverride = _skyOrbRingMat;

        // Colossal forked sky-to-ground zigzag lightning bolt (jagged 24 Hz core ribbon + 4 branches)
        _mainBoltRibbon = VfxPrimitives.CreateDynamicRibbon(NarukamiCorePalette, emission: 3.0f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_mainBoltRibbon, "core_width", 0.26f);
        VfxPrimitives.SetShaderParam(_mainBoltRibbon, "fade_ends", 0.01f);
        _mainBoltRibbon.Visible = false;
        AddChild(_mainBoltRibbon);

        for (int i = 0; i < BranchCount; i++)
        {
            VfxPalette branchPal = (i % 2 == 0) ? TransmuterCyanPalette : NarukamiCorePalette;
            MeshInstance3D branch = VfxPrimitives.CreateDynamicRibbon(branchPal, emission: 5.0f, jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(branch, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(branch, "fade_ends", 0.03f);
            branch.Visible = false;
            AddChild(branch);
            _branchRibbons.Add(branch);
        }

        _groundScorchMark = VfxPrimitives.CreateGroundMark(1.95f * _scale, TransmuterCyanPalette, patternType: 2, emission: 2.6f);
        _groundScorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _groundScorchMark.Visible = false;
        AddChild(_groundScorchMark);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.36f * _scale, 0.72f * _scale, NarukamiCorePalette, emission: 4.2f);
        _impactShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);
        _impactShockMat = _impactShockRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(NarukamiCorePalette.Primary, 4.2f);
        _impactShockRing.MaterialOverride = _impactShockMat;

        // Limit paralysis rings to the primary target (max 2 rings: inner + outer)
        Vector3 primaryPos = Context.TargetPos;
        {
            MeshInstance3D innerRing = VfxPrimitives.CreateShockRing(0.46f * _scale, 0.62f * _scale, NarukamiCorePalette, emission: 3.2f);
            innerRing.Position = primaryPos + Vector3.Up * (0.35f * _scale);
            innerRing.Visible = false;
            AddChild(innerRing);
            StandardMaterial3D innerMat = innerRing.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(NarukamiCorePalette.Core, 3.2f);
            innerRing.MaterialOverride = innerMat;

            MeshInstance3D outerRing = VfxPrimitives.CreateShockRing(0.62f * _scale, 0.80f * _scale, TransmuterCyanPalette, emission: 2.8f);
            outerRing.Position = primaryPos + Vector3.Up * (0.85f * _scale);
            outerRing.Visible = false;
            AddChild(outerRing);
            StandardMaterial3D outerMat = outerRing.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(TransmuterCyanPalette.Primary, 2.8f);
            outerRing.MaterialOverride = outerMat;

            MeshInstance3D staticArc = VfxPrimitives.CreateDynamicRibbon(NarukamiCorePalette, emission: 3.4f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(staticArc, "core_width", 0.28f);
            staticArc.Visible = false;
            AddChild(staticArc);

            _paralysisTargets.Add(new ParalysisTarget(primaryPos, innerRing, innerMat, outerRing, outerMat, staticArc));
        }
    }

    private void SetupPhase3OzoneAndLights()
    {
        _ozoneSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.58f,
            speedMin: 1.2f * _scale,
            speedMax: 3.5f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: NarukamiCorePalette.Core,
            endColor: TransmuterCyanPalette.Secondary,
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        _ozoneSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _ozoneSparks.EmissionRingRadius = 1.65f * _scale;
        _ozoneSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _ozoneSparks.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        _ozoneSparks.Emitting = false;
        AddChild(_ozoneSparks);

        _skyLight = VfxPrimitives.CreateDynamicLight(NarukamiCorePalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _skyLight.Position = _skyOrbPos;
        AddChild(_skyLight);

        _groundLight = VfxPrimitives.CreateDynamicLight(TransmuterCyanPalette.LightColor, energy: 1.6f, range: 10.5f * _scale);
        _groundLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_groundLight);
    }

    private void UpdatePhase1Godspeed(float t, int frame)
    {
        float casterFade = 1.0f - VfxKit.SmoothStep(0.32f, 0.54f, t);
        float flicker = 0.78f + 0.28f * VfxKit.Hash(frame, 11, 29);

        if (_casterAuraCylinder is not null)
        {
            _casterAuraCylinder.Visible = casterFade > 0.01f;
            float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.16f));
            _casterAuraCylinder.Scale = new Vector3(flicker, Mathf.Max(0.15f, rise), flicker);
            _casterAuraCylinder.Rotation = new Vector3(0.0f, t * 6.0f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterAuraCylinder, "alpha_scale", casterFade * 0.90f);
            VfxPrimitives.SetShaderParam(_casterAuraCylinder, "emission_strength", 3.6f * casterFade);
        }

        if (_casterBaseRing is not null && _casterBaseRingMat is not null)
        {
            float ringPulse = 1.0f + 0.18f * Mathf.Sin(t * 28.0f);
            _casterBaseRing.Visible = casterFade > 0.01f;
            _casterBaseRing.Scale = new Vector3(ringPulse, 1.0f, ringPulse);
            _casterBaseRingMat.AlbedoColor = new Color(TransmuterCyanPalette.Primary.R, TransmuterCyanPalette.Primary.G, TransmuterCyanPalette.Primary.B, casterFade);
            _casterBaseRingMat.EmissionEnergyMultiplier = 3.2f * casterFade;
        }

        // Sustain Killua's crackling 24 Hz lightning filaments around CasterPos through t = 1.35s
        float filamentFade = 1.0f - VfxKit.SmoothStep(1.05f, 1.35f, t);
        for (int i = 0; i < _casterFilaments.Count; i++)
        {
            MeshInstance3D fil = _casterFilaments[i];
            if (filamentFade <= 0.02f)
            {
                fil.Visible = false;
                continue;
            }

            fil.Visible = true;
            float a = i * (Mathf.Tau / CasterFilamentCount) + t * 5.2f;
            Vector3 p0 = Context.CasterPos + new Vector3(Mathf.Cos(a) * 0.55f * _scale, 0.12f * _scale, Mathf.Sin(a) * 0.55f * _scale);
            Vector3 p1 = Context.CasterPos + new Vector3(Mathf.Cos(a + 2.1f) * 0.48f * _scale, (1.45f + 0.35f * (i % 2)) * _scale, Mathf.Sin(a + 2.1f) * 0.48f * _scale);

            FillJaggedBolt(_filamentBuffer, p0, p1, 0.24f * _scale, frame, 1100 + i * 53);
            float w = 0.09f * _scale * filamentFade;
            VfxPrimitives.UpdateRibbon(fil, _filamentBuffer, w, w * 0.5f);
            VfxPrimitives.SetShaderParam(fil, "alpha_scale", filamentFade * flicker);
            VfxPrimitives.SetShaderParam(fil, "emission_strength", 3.2f);
        }

        // Caster's electric afterimage streak shooting steeply into the sky (Y 0 -> 7.0f) over 0.14s -> 0.48s
        const float leapStart = 0.14f;
        const float leapEnd = 0.48f;
        float leapSpan = VfxKit.Span(t, leapStart, leapEnd + 0.16f, soft: 0.06f);
        Vector3 leapOrigin = Context.CasterPos + Vector3.Up * (0.25f * _scale);

        if (_afterimageOrb is not null)
        {
            if (t >= leapStart && t <= leapEnd)
            {
                float u = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - leapStart) / (leapEnd - leapStart)));
                _afterimageOrb.Visible = true;
                _afterimageOrb.Position = leapOrigin.Lerp(_afterimageTopPos, u);
                _afterimageOrb.Scale = new Vector3(0.75f, 1.85f, 0.75f) * (1.0f - u * 0.35f);
                VfxPrimitives.SetShaderParam(_afterimageOrb, "alpha_scale", 1.0f - u * 0.3f);
            }
            else
            {
                _afterimageOrb.Visible = false;
            }
        }

        if (_skyStreakRibbon is not null)
        {
            if (leapSpan <= 0.02f)
            {
                _skyStreakRibbon.Visible = false;
            }
            else
            {
                float headU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - leapStart) / (leapEnd - leapStart)));
                float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - leapStart - 0.10f) / (leapEnd - leapStart)));
                if (headU - tailU > 0.03f)
                {
                    _skyStreakRibbon.Visible = true;
                    Vector3 segStart = leapOrigin.Lerp(_afterimageTopPos, tailU);
                    Vector3 segEnd = leapOrigin.Lerp(_afterimageTopPos, headU);
                    FillJaggedBolt(_skyStreakBuffer, segStart, segEnd, 0.28f * _scale, frame, 1750);
                    float w = 0.24f * _scale * leapSpan;
                    VfxPrimitives.UpdateRibbon(_skyStreakRibbon, _skyStreakBuffer, w * 0.35f, w);
                    VfxPrimitives.SetShaderParam(_skyStreakRibbon, "alpha_scale", leapSpan);
                    VfxPrimitives.SetShaderParam(_skyStreakRibbon, "emission_strength", 5.4f);
                }
                else
                {
                    _skyStreakRibbon.Visible = false;
                }
            }
        }
    }

    private void UpdatePhase2Narukami(float t, int frame)
    {
        float orbSpan = VfxKit.Span(t, 0.42f, 1.70f, soft: 0.12f);
        float orbOpen = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.42f) / 0.22f));
        float orbPulse = 1.0f + 0.18f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.22f) + 0.08f * VfxKit.Flicker(t, 28.0f);

        if (_skyOrb is not null)
        {
            _skyOrb.Visible = orbSpan > 0.01f;
            _skyOrb.Scale = Vector3.One * (orbOpen * orbPulse);
            VfxPrimitives.SetShaderParam(_skyOrb, "alpha_scale", orbSpan);
            VfxPrimitives.SetShaderParam(_skyOrb, "emission_strength", 5.2f * orbSpan);
        }

        if (_skyOrbRing is not null && _skyOrbRingMat is not null)
        {
            float ringScale = orbOpen * (0.9f + 0.35f * Mathf.Sin(t * 14.0f));
            _skyOrbRing.Visible = orbSpan > 0.01f;
            _skyOrbRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _skyOrbRing.Rotation = new Vector3(0.18f * Mathf.Sin(t * 4.0f), t * 3.5f, 0.16f * Mathf.Cos(t * 3.5f));
            _skyOrbRingMat.AlbedoColor = new Color(TransmuterCyanPalette.Primary.R, TransmuterCyanPalette.Primary.G, TransmuterCyanPalette.Primary.B, orbSpan);
            _skyOrbRingMat.EmissionEnergyMultiplier = 4.2f * orbSpan;
        }

        // Colossal forked sky-to-ground Narukami bolt (0.80s -> 1.85s)
        const float boltStart = 0.80f;
        const float boltEnd = 1.85f;
        if (t < boltStart || t > boltEnd)
        {
            if (_mainBoltRibbon is not null) _mainBoltRibbon.Visible = false;
            for (int i = 0; i < _branchRibbons.Count; i++) _branchRibbons[i].Visible = false;
            if (_groundScorchMark is not null) _groundScorchMark.Visible = false;
            if (_impactShockRing is not null) _impactShockRing.Visible = false;
            return;
        }

        float plungeU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - boltStart) / (ImpactTime - boltStart)));
        float strikeAlpha = 1.0f - VfxKit.SmoothStep(1.42f, boltEnd, t);
        float phase3Snap = t >= 1.55f ? (VfxKit.Hash(frame, 7, 19) > 0.25f ? 0.65f : 0.0f) : 1.0f;
        float boltVisibility = strikeAlpha * phase3Snap;

        Vector3 currentGroundTarget = _skyOrbPos.Lerp(Context.TargetPos + Vector3.Up * (0.06f * _scale), plungeU);
        FillJaggedBolt(_mainBoltBuffer, _skyOrbPos, currentGroundTarget, 0.85f * _scale, frame, 2400);

        if (_mainBoltRibbon is not null)
        {
            _mainBoltRibbon.Visible = boltVisibility > 0.02f;
            if (_mainBoltRibbon.Visible)
            {
                float boltWidth = (0.58f - 0.12f * (1.0f - strikeAlpha)) * _scale * strikeAlpha;
                VfxPrimitives.UpdateRibbon(_mainBoltRibbon, _mainBoltBuffer, boltWidth, boltWidth * 0.72f);
                VfxPrimitives.SetShaderParam(_mainBoltRibbon, "alpha_scale", boltVisibility);
                VfxPrimitives.SetShaderParam(_mainBoltRibbon, "emission_strength", 3.0f * (0.75f + 0.25f * strikeAlpha));
            }
        }

        // 4 jagged secondary branches forking off the main bolt at 24 Hz
        for (int i = 0; i < _branchRibbons.Count; i++)
        {
            MeshInstance3D branch = _branchRibbons[i];
            if (boltVisibility <= 0.03f || plungeU < 0.45f)
            {
                branch.Visible = false;
                continue;
            }

            branch.Visible = true;
            int tapIdx = Mathf.Clamp(3 + i * 3, 1, MainBoltSamples - 3);
            Vector3 branchOrigin = _mainBoltBuffer[tapIdx];
            float angle = i * (Mathf.Tau / BranchCount) + (VfxKit.Hash(frame, i, 33) - 0.5f) * 0.6f;
            float reach = Mathf.Lerp(1.35f, 2.35f, VfxKit.Hash(frame, i, 77)) * _scale;
            Vector3 branchEnd = Context.TargetPos + new Vector3(Mathf.Cos(angle) * reach, 0.08f * _scale, Mathf.Sin(angle) * reach);

            FillJaggedBolt(_branchBuffer, branchOrigin, branchEnd, 0.34f * _scale, frame, 3100 + i * 89);
            float bw = 0.20f * _scale * strikeAlpha;
            VfxPrimitives.UpdateRibbon(branch, _branchBuffer, bw, 0.03f * _scale);
            VfxPrimitives.SetShaderParam(branch, "alpha_scale", boltVisibility * 0.92f);
            VfxPrimitives.SetShaderParam(branch, "emission_strength", 5.2f);
        }

        if (t < ImpactTime)
        {
            if (_groundScorchMark is not null) _groundScorchMark.Visible = false;
            if (_impactShockRing is not null) _impactShockRing.Visible = false;
            return;
        }

        float impactAge = t - ImpactTime;
        if (_groundScorchMark is not null)
        {
            float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(impactAge / 0.14f));
            float fade = 1.0f - VfxKit.SmoothStep(1.60f, Duration - 0.05f, t);
            _groundScorchMark.Visible = fade > 0.01f;
            _groundScorchMark.Scale = Vector3.One * reveal;
            VfxPrimitives.SetShaderParam(_groundScorchMark, "progress", reveal);
            VfxPrimitives.SetShaderParam(_groundScorchMark, "fade", fade);
        }

        if (_impactShockRing is not null && _impactShockMat is not null)
        {
            float ringU = VfxKit.Clamp01(impactAge / 0.58f);
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            float ringScale = Mathf.Lerp(0.45f, 3.35f * _scale, VfxKit.EaseOutCubic(ringU));
            _impactShockRing.Visible = ringU < 0.99f;
            _impactShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _impactShockMat.AlbedoColor = new Color(NarukamiCorePalette.Primary.R, NarukamiCorePalette.Primary.G, NarukamiCorePalette.Primary.B, ringAlpha);
            _impactShockMat.EmissionEnergyMultiplier = 4.2f * ringAlpha;
        }
    }

    private void UpdateParalysisRingsAndStatic(float t, int frame)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _paralysisTargets.Count; i++)
            {
                _paralysisTargets[i].InnerRing.Visible = false;
                _paralysisTargets[i].OuterRing.Visible = false;
                _paralysisTargets[i].StaticArc.Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;
        float paraFade = 1.0f - VfxKit.SmoothStep(1.52f, 2.08f, t);
        float snapFlicker = t >= 1.55f ? (0.40f + 0.60f * VfxKit.Hash(frame, 17, 63)) : (0.75f + 0.25f * VfxKit.Hash(frame, 17, 63));

        for (int i = 0; i < _paralysisTargets.Count; i++)
        {
            ParalysisTarget pt = _paralysisTargets[i];
            if (paraFade <= 0.01f)
            {
                pt.InnerRing.Visible = false;
                pt.OuterRing.Visible = false;
                pt.StaticArc.Visible = false;
                continue;
            }

            float pulse = 0.88f + 0.22f * Mathf.Sin(t * 24.0f + i * 1.4f);
            float liftA = (0.35f + 0.28f * Mathf.Sin(t * 10.0f + i)) * _scale;
            float liftB = (0.90f - 0.24f * Mathf.Cos(t * 12.0f + i)) * _scale;

            pt.InnerRing.Visible = true;
            pt.InnerRing.Position = pt.Position + Vector3.Up * liftA;
            pt.InnerRing.Scale = new Vector3(pulse, 1.0f, pulse);
            pt.InnerRing.Rotation = new Vector3(0.22f * Mathf.Sin(t * 9.0f + i), t * 6.5f, 0.18f * Mathf.Cos(t * 7.0f));
            pt.InnerMat.AlbedoColor = new Color(NarukamiCorePalette.Core.R, NarukamiCorePalette.Core.G, NarukamiCorePalette.Core.B, paraFade * snapFlicker);
            pt.InnerMat.EmissionEnergyMultiplier = 4.0f * paraFade * snapFlicker;

            pt.OuterRing.Visible = true;
            pt.OuterRing.Position = pt.Position + Vector3.Up * liftB;
            pt.OuterRing.Scale = new Vector3(1.0f / Mathf.Max(0.75f, pulse), 1.0f, 1.0f / Mathf.Max(0.75f, pulse));
            pt.OuterRing.Rotation = new Vector3(-0.20f * Mathf.Cos(t * 8.0f), -t * 5.8f, 0.20f * Mathf.Sin(t * 6.0f + i));
            pt.OuterMat.AlbedoColor = new Color(TransmuterCyanPalette.Primary.R, TransmuterCyanPalette.Primary.G, TransmuterCyanPalette.Primary.B, paraFade * snapFlicker * 0.9f);
            pt.OuterMat.EmissionEnergyMultiplier = 3.4f * paraFade * snapFlicker;

            // Static discharge arc crackling tightly around the paralyzed target
            pt.StaticArc.Visible = age > 0.04f;
            if (pt.StaticArc.Visible)
            {
                float a0 = VfxKit.Hash(frame, i, 901) * Mathf.Tau;
                float a1 = a0 + Mathf.Lerp(1.8f, 3.2f, VfxKit.Hash(frame, i, 907));
                Vector3 arcStart = pt.Position + new Vector3(Mathf.Cos(a0) * 0.58f * _scale, liftA, Mathf.Sin(a0) * 0.58f * _scale);
                Vector3 arcEnd = pt.Position + new Vector3(Mathf.Cos(a1) * 0.62f * _scale, liftB, Mathf.Sin(a1) * 0.62f * _scale);
                FillJaggedBolt(_branchBuffer, arcStart, arcEnd, 0.20f * _scale, frame, 4100 + i * 73);
                float sw = 0.10f * _scale * paraFade;
                VfxPrimitives.UpdateRibbon(pt.StaticArc, _branchBuffer, sw, sw * 0.55f);
                VfxPrimitives.SetShaderParam(pt.StaticArc, "alpha_scale", paraFade * snapFlicker);
                VfxPrimitives.SetShaderParam(pt.StaticArc, "emission_strength", 4.6f);
            }
        }
    }

    private void UpdatePhase3OzoneAndLights(float t, int frame)
    {
        if (_ozoneSparks is not null)
        {
            _ozoneSparks.Emitting = t >= 1.48f && t <= 2.04f;
        }

        float lightFlicker = 0.78f + 0.24f * VfxKit.Hash(frame, 5, 43);

        if (_skyLight is not null)
        {
            float charge = VfxKit.Span(t, 0.40f, 1.65f, soft: 0.14f) * 3.2f;
            float spike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.24f) * 6.8f;
            _skyLight.LightEnergy = (charge + spike) * lightFlicker;
        }

        if (_groundLight is not null)
        {
            if (t < 0.45f)
            {
                _groundLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
                _groundLight.LightEnergy = (1.8f + 1.4f * VfxKit.Clamp01(t / 0.35f)) * (1.0f - VfxKit.SmoothStep(0.30f, 0.45f, t)) * lightFlicker;
            }
            else
            {
                _groundLight.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
                float sustain = VfxKit.Span(t, 0.78f, 1.95f, soft: 0.14f) * 2.6f;
                float impactFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.30f) * 7.8f;
                _groundLight.LightEnergy = (sustain + impactFlash) * lightFlicker;
            }
        }
    }

    private static void FillJaggedBolt(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count == 0)
        {
            return;
        }

        buffer[0] = start;
        if (count == 1)
        {
            return;
        }

        buffer[count - 1] = end;
        if (count == 2)
        {
            return;
        }

        Vector3 delta = end - start;
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
        {
            for (int i = 1; i < count - 1; i++)
            {
                buffer[i] = start;
            }
            return;
        }

        Vector3 dir = delta / Mathf.Sqrt(lenSq);
        Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(upRef).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        SubdivideBolt(buffer, 0, count - 1, jaggedness, perpA, perpB, frame, seed);
    }

    private static void SubdivideBolt(
        Span<Vector3> buffer,
        int lo,
        int hi,
        float displacement,
        Vector3 perpA,
        Vector3 perpB,
        int frame,
        int seed)
    {
        if (hi - lo <= 1)
        {
            return;
        }

        int mid = (lo + hi) >> 1;
        Vector3 midpoint = (buffer[lo] + buffer[hi]) * 0.5f;

        float ox = VfxKit.Hash(frame, mid, seed) * 2.0f - 1.0f;
        float oy = VfxKit.Hash(frame, mid, seed + 7919) * 2.0f - 1.0f;
        buffer[mid] = midpoint + (perpA * ox + perpB * oy) * displacement;

        float nextDisp = displacement * 0.56f;
        SubdivideBolt(buffer, lo, mid, nextDisp, perpA, perpB, frame, seed);
        SubdivideBolt(buffer, mid, hi, nextDisp, perpA, perpB, frame, seed);
    }
}
