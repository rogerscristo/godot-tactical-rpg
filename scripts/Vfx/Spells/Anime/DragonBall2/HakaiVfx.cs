using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball Lord Beerus's Hakai (God of Destruction Erasure) VFX: a terrifying pitch-black
/// obsidian God of Destruction orb wrapped in a seething royal-violet and bright magenta HDR aura
/// with crackling God-ki arcs hovers over the target, contracts to a blinding magenta-white pinpoint,
/// and unleashes a quiet, eerie erasure wave with void vortex, hex barrier wave, twin magenta-black
/// shock rings, and 100+ luminous violet-gold disintegration stardust particles rising into nothingness.
/// </summary>
[VfxSpell("hakai")]
public partial class HakaiVfx : VfxBaseEffect
{
    private const float ContractStart = 0.75f;
    private const float ErasureWaveEnd = 1.85f;
    private const int GodKiArcCount = 4;
    private const int GodKiArcPoints = 9;
    private const int DisintegrationRibbonCount = 3;
    private const int DisintegrationRibbonSamples = 18;

    private static readonly VfxPalette HakaiAuraPalette = new(
        Core: new Color(1.00f, 0.72f, 1.00f, 1.0f),
        Primary: new Color(0.62f, 0.10f, 0.96f, 1.0f),
        Secondary: new Color(0.24f, 0.02f, 0.44f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.06f, 1.0f),
        LightColor: new Color(0.82f, 0.24f, 1.00f, 1.0f));

    private static readonly VfxPalette HakaiMagentaPalette = new(
        Core: new Color(1.00f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(1.00f, 0.22f, 0.84f, 1.0f),
        Secondary: new Color(0.46f, 0.04f, 0.74f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.08f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.92f, 1.0f));

    private static readonly VfxPalette HakaiVoidDarkPalette = new(
        Core: new Color(0.04f, 0.01f, 0.07f, 1.0f),
        Primary: new Color(0.18f, 0.02f, 0.26f, 1.0f),
        Secondary: new Color(0.03f, 0.01f, 0.05f, 1.0f),
        DarkAccent: new Color(0.01f, 0.00f, 0.02f, 1.0f),
        LightColor: new Color(0.56f, 0.12f, 0.82f, 1.0f));

    private static readonly Color GoldStardustColor = new(1.00f, 0.88f, 0.48f, 1.0f);
    private static readonly Color VioletStardustColor = new(0.76f, 0.34f, 1.00f, 1.0f);

    private static readonly VfxPalette HakaiRibbonPalette = new(
        Core: GoldStardustColor,
        Primary: VioletStardustColor,
        Secondary: new Color(0.38f, 0.06f, 0.68f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.08f, 1.0f),
        LightColor: GoldStardustColor);

    private readonly List<MeshInstance3D> _godKiArcs = new();
    private readonly Vector3[] _arcBuffer = new Vector3[GodKiArcPoints];
    private readonly List<MeshInstance3D> _erasureRibbons = new();
    private readonly Vector3[] _erasureRibbonBuffer = new Vector3[DisintegrationRibbonSamples];

    private float _scale;
    private Vector3 _orbCenter;

    private MeshInstance3D? _obsidianCore;
    private StandardMaterial3D? _obsidianCoreMat;
    private MeshInstance3D? _auraShell;
    private MeshInstance3D? _pinpointCore;

    private MeshInstance3D? _erasureDome;
    private MeshInstance3D? _voidGroundMark;
    private MeshInstance3D? _blackShockRing;
    private StandardMaterial3D? _blackShockMat;
    private MeshInstance3D? _magentaShockRing;

    private CpuParticles3D? _erasureSandStream;
    private CpuParticles3D? _erasureGoldStream;
    private OmniLight3D? _hakaiLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;
        _scale = Mathf.Max(0.45f, Context.Scale);
        _orbCenter = Context.TargetPos + Vector3.Up * (1.1f * _scale);

        SetupGodOfDestructionOrb();
        SetupErasureWave();
        SetupDisintegrationDustAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.40f, -2.8f);

