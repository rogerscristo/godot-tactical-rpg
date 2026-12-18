using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Miniature Rose (Poor Man's Rose) VFX:
/// Phase 1 (0.0-0.65s): ominous pulsing scarlet-crimson beacon core with tightening magma floor
/// cracks and an inward suction shock ring at TargetPos.
/// Phase 2 (0.65-2.10s): detonates at 1.05s into a scorching crimson-gold pillar crowned at
/// Y = 2.5..4.1m by a 3-tier blooming fiery Rose Cloud of 14 unfurling crimson-amber petal shells
/// silhouetted against dark-charcoal mix-blended fallout smoke puffs, sweeping 3 concentric blast
/// shock rings across affected tiles while raining glowing fallout ash.
/// Phase 3 (2.10-2.85s): petals unfurl wider and dissolve into dark charcoal ash clouds and embers.
/// </summary>
[VfxSpell("rose_bomb")]
public sealed partial class RoseBombVfx : VfxBaseEffect
{
    private const float Phase1End = 0.65f;
    private const float Phase2End = 2.10f;
    private const int PetalCount = 14;
    private const int SmokePuffCount = 10;
    private const int ShockRingCount = 3;

    private static readonly VfxPalette CrimsonRosePalette = new(
        Core: new Color(1.00f, 0.78f, 0.34f, 1.0f),
        Primary: new Color(1.00f, 0.33f, 0.10f, 1.0f), // Coral-orange #FF551A
        Secondary: new Color(0.72f, 0.06f, 0.14f, 1.0f), // Deep crimson #B80F24
        DarkAccent: new Color(0.10f, 0.03f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.42f, 0.16f, 1.0f));

    private static readonly VfxPalette InnerBudPalette = new(
        Core: new Color(1.00f, 0.88f, 0.52f, 1.0f),
        Primary: new Color(1.00f, 0.44f, 0.14f, 1.0f),
        Secondary: new Color(0.80f, 0.08f, 0.16f, 1.0f),
        DarkAccent: new Color(0.14f, 0.03f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.54f, 0.22f, 1.0f));

    private static readonly VfxPalette PillarCorePalette = new(
        Core: new Color(1.00f, 0.92f, 0.64f, 1.0f),
        Primary: new Color(1.00f, 0.48f, 0.12f, 1.0f),
        Secondary: new Color(0.72f, 0.06f, 0.14f, 1.0f),
        DarkAccent: new Color(0.12f, 0.03f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.45f, 0.14f, 1.0f));

    private static readonly Color SmokeBodyColor = new(0.08f, 0.06f, 0.07f, 0.90f);
    private static readonly Color SmokeRimColor = new(0.56f, 0.10f, 0.08f, 1.0f);

    private sealed class PetalSpec
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D PetalMesh { get; init; }
        public required int Tier { get; init; }
        public required float BaseYaw { get; init; }
        public required float BaseHeight { get; init; }
        public required float ClosedTiltRad { get; init; }
        public required float OpenTiltRad { get; init; }
        public required float RollRad { get; init; }
        public required float BaseEmission { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class SmokePuffSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Vector3 BaseOffset { get; init; }
        public required Vector3 DriftDir { get; init; }
        public required float BaseScale { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class BlastRingSpec
    {
        public required MeshInstance3D Ring { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float StartTime { get; init; }
        public required float TravelDuration { get; init; }
        public required float MaxScale { get; init; }
    }

    private readonly List<PetalSpec> _petals = new();
    private readonly List<SmokePuffSpec> _smokePuffs = new();
    private readonly List<BlastRingSpec> _blastRings = new();
    private readonly List<MeshInstance3D> _tileCracks = new();

    private float _scale;
    private float _aoeRadius;
    private Vector3 _targetPos;

    private MeshInstance3D? _beaconCore;
    private MeshInstance3D? _suctionRing;
    private StandardMaterial3D? _suctionRingMat;
    private MeshInstance3D? _suctionVortex;
    private MeshInstance3D? _centerGroundMark;

    private MeshInstance3D? _detonationPillar;
    private MeshInstance3D? _detonationPillarCore;
    private MeshInstance3D? _roseStemBaseGlow;

    private CpuParticles3D? _falloutSmokeParticles;
    private CpuParticles3D? _falloutAshEmbers;
    private OmniLight3D? _beaconLight;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.85f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _targetPos = Context.TargetPos;
        _aoeRadius = ComputeAoeRadius();

        SetupBeaconAndGround();
        SetupDetonationPillar();
        SetupRoseCloudAndSmoke();
        SetupBlastRingsAndParticles();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.60f, 0.46f, -3.5f);

        // Glowing crimson-amber fallout ember burst from the rose crown
        CpuParticles3D emberBurst = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 1.35f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: CrimsonRosePalette.Core,
            endColor: CrimsonRosePalette.Secondary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        emberBurst.Position = _targetPos + Vector3.Up * (3.15f * _scale);
        AddChild(emberBurst);

        // Mix-blended dark fallout smoke puff burst using GetSmokeTexture()
        CpuParticles3D darkFalloutBurst = CreateSmokeParticleBurst(
            count: 34,
            lifetime: 1.45f,
            speedMin: 1.6f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.45f * _scale,
            scaleMax: 0.95f * _scale,
            startColor: new Color(0.11f, 0.07f, 0.08f, 0.88f),
            endColor: new Color(0.05f, 0.04f, 0.05f, 0.0f),
            gravity: new Vector3(0.0f, -0.55f, 0.0f),
            spread: 165.0f);
        darkFalloutBurst.Position = _targetPos + Vector3.Up * (2.85f * _scale);
        AddChild(darkFalloutBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateBeaconAndGround(t);
        UpdateDetonationPillar(t);
        UpdateRoseCloudAndSmoke(t);
        UpdateBlastRingsAndParticles(t);
        UpdateLights(t);
    }

    private float ComputeAoeRadius()
    {
        float maxDist = 2.8f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = _targetPos.DistanceTo(points[i]) + 1.15f * _scale;
            if (d > maxDist)
            {
                maxDist = d;
            }
        }

        return Mathf.Clamp(maxDist, 2.6f * _scale, 6.2f * _scale);
    }

    private void SetupBeaconAndGround()
    {
        _beaconCore = VfxPrimitives.CreateEnergySphere(
            0.44f * _scale,
            CrimsonRosePalette,
            emission: 2.2f,
            displaceAmp: 0.06f * _scale);
        _beaconCore.Position = _targetPos + Vector3.Up * (0.60f * _scale);
        AddChild(_beaconCore);

        _suctionVortex = VfxPrimitives.CreateEnergyCylinder(
            0.95f * _scale,
            0.35f * _scale,
            1.25f * _scale,
            CrimsonRosePalette,
            emission: 1.5f,
            scroll: new Vector2(0.8f, 1.8f));
        VfxPrimitives.SetShaderParam(_suctionVortex, "hollow_center", 0.82f);
        _suctionVortex.Position = _targetPos + Vector3.Up * (0.625f * _scale);
        AddChild(_suctionVortex);

        _suctionRing = VfxPrimitives.CreateShockRing(
            0.65f * _scale,
            1.05f * _scale,
            CrimsonRosePalette,
            emission: 1.65f);
        _suctionRingMat = _suctionRing.MaterialOverride as StandardMaterial3D;
        _suctionRing.Position = _targetPos + Vector3.Up * (0.12f * _scale);
        AddChild(_suctionRing);

        _centerGroundMark = VfxPrimitives.CreateGroundMark(
            Mathf.Min(3.2f * _scale, _aoeRadius * 0.92f),
            CrimsonRosePalette,
            patternType: 2,
            emission: 1.7f);
        _centerGroundMark.Position = _targetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_centerGroundMark);

        _tileCracks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(_targetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(
                0.86f * _scale,
                CrimsonRosePalette,
                patternType: 2,
                emission: 1.55f);
            crack.Position = points[i] + new Vector3(0.0f, 0.042f, 0.0f);
            crack.Visible = false;
            AddChild(crack);
            _tileCracks.Add(crack);
        }
    }

    private void SetupDetonationPillar()
    {
        float pillarHeight = 2.8f * _scale;
        _detonationPillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.55f * _scale,
            bottomRadius: 0.95f * _scale,
            height: pillarHeight,
            CrimsonRosePalette,
            emission: 1.8f,
            scroll: new Vector2(0.25f, -2.4f));
        VfxPrimitives.SetShaderParam(_detonationPillar, "vertical_fade", 0.22f);
        _detonationPillar.Position = _targetPos + Vector3.Up * (pillarHeight * 0.5f);
        _detonationPillar.Visible = false;
        AddChild(_detonationPillar);

        _detonationPillarCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.28f * _scale,
            bottomRadius: 0.52f * _scale,
            height: pillarHeight * 0.96f,
            PillarCorePalette,
            emission: 2.2f,
            scroll: new Vector2(-0.15f, -3.2f));
        VfxPrimitives.SetShaderParam(_detonationPillarCore, "vertical_fade", 0.25f);
        _detonationPillarCore.Position = _targetPos + Vector3.Up * (pillarHeight * 0.48f);
        _detonationPillarCore.Visible = false;
        AddChild(_detonationPillarCore);

        _roseStemBaseGlow = VfxPrimitives.CreateEnergySphere(
            0.78f * _scale,
            PillarCorePalette,
            emission: 2.1f,
            displaceAmp: 0.08f * _scale);
        _roseStemBaseGlow.Position = _targetPos + Vector3.Up * (2.65f * _scale);
        _roseStemBaseGlow.Visible = false;
        AddChild(_roseStemBaseGlow);
    }

    private void SetupRoseCloudAndSmoke()
    {
        _petals.Clear();
        _smokePuffs.Clear();

        // 3-tier blooming fiery Rose Cloud (14 curved, tilted, unfurling petal shells at Y = 2.5..4.1m):
        // Tier 1 (4 inner bud petals), Tier 2 (5 middle bloom petals), Tier 3 (5 outer unfurling petals)
        int[] tierCounts = { 4, 5, 5 };
        float[] tierHeights = { 3.38f, 3.12f, 2.84f };
        float[] tierRadii = { 0.46f, 0.88f, 1.32f };
        float[] tierThickness = { 0.52f, 0.74f, 0.94f };
        float[] tierClosedDeg = { 74.0f, 60.0f, 44.0f };
        float[] tierOpenDeg = { 54.0f, 34.0f, 14.0f };
        float[] tierYawOffset = { 0.20f, 0.65f, 0.12f };
        float[] tierEmission = { 1.80f, 1.68f, 1.54f };
        float[] tierDelays = { 0.0f, 0.06f, 0.12f };

        for (int tier = 0; tier < 3; tier++)
        {
            int count = tierCounts[tier];
            VfxPalette petalPalette = tier == 0 ? InnerBudPalette : CrimsonRosePalette;

            for (int i = 0; i < count; i++)
            {
                float angle = tierYawOffset[tier] + (i / (float)count) * Mathf.Tau;
                float heightJitter = (VfxKit.Hash(tier, i, 17) - 0.5f) * 0.14f;
                float rollJitter = (VfxKit.Hash(tier, i, 31) - 0.5f) * 0.22f;

                Node3D pivot = new()
                {
                    Position = _targetPos + Vector3.Up * ((tierHeights[tier] + heightJitter) * _scale),
                    Rotation = new Vector3(0.0f, angle, 0.0f),
                    Visible = false
                };
                AddChild(pivot);

                MeshInstance3D petal = VfxPrimitives.CreateSlashArc(
                    radius: tierRadii[tier] * _scale,
                    arcAngleDeg: tier == 0 ? 132.0f : (tier == 1 ? 124.0f : 118.0f),
                    thickness: tierThickness[tier] * _scale,
                    petalPalette,
                    emission: tierEmission[tier]);
                VfxPrimitives.SetShaderParam(petal, "trail_length", 1.38f);
                VfxPrimitives.SetShaderParam(petal, "progress", 0.92f);
                VfxPrimitives.SetShaderParam(petal, "noise_scale", 4.5f);
                pivot.AddChild(petal);

                _petals.Add(new PetalSpec
                {
                    Pivot = pivot,
                    PetalMesh = petal,
                    Tier = tier,
                    BaseYaw = angle,
                    BaseHeight = (tierHeights[tier] + heightJitter) * _scale,
                    ClosedTiltRad = Mathf.DegToRad(tierClosedDeg[tier]),
                    OpenTiltRad = Mathf.DegToRad(tierOpenDeg[tier]),
                    RollRad = rollJitter,
                    BaseEmission = tierEmission[tier],
                    Delay = tierDelays[tier] + i * 0.012f
                });
            }
        }

        // Dark charcoal mix-blended fallout smoke puffs cupping the underside & rim of the rose cloud
        SphereMesh puffSphere = new()
        {
            Radius = 0.52f * _scale,
            Height = 0.92f * _scale,
            RadialSegments = 20,
            Rings = 12
        };

        for (int i = 0; i < SmokePuffCount; i++)
        {
            bool isCrownSmoke = i < 4;
            float angle = (i / (float)(isCrownSmoke ? 4 : 6)) * Mathf.Tau + (isCrownSmoke ? 0.4f : 0.0f);
            float radial = (isCrownSmoke ? 0.62f : 1.24f) * _scale;
            float height = (isCrownSmoke ? 3.55f : 2.52f + 0.28f * VfxKit.Hash(i, 9, 23)) * _scale;

            Vector3 offset = new(Mathf.Cos(angle) * radial, height, Mathf.Sin(angle) * radial);
            Vector3 drift = new Vector3(Mathf.Cos(angle), isCrownSmoke ? 0.65f : 0.28f, Mathf.Sin(angle)).Normalized();

            StandardMaterial3D smokeMat = VfxPrimitives.CreateSmokePuffMaterial(
                SmokeBodyColor,
                SmokeRimColor,
                alpha: isCrownSmoke ? 0.80f : 0.88f);

            MeshInstance3D puff = new()
            {
                Mesh = puffSphere,
                MaterialOverride = smokeMat,
                Position = _targetPos + offset,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _smokePuffs.Add(new SmokePuffSpec
            {
                Mesh = puff,
                Material = smokeMat,
                BaseOffset = offset,
                DriftDir = drift,
                BaseScale = (isCrownSmoke ? 0.95f : 1.22f) * (0.88f + 0.24f * VfxKit.Hash(i, 41, 7)),
                Delay = i * 0.025f
            });
        }
    }

    private void SetupBlastRingsAndParticles()
    {
        _blastRings.Clear();
        for (int i = 0; i < ShockRingCount; i++)
        {
            float baseInner = 0.40f * _scale;
            float baseOuter = (0.76f + i * 0.10f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                baseInner,
                baseOuter,
                CrimsonRosePalette,
                emission: 1.72f - i * 0.12f);
            StandardMaterial3D? mat = ring.MaterialOverride as StandardMaterial3D;
            ring.Position = _targetPos + new Vector3(0.0f, (0.09f + i * 0.03f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _blastRings.Add(new BlastRingSpec
            {
                Ring = ring,
                Material = mat!,
                StartTime = ImpactTime - 0.06f + i * 0.16f,
                TravelDuration = 0.72f,
                MaxScale = (_aoeRadius / baseOuter) * (0.90f + i * 0.08f)
            });
        }

        // Continuous dark fallout ash cloud emitter using GetSmokeTexture() + additive: false
        _falloutSmokeParticles = CreateSmokeContinuousParticles(
            count: 26,
            lifetime: 1.05f,
            speedMin: 0.9f * _scale,
            speedMax: 2.3f * _scale,
            scaleMin: 0.42f * _scale,
            scaleMax: 0.88f * _scale,
            startColor: new Color(0.10f, 0.07f, 0.08f, 0.78f),
            endColor: new Color(0.05f, 0.04f, 0.05f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f);
        _falloutSmokeParticles.Position = _targetPos + Vector3.Up * (2.65f * _scale);
        _falloutSmokeParticles.Emitting = false;
        AddChild(_falloutSmokeParticles);

        // Glowing falling fallout embers
        _falloutAshEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 1.25f,
            speedMin: 0.6f * _scale,
            speedMax: 2.1f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: CrimsonRosePalette.Core,
            endColor: CrimsonRosePalette.Secondary,
            gravity: new Vector3(0.0f, -1.65f, 0.0f),
            direction: Vector3.Down,
            spread: 145.0f,
            starSprite: false,
            additive: true);
        _falloutAshEmbers.Position = _targetPos + Vector3.Up * (3.05f * _scale);
        _falloutAshEmbers.Emitting = false;
        AddChild(_falloutAshEmbers);
    }

    private void SetupLights()
    {
        _beaconLight = VfxPrimitives.CreateDynamicLight(
            CrimsonRosePalette.LightColor,
            energy: 0.0f,
            range: 5.5f * _scale);
        _beaconLight.Position = _targetPos + Vector3.Up * (0.75f * _scale);
        AddChild(_beaconLight);

        _detonationLight = VfxPrimitives.CreateDynamicLight(
            CrimsonRosePalette.LightColor,
            energy: 0.0f,
            range: 8.5f * _scale);
        _detonationLight.Position = _targetPos + Vector3.Up * (2.8f * _scale);
        AddChild(_detonationLight);
    }

    private void UpdateBeaconAndGround(float t)
    {
        if (_beaconCore is not null)
        {
            float p1 = VfxKit.Clamp01(t / Phase1End);
            float pulse = 1.0f + 0.18f * Mathf.Sin(t * 22.0f);
            float compress = t < Phase1End
                ? Mathf.Lerp(0.32f, 1.05f, VfxKit.EaseOutCubic(p1)) * pulse
                : Mathf.Lerp(1.05f, 0.18f, VfxKit.SmoothStep(Phase1End, ImpactTime, t));
            bool visible = t <= ImpactTime + 0.05f;
            _beaconCore.Visible = visible;
            if (visible)
            {
                _beaconCore.Scale = Vector3.One * compress;
                float fade = t < Phase1End ? 1.0f : 1.0f - VfxKit.SmoothStep(ImpactTime - 0.04f, ImpactTime + 0.05f, t);
                VfxPrimitives.SetShaderParam(_beaconCore, "alpha_scale", fade);
            }
        }

        if (_suctionVortex is not null)
        {
            float suctionVis = VfxKit.Span(t, 0.04f, ImpactTime + 0.04f, 0.12f);
            _suctionVortex.Visible = suctionVis > 0.005f;
            if (_suctionVortex.Visible)
            {
                float tighten = 1.0f - 0.58f * VfxKit.SmoothStep(0.0f, ImpactTime, t);
                _suctionVortex.Scale = new Vector3(tighten, 1.0f, tighten);
                _suctionVortex.Rotation = new Vector3(0.0f, t * 3.8f, 0.0f);
                VfxPrimitives.SetShaderParam(_suctionVortex, "alpha_scale", 0.72f * suctionVis);
            }
        }

        if (_suctionRing is not null && _suctionRingMat is not null)
        {
            float ringVis = VfxKit.Span(t, 0.0f, Phase1End + 0.15f, 0.10f);
            _suctionRing.Visible = ringVis > 0.005f;
            if (_suctionRing.Visible)
            {
                float u = VfxKit.Clamp01(t / (Phase1End + 0.12f));
                float s = Mathf.Lerp(2.15f, 0.28f, VfxKit.EaseInCubic(u));
                _suctionRing.Scale = new Vector3(s, 1.0f, s);
                _suctionRing.Rotation = new Vector3(0.0f, -t * 2.5f, 0.0f);
                Color c = CrimsonRosePalette.Primary;
                _suctionRingMat.AlbedoColor = new Color(c.R, c.G, c.B, 0.85f * ringVis);
            }
        }

        if (_centerGroundMark is not null)
        {
            float progress = t < Phase1End
                ? Mathf.Lerp(0.18f, 0.65f, VfxKit.EaseOutQuad(t / Phase1End))
                : Mathf.Lerp(0.65f, 1.0f, VfxKit.SmoothStep(Phase1End, ImpactTime + 0.12f, t));
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.10f, Duration, t);
            _centerGroundMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_centerGroundMark, "progress", progress);
            VfxPrimitives.SetShaderParam(_centerGroundMark, "fade", fade);
        }

        float tileCrackOpen = VfxKit.SmoothStep(ImpactTime - 0.05f, ImpactTime + 0.15f, t);
        float tileCrackFade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.12f, Duration, t);
        for (int i = 0; i < _tileCracks.Count; i++)
        {
            MeshInstance3D crack = _tileCracks[i];
            crack.Visible = tileCrackOpen > 0.01f && tileCrackFade > 0.01f;
            if (crack.Visible)
            {
                VfxPrimitives.SetShaderParam(crack, "progress", tileCrackOpen);
                VfxPrimitives.SetShaderParam(crack, "fade", tileCrackFade);
            }
        }
    }

    private void UpdateDetonationPillar(float t)
    {
        float erupt = VfxKit.SmoothStep(Phase1End, ImpactTime + 0.04f, t);
        float dissolve = VfxKit.SmoothStep(Phase2End - 0.25f, Phase2End + 0.45f, t);
        float pillarAlpha = erupt * (1.0f - dissolve);

        bool visible = pillarAlpha > 0.01f;
        if (_detonationPillar is not null)
        {
            _detonationPillar.Visible = visible;
            if (visible)
            {
                float hScale = Mathf.Lerp(0.22f, 1.0f, VfxKit.EaseOutBack(erupt));
                float wScale = Mathf.Lerp(0.55f, 1.08f, erupt) * (1.0f + 0.18f * dissolve);
                _detonationPillar.Scale = new Vector3(wScale, hScale, wScale);
                _detonationPillar.Position = _targetPos + Vector3.Up * (1.40f * _scale * hScale);
                _detonationPillar.Rotation = new Vector3(0.0f, t * 1.4f, 0.0f);
                VfxPrimitives.SetShaderParam(_detonationPillar, "alpha_scale", 0.90f * pillarAlpha);
                VfxPrimitives.SetShaderParam(_detonationPillar, "dissolve", dissolve * 0.85f);
            }
        }

        if (_detonationPillarCore is not null)
        {
            _detonationPillarCore.Visible = visible;
            if (visible)
            {
                float hScale = Mathf.Lerp(0.25f, 1.02f, VfxKit.EaseOutCubic(erupt));
                float wScale = Mathf.Lerp(0.45f, 1.0f, erupt) * (1.0f - 0.35f * dissolve);
                _detonationPillarCore.Scale = new Vector3(wScale, hScale, wScale);
                _detonationPillarCore.Position = _targetPos + Vector3.Up * (1.34f * _scale * hScale);
                _detonationPillarCore.Rotation = new Vector3(0.0f, -t * 2.1f, 0.0f);
                VfxPrimitives.SetShaderParam(_detonationPillarCore, "alpha_scale", 0.95f * pillarAlpha);
                VfxPrimitives.SetShaderParam(_detonationPillarCore, "dissolve", dissolve);
            }
        }

        if (_roseStemBaseGlow is not null)
        {
            float glowVis = VfxKit.SmoothStep(Phase1End + 0.10f, ImpactTime + 0.06f, t) * (1.0f - dissolve);
            _roseStemBaseGlow.Visible = glowVis > 0.01f;
            if (_roseStemBaseGlow.Visible)
            {
                float pulse = 1.0f + 0.08f * Mathf.Sin(t * 11.0f);
                _roseStemBaseGlow.Scale = Vector3.One * (Mathf.Lerp(0.4f, 1.05f, erupt) * pulse);
                VfxPrimitives.SetShaderParam(_roseStemBaseGlow, "alpha_scale", 0.85f * glowVis);
                VfxPrimitives.SetShaderParam(_roseStemBaseGlow, "dissolve", dissolve);
            }
        }
    }

    private void UpdateRoseCloudAndSmoke(float t)
    {
        float bloomStart = Phase1End + 0.08f;
        float spinPhase = Mathf.Max(0.0f, t - bloomStart);

        for (int i = 0; i < _petals.Count; i++)
        {
            PetalSpec p = _petals[i];
            float localStart = bloomStart + p.Delay;
            float rise = VfxKit.SmoothStep(localStart, ImpactTime + 0.12f + p.Delay * 0.5f, t);
            float phase3Unfurl = VfxKit.SmoothStep(Phase2End - 0.15f, Duration, t);
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End + 0.05f + p.Delay * 0.4f, Duration - 0.08f, t);

            bool active = rise > 0.01f && fade > 0.01f;
            p.Pivot.Visible = active;
            if (!active)
            {
                continue;
            }

            // Tiered blooming: unfolds from tight crimson bud toward wide open fiery rose petals
            float bloomFactor = VfxKit.EaseOutBack(Mathf.Min(rise, 1.0f));
            float tilt = Mathf.Lerp(p.ClosedTiltRad, p.OpenTiltRad, VfxKit.Clamp01(rise * 0.85f + phase3Unfurl * 0.45f));
            float yawSpin = p.BaseYaw + spinPhase * (p.Tier == 0 ? 0.36f : (p.Tier == 1 ? -0.22f : 0.14f));
            float riseY = p.BaseHeight + Mathf.Lerp(-0.35f * _scale, 0.25f * _scale, phase3Unfurl);

            p.Pivot.Position = _targetPos + Vector3.Up * riseY;
            p.Pivot.Rotation = new Vector3(0.0f, yawSpin, 0.0f);

            float radialSpread = Mathf.Lerp(0.45f, 1.02f, bloomFactor) * (1.0f + 0.32f * phase3Unfurl);
            p.PetalMesh.Rotation = new Vector3(tilt, 0.0f, p.RollRad);
            p.PetalMesh.Scale = new Vector3(radialSpread, Mathf.Lerp(0.75f, 1.05f, rise), radialSpread);

            float flicker = 0.92f + 0.08f * Mathf.Sin(t * 9.0f + i * 1.3f);
            VfxPrimitives.SetShaderParam(p.PetalMesh, "emission_strength", p.BaseEmission * flicker * (1.0f - 0.45f * phase3Unfurl));
            VfxPrimitives.SetShaderParam(p.PetalMesh, "alpha_scale", fade);
        }

        for (int i = 0; i < _smokePuffs.Count; i++)
        {
            SmokePuffSpec s = _smokePuffs[i];
            float appear = VfxKit.SmoothStep(ImpactTime - 0.16f + s.Delay, ImpactTime + 0.16f + s.Delay, t);
            float dissolve = VfxKit.SmoothStep(Phase2End + 0.10f, Duration, t);
            float alpha = appear * (1.0f - dissolve);

            s.Mesh.Visible = alpha > 0.01f;
            if (!s.Mesh.Visible)
            {
                continue;
            }

            float age = Mathf.Max(0.0f, t - (ImpactTime - 0.16f));
            float billow = s.BaseScale * (0.65f + 0.48f * VfxKit.EaseOutCubic(appear) + 0.35f * dissolve);
            s.Mesh.Position = _targetPos + s.BaseOffset + s.DriftDir * (age * 0.42f * _scale);
            s.Mesh.Scale = Vector3.One * billow;
            s.Mesh.Rotation = new Vector3(age * 0.35f, age * 0.45f + i, 0.0f);

            s.Material.AlbedoColor = new Color(SmokeBodyColor.R, SmokeBodyColor.G, SmokeBodyColor.B, SmokeBodyColor.A * alpha);
            s.Material.EmissionEnergyMultiplier = 0.55f * (1.0f - dissolve * 0.85f);
        }
    }

    private void UpdateBlastRingsAndParticles(float t)
    {
        for (int i = 0; i < _blastRings.Count; i++)
        {
            BlastRingSpec r = _blastRings[i];
            float age = t - r.StartTime;
            float u = age / r.TravelDuration;
            bool visible = u >= 0.0f && u <= 1.0f;
            r.Ring.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float s = Mathf.Lerp(0.28f, r.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.SmoothStep(0.38f, 1.0f, u)) * VfxKit.SmoothStep(0.0f, 0.10f, u);
            r.Ring.Scale = new Vector3(s, 1.0f, s);
            Color c = CrimsonRosePalette.Primary;
            r.Material.AlbedoColor = new Color(c.R, c.G, c.B, 0.90f * alpha);
        }

        if (_falloutSmokeParticles is not null)
        {
            _falloutSmokeParticles.Emitting = t >= ImpactTime - 0.05f && t <= Phase2End + 0.40f;
        }

        if (_falloutAshEmbers is not null)
        {
            _falloutAshEmbers.Emitting = t >= ImpactTime && t <= Duration - 0.25f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_beaconLight is not null)
        {
            float p1 = VfxKit.Span(t, 0.0f, ImpactTime + 0.08f, 0.15f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 20.0f);
            _beaconLight.LightEnergy = 2.6f * p1 * pulse;
        }

        if (_detonationLight is not null)
        {
            float surge = VfxKit.SmoothStep(Phase1End, ImpactTime + 0.05f, t);
            float tail = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.55f, Duration, t);
            float flicker = 0.92f + 0.08f * VfxKit.Flicker(t, 14.0f);
            _detonationLight.LightEnergy = Mathf.Min(4.2f, 4.2f * surge * tail * flicker);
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
}
