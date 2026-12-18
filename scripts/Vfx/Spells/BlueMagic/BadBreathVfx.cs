using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Malboro Bad Breath Blue Magic VFX:
/// noxious chartreuse-purple cone of 4 undulating toxic ribbons and swelling green/violet/amber
/// miasma spheres billowing from caster toward target, engulfing affected tiles in rolling
/// multicolored miasma clouds, bubbling toxic pools, rising status bubbles, and eerie sparks.
/// </summary>
[VfxSpell("bad_breath")]
public partial class BadBreathVfx : VfxBaseEffect
{
    private const int BreathRibbonCount = 4;
    private const int RibbonSampleCount = 14;
    private const int MiasmaWispCount = 4;
    private const int MaxImpactTiles = 4;
    private const int BubblesPerTile = 2;

    private static readonly Color SmokeChartreuse = new(0.24f, 0.48f, 0.08f, 0.85f);
    private static readonly Color SmokeBruisedPurple = new(0.28f, 0.08f, 0.40f, 0.85f);

    private static readonly VfxPalette ChartreusePalette = new(
        Core: new Color(0.90f, 1.00f, 0.56f, 1.0f),
        Primary: new Color(0.58f, 0.94f, 0.14f, 1.0f),
        Secondary: new Color(0.24f, 0.52f, 0.08f, 1.0f),
        DarkAccent: new Color(0.07f, 0.12f, 0.04f, 1.0f),
        LightColor: new Color(0.66f, 0.98f, 0.24f, 1.0f));

    private static readonly VfxPalette BruisedPurplePalette = new(
        Core: new Color(0.88f, 0.74f, 1.00f, 1.0f),
        Primary: new Color(0.56f, 0.20f, 0.82f, 1.0f),
        Secondary: new Color(0.28f, 0.08f, 0.44f, 1.0f),
        DarkAccent: new Color(0.08f, 0.03f, 0.14f, 1.0f),
        LightColor: new Color(0.62f, 0.28f, 0.88f, 1.0f));

    private static readonly VfxPalette SicklyAmberPalette = new(
        Core: new Color(1.00f, 0.94f, 0.62f, 1.0f),
        Primary: new Color(0.88f, 0.64f, 0.12f, 1.0f),
        Secondary: new Color(0.48f, 0.28f, 0.06f, 1.0f),
        DarkAccent: new Color(0.14f, 0.08f, 0.03f, 1.0f),
        LightColor: new Color(0.92f, 0.68f, 0.20f, 1.0f));

    private static readonly VfxPalette[] StatusPalettes =
    {
        ChartreusePalette,
        BruisedPurplePalette,
        SicklyAmberPalette
    };

