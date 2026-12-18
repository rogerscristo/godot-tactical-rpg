using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Naruto Shippuden VFX — Pain's Chibaku Tensei (Planetary Devastation):
/// Phase 1 (0.0-0.55s): A small terrifying pitch-black gravity sphere (mix-blended pure black core with
/// pale violet-white thin Fresnel rim) ascends from CasterPos up to TargetPos + Vector3.Up * 3.8f.
/// Phase 2 (0.55-1.55s): 16 jagged earth & basalt boulders rip violently up from the tiles around TargetPos
/// (leaving cracked earth decals patternType = 2) and spiral rapidly upward, slamming together around the
/// black core into a colossal jagged orbiting rock planetoid (radius ~ 1.6f) glowing with orange-violet
/// gravitational seams (ImpactTime = 1.45s).
/// Phase 3 (1.55-2.85s): Planetoid pulses violently with crushing violet shock rings then cracks and shatters
/// into falling rubble and billowing dust.
/// </summary>
[VfxSpell("chibaku_tensei")]
public partial class ChibakuTenseiVfx : VfxBaseEffect
{
    private const int BoulderCount = 16;
    private const int GroundCrackCount = 6;
    private const int PulseRingCount = 4;

    private const float AscentEnd = 0.55f;
    private const float RockLockStart = 1.32f;
    private const float ShatterTime = 2.08f;

    private static readonly VfxPalette SingularityRimPalette = new(
        Core: new Color(0.95f, 0.90f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.52f, 1.00f, 1.0f),
        Secondary: new Color(0.02f, 0.01f, 0.04f, 1.0f),
        DarkAccent: new Color(0.01f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(0.74f, 0.56f, 1.00f, 1.0f));

    private static readonly VfxPalette BasaltSeamPalette = new(
        Core: new Color(1.00f, 0.48f, 0.14f, 1.0f),
        Primary: new Color(0.68f, 0.28f, 0.96f, 1.0f),
        Secondary: new Color(0.14f, 0.11f, 0.13f, 1.0f),
        DarkAccent: new Color(0.06f, 0.05f, 0.06f, 1.0f),
        LightColor: new Color(0.86f, 0.42f, 0.96f, 1.0f));

    private static readonly VfxPalette GravitySeamCorePalette = new(
        Core: new Color(1.00f, 0.62f, 0.22f, 1.0f),
        Primary: new Color(0.82f, 0.34f, 0.98f, 1.0f),
        Secondary: new Color(0.45f, 0.10f, 0.28f, 1.0f),
        DarkAccent: new Color(0.06f, 0.02f, 0.10f, 1.0f),
        LightColor: new Color(0.92f, 0.46f, 0.88f, 1.0f));

    private static readonly VfxPalette VioletShockPalette = new(
        Core: new Color(0.96f, 0.86f, 1.00f, 1.0f),
        Primary: new Color(0.64f, 0.28f, 0.98f, 1.0f),
        Secondary: new Color(0.28f, 0.08f, 0.56f, 1.0f),
        DarkAccent: new Color(0.05f, 0.02f, 0.12f, 1.0f),
        LightColor: new Color(0.76f, 0.42f, 1.00f, 1.0f));

    private static readonly VfxPalette CrackedEarthPalette = new(
        Core: new Color(0.92f, 0.44f, 0.16f, 1.0f),
        Primary: new Color(0.64f, 0.32f, 0.88f, 1.0f),
        Secondary: new Color(0.26f, 0.18f, 0.14f, 1.0f),
        DarkAccent: new Color(0.09f, 0.07f, 0.06f, 1.0f),
        LightColor: new Color(0.86f, 0.48f, 0.96f, 1.0f));

    private sealed class BoulderSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Material Material { get; init; }
        public required Vector3 GroundStart { get; init; }
        public required Vector3 OrbitDir { get; init; }
        public required Vector3 ShatterVel { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinSpeed { get; init; }
        public required float RipDelay { get; init; }
        public required float OrbitRadius { get; init; }
        public required float SpiralTurns { get; init; }
        public required float BaseScale { get; init; }
    }

    private sealed class GroundCrackSpec
    {
        public required MeshInstance3D Mark { get; init; }
        public required float Delay { get; init; }
    }

    private readonly List<BoulderSpec> _boulders = new();
    private readonly List<GroundCrackSpec> _groundCracks = new();
    private readonly MeshInstance3D[] _pulseRings = new MeshInstance3D[PulseRingCount];
    private readonly StandardMaterial3D?[] _pulseRingMats = new StandardMaterial3D?[PulseRingCount];
    private readonly Basis[] _pulseRingRotations = new Basis[PulseRingCount];

    private float _scale;
    private Vector3 _casterOrbStart;
    private Vector3 _skyApex;
    private bool _shatterBurstSpawned;

    private MeshInstance3D? _blackCoreSphere;
    private MeshInstance3D? _fresnelRimSphere;
    private MeshInstance3D? _planetoidSeamSphere;
    private MeshInstance3D? _centerGroundCrack;
    private MeshInstance3D? _impactShockRing;
    private StandardMaterial3D? _impactShockMat;
    private CpuParticles3D? _inwardDustParticles;
    private OmniLight3D? _gravityLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.85f;
        ImpactTime = 1.45f;
        _shatterBurstSpawned = false;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterOrbStart = Context.CasterPos + Vector3.Up * (1.15f * _scale);
        _skyApex = Context.TargetPos + Vector3.Up * (3.8f * _scale);

        SetupSingularitySphere();
        SetupCrackedGroundDecals();
        SetupBasaltBoulders();
        SetupShockRingsAndAtmosphere();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.0f);

