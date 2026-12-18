using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Ultra Instinct Silver Awakening VFX:
/// a serene shimmering liquid silver-white and celestial ice-blue heat-wave aura rises smoothly
/// around the caster with 4 graceful spiralling silver-violet starlight ribbons and star motes,
/// expanding into a Silver Galaxy Pulse crystalline dome and triple iridescent silver-cyan-violet
/// shockwaves gliding across the AoE before shimmering upward and dissolving.
/// </summary>
[VfxSpell("ultra_instinct_burst")]
public partial class UltraInstinctBurstVfx : VfxBaseEffect
{
    private const float Phase1End = 0.70f;
    private const float Phase2End = 1.75f;
    private const int SpiralRibbonCount = 4;
    private const int SpiralSamples = 22;
    private const int GalaxyRingCount = 3;
    private const int MaxTileMarks = 5;

    private static readonly VfxPalette SilverAuraPalette = new(
        Core: new Color(0.95f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.34f, 0.64f, 1.00f, 1.0f),
        Secondary: new Color(0.12f, 0.26f, 0.78f, 1.0f),
        DarkAccent: new Color(0.06f, 0.14f, 0.30f, 1.0f),
        LightColor: new Color(0.82f, 0.93f, 1.00f, 1.0f));

    private static readonly VfxPalette IceCyanPalette = new(
        Core: new Color(0.94f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.46f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.18f, 0.48f, 0.95f, 1.0f),
        DarkAccent: new Color(0.04f, 0.12f, 0.28f, 1.0f),
        LightColor: new Color(0.64f, 0.92f, 1.00f, 1.0f));

    private static readonly VfxPalette SilverVioletPalette = new(
        Core: new Color(0.95f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.70f, 0.64f, 1.00f, 1.0f),
        Secondary: new Color(0.36f, 0.34f, 0.90f, 1.0f),
        DarkAccent: new Color(0.06f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.78f, 0.82f, 1.00f, 1.0f));