        // 100+ luminous violet-gold disintegration sand/stardust particles lifting matter into nothingness
        CpuParticles3D violetSandBurst = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 1.15f,
            speedMin: 1.2f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: HakaiMagentaPalette.Core,
            endColor: VioletStardustColor,
            gravity: new Vector3(0.0f, 1.55f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: true);
        violetSandBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(violetSandBurst);

        CpuParticles3D goldStardustBurst = VfxPrimitives.CreateParticleBurst(
            count: 56,
            lifetime: 1.28f,
            speedMin: 0.9f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: GoldStardustColor,
            endColor: VioletStardustColor,
            gravity: new Vector3(0.0f, 1.85f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        goldStardustBurst.Position = _orbCenter;
        AddChild(goldStardustBurst);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileDust = VfxPrimitives.CreateParticleBurst(
                count: 18,
                lifetime: 1.05f,
                speedMin: 0.6f * _scale,
                speedMax: 2.4f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.24f * _scale,
                startColor: GoldStardustColor,
                endColor: VioletStardustColor,
                gravity: new Vector3(0.0f, 1.6f, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            tileDust.Position = points[i] + Vector3.Up * (0.4f * _scale);
            AddChild(tileDust);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateDestructionOrb(t);
        UpdateGodKiArcs(t);
        UpdateErasureWave(t);
        UpdateDisintegrationDustAndLight(t);
    }

    private void SetupGodOfDestructionOrb()
    {
        // Pitch-black obsidian destruction singularity core (mix-blended with render priority)
        _obsidianCoreMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.01f, 0.005f, 0.02f, 1.0f),
            HakaiMagentaPalette.Primary,
            alpha: 0.98f);
        _obsidianCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.56f * _scale,
                Height = 1.12f * _scale,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _obsidianCoreMat,
            Position = _orbCenter,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_obsidianCore);

        // Seething royal-violet & bright magenta HDR aura shell (hollow_center keeps dark singularity core crisp)
        _auraShell = VfxPrimitives.CreateEnergySphere(
            0.76f * _scale,
            HakaiAuraPalette,
            emission: 3.4f,
            displaceAmp: 0.10f * _scale);
        _auraShell.Position = _orbCenter;
        VfxPrimitives.SetShaderParam(_auraShell, "fresnel_power", 1.7f);
        VfxPrimitives.SetShaderParam(_auraShell, "scroll_speed", new Vector2(0.75f, -2.4f));
        VfxPrimitives.SetShaderParam(_auraShell, "hollow_center", 0.88f);
        AddChild(_auraShell);

        // Blinding magenta-white pinpoint flash during contraction
        _pinpointCore = VfxPrimitives.CreateEnergySphere(
            0.28f * _scale,
            HakaiMagentaPalette,
            emission: 6.4f,
            displaceAmp: 0.02f * _scale);
        _pinpointCore.Position = _orbCenter;
        _pinpointCore.Visible = false;
        AddChild(_pinpointCore);

        // Crackling violet God-ki arcs ringing the orb
        _godKiArcs.Clear();
        for (int i = 0; i < GodKiArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(HakaiMagentaPalette, emission: 4.2f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(arc, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(arc, "fade_ends", 0.05f);
            AddChild(arc);
            _godKiArcs.Add(arc);
        }
    }

    private void SetupErasureWave()
    {
        // Eerie hexagonal/crystalline erasure wave dome
        _erasureDome = VfxPrimitives.CreateShieldDome(
            radius: 1.0f * _scale,
            palette: HakaiMagentaPalette,
            hexScale: 9.0f,
            emission: 2.9f);
        _erasureDome.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _erasureDome.Visible = false;
        AddChild(_erasureDome);

        // Void vortex ground mark (patternType = 5)
        _voidGroundMark = VfxPrimitives.CreateGroundMark(
            2.65f * _scale,
            HakaiAuraPalette,
            patternType: 5,
            emission: 2.5f);
        _voidGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _voidGroundMark.Visible = false;
        AddChild(_voidGroundMark);

        // Twin sharp magenta-black shock rings (one mix-blended pitch-black ring, one bright magenta additive ring)
        _blackShockRing = VfxPrimitives.CreateShockRing(0.38f * _scale, 0.88f * _scale, HakaiVoidDarkPalette, emission: 0.4f);
        _blackShockMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.03f, 0.01f, 0.05f, 1.0f),
            emissionEnergy: 0.25f,
            additive: false,
            unshaded: true);
        _blackShockMat.VertexColorUseAsAlbedo = true;
        _blackShockMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _blackShockRing.MaterialOverride = _blackShockMat;
        _blackShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.085f, 0.0f);
        _blackShockRing.Visible = false;
        AddChild(_blackShockRing);

