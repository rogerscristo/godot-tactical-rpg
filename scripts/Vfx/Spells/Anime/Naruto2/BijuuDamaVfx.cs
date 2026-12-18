using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Tailed Beast Bomb (Bijuu Dama) VFX:
/// spirals swarms of blazing crimson-red and electric-blue chakra motes and ribbons inward into a
/// hyper-dense obsidian-purple core rimmed with blinding magenta-white plasma, rockets the orb
/// with trailing shock cones into the target for a cataclysmic mushroom detonation (colossal
/// magenta-violet hemisphere, mushroom stem and cap, quadruple shockwave rings, scorched crater,
/// and fiery violet fallout), then dissolves skyward into embers.
/// </summary>
[VfxSpell("bijuu_dama")]
public partial class BijuuDamaVfx : VfxBaseEffect
{
    private const int SpiralRibbonCount = 8;
    private const int SpiralSamples = 14;
    private const int MoteSphereCount = 12;
    private const int TrailConeCount = 3;
    private const int ShockRingCount = 4;

    private static readonly VfxPalette PositiveBluePalette = new(
        Core: new Color(0.94f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.14f, 0.64f, 1.00f, 1.0f),
        Secondary: new Color(0.04f, 0.24f, 0.88f, 1.0f),
        DarkAccent: new Color(0.02f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.38f, 0.78f, 1.00f, 1.0f));

    private static readonly VfxPalette NegativeCrimsonPalette = new(
        Core: new Color(1.00f, 0.92f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.14f, 0.22f, 1.0f),
        Secondary: new Color(0.58f, 0.02f, 0.14f, 1.0f),
        DarkAccent: new Color(0.18f, 0.02f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.28f, 0.34f, 1.0f));

    private static readonly VfxPalette BijuuPlasmaPalette = new(
        Core: new Color(1.00f, 0.94f, 1.00f, 1.0f),
        Primary: new Color(0.90f, 0.18f, 1.00f, 1.0f),
        Secondary: new Color(0.38f, 0.04f, 0.62f, 1.0f),
        DarkAccent: new Color(0.05f, 0.01f, 0.09f, 1.0f),
        LightColor: new Color(0.94f, 0.36f, 1.00f, 1.0f));

    private static readonly VfxPalette DetonationMagentaPalette = new(
        Core: new Color(0.96f, 0.34f, 0.68f, 1.0f),
        Primary: new Color(0.68f, 0.06f, 0.38f, 1.0f),
        Secondary: new Color(0.22f, 0.02f, 0.34f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.08f, 1.0f),
        LightColor: new Color(0.84f, 0.18f, 0.52f, 1.0f));

    private static readonly Color VoidIndigoColor = new(0.03f, 0.01f, 0.08f, 1.0f);

    private readonly MeshInstance3D[] _spiralRibbons = new MeshInstance3D[SpiralRibbonCount];
    private readonly MeshInstance3D[] _moteSpheres = new MeshInstance3D[MoteSphereCount];
    private readonly MeshInstance3D[] _trailCones = new MeshInstance3D[TrailConeCount];
    private readonly MeshInstance3D[] _shockRings = new MeshInstance3D[ShockRingCount];
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[SpiralSamples];
    private readonly Vector3[] _beamTailBuffer = new Vector3[SpiralSamples];

    private float _scale;
    private Vector3 _chargePos;
    private Vector3 _impactCenter;
    private Vector3 _flightDir;
    private Basis _flightBasis;

    private MeshInstance3D? _obsidianCore;
    private StandardMaterial3D? _obsidianCoreMat;
    private MeshInstance3D? _plasmaRimSphere;
    private MeshInstance3D? _beamTailRibbon;

    private MeshInstance3D? _mushroomDome;
    private MeshInstance3D? _mushroomInnerFlash;
    private StandardMaterial3D? _mushroomVoidMat;
    private MeshInstance3D? _mushroomStem;
    private MeshInstance3D? _mushroomCap;
    private MeshInstance3D? _scorchedCrater;

