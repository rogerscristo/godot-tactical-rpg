using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Terpsichora (Neferpitou's Crimson Puppeteer) VFX:
/// Phase 1 (0.0-0.60s): spectral crimson-and-bone-white Nen puppeteer halo and tilted crown ring
/// manifest at TargetPos + Up * 3.8m, dropping 6 taut scarlet-white marionette threads straight
/// down to TargetPos while sinister dark-crimson Nen aura wisps swirl around CasterPos.
/// Phase 2 (0.60-1.70s): at 0.80-1.25s (ImpactTime = 0.92f), 3 rapid diagonal beast-claw
/// triple-slashes (3 parallel curved CreateSlashArc marks backed by mix-blended dark-crimson
/// arcs) tear across TargetPos + Up * 1.0m with crimson Nen shock rings, glowing floor claw
/// gashes, and violet-crimson spark bursts.
/// Phase 3 (1.70-2.35s): marionette strings snap upward and the puppeteer halo dissolves cleanly.
/// </summary>
[VfxSpell("terpsichora_puppet")]
public sealed partial class TerpsichoraPuppetVfx : VfxBaseEffect
{
    private const float Phase1End = 0.60f;
    private const float Phase2End = 1.70f;
    private const int ThreadCount = 6;
    private const int ThreadSamples = 10;
    private const int SlashSetCount = 3;
    private const int ClawsPerSet = 3;
    private const int FloorGashCount = 3;

    private static readonly VfxPalette CrimsonBonePalette = new(
        Core: new Color(0.98f, 0.94f, 0.92f, 1.0f),      // Bone white
        Primary: new Color(0.90f, 0.08f, 0.24f, 1.0f),   // Spectral crimson
        Secondary: new Color(0.45f, 0.02f, 0.14f, 1.0f), // Deep blood crimson
        DarkAccent: new Color(0.08f, 0.01f, 0.04f, 1.0f),
        LightColor: new Color(0.95f, 0.18f, 0.34f, 1.0f));

    private static readonly VfxPalette VioletCrimsonPalette = new(
        Core: new Color(0.98f, 0.88f, 0.94f, 1.0f),
        Primary: new Color(0.78f, 0.10f, 0.38f, 1.0f),
        Secondary: new Color(0.38f, 0.03f, 0.26f, 1.0f),
        DarkAccent: new Color(0.07f, 0.01f, 0.06f, 1.0f),
        LightColor: new Color(0.86f, 0.16f, 0.44f, 1.0f));

    private static readonly VfxPalette DarkBackingPalette = new(
        Core: new Color(0.24f, 0.02f, 0.06f, 0.92f),
        Primary: new Color(0.20f, 0.01f, 0.05f, 0.88f),
        Secondary: new Color(0.10f, 0.01f, 0.03f, 0.65f),
        DarkAccent: new Color(0.04f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(0.30f, 0.02f, 0.06f, 1.0f));

    private sealed class ThreadSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float Angle { get; init; }
        public required Vector3 TargetAnchorOffset { get; init; }
        public required float PhaseSeed { get; init; }
    }

    private sealed class ClawArcSpec
    {
        public required MeshInstance3D BrightArc { get; init; }
        public required MeshInstance3D DarkBackingArc { get; init; }
        public required StandardMaterial3D DarkBackingMat { get; init; }
        public required float StartTime { get; init; }
        public required float DurationSec { get; init; }
    }

    private sealed class SlashSetSpec
    {
        public required Node3D Pivot { get; init; }
        public required Vector3 EulerTilt { get; init; }
        public required float StartTime { get; init; }
        public required float DurationSec { get; init; }
        public required List<ClawArcSpec> Claws { get; init; }
    }

    private sealed class TileRingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float StartTime { get; init; }
        public required float MaxScale { get; init; }
    }

    private readonly List<ThreadSpec> _threads = new();
    private readonly List<SlashSetSpec> _slashSets = new();
    private readonly List<TileRingSlot> _shockRings = new();
    private readonly List<MeshInstance3D> _floorGashes = new();
    private readonly Vector3[] _threadBuffer = new Vector3[ThreadSamples];
    private readonly Vector3[] _gashBuffer = new Vector3[6];

    private float _scale;
    private Vector3 _targetPos;
    private Vector3 _casterPos;
    private Vector3 _haloCenter;
    private Vector3 _slashCenter;
    private float _aimYaw;

    private Node3D? _haloRoot;
    private MeshInstance3D? _haloSeal;
    private MeshInstance3D? _haloCrownRing;
    private MeshInstance3D? _casterAuraOuter;
    private MeshInstance3D? _casterAuraInner;
    private MeshInstance3D? _casterGroundMark;
    private MeshInstance3D? _targetGroundMark;

    private CpuParticles3D? _casterNenWisps;
    private CpuParticles3D? _haloMotes;
    private OmniLight3D? _haloLight;
    private OmniLight3D? _slashLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _targetPos = Context.TargetPos;
        _casterPos = Context.CasterPos;
        _haloCenter = _targetPos + Vector3.Up * (3.80f * _scale);
        _slashCenter = _targetPos + Vector3.Up * (1.00f * _scale);

        Vector3 toTarget = _targetPos - _casterPos;
        Vector3 flatDir = new Vector3(toTarget.X, 0.0f, toTarget.Z);
        _aimYaw = flatDir.LengthSquared() > 1e-4f ? Mathf.Atan2(flatDir.X, flatDir.Z) : 0.0f;

        SetupPuppeteerHaloAndThreads();
        SetupCasterNenAura();
        SetupBeastClawSlashes();
        SetupShockRingsAndGashes();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.40f, 0.30f, -2.2f);

        CpuParticles3D crimsonSparks = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.72f,
            speedMin: 3.0f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: CrimsonBonePalette.Core,
            endColor: VioletCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        crimsonSparks.Position = _slashCenter;
        AddChild(crimsonSparks);

        CpuParticles3D darkNenMist = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.85f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.48f * _scale,
            startColor: new Color(0.28f, 0.02f, 0.08f, 0.88f),
            endColor: new Color(0.10f, 0.01f, 0.04f, 0.0f),
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        darkNenMist.Position = _slashCenter;
        AddChild(darkNenMist);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePuppeteerHaloAndThreads(t);
        UpdateCasterNenAura(t);
        UpdateBeastClawSlashes(t);
        UpdateShockRingsAndGashes(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupPuppeteerHaloAndThreads()
    {
        _haloRoot = new Node3D
        {
            Position = _haloCenter
        };
        AddChild(_haloRoot);

        _haloSeal = VfxPrimitives.CreateRuneSeal(
            radius: 1.05f * _scale,
            CrimsonBonePalette,
            starPoints: 6,
            spinSpeed: 1.2f,
            emission: 1.8f);
        _haloSeal.Position = Vector3.Zero;
        VfxPrimitives.SetShaderParam(_haloSeal, "ring_count", 2.0f);
        _haloRoot.AddChild(_haloSeal);

        _haloCrownRing = VfxPrimitives.CreateTorusRing(
            radius: 0.96f * _scale,
            tubeRadius: 0.045f * _scale,
            CrimsonBonePalette,
            emission: 1.72f);
        _haloCrownRing.Position = Vector3.Up * (0.08f * _scale);
        _haloCrownRing.Rotation = new Vector3(Mathf.DegToRad(12.0f), 0.0f, Mathf.DegToRad(-8.0f));
        _haloRoot.AddChild(_haloCrownRing);

        _threads.Clear();
        for (int i = 0; i < ThreadCount; i++)
        {
            float angle = (i / (float)ThreadCount) * Mathf.Tau + 0.25f;
            float targetRadius = (0.28f + 0.22f * (i % 2)) * _scale;
            float targetY = (0.60f + 0.55f * VfxKit.Hash(i, 19, 41)) * _scale;

            MeshInstance3D threadRibbon = VfxPrimitives.CreateDynamicRibbon(
                CrimsonBonePalette,
                emission: 2.0f,
                jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(threadRibbon, "core_width", 0.42f);
            VfxPrimitives.SetShaderParam(threadRibbon, "fade_ends", 0.04f);
            VfxPrimitives.SetShaderParam(threadRibbon, "scroll_speed", 6.0f);
            AddChild(threadRibbon);

            _threads.Add(new ThreadSpec
            {
                Ribbon = threadRibbon,
                Angle = angle,
                TargetAnchorOffset = new Vector3(
                    Mathf.Cos(angle) * targetRadius,
                    targetY,
                    Mathf.Sin(angle) * targetRadius),
                PhaseSeed = i * 1.13f
            });
        }
    }

    private void SetupCasterNenAura()
    {
        _casterAuraOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.72f * _scale,
            bottomRadius: 0.96f * _scale,
            height: 2.10f * _scale,
            VioletCrimsonPalette,
            emission: 1.65f,
            scroll: new Vector2(1.2f, -2.2f));
        VfxPrimitives.SetShaderParam(_casterAuraOuter, "hollow_center", 0.85f);
        _casterAuraOuter.Position = _casterPos + Vector3.Up * (1.05f * _scale);
        AddChild(_casterAuraOuter);

        _casterAuraInner = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.48f * _scale,
            bottomRadius: 0.62f * _scale,
            height: 1.65f * _scale,
            CrimsonBonePalette,
            emission: 1.75f,
            scroll: new Vector2(-1.4f, -2.8f));
        VfxPrimitives.SetShaderParam(_casterAuraInner, "hollow_center", 0.85f);
        _casterAuraInner.Position = _casterPos + Vector3.Up * (0.825f * _scale);
        AddChild(_casterAuraInner);

        _casterGroundMark = VfxPrimitives.CreateGroundMark(
            1.15f * _scale,
            VioletCrimsonPalette,
            patternType: 5,
            emission: 1.5f);
        _casterGroundMark.Position = _casterPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_casterGroundMark);

        _targetGroundMark = VfxPrimitives.CreateGroundMark(
            1.45f * _scale,
            CrimsonBonePalette,
            patternType: 5,
            emission: 1.6f);
        _targetGroundMark.Position = _targetPos + new Vector3(0.0f, 0.042f, 0.0f);
        AddChild(_targetGroundMark);
    }

    private void SetupBeastClawSlashes()
    {
        _slashSets.Clear();

        // 3 rapid diagonal beast-claw triple-slashes (each set has 3 parallel claw arcs + dark Mix backing arcs)
        Vector3[] setTilts =
        {
            new(Mathf.DegToRad(34.0f), _aimYaw + Mathf.DegToRad(-28.0f), Mathf.DegToRad(-42.0f)),
            new(Mathf.DegToRad(-32.0f), _aimYaw + Mathf.DegToRad(32.0f), Mathf.DegToRad(44.0f)),
            new(Mathf.DegToRad(24.0f), _aimYaw + Mathf.DegToRad(88.0f), Mathf.DegToRad(-36.0f))
        };
        float[] setStartTimes = { 0.78f, 0.88f, 0.98f };

        for (int s = 0; s < SlashSetCount; s++)
        {
            Node3D setPivot = new()
            {
                Position = _slashCenter,
                Rotation = setTilts[s],
                Visible = false
            };
            AddChild(setPivot);

            List<ClawArcSpec> claws = new();
            for (int c = 0; c < ClawsPerSet; c++)
            {
                float laneOffset = (c - 1) * 0.24f * _scale;
                float arcRadius = (1.35f + (c == 1 ? 0.08f : 0.0f)) * _scale;
                float arcThickness = (c == 1 ? 0.30f : 0.23f) * _scale;

                // Mix-blended dark-crimson backing arc for crisp silhouette contrast
                MeshInstance3D backingArc = VfxPrimitives.CreateSlashArc(
                    radius: arcRadius,
                    arcAngleDeg: 146.0f,
                    thickness: arcThickness * 1.45f,
                    DarkBackingPalette,
                    emission: 1.0f);
                StandardMaterial3D darkMat = new()
                {
                    AlbedoColor = Colors.White,
                    EmissionEnabled = true,
                    Emission = new Color(0.32f, 0.02f, 0.06f, 1.0f),
                    EmissionEnergyMultiplier = 0.65f,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
                    VertexColorUseAsAlbedo = true
                };
                backingArc.MaterialOverride = darkMat;
                backingArc.Position = new Vector3(0.0f, laneOffset, 0.02f * _scale);
                setPivot.AddChild(backingArc);

                // Razor-sharp additive crimson-bone claw arc
                MeshInstance3D brightArc = VfxPrimitives.CreateSlashArc(
                    radius: arcRadius,
                    arcAngleDeg: 142.0f,
                    thickness: arcThickness,
                    c == 1 ? CrimsonBonePalette : VioletCrimsonPalette,
                    emission: c == 1 ? 2.25f : 1.80f);
                VfxPrimitives.SetShaderParam(brightArc, "trail_length", 0.72f);
                VfxPrimitives.SetShaderParam(brightArc, "noise_scale", 7.5f);
                brightArc.Position = new Vector3(0.0f, laneOffset, 0.0f);
                setPivot.AddChild(brightArc);

                claws.Add(new ClawArcSpec
                {
                    BrightArc = brightArc,
                    DarkBackingArc = backingArc,
                    DarkBackingMat = darkMat,
                    StartTime = setStartTimes[s] + c * 0.018f,
                    DurationSec = 0.44f
                });
            }

            _slashSets.Add(new SlashSetSpec
            {
                Pivot = setPivot,
                EulerTilt = setTilts[s],
                StartTime = setStartTimes[s],
                DurationSec = 0.46f,
                Claws = claws
            });
        }
    }

    private void SetupShockRingsAndGashes()
    {
        _shockRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int ringCap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < ringCap; i++)
        {
            float baseInner = 0.25f * _scale;
            float baseOuter = 0.52f * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                baseInner,
                baseOuter,
                CrimsonBonePalette,
                emission: 1.78f);
            StandardMaterial3D? mat = ring.MaterialOverride as StandardMaterial3D;
            ring.Position = impactPoints[i] + new Vector3(0.0f, 0.07f * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            bool isMain = impactPoints[i].DistanceSquaredTo(_targetPos) < 0.04f;
            _shockRings.Add(new TileRingSlot
            {
                Ring = ring,
                Material = mat!,
                StartTime = ImpactTime - 0.04f + (isMain ? 0.0f : 0.08f + i * 0.03f),
                MaxScale = (isMain ? 3.8f : 2.1f) * _scale / baseOuter
            });
        }

        // 3 parallel glowing crimson floor claw gashes across TargetPos
        _floorGashes.Clear();
        Vector3 slashDir = new Vector3(Mathf.Cos(_aimYaw + 0.55f), 0.0f, -Mathf.Sin(_aimYaw + 0.55f)).Normalized();
        Vector3 slashPerp = VfxKit.HorizontalPerpendicular(slashDir);
        for (int i = 0; i < FloorGashCount; i++)
        {
            float lane = (i - 1) * 0.30f * _scale;
            float halfLen = (1.15f - Mathf.Abs(i - 1) * 0.14f) * _scale;

            MeshInstance3D gash = VfxPrimitives.CreateDynamicRibbon(
                CrimsonBonePalette,
                emission: 1.9f,
                jitterAmp: 0.015f);
            VfxPrimitives.SetShaderParam(gash, "core_width", 0.38f);
            VfxPrimitives.SetShaderParam(gash, "fade_ends", 0.18f);
            VfxPrimitives.SetShaderParam(gash, "scroll_speed", 1.8f);
            AddChild(gash);
            _floorGashes.Add(gash);

            for (int p = 0; p < _gashBuffer.Length; p++)
            {
                float u = p / (float)(_gashBuffer.Length - 1);
                float along = Mathf.Lerp(-halfLen, halfLen, u);
                float curve = Mathf.Sin(u * Mathf.Pi) * 0.14f * _scale;
                _gashBuffer[p] = _targetPos
                    + Vector3.Up * (0.055f * _scale)
                    + slashDir * along
                    + slashPerp * (lane + curve);
            }

            VfxPrimitives.UpdateRibbon(gash, _gashBuffer, 0.16f * _scale, 0.14f * _scale);
            gash.Visible = false;
        }
    }

    private void SetupParticlesAndLights()
    {
        _casterNenWisps = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.72f,
            speedMin: 0.8f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: VioletCrimsonPalette.Primary,
            endColor: CrimsonBonePalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 55.0f,
            starSprite: false,
            additive: true);
        _casterNenWisps.Position = _casterPos + Vector3.Up * (0.45f * _scale);
        _casterNenWisps.Emitting = true;
        AddChild(_casterNenWisps);

        _haloMotes = VfxPrimitives.CreateContinuousParticles(
            count: 20,
            lifetime: 0.65f,
            speedMin: 0.4f * _scale,
            speedMax: 1.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: CrimsonBonePalette.Core,
            endColor: CrimsonBonePalette.Primary,
            gravity: new Vector3(0.0f, -0.6f, 0.0f),
            direction: Vector3.Down,
            spread: 95.0f,
            starSprite: true,
            additive: true);
        _haloMotes.Position = _haloCenter;
        _haloMotes.Emitting = true;
        AddChild(_haloMotes);

        _haloLight = VfxPrimitives.CreateDynamicLight(
            CrimsonBonePalette.LightColor,
            energy: 0.0f,
            range: 5.2f * _scale);
        _haloLight.Position = _haloCenter - Vector3.Up * (0.4f * _scale);
        AddChild(_haloLight);

        _slashLight = VfxPrimitives.CreateDynamicLight(
            CrimsonBonePalette.LightColor,
            energy: 0.0f,
            range: 6.0f * _scale);
        _slashLight.Position = _slashCenter;
        AddChild(_slashLight);
    }

    private void UpdatePuppeteerHaloAndThreads(float t)
    {
        float appear = VfxKit.SmoothStep(0.0f, 0.28f, t);
        float dissolve = VfxKit.SmoothStep(Phase2End + 0.18f, Duration, t);
        float haloVis = appear * (1.0f - dissolve);

        if (_haloRoot is not null)
        {
            _haloRoot.Visible = haloVis > 0.01f;
            if (_haloRoot.Visible)
            {
                float hoverY = Mathf.Sin(t * 3.4f) * 0.06f * _scale + dissolve * 0.35f * _scale;
                _haloRoot.Position = _haloCenter + Vector3.Up * hoverY;
                float s = Mathf.Lerp(0.35f, 1.0f, VfxKit.EaseOutBack(appear)) * (1.0f - 0.65f * dissolve);
                _haloRoot.Scale = Vector3.One * s;
            }
        }

        if (_haloSeal is not null)
        {
            VfxPrimitives.SetShaderParam(_haloSeal, "progress", VfxKit.SmoothStep(0.0f, 0.35f, t));
            VfxPrimitives.SetShaderParam(_haloSeal, "emission_strength", 1.8f * haloVis);
        }

        if (_haloCrownRing is not null)
        {
            _haloCrownRing.Rotation = new Vector3(
                Mathf.DegToRad(14.0f) * Mathf.Cos(t * 1.8f),
                t * 1.4f,
                Mathf.DegToRad(10.0f) * Mathf.Sin(t * 1.5f));
            if (_haloCrownRing.MaterialOverride is StandardMaterial3D crownMat)
            {
                Color c = CrimsonBonePalette.Primary;
                crownMat.AlbedoColor = new Color(c.R, c.G, c.B, haloVis);
                crownMat.EmissionEnergyMultiplier = 1.72f * haloVis;
            }
        }

        // Marionette threads drop smoothly in Phase 1, stay taut during slashes, then snap upward in Phase 3
        float dropProgress = VfxKit.SmoothStep(0.10f, 0.52f, t);
        float snapUp = VfxKit.SmoothStep(Phase2End, Phase2End + 0.36f, t);
        float threadAlpha = (1.0f - snapUp) * VfxKit.SmoothStep(0.08f, 0.22f, t);
        float currentHaloRadius = 0.92f * _scale * Mathf.Lerp(0.35f, 1.0f, VfxKit.EaseOutBack(appear)) * (1.0f - 0.65f * dissolve);
        Vector3 haloPos = _haloRoot?.Position ?? _haloCenter;

        for (int i = 0; i < _threads.Count; i++)
        {
            ThreadSpec th = _threads[i];
            bool visible = threadAlpha > 0.01f;
            th.Ribbon.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float orbAngle = th.Angle + t * 0.45f;
            Vector3 topAnchor = haloPos + new Vector3(
                Mathf.Cos(orbAngle) * currentHaloRadius,
                0.0f,
                Mathf.Sin(orbAngle) * currentHaloRadius);

            Vector3 fullBottom = _targetPos + th.TargetAnchorOffset;
            float reachFactor = VfxKit.Clamp01(dropProgress) * (1.0f - VfxKit.EaseInCubic(snapUp));
            Vector3 currentBottom = topAnchor.Lerp(fullBottom, reachFactor);

            // Subtle sinister puppeteer sway while target is bound
            float swayAmp = 0.045f * _scale * (1.0f - snapUp);
            for (int p = 0; p < ThreadSamples; p++)
            {
                float u = p / (float)(ThreadSamples - 1);
                Vector3 pt = topAnchor.Lerp(currentBottom, u);
                float bow = Mathf.Sin(u * Mathf.Pi);
                float wave = Mathf.Sin(t * 14.0f + th.PhaseSeed + u * 4.5f) * swayAmp * bow;
                pt.X += wave;
                pt.Z += Mathf.Cos(t * 11.0f + th.PhaseSeed + u * 3.5f) * swayAmp * 0.6f * bow;
                _threadBuffer[p] = pt;
            }

            VfxPrimitives.SetShaderParam(th.Ribbon, "alpha_scale", threadAlpha);
            VfxPrimitives.UpdateRibbon(th.Ribbon, _threadBuffer, 0.08f * _scale, 0.06f * _scale);
        }
    }

    private void UpdateCasterNenAura(float t)
    {
        float auraSpan = VfxKit.Span(t, 0.0f, Phase2End + 0.15f, 0.18f);
        if (_casterAuraOuter is not null)
        {
            _casterAuraOuter.Visible = auraSpan > 0.01f;
            if (_casterAuraOuter.Visible)
            {
                float pulse = 0.94f + 0.08f * Mathf.Sin(t * 12.0f);
                _casterAuraOuter.Scale = new Vector3(pulse, 0.85f + 0.25f * auraSpan, pulse);
                _casterAuraOuter.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
                VfxPrimitives.SetShaderParam(_casterAuraOuter, "alpha_scale", 0.80f * auraSpan);
            }
        }

        if (_casterAuraInner is not null)
        {
            _casterAuraInner.Visible = auraSpan > 0.01f;
            if (_casterAuraInner.Visible)
            {
                _casterAuraInner.Rotation = new Vector3(0.0f, -t * 3.2f, 0.0f);
                VfxPrimitives.SetShaderParam(_casterAuraInner, "alpha_scale", 0.72f * auraSpan);
            }
        }

        if (_casterGroundMark is not null)
        {
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.15f, t);
            _casterGroundMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_casterGroundMark, "progress", VfxKit.SmoothStep(0.0f, 0.35f, t));
            VfxPrimitives.SetShaderParam(_casterGroundMark, "fade", fade);
        }

        if (_targetGroundMark is not null)
        {
            float prog = VfxKit.SmoothStep(0.15f, ImpactTime + 0.10f, t);
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.10f, Duration, t);
            _targetGroundMark.Visible = prog > 0.01f && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_targetGroundMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_targetGroundMark, "fade", fade);
        }
    }

    private void UpdateBeastClawSlashes(float t)
    {
        for (int s = 0; s < _slashSets.Count; s++)
        {
            SlashSetSpec set = _slashSets[s];
            float setEnd = set.StartTime + set.DurationSec + 0.08f;
            bool anyVisible = t >= set.StartTime && t <= setEnd;
            set.Pivot.Visible = anyVisible;
            if (!anyVisible)
            {
                continue;
            }

            float setAge = VfxKit.Clamp01((t - set.StartTime) / set.DurationSec);
            float scalePulse = Mathf.Lerp(0.88f, 1.08f, VfxKit.EaseOutCubic(setAge));
            set.Pivot.Scale = Vector3.One * scalePulse;

            for (int c = 0; c < set.Claws.Count; c++)
            {
                ClawArcSpec claw = set.Claws[c];
                float u = (t - claw.StartTime) / claw.DurationSec;
                bool active = u >= 0.0f && u <= 1.0f;
                claw.BrightArc.Visible = active;
                claw.DarkBackingArc.Visible = active;
                if (!active)
                {
                    continue;
                }

                float sweep = VfxKit.EaseOutQuad(Mathf.Min(u * 1.35f, 1.0f));
                float fadeOut = 1.0f - VfxKit.SmoothStep(0.48f, 1.0f, u);
                float rotY = Mathf.Lerp(-0.35f, 0.35f, sweep);

                claw.BrightArc.Rotation = new Vector3(0.0f, rotY, 0.0f);
                claw.DarkBackingArc.Rotation = new Vector3(0.0f, rotY, 0.0f);

                VfxPrimitives.SetShaderParam(claw.BrightArc, "progress", sweep);
                VfxPrimitives.SetShaderParam(claw.BrightArc, "alpha_scale", fadeOut);

                claw.DarkBackingMat.AlbedoColor = new Color(1.0f, 1.0f, 1.0f, 0.90f * fadeOut);
                claw.DarkBackingMat.EmissionEnergyMultiplier = 0.65f * fadeOut;
            }
        }
    }

    private void UpdateShockRingsAndGashes(float t)
    {
        for (int i = 0; i < _shockRings.Count; i++)
        {
            TileRingSlot slot = _shockRings[i];
            float u = (t - slot.StartTime) / 0.56f;
            bool visible = u >= 0.0f && u <= 1.0f;
            slot.Ring.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float s = Mathf.Lerp(0.30f, slot.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u)) * VfxKit.SmoothStep(0.0f, 0.12f, u);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            Color c = CrimsonBonePalette.Primary;
            slot.Material.AlbedoColor = new Color(c.R, c.G, c.B, 0.88f * alpha);
        }

        float gashIn = VfxKit.SmoothStep(ImpactTime - 0.04f, ImpactTime + 0.12f, t);
        float gashFade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.05f, Duration - 0.05f, t);
        float gashAlpha = gashIn * gashFade;
        for (int i = 0; i < _floorGashes.Count; i++)
        {
            MeshInstance3D gash = _floorGashes[i];
            gash.Visible = gashAlpha > 0.01f;
            if (gash.Visible)
            {
                VfxPrimitives.SetShaderParam(gash, "alpha_scale", gashAlpha);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_casterNenWisps is not null)
        {
            _casterNenWisps.Emitting = t <= Phase2End;
        }

        if (_haloMotes is not null)
        {
            _haloMotes.Emitting = t >= 0.10f && t <= Phase2End + 0.15f;
        }

        if (_haloLight is not null)
        {
            float haloSpan = VfxKit.Span(t, 0.0f, Duration - 0.15f, 0.25f);
            _haloLight.LightEnergy = 2.4f * haloSpan;
        }

        if (_slashLight is not null)
        {
            float slashPulse = VfxKit.Bell(t - (ImpactTime - 0.12f), 0.14f, 0.42f);
            _slashLight.LightEnergy = Mathf.Min(4.0f, 3.8f * slashPulse);
        }
    }
}
