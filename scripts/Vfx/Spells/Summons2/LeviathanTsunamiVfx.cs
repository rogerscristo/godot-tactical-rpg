using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Leviathan Summon — Tidal Wave VFX:
/// expands deep sapphire water ripples and a swirling aquatic portal beneath the target while
/// an undulating Azure Sea-Serpent with a crystalline crest weaves skyward, plunges into a
/// colossal foaming cyan-sapphire tidal wave and towering translucent water spouts across
/// affected tiles, then crashes into widening serene ripples.
/// </summary>
[VfxSpell("leviathan_tsunami")]
public partial class LeviathanTsunamiVfx : VfxBaseEffect
{
    private const int SerpentSamples = 24;
    private const int WaveCrestCount = 4;
    private const int WaveCrestSamples = 18;
    private const int ShockRingCount = 3;
    private const int MaxSpoutTiles = 4;

    private const float SerpentRiseEnd = 0.85f;
    private const float SerpentDiveEnd = 1.75f;
    private const float SurgeStart = 0.75f;
    private const float CrashStart = 1.95f;

    private static readonly VfxPalette AbyssalOceanPalette = new(
        Core: new Color(0.92f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.14f, 0.74f, 0.98f, 1.0f),
        Secondary: new Color(0.04f, 0.24f, 0.66f, 1.0f),
        DarkAccent: new Color(0.02f, 0.08f, 0.24f, 1.0f),
        LightColor: new Color(0.32f, 0.86f, 1.00f, 1.0f));

    private static readonly VfxPalette SeaFoamPalette = new(
        Core: new Color(0.98f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.46f, 0.92f, 1.00f, 1.0f),
        Secondary: new Color(0.08f, 0.42f, 0.84f, 1.0f),
        DarkAccent: new Color(0.03f, 0.12f, 0.30f, 1.0f),
        LightColor: new Color(0.68f, 0.96f, 1.00f, 1.0f));

    private static readonly VfxPalette SerpentCrestPalette = new(
        Core: new Color(0.88f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.16f, 0.84f, 0.96f, 1.0f),
        Secondary: new Color(0.04f, 0.20f, 0.60f, 1.0f),
        DarkAccent: new Color(0.02f, 0.07f, 0.22f, 1.0f),
        LightColor: new Color(0.44f, 0.92f, 1.00f, 1.0f));

    private readonly Vector3[] _serpentBodyPoints = new Vector3[SerpentSamples];
    private readonly Vector3[] _serpentSpinePoints = new Vector3[SerpentSamples];
    private readonly Vector3[] _waveCrestBuffer = new Vector3[WaveCrestSamples];

    private readonly List<RippleTile> _rippleTiles = new();
    private readonly List<WaterSpout> _spouts = new();
    private readonly List<WaveCrest> _waveCrests = new();
    private readonly MeshInstance3D[] _foamRings = new MeshInstance3D[ShockRingCount];

    private float _scale;
    private float _maxArenaRadius;
    private Vector3 _waveForward;
    private Vector3 _waveRight;

    private MeshInstance3D? _portalSeal;
    private MeshInstance3D? _portalVortex;
    private MeshInstance3D? _serpentBodyRibbon;
    private MeshInstance3D? _serpentDorsalRibbon;
    private Node3D? _serpentHeadRoot;
    private Material? _serpentCrystalMat;
    private CpuParticles3D? _mistParticles;
    private CpuParticles3D? _portalSpray;
    private OmniLight3D? _oceanLight;

    private sealed class RippleTile
    {
        public MeshInstance3D Mark = null!;
        public float Delay;
        public float MaxScale;
    }

    private sealed class WaterSpout
    {
        public MeshInstance3D OuterSpout = null!;
        public MeshInstance3D InnerCore = null!;
        public Vector3 BasePos;
        public float BaseHeight;
        public float Delay;
        public bool IsCenter;
    }

