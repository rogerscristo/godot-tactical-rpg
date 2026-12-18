using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Punchy stylized Chemist Blast Flask / Grenade VFX: chunky dark-iron alchemical bomb with
/// sizzling fuse core arcing high, flashing hot orange-white before detonation, then unleashing a
/// blinding flash, billowing AoE fireballs, golden shock ring, scorch decal, and spark/smoke shower.
/// </summary>
[VfxSpell("alchemical_bomb")]
public partial class AlchemicalBombVfx : VfxBaseEffect
{
    private const int ExplosionPuffCount = 8;
    private const int ShrapnelCount = 8;
    private const int ShrapnelTrailSamples = 6;
    private const int TrailSampleCount = 12;

    private sealed class ExplosionPuffSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D? SmokeMaterial { get; init; }
        public required bool IsFireCore { get; init; }
        public required Vector3 BasePos { get; init; }
        public required Vector3 OutwardDir { get; init; }
        public required float BaseScale { get; init; }
        public required float Delay { get; init; }
        public required float RiseHeight { get; init; }
        public required float BaseEmission { get; init; }
    }

    private sealed class ShrapnelSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required MeshInstance3D Trail { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required float ArcHeight { get; init; }
        public required float FlightDuration { get; init; }
        public required Vector3 SpinRates { get; init; }
    }

    private static readonly VfxPalette BlastFlashPalette = new(
        Core: new Color(1.00f, 1.00f, 0.92f, 1.0f),
        Primary: new Color(1.00f, 0.86f, 0.34f, 1.0f),
        Secondary: new Color(1.00f, 0.46f, 0.08f, 1.0f),
        DarkAccent: new Color(0.24f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.84f, 0.42f, 1.0f));

    private static readonly VfxPalette BlastFirePalette = new(
        Core: new Color(1.00f, 0.95f, 0.72f, 1.0f),
        Primary: new Color(1.00f, 0.44f, 0.06f, 1.0f),
        Secondary: new Color(0.86f, 0.12f, 0.03f, 1.0f),
        DarkAccent: new Color(0.14f, 0.06f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.58f, 0.16f, 1.0f));

    private readonly List<ExplosionPuffSpec> _explosionPuffs = new();
    private readonly List<ShrapnelSpec> _shrapnel = new();
    private readonly Vector3[] _trailPoints = new Vector3[TrailSampleCount];
    private readonly Vector3[] _shrapnelTrailBuffer = new Vector3[ShrapnelTrailSamples];

    private float _scale;
    private float _arcHeight;
    private Vector3 _flightStart;
    private Vector3 _flightEnd;

    private Node3D? _bombRoot;
    private MeshInstance3D? _ironBody;
    private StandardMaterial3D? _ironMaterial;
    private MeshInstance3D? _fuseCore;
    private CpuParticles3D? _fuseSparks;
    private MeshInstance3D? _flightRibbon;

    private MeshInstance3D? _coreFlash;
    private MeshInstance3D? _goldenShockRing;
    private MeshInstance3D? _innerBlastRing;
    private MeshInstance3D? _scorchMark;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _flightEnd = Context.TargetPos + new Vector3(0.0f, 0.22f * _scale, 0.0f);

        float horizDistSq = new Vector2(
            Context.TargetPos.X - Context.CasterPos.X,
            Context.TargetPos.Z - Context.CasterPos.Z).LengthSquared();
        _flightStart = horizDistSq < 0.06f
            ? Context.TargetPos + new Vector3(-0.72f * _scale, 1.05f * _scale, -0.45f * _scale)
            : Context.CasterPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        _arcHeight = 2.8f * _scale;

        SetupIronBomb();
        SetupDetonationElements();
        SetupExplosionPuffs();
        SetupShrapnel();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.32f, -2.4f);

        CpuParticles3D brightSparks = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.68f,
            speedMin: 3.2f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: BlastFlashPalette.Core,
            endColor: BlastFirePalette.Primary,
            gravity: new Vector3(0.0f, -7.8f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        brightSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.42f * _scale, 0.0f);
        AddChild(brightSparks);

        CpuParticles3D blastSmoke = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.95f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(0.92f, 0.42f, 0.14f, 0.72f),
            endColor: new Color(0.14f, 0.11f, 0.10f, 0.0f),
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(blastSmoke);
        blastSmoke.Position = Context.TargetPos + new Vector3(0.0f, 0.28f * _scale, 0.0f);
        AddChild(blastSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateBombFlight(t);
        UpdateDetonationCoreAndRings(t);
        UpdateExplosionPuffs(t);
        UpdateShrapnel(t);
        UpdateLight(t);
    }

    private void SetupIronBomb()
    {
        _bombRoot = new Node3D
        {
            Position = _flightStart
        };
        AddChild(_bombRoot);

        _ironMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.14f, 0.18f, 1.0f),
            Metallic = 0.86f,
            Roughness = 0.32f,
            EmissionEnabled = true,
            Emission = BlastFirePalette.Primary,
            EmissionEnergyMultiplier = 0.25f
        };

        _ironBody = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateRockMesh(0.24f * _scale, seed: 11),
            MaterialOverride = _ironMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _bombRoot.AddChild(_ironBody);

        _fuseCore = VfxPrimitives.CreateEnergySphere(
            0.11f * _scale,
            BlastFlashPalette,
            emission: 3.6f,
            displaceAmp: 0.025f);
        _fuseCore.Position = new Vector3(0.0f, 0.24f * _scale, 0.0f);
        _bombRoot.AddChild(_fuseCore);

        _fuseSparks = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.32f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.13f * _scale,
            startColor: BlastFlashPalette.Core,
            endColor: BlastFirePalette.Primary,
            gravity: new Vector3(0.0f, -3.5f, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        _fuseSparks.Position = new Vector3(0.0f, 0.24f * _scale, 0.0f);
        _bombRoot.AddChild(_fuseSparks);

        _flightRibbon = VfxPrimitives.CreateDynamicRibbon(BlastFirePalette, emission: 2.6f, jitterAmp: 0.06f);
        AddChild(_flightRibbon);
    }

    private void SetupDetonationElements()
    {
        _coreFlash = VfxPrimitives.CreateEnergySphere(
            0.78f * _scale,
            BlastFlashPalette,
            emission: 2.6f,
            displaceAmp: 0.04f);
        _coreFlash.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        _coreFlash.Visible = false;
        AddChild(_coreFlash);

        _goldenShockRing = VfxPrimitives.CreateShockRing(
            0.34f * _scale,
            0.78f * _scale,
            BlastFlashPalette,
            emission: 3.8f);
        _goldenShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _goldenShockRing.Visible = false;
        AddChild(_goldenShockRing);

        _innerBlastRing = VfxPrimitives.CreateShockRing(
            0.22f * _scale,
            0.48f * _scale,
            BlastFirePalette,
            emission: 3.3f);
        _innerBlastRing.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _innerBlastRing.Visible = false;
        AddChild(_innerBlastRing);

        _scorchMark = VfxPrimitives.CreateGroundMark(
            2.35f * _scale,
            BlastFirePalette,
            patternType: 0,
            emission: 2.2f);
        _scorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchMark.Visible = false;
        AddChild(_scorchMark);

        _detonationLight = VfxPrimitives.CreateDynamicLight(
            BlastFlashPalette.LightColor,
            energy: 2.0f,
            range: 8.2f * _scale);
        _detonationLight.Position = _flightStart;
        AddChild(_detonationLight);
    }

    private void SetupExplosionPuffs()
    {
        _explosionPuffs.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < ExplosionPuffCount; i++)
        {
            bool isFireCore = i < 2;
            Vector3 anchor = isFireCore ? Context.TargetPos : impactPoints[i % impactPoints.Count];
            float angle = (i / (float)ExplosionPuffCount) * Mathf.Tau + VfxKit.Hash(i, 19, 7) * 0.45f;
            Vector3 radialDir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            float offsetDist = isFireCore ? (i * 0.22f * _scale) : (0.52f + 0.62f * VfxKit.Hash(i, 31, 5)) * _scale;
            Vector3 basePos = anchor + radialDir * offsetDist + new Vector3(
                0.0f,
                (isFireCore ? 0.34f + i * 0.26f : 0.30f + 0.34f * VfxKit.Hash(i, 43, 11)) * _scale,
                0.0f);

            float radius = (isFireCore ? (i == 0 ? 0.72f : 0.56f) : Mathf.Lerp(0.48f, 0.70f, VfxKit.Hash(i, 61, 13))) * _scale;

            if (isFireCore)
            {
                MeshInstance3D fireCore = VfxPrimitives.CreateEnergySphere(
                    radius,
                    BlastFirePalette,
                    emission: 1.8f,
                    displaceAmp: 0.12f * _scale);
                VfxPrimitives.SetShaderParam(fireCore, "noise_scale", 3.6f + 1.2f * i);
                VfxPrimitives.SetShaderParam(fireCore, "scroll_speed", new Vector2((i == 0 ? 0.5f : -0.6f), -1.6f));
                VfxPrimitives.SetShaderParam(fireCore, "time_offset", i * 0.91f);
                VfxPrimitives.SetShaderParam(fireCore, "alpha_scale", 0.0f);
                fireCore.Position = basePos;
                fireCore.Visible = false;
                AddChild(fireCore);

                _explosionPuffs.Add(new ExplosionPuffSpec
                {
                    Mesh = fireCore,
                    SmokeMaterial = null,
                    IsFireCore = true,
                    BasePos = basePos,
                    OutwardDir = radialDir,
                    BaseScale = i == 0 ? 1.12f : 0.96f,
                    Delay = 0.0f,
                    RiseHeight = (0.65f + 0.25f * i) * _scale,
                    BaseEmission = 1.8f
                });
            }
            else
            {
                StandardMaterial3D smokeMat = VfxPrimitives.CreateSmokePuffMaterial(
                    new Color(0.14f, 0.10f, 0.09f),
                    new Color(1.0f, 0.42f, 0.08f),
                    0.86f);
                MeshInstance3D puff = new()
                {
                    Mesh = VfxPrimitives.CreateRockMesh(radius, seed: 101 + i * 19),
                    MaterialOverride = smokeMat,
                    Position = basePos,
                    Visible = false,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(puff);

                _explosionPuffs.Add(new ExplosionPuffSpec
                {
                    Mesh = puff,
                    SmokeMaterial = smokeMat,
                    IsFireCore = false,
                    BasePos = basePos,
                    OutwardDir = radialDir,
                    BaseScale = 0.94f + 0.30f * VfxKit.Hash(i, 71, 2),
                    Delay = 0.02f + ((i - 2) % 3) * 0.022f,
                    RiseHeight = (0.95f + 0.55f * VfxKit.Hash(i, 83, 19)) * _scale,
                    BaseEmission = 0.65f
                });
            }
        }
    }

    private void SetupShrapnel()
    {
        _shrapnel.Clear();
        Vector3 origin = Context.TargetPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);

        for (int i = 0; i < ShrapnelCount; i++)
        {
            float angle = (i / (float)ShrapnelCount) * Mathf.Tau + (VfxKit.Hash(i, 17, 29) - 0.5f) * 0.35f;
            float dist = (1.65f + 1.05f * VfxKit.Hash(i, 41, 13)) * _scale;
            Vector3 endPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.05f, Mathf.Sin(angle) * dist);

            StandardMaterial3D shardMat = VfxPrimitives.CreateEmissiveMaterial(
                i % 2 == 0 ? BlastFlashPalette.Primary : BlastFirePalette.Primary,
                emissionEnergy: 2.6f,
                additive: false,
                unshaded: true);

            MeshInstance3D shard = new()
            {
                Mesh = VfxPrimitives.CreateCrystalSpikeMesh(0.045f * _scale, 0.17f * _scale, sides: 4),
                MaterialOverride = shardMat,
                Position = origin,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(shard);

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(BlastFirePalette, emission: 2.4f, jitterAmp: 0.02f);
            trail.Visible = false;
            AddChild(trail);

            _shrapnel.Add(new ShrapnelSpec
            {
                Mesh = shard,
                Material = shardMat,
                Trail = trail,
                StartPos = origin,
                EndPos = endPos,
                ArcHeight = (0.95f + 0.65f * VfxKit.Hash(i, 59, 7)) * _scale,
                FlightDuration = 0.44f + 0.16f * VfxKit.Hash(i, 73, 11),
                SpinRates = new Vector3(12.0f + i * 2.1f, 9.5f - i * 1.4f, 14.0f)
            });
        }
    }

    private void UpdateBombFlight(float t)
    {
        bool airborne = t < ImpactTime;
        float flightU = VfxKit.Clamp01(t / ImpactTime);

        if (_bombRoot is not null)
        {
            _bombRoot.Visible = airborne;
            if (airborne)
            {
                _bombRoot.Position = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
                _bombRoot.Rotation = new Vector3(
                    flightU * 10.5f,
                    flightU * 6.5f,
                    flightU * 8.2f);

                // Hot orange-white critical flash right before landing (0.50s..0.78s)
                float preBlastU = VfxKit.SmoothStep(0.50f, ImpactTime, t);
                float flashWave = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Lerp(18.0f, 52.0f, preBlastU));
                float flicker = VfxKit.Flicker(t, 28.0f);
                float hotFlash = preBlastU * (0.45f + 0.55f * flashWave);

                _bombRoot.Scale = Vector3.One * (1.0f + 0.28f * preBlastU * flashWave);

                if (_ironMaterial is not null)
                {
                    Color flashColor = BlastFirePalette.Primary.Lerp(BlastFlashPalette.Core, hotFlash * 0.85f);
                    _ironMaterial.Emission = flashColor;
                    _ironMaterial.EmissionEnergyMultiplier = 0.3f + 4.8f * hotFlash;
                }

                if (_fuseCore is not null)
                {
                    float fuseScale = (0.85f + 0.45f * flicker) * (1.0f + 0.85f * preBlastU);
                    _fuseCore.Scale = Vector3.One * fuseScale;
                    VfxPrimitives.SetShaderParam(_fuseCore, "emission_strength", 3.4f + 4.5f * hotFlash);
                }
            }
        }

        if (_fuseSparks is not null)
        {
            _fuseSparks.Emitting = airborne;
        }

        if (_flightRibbon is not null)
        {
            float headU = VfxKit.Clamp01(t / ImpactTime);
            float tailU = VfxKit.Clamp01((t - 0.16f) / ImpactTime);
            float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime - 0.03f, ImpactTime + 0.14f, t);

            if (trailFade <= 0.01f || headU - tailU <= 0.015f)
            {
                _flightRibbon.Visible = false;
            }
            else
            {
                _flightRibbon.Visible = true;
                for (int i = 0; i < TrailSampleCount; i++)
                {
                    float frac = i / (float)(TrailSampleCount - 1);
                    float sampleU = Mathf.Lerp(tailU, headU, frac);
                    _trailPoints[i] = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, sampleU);
                }

                VfxPrimitives.UpdateRibbon(
                    _flightRibbon,
                    _trailPoints,
                    0.025f * _scale * trailFade,
                    0.16f * _scale * trailFade);
                VfxPrimitives.SetShaderParam(_flightRibbon, "alpha_scale", trailFade);
            }
        }
    }

    private void UpdateDetonationCoreAndRings(float t)
    {
        float postT = t - ImpactTime;

        if (_coreFlash is not null)
        {
            if (postT < 0.0f || postT > 0.24f)
            {
                _coreFlash.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(postT / 0.24f);
                float flashEnv = VfxKit.Bell(postT, 0.02f, 0.065f);
                float s = Mathf.Lerp(0.45f, 1.85f, VfxKit.EaseOutCubic(u));

                _coreFlash.Visible = flashEnv > 0.01f;
                _coreFlash.Scale = Vector3.One * s;
                VfxPrimitives.SetShaderParam(_coreFlash, "alpha_scale", flashEnv);
                VfxPrimitives.SetShaderParam(_coreFlash, "emission_strength", 2.8f * flashEnv);
                VfxPrimitives.SetShaderParam(_coreFlash, "dissolve", VfxKit.EaseInCubic(u) * 0.85f);
            }
        }

        UpdateShockRing(_goldenShockRing, postT, duration: 0.56f, maxScale: 4.9f, BlastFlashPalette.Primary, 3.8f);
        UpdateShockRing(_innerBlastRing, postT - 0.04f, duration: 0.46f, maxScale: 3.3f, BlastFirePalette.Primary, 3.3f);

        if (_scorchMark is not null)
        {
            if (postT < 0.0f)
            {
                _scorchMark.Visible = false;
            }
            else
            {
                float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(postT / 0.16f));
                float fade = 1.0f - VfxKit.SmoothStep(1.62f, Duration, t);
                _scorchMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_scorchMark, "progress", reveal);
                VfxPrimitives.SetShaderParam(_scorchMark, "fade", fade);
            }
        }
    }

    private void UpdateExplosionPuffs(float t)
    {
        float dissolveU = VfxKit.SmoothStep(1.55f, Duration, t);

        for (int i = 0; i < _explosionPuffs.Count; i++)
        {
            ExplosionPuffSpec puff = _explosionPuffs[i];
            float localT = t - (ImpactTime + puff.Delay);
            if (localT <= 0.0f || dissolveU >= 0.99f)
            {
                puff.Mesh.Visible = false;
                continue;
            }

            float popU = VfxKit.EaseOutBack(VfxKit.Clamp01(localT / 0.22f));
            float blastSpread = VfxKit.EaseOutCubic(VfxKit.Clamp01(localT / 0.65f));
            float phase3Rise = VfxKit.EaseOutCubic(dissolveU);

            puff.Mesh.Visible = true;
            puff.Mesh.Position = puff.BasePos
                + puff.OutwardDir * (0.42f * _scale * blastSpread)
                + Vector3.Up * (puff.RiseHeight * phase3Rise + 0.15f * _scale * blastSpread);

            float scaleFactor = puff.BaseScale * Mathf.Clamp(popU, 0.08f, 1.24f) * (1.0f + 0.35f * phase3Rise);
            puff.Mesh.Scale = new Vector3(scaleFactor, scaleFactor * 0.92f, scaleFactor);

            if (puff.IsFireCore)
            {
                float alpha = 0.82f * (1.0f - VfxKit.EaseInCubic(dissolveU));
                VfxPrimitives.SetShaderParam(puff.Mesh, "dissolve", dissolveU * 0.95f);
                VfxPrimitives.SetShaderParam(puff.Mesh, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(puff.Mesh, "emission_strength", puff.BaseEmission * (1.0f - 0.60f * dissolveU));
            }
            else if (puff.SmokeMaterial is not null)
            {
                puff.Mesh.Rotation = new Vector3(localT * 0.6f + i, localT * 0.8f, i * 0.7f);
                float alpha = 0.86f * (1.0f - VfxKit.EaseInCubic(dissolveU));
                puff.SmokeMaterial.AlbedoColor = new Color(0.14f, 0.10f, 0.09f, alpha);
                puff.SmokeMaterial.EmissionEnergyMultiplier = puff.BaseEmission * (1.0f - 0.75f * dissolveU);
            }
        }
    }

    private void UpdateShrapnel(float t)
    {
        float postT = t - ImpactTime;
        for (int i = 0; i < _shrapnel.Count; i++)
        {
            ShrapnelSpec s = _shrapnel[i];
            if (postT < 0.0f || postT > s.FlightDuration + 0.12f)
            {
                s.Mesh.Visible = false;
                s.Trail.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(postT / s.FlightDuration);
            float fade = 1.0f - VfxKit.SmoothStep(0.65f, 1.0f, u);
            Vector3 pos = VfxKit.ArcPoint(s.StartPos, s.EndPos, s.ArcHeight, u);

            s.Mesh.Visible = fade > 0.02f;
            s.Mesh.Position = pos;
            s.Mesh.Rotation = s.SpinRates * postT;
            s.Material.AlbedoColor = new Color(1.0f, 0.68f, 0.24f, fade);
            s.Material.EmissionEnergyMultiplier = 2.6f * fade;

            float tailU = Mathf.Max(0.0f, u - 0.28f);
            if (u - tailU > 0.02f && fade > 0.02f)
            {
                s.Trail.Visible = true;
                for (int p = 0; p < ShrapnelTrailSamples; p++)
                {
                    float frac = p / (float)(ShrapnelTrailSamples - 1);
                    _shrapnelTrailBuffer[p] = VfxKit.ArcPoint(s.StartPos, s.EndPos, s.ArcHeight, Mathf.Lerp(tailU, u, frac));
                }

                VfxPrimitives.UpdateRibbon(s.Trail, _shrapnelTrailBuffer, 0.02f * _scale * fade, 0.08f * _scale * fade);
                VfxPrimitives.SetShaderParam(s.Trail, "alpha_scale", fade);
            }
            else
            {
                s.Trail.Visible = false;
            }
        }
    }

    private void UpdateLight(float t)
    {
        if (_detonationLight is null)
        {
            return;
        }

        if (t < ImpactTime)
        {
            float flightU = VfxKit.Clamp01(t / ImpactTime);
            float preBlast = VfxKit.SmoothStep(0.50f, ImpactTime, t);
            _detonationLight.Position = VfxKit.ArcPoint(_flightStart, _flightEnd, _arcHeight, flightU);
            _detonationLight.LightEnergy = 1.4f + 2.4f * preBlast * (0.5f + 0.5f * Mathf.Sin(t * 36.0f));
        }
        else
        {
            _detonationLight.Position = Context.TargetPos + new Vector3(0.0f, 1.1f * _scale, 0.0f);
            float flashSpike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.16f) * 6.5f;
            float fireballGlow = VfxKit.Span(t, ImpactTime, 1.62f, 0.14f) * 2.8f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _detonationLight.LightEnergy = (flashSpike + fireballGlow) * fadeOut;
        }
    }

    private static void UpdateShockRing(
        MeshInstance3D? ring,
        float localT,
        float duration,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (localT <= 0.0f || localT >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(localT / duration);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float ringScale = Mathf.Lerp(0.45f, maxScale, VfxKit.EaseOutCubic(u));

        ring.Visible = true;
        ring.Scale = new Vector3(ringScale, 1.0f, ringScale);

        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
