using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Ramuh Summon — Judgment Bolt VFX:
/// conjures a colossal golden-violet thunder dome and mirrored 8-point storm seals in the sky
/// and on the floor with crackling internal charge arcs, cascades 7 sky-to-ground jagged 24 Hz
/// thunder pillars and plasma cylinders across affected tiles linked by horizontal ground
/// lightning arcs and electric shock rings, then flickers out into settling gold-violet sparks.
/// </summary>
[VfxSpell("ramuh_judgment")]
public partial class RamuhJudgmentVfx : VfxBaseEffect
{
    private const float SkyHeight = 3.6f;
    private const int StrikeCount = 7;
    private const int PillarBoltSamples = 18;
    private const int ForkBoltSamples = 8;
    private const int GroundArcSamples = 12;
    private const int ChargeArcCount = 4;
    private const int StormCloudCount = 8;
    private const float BoltFrameRate = 24.0f;
    private const float CascadeStart = 0.76f;
    private const float TailStart = 1.90f;

    private static readonly VfxPalette ThunderGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.86f, 0.24f, 1.0f),
        Secondary: new Color(0.56f, 0.28f, 0.98f, 1.0f),
        DarkAccent: new Color(0.14f, 0.08f, 0.26f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.62f, 1.0f));

    private static readonly VfxPalette StormVioletPalette = new(
        Core: new Color(0.98f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.42f, 1.00f, 1.0f),
        Secondary: new Color(1.00f, 0.82f, 0.24f, 1.0f),
        DarkAccent: new Color(0.10f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.82f, 0.68f, 1.00f, 1.0f));

    private readonly Vector3[] _pillarBoltBuffer = new Vector3[PillarBoltSamples];
    private readonly Vector3[] _forkBoltBuffer = new Vector3[ForkBoltSamples];
    private readonly Vector3[] _groundArcBuffer = new Vector3[GroundArcSamples];
    private readonly StrikePillar[] _strikes = new StrikePillar[StrikeCount];
    private readonly List<MeshInstance3D> _groundLinks = new();
    private readonly List<MeshInstance3D> _chargeArcs = new();
    private readonly List<StormCloudPuff> _stormClouds = new();

    private float _scale;
    private Vector3 _skySealPos;

    private MeshInstance3D? _skyRuneSeal;
    private MeshInstance3D? _floorRuneSeal;
    private MeshInstance3D? _scorchMark;
    private CpuParticles3D? _ozoneSparks;
    private OmniLight3D? _skyThunderLight;
    private OmniLight3D? _groundThunderLight;

    private sealed class StormCloudPuff
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Material = null!;
        public Vector3 BaseOffset;
        public Vector3 BaseScale;
    }

    private sealed class StrikePillar
    {
        public Vector3 GroundPos;
        public Vector3 SkyPos;
        public float StrikeTime;
        public MeshInstance3D BoltRibbon = null!;
        public MeshInstance3D ForkBoltA = null!;
        public MeshInstance3D ForkBoltB = null!;
        public MeshInstance3D PlasmaCylinder = null!;
        public MeshInstance3D ShockRing = null!;
        public bool BurstSpawned;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.6f;
        ImpactTime = 1.10f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _skySealPos = Context.TargetPos + Vector3.Up * (SkyHeight * _scale);
        _groundLinks.Clear();
        _chargeArcs.Clear();

        SetupDomeAndSeals();
        SetupCascadingStrikes();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.38f, -2.8f);

        CpuParticles3D mainBurst = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.72f,
            speedMin: 3.0f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: ThunderGoldPalette.Core,
            endColor: StormVioletPalette.Primary,
            gravity: new Vector3(0.0f, -3.6f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        mainBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(mainBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = Mathf.FloorToInt(Mathf.Max(0.0f, t) * BoltFrameRate);

        UpdateDomeAndSeals(t, frame);
        UpdateChargeArcs(t, frame);
        UpdateCascadingStrikes(t, frame);
        UpdateGroundLinks(t, frame);
        UpdateScorchAndParticles(t, frame);
    }

    private void SetupDomeAndSeals()
    {
        // Dark storm-cloud puffs churning beneath the sky rune seal
        _stormClouds.Clear();
        Color cloudBody = new(0.08f, 0.06f, 0.16f, 1.0f);
        for (int i = 0; i < StormCloudCount; i++)
        {
            float angle = (i / (float)StormCloudCount) * Mathf.Tau + VfxKit.Hash(i, 13, 5) * 0.35f;
            float ringR = (i == 0 ? 0.0f : Mathf.Lerp(0.95f, 2.05f, VfxKit.Hash(i, 29, 7))) * _scale;
            float puffR = (i == 0 ? 0.92f : Mathf.Lerp(0.68f, 1.05f, VfxKit.Hash(i, 41, 11))) * _scale;
            Vector3 offset = new(
                Mathf.Cos(angle) * ringR,
                (-0.28f - 0.16f * VfxKit.Hash(i, 53, 3)) * _scale,
                Mathf.Sin(angle) * ringR);

            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(
                cloudBody,
                StormVioletPalette.Primary,
                alpha: 0.84f);
            SphereMesh puffMesh = new()
            {
                Radius = puffR,
                Height = puffR * 1.15f,
                RadialSegments = 16,
                Rings = 10
            };
            MeshInstance3D puff = new()
            {
                Mesh = puffMesh,
                MaterialOverride = puffMat,
                Position = _skySealPos + offset,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _stormClouds.Add(new StormCloudPuff
            {
                Mesh = puff,
                Material = puffMat,
                BaseOffset = offset,
                BaseScale = new Vector3(1.35f, 0.58f, 1.35f)
            });
        }

        // Storm rune seals at Y + 3.6 and on floor (starPoints = 8)
        _skyRuneSeal = VfxPrimitives.CreateRuneSeal(3.1f * _scale, ThunderGoldPalette, starPoints: 8, spinSpeed: 1.25f, emission: 3.4f);
        _skyRuneSeal.Position = _skySealPos;
        VfxPrimitives.SetShaderParam(_skyRuneSeal, "progress", 0.0f);
        AddChild(_skyRuneSeal);

        _floorRuneSeal = VfxPrimitives.CreateRuneSeal(2.6f * _scale, StormVioletPalette, starPoints: 8, spinSpeed: -1.15f, emission: 2.8f);
        _floorRuneSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_floorRuneSeal, "progress", 0.0f);
        AddChild(_floorRuneSeal);

        // Internal crackling arcs during Phase 1 charge
        for (int i = 0; i < ChargeArcCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? ThunderGoldPalette : StormVioletPalette;
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.5f, jitterAmp: 0.03f);
            ConfigureSharpBolt(arc, 0.36f);
            arc.Visible = false;
            AddChild(arc);
            _chargeArcs.Add(arc);
        }

        _scorchMark = VfxPrimitives.CreateGroundMark(3.0f * _scale, ThunderGoldPalette, patternType: 0, emission: 2.4f);
        _scorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchMark.Visible = false;
        AddChild(_scorchMark);
    }

    private void SetupCascadingStrikes()
    {
        List<Vector3> targets = CollectSevenStrikeTargets();
        float pillarHeight = SkyHeight * _scale;

        // Arrange strike timings so strike index 3 (center TargetPos) slams right at ImpactTime (1.10s)
        float[] strikeOffsets = { 0.78f, 0.88f, 0.99f, ImpactTime, 1.20f, 1.30f, 1.40f };

        for (int i = 0; i < StrikeCount; i++)
        {
            Vector3 ground = targets[i];
            float angle = (i / (float)StrikeCount) * Mathf.Tau;
            Vector3 skyOffset = i == 3
                ? Vector3.Zero
                : new Vector3(Mathf.Cos(angle) * 1.15f * _scale, 0.0f, Mathf.Sin(angle) * 1.15f * _scale);
            Vector3 sky = new(ground.X * 0.45f + _skySealPos.X * 0.55f + skyOffset.X, _skySealPos.Y, ground.Z * 0.45f + _skySealPos.Z * 0.55f + skyOffset.Z);

            VfxPalette pal = (i % 2 == 0) ? ThunderGoldPalette : StormVioletPalette;

            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(pal, emission: 5.4f, jitterAmp: 0.03f);
            ConfigureSharpBolt(bolt, 0.40f);
            bolt.Visible = false;
            AddChild(bolt);

            MeshInstance3D forkA = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.8f, jitterAmp: 0.03f);
            ConfigureSharpBolt(forkA, 0.34f);
            forkA.Visible = false;
            AddChild(forkA);

            MeshInstance3D forkB = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.8f, jitterAmp: 0.03f);
            ConfigureSharpBolt(forkB, 0.34f);
            forkB.Visible = false;
            AddChild(forkB);

            MeshInstance3D plasma = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.10f * _scale,
                bottomRadius: 0.07f * _scale,
                height: pillarHeight,
                palette: pal,
                emission: 4.2f,
                scroll: new Vector2(0.8f, -5.2f));
            plasma.Position = (sky + ground) * 0.5f;
            plasma.Visible = false;
            AddChild(plasma);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.64f * _scale, pal, emission: 4.4f);
            ring.Position = ground + new Vector3(0.0f, 0.075f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _strikes[i] = new StrikePillar
            {
                GroundPos = ground,
                SkyPos = sky,
                StrikeTime = strikeOffsets[i],
                BoltRibbon = bolt,
                ForkBoltA = forkA,
                ForkBoltB = forkB,
                PlasmaCylinder = plasma,
                ShockRing = ring,
                BurstSpawned = false
            };
        }

        // Horizontal ground lightning arcs linking the 7 strike tiles
        for (int i = 0; i < StrikeCount - 1; i++)
        {
            VfxPalette linkPal = i % 2 == 0 ? StormVioletPalette : ThunderGoldPalette;
            MeshInstance3D link = VfxPrimitives.CreateDynamicRibbon(linkPal, emission: 4.4f, jitterAmp: 0.025f);
            ConfigureSharpBolt(link, 0.34f);
            link.Visible = false;
            AddChild(link);
            _groundLinks.Add(link);
        }
    }

    private void SetupParticlesAndLights()
    {
        _ozoneSparks = VfxPrimitives.CreateContinuousParticles(
            count: 46,
            lifetime: 0.85f,
            speedMin: 0.9f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ThunderGoldPalette.Core,
            endColor: StormVioletPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            direction: Vector3.Up,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _ozoneSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _ozoneSparks.EmissionRingRadius = 2.6f * _scale;
        _ozoneSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _ozoneSparks.Position = Context.TargetPos + Vector3.Up * (0.9f * _scale);
        _ozoneSparks.Emitting = false;
        AddChild(_ozoneSparks);

        _skyThunderLight = VfxPrimitives.CreateDynamicLight(StormVioletPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _skyThunderLight.Position = _skySealPos - Vector3.Up * (1.5f * _scale);
        AddChild(_skyThunderLight);

        _groundThunderLight = VfxPrimitives.CreateDynamicLight(ThunderGoldPalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _groundThunderLight.Position = Context.TargetPos + Vector3.Up * (1.1f * _scale);
        AddChild(_groundThunderLight);
    }

    private List<Vector3> CollectSevenStrikeTargets()
    {
        List<Vector3> distinct = new(StrikeCount);
        IReadOnlyList<Vector3> candidates = GetImpactPoints();

        for (int i = 0; i < candidates.Count && distinct.Count < StrikeCount; i++)
        {
            Vector3 c = candidates[i];
            if (c.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            bool dup = false;
            for (int j = 0; j < distinct.Count; j++)
            {
                if (distinct[j].DistanceSquaredTo(c) < 0.04f)
                {
                    dup = true;
                    break;
                }
            }

            if (!dup)
            {
                distinct.Add(c);
            }
        }

        int ringIdx = 0;
        while (distinct.Count < StrikeCount - 1)
        {
            float angle = (ringIdx / 6.0f) * Mathf.Tau + 0.35f;
            float dist = Mathf.Lerp(1.35f, 2.55f, VfxKit.Hash(ringIdx, 19, 7)) * _scale;
            Vector3 fallbackPt = Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.0f, Mathf.Sin(angle) * dist);
            distinct.Add(fallbackPt);
            ringIdx++;
        }

        // Put Context.TargetPos at index 3 (centerpiece climax at ImpactTime = 1.10s)
        List<Vector3> ordered = new(StrikeCount);
        for (int i = 0; i < StrikeCount; i++)
        {
            if (i == 3)
            {
                ordered.Add(Context.TargetPos);
            }
            else
            {
                int srcIdx = i < 3 ? i : i - 1;
                ordered.Add(distinct[srcIdx]);
            }
        }

        return ordered;
    }

    private void UpdateDomeAndSeals(float t, int frame)
    {
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
        float dissolve = VfxKit.SmoothStep(TailStart, Duration, t);
        float alpha = (1.0f - dissolve);

        float internalFlash = VfxKit.Hash(frame, 11, 29) > 0.68f ? 1.55f : 0.92f;
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.28f);

        for (int i = 0; i < _stormClouds.Count; i++)
        {
            StormCloudPuff puff = _stormClouds[i];
            puff.Mesh.Visible = alpha > 0.01f;
            float cloudScale = Mathf.Lerp(0.45f, 1.05f, open);
            float driftAngle = t * 0.28f;
            Vector3 rotatedOffset = new(
                puff.BaseOffset.X * Mathf.Cos(driftAngle) - puff.BaseOffset.Z * Mathf.Sin(driftAngle),
                puff.BaseOffset.Y,
                puff.BaseOffset.X * Mathf.Sin(driftAngle) + puff.BaseOffset.Z * Mathf.Cos(driftAngle));
            puff.Mesh.Position = _skySealPos + rotatedOffset * cloudScale;
            puff.Mesh.Scale = puff.BaseScale * cloudScale;
            puff.Material.AlbedoColor = new Color(0.08f, 0.06f, 0.16f, 0.84f * open * alpha);
            puff.Material.Emission = StormVioletPalette.Primary.Lerp(ThunderGoldPalette.Primary, impactSpike * 0.65f);
            puff.Material.EmissionEnergyMultiplier = (0.45f * internalFlash + 1.4f * impactSpike) * alpha;
        }

        if (_skyRuneSeal is not null)
        {
            _skyRuneSeal.Visible = alpha > 0.01f;
            _skyRuneSeal.Scale = Vector3.One * Mathf.Lerp(0.40f, 1.0f, open);
            _skyRuneSeal.Rotation = new Vector3(0.0f, t * 1.15f, 0.0f);
            VfxPrimitives.SetShaderParam(_skyRuneSeal, "progress", open * alpha);
            VfxPrimitives.SetShaderParam(_skyRuneSeal, "emission_strength", (3.4f * internalFlash + 2.5f * impactSpike) * alpha);
        }

        if (_floorRuneSeal is not null)
        {
            _floorRuneSeal.Visible = alpha > 0.01f;
            _floorRuneSeal.Scale = Vector3.One * Mathf.Lerp(0.40f, 1.0f, open);
            _floorRuneSeal.Rotation = new Vector3(0.0f, -t * 1.15f, 0.0f);
            VfxPrimitives.SetShaderParam(_floorRuneSeal, "progress", open * alpha);
            VfxPrimitives.SetShaderParam(_floorRuneSeal, "emission_strength", (2.8f + 2.4f * impactSpike) * alpha);
        }
    }

    private void UpdateChargeArcs(float t, int frame)
    {
        float chargeAlpha = VfxKit.Span(t, 0.12f, 1.05f, 0.16f);

        for (int i = 0; i < _chargeArcs.Count; i++)
        {
            MeshInstance3D arc = _chargeArcs[i];
            if (chargeAlpha <= 0.02f)
            {
                arc.Visible = false;
                continue;
            }

            float flickerGate = VfxKit.Hash(frame, i, 73);
            if (flickerGate < 0.25f)
            {
                arc.Visible = false;
                continue;
            }

            arc.Visible = true;
            float a0 = (i / (float)ChargeArcCount) * Mathf.Tau + frame * 0.45f;
            float a1 = a0 + Mathf.Lerp(1.2f, 2.5f, VfxKit.Hash(frame, i, 97));
            float r0 = 2.6f * _scale;
            float r1 = 2.2f * _scale;
            Vector3 pStart = _skySealPos + new Vector3(Mathf.Cos(a0) * r0, -0.35f * _scale, Mathf.Sin(a0) * r0);
            Vector3 pEnd = _skySealPos + new Vector3(Mathf.Cos(a1) * r1, -1.65f * _scale, Mathf.Sin(a1) * r1);

            FillBoltPoints(_groundArcBuffer, pStart, pEnd, 0.48f * _scale, frame, 4100 + i * 37);
            float w = 0.12f * _scale * chargeAlpha;
            VfxPrimitives.UpdateRibbon(arc, _groundArcBuffer, w, w * 0.7f);
            VfxPrimitives.SetShaderParam(arc, "alpha_scale", chargeAlpha);
            VfxPrimitives.SetShaderParam(arc, "emission_strength", 4.6f * (0.7f + 0.5f * flickerGate));
        }
    }

    private void UpdateCascadingStrikes(float t, int frame)
    {
        float tailFade = 1.0f - VfxKit.SmoothStep(TailStart, 2.42f, t);
        float tailDissolve = VfxKit.SmoothStep(TailStart, 2.42f, t);

        for (int i = 0; i < StrikeCount; i++)
        {
            StrikePillar s = _strikes[i];
            float age = t - s.StrikeTime;

            if (age < 0.0f)
            {
                s.BoltRibbon.Visible = false;
                s.ForkBoltA.Visible = false;
                s.ForkBoltB.Visible = false;
                s.PlasmaCylinder.Visible = false;
                s.ShockRing.Visible = false;
                s.BurstSpawned = false;
                continue;
            }

            if (!s.BurstSpawned)
            {
                s.BurstSpawned = true;
                SpawnStrikeBurst(s.GroundPos, i == 3);
            }

            float slamU = VfxKit.EaseInExpo(VfxKit.Clamp01(age / 0.08f));
            float flicker = t >= TailStart
                ? (VfxKit.Hash(frame, i, 131) > 0.38f ? 0.85f : 0.15f) * tailFade
                : 0.75f + 0.25f * VfxKit.Hash(frame, i, 149);

            float boltAlpha = VfxKit.Clamp01(flicker * (1.0f - VfxKit.SmoothStep(TailStart + 0.05f, 2.40f, t)));
            Vector3 currentBottom = s.SkyPos.Lerp(s.GroundPos, slamU);

            // Jagged 24 Hz thunder pillar ribbon + 2 fork branches
            if (boltAlpha > 0.02f)
            {
                s.BoltRibbon.Visible = true;
                FillBoltPoints(_pillarBoltBuffer, s.SkyPos, currentBottom, 0.88f * _scale, frame, 5200 + i * 83);
                float width = 0.38f * _scale * (0.45f + 0.55f * boltAlpha);
                VfxPrimitives.UpdateRibbon(s.BoltRibbon, _pillarBoltBuffer, width * 1.15f, width * 0.85f);
                VfxPrimitives.SetShaderParam(s.BoltRibbon, "alpha_scale", boltAlpha);
                VfxPrimitives.SetShaderParam(s.BoltRibbon, "emission_strength", 5.6f * (0.65f + 0.5f * flicker));

                UpdateBoltFork(s.ForkBoltA, _pillarBoltBuffer[5], i, 0, slamU, boltAlpha, flicker, width * 0.55f, frame);
                UpdateBoltFork(s.ForkBoltB, _pillarBoltBuffer[10], i, 1, slamU, boltAlpha, flicker, width * 0.48f, frame);
            }
            else
            {
                s.BoltRibbon.Visible = false;
                s.ForkBoltA.Visible = false;
                s.ForkBoltB.Visible = false;
            }

            // Glowing vertical plasma cylinder
            float plasmaAlpha = VfxKit.Bell(age, 0.03f, 0.42f) * 0.85f + VfxKit.Span(t, s.StrikeTime, TailStart + 0.2f, 0.12f) * 0.42f;
            plasmaAlpha *= (1.0f - tailDissolve);
            if (plasmaAlpha > 0.02f)
            {
                s.PlasmaCylinder.Visible = true;
                Vector3 delta = currentBottom - s.SkyPos;
                float segLen = Mathf.Max(0.1f, delta.Length());
                Vector3 dir = delta / segLen;
                s.PlasmaCylinder.Transform = BuildAlignedCylinderTransform(
                    (s.SkyPos + currentBottom) * 0.5f,
                    -dir,
                    new Vector3((i == 3 ? 1.35f : 0.95f) * (1.0f - 0.55f * tailDissolve), segLen / (SkyHeight * _scale), (i == 3 ? 1.35f : 0.95f) * (1.0f - 0.55f * tailDissolve)));
                VfxPrimitives.SetShaderParam(s.PlasmaCylinder, "alpha_scale", VfxKit.Clamp01(plasmaAlpha * 0.35f));
                VfxPrimitives.SetShaderParam(s.PlasmaCylinder, "dissolve", tailDissolve);
                VfxPrimitives.SetShaderParam(s.PlasmaCylinder, "emission_strength", 4.5f * (0.7f + 0.5f * flicker));
            }
            else
            {
                s.PlasmaCylinder.Visible = false;
            }

            // Expanding electric shock ring at landing tile
            const float ringLife = 0.65f;
            if (age < ringLife)
            {
                float ru = VfxKit.Clamp01(age / ringLife);
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ru);
                float rMax = (i == 3 ? 4.2f : 2.3f) * _scale;
                float rScale = Mathf.Lerp(0.45f, rMax, VfxKit.EaseOutCubic(ru));
                s.ShockRing.Visible = rAlpha > 0.01f;
                s.ShockRing.Scale = new Vector3(rScale, 1.0f, rScale);
                Color ringCol = i % 2 == 0 ? ThunderGoldPalette.Primary : StormVioletPalette.Primary;
                ApplyShockRingAlpha(s.ShockRing, ringCol, rAlpha, 4.4f);
            }
            else
            {
                s.ShockRing.Visible = false;
            }
        }
    }

    private void UpdateGroundLinks(float t, int frame)
    {
        float tailFade = 1.0f - VfxKit.SmoothStep(TailStart, 2.35f, t);

        for (int i = 0; i < _groundLinks.Count; i++)
        {
            MeshInstance3D link = _groundLinks[i];
            StrikePillar a = _strikes[i];
            StrikePillar b = _strikes[i + 1];
            float startT = Mathf.Max(a.StrikeTime, b.StrikeTime);
            float age = t - startT;

            if (age < 0.0f || tailFade <= 0.02f)
            {
                link.Visible = false;
                continue;
            }

            float ozGate = t >= TailStart ? VfxKit.Hash(frame, i, 211) : 1.0f;
            if (t >= TailStart && ozGate < 0.42f)
            {
                link.Visible = false;
                continue;
            }

            link.Visible = true;
            Vector3 pA = a.GroundPos + Vector3.Up * (0.14f * _scale);
            Vector3 pB = b.GroundPos + Vector3.Up * (0.14f * _scale);
            FillBoltPoints(_groundArcBuffer, pA, pB, 0.28f * _scale, frame, 6300 + i * 59);

            float linkAlpha = VfxKit.Clamp01(VfxKit.Clamp01(age / 0.08f) * tailFade);
            float w = 0.14f * _scale * linkAlpha;
            VfxPrimitives.UpdateRibbon(link, _groundArcBuffer, w, w);
            VfxPrimitives.SetShaderParam(link, "alpha_scale", linkAlpha);
            VfxPrimitives.SetShaderParam(link, "emission_strength", 4.6f * (0.7f + 0.3f * ozGate));
        }
    }

    private void UpdateScorchAndParticles(float t, int frame)
    {
        if (_scorchMark is not null)
        {
            if (t < CascadeStart)
            {
                _scorchMark.Visible = false;
            }
            else
            {
                float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - CascadeStart) / 0.55f));
                float fade = 1.0f - VfxKit.SmoothStep(TailStart, Duration, t);
                _scorchMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_scorchMark, "progress", prog);
                VfxPrimitives.SetShaderParam(_scorchMark, "fade", fade);
            }
        }

        if (_ozoneSparks is not null)
        {
            _ozoneSparks.Emitting = t >= CascadeStart && t <= 2.38f;
        }

        float flash = 0.80f + 0.30f * VfxKit.Hash(frame, 17, 43);
        float impactBell = VfxKit.Bell(t - ImpactTime, 0.03f, 0.40f);
        float tailFade = 1.0f - VfxKit.SmoothStep(TailStart, Duration, t);

        if (_skyThunderLight is not null)
        {
            float charge = VfxKit.Span(t, 0.05f, TailStart + 0.35f, 0.22f) * 3.4f;
            _skyThunderLight.LightEnergy = (charge + 6.0f * impactBell) * flash * tailFade;
        }

        if (_groundThunderLight is not null)
        {
            float sustain = VfxKit.Span(t, CascadeStart, TailStart + 0.25f, 0.14f) * 3.8f;
            _groundThunderLight.LightEnergy = (sustain + 8.5f * impactBell) * flash * tailFade;
        }
    }

    private void UpdateBoltFork(
        MeshInstance3D forkRibbon,
        Vector3 forkOrigin,
        int strikeIndex,
        int branchIndex,
        float slamU,
        float boltAlpha,
        float flicker,
        float baseWidth,
        int frame)
    {
        if (slamU < 0.35f)
        {
            forkRibbon.Visible = false;
            return;
        }

        float angle = (strikeIndex * 1.35f) + (branchIndex == 0 ? 0.65f : -2.15f) + (VfxKit.Hash(frame, strikeIndex, 311 + branchIndex) - 0.5f) * 0.7f;
        float outDist = Mathf.Lerp(0.95f, 1.55f, VfxKit.Hash(strikeIndex, branchIndex, 419)) * _scale;
        float dropDist = Mathf.Lerp(0.90f, 1.35f, VfxKit.Hash(strikeIndex, branchIndex, 433)) * _scale;
        Vector3 forkEnd = forkOrigin + new Vector3(Mathf.Cos(angle) * outDist, -dropDist, Mathf.Sin(angle) * outDist);
        if (forkEnd.Y < Context.TargetPos.Y + 0.10f * _scale)
        {
            forkEnd.Y = Context.TargetPos.Y + 0.10f * _scale;
        }

        forkRibbon.Visible = true;
        FillBoltPoints(_forkBoltBuffer, forkOrigin, forkEnd, 0.42f * _scale, frame, 7100 + strikeIndex * 97 + branchIndex * 43);
        VfxPrimitives.UpdateRibbon(forkRibbon, _forkBoltBuffer, baseWidth, baseWidth * 0.22f);
        VfxPrimitives.SetShaderParam(forkRibbon, "alpha_scale", boltAlpha * 0.85f);
        VfxPrimitives.SetShaderParam(forkRibbon, "emission_strength", 4.8f * (0.65f + 0.5f * flicker));
    }

    private void SpawnStrikeBurst(Vector3 groundPos, bool isCenter)
    {
        CpuParticles3D spark = VfxPrimitives.CreateParticleBurst(
            count: isCenter ? 28 : 16,
            lifetime: 0.56f,
            speedMin: 1.8f * _scale,
            speedMax: (isCenter ? 5.8f : 4.2f) * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: ThunderGoldPalette.Core,
            endColor: StormVioletPalette.Primary,
            gravity: new Vector3(0.0f, -4.4f, 0.0f),
            spread: 145.0f,
            starSprite: true,
            additive: true);
        spark.Position = groundPos + Vector3.Up * (0.22f * _scale);
        AddChild(spark);
    }

    private static void ConfigureSharpBolt(MeshInstance3D ribbon, float coreWidth)
    {
        VfxPrimitives.SetShaderParam(ribbon, "core_width", coreWidth);
        VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.02f);
    }

    private static void FillBoltPoints(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count == 0)
        {
            return;
        }

        buffer[0] = start;
        if (count == 1)
        {
            return;
        }

        buffer[count - 1] = end;
        if (count == 2)
        {
            return;
        }

        Vector3 delta = end - start;
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
        {
            for (int i = 1; i < count - 1; i++)
            {
                buffer[i] = start;
            }
            return;
        }

        Vector3 dir = delta / Mathf.Sqrt(lenSq);
        Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(upRef).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        SubdivideBolt(buffer, 0, count - 1, jaggedness, perpA, perpB, frame, seed);
    }

    private static void SubdivideBolt(
        Span<Vector3> buffer,
        int lo,
        int hi,
        float displacement,
        Vector3 perpA,
        Vector3 perpB,
        int frame,
        int seed)
    {
        if (hi - lo <= 1)
        {
            return;
        }

        int mid = (lo + hi) >> 1;
        Vector3 midPt = (buffer[lo] + buffer[hi]) * 0.5f;
        float ox = VfxKit.Hash(frame, mid, seed) * 2.0f - 1.0f;
        float oy = VfxKit.Hash(frame, mid, seed + 7919) * 2.0f - 1.0f;
        buffer[mid] = midPt + (perpA * ox + perpB * oy) * displacement;

        float nextDisp = displacement * 0.56f;
        SubdivideBolt(buffer, lo, mid, nextDisp, perpA, perpB, frame, seed);
        SubdivideBolt(buffer, mid, hi, nextDisp, perpA, perpB, frame, seed);
    }

    private static Transform3D BuildAlignedCylinderTransform(Vector3 origin, Vector3 yDir, Vector3 localScale)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Transform3D(new Basis(x * localScale.X, y * localScale.Y, z * localScale.Z), origin);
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
