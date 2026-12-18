using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter × Hunter — Feitan's Pain Packer: Rising Sun VFX:
/// a fiery solar orb launches upward from the caster above the battlefield, swelling into a blazing
/// miniature Crimson-Gold Sun circled by 4 arching plasma solar-prominence loops, then unleashes
/// concentric scorching golden-crimson heat waves downward onto the arena, igniting magma cracks
/// and rising flame plumes before flaring once and evaporating into shimmering solar embers.
/// </summary>
[VfxSpell("pain_packer_rising_sun")]
public partial class PainPackerRisingSunVfx : VfxBaseEffect
{
    private const float AscendEnd = 0.56f;
    private const float Phase1End = 0.85f;
    private const float Phase2End = 2.05f;
    private const int ProminenceCount = 4;
    private const int ProminenceSamples = 18;
    private const int HeatWaveCount = 4;
    private const int MaxTileMarks = 7;

    private static readonly VfxPalette SolarSunPalette = new(
        Core: new Color(1.00f, 0.94f, 0.62f, 1.0f),
        Primary: new Color(1.00f, 0.54f, 0.08f, 1.0f),
        Secondary: new Color(0.86f, 0.14f, 0.04f, 1.0f),
        DarkAccent: new Color(0.24f, 0.04f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.52f, 0.16f, 1.0f));

    private static readonly VfxPalette CoronaCrimsonPalette = new(
        Core: new Color(1.00f, 0.84f, 0.36f, 1.0f),
        Primary: new Color(0.98f, 0.28f, 0.05f, 1.0f),
        Secondary: new Color(0.68f, 0.06f, 0.03f, 1.0f),
        DarkAccent: new Color(0.18f, 0.02f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.34f, 0.08f, 1.0f));

    private static readonly VfxPalette MagmaCrackPalette = new(
        Core: new Color(1.00f, 0.88f, 0.42f, 1.0f),
        Primary: new Color(0.98f, 0.38f, 0.06f, 1.0f),
        Secondary: new Color(0.76f, 0.09f, 0.03f, 1.0f),
        DarkAccent: new Color(0.16f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.10f, 1.0f));