        // Gravitational slam shockwave burst when boulders lock into the 1.6m planetoid
        CpuParticles3D lockBurst = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.72f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: new Color(1.00f, 0.56f, 0.20f, 0.95f),
            endColor: new Color(0.62f, 0.24f, 0.96f, 0.0f),
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        lockBurst.Position = _skyApex;
        AddChild(lockBurst);

        // Ground dust upheaval burst around TargetPos
        CpuParticles3D groundDust = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.95f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.72f * _scale,
            startColor: new Color(0.38f, 0.32f, 0.28f, 0.78f),
            endColor: new Color(0.18f, 0.15f, 0.14f, 0.0f),
            gravity: new Vector3(0.0f, 0.55f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        groundDust.Position = Context.TargetPos + Vector3.Up * (0.30f * _scale);
        AddChild(groundDust);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= ShatterTime && !_shatterBurstSpawned)
        {
            _shatterBurstSpawned = true;
            SpawnPlanetoidShatterBurst();
        }
        else if (t < ShatterTime)
        {
            _shatterBurstSpawned = false;
        }

        UpdateSingularitySphere(t);
        UpdateCrackedGroundDecals(t);
        UpdateBasaltBoulders(t);
        UpdateShockRingsAndAtmosphere(t);
    }

    private void SetupSingularitySphere()
    {
        // Pure pitch-black core (mix-blended opaque black sphere)
        SphereMesh coreMesh = new()
        {
            Radius = 0.42f * _scale,
            Height = 0.84f * _scale,
            RadialSegments = 24,
            Rings = 16
        };
        StandardMaterial3D blackMat = new()
        {
            AlbedoColor = new Color(0.01f, 0.01f, 0.02f, 1.0f),
            EmissionEnabled = false,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Disabled,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.OpaqueOnly
        };
        _blackCoreSphere = new MeshInstance3D
        {
            Mesh = coreMesh,
            MaterialOverride = blackMat,
            Position = _casterOrbStart,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_blackCoreSphere);

        // Pale violet-white thin Fresnel rim shell wrapping the pitch-black singularity
        _fresnelRimSphere = VfxPrimitives.CreateEnergySphere(
            0.47f * _scale,
            SingularityRimPalette,
            emission: 1.85f,
            displaceAmp: 0.012f * _scale);
        _fresnelRimSphere.Position = _casterOrbStart;
        VfxPrimitives.SetShaderParam(_fresnelRimSphere, "fresnel_power", 4.4f);
        VfxPrimitives.SetShaderParam(_fresnelRimSphere, "noise_scale", 3.0f);
        VfxPrimitives.SetShaderParam(_fresnelRimSphere, "scroll_speed", new Vector2(0.8f, -1.6f));
        VfxPrimitives.SetShaderParam(_fresnelRimSphere, "alpha_scale", 0.92f);
        AddChild(_fresnelRimSphere);

        // Internal orange-violet gravitational seam core inside the assembled rock planetoid
        _planetoidSeamSphere = VfxPrimitives.CreateEnergySphere(
            1.38f * _scale,
            GravitySeamCorePalette,
            emission: 1.75f,
            displaceAmp: 0.055f * _scale);
        _planetoidSeamSphere.Position = _skyApex;
        _planetoidSeamSphere.Visible = false;
        VfxPrimitives.SetShaderParam(_planetoidSeamSphere, "fresnel_power", 1.85f);
        VfxPrimitives.SetShaderParam(_planetoidSeamSphere, "noise_scale", 6.5f);
        AddChild(_planetoidSeamSphere);
    }

    private void SetupCrackedGroundDecals()
    {
        _centerGroundCrack = VfxPrimitives.CreateGroundMark(
            3.4f * _scale,
            CrackedEarthPalette,
            patternType: 2,
            emission: 1.75f);
        _centerGroundCrack.Position = Context.TargetPos + new Vector3(0.0f, 0.044f, 0.0f);
        _centerGroundCrack.Visible = false;
        AddChild(_centerGroundCrack);

        _groundCracks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < GroundCrackCount; i++)
        {
            Vector3 pos;
            if (points.Count > 1 && i < points.Count)
            {
                pos = points[i];
            }
            else
            {
                float angle = (i / (float)GroundCrackCount) * Mathf.Tau + 0.35f;
                float r = (1.65f + 1.35f * VfxKit.Hash(i, 11, 29)) * _scale;
                pos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, 0.0f, Mathf.Sin(angle) * r);
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                1.35f * _scale,
                CrackedEarthPalette,
                patternType: 2,
                emission: 1.55f);
            mark.Position = pos + new Vector3(0.0f, 0.042f + i * 0.001f, 0.0f);
            mark.Visible = false;
            AddChild(mark);

            _groundCracks.Add(new GroundCrackSpec
            {
                Mark = mark,
                Delay = 0.04f * i
            });
        }
    }

    private void SetupBasaltBoulders()
    {
        _boulders.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        const float goldenAngle = 2.39996323f;

        for (int i = 0; i < BoulderCount; i++)
        {
            float sizeScale = 0.82f + 0.44f * VfxKit.Hash(i, 7, 43);
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(0.46f * _scale, seed: i + 1);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(BasaltSeamPalette, alpha: 1.0f, emission: 1.45f);
            if (rockMat is ShaderMaterial rockSm)
            {
                rockSm.SetShaderParameter("tip_glow", 0.0f);
                rockSm.SetShaderParameter("roughness_val", 0.86f);
                rockSm.SetShaderParameter("metallic_val", 0.06f);
            }

            MeshInstance3D rockNode = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(rockNode);

            // Ground rip origin around TargetPos / AoE tiles
            float ringAngle = (i / (float)BoulderCount) * Mathf.Tau + 0.25f * VfxKit.Hash(i, 3, 19);
            float groundDist = (1.35f + 2.55f * VfxKit.Hash(i, 13, 31)) * _scale;
            Vector3 groundStart = Context.TargetPos + new Vector3(Mathf.Cos(ringAngle) * groundDist, -0.15f * _scale, Mathf.Sin(ringAngle) * groundDist);
            if (points.Count > 1)
            {
                Vector3 tilePos = points[i % points.Count];
                groundStart = groundStart.Lerp(tilePos + new Vector3(0.0f, -0.15f * _scale, 0.0f), 0.45f);
            }

            // Fibonacci sphere direction for balanced 1.6m planetoid shell
            float y = 1.0f - (i + 0.5f) / BoulderCount * 2.0f;
            float rSlice = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - y * y));
            float theta = goldenAngle * i;
            Vector3 orbitDir = new Vector3(Mathf.Cos(theta) * rSlice, y, Mathf.Sin(theta) * rSlice).Normalized();

            Vector3 horizOut = new Vector3(orbitDir.X, 0.0f, orbitDir.Z);
            if (horizOut.LengthSquared() < 0.04f)
            {
                horizOut = new Vector3(Mathf.Cos(ringAngle), 0.0f, Mathf.Sin(ringAngle));
            }
            Vector3 shatterVel = (horizOut.Normalized() * (3.2f + 2.6f * VfxKit.Hash(i, 41, 7))
                + Vector3.Up * (1.2f + 1.4f * orbitDir.Y)) * _scale;

            Vector3 spinAxis = new Vector3(
                VfxKit.Hash(i, 2, 5) - 0.5f,
                VfxKit.Hash(i, 8, 13) - 0.5f,
                VfxKit.Hash(i, 21, 34) - 0.5f).Normalized();
            if (spinAxis.LengthSquared() < 0.01f)
            {
                spinAxis = Vector3.Up;
            }

            _boulders.Add(new BoulderSpec
            {
                Mesh = rockNode,
                Material = rockMat,
                GroundStart = groundStart,
                OrbitDir = orbitDir,
                ShatterVel = shatterVel,
                SpinAxis = spinAxis,
                SpinSpeed = 2.6f + 3.4f * VfxKit.Hash(i, 9, 27),
                RipDelay = (i % 8) * 0.04f,
                OrbitRadius = (1.16f + 0.16f * VfxKit.Hash(i, 61, 11)) * _scale,
                SpiralTurns = 1.15f + 0.55f * VfxKit.Hash(i, 71, 3),
                BaseScale = sizeScale
            });
        }
    }

    private void SetupShockRingsAndAtmosphere()
    {
        _impactShockRing = VfxPrimitives.CreateShockRing(0.85f * _scale, 1.55f * _scale, VioletShockPalette, emission: 1.75f);
        _impactShockRing.Position = _skyApex;
        _impactShockRing.Visible = false;
        _impactShockMat = _impactShockRing.MaterialOverride as StandardMaterial3D;
        AddChild(_impactShockRing);

        for (int i = 0; i < PulseRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.95f * _scale, 1.45f * _scale, VioletShockPalette, emission: 1.70f);
            ring.Position = _skyApex;
            ring.Visible = false;
            AddChild(ring);
            _pulseRings[i] = ring;
            _pulseRingMats[i] = ring.MaterialOverride as StandardMaterial3D;
            _pulseRingRotations[i] = Basis.Identity
                .Rotated(Vector3.Right, (i - 1.5f) * 0.44f)
                .Rotated(Vector3.Forward, (i % 2 == 0 ? 1.0f : -1.0f) * 0.36f);
        }

        _inwardDustParticles = VfxPrimitives.CreateContinuousParticles(
            count: 40,
            lifetime: 0.65f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: new Color(0.86f, 0.76f, 1.00f, 0.85f),
            endColor: new Color(0.55f, 0.24f, 0.90f, 0.0f),
            gravity: new Vector3(0.0f, 2.2f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: true,
            additive: true);
        _inwardDustParticles.Position = Context.TargetPos + Vector3.Up * (0.6f * _scale);
        _inwardDustParticles.Emitting = false;
        AddChild(_inwardDustParticles);

        _gravityLight = VfxPrimitives.CreateDynamicLight(VioletShockPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _gravityLight.Position = _skyApex;
        AddChild(_gravityLight);
    }

    private void UpdateSingularitySphere(float t)
    {
        float ascendU = VfxKit.EaseInOutSine(VfxKit.Clamp01(t / AscentEnd));
        Vector3 orbPos = VfxKit.ArcPoint(_casterOrbStart, _skyApex, 0.65f * _scale, ascendU);

        float growthU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.85f));
        float shatterFade = 1.0f - VfxKit.SmoothStep(ShatterTime, ShatterTime + 0.32f, t);
        float coreScale = (0.55f + 0.55f * growthU) * shatterFade;
        bool coreVisible = shatterFade > 0.01f;

        if (_blackCoreSphere is not null)
        {
            _blackCoreSphere.Visible = coreVisible;
            _blackCoreSphere.Position = orbPos;
            _blackCoreSphere.Scale = Vector3.One * coreScale;
        }

        if (_fresnelRimSphere is not null)
        {
            _fresnelRimSphere.Visible = coreVisible;
            _fresnelRimSphere.Position = orbPos;
            float pulse = 1.0f + 0.08f * Mathf.Sin(t * 16.0f);
            _fresnelRimSphere.Scale = Vector3.One * coreScale * pulse;
            VfxPrimitives.SetShaderParam(_fresnelRimSphere, "alpha_scale", 0.92f * shatterFade);
        }

        if (_planetoidSeamSphere is not null)
        {
            float assembleU = VfxKit.SmoothStep(1.18f, ImpactTime, t);
            float explodeFade = 1.0f - VfxKit.SmoothStep(ShatterTime, ShatterTime + 0.25f, t);
            float seamVis = assembleU * explodeFade;
            _planetoidSeamSphere.Visible = seamVis > 0.01f;
            if (_planetoidSeamSphere.Visible)
            {
                float seamPulse = 1.0f + 0.06f * Mathf.Sin(t * 18.0f);
                float preShatterFlare = 1.0f + 0.22f * VfxKit.SmoothStep(1.85f, ShatterTime, t);
                _planetoidSeamSphere.Position = _skyApex;
                _planetoidSeamSphere.Scale = Vector3.One * (0.68f + 0.32f * assembleU) * seamPulse;
                _planetoidSeamSphere.Rotation = new Vector3(t * 0.35f, t * 0.72f, 0.0f);
                VfxPrimitives.SetShaderParam(_planetoidSeamSphere, "emission_strength", 1.72f * preShatterFlare);
                VfxPrimitives.SetShaderParam(_planetoidSeamSphere, "alpha_scale", 0.90f * seamVis);
            }
        }
    }

    private void UpdateCrackedGroundDecals(float t)
    {
        float fadeOut = 1.0f - VfxKit.SmoothStep(2.25f, Duration, t);
        if (_centerGroundCrack is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.55f) / 0.45f));
            _centerGroundCrack.Visible = prog > 0.01f && fadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_centerGroundCrack, "progress", prog);
            VfxPrimitives.SetShaderParam(_centerGroundCrack, "fade", fadeOut);
        }

        for (int i = 0; i < _groundCracks.Count; i++)
        {
            GroundCrackSpec spec = _groundCracks[i];
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.56f - spec.Delay) / 0.35f));
            spec.Mark.Visible = prog > 0.01f && fadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(spec.Mark, "progress", prog);
            VfxPrimitives.SetShaderParam(spec.Mark, "fade", fadeOut * 0.92f);
        }
    }

    private void UpdateBasaltBoulders(float t)
    {
        if (t < AscentEnd)
        {
            for (int i = 0; i < _boulders.Count; i++)
            {
                _boulders[i].Mesh.Visible = false;
            }
            return;
        }

        Basis planetoidSpin = Basis.Identity
            .Rotated(Vector3.Up, (t - RockLockStart) * 0.72f)
            .Rotated(Vector3.Right, Mathf.Sin(t * 0.9f) * 0.14f);

        for (int i = 0; i < _boulders.Count; i++)
        {
            BoulderSpec spec = _boulders[i];
            float ripStart = AscentEnd + spec.RipDelay;
            if (t < ripStart)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            Vector3 lockedTarget = _skyApex + (planetoidSpin * spec.OrbitDir) * spec.OrbitRadius;

            if (t < ShatterTime)
            {
                spec.Mesh.Visible = true;
                float gatherSpan = Mathf.Max(0.25f, ImpactTime - ripStart);
                float gatherU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - ripStart) / gatherSpan));

                Vector3 pos;
                if (gatherU < 1.0f)
                {
                    // Helical inward pull from cracked earth toward the sky planetoid
                    Vector3 linear = spec.GroundStart.Lerp(lockedTarget, gatherU);
                    Vector3 offset = linear - _skyApex;
                    float swirlAngle = (1.0f - gatherU) * Mathf.Tau * spec.SpiralTurns;
                    Basis swirlRot = new(Vector3.Up, swirlAngle);
                    Vector3 swirled = _skyApex + swirlRot * offset;
                    swirled.Y += Mathf.Sin(gatherU * Mathf.Pi) * (0.45f * _scale);
                    pos = swirled;
                }
                else
                {
                    // Locked into colossal jagged orbiting rock planetoid with pre-shatter tremor
                    float tremor = VfxKit.SmoothStep(1.85f, ShatterTime, t) * 0.08f * _scale;
                    Vector3 jitter = new Vector3(
                        Mathf.Sin(t * 42.0f + i),
                        Mathf.Cos(t * 37.0f + i * 2.1f),
                        Mathf.Sin(t * 46.0f + i * 1.3f)) * tremor;
                    pos = lockedTarget + jitter;
                }

                float scalePop = VfxKit.EaseOutBack(VfxKit.Clamp01((t - ripStart) / 0.22f));
                spec.Mesh.Position = pos;
                spec.Mesh.Scale = Vector3.One * (spec.BaseScale * scalePop);
                spec.Mesh.Basis = new Basis(spec.SpinAxis, t * spec.SpinSpeed);

                if (spec.Material is ShaderMaterial sm)
                {
                    float seamHeat = 1.40f + 0.50f * VfxKit.SmoothStep(1.30f, ShatterTime, t);
                    sm.SetShaderParameter("emission_strength", seamHeat);
                    sm.SetShaderParameter("dissolve", 0.0f);
                }
            }
            else
            {
                // Phase 3 shatter: boulders blast outward and fall onto the ground as rubble
                float fallAge = t - ShatterTime;
                float fadeU = VfxKit.Clamp01((t - 2.48f) / (Duration - 2.48f));
                spec.Mesh.Visible = fadeU < 0.99f;
                if (!spec.Mesh.Visible)
                {
                    continue;
                }

                Vector3 fallPos = lockedTarget
                    + spec.ShatterVel * fallAge
                    + new Vector3(0.0f, -6.4f * _scale * fallAge * fallAge, 0.0f);
                float floorY = Context.TargetPos.Y + 0.22f * _scale * spec.BaseScale;
                if (fallPos.Y < floorY)
                {
                    fallPos.Y = floorY;
                }

                spec.Mesh.Position = fallPos;
                spec.Mesh.Scale = Vector3.One * (spec.BaseScale * (1.0f - 0.35f * fadeU));
                spec.Mesh.Basis = new Basis(spec.SpinAxis, t * spec.SpinSpeed * 1.6f);

                if (spec.Material is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("dissolve", fadeU * 0.95f);
                }
            }
        }
    }

    private void UpdateShockRingsAndAtmosphere(float t)
    {
        if (_impactShockRing is not null)
        {
            float ringU = VfxKit.Clamp01((t - ImpactTime) / 0.50f);
            bool active = t >= ImpactTime && ringU < 1.0f;
            _impactShockRing.Visible = active;
            if (active)
            {
                float s = Mathf.Lerp(0.95f, 3.6f, VfxKit.EaseOutCubic(ringU));
                _impactShockRing.Scale = new Vector3(s, 1.0f, s);
                if (_impactShockMat is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.25f, 1.0f, ringU);
                    _impactShockMat.AlbedoColor = new Color(VioletShockPalette.Primary.R, VioletShockPalette.Primary.G, VioletShockPalette.Primary.B, a);
                    _impactShockMat.EmissionEnergyMultiplier = 1.75f * a;
                }
            }
        }

        for (int i = 0; i < PulseRingCount; i++)
        {
            float trigger = 1.56f + i * 0.14f;
            float ringU = VfxKit.Clamp01((t - trigger) / 0.44f);
            bool active = t >= trigger && ringU < 1.0f;
            _pulseRings[i].Visible = active;
            if (active)
            {
                float s = Mathf.Lerp(1.1f, 3.4f, VfxKit.EaseOutCubic(ringU));
                _pulseRings[i].Basis = _pulseRingRotations[i] * Basis.FromScale(new Vector3(s, 1.0f, s));
                if (_pulseRingMats[i] is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.22f, 1.0f, ringU);
                    _pulseRingMats[i]!.AlbedoColor = new Color(VioletShockPalette.Primary.R, VioletShockPalette.Primary.G, VioletShockPalette.Primary.B, a);
                    _pulseRingMats[i]!.EmissionEnergyMultiplier = 1.70f * a;
                }
            }
        }

        if (_inwardDustParticles is not null)
        {
            _inwardDustParticles.Emitting = t >= AscentEnd && t < ImpactTime + 0.05f;
        }

        if (_gravityLight is not null)
        {
            _gravityLight.Position = t < AscentEnd
                ? VfxKit.ArcPoint(_casterOrbStart, _skyApex, 0.65f * _scale, VfxKit.EaseInOutSine(t / AscentEnd))
                : _skyApex;
            float build = VfxKit.Span(t, 0.05f, 2.55f, 0.30f) * 1.45f;
            float impactFlash = VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f) * 2.1f;
            float shatterFlash = VfxKit.Bell(t - ShatterTime, 0.04f, 0.42f) * 2.6f;
            _gravityLight.LightEnergy = build + impactFlash + shatterFlash;
        }
    }

    private void SpawnPlanetoidShatterBurst()
    {
        Context.Feel?.Shake(0.36f, 0.28f);

        // Dense falling earthen dust plume (mix-blended)
        CpuParticles3D shatterDust = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.90f,
            speedMin: 2.2f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.38f * _scale,
            scaleMax: 0.85f * _scale,
            startColor: new Color(0.34f, 0.28f, 0.26f, 0.82f),
            endColor: new Color(0.14f, 0.12f, 0.12f, 0.0f),
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            spread: 180.0f,
            starSprite: false,
            additive: false);
        shatterDust.Position = _skyApex;
        AddChild(shatterDust);

        // Violent violet-orange rubble & gravity core sparks
        CpuParticles3D shatterSparks = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.82f,
            speedMin: 3.0f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: new Color(1.00f, 0.56f, 0.22f, 0.95f),
            endColor: new Color(0.64f, 0.24f, 0.96f, 0.0f),
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        shatterSparks.Position = _skyApex;
        AddChild(shatterSparks);
    }
}
