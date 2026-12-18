using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Shiva Summon — Diamond Dust VFX:
/// freezes the arena beneath a 6-point frost mandala and rime decal while 10 tall translucent
/// hexagonal mirror-ice monoliths rise into a cathedral ring enclosing a frost barrier dome,
/// holds an iconic silent beat pause with a twinkling central starlight snap-spark, then
/// flashes blinding white and shatters simultaneously into radial shards, double diamond-cyan
/// shockwaves, and a glittering blizzard of star sparks.
/// </summary>
[VfxSpell("shiva_diamond_dust")]
public partial class ShivaDiamondDustVfx : VfxBaseEffect
{
    private const int MonolithCount = 10;
    private const int RadialShardCount = 20;
    private const float PauseStart = 0.85f;
    private const float ShatterStart = 1.42f;

    private static readonly VfxPalette DiamondIcePalette = new(
        Core: new Color(0.98f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.20f, 0.75f, 0.98f, 1.0f),
        Secondary: new Color(0.05f, 0.26f, 0.72f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.34f, 1.0f),
        LightColor: new Color(0.72f, 0.96f, 1.00f, 1.0f));

    private static readonly VfxPalette WhiteFlashPalette = new(
        Core: Colors.White,
        Primary: new Color(0.84f, 0.98f, 1.00f, 1.0f),
        Secondary: new Color(0.40f, 0.88f, 1.00f, 1.0f),
        DarkAccent: new Color(0.08f, 0.20f, 0.42f, 1.0f),
        LightColor: Colors.White);

    private readonly MonolithData[] _monoliths = new MonolithData[MonolithCount];
    private readonly ShardData[] _shards = new ShardData[RadialShardCount];

    private float _scale;
    private bool _hasShattered;
    private float _shockMaxRadius;

    private MeshInstance3D? _frostMandala;
    private MeshInstance3D? _frostGroundRime;
    private MeshInstance3D? _frostDome;
    private MeshInstance3D? _snapStarCore;
    private MeshInstance3D? _snapFlareH;
    private MeshInstance3D? _snapFlareV;
    private MeshInstance3D? _shockRingInner;
    private MeshInstance3D? _shockRingOuter;
    private CpuParticles3D? _freezeMist;
    private CpuParticles3D? _glitterBlizzard;
    private OmniLight3D? _shivaLight;

    private sealed class MonolithData
    {
        public MeshInstance3D Mesh = null!;
        public Material Material = null!;
        public Vector3 BasePos;
        public Vector3 LeanDir;
        public Vector3 RadialOut;
        public float WidthScale;
        public float HeightScale;
        public float Roll;
        public float RiseDelay;
    }

    private sealed class ShardData
    {
        public MeshInstance3D Mesh = null!;
        public Material Material = null!;
        public Vector3 StartPos;
        public Vector3 Velocity;
        public Vector3 SpinAxis;
        public float SpinSpeed;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.45f;
        _hasShattered = false;
        _scale = Mathf.Max(0.45f, Context.Scale);

        ComputeShockMaxRadius();

        // Phase 1: Wide crystalline frost mandala (starPoints = 6, radius = 2.8)
        _frostMandala = VfxPrimitives.CreateRuneSeal(2.8f * _scale, DiamondIcePalette, starPoints: 6, spinSpeed: 0.75f, emission: 2.8f);
        _frostMandala.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_frostMandala, "progress", 0.0f);
        AddChild(_frostMandala);

