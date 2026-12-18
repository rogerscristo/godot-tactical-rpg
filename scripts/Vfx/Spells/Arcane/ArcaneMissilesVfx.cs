using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Arcane Missiles VFX: 6 magenta-cyan orbs materialize on tilted orbits around the caster,
/// then launch in rapid staggered succession along wide sweeping Bezier arcs into targets.
/// </summary>
[VfxSpell("arcane_missiles")]
public partial class ArcaneMissilesVfx : VfxBaseEffect
{
    private const int MissileCount = 6;
    private const int TrailSamples = 24;
    private const float OrbitPhaseEnd = 0.38f;
    private const float StaggerGap = 0.09f;
    private const float FlightDuration = 0.37f;
    private const float TrailDuration = 0.22f;
    private const float ReelDuration = 0.24f;

    private static readonly VfxPalette MagentaArcane = new(
        Core: new Color(1.00f, 0.90f, 1.00f, 1.0f),
        Primary: new Color(0.96f, 0.26f, 0.92f, 1.0f),
        Secondary: new Color(0.32f, 0.16f, 0.88f, 1.0f),
        DarkAccent: new Color(0.10f, 0.04f, 0.26f, 1.0f),
        LightColor: new Color(0.96f, 0.42f, 1.00f, 1.0f));

    private static readonly VfxPalette CyanArcane = new(
        Core: new Color(0.92f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.18f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.36f, 0.28f, 0.96f, 1.0f),
        DarkAccent: new Color(0.06f, 0.12f, 0.32f, 1.0f),
        LightColor: new Color(0.36f, 0.92f, 1.00f, 1.0f));

    private struct MissileData
    {
        public MeshInstance3D Orb;
        public MeshInstance3D Ribbon;
        public MeshInstance3D ImpactRing;
        public VfxPalette Palette;
        public Vector3 OrbitAxisU;
        public Vector3 OrbitAxisV;
        public float OrbitRadius;
        public float InitialAngle;
        public float OrbitSpeed;
        public float LaunchTime;
        public float HitTime;
        public Vector3 P0;
        public Vector3 P1;
        public Vector3 P2;
        public Vector3 P3;
        public Vector3 TargetGround;
        public bool ImpactBurstSpawned;
    }

