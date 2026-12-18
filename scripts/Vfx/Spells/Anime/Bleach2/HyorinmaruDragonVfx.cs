using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Bankai VFX — Daiguren Hyorinmaru (Ice Dragon):
/// Phase 1 (0.0-0.60s): 4-petal cyan-white ice-flower halo blooms behind CasterPos as
/// freezing frost rime (patternType = 1) races forward along the ground toward TargetPos.
/// Phase 2 (0.60-1.55s): colossal serpentine Ice Dragon built from an undulating cyan-white
/// spline ribbon body, 2 sweeping translucent ice-wing ribbons, a faceted crystal dragon head
/// cluster, and swirling diamond-dust trail arches overhead and plunges into TargetPos at 1.15s.
/// Phase 3 (1.15-2.65s): giant crystalline glacial flower monoliths erupt across GetImpactPoints(),
/// freezing the arena in frost shock rings before shattering in a glittering diamond blizzard.
/// </summary>
[VfxSpell("hyorinmaru_dragon")]
public partial class HyorinmaruDragonVfx : VfxBaseEffect
{
    private const int BodySamples = 32;
    private const int WingSamples = 14;
    private const int DorsalFinCount = 10;
    private const int GroundTrailMarks = 5;
    private const int PetalsPerCluster = 4;
    private const int MaxGlacialClusters = 8;
    private const int BlizzardShardCount = 18;

    private const float DragonLaunchStart = 0.56f;
    private const float DragonEnd = 1.50f; // ImpactTime (1.15f) + 0.35s
    private const float ShatterTime = 2.08f;

    private static readonly VfxPalette HyorinmaruIcePalette = new(
        Core: new Color(0.96f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.36f, 0.90f, 1.00f, 1.0f),
        Secondary: new Color(0.08f, 0.48f, 0.96f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.34f, 1.0f),
        LightColor: new Color(0.62f, 0.95f, 1.00f, 1.0f));

    private static readonly VfxPalette WingFrostPalette = new(
        Core: new Color(0.92f, 0.99f, 1.00f, 0.85f),
        Primary: new Color(0.46f, 0.92f, 1.00f, 0.72f),
        Secondary: new Color(0.14f, 0.56f, 0.98f, 0.45f),
        DarkAccent: new Color(0.04f, 0.16f, 0.36f, 1.0f),
        LightColor: new Color(0.68f, 0.96f, 1.00f, 1.0f));

    private static readonly VfxPalette WhiteFrostPalette = new(
        Core: Colors.White,
        Primary: new Color(0.80f, 0.98f, 1.00f, 1.0f),
        Secondary: new Color(0.34f, 0.86f, 1.00f, 1.0f),
        DarkAccent: new Color(0.06f, 0.18f, 0.38f, 1.0f),
        LightColor: Colors.White);

