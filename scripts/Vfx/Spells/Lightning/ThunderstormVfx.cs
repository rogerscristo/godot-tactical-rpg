using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics <i>Thundaga</i>-inspired thunderstorm spell VFX.
/// Gathers a brooding dark-indigo electrified storm cloud vortex overhead and an electric octagram
/// ground seal, slams 5 colossal staggered sky-to-ground thunderbolts with branching forks and
/// electric shock rings across target tiles, then disperses the storm and fades scorch marks.
/// </summary>
[VfxSpell("thunderstorm")]
public partial class ThunderstormVfx : VfxBaseEffect
{
    private const int StrikeCount = 5;
    private const int CloudPuffCount = 9;
    private const int CloudArcCount = 3;
    private const int BoltPoints = 19;
    private const int ForkPoints = 10;
    private const int CloudArcPoints = 9;

    private static readonly float[] StrikeTimes = { 0.52f, 0.64f, 0.74f, 0.86f, 0.98f };

    private static readonly VfxPalette StormCloudPalette = new(
        Core: new Color(0.56f, 0.72f, 1.00f, 1.0f),
        Primary: new Color(0.20f, 0.24f, 0.62f, 1.0f),
        Secondary: new Color(0.08f, 0.08f, 0.26f, 1.0f),
        DarkAccent: new Color(0.03f, 0.03f, 0.10f, 1.0f),
        LightColor: new Color(0.50f, 0.66f, 1.00f, 1.0f));

    private static readonly VfxPalette ThunderboltPalette = new(
        Core: new Color(0.98f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.38f, 0.80f, 1.00f, 1.0f),
        Secondary: new Color(0.22f, 0.36f, 0.98f, 1.0f),
        DarkAccent: new Color(0.06f, 0.08f, 0.24f, 1.0f),
        LightColor: new Color(0.70f, 0.88f, 1.00f, 1.0f));

    private readonly Vector3[] _boltBuffer = new Vector3[BoltPoints];
    private readonly Vector3[] _forkBuffer = new Vector3[ForkPoints];
    private readonly Vector3[] _cloudArcBuffer = new Vector3[CloudArcPoints];
    private readonly List<CloudPuffVisual> _cloudPuffs = new();
    private readonly List<MeshInstance3D> _cloudArcs = new();
    private readonly List<ThunderStrikeVisual> _strikes = new();

    private Vector3 _cloudCenter;
    private float _scale;

    private MeshInstance3D? _groundSeal;
    private OmniLight3D? _cloudLight;
    private OmniLight3D? _arenaFlashLight;

