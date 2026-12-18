using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Morel's Deep Purple (Smoky Jail &amp; Phantom Smoke Vortex) VFX:
/// a thick billowing violet-silver smoke stream with dense smoke puffs jets rapidly from CasterPos
/// to TargetPos, erupting into a swirling Smoky Jail dome with 9 billowing orbiting violet-indigo
/// and lavender smoke spheres and a swirling smoke vortex cylinder engulfing GetImpactPoints(),
/// punctuated by eerie glowing lavender-white phantom core eyes and violet shock rings before
/// billowing outward and dissolving cleanly into wisps.
/// </summary>
[VfxSpell("deep_purple_smoke")]
public partial class DeepPurpleSmokeVfx : VfxBaseEffect
{
    private const int OrbitSmokeCount = 9;
    private const int StreamSamples = 18;
    private const int StreamPuffCount = 6;
    private const int MaxTileMarks = 16;

    private static readonly VfxPalette DeepPurplePalette = new(
        Core: new Color(0.94f, 0.88f, 1.00f, 1.0f),
        Primary: new Color(0.58f, 0.22f, 0.92f, 1.0f),
        Secondary: new Color(0.28f, 0.10f, 0.56f, 1.0f),
        DarkAccent: new Color(0.08f, 0.03f, 0.16f, 1.0f),
        LightColor: new Color(0.72f, 0.42f, 1.00f, 1.0f));

    private static readonly VfxPalette LavenderSilverPalette = new(
        Core: new Color(0.96f, 0.94f, 1.00f, 1.0f),
        Primary: new Color(0.78f, 0.64f, 0.98f, 1.0f),
        Secondary: new Color(0.56f, 0.50f, 0.78f, 1.0f),
        DarkAccent: new Color(0.14f, 0.10f, 0.24f, 1.0f),
        LightColor: new Color(0.86f, 0.76f, 1.00f, 1.0f));

    private static readonly VfxPalette PhantomEyePalette = new(
        Core: new Color(1.00f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.92f, 0.80f, 1.00f, 1.0f),
        Secondary: new Color(0.64f, 0.34f, 0.98f, 1.0f),
        DarkAccent: new Color(0.10f, 0.04f, 0.20f, 1.0f),
        LightColor: new Color(0.95f, 0.88f, 1.00f, 1.0f));

    private sealed class OrbitSmokeSlot
    {
        public required MeshInstance3D Sphere { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public float BaseAngle { get; init; }
        public float RadiusMult { get; init; }
        public float HeightOffset { get; init; }
        public float OrbitSpeed { get; init; }
        public float BobPhase { get; init; }
    }

    private static readonly Color SmokeBodyColor = new(0.10f, 0.02f, 0.19f, 1.0f);
    private static readonly Color SmokeRimColor = new(0.45f, 0.14f, 0.85f, 1.0f);

    private readonly List<OrbitSmokeSlot> _orbitSpheres = new();
    private readonly List<MeshInstance3D> _tileVoidMarks = new();
    private readonly MeshInstance3D[] _streamPuffs = new MeshInstance3D[StreamPuffCount];
    private readonly StandardMaterial3D[] _streamPuffMats = new StandardMaterial3D[StreamPuffCount];
    private readonly Vector3[] _streamMainPoints = new Vector3[StreamSamples];
    private readonly Vector3[] _streamBraidPoints = new Vector3[StreamSamples];

    private MeshInstance3D? _streamMainRibbon;
    private MeshInstance3D? _streamBraidRibbon;
    private CpuParticles3D? _streamSmokeParticles;

    private MeshInstance3D? _smokyJailDome;
    private MeshInstance3D? _phantomEyeLeft;
    private MeshInstance3D? _phantomEyeRight;
    private MeshInstance3D? _phantomCoreGlow;
    private StandardMaterial3D? _phantomCoreGlowMat;
    private MeshInstance3D? _groundShockRing;
    private MeshInstance3D? _midShockRing;

    private CpuParticles3D? _jailSwirlSmoke;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _jailLight;

    private Vector3 _streamStart;
    private Vector3 _streamP1;
    private Vector3 _streamP2;
    private Vector3 _jailCenter;
    private Vector3 _forwardDir;
    private Vector3 _sideDir;
    private float _domeRadius;
    private float _scale;
    private bool _domeFormBurstSpawned;
    private bool _dissolveBillowSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.4f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _domeFormBurstSpawned = false;
        _dissolveBillowSpawned = false;

