using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Frieza's Supernova (Planet-Buster Miniature Star) VFX:
/// Phase 1 (0.0-0.90s): high above CasterPos (Y + 3.4m), a massive miniature orange-crimson star
/// swells to 1.55m radius with churning molten magma plasma, dark mix-blended volcanic sunspot
/// patches, 5 looping solar prominence plasma ribbons, and crackling violet-orange lightning tendrils.
/// Phase 2 (0.90-2.15s): the blazing star descends along a curved trajectory onto TargetPos,
/// crushing down at ImpactTime = 1.35s to unleash a planetary orange-crimson shockwave dome
/// (hollow_center = 0.85), 3 concentric fiery tectonic shock rings across GetImpactPoints(),
/// wide molten magma fissures (patternType = 2, radius = 3.2m), 10 flying volcanic boulders,
/// and orange-red embers.
/// Phase 3 (2.15-2.80s): Supernova collapses into cooling volcanic smoke plumes and drifting cinders.
/// </summary>
[VfxSpell("supernova_frieza")]
public sealed partial class SupernovaFriezaVfx : VfxBaseEffect
{
    private const float Phase1End = 0.90f;
    private const float Phase2End = 2.15f;
    private const int SunspotCount = 8;
    private const int ProminenceCount = 5;
    private const int ProminenceSamples = 14;
    private const int LightningCount = 5;
    private const int LightningSamples = 10;
    private const int ShockRingCount = 3;
    private const int BoulderCount = 10;
    private const int SmokePlumeCount = 8;

    private static readonly VfxPalette SupernovaMagmaPalette = new(
        Core: new Color(1.00f, 0.88f, 0.40f, 1.0f),      // Gold core #FFE066
        Primary: new Color(1.00f, 0.42f, 0.08f, 1.0f),   // Molten orange #FF6B14
        Secondary: new Color(0.78f, 0.12f, 0.04f, 1.0f), // Deep crimson #C81E0A
        DarkAccent: new Color(0.10f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.48f, 0.14f, 1.0f));

    private static readonly VfxPalette VioletOrangeLightningPalette = new(
        Core: new Color(1.00f, 0.90f, 0.82f, 1.0f),
        Primary: new Color(0.96f, 0.44f, 0.18f, 1.0f),
        Secondary: new Color(0.62f, 0.14f, 0.86f, 1.0f),
        DarkAccent: new Color(0.12f, 0.03f, 0.22f, 1.0f),
        LightColor: new Color(0.88f, 0.40f, 0.78f, 1.0f));

    private static readonly Color SunspotDarkColor = new(0.06f, 0.02f, 0.02f, 0.94f);
    private static readonly Color SunspotRimColor = new(0.94f, 0.26f, 0.06f, 1.0f);
    private static readonly Color PlumeBodyColor = new(0.10f, 0.07f, 0.07f, 0.88f);
    private static readonly Color PlumeRimColor = new(0.72f, 0.20f, 0.06f, 1.0f);