    private sealed class HeatWaveSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Mat { get; init; }
        public required float StartTime { get; init; }
        public required float TravelDuration { get; init; }
    }

    private sealed class TileScorchSlot
    {
        public required Vector3 TilePos { get; init; }
        public required MeshInstance3D MagmaCrack { get; init; }
        public required MeshInstance3D FlamePlume { get; init; }
        public required float IgniteDelay { get; init; }
    }

    private readonly List<MeshInstance3D> _prominences = new();
    private readonly List<HeatWaveSlot> _heatWaves = new();
    private readonly List<TileScorchSlot> _tileScorches = new();
    private readonly Vector3[] _prominencePoints = new Vector3[ProminenceSamples];

    private float _scale;
    private Vector3 _launchPos;
    private Vector3 _sunApexPos;
    private Vector3 _arcMidPos;
    private float _aoeSpreadRadius;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _sunSphere;
    private MeshInstance3D? _sunCoronaShell;
    private MeshInstance3D? _sunHeatHazeRing;
    private CpuParticles3D? _sunEmbers;
    private CpuParticles3D? _evaporateEmbers;
    private OmniLight3D? _sunLight;
    private OmniLight3D? _groundHeatLight;
    private bool _evaporateBurstTriggered;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.75f;
        ImpactTime = 1.25f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _launchPos = Context.CasterPos + Vector3.Up * (1.05f * _scale);
        _sunApexPos = Context.TargetPos + Vector3.Up * (2.85f * _scale);
        _arcMidPos = _launchPos.Lerp(_sunApexPos, 0.45f) + Vector3.Up * (1.35f * _scale);
        _evaporateBurstTriggered = false;

        ComputeAoeRadius();
        SetupCasterAndSun();
        SetupProminenceLoops();
        SetupHeatWavesAndTiles();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.40f, -2.8f);

        // Central scorching ember & solar spark eruption at the arena floor
        CpuParticles3D centerPlume = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 0.92f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: SolarSunPalette.Core,
            endColor: CoronaCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 3.2f, 0.0f),
            spread: 115.0f,
            starSprite: false,
            additive: true);
        centerPlume.Position = Context.TargetPos + Vector3.Up * (0.30f * _scale);
        AddChild(centerPlume);

        CpuParticles3D solarSparks = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 8.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: SolarSunPalette.Core,
            endColor: SolarSunPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        solarSparks.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(solarSparks);

        for (int i = 0; i < _tileScorches.Count; i++)
        {
            Vector3 tilePos = _tileScorches[i].TilePos;
            if (tilePos.DistanceSquaredTo(Context.TargetPos) < 0.05f && _tileScorches.Count > 1)
            {
                continue;
            }

            CpuParticles3D tileFlame = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.72f,
                speedMin: 1.6f * _scale,
                speedMax: 4.4f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.26f * _scale,
                startColor: SolarSunPalette.Core,
                endColor: CoronaCrimsonPalette.Secondary,
                gravity: new Vector3(0.0f, 3.4f, 0.0f),
                spread: 65.0f,
                starSprite: false,
                additive: true);
            tileFlame.Position = tilePos + Vector3.Up * (0.18f * _scale);
            AddChild(tileFlame);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_evaporateBurstTriggered && t >= Phase2End + 0.06f)
        {
            _evaporateBurstTriggered = true;
            SpawnEvaporationEmbers();
        }

        Vector3 sunPos = EvaluateSunPosition(t);
        float sunRadius = EvaluateSunRadius(t);

        UpdateCasterSeal(t);
        UpdateMiniatureSun(t, sunPos, sunRadius);
        UpdateProminenceLoops(t, sunPos, sunRadius);
        UpdateHeatWaves(t);
        UpdateTileScorches(t);
        UpdateParticlesAndLights(t, sunPos);
    }

    private void ComputeAoeRadius()
    {
        IReadOnlyList<Vector3> points = GetImpactPoints();
        float maxDist = 2.6f * _scale;
        for (int i = 0; i < points.Count; i++)
        {
            float dist = Context.TargetPos.DistanceTo(points[i]) + 1.1f * _scale;
            if (dist > maxDist)
            {
                maxDist = dist;
            }
        }
        _aoeSpreadRadius = Mathf.Clamp(maxDist, 2.4f * _scale, 6.2f * _scale);
    }

    private void SetupCasterAndSun()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.95f * _scale,
            CoronaCrimsonPalette,
            starPoints: 6,
            spinSpeed: 1.8f,
            emission: 1.75f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // Unit sphere scaled smoothly to radius 1.65f * _scale
        _sunSphere = VfxPrimitives.CreateEnergySphere(
            1.0f * _scale,
            SolarSunPalette,
            emission: 1.75f,
            displaceAmp: 0.085f * _scale);
        VfxPrimitives.SetShaderParam(_sunSphere, "noise_scale", 3.6f);
        VfxPrimitives.SetShaderParam(_sunSphere, "scroll_speed", new Vector2(0.35f, -0.95f));
        _sunSphere.Position = _launchPos;
        AddChild(_sunSphere);

        // Outer translucent crimson-orange corona envelope
        _sunCoronaShell = VfxPrimitives.CreateEnergySphere(
            1.16f * _scale,
            CoronaCrimsonPalette,
            emission: 1.45f,
            displaceAmp: 0.12f * _scale);
        VfxPrimitives.SetShaderParam(_sunCoronaShell, "fresnel_power", 2.8f);
        VfxPrimitives.SetShaderParam(_sunCoronaShell, "alpha_scale", 0.52f);
        VfxPrimitives.SetShaderParam(_sunCoronaShell, "scroll_speed", new Vector2(-0.55f, -1.25f));
        _sunCoronaShell.Position = _launchPos;
        AddChild(_sunCoronaShell);

        _sunHeatHazeRing = VfxPrimitives.CreateShockRing(
            1.02f * _scale,
            1.38f * _scale,
            CoronaCrimsonPalette,
            emission: 1.55f);
        _sunHeatHazeRing.Position = _launchPos;
        AddChild(_sunHeatHazeRing);
    }

    private void SetupProminenceLoops()
    {
        _prominences.Clear();
        for (int i = 0; i < ProminenceCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? SolarSunPalette : CoronaCrimsonPalette;
            MeshInstance3D loop = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.75f, jitterAmp: 0.045f);
            VfxPrimitives.SetShaderParam(loop, "core_width", 0.28f);
            VfxPrimitives.SetShaderParam(loop, "scroll_speed", 3.8f);
            VfxPrimitives.SetShaderParam(loop, "fade_ends", 0.08f);
            AddChild(loop);
            _prominences.Add(loop);
        }
    }

    private void SetupHeatWavesAndTiles()
    {
        _heatWaves.Clear();
        for (int i = 0; i < HeatWaveCount; i++)
        {
            VfxPalette ringPal = i % 2 == 0 ? SolarSunPalette : CoronaCrimsonPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.76f * _scale,
                1.08f * _scale,
                ringPal,
                emission: 1.75f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(ringPal.Primary, 1.75f, additive: true, unshaded: true);
            ring.MaterialOverride = mat;

            _heatWaves.Add(new HeatWaveSlot
            {
                Ring = ring,
                Mat = mat,
                StartTime = Phase1End + i * 0.25f,
                TravelDuration = 0.62f
            });
        }

        _tileScorches.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxTileMarks);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = points[i];
            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(
                1.08f * _scale,
                MagmaCrackPalette,
                patternType: 2,
                emission: 1.85f);
            crack.Position = p + new Vector3(0.0f, 0.045f, 0.0f);
            crack.Visible = false;
            AddChild(crack);

            MeshInstance3D plume = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.52f * _scale,
                bottomRadius: 0.28f * _scale,
                height: 1.75f * _scale,
                palette: CoronaCrimsonPalette,
                emission: 1.50f,
                scroll: new Vector2(0.35f, -2.6f));
            VfxPrimitives.SetShaderParam(plume, "hollow_center", 0.75f);
            VfxPrimitives.SetShaderParam(plume, "alpha_scale", 0.38f);
            plume.Position = p + Vector3.Up * (0.85f * _scale);
            plume.Visible = false;
            AddChild(plume);

            float distNorm = VfxKit.Clamp01(Context.TargetPos.DistanceTo(p) / Mathf.Max(0.5f, _aoeSpreadRadius));
            _tileScorches.Add(new TileScorchSlot
            {
                TilePos = p,
                MagmaCrack = crack,
                FlamePlume = plume,
                IgniteDelay = distNorm * 0.18f
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _sunEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.62f,
            speedMin: 1.2f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: SolarSunPalette.Core,
            endColor: CoronaCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 160.0f,
            starSprite: true,
            additive: true);
        _sunEmbers.Position = _launchPos;
        AddChild(_sunEmbers);

        _evaporateEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.72f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: SolarSunPalette.Core,
            endColor: SolarSunPalette.Secondary,
            gravity: new Vector3(0.0f, 2.6f, 0.0f),
            direction: Vector3.Up,
            spread: 170.0f,
            starSprite: true,
            additive: true);
        _evaporateEmbers.Position = _sunApexPos;
        _evaporateEmbers.Emitting = false;
        AddChild(_evaporateEmbers);

        _sunLight = VfxPrimitives.CreateDynamicLight(SolarSunPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _sunLight.Position = _launchPos;
        AddChild(_sunLight);

        _groundHeatLight = VfxPrimitives.CreateDynamicLight(CoronaCrimsonPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _groundHeatLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_groundHeatLight);
    }

    private void SpawnEvaporationEmbers()
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.85f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SolarSunPalette.Core,
            endColor: CoronaCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        burst.Position = _sunApexPos;
        AddChild(burst);
    }

    private Vector3 EvaluateSunPosition(float t)
    {
        if (t >= AscendEnd)
        {
            float hoverBob = Mathf.Sin((t - AscendEnd) * 3.4f) * 0.08f * _scale;
            return _sunApexPos + Vector3.Up * hoverBob;
        }

        float u = VfxKit.EaseOutCubic(t / AscendEnd);
        return VfxKit.BezierQuad(_launchPos, _arcMidPos, _sunApexPos, u);
    }

    private float EvaluateSunRadius(float t)
    {
        if (t <= Phase1End)
        {
            float swellU = VfxKit.SmoothStep(0.0f, Phase1End, t);
            return Mathf.Lerp(0.16f, 1.22f, VfxKit.EaseOutCubic(swellU));
        }

        if (t <= Phase2End)
        {
            float beatPulse = 1.0f + 0.05f * Mathf.Sin((t - Phase1End) * 16.0f);
            float surge = 1.0f + 0.09f * VfxKit.Bell(t - 1.15f, 0.12f, 0.35f);
            return 1.22f * beatPulse * surge;
        }

        float endU = VfxKit.Clamp01((t - Phase2End) / (Duration - Phase2End));
        float finalFlare = 1.0f + 0.22f * VfxKit.Bell(t - Phase2End, 0.09f, 0.16f);
        float shrink = 1.0f - 0.55f * VfxKit.EaseInCubic(endU);
        return 1.22f * finalFlare * shrink;
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.20f));
        float fade = 1.0f - VfxKit.SmoothStep(0.55f, 0.95f, t);
        float prog = VfxKit.Clamp01(t / 0.20f) * fade;

        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * enter;
        _casterSeal.Rotation = new Vector3(0.0f, t * 1.9f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
    }

    private void UpdateMiniatureSun(float t, Vector3 sunPos, float sunRadius)
    {
        float endU = VfxKit.Clamp01((t - Phase2End) / (Duration - Phase2End));
        float dissolve = VfxKit.SmoothStep(0.18f, 0.92f, endU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(0.45f, 0.98f, endU);
        float flareBoost = 0.28f * VfxKit.Bell(t - Phase2End, 0.08f, 0.18f);

        if (_sunSphere is not null)
        {
            _sunSphere.Visible = fadeOut > 0.01f;
            _sunSphere.Position = sunPos;
            _sunSphere.Scale = Vector3.One * sunRadius;
            _sunSphere.Rotation = new Vector3(t * 0.65f, t * 1.15f, 0.0f);
            VfxPrimitives.SetShaderParam(_sunSphere, "emission_strength", (1.75f + flareBoost) * fadeOut);
            VfxPrimitives.SetShaderParam(_sunSphere, "alpha_scale", 0.94f * fadeOut);
            VfxPrimitives.SetShaderParam(_sunSphere, "dissolve", dissolve);
        }

        if (_sunCoronaShell is not null)
        {
            _sunCoronaShell.Visible = fadeOut > 0.01f;
            _sunCoronaShell.Position = sunPos;
            _sunCoronaShell.Scale = Vector3.One * (sunRadius * (1.03f + 0.04f * Mathf.Sin(t * 9.5f)));
            _sunCoronaShell.Rotation = new Vector3(-t * 0.45f, -t * 0.90f, t * 0.30f);
            VfxPrimitives.SetShaderParam(_sunCoronaShell, "emission_strength", (1.45f + flareBoost * 0.8f) * fadeOut);
            VfxPrimitives.SetShaderParam(_sunCoronaShell, "alpha_scale", 0.52f * fadeOut);
            VfxPrimitives.SetShaderParam(_sunCoronaShell, "dissolve", dissolve);
        }

        if (_sunHeatHazeRing is not null)
        {
            float ringAlpha = VfxKit.Span(t, 0.25f, 2.35f, 0.22f) * fadeOut;
            _sunHeatHazeRing.Visible = ringAlpha > 0.01f;
            _sunHeatHazeRing.Position = sunPos;
            _sunHeatHazeRing.Scale = Vector3.One * (sunRadius * 1.05f);
            _sunHeatHazeRing.Rotation = new Vector3(0.32f * Mathf.Sin(t * 1.6f), t * 1.4f, 0.22f * Mathf.Cos(t * 1.3f));

            if (_sunHeatHazeRing.MaterialOverride is StandardMaterial3D ringMat)
            {
                ringMat.AlbedoColor = new Color(
                    CoronaCrimsonPalette.Primary.R,
                    CoronaCrimsonPalette.Primary.G,
                    CoronaCrimsonPalette.Primary.B,
                    0.75f * ringAlpha);
                ringMat.EmissionEnergyMultiplier = 1.55f * ringAlpha;
            }
        }
    }

    private void UpdateProminenceLoops(float t, Vector3 sunPos, float sunRadius)
    {
        float activity = VfxKit.Span(t, 0.18f, 2.32f, 0.25f);
        float retract = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.18f, t);

        for (int i = 0; i < _prominences.Count; i++)
        {
            MeshInstance3D loop = _prominences[i];
            if (activity <= 0.01f || retract <= 0.01f)
            {
                loop.Visible = false;
                continue;
            }

            loop.Visible = true;
            float orbitYaw = i * (Mathf.Tau / ProminenceCount) + t * (1.25f + i * 0.15f);
            float tilt = (i % 2 == 0 ? 0.55f : -0.62f) + 0.18f * Mathf.Sin(t * 2.4f + i * 1.7f);
            float archHeight = sunRadius * (0.48f + 0.24f * Mathf.Sin(t * 3.8f + i * 2.1f)) * activity * retract * _scale;
            float rSurface = sunRadius * 0.88f * _scale;

            Basis loopBasis = Basis.FromEuler(new Vector3(tilt, orbitYaw, 0.25f * i));
            Vector3 startAnchor = sunPos + loopBasis * new Vector3(0.0f, 0.0f, rSurface);
            Vector3 endAnchor = sunPos + loopBasis * new Vector3(rSurface * 0.72f, 0.0f, -rSurface * 0.45f);
            Vector3 radialDir = ((startAnchor + endAnchor) * 0.5f - sunPos).Normalized();

            Vector3 ctrlA = startAnchor + radialDir * archHeight + Vector3.Up * (archHeight * 0.35f);
            Vector3 ctrlB = endAnchor + radialDir * archHeight - Vector3.Up * (archHeight * 0.20f);

            for (int s = 0; s < ProminenceSamples; s++)
            {
                float u = s / (float)(ProminenceSamples - 1);
                _prominencePoints[s] = VfxKit.BezierCubic(startAnchor, ctrlA, ctrlB, endAnchor, u);
            }

            float width = (0.14f + 0.10f * activity) * _scale * retract;
            VfxPrimitives.UpdateRibbon(loop, _prominencePoints, width * 0.75f, width * 0.75f);
            VfxPrimitives.SetShaderParam(loop, "alpha_scale", activity * retract * 0.90f);
        }
    }

    private void UpdateHeatWaves(float t)
    {
        for (int i = 0; i < _heatWaves.Count; i++)
        {
            HeatWaveSlot wave = _heatWaves[i];
            float age = t - wave.StartTime;
            if (age <= 0.0f || age >= wave.TravelDuration)
            {
                wave.Ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / wave.TravelDuration);
            float ease = VfxKit.EaseOutCubic(u);
            float fade = VfxKit.SmoothStep(0.0f, 0.15f, u) * (1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u));

            // Rings descend from the miniature sun down to the arena floor while expanding outward
            float startY = _sunApexPos.Y - 0.85f * _scale;
            float endY = Context.TargetPos.Y + 0.10f;
            float y = Mathf.Lerp(startY, endY, Mathf.Pow(u, 0.82f));
            float radiusScale = Mathf.Lerp(1.1f, _aoeSpreadRadius / Mathf.Max(0.4f, _scale), ease);

            wave.Ring.Visible = true;
            wave.Ring.Position = new Vector3(Context.TargetPos.X, y, Context.TargetPos.Z);
            wave.Ring.Scale = new Vector3(radiusScale, 1.0f, radiusScale);

            Color c = i % 2 == 0 ? SolarSunPalette.Primary : CoronaCrimsonPalette.Primary;
            wave.Mat.AlbedoColor = new Color(c.R, c.G, c.B, 0.85f * fade);
            wave.Mat.EmissionEnergyMultiplier = 1.85f * fade;
        }
    }

    private void UpdateTileScorches(float t)
    {
        for (int i = 0; i < _tileScorches.Count; i++)
        {
            TileScorchSlot slot = _tileScorches[i];
            float crackStart = Phase1End + 0.16f + slot.IgniteDelay;
            if (t < crackStart)
            {
                slot.MagmaCrack.Visible = false;
                slot.FlamePlume.Visible = false;
                continue;
            }

            float enter = VfxKit.SmoothStep(crackStart, crackStart + 0.22f, t);
            float exit = 1.0f - VfxKit.SmoothStep(Phase2End + 0.12f, Duration - 0.08f, t);
            float crackVis = enter * exit;

            slot.MagmaCrack.Visible = crackVis > 0.01f;
            if (slot.MagmaCrack.Visible)
            {
                float heatPulse = 1.65f + 0.25f * Mathf.Sin(t * 10.0f + i * 1.1f);
                VfxPrimitives.SetShaderParam(slot.MagmaCrack, "progress", enter);
                VfxPrimitives.SetShaderParam(slot.MagmaCrack, "fade", exit);
                VfxPrimitives.SetShaderParam(slot.MagmaCrack, "emission_strength", heatPulse * crackVis);
            }

            float plumeStart = ImpactTime - 0.08f + slot.IgniteDelay;
            float plumeSpan = VfxKit.Span(t, plumeStart, Phase2End + 0.24f, 0.22f);
            slot.FlamePlume.Visible = plumeSpan > 0.01f;
            if (slot.FlamePlume.Visible)
            {
                float heightScale = (0.45f + 0.70f * plumeSpan) * (0.90f + 0.14f * VfxKit.Flicker(t + i * 0.23f, 14.0f));
                slot.FlamePlume.Scale = new Vector3(0.85f * plumeSpan + 0.15f, heightScale, 0.85f * plumeSpan + 0.15f);
                slot.FlamePlume.Position = slot.TilePos + Vector3.Up * (0.82f * heightScale * _scale);
                VfxPrimitives.SetShaderParam(slot.FlamePlume, "alpha_scale", 0.38f * plumeSpan);
                VfxPrimitives.SetShaderParam(slot.FlamePlume, "emission_strength", 1.50f * plumeSpan);
            }
        }
    }

    private void UpdateParticlesAndLights(float t, Vector3 sunPos)
    {
        if (_sunEmbers is not null)
        {
            _sunEmbers.Position = sunPos;
            _sunEmbers.Emitting = t >= 0.12f && t <= Phase2End + 0.15f;
        }

        if (_evaporateEmbers is not null)
        {
            _evaporateEmbers.Position = sunPos;
            _evaporateEmbers.Emitting = t >= Phase2End && t <= Duration - 0.22f;
        }

        float sunFade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.15f, Duration, t);
        if (_sunLight is not null)
        {
            _sunLight.Position = sunPos;
            float swell = VfxKit.SmoothStep(0.0f, Phase1End, t);
            float flicker = 0.92f + 0.14f * VfxKit.Flicker(t, 15.0f);
            _sunLight.LightEnergy = (0.6f + 0.9f * swell) * sunFade * flicker;
        }

        if (_groundHeatLight is not null)
        {
            float heatEnv = VfxKit.Span(t, Phase1End + 0.10f, Duration - 0.15f, 0.28f);
            float impactBoost = 0.50f * VfxKit.Bell(t - ImpactTime, 0.08f, 0.48f);
            _groundHeatLight.LightEnergy = (0.85f * heatEnv + impactBoost) * sunFade;
        }
    }
}