        ComputeAffectedAreaBounds();

        Vector3 flat = _jailCenter - Context.CasterPos;
        flat.Y = 0.0f;
        _forwardDir = flat.LengthSquared() > 1e-4f ? flat.Normalized() : Vector3.Forward;
        _sideDir = VfxKit.HorizontalPerpendicular(_forwardDir);

        _streamStart = Context.CasterPos + Vector3.Up * (0.95f * _scale);
        Vector3 streamEnd = new(_jailCenter.X, Context.TargetPos.Y + 0.90f * _scale, _jailCenter.Z);
        bool sameSpot = _streamStart.DistanceSquaredTo(streamEnd) < 0.25f;
        if (sameSpot)
        {
            _streamP1 = _streamStart + (_sideDir * 1.45f + Vector3.Up * 1.15f) * _scale;
            _streamP2 = streamEnd + (-_sideDir * 1.25f + Vector3.Up * 0.95f) * _scale;
        }
        else
        {
            _streamP1 = _streamStart.Lerp(streamEnd, 0.34f) + _sideDir * (0.65f * _scale) + Vector3.Up * (0.75f * _scale);
            _streamP2 = _streamStart.Lerp(streamEnd, 0.72f) - _sideDir * (0.48f * _scale) + Vector3.Up * (0.45f * _scale);
        }

        SetupPhase1SmokeStream();
        SetupPhase2SmokyJailAndEyes();
        SetupTileMarksAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.34f, 0.30f, -1.8f);

        // Dense violet smoke eruption + lavender-white phantom sparks
        CpuParticles3D smokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.78f,
            speedMin: 1.4f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.62f * _scale,
            startColor: new Color(0.66f, 0.36f, 0.96f, 0.85f),
            endColor: new Color(0.24f, 0.10f, 0.44f, 0.0f),
            gravity: new Vector3(0.0f, 0.85f * _scale, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(smokeBurst);
        smokeBurst.Position = _jailCenter;
        AddChild(smokeBurst);

        CpuParticles3D phantomSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.62f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: PhantomEyePalette.Core,
            endColor: DeepPurplePalette.Primary,
            gravity: new Vector3(0.0f, 0.4f * _scale, 0.0f),
            spread: 160.0f,
            starSprite: true,
            additive: true);
        phantomSparks.Position = _jailCenter;
        AddChild(phantomSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_domeFormBurstSpawned && t >= 0.52f)
        {
            _domeFormBurstSpawned = true;
            SpawnSmokeWispBurst(_jailCenter, 18);
        }

        if (dt > 0.0f && !_dissolveBillowSpawned && t >= 1.75f)
        {
            _dissolveBillowSpawned = true;
            SpawnSmokeWispBurst(_jailCenter, 24, outwardSpeed: 4.4f);
        }

