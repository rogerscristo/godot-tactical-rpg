using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Legendary Final Fantasy Tactics Ultima VFX: three colossal interlocking celestial rune mandalas,
/// rising starlight pillars across the AoE, an accelerating golden gyroscope core, and a blinding
/// supernova dome explosion dissolving into drifting starlight snow.
/// </summary>
[VfxSpell("ultima")]
public partial class UltimaVfx : VfxBaseEffect
{
    private const int MandalaCount = 3;
    private const int SupernovaRingCount = 4;
    private const int MaxImpactPillars = 16;

    private static readonly VfxPalette UltimaTealPalette = new(
        Core: new Color(0.62f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.28f, 0.94f, 0.92f, 1.0f),
        Secondary: new Color(0.46f, 0.24f, 0.98f, 1.0f),
        DarkAccent: new Color(0.05f, 0.12f, 0.24f, 1.0f),
        LightColor: new Color(0.76f, 0.98f, 1.00f, 1.0f));

    private static readonly VfxPalette UltimaGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.92f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.34f, 1.0f),
        Secondary: new Color(0.24f, 0.88f, 0.92f, 1.0f),
        DarkAccent: new Color(0.18f, 0.14f, 0.06f, 1.0f),
        LightColor: new Color(1.00f, 0.94f, 0.72f, 1.0f));

    private static readonly VfxPalette UltimaVioletDomePalette = new(
        Core: new Color(0.62f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.26f, 0.90f, 0.96f, 1.0f),
        Secondary: new Color(0.56f, 0.26f, 0.98f, 1.0f),
        DarkAccent: new Color(0.08f, 0.05f, 0.22f, 1.0f),
        LightColor: new Color(0.84f, 0.96f, 1.00f, 1.0f));

    private readonly struct MandalaSpec
    {
        public readonly MeshInstance3D Node;
        public readonly VfxPalette Palette;
        public readonly float SpinSign;
        public readonly float Delay;
        public readonly float BaseEmission;

        public MandalaSpec(
            MeshInstance3D node,
            VfxPalette palette,
            float spinSign,
            float delay,
            float baseEmission)
        {
            Node = node;
            Palette = palette;
            SpinSign = spinSign;
            Delay = delay;
            BaseEmission = baseEmission;
        }
    }

    private readonly struct PillarSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 BasePos;
        public readonly float MaxHeight;
        public readonly float Delay;

        public PillarSpec(MeshInstance3D node, Vector3 basePos, float maxHeight, float delay)
        {
            Node = node;
            BasePos = basePos;
            MaxHeight = maxHeight;
            Delay = delay;
        }
    }

    private readonly struct GyroRingSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 BaseTilt;
        public readonly Vector3 SpinAxisWeights;

        public GyroRingSpec(MeshInstance3D node, Vector3 baseTilt, Vector3 spinAxisWeights)
        {
            Node = node;
            BaseTilt = baseTilt;
            SpinAxisWeights = spinAxisWeights;
        }
    }

    private readonly struct SupernovaRingSpec
    {
        public readonly MeshInstance3D Node;
        public readonly float HeightOffset;
        public readonly float Delay;
        public readonly float MaxScale;
        public readonly Color Tint;

        public SupernovaRingSpec(
            MeshInstance3D node,
            float heightOffset,
            float delay,
            float maxScale,
            Color tint)
        {
            Node = node;
            HeightOffset = heightOffset;
            Delay = delay;
            MaxScale = maxScale;
            Tint = tint;
        }
    }

    private readonly List<MandalaSpec> _mandalas = new();
    private readonly List<PillarSpec> _tilePillars = new();
    private readonly List<GyroRingSpec> _gyroRings = new();
    private readonly List<SupernovaRingSpec> _supernovaRings = new();

    private float _scale;
    private Vector3 _singularityCenter;

    private MeshInstance3D? _groundMark;
    private MeshInstance3D? _coreSphere;
    private MeshInstance3D? _outerDome;
    private MeshInstance3D? _innerShieldDome;
    private MeshInstance3D? _toweringPillar;
    private MeshInstance3D? _toweringPillarCore;
    private CpuParticles3D? _risingSnow;
    private CpuParticles3D? _dissolveSnow;
    private OmniLight3D? _ultimaLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.85f;
        ImpactTime = 1.30f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _singularityCenter = Context.TargetPos + new Vector3(0.0f, 1.5f * _scale, 0.0f);

        SetupMandalasAndGround();
        SetupTilePillars();
        SetupCoreAndGyroRings();
        SetupSupernovaAndDome();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.45f, -3.5f);

        // Massive primary star-spark supernova explosion
        CpuParticles3D starNova = VfxPrimitives.CreateParticleBurst(
            count: 92,
            lifetime: 0.92f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: UltimaTealPalette.Core,
            endColor: UltimaTealPalette.Primary,
            gravity: new Vector3(0.0f, -0.8f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        starNova.Position = Context.TargetPos + new Vector3(0.0f, 0.85f * _scale, 0.0f);
        AddChild(starNova);

        // Secondary golden-violet starlight wave
        CpuParticles3D goldBurst = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.85f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: UltimaGoldPalette.Primary,
            endColor: UltimaVioletDomePalette.Secondary,
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        goldBurst.Position = _singularityCenter;
        AddChild(goldBurst);

        // Tile-level star bursts on affected tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, MaxImpactPillars);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.65f,
                speedMin: 1.6f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: UltimaTealPalette.Core,
                endColor: UltimaTealPalette.Primary,
                gravity: new Vector3(0.0f, 1.2f, 0.0f),
                spread: 130.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + new Vector3(0.0f, 0.3f * _scale, 0.0f);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateMandalasAndGround(t);
        UpdateTilePillars(t);
        UpdateCoreAndGyroRings(t);
        UpdateSupernovaAndDome(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupMandalasAndGround()
    {
        _mandalas.Clear();
        int[] starPoints = { 8, 12, 6 };
        float[] radii = { 1.6f, 2.5f, 3.4f };
        VfxPalette[] palettes = { UltimaGoldPalette, UltimaTealPalette, UltimaGoldPalette };
        float[] spinSigns = { 1.0f, -1.0f, 1.0f };
        float[] delays = { 0.00f, 0.08f, 0.16f };
        float[] emissions = { 1.7f, 1.55f, 1.5f };

        for (int i = 0; i < MandalaCount; i++)
        {
            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(
                radii[i] * _scale,
                palettes[i],
                starPoints: starPoints[i],
                spinSpeed: spinSigns[i] * (0.85f + i * 0.25f),
                emission: emissions[i]);
            seal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f + i * 0.015f, 0.0f);
            AddChild(seal);

            _mandalas.Add(new MandalaSpec(seal, palettes[i], spinSigns[i], delays[i], emissions[i]));
        }

        _groundMark = VfxPrimitives.CreateGroundMark(3.6f * _scale, UltimaVioletDomePalette, patternType: 5, emission: 2.2f);
        _groundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.042f, 0.0f);
        _groundMark.Visible = false;
        AddChild(_groundMark);
    }

    private void SetupTilePillars()
    {
        _tilePillars.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxImpactPillars);

        for (int i = 0; i < count; i++)
        {
            float maxH = (3.4f + 1.1f * VfxKit.Hash(i, 17, 5)) * _scale;
            float r = (0.20f + 0.06f * VfxKit.Hash(i, 31, 9)) * _scale;
            VfxPalette pillarPal = i % 2 == 0 ? UltimaTealPalette : UltimaGoldPalette;

            MeshInstance3D pillar = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.04f * _scale,
                bottomRadius: r,
                height: maxH,
                palette: pillarPal,
                emission: 3.0f,
                scroll: new Vector2(0.25f, -2.4f));
            pillar.Position = points[i] + new Vector3(0.0f, maxH * 0.5f, 0.0f);
            pillar.Visible = false;
            AddChild(pillar);

            _tilePillars.Add(new PillarSpec(pillar, points[i], maxH, delay: 0.08f + i * 0.025f));
        }
    }

    private void SetupCoreAndGyroRings()
    {
        _coreSphere = VfxPrimitives.CreateEnergySphere(1.0f, UltimaGoldPalette, emission: 4.4f, displaceAmp: 0.05f);
        _coreSphere.Position = _singularityCenter;
        _coreSphere.Visible = false;
        AddChild(_coreSphere);

        _gyroRings.Clear();
        Vector3[] tilts =
        {
            new(0.0f, 0.0f, 0.0f),
            new(Mathf.Pi * 0.5f, 0.0f, 0.0f),
            new(0.0f, 0.0f, Mathf.Pi * 0.5f)
        };
        Vector3[] spinWeights =
        {
            new(0.45f, 1.15f, 0.30f),
            new(1.10f, 0.35f, -0.55f),
            new(-0.40f, -0.60f, 1.20f)
        };
        float[] radii = { 1.05f, 1.22f, 1.38f };

        for (int i = 0; i < 3; i++)
        {
            float r = radii[i] * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(r * 0.84f, r, UltimaGoldPalette, emission: 3.6f);
            ring.Position = _singularityCenter;
            ring.Visible = false;
            AddChild(ring);

            _gyroRings.Add(new GyroRingSpec(ring, tilts[i], spinWeights[i]));
        }
    }

    private void SetupSupernovaAndDome()
    {
        // Unit radius=1.0f upper hemispheres anchored at Y=0.05 so zero dome protrudes below plateau cliffs
        _outerDome = VfxPrimitives.CreateEnergySphere(1.0f, UltimaVioletDomePalette, emission: 1.45f, displaceAmp: 0.09f);
        if (_outerDome.Mesh is SphereMesh outerSphere)
        {
            outerSphere.IsHemisphere = true;
            outerSphere.Height = outerSphere.Radius;
        }
        VfxPrimitives.SetShaderParam(_outerDome, "fresnel_power", 3.4f);
        VfxPrimitives.SetShaderParam(_outerDome, "alpha_scale", 0.32f);
        _outerDome.Position = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _outerDome.Visible = false;
        AddChild(_outerDome);

        _innerShieldDome = VfxPrimitives.CreateShieldDome(1.0f, UltimaTealPalette, hexScale: 10.0f, emission: 1.40f);
        if (_innerShieldDome.Mesh is SphereMesh innerSphere)
        {
            innerSphere.IsHemisphere = true;
            innerSphere.Height = innerSphere.Radius;
        }
        VfxPrimitives.SetShaderParam(_innerShieldDome, "alpha_scale", 0.30f);
        _innerShieldDome.Position = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _innerShieldDome.Visible = false;
        AddChild(_innerShieldDome);

        _supernovaRings.Clear();
        Color[] ringTints =
        {
            UltimaTealPalette.Core,
            UltimaTealPalette.Primary,
            UltimaGoldPalette.Primary,
            UltimaVioletDomePalette.Secondary
        };

        for (int i = 0; i < SupernovaRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.68f, 1.0f, UltimaTealPalette, emission: 3.8f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.14f + i * 0.42f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _supernovaRings.Add(new SupernovaRingSpec(
                ring,
                heightOffset: (0.14f + i * 0.42f) * _scale,
                delay: ImpactTime + i * 0.08f,
                maxScale: (4.6f - i * 0.35f) * _scale,
                tint: ringTints[i]));
        }

        float pillarH = 10.5f * _scale;
        _toweringPillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.95f * _scale,
            bottomRadius: 0.72f * _scale,
            height: pillarH,
            palette: UltimaTealPalette,
            emission: 2.0f,
            scroll: new Vector2(0.35f, -3.2f));
        _toweringPillar.Position = Context.TargetPos + new Vector3(0.0f, pillarH * 0.5f, 0.0f);
        _toweringPillar.Visible = false;
        AddChild(_toweringPillar);

        _toweringPillarCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.32f * _scale,
            bottomRadius: 0.24f * _scale,
            height: pillarH,
            palette: UltimaGoldPalette,
            emission: 2.6f,
            scroll: new Vector2(-0.2f, -4.4f));
        _toweringPillarCore.Position = Context.TargetPos + new Vector3(0.0f, pillarH * 0.5f, 0.0f);
        _toweringPillarCore.Visible = false;
        AddChild(_toweringPillarCore);
    }

    private void SetupParticlesAndLight()
    {
        _risingSnow = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.95f,
            speedMin: 1.1f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: UltimaTealPalette.Core,
            endColor: UltimaTealPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _risingSnow.Position = Context.TargetPos + new Vector3(0.0f, 0.25f * _scale, 0.0f);
        _risingSnow.Emitting = false;
        AddChild(_risingSnow);

        _dissolveSnow = VfxPrimitives.CreateContinuousParticles(
            count: 58,
            lifetime: 1.05f,
            speedMin: 0.55f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: UltimaTealPalette.Core,
            endColor: UltimaGoldPalette.Primary,
            gravity: new Vector3(0.0f, -0.75f, 0.0f),
            direction: Vector3.Down,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _dissolveSnow.Position = Context.TargetPos + new Vector3(0.0f, 2.8f * _scale, 0.0f);
        _dissolveSnow.Emitting = false;
        AddChild(_dissolveSnow);

        _ultimaLight = VfxPrimitives.CreateDynamicLight(UltimaTealPalette.LightColor, energy: 0.0f, range: 15.0f * _scale);
        _ultimaLight.Position = _singularityCenter;
        AddChild(_ultimaLight);
    }

    private void UpdateMandalasAndGround(float t)
    {
        float globalFade = 1.0f - VfxKit.SmoothStep(2.05f, 2.75f, t);

        for (int i = 0; i < _mandalas.Count; i++)
        {
            MandalaSpec m = _mandalas[i];
            float localT = t - m.Delay;
            float bloom = VfxKit.EaseOutCubic(VfxKit.Clamp01(localT / 0.48f));
            float alpha = bloom * globalFade;

            m.Node.Visible = localT >= 0.0f && alpha > 0.01f;
            if (!m.Node.Visible)
            {
                continue;
            }

            float impactSurge = 1.0f + 0.25f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.38f);
            m.Node.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, bloom);
            m.Node.Rotation = new Vector3(0.0f, m.SpinSign * t * (0.65f + i * 0.22f), 0.0f);

            Color primary = new(m.Palette.Primary.R, m.Palette.Primary.G, m.Palette.Primary.B, alpha);
            VfxPrimitives.SetShaderParam(m.Node, "progress", bloom);
            VfxPrimitives.SetShaderParam(m.Node, "primary_color", primary);
            VfxPrimitives.SetShaderParam(m.Node, "emission_strength", m.BaseEmission * alpha * impactSurge);
        }

        if (_groundMark is not null)
        {
            float prog = VfxKit.Clamp01((t - ImpactTime) / 0.25f);
            float fade = 1.0f - VfxKit.SmoothStep(2.15f, Duration, t);
            _groundMark.Visible = t >= ImpactTime && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_groundMark, "fade", fade);
        }
    }

    private void UpdateTilePillars(float t)
    {
        float fadeOut = 1.0f - VfxKit.SmoothStep(ImpactTime - 0.14f, ImpactTime + 0.08f, t);

        for (int i = 0; i < _tilePillars.Count; i++)
        {
            PillarSpec p = _tilePillars[i];
            if (t < p.Delay || fadeOut <= 0.01f)
            {
                p.Node.Visible = false;
                continue;
            }

            float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - p.Delay) / 0.42f));
            float chargePulse = 0.85f + 0.30f * Mathf.Sin(t * 14.0f + i);
            p.Node.Visible = true;
            p.Node.Scale = new Vector3(1.0f - 0.35f * (1.0f - fadeOut), rise, 1.0f - 0.35f * (1.0f - fadeOut));
            p.Node.Position = p.BasePos + new Vector3(0.0f, p.MaxHeight * rise * 0.5f, 0.0f);

            VfxPrimitives.SetShaderParam(p.Node, "alpha_scale", 0.78f * rise * fadeOut);
            VfxPrimitives.SetShaderParam(p.Node, "emission_strength", 2.8f * chargePulse * fadeOut);
        }
    }

    private void UpdateCoreAndGyroRings(float t)
    {
        float coreAppear = VfxKit.Clamp01((t - 0.65f) / 0.18f);
        bool coreActive = t >= 0.65f && t < ImpactTime + 0.08f;

        if (_coreSphere is not null)
        {
            _coreSphere.Visible = coreActive;
            if (coreActive)
            {
                float condenseU = VfxKit.Clamp01((t - 0.75f) / (ImpactTime - 0.75f));
                float radius = t < ImpactTime
                    ? Mathf.Lerp(0.18f, 0.72f, coreAppear) * Mathf.Lerp(1.0f, 0.48f, VfxKit.EaseInCubic(condenseU)) * _scale
                    : Mathf.Lerp(0.35f, 0.95f, (t - ImpactTime) / 0.08f) * _scale;
                float flicker = 0.92f + 0.18f * VfxKit.Flicker(t, 28.0f);

                _coreSphere.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_coreSphere, "emission_strength", (3.8f + 3.6f * condenseU) * flicker);
                VfxPrimitives.SetShaderParam(_coreSphere, "alpha_scale", 0.96f);
            }
        }

        // Accelerating orthogonal celestial rings around singularity
        float ringAppear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.72f) / 0.22f));
        float ringFade = t < ImpactTime ? ringAppear : 1.0f - VfxKit.Clamp01((t - ImpactTime) / 0.22f);
        float spinTime = Mathf.Max(0.0f, t - 0.70f);
        float spinIntegral = spinTime * 2.2f + spinTime * spinTime * 11.5f;

        for (int i = 0; i < _gyroRings.Count; i++)
        {
            GyroRingSpec g = _gyroRings[i];
            g.Node.Visible = t >= 0.72f && ringFade > 0.01f;
            if (!g.Node.Visible)
            {
                continue;
            }

            float expandOnImpact = t >= ImpactTime ? 1.0f + VfxKit.EaseOutCubic((t - ImpactTime) / 0.22f) * 1.4f : 1.0f;
            float condenseScale = t < ImpactTime
                ? Mathf.Lerp(1.0f, 0.72f, VfxKit.Clamp01((t - 0.75f) / (ImpactTime - 0.75f)))
                : 0.72f;
            g.Node.Scale = Vector3.One * (ringAppear * condenseScale * expandOnImpact);
            g.Node.Rotation = g.BaseTilt + g.SpinAxisWeights * spinIntegral;
            ApplyShockRingAlpha(g.Node, UltimaGoldPalette.Core, ringFade, 4.0f);
        }
    }

    private void UpdateSupernovaAndDome(float t)
    {
        float domeStart = ImpactTime - 0.18f;
        bool domeActive = t >= domeStart && t < Duration;

        if (_outerDome is not null && _innerShieldDome is not null)
        {
            if (!domeActive)
            {
                _outerDome.Visible = false;
                _innerShieldDome.Visible = false;
            }
            else
            {
                float expandU = VfxKit.Clamp01((t - domeStart) / 0.85f);
                float dissolveU = VfxKit.SmoothStep(2.10f, 2.78f, t);
                float domeRadius = Mathf.Lerp(0.3f, 3.4f, VfxKit.EaseOutCubic(expandU)) * _scale;
                float fade = 1.0f - dissolveU;

                _outerDome.Visible = fade > 0.01f;
                _outerDome.Scale = Vector3.One * domeRadius;
                _outerDome.Rotation = new Vector3(0.0f, (t - domeStart) * 0.45f, 0.0f);
                VfxPrimitives.SetShaderParam(_outerDome, "alpha_scale", 0.32f * fade);
                VfxPrimitives.SetShaderParam(_outerDome, "dissolve", dissolveU * 0.92f);
                VfxPrimitives.SetShaderParam(_outerDome, "emission_strength", 1.45f * (1.0f - 0.65f * dissolveU));

                _innerShieldDome.Visible = fade > 0.01f;
                _innerShieldDome.Scale = Vector3.One * (domeRadius * 0.95f);
                _innerShieldDome.Rotation = new Vector3(0.0f, -(t - domeStart) * 0.65f, 0.0f);
                VfxPrimitives.SetShaderParam(_innerShieldDome, "alpha_scale", 0.30f * fade);
                VfxPrimitives.SetShaderParam(_innerShieldDome, "dissolve", dissolveU * 0.95f);
                VfxPrimitives.SetShaderParam(_innerShieldDome, "emission_strength", 1.40f * (1.0f - 0.6f * dissolveU));
            }
        }

        // 4 stacked expanding supernova rings
        for (int i = 0; i < _supernovaRings.Count; i++)
        {
            SupernovaRingSpec r = _supernovaRings[i];
            float age = t - r.Delay;
            if (age < 0.0f || age >= 0.82f)
            {
                r.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / 0.82f);
            float scale = Mathf.Lerp(0.35f * _scale, r.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);

            r.Node.Visible = alpha > 0.01f;
            r.Node.Position = Context.TargetPos + new Vector3(0.0f, r.HeightOffset + u * 0.35f * _scale, 0.0f);
            r.Node.Scale = new Vector3(scale, 1.0f, scale);
            ApplyShockRingAlpha(r.Node, r.Tint, alpha, 4.2f);
        }

        // Towering starlight pillar
        if (_toweringPillar is not null && _toweringPillarCore is not null)
        {
            if (t < ImpactTime || t >= 2.55f)
            {
                _toweringPillar.Visible = false;
                _toweringPillarCore.Visible = false;
            }
            else
            {
                float age = t - ImpactTime;
                float flashIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.12f));
                float fade = 1.0f - VfxKit.SmoothStep(1.75f, 2.50f, t);
                float widthFactor = Mathf.Lerp(1.15f, 0.15f, VfxKit.SmoothStep(1.60f, 2.50f, t));

                _toweringPillar.Visible = fade > 0.01f;
                _toweringPillar.Scale = new Vector3(widthFactor * flashIn, 1.0f, widthFactor * flashIn);
                VfxPrimitives.SetShaderParam(_toweringPillar, "alpha_scale", 0.45f * fade);
                VfxPrimitives.SetShaderParam(_toweringPillar, "dissolve", (1.0f - fade) * 0.85f);

                _toweringPillarCore.Visible = fade > 0.01f;
                _toweringPillarCore.Scale = new Vector3(widthFactor * flashIn, 1.0f, widthFactor * flashIn);
                VfxPrimitives.SetShaderParam(_toweringPillarCore, "alpha_scale", 0.80f * fade);
                VfxPrimitives.SetShaderParam(_toweringPillarCore, "dissolve", (1.0f - fade) * 0.90f);
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_risingSnow is not null)
        {
            _risingSnow.Emitting = t >= 0.08f && t < ImpactTime;
        }

        if (_dissolveSnow is not null)
        {
            _dissolveSnow.Emitting = t >= 1.90f && t < 2.65f;
        }

        if (_ultimaLight is not null)
        {
            float chargeGlow = VfxKit.Span(t, 0.05f, ImpactTime, 0.25f) * 2.1f;
            float supernovaSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.52f) * 4.8f;
            float tailFade = 1.0f - VfxKit.SmoothStep(2.15f, Duration, t);
            _ultimaLight.LightEnergy = Mathf.Min(4.8f, chargeGlow + supernovaSpike) * tailFade;
            _ultimaLight.LightColor = t >= ImpactTime
                ? UltimaTealPalette.Core.Lerp(UltimaTealPalette.LightColor, 0.45f)
                : UltimaGoldPalette.LightColor;
        }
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
