using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for Rock Spike Wave: golden-earth stomp shockwave, racing ground fissure,
/// sequential basalt-amber rock spike wave fanning across the target, and tumbling parabolic rubble.
/// </summary>
[VfxSpell("rock_spike_wave")]
public partial class RockSpikeWaveVfx : VfxBaseEffect
{
    private const int SpikeCount = 10;
    private const int RubbleCount = 8;
    private const int FissureMarkCount = 5;
    private const int RibbonSampleCount = 14;

    private sealed class SpikeInstance
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 BasePos { get; init; }
        public required Vector3 BaseRotation { get; init; }
        public required Vector3 TargetScale { get; init; }
        public required float Height { get; init; }
        public required float StartTime { get; init; }
    }

    private sealed class RubbleInstance
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required float ArcHeight { get; init; }
        public required float StartTime { get; init; }
        public required float EndTime { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinSpeed { get; init; }
        public required float BaseScale { get; init; }
    }

    private readonly List<SpikeInstance> _spikes = new();
    private readonly List<RubbleInstance> _rubble = new();
    private readonly List<MeshInstance3D> _fissureMarks = new();
    private readonly Vector3[] _fissurePoints = new Vector3[RibbonSampleCount];

    private float _scale;
    private Vector3 _pathStart;
    private Vector3 _pathEnd;
    private Vector3 _forward;
    private Vector3 _perp;
    private bool _stompBurstTriggered;
    private bool _midTremorTriggered;

    private VfxPalette _basaltPalette;
    private MeshInstance3D? _stompRing;
    private MeshInstance3D? _stompInnerRing;
    private MeshInstance3D? _casterMark;
    private MeshInstance3D? _fissureRibbon;
    private MeshInstance3D? _impactRing;
    private CpuParticles3D? _waveDust;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _stompBurstTriggered = false;
        _midTremorTriggered = false;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();

        if (dist < 0.25f)
        {
            _forward = Vector3.Forward;
            _pathStart = Context.TargetPos - _forward * (1.35f * _scale);
            _pathEnd = Context.TargetPos + _forward * (0.25f * _scale);
        }
        else
        {
            _forward = flatDelta / dist;
            _pathStart = Context.CasterPos + _forward * (0.35f * _scale);
            _pathEnd = Context.TargetPos;
        }

        _perp = VfxKit.HorizontalPerpendicular(_forward);

        VfxPalette earthRef = Context.Theme == VfxTheme.Earth ? Palette : VfxPalettes.Get(VfxTheme.Earth);
        _basaltPalette = new VfxPalette(
            Core: new Color(1.00f, 0.72f, 0.24f, 1.0f).Lerp(Palette.Core, 0.28f),
            Primary: new Color(0.45f, 0.28f, 0.14f, 1.0f),
            Secondary: new Color(0.14f, 0.10f, 0.08f, 1.0f),
            DarkAccent: new Color(0.11f, 0.08f, 0.07f, 1.0f),
            LightColor: new Color(1.00f, 0.64f, 0.22f, 1.0f));

        SetupStompAndFissures();
        SetupSpikes();
        SetupRubble();

        _waveDust = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.65f,
            speedMin: 0.6f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.46f * _scale,
            startColor: new Color(_basaltPalette.Primary.R, _basaltPalette.Primary.G, _basaltPalette.Primary.B, 0.55f),
            endColor: new Color(_basaltPalette.DarkAccent.R, _basaltPalette.DarkAccent.G, _basaltPalette.DarkAccent.B, 0.0f),
            gravity: new Vector3(0.0f, 0.65f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_waveDust);
        _waveDust.Position = Context.TargetPos + new Vector3(0.0f, 0.18f, 0.0f);
        _waveDust.Emitting = false;
        AddChild(_waveDust);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_basaltPalette.LightColor, energy: 2.2f, range: 6.5f * _scale);
        _dynamicLight.Position = _pathStart + new Vector3(0.0f, 0.7f, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.34f, -1.9f);

        CpuParticles3D magmaSparks = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: _basaltPalette.Core,
            endColor: _basaltPalette.Primary,
            gravity: new Vector3(0.0f, -5.8f, 0.0f),
            spread: 140.0f,
            starSprite: true,
            additive: true);
        magmaSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.45f, 0.0f);
        AddChild(magmaSparks);

        CpuParticles3D impactDust = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.78f,
            speedMin: 1.1f * _scale,
            speedMax: 3.1f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(0.68f, 0.54f, 0.38f, 0.68f),
            endColor: new Color(0.24f, 0.18f, 0.14f, 0.0f),
            gravity: new Vector3(0.0f, 0.4f, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(impactDust);
        impactDust.Position = Context.TargetPos + new Vector3(0.0f, 0.22f, 0.0f);
        AddChild(impactDust);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f)
        {
            if (!_stompBurstTriggered && t >= 0.03f)
            {
                _stompBurstTriggered = true;
                Context.Feel?.Shake(0.16f, 0.18f);
                SpawnStompDustBurst();
            }

            if (!_midTremorTriggered && t >= 0.52f)
            {
                _midTremorTriggered = true;
                Context.Feel?.Shake(0.24f, 0.24f);
            }
        }

        UpdateStompAndFissures(t);
        UpdateSpikes(t);
        UpdateRubble(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupStompAndFissures()
    {
        Vector3 stompOrigin = GetStompOrigin();

        _stompRing = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.52f * _scale, _basaltPalette, emission: 3.0f);
        _stompRing.Position = stompOrigin + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_stompRing);

        _stompInnerRing = VfxPrimitives.CreateShockRing(0.14f * _scale, 0.32f * _scale, _basaltPalette, emission: 2.6f);
        _stompInnerRing.Position = stompOrigin + new Vector3(0.0f, 0.08f, 0.0f);
        AddChild(_stompInnerRing);

        _casterMark = VfxPrimitives.CreateGroundMark(0.85f * _scale, _basaltPalette, patternType: 2, emission: 2.3f);
        _casterMark.Position = stompOrigin + new Vector3(0.0f, 0.05f, 0.0f);
        AddChild(_casterMark);

        _fissureMarks.Clear();
        for (int i = 0; i < FissureMarkCount; i++)
        {
            float frac = (i + 1) / (float)FissureMarkCount;
            Vector3 pos = _pathStart.Lerp(_pathEnd, frac);
            float markRadius = (i == FissureMarkCount - 1 ? 1.45f : 0.78f) * _scale;
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(markRadius, _basaltPalette, patternType: 2, emission: 2.4f);
            mark.Position = pos + new Vector3(0.0f, 0.048f + i * 0.002f, 0.0f);
            mark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 19, 3) * Mathf.Tau, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _fissureMarks.Add(mark);
        }

        _fissureRibbon = VfxPrimitives.CreateDynamicRibbon(_basaltPalette, emission: 3.1f, jitterAmp: 0.14f);
        AddChild(_fissureRibbon);

        _impactRing = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.72f * _scale, _basaltPalette, emission: 3.2f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);
    }

    private void SetupSpikes()
    {
        _spikes.Clear();
        float yawBase = Mathf.Atan2(_forward.X, _forward.Z);
        IReadOnlyList<Vector3> aoePoints = GetImpactPoints();

        for (int i = 0; i < SpikeCount; i++)
        {
            bool isFanCluster = i >= 6;
            Vector3 pos;
            float radius;
            float height;
            float pitchLean;
            float yawOffset;
            float rollLean;

            if (!isFanCluster)
            {
                float pathFrac = (i + 0.4f) / 6.2f;
                float sideSign = (i % 2 == 0) ? 1.0f : -1.0f;
                float lateral = sideSign * (0.14f + 0.12f * VfxKit.Hash(i, 7, 11)) * _scale;
                pos = _pathStart.Lerp(_pathEnd, pathFrac) + _perp * lateral;
                radius = Mathf.Lerp(0.24f, 0.34f, pathFrac) * _scale;
                height = Mathf.Lerp(1.05f, 1.85f, pathFrac) * _scale;
                pitchLean = Mathf.DegToRad(Mathf.Lerp(16.0f, 10.0f, pathFrac));
                rollLean = sideSign * Mathf.DegToRad(10.0f);
                yawOffset = (VfxKit.Hash(i, 23, 5) - 0.5f) * 0.45f;
            }
            else
            {
                int fanIdx = i - 6; // 0..3
                if (fanIdx == 0)
                {
                    pos = Context.TargetPos;
                    radius = 0.42f * _scale;
                    height = 2.35f * _scale;
                    pitchLean = Mathf.DegToRad(6.0f);
                    rollLean = 0.0f;
                    yawOffset = 0.18f;
                }
                else
                {
                    Vector3 fanPos;
                    if (aoePoints.Count > fanIdx && aoePoints[fanIdx].DistanceSquaredTo(Context.TargetPos) > 0.04f)
                    {
                        fanPos = aoePoints[fanIdx];
                    }
                    else
                    {
                        float fanAngle = (fanIdx - 2) * 0.85f;
                        Vector3 fanDir = (_forward * Mathf.Cos(fanAngle) + _perp * Mathf.Sin(fanAngle)).Normalized();
                        fanPos = Context.TargetPos + fanDir * (0.85f * _scale);
                    }

                    pos = fanPos;
                    radius = (0.30f + 0.05f * VfxKit.Hash(i, 13, 2)) * _scale;
                    height = (1.65f + 0.35f * VfxKit.Hash(i, 31, 9)) * _scale;
                    pitchLean = Mathf.DegToRad(18.0f);
                    rollLean = (fanIdx - 2) * Mathf.DegToRad(14.0f);
                    yawOffset = (fanIdx - 2) * 0.72f;
                }
            }

            ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius, height, sides: 6);
            Material mat = VfxPrimitives.CreateCrystalMaterial(_basaltPalette, alpha: 0.98f, emission: 0.40f);
            MeshInstance3D node = new()
            {
                Mesh = spikeMesh,
                MaterialOverride = mat,
                Position = pos - new Vector3(0.0f, height, 0.0f),
                Rotation = new Vector3(pitchLean, yawBase + yawOffset, rollLean),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };

            VfxPrimitives.SetShaderParam(node, "roughness_val", 0.58f);
            VfxPrimitives.SetShaderParam(node, "metallic_val", 0.06f);
            VfxPrimitives.SetShaderParam(node, "tip_glow", 0.0f);

            AddChild(node);
            _spikes.Add(new SpikeInstance
            {
                Mesh = node,
                BasePos = pos,
                BaseRotation = node.Rotation,
                TargetScale = new Vector3(1.0f + 0.12f * VfxKit.Hash(i, 3, 17), 1.0f, 1.0f + 0.12f * VfxKit.Hash(i, 9, 41)),
                Height = height,
                StartTime = 0.32f + i * 0.058f
            });
        }
    }

    private void SetupRubble()
    {
        _rubble.Clear();
        for (int i = 0; i < RubbleCount; i++)
        {
            float pathFrac = VfxKit.Clamp01(0.25f + (i / (float)RubbleCount) * 0.75f);
            Vector3 origin = _pathStart.Lerp(_pathEnd, pathFrac) + new Vector3(0.0f, 0.15f, 0.0f);
            float scatterAngle = VfxKit.Hash(i, 41, 7) * Mathf.Tau;
            float scatterDist = (0.95f + 1.25f * VfxKit.Hash(i, 59, 13)) * _scale;
            Vector3 landing = origin + new Vector3(Mathf.Cos(scatterAngle) * scatterDist, 0.08f, Mathf.Sin(scatterAngle) * scatterDist);

            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(0.18f * _scale, seed: i * 17 + 5);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(_basaltPalette, alpha: 1.0f, emission: 0.18f);
            MeshInstance3D node = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Position = origin,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            VfxPrimitives.SetShaderParam(node, "roughness_val", 0.75f);
            VfxPrimitives.SetShaderParam(node, "tip_glow", 0.0f);
            AddChild(node);

            float startT = 0.40f + i * 0.065f;
            float flightDur = 0.72f + 0.22f * VfxKit.Hash(i, 71, 3);
            _rubble.Add(new RubbleInstance
            {
                Mesh = node,
                StartPos = origin,
                EndPos = landing,
                ArcHeight = (1.15f + 0.95f * VfxKit.Hash(i, 83, 19)) * _scale,
                StartTime = startT,
                EndTime = Mathf.Min(1.62f, startT + flightDur),
                SpinAxis = new Vector3(
                    VfxKit.Hash(i, 11, 1) - 0.5f,
                    VfxKit.Hash(i, 11, 2) - 0.5f,
                    VfxKit.Hash(i, 11, 3) - 0.5f).Normalized(),
                SpinSpeed = 6.5f + 5.5f * VfxKit.Hash(i, 97, 5),
                BaseScale = 0.75f + 0.55f * VfxKit.Hash(i, 29, 43)
            });
        }
    }

    private void UpdateStompAndFissures(float t)
    {
        if (_stompRing is not null)
        {
            float u = VfxKit.Clamp01(t / 0.42f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.35f, 2.8f, VfxKit.EaseOutCubic(u));
            _stompRing.Visible = u < 0.99f;
            _stompRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_stompRing, _basaltPalette.Core, alpha, 3.0f);
        }

        if (_stompInnerRing is not null)
        {
            float u = VfxKit.Clamp01((t - 0.05f) / 0.36f);
            float alpha = t >= 0.05f ? 1.0f - VfxKit.EaseOutQuad(u) : 0.0f;
            float s = Mathf.Lerp(0.25f, 1.9f, VfxKit.EaseOutCubic(u));
            _stompInnerRing.Visible = t >= 0.05f && u < 0.99f;
            _stompInnerRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_stompInnerRing, _basaltPalette.Primary, alpha, 2.6f);
        }

        if (_casterMark is not null)
        {
            float prog = VfxKit.Clamp01(t / 0.22f);
            float fade = 1.0f - VfxKit.SmoothStep(1.35f, 2.05f, t);
            _casterMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_casterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_casterMark, "fade", fade);
        }

        for (int i = 0; i < _fissureMarks.Count; i++)
        {
            float revealStart = 0.08f + i * 0.11f;
            float prog = VfxKit.Clamp01((t - revealStart) / 0.24f);
            float fade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            MeshInstance3D mark = _fissureMarks[i];
            mark.Visible = t >= revealStart && fade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", prog);
            VfxPrimitives.SetShaderParam(mark, "fade", fade);
        }

        if (_fissureRibbon is not null)
        {
            float headU = VfxKit.Clamp01((t - 0.04f) / 0.78f);
            float tailU = VfxKit.Clamp01((t - 0.34f) / 0.80f);
            if (t > 1.15f || headU - tailU < 0.02f)
            {
                _fissureRibbon.Visible = false;
            }
            else
            {
                _fissureRibbon.Visible = true;
                for (int i = 0; i < RibbonSampleCount; i++)
                {
                    float frac = i / (float)(RibbonSampleCount - 1);
                    float u = Mathf.Lerp(tailU, headU, frac);
                    float zig = Mathf.Sin(u * 22.0f + i * 0.6f) * 0.12f * _scale;
                    _fissurePoints[i] = _pathStart.Lerp(_pathEnd, u) + _perp * zig + new Vector3(0.0f, 0.14f, 0.0f);
                }

                float ribbonFade = 1.0f - VfxKit.SmoothStep(0.85f, 1.15f, t);
                VfxPrimitives.UpdateRibbon(_fissureRibbon, _fissurePoints, 0.10f * _scale * ribbonFade, 0.26f * _scale * ribbonFade);
                VfxPrimitives.SetShaderParam(_fissureRibbon, "alpha_scale", ribbonFade);
            }
        }

        if (_impactRing is not null)
        {
            if (t < ImpactTime)
            {
                _impactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.45f, 3.2f, VfxKit.EaseOutCubic(u));
                _impactRing.Visible = u < 0.99f;
                _impactRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_impactRing, _basaltPalette.Core, alpha, 3.2f);
            }
        }
    }

    private void UpdateSpikes(float t)
    {
        float crumbleU = VfxKit.SmoothStep(1.55f, Duration, t);

        for (int i = 0; i < _spikes.Count; i++)
        {
            SpikeInstance s = _spikes[i];
            if (t < s.StartTime)
            {
                s.Mesh.Visible = false;
                continue;
            }

            float emergeU = VfxKit.Clamp01((t - s.StartTime) / 0.22f);
            float emergeEase = VfxKit.EaseOutBack(emergeU);
            float sinkFactor = VfxKit.EaseInCubic(crumbleU);

            float currentY = Mathf.Lerp(-s.Height * 0.92f, -0.06f * _scale, emergeEase) - s.Height * 1.15f * sinkFactor;
            float tremor = (t >= s.StartTime && t <= 1.65f)
                ? (VfxKit.Flicker(t + i * 0.13f, 22.0f) - 0.5f) * 0.045f * _scale
                : 0.0f;

            s.Mesh.Visible = crumbleU < 0.98f;
            s.Mesh.Position = s.BasePos + new Vector3(tremor, currentY, -tremor);

            float scalePop = Mathf.Clamp(emergeEase, 0.05f, 1.18f) * (1.0f - 0.35f * sinkFactor);
            s.Mesh.Scale = s.TargetScale * new Vector3(1.0f, scalePop, 1.0f);
            s.Mesh.Rotation = s.BaseRotation + new Vector3(sinkFactor * 0.18f, 0.0f, sinkFactor * ((i % 2 == 0) ? 0.14f : -0.14f));

            float magmaPulse = 0.40f + 0.40f * VfxKit.Bell(t - s.StartTime, 0.06f, 0.28f);
            VfxPrimitives.SetShaderParam(s.Mesh, "emission_strength", magmaPulse * (1.0f - 0.6f * crumbleU));
            VfxPrimitives.SetShaderParam(s.Mesh, "dissolve", crumbleU * 0.88f);
            VfxPrimitives.SetShaderParam(s.Mesh, "alpha_val", 1.0f - crumbleU * 0.5f);
        }
    }

    private void UpdateRubble(float t)
    {
        for (int i = 0; i < _rubble.Count; i++)
        {
            RubbleInstance r = _rubble[i];
            if (t < r.StartTime)
            {
                r.Mesh.Visible = false;
                continue;
            }

            float flightSpan = Mathf.Max(0.15f, r.EndTime - r.StartTime);
            float flightU = VfxKit.Clamp01((t - r.StartTime) / flightSpan);
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, 2.05f, t);

            if (fadeOut <= 0.01f)
            {
                r.Mesh.Visible = false;
                continue;
            }

            r.Mesh.Visible = true;
            r.Mesh.Position = VfxKit.ArcPoint(r.StartPos, r.EndPos, r.ArcHeight, flightU);
            r.Mesh.Rotation = r.SpinAxis * (flightU * r.SpinSpeed);

            float pop = VfxKit.EaseOutCubic(VfxKit.Clamp01(flightU / 0.15f));
            r.Mesh.Scale = new Vector3(1.3f, 0.7f, 0.9f) * (r.BaseScale * pop * fadeOut);
            VfxPrimitives.SetShaderParam(r.Mesh, "dissolve", (1.0f - fadeOut) * 0.9f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        bool dustActive = t >= 0.28f && t <= 1.50f;
        if (_waveDust is not null)
        {
            float waveU = VfxKit.Clamp01((t - 0.28f) / 0.65f);
            _waveDust.Position = _pathStart.Lerp(_pathEnd, waveU) + new Vector3(0.0f, 0.22f, 0.0f);
            _waveDust.Emitting = dustActive;
        }

        if (_dynamicLight is not null)
        {
            float waveU = VfxKit.Clamp01((t - 0.15f) / (ImpactTime - 0.15f));
            Vector3 frontPos = _pathStart.Lerp(_pathEnd, waveU) + new Vector3(0.0f, 0.95f * _scale, 0.0f);
            _dynamicLight.Position = frontPos;

            float baseGlow = VfxKit.Span(t, 0.05f, 1.85f, 0.25f) * 2.4f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f) * 4.2f;
            float crumbleFade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _dynamicLight.LightEnergy = (baseGlow + impactSpike) * crumbleFade;
        }
    }

    private void SpawnStompDustBurst()
    {
        CpuParticles3D stompDust = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.48f,
            speedMin: 0.8f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.36f * _scale,
            startColor: new Color(0.75f, 0.62f, 0.44f, 0.62f),
            endColor: new Color(0.28f, 0.22f, 0.16f, 0.0f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(stompDust);
        stompDust.Position = GetStompOrigin() + new Vector3(0.0f, 0.14f, 0.0f);
        AddChild(stompDust);
    }

    private Vector3 GetStompOrigin()
    {
        float distSq = Context.CasterPos.DistanceSquaredTo(Context.TargetPos);
        return distSq < 0.06f ? _pathStart : Context.CasterPos;
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, VfxKit.Clamp01(alpha));
            std.EmissionEnergyMultiplier = baseEmission * VfxKit.Clamp01(alpha);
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
