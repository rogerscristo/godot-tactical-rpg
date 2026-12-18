using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for FFT-inspired Dark Flare / Dark Holy:
/// obsidian-violet singularity core with scorching magenta-crimson corona and 6 inward energy ribbons,
/// violent implosion pinch into a dark-core shockwave explosion, rising twin shadow-flame pillars,
/// void ground crater, and dissolving shadow embers.
/// </summary>
[VfxSpell("dark_flare")]
public partial class DarkFlareVfx : VfxBaseEffect
{
    private const int InwardRibbonCount = 6;
    private const int RibbonSamples = 14;
    private const int ShadowSpikeCount = 8;

    private sealed class InwardRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 Ctrl1 { get; init; }
        public required Vector3 Ctrl2 { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class ShadowSpikeSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Vector3 Dir { get; init; }
        public required Color BaseColor { get; init; }
        public required float BaseEmission { get; init; }
        public required float Delay { get; init; }
        public required float MaxReach { get; init; }
    }

    private readonly List<InwardRibbonSpec> _inwardRibbons = new();
    private readonly List<ShadowSpikeSpec> _shadowSpikes = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[RibbonSamples];

    private float _scale;
    private Vector3 _orbCenter;

    private VfxPalette _coronaPalette;
    private VfxPalette _ribbonPalette;
    private VfxPalette _pillarPalette;
    private VfxPalette _darkRingPalette;

    private MeshInstance3D? _coreSphere;
    private StandardMaterial3D? _coreMaterial;
    private MeshInstance3D? _coronaSphere;
    private MeshInstance3D? _blastSphere;
    private MeshInstance3D? _voidGroundMark;

    private MeshInstance3D? _darkShockRing;
    private StandardMaterial3D? _darkShockMat;
    private MeshInstance3D? _outerShockRing;
    private MeshInstance3D? _innerPulseRing;

    private MeshInstance3D? _twinPillarA;
    private MeshInstance3D? _twinPillarB;
    private MeshInstance3D? _pillarDarkCore;
    private StandardMaterial3D? _pillarDarkMat;

    private CpuParticles3D? _shadowEmbers;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.3f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _orbCenter = Context.TargetPos + Vector3.Up * (1.4f * _scale);

        _coronaPalette = new VfxPalette(
            Core: new Color(0.92f, 0.42f, 0.68f, 1.0f),
            Primary: new Color(0.62f, 0.04f, 0.32f, 1.0f),
            Secondary: new Color(0.28f, 0.02f, 0.24f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.76f, 0.12f, 0.42f, 1.0f));

        _ribbonPalette = new VfxPalette(
            Core: new Color(0.92f, 0.58f, 1.00f, 1.0f),
            Primary: new Color(0.56f, 0.12f, 0.92f, 1.0f),
            Secondary: new Color(0.24f, 0.03f, 0.42f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.76f, 0.28f, 1.00f, 1.0f));

        _pillarPalette = new VfxPalette(
            Core: new Color(1.00f, 0.84f, 0.96f, 1.0f),
            Primary: new Color(0.92f, 0.12f, 0.48f, 1.0f),
            Secondary: new Color(0.32f, 0.04f, 0.46f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.96f, 0.22f, 0.58f, 1.0f));

        _darkRingPalette = new VfxPalette(
            Core: new Color(0.05f, 0.02f, 0.08f, 1.0f),
            Primary: new Color(0.42f, 0.05f, 0.36f, 1.0f),
            Secondary: new Color(0.14f, 0.02f, 0.18f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.78f, 0.18f, 0.56f, 1.0f));