    private CpuParticles3D? _crimsonIntake;
    private CpuParticles3D? _blueIntake;
    private CpuParticles3D? _skywardEmbers;
    private OmniLight3D? _orbLight;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.8f;
        ImpactTime = 1.35f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _chargePos = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        _impactCenter = Context.TargetPos + Vector3.Up * (0.45f * _scale);

        Vector3 rawFlight = _impactCenter - _chargePos;
        if (rawFlight.LengthSquared() < 0.12f * _scale * _scale)
        {
            // Self-target fallback: elevate slightly and slam downward
            _chargePos = Context.CasterPos + Vector3.Up * (2.6f * _scale);
            rawFlight = _impactCenter - _chargePos;
        }

        _flightDir = rawFlight.Normalized();
        Vector3 refVec = Mathf.Abs(_flightDir.Dot(Vector3.Up)) > 0.92f ? Vector3.Forward : Vector3.Up;
        Vector3 right = _flightDir.Cross(refVec).Normalized();
        Vector3 up = right.Cross(_flightDir).Normalized();
        _flightBasis = new Basis(right, _flightDir, up);

        SetupCompressionOrbAndSpirals();
        SetupProjectileTrail();
        SetupMushroomDetonation();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.62f, 0.48f, -3.6f);

        // Blinding magenta-white star spark detonation
        CpuParticles3D blastSparks = VfxPrimitives.CreateParticleBurst(
            count: 84,
            lifetime: 0.92f,
            speedMin: 3.8f * _scale,
            speedMax: 10.2f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.32f * _scale,
            startColor: DetonationMagentaPalette.Core,
            endColor: BijuuPlasmaPalette.Primary,
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        blastSparks.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(blastSparks);

        // Fiery violet-crimson mushroom fallout plumes
        CpuParticles3D violetPlume = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 1.05f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.62f * _scale,
            startColor: DetonationMagentaPalette.Primary,
            endColor: BijuuPlasmaPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 135.0f,
            starSprite: false,
            additive: true);
        violetPlume.Position = Context.TargetPos + Vector3.Up * (0.40f * _scale);
        AddChild(violetPlume);

        // Secondary bursts across AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileBurst = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.68f,
                speedMin: 1.6f * _scale,
                speedMax: 4.4f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.24f * _scale,
                startColor: BijuuPlasmaPalette.Core,
                endColor: NegativeCrimsonPalette.Primary,
                gravity: new Vector3(0.0f, -1.5f, 0.0f),
                spread: 125.0f,
                starSprite: true,
                additive: true);
            tileBurst.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tileBurst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateChargeAndFlight(t);
        UpdateSpiralIntake(t);
        UpdateMushroomDetonation(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupCompressionOrbAndSpirals()
    {
        // Dense obsidian-purple core (mix-blended for stark pitch-violet silhouette)
        float coreR = 0.52f * _scale;
        _obsidianCoreMat = VfxPrimitives.CreateEmissiveMaterial(new Color(0.05f, 0.01f, 0.10f, 1.0f), 0.35f, additive: false, unshaded: true);
        _obsidianCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = coreR,
                Height = coreR * 2.0f,
                RadialSegments = 26,
                Rings = 16
            },
            MaterialOverride = _obsidianCoreMat,
            Position = _chargePos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_obsidianCore);

        // Blinding magenta-white plasma rim around the obsidian core
        _plasmaRimSphere = VfxPrimitives.CreateEnergySphere(coreR * 1.24f, BijuuPlasmaPalette, emission: 3.4f, displaceAmp: 0.08f * _scale);
        _plasmaRimSphere.Position = _chargePos;
        VfxPrimitives.SetShaderParam(_plasmaRimSphere, "fresnel_power", 2.15f);
        VfxPrimitives.SetShaderParam(_plasmaRimSphere, "scroll_speed", new Vector2(1.1f, -2.6f));
        AddChild(_plasmaRimSphere);

        // 8 spiraling positive-blue & negative-crimson intake ribbons
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? NegativeCrimsonPalette : PositiveBluePalette;
            MeshInstance3D rib = VfxPrimitives.CreateDynamicRibbon(pal, emission: 3.5f, jitterAmp: 0.05f);
            AddChild(rib);
            _spiralRibbons[i] = rib;
        }

        // 12 deterministic crimson-red and electric-blue chakra mote spheres spiraling inward
        SphereMesh moteMesh = new()
        {
            Radius = 0.11f * _scale,
            Height = 0.22f * _scale,
            RadialSegments = 10,
            Rings = 6
        };
        for (int i = 0; i < MoteSphereCount; i++)
        {
            bool isCrimson = (i % 2 == 0);
            Color moteCol = isCrimson ? NegativeCrimsonPalette.Primary : PositiveBluePalette.Primary;
            MeshInstance3D mote = new()
            {
                Mesh = moteMesh,
                MaterialOverride = VfxPrimitives.CreateEmissiveMaterial(moteCol, 3.6f, additive: true, unshaded: true),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(mote);
            _moteSpheres[i] = mote;
        }
    }

    private void SetupProjectileTrail()
    {
        _beamTailRibbon = VfxPrimitives.CreateDynamicRibbon(BijuuPlasmaPalette, emission: 4.0f, jitterAmp: 0.07f);
        _beamTailRibbon.Visible = false;
        AddChild(_beamTailRibbon);

        for (int i = 0; i < TrailConeCount; i++)
        {
            VfxPalette pal = (i == 0) ? BijuuPlasmaPalette : (i == 1 ? NegativeCrimsonPalette : PositiveBluePalette);
            MeshInstance3D cone = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.18f * _scale,
                bottomRadius: (0.72f + i * 0.24f) * _scale,
                height: (0.75f + i * 0.25f) * _scale,
                pal,
                emission: 3.2f,
                scroll: new Vector2(0.0f, -3.5f));
            cone.Visible = false;
            AddChild(cone);
            _trailCones[i] = cone;
        }
    }

    private void SetupMushroomDetonation()
    {
        // High-Fresnel hollow-center dark-crimson/violet outer dome (unit radius scaled up to 4.2f)
        _mushroomDome = VfxPrimitives.CreateEnergySphere(1.0f, DetonationMagentaPalette, emission: 2.0f, displaceAmp: 0.12f);
        _mushroomDome.Position = Context.TargetPos;
        _mushroomDome.Visible = false;
        VfxPrimitives.SetShaderParam(_mushroomDome, "fresnel_power", 2.8f);
        VfxPrimitives.SetShaderParam(_mushroomDome, "hollow_center", 0.85f);
        AddChild(_mushroomDome);

        // Expanding pitch-black/deep-indigo void hemisphere inside the dome
        _mushroomVoidMat = VfxPrimitives.CreateDarkCoreMaterial(VoidIndigoColor, DetonationMagentaPalette.Primary, alpha: 0.96f);
        _mushroomVoidMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _mushroomInnerFlash = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 1.0f,
                Height = 2.0f,
                RadialSegments = 32,
                Rings = 18
            },
            MaterialOverride = _mushroomVoidMat,
            Position = Context.TargetPos,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_mushroomInnerFlash);

        // Towering dark Tailed Beast mushroom stem cylinder + wide mushroom cap
        _mushroomStem = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.95f * _scale,
            bottomRadius: 1.35f * _scale,
            height: 5.2f * _scale,
            DetonationMagentaPalette,
            emission: 2.2f,
            scroll: new Vector2(0.4f, -3.0f));
        _mushroomStem.Position = Context.TargetPos + Vector3.Up * (2.6f * _scale);
        _mushroomStem.Visible = false;
        AddChild(_mushroomStem);

        _mushroomCap = VfxPrimitives.CreateEnergySphere(1.0f, DetonationMagentaPalette, emission: 2.2f, displaceAmp: 0.14f);
        _mushroomCap.Position = Context.TargetPos + Vector3.Up * (4.8f * _scale);
        VfxPrimitives.SetShaderParam(_mushroomCap, "fresnel_power", 2.2f);
        _mushroomCap.Visible = false;
        AddChild(_mushroomCap);

        // Quadruple expanding shockwave rings
        for (int i = 0; i < ShockRingCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? DetonationMagentaPalette : BijuuPlasmaPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.96f * _scale, pal, emission: 3.8f - i * 0.2f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.07f + i * 0.025f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockRings[i] = ring;
        }

        _aoeRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aRing = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.44f * _scale, BijuuPlasmaPalette, emission: 2.9f);
            aRing.Position = points[i] + new Vector3(0.0f, 0.065f, 0.0f);
            aRing.Visible = false;
            AddChild(aRing);
            _aoeRings.Add(aRing);
        }

        // Scorched crater ground mark
        _scorchedCrater = VfxPrimitives.CreateGroundMark(4.0f * _scale, BijuuPlasmaPalette, patternType: 0, emission: 2.6f);
        _scorchedCrater.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchedCrater.Visible = false;
        AddChild(_scorchedCrater);
    }

    private void SetupParticlesAndLights()
    {
        _crimsonIntake = CreateIntakeParticles(NegativeCrimsonPalette.Primary, NegativeCrimsonPalette.Secondary);
        _blueIntake = CreateIntakeParticles(PositiveBluePalette.Primary, PositiveBluePalette.Secondary);

        _skywardEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 52,
            lifetime: 1.15f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: DetonationMagentaPalette.Core,
            endColor: BijuuPlasmaPalette.Primary,
            gravity: new Vector3(0.0f, 2.6f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _skywardEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _skywardEmbers.EmissionRingRadius = 3.2f * _scale;
        _skywardEmbers.EmissionRingInnerRadius = 0.4f * _scale;
        _skywardEmbers.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        _skywardEmbers.Emitting = false;
        AddChild(_skywardEmbers);

        _orbLight = VfxPrimitives.CreateDynamicLight(BijuuPlasmaPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _orbLight.Position = _chargePos;
        AddChild(_orbLight);

        _detonationLight = VfxPrimitives.CreateDynamicLight(DetonationMagentaPalette.LightColor, energy: 0.0f, range: 15.0f * _scale);
        _detonationLight.Position = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        AddChild(_detonationLight);
    }

    private CpuParticles3D CreateIntakeParticles(Color startColor, Color endColor)
    {
        CpuParticles3D particles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.55f,
            speedMin: 1.4f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: startColor,
            endColor: endColor,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        particles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        particles.EmissionSphereRadius = 1.85f * _scale;
        particles.Position = _chargePos;
        AddChild(particles);
        return particles;
    }

    private void UpdateChargeAndFlight(float t)
    {
        if (_obsidianCore is null || _plasmaRimSphere is null)
        {
            return;
        }

        if (t > ImpactTime + 0.06f)
        {
            _obsidianCore.Visible = false;
            _plasmaRimSphere.Visible = false;
            SetTrailVisible(false);
            return;
        }

        Vector3 orbPos;
        float orbScale;

        if (t < 0.90f)
        {
            // Phase 1: Swell up then compress violently at 0.72 -> 0.90s
            orbPos = _chargePos;
            if (t < 0.70f)
            {
                float swell = VfxKit.EaseOutCubic(t / 0.70f);
                orbScale = Mathf.Lerp(0.18f, 1.25f, swell);
            }
            else
            {
                float pinch = VfxKit.EaseInCubic((t - 0.70f) / 0.20f);
                orbScale = Mathf.Lerp(1.25f, 0.72f, pinch);
            }

            SetTrailVisible(false);
        }
        else if (t < ImpactTime)
        {
            // Phase 2 flight: Rockets to TargetPos from 0.90s to ImpactTime (1.35s)
            float flightU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.90f) / (ImpactTime - 0.90f)));
            orbPos = _chargePos.Lerp(_impactCenter, flightU);
            orbScale = Mathf.Lerp(0.76f, 1.18f, flightU);

            UpdateFlightTrail(orbPos, flightU);
        }
        else
        {
            // Strictly hide flight trail cones & tail at t >= ImpactTime
            orbPos = _impactCenter;
            orbScale = 1.18f;
            SetTrailVisible(false);
        }

        _obsidianCore.Visible = true;
        _obsidianCore.Position = orbPos;
        _obsidianCore.Scale = Vector3.One * orbScale;

        _plasmaRimSphere.Visible = true;
        _plasmaRimSphere.Position = orbPos;
        _plasmaRimSphere.Scale = Vector3.One * (orbScale * (1.0f + 0.08f * Mathf.Sin(t * 32.0f)));
        VfxPrimitives.SetShaderParam(_plasmaRimSphere, "alpha_scale", 0.94f);
    }

    private void UpdateFlightTrail(Vector3 orbPos, float flightU)
    {
        if (_beamTailRibbon is not null)
        {
            _beamTailRibbon.Visible = true;
            Vector3 tailStart = _chargePos.Lerp(orbPos, Mathf.Max(0.0f, flightU - 0.45f));
            for (int s = 0; s < SpiralSamples; s++)
            {
                float u = s / (float)(SpiralSamples - 1);
                _beamTailBuffer[s] = tailStart.Lerp(orbPos, u);
            }

            VfxPrimitives.SetShaderParam(_beamTailRibbon, "alpha_scale", 0.95f);
            VfxPrimitives.UpdateRibbon(_beamTailRibbon, _beamTailBuffer, 0.22f * _scale, 0.75f * _scale);
        }

        for (int i = 0; i < TrailConeCount; i++)
        {
            MeshInstance3D cone = _trailCones[i];
            cone.Visible = true;
            float offsetBack = (0.35f + i * 0.48f) * _scale;
            cone.Position = orbPos - _flightDir * offsetBack;
            cone.Basis = _flightBasis.Scaled(Vector3.One * Mathf.Lerp(0.75f, 1.25f, flightU));
            VfxPrimitives.SetShaderParam(cone, "alpha_scale", 0.80f - i * 0.14f);
        }
    }

    private void SetTrailVisible(bool visible)
    {
        if (_beamTailRibbon is not null)
        {
            _beamTailRibbon.Visible = visible;
        }

        for (int i = 0; i < TrailConeCount; i++)
        {
            _trailCones[i].Visible = visible;
        }
    }

    private void UpdateSpiralIntake(float t)
    {
        float intakeFade = 1.0f - VfxKit.SmoothStep(0.78f, 0.95f, t);
        if (intakeFade <= 0.01f)
        {
            for (int i = 0; i < SpiralRibbonCount; i++)
            {
                _spiralRibbons[i].Visible = false;
            }
            for (int i = 0; i < MoteSphereCount; i++)
            {
                _moteSpheres[i].Visible = false;
            }
            return;
        }

        float inwardU = VfxKit.Clamp01(t / 0.90f);
        float outerRadius = Mathf.Lerp(2.75f, 0.52f, VfxKit.EaseInCubic(inwardU)) * _scale;

        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            MeshInstance3D rib = _spiralRibbons[i];
            rib.Visible = true;

            float baseAngle = (i / (float)SpiralRibbonCount) * Mathf.Tau + t * 5.8f;
            float elevSign = (i % 2 == 0) ? 1.0f : -1.0f;
            float elevAmp = (0.55f + (i % 3) * 0.35f) * _scale * (1.0f - 0.65f * inwardU);

            for (int s = 0; s < SpiralSamples; s++)
            {
                float frac = s / (float)(SpiralSamples - 1);
                float r = Mathf.Lerp(outerRadius, 0.25f * _scale, frac);
                float theta = baseAngle + frac * 2.15f;
                float yOff = Mathf.Sin(frac * Mathf.Pi + i) * elevAmp * elevSign;
                _ribbonBuffer[s] = _chargePos + new Vector3(Mathf.Cos(theta) * r, yOff, Mathf.Sin(theta) * r);
            }

            VfxPrimitives.SetShaderParam(rib, "alpha_scale", 0.92f * intakeFade);
            VfxPrimitives.UpdateRibbon(rib, _ribbonBuffer, 0.04f * _scale * intakeFade, 0.16f * _scale * intakeFade);
        }

        for (int i = 0; i < MoteSphereCount; i++)
        {
            MeshInstance3D mote = _moteSpheres[i];
            mote.Visible = true;
            float phase = (i / (float)MoteSphereCount) * Mathf.Tau;
            float speed = 6.2f + (i % 3) * 1.4f;
            float theta = phase + t * speed;
            float orbitFrac = Mathf.PosMod(inwardU + VfxKit.Hash(i, 7, 13), 1.0f);
            float r = Mathf.Lerp(2.4f, 0.35f, orbitFrac) * _scale;
            float yOff = Mathf.Sin(theta * 1.5f + i) * 0.85f * _scale * (1.0f - orbitFrac * 0.7f);

            mote.Position = _chargePos + new Vector3(Mathf.Cos(theta) * r, yOff, Mathf.Sin(theta) * r);
            mote.Scale = Vector3.One * (intakeFade * Mathf.Lerp(1.1f, 0.55f, orbitFrac));
        }
    }

    private void UpdateMushroomDetonation(float t)
    {
        float age = t - ImpactTime;
        if (age < 0.0f)
        {
            if (_mushroomDome is not null) _mushroomDome.Visible = false;
            if (_mushroomInnerFlash is not null) _mushroomInnerFlash.Visible = false;
            if (_mushroomStem is not null) _mushroomStem.Visible = false;
            if (_mushroomCap is not null) _mushroomCap.Visible = false;
            if (_scorchedCrater is not null) _scorchedCrater.Visible = false;
            for (int i = 0; i < ShockRingCount; i++) _shockRings[i].Visible = false;
            for (int i = 0; i < _aoeRings.Count; i++) _aoeRings[i].Visible = false;
            return;
        }

        float fade = 1.0f - VfxKit.SmoothStep(2.05f, 2.76f, t);

        // High-Fresnel hollow-center dark-crimson/violet hemisphere expanding to radius -> 4.2f
        float domeU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.55f));
        float domeRadius = Mathf.Lerp(0.65f, 4.2f, domeU) * _scale;
        if (_mushroomDome is not null)
        {
            float dissolve = VfxKit.SmoothStep(1.95f, 2.76f, t);
            _mushroomDome.Visible = fade > 0.01f;
            _mushroomDome.Scale = new Vector3(domeRadius, domeRadius * 0.78f, domeRadius);
            VfxPrimitives.SetShaderParam(_mushroomDome, "alpha_scale", 0.92f * fade);
            VfxPrimitives.SetShaderParam(_mushroomDome, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_mushroomDome, "emission_strength", 2.0f);
        }

        // Expanding pitch-black/deep-indigo void hemisphere inside _mushroomDome
        if (_mushroomInnerFlash is not null && _mushroomVoidMat is not null)
        {
            float voidRadius = domeRadius * 0.86f;
            _mushroomInnerFlash.Visible = fade > 0.01f;
            _mushroomInnerFlash.Scale = new Vector3(voidRadius, voidRadius * 0.76f, voidRadius);
            _mushroomVoidMat.AlbedoColor = new Color(VoidIndigoColor.R, VoidIndigoColor.G, VoidIndigoColor.B, 0.96f * fade);
        }

        // Towering mushroom stem + immediate mushroom cap (0.16s rise at age >= 0.0f)
        if (_mushroomStem is not null)
        {
            float stemRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.20f));
            float stemSwell = Mathf.Lerp(0.65f, 1.15f, VfxKit.Clamp01(age / 0.85f));
            float stemDissolve = VfxKit.SmoothStep(2.00f, 2.75f, t);
            _mushroomStem.Visible = fade > 0.01f;
            _mushroomStem.Scale = new Vector3(stemSwell, stemRise, stemSwell);
            _mushroomStem.Position = Context.TargetPos + Vector3.Up * (2.6f * _scale * stemRise);
            VfxPrimitives.SetShaderParam(_mushroomStem, "alpha_scale", 0.86f * fade);
            VfxPrimitives.SetShaderParam(_mushroomStem, "dissolve", stemDissolve);
        }

        if (_mushroomCap is not null)
        {
            float capRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
            float capOpen = VfxKit.EaseOutBack(VfxKit.Clamp01(age / 0.28f));
            float capLift = Mathf.Lerp(1.65f, 4.85f, capRise) * _scale;
            float capRadius = Mathf.Lerp(0.75f, 2.95f, capOpen) * _scale;
            float capDissolve = VfxKit.SmoothStep(2.05f, 2.78f, t);
            _mushroomCap.Visible = fade > 0.01f;
            _mushroomCap.Position = Context.TargetPos + Vector3.Up * capLift;
            _mushroomCap.Scale = new Vector3(capRadius * 1.18f, capRadius * 0.56f, capRadius * 1.18f);
            VfxPrimitives.SetShaderParam(_mushroomCap, "alpha_scale", 0.90f * fade);
            VfxPrimitives.SetShaderParam(_mushroomCap, "dissolve", capDissolve);
        }

        // Scorched crater
        if (_scorchedCrater is not null)
        {
            float cIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.25f));
            _scorchedCrater.Visible = fade > 0.01f;
            _scorchedCrater.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.05f, cIn);
            VfxPrimitives.SetShaderParam(_scorchedCrater, "progress", cIn);
            VfxPrimitives.SetShaderParam(_scorchedCrater, "fade", fade);
        }

        // Quadruple expanding shockwave rings
        for (int i = 0; i < ShockRingCount; i++)
        {
            MeshInstance3D ring = _shockRings[i];
            float rAge = age - i * 0.10f;
            float rDur = 0.78f + i * 0.06f;
            if (rAge < 0.0f || rAge > rDur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(rAge / rDur);
            float rFade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, rAge / rDur);
            ring.Visible = true;
            ring.Scale = Vector3.One * Mathf.Lerp(0.45f, 5.8f + i * 0.65f, u);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                Color c = (i % 2 == 0) ? DetonationMagentaPalette.Primary : BijuuPlasmaPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, rFade);
                mat.EmissionEnergyMultiplier = (3.8f - i * 0.2f) * rFade;
            }
        }

        // Secondary AoE rings
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            float aAge = age - 0.04f - (i % 4) * 0.04f;
            float aDur = 0.60f;
            MeshInstance3D aRing = _aoeRings[i];
            if (aAge < 0.0f || aAge > aDur)
            {
                aRing.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(aAge / aDur);
            float rFade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, aAge / aDur);
            aRing.Visible = true;
            aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.3f, u);
            if (aRing.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(BijuuPlasmaPalette.Primary.R, BijuuPlasmaPalette.Primary.G, BijuuPlasmaPalette.Primary.B, rFade);
                mat.EmissionEnergyMultiplier = 2.9f * rFade;
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        bool intakeActive = t >= 0.02f && t <= 0.85f;
        if (_crimsonIntake is not null) _crimsonIntake.Emitting = intakeActive;
        if (_blueIntake is not null) _blueIntake.Emitting = intakeActive;

        if (_skywardEmbers is not null)
        {
            _skywardEmbers.Emitting = t >= ImpactTime && t <= 2.45f;
        }

        if (_orbLight is not null)
        {
            if (t <= ImpactTime)
            {
                _orbLight.Position = _obsidianCore?.Position ?? _chargePos;
                _orbLight.LightEnergy = 4.2f * VfxKit.Clamp01(t / 0.35f);
            }
            else
            {
                _orbLight.LightEnergy = 0.0f;
            }
        }

        if (_detonationLight is not null)
        {
            float age = t - ImpactTime;
            _detonationLight.LightEnergy = age >= 0.0f ? 9.5f * VfxKit.Bell(age, 0.08f, 0.55f) : 0.0f;
        }
    }
}