        _magentaShockRing = VfxPrimitives.CreateShockRing(0.46f * _scale, 0.90f * _scale, HakaiMagentaPalette, emission: 4.4f);
        _magentaShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _magentaShockRing.Visible = false;
        AddChild(_magentaShockRing);

        // 3 upward-spiraling violet-gold disintegration ribbons
        _erasureRibbons.Clear();
        for (int i = 0; i < DisintegrationRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(HakaiRibbonPalette, emission: 2.8f, jitterAmp: 0.045f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.8f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.12f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _erasureRibbons.Add(ribbon);
        }
    }

    private void SetupDisintegrationDustAndLight()
    {
        // Continuous upward-drifting violet disintegration sand (doubled scale: 0.10..0.24)
        _erasureSandStream = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.95f,
            speedMin: 0.45f * _scale,
            speedMax: 1.55f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: VioletStardustColor,
            endColor: HakaiAuraPalette.Primary,
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            direction: Vector3.Up,
            spread: 32.0f,
            starSprite: false,
            additive: true);
        _erasureSandStream.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _erasureSandStream.EmissionRingRadius = 1.45f * _scale;
        _erasureSandStream.EmissionRingInnerRadius = 0.08f * _scale;
        _erasureSandStream.EmissionRingHeight = 1.15f * _scale;
        _erasureSandStream.Position = Context.TargetPos + Vector3.Up * (0.75f * _scale);
        _erasureSandStream.Emitting = false;
        AddChild(_erasureSandStream);

        // Continuous upward-drifting gold-violet stardust motes (doubled scale: 0.10..0.24)
        _erasureGoldStream = VfxPrimitives.CreateContinuousParticles(
            count: 40,
            lifetime: 1.05f,
            speedMin: 0.35f * _scale,
            speedMax: 1.35f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: GoldStardustColor,
            endColor: HakaiMagentaPalette.Primary,
            gravity: new Vector3(0.0f, 1.55f, 0.0f),
            direction: Vector3.Up,
            spread: 28.0f,
            starSprite: true,
            additive: true);
        _erasureGoldStream.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _erasureGoldStream.EmissionRingRadius = 1.30f * _scale;
        _erasureGoldStream.EmissionRingInnerRadius = 0.08f * _scale;
        _erasureGoldStream.EmissionRingHeight = 1.25f * _scale;
        _erasureGoldStream.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        _erasureGoldStream.Emitting = false;
        AddChild(_erasureGoldStream);

