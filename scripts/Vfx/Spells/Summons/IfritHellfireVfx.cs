using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Ifrit Summon — Hellfire VFX:
/// ignites a giant 5-point fiery summon pentagram beneath the target flanked by twin curved
/// flaming demon-horn ribbons and a rising fire vortex, erupts in a towering crimson-orange
/// inferno pillar with a sweeping volcanic fire wave across all affected tiles, 8 flying magma
/// chunks, glowing magma fissures, and a roaring cinder shower that dissolves into drifting embers.
/// </summary>
[VfxSpell("ifrit_hellfire")]
public partial class IfritHellfireVfx : VfxBaseEffect
{
    private const float EruptionStart = 0.75f;
    private const float DissolveStart = 1.95f;
    private const int HornSamples = 16;
    private const int MagmaChunkCount = 8;
    private const int MaxTileFlares = 12;

    private static readonly VfxPalette HellfirePalette = new(
        Core: new Color(1.00f, 0.96f, 0.76f, 1.0f),
        Primary: new Color(1.00f, 0.36f, 0.06f, 1.0f),
        Secondary: new Color(0.84f, 0.08f, 0.04f, 1.0f),
        DarkAccent: new Color(0.18f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.50f, 0.14f, 1.0f));

    private static readonly VfxPalette InfernoOuterPalette = new(
        Core: new Color(1.00f, 0.96f, 0.76f, 1.0f),
        Primary: new Color(1.00f, 0.36f, 0.06f, 1.0f),
        Secondary: new Color(0.44f, 0.03f, 0.03f, 1.0f),
        DarkAccent: new Color(0.18f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.50f, 0.14f, 1.0f));