    private sealed class SunspotSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 LocalDir { get; init; }
        public required float PatchScale { get; init; }
    }

    private sealed class ProminenceSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float Azimuth { get; init; }
        public required float Elevation { get; init; }
        public required float LoopRoll { get; init; }
        public required float Seed { get; init; }
    }

    private sealed class LightningSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float Angle { get; init; }
        public required float Seed { get; init; }
    }

    private sealed class ShockRingSlot
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float StartTime { get; init; }
        public required float TravelDuration { get; init; }
        public required float MaxScale { get; init; }
    }

    private sealed class BoulderSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required float ArcHeight { get; init; }
        public required float FlightDuration { get; init; }
        public required float Delay { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinSpeed { get; init; }
    }

    private sealed class SmokePlumeSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Vector3 BaseOffset { get; init; }
        public required Vector3 DriftDir { get; init; }
        public required float BaseScale { get; init; }
        public required float Delay { get; init; }
    }

    private readonly List<SunspotSpec> _sunspots = new();
    private readonly List<ProminenceSpec> _prominences = new();
    private readonly List<LightningSpec> _lightningTendrils = new();
    private readonly List<ShockRingSlot> _shockRings = new();
    private readonly List<BoulderSpec> _boulders = new();
    private readonly List<SmokePlumeSpec> _smokePlumes = new();
    private readonly List<MeshInstance3D> _tileCracks = new();
    private readonly Vector3[] _prominenceBuffer = new Vector3[ProminenceSamples];
    private readonly Vector3[] _lightningBuffer = new Vector3[LightningSamples];

    private float _scale;
    private float _aoeRadius;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private Vector3 _starApexPos;
    private Vector3 _starControlPos;
    private Vector3 _starImpactPos;

    private Node3D? _starRoot;
    private MeshInstance3D? _starMagmaSphere;
    private MeshInstance3D? _starCoreSphere;
    private StandardMaterial3D? _sunspotMat;
    private MeshInstance3D? _casterChargeMark;

    private MeshInstance3D? _planetaryDome;
    private MeshInstance3D? _mainMagmaFissure;

    private CpuParticles3D? _starCinders;
    private CpuParticles3D? _coolingSmokeParticles;
    private OmniLight3D? _starLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.80f;
        ImpactTime = 1.35f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterPos = Context.CasterPos;
        _targetPos = Context.TargetPos;
        _aoeRadius = ComputeAoeRadius();

        _starApexPos = _casterPos + Vector3.Up * (3.40f * _scale);
        _starImpactPos = _targetPos + Vector3.Up * (0.72f * _scale);
        Vector3 mid = _starApexPos.Lerp(_starImpactPos, 0.45f);
        _starControlPos = mid + Vector3.Up * (0.95f * _scale);

        SetupMiniatureStar();
        SetupImpactDomeFissuresAndBoulders();
        SetupCoolingPlumesAndParticles();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.60f, 0.48f, -3.6f);

        // Orange-red planetary ember burst
        CpuParticles3D emberTorrent = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 1.05f,
            speedMin: 3.4f * _scale,
            speedMax: 10.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SupernovaMagmaPalette.Core,
            endColor: SupernovaMagmaPalette.Secondary,
            gravity: new Vector3(0.0f, -2.5f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        emberTorrent.Position = _targetPos + Vector3.Up * (0.55f * _scale);
        AddChild(emberTorrent);

        // Dark volcanic smoke burst using GetSmokeTexture() + additive: false
        CpuParticles3D volcanicSmokeBurst = CreateSmokeParticleBurst(
            count: 30,
            lifetime: 1.25f,
            speedMin: 2.0f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.42f * _scale,
            scaleMax: 0.92f * _scale,
            startColor: new Color(0.12f, 0.07f, 0.06f, 0.86f),
            endColor: new Color(0.05f, 0.04f, 0.04f, 0.0f),
            gravity: new Vector3(0.0f, 0.75f, 0.0f),
            spread: 160.0f);
        volcanicSmokeBurst.Position = _targetPos + Vector3.Up * (0.45f * _scale);
        AddChild(volcanicSmokeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        Vector3 starPos = EvaluateStarPosition(t);
        float starRadius = EvaluateStarRadius(t);

        UpdateMiniatureStar(t, starPos, starRadius);
        UpdateProminencesAndLightning(t, starPos, starRadius);
        UpdateImpactDomeAndRings(t);
        UpdateBouldersAndPlumes(t);
        UpdateLights(t, starPos);
    }

    private float ComputeAoeRadius()
    {
        float maxDist = 3.2f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = _targetPos.DistanceTo(points[i]) + 1.2f * _scale;
            if (d > maxDist)
            {
                maxDist = d;
            }
        }

        return Mathf.Clamp(maxDist, 3.0f * _scale, 6.4f * _scale);
    }

    private void SetupMiniatureStar()
    {
        _casterChargeMark = VfxPrimitives.CreateGroundMark(
            1.35f * _scale,
            SupernovaMagmaPalette,
            patternType: 2,
            emission: 1.55f);
        _casterChargeMark.Position = _casterPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_casterChargeMark);

        _starRoot = new Node3D
        {
            Position = _starApexPos
        };
        AddChild(_starRoot);

        // Unit-radius churning magma sphere scaled up to 1.55f * _scale
        _starMagmaSphere = VfxPrimitives.CreateEnergySphere(
            1.0f,
            SupernovaMagmaPalette,
            emission: 1.80f,
            displaceAmp: 0.14f);
        _starRoot.AddChild(_starMagmaSphere);

        // Inner incandescent gold core
        _starCoreSphere = VfxPrimitives.CreateEnergySphere(
            0.66f,
            SupernovaMagmaPalette,
            emission: 2.15f,
            displaceAmp: 0.05f);
        _starRoot.AddChild(_starCoreSphere);

        // Mix-blended dark volcanic sunspot shell patches for high-contrast solar granulation
        _sunspotMat = VfxPrimitives.CreateDarkCoreMaterial(SunspotDarkColor, SunspotRimColor, 0.94f);
        SphereMesh patchMesh = new()
        {
            Radius = 0.34f,
            Height = 0.38f,
            RadialSegments = 14,
            Rings = 8
        };

        _sunspots.Clear();
        for (int i = 0; i < SunspotCount; i++)
        {
            float phi = Mathf.Acos(1.0f - 2.0f * ((i + 0.5f) / SunspotCount));
            float theta = Mathf.Pi * (1.0f + Mathf.Sqrt(5.0f)) * i;
            Vector3 dir = new(
                Mathf.Sin(phi) * Mathf.Cos(theta),
                Mathf.Cos(phi),
                Mathf.Sin(phi) * Mathf.Sin(theta));

            MeshInstance3D spot = new()
            {
                Mesh = patchMesh,
                MaterialOverride = _sunspotMat,
                Position = dir * 0.86f,
                Basis = SafeLookAt(dir, Vector3.Up),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _starRoot.AddChild(spot);

            _sunspots.Add(new SunspotSpec
            {
                Mesh = spot,
                LocalDir = dir,
                PatchScale = 0.78f + 0.42f * VfxKit.Hash(i, 11, 29)
            });
        }

        // 5 looping solar prominence plasma ribbons arching over the star surface
        _prominences.Clear();
        for (int i = 0; i < ProminenceCount; i++)
        {
            MeshInstance3D loop = VfxPrimitives.CreateDynamicRibbon(
                SupernovaMagmaPalette,
                emission: 1.78f,
                jitterAmp: 0.06f);
            VfxPrimitives.SetShaderParam(loop, "core_width", 0.32f);
            VfxPrimitives.SetShaderParam(loop, "scroll_speed", 4.8f);
            AddChild(loop);

            _prominences.Add(new ProminenceSpec
            {
                Ribbon = loop,
                Azimuth = (i / (float)ProminenceCount) * Mathf.Tau,
                Elevation = Mathf.DegToRad(-22.0f + 44.0f * VfxKit.Hash(i, 23, 47)),
                LoopRoll = Mathf.DegToRad((i % 2 == 0 ? 32.0f : -36.0f)),
                Seed = i * 1.73f
            });
        }

        // 5 crackling violet-orange lightning tendrils
        _lightningTendrils.Clear();
        for (int i = 0; i < LightningCount; i++)
        {
            MeshInstance3D tendril = VfxPrimitives.CreateDynamicRibbon(
                VioletOrangeLightningPalette,
                emission: 1.80f,
                jitterAmp: 0.11f);
            VfxPrimitives.SetShaderParam(tendril, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(tendril, "scroll_speed", 8.5f);
            AddChild(tendril);

            _lightningTendrils.Add(new LightningSpec
            {
                Ribbon = tendril,
                Angle = (i / (float)LightningCount) * Mathf.Tau + 0.3f,
                Seed = i * 2.41f
            });
        }
    }

    private void SetupImpactDomeFissuresAndBoulders()
    {
        // Planetary orange-crimson shockwave dome (hollow_center = 0.85)
        _planetaryDome = VfxPrimitives.CreateEnergySphere(
            1.0f,
            SupernovaMagmaPalette,
            emission: 1.78f,
            displaceAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_planetaryDome, "hollow_center", 0.85f);
        VfxPrimitives.SetShaderParam(_planetaryDome, "fresnel_power", 2.4f);
        _planetaryDome.Position = _targetPos + Vector3.Up * (0.12f * _scale);
        _planetaryDome.Visible = false;
        AddChild(_planetaryDome);

        // Wide molten magma fissures (patternType = 2, radius = 3.2m)
        _mainMagmaFissure = VfxPrimitives.CreateGroundMark(
            3.20f * _scale,
            SupernovaMagmaPalette,
            patternType: 2,
            emission: 1.75f);
        _mainMagmaFissure.Position = _targetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _mainMagmaFissure.Visible = false;
        AddChild(_mainMagmaFissure);

        _tileCracks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int tileCap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < tileCap; i++)
        {
            if (points[i].DistanceSquaredTo(_targetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(
                0.92f * _scale,
                SupernovaMagmaPalette,
                patternType: 2,
                emission: 1.60f);
            crack.Position = points[i] + new Vector3(0.0f, 0.042f, 0.0f);
            crack.Visible = false;
            AddChild(crack);
            _tileCracks.Add(crack);
        }

        // 3 concentric fiery tectonic shock rings sweeping across GetImpactPoints()
        _shockRings.Clear();
        for (int i = 0; i < ShockRingCount; i++)
        {
            float baseInner = 0.42f * _scale;
            float baseOuter = (0.82f + i * 0.12f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                baseInner,
                baseOuter,
                SupernovaMagmaPalette,
                emission: 1.76f - i * 0.10f);
            StandardMaterial3D? mat = ring.MaterialOverride as StandardMaterial3D;
            ring.Position = _targetPos + new Vector3(0.0f, (0.08f + i * 0.03f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _shockRings.Add(new ShockRingSlot
            {
                Ring = ring,
                Material = mat!,
                StartTime = ImpactTime - 0.04f + i * 0.15f,
                TravelDuration = 0.72f,
                MaxScale = (_aoeRadius / baseOuter) * (0.92f + i * 0.10f)
            });
        }

        // 10 flying dark volcanic boulders
        _boulders.Clear();
        for (int i = 0; i < BoulderCount; i++)
        {
            float angle = (i / (float)BoulderCount) * Mathf.Tau + VfxKit.Hash(i, 7, 13) * 0.35f;
            float startR = (0.45f + 0.35f * VfxKit.Hash(i, 19, 31)) * _scale;
            float endR = (2.25f + 1.85f * VfxKit.Hash(i, 29, 43)) * _scale;
            float rockSize = (0.24f + 0.16f * VfxKit.Hash(i, 41, 59)) * _scale;

            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(rockSize, seed: i + 11);
            StandardMaterial3D rockMat = VfxPrimitives.CreateSmokePuffMaterial(
                new Color(0.11f, 0.08f, 0.08f, 0.98f),
                new Color(0.95f, 0.34f, 0.08f, 1.0f),
                alpha: 0.98f);

            MeshInstance3D rock = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rock);

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 5, 17) - 0.5f,
                VfxKit.Hash(i, 9, 23) - 0.5f,
                VfxKit.Hash(i, 13, 37) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _boulders.Add(new BoulderSpec
            {
                Mesh = rock,
                Material = rockMat,
                StartPos = _targetPos + new Vector3(Mathf.Cos(angle) * startR, 0.25f * _scale, Mathf.Sin(angle) * startR),
                EndPos = _targetPos + new Vector3(Mathf.Cos(angle) * endR, 0.12f * _scale, Mathf.Sin(angle) * endR),
                ArcHeight = (1.65f + 1.25f * VfxKit.Hash(i, 53, 71)) * _scale,
                FlightDuration = 0.78f + 0.24f * VfxKit.Hash(i, 61, 83),
                Delay = i * 0.018f,
                SpinAxis = axis.Normalized(),
                SpinSpeed = 5.5f + 4.5f * VfxKit.Hash(i, 67, 89)
            });
        }
    }

    private void SetupCoolingPlumesAndParticles()
    {
        _smokePlumes.Clear();
        SphereMesh plumeSphere = new()
        {
            Radius = 0.56f * _scale,
            Height = 0.96f * _scale,
            RadialSegments = 18,
            Rings = 10
        };

        for (int i = 0; i < SmokePlumeCount; i++)
        {
            float angle = (i / (float)SmokePlumeCount) * Mathf.Tau + 0.2f;
            float r = (i < 3 ? 0.55f : 1.35f) * _scale;
            float h = (i < 3 ? 1.15f : 0.72f) * _scale;
            Vector3 offset = new(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r);
            Vector3 drift = new Vector3(Mathf.Cos(angle) * 0.55f, 1.0f, Mathf.Sin(angle) * 0.55f).Normalized();

            StandardMaterial3D plumeMat = VfxPrimitives.CreateSmokePuffMaterial(
                PlumeBodyColor,
                PlumeRimColor,
                alpha: 0.86f);

            MeshInstance3D plume = new()
            {
                Mesh = plumeSphere,
                MaterialOverride = plumeMat,
                Position = _targetPos + offset,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(plume);

            _smokePlumes.Add(new SmokePlumeSpec
            {
                Mesh = plume,
                Material = plumeMat,
                BaseOffset = offset,
                DriftDir = drift,
                BaseScale = (i < 3 ? 1.15f : 0.92f) * (0.88f + 0.24f * VfxKit.Hash(i, 31, 7)),
                Delay = i * 0.03f
            });
        }

        _starCinders = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.95f,
            speedMin: 0.8f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: SupernovaMagmaPalette.Core,
            endColor: SupernovaMagmaPalette.Secondary,
            gravity: new Vector3(0.0f, 1.2f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: false,
            additive: true);
        _starCinders.Position = _targetPos + Vector3.Up * (0.85f * _scale);
        _starCinders.Emitting = false;
        AddChild(_starCinders);

        _coolingSmokeParticles = CreateSmokeContinuousParticles(
            count: 24,
            lifetime: 1.10f,
            speedMin: 0.9f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.45f * _scale,
            scaleMax: 0.95f * _scale,
            startColor: new Color(0.11f, 0.08f, 0.08f, 0.78f),
            endColor: new Color(0.05f, 0.04f, 0.04f, 0.0f),
            gravity: new Vector3(0.0f, 0.85f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f);
        _coolingSmokeParticles.Position = _targetPos + Vector3.Up * (0.95f * _scale);
        _coolingSmokeParticles.Emitting = false;
        AddChild(_coolingSmokeParticles);
    }

    private void SetupLights()
    {
        _starLight = VfxPrimitives.CreateDynamicLight(
            SupernovaMagmaPalette.LightColor,
            energy: 0.0f,
            range: 7.5f * _scale);
        _starLight.Position = _starApexPos;
        AddChild(_starLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(
            SupernovaMagmaPalette.LightColor,
            energy: 0.0f,
            range: 9.0f * _scale);
        _impactLight.Position = _targetPos + Vector3.Up * (1.25f * _scale);
        AddChild(_impactLight);
    }

    private Vector3 EvaluateStarPosition(float t)
    {
        if (t <= Phase1End)
        {
            float hover = Mathf.Sin(t * 4.5f) * 0.06f * _scale;
            return _starApexPos + Vector3.Up * hover;
        }

        if (t <= ImpactTime)
        {
            float u = VfxKit.Clamp01((t - Phase1End) / (ImpactTime - Phase1End));
            float eased = VfxKit.EaseInCubic(u * 0.75f) * 0.65f + u * 0.35f;
            return VfxKit.BezierQuad(_starApexPos, _starControlPos, _starImpactPos, eased);
        }

        return _starImpactPos;
    }

    private float EvaluateStarRadius(float t)
    {
        if (t <= Phase1End)
        {
            float swell = VfxKit.EaseOutCubic(t / Phase1End);
            return Mathf.Lerp(0.28f, 1.55f, swell) * _scale;
        }

        if (t <= ImpactTime)
        {
            float pulse = 1.0f + 0.05f * Mathf.Sin(t * 20.0f);
            return 1.55f * _scale * pulse;
        }

        float collapse = VfxKit.SmoothStep(ImpactTime + 0.08f, ImpactTime + 0.55f, t);
        return Mathf.Lerp(1.55f, 0.22f, VfxKit.EaseInCubic(collapse)) * _scale;
    }

    private void UpdateMiniatureStar(float t, Vector3 starPos, float starRadius)
    {
        if (_casterChargeMark is not null)
        {
            float fade = 1.0f - VfxKit.SmoothStep(Phase1End, ImpactTime, t);
            _casterChargeMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_casterChargeMark, "progress", VfxKit.SmoothStep(0.0f, 0.45f, t));
            VfxPrimitives.SetShaderParam(_casterChargeMark, "fade", fade);
        }

        float collapseFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.16f, ImpactTime + 0.58f, t);
        bool starVisible = collapseFade > 0.01f;

        if (_starRoot is not null)
        {
            _starRoot.Visible = starVisible;
            if (starVisible)
            {
                _starRoot.Position = starPos;
                _starRoot.Scale = Vector3.One * starRadius;
                _starRoot.Rotation = new Vector3(t * 0.45f, t * 1.15f, t * 0.28f);
            }
        }

        if (!starVisible)
        {
            return;
        }

        if (_starMagmaSphere is not null)
        {
            VfxPrimitives.SetShaderParam(_starMagmaSphere, "alpha_scale", collapseFade);
            VfxPrimitives.SetShaderParam(_starMagmaSphere, "dissolve", 1.0f - collapseFade);
        }

        if (_starCoreSphere is not null)
        {
            VfxPrimitives.SetShaderParam(_starCoreSphere, "alpha_scale", collapseFade);
            VfxPrimitives.SetShaderParam(_starCoreSphere, "dissolve", (1.0f - collapseFade) * 0.8f);
        }

        if (_sunspotMat is not null)
        {
            _sunspotMat.AlbedoColor = new Color(SunspotDarkColor.R, SunspotDarkColor.G, SunspotDarkColor.B, SunspotDarkColor.A * collapseFade);
        }

        for (int i = 0; i < _sunspots.Count; i++)
        {
            SunspotSpec spot = _sunspots[i];
            float pulse = spot.PatchScale * (0.92f + 0.12f * Mathf.Sin(t * 7.0f + i));
            spot.Mesh.Scale = new Vector3(pulse, pulse, pulse * 0.55f);
        }
    }

    private void UpdateProminencesAndLightning(float t, Vector3 starPos, float starRadius)
    {
        float activeSpan = VfxKit.Span(t, 0.08f, ImpactTime + 0.25f, 0.16f);

        for (int i = 0; i < _prominences.Count; i++)
        {
            ProminenceSpec p = _prominences[i];
            p.Ribbon.Visible = activeSpan > 0.01f;
            if (!p.Ribbon.Visible)
            {
                continue;
            }

            float az = p.Azimuth + t * 0.85f;
            Vector3 normal = new Vector3(
                Mathf.Cos(p.Elevation) * Mathf.Cos(az),
                Mathf.Sin(p.Elevation),
                Mathf.Cos(p.Elevation) * Mathf.Sin(az)).Normalized();

            Vector3 refAxis = Mathf.Abs(normal.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
            Vector3 tangA = normal.Cross(refAxis).Normalized();
            Vector3 tangB = normal.Cross(tangA).Normalized();
            Vector3 archTangent = (tangA * Mathf.Cos(p.LoopRoll) + tangB * Mathf.Sin(p.LoopRoll)).Normalized();

            float loopReach = starRadius * (0.58f + 0.16f * Mathf.Sin(t * 5.0f + p.Seed));
            float loopSpan = starRadius * 0.65f;

            for (int k = 0; k < ProminenceSamples; k++)
            {
                float u = k / (float)(ProminenceSamples - 1);
                float angle = (u - 0.5f) * Mathf.Pi;
                float archOut = Mathf.Cos(angle) * loopReach;
                float archAlong = Mathf.Sin(angle) * loopSpan;
                Vector3 surfaceAnchor = normal * (starRadius * 0.86f);
                _prominenceBuffer[k] = starPos + surfaceAnchor + normal * archOut + archTangent * archAlong;
            }

            VfxPrimitives.SetShaderParam(p.Ribbon, "alpha_scale", activeSpan);
            VfxPrimitives.UpdateRibbon(p.Ribbon, _prominenceBuffer, 0.18f * _scale, 0.14f * _scale);
        }

        float lightningSpan = VfxKit.Span(t, 0.12f, ImpactTime + 0.14f, 0.12f);
        for (int i = 0; i < _lightningTendrils.Count; i++)
        {
            LightningSpec spec = _lightningTendrils[i];
            spec.Ribbon.Visible = lightningSpan > 0.01f;
            if (!spec.Ribbon.Visible)
            {
                continue;
            }

            float a = spec.Angle + t * 2.1f;
            Vector3 rimStart = starPos + new Vector3(
                Mathf.Cos(a) * starRadius * 0.92f,
                -starRadius * 0.35f,
                Mathf.Sin(a) * starRadius * 0.92f);

            Vector3 groundAnchor = t < Phase1End
                ? _casterPos + new Vector3(Mathf.Cos(a + 0.4f) * 1.15f * _scale, 0.15f * _scale, Mathf.Sin(a + 0.4f) * 1.15f * _scale)
                : starPos + new Vector3(Mathf.Cos(a + 0.8f) * starRadius * 1.45f, -starRadius * 0.85f, Mathf.Sin(a + 0.8f) * starRadius * 1.45f);

            for (int k = 0; k < LightningSamples; k++)
            {
                float u = k / (float)(LightningSamples - 1);
                Vector3 pt = rimStart.Lerp(groundAnchor, u);
                float bow = Mathf.Sin(u * Mathf.Pi);
                float jagX = Mathf.Sin(t * 28.0f + spec.Seed + u * 11.0f) * 0.24f * _scale * bow;
                float jagZ = Mathf.Cos(t * 24.0f + spec.Seed + u * 9.0f) * 0.24f * _scale * bow;
                pt.X += jagX;
                pt.Z += jagZ;
                _lightningBuffer[k] = pt;
            }

            VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", lightningSpan);
            VfxPrimitives.UpdateRibbon(spec.Ribbon, _lightningBuffer, 0.12f * _scale, 0.04f * _scale);
        }
    }

    private void UpdateImpactDomeAndRings(float t)
    {
        if (_planetaryDome is not null)
        {
            float erupt = VfxKit.SmoothStep(ImpactTime - 0.04f, ImpactTime + 0.28f, t);
            float fade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.38f, Phase2End + 0.18f, t);
            float domeAlpha = erupt * fade;
            _planetaryDome.Visible = domeAlpha > 0.01f;
            if (_planetaryDome.Visible)
            {
                float rScale = Mathf.Lerp(0.65f, 3.25f, VfxKit.EaseOutCubic(erupt)) * _scale;
                float yScale = Mathf.Min(3.45f * _scale, rScale * 0.92f);
                _planetaryDome.Scale = new Vector3(rScale, yScale, rScale);
                VfxPrimitives.SetShaderParam(_planetaryDome, "alpha_scale", 0.92f * domeAlpha);
                VfxPrimitives.SetShaderParam(_planetaryDome, "dissolve", (1.0f - fade) * 0.85f);
            }
        }

        float fissureOpen = VfxKit.SmoothStep(ImpactTime - 0.05f, ImpactTime + 0.14f, t);
        float fissureFade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.08f, Duration, t);
        if (_mainMagmaFissure is not null)
        {
            _mainMagmaFissure.Visible = fissureOpen > 0.01f && fissureFade > 0.01f;
            if (_mainMagmaFissure.Visible)
            {
                VfxPrimitives.SetShaderParam(_mainMagmaFissure, "progress", fissureOpen);
                VfxPrimitives.SetShaderParam(_mainMagmaFissure, "fade", fissureFade);
            }
        }

        for (int i = 0; i < _tileCracks.Count; i++)
        {
            MeshInstance3D crack = _tileCracks[i];
            crack.Visible = fissureOpen > 0.01f && fissureFade > 0.01f;
            if (crack.Visible)
            {
                VfxPrimitives.SetShaderParam(crack, "progress", fissureOpen);
                VfxPrimitives.SetShaderParam(crack, "fade", fissureFade);
            }
        }

        for (int i = 0; i < _shockRings.Count; i++)
        {
            ShockRingSlot slot = _shockRings[i];
            float u = (t - slot.StartTime) / slot.TravelDuration;
            bool visible = u >= 0.0f && u <= 1.0f;
            slot.Ring.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float s = Mathf.Lerp(0.32f, slot.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u)) * VfxKit.SmoothStep(0.0f, 0.10f, u);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            Color c = SupernovaMagmaPalette.Primary;
            slot.Material.AlbedoColor = new Color(c.R, c.G, c.B, 0.90f * alpha);
        }
    }

    private void UpdateBouldersAndPlumes(float t)
    {
        for (int i = 0; i < _boulders.Count; i++)
        {
            BoulderSpec b = _boulders[i];
            float age = t - (ImpactTime - 0.02f + b.Delay);
            float u = age / b.FlightDuration;
            bool visible = u >= 0.0f && u <= 1.18f;
            b.Mesh.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float arcU = Mathf.Min(u, 1.0f);
            float fade = 1.0f - VfxKit.SmoothStep(0.92f, 1.18f, u);
            Vector3 pos = VfxKit.ArcPoint(b.StartPos, b.EndPos, b.ArcHeight, arcU);
            b.Mesh.Position = pos;
            b.Mesh.Basis = new Basis(b.SpinAxis, age * b.SpinSpeed);
            b.Material.AlbedoColor = new Color(0.11f, 0.08f, 0.08f, 0.98f * fade);
            b.Material.EmissionEnergyMultiplier = 0.55f * fade;
        }

        // Phase 3 (and tail of Phase 2) cooling volcanic smoke plumes
        for (int i = 0; i < _smokePlumes.Count; i++)
        {
            SmokePlumeSpec s = _smokePlumes[i];
            float appear = VfxKit.SmoothStep(Phase2End - 0.40f + s.Delay, Phase2End + 0.06f + s.Delay, t);
            float dissolve = VfxKit.SmoothStep(Phase2End + 0.22f, Duration, t);
            float alpha = appear * (1.0f - dissolve);

            s.Mesh.Visible = alpha > 0.01f;
            if (!s.Mesh.Visible)
            {
                continue;
            }

            float age = Mathf.Max(0.0f, t - (Phase2End - 0.40f));
            float billow = s.BaseScale * (0.65f + 0.55f * VfxKit.EaseOutCubic(appear) + 0.45f * dissolve);
            s.Mesh.Position = _targetPos + s.BaseOffset + s.DriftDir * (age * 0.72f * _scale);
            s.Mesh.Scale = Vector3.One * billow;
            s.Mesh.Rotation = new Vector3(age * 0.4f, age * 0.5f + i, 0.0f);

            s.Material.AlbedoColor = new Color(PlumeBodyColor.R, PlumeBodyColor.G, PlumeBodyColor.B, PlumeBodyColor.A * alpha);
            s.Material.EmissionEnergyMultiplier = 0.48f * (1.0f - dissolve * 0.90f);
        }

        if (_starCinders is not null)
        {
            _starCinders.Emitting = t >= ImpactTime && t <= Duration - 0.25f;
        }

        if (_coolingSmokeParticles is not null)
        {
            _coolingSmokeParticles.Emitting = t >= Phase2End - 0.35f && t <= Duration - 0.20f;
        }
    }

    private void UpdateLights(float t, Vector3 starPos)
    {
        if (_starLight is not null)
        {
            float swell = VfxKit.SmoothStep(0.0f, 0.45f, t);
            float fade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.12f, ImpactTime + 0.55f, t);
            _starLight.Position = starPos;
            _starLight.LightEnergy = Mathf.Min(4.0f, 3.6f * swell * fade);
        }

        if (_impactLight is not null)
        {
            float pulse = VfxKit.Bell(t - (ImpactTime - 0.08f), 0.15f, 0.62f);
            _impactLight.LightEnergy = Mathf.Min(4.4f, 4.4f * pulse);
        }
    }

    private static CpuParticles3D CreateSmokeParticleBurst(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Color startColor,
        Color endColor,
        Vector3 gravity,
        float spread)
    {
        CpuParticles3D particles = VfxPrimitives.CreateParticleBurst(
            count,
            lifetime,
            speedMin,
            speedMax,
            scaleMin,
            scaleMax,
            startColor,
            endColor,
            gravity,
            spread,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(particles);
        return particles;
    }

    private static CpuParticles3D CreateSmokeContinuousParticles(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Color startColor,
        Color endColor,
        Vector3 gravity,
        Vector3 direction,
        float spread)
    {
        CpuParticles3D particles = VfxPrimitives.CreateContinuousParticles(
            count,
            lifetime,
            speedMin,
            speedMax,
            scaleMin,
            scaleMax,
            startColor,
            endColor,
            gravity,
            direction,
            spread,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(particles);
        return particles;
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
            mat.BlendMode = BaseMaterial3D.BlendModeEnum.Mix;
        }
    }

    private static Basis SafeLookAt(Vector3 forward, Vector3? preferredUp = null)
    {
        Vector3 dir = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
        Vector3 up = preferredUp.HasValue && preferredUp.Value.LengthSquared() > 1e-6f
            ? preferredUp.Value.Normalized()
            : Vector3.Up;

        if (Mathf.Abs(dir.Dot(up)) > 0.985f)
        {
            up = Mathf.Abs(dir.Dot(Vector3.Forward)) < 0.95f ? Vector3.Forward : Vector3.Right;
        }

        return Basis.LookingAt(dir, up);
    }
}
