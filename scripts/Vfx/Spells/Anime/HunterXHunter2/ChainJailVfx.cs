using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Kurapika's Chain Jail &amp; Judgment Chain VFX:
/// intense crimson-scarlet eye flash &amp; golden Nen aura bloom around the caster as metallic-gold chains
/// whip outward, coiling into 5 helical golden chain-link cage ribbons around the target, topped by a
/// glowing golden Judgment Chain dagger plunging straight into the center at impact with golden rune
/// rings and crimson-gold sparks before cinching tight with a metallic glint.
/// </summary>
[VfxSpell("chain_jail")]
public partial class ChainJailVfx : VfxBaseEffect
{
    private const int HelixCount = 5;
    private const int LinksPerHelix = 7;
    private const int HelixSamples = 20;
    private const int WhipSamples = 12;
    private const int DaggerChainSamples = 8;

    private static readonly VfxPalette ScarletEyePalette = new(
        Core: new Color(1.00f, 0.90f, 0.88f, 1.0f),
        Primary: new Color(0.98f, 0.14f, 0.22f, 1.0f),
        Secondary: new Color(0.68f, 0.04f, 0.12f, 1.0f),
        DarkAccent: new Color(0.20f, 0.02f, 0.05f, 1.0f),
        LightColor: new Color(1.00f, 0.28f, 0.26f, 1.0f));

    private static readonly VfxPalette GoldenChainPalette = new(
        Core: new Color(1.00f, 0.98f, 0.82f, 1.0f),
        Primary: new Color(1.00f, 0.80f, 0.20f, 1.0f),
        Secondary: new Color(0.88f, 0.56f, 0.10f, 1.0f),
        DarkAccent: new Color(0.26f, 0.16f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.42f, 1.0f));