    private static readonly VfxPalette InfernoCorePalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.70f, 0.18f, 1.0f),
        Secondary: new Color(1.00f, 0.24f, 0.05f, 1.0f),
        DarkAccent: new Color(0.24f, 0.05f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.76f, 0.32f, 1.0f));

    private readonly Vector3[] _hornBuffer = new Vector3[HornSamples];
    private readonly MagmaChunk[] _chunks = new MagmaChunk[MagmaChunkCount];
    private readonly List<TileFlare> _tileFlares = new();

    private float _scale;
    private float _waveMaxRadius;
    private bool _darkSmokeSpawned;

    private MeshInstance3D? _pentagramSeal;
    private MeshInstance3D? _magmaGroundMark;
    private MeshInstance3D? _leftHornRibbon;
    private MeshInstance3D? _rightHornRibbon;
    private MeshInstance3D? _vortexCone;
    private MeshInstance3D? _infernoOuter;
    private MeshInstance3D? _infernoCore;
    private MeshInstance3D? _fireWavePrimary;
    private MeshInstance3D? _fireWaveSecondary;
    private CpuParticles3D? _cinderShower;
    private CpuParticles3D? _driftEmbers;
    private OmniLight3D? _infernoLight;

    private sealed class MagmaChunk
    {
        public MeshInstance3D Mesh = null!;
        public Vector3 StartPos;
        public Vector3 LandPos;
        public float ArcHeight;
        public float LaunchTime;
        public float LandTime;
        public Vector3 SpinAxis;
        public float SpinSpeed;
        public bool Landed;
    }

    private sealed class TileFlare
    {
        public MeshInstance3D Ring = null!;
        public MeshInstance3D Plume = null!;
        public Vector3 Position;
        public float TriggerTime;
        public bool BurstSpawned;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.6f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _darkSmokeSpawned = false;
        _tileFlares.Clear();

        // Phase 1: Giant fiery summon pentagram (starPoints = 5, radius = 2.8)
        _pentagramSeal = VfxPrimitives.CreateRuneSeal(2.8f * _scale, HellfirePalette, starPoints: 5, spinSpeed: 1.15f, emission: 3.3f);
        _pentagramSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_pentagramSeal, "progress", 0.0f);
        AddChild(_pentagramSeal);

        // Twin curved flaming demon-horn ribbons
        _leftHornRibbon = VfxPrimitives.CreateDynamicRibbon(HellfirePalette, emission: 3.8f, jitterAmp: 0.14f);
        _leftHornRibbon.Visible = false;
        AddChild(_leftHornRibbon);

        _rightHornRibbon = VfxPrimitives.CreateDynamicRibbon(HellfirePalette, emission: 3.8f, jitterAmp: 0.14f);
        _rightHornRibbon.Visible = false;
        AddChild(_rightHornRibbon);

        // Rising fiery vortex cone
        float vortexHeight = 3.8f * _scale;
        _vortexCone = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.65f * _scale,
            bottomRadius: 0.42f * _scale,
            height: vortexHeight,
            palette: HellfirePalette,
            emission: 3.1f,
            scroll: new Vector2(1.4f, -3.2f));
        _vortexCone.Position = Context.TargetPos + Vector3.Up * (vortexHeight * 0.5f);
        _vortexCone.Visible = false;
        AddChild(_vortexCone);

        // Phase 2: Towering crimson-orange inferno pillar
        float pillarHeight = 4.2f * _scale;
        _infernoOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.55f * _scale,
            bottomRadius: 0.92f * _scale,
            height: pillarHeight,
            palette: InfernoOuterPalette,
            emission: 2.2f,
            scroll: new Vector2(0.85f, -4.4f));
        _infernoOuter.Position = Context.TargetPos + Vector3.Up * (pillarHeight * 0.5f);
        _infernoOuter.Visible = false;
        AddChild(_infernoOuter);

        _infernoCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.42f * _scale,
            bottomRadius: 0.28f * _scale,
            height: pillarHeight * 0.94f,
            palette: InfernoCorePalette,
            emission: 5.4f,
            scroll: new Vector2(-0.6f, -5.6f));
        _infernoCore.Position = Context.TargetPos + Vector3.Up * (pillarHeight * 0.47f);
        _infernoCore.Visible = false;
        AddChild(_infernoCore);

        // Expanding volcanic fire wave rings
        _fireWavePrimary = VfxPrimitives.CreateShockRing(0.52f, 1.0f, InfernoCorePalette, emission: 4.2f);
        _fireWavePrimary.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _fireWavePrimary.Visible = false;
        AddChild(_fireWavePrimary);

        _fireWaveSecondary = VfxPrimitives.CreateShockRing(0.45f, 1.0f, HellfirePalette, emission: 3.4f);
        _fireWaveSecondary.Position = Context.TargetPos + new Vector3(0.0f, 0.16f, 0.0f);
        _fireWaveSecondary.Visible = false;
        AddChild(_fireWaveSecondary);

        // Glowing magma ground mark (patternType = 2, radius = 3.0)
        _magmaGroundMark = VfxPrimitives.CreateGroundMark(3.0f * _scale, HellfirePalette, patternType: 2, emission: 2.8f);
        _magmaGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _magmaGroundMark.Visible = false;
        AddChild(_magmaGroundMark);

        SetupImpactWaveTargets();
        SetupMagmaChunks();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.40f, -3.0f);

        CpuParticles3D cinderBurst = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 0.90f,
            speedMin: 3.4f * _scale,
            speedMax: 8.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: InfernoCorePalette.Core,
            endColor: HellfirePalette.Primary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 135.0f,
            starSprite: true,
            additive: true);
        cinderBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(cinderBurst);
    }

    private void SpawnDarkSmokePlume()
    {
        Color smokeStart = new(0.14f, 0.04f, 0.03f, 0.88f);
        Color smokeEnd = new(0.06f, 0.02f, 0.02f, 0.0f);
        CpuParticles3D plumeSmoke = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 1.05f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.45f * _scale,
            scaleMax: 1.05f * _scale,
            startColor: smokeStart,
            endColor: smokeEnd,
            gravity: new Vector3(0.0f, 2.0f, 0.0f),
            spread: 120.0f,
            starSprite: false,
            additive: false);
        if (plumeSmoke.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        plumeSmoke.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(plumeSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= ImpactTime - 0.12f && !_darkSmokeSpawned)
        {
            _darkSmokeSpawned = true;
            SpawnDarkSmokePlume();
        }

        UpdatePentagramAndVortex(t);
        UpdateDemonHorns(t);
        UpdateInfernoAndFireWave(t);
        UpdateMagmaChunks(t);
        UpdateMagmaGroundAndParticles(t);
    }

    private void SetupImpactWaveTargets()
    {
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        float maxDist = 3.6f * _scale;

        for (int i = 0; i < impactPoints.Count; i++)
        {
            float d = Context.TargetPos.DistanceTo(impactPoints[i]);
            if (d > maxDist)
            {
                maxDist = d + 0.8f * _scale;
            }
        }

        _waveMaxRadius = maxDist;
        float waveDuration = 0.62f;

        for (int i = 0; i < impactPoints.Count && _tileFlares.Count < MaxTileFlares; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            float dist = Context.TargetPos.DistanceTo(pt);
            float distFrac = VfxKit.Clamp01(dist / Mathf.Max(0.1f, _waveMaxRadius));
            float triggerTime = ImpactTime + distFrac * (waveDuration * 0.65f);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.48f * _scale, HellfirePalette, emission: 3.4f);
            ring.Position = pt + new Vector3(0.0f, 0.07f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            MeshInstance3D plume = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.46f * _scale,
                bottomRadius: 0.24f * _scale,
                height: 2.2f * _scale,
                palette: HellfirePalette,
                emission: 3.6f,
                scroll: new Vector2(0.5f, -4.0f));
            plume.Position = pt + Vector3.Up * (1.1f * _scale);
            plume.Visible = false;
            AddChild(plume);

            _tileFlares.Add(new TileFlare
            {
                Ring = ring,
                Plume = plume,
                Position = pt,
                TriggerTime = triggerTime,
                BurstSpawned = false
            });
        }
    }

    private void SetupMagmaChunks()
    {
        VfxPalette chunkPalette = new(
            InfernoCorePalette.Core,
            HellfirePalette.Primary,
            HellfirePalette.DarkAccent,
            HellfirePalette.DarkAccent,
            HellfirePalette.LightColor);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < MagmaChunkCount; i++)
        {
            float sizeMul = Mathf.Lerp(0.85f, 1.35f, VfxKit.Hash(i, 19, 7));
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(0.25f * _scale * sizeMul, seed: 301 + i * 29);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(chunkPalette, alpha: 0.98f, emission: 2.8f);

            MeshInstance3D chunkNode = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(chunkNode);

            float angle = (i / (float)MagmaChunkCount) * Mathf.Tau + (VfxKit.Hash(i, 5, 11) - 0.5f) * 0.35f;
            float dist = Mathf.Lerp(1.35f, 2.75f, VfxKit.Hash(i, 23, 17)) * _scale;
            Vector3 landPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.10f * _scale, Mathf.Sin(angle) * dist);

            if (impactPoints.Count > 1 && i < impactPoints.Count && impactPoints[i].DistanceSquaredTo(Context.TargetPos) > 0.08f)
            {
                landPos = impactPoints[i] + new Vector3(
                    (VfxKit.Hash(i, 37, 2) - 0.5f) * 0.3f * _scale,
                    0.10f * _scale,
                    (VfxKit.Hash(i, 41, 9) - 0.5f) * 0.3f * _scale);
            }

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 53, 1) - 0.5f,
                VfxKit.Hash(i, 59, 3) - 0.5f,
                VfxKit.Hash(i, 61, 5) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _chunks[i] = new MagmaChunk
            {
                Mesh = chunkNode,
                StartPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * 0.28f * _scale, 0.15f * _scale, Mathf.Sin(angle) * 0.28f * _scale),
                LandPos = landPos,
                ArcHeight = Mathf.Lerp(2.8f, 4.4f, VfxKit.Hash(i, 67, 13)) * _scale,
                LaunchTime = ImpactTime - 0.12f + i * 0.03f,
                LandTime = 1.65f + VfxKit.Hash(i, 71, 4) * 0.22f,
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(4.5f, 9.2f, VfxKit.Hash(i, 79, 8)),
                Landed = false
            };
        }
    }

    private void SetupParticlesAndLight()
    {
        _cinderShower = VfxPrimitives.CreateContinuousParticles(
            count: 52,
            lifetime: 0.90f,
            speedMin: 1.6f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: InfernoCorePalette.Core,
            endColor: HellfirePalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        _cinderShower.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _cinderShower.EmissionRingRadius = 2.6f * _scale;
        _cinderShower.EmissionRingInnerRadius = 0.4f * _scale;
        _cinderShower.Position = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        _cinderShower.Emitting = false;
        AddChild(_cinderShower);

        _driftEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.95f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.13f * _scale,
            startColor: HellfirePalette.Primary,
            endColor: HellfirePalette.Secondary,
            gravity: new Vector3(0.0f, 1.3f, 0.0f),
            direction: Vector3.Up,
            spread: 85.0f,
            starSprite: true,
            additive: true);
        _driftEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _driftEmbers.EmissionRingRadius = 2.0f * _scale;
        _driftEmbers.EmissionRingInnerRadius = 0.3f * _scale;
        _driftEmbers.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        _driftEmbers.Emitting = false;
        AddChild(_driftEmbers);

        _infernoLight = VfxPrimitives.CreateDynamicLight(HellfirePalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _infernoLight.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        AddChild(_infernoLight);
    }

    private void UpdatePentagramAndVortex(float t)
    {
        if (_pentagramSeal is not null)
        {
            float ignite = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
            float fadeOut = 1.0f - VfxKit.SmoothStep(DissolveStart, Duration, t);
            float pulse = 0.90f + 0.16f * VfxKit.Flicker(t, 18.0f);

            _pentagramSeal.Visible = fadeOut > 0.01f;
            _pentagramSeal.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, ignite);
            _pentagramSeal.Rotation = new Vector3(0.0f, t * 0.95f, 0.0f);
            VfxPrimitives.SetShaderParam(_pentagramSeal, "progress", ignite * fadeOut);
            VfxPrimitives.SetShaderParam(_pentagramSeal, "emission_strength", 3.3f * pulse * fadeOut);
        }

        if (_vortexCone is not null)
        {
            float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.08f) / 0.55f));
            float dissolve = VfxKit.SmoothStep(0.56f, 0.88f, t);
            float alpha = (1.0f - dissolve) * 0.85f;

            if (t < 0.08f || t >= 0.88f || alpha <= 0.01f)
            {
                _vortexCone.Visible = false;
            }
            else
            {
                float vortexH = 3.8f * _scale;
                float flicker = 0.88f + 0.24f * VfxKit.Flicker(t, 22.0f);
                float swirlScale = Mathf.Lerp(0.45f, 1.05f, rise) * (1.0f - 0.45f * dissolve);
                _vortexCone.Visible = true;
                _vortexCone.Position = Context.TargetPos + Vector3.Up * (vortexH * rise * 0.5f + dissolve * 0.45f * _scale);
                _vortexCone.Scale = new Vector3(swirlScale, Mathf.Max(0.05f, rise), swirlScale);
                _vortexCone.Rotation = new Vector3(0.0f, t * 3.6f, 0.0f);

                VfxPrimitives.SetShaderParam(_vortexCone, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_vortexCone, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(_vortexCone, "emission_strength", 3.2f * flicker * (1.0f - 0.5f * dissolve));
            }
        }
    }

    private void UpdateDemonHorns(float t)
    {
        float grow = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.10f) / 0.60f));
        float dissolve = VfxKit.SmoothStep(DissolveStart, 2.45f, t);
        float alpha = (1.0f - dissolve) * VfxKit.Clamp01((t - 0.08f) / 0.16f);

        UpdateSingleHorn(_leftHornRibbon, -1.0f, t, grow, dissolve, alpha);
        UpdateSingleHorn(_rightHornRibbon, 1.0f, t, grow, dissolve, alpha);
    }

    private void UpdateSingleHorn(MeshInstance3D? ribbon, float sideSign, float t, float grow, float dissolve, float alpha)
    {
        if (ribbon is null)
        {
            return;
        }

        if (t < 0.08f || alpha <= 0.01f)
        {
            ribbon.Visible = false;
            return;
        }

        ribbon.Visible = true;

        // Symmetrical curved demon horn sweeping out from base, curling up and inward at tip
        float flareBoost = 1.0f + 0.14f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f);
        float riseDrift = dissolve * 0.75f * _scale;

        Vector3 p0 = Context.TargetPos + new Vector3(sideSign * 0.62f * _scale, 0.08f * _scale + riseDrift, 0.0f);
        Vector3 p1 = Context.TargetPos + new Vector3(sideSign * 2.55f * _scale * flareBoost, 0.95f * _scale + riseDrift, 0.25f * _scale);
        Vector3 p2 = Context.TargetPos + new Vector3(sideSign * 2.25f * _scale * flareBoost, 2.35f * _scale + riseDrift, -0.15f * _scale);
        Vector3 p3 = Context.TargetPos + new Vector3(sideSign * 1.15f * _scale * flareBoost, 3.1f * _scale + riseDrift, 0.0f);

        float sway = Mathf.Sin(t * 7.5f) * 0.08f * _scale;
        for (int i = 0; i < HornSamples; i++)
        {
            float u = (i / (float)(HornSamples - 1)) * grow;
            Vector3 pt = VfxKit.BezierCubic(p0, p1, p2, p3, u);
            float flickerX = (VfxKit.Flicker(t + i * 0.07f, 19.0f) - 0.5f) * 0.12f * _scale * u;
            _hornBuffer[i] = pt + new Vector3(flickerX, 0.0f, sway * u);
        }

        float baseW = 0.44f * _scale * (1.0f - 0.35f * dissolve);
        float tipW = 0.04f * _scale;
        VfxPrimitives.UpdateRibbon(ribbon, _hornBuffer, baseW, tipW);

        float hornFlicker = 0.85f + 0.30f * VfxKit.Flicker(t, 24.0f);
        VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", alpha);
        VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 4.0f * hornFlicker * (1.0f - 0.45f * dissolve));
    }

    private void UpdateInfernoAndFireWave(float t)
    {
        // Towering crimson-orange inferno pillar (0.75 -> 2.45s)
        if (_infernoOuter is not null && _infernoCore is not null)
        {
            if (t < EruptionStart || t >= 2.48f)
            {
                _infernoOuter.Visible = false;
                _infernoCore.Visible = false;
            }
            else
            {
                float buildU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - EruptionStart) / 0.38f));
                float impactSurge = 1.0f + 0.36f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.32f);
                float dissolve = VfxKit.SmoothStep(DissolveStart, 2.45f, t);
                float alpha = 1.0f - dissolve;
                float flicker = 0.88f + 0.24f * VfxKit.Flicker(t, 26.0f);

                float heightScale = Mathf.Lerp(0.18f, 1.0f, buildU) * (1.0f + 0.12f * dissolve);
                float widthScale = Mathf.Lerp(0.45f, 1.0f, buildU) * impactSurge * (1.0f - 0.72f * dissolve);
                float pillarH = 4.2f * _scale;

                _infernoOuter.Visible = alpha > 0.01f;
                _infernoOuter.Position = Context.TargetPos + Vector3.Up * (pillarH * heightScale * 0.5f + dissolve * 0.7f * _scale);
                _infernoOuter.Scale = new Vector3(widthScale, heightScale, widthScale);
                _infernoOuter.Rotation = new Vector3(0.0f, -t * 2.4f, 0.0f);
                VfxPrimitives.SetShaderParam(_infernoOuter, "alpha_scale", alpha * 0.90f);
                VfxPrimitives.SetShaderParam(_infernoOuter, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(_infernoOuter, "emission_strength", 2.2f * flicker * (1.0f - 0.45f * dissolve));

                _infernoCore.Visible = alpha > 0.01f;
                _infernoCore.Position = Context.TargetPos + Vector3.Up * (pillarH * 0.94f * heightScale * 0.5f + dissolve * 0.6f * _scale);
                _infernoCore.Scale = new Vector3(widthScale * 0.95f, heightScale, widthScale * 0.95f);
                _infernoCore.Rotation = new Vector3(0.0f, t * 3.1f, 0.0f);
                VfxPrimitives.SetShaderParam(_infernoCore, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_infernoCore, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(_infernoCore, "emission_strength", 5.6f * flicker * (1.0f - 0.45f * dissolve));
            }
        }

        // Expanding volcanic fire wave across GetImpactPoints()
        UpdateShockRing(_fireWavePrimary, t - ImpactTime, 0.68f, _waveMaxRadius, InfernoCorePalette.Core, 4.2f);
        UpdateShockRing(_fireWaveSecondary, t - (ImpactTime + 0.08f), 0.72f, _waveMaxRadius * 0.92f, HellfirePalette.Primary, 3.6f);

        for (int i = 0; i < _tileFlares.Count; i++)
        {
            TileFlare tf = _tileFlares[i];
            float age = t - tf.TriggerTime;
            if (age < 0.0f || age >= 0.75f)
            {
                tf.Ring.Visible = false;
                tf.Plume.Visible = false;
                if (age < 0.0f)
                {
                    tf.BurstSpawned = false;
                }
                continue;
            }

            if (!tf.BurstSpawned)
            {
                tf.BurstSpawned = true;
                SpawnTileFireBurst(tf.Position);
            }

            float u = VfxKit.Clamp01(age / 0.75f);
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(u);
            float ringScale = Mathf.Lerp(0.45f, 2.15f, VfxKit.EaseOutCubic(u));
            tf.Ring.Visible = ringAlpha > 0.01f;
            tf.Ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyShockRingAlpha(tf.Ring, HellfirePalette.Primary, ringAlpha * 0.9f, 3.4f);

            float plumeRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
            float plumeDiss = VfxKit.SmoothStep(0.28f, 0.72f, age);
            float plumeAlpha = (1.0f - plumeDiss) * 0.85f;
            tf.Plume.Visible = plumeAlpha > 0.01f;
            tf.Plume.Position = tf.Position + Vector3.Up * (1.1f * _scale * plumeRise);
            tf.Plume.Scale = new Vector3(1.0f - 0.55f * plumeDiss, plumeRise, 1.0f - 0.55f * plumeDiss);
            VfxPrimitives.SetShaderParam(tf.Plume, "alpha_scale", plumeAlpha);
            VfxPrimitives.SetShaderParam(tf.Plume, "dissolve", plumeDiss);
        }
    }

    private void UpdateMagmaChunks(float t)
    {
        float dissolve = VfxKit.SmoothStep(DissolveStart + 0.05f, 2.48f, t);

        for (int i = 0; i < MagmaChunkCount; i++)
        {
            MagmaChunk c = _chunks[i];
            if (t < c.LaunchTime || dissolve >= 0.99f)
            {
                c.Mesh.Visible = false;
                if (t < c.LaunchTime)
                {
                    c.Landed = false;
                }
                continue;
            }

            c.Mesh.Visible = true;
            if (t < c.LandTime)
            {
                c.Landed = false;
                float u = VfxKit.Clamp01((t - c.LaunchTime) / Mathf.Max(0.05f, c.LandTime - c.LaunchTime));
                c.Mesh.Position = VfxKit.ArcPoint(c.StartPos, c.LandPos, c.ArcHeight, u);
                float grow = Mathf.Lerp(0.35f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(u * 3.2f)));
                c.Mesh.Scale = Vector3.One * grow;
                c.Mesh.Rotation = c.SpinAxis * (u * c.SpinSpeed);
                VfxPrimitives.SetShaderParam(c.Mesh, "dissolve", 0.0f);
                VfxPrimitives.SetShaderParam(c.Mesh, "emission_strength", 2.8f);
            }
            else
            {
                if (!c.Landed)
                {
                    c.Landed = true;
                    SpawnTileFireBurst(c.LandPos);
                }

                c.Mesh.Position = c.LandPos;
                c.Mesh.Scale = Vector3.One * Mathf.Lerp(1.0f, 0.16f, dissolve);
                c.Mesh.Rotation = c.SpinAxis * c.SpinSpeed;
                VfxPrimitives.SetShaderParam(c.Mesh, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(c.Mesh, "emission_strength", Mathf.Lerp(2.4f, 0.2f, dissolve));
            }
        }
    }

    private void UpdateMagmaGroundAndParticles(float t)
    {
        if (_magmaGroundMark is not null)
        {
            if (t < EruptionStart)
            {
                _magmaGroundMark.Visible = false;
            }
            else
            {
                float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - EruptionStart) / 0.45f));
                float fade = 1.0f - VfxKit.SmoothStep(DissolveStart + 0.08f, Duration, t);
                float throb = 0.88f + 0.22f * VfxKit.Flicker(t, 16.0f);
                _magmaGroundMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_magmaGroundMark, "progress", spread);
                VfxPrimitives.SetShaderParam(_magmaGroundMark, "fade", fade);
                VfxPrimitives.SetShaderParam(_magmaGroundMark, "emission_strength", 2.8f * throb * fade);
            }
        }

        if (_cinderShower is not null)
        {
            _cinderShower.Emitting = t >= ImpactTime && t <= 2.05f;
        }

        if (_driftEmbers is not null)
        {
            _driftEmbers.Emitting = t >= 0.25f && t <= 2.45f;
        }

        if (_infernoLight is not null)
        {
            float flicker = 0.86f + 0.24f * VfxKit.Flicker(t, 20.0f);
            float charge = VfxKit.Span(t, 0.05f, 2.25f, 0.22f) * 3.2f;
            float blast = VfxKit.Bell(t - ImpactTime, 0.04f, 0.48f) * 7.5f;
            float fade = 1.0f - VfxKit.SmoothStep(DissolveStart, Duration, t);
            _infernoLight.LightEnergy = (charge + blast) * flicker * fade;
        }
    }

    private void SpawnTileFireBurst(Vector3 pos)
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.48f,
            speedMin: 1.6f * _scale,
            speedMax: 4.0f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: InfernoCorePalette.Core,
            endColor: HellfirePalette.Primary,
            gravity: new Vector3(0.0f, -4.2f, 0.0f),
            spread: 115.0f,
            starSprite: true,
            additive: true);
        sparks.Position = pos + Vector3.Up * (0.12f * _scale);
        AddChild(sparks);
    }

    private static void UpdateShockRing(MeshInstance3D? ring, float age, float duration, float maxRadius, Color tint, float baseEmission)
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
        ApplyShockRingAlpha(ring, tint, alpha, baseEmission);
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