        _hakaiLight = VfxPrimitives.CreateDynamicLight(HakaiAuraPalette.LightColor, energy: 0.0f, range: 9.5f * _scale);
        _hakaiLight.Position = _orbCenter;
        AddChild(_hakaiLight);
    }

    private void UpdateDestructionOrb(float t)
    {
        if (t >= ImpactTime + 0.32f)
        {
            if (_obsidianCore is not null) _obsidianCore.Visible = false;
            if (_auraShell is not null) _auraShell.Visible = false;
            if (_pinpointCore is not null) _pinpointCore.Visible = false;
            return;
        }

        float hover = Mathf.Sin(t * 4.2f) * 0.05f * _scale;
        Vector3 pos = _orbCenter + Vector3.Up * hover;

        float appearU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.24f));
        float contractU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - ContractStart) / (ImpactTime - ContractStart)));
        float postU = VfxKit.Clamp01((t - ImpactTime) / 0.32f);
        float postFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.22f, ImpactTime + 0.32f, t);

        float orbScale = Mathf.Lerp(0.18f, 1.0f, appearU)
            * Mathf.Lerp(1.0f, 0.56f, contractU)
            * Mathf.Lerp(1.0f, 0.65f, postU);
        float coreAlpha = VfxKit.Clamp01(VfxKit.SmoothStep(0.0f, 0.12f, t) * postFade);

        if (_obsidianCore is not null && _obsidianCoreMat is not null)
        {
            _obsidianCore.Visible = coreAlpha > 0.01f;
            _obsidianCore.Position = pos;
            _obsidianCore.Scale = Vector3.One * Mathf.Max(0.04f, orbScale);
            _obsidianCoreMat.AlbedoColor = new Color(0.01f, 0.005f, 0.02f, 0.98f * coreAlpha);
            _obsidianCoreMat.EmissionEnergyMultiplier = 0.4f * coreAlpha;
        }

        if (_auraShell is not null)
        {
            _auraShell.Visible = coreAlpha > 0.01f;
            _auraShell.Position = pos;
            float pulse = 0.96f + 0.08f * Mathf.Sin(t * 19.0f);
            _auraShell.Scale = Vector3.One * Mathf.Max(0.05f, orbScale * pulse);
            _auraShell.Rotation = new Vector3(t * 1.1f, t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_auraShell, "alpha_scale", coreAlpha * 0.92f);
            VfxPrimitives.SetShaderParam(_auraShell, "emission_strength", Mathf.Lerp(3.2f, 4.6f, contractU));
            VfxPrimitives.SetShaderParam(_auraShell, "dissolve", VfxKit.SmoothStep(0.35f, 1.0f, postU) * 0.75f);
        }

        // Shrunk pinpoint magenta-white singularity glint (0.35f max scale) so the pitch-black core remains dominant
        if (_pinpointCore is not null)
        {
            float pinAlpha = VfxKit.Span(t, ImpactTime - 0.18f, ImpactTime + 0.14f, soft: 0.06f);
            _pinpointCore.Visible = pinAlpha > 0.01f;
            _pinpointCore.Position = pos;
            float pinScale = t < ImpactTime
                ? Mathf.Lerp(0.10f, 0.35f, VfxKit.Clamp01((t - (ImpactTime - 0.18f)) / 0.18f))
                : Mathf.Lerp(0.35f, 0.05f, VfxKit.Clamp01((t - ImpactTime) / 0.14f));
            _pinpointCore.Scale = Vector3.One * pinScale;
            VfxPrimitives.SetShaderParam(_pinpointCore, "alpha_scale", pinAlpha);
        }
    }

    private void UpdateGodKiArcs(float t)
    {
        if (t >= ImpactTime)
        {
            for (int i = 0; i < _godKiArcs.Count; i++)
            {
                _godKiArcs[i].Visible = false;
            }
            return;
        }

        float contractU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - ContractStart) / (ImpactTime - ContractStart)));
        float arcRadius = Mathf.Lerp(0.92f, 0.22f, contractU) * _scale;
        float arcFade = VfxKit.SmoothStep(0.05f, 0.20f, t) * (1.0f - VfxKit.SmoothStep(ImpactTime - 0.06f, ImpactTime, t));
        int frame = Mathf.FloorToInt(t * 24.0f);

        for (int i = 0; i < _godKiArcs.Count; i++)
        {
            MeshInstance3D arc = _godKiArcs[i];
            if (arcFade <= 0.01f)
            {
                arc.Visible = false;
                continue;
            }

            arc.Visible = true;
            float a = (i / (float)GodKiArcCount) * Mathf.Tau + t * 2.6f;
            Vector3 pA = _orbCenter + new Vector3(Mathf.Cos(a) * arcRadius, Mathf.Sin(a * 1.5f) * arcRadius * 0.7f, Mathf.Sin(a) * arcRadius);
            Vector3 pB = _orbCenter + new Vector3(Mathf.Cos(a + 1.55f) * arcRadius, -Mathf.Sin(a * 1.2f) * arcRadius * 0.7f, Mathf.Sin(a + 1.55f) * arcRadius);

            FillGodKiArc(_arcBuffer, _orbCenter, pA, pB, arcRadius, frame, 900 + i * 41);
            float w = Mathf.Lerp(0.09f, 0.04f, contractU) * _scale;
            VfxPrimitives.UpdateRibbon(arc, _arcBuffer, w * 0.6f, w * 0.6f);
            VfxPrimitives.SetShaderParam(arc, "alpha_scale", arcFade);
        }
    }

    private void UpdateErasureWave(float t)
    {
        // Void vortex ground mark builds subtly during charge, flares on Hakai impact, then fades
        if (_voidGroundMark is not null)
        {
            float preProg = VfxKit.Clamp01((t - 0.18f) / 0.65f) * 0.38f;
            float postProg = t >= ImpactTime ? VfxKit.Clamp01((t - ImpactTime) / 0.28f) : 0.0f;
            float prog = Mathf.Clamp(Mathf.Max(preProg, postProg), 0.0f, 1.0f);
            float fade = 1.0f - VfxKit.SmoothStep(ErasureWaveEnd, Duration - 0.05f, t);

            _voidGroundMark.Visible = t >= 0.18f && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_voidGroundMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_voidGroundMark, "fade", fade);
            VfxPrimitives.SetShaderParam(_voidGroundMark, "emission_strength", t >= ImpactTime ? 2.6f : 1.5f);
        }

        if (t < ImpactTime)
        {
            if (_erasureDome is not null) _erasureDome.Visible = false;
            if (_blackShockRing is not null) _blackShockRing.Visible = false;
            if (_magentaShockRing is not null) _magentaShockRing.Visible = false;
            for (int i = 0; i < _erasureRibbons.Count; i++)
            {
                _erasureRibbons[i].Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;

        if (_erasureDome is not null)
        {
            float u = VfxKit.Clamp01(age / 0.72f);
            float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.90f;
            _erasureDome.Visible = u < 0.98f;
            float s = Mathf.Lerp(0.35f, 3.25f, VfxKit.EaseOutCubic(u));
            _erasureDome.Scale = Vector3.One * s;
            _erasureDome.Rotation = new Vector3(0.0f, age * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_erasureDome, "alpha_scale", alpha);
            // Start dissolve immediately at 0.42 -> 0.95 so the hex dome looks shattered/eroding
            VfxPrimitives.SetShaderParam(_erasureDome, "dissolve", Mathf.Lerp(0.42f, 0.95f, u));
        }

        // 3 upward-spiraling violet-gold disintegration ribbons
        float ribU = VfxKit.Clamp01(age / (Duration - ImpactTime - 0.25f));
        float ribAlpha = VfxKit.Span(t, ImpactTime, Duration - 0.20f, soft: 0.14f);
        for (int i = 0; i < _erasureRibbons.Count; i++)
        {
            MeshInstance3D ribbon = _erasureRibbons[i];
            if (ribAlpha <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float baseAngle = (i / (float)DisintegrationRibbonCount) * Mathf.Tau + age * 2.8f;
            for (int s = 0; s < DisintegrationRibbonSamples; s++)
            {
                float frac = s / (float)(DisintegrationRibbonSamples - 1);
                float yFrac = Mathf.Lerp(Mathf.Max(0.0f, ribU - 0.55f), Mathf.Min(1.0f, ribU * 1.35f), frac);
                float theta = baseAngle + yFrac * Mathf.Tau * 1.85f;
                float r = Mathf.Lerp(0.85f, 1.65f, yFrac) * _scale * (1.0f + 0.12f * Mathf.Sin(t * 7.0f + i));
                float y = Mathf.Lerp(0.15f, 3.85f, yFrac) * _scale;
                _erasureRibbonBuffer[s] = Context.TargetPos + new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
            }

            float w = (0.14f - 0.04f * ribU) * _scale * ribAlpha;
            VfxPrimitives.UpdateRibbon(ribbon, _erasureRibbonBuffer, w * 0.45f, w);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", ribAlpha);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 2.8f * ribAlpha);
        }

        if (_blackShockRing is not null && _blackShockMat is not null)
        {
            float u = VfxKit.Clamp01(age / 0.65f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.45f, 3.45f, VfxKit.EaseOutCubic(u));
            _blackShockRing.Visible = u < 0.98f;
            _blackShockRing.Scale = new Vector3(s, 1.0f, s);
            _blackShockMat.AlbedoColor = new Color(1.0f, 1.0f, 1.0f, alpha * 0.96f);
            _blackShockMat.EmissionEnergyMultiplier = 0.25f * alpha;
        }

        if (_magentaShockRing is not null)
        {
            float u = VfxKit.Clamp01(age / 0.62f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.48f, 3.75f, VfxKit.EaseOutCubic(u));
            _magentaShockRing.Visible = u < 0.98f;
            _magentaShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_magentaShockRing, HakaiMagentaPalette.Core, alpha, 4.4f);
        }
    }

    private void UpdateDisintegrationDustAndLight(float t)
    {
        bool emitDust = t >= ImpactTime - 0.15f && t < ErasureWaveEnd;
        if (_erasureSandStream is not null)
        {
            _erasureSandStream.Emitting = emitDust;
        }

        if (_erasureGoldStream is not null)
        {
            _erasureGoldStream.Emitting = emitDust;
        }

        if (_hakaiLight is not null)
        {
            float preGlow = t < ImpactTime
                ? Mathf.Lerp(1.6f, 3.8f, VfxKit.Clamp01(t / ImpactTime))
                : 0.0f;
            float impactSpike = t >= ImpactTime
                ? VfxKit.Bell(t - ImpactTime, 0.03f, 0.36f) * 7.2f
                : 0.0f;
            float tailFade = 1.0f - VfxKit.SmoothStep(ErasureWaveEnd, Duration - 0.08f, t);
            _hakaiLight.LightEnergy = (preGlow + impactSpike) * tailFade;
        }
    }

    private static void FillGodKiArc(
        Span<Vector3> buffer,
        Vector3 center,
        Vector3 start,
        Vector3 end,
        float radius,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        for (int i = 0; i < count; i++)
        {
            float u = i / (float)(count - 1);
            Vector3 radialDir = start.Lerp(end, u) - center;
            radialDir = radialDir.LengthSquared() > 1e-6f ? radialDir.Normalized() : Vector3.Up;

            float env = Mathf.Sin(Mathf.Pi * u);
            float jitter = (VfxKit.Hash(frame, i, seed) * 2.0f - 1.0f) * radius * 0.25f * env;
            float lateral = (VfxKit.Hash(frame, i, seed + 307) * 2.0f - 1.0f) * radius * 0.16f * env;
            Vector3 perp = VfxKit.HorizontalPerpendicular(radialDir);
            buffer[i] = center + radialDir * (radius + jitter) + perp * lateral;
        }
    }

    private static void ApplyRingAlpha(MeshInstance3D? ring, Color tint, float alpha, float baseEmission)
    {
        if (ring?.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