    private sealed class CloudPuffVisual
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Material = null!;
        public Vector3 LocalOffset;
        public Vector3 BaseScale;
    }

    private sealed class ThunderStrikeVisual
    {
        public Vector3 SkyOrigin;
        public Vector3 GroundTarget;
        public float StrikeTime;
        public int Seed;
        public bool BurstSpawned;
        public MeshInstance3D CoreBolt = null!;
        public MeshInstance3D ForkA = null!;
        public MeshInstance3D ForkB = null!;
        public MeshInstance3D ShockRing = null!;
        public MeshInstance3D ScorchMark = null!;
        public OmniLight3D StrikeLight = null!;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.64f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _cloudCenter = Context.TargetPos + Vector3.Up * 3.8f;

        _cloudPuffs.Clear();
        _cloudArcs.Clear();
        _strikes.Clear();

        // Phase 1: Ground electric octagram seal (starPoints = 8)
        _groundSeal = VfxPrimitives.CreateRuneSeal(2.15f * _scale, ThunderboltPalette, starPoints: 8, spinSpeed: 1.05f, emission: 2.8f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_groundSeal);

        // Phase 1: Dark thunderhead cloud puff cluster + internal flash light
        SphereMesh puffMesh = new()
        {
            Radius = 0.85f * _scale,
            Height = 1.70f * _scale,
            RadialSegments = 20,
            Rings = 12
        };

        for (int i = 0; i < CloudPuffCount; i++)
        {
            float ringAngle = i == 0 ? 0.0f : ((i - 1) / (float)(CloudPuffCount - 1)) * Mathf.Tau + 0.35f;
            float radial = i == 0 ? 0.0f : (0.95f + 0.65f * VfxKit.Hash(i, 13, 7)) * _scale;
            float yOff = i == 0 ? 0.25f * _scale : (VfxKit.Hash(i, 29, 11) - 0.35f) * 0.42f * _scale;
            float puffSize = i == 0 ? 1.25f : (0.82f + 0.36f * VfxKit.Hash(i, 41, 19));

            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(
                new Color(0.08f, 0.08f, 0.16f),
                new Color(0.28f, 0.45f, 0.95f),
                0.88f);

            MeshInstance3D puff = new()
            {
                Mesh = puffMesh,
                MaterialOverride = puffMat,
                Position = _cloudCenter + new Vector3(Mathf.Cos(ringAngle) * radial, yOff, Mathf.Sin(ringAngle) * radial),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(puff);

            _cloudPuffs.Add(new CloudPuffVisual
            {
                Mesh = puff,
                Material = puffMat,
                LocalOffset = new Vector3(Mathf.Cos(ringAngle) * radial, yOff, Mathf.Sin(ringAngle) * radial),
                BaseScale = new Vector3(1.42f * puffSize, 0.58f * puffSize, 1.42f * puffSize)
            });
        }

        for (int i = 0; i < CloudArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(ThunderboltPalette, emission: 3.4f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(arc, coreWidth: 0.34f, fadeEnds: 0.05f);
            AddChild(arc);
            _cloudArcs.Add(arc);
        }

        _cloudLight = VfxPrimitives.CreateDynamicLight(StormCloudPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _cloudLight.Position = _cloudCenter + Vector3.Down * 0.25f;
        AddChild(_cloudLight);

        _arenaFlashLight = VfxPrimitives.CreateDynamicLight(ThunderboltPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _arenaFlashLight.Position = Context.TargetPos + Vector3.Up * 2.0f;
        AddChild(_arenaFlashLight);

        // Phase 2: 5 colossal sky-to-ground thunderbolts across affected tiles
        Vector3[] strikeTiles = ResolveStrikePositions();
        for (int i = 0; i < StrikeCount; i++)
        {
            Vector3 ground = strikeTiles[i];
            float angle = i * (Mathf.Tau / StrikeCount) + 0.4f;
            Vector3 skyOrigin = new Vector3(
                Mathf.Lerp(ground.X, _cloudCenter.X, 0.55f) + Mathf.Cos(angle) * 0.45f * _scale,
                _cloudCenter.Y - 0.15f,
                Mathf.Lerp(ground.Z, _cloudCenter.Z, 0.55f) + Mathf.Sin(angle) * 0.45f * _scale);

            MeshInstance3D coreBolt = VfxPrimitives.CreateDynamicRibbon(ThunderboltPalette, emission: 5.5f, jitterAmp: 0.03f);
            LightningBoltBuilder.ConfigureBoltRibbon(coreBolt, coreWidth: 0.38f, fadeEnds: 0.015f);
            coreBolt.Visible = false;
            AddChild(coreBolt);

            MeshInstance3D forkA = VfxPrimitives.CreateDynamicRibbon(ThunderboltPalette, emission: 3.8f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(forkA, coreWidth: 0.28f, fadeEnds: 0.06f);
            forkA.Visible = false;
            AddChild(forkA);

            MeshInstance3D forkB = VfxPrimitives.CreateDynamicRibbon(ThunderboltPalette, emission: 3.8f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(forkB, coreWidth: 0.28f, fadeEnds: 0.06f);
            forkB.Visible = false;
            AddChild(forkB);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.25f * _scale, 0.55f * _scale, ThunderboltPalette, emission: 3.5f);
            ring.Position = ground + new Vector3(0.0f, 0.06f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(1.05f * _scale, StormCloudPalette, patternType: 0, emission: 2.2f);
            scorch.Position = ground + new Vector3(0.0f, 0.045f, 0.0f);
            scorch.Visible = false;
            AddChild(scorch);

            OmniLight3D light = VfxPrimitives.CreateDynamicLight(ThunderboltPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
            light.Position = ground + Vector3.Up * 0.9f;
            AddChild(light);

            _strikes.Add(new ThunderStrikeVisual
            {
                SkyOrigin = skyOrigin,
                GroundTarget = ground,
                StrikeTime = StrikeTimes[i],
                Seed = 701 + i * 97,
                BurstSpawned = false,
                CoreBolt = coreBolt,
                ForkA = forkA,
                ForkB = forkB,
                ShockRing = ring,
                ScorchMark = scorch,
                StrikeLight = light
            });
        }
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.30f, -2.0f);

        // Main impact beat corresponds to Strike 1 (0.78s, center tile)
        if (_strikes.Count > 1 && !_strikes[1].BurstSpawned)
        {
            _strikes[1].BurstSpawned = true;
            SpawnStrikeBurst(_strikes[1].GroundTarget, heavy: true);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = LightningBoltBuilder.QuantizeFrame(t);
        UpdateStormCloudAndSeal(t, frame);
        UpdateStrikes(t, dt, frame);
    }

    private Vector3[] ResolveStrikePositions()
    {
        IReadOnlyList<Vector3> pts = GetImpactPoints();
        Vector3[] resolved = new Vector3[StrikeCount];

        // Strike 1 (at ImpactTime 0.78s) always anchors on Context.TargetPos
        resolved[1] = Context.TargetPos;

        List<Vector3> extras = new(pts.Count);
        for (int i = 0; i < pts.Count; i++)
        {
            if (pts[i].DistanceSquaredTo(Context.TargetPos) >= 0.04f)
            {
                extras.Add(pts[i]);
            }
        }

        int extraIdx = 0;
        for (int i = 0; i < StrikeCount; i++)
        {
            if (i == 1)
            {
                continue;
            }

            if (extraIdx < extras.Count)
            {
                resolved[i] = extras[extraIdx++];
            }
            else
            {
                // Deterministic scatter around TargetPos when fewer than 5 distinct tiles are provided
                float angle = i * (Mathf.Tau / 4.0f) + 0.55f;
                float radius = (1.35f + 0.55f * VfxKit.Hash(i, 17, 43)) * _scale;
                resolved[i] = Context.TargetPos + new Vector3(Mathf.Cos(angle) * radius, 0.0f, Mathf.Sin(angle) * radius);
            }
        }

        return resolved;
    }

    private void UpdateStormCloudAndSeal(float t, int frame)
    {
        float gather = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.52f));
        float disperse = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);
        float cloudAlpha = gather * disperse;

        Vector3 cloudRise = Vector3.Up * (0.45f * VfxKit.SmoothStep(1.75f, Duration, t));
        float cloudExpand = 1.0f + 0.22f * VfxKit.SmoothStep(1.75f, Duration, t);
        float internalFlash = VfxKit.Hash(frame, 19, 83) > 0.52f ? 1.0f : 0.35f;

        for (int i = 0; i < _cloudPuffs.Count; i++)
        {
            CloudPuffVisual puff = _cloudPuffs[i];
            puff.Mesh.Visible = cloudAlpha > 0.01f;
            if (!puff.Mesh.Visible)
            {
                continue;
            }

            float angleDrift = t * 0.32f * (i % 2 == 0 ? 1.0f : -0.7f);
            Vector3 rotatedOffset = puff.LocalOffset.Rotated(Vector3.Up, angleDrift) * (gather * cloudExpand);
            puff.Mesh.Position = _cloudCenter + rotatedOffset + cloudRise;
            puff.Mesh.Scale = puff.BaseScale * (gather * cloudExpand);
            puff.Material.AlbedoColor = new Color(0.08f, 0.08f, 0.16f, 0.88f * cloudAlpha);
            puff.Material.EmissionEnergyMultiplier = (0.35f + 0.75f * internalFlash) * cloudAlpha;
        }

        // Crackling internal cloud arcs
        float arcAlpha = VfxKit.SmoothStep(0.14f, 0.42f, t) * (1.0f - VfxKit.SmoothStep(1.65f, 1.98f, t));
        float arcRad = 2.0f * _scale * gather;
        for (int i = 0; i < _cloudArcs.Count; i++)
        {
            MeshInstance3D arc = _cloudArcs[i];
            if (arcAlpha <= 0.02f)
            {
                arc.Visible = false;
                continue;
            }

            arc.Visible = true;
            float a0 = i * (Mathf.Tau / CloudArcCount) + t * 1.4f + VfxKit.Hash(frame / 3, i, 29) * 0.8f;
            float a1 = a0 + 1.65f;
            Vector3 p0 = _cloudCenter + new Vector3(Mathf.Cos(a0) * arcRad, -0.18f, Mathf.Sin(a0) * arcRad);
            Vector3 p1 = _cloudCenter + new Vector3(Mathf.Cos(a1) * arcRad * 0.75f, -0.22f, Mathf.Sin(a1) * arcRad * 0.75f);

            LightningBoltBuilder.FillBoltPoints(_cloudArcBuffer, p0, p1, 0.34f * _scale, frame, 300 + i * 41);
            VfxPrimitives.UpdateRibbon(arc, _cloudArcBuffer, 0.16f * _scale * arcAlpha, 0.10f * _scale * arcAlpha);
            LightningBoltBuilder.SetRibbonIntensity(arc, arcAlpha, 3.4f * arcAlpha);
        }

        if (_cloudLight is not null)
        {
            _cloudLight.LightEnergy = 5.2f * cloudAlpha * internalFlash;
        }

        if (_groundSeal is not null)
        {
            float sealOpen = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.38f));
            float sealFade = 1.0f - VfxKit.SmoothStep(1.62f, 2.08f, t);
            float prog = VfxKit.Clamp01(t / 0.45f) * sealFade;
            _groundSeal.Visible = prog > 0.01f;
            _groundSeal.Scale = Vector3.One * sealOpen;
            _groundSeal.Rotation = new Vector3(0.0f, t * 0.9f, 0.0f);
            VfxPrimitives.SetShaderParam(_groundSeal, "progress", prog);
        }
    }

    private void UpdateStrikes(float t, float dt, int frame)
    {
        float arenaFlash = 0.0f;
        float scorchFade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);

        for (int i = 0; i < _strikes.Count; i++)
        {
            ThunderStrikeVisual strike = _strikes[i];
            float age = t - strike.StrikeTime;

            if (age < 0.0f)
            {
                strike.CoreBolt.Visible = false;
                strike.ForkA.Visible = false;
                strike.ForkB.Visible = false;
                strike.ShockRing.Visible = false;
                strike.ScorchMark.Visible = false;
                strike.StrikeLight.LightEnergy = 0.0f;
                continue;
            }

            if (dt > 0.0f && !strike.BurstSpawned)
            {
                strike.BurstSpawned = true;
                SpawnStrikeBurst(strike.GroundTarget, heavy: i == 1);
            }

            // Bolt snaps down in 0.028s, pulses fiercely, then decays over 0.26s so 2-3 bolts overlap
            float dropU = VfxKit.Clamp01(age / 0.028f);
            Vector3 currentTip = strike.SkyOrigin.Lerp(strike.GroundTarget, dropU);
            float boltLife = VfxKit.Bell(age, 0.018f, 0.26f);
            float flicker = 0.65f + 0.35f * VfxKit.Hash(frame, i, 211);
            float boltAlpha = boltLife * flicker;

            if (boltAlpha > 0.03f)
            {
                strike.CoreBolt.Visible = true;
                LightningBoltBuilder.FillBoltPoints(_boltBuffer, strike.SkyOrigin, currentTip, 0.68f * _scale, frame, strike.Seed);

                float wTop = 0.82f * _scale * Mathf.Clamp(boltLife * 1.2f, 0.25f, 1.0f);
                float wBot = 0.58f * _scale * Mathf.Clamp(boltLife * 1.2f, 0.25f, 1.0f);
                VfxPrimitives.UpdateRibbon(strike.CoreBolt, _boltBuffer, wTop, wBot);
                LightningBoltBuilder.SetRibbonIntensity(strike.CoreBolt, boltAlpha, 5.6f * (0.6f + 0.6f * boltLife));

                UpdateFork(strike.ForkA, _boltBuffer[BoltPoints / 3], strike.GroundTarget, 0.55f, frame, strike.Seed + 41, boltAlpha);
                UpdateFork(strike.ForkB, _boltBuffer[(BoltPoints * 2) / 3], strike.GroundTarget, -0.60f, frame, strike.Seed + 83, boltAlpha);
            }
            else
            {
                strike.CoreBolt.Visible = false;
                strike.ForkA.Visible = false;
                strike.ForkB.Visible = false;
            }

            // Ground shock ring
            float ringU = VfxKit.Clamp01(age / 0.55f);
            strike.ShockRing.Visible = ringU < 0.99f;
            float ringScale = Mathf.Lerp(0.35f, 2.55f * _scale, VfxKit.EaseOutCubic(ringU));
            strike.ShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            LightningBoltBuilder.SetRingColor(strike.ShockRing, ThunderboltPalette.Primary, 1.0f - VfxKit.EaseOutQuad(ringU));

            // Ground scorch mark
            strike.ScorchMark.Visible = scorchFade > 0.01f;
            VfxPrimitives.SetShaderParam(strike.ScorchMark, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f)));
            VfxPrimitives.SetShaderParam(strike.ScorchMark, "fade", scorchFade);

            float lightPulse = VfxKit.Bell(age, 0.015f, 0.16f) * flicker;
            strike.StrikeLight.LightEnergy = 7.2f * lightPulse;
            arenaFlash = Mathf.Max(arenaFlash, lightPulse);
        }

        if (_arenaFlashLight is not null)
        {
            _arenaFlashLight.LightEnergy = 8.5f * arenaFlash;
        }
    }

    private void UpdateFork(
        MeshInstance3D fork,
        Vector3 branchStart,
        Vector3 groundRef,
        float dirSign,
        int frame,
        int seed,
        float boltAlpha)
    {
        if (boltAlpha <= 0.06f)
        {
            fork.Visible = false;
            return;
        }

        fork.Visible = true;
        float angle = (VfxKit.Hash(frame / 2, seed, 11) * 1.8f + 0.4f) * dirSign;
        Vector3 radial = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)) * (1.25f * _scale);
        Vector3 branchEnd = new Vector3(
            branchStart.X + radial.X,
            Mathf.Lerp(branchStart.Y, groundRef.Y, 0.65f),
            branchStart.Z + radial.Z);

        LightningBoltBuilder.FillBoltPoints(_forkBuffer, branchStart, branchEnd, 0.34f * _scale, frame, seed);
        VfxPrimitives.UpdateRibbon(fork, _forkBuffer, 0.26f * _scale * boltAlpha, 0.05f * _scale);
        LightningBoltBuilder.SetRibbonIntensity(fork, boltAlpha * 0.90f, 3.8f);
    }

    private void SpawnStrikeBurst(Vector3 groundPos, bool heavy)
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: heavy ? 36 : 22,
            lifetime: 0.52f,
            speedMin: 2.4f * _scale,
            speedMax: (heavy ? 6.0f : 4.8f) * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: ThunderboltPalette.Core,
            endColor: ThunderboltPalette.Primary,
            gravity: new Vector3(0.0f, -5.5f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        burst.Position = groundPos + Vector3.Up * 0.25f;
        AddChild(burst);
    }
}