    private sealed class GlacialSpikeSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Material Material { get; init; }
        public required Vector3 BasePos { get; init; }
        public required Vector3 LeanDir { get; init; }
        public required float WidthScale { get; init; }
        public required float HeightScale { get; init; }
        public required float Roll { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class ShardSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Material Material { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 Velocity { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinSpeed { get; init; }
    }

    private readonly List<MeshInstance3D> _groundTrailRimes = new();
    private readonly List<MeshInstance3D> _dorsalFins = new();
    private readonly List<GlacialSpikeSpec> _glacialSpikes = new();
    private readonly List<ShardSpec> _shards = new();
    private readonly Vector3[] _bodyBuffer = new Vector3[BodySamples];
    private readonly Vector3[] _leftWingBuffer = new Vector3[WingSamples];
    private readonly Vector3[] _rightWingBuffer = new Vector3[WingSamples];

    private float _scale;
    private Vector3 _flightDir;
    private Vector3 _flightPerp;
    private Vector3 _dragonP0;
    private Vector3 _dragonP1;
    private Vector3 _dragonP2;
    private Vector3 _dragonP3;
    private float _baseYaw;
    private bool _shatterBurstSpawned;

    private Node3D? _casterHaloPivot;
    private MeshInstance3D? _iceFlowerHalo;
    private MeshInstance3D? _targetFrostRime;
    private MeshInstance3D? _dragonBodyRibbon;
    private MeshInstance3D? _dragonWingLeft;
    private MeshInstance3D? _dragonWingRight;
    private Node3D? _dragonHeadNode;
    private MeshInstance3D? _frostShockInner;
    private MeshInstance3D? _frostShockOuter;

    private CpuParticles3D? _dragonDustTrail;
    private CpuParticles3D? _diamondBlizzard;
    private OmniLight3D? _dragonLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;
        _shatterBurstSpawned = false;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        _flightDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _flightPerp = VfxKit.HorizontalPerpendicular(_flightDir);
        _baseYaw = Mathf.Atan2(_flightDir.X, _flightDir.Z);

        float spanDist = Mathf.Max(3.6f * _scale, Context.CasterPos.DistanceTo(Context.TargetPos));
        Vector3 launchOrigin = flat.LengthSquared() > 0.04f
            ? Context.CasterPos
            : Context.TargetPos - _flightDir * spanDist;

        _dragonP0 = launchOrigin + Vector3.Up * (1.25f * _scale);
        _dragonP1 = launchOrigin + _flightDir * (spanDist * 0.30f) + Vector3.Up * (4.85f * _scale) + _flightPerp * (1.15f * _scale);
        _dragonP2 = launchOrigin + _flightDir * (spanDist * 0.78f) + Vector3.Up * (5.20f * _scale) - _flightPerp * (0.95f * _scale);
        _dragonP3 = Context.TargetPos + Vector3.Up * (0.25f * _scale);

        SetupHaloAndGroundRime(launchOrigin);
        SetupSerpentineDragon();
        SetupGlacialMonolithsAndShatter();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.36f, -2.8f);

        // Dragon plunge impact burst
        CpuParticles3D plungeBurst = VfxPrimitives.CreateParticleBurst(
            count: 64,
            lifetime: 0.85f,
            speedMin: 2.8f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: Colors.White,
            endColor: HyorinmaruIcePalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        plungeBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(plungeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= ShatterTime && !_shatterBurstSpawned)
        {
            _shatterBurstSpawned = true;
            SpawnShatterBlizzardBurst();
        }
        else if (t < ShatterTime)
        {
            _shatterBurstSpawned = false;
        }

        UpdateHaloAndGroundRime(t);
        UpdateSerpentineDragon(t);
        UpdateGlacialMonoliths(t);
        UpdateShatterAndRings(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupHaloAndGroundRime(Vector3 launchOrigin)
    {
        // 4-petal ice-flower halo (starPoints = 4, cyan-white) behind CasterPos
        _casterHaloPivot = new Node3D
        {
            Position = launchOrigin + Vector3.Up * (1.35f * _scale) - _flightDir * (0.55f * _scale),
            Rotation = new Vector3(0.0f, _baseYaw, 0.0f)
        };
        AddChild(_casterHaloPivot);

        _iceFlowerHalo = VfxPrimitives.CreateRuneSeal(1.65f * _scale, HyorinmaruIcePalette, starPoints: 4, spinSpeed: 0.85f, emission: 3.1f);
        _iceFlowerHalo.Position = Vector3.Zero;
        _iceFlowerHalo.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        VfxPrimitives.SetShaderParam(_iceFlowerHalo, "progress", 0.0f);
        _casterHaloPivot.AddChild(_iceFlowerHalo);

        // Racing frost rime trail decals (patternType = 1) along ground from CasterPos to TargetPos
        _groundTrailRimes.Clear();
        for (int i = 0; i < GroundTrailMarks; i++)
        {
            float frac = (i + 1) / (float)GroundTrailMarks;
            Vector3 pos = launchOrigin.Lerp(Context.TargetPos, frac);
            MeshInstance3D rime = VfxPrimitives.CreateGroundMark(1.35f * _scale, HyorinmaruIcePalette, patternType: 1, emission: 2.2f);
            rime.Position = new Vector3(pos.X, pos.Y + 0.044f + i * 0.002f, pos.Z);
            rime.Visible = false;
            AddChild(rime);
            _groundTrailRimes.Add(rime);
        }

        _targetFrostRime = VfxPrimitives.CreateGroundMark(3.2f * _scale, HyorinmaruIcePalette, patternType: 1, emission: 2.5f);
        _targetFrostRime.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _targetFrostRime.Visible = false;
        AddChild(_targetFrostRime);
    }

    private void SetupSerpentineDragon()
    {
        _dragonBodyRibbon = VfxPrimitives.CreateDynamicRibbon(HyorinmaruIcePalette, emission: 3.8f, jitterAmp: 0.05f);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "scroll_speed", 6.2f);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "core_width", 0.42f);
        _dragonBodyRibbon.Visible = false;
        AddChild(_dragonBodyRibbon);

        _dragonWingLeft = VfxPrimitives.CreateDynamicRibbon(WingFrostPalette, emission: 2.8f, jitterAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_dragonWingLeft, "scroll_speed", 4.5f);
        VfxPrimitives.SetShaderParam(_dragonWingLeft, "core_width", 0.25f);
        _dragonWingLeft.Visible = false;
        AddChild(_dragonWingLeft);

        _dragonWingRight = VfxPrimitives.CreateDynamicRibbon(WingFrostPalette, emission: 2.8f, jitterAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_dragonWingRight, "scroll_speed", 4.5f);
        VfxPrimitives.SetShaderParam(_dragonWingRight, "core_width", 0.25f);
        _dragonWingRight.Visible = false;
        AddChild(_dragonWingRight);

        // Faceted crystal dragon head cluster (CreateCrystalSpikeMesh cluster!)
        _dragonHeadNode = new Node3D { Visible = false };
        AddChild(_dragonHeadNode);

        Material headMat = VfxPrimitives.CreateCrystalMaterial(HyorinmaruIcePalette, alpha: 0.94f, emission: 2.6f);

        // Snout / skull spire pointing along -Z (dragon forward direction)
        ArrayMesh snoutMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.28f * _scale, 1.15f * _scale, sides: 6);
        MeshInstance3D snout = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = headMat,
            Rotation = new Vector3(-Mathf.Pi * 0.5f, 0.0f, 0.0f),
            Position = new Vector3(0.0f, 0.02f * _scale, 0.20f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(snout);

        // Lower jaw spike
        ArrayMesh jawMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.18f * _scale, 0.78f * _scale, sides: 5);
        MeshInstance3D jaw = new()
        {
            Mesh = jawMesh,
            MaterialOverride = headMat,
            Rotation = new Vector3(-Mathf.Pi * 0.5f - 0.24f, 0.0f, 0.0f),
            Position = new Vector3(0.0f, -0.14f * _scale, 0.14f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(jaw);

        // Swept-back twin crystal dragon horns + cheek fins
        ArrayMesh hornMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.12f * _scale, 1.05f * _scale, sides: 5);
        for (int side = -1; side <= 1; side += 2)
        {
            MeshInstance3D horn = new()
            {
                Mesh = hornMesh,
                MaterialOverride = headMat,
                Position = new Vector3(side * 0.16f * _scale, 0.14f * _scale, 0.15f * _scale),
                Rotation = new Vector3(Mathf.Pi * 0.34f, side * 0.32f, side * -0.22f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadNode.AddChild(horn);

            MeshInstance3D cheek = new()
            {
                Mesh = jawMesh,
                MaterialOverride = headMat,
                Position = new Vector3(side * 0.20f * _scale, -0.02f * _scale, 0.18f * _scale),
                Rotation = new Vector3(Mathf.Pi * 0.44f, side * 0.52f, 0.0f),
                Scale = new Vector3(0.75f, 0.75f, 0.75f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _dragonHeadNode.AddChild(cheek);
        }

        // Glowing icy soul core inside the dragon's skull
        MeshInstance3D headCore = VfxPrimitives.CreateEnergySphere(0.22f * _scale, WhiteFrostPalette, emission: 4.2f, displaceAmp: 0.03f);
        headCore.Position = new Vector3(0.0f, 0.04f * _scale, 0.06f * _scale);
        _dragonHeadNode.AddChild(headCore);

        // 10 dorsal crystal spine fins running down the ice dragon's back
        _dorsalFins.Clear();
        ArrayMesh finMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f * _scale, 0.72f * _scale, sides: 4);
        for (int i = 0; i < DorsalFinCount; i++)
        {
            MeshInstance3D fin = new()
            {
                Mesh = finMesh,
                MaterialOverride = headMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(fin);
            _dorsalFins.Add(fin);
        }
    }

    private void SetupGlacialMonolithsAndShatter()
    {
        ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.24f * _scale, 2.35f * _scale, sides: 6);
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int clusterCount = Mathf.Min(impactPoints.Count, MaxGlacialClusters);

        _glacialSpikes.Clear();
        for (int c = 0; c < clusterCount; c++)
        {
            Vector3 center = impactPoints[c];
            bool isPrimary = center.DistanceSquaredTo(Context.TargetPos) < 0.04f;
            float clusterScale = isPrimary ? 1.15f : 0.78f;
            float clusterDelay = isPrimary ? ImpactTime - 0.12f : ImpactTime + c * 0.04f;

            // Central spire
            Material centerMat = VfxPrimitives.CreateCrystalMaterial(HyorinmaruIcePalette, alpha: 0.88f, emission: 2.1f);
            MeshInstance3D centerMesh = new()
            {
                Mesh = spikeMesh,
                MaterialOverride = centerMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(centerMesh);
            _glacialSpikes.Add(new GlacialSpikeSpec
            {
                Mesh = centerMesh,
                Material = centerMat,
                BasePos = center + new Vector3(0.0f, -0.15f * _scale, 0.0f),
                LeanDir = Vector3.Up,
                WidthScale = 0.95f * clusterScale,
                HeightScale = 1.12f * clusterScale,
                Roll = c * 0.5f,
                Delay = clusterDelay
            });

            // 4-petal angled glacial flower monoliths blooming outward
            for (int p = 0; p < PetalsPerCluster; p++)
            {
                float angle = (p / (float)PetalsPerCluster) * Mathf.Tau + c * 0.45f;
                Vector3 outVec = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
                Material petalMat = VfxPrimitives.CreateCrystalMaterial(HyorinmaruIcePalette, alpha: 0.84f, emission: 1.9f);
                MeshInstance3D petalMesh = new()
                {
                    Mesh = spikeMesh,
                    MaterialOverride = petalMat,
                    Visible = false,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(petalMesh);

                _glacialSpikes.Add(new GlacialSpikeSpec
                {
                    Mesh = petalMesh,
                    Material = petalMat,
                    BasePos = center + outVec * (0.35f * clusterScale * _scale) + new Vector3(0.0f, -0.12f * _scale, 0.0f),
                    LeanDir = (Vector3.Up * 1.15f + outVec * 0.72f).Normalized(),
                    WidthScale = (0.72f + 0.16f * VfxKit.Hash(c, p, 3)) * clusterScale,
                    HeightScale = (0.76f + 0.22f * VfxKit.Hash(c, p, 7)) * clusterScale,
                    Roll = angle,
                    Delay = clusterDelay + 0.03f + p * 0.02f
                });
            }
        }

        // Frost shock rings
        _frostShockInner = VfxPrimitives.CreateShockRing(0.50f, 1.0f, WhiteFrostPalette, emission: 4.2f);
        _frostShockInner.Position = Context.TargetPos + new Vector3(0.0f, 0.09f, 0.0f);
        _frostShockInner.Visible = false;
        AddChild(_frostShockInner);

        _frostShockOuter = VfxPrimitives.CreateShockRing(0.62f, 1.0f, HyorinmaruIcePalette, emission: 3.4f);
        _frostShockOuter.Position = Context.TargetPos + new Vector3(0.0f, 0.13f, 0.0f);
        _frostShockOuter.Visible = false;
        AddChild(_frostShockOuter);

        // Shatter flying shards for Phase 3 blizzard
        ArrayMesh shardMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.10f * _scale, 0.56f * _scale, sides: 5);
        _shards.Clear();
        for (int i = 0; i < BlizzardShardCount; i++)
        {
            Material mat = VfxPrimitives.CreateCrystalMaterial(WhiteFrostPalette, alpha: 0.92f, emission: 3.0f);
            MeshInstance3D shard = new()
            {
                Mesh = shardMesh,
                MaterialOverride = mat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(shard);

            float angle = (i / (float)BlizzardShardCount) * Mathf.Tau + VfxKit.Hash(i, 9, 17) * 0.35f;
            float ringR = Mathf.Lerp(0.4f, 2.2f, VfxKit.Hash(i, 13, 31)) * _scale;
            float h = Mathf.Lerp(0.3f, 1.9f, VfxKit.Hash(i, 29, 41)) * _scale;
            Vector3 velDir = new Vector3(Mathf.Cos(angle), Mathf.Lerp(0.25f, 0.85f, VfxKit.Hash(i, 5, 11)), Mathf.Sin(angle)).Normalized();
            Vector3 axis = new Vector3(VfxKit.Hash(i, 1, 2) - 0.5f, VfxKit.Hash(i, 3, 4) - 0.5f, VfxKit.Hash(i, 5, 6) - 0.5f);
            if (axis.LengthSquared() < 1e-4f) axis = Vector3.Right;

            _shards.Add(new ShardSpec
            {
                Mesh = shard,
                Material = mat,
                StartPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * ringR, h, Mathf.Sin(angle) * ringR),
                Velocity = velDir * (Mathf.Lerp(3.6f, 7.8f, VfxKit.Hash(i, 71, 83)) * _scale),
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(6.0f, 13.0f, VfxKit.Hash(i, 91, 97))
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _dragonDustTrail = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.65f,
            speedMin: 0.6f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: Colors.White,
            endColor: HyorinmaruIcePalette.Primary,
            gravity: new Vector3(0.0f, -0.8f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _dragonDustTrail.Emitting = false;
        AddChild(_dragonDustTrail);

        _diamondBlizzard = VfxPrimitives.CreateContinuousParticles(
            count: 68,
            lifetime: 0.95f,
            speedMin: 1.0f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: Colors.White,
            endColor: HyorinmaruIcePalette.Primary,
            gravity: new Vector3(0.0f, -1.4f, 0.0f),
            direction: Vector3.Down,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _diamondBlizzard.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _diamondBlizzard.EmissionRingRadius = 3.0f * _scale;
        _diamondBlizzard.EmissionRingInnerRadius = 0.2f * _scale;
        _diamondBlizzard.Position = Context.TargetPos + Vector3.Up * (2.6f * _scale);
        _diamondBlizzard.Emitting = false;
        AddChild(_diamondBlizzard);

        _dragonLight = VfxPrimitives.CreateDynamicLight(HyorinmaruIcePalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _dragonLight.Position = _dragonP0;
        AddChild(_dragonLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(HyorinmaruIcePalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.5f * _scale);
        AddChild(_impactLight);
    }

    private void SpawnShatterBlizzardBurst()
    {
        CpuParticles3D shatterBurst = VfxPrimitives.CreateParticleBurst(
            count: 82,
            lifetime: 0.72f,
            speedMin: 3.0f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: Colors.White,
            endColor: HyorinmaruIcePalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        shatterBurst.Position = Context.TargetPos + Vector3.Up * (1.1f * _scale);
        AddChild(shatterBurst);
    }

    private void UpdateHaloAndGroundRime(float t)
    {
        if (_casterHaloPivot is not null && _iceFlowerHalo is not null)
        {
            float bloomIn = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.38f));
            float haloOut = 1.0f - VfxKit.SmoothStep(1.25f, 1.75f, t);
            _casterHaloPivot.Visible = haloOut > 0.01f;
            _casterHaloPivot.Scale = Vector3.One * Mathf.Max(0.05f, bloomIn);
            VfxPrimitives.SetShaderParam(_iceFlowerHalo, "progress", VfxKit.Clamp01(t / 0.32f));
            VfxPrimitives.SetShaderParam(_iceFlowerHalo, "emission_strength", 3.1f * haloOut);
        }

        float rimeFade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);
        for (int i = 0; i < _groundTrailRimes.Count; i++)
        {
            float delay = 0.08f + i * 0.08f;
            MeshInstance3D rime = _groundTrailRimes[i];
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - delay) / 0.24f));
            rime.Visible = t >= delay && rimeFade > 0.01f;
            VfxPrimitives.SetShaderParam(rime, "progress", prog);
            VfxPrimitives.SetShaderParam(rime, "fade", rimeFade * 0.85f);
        }

        if (_targetFrostRime is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.35f) / 0.72f));
            _targetFrostRime.Visible = t >= 0.35f && rimeFade > 0.01f;
            VfxPrimitives.SetShaderParam(_targetFrostRime, "progress", prog);
            VfxPrimitives.SetShaderParam(_targetFrostRime, "fade", rimeFade);
        }
    }

    private void UpdateSerpentineDragon(float t)
    {
        if (_dragonBodyRibbon is null || _dragonWingLeft is null || _dragonWingRight is null || _dragonHeadNode is null)
        {
            return;
        }

        if (t < DragonLaunchStart || t >= DragonEnd)
        {
            _dragonBodyRibbon.Visible = false;
            _dragonWingLeft.Visible = false;
            _dragonWingRight.Visible = false;
            _dragonHeadNode.Visible = false;
            for (int i = 0; i < _dorsalFins.Count; i++)
            {
                _dorsalFins[i].Visible = false;
            }
            return;
        }

        // Head plunges to TargetPos at ImpactTime (1.15s), then coils around TargetPos through ImpactTime + 0.35s
        float flightDuration = ImpactTime - DragonLaunchStart;
        float headProgress = VfxKit.Clamp01((t - DragonLaunchStart) / flightDuration);
        float coilProgress = VfxKit.Clamp01((t - ImpactTime) / 0.35f);
        float tailProgress = VfxKit.Clamp01((t - (DragonLaunchStart + 0.28f)) / (DragonEnd - (DragonLaunchStart + 0.28f)));
        float alpha = VfxKit.Clamp01((t - DragonLaunchStart) / 0.14f) * (1.0f - VfxKit.SmoothStep(DragonEnd - 0.18f, DragonEnd, t));

        float headU = VfxKit.EaseInOutSine(headProgress) + coilProgress * 0.45f;
        float tailU = Mathf.Max(0.0f, Mathf.Min(headU - 0.18f, VfxKit.EaseOutCubic(tailProgress) * 0.96f));

        _dragonBodyRibbon.Visible = alpha > 0.01f;
        for (int s = 0; s < BodySamples; s++)
        {
            float frac = s / (float)(BodySamples - 1);
            float u = Mathf.Lerp(tailU, headU, frac);
            _bodyBuffer[s] = EvaluateDragonSpline(u, t);
        }

        VfxPrimitives.UpdateRibbon(_dragonBodyRibbon, _bodyBuffer, 0.65f * _scale * alpha, 1.15f * _scale * alpha);
        VfxPrimitives.SetShaderParam(_dragonBodyRibbon, "alpha_scale", alpha);

        // Dragon head positioned at spline head (kept visible and scaled 1.85x through ImpactTime + 0.35s)
        Vector3 headPos = _bodyBuffer[BodySamples - 1];
        Vector3 prevPos = _bodyBuffer[Math.Max(0, BodySamples - 3)];
        Vector3 fwd = (headPos - prevPos).LengthSquared() > 1e-5f ? (headPos - prevPos).Normalized() : _flightDir;

        _dragonHeadNode.Visible = alpha > 0.01f;
        if (_dragonHeadNode.Visible)
        {
            Vector3 upHint = Mathf.Abs(fwd.Dot(Vector3.Up)) > 0.92f ? _flightPerp : Vector3.Up;
            Vector3 zAxis = -fwd;
            Vector3 xAxis = upHint.Cross(zAxis).Normalized();
            Vector3 yAxis = zAxis.Cross(xAxis).Normalized();
            float headScale = 1.85f * (1.0f - 0.18f * VfxKit.SmoothStep(DragonEnd - 0.16f, DragonEnd, t));
            _dragonHeadNode.Transform = new Transform3D(
                new Basis(xAxis * headScale, yAxis * headScale, zAxis * headScale),
                headPos);
        }

        // 10 dorsal crystal spine fins aligned along the dragon's back
        for (int i = 0; i < _dorsalFins.Count; i++)
        {
            MeshInstance3D fin = _dorsalFins[i];
            if (alpha <= 0.01f || headU - tailU < 0.08f)
            {
                fin.Visible = false;
                continue;
            }

            float spineFrac = 0.14f + (i / (float)Math.Max(1, _dorsalFins.Count - 1)) * 0.76f;
            float u = Mathf.Lerp(tailU, headU, spineFrac);
            Vector3 finPos = EvaluateDragonSpline(u, t);
            Vector3 nextFinPos = EvaluateDragonSpline(Mathf.Min(headU, u + 0.03f), t);
            Vector3 tangent = (nextFinPos - finPos).LengthSquared() > 1e-5f ? (nextFinPos - finPos).Normalized() : fwd;
            Vector3 side = tangent.Cross(Vector3.Up);
            side = side.LengthSquared() > 1e-5f ? side.Normalized() : _flightPerp;
            Vector3 dorsalUp = side.Cross(tangent).Normalized();
            Vector3 sweptDir = (dorsalUp * 0.84f - tangent * 0.54f).Normalized();

            float finProfile = (0.72f + 0.45f * Mathf.Sin(spineFrac * Mathf.Pi)) * alpha;
            fin.Visible = true;
            fin.Transform = BuildCrystalTransform(finPos, sweptDir, new Vector3(finProfile, finProfile * 1.15f, finProfile), 0.0f);
        }

        // 2 sweeping translucent ice-wing ribbons flanking the upper torso
        float shoulderU = Mathf.Lerp(tailU, headU, 0.72f);
        Vector3 shoulderPos = EvaluateDragonSpline(shoulderU, t);
        Vector3 shoulderAhead = EvaluateDragonSpline(Mathf.Min(headU, shoulderU + 0.04f), t);
        Vector3 torsoFwd = (shoulderAhead - shoulderPos).LengthSquared() > 1e-5f
            ? (shoulderAhead - shoulderPos).Normalized()
            : fwd;
        Vector3 wingSide = torsoFwd.Cross(Vector3.Up);
        wingSide = wingSide.LengthSquared() > 1e-5f ? wingSide.Normalized() : _flightPerp;
        Vector3 wingUp = wingSide.Cross(torsoFwd).Normalized();

        float wingFlap = Mathf.Sin(t * 9.0f) * 0.42f * _scale;
        BuildWingRibbon(_leftWingBuffer, shoulderPos, -wingSide, torsoFwd, wingUp, wingFlap);
        BuildWingRibbon(_rightWingBuffer, shoulderPos, wingSide, torsoFwd, wingUp, wingFlap);

        bool wingsActive = alpha > 0.01f && headProgress > 0.12f;
        _dragonWingLeft.Visible = wingsActive;
        _dragonWingRight.Visible = wingsActive;
        if (wingsActive)
        {
            VfxPrimitives.UpdateRibbon(_dragonWingLeft, _leftWingBuffer, 0.58f * _scale * alpha, 0.08f * _scale * alpha);
            VfxPrimitives.UpdateRibbon(_dragonWingRight, _rightWingBuffer, 0.58f * _scale * alpha, 0.08f * _scale * alpha);
            VfxPrimitives.SetShaderParam(_dragonWingLeft, "alpha_scale", alpha * 0.78f);
            VfxPrimitives.SetShaderParam(_dragonWingRight, "alpha_scale", alpha * 0.78f);
        }

        if (_dragonDustTrail is not null)
        {
            _dragonDustTrail.Position = headPos;
        }
        if (_dragonLight is not null)
        {
            _dragonLight.Position = headPos;
        }
    }

    private Vector3 EvaluateDragonSpline(float u, float t)
    {
        if (u <= 1.0f)
        {
            Vector3 basePt = VfxKit.BezierCubic(_dragonP0, _dragonP1, _dragonP2, _dragonP3, u);
            float envelope = Mathf.Sin(u * Mathf.Pi);
            float waveSide = Mathf.Sin(u * 10.5f - t * 8.5f) * 0.62f * _scale * envelope;
            float waveUp = Mathf.Cos(u * 8.5f - t * 7.2f) * 0.34f * _scale * envelope;
            return basePt + _flightPerp * waveSide + Vector3.Up * waveUp;
        }

        // Smooth helical coil around TargetPos through ImpactTime + 0.35s
        float cu = u - 1.0f;
        float coilEnv = VfxKit.SmoothStep(0.0f, 0.12f, cu);
        float theta = cu * 14.0f;
        float coilRadius = 1.50f * _scale * coilEnv;
        Vector3 coilOffset = (_flightDir * Mathf.Sin(theta) + _flightPerp * Mathf.Cos(theta)) * coilRadius
            + Vector3.Up * (cu * 3.4f * _scale);
        return _dragonP3 + coilOffset;
    }

    private void BuildWingRibbon(Vector3[] buffer, Vector3 root, Vector3 sideDir, Vector3 fwdDir, Vector3 upDir, float flapOffset)
    {
        Vector3 mid = root + sideDir * (1.25f * _scale) + upDir * ((0.55f * _scale) + flapOffset) - fwdDir * (0.45f * _scale);
        Vector3 tip = root + sideDir * (2.55f * _scale) + upDir * ((0.85f * _scale) + flapOffset * 1.4f) - fwdDir * (1.45f * _scale);

        for (int i = 0; i < WingSamples; i++)
        {
            float u = i / (float)(WingSamples - 1);
            buffer[i] = VfxKit.BezierQuad(root, mid, tip, u);
        }
    }

    private void UpdateGlacialMonoliths(float t)
    {
        float shatterDissolve = VfxKit.SmoothStep(ShatterTime, Duration - 0.10f, t);
        float flashPulse = VfxKit.Bell(t - ShatterTime, 0.02f, 0.12f);

        for (int i = 0; i < _glacialSpikes.Count; i++)
        {
            GlacialSpikeSpec s = _glacialSpikes[i];
            if (t < s.Delay || shatterDissolve >= 0.995f)
            {
                s.Mesh.Visible = false;
                continue;
            }

            s.Mesh.Visible = true;
            float riseU = VfxKit.Clamp01((t - s.Delay) / 0.24f);
            float hPop = riseU < 1.0f ? Mathf.Max(0.05f, VfxKit.EaseOutBack(riseU)) : 1.0f;
            float wPop = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(riseU));
            float shrink = Mathf.Lerp(1.0f, 0.25f, shatterDissolve);

            Vector3 localScale = new(
                s.WidthScale * wPop * shrink * (1.0f + 0.14f * flashPulse),
                s.HeightScale * hPop * shrink,
                s.WidthScale * wPop * shrink * (1.0f + 0.14f * flashPulse));
            s.Mesh.Transform = BuildCrystalTransform(s.BasePos, s.LeanDir, localScale, s.Roll);

            float emission = Mathf.Lerp(2.0f, 6.2f, flashPulse) * (1.0f - 0.55f * shatterDissolve);
            float alpha = 0.86f * (1.0f - shatterDissolve);
            UpdateCrystalMaterial(s.Material, emission, alpha, shatterDissolve, flashPulse);
        }
    }

    private void UpdateShatterAndRings(float t)
    {
        UpdateShockRing(_frostShockInner, t - ImpactTime, 0.72f, 4.2f * _scale, Colors.White, 4.4f);
        UpdateShockRing(_frostShockOuter, t - (ImpactTime + 0.10f), 0.88f, 4.8f * _scale, HyorinmaruIcePalette.Primary, 3.6f);

        float shatterAge = t - ShatterTime;
        if (shatterAge < 0.0f)
        {
            for (int i = 0; i < _shards.Count; i++)
            {
                _shards[i].Mesh.Visible = false;
            }
            return;
        }

        float life = 0.58f;
        float diss = VfxKit.SmoothStep(0.18f, life, shatterAge);
        for (int i = 0; i < _shards.Count; i++)
        {
            ShardSpec s = _shards[i];
            if (shatterAge >= life)
            {
                s.Mesh.Visible = false;
                continue;
            }

            s.Mesh.Visible = true;
            Vector3 grav = new(0.0f, -2.5f * shatterAge * shatterAge, 0.0f);
            s.Mesh.Position = s.StartPos + s.Velocity * shatterAge + grav;
            s.Mesh.Rotation = s.SpinAxis * (shatterAge * s.SpinSpeed);
            s.Mesh.Scale = Vector3.One * Mathf.Lerp(1.0f, 0.15f, diss);
            UpdateCrystalMaterial(s.Material, 3.2f * (1.0f - 0.5f * diss), 0.92f * (1.0f - diss), diss, 0.35f);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_dragonDustTrail is not null)
        {
            _dragonDustTrail.Emitting = t >= DragonLaunchStart && t < ImpactTime + 0.12f;
        }

        if (_diamondBlizzard is not null)
        {
            _diamondBlizzard.Emitting = t >= ImpactTime && t < Duration - 0.25f;
        }

        if (_dragonLight is not null)
        {
            _dragonLight.LightEnergy = VfxKit.Span(t, DragonLaunchStart, DragonEnd, 0.18f) * 5.0f;
        }

        if (_impactLight is not null)
        {
            float freezeGlow = VfxKit.Bell(t - ImpactTime, 0.04f, 0.52f) * 7.5f;
            float shatterGlow = VfxKit.Bell(t - ShatterTime, 0.02f, 0.32f) * 6.0f;
            float tailFade = 1.0f - VfxKit.SmoothStep(2.15f, Duration, t);
            _impactLight.LightEnergy = (freezeGlow + shatterGlow) * tailFade;
        }
    }

    private static void UpdateCrystalMaterial(Material mat, float emission, float alpha, float dissolve, float flash)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", HyorinmaruIcePalette.Secondary.Lerp(Colors.White, flash * 0.85f));
            sm.SetShaderParameter("rim_color", HyorinmaruIcePalette.Primary.Lerp(Colors.White, flash));
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            Color col = HyorinmaruIcePalette.Primary.Lerp(Colors.White, flash);
            std.AlbedoColor = new Color(col.R, col.G, col.B, alpha * (1.0f - dissolve));
            std.Emission = col;
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static void UpdateShockRing(MeshInstance3D? ring, float age, float dur, float maxRadius, Color tint, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= dur)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / dur);
        float radius = Mathf.Lerp(0.45f, maxRadius, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Scale = new Vector3(radius, 1.0f, radius);
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }

    private static Transform3D BuildCrystalTransform(Vector3 origin, Vector3 yDir, Vector3 localScale, float roll)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        Basis b = new(x, y, z);
        if (Mathf.Abs(roll) > 1e-5f)
        {
            b = b.Rotated(y, roll);
        }

        return new Transform3D(new Basis(b.X * localScale.X, b.Y * localScale.Y, b.Z * localScale.Z), origin);
    }
}