    private sealed class WaveCrest
    {
        public MeshInstance3D Ribbon = null!;
        public float LaneOffset;
        public float Reach;
        public float PeakHeight;
        public float Delay;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 waveDelta = Context.TargetPos - Context.CasterPos;
        waveDelta.Y = 0.0f;
        _waveForward = waveDelta.LengthSquared() > 1e-4f ? waveDelta.Normalized() : Vector3.Forward;
        _waveRight = VfxKit.HorizontalPerpendicular(_waveForward);
        _rippleTiles.Clear();
        _spouts.Clear();
        _waveCrests.Clear();

        ComputeMaxArenaRadius();
        SetupRipplesAndPortal();
        SetupSeaSerpent();
        SetupWaveCrestsAndSpouts();
        SetupFoamRingsAndParticles();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.46f, 0.36f, -2.6f);

        // Sparkling sea-mist and spray explosion at center
        CpuParticles3D mainSpray = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.85f,
            speedMin: 2.8f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: SeaFoamPalette.Core,
            endColor: AbyssalOceanPalette.Primary,
            gravity: new Vector3(0.0f, -5.8f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        mainSpray.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        AddChild(mainSpray);

        Color mistStart = new(SeaFoamPalette.Core.R, SeaFoamPalette.Core.G, SeaFoamPalette.Core.B, 0.44f);
        Color mistEnd = new(AbyssalOceanPalette.Primary.R, AbyssalOceanPalette.Primary.G, AbyssalOceanPalette.Primary.B, 0.0f);
        CpuParticles3D foamMist = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.90f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: mistStart,
            endColor: mistEnd,
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(foamMist);
        foamMist.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(foamMist);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, MaxSpoutTiles);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSplash = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.68f,
                speedMin: 1.6f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: SeaFoamPalette.Core,
                endColor: AbyssalOceanPalette.Primary,
                gravity: new Vector3(0.0f, -5.2f, 0.0f),
                spread: 130.0f,
                starSprite: true,
                additive: true);
            tileSplash.Position = points[i] + Vector3.Up * (0.45f * _scale);
            AddChild(tileSplash);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateRipplesAndPortal(t);
        UpdateSeaSerpent(t);
        UpdateWaveCrests(t);
        UpdateWaterSpouts(t);
        UpdateFoamRings(t);
        UpdateParticlesAndLight(t);
    }

    private void ComputeMaxArenaRadius()
    {
        float maxDist = 3.6f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = Context.TargetPos.DistanceTo(points[i]);
            if (d > maxDist)
            {
                maxDist = d + 1.0f * _scale;
            }
        }

        _maxArenaRadius = maxDist;
    }

    private void SetupRipplesAndPortal()
    {
        // Primary deep sapphire water ripple mark (patternType = 4)
        MeshInstance3D mainRipple = VfxPrimitives.CreateGroundMark(3.4f * _scale, AbyssalOceanPalette, patternType: 4, emission: 1.55f);
        mainRipple.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(mainRipple, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(mainRipple, "fade", 1.0f);
        AddChild(mainRipple);
        _rippleTiles.Add(new RippleTile
        {
            Mark = mainRipple,
            Delay = 0.0f,
            MaxScale = 1.28f
        });

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, MaxSpoutTiles);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D tileRipple = VfxPrimitives.CreateGroundMark(1.45f * _scale, AbyssalOceanPalette, patternType: 4, emission: 1.45f);
            tileRipple.Position = points[i] + new Vector3(0.0f, 0.04f, 0.0f);
            VfxPrimitives.SetShaderParam(tileRipple, "progress", 0.0f);
            VfxPrimitives.SetShaderParam(tileRipple, "fade", 1.0f);
            AddChild(tileRipple);
            _rippleTiles.Add(new RippleTile
            {
                Mark = tileRipple,
                Delay = 0.14f + i * 0.035f,
                MaxScale = 1.15f
            });
        }

        // Swirling aquatic summoning portal
        _portalSeal = VfxPrimitives.CreateRuneSeal(2.35f * _scale, AbyssalOceanPalette, starPoints: 6, spinSpeed: 1.15f, emission: 1.75f);
        _portalSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_portalSeal, "progress", 0.0f);
        AddChild(_portalSeal);

        _portalVortex = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.95f * _scale,
            bottomRadius: 0.75f * _scale,
            height: 1.45f * _scale,
            palette: AbyssalOceanPalette,
            emission: 1.45f,
            scroll: new Vector2(1.4f, -1.8f));
        _portalVortex.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        _portalVortex.Visible = false;
        AddChild(_portalVortex);
    }

    private void SetupSeaSerpent()
    {
        // Primary undulating azure sea-serpent ribbon + darker dorsal spine fin ribbon for 3-value depth
        _serpentBodyRibbon = VfxPrimitives.CreateDynamicRibbon(AbyssalOceanPalette, emission: 1.85f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_serpentBodyRibbon, "core_width", 0.28f);
        VfxPrimitives.SetShaderParam(_serpentBodyRibbon, "scroll_speed", 3.6f);
        _serpentBodyRibbon.Visible = false;
        AddChild(_serpentBodyRibbon);

        _serpentDorsalRibbon = VfxPrimitives.CreateDynamicRibbon(SerpentCrestPalette, emission: 1.50f, jitterAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_serpentDorsalRibbon, "core_width", 0.16f);
        VfxPrimitives.SetShaderParam(_serpentDorsalRibbon, "scroll_speed", 5.2f);
        _serpentDorsalRibbon.Visible = false;
        AddChild(_serpentDorsalRibbon);

        // Sculpted crystalline serpent head + swept crest horns pointing forward along -Z
        _serpentHeadRoot = new Node3D { Visible = false };
        AddChild(_serpentHeadRoot);

        _serpentCrystalMat = VfxPrimitives.CreateCrystalMaterial(SerpentCrestPalette, alpha: 0.94f, emission: 1.65f);

        ArrayMesh snoutMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.24f * _scale, 0.95f * _scale, sides: 6);
        MeshInstance3D snout = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = _serpentCrystalMat,
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0.0f, 0.0f),
            Position = new Vector3(0.0f, 0.0f, 0.25f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _serpentHeadRoot.AddChild(snout);

        ArrayMesh hornMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f * _scale, 0.78f * _scale, sides: 4);
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D crestHorn = new()
            {
                Mesh = hornMesh,
                MaterialOverride = _serpentCrystalMat,
                Position = new Vector3(side * 0.16f * _scale, 0.12f * _scale, 0.14f * _scale),
                Rotation = new Vector3(Mathf.DegToRad(58.0f), side * Mathf.DegToRad(-24.0f), side * Mathf.DegToRad(-18.0f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _serpentHeadRoot.AddChild(crestHorn);
        }

        // Bright aqua forehead crest gem
        MeshInstance3D crestGem = VfxPrimitives.CreateEnergySphere(0.11f * _scale, SeaFoamPalette, emission: 1.95f, displaceAmp: 0.02f);
        crestGem.Position = new Vector3(0.0f, 0.14f * _scale, -0.10f * _scale);
        _serpentHeadRoot.AddChild(crestGem);
    }

    private void SetupWaveCrestsAndSpouts()
    {
        // 4 smooth forward-sweeping curling wave-wall ribbons aligned along (TargetPos - CasterPos).Normalized()
        for (int i = 0; i < WaveCrestCount; i++)
        {
            float laneFrac = (i / (float)(WaveCrestCount - 1)) * 2.0f - 1.0f;
            float laneOffset = laneFrac * 1.75f * _scale;

            VfxPalette crestPal = i % 2 == 0 ? SeaFoamPalette : AbyssalOceanPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(crestPal, emission: 1.35f, jitterAmp: 0.015f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.28f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 3.8f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _waveCrests.Add(new WaveCrest
            {
                Ribbon = ribbon,
                LaneOffset = laneOffset,
                Reach = Mathf.Lerp(2.35f, 2.85f, 1.0f - Mathf.Abs(laneFrac) * 0.5f) * _scale,
                PeakHeight = Mathf.Lerp(1.85f, 2.45f, 1.0f - Mathf.Abs(laneFrac) * 0.6f) * _scale,
                Delay = 0.045f * (i % 2)
            });
        }

        // 4 translucent perimeter water spouts around TargetPos (avoiding central whiteout column)
        List<Vector3> targets = CollectSpoutTargets();
        for (int i = 0; i < targets.Count; i++)
        {
            Vector3 pos = targets[i];
            float height = Mathf.Lerp(2.75f, 3.65f, VfxKit.Hash(i, 41, 13)) * _scale;
            float topR = 0.72f * _scale;
            float botR = 0.40f * _scale;

            MeshInstance3D outerSpout = VfxPrimitives.CreateEnergyCylinder(
                topRadius: topR,
                bottomRadius: botR,
                height: height,
                palette: AbyssalOceanPalette,
                emission: 1.15f,
                scroll: new Vector2(0.55f, -2.8f));
            outerSpout.Position = pos + Vector3.Up * (height * 0.5f);
            VfxPrimitives.SetShaderParam(outerSpout, "hollow_center", 0.72f);
            outerSpout.Visible = false;
            AddChild(outerSpout);

            MeshInstance3D innerCore = VfxPrimitives.CreateEnergyCylinder(
                topRadius: topR * 0.46f,
                bottomRadius: botR * 0.52f,
                height: height * 0.96f,
                palette: SeaFoamPalette,
                emission: 1.15f,
                scroll: new Vector2(-0.45f, -3.9f));
            innerCore.Position = pos + Vector3.Up * (height * 0.48f);
            VfxPrimitives.SetShaderParam(innerCore, "hollow_center", 0.72f);
            innerCore.Visible = false;
            AddChild(innerCore);

            _spouts.Add(new WaterSpout
            {
                OuterSpout = outerSpout,
                InnerCore = innerCore,
                BasePos = pos,
                BaseHeight = height,
                Delay = 0.04f + (i % 4) * 0.045f,
                IsCenter = false
            });
        }
    }

    private void SetupFoamRingsAndParticles()
    {
        for (int i = 0; i < ShockRingCount; i++)
        {
            VfxPalette ringPal = i == 0 ? SeaFoamPalette : AbyssalOceanPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.45f, 1.0f, ringPal, emission: 1.80f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.09f + i * 0.03f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _foamRings[i] = ring;
        }

        _portalSpray = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.72f,
            speedMin: 1.2f * _scale,
            speedMax: 3.1f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: SeaFoamPalette.Core,
            endColor: AbyssalOceanPalette.Primary,
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _portalSpray.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _portalSpray.EmissionRingRadius = 2.0f * _scale;
        _portalSpray.EmissionRingInnerRadius = 0.45f * _scale;
        _portalSpray.Position = Context.TargetPos + Vector3.Up * (0.20f * _scale);
        _portalSpray.Emitting = false;
        AddChild(_portalSpray);

        _mistParticles = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.88f,
            speedMin: 1.1f * _scale,
            speedMax: 2.9f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.60f * _scale,
            startColor: new Color(SeaFoamPalette.Core.R, SeaFoamPalette.Core.G, SeaFoamPalette.Core.B, 0.36f),
            endColor: new Color(AbyssalOceanPalette.Primary.R, AbyssalOceanPalette.Primary.G, AbyssalOceanPalette.Primary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.25f, 0.0f),
            direction: Vector3.Up,
            spread: 155.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_mistParticles);
        _mistParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _mistParticles.EmissionRingRadius = 2.4f * _scale;
        _mistParticles.EmissionRingInnerRadius = 0.4f * _scale;
        _mistParticles.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _mistParticles.Emitting = false;
        AddChild(_mistParticles);

        _oceanLight = VfxPrimitives.CreateDynamicLight(AbyssalOceanPalette.LightColor, energy: 0.0f, range: 13.5f * _scale);
        _oceanLight.Position = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        AddChild(_oceanLight);
    }

    private List<Vector3> CollectSpoutTargets()
    {
        float minDist = 1.6f * _scale;
        List<Vector3> result = new();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count && result.Count < MaxSpoutTiles; i++)
        {
            Vector3 candidate = points[i];
            if (candidate.DistanceTo(Context.TargetPos) < minDist)
            {
                continue;
            }

            bool tooClose = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (result[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                result.Add(candidate);
            }
        }

        // Fill up to 4 well-spaced perimeter spouts around TargetPos
        for (int i = 0; i < 8 && result.Count < MaxSpoutTiles; i++)
        {
            float angle = i * (Mathf.Tau / 8.0f) + 0.4f;
            Vector3 candidate = Context.TargetPos + new Vector3(Mathf.Cos(angle) * 1.95f * _scale, 0.0f, Mathf.Sin(angle) * 1.95f * _scale);
            bool tooClose = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (result[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    private void UpdateRipplesAndPortal(float t)
    {
        float sereneFade = 1.0f - VfxKit.SmoothStep(CrashStart + 0.15f, Duration, t);
        float widenU = VfxKit.SmoothStep(CrashStart, Duration, t);

        for (int i = 0; i < _rippleTiles.Count; i++)
        {
            RippleTile tile = _rippleTiles[i];
            float localT = t - tile.Delay;
            if (localT <= 0.0f || sereneFade <= 0.01f)
            {
                tile.Mark.Visible = false;
                continue;
            }

            float grow = VfxKit.EaseOutCubic(VfxKit.Clamp01(localT / 0.55f));
            float surgePulse = 1.0f + 0.18f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f);
            float scale = Mathf.Lerp(0.45f, tile.MaxScale, grow) * (1.0f + 0.25f * widenU) * surgePulse;

            tile.Mark.Visible = true;
            tile.Mark.Scale = new Vector3(scale, 1.0f, scale);
            VfxPrimitives.SetShaderParam(tile.Mark, "progress", VfxKit.Clamp01(localT / 0.38f));
            VfxPrimitives.SetShaderParam(tile.Mark, "fade", sereneFade);
            VfxPrimitives.SetShaderParam(tile.Mark, "emission_strength", Mathf.Lerp(1.55f, 1.15f, widenU));
            VfxPrimitives.SetShaderParam(tile.Mark, "time_offset", t);
        }

        if (_portalSeal is not null)
        {
            float portalEnv = VfxKit.Span(t, 0.0f, 1.48f, 0.22f);
            _portalSeal.Visible = portalEnv > 0.01f;
            if (_portalSeal.Visible)
            {
                float sealScale = Mathf.Lerp(0.40f, 1.08f, VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.42f)));
                _portalSeal.Scale = new Vector3(sealScale, 1.0f, sealScale);
                _portalSeal.Rotation = new Vector3(0.0f, t * 1.15f, 0.0f);
                VfxPrimitives.SetShaderParam(_portalSeal, "progress", portalEnv);
                VfxPrimitives.SetShaderParam(_portalSeal, "emission_strength", 1.75f * portalEnv);
                VfxPrimitives.SetShaderParam(_portalSeal, "time_offset", t);
            }
        }

        if (_portalVortex is not null)
        {
            float vortexEnv = VfxKit.Span(t, 0.06f, 1.15f, 0.22f);
            _portalVortex.Visible = vortexEnv > 0.01f;
            if (_portalVortex.Visible)
            {
                float s = Mathf.Lerp(0.55f, 1.12f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f)));
                _portalVortex.Scale = new Vector3(s, 0.7f + 0.45f * vortexEnv, s);
                _portalVortex.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
                VfxPrimitives.SetShaderParam(_portalVortex, "alpha_scale", 0.62f * vortexEnv);
                VfxPrimitives.SetShaderParam(_portalVortex, "dissolve", 1.0f - vortexEnv);
                VfxPrimitives.SetShaderParam(_portalVortex, "time_offset", t);
            }
        }
    }

    private void UpdateSeaSerpent(float t)
    {
        if (_serpentBodyRibbon is null || _serpentDorsalRibbon is null || _serpentHeadRoot is null)
        {
            return;
        }

        if (t < 0.04f || t >= SerpentDiveEnd)
        {
            _serpentBodyRibbon.Visible = false;
            _serpentDorsalRibbon.Visible = false;
            _serpentHeadRoot.Visible = false;
            return;
        }

        float emergeU = VfxKit.Clamp01((t - 0.04f) / (SerpentRiseEnd - 0.04f));
        float diveU = VfxKit.SmoothStep(SerpentRiseEnd, SerpentDiveEnd, t);
        float fade = 1.0f - VfxKit.SmoothStep(1.42f, SerpentDiveEnd, t);

        // Head progresses along a coiled upward helix then arcs down into TargetPos
        float headProgress = VfxKit.EaseOutCubic(emergeU) + diveU * 0.42f;
        float tailProgress = Mathf.Max(0.0f, headProgress - 0.56f);

        for (int i = 0; i < SerpentSamples; i++)
        {
            float segU = i / (float)(SerpentSamples - 1);
            float pathT = Mathf.Lerp(tailProgress, headProgress, segU);
            Vector3 p = EvaluateSerpentPath(pathT, t);
            _serpentBodyPoints[i] = p;
            _serpentSpinePoints[i] = p + Vector3.Up * (0.22f * _scale * Mathf.Sin(segU * Mathf.Pi));
        }

        _serpentBodyRibbon.Visible = fade > 0.01f;
        _serpentDorsalRibbon.Visible = fade > 0.01f;
        VfxPrimitives.UpdateRibbon(_serpentBodyRibbon, _serpentBodyPoints, 0.14f * _scale * fade, 0.68f * _scale * fade);
        VfxPrimitives.SetShaderParam(_serpentBodyRibbon, "alpha_scale", 0.90f * fade);
        VfxPrimitives.SetShaderParam(_serpentBodyRibbon, "time_offset", t);

        VfxPrimitives.UpdateRibbon(_serpentDorsalRibbon, _serpentSpinePoints, 0.08f * _scale * fade, 0.34f * _scale * fade);
        VfxPrimitives.SetShaderParam(_serpentDorsalRibbon, "alpha_scale", 0.78f * fade);
        VfxPrimitives.SetShaderParam(_serpentDorsalRibbon, "time_offset", t);

        // Position and orient serpent crystalline head at tip
        Vector3 headPos = _serpentBodyPoints[SerpentSamples - 1];
        Vector3 neckPos = _serpentBodyPoints[SerpentSamples - 2];
        Vector3 fwd = headPos - neckPos;
        fwd = fwd.LengthSquared() > 1e-6f ? fwd.Normalized() : Vector3.Up;
        Vector3 upRef = Mathf.Abs(fwd.Dot(Vector3.Up)) > 0.92f ? Vector3.Forward : Vector3.Up;
        Vector3 right = fwd.Cross(upRef).Normalized();
        Vector3 up = right.Cross(fwd).Normalized();

        _serpentHeadRoot.Visible = fade > 0.02f;
        _serpentHeadRoot.Position = headPos;
        _serpentHeadRoot.Basis = new Basis(right, up, -fwd);
        float headScale = Mathf.Lerp(0.45f, 1.05f, VfxKit.EaseOutBack(VfxKit.Clamp01(emergeU * 2.5f))) * (1.0f - 0.30f * diveU);
        _serpentHeadRoot.Scale = Vector3.One * headScale;

        if (_serpentCrystalMat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("alpha_val", 0.94f * fade);
            sm.SetShaderParameter("dissolve", 1.0f - fade);
        }
    }

    private Vector3 EvaluateSerpentPath(float s, float t)
    {
        // s in [0..1.42]: 0..1 rises in a dramatic weaving helix from the portal; 1..1.42 crests & dives into TargetPos
        if (s <= 1.0f)
        {
            float angle = s * Mathf.Tau * 1.35f - t * 1.6f;
            float radius = Mathf.Lerp(1.65f, 0.95f, s) * _scale * Mathf.Sin(s * Mathf.Pi * 0.85f + 0.15f);
            float height = Mathf.Lerp(-0.25f, 3.45f, VfxKit.EaseOutQuad(s)) * _scale;
            float wave = Mathf.Sin(s * 9.0f - t * 8.0f) * 0.18f * _scale;
            return Context.TargetPos + new Vector3(
                Mathf.Cos(angle) * (radius + wave),
                height,
                Mathf.Sin(angle) * (radius + wave));
        }

        float dive = VfxKit.Clamp01((s - 1.0f) / 0.42f);
        float startAngle = Mathf.Tau * 1.35f - t * 1.6f;
        Vector3 crestPos = Context.TargetPos + new Vector3(
            Mathf.Cos(startAngle) * 0.85f * _scale,
            3.45f * _scale,
            Mathf.Sin(startAngle) * 0.85f * _scale);
        Vector3 apexCtrl = crestPos + Vector3.Up * (0.55f * _scale) - (crestPos - Context.TargetPos) * 0.4f;
        Vector3 plungeEnd = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        return VfxKit.BezierQuad(crestPos, apexCtrl, plungeEnd, VfxKit.EaseInCubic(dive));
    }

    private void UpdateWaveCrests(float t)
    {
        for (int i = 0; i < _waveCrests.Count; i++)
        {
            WaveCrest crest = _waveCrests[i];
            float localT = t - (SurgeStart + crest.Delay);
            float activeDur = 1.32f;
            if (localT <= 0.0f || localT >= activeDur)
            {
                crest.Ribbon.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(localT / activeDur);
            float surge = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.65f));
            float fade = 1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u);
            float sweepOrigin = Mathf.Lerp(-2.35f, -0.35f, u) * _scale;
            float crestPeakH = crest.PeakHeight * (1.0f - 0.30f * VfxKit.SmoothStep(0.60f, 1.0f, u));

            Vector3 laneBase = Context.TargetPos + _waveRight * crest.LaneOffset;
            Vector3 p0 = laneBase + _waveForward * sweepOrigin + Vector3.Up * (0.14f * _scale);
            Vector3 p1 = laneBase + _waveRight * (crest.LaneOffset * 0.06f) + _waveForward * (sweepOrigin + crest.Reach * 0.42f * surge) + Vector3.Up * (crestPeakH * 0.72f);
            Vector3 p2 = laneBase + _waveRight * (crest.LaneOffset * 0.12f) + _waveForward * (sweepOrigin + crest.Reach * 0.85f * surge) + Vector3.Up * (crestPeakH * 1.08f);
            Vector3 p3 = laneBase + _waveRight * (crest.LaneOffset * 0.18f) + _waveForward * (sweepOrigin + crest.Reach * 1.02f * surge) + Vector3.Up * (crestPeakH * 0.48f);

            for (int s = 0; s < WaveCrestSamples; s++)
            {
                float frac = s / (float)(WaveCrestSamples - 1);
                Vector3 pt = VfxKit.BezierCubic(p0, p1, p2, p3, frac);
                float gentleSwell = Mathf.Sin(frac * Mathf.Pi) * 0.12f * _scale * Mathf.Sign(crest.LaneOffset);
                _waveCrestBuffer[s] = pt + _waveRight * gentleSwell;
            }

            crest.Ribbon.Visible = fade > 0.01f;
            VfxPrimitives.UpdateRibbon(crest.Ribbon, _waveCrestBuffer, 0.24f * _scale * fade, 0.58f * _scale * fade);
            VfxPrimitives.SetShaderParam(crest.Ribbon, "alpha_scale", 0.65f * fade);
            VfxPrimitives.SetShaderParam(crest.Ribbon, "time_offset", t);
        }
    }

    private void UpdateWaterSpouts(float t)
    {
        for (int i = 0; i < _spouts.Count; i++)
        {
            WaterSpout spout = _spouts[i];
            float riseStart = SurgeStart + spout.Delay;
            if (t < riseStart || t >= Duration)
            {
                spout.OuterSpout.Visible = false;
                spout.InnerCore.Visible = false;
                continue;
            }

            float riseU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - riseStart) / 0.38f));
            float crashU = VfxKit.SmoothStep(CrashStart, Duration - 0.06f, t);
            float heightScale = Mathf.Max(0.05f, riseU * (1.0f - 0.88f * VfxKit.EaseInCubic(crashU)));
            float radialScale = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - riseStart) / 0.28f)))
                * (1.0f + 0.55f * crashU);
            float alpha = (1.0f - crashU) * VfxKit.Clamp01((t - riseStart) / 0.12f);

            bool show = alpha > 0.01f;
            spout.OuterSpout.Visible = show;
            spout.InnerCore.Visible = show;
            if (!show)
            {
                continue;
            }

            float currentH = spout.BaseHeight * heightScale;
            spout.OuterSpout.Position = spout.BasePos + Vector3.Up * (currentH * 0.5f);
            spout.OuterSpout.Scale = new Vector3(radialScale, heightScale, radialScale);
            spout.OuterSpout.Rotation = new Vector3(0.0f, t * (spout.IsCenter ? 1.8f : -2.2f) + i, 0.0f);
            VfxPrimitives.SetShaderParam(spout.OuterSpout, "alpha_scale", 0.42f * alpha);
            VfxPrimitives.SetShaderParam(spout.OuterSpout, "dissolve", crashU * 0.85f);
            VfxPrimitives.SetShaderParam(spout.OuterSpout, "time_offset", t);

            spout.InnerCore.Position = spout.BasePos + Vector3.Up * (currentH * 0.48f);
            spout.InnerCore.Scale = new Vector3(radialScale * 0.92f, heightScale, radialScale * 0.92f);
            spout.InnerCore.Rotation = new Vector3(0.0f, -t * 2.6f - i, 0.0f);
            VfxPrimitives.SetShaderParam(spout.InnerCore, "alpha_scale", 0.30f * alpha);
            VfxPrimitives.SetShaderParam(spout.InnerCore, "dissolve", crashU * 0.92f);
            VfxPrimitives.SetShaderParam(spout.InnerCore, "time_offset", t);
        }
    }

    private void UpdateFoamRings(float t)
    {
        for (int i = 0; i < ShockRingCount; i++)
        {
            MeshInstance3D ring = _foamRings[i];
            float start = ImpactTime - 0.08f + i * 0.14f;
            float dur = 0.72f + i * 0.10f;
            float age = t - start;

            if (age < 0.0f || age >= dur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / dur);
            float radius = Mathf.Lerp(0.55f * _scale, _maxArenaRadius * (0.95f + i * 0.15f), VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(radius, 1.0f, radius);
            ApplyShockRingAlpha(ring, SeaFoamPalette.Primary, alpha, 1.80f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_portalSpray is not null)
        {
            _portalSpray.Emitting = t >= 0.08f && t <= 1.55f;
        }

        if (_mistParticles is not null)
        {
            _mistParticles.Emitting = t >= SurgeStart && t <= 2.15f;
        }

        if (_oceanLight is not null)
        {
            float portalGlow = VfxKit.Span(t, 0.0f, 1.15f, 0.25f) * 1.15f;
            float tsunamiGlow = VfxKit.Bell(t - ImpactTime, 0.08f, 0.55f) * 1.50f;
            float tailFade = 1.0f - VfxKit.SmoothStep(2.0f, Duration, t);
            _oceanLight.LightEnergy = Mathf.Min(1.5f, (portalGlow + tsunamiGlow) * tailFade);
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

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