        // Phase 1-2: Pitch-black obsidian core sphere (RenderPriority = 1 so additive shells never bleach it)
        _coreMaterial = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.02f, 0.01f, 0.04f), _coronaPalette.Primary);
        _coreSphere = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 1.0f * _scale,
                Height = 2.0f * _scale,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _coreMaterial,
            Position = _orbCenter,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_coreSphere);

        // Deep crimson-violet energy corona rimming the obsidian core
        _coronaSphere = VfxPrimitives.CreateEnergySphere(0.74f * _scale, _coronaPalette, emission: 1.9f, displaceAmp: 0.09f * _scale);
        _coronaSphere.Position = _orbCenter;
        VfxPrimitives.SetShaderParam(_coronaSphere, "fresnel_power", 3.4f);
        VfxPrimitives.SetShaderParam(_coronaSphere, "scroll_speed", new Vector2(0.8f, -2.2f));
        AddChild(_coronaSphere);

        // 6 dark-violet energy ribbons pulling inward from the perimeter
        SetupInwardRibbons();
        SetupShadowFlareSpikes();

        // Phase 2 blast & shockwaves
        _blastSphere = VfxPrimitives.CreateEnergySphere(1.65f * _scale, _coronaPalette, emission: 1.9f, displaceAmp: 0.14f * _scale);
        _blastSphere.Position = _orbCenter;
        _blastSphere.Visible = false;
        VfxPrimitives.SetShaderParam(_blastSphere, "fresnel_power", 3.4f);
        AddChild(_blastSphere);

        _voidGroundMark = VfxPrimitives.CreateGroundMark(2.25f * _scale, _coronaPalette, patternType: 5, emission: 2.3f);
        _voidGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _voidGroundMark.Visible = false;
        AddChild(_voidGroundMark);

        // Dark-core shock ring (blend_mix) + bright magenta-white outer shockwave ring
        _darkShockRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.84f * _scale, _darkRingPalette, emission: 0.6f);
        _darkShockMat = VfxPrimitives.CreateEmissiveMaterial(Palette.DarkAccent, 0.35f, additive: false, unshaded: true);
        _darkShockMat.VertexColorUseAsAlbedo = true;
        _darkShockMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _darkShockRing.MaterialOverride = _darkShockMat;
        _darkShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _darkShockRing.Visible = false;
        AddChild(_darkShockRing);

        _outerShockRing = VfxPrimitives.CreateShockRing(0.55f * _scale, 0.96f * _scale, _coronaPalette, emission: 3.6f);
        _outerShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.095f, 0.0f);
        _outerShockRing.Visible = false;
        AddChild(_outerShockRing);

        _innerPulseRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.56f * _scale, _ribbonPalette, emission: 3.0f);
        _innerPulseRing.Position = _orbCenter;
        _innerPulseRing.Visible = false;
        AddChild(_innerPulseRing);

        // Rising twin shadow-flame pillars + obsidian central dark core column
        _twinPillarA = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.52f * _scale,
            bottomRadius: 0.28f * _scale,
            height: 3.7f * _scale,
            _pillarPalette,
            emission: 2.9f,
            scroll: new Vector2(1.1f, -2.6f));
        _twinPillarA.Visible = false;
        AddChild(_twinPillarA);

        _twinPillarB = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.46f * _scale,
            bottomRadius: 0.26f * _scale,
            height: 3.5f * _scale,
            _ribbonPalette,
            emission: 2.7f,
            scroll: new Vector2(-1.2f, -2.9f));
        _twinPillarB.Visible = false;
        AddChild(_twinPillarB);

        _pillarDarkMat = VfxPrimitives.CreateEmissiveMaterial(Palette.DarkAccent, 0.3f, additive: false, unshaded: true);
        _pillarDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _pillarDarkCore = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.24f * _scale,
                BottomRadius = 0.42f * _scale,
                Height = 3.2f * _scale,
                RadialSegments = 20,
                Rings = 2,
                CapTop = false,
                CapBottom = false
            },
            MaterialOverride = _pillarDarkMat,
            Position = Context.TargetPos + Vector3.Up * (1.6f * _scale),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_pillarDarkCore);

        _shadowEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.72f,
            speedMin: 1.4f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: _coronaPalette.Core,
            endColor: _ribbonPalette.Primary,
            gravity: new Vector3(0.0f, 2.8f, 0.0f),
            direction: Vector3.Up,
            spread: 42.0f,
            starSprite: true,
            additive: true);
        _shadowEmbers.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _shadowEmbers.Emitting = false;
        AddChild(_shadowEmbers);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_coronaPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _dynamicLight.Position = _orbCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.34f, -2.5f);

        // Violent violet/crimson spark eruption
        CpuParticles3D sparkBurst = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.68f,
            speedMin: 2.8f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: _coronaPalette.Core,
            endColor: _coronaPalette.Primary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        sparkBurst.Position = _orbCenter;
        AddChild(sparkBurst);

        // Secondary violet upward sparks
        CpuParticles3D violetSparks = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.78f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: _ribbonPalette.Core,
            endColor: _ribbonPalette.Secondary,
            gravity: new Vector3(0.0f, 1.2f, 0.0f),
            spread: 130.0f,
            starSprite: true,
            additive: true);
        violetSparks.Position = Context.TargetPos + Vector3.Up * (0.75f * _scale);
        AddChild(violetSparks);

        // Dark obsidian void smoke burst (mix-blended for crisp contrast)
        CpuParticles3D voidSmoke = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.85f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.64f * _scale,
            startColor: new Color(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, 0.82f),
            endColor: new Color(0.24f, 0.04f, 0.32f, 0.0f),
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(voidSmoke);
        voidSmoke.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(voidSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCoreAndCorona(t);
        UpdateInwardRibbons(t);
        UpdateExplosionAndRings(t);
        UpdateShadowFlareSpikes(t);
        UpdateTwinPillarsAndCrater(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupShadowFlareSpikes()
    {
        _shadowSpikes.Clear();
        for (int i = 0; i < ShadowSpikeCount; i++)
        {
            float angle = (i / (float)ShadowSpikeCount) * Mathf.Tau + 0.18f;
            float elev = (i % 2 == 0) ? 0.42f : -0.22f;
            Vector3 dir = new Vector3(Mathf.Cos(angle), elev, Mathf.Sin(angle)).Normalized();

            bool darkObsidian = i % 2 == 0;
            Color baseCol = darkObsidian ? new Color(0.03f, 0.01f, 0.05f, 0.96f) : _coronaPalette.Primary;
            float baseEmission = darkObsidian ? 0.4f : 1.9f;
            StandardMaterial3D spikeMat = darkObsidian
                ? VfxPrimitives.CreateDarkCoreMaterial(baseCol, _coronaPalette.Primary)
                : VfxPrimitives.CreateEmissiveMaterial(_coronaPalette.Primary, 1.9f, additive: false, unshaded: true);
            spikeMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            MeshInstance3D spikeNode = new()
            {
                Mesh = VfxPrimitives.CreateCrystalSpikeMesh(0.15f * _scale, 1.75f * _scale, sides: 4),
                MaterialOverride = spikeMat,
                Position = _orbCenter,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            spikeNode.Quaternion = new Quaternion(Vector3.Up, dir);
            AddChild(spikeNode);

            _shadowSpikes.Add(new ShadowSpikeSpec
            {
                Node = spikeNode,
                Material = spikeMat,
                Dir = dir,
                BaseColor = baseCol,
                BaseEmission = baseEmission,
                Delay = (i % 2) * 0.03f,
                MaxReach = (1.15f + 0.35f * VfxKit.Hash(i, 17, 29)) * _scale
            });
        }
    }

    private void SetupInwardRibbons()
    {
        _inwardRibbons.Clear();
        for (int i = 0; i < InwardRibbonCount; i++)
        {
            float baseAngle = (i / (float)InwardRibbonCount) * Mathf.Tau + 0.25f;
            float radius = (2.25f + 0.35f * VfxKit.Hash(i, 11, 3)) * _scale;
            float startY = (0.18f + 1.85f * VfxKit.Hash(i, 23, 7)) * _scale;

            Vector3 startPos = Context.TargetPos + new Vector3(
                Mathf.Cos(baseAngle) * radius,
                startY,
                Mathf.Sin(baseAngle) * radius);

            float swirlA = baseAngle + 0.72f;
            float swirlB = baseAngle + 1.55f;
            Vector3 ctrl1 = Context.TargetPos + new Vector3(
                Mathf.Cos(swirlA) * radius * 0.65f,
                Mathf.Lerp(startY, 1.85f * _scale, 0.55f),
                Mathf.Sin(swirlA) * radius * 0.65f);
            Vector3 ctrl2 = Context.TargetPos + new Vector3(
                Mathf.Cos(swirlB) * radius * 0.28f,
                1.25f * _scale + (i % 2 == 0 ? 0.32f : -0.25f) * _scale,
                Mathf.Sin(swirlB) * radius * 0.28f);

            MeshInstance3D node = VfxPrimitives.CreateDynamicRibbon(_ribbonPalette, emission: 3.1f, jitterAmp: 0.11f);
            VfxPrimitives.SetShaderParam(node, "scroll_speed", 5.2f);
            AddChild(node);

            _inwardRibbons.Add(new InwardRibbonSpec
            {
                Node = node,
                StartPos = startPos,
                Ctrl1 = ctrl1,
                Ctrl2 = ctrl2,
                PhaseOffset = i * 0.045f
            });
        }
    }

    private void UpdateCoreAndCorona(float t)
    {
        if (_coreSphere is null || _coreMaterial is null || _coronaSphere is null)
        {
            return;
        }

        // Phase 1 (0..0.75): grow; Phase 2 pinch (0.75..0.95): implode violently;
        // Detonation (0.95..1.52): pitch-black obsidian core (radius 0.90f -> 1.30f) alive inside _blastSphere through ImpactTime + 0.45s
        if (t < ImpactTime)
        {
            float growU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.75f));
            float pinchU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - 0.75f) / 0.20f));

            float coreScale = Mathf.Lerp(0.16f, 0.58f, growU) * (1.0f - 0.55f * pinchU);
            float coronaScale = Mathf.Lerp(0.24f, 1.12f, growU) * (1.0f - 0.72f * pinchU) * (1.0f + 0.06f * Mathf.Sin(t * 22.0f));
            float coreAlpha = VfxKit.SmoothStep(0.0f, 0.14f, t);

            _coreSphere.Visible = coreAlpha > 0.01f;
            _coreSphere.Scale = Vector3.One * Mathf.Max(0.05f, coreScale);
            _coreMaterial.AlbedoColor = new Color(0.02f, 0.01f, 0.04f, 0.96f * coreAlpha);

            _coronaSphere.Visible = coreAlpha > 0.01f;
            _coronaSphere.Scale = Vector3.One * Mathf.Max(0.05f, coronaScale);
            _coronaSphere.Rotation = new Vector3(t * 1.4f, t * 2.6f, 0.0f);

            float coronaEmission = Mathf.Lerp(1.6f, 2.2f, pinchU);
            VfxPrimitives.SetShaderParam(_coronaSphere, "emission_strength", coronaEmission);
            VfxPrimitives.SetShaderParam(_coronaSphere, "alpha_scale", coreAlpha * 0.94f);
            VfxPrimitives.SetShaderParam(_coronaSphere, "dissolve", 0.0f);
            return;
        }

        // Corona flashes out quickly post-impact
        float postFlash = VfxKit.Clamp01((t - ImpactTime) / 0.12f);
        _coronaSphere.Visible = postFlash < 0.98f;
        if (_coronaSphere.Visible)
        {
            _coronaSphere.Scale = Vector3.One * Mathf.Lerp(0.32f, 0.85f, postFlash);
            VfxPrimitives.SetShaderParam(_coronaSphere, "alpha_scale", (1.0f - postFlash) * 0.9f);
            VfxPrimitives.SetShaderParam(_coronaSphere, "dissolve", postFlash * 0.85f);
        }

        // Obsidian dark-star core stays alive inside _blastSphere through ImpactTime + 0.45s (1.40s)
        const float coreHoldEnd = 0.45f;
        const float coreFadeEnd = 0.62f;
        float blastAge = t - ImpactTime;
        if (blastAge > coreFadeEnd)
        {
            _coreSphere.Visible = false;
            return;
        }

        float expandU = VfxKit.Clamp01(blastAge / coreHoldEnd);
        float coreRadius = Mathf.Lerp(0.90f, 1.30f, VfxKit.EaseOutCubic(expandU));
        float fadeOut = 1.0f - VfxKit.SmoothStep(coreHoldEnd, coreFadeEnd, blastAge);

        _coreSphere.Visible = fadeOut > 0.01f;
        _coreSphere.Scale = Vector3.One * coreRadius;
        _coreMaterial.AlbedoColor = new Color(0.02f, 0.01f, 0.04f, 0.96f * fadeOut);
    }

    private void UpdateInwardRibbons(float t)
    {
        for (int i = 0; i < _inwardRibbons.Count; i++)
        {
            InwardRibbonSpec spec = _inwardRibbons[i];
            if (t >= ImpactTime + 0.02f)
            {
                spec.Node.Visible = false;
                continue;
            }

            float pullWindow = VfxKit.Clamp01((t - spec.PhaseOffset) / (ImpactTime - spec.PhaseOffset));
            if (pullWindow <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            float headU = VfxKit.Clamp01(pullWindow * 1.35f);
            float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((pullWindow - 0.18f) / 0.82f));
            if (headU - tailU < 0.02f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            for (int s = 0; s < RibbonSamples; s++)
            {
                float frac = s / (float)(RibbonSamples - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                Vector3 pt = VfxKit.BezierCubic(spec.StartPos, spec.Ctrl1, spec.Ctrl2, _orbCenter, u);

                float flutter = Mathf.Sin(u * 14.0f - t * 18.0f + i * 1.3f) * 0.09f * _scale * (1.0f - u);
                pt += new Vector3(flutter, flutter * 0.5f, -flutter);
                _ribbonBuffer[s] = pt;
            }

            float fade = VfxKit.Span(pullWindow, 0.0f, 1.0f, soft: 0.16f);
            float pinchBoost = 1.0f + 0.55f * VfxKit.Clamp01((t - 0.72f) / 0.23f);
            VfxPrimitives.UpdateRibbon(spec.Node, _ribbonBuffer, 0.05f * _scale, 0.17f * _scale * pinchBoost);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", fade);
            VfxPrimitives.SetShaderParam(spec.Node, "emission_strength", 2.9f * pinchBoost);
        }
    }

    private void UpdateExplosionAndRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_blastSphere is not null) _blastSphere.Visible = false;
            if (_darkShockRing is not null) _darkShockRing.Visible = false;
            if (_outerShockRing is not null) _outerShockRing.Visible = false;
            if (_innerPulseRing is not null) _innerPulseRing.Visible = false;
            return;
        }

        float age = t - ImpactTime;

        if (_blastSphere is not null)
        {
            float u = VfxKit.Clamp01(age / 0.58f);
            _blastSphere.Visible = u < 0.98f;
            float s = Mathf.Lerp(0.38f, 1.72f, VfxKit.EaseOutCubic(u));
            _blastSphere.Scale = Vector3.One * s;
            VfxPrimitives.SetShaderParam(_blastSphere, "dissolve", VfxKit.SmoothStep(0.24f, 0.95f, u));
            VfxPrimitives.SetShaderParam(_blastSphere, "alpha_scale", (1.0f - u) * 0.92f);
        }

        if (_darkShockRing is not null && _darkShockMat is not null)
        {
            float u = VfxKit.Clamp01(age / 0.68f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.45f, 3.35f, VfxKit.EaseOutCubic(u));
            _darkShockRing.Visible = u < 0.98f;
            _darkShockRing.Scale = new Vector3(s, 1.0f, s);
            _darkShockMat.AlbedoColor = new Color(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, alpha * 0.95f);
            _darkShockMat.EmissionEnergyMultiplier = 0.35f * alpha;
        }

        if (_outerShockRing is not null)
        {
            float u = VfxKit.Clamp01(age / 0.64f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.48f, 3.65f, VfxKit.EaseOutCubic(u));
            _outerShockRing.Visible = u < 0.98f;
            _outerShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyAdditiveRing(_outerShockRing, _coronaPalette.Core, alpha, 3.6f);
        }

        if (_innerPulseRing is not null)
        {
            float u = VfxKit.Clamp01((age - 0.06f) / 0.48f);
            float alpha = age >= 0.06f ? (1.0f - VfxKit.EaseOutQuad(u)) : 0.0f;
            float s = Mathf.Lerp(0.35f, 2.85f, VfxKit.EaseOutCubic(u));
            _innerPulseRing.Visible = age >= 0.06f && u < 0.98f;
            _innerPulseRing.Scale = new Vector3(s, 1.0f, s);
            _innerPulseRing.Rotation = new Vector3(0.35f, age * 2.4f, -0.25f);
            ApplyAdditiveRing(_innerPulseRing, _ribbonPalette.Core, alpha, 3.1f);
        }
    }

    private void UpdateShadowFlareSpikes(float t)
    {
        float spikeStart = ImpactTime - 0.08f;
        for (int i = 0; i < _shadowSpikes.Count; i++)
        {
            ShadowSpikeSpec spike = _shadowSpikes[i];
            float startT = spikeStart + spike.Delay;
            const float life = 0.58f;
            if (t < startT || t > startT + life)
            {
                spike.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - startT) / life);
            float thrust = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.42f));
            float fade = 1.0f - VfxKit.SmoothStep(0.48f, 1.0f, u);

            spike.Node.Visible = fade > 0.01f;
            spike.Node.Position = _orbCenter + spike.Dir * (spike.MaxReach * thrust);
            float lenScale = Mathf.Lerp(0.35f, 1.15f, thrust);
            float widthScale = Mathf.Lerp(1.0f, 0.42f, VfxKit.SmoothStep(0.45f, 1.0f, u));
            spike.Node.Scale = new Vector3(widthScale, lenScale, widthScale);

            spike.Material.AlbedoColor = new Color(spike.BaseColor.R, spike.BaseColor.G, spike.BaseColor.B, spike.BaseColor.A * fade);
            spike.Material.EmissionEnergyMultiplier = spike.BaseEmission * fade;
        }
    }

    private void UpdateTwinPillarsAndCrater(float t)
    {
        // Void ground crater opens lightly during gather, then erupts at ImpactTime and fades in Phase 3
        if (_voidGroundMark is not null)
        {
            float preProg = VfxKit.Clamp01((t - 0.20f) / 0.60f) * 0.42f;
            float postProg = t >= ImpactTime ? VfxKit.Clamp01((t - ImpactTime) / 0.22f) : 0.0f;
            float prog = Mathf.Clamp(Mathf.Max(preProg, postProg), 0.0f, 1.0f);
            float fade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);

            _voidGroundMark.Visible = t >= 0.20f && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_voidGroundMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_voidGroundMark, "fade", fade);
            VfxPrimitives.SetShaderParam(_voidGroundMark, "emission_strength", t >= ImpactTime ? 2.4f : 1.5f);
        }

        float pillarStart = ImpactTime - 0.08f;
        if (t < pillarStart)
        {
            if (_twinPillarA is not null) _twinPillarA.Visible = false;
            if (_twinPillarB is not null) _twinPillarB.Visible = false;
            if (_pillarDarkCore is not null) _pillarDarkCore.Visible = false;
            return;
        }

        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - pillarStart) / 0.34f));
        float dissolveU = VfxKit.SmoothStep(1.62f, Duration - 0.05f, t);
        float alpha = (1.0f - dissolveU) * VfxKit.Clamp01((t - pillarStart) / 0.08f);
        bool visible = alpha > 0.01f;

        float orbitAngle = (t - pillarStart) * 4.2f;
        float orbitRadius = Mathf.Lerp(0.36f, 0.22f, dissolveU) * _scale;
        float pillarLift = Mathf.Lerp(0.0f, 1.15f, VfxKit.EaseInCubic(dissolveU)) * _scale;
        float heightScale = riseU * (1.0f + 0.35f * dissolveU);
        float widthScale = Mathf.Lerp(1.0f, 0.65f, dissolveU);

        if (_twinPillarA is not null)
        {
            _twinPillarA.Visible = visible;
            _twinPillarA.Position = Context.TargetPos + new Vector3(
                Mathf.Cos(orbitAngle) * orbitRadius,
                (1.85f * heightScale) * _scale + pillarLift,
                Mathf.Sin(orbitAngle) * orbitRadius);
            _twinPillarA.Scale = new Vector3(widthScale, Mathf.Max(0.05f, heightScale), widthScale);
            _twinPillarA.Rotation = new Vector3(0.0f, -orbitAngle, 0.07f);
            VfxPrimitives.SetShaderParam(_twinPillarA, "dissolve", dissolveU * 0.94f);
            VfxPrimitives.SetShaderParam(_twinPillarA, "alpha_scale", alpha * 0.92f);
        }

        if (_twinPillarB is not null)
        {
            float opposite = orbitAngle + Mathf.Pi;
            _twinPillarB.Visible = visible;
            _twinPillarB.Position = Context.TargetPos + new Vector3(
                Mathf.Cos(opposite) * orbitRadius,
                (1.75f * heightScale) * _scale + pillarLift,
                Mathf.Sin(opposite) * orbitRadius);
            _twinPillarB.Scale = new Vector3(widthScale, Mathf.Max(0.05f, heightScale), widthScale);
            _twinPillarB.Rotation = new Vector3(0.0f, opposite, -0.07f);
            VfxPrimitives.SetShaderParam(_twinPillarB, "dissolve", dissolveU * 0.94f);
            VfxPrimitives.SetShaderParam(_twinPillarB, "alpha_scale", alpha * 0.88f);
        }

        if (_pillarDarkCore is not null && _pillarDarkMat is not null)
        {
            _pillarDarkCore.Visible = visible;
            _pillarDarkCore.Position = Context.TargetPos + Vector3.Up * ((1.55f * heightScale) * _scale + pillarLift);
            _pillarDarkCore.Scale = new Vector3(widthScale * 0.92f, Mathf.Max(0.05f, heightScale), widthScale * 0.92f);
            _pillarDarkMat.AlbedoColor = new Color(
                Palette.DarkAccent.R,
                Palette.DarkAccent.G,
                Palette.DarkAccent.B,
                alpha * 0.92f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_shadowEmbers is not null)
        {
            _shadowEmbers.Emitting = t >= ImpactTime && t <= 1.75f;
        }

        if (_dynamicLight is not null)
        {
            float gatherGlow = VfxKit.SmoothStep(0.0f, 0.75f, t) * (1.0f - VfxKit.Clamp01((t - 0.75f) / 0.20f) * 0.45f) * 2.4f;
            float blastSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f) * 5.8f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);

            _dynamicLight.Position = t < ImpactTime
                ? _orbCenter
                : Context.TargetPos + Vector3.Up * (1.35f * _scale);
            _dynamicLight.LightEnergy = (gatherGlow + blastSpike) * fadeOut;
        }
    }

    private static void ApplyAdditiveRing(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, VfxKit.Clamp01(alpha));
            std.EmissionEnergyMultiplier = baseEmission * VfxKit.Clamp01(alpha);
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