    private sealed class ChainLinkSlot
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
    }

    private readonly MeshInstance3D[] _whipRibbons = new MeshInstance3D[HelixCount];
    private readonly MeshInstance3D[] _helixRibbons = new MeshInstance3D[HelixCount];
    private readonly ChainLinkSlot[,] _helixLinks = new ChainLinkSlot[HelixCount, LinksPerHelix];
    private readonly Vector3[] _whipPoints = new Vector3[WhipSamples];
    private readonly Vector3[] _helixPoints = new Vector3[HelixSamples];
    private readonly Vector3[] _daggerChainPoints = new Vector3[DaggerChainSamples];

    private MeshInstance3D? _eyeFlashCore;
    private MeshInstance3D? _eyeRuneSeal;
    private MeshInstance3D? _eyeShockRing;
    private MeshInstance3D? _casterNenAura;
    private MeshInstance3D? _casterGroundSeal;

    private MeshInstance3D? _targetGroundMark;
    private MeshInstance3D? _cageBaseRune;
    private MeshInstance3D? _cageMidRune;
    private MeshInstance3D? _impactShockRing;
    private MeshInstance3D? _lockShockRing;

    private MeshInstance3D? _judgmentDagger;
    private StandardMaterial3D? _daggerMat;
    private MeshInstance3D? _daggerTipGlint;
    private MeshInstance3D? _daggerChainRibbon;

    private OmniLight3D? _casterLight;
    private OmniLight3D? _targetLight;

    private Vector3 _casterCenter;
    private Vector3 _targetCenter;
    private Vector3 _forwardDir;
    private Vector3 _sideDir;
    private float _scale;
    private bool _eyeBurstSpawned;
    private bool _cinchGlintSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.88f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterCenter = Context.CasterPos + Vector3.Up * (0.95f * _scale);
        _targetCenter = Context.TargetPos + Vector3.Up * (1.00f * _scale);

        Vector3 flat = Context.TargetPos - Context.CasterPos;
        flat.Y = 0.0f;
        _forwardDir = flat.LengthSquared() > 1e-4f ? flat.Normalized() : Vector3.Forward;
        _sideDir = VfxKit.HorizontalPerpendicular(_forwardDir);

        _eyeBurstSpawned = false;
        _cinchGlintSpawned = false;

        SetupPhase1CasterAwakening();
        SetupChainsAndLinks();
        SetupCageRunesAndDagger();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.28f, -2.2f);

        // Crisp crimson-gold sparks on Judgment Chain lock-in
        CpuParticles3D crimsonSparks = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.60f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: ScarletEyePalette.Core,
            endColor: ScarletEyePalette.Primary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        crimsonSparks.Position = _targetCenter;
        AddChild(crimsonSparks);

        CpuParticles3D goldSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.56f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: GoldenChainPalette.Core,
            endColor: GoldenChainPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        goldSparks.Position = _targetCenter;
        AddChild(goldSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_eyeBurstSpawned && t >= 0.05f)
        {
            _eyeBurstSpawned = true;
            SpawnScarletEyeBurst();
        }

        if (dt > 0.0f && !_cinchGlintSpawned && t >= 1.72f)
        {
            _cinchGlintSpawned = true;
            SpawnCinchGlintBurst();
        }

        UpdatePhase1CasterVisuals(t);
        UpdateWhipChains(t);
        UpdateHelicalCage(t);
        UpdateJudgmentDagger(t);
        UpdateCageRunesAndRings(t);
        UpdateLights(t);
    }

    private void SetupPhase1CasterAwakening()
    {
        _casterGroundSeal = VfxPrimitives.CreateRuneSeal(1.15f * _scale, GoldenChainPalette, starPoints: 6, spinSpeed: 1.1f, emission: 2.8f);
        _casterGroundSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterGroundSeal, "ring_count", 2.0f);
        AddChild(_casterGroundSeal);

        _casterNenAura = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.62f * _scale,
            bottomRadius: 0.85f * _scale,
            height: 2.15f * _scale,
            palette: GoldenChainPalette,
            emission: 2.4f,
            scroll: new Vector2(0.15f, -2.1f));
        _casterNenAura.Position = Context.CasterPos + Vector3.Up * (1.08f * _scale);
        VfxPrimitives.SetShaderParam(_casterNenAura, "fresnel_power", 1.5f);
        AddChild(_casterNenAura);

        // Intense Kurta scarlet-eye flash centered at caster's head height
        Vector3 eyePos = Context.CasterPos + Vector3.Up * (1.35f * _scale);
        _eyeFlashCore = VfxPrimitives.CreateEnergySphere(0.32f * _scale, ScarletEyePalette, emission: 4.5f, displaceAmp: 0.03f);
        _eyeFlashCore.Position = eyePos;
        AddChild(_eyeFlashCore);

        _eyeRuneSeal = VfxPrimitives.CreateRuneSeal(0.72f * _scale, ScarletEyePalette, starPoints: 4, spinSpeed: 2.4f, emission: 3.4f);
        _eyeRuneSeal.Position = eyePos;
        _eyeRuneSeal.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        VfxPrimitives.SetShaderParam(_eyeRuneSeal, "ring_count", 2.0f);
        AddChild(_eyeRuneSeal);

        _eyeShockRing = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.56f * _scale, ScarletEyePalette, emission: 3.8f);
        _eyeShockRing.Position = eyePos;
        _eyeShockRing.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        AddChild(_eyeShockRing);
    }

    private void SetupChainsAndLinks()
    {
        SphereMesh linkMesh = new()
        {
            Radius = 0.072f * _scale,
            Height = 0.144f * _scale,
            RadialSegments = 12,
            Rings = 8
        };

        for (int i = 0; i < HelixCount; i++)
        {
            MeshInstance3D whip = VfxPrimitives.CreateDynamicRibbon(GoldenChainPalette, emission: 3.6f, jitterAmp: 0.045f);
            VfxPrimitives.SetShaderParam(whip, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(whip, "scroll_speed", 6.2f);
            whip.Visible = false;
            AddChild(whip);
            _whipRibbons[i] = whip;

            MeshInstance3D helix = VfxPrimitives.CreateDynamicRibbon(GoldenChainPalette, emission: 3.4f, jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(helix, "core_width", 0.32f);
            VfxPrimitives.SetShaderParam(helix, "scroll_speed", 4.8f);
            helix.Visible = false;
            AddChild(helix);
            _helixRibbons[i] = helix;

            for (int k = 0; k < LinksPerHelix; k++)
            {
                StandardMaterial3D linkMat = new()
                {
                    AlbedoColor = k % 2 == 0 ? GoldenChainPalette.Primary : GoldenChainPalette.Core,
                    Metallic = 0.92f,
                    Roughness = 0.16f,
                    EmissionEnabled = true,
                    Emission = k % 2 == 0 ? GoldenChainPalette.Primary : GoldenChainPalette.Core,
                    EmissionEnergyMultiplier = 2.4f,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled
                };

                MeshInstance3D link = new()
                {
                    Mesh = linkMesh,
                    MaterialOverride = linkMat,
                    Visible = false,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(link);
                _helixLinks[i, k] = new ChainLinkSlot { Mesh = link, Material = linkMat };
            }
        }
    }

    private void SetupCageRunesAndDagger()
    {
        _targetGroundMark = VfxPrimitives.CreateGroundMark(1.45f * _scale, GoldenChainPalette, patternType: 0, emission: 2.0f);
        _targetGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _targetGroundMark.Visible = false;
        AddChild(_targetGroundMark);

        _cageBaseRune = VfxPrimitives.CreateRuneSeal(1.18f * _scale, GoldenChainPalette, starPoints: 5, spinSpeed: 1.3f, emission: 3.0f);
        _cageBaseRune.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_cageBaseRune, "ring_count", 3.0f);
        _cageBaseRune.Visible = false;
        AddChild(_cageBaseRune);

        _cageMidRune = VfxPrimitives.CreateRuneSeal(0.95f * _scale, GoldenChainPalette, starPoints: 5, spinSpeed: -1.8f, emission: 2.9f);
        _cageMidRune.Position = Context.TargetPos + Vector3.Up * (1.10f * _scale);
        VfxPrimitives.SetShaderParam(_cageMidRune, "ring_count", 2.0f);
        _cageMidRune.Visible = false;
        AddChild(_cageMidRune);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.72f * _scale, GoldenChainPalette, emission: 3.6f);
        _impactShockRing.Position = _targetCenter;
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _lockShockRing = VfxPrimitives.CreateShockRing(0.36f * _scale, 0.78f * _scale, ScarletEyePalette, emission: 3.4f);
        _lockShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _lockShockRing.Visible = false;
        AddChild(_lockShockRing);

        // Judgment Chain golden dagger pointing straight downward (+Y mesh inverted via PI pitch)
        _daggerMat = new StandardMaterial3D
        {
            AlbedoColor = GoldenChainPalette.Core,
            Metallic = 0.88f,
            Roughness = 0.14f,
            EmissionEnabled = true,
            Emission = GoldenChainPalette.Primary,
            EmissionEnergyMultiplier = 2.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _judgmentDagger = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(0.95f, 0.14f),
            MaterialOverride = _daggerMat,
            Scale = Vector3.One * _scale,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_judgmentDagger);

        // Crisp crimson heart-stake glint mounted at the Judgment Chain dagger's tip (+Y = 0.95)
        _daggerTipGlint = VfxPrimitives.CreateEnergySphere(0.085f, ScarletEyePalette, emission: 4.8f, displaceAmp: 0.008f);
        _daggerTipGlint.Position = new Vector3(0.0f, 0.95f, 0.0f);
        _judgmentDagger.AddChild(_daggerTipGlint);

        _daggerChainRibbon = VfxPrimitives.CreateDynamicRibbon(GoldenChainPalette, emission: 3.4f, jitterAmp: 0.02f);
        VfxPrimitives.SetShaderParam(_daggerChainRibbon, "core_width", 0.34f);
        _daggerChainRibbon.Visible = false;
        AddChild(_daggerChainRibbon);
    }

    private void SetupLights()
    {
        _casterLight = VfxPrimitives.CreateDynamicLight(ScarletEyePalette.LightColor, energy: 0.0f, range: 6.0f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.25f * _scale);
        AddChild(_casterLight);

        _targetLight = VfxPrimitives.CreateDynamicLight(GoldenChainPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _targetLight.Position = _targetCenter;
        AddChild(_targetLight);
    }

    private void UpdatePhase1CasterVisuals(float t)
    {
        float auraAlpha = VfxKit.Span(t, 0.0f, 0.72f, soft: 0.16f);

        if (_casterGroundSeal is not null)
        {
            float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
            _casterGroundSeal.Visible = auraAlpha > 0.01f;
            _casterGroundSeal.Scale = Vector3.One * enter;
            _casterGroundSeal.Rotation = new Vector3(0.0f, t * 1.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterGroundSeal, "progress", enter * auraAlpha);
            VfxPrimitives.SetShaderParam(_casterGroundSeal, "emission_strength", 2.8f * auraAlpha);
        }

        if (_casterNenAura is not null)
        {
            float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.28f));
            _casterNenAura.Visible = auraAlpha > 0.01f;
            _casterNenAura.Scale = new Vector3(0.8f + 0.35f * rise, rise, 0.8f + 0.35f * rise);
            VfxPrimitives.SetShaderParam(_casterNenAura, "alpha_scale", auraAlpha * 0.75f);
            VfxPrimitives.SetShaderParam(_casterNenAura, "dissolve", VfxKit.SmoothStep(0.45f, 0.72f, t) * 0.85f);
        }

        // Intense scarlet eye flash peaking at 0.16s, sustaining a subtle Kurta scarlet aura through t = 1.2s
        float eyeBell = VfxKit.Bell(t - 0.02f, 0.08f, 0.16f);
        float eyeFade = 1.0f - VfxKit.SmoothStep(0.36f, 0.55f, t);
        float flashAlpha = VfxKit.Clamp01(eyeBell * 1.35f * eyeFade);
        float eyeSustain = VfxKit.Span(t, 0.12f, 1.20f, soft: 0.18f);
        float eyeAlpha = Mathf.Max(flashAlpha, eyeSustain * 0.36f);

        if (_eyeFlashCore is not null)
        {
            _eyeFlashCore.Visible = eyeAlpha > 0.01f;
            float sustainPulse = 0.56f + 0.07f * Mathf.Sin(t * 10.0f);
            float coreScale = Mathf.Lerp(sustainPulse, 0.45f + 0.95f * eyeBell, flashAlpha);
            _eyeFlashCore.Scale = Vector3.One * coreScale;
            VfxPrimitives.SetShaderParam(_eyeFlashCore, "alpha_scale", eyeAlpha);
            VfxPrimitives.SetShaderParam(_eyeFlashCore, "emission_strength", Mathf.Lerp(1.8f, 4.6f, flashAlpha) * (eyeAlpha > 0.01f ? 1.0f : 0.0f));
        }

        if (_eyeRuneSeal is not null)
        {
            float sealAlpha = Mathf.Max(flashAlpha, eyeSustain * 0.42f);
            float sealScale = Mathf.Lerp(0.25f, 1.35f, VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.26f)))
                * Mathf.Lerp(0.74f, 1.0f, flashAlpha);
            _eyeRuneSeal.Visible = sealAlpha > 0.01f;
            _eyeRuneSeal.Scale = Vector3.One * sealScale;
            VfxPrimitives.SetShaderParam(_eyeRuneSeal, "progress", sealAlpha);
            VfxPrimitives.SetShaderParam(_eyeRuneSeal, "emission_strength", Mathf.Lerp(1.6f, 3.4f, flashAlpha) * sealAlpha);
        }

        if (_eyeShockRing is not null)
        {
            float ringU = VfxKit.Clamp01(t / 0.45f);
            float ringAlpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * eyeFade;
            float ringScale = Mathf.Lerp(0.3f, 2.5f, VfxKit.EaseOutCubic(ringU));
            _eyeShockRing.Visible = ringAlpha > 0.01f;
            _eyeShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyShockRingAlpha(_eyeShockRing, ScarletEyePalette.Primary, ringAlpha, 3.8f);
        }
    }

    private void UpdateWhipChains(float t)
    {
        float whipStart = 0.14f;
        float whipEnd = 0.58f;
        bool active = t >= whipStart && t <= whipEnd + 0.16f;

        float shootU = VfxKit.Clamp01((t - whipStart) / (0.50f - whipStart));
        float easedShoot = VfxKit.EaseOutCubic(shootU);
        float whipFade = 1.0f - VfxKit.SmoothStep(0.46f, 0.64f, t);

        for (int i = 0; i < HelixCount; i++)
        {
            MeshInstance3D whip = _whipRibbons[i];
            if (!active || whipFade <= 0.01f || shootU <= 0.01f)
            {
                whip.Visible = false;
                continue;
            }

            float baseAngle = (i / (float)HelixCount) * Mathf.Tau;
            Vector3 anchorTarget = Context.TargetPos + new Vector3(
                Mathf.Cos(baseAngle) * 0.98f * _scale,
                0.15f * _scale,
                Mathf.Sin(baseAngle) * 0.98f * _scale);

            float sideSign = (i % 2 == 0) ? 1.0f : -1.0f;
            float arcSpread = (0.45f + 0.25f * (i % 3)) * _scale * sideSign;
            Vector3 p0 = _casterCenter + _sideDir * (sideSign * 0.22f * _scale);
            Vector3 p1 = p0.Lerp(anchorTarget, 0.35f) + _sideDir * arcSpread + Vector3.Up * (0.65f * _scale);
            Vector3 p2 = p0.Lerp(anchorTarget, 0.75f) - _sideDir * (arcSpread * 0.4f) + Vector3.Up * (0.35f * _scale);

            float tailU = Mathf.Max(0.0f, easedShoot - 0.55f) * (1.0f - whipFade * 0.4f);
            whip.Visible = true;

            for (int s = 0; s < WhipSamples; s++)
            {
                float frac = s / (float)(WhipSamples - 1);
                float u = Mathf.Lerp(tailU, easedShoot, frac);
                float wave = Mathf.Sin(frac * Mathf.Pi * 2.0f - t * 22.0f + i) * 0.09f * _scale * Mathf.Sin(frac * Mathf.Pi);
                _whipPoints[s] = VfxKit.BezierCubic(p0, p1, p2, anchorTarget, u) + _sideDir * wave;
            }

            float w = 0.14f * _scale * whipFade;
            VfxPrimitives.UpdateRibbon(whip, _whipPoints, w * 0.6f, w);
            VfxPrimitives.SetShaderParam(whip, "alpha_scale", whipFade);
        }
    }

    private void UpdateHelicalCage(float t)
    {
        const float coilStart = 0.46f;
        if (t < coilStart)
        {
            for (int i = 0; i < HelixCount; i++)
            {
                _helixRibbons[i].Visible = false;
                for (int k = 0; k < LinksPerHelix; k++)
                {
                    _helixLinks[i, k].Mesh.Visible = false;
                }
            }
            return;
        }

        // Coil upward cleanly through 0.46..0.90, hold lock 0.90..1.70, cinch tight & glint 1.70..2.35
        float coilProgress = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - coilStart) / 0.44f));
        float cinchU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 1.70f) / 0.34f));
        float glintBell = VfxKit.Bell(t - 1.70f, 0.07f, 0.18f);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.96f, Duration, t);

        if (fadeOut <= 0.01f)
        {
            for (int i = 0; i < HelixCount; i++)
            {
                _helixRibbons[i].Visible = false;
                for (int k = 0; k < LinksPerHelix; k++)
                {
                    _helixLinks[i, k].Mesh.Visible = false;
                }
            }
            return;
        }

        float baseRadius = Mathf.Lerp(1.04f, 0.56f, cinchU) * _scale;
        float topHeight = Mathf.Lerp(2.15f, 1.85f, cinchU) * _scale;
        float spinPhase = (t - coilStart) * 2.15f + cinchU * 1.1f;

        for (int i = 0; i < HelixCount; i++)
        {
            float startAngle = (i / (float)HelixCount) * Mathf.Tau + spinPhase;
            float maxHeightFrac = coilProgress;

            MeshInstance3D helix = _helixRibbons[i];
            helix.Visible = true;

            for (int s = 0; s < HelixSamples; s++)
            {
                float frac = (s / (float)(HelixSamples - 1)) * maxHeightFrac;
                float theta = startAngle + frac * Mathf.Tau * 1.35f;
                float r = baseRadius * (1.02f - 0.16f * frac + 0.04f * Mathf.Sin(frac * Mathf.Pi));
                float y = Mathf.Lerp(0.10f * _scale, topHeight, frac);
                _helixPoints[s] = Context.TargetPos + new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
            }

            float ribbonWidth = (0.125f + 0.035f * glintBell) * _scale * fadeOut;
            VfxPrimitives.UpdateRibbon(helix, _helixPoints, ribbonWidth, ribbonWidth * 0.85f);
            VfxPrimitives.SetShaderParam(helix, "alpha_scale", fadeOut);
            VfxPrimitives.SetShaderParam(helix, "emission_strength", (3.4f + 2.8f * glintBell) * fadeOut);

            for (int k = 0; k < LinksPerHelix; k++)
            {
                float linkFrac = (k + 0.5f) / LinksPerHelix;
                ChainLinkSlot slot = _helixLinks[i, k];
                if (linkFrac > maxHeightFrac)
                {
                    slot.Mesh.Visible = false;
                    continue;
                }

                float theta = startAngle + linkFrac * Mathf.Tau * 1.35f;
                float r = baseRadius * (1.02f - 0.16f * linkFrac + 0.04f * Mathf.Sin(linkFrac * Mathf.Pi));
                float y = Mathf.Lerp(0.10f * _scale, topHeight, linkFrac);

                float glintWave = 0.88f + 0.34f * glintBell + 0.14f * Mathf.Sin(t * 14.0f - k * 0.9f + i * 1.3f);
                slot.Mesh.Visible = true;
                slot.Mesh.Position = Context.TargetPos + new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                slot.Mesh.Scale = new Vector3(1.22f, 0.88f, 0.88f) * glintWave;
                slot.Mesh.Rotation = new Vector3(0.35f, -theta, 0.42f);

                Color linkCol = (k % 2 == 0) ? GoldenChainPalette.Primary : GoldenChainPalette.Core;
                slot.Material.AlbedoColor = new Color(linkCol.R, linkCol.G, linkCol.B, fadeOut);
                slot.Material.EmissionEnergyMultiplier = (2.4f + 3.6f * glintBell) * fadeOut;
            }
        }
    }

    private void UpdateJudgmentDagger(float t)
    {
        if (_judgmentDagger is null || _daggerMat is null || _daggerChainRibbon is null)
        {
            return;
        }

        const float appearStart = 0.54f;
        if (t < appearStart)
        {
            _judgmentDagger.Visible = false;
            _daggerChainRibbon.Visible = false;
            return;
        }

        float fadeOut = 1.0f - VfxKit.SmoothStep(1.94f, Duration, t);
        if (fadeOut <= 0.01f)
        {
            _judgmentDagger.Visible = false;
            _daggerChainRibbon.Visible = false;
            return;
        }

        float appearU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - appearStart) / 0.16f));
        float plungeU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - 0.70f) / (ImpactTime - 0.70f)));
        float cinchU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 1.70f) / 0.30f));
        float glintBell = VfxKit.Bell(t - 1.70f, 0.06f, 0.18f);

        // Hover high above cage (3.35m), plunge down at 0.88s so tip (0.95 below hilt) locks cleanly into target center
        float hiltY = Mathf.Lerp(3.35f, 1.85f, plungeU) - 0.18f * cinchU;
        float postImpactRecoil = t >= ImpactTime
            ? Mathf.Sin((t - ImpactTime) * 42.0f) * 0.04f * VfxKit.Bell(t - ImpactTime, 0.01f, 0.12f)
            : 0.0f;

        Vector3 daggerPos = Context.TargetPos + Vector3.Up * ((hiltY + postImpactRecoil) * _scale);
        float spinY = t < ImpactTime ? t * 6.5f : ImpactTime * 6.5f + cinchU * 0.8f;

        _judgmentDagger.Visible = true;
        _judgmentDagger.Position = daggerPos;
        // Invert +Y sword mesh via X rotation PI so blade tip points straight down into the cage
        _judgmentDagger.Rotation = new Vector3(Mathf.Pi, spinY, 0.0f);
        _judgmentDagger.Scale = Vector3.One * (_scale * appearU * (1.0f + 0.14f * glintBell));

        _daggerMat.AlbedoColor = new Color(GoldenChainPalette.Core.R, GoldenChainPalette.Core.G, GoldenChainPalette.Core.B, fadeOut);
        _daggerMat.EmissionEnergyMultiplier = (2.8f + 3.4f * glintBell) * fadeOut;

        if (_daggerTipGlint is not null)
        {
            float impactFlare = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.02f, 0.18f) : 0.0f;
            float tipPulse = 0.85f + 0.45f * impactFlare + 0.55f * glintBell + 0.15f * Mathf.Sin(t * 24.0f);
            _daggerTipGlint.Scale = Vector3.One * tipPulse;
            VfxPrimitives.SetShaderParam(_daggerTipGlint, "alpha_scale", fadeOut);
            VfxPrimitives.SetShaderParam(_daggerTipGlint, "emission_strength", (4.2f + 2.8f * impactFlare + 2.4f * glintBell) * fadeOut);
        }

        // Trailing golden chain rising from the dagger's hilt into the sky
        _daggerChainRibbon.Visible = true;
        Vector3 topAnchor = Context.TargetPos + Vector3.Up * (4.4f * _scale);
        for (int s = 0; s < DaggerChainSamples; s++)
        {
            float frac = s / (float)(DaggerChainSamples - 1);
            float sway = Mathf.Sin(t * 9.0f + frac * 4.5f) * 0.045f * _scale * Mathf.Sin(frac * Mathf.Pi);
            _daggerChainPoints[s] = daggerPos.Lerp(topAnchor, frac) + _sideDir * sway;
        }

        float chainW = (0.10f + 0.04f * glintBell) * _scale * fadeOut;
        VfxPrimitives.UpdateRibbon(_daggerChainRibbon, _daggerChainPoints, chainW, chainW * 0.55f);
        VfxPrimitives.SetShaderParam(_daggerChainRibbon, "alpha_scale", fadeOut);
        VfxPrimitives.SetShaderParam(_daggerChainRibbon, "emission_strength", (3.4f + 2.4f * glintBell) * fadeOut);
    }

    private void UpdateCageRunesAndRings(float t)
    {
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.94f, Duration, t);
        float cinchU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 1.70f) / 0.34f));
        float glintBell = VfxKit.Bell(t - 1.70f, 0.06f, 0.18f);

        if (_targetGroundMark is not null)
        {
            float markProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.50f) / 0.40f));
            _targetGroundMark.Visible = t >= 0.50f && fadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_targetGroundMark, "progress", markProg);
            VfxPrimitives.SetShaderParam(_targetGroundMark, "fade", fadeOut * 0.85f);
        }

        if (_cageBaseRune is not null)
        {
            float enter = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.52f) / 0.25f));
            float cinchScale = Mathf.Lerp(1.0f, 0.62f, cinchU);
            _cageBaseRune.Visible = t >= 0.52f && fadeOut > 0.01f;
            _cageBaseRune.Scale = Vector3.One * (enter * cinchScale);
            _cageBaseRune.Rotation = new Vector3(0.0f, t * 1.15f, 0.0f);
            VfxPrimitives.SetShaderParam(_cageBaseRune, "progress", enter * fadeOut);
            VfxPrimitives.SetShaderParam(_cageBaseRune, "emission_strength", (3.0f + 2.2f * glintBell) * fadeOut);
        }

        if (_cageMidRune is not null)
        {
            if (t < ImpactTime || fadeOut <= 0.01f)
            {
                _cageMidRune.Visible = false;
            }
            else
            {
                float lockEnter = VfxKit.EaseOutBack(VfxKit.Clamp01((t - ImpactTime) / 0.18f));
                float cinchScale = Mathf.Lerp(1.0f, 0.60f, cinchU);
                _cageMidRune.Visible = true;
                _cageMidRune.Scale = Vector3.One * (lockEnter * cinchScale);
                _cageMidRune.Rotation = new Vector3(0.0f, -t * 1.75f, 0.0f);
                VfxPrimitives.SetShaderParam(_cageMidRune, "progress", lockEnter * fadeOut);
                VfxPrimitives.SetShaderParam(_cageMidRune, "emission_strength", (2.9f + 2.5f * glintBell) * fadeOut);
            }
        }

        UpdateExpandingShockRing(_impactShockRing, t, ImpactTime, 0.52f, 0.45f, 2.75f, GoldenChainPalette.Core, 3.6f);
        UpdateExpandingShockRing(_lockShockRing, t, ImpactTime + 0.04f, 0.48f, 0.40f, 2.35f, ScarletEyePalette.Primary, 3.4f);
    }

    private void UpdateLights(float t)
    {
        if (_casterLight is not null)
        {
            float eyeFlash = VfxKit.Bell(t, 0.06f, 0.18f) * 3.8f;
            float eyeSustain = VfxKit.Span(t, 0.12f, 1.20f, soft: 0.18f) * 0.95f;
            _casterLight.LightEnergy = Mathf.Max(eyeFlash * (1.0f - VfxKit.SmoothStep(0.45f, 0.75f, t)), eyeSustain);
        }

        if (_targetLight is not null)
        {
            float cageGlow = VfxKit.Span(t, 0.46f, 2.15f, soft: 0.22f) * 2.2f;
            float lockSpike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.28f) * 4.2f;
            float cinchSpike = VfxKit.Bell(t - 1.70f, 0.05f, 0.20f) * 2.4f;
            float fade = 1.0f - VfxKit.SmoothStep(1.98f, Duration, t);
            _targetLight.LightEnergy = (cageGlow + lockSpike + cinchSpike) * fade;
        }
    }

    private void SpawnScarletEyeBurst()
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.44f,
            speedMin: 1.5f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: ScarletEyePalette.Core,
            endColor: ScarletEyePalette.Primary,
            gravity: Vector3.Zero,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.CasterPos + Vector3.Up * (1.35f * _scale);
        AddChild(burst);
    }

    private void SpawnCinchGlintBurst()
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.42f,
            speedMin: 1.2f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: GoldenChainPalette.Core,
            endColor: GoldenChainPalette.Primary,
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        burst.Position = _targetCenter;
        AddChild(burst);
    }

    private static void UpdateExpandingShockRing(
        MeshInstance3D? ring,
        float t,
        float startTime,
        float duration,
        float minScale,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (t < startTime)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - startTime) / duration);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float s = Mathf.Lerp(minScale, maxScale, VfxKit.EaseOutCubic(u));
        ring.Visible = u < 0.99f && alpha > 0.01f;
        ring.Scale = new Vector3(s, 1.0f, s);
        ApplyShockRingAlpha(ring, tint, alpha, baseEmission);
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