        UpdatePhase1SmokeStream(t);
        UpdatePhase2SmokyJail(t);
        UpdatePhantomEyesAndRings(t);
        UpdateTileMarksAndLights(t);
    }

    private void ComputeAffectedAreaBounds()
    {
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < impactPoints.Count; i++)
        {
            sum += impactPoints[i];
        }

        Vector3 avg = sum / impactPoints.Count;
        float maxDist = 0.0f;
        for (int i = 0; i < impactPoints.Count; i++)
        {
            float d = avg.DistanceTo(impactPoints[i]);
            if (d > maxDist)
            {
                maxDist = d;
            }
        }

        _domeRadius = Mathf.Max(1.68f * _scale, maxDist + 1.15f * _scale);
        _jailCenter = new Vector3(avg.X, avg.Y + 0.95f * _scale, avg.Z);
    }

    private void SetupPhase1SmokeStream()
    {
        _streamMainRibbon = VfxPrimitives.CreateDynamicRibbon(DeepPurplePalette, emission: 2.8f, jitterAmp: 0.09f);
        VfxPrimitives.SetShaderParam(_streamMainRibbon, "core_width", 0.36f);
        VfxPrimitives.SetShaderParam(_streamMainRibbon, "scroll_speed", 6.5f);
        AddChild(_streamMainRibbon);

        _streamBraidRibbon = VfxPrimitives.CreateDynamicRibbon(LavenderSilverPalette, emission: 2.5f, jitterAmp: 0.12f);
        VfxPrimitives.SetShaderParam(_streamBraidRibbon, "core_width", 0.28f);
        VfxPrimitives.SetShaderParam(_streamBraidRibbon, "scroll_speed", 5.5f);
        AddChild(_streamBraidRibbon);

        for (int i = 0; i < StreamPuffCount; i++)
        {
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(SmokeBodyColor, SmokeRimColor, 0.84f);
            float puffR = (0.24f + 0.06f * (i % 3)) * _scale;
            MeshInstance3D puff = CreateSmokeSphere(puffR, puffMat);
            puff.Visible = false;
            AddChild(puff);
            _streamPuffs[i] = puff;
            _streamPuffMats[i] = puffMat;
        }

        _streamSmokeParticles = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.55f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(0.76f, 0.58f, 0.98f, 0.78f),
            endColor: new Color(0.26f, 0.12f, 0.46f, 0.0f),
            gravity: new Vector3(0.0f, 1.1f * _scale, 0.0f),
            direction: _forwardDir,
            spread: 55.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_streamSmokeParticles);
        _streamSmokeParticles.Position = _streamStart;
        _streamSmokeParticles.Emitting = true;
        AddChild(_streamSmokeParticles);
    }

    private void SetupPhase2SmokyJailAndEyes()
    {
        // Main Smoky Jail miasma core hemisphere (vertex-displaced billowing energy shell)
        _smokyJailDome = VfxPrimitives.CreateEnergySphere(
            radius: _domeRadius,
            palette: DeepPurplePalette,
            emission: 1.3f,
            displaceAmp: 0.24f * _scale);
        if (_smokyJailDome.Mesh is SphereMesh domeSphere)
        {
            domeSphere.IsHemisphere = true;
        }
        _smokyJailDome.Position = new Vector3(_jailCenter.X, Context.TargetPos.Y + 0.05f, _jailCenter.Z);
        VfxPrimitives.SetShaderParam(_smokyJailDome, "dissolve", 0.24f);
        VfxPrimitives.SetShaderParam(_smokyJailDome, "alpha_scale", 0.38f);
        VfxPrimitives.SetShaderParam(_smokyJailDome, "fresnel_power", 1.8f);
        VfxPrimitives.SetShaderParam(_smokyJailDome, "hollow_center", 0.45f);
        _smokyJailDome.Visible = false;
        AddChild(_smokyJailDome);

        // 9 billowing orbiting dark-indigo & rich violet smoke spheres
        _orbitSpheres.Clear();
        for (int i = 0; i < OrbitSmokeCount; i++)
        {
            float sphereR = (0.38f + 0.15f * VfxKit.Hash(i, 13, 29)) * _scale;
            StandardMaterial3D sphereMat = VfxPrimitives.CreateSmokePuffMaterial(SmokeBodyColor, SmokeRimColor, 0.84f);
            MeshInstance3D sphere = CreateSmokeSphere(sphereR, sphereMat);
            sphere.Visible = false;
            AddChild(sphere);

            _orbitSpheres.Add(new OrbitSmokeSlot
            {
                Sphere = sphere,
                Material = sphereMat,
                BaseAngle = (i / (float)OrbitSmokeCount) * Mathf.Tau,
                RadiusMult = 0.72f + 0.30f * VfxKit.Hash(i, 37, 11),
                HeightOffset = (-0.25f + 1.15f * VfxKit.Hash(i, 53, 7)) * _scale,
                OrbitSpeed = (i % 2 == 0 ? 1.0f : -0.82f) * (2.4f + 0.9f * VfxKit.Hash(i, 71, 3)),
                BobPhase = VfxKit.Hash(i, 89, 17) * Mathf.Tau
            });
        }

        // Dense dark-violet inner smoke billow backing the eerie lavender-white phantom eyes
        _phantomCoreGlowMat = VfxPrimitives.CreateSmokePuffMaterial(SmokeBodyColor, SmokeRimColor, 0.84f);
        _phantomCoreGlow = CreateSmokeSphere(0.46f * _scale, _phantomCoreGlowMat);
        _phantomCoreGlow.Position = _jailCenter + Vector3.Up * (0.28f * _scale);
        _phantomCoreGlow.Visible = false;
        AddChild(_phantomCoreGlow);

        _phantomEyeLeft = VfxPrimitives.CreateEnergySphere(0.065f * _scale, PhantomEyePalette, emission: 2.1f, displaceAmp: 0.01f);
        _phantomEyeRight = VfxPrimitives.CreateEnergySphere(0.065f * _scale, PhantomEyePalette, emission: 2.1f, displaceAmp: 0.01f);
        Color eyeTint = new(0.78f, 0.42f, 1.00f, 1.0f);
        VfxPrimitives.SetShaderParam(_phantomEyeLeft, "core_color", eyeTint);
        VfxPrimitives.SetShaderParam(_phantomEyeLeft, "primary_color", eyeTint);
        VfxPrimitives.SetShaderParam(_phantomEyeRight, "core_color", eyeTint);
        VfxPrimitives.SetShaderParam(_phantomEyeRight, "primary_color", eyeTint);
        if (_phantomEyeLeft.MaterialOverride is Material eyeMatL) eyeMatL.RenderPriority = 2;
        if (_phantomEyeRight.MaterialOverride is Material eyeMatR) eyeMatR.RenderPriority = 2;
        _phantomEyeLeft.Visible = false;
        _phantomEyeRight.Visible = false;
        AddChild(_phantomEyeLeft);
        AddChild(_phantomEyeRight);

        // Violet shock rings
        _groundShockRing = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.92f * _scale, DeepPurplePalette, emission: 3.5f);
        _groundShockRing.Position = new Vector3(_jailCenter.X, Context.TargetPos.Y + 0.08f, _jailCenter.Z);
        _groundShockRing.Visible = false;
        AddChild(_groundShockRing);

        _midShockRing = VfxPrimitives.CreateShockRing(0.38f * _scale, 0.78f * _scale, PhantomEyePalette, emission: 3.6f);
        _midShockRing.Position = _jailCenter;
        _midShockRing.Visible = false;
        AddChild(_midShockRing);

        _jailSwirlSmoke = VfxPrimitives.CreateContinuousParticles(
            count: 56,
            lifetime: 0.85f,
            speedMin: 0.55f * _scale,
            speedMax: 1.75f * _scale,
            scaleMin: 0.65f * _scale,
            scaleMax: 1.35f * _scale,
            startColor: new Color(0.26f, 0.07f, 0.40f, 0.84f),
            endColor: new Color(0.14f, 0.04f, 0.26f, 0.0f),
            gravity: new Vector3(0.0f, 0.95f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_jailSwirlSmoke);
        _jailSwirlSmoke.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _jailSwirlSmoke.EmissionRingRadius = _domeRadius * 0.95f;
        _jailSwirlSmoke.EmissionRingInnerRadius = _domeRadius * 0.35f;
        _jailSwirlSmoke.EmissionRingHeight = 0.85f * _scale;
        _jailSwirlSmoke.Position = new Vector3(_jailCenter.X, Context.TargetPos.Y + 0.65f * _scale, _jailCenter.Z);
        _jailSwirlSmoke.Emitting = false;
        AddChild(_jailSwirlSmoke);
    }

    private void SetupTileMarksAndLights()
    {
        _tileVoidMarks.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int markCount = Mathf.Min(impactPoints.Count, MaxTileMarks);
        for (int i = 0; i < markCount; i++)
        {
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(0.95f * _scale, DeepPurplePalette, patternType: 5, emission: 2.0f);
            mark.Position = impactPoints[i] + new Vector3(0.0f, 0.045f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _tileVoidMarks.Add(mark);
        }

        _casterLight = VfxPrimitives.CreateDynamicLight(LavenderSilverPalette.LightColor, energy: 0.0f, range: 5.5f * _scale);
        _casterLight.Position = _streamStart;
        AddChild(_casterLight);

        _jailLight = VfxPrimitives.CreateDynamicLight(DeepPurplePalette.LightColor, energy: 0.0f, range: 10.5f * _scale);
        _jailLight.Position = _jailCenter;
        AddChild(_jailLight);
    }

    private void UpdatePhase1SmokeStream(float t)
    {
        const float streamEnd = 0.72f;
        if (t > streamEnd)
        {
            if (_streamMainRibbon is not null) _streamMainRibbon.Visible = false;
            if (_streamBraidRibbon is not null) _streamBraidRibbon.Visible = false;
            if (_streamSmokeParticles is not null) _streamSmokeParticles.Emitting = false;
            for (int i = 0; i < StreamPuffCount; i++)
            {
                _streamPuffs[i].Visible = false;
            }
            return;
        }

        float jetU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.52f));
        float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.28f) / 0.44f));
        float streamFade = 1.0f - VfxKit.SmoothStep(0.50f, streamEnd, t);

        Vector3 streamTarget = new(_jailCenter.X, Context.TargetPos.Y + 0.90f * _scale, _jailCenter.Z);
        if (_streamSmokeParticles is not null)
        {
            _streamSmokeParticles.Emitting = t < 0.48f;
            _streamSmokeParticles.Position = VfxKit.BezierCubic(_streamStart, _streamP1, _streamP2, streamTarget, jetU);
        }

        bool showRibbon = jetU - tailU > 0.02f && streamFade > 0.01f;
        if (_streamMainRibbon is not null && _streamBraidRibbon is not null)
        {
            _streamMainRibbon.Visible = showRibbon;
            _streamBraidRibbon.Visible = showRibbon;

            if (showRibbon)
            {
                for (int s = 0; s < StreamSamples; s++)
                {
                    float frac = s / (float)(StreamSamples - 1);
                    float u = Mathf.Lerp(tailU, jetU, frac);
                    Vector3 basePt = VfxKit.BezierCubic(_streamStart, _streamP1, _streamP2, streamTarget, u);
                    float env = Mathf.Sin(frac * Mathf.Pi);
                    float swirlAngle = t * 14.0f - frac * 7.5f;
                    Vector3 swirl = (_sideDir * Mathf.Cos(swirlAngle) + Vector3.Up * Mathf.Sin(swirlAngle)) * (0.20f * _scale * env);

                    _streamMainPoints[s] = basePt + swirl * 0.55f;
                    _streamBraidPoints[s] = basePt - swirl * 0.95f;
                }

                float wMain = (0.26f + 0.24f * Mathf.Sin(t * 9.0f)) * _scale * streamFade;
                float wBraid = 0.22f * _scale * streamFade;
                VfxPrimitives.UpdateRibbon(_streamMainRibbon, _streamMainPoints, wMain * 0.6f, wMain * 1.25f);
                VfxPrimitives.UpdateRibbon(_streamBraidRibbon, _streamBraidPoints, wBraid * 0.5f, wBraid);
                VfxPrimitives.SetShaderParam(_streamMainRibbon, "alpha_scale", streamFade);
                VfxPrimitives.SetShaderParam(_streamBraidRibbon, "alpha_scale", streamFade * 0.85f);
            }
        }

        for (int i = 0; i < StreamPuffCount; i++)
        {
            MeshInstance3D puff = _streamPuffs[i];
            float puffU = VfxKit.Clamp01((t - i * 0.055f) / 0.42f);
            if (puffU <= 0.01f || streamFade <= 0.01f)
            {
                puff.Visible = false;
                continue;
            }

            puff.Visible = true;
            float swirl = puffU * 8.0f + i * 1.3f;
            Vector3 offset = (_sideDir * Mathf.Cos(swirl) + Vector3.Up * Mathf.Sin(swirl)) * (0.22f * _scale);
            puff.Position = VfxKit.BezierCubic(_streamStart, _streamP1, _streamP2, streamTarget, puffU) + offset;
            puff.Scale = Vector3.One * (0.75f + 0.65f * puffU) * streamFade;
            ApplySmokePuffAlpha(_streamPuffMats[i], streamFade * 0.84f);
        }
    }

    private void UpdatePhase2SmokyJail(float t)
    {
        const float domeStart = 0.52f;
        const float billowStart = 1.75f;
        if (t < domeStart)
        {
            if (_smokyJailDome is not null) _smokyJailDome.Visible = false;
            if (_jailSwirlSmoke is not null) _jailSwirlSmoke.Emitting = false;
            for (int i = 0; i < _orbitSpheres.Count; i++)
            {
                _orbitSpheres[i].Sphere.Visible = false;
            }
            return;
        }

        float formU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - domeStart) / 0.36f));
        float billowU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - billowStart) / (Duration - billowStart)));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.82f, Duration, t);
        float domeAlpha = VfxKit.SmoothStep(domeStart, domeStart + 0.14f, t) * fadeOut;

        if (_jailSwirlSmoke is not null)
        {
            _jailSwirlSmoke.Emitting = t >= domeStart && t < 1.95f;
        }

        if (_smokyJailDome is not null)
        {
            float breathe = 1.0f + 0.04f * Mathf.Sin(t * 7.0f);
            float billowExpand = 1.0f + 0.42f * billowU;
            _smokyJailDome.Visible = domeAlpha > 0.01f;
            _smokyJailDome.Scale = Vector3.One * (formU * breathe * billowExpand);
            _smokyJailDome.Rotation = new Vector3(0.0f, t * 0.85f, 0.0f);
            VfxPrimitives.SetShaderParam(_smokyJailDome, "alpha_scale", 0.38f * domeAlpha);
            VfxPrimitives.SetShaderParam(_smokyJailDome, "dissolve", Mathf.Lerp(0.24f, 0.92f, billowU));
            VfxPrimitives.SetShaderParam(_smokyJailDome, "emission_strength", 1.3f * domeAlpha);
        }

        for (int i = 0; i < _orbitSpheres.Count; i++)
        {
            OrbitSmokeSlot slot = _orbitSpheres[i];
            if (domeAlpha <= 0.01f)
            {
                slot.Sphere.Visible = false;
                continue;
            }

            float angle = slot.BaseAngle + t * slot.OrbitSpeed;
            float orbitR = _domeRadius * slot.RadiusMult * formU * (1.0f + 0.75f * billowU);
            float yLift = slot.HeightOffset + Mathf.Sin(t * 4.5f + slot.BobPhase) * (0.24f * _scale) + billowU * (1.15f * _scale);

            slot.Sphere.Visible = true;
            slot.Sphere.Position = new Vector3(
                _jailCenter.X + Mathf.Cos(angle) * orbitR,
                Context.TargetPos.Y + 0.85f * _scale + yLift,
                _jailCenter.Z + Mathf.Sin(angle) * orbitR);

            float puffScale = formU * (0.90f + 0.22f * Mathf.Sin(t * 6.5f + i)) * (1.0f + 0.55f * billowU);
            slot.Sphere.Scale = Vector3.One * puffScale;
            ApplySmokePuffAlpha(slot.Material, domeAlpha * 0.84f);
        }
    }

    private void UpdatePhantomEyesAndRings(float t)
    {
        // Eerie glowing lavender-white phantom core eyes emerge on front hemisphere against dark purple smoke (0.72..1.80)
        const float eyeStart = 0.72f;
        const float eyeEnd = 1.80f;
        float eyeAlpha = VfxKit.Span(t, eyeStart, eyeEnd, soft: 0.16f);
        float impactFlare = 1.0f + 0.45f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.25f);

        if (_phantomCoreGlow is not null && _phantomCoreGlowMat is not null)
        {
            _phantomCoreGlow.Visible = eyeAlpha > 0.01f;
            _phantomCoreGlow.Scale = Vector3.One * (0.85f + 0.20f * Mathf.Sin(t * 9.0f)) * impactFlare * eyeAlpha;
            ApplySmokePuffAlpha(_phantomCoreGlowMat, eyeAlpha * 0.84f);
        }

        if (_phantomEyeLeft is not null && _phantomEyeRight is not null)
        {
            if (eyeAlpha <= 0.01f)
            {
                _phantomEyeLeft.Visible = false;
                _phantomEyeRight.Visible = false;
            }
            else
            {
                Vector3 eyeAnchor = _jailCenter + Vector3.Up * (0.28f * _scale);
                Vector3 eyeSeparation = _sideDir * (0.34f * _scale);
                Vector3 eyeForward = -_forwardDir * (_domeRadius * 0.52f);
                float yaw = Mathf.Atan2(-_forwardDir.X, -_forwardDir.Z);

                _phantomEyeLeft.Visible = true;
                _phantomEyeRight.Visible = true;
                _phantomEyeLeft.Position = eyeAnchor - eyeSeparation + eyeForward;
                _phantomEyeRight.Position = eyeAnchor + eyeSeparation + eyeForward;

                // Crisp slanted phantom eye silhouettes
                Vector3 eyeScale = new Vector3(1.35f, 0.22f, 0.30f) * (eyeAlpha * impactFlare);
                _phantomEyeLeft.Rotation = new Vector3(0.0f, yaw, Mathf.DegToRad(-16.0f));
                _phantomEyeRight.Rotation = new Vector3(0.0f, yaw, Mathf.DegToRad(16.0f));
                _phantomEyeLeft.Scale = eyeScale;
                _phantomEyeRight.Scale = eyeScale;
                VfxPrimitives.SetShaderParam(_phantomEyeLeft, "alpha_scale", eyeAlpha);
                VfxPrimitives.SetShaderParam(_phantomEyeRight, "alpha_scale", eyeAlpha);
                VfxPrimitives.SetShaderParam(_phantomEyeLeft, "emission_strength", 2.1f * eyeAlpha);
                VfxPrimitives.SetShaderParam(_phantomEyeRight, "emission_strength", 2.1f * eyeAlpha);
            }
        }

        UpdateExpandingShockRing(_groundShockRing, t, ImpactTime, 0.62f, 0.55f, 3.25f, DeepPurplePalette.Primary, 3.5f);
        UpdateExpandingShockRing(_midShockRing, t, ImpactTime + 0.05f, 0.56f, 0.45f, 2.85f, PhantomEyePalette.Core, 3.6f);
    }

    private void UpdateTileMarksAndLights(float t)
    {
        float markFade = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);
        float markProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.55f) / 0.40f));

        for (int i = 0; i < _tileVoidMarks.Count; i++)
        {
            MeshInstance3D mark = _tileVoidMarks[i];
            mark.Visible = t >= 0.55f && markFade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", markProg);
            VfxPrimitives.SetShaderParam(mark, "fade", markFade * 0.82f);
        }

        if (_casterLight is not null)
        {
            _casterLight.LightEnergy = 2.2f * VfxKit.Span(t, 0.0f, 0.65f, soft: 0.14f);
        }

        if (_jailLight is not null)
        {
            float jailGlow = VfxKit.Span(t, 0.52f, 2.05f, soft: 0.22f) * 2.5f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 3.4f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);
            _jailLight.LightEnergy = (jailGlow + impactSpike) * fadeOut;
        }
    }

    private void SpawnSmokeWispBurst(Vector3 pos, int count, float outwardSpeed = 2.8f)
    {
        CpuParticles3D wisps = VfxPrimitives.CreateParticleBurst(
            count: count,
            lifetime: 0.72f,
            speedMin: 1.2f * _scale,
            speedMax: outwardSpeed * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.58f * _scale,
            startColor: new Color(0.74f, 0.52f, 0.98f, 0.76f),
            endColor: new Color(0.24f, 0.10f, 0.44f, 0.0f),
            gravity: new Vector3(0.0f, 1.05f * _scale, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(wisps);
        wisps.Position = pos;
        AddChild(wisps);
    }

    private static void UpdateExpandingShockRing(
        MeshInstance3D? ring,
        float t,
        float startTime,
        float duration,
        float minScale,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (t < startTime)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - startTime) / duration);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float s = Mathf.Lerp(minScale, maxScale, VfxKit.EaseOutCubic(u));
        ring.Visible = u < 0.99f && alpha > 0.01f;
        ring.Scale = new Vector3(s, 1.0f, s);
        ApplyShockRingAlpha(ring, tint, alpha, baseEmission);
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float c = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, c);
            std.EmissionEnergyMultiplier = baseEmission * c;
        }
    }

    private static MeshInstance3D CreateSmokeSphere(float radius, Material mat, int radialSegments = 24, int rings = 14)
    {
        float r = Mathf.Max(0.05f, radius);
        return new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = r,
                Height = r * 2.0f,
                RadialSegments = radialSegments,
                Rings = rings
            },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    private static void ApplySmokePuffAlpha(StandardMaterial3D mat, float alpha)
    {
        float c = VfxKit.Clamp01(alpha);
        mat.AlbedoColor = new Color(SmokeBodyColor.R, SmokeBodyColor.G, SmokeBodyColor.B, c);
        mat.EmissionEnergyMultiplier = 0.55f * (c / 0.84f);
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