    private sealed class ConeRibbonSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required float YawAngleRad { get; init; }
        public required float ElevationOffset { get; init; }
        public required float WaveFreq { get; init; }
        public required float WavePhase { get; init; }
        public required VfxPalette Palette { get; init; }
    }

    private sealed class MiasmaWispSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 BasePos { get; init; }
        public required Vector3 Drift { get; init; }
        public required float BaseScale { get; init; }
        public required float Delay { get; init; }
        public required float BobPhase { get; init; }
    }

    private sealed class StatusBubbleSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 AnchorPos { get; init; }
        public required float RadialOffset { get; init; }
        public required float Angle { get; init; }
        public required float CycleDelay { get; init; }
        public required float RiseHeight { get; init; }
        public required float BaseScale { get; init; }
    }

    private readonly List<Vector3> _impactTiles = new();
    private readonly List<ConeRibbonSpec> _coneRibbons = new();
    private readonly List<CpuParticles3D> _coneSmokeEmitters = new();
    private readonly List<MeshInstance3D> _toxicPools = new();
    private readonly List<CpuParticles3D> _tileSmokeEmitters = new();
    private readonly List<MiasmaWispSpec> _miasmaWisps = new();
    private readonly List<StatusBubbleSpec> _statusBubbles = new();
    private readonly List<CpuParticles3D> _tileSpores = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[RibbonSampleCount];

    private float _scale = 1.0f;
    private Vector3 _mouthOrigin;
    private Vector3 _coneDir;
    private Vector3 _coneRight;
    private float _coneLength;
    private OmniLight3D? _miasmaLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        ComputeConeGeometry();
        CollectImpactTiles();
        SetupConeBreath();
        SetupPoolsAndMiasma();
        SetupStatusBubblesAndSpores();

        _miasmaLight = VfxPrimitives.CreateDynamicLight(
            ChartreusePalette.LightColor,
            energy: 0.0f,
            range: 7.4f * _scale);
        _miasmaLight.Position = Context.TargetPos + new Vector3(0.0f, 1.05f * _scale, 0.0f);
        AddChild(_miasmaLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.24f, 0.25f, -1.2f);

        for (int i = 0; i < _impactTiles.Count; i++)
        {
            Vector3 tilePos = _impactTiles[i];
            int sparkCount = i == 0 ? 24 : 10;

            CpuParticles3D eerieSparks = VfxPrimitives.CreateParticleBurst(
                count: sparkCount,
                lifetime: 0.65f,
                speedMin: 1.4f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: i % 2 == 0 ? ChartreusePalette.Core : BruisedPurplePalette.Core,
                endColor: i % 2 == 0 ? BruisedPurplePalette.Primary : ChartreusePalette.Primary,
                gravity: new Vector3(0.0f, 1.1f * _scale, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            eerieSparks.Position = tilePos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
            AddChild(eerieSparks);

            if (i < 4)
            {
                CpuParticles3D darkPlume = VfxPrimitives.CreateParticleBurst(
                    count: 14,
                    lifetime: 0.75f,
                    speedMin: 0.7f * _scale,
                    speedMax: 2.1f * _scale,
                    scaleMin: 0.22f * _scale,
                    scaleMax: 0.44f * _scale,
                    startColor: new Color(0.28f, 0.14f, 0.38f, 0.72f),
                    endColor: new Color(0.14f, 0.24f, 0.08f, 0.0f),
                    gravity: new Vector3(0.0f, 0.65f * _scale, 0.0f),
                    spread: 150.0f,
                    starSprite: false,
                    additive: false);
                ApplySmokeTexture(darkPlume);
                darkPlume.Position = tilePos + new Vector3(0.0f, 0.28f * _scale, 0.0f);
                AddChild(darkPlume);
            }
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateConeBreath(t);
        UpdateToxicPools(t);
        UpdateMiasmaWispsAndSmoke(t);
        UpdateStatusBubbles(t);
        UpdateSporesAndLight(t);
    }

    private void ComputeConeGeometry()
    {
        Vector3 delta = Context.TargetPos - Context.CasterPos;
        Vector3 flatDelta = new(delta.X, 0.0f, delta.Z);
        float flatDist = flatDelta.Length();

        if (flatDist < 0.25f)
        {
            _coneDir = Vector3.Forward;
            _coneLength = 2.8f * _scale;
            _mouthOrigin = Context.TargetPos - (_coneDir * (1.8f * _scale)) + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        }
        else
        {
            _coneDir = flatDelta / flatDist;
            _coneLength = Mathf.Clamp(flatDist + 1.1f * _scale, 2.4f * _scale, 6.2f * _scale);
            _mouthOrigin = Context.CasterPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        }

        _coneRight = VfxKit.HorizontalPerpendicular(_coneDir);
    }

    private void CollectImpactTiles()
    {
        float minDist = 1.5f * _scale;
        _impactTiles.Clear();
        _impactTiles.Add(Context.TargetPos);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count && _impactTiles.Count < MaxImpactTiles; i++)
        {
            Vector3 candidate = points[i];
            bool tooClose = false;
            for (int j = 0; j < _impactTiles.Count; j++)
            {
                if (_impactTiles[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                _impactTiles.Add(candidate);
            }
        }
    }

    private void SetupConeBreath()
    {
        float[] yawAnglesDeg = { -32.0f, -11.0f, 11.0f, 32.0f };
        for (int i = 0; i < BreathRibbonCount; i++)
        {
            VfxPalette pal = StatusPalettes[i % StatusPalettes.Length];
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.15f, jitterAmp: 0.035f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.22f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 3.6f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _coneRibbons.Add(new ConeRibbonSpec
            {
                Mesh = ribbon,
                YawAngleRad = Mathf.DegToRad(yawAnglesDeg[i]),
                ElevationOffset = ((i % 2 == 0) ? 0.16f : -0.08f) * _scale,
                WaveFreq = 2.6f + i * 0.45f,
                WavePhase = i * 1.45f,
                Palette = pal
            });
        }

        // Dense billboarded non-additive toxic smoke streaming along the breath cone
        for (int s = 0; s < 2; s++)
        {
            Color startCol = s == 0 ? SmokeChartreuse : SmokeBruisedPurple;
            Color endCol = s == 0 ? SmokeBruisedPurple : SmokeChartreuse;
            CpuParticles3D coneSmoke = VfxPrimitives.CreateContinuousParticles(
                count: 28,
                lifetime: 0.85f,
                speedMin: 2.2f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.36f * _scale,
                scaleMax: 0.78f * _scale,
                startColor: startCol,
                endColor: endCol,
                gravity: new Vector3(0.0f, 0.25f * _scale, 0.0f),
                direction: _coneDir,
                spread: 34.0f,
                starSprite: false,
                additive: false);
            ApplySmokeTexture(coneSmoke);
            coneSmoke.Position = _mouthOrigin + _coneDir * (0.25f * _scale);
            coneSmoke.Emitting = false;
            AddChild(coneSmoke);
            _coneSmokeEmitters.Add(coneSmoke);
        }
    }

    private void SetupPoolsAndMiasma()
    {
        for (int i = 0; i < _impactTiles.Count; i++)
        {
            Vector3 tilePos = _impactTiles[i];
            float poolRadius = (i == 0 ? 1.55f : 1.12f) * _scale;
            VfxPalette poolPal = i % 2 == 0 ? ChartreusePalette : BruisedPurplePalette;
            MeshInstance3D pool = VfxPrimitives.CreateGroundMark(
                poolRadius,
                poolPal,
                patternType: 3,
                emission: 1.25f);
            pool.Position = tilePos + new Vector3(0.0f, 0.048f, 0.0f);
            VfxPrimitives.SetShaderParam(pool, "fade", 0.0f);
            pool.Visible = false;
            AddChild(pool);
            _toxicPools.Add(pool);

            // Dense non-additive chartreuse & bruised-purple billboarded smoke clouds per tile
            for (int c = 0; c < 2; c++)
            {
                Color startCol = (i + c) % 2 == 0 ? SmokeChartreuse : SmokeBruisedPurple;
                Color endCol = (i + c) % 2 == 0 ? SmokeBruisedPurple : SmokeChartreuse;
                CpuParticles3D tileSmoke = VfxPrimitives.CreateContinuousParticles(
                    count: 20,
                    lifetime: 0.95f,
                    speedMin: 0.35f * _scale,
                    speedMax: 1.05f * _scale,
                    scaleMin: 0.36f * _scale,
                    scaleMax: 0.76f * _scale,
                    startColor: startCol,
                    endColor: endCol,
                    gravity: new Vector3(0.0f, 0.32f * _scale, 0.0f),
                    direction: Vector3.Up,
                    spread: 135.0f,
                    starSprite: false,
                    additive: false);
                ApplySmokeTexture(tileSmoke);
                tileSmoke.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
                tileSmoke.EmissionSphereRadius = 0.65f * _scale;
                tileSmoke.Position = tilePos + new Vector3(0.0f, 0.42f * _scale, 0.0f);
                tileSmoke.Emitting = false;
                AddChild(tileSmoke);
                _tileSmokeEmitters.Add(tileSmoke);
            }
        }

        // At most 4 heavily displaced vfx_energy_scroll miasma wisps
        for (int w = 0; w < MiasmaWispCount; w++)
        {
            Vector3 anchor = _impactTiles[w % _impactTiles.Count];
            int seed = w * 19 + 7;
            VfxPalette wispPal = StatusPalettes[w % StatusPalettes.Length];
            float angle = (w / (float)MiasmaWispCount) * Mathf.Tau + 0.4f;
            float radial = (w == 0 ? 0.18f : 0.42f) * _scale;
            Vector3 basePos = anchor + new Vector3(
                Mathf.Cos(angle) * radial,
                (0.45f + 0.25f * VfxKit.Hash(seed, 19, 7)) * _scale,
                Mathf.Sin(angle) * radial);

            MeshInstance3D wisp = VfxPrimitives.CreateEnergySphere(
                0.56f * _scale,
                wispPal,
                emission: 1.05f,
                displaceAmp: 0.22f);
            VfxPrimitives.SetShaderParam(wisp, "noise_scale", 3.4f);
            VfxPrimitives.SetShaderParam(wisp, "scroll_speed", new Vector2(0.45f, -0.85f));
            VfxPrimitives.SetShaderParam(wisp, "fresnel_power", 2.2f);
            VfxPrimitives.SetShaderParam(wisp, "hollow_center", 0.78f);
            VfxPrimitives.SetShaderParam(wisp, "dissolve", 0.32f);
            VfxPrimitives.SetShaderParam(wisp, "time_offset", seed * 1.1f);
            VfxPrimitives.SetShaderParam(wisp, "alpha_scale", 0.0f);
            wisp.Position = basePos;
            wisp.Visible = false;
            AddChild(wisp);

            _miasmaWisps.Add(new MiasmaWispSpec
            {
                Mesh = wisp,
                BasePos = basePos,
                Drift = new Vector3(Mathf.Cos(angle) * 0.22f * _scale, 0.42f * _scale, Mathf.Sin(angle) * 0.22f * _scale),
                BaseScale = 0.85f + 0.25f * VfxKit.Hash(seed, 29, 4),
                Delay = 0.05f * w,
                BobPhase = seed * 0.85f
            });
        }
    }

    private void SetupStatusBubblesAndSpores()
    {
        for (int i = 0; i < _impactTiles.Count; i++)
        {
            Vector3 tilePos = _impactTiles[i];
            for (int b = 0; b < BubblesPerTile; b++)
            {
                int seed = i * 31 + b;
                VfxPalette pal = StatusPalettes[(i + b) % StatusPalettes.Length];
                float radius = Mathf.Lerp(0.11f, 0.19f, VfxKit.Hash(seed, 7, 13)) * _scale;
                MeshInstance3D bubble = VfxPrimitives.CreateEnergySphere(
                    radius,
                    pal,
                    emission: 1.15f,
                    displaceAmp: 0.025f * _scale);
                VfxPrimitives.SetShaderParam(bubble, "fresnel_power", 2.4f);
                VfxPrimitives.SetShaderParam(bubble, "hollow_center", 0.85f);
                VfxPrimitives.SetShaderParam(bubble, "alpha_scale", 0.0f);
                bubble.Visible = false;
                AddChild(bubble);

                _statusBubbles.Add(new StatusBubbleSpec
                {
                    Mesh = bubble,
                    AnchorPos = tilePos,
                    RadialOffset = (0.28f + 0.62f * VfxKit.Hash(seed, 11, 23)) * _scale,
                    Angle = (b / (float)BubblesPerTile) * Mathf.Tau + VfxKit.Hash(seed, 3, 19) * 0.9f,
                    CycleDelay = 0.48f + 0.18f * b + 0.04f * i,
                    RiseHeight = (1.35f + 0.65f * VfxKit.Hash(seed, 43, 5)) * _scale,
                    BaseScale = 0.8f + 0.45f * VfxKit.Hash(seed, 59, 9)
                });
            }

            if (i < 4)
            {
                CpuParticles3D spores = VfxPrimitives.CreateContinuousParticles(
                    count: 14,
                    lifetime: 0.85f,
                    speedMin: 0.45f * _scale,
                    speedMax: 1.25f * _scale,
                    scaleMin: 0.05f * _scale,
                    scaleMax: 0.12f * _scale,
                    startColor: i % 2 == 0 ? ChartreusePalette.Core : BruisedPurplePalette.Core,
                    endColor: i % 2 == 0 ? BruisedPurplePalette.Primary : ChartreusePalette.Secondary,
                    gravity: new Vector3(0.0f, 0.95f * _scale, 0.0f),
                    direction: Vector3.Up,
                    spread: 48.0f,
                    starSprite: true,
                    additive: true);
                spores.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
                spores.EmissionSphereRadius = 0.65f * _scale;
                spores.Position = tilePos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
                spores.Emitting = false;
                AddChild(spores);
                _tileSpores.Add(spores);
            }
        }
    }

    private void UpdateConeBreath(float t)
    {
        float coneEnvelope = VfxKit.Span(t, 0.0f, 1.85f, 0.22f);
        float extendU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
        float liftFade = 1.0f - VfxKit.SmoothStep(1.55f, 1.85f, t);

        for (int i = 0; i < _coneRibbons.Count; i++)
        {
            ConeRibbonSpec spec = _coneRibbons[i];
            if (coneEnvelope <= 0.01f || extendU <= 0.01f)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            spec.Mesh.Visible = true;
            float cosA = Mathf.Cos(spec.YawAngleRad);
            float sinA = Mathf.Sin(spec.YawAngleRad);
            Vector3 rayDir = (_coneDir * cosA + _coneRight * sinA).Normalized();
            Vector3 raySide = VfxKit.HorizontalPerpendicular(rayDir);

            for (int s = 0; s < RibbonSampleCount; s++)
            {
                float u = s / (float)(RibbonSampleCount - 1);
                float dist = u * _coneLength * extendU;
                float wave = Mathf.Sin(u * 7.5f - t * spec.WaveFreq * Mathf.Tau + spec.WavePhase);
                float sway = wave * (0.08f + 0.32f * u) * _scale;
                float rise = (0.12f * u + 0.14f * Mathf.Cos(u * 5.0f - t * 6.0f + spec.WavePhase) * u) * _scale;
                float dissolveLift = (1.0f - liftFade) * 0.65f * _scale * u;

                _ribbonBuffer[s] = _mouthOrigin
                    + rayDir * dist
                    + raySide * sway
                    + Vector3.Up * (spec.ElevationOffset * u + rise + dissolveLift);
            }

            float wStart = 0.16f * _scale * coneEnvelope;
            float wEnd = 0.72f * _scale * coneEnvelope;
            VfxPrimitives.UpdateRibbon(spec.Mesh, _ribbonBuffer, wStart, wEnd);
            VfxPrimitives.SetShaderParam(spec.Mesh, "alpha_scale", 0.45f * coneEnvelope);
            VfxPrimitives.SetShaderParam(spec.Mesh, "emission_strength", 1.15f * coneEnvelope);
        }

        bool emitConeSmoke = t >= 0.04f && t <= 1.60f;
        for (int s = 0; s < _coneSmokeEmitters.Count; s++)
        {
            _coneSmokeEmitters[s].Emitting = emitConeSmoke;
        }
    }

    private void UpdateToxicPools(float t)
    {
        float openU = VfxKit.SmoothStep(0.38f, 0.85f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.70f, 2.30f, t);
        float pulse = 0.92f + 0.08f * Mathf.Sin(t * 7.5f);

        for (int i = 0; i < _toxicPools.Count; i++)
        {
            MeshInstance3D pool = _toxicPools[i];
            float visibility = openU * fadeOut;
            pool.Visible = visibility > 0.01f;
            if (!pool.Visible)
            {
                continue;
            }

            pool.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.05f, openU);
            VfxPrimitives.SetShaderParam(pool, "progress", openU);
            VfxPrimitives.SetShaderParam(pool, "fade", fadeOut * pulse);
            VfxPrimitives.SetShaderParam(pool, "emission_strength", 1.25f * fadeOut * pulse);
        }
    }

    private void UpdateMiasmaWispsAndSmoke(float t)
    {
        bool emitTileSmoke = t >= 0.42f && t <= 1.85f;
        for (int i = 0; i < _tileSmokeEmitters.Count; i++)
        {
            _tileSmokeEmitters[i].Emitting = emitTileSmoke;
        }

        float liftU = VfxKit.SmoothStep(1.68f, 2.32f, t);
        float dissolve = Mathf.Lerp(0.32f, 1.0f, liftU);

        for (int i = 0; i < _miasmaWisps.Count; i++)
        {
            MiasmaWispSpec spec = _miasmaWisps[i];
            float startTime = 0.42f + spec.Delay;
            if (t < startTime || dissolve >= 0.995f)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            float enterU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - startTime) / 0.42f));
            float phase1To2 = VfxKit.SmoothStep(startTime, 1.70f, t);

            float bob = Mathf.Sin(t * 4.2f + spec.BobPhase) * 0.12f * _scale;
            spec.Mesh.Visible = true;
            spec.Mesh.Position = spec.BasePos
                + spec.Drift * (phase1To2 + liftU * 0.9f)
                + new Vector3(0.0f, bob + liftU * 0.75f * _scale, 0.0f);

            float currentScale = spec.BaseScale * Mathf.Max(0.05f, enterU) * (1.0f + 0.18f * liftU);
            spec.Mesh.Scale = Vector3.One * currentScale;

            float alpha = 0.42f * VfxKit.Clamp01((t - startTime) / 0.20f) * (1.0f - liftU);
            VfxPrimitives.SetShaderParam(spec.Mesh, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(spec.Mesh, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(spec.Mesh, "emission_strength", 1.05f * (1.0f - liftU * 0.4f));
        }
    }

    private void UpdateStatusBubbles(float t)
    {
        float phaseFade = 1.0f - VfxKit.SmoothStep(1.75f, 2.32f, t);

        for (int i = 0; i < _statusBubbles.Count; i++)
        {
            StatusBubbleSpec spec = _statusBubbles[i];
            if (t < spec.CycleDelay || phaseFade <= 0.01f)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            float age = t - spec.CycleDelay;
            const float cycleDur = 0.85f;
            float u = (age % cycleDur) / cycleDur;
            float popFade = VfxKit.Span(u, 0.0f, 1.0f, 0.22f) * phaseFade;

            float wobbleAngle = spec.Angle + u * 1.4f + Mathf.Sin(t * 4.0f + i) * 0.22f;
            float radius = spec.RadialOffset * (1.0f - 0.15f * u);
            Vector3 offset = new(
                Mathf.Cos(wobbleAngle) * radius,
                (0.14f + spec.RiseHeight * VfxKit.EaseOutQuad(u)) * _scale,
                Mathf.Sin(wobbleAngle) * radius);

            spec.Mesh.Visible = popFade > 0.01f;
            spec.Mesh.Position = spec.AnchorPos + offset;
            float scalePulse = spec.BaseScale * Mathf.Lerp(0.45f, 1.25f, u);
            spec.Mesh.Scale = Vector3.One * scalePulse;

            VfxPrimitives.SetShaderParam(spec.Mesh, "alpha_scale", 0.40f * popFade);
            VfxPrimitives.SetShaderParam(spec.Mesh, "dissolve", VfxKit.SmoothStep(0.75f, 1.0f, u));
            VfxPrimitives.SetShaderParam(spec.Mesh, "emission_strength", 1.15f * popFade);
        }
    }

    private void UpdateSporesAndLight(float t)
    {
        bool emitSpores = t >= 0.45f && t <= 1.72f;
        for (int i = 0; i < _tileSpores.Count; i++)
        {
            _tileSpores[i].Emitting = emitSpores;
        }

        if (_miasmaLight is not null)
        {
            float baseGlow = 0.90f * VfxKit.Span(t, 0.10f, 2.20f, 0.35f);
            float impactFlash = 0.75f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.32f);
            float tintMix = 0.5f + 0.5f * Mathf.Sin(t * 5.2f);
            _miasmaLight.LightColor = ChartreusePalette.LightColor.Lerp(BruisedPurplePalette.LightColor, tintMix * 0.55f);
            _miasmaLight.LightEnergy = Mathf.Min(1.1f, baseGlow + impactFlash);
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
