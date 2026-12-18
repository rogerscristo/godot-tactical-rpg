using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Zodiac-inspired Celestial Orrery VFX: three interlocking tilted golden
/// astrolabe gyroscope rings orbiting above TargetPos with 4 glowing planetary spheres (gold, cyan,
/// violet, rose) that align and fire converging astral laser beams into a 12-point zodiac mandala
/// and cosmic prism shockwave.
/// </summary>
[VfxSpell("celestial_orrery")]
public partial class CelestialOrreryVfx : VfxBaseEffect
{
    private const int GyroRingCount = 3;
    private const int PlanetCount = 4;
    private const int BeamSamples = 10;
    private const int PrismRingCount = 3;
    private const float BeamStartTime = 0.96f;

    private static readonly VfxPalette AstrolabeGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.88f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.28f, 1.0f),
        Secondary: new Color(0.28f, 0.24f, 0.86f, 1.0f),
        DarkAccent: new Color(0.08f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.56f, 1.0f));

    private static readonly VfxPalette[] PlanetPalettes =
    {
        // Gold
        new(
            Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
            Primary: new Color(1.00f, 0.82f, 0.24f, 1.0f),
            Secondary: new Color(0.86f, 0.48f, 0.10f, 1.0f),
            DarkAccent: new Color(0.22f, 0.12f, 0.04f, 1.0f),
            LightColor: new Color(1.00f, 0.88f, 0.48f, 1.0f)),
        // Cyan
        new(
            Core: new Color(0.95f, 1.00f, 1.00f, 1.0f),
            Primary: new Color(0.26f, 0.92f, 1.00f, 1.0f),
            Secondary: new Color(0.14f, 0.44f, 0.96f, 1.0f),
            DarkAccent: new Color(0.04f, 0.12f, 0.30f, 1.0f),
            LightColor: new Color(0.56f, 0.96f, 1.00f, 1.0f)),
        // Violet
        new(
            Core: new Color(0.98f, 0.94f, 1.00f, 1.0f),
            Primary: new Color(0.66f, 0.32f, 1.00f, 1.0f),
            Secondary: new Color(0.30f, 0.14f, 0.78f, 1.0f),
            DarkAccent: new Color(0.08f, 0.04f, 0.24f, 1.0f),
            LightColor: new Color(0.78f, 0.52f, 1.00f, 1.0f)),
        // Rose
        new(
            Core: new Color(1.00f, 0.94f, 0.98f, 1.0f),
            Primary: new Color(1.00f, 0.38f, 0.72f, 1.0f),
            Secondary: new Color(0.72f, 0.16f, 0.54f, 1.0f),
            DarkAccent: new Color(0.20f, 0.04f, 0.16f, 1.0f),
            LightColor: new Color(1.00f, 0.58f, 0.82f, 1.0f))
    };

    private readonly struct GyroSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 BaseTilt;
        public readonly Vector3 SpinSpeeds;
        public readonly float Delay;

        public GyroSpec(MeshInstance3D node, Vector3 baseTilt, Vector3 spinSpeeds, float delay)
        {
            Node = node;
            BaseTilt = baseTilt;
            SpinSpeeds = spinSpeeds;
            Delay = delay;
        }
    }

    private readonly struct PlanetSpec
    {
        public readonly MeshInstance3D Sphere;
        public readonly MeshInstance3D HaloRing;
        public readonly MeshInstance3D BeamRibbon;
        public readonly VfxPalette Palette;
        public readonly float OrbitRadius;
        public readonly float OrbitSpeed;
        public readonly float BaseAngle;
        public readonly float OrbitTiltX;
        public readonly float OrbitTiltZ;
        public readonly Vector3 AlignedOffset;
        public readonly float SphereRadius;

        public PlanetSpec(
            MeshInstance3D sphere,
            MeshInstance3D haloRing,
            MeshInstance3D beamRibbon,
            VfxPalette palette,
            float orbitRadius,
            float orbitSpeed,
            float baseAngle,
            float orbitTiltX,
            float orbitTiltZ,
            Vector3 alignedOffset,
            float sphereRadius)
        {
            Sphere = sphere;
            HaloRing = haloRing;
            BeamRibbon = beamRibbon;
            Palette = palette;
            OrbitRadius = orbitRadius;
            OrbitSpeed = orbitSpeed;
            BaseAngle = baseAngle;
            OrbitTiltX = orbitTiltX;
            OrbitTiltZ = orbitTiltZ;
            AlignedOffset = alignedOffset;
            SphereRadius = sphereRadius;
        }
    }

    private readonly List<GyroSpec> _gyroRings = new();
    private readonly List<PlanetSpec> _planets = new();
    private readonly List<MeshInstance3D> _prismShockwaves = new();
    private readonly Vector3[] _beamPoints = new Vector3[BeamSamples];

    private float _scale;
    private Vector3 _orreryCenter;

    private MeshInstance3D? _zodiacMandala;
    private MeshInstance3D? _groundMark;
    private MeshInstance3D? _novaSphere;
    private MeshInstance3D? _prismDome;
    private CpuParticles3D? _dissolveSparks;
    private OmniLight3D? _orreryLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.18f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _orreryCenter = Context.TargetPos + new Vector3(0.0f, 1.85f * _scale, 0.0f);

        SetupGyroscopeAndPlanets();
        SetupZodiacAndPrismImpact();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.35f, -2.6f);

        // Multi-chromatic starlight nova burst
        for (int i = 0; i < PlanetCount; i++)
        {
            VfxPalette pal = PlanetPalettes[i];
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: 20,
                lifetime: 0.78f,
                speedMin: 2.2f * _scale,
                speedMax: 6.4f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.26f * _scale,
                startColor: pal.Core,
                endColor: pal.Primary,
                gravity: new Vector3(0.0f, -0.5f, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            burst.Position = Context.TargetPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            AddChild(burst);
        }

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            VfxPalette pal = PlanetPalettes[i % PlanetCount];
            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.56f,
                speedMin: 1.4f * _scale,
                speedMax: 3.5f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: pal.Core,
                endColor: pal.Primary,
                gravity: new Vector3(0.0f, 0.9f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + new Vector3(0.0f, 0.25f * _scale, 0.0f);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGyroscopeRings(t);
        UpdatePlanetsAndBeams(t);
        UpdateZodiacAndPrismImpact(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupGyroscopeAndPlanets()
    {
        _gyroRings.Clear();
        float[] radii = { 2.25f, 1.80f, 1.35f };
        Vector3[] baseTilts =
        {
            new(0.45f, 0.0f, 0.25f),
            new(-0.75f, 0.5f, 0.85f),
            new(1.15f, -0.3f, -0.65f)
        };
        Vector3[] spinSpeeds =
        {
            new(0.45f, 1.25f, 0.20f),
            new(1.35f, -0.55f, 0.85f),
            new(-0.65f, 0.85f, -1.45f)
        };

        for (int i = 0; i < GyroRingCount; i++)
        {
            float r = radii[i] * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateTorusRing(r, 0.075f * _scale, AstrolabeGoldPalette, emission: 2.4f);
            ring.Position = _orreryCenter;
            ring.Visible = false;
            AddChild(ring);

            _gyroRings.Add(new GyroSpec(ring, baseTilts[i], spinSpeeds[i], delay: i * 0.08f));
        }

        _planets.Clear();
        float[] orbitRadii = { 2.20f, 1.80f, 1.45f, 2.05f };
        float[] orbitSpeeds = { 3.1f, -3.6f, 4.2f, -2.8f };
        float[] sphereRadii = { 0.25f, 0.22f, 0.21f, 0.23f };
        float[] orbitTiltsX = { 0.42f, -0.62f, 0.88f, -0.35f };
        float[] orbitTiltsZ = { 0.22f, 0.72f, -0.55f, -0.80f };

        for (int i = 0; i < PlanetCount; i++)
        {
            VfxPalette pal = PlanetPalettes[i];
            float alignAngle = i * (Mathf.Pi * 0.5f) + 0.35f;
            float alignRadius = 1.65f * _scale;
            Vector3 alignedOffset = new(
                Mathf.Cos(alignAngle) * alignRadius,
                (0.45f + (i % 2 == 0 ? 0.35f : -0.15f)) * _scale,
                Mathf.Sin(alignAngle) * alignRadius);

            MeshInstance3D sphere = VfxPrimitives.CreateEnergySphere(1.0f, pal, emission: 1.95f, displaceAmp: 0.04f);
            sphere.Visible = false;
            AddChild(sphere);

            float haloR = sphereRadii[i] * 1.95f * _scale;
            MeshInstance3D haloRing = VfxPrimitives.CreateTorusRing(haloR, 0.032f * _scale, pal, emission: 2.2f);
            haloRing.Visible = false;
            AddChild(haloRing);

            MeshInstance3D beam = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.0f, jitterAmp: 0.05f);
            beam.Visible = false;
            AddChild(beam);

            _planets.Add(new PlanetSpec(
                sphere,
                haloRing,
                beam,
                pal,
                orbitRadii[i] * _scale,
                orbitSpeeds[i],
                baseAngle: i * (Mathf.Tau / PlanetCount),
                orbitTiltX: orbitTiltsX[i],
                orbitTiltZ: orbitTiltsZ[i],
                alignedOffset: alignedOffset,
                sphereRadius: sphereRadii[i] * _scale));
        }
    }

    private void SetupZodiacAndPrismImpact()
    {
        _zodiacMandala = VfxPrimitives.CreateRuneSeal(
            2.1f * _scale,
            AstrolabeGoldPalette,
            starPoints: 12,
            spinSpeed: 0.90f,
            emission: 1.75f);
        _zodiacMandala.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_zodiacMandala);

        _groundMark = VfxPrimitives.CreateGroundMark(2.3f * _scale, PlanetPalettes[2], patternType: 5, emission: 1.6f);
        _groundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        _groundMark.Visible = false;
        AddChild(_groundMark);

        _novaSphere = VfxPrimitives.CreateEnergySphere(1.0f, AstrolabeGoldPalette, emission: 2.0f, displaceAmp: 0.09f);
        VfxPrimitives.SetShaderParam(_novaSphere, "alpha_scale", 0.35f);
        _novaSphere.Position = Context.TargetPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
        _novaSphere.Visible = false;
        AddChild(_novaSphere);

        _prismDome = VfxPrimitives.CreateShieldDome(1.0f, PlanetPalettes[2], hexScale: 9.0f, emission: 1.5f);
        if (_prismDome.Mesh is SphereMesh prismMesh)
        {
            prismMesh.IsHemisphere = true;
            prismMesh.Height = prismMesh.Radius;
        }
        VfxPrimitives.SetShaderParam(_prismDome, "alpha_scale", 0.26f);
        _prismDome.Position = Context.TargetPos + new Vector3(0.0f, 0.10f * _scale, 0.0f);
        _prismDome.Visible = false;
        AddChild(_prismDome);

        _prismShockwaves.Clear();
        for (int i = 0; i < PrismRingCount; i++)
        {
            VfxPalette pal = PlanetPalettes[(i + 1) % PlanetCount];
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.62f, 1.0f, pal, emission: 3.9f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.12f + i * 0.22f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _prismShockwaves.Add(ring);
        }
    }

    private void SetupParticlesAndLight()
    {
        _dissolveSparks = VfxPrimitives.CreateContinuousParticles(
            count: 50,
            lifetime: 0.85f,
            speedMin: 1.2f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: AstrolabeGoldPalette.Core,
            endColor: PlanetPalettes[1].Primary,
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            direction: Vector3.Up,
            spread: 170.0f,
            starSprite: true,
            additive: true);
        _dissolveSparks.Position = _orreryCenter;
        _dissolveSparks.Emitting = false;
        AddChild(_dissolveSparks);

        _orreryLight = VfxPrimitives.CreateDynamicLight(AstrolabeGoldPalette.LightColor, energy: 0.0f, range: 13.0f * _scale);
        _orreryLight.Position = _orreryCenter;
        AddChild(_orreryLight);
    }

    private void UpdateGyroscopeRings(float t)
    {
        float dissolveU = VfxKit.SmoothStep(1.75f, 2.48f, t);

        for (int i = 0; i < _gyroRings.Count; i++)
        {
            GyroSpec g = _gyroRings[i];
            float localT = t - g.Delay;
            if (localT < 0.0f || dissolveU >= 0.99f)
            {
                g.Node.Visible = false;
                continue;
            }

            float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(localT / 0.34f));
            float expand = 1.0f + VfxKit.EaseOutCubic(dissolveU) * 1.15f;
            float alpha = (1.0f - dissolveU) * VfxKit.Clamp01(localT / 0.20f);

            g.Node.Visible = alpha > 0.01f;
            g.Node.Scale = Vector3.One * (appear * expand);
            g.Node.Rotation = g.BaseTilt + g.SpinSpeeds * t;
            ApplyShockRingAlpha(g.Node, AstrolabeGoldPalette.Primary, alpha, 2.4f);
        }
    }

    private void UpdatePlanetsAndBeams(float t)
    {
        float alignU = VfxKit.SmoothStep(0.80f, 1.02f, t);
        float dissolveU = VfxKit.SmoothStep(1.72f, 2.38f, t);
        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.12f) / 0.28f));

        Vector3 targetPoint = Context.TargetPos + new Vector3(0.0f, 0.12f * _scale, 0.0f);

        for (int i = 0; i < _planets.Count; i++)
        {
            PlanetSpec p = _planets[i];
            float planetAlpha = (1.0f - dissolveU) * VfxKit.Clamp01((t - 0.12f) / 0.20f);
            bool planetActive = t >= 0.12f && planetAlpha > 0.01f;

            // Orbit position smoothly interpolates to aligned cardinal convergence
            float angle = p.BaseAngle + t * p.OrbitSpeed;
            Vector3 localOrbit = new(
                Mathf.Cos(angle) * p.OrbitRadius,
                0.0f,
                Mathf.Sin(angle) * p.OrbitRadius);
            Basis tiltBasis = new Basis(Vector3.Right, p.OrbitTiltX) * new Basis(Vector3.Forward, p.OrbitTiltZ);
            Vector3 orbitPos = _orreryCenter + tiltBasis * localOrbit;
            Vector3 alignedPos = _orreryCenter + p.AlignedOffset;
            Vector3 planetPos = orbitPos.Lerp(alignedPos, alignU);

            if (dissolveU > 0.0f)
            {
                Vector3 outward = (planetPos - _orreryCenter).Normalized();
                planetPos += outward * (1.25f * _scale * VfxKit.EaseOutCubic(dissolveU));
            }

            p.Sphere.Visible = planetActive;
            if (planetActive)
            {
                float radius = p.SphereRadius * appear * (1.0f - 0.65f * dissolveU) * (1.0f + 0.12f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f));
                p.Sphere.Position = planetPos;
                p.Sphere.Scale = Vector3.One * Mathf.Max(0.02f, radius);
                VfxPrimitives.SetShaderParam(p.Sphere, "alpha_scale", planetAlpha);
                VfxPrimitives.SetShaderParam(p.Sphere, "dissolve", dissolveU * 0.9f);
            }

            p.HaloRing.Visible = planetActive;
            if (planetActive)
            {
                float haloScale = appear * (1.0f - 0.4f * dissolveU);
                p.HaloRing.Position = planetPos;
                p.HaloRing.Scale = Vector3.One * haloScale;
                p.HaloRing.Rotation = new Vector3(0.45f + i * 0.3f, t * 3.8f, 0.35f);
                ApplyShockRingAlpha(p.HaloRing, p.Palette.Primary, planetAlpha * 0.9f, 2.2f);
            }

            // Converging astral laser beams (0.96 -> 1.75s)
            if (t < BeamStartTime || t >= 1.78f)
            {
                p.BeamRibbon.Visible = false;
            }
            else
            {
                float shootU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - BeamStartTime) / 0.18f));
                float beamFade = 1.0f - VfxKit.SmoothStep(1.48f, 1.76f, t);
                p.BeamRibbon.Visible = beamFade > 0.01f;

                if (p.BeamRibbon.Visible)
                {
                    Vector3 currentEnd = planetPos.Lerp(targetPoint, shootU);
                    for (int s = 0; s < BeamSamples; s++)
                    {
                        float u = s / (float)(BeamSamples - 1);
                        _beamPoints[s] = planetPos.Lerp(currentEnd, u);
                    }

                    float pulse = 1.0f + 0.18f * Mathf.Sin(t * 32.0f + i);
                    float wStart = 0.16f * _scale * beamFade * pulse;
                    float wEnd = 0.28f * _scale * beamFade * pulse;
                    VfxPrimitives.UpdateRibbon(p.BeamRibbon, _beamPoints, wStart, wEnd);
                    VfxPrimitives.SetShaderParam(p.BeamRibbon, "alpha_scale", beamFade);
                }
            }
        }
    }

    private void UpdateZodiacAndPrismImpact(float t)
    {
        if (_zodiacMandala is not null)
        {
            float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
            float impactSurge = 1.0f + 0.75f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f);
            float fade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);
            float baseGlow = Mathf.Lerp(0.45f, 1.0f, VfxKit.SmoothStep(0.85f, ImpactTime, t));
            float alpha = reveal * fade;

            _zodiacMandala.Visible = alpha > 0.01f;
            _zodiacMandala.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, reveal);
            _zodiacMandala.Rotation = new Vector3(0.0f, t * 0.55f, 0.0f);

            Color primary = new(
                AstrolabeGoldPalette.Primary.R,
                AstrolabeGoldPalette.Primary.G,
                AstrolabeGoldPalette.Primary.B,
                alpha * baseGlow);
            VfxPrimitives.SetShaderParam(_zodiacMandala, "progress", reveal);
            VfxPrimitives.SetShaderParam(_zodiacMandala, "primary_color", primary);
            VfxPrimitives.SetShaderParam(_zodiacMandala, "emission_strength", 1.75f * baseGlow * impactSurge * fade);
        }

        if (_groundMark is not null)
        {
            float prog = VfxKit.Clamp01((t - ImpactTime) / 0.22f);
            float fade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);
            _groundMark.Visible = t >= ImpactTime && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_groundMark, "fade", fade);
        }

        if (_novaSphere is not null)
        {
            float age = t - ImpactTime;
            if (age < 0.0f || age >= 0.22f)
            {
                _novaSphere.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / 0.22f);
                float radius = Mathf.Lerp(0.20f, 0.75f, VfxKit.EaseOutCubic(u)) * _scale;
                float dissolve = VfxKit.SmoothStep(0.06f, 0.22f, age);
                _novaSphere.Visible = dissolve < 0.98f;
                _novaSphere.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_novaSphere, "alpha_scale", (1.0f - dissolve) * 0.35f);
                VfxPrimitives.SetShaderParam(_novaSphere, "dissolve", dissolve * 0.92f);
            }
        }

        if (_prismDome is not null)
        {
            float age = t - ImpactTime;
            if (age < 0.0f || age >= 0.88f)
            {
                _prismDome.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / 0.88f);
                float radius = Mathf.Lerp(0.35f, 3.25f, VfxKit.EaseOutCubic(u)) * _scale;
                float fade = 1.0f - VfxKit.SmoothStep(0.35f, 0.88f, age);
                _prismDome.Visible = fade > 0.01f;
                _prismDome.Scale = Vector3.One * radius;
                _prismDome.Rotation = new Vector3(0.0f, age * 0.8f, 0.0f);
                VfxPrimitives.SetShaderParam(_prismDome, "alpha_scale", fade * 0.26f);
                VfxPrimitives.SetShaderParam(_prismDome, "dissolve", (1.0f - fade) * 0.85f);
            }
        }

        for (int i = 0; i < _prismShockwaves.Count; i++)
        {
            float delay = ImpactTime + i * 0.075f;
            float age = t - delay;
            MeshInstance3D ring = _prismShockwaves[i];
            if (age < 0.0f || age >= 0.72f)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / 0.72f);
            float scale = Mathf.Lerp(0.35f, 3.85f - i * 0.35f, VfxKit.EaseOutCubic(u)) * _scale;
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            Color tint = PlanetPalettes[(i + 1) % PlanetCount].Primary;

            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(scale, 1.0f, scale);
            ApplyShockRingAlpha(ring, tint, alpha, 4.0f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_dissolveSparks is not null)
        {
            _dissolveSparks.Emitting = t >= 1.68f && t < 2.35f;
        }

        if (_orreryLight is not null)
        {
            float buildGlow = VfxKit.Span(t, 0.05f, 2.25f, 0.25f) * 1.8f;
            float novaSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.45f) * 4.2f;
            float endFade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);

            _orreryLight.LightEnergy = Mathf.Min(4.2f, buildGlow + novaSpike) * endFade;
            _orreryLight.LightColor = t >= ImpactTime
                ? AstrolabeGoldPalette.LightColor.Lerp(PlanetPalettes[1].LightColor, 0.45f)
                : AstrolabeGoldPalette.LightColor;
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
