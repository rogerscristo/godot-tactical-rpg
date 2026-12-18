using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFTA Starfall / Galaxy Stop VFX: celestial nebula sky ring shimmering above the arena,
/// 14 musical waves of faceted gold-cyan shooting stars with sweeping trail ribbons streaking down
/// onto affected tiles, crisp starburst shock rings, and drifting stardust trails.
/// </summary>
[VfxSpell("starfall")]
public partial class StarfallVfx : VfxBaseEffect
{
    private const int StarCount = 14;
    private const int TrailSamples = 12;
    private const float StarFlightDuration = 0.42f;

    private static readonly VfxPalette StarGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.92f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.28f, 1.0f),
        Secondary: new Color(0.28f, 0.86f, 1.00f, 1.0f),
        DarkAccent: new Color(0.10f, 0.12f, 0.30f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.64f, 1.0f));

    private static readonly VfxPalette StarCyanPalette = new(
        Core: new Color(0.96f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.36f, 0.92f, 1.00f, 1.0f),
        Secondary: new Color(0.42f, 0.34f, 0.98f, 1.0f),
        DarkAccent: new Color(0.06f, 0.10f, 0.28f, 1.0f),
        LightColor: new Color(0.68f, 0.96f, 1.00f, 1.0f));

    private sealed class ShootingStarSpec
    {
        public required MeshInstance3D StarMesh { get; init; }
        public required MeshInstance3D CoreOrb { get; init; }
        public required MeshInstance3D TrailRibbon { get; init; }
        public required MeshInstance3D ImpactRing { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 ControlPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required float StartTime { get; init; }
        public required float StarImpactTime { get; init; }
        public required Color RingTint { get; init; }
        public bool BurstSpawned { get; set; }
    }

    private readonly List<ShootingStarSpec> _stars = new();
    private readonly Vector3[] _trailPoints = new Vector3[TrailSamples];

    private float _scale;
    private Vector3 _skyCenter;
    private int _impactWaveCounter;

    private MeshInstance3D? _nebulaSkySeal;
    private MeshInstance3D? _nebulaOuterRing;
    private MeshInstance3D? _groundMark;
    private CpuParticles3D? _skyGlitter;
    private CpuParticles3D? _ambientStardust;
    private OmniLight3D? _cosmicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _skyCenter = Context.TargetPos + Vector3.Up * (3.6f * _scale);
        _impactWaveCounter = 0;

        SetupSkyNebula();
        SetupShootingStars();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.30f, -2.2f);

        CpuParticles3D galaxyFlash = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.78f,
            speedMin: 2.0f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: StarGoldPalette.Core,
            endColor: StarCyanPalette.Primary,
            gravity: new Vector3(0.0f, -0.45f, 0.0f),
            spread: 160.0f,
            starSprite: true,
            additive: true);
        galaxyFlash.Position = Context.TargetPos + new Vector3(0.0f, 0.55f * _scale, 0.0f);
        AddChild(galaxyFlash);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSkyNebula(t);
        UpdateShootingStars(t, dt);
        UpdateParticlesAndLight(t);
    }

    private void SetupSkyNebula()
    {
        _nebulaSkySeal = VfxPrimitives.CreateRuneSeal(
            3.2f * _scale,
            StarCyanPalette,
            starPoints: 8,
            spinSpeed: 0.95f,
            emission: 3.0f);
        _nebulaSkySeal.Position = _skyCenter;
        AddChild(_nebulaSkySeal);

        _nebulaOuterRing = VfxPrimitives.CreateShockRing(
            2.9f * _scale,
            3.5f * _scale,
            StarGoldPalette,
            emission: 3.1f);
        _nebulaOuterRing.Position = _skyCenter - new Vector3(0.0f, 0.06f * _scale, 0.0f);
        AddChild(_nebulaOuterRing);

        _groundMark = VfxPrimitives.CreateGroundMark(2.6f * _scale, StarCyanPalette, patternType: 5, emission: 2.1f);
        _groundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_groundMark);
    }

    private void SetupShootingStars()
    {
        _stars.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        ArrayMesh fourPointFlareMesh = CreateFourPointStarMesh(0.46f * _scale, 0.14f * _scale);
        // Consistent ~25 deg diagonal incoming direction for parallel starfall waves
        Vector3 parallelSkyDir = new Vector3(-0.415f, 1.0f, -0.220f).Normalized();

        for (int i = 0; i < StarCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? StarGoldPalette : StarCyanPalette;

            Vector3 baseTile = impactPoints[i % impactPoints.Count];
            float scatterAngle = VfxKit.Hash(i, 19, 7) * Mathf.Tau;
            float scatterR = (impactPoints.Count > 1 ? 0.34f : 1.45f) * VfxKit.Hash(i, 37, 11) * _scale;
            Vector3 endPos = baseTile + new Vector3(
                Mathf.Cos(scatterAngle) * scatterR,
                0.06f,
                Mathf.Sin(scatterAngle) * scatterR);

            float skyHeight = (3.4f + 0.5f * VfxKit.Hash(i, 89, 13)) * _scale;
            Vector3 startPos = endPos + parallelSkyDir * (skyHeight / parallelSkyDir.Y);
            Vector3 controlPos = startPos.Lerp(endPos, 0.48f) + Vector3.Up * (0.14f * _scale);

            Material crystalMat = VfxPrimitives.CreateCrystalMaterial(pal, alpha: 0.96f, emission: 2.6f);
            MeshInstance3D starMesh = new()
            {
                Mesh = fourPointFlareMesh,
                MaterialOverride = crystalMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            VfxPrimitives.SetShaderParam(starMesh, "tip_glow", 1.25f);
            AddChild(starMesh);

            MeshInstance3D coreOrb = VfxPrimitives.CreateEnergySphere(0.15f * _scale, pal, emission: 3.4f, displaceAmp: 0.03f);
            coreOrb.Visible = false;
            AddChild(coreOrb);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 3.2f, jitterAmp: 0.035f);
            ribbon.Visible = false;
            AddChild(ribbon);

            MeshInstance3D impactRing = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.46f * _scale, pal, emission: 3.2f);
            impactRing.Position = endPos + new Vector3(0.0f, 0.03f, 0.0f);
            impactRing.Visible = false;
            AddChild(impactRing);

            // Dense simultaneous waves (4-5 stars in flight together right across ImpactTime = 0.95s)
            int wave = i / 5; // 0 (5 stars), 1 (5 stars), 2 (4 stars)
            int inWave = i % 5;
            float startTime = 0.48f + wave * 0.28f + inWave * 0.032f;
            _stars.Add(new ShootingStarSpec
            {
                StarMesh = starMesh,
                CoreOrb = coreOrb,
                TrailRibbon = ribbon,
                ImpactRing = impactRing,
                StartPos = startPos,
                ControlPos = controlPos,
                EndPos = endPos,
                StartTime = startTime,
                StarImpactTime = startTime + StarFlightDuration,
                RingTint = i % 2 == 0 ? StarGoldPalette.Primary : StarCyanPalette.Primary
            });
        }
    }

    private void SetupParticlesAndLight()
    {
        _skyGlitter = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.72f,
            speedMin: 0.6f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.21f * _scale,
            startColor: StarGoldPalette.Core,
            endColor: StarCyanPalette.Primary,
            gravity: new Vector3(0.0f, -0.35f, 0.0f),
            direction: Vector3.Down,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _skyGlitter.Position = _skyCenter;
        _skyGlitter.Emitting = false;
        AddChild(_skyGlitter);

        _ambientStardust = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.88f,
            speedMin: 0.4f * _scale,
            speedMax: 1.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: StarCyanPalette.Core,
            endColor: StarGoldPalette.Primary,
            gravity: new Vector3(0.0f, -0.4f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _ambientStardust.Position = Context.TargetPos + new Vector3(0.0f, 1.2f * _scale, 0.0f);
        _ambientStardust.Emitting = false;
        AddChild(_ambientStardust);

        _cosmicLight = VfxPrimitives.CreateDynamicLight(StarCyanPalette.LightColor, energy: 0.0f, range: 12.5f * _scale);
        _cosmicLight.Position = Context.TargetPos + new Vector3(0.0f, 1.8f * _scale, 0.0f);
        AddChild(_cosmicLight);
    }

    private void UpdateSkyNebula(float t)
    {
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float close = 1.0f - VfxKit.SmoothStep(1.75f, 2.38f, t);
        float alpha = open * close;

        if (_nebulaSkySeal is not null)
        {
            _nebulaSkySeal.Visible = alpha > 0.01f;
            _nebulaSkySeal.Scale = Vector3.One * Mathf.Lerp(0.42f, 1.0f, open);
            _nebulaSkySeal.Rotation = new Vector3(0.0f, t * 0.72f, 0.0f);

            Color primary = new(StarCyanPalette.Primary.R, StarCyanPalette.Primary.G, StarCyanPalette.Primary.B, alpha);
            VfxPrimitives.SetShaderParam(_nebulaSkySeal, "progress", open);
            VfxPrimitives.SetShaderParam(_nebulaSkySeal, "primary_color", primary);
            VfxPrimitives.SetShaderParam(_nebulaSkySeal, "emission_strength", 3.0f * alpha);
        }

        if (_nebulaOuterRing is not null)
        {
            _nebulaOuterRing.Visible = alpha > 0.01f;
            _nebulaOuterRing.Scale = Vector3.One * (Mathf.Lerp(0.50f, 1.0f, open) + 0.05f * Mathf.Sin(t * 7.5f));
            _nebulaOuterRing.Rotation = new Vector3(0.0f, -t * 1.1f, 0.0f);
            ApplyShockRingAlpha(_nebulaOuterRing, StarGoldPalette.Primary, alpha * 0.85f, 3.1f);
        }

        if (_groundMark is not null)
        {
            float groundIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f) / 0.45f));
            float groundOut = 1.0f - VfxKit.SmoothStep(1.90f, Duration, t);
            _groundMark.Visible = t >= 0.12f && groundOut > 0.01f;
            VfxPrimitives.SetShaderParam(_groundMark, "progress", groundIn);
            VfxPrimitives.SetShaderParam(_groundMark, "fade", groundOut * 0.88f);
        }
    }

    private void UpdateShootingStars(float t, float dt)
    {
        for (int i = 0; i < _stars.Count; i++)
        {
            ShootingStarSpec s = _stars[i];
            if (t < s.StartTime)
            {
                s.StarMesh.Visible = false;
                s.CoreOrb.Visible = false;
                s.TrailRibbon.Visible = false;
                s.ImpactRing.Visible = false;
                continue;
            }

            float flightU = VfxKit.Clamp01((t - s.StartTime) / StarFlightDuration);
            float easeFlight = VfxKit.EaseInCubic(flightU) * 0.35f + flightU * 0.65f;
            bool inFlight = t < s.StarImpactTime;

            // Star core & faceted crystal during flight
            if (inFlight)
            {
                Vector3 headPos = VfxKit.BezierQuad(s.StartPos, s.ControlPos, s.EndPos, easeFlight);
                Vector3 lookAheadPos = VfxKit.BezierQuad(s.StartPos, s.ControlPos, s.EndPos, Mathf.Min(1.0f, easeFlight + 0.05f));
                Vector3 dir = (lookAheadPos - headPos).LengthSquared() > 1e-6f
                    ? (lookAheadPos - headPos).Normalized()
                    : Vector3.Down;

                s.StarMesh.Visible = true;
                Basis starBasis = BuildAlignedBasis(dir) * new Basis(Vector3.Up, t * 14.0f + i);
                s.StarMesh.Transform = new Transform3D(starBasis, headPos);

                s.CoreOrb.Visible = true;
                s.CoreOrb.Position = headPos;
                s.CoreOrb.Scale = Vector3.One * (0.95f + 0.25f * Mathf.Sin(t * 28.0f + i));
            }
            else
            {
                s.StarMesh.Visible = false;
                s.CoreOrb.Visible = false;
            }

            // Sweeping trail ribbon: short 0.12s post-impact tail linger to avoid overlapping clutter
            float tailU = VfxKit.Clamp01((t - (s.StartTime + 0.06f)) / (StarFlightDuration + 0.06f));
            float trailFade = 1.0f - VfxKit.SmoothStep(s.StarImpactTime, s.StarImpactTime + 0.12f, t);

            if (t >= s.StarImpactTime + 0.12f || trailFade <= 0.01f || easeFlight - tailU < 0.015f)
            {
                s.TrailRibbon.Visible = false;
            }
            else
            {
                s.TrailRibbon.Visible = true;
                for (int p = 0; p < TrailSamples; p++)
                {
                    float frac = p / (float)(TrailSamples - 1);
                    float u = Mathf.Lerp(tailU, easeFlight, frac);
                    _trailPoints[p] = VfxKit.BezierQuad(s.StartPos, s.ControlPos, s.EndPos, u);
                }

                VfxPrimitives.UpdateRibbon(
                    s.TrailRibbon,
                    _trailPoints,
                    0.05f * _scale * trailFade,
                    0.34f * _scale * trailFade);
                VfxPrimitives.SetShaderParam(s.TrailRibbon, "alpha_scale", trailFade);
            }

            // Impact starburst shock ring & particle burst
            if (t >= s.StarImpactTime)
            {
                if (dt > 0.0f && !s.BurstSpawned)
                {
                    s.BurstSpawned = true;
                    SpawnStarImpactBurst(s.EndPos, i);
                }

                float ringAge = t - s.StarImpactTime;
                float ringU = VfxKit.Clamp01(ringAge / 0.48f);
                float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
                float ringScale = Mathf.Lerp(0.35f, 2.35f, VfxKit.EaseOutCubic(ringU));

                s.ImpactRing.Visible = ringAlpha > 0.01f;
                s.ImpactRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyShockRingAlpha(s.ImpactRing, s.RingTint, ringAlpha, 3.6f);
            }
            else
            {
                s.ImpactRing.Visible = false;
            }
        }
    }

    private void SpawnStarImpactBurst(Vector3 pos, int starIndex)
    {
        VfxPalette pal = starIndex % 2 == 0 ? StarGoldPalette : StarCyanPalette;
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.56f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: pal.Core,
            endColor: pal.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 135.0f,
            starSprite: true,
            additive: true);
        burst.Position = pos + new Vector3(0.0f, 0.14f * _scale, 0.0f);
        AddChild(burst);

        _impactWaveCounter++;
        if (_impactWaveCounter % 3 == 1)
        {
            Context.Feel?.Shake(0.16f, 0.14f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_skyGlitter is not null)
        {
            _skyGlitter.Emitting = t >= 0.05f && t < 1.80f;
        }

        if (_ambientStardust is not null)
        {
            _ambientStardust.Emitting = t >= 0.85f && t < 2.25f;
        }

        if (_cosmicLight is not null)
        {
            float baseGlow = VfxKit.Span(t, 0.05f, 2.25f, 0.28f) * 2.6f;
            float wavePulse = t >= 0.75f && t <= 1.90f
                ? (0.5f + 0.5f * Mathf.Sin((t - 0.75f) * 26.0f)) * 3.4f
                : 0.0f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f) * 4.5f;
            float endFade = 1.0f - VfxKit.SmoothStep(1.90f, Duration, t);

            _cosmicLight.LightEnergy = (baseGlow + wavePulse + impactSpike) * endFade;
            _cosmicLight.LightColor = Mathf.Sin(t * 9.0f) > 0.0f
                ? StarGoldPalette.LightColor
                : StarCyanPalette.LightColor;
        }
    }

    private static ArrayMesh CreateFourPointStarMesh(float rayLength, float coreWidth)
    {
        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3[] tips =
        {
            new(rayLength, 0.0f, 0.0f),
            new(-rayLength, 0.0f, 0.0f),
            new(0.0f, rayLength, 0.0f),
            new(0.0f, -rayLength, 0.0f),
            new(0.0f, 0.0f, rayLength * 0.72f),
            new(0.0f, 0.0f, -rayLength * 0.72f)
        };

        float w = coreWidth * 0.55f;
        Vector3 px = new(w, 0.0f, 0.0f);
        Vector3 nx = new(-w, 0.0f, 0.0f);
        Vector3 py = new(0.0f, w, 0.0f);
        Vector3 ny = new(0.0f, -w, 0.0f);
        Vector3 pz = new(0.0f, 0.0f, w);
        Vector3 nz = new(0.0f, 0.0f, -w);

        AddStarPyramid(st, tips[0], py, pz, ny, nz);
        AddStarPyramid(st, tips[1], py, nz, ny, pz);
        AddStarPyramid(st, tips[2], pz, px, nz, nx);
        AddStarPyramid(st, tips[3], pz, nx, nz, px);
        AddStarPyramid(st, tips[4], px, py, nx, ny);
        AddStarPyramid(st, tips[5], px, ny, nx, py);

        return st.Commit();
    }

    private static void AddStarPyramid(SurfaceTool st, Vector3 tip, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        AddStarTri(st, a, b, tip);
        AddStarTri(st, b, c, tip);
        AddStarTri(st, c, d, tip);
        AddStarTri(st, d, a, tip);
    }

    private static void AddStarTri(SurfaceTool st, Vector3 v0, Vector3 v1, Vector3 v2)
    {
        Vector3 n = (v1 - v0).Cross(v2 - v0).Normalized();
        st.SetNormal(n);
        st.SetUV(new Vector2(0.0f, 0.0f));
        st.AddVertex(v0);
        st.SetNormal(n);
        st.SetUV(new Vector2(0.5f, 0.0f));
        st.AddVertex(v1);
        st.SetNormal(n);
        st.SetUV(new Vector2(0.5f, 1.0f));
        st.AddVertex(v2);
    }

    private static Basis BuildAlignedBasis(Vector3 upAxis)
    {
        Vector3 y = upAxis.Normalized();
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Forward)) > 0.94f ? Vector3.Right : Vector3.Forward;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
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