    private sealed class GalaxyRingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Mat { get; init; }
        public required Color RingColor { get; init; }
        public required float StartTime { get; init; }
        public required float GlideDuration { get; init; }
    }

    private sealed class TileRippleSlot
    {
        public required MeshInstance3D RippleMark { get; init; }
        public required float ActivateTime { get; init; }
    }

    private readonly List<MeshInstance3D> _spiralRibbons = new();
    private readonly List<GalaxyRingSlot> _galaxyRings = new();
    private readonly List<TileRippleSlot> _tileRipples = new();
    private readonly Vector3[] _spiralBuffer = new Vector3[SpiralSamples];

    private float _scale;
    private Vector3 _pulseOrigin;
    private float _aoeReachRadius;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _auraOuterColumn;
    private MeshInstance3D? _auraInnerSheath;
    private CpuParticles3D? _starMotes;
    private OmniLight3D? _casterAuraLight;
    private OmniLight3D? _pulseLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        ComputePulseReach();
        SetupSereneAura();
        SetupSpiralRibbons();
        SetupGalaxyPulse();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.30f, -2.4f);

        // Glittering starlight spark shower radiating across the arena
        CpuParticles3D starShower = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.92f,
            speedMin: 2.6f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SilverAuraPalette.Core,
            endColor: IceCyanPalette.Primary,
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        starShower.Position = _pulseOrigin + Vector3.Up * (0.65f * _scale);
        AddChild(starShower);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, MaxTileMarks);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(_pulseOrigin) < 0.06f && cap > 1)
            {
                continue;
            }

            CpuParticles3D tileStars = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.72f,
                speedMin: 1.2f * _scale,
                speedMax: 3.4f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: SilverAuraPalette.Core,
                endColor: SilverVioletPalette.Primary,
                gravity: new Vector3(0.0f, 0.8f, 0.0f),
                spread: 110.0f,
                starSprite: true,
                additive: true);
            tileStars.Position = points[i] + Vector3.Up * (0.25f * _scale);
            AddChild(tileStars);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateSereneAura(t);
        UpdateSpiralRibbons(t);
        UpdateGalaxyPulse(t);
        UpdateTileRipples(t);
        UpdateParticlesAndLights(t);
    }

    private void ComputePulseReach()
    {
        IReadOnlyList<Vector3> points = GetImpactPoints();
        float casterToTarget = Context.CasterPos.DistanceTo(Context.TargetPos);
        _pulseOrigin = casterToTarget <= 3.2f * _scale ? Context.CasterPos : Context.TargetPos;

        float maxDist = 3.2f * _scale;
        for (int i = 0; i < points.Count; i++)
        {
            float d = _pulseOrigin.DistanceTo(points[i]) + 1.2f * _scale;
            if (d > maxDist)
            {
                maxDist = d;
            }
        }
        _aoeReachRadius = Mathf.Clamp(maxDist, 3.0f * _scale, 7.2f * _scale);
    }

    private void SetupSereneAura()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            1.15f * _scale,
            SilverAuraPalette,
            starPoints: 8,
            spinSpeed: 0.65f,
            emission: 1.60f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // Liquid silver-white & celestial ice-blue heat-wave aura cylinder
        _auraOuterColumn = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.96f * _scale,
            bottomRadius: 0.68f * _scale,
            height: 3.15f * _scale,
            palette: SilverAuraPalette,
            emission: 1.55f,
            scroll: new Vector2(0.16f, -1.30f));
        VfxPrimitives.SetShaderParam(_auraOuterColumn, "noise_scale", 3.4f);
        VfxPrimitives.SetShaderParam(_auraOuterColumn, "displace_amp", 0.055f);
        VfxPrimitives.SetShaderParam(_auraOuterColumn, "fresnel_power", 3.2f);
        VfxPrimitives.SetShaderParam(_auraOuterColumn, "hollow_center", 0.88f);
        VfxPrimitives.SetShaderParam(_auraOuterColumn, "alpha_scale", 0.40f);
        _auraOuterColumn.Position = Context.CasterPos + Vector3.Up * (1.55f * _scale);
        AddChild(_auraOuterColumn);

        // Inner celestial ice-blue & silver sheath for crisp 3-value depth
        _auraInnerSheath = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.56f * _scale,
            bottomRadius: 0.44f * _scale,
            height: 2.70f * _scale,
            palette: IceCyanPalette,
            emission: 1.42f,
            scroll: new Vector2(-0.12f, -1.65f));
        VfxPrimitives.SetShaderParam(_auraInnerSheath, "fresnel_power", 3.2f);
        VfxPrimitives.SetShaderParam(_auraInnerSheath, "hollow_center", 0.82f);
        VfxPrimitives.SetShaderParam(_auraInnerSheath, "alpha_scale", 0.26f);
        VfxPrimitives.SetShaderParam(_auraInnerSheath, "displace_amp", 0.035f);
        _auraInnerSheath.Position = Context.CasterPos + Vector3.Up * (1.35f * _scale);
        AddChild(_auraInnerSheath);
    }

    private void SetupSpiralRibbons()
    {
        _spiralRibbons.Clear();
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? SilverVioletPalette : IceCyanPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.65f, jitterAmp: 0.022f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 2.8f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.14f);
            AddChild(ribbon);
            _spiralRibbons.Add(ribbon);
        }
    }

    private void SetupGalaxyPulse()
    {
        // Triple calm iridescent silver-cyan-violet galaxy shockwave rings
        _galaxyRings.Clear();
        VfxPalette[] ringPalettes = { SilverAuraPalette, IceCyanPalette, SilverVioletPalette };
        for (int i = 0; i < GalaxyRingCount; i++)
        {
            VfxPalette pal = ringPalettes[i];
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.78f * _scale,
                1.08f * _scale,
                pal,
                emission: 1.70f);
            ring.Position = _pulseOrigin + Vector3.Up * ((0.12f + i * 0.18f) * _scale);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(pal.Primary, 1.70f, additive: true, unshaded: true);
            ring.MaterialOverride = mat;

            _galaxyRings.Add(new GalaxyRingSlot
            {
                Ring = ring,
                Mat = mat,
                RingColor = pal.Primary,
                StartTime = Phase1End + 0.08f + i * 0.18f,
                GlideDuration = 0.85f
            });
        }

        // Ground starlight ripples across affected tiles
        _tileRipples.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxTileMarks);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = points[i];
            VfxPalette pal = i % 2 == 0 ? SilverAuraPalette : SilverVioletPalette;
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                0.98f * _scale,
                pal,
                patternType: 4,
                emission: 1.10f);
            mark.Position = p + new Vector3(0.0f, 0.045f, 0.0f);
            mark.Visible = false;
            AddChild(mark);

            float distNorm = VfxKit.Clamp01(_pulseOrigin.DistanceTo(p) / Mathf.Max(0.5f, _aoeReachRadius));
            _tileRipples.Add(new TileRippleSlot
            {
                RippleMark = mark,
                ActivateTime = Phase1End + 0.18f + distNorm * 0.35f
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _starMotes = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.92f,
            speedMin: 0.9f * _scale,
            speedMax: 2.3f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: SilverAuraPalette.Core,
            endColor: IceCyanPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 42.0f,
            starSprite: true,
            additive: true);
        _starMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _starMotes.EmissionRingRadius = 1.05f * _scale;
        _starMotes.EmissionRingInnerRadius = 0.25f * _scale;
        _starMotes.EmissionRingHeight = 0.35f * _scale;
        _starMotes.Position = Context.CasterPos + Vector3.Up * (0.25f * _scale);
        AddChild(_starMotes);

        _casterAuraLight = VfxPrimitives.CreateDynamicLight(SilverAuraPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _casterAuraLight.Position = Context.CasterPos + Vector3.Up * (1.4f * _scale);
        AddChild(_casterAuraLight);

        _pulseLight = VfxPrimitives.CreateDynamicLight(SilverVioletPalette.LightColor, energy: 0.0f, range: 12.5f * _scale);
        _pulseLight.Position = _pulseOrigin + Vector3.Up * (1.2f * _scale);
        AddChild(_pulseLight);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float enter = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.26f));
        float exit = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.10f, t);
        float prog = enter * exit;

        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.08f, enter);
        _casterSeal.Rotation = new Vector3(0.0f, t * 0.72f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 1.60f * prog);
    }

    private void UpdateSereneAura(float t)
    {
        float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
        float dissolveU = VfxKit.SmoothStep(Phase2End, Duration - 0.04f, t);
        float fade = 1.0f - dissolveU;
        float driftUp = dissolveU * 1.15f * _scale;
        float shimmer = 0.96f + 0.05f * Mathf.Sin(t * 6.5f);

        if (_auraOuterColumn is not null)
        {
            _auraOuterColumn.Visible = fade > 0.01f;
            float radial = Mathf.Lerp(0.55f, 1.05f, rise) * shimmer * (1.0f - 0.18f * dissolveU);
            float vertical = Mathf.Lerp(0.35f, 1.05f, rise) * (1.0f + 0.28f * dissolveU);
            _auraOuterColumn.Scale = new Vector3(radial, vertical, radial);
            _auraOuterColumn.Position = Context.CasterPos + Vector3.Up * (1.55f * vertical * _scale + driftUp);
            _auraOuterColumn.Rotation = new Vector3(0.0f, t * 0.55f, 0.0f);
            VfxPrimitives.SetShaderParam(_auraOuterColumn, "emission_strength", 1.55f * fade);
            VfxPrimitives.SetShaderParam(_auraOuterColumn, "alpha_scale", 0.40f * fade);
            VfxPrimitives.SetShaderParam(_auraOuterColumn, "dissolve", dissolveU);
        }

        if (_auraInnerSheath is not null)
        {
            _auraInnerSheath.Visible = fade > 0.01f;
            float radial = Mathf.Lerp(0.45f, 1.00f, rise) * (1.0f - 0.22f * dissolveU);
            float vertical = Mathf.Lerp(0.30f, 1.04f, rise) * (1.0f + 0.34f * dissolveU);
            _auraInnerSheath.Scale = new Vector3(radial, vertical, radial);
            _auraInnerSheath.Position = Context.CasterPos + Vector3.Up * (1.35f * vertical * _scale + driftUp);
            _auraInnerSheath.Rotation = new Vector3(0.0f, -t * 0.85f, 0.0f);
            VfxPrimitives.SetShaderParam(_auraInnerSheath, "emission_strength", 1.42f * fade);
            VfxPrimitives.SetShaderParam(_auraInnerSheath, "alpha_scale", 0.26f * fade);
            VfxPrimitives.SetShaderParam(_auraInnerSheath, "dissolve", dissolveU);
        }
    }

    private void UpdateSpiralRibbons(float t)
    {
        float life = VfxKit.Span(t, 0.06f, Duration - 0.08f, 0.28f);
        float dissolveLift = VfxKit.SmoothStep(Phase2End, Duration, t) * 1.1f * _scale;

        for (int i = 0; i < _spiralRibbons.Count; i++)
        {
            MeshInstance3D ribbon = _spiralRibbons[i];
            if (life <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float basePhase = i * (Mathf.Tau / SpiralRibbonCount) + t * 2.15f;
            float heightSpan = (2.65f + 0.35f * Mathf.Sin(t * 2.8f + i)) * life * _scale;

            for (int s = 0; s < SpiralSamples; s++)
            {
                float u = s / (float)(SpiralSamples - 1);
                float angle = basePhase + u * Mathf.Tau * 1.35f;
                float r = Mathf.Lerp(0.88f, 0.44f, u * 0.7f) * (0.94f + 0.08f * Mathf.Sin(t * 4.0f + u * 5.0f)) * _scale;
                float y = (0.14f + u * heightSpan) + dissolveLift;
                _spiralBuffer[s] = Context.CasterPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }

            float width = (0.09f + 0.05f * life) * _scale;
            VfxPrimitives.UpdateRibbon(ribbon, _spiralBuffer, width, width * 0.25f);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", 0.84f * life);
        }
    }

    private void UpdateGalaxyPulse(float t)
    {
        for (int i = 0; i < _galaxyRings.Count; i++)
        {
            GalaxyRingSlot slot = _galaxyRings[i];
            float age = t - slot.StartTime;
            if (age <= 0.0f || age >= slot.GlideDuration)
            {
                slot.Ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / slot.GlideDuration);
            float glide = VfxKit.EaseOutCubic(u);
            float fade = VfxKit.SmoothStep(0.0f, 0.12f, u) * (1.0f - VfxKit.SmoothStep(0.50f, 1.0f, u));
            float radiusScale = Mathf.Lerp(0.55f, _aoeReachRadius / Mathf.Max(0.4f, _scale), glide);

            slot.Ring.Visible = true;
            slot.Ring.Scale = new Vector3(radiusScale, 1.0f, radiusScale);
            slot.Ring.Rotation = new Vector3(0.05f * Mathf.Sin(t * 2.0f + i), t * (0.4f + i * 0.15f), 0.0f);
            slot.Mat.AlbedoColor = new Color(slot.RingColor.R, slot.RingColor.G, slot.RingColor.B, 0.80f * fade);
            slot.Mat.EmissionEnergyMultiplier = 1.70f * fade;
        }
    }

    private void UpdateTileRipples(float t)
    {
        for (int i = 0; i < _tileRipples.Count; i++)
        {
            TileRippleSlot slot = _tileRipples[i];
            float age = t - slot.ActivateTime;
            if (age <= 0.0f || t >= Duration - 0.06f)
            {
                slot.RippleMark.Visible = false;
                continue;
            }

            float enter = VfxKit.SmoothStep(0.0f, 0.24f, age);
            float exit = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.08f, t);
            float vis = enter * exit;

            slot.RippleMark.Visible = vis > 0.01f;
            if (slot.RippleMark.Visible)
            {
                VfxPrimitives.SetShaderParam(slot.RippleMark, "progress", enter);
                VfxPrimitives.SetShaderParam(slot.RippleMark, "fade", exit);
                VfxPrimitives.SetShaderParam(slot.RippleMark, "emission_strength", 1.10f * vis);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_starMotes is not null)
        {
            float lift = VfxKit.SmoothStep(Phase2End, Duration, t) * 0.9f * _scale;
            _starMotes.Position = Context.CasterPos + Vector3.Up * (0.25f * _scale + lift);
            _starMotes.Emitting = t <= Duration - 0.35f;
        }

        float auraEnv = VfxKit.Span(t, 0.0f, Duration - 0.05f, 0.28f);
        if (_casterAuraLight is not null)
        {
            _casterAuraLight.LightEnergy = 0.85f * auraEnv;
        }

        if (_pulseLight is not null)
        {
            float pulseEnv = VfxKit.Bell(t - ImpactTime, 0.14f, 0.52f);
            _pulseLight.LightEnergy = 1.05f * pulseEnv;
        }
    }
}