    private readonly MissileData[] _missiles = new MissileData[MissileCount];
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];

    private Vector3 _orbitCenter;
    private float _scale;
    private MeshInstance3D? _casterSeal;
    private OmniLight3D? _dynamicLight;
    private bool _postScatterSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _orbitCenter = Context.CasterPos + Vector3.Up * (1.20f * _scale);
        _postScatterSpawned = false;

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.76f * _scale, CyanArcane, starPoints: 6, spinSpeed: 1.5f, emission: 2.8f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        // Lateral and vertical curve presets alternating left / right / high sweeping arcs.
        float[] lateralFactors = { -1.55f, 1.65f, -2.10f, 2.05f, -1.05f, 1.15f };
        float[] heightFactors = { 1.45f, 2.15f, 1.15f, 2.65f, 2.95f, 1.80f };

        for (int i = 0; i < MissileCount; i++)
        {
            VfxPalette palette = (i % 2 == 0) ? MagentaArcane : CyanArcane;
            Vector3 targetGround = impactPoints[i % impactPoints.Count];
            Vector3 targetHitPos = targetGround + Vector3.Up * (0.48f * _scale);

            // Build tilted orbital basis per missile so orbs weave dynamically in 3D.
            float tiltYaw = (i / (float)MissileCount) * Mathf.Tau + 0.35f;
            float tiltPitch = 0.36f + 0.24f * Mathf.Sin(i * 1.7f);
            Vector3 rawNormal = new Vector3(
                Mathf.Sin(tiltYaw) * Mathf.Sin(tiltPitch),
                Mathf.Cos(tiltPitch),
                Mathf.Cos(tiltYaw) * Mathf.Sin(tiltPitch)).Normalized();
            Vector3 axisU = rawNormal.Cross(Vector3.Right);
            if (axisU.LengthSquared() < 1e-4f)
            {
                axisU = rawNormal.Cross(Vector3.Forward);
            }
            axisU = axisU.Normalized();
            Vector3 axisV = rawNormal.Cross(axisU).Normalized();

            float orbitRadius = (0.64f + 0.08f * (i % 3)) * _scale;
            float initialAngle = (i / (float)MissileCount) * Mathf.Tau;
            float orbitSpeed = ((i % 2 == 0) ? 1.0f : -1.0f) * (5.2f + 0.45f * i);
            float launchTime = OrbitPhaseEnd + i * StaggerGap;
            float hitTime = launchTime + FlightDuration;

            Vector3 p0 = EvaluateOrbitPos(axisU, axisV, orbitRadius, initialAngle, orbitSpeed, launchTime);
            Vector3 toTarget = targetHitPos - p0;
            float horizDist = new Vector2(toTarget.X, toTarget.Z).Length();
            Vector3 side = VfxKit.HorizontalPerpendicular(toTarget);
            Vector3 forwardDir = horizDist > 0.15f
                ? new Vector3(toTarget.X, 0.0f, toTarget.Z).Normalized()
                : Vector3.Forward;

            float spanScale = Mathf.Clamp(0.85f + horizDist * 0.22f, 0.85f, 2.2f) * _scale;
            float lateral = lateralFactors[i] * spanScale;
            float arcH = heightFactors[i] * spanScale;

            Vector3 p1 = p0
                + Vector3.Up * (arcH * 0.85f)
                + side * (lateral * 0.95f)
                + forwardDir * (Mathf.Max(0.75f * _scale, horizDist * 0.24f));

            Vector3 p2 = targetHitPos
                + Vector3.Up * (arcH * 0.52f)
                + side * (lateral * 0.42f)
                - forwardDir * (Mathf.Max(0.55f * _scale, horizDist * 0.18f));

            MeshInstance3D orb = VfxPrimitives.CreateEnergySphere(0.115f * _scale, palette, emission: 2.2f, displaceAmp: 0.03f);
            orb.Position = p0;
            AddChild(orb);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(palette, emission: 3.5f, jitterAmp: 0.045f);
            AddChild(ribbon);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.14f * _scale, 0.30f * _scale, palette, emission: 3.0f);
            ring.Position = targetGround + new Vector3(0.0f, 0.06f + i * 0.002f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _missiles[i] = new MissileData
            {
                Orb = orb,
                Ribbon = ribbon,
                ImpactRing = ring,
                Palette = palette,
                OrbitAxisU = axisU,
                OrbitAxisV = axisV,
                OrbitRadius = orbitRadius,
                InitialAngle = initialAngle,
                OrbitSpeed = orbitSpeed,
                LaunchTime = launchTime,
                HitTime = hitTime,
                P0 = p0,
                P1 = p1,
                P2 = p2,
                P3 = targetHitPos,
                TargetGround = targetGround,
                ImpactBurstSpawned = false
            };
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(MagentaArcane.LightColor, energy: 2.2f, range: 6.0f * _scale);
        _dynamicLight.Position = _orbitCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.24f, 0.24f, -1.2f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateMissiles(t);
        UpdatePostScatter(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
        float exit = 1.0f - VfxKit.SmoothStep(1.10f, 1.55f, t);
        _casterSeal.Visible = exit > 0.01f;
        _casterSeal.Scale = Vector3.One * (reveal * Mathf.Lerp(0.75f, 1.0f, exit));
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", reveal * exit);
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.8f * exit);
    }

    private void UpdateMissiles(float t)
    {
        for (int i = 0; i < MissileCount; i++)
        {
            ref MissileData m = ref _missiles[i];

            if (t >= m.HitTime && !m.ImpactBurstSpawned)
            {
                m.ImpactBurstSpawned = true;
                SpawnMissileImpactBurst(m);
            }

            // Orb visibility and position across orbit -> launch -> impact.
            bool orbAlive = t <= m.HitTime;
            m.Orb.Visible = orbAlive;
            if (orbAlive)
            {
                float appear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.045f) / 0.16f));
                if (appear <= 0.01f)
                {
                    m.Orb.Visible = false;
                }
                else
                {
                    Vector3 pos = EvaluateMissilePosition(in m, t);
                    Vector3 nextPos = EvaluateMissilePosition(in m, t + 0.015f);
                    Vector3 tangent = nextPos - pos;
                    float pulse = 1.0f + 0.18f * Mathf.Sin(t * 28.0f + i * 1.1f);
                    float s = appear * pulse;

                    if (tangent.LengthSquared() > 1e-6f)
                    {
                        Vector3 fwd = tangent.Normalized();
                        Vector3 refUp = Mathf.Abs(fwd.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
                        Vector3 right = fwd.Cross(refUp).Normalized();
                        Vector3 up = right.Cross(fwd).Normalized();
                        m.Orb.Transform = new Transform3D(
                            new Basis(right * (0.7f * s), up * (0.7f * s), -fwd * (1.9f * s)),
                            pos);
                    }
                    else
                    {
                        m.Orb.Position = pos;
                        m.Orb.Scale = Vector3.One * s;
                    }
                }
            }

            UpdateMissileRibbon(in m, t, i);
            UpdateMissileImpactRing(in m, t);
        }
    }

    private void UpdateMissileRibbon(in MissileData m, float t, int index)
    {
        float appearStart = index * 0.045f;
        if (t <= appearStart + 0.02f)
        {
            m.Ribbon.Visible = false;
            return;
        }

        float headTime;
        float tailTime;
        float widthScale;

        if (t <= m.HitTime)
        {
            headTime = t;
            float activeTailLen = (t < m.LaunchTime)
                ? TrailDuration * 0.72f
                : TrailDuration;
            tailTime = Mathf.Max(appearStart, t - activeTailLen);
            float flightBoost = (t >= m.LaunchTime) ? 1.25f : 0.85f;
            widthScale = VfxKit.Clamp01((t - appearStart) / 0.14f) * flightBoost;
        }
        else
        {
            // Phase 3: reel the ribbon smoothly into the impact point.
            float reelU = VfxKit.Clamp01((t - m.HitTime) / ReelDuration);
            headTime = m.HitTime;
            float tailBase = Mathf.Max(appearStart, m.HitTime - TrailDuration);
            tailTime = Mathf.Lerp(tailBase, m.HitTime, VfxKit.EaseInCubic(reelU));
            widthScale = (1.0f - reelU * 0.85f) * 1.25f;
        }

        if (headTime - tailTime < 0.008f || widthScale <= 0.02f)
        {
            m.Ribbon.Visible = false;
            return;
        }

        m.Ribbon.Visible = true;
        for (int s = 0; s < TrailSamples; s++)
        {
            float frac = s / (float)(TrailSamples - 1);
            float sampleT = Mathf.Lerp(headTime, tailTime, frac);
            _trailBuffer[s] = EvaluateMissilePosition(in m, sampleT);
        }

        float headW = 0.34f * _scale * widthScale;
        float tailW = 0.07f * _scale * widthScale;
        VfxPrimitives.UpdateRibbon(m.Ribbon, _trailBuffer, headW, tailW);
        VfxPrimitives.SetShaderParam(m.Ribbon, "alpha_scale", VfxKit.Clamp01(widthScale));
    }

    private void UpdateMissileImpactRing(in MissileData m, float t)
    {
        if (t < m.HitTime)
        {
            m.ImpactRing.Visible = false;
            return;
        }

        float age = t - m.HitTime;
        const float ringDuration = 0.42f;
        float u = VfxKit.Clamp01(age / ringDuration);
        m.ImpactRing.Visible = u < 0.99f;

        float expand = Mathf.Lerp(0.32f, 2.35f * _scale, VfxKit.EaseOutCubic(u));
        m.ImpactRing.Scale = new Vector3(expand, 1.0f, expand);

        float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.92f;
        if (m.ImpactRing.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(m.Palette.Primary.R, m.Palette.Primary.G, m.Palette.Primary.B, alpha);
            std.EmissionEnergyMultiplier = 3.0f * (1.0f - u * 0.65f);
        }
    }

    private void SpawnMissileImpactBurst(in MissileData m)
    {
        Context.Feel?.Shake(0.08f, 0.10f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.48f,
            speedMin: 1.6f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: m.Palette.Core,
            endColor: m.Palette.Secondary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = m.P3;
        AddChild(burst);
    }

    private void UpdatePostScatter(float t)
    {
        if (t < 1.38f || _postScatterSpawned)
        {
            return;
        }

        _postScatterSpawned = true;
        CpuParticles3D scatter = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.68f,
            speedMin: 1.0f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: CyanArcane.Core,
            endColor: MagentaArcane.Primary,
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        scatter.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(scatter);
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float flicker = VfxKit.Flicker(t, 24.0f);
        _dynamicLight.LightColor = MagentaArcane.LightColor.Lerp(CyanArcane.LightColor, flicker);

        if (t < OrbitPhaseEnd)
        {
            _dynamicLight.Position = _orbitCenter;
            float ramp = VfxKit.SmoothStep(0.0f, 0.30f, t);
            _dynamicLight.LightEnergy = (1.6f + 1.1f * flicker) * ramp;
        }
        else if (t <= 1.45f)
        {
            // Track active barrage centroid and flash brightly across rapid impacts.
            float barrageU = VfxKit.Clamp01((t - OrbitPhaseEnd) / 0.80f);
            _dynamicLight.Position = _orbitCenter.Lerp(Context.TargetPos + Vector3.Up * (0.85f * _scale), barrageU);
            float beatBoost = 0.0f;
            for (int i = 0; i < MissileCount; i++)
            {
                beatBoost += VfxKit.Bell(t - _missiles[i].HitTime, 0.02f, 0.12f);
            }
            _dynamicLight.LightEnergy = 2.0f + 1.6f * flicker + 2.4f * Mathf.Min(beatBoost, 1.8f);
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
            float tailFade = 1.0f - VfxKit.SmoothStep(1.45f, Duration, t);
            _dynamicLight.LightEnergy = (2.2f + 1.2f * flicker) * tailFade;
        }
    }

    private Vector3 EvaluateMissilePosition(in MissileData m, float sampleT)
    {
        if (sampleT <= m.LaunchTime)
        {
            // Slightly tighten radius right before launch for crisp anticipation.
            float tighten = 1.0f - 0.18f * VfxKit.SmoothStep(m.LaunchTime - 0.15f, m.LaunchTime, sampleT);
            return EvaluateOrbitPos(m.OrbitAxisU, m.OrbitAxisV, m.OrbitRadius * tighten, m.InitialAngle, m.OrbitSpeed, sampleT);
        }

        float rawU = VfxKit.Clamp01((sampleT - m.LaunchTime) / FlightDuration);
        float shapedU = Mathf.Lerp(rawU, VfxKit.EaseInCubic(rawU), 0.22f);
        return VfxKit.BezierCubic(m.P0, m.P1, m.P2, m.P3, shapedU);
    }

    private Vector3 EvaluateOrbitPos(
        Vector3 axisU,
        Vector3 axisV,
        float radius,
        float initialAngle,
        float speed,
        float time)
    {
        float angle = initialAngle + time * speed;
        Vector3 offset = (axisU * Mathf.Cos(angle) + axisV * Mathf.Sin(angle)) * radius;
        return _orbitCenter + offset;
    }
}