        // Spreading frost ground rime (patternType = 1, radius = 3.0)
        _frostGroundRime = VfxPrimitives.CreateGroundMark(3.0f * _scale, DiamondIcePalette, patternType: 1, emission: 2.2f);
        _frostGroundRime.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_frostGroundRime, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_frostGroundRime, "fade", 1.0f);
        AddChild(_frostGroundRime);

        SetupMonoliths();
        SetupFrostDomeAndSnapSpark();
        SetupShatterShardsAndRings();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.35f, -2.8f);

        // Glittering diamond dust explosion across affected tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileDust = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.85f,
                speedMin: 1.4f * _scale,
                speedMax: 3.6f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: Colors.White,
                endColor: DiamondIcePalette.Primary,
                gravity: new Vector3(0.0f, -1.6f, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            tileDust.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(tileDust);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= ShatterStart && !_hasShattered)
        {
            _hasShattered = true;
            SpawnShatterBurst();
        }
        else if (t < ShatterStart)
        {
            _hasShattered = false;
        }

        UpdateMandalaAndRime(t);
        UpdateMonoliths(t);
        UpdateFrostDome(t);
        UpdateSnapStarlight(t);
        UpdateShatterShardsAndRings(t);
        UpdateParticlesAndLight(t);
    }

    private void ComputeShockMaxRadius()
    {
        float maxD = 3.8f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = Context.TargetPos.DistanceTo(points[i]);
            if (d > maxD)
            {
                maxD = d + 0.85f * _scale;
            }
        }

        _shockMaxRadius = maxD;
    }

    private void SetupMonoliths()
    {
        ArrayMesh monolithMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.18f * _scale,
            height: 2.35f * _scale,
            sides: 6);

        Vector3 cathedralApex = Context.TargetPos + Vector3.Up * (4.6f * _scale);

        for (int i = 0; i < MonolithCount; i++)
        {
            float angle = (i / (float)MonolithCount) * Mathf.Tau;
            float ringR = (2.05f + 0.14f * VfxKit.Hash(i, 17, 5)) * _scale;
            Vector3 radial = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            Vector3 basePos = Context.TargetPos + radial * ringR + new Vector3(0.0f, -0.22f * _scale, 0.0f);

            Material mat = VfxPrimitives.CreateCrystalMaterial(DiamondIcePalette, alpha: 0.62f, emission: 1.05f);
            MeshInstance3D node = new()
            {
                Mesh = monolithMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(node);

            _monoliths[i] = new MonolithData
            {
                Mesh = node,
                Material = mat,
                BasePos = basePos,
                LeanDir = (cathedralApex - basePos).Normalized(),
                RadialOut = radial,
                WidthScale = 0.88f + 0.22f * VfxKit.Hash(i, 31, 9),
                HeightScale = 0.88f + 0.26f * VfxKit.Hash(i, 43, 11),
                Roll = angle + Mathf.Pi / 6.0f,
                RiseDelay = 0.10f + i * 0.032f
            };
        }
    }

    private void SetupFrostDomeAndSnapSpark()
    {
        _frostDome = VfxPrimitives.CreateShieldDome(1.45f * _scale, DiamondIcePalette, hexScale: 10.0f, emission: 1.2f);
        _frostDome.Position = Context.TargetPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        _frostDome.Visible = false;
        VfxPrimitives.SetShaderParam(_frostDome, "alpha_scale", 0.0f);
        AddChild(_frostDome);

        // Twinkling central starlight snap spark (Phase 2)
        Vector3 snapCenter = Context.TargetPos + Vector3.Up * (1.45f * _scale);

        _snapStarCore = VfxPrimitives.CreateEnergySphere(0.14f * _scale, WhiteFlashPalette, emission: 6.5f, displaceAmp: 0.01f);
        _snapStarCore.Position = snapCenter;
        _snapStarCore.Visible = false;
        AddChild(_snapStarCore);

        ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.032f * _scale, 0.55f * _scale, sides: 4);
        Material flareMat = VfxPrimitives.CreateEmissiveMaterial(Colors.White, emissionEnergy: 6.0f, additive: true, unshaded: true);

        _snapFlareH = new MeshInstance3D
        {
            Mesh = spikeMesh,
            MaterialOverride = flareMat,
            Position = snapCenter,
            Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_snapFlareH);

        _snapFlareV = new MeshInstance3D
        {
            Mesh = spikeMesh,
            MaterialOverride = flareMat,
            Position = snapCenter,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_snapFlareV);
    }

    private void SetupShatterShardsAndRings()
    {
        ArrayMesh shardMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.12f * _scale, 0.65f * _scale, sides: 5);

        for (int i = 0; i < RadialShardCount; i++)
        {
            Material mat = VfxPrimitives.CreateCrystalMaterial(WhiteFlashPalette, alpha: 0.92f, emission: 3.2f);
            MeshInstance3D shard = new()
            {
                Mesh = shardMesh,
                MaterialOverride = mat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(shard);

            float angle = (i / (float)RadialShardCount) * Mathf.Tau + (VfxKit.Hash(i, 7, 19) - 0.5f) * 0.25f;
            float ringR = Mathf.Lerp(0.85f, 1.95f, VfxKit.Hash(i, 13, 3)) * _scale;
            float h = Mathf.Lerp(0.45f, 2.25f, VfxKit.Hash(i, 23, 7)) * _scale;
            Vector3 radialDir = new Vector3(Mathf.Cos(angle), Mathf.Lerp(0.18f, 0.72f, VfxKit.Hash(i, 37, 11)), Mathf.Sin(angle)).Normalized();
            float speed = Mathf.Lerp(4.2f, 8.6f, VfxKit.Hash(i, 53, 2)) * _scale;

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 61, 1) - 0.5f,
                VfxKit.Hash(i, 67, 2) - 0.5f,
                VfxKit.Hash(i, 71, 3) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _shards[i] = new ShardData
            {
                Mesh = shard,
                Material = mat,
                StartPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * ringR, h, Mathf.Sin(angle) * ringR),
                Velocity = radialDir * speed,
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(6.0f, 14.0f, VfxKit.Hash(i, 79, 5))
            };
        }

        _shockRingInner = VfxPrimitives.CreateShockRing(0.48f, 1.0f, WhiteFlashPalette, emission: 4.8f);
        _shockRingInner.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _shockRingInner.Visible = false;
        AddChild(_shockRingInner);

        _shockRingOuter = VfxPrimitives.CreateShockRing(0.62f, 1.0f, DiamondIcePalette, emission: 3.6f);
        _shockRingOuter.Position = Context.TargetPos + new Vector3(0.0f, 0.14f, 0.0f);
        _shockRingOuter.Visible = false;
        AddChild(_shockRingOuter);
    }

    private void SetupParticlesAndLight()
    {
        _freezeMist = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.78f,
            speedMin: 0.45f * _scale,
            speedMax: 1.25f * _scale,
            scaleMin: 0.30f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(DiamondIcePalette.Primary.R, DiamondIcePalette.Primary.G, DiamondIcePalette.Primary.B, 0.34f),
            endColor: new Color(DiamondIcePalette.Secondary.R, DiamondIcePalette.Secondary.G, DiamondIcePalette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: false,
            additive: false);
        if (_freezeMist.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        _freezeMist.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _freezeMist.EmissionRingRadius = 2.4f * _scale;
        _freezeMist.EmissionRingInnerRadius = 0.8f * _scale;
        _freezeMist.Position = Context.TargetPos + new Vector3(0.0f, 0.16f * _scale, 0.0f);
        _freezeMist.Emitting = false;
        AddChild(_freezeMist);

        _glitterBlizzard = VfxPrimitives.CreateContinuousParticles(
            count: 64,
            lifetime: 1.05f,
            speedMin: 0.9f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: Colors.White,
            endColor: DiamondIcePalette.Primary,
            gravity: new Vector3(0.0f, -1.35f, 0.0f),
            direction: Vector3.Down,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _glitterBlizzard.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _glitterBlizzard.EmissionRingRadius = 2.8f * _scale;
        _glitterBlizzard.EmissionRingInnerRadius = 0.2f * _scale;
        _glitterBlizzard.Position = Context.TargetPos + Vector3.Up * (2.8f * _scale);
        _glitterBlizzard.Emitting = false;
        AddChild(_glitterBlizzard);

        _shivaLight = VfxPrimitives.CreateDynamicLight(DiamondIcePalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _shivaLight.Position = Context.TargetPos + Vector3.Up * (1.6f * _scale);
        AddChild(_shivaLight);
    }

    private void SpawnShatterBurst()
    {
        CpuParticles3D diamondBurst = VfxPrimitives.CreateParticleBurst(
            count: 84,
            lifetime: 0.95f,
            speedMin: 3.2f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: DiamondIcePalette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        diamondBurst.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
        AddChild(diamondBurst);
    }

    private void UpdateMandalaAndRime(float t)
    {
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);

        if (_frostMandala is not null)
        {
            // Freeze mandala spin during silent beat pause (0.85 -> 1.42s)
            float spinAngle = t < PauseStart
                ? t * 0.65f
                : (t < ShatterStart ? PauseStart * 0.65f : PauseStart * 0.65f + (t - ShatterStart) * 1.15f);

            float flash = VfxKit.Bell(t - ShatterStart, 0.02f, 0.14f);
            _frostMandala.Visible = fadeOut > 0.01f;
            _frostMandala.Scale = Vector3.One * Mathf.Lerp(0.42f, 1.0f, open);
            _frostMandala.Rotation = new Vector3(0.0f, spinAngle, 0.0f);
            VfxPrimitives.SetShaderParam(_frostMandala, "progress", open * fadeOut);
            VfxPrimitives.SetShaderParam(_frostMandala, "emission_strength", (2.8f + 3.8f * flash) * fadeOut);
        }

        if (_frostGroundRime is not null)
        {
            float rimeSpread = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / PauseStart));
            _frostGroundRime.Visible = fadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_frostGroundRime, "progress", rimeSpread);
            VfxPrimitives.SetShaderParam(_frostGroundRime, "fade", fadeOut);
        }
    }

    private void UpdateMonoliths(float t)
    {
        float flashPulse = VfxKit.Bell(t - ShatterStart, 0.02f, 0.10f);
        float shatterAge = Mathf.Max(0.0f, t - ShatterStart);
        float shatterDissolve = VfxKit.SmoothStep(ShatterStart + 0.06f, 2.08f, t);

        for (int i = 0; i < MonolithCount; i++)
        {
            MonolithData m = _monoliths[i];
            if (t < m.RiseDelay || shatterDissolve >= 0.995f)
            {
                m.Mesh.Visible = false;
                continue;
            }

            m.Mesh.Visible = true;

            // Phase 1: rise smoothly up to PauseStart, then freeze completely motionless through Phase 2
            float riseEnd = 0.42f;
            float riseU = VfxKit.Clamp01((Mathf.Min(t, PauseStart) - m.RiseDelay) / riseEnd);
            float hPop = riseU < 1.0f ? Mathf.Max(0.03f, VfxKit.EaseOutBack(riseU)) : 1.0f;
            float wPop = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(riseU));

            Vector3 pos = m.BasePos;
            Vector3 dir = m.LeanDir;
            float roll = m.Roll;
            float scaleMul = 1.0f;

            if (t >= ShatterStart)
            {
                // Phase 3: simultaneous outward explosion
                float fling = VfxKit.EaseOutCubic(VfxKit.Clamp01(shatterAge / 0.52f));
                pos += m.RadialOut * (2.8f * _scale * fling) + Vector3.Up * (0.95f * _scale * fling);
                dir = (m.LeanDir + m.RadialOut * (1.25f * fling)).Normalized();
                roll += fling * 2.4f;
                scaleMul = Mathf.Lerp(1.0f, 0.22f, shatterDissolve);
            }

            Vector3 localScale = new(
                m.WidthScale * wPop * scaleMul * (1.0f + 0.14f * flashPulse),
                m.HeightScale * hPop * scaleMul,
                m.WidthScale * wPop * scaleMul * (1.0f + 0.14f * flashPulse));

            m.Mesh.Transform = BuildCrystalTransform(pos, dir, localScale, roll);

            float glint = (t >= PauseStart && t < ShatterStart)
                ? 1.20f + 0.20f * Mathf.Sin((t - PauseStart) * 5.0f + i * 0.6f)
                : 1.05f;
            float emission = Mathf.Lerp(glint, 2.8f, flashPulse) * (1.0f - 0.55f * shatterDissolve);
            float alpha = 0.62f * (1.0f - 0.35f * shatterDissolve);
            UpdateCrystalMaterial(m.Material, emission, alpha, shatterDissolve, flashPulse);
        }
    }

    private void UpdateFrostDome(float t)
    {
        if (_frostDome is null)
        {
            return;
        }

        float dissolve = VfxKit.SmoothStep(ShatterStart + 0.04f, 1.96f, t);
        if (t < 0.28f || dissolve >= 0.995f)
        {
            _frostDome.Visible = false;
            return;
        }

        _frostDome.Visible = true;
        float openU = VfxKit.Clamp01((Mathf.Min(t, PauseStart) - 0.28f) / 0.45f);
        float flashPulse = VfxKit.Bell(t - ShatterStart, 0.02f, 0.10f);
        float expand = t >= ShatterStart
            ? 1.0f + 0.42f * VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ShatterStart) / 0.38f))
            : 1.0f;

        // Frozen motionless during PauseStart -> ShatterStart
        float rotY = t < PauseStart ? t * 0.40f : PauseStart * 0.40f;

        _frostDome.Scale = Vector3.One * (VfxKit.EaseOutBack(openU) * expand);
        _frostDome.Rotation = new Vector3(0.0f, rotY, 0.0f);

        Color primary = DiamondIcePalette.Primary.Lerp(Colors.White, flashPulse * 0.6f);
        VfxPrimitives.SetShaderParam(_frostDome, "primary_color", primary);
        VfxPrimitives.SetShaderParam(_frostDome, "emission_strength", Mathf.Lerp(1.2f, 2.8f, flashPulse));
        VfxPrimitives.SetShaderParam(_frostDome, "alpha_scale", 0.35f * VfxKit.Clamp01(openU * 1.4f) * (1.0f - dissolve));
        VfxPrimitives.SetShaderParam(_frostDome, "dissolve", dissolve);
    }

    private void UpdateSnapStarlight(float t)
    {
        if (_snapStarCore is null || _snapFlareH is null || _snapFlareV is null)
        {
            return;
        }

        if (t < PauseStart || t >= ShatterStart + 0.18f)
        {
            _snapStarCore.Visible = false;
            _snapFlareH.Visible = false;
            _snapFlareV.Visible = false;
            return;
        }

        float pauseU = VfxKit.Clamp01((t - PauseStart) / (ShatterStart - PauseStart));
        float snapPeak = VfxKit.Bell(t - (ShatterStart - 0.04f), 0.03f, 0.08f);
        float twinkle = 0.78f + 0.35f * Mathf.Sin(t * 28.0f);
        float coreScale = Mathf.Lerp(0.25f, 1.35f, VfxKit.EaseOutCubic(pauseU)) * (1.0f + 1.8f * snapPeak);
        float flareScale = Mathf.Lerp(0.20f, 1.25f, pauseU) * twinkle * (1.0f + 2.2f * snapPeak);

        _snapStarCore.Visible = true;
        _snapStarCore.Scale = Vector3.One * coreScale;
        VfxPrimitives.SetShaderParam(_snapStarCore, "alpha_scale", 1.0f - VfxKit.SmoothStep(ShatterStart, ShatterStart + 0.18f, t));
        VfxPrimitives.SetShaderParam(_snapStarCore, "emission_strength", 6.5f + 5.0f * snapPeak);

        _snapFlareH.Visible = true;
        _snapFlareH.Scale = new Vector3(flareScale, flareScale * 1.3f, flareScale);

        _snapFlareV.Visible = true;
        _snapFlareV.Scale = new Vector3(flareScale, flareScale * 1.3f, flareScale);
    }

    private void UpdateShatterShardsAndRings(float t)
    {
        float age = t - ShatterStart;
        if (age < 0.0f)
        {
            for (int i = 0; i < RadialShardCount; i++)
            {
                _shards[i].Mesh.Visible = false;
            }

            if (_shockRingInner is not null) _shockRingInner.Visible = false;
            if (_shockRingOuter is not null) _shockRingOuter.Visible = false;
            return;
        }

        float shardLife = 0.85f;
        float shardDiss = VfxKit.SmoothStep(0.35f, shardLife, age);
        for (int i = 0; i < RadialShardCount; i++)
        {
            ShardData s = _shards[i];
            if (age >= shardLife)
            {
                s.Mesh.Visible = false;
                continue;
            }

            s.Mesh.Visible = true;
            Vector3 gravityOffset = new(0.0f, -2.6f * age * age, 0.0f);
            s.Mesh.Position = s.StartPos + s.Velocity * age + gravityOffset;
            s.Mesh.Rotation = s.SpinAxis * (age * s.SpinSpeed);
            s.Mesh.Scale = Vector3.One * Mathf.Lerp(1.0f, 0.18f, shardDiss);
            UpdateCrystalMaterial(s.Material, 3.4f * (1.0f - 0.5f * shardDiss), 0.92f * (1.0f - shardDiss), shardDiss, 0.25f);
        }

        UpdateRing(_shockRingInner, age, 0.65f, _shockMaxRadius, Colors.White, 4.8f);
        UpdateRing(_shockRingOuter, age - 0.07f, 0.78f, _shockMaxRadius * 1.08f, DiamondIcePalette.Primary, 3.8f);
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_freezeMist is not null)
        {
            _freezeMist.Emitting = t >= 0.04f && t < PauseStart + 0.05f;
        }

        if (_glitterBlizzard is not null)
        {
            _glitterBlizzard.Emitting = t >= ShatterStart && t <= 2.38f;
        }

        if (_shivaLight is not null)
        {
            float freezeGlow = VfxKit.Span(t, 0.05f, ShatterStart, 0.20f) * 2.4f;
            float snapGlow = VfxKit.Bell(t - (ShatterStart - 0.03f), 0.03f, 0.10f) * 3.5f;
            float shatterFlash = VfxKit.Bell(t - ShatterStart, 0.02f, 0.45f) * 8.5f;
            float tailFade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);
            _shivaLight.LightEnergy = (freezeGlow + snapGlow + shatterFlash) * tailFade;
        }
    }

    private void UpdateCrystalMaterial(Material mat, float emission, float alpha, float dissolve, float flash)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", DiamondIcePalette.Secondary.Lerp(Colors.White, flash * 0.9f));
            sm.SetShaderParameter("rim_color", DiamondIcePalette.Primary.Lerp(Colors.White, flash));
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            Color col = DiamondIcePalette.Primary.Lerp(Colors.White, flash);
            std.AlbedoColor = new Color(col.R, col.G, col.B, alpha * (1.0f - dissolve));
            std.Emission = col;
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static void UpdateRing(MeshInstance3D? ring, float age, float duration, float maxRadius, Color tint, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / duration);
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
