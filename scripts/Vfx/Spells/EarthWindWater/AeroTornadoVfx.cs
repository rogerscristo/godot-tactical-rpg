using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for Aero Tornado (FFT Aeroga): tight emerald-mint gale rings whipping inward,
/// towering swirling wind funnel with 4 helical blade ribbons, 3-tier orbiting air rings, and liftoff dissipation.
/// </summary>
[VfxSpell("aero_tornado")]
public partial class AeroTornadoVfx : VfxBaseEffect
{
    private const int GaleRingCount = 3;
    private const int HelicalRibbonCount = 4;
    private const int RibbonPointCount = 20;
    private const int AirRingTierCount = 3;
    private const float FunnelHeight = 4.6f;

    private readonly List<MeshInstance3D> _galeRings = new();
    private readonly List<MeshInstance3D> _airRings = new();
    private readonly List<MeshInstance3D> _helicalRibbons = new();
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonPointCount];

    private float _scale;
    private Vector3 _centerPos;
    private MeshInstance3D? _windSeal;
    private MeshInstance3D? _funnelOuter;
    private MeshInstance3D? _funnelInner;
    private CpuParticles3D? _dustMotes;
    private CpuParticles3D? _windWisps;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.82f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _centerPos = Context.TargetPos;

        _windSeal = VfxPrimitives.CreateRuneSeal(1.45f * _scale, Palette, starPoints: 5, spinSpeed: 2.8f, emission: 2.4f);
        _windSeal.Position = _centerPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_windSeal);

        _galeRings.Clear();
        for (int i = 0; i < GaleRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.72f * _scale, Palette, emission: 2.9f);
            ring.Position = _centerPos + new Vector3(0.0f, (0.12f + i * 0.20f) * _scale, 0.0f);
            AddChild(ring);
            _galeRings.Add(ring);
        }

        _funnelOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.55f * _scale,
            bottomRadius: 0.28f * _scale,
            height: FunnelHeight * _scale,
            palette: Palette,
            emission: 0.95f,
            scroll: new Vector2(1.45f, -3.2f));
        _funnelOuter.Position = _centerPos + new Vector3(0.0f, FunnelHeight * 0.5f * _scale, 0.0f);
        _funnelOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_funnelOuter, "noise_scale", 5.0f);
        VfxPrimitives.SetShaderParam(_funnelOuter, "fresnel_power", 1.7f);
        AddChild(_funnelOuter);

        _funnelInner = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.86f * _scale,
            bottomRadius: 0.14f * _scale,
            height: FunnelHeight * 0.94f * _scale,
            palette: Palette,
            emission: 1.25f,
            scroll: new Vector2(-1.85f, -4.4f));
        _funnelInner.Position = _centerPos + new Vector3(0.0f, FunnelHeight * 0.47f * _scale, 0.0f);
        _funnelInner.Visible = false;
        VfxPrimitives.SetShaderParam(_funnelInner, "noise_scale", 6.0f);
        AddChild(_funnelInner);

        _helicalRibbons.Clear();
        for (int i = 0; i < HelicalRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 3.4f, jitterAmp: 0.09f);
            ribbon.Visible = false;
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 6.2f + i * 0.5f);
            AddChild(ribbon);
            _helicalRibbons.Add(ribbon);
        }

        _airRings.Clear();
        float[] tierRadii = { 0.58f, 0.98f, 1.42f };
        for (int i = 0; i < AirRingTierCount; i++)
        {
            float r = tierRadii[i] * _scale;
            MeshInstance3D airRing = VfxPrimitives.CreateShockRing(r * 0.72f, r, Palette, emission: 2.8f);
            airRing.Visible = false;
            AddChild(airRing);
            _airRings.Add(airRing);
        }

        _aoeRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 12);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(_centerPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.42f * _scale, Palette, emission: 2.2f);
            ring.Position = pt + new Vector3(0.0f, 0.07f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }

        _dustMotes = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.60f,
            speedMin: 1.5f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: Palette.Core,
            endColor: new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, 0.0f),
            gravity: new Vector3(0.0f, 3.8f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: true,
            additive: true);
        _dustMotes.Position = _centerPos + new Vector3(0.0f, 0.25f, 0.0f);
        _dustMotes.Emitting = false;
        AddChild(_dustMotes);

        _windWisps = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.72f,
            speedMin: 1.2f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.42f * _scale,
            startColor: new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, 0.42f),
            endColor: new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: false,
            additive: true);
        _windWisps.Position = _centerPos + new Vector3(0.0f, 1.4f * _scale, 0.0f);
        _windWisps.Emitting = false;
        AddChild(_windWisps);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.8f, range: 6.5f * _scale);
        _dynamicLight.Position = _centerPos + new Vector3(0.0f, 1.5f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.30f, -1.6f);

        CpuParticles3D leafSparks = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.80f,
            speedMin: 2.6f * _scale,
            speedMax: 6.0f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.21f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, 2.6f, 0.0f),
            spread: 145.0f,
            starSprite: true,
            additive: true);
        leafSparks.Position = _centerPos + new Vector3(0.0f, 0.65f * _scale, 0.0f);
        AddChild(leafSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateWindSeal(t);
        UpdatePhase1GaleRings(t);
        UpdateTornadoFunnel(t);
        UpdateHelicalRibbons(t);
        UpdateFloatingAirRings(t);
        UpdateAoeRings(t);
        UpdateParticlesAndLight(t);
    }

    private void UpdateWindSeal(float t)
    {
        if (_windSeal is null)
        {
            return;
        }

        float reveal = VfxKit.Clamp01(t / 0.30f);
        float fade = 1.0f - VfxKit.SmoothStep(1.55f, 2.05f, t);
        _windSeal.Visible = fade > 0.01f;
        _windSeal.Rotation = new Vector3(0.0f, -t * 3.6f, 0.0f);
        _windSeal.Scale = Vector3.One * VfxKit.EaseOutBack(reveal);

        VfxPrimitives.SetShaderParam(_windSeal, "progress", reveal);
        VfxPrimitives.SetShaderParam(_windSeal, "primary_color", new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, fade));
        VfxPrimitives.SetShaderParam(_windSeal, "emission_strength", 2.4f * fade);
    }

    private void UpdatePhase1GaleRings(float t)
    {
        for (int i = 0; i < _galeRings.Count; i++)
        {
            MeshInstance3D ring = _galeRings[i];
            float start = i * 0.08f;
            float u = VfxKit.Clamp01((t - start) / 0.45f);
            if (t < start || t > 0.62f)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float tighten = Mathf.Lerp(2.35f, 0.42f, VfxKit.EaseOutCubic(u));
            float fade = VfxKit.Span(t, start, 0.62f, 0.14f);
            float tiltX = Mathf.Sin(t * 7.0f + i * 1.4f) * 0.16f;
            float tiltZ = Mathf.Cos(t * 6.5f + i * 1.9f) * 0.16f;

            ring.Position = _centerPos + new Vector3(0.0f, (0.14f + i * 0.24f + u * 0.42f) * _scale, 0.0f);
            ring.Scale = new Vector3(tighten, 1.0f, tighten);
            ring.Rotation = new Vector3(tiltX, t * (8.5f + i * 2.2f), tiltZ);
            ApplyShockRingAlpha(ring, Palette.Primary, fade, 2.9f);
        }
    }

    private void UpdateTornadoFunnel(float t)
    {
        if (t < 0.34f)
        {
            if (_funnelOuter is not null)
            {
                _funnelOuter.Visible = false;
            }

            if (_funnelInner is not null)
            {
                _funnelInner.Visible = false;
            }

            return;
        }

        float formU = VfxKit.Clamp01((t - 0.34f) / 0.26f);
        float formEase = VfxKit.EaseOutBack(formU);
        float liftoffU = VfxKit.SmoothStep(1.65f, Duration, t);
        float liftY = VfxKit.EaseInCubic(liftoffU) * 2.35f * _scale;
        float widthFactor = Mathf.Clamp(formEase, 0.12f, 1.12f) * Mathf.Lerp(1.0f, 0.16f, liftoffU);
        float heightFactor = Mathf.Clamp(formEase, 0.15f, 1.04f) * Mathf.Lerp(1.0f, 0.72f, liftoffU);
        float wobbleX = Mathf.Sin(t * 5.8f) * 0.11f * _scale * (1.0f - liftoffU * 0.5f);
        float wobbleZ = Mathf.Cos(t * 5.1f) * 0.11f * _scale * (1.0f - liftoffU * 0.5f);
        float alpha = (1.0f - liftoffU) * VfxKit.SmoothStep(0.34f, 0.48f, t);

        if (_funnelOuter is not null)
        {
            _funnelOuter.Visible = alpha > 0.01f;
            _funnelOuter.Position = _centerPos + new Vector3(wobbleX, FunnelHeight * 0.5f * _scale * heightFactor + liftY, wobbleZ);
            _funnelOuter.Scale = new Vector3(widthFactor, heightFactor, widthFactor);
            _funnelOuter.Rotation = new Vector3(0.04f * Mathf.Sin(t * 4.5f), t * 6.8f, 0.04f * Mathf.Cos(t * 4.1f));
            VfxPrimitives.SetShaderParam(_funnelOuter, "alpha_scale", 0.45f * alpha);
            VfxPrimitives.SetShaderParam(_funnelOuter, "dissolve", liftoffU * 0.95f);
        }

        if (_funnelInner is not null)
        {
            _funnelInner.Visible = alpha > 0.01f;
            _funnelInner.Position = _centerPos + new Vector3(wobbleX * 0.7f, FunnelHeight * 0.47f * _scale * heightFactor + liftY, wobbleZ * 0.7f);
            _funnelInner.Scale = new Vector3(widthFactor, heightFactor, widthFactor);
            _funnelInner.Rotation = new Vector3(0.0f, -t * 9.6f, 0.0f);
            VfxPrimitives.SetShaderParam(_funnelInner, "alpha_scale", 0.45f * alpha);
            VfxPrimitives.SetShaderParam(_funnelInner, "dissolve", liftoffU * 0.95f);
        }
    }

    private void UpdateHelicalRibbons(float t)
    {
        if (t < 0.38f)
        {
            for (int i = 0; i < _helicalRibbons.Count; i++)
            {
                _helicalRibbons[i].Visible = false;
            }

            return;
        }

        float formU = VfxKit.SmoothStep(0.38f, 0.60f, t);
        float liftoffU = VfxKit.SmoothStep(1.65f, Duration, t);
        float alpha = formU * (1.0f - liftoffU);
        float liftY = VfxKit.EaseInCubic(liftoffU) * 2.4f * _scale;
        float radiusScale = Mathf.Lerp(0.45f, 1.0f, formU) * Mathf.Lerp(1.0f, 0.24f, liftoffU);
        float maxH = FunnelHeight * 0.96f * _scale * Mathf.Lerp(0.35f, 1.0f, formU) * Mathf.Lerp(1.0f, 0.75f, liftoffU);

        for (int r = 0; r < _helicalRibbons.Count; r++)
        {
            MeshInstance3D ribbon = _helicalRibbons[r];
            if (alpha <= 0.02f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float basePhase = (r / (float)HelicalRibbonCount) * Mathf.Tau;
            float spinRate = 10.5f + r * 0.9f;
            float turns = 1.65f * Mathf.Tau;

            for (int p = 0; p < RibbonPointCount; p++)
            {
                float frac = p / (float)(RibbonPointCount - 1);
                float y = liftY + Mathf.Lerp(0.12f * _scale, maxH, frac);
                float coneR = Mathf.Lerp(0.34f, 1.68f, frac * frac * 0.45f + frac * 0.55f) * 1.25f * _scale * radiusScale;
                float angle = basePhase + frac * turns - t * spinRate;
                float wobble = Mathf.Sin(t * 6.0f + frac * 5.0f) * 0.08f * _scale;

                _ribbonPoints[p] = _centerPos + new Vector3(
                    Mathf.Cos(angle) * coneR + wobble,
                    y,
                    Mathf.Sin(angle) * coneR - wobble);
            }

            float wStart = 0.28f * _scale * alpha;
            float wEnd = 0.65f * _scale * alpha;
            VfxPrimitives.UpdateRibbon(ribbon, _ribbonPoints, wStart, wEnd);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", alpha);
        }
    }

    private void UpdateFloatingAirRings(float t)
    {
        if (t < 0.45f)
        {
            for (int i = 0; i < _airRings.Count; i++)
            {
                _airRings[i].Visible = false;
            }

            return;
        }

        float[] baseHeights = { 1.05f, 2.35f, 3.65f };
        float formU = VfxKit.SmoothStep(0.45f, 0.70f, t);
        float liftoffU = VfxKit.SmoothStep(1.65f, Duration, t);
        float alpha = formU * (1.0f - liftoffU);
        float liftY = VfxKit.EaseInCubic(liftoffU) * 2.35f * _scale;
        float radialShrink = Mathf.Lerp(1.0f, 0.22f, liftoffU);

        for (int i = 0; i < _airRings.Count; i++)
        {
            MeshInstance3D ring = _airRings[i];
            if (alpha <= 0.02f)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float bob = Mathf.Sin(t * 4.5f + i * 2.1f) * 0.14f * _scale;
            float y = baseHeights[i] * _scale + bob + liftY;
            float pulse = (0.94f + 0.12f * Mathf.Sin(t * 8.0f + i * 1.7f)) * radialShrink * formU;

            ring.Position = _centerPos + new Vector3(0.0f, y, 0.0f);
            ring.Scale = new Vector3(pulse, 1.0f, pulse);
            ring.Rotation = new Vector3(
                Mathf.Sin(t * 3.8f + i * 1.3f) * 0.22f,
                t * (7.5f + i * 2.4f),
                Mathf.Cos(t * 3.3f + i * 0.9f) * 0.22f);
            ApplyShockRingAlpha(ring, Palette.Core, alpha * 0.9f, 2.8f);
        }
    }

    private void UpdateAoeRings(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _aoeRings.Count; i++)
            {
                _aoeRings[i].Visible = false;
            }

            return;
        }

        float u = VfxKit.Clamp01((t - ImpactTime) / 0.72f);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float s = Mathf.Lerp(0.4f, 1.75f, VfxKit.EaseOutCubic(u));

        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(s, 1.0f, s);
            ring.Rotation = new Vector3(0.0f, t * 5.0f + i, 0.0f);
            ApplyShockRingAlpha(ring, Palette.Primary, alpha * 0.85f, 2.2f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_dustMotes is not null)
        {
            _dustMotes.Emitting = t >= 0.05f && t <= 1.75f;
        }

        if (_windWisps is not null)
        {
            float liftoffU = VfxKit.SmoothStep(1.65f, Duration, t);
            _windWisps.Position = _centerPos + new Vector3(0.0f, (1.4f + liftoffU * 1.8f) * _scale, 0.0f);
            _windWisps.Emitting = t >= 0.42f && t <= 1.98f;
        }

        if (_dynamicLight is not null)
        {
            float liftoffU = VfxKit.SmoothStep(1.65f, Duration, t);
            _dynamicLight.Position = _centerPos + new Vector3(0.0f, (1.7f + liftoffU * 1.6f) * _scale, 0.0f);
            float envelope = VfxKit.Span(t, 0.08f, Duration, 0.35f);
            float impactBoost = VfxKit.Bell(t - ImpactTime, 0.06f, 0.40f) * 2.8f;
            _dynamicLight.LightEnergy = (2.1f + impactBoost) * envelope;
        }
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
