using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Alexander Summon — Divine Judgment VFX:
/// opens a giant 12-point golden celestial cathedral sky-fortress ring and locks 3 hovering
/// inverted crystalline fortress monoliths overhead, rains down 5 staggered golden-ivory
/// cathedral laser pillars onto affected tiles with sacred floor seals, golden halos, and
/// star-spark bursts, then ascends the monoliths as beams dissolve into descending golden starlight.
/// </summary>
[VfxSpell("alexander_divine_judgment")]
public partial class AlexanderDivineJudgmentVfx : VfxBaseEffect
{
    private const float SkyHeight = 3.85f;
    private const int MonolithCount = 3;
    private const int PillarCount = 5;

    private const float MonolithLockEnd = 0.85f;
    private const float BeamsStart = 0.85f;
    private const float BeamsFadeStart = 2.05f;

    private static readonly VfxPalette CelestialGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.84f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.22f, 1.0f),
        Secondary: new Color(0.76f, 0.44f, 0.06f, 1.0f),
        DarkAccent: new Color(0.24f, 0.13f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.50f, 1.0f));

    private static readonly VfxPalette SacredIvoryPalette = new(
        Core: new Color(1.00f, 0.99f, 0.92f, 1.0f),
        Primary: new Color(0.98f, 0.88f, 0.44f, 1.0f),
        Secondary: new Color(0.74f, 0.50f, 0.12f, 1.0f),
        DarkAccent: new Color(0.26f, 0.15f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.93f, 0.68f, 1.0f));

    private readonly FortressMonolith[] _monoliths = new FortressMonolith[MonolithCount];
    private readonly CathedralPillar[] _pillars = new CathedralPillar[PillarCount];

    private float _scale;
    private Vector3 _skyCenterPos;

    private MeshInstance3D? _skyCathedralRing;
    private MeshInstance3D? _skyInnerSeal;
    private MeshInstance3D? _centralFortressSpire;
    private Material? _centralSpireMat;
    private MeshInstance3D? _skyGearHalo;
    private Material? _skyGearMat;
    private MeshInstance3D? _targetFloorSeal;
    private CpuParticles3D? _descendingStarlight;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _groundLight;

    private sealed class FortressMonolith
    {
        public MeshInstance3D Spire = null!;
        public MeshInstance3D HaloRing = null!;
        public Material Material = null!;
        public Vector3 RadialOffset;
        public float BaseAngle;
    }

    private sealed class CathedralPillar
    {
        public Vector3 GroundPos;
        public float StartTime;
        public bool IsCenter;
        public MeshInstance3D OuterBeam = null!;
        public MeshInstance3D CoreFilament = null!;
        public MeshInstance3D FloorSeal = null!;
        public MeshInstance3D ScorchMark = null!;
        public MeshInstance3D HaloRing = null!;
        public bool ImpactBurstSpawned;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.75f;
        ImpactTime = 1.25f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _skyCenterPos = Context.TargetPos + Vector3.Up * (SkyHeight * _scale);

        SetupSkyCathedralAndMonoliths();
        SetupCathedralPillars();
        SetupStarlightAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.40f, -2.8f);

        CpuParticles3D mainBurst = VfxPrimitives.CreateParticleBurst(
            count: 56,
            lifetime: 0.78f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: SacredIvoryPalette.Core,
            endColor: CelestialGoldPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        mainBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(mainBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSkyCathedral(t);
        UpdateMonoliths(t);
        UpdateCathedralPillars(t);
        UpdateStarlightAndLights(t);
    }

    private void SetupSkyCathedralAndMonoliths()
    {
        // Giant golden celestial cathedral sky-fortress ring (starPoints = 12, radius = 3.2 at Y + 7.5)
        _skyCathedralRing = VfxPrimitives.CreateRuneSeal(3.2f * _scale, CelestialGoldPalette, starPoints: 12, spinSpeed: 0.75f, emission: 1.85f);
        _skyCathedralRing.Position = _skyCenterPos;
        VfxPrimitives.SetShaderParam(_skyCathedralRing, "ring_count", 4.0f);
        VfxPrimitives.SetShaderParam(_skyCathedralRing, "progress", 0.0f);
        AddChild(_skyCathedralRing);

        _skyInnerSeal = VfxPrimitives.CreateRuneSeal(1.95f * _scale, SacredIvoryPalette, starPoints: 6, spinSpeed: -1.10f, emission: 1.55f);
        _skyInnerSeal.Position = _skyCenterPos - Vector3.Up * (0.05f * _scale);
        VfxPrimitives.SetShaderParam(_skyInnerSeal, "progress", 0.0f);
        AddChild(_skyInnerSeal);

        _targetFloorSeal = VfxPrimitives.CreateRuneSeal(2.6f * _scale, CelestialGoldPalette, starPoints: 12, spinSpeed: -0.80f, emission: 1.10f);
        _targetFloorSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_targetFloorSeal, "progress", 0.0f);
        AddChild(_targetFloorSeal);

        // Central vertical fortress spire + clockwork mechanical halo at _skyCenterPos
        ArrayMesh centralSpireMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.42f * _scale, height: 1.55f * _scale, sides: 8);
        _centralSpireMat = VfxPrimitives.CreateCrystalMaterial(SacredIvoryPalette, alpha: 0.94f, emission: 1.35f);
        _centralFortressSpire = new MeshInstance3D
        {
            Mesh = centralSpireMesh,
            MaterialOverride = _centralSpireMat,
            Position = _skyCenterPos - Vector3.Up * (0.20f * _scale),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_centralFortressSpire);

        ArrayMesh gearMesh = VfxPrimitives.CreateGearMesh(1.35f * _scale, 0.90f * _scale, teeth: 12);
        _skyGearMat = VfxPrimitives.CreateCrystalMaterial(CelestialGoldPalette, alpha: 0.92f, emission: 1.35f);
        _skyGearHalo = new MeshInstance3D
        {
            Mesh = gearMesh,
            MaterialOverride = _skyGearMat,
            Position = _skyCenterPos + Vector3.Up * (0.04f * _scale),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_skyGearHalo);

        // 3 hovering golden crystalline fortress monoliths (inverted spires)
        ArrayMesh monolithMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.36f * _scale, height: 1.55f * _scale, sides: 6);
        for (int i = 0; i < MonolithCount; i++)
        {
            float angle = (i / (float)MonolithCount) * Mathf.Tau - Mathf.Pi * 0.5f;
            Vector3 radial = new(Mathf.Cos(angle) * 1.75f * _scale, 0.0f, Mathf.Sin(angle) * 1.75f * _scale);

            Material mat = VfxPrimitives.CreateCrystalMaterial(CelestialGoldPalette, alpha: 0.94f, emission: 1.55f);
            MeshInstance3D spire = new()
            {
                Mesh = monolithMesh,
                MaterialOverride = mat,
                Rotation = new Vector3(Mathf.Pi, angle, 0.0f), // Inverted pointing downward
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(spire);

            MeshInstance3D halo = VfxPrimitives.CreateShockRing(0.55f * _scale, 0.78f * _scale, SacredIvoryPalette, emission: 1.65f);
            halo.Visible = false;
            AddChild(halo);

            _monoliths[i] = new FortressMonolith
            {
                Spire = spire,
                HaloRing = halo,
                Material = mat,
                RadialOffset = radial,
                BaseAngle = angle
            };
        }
    }

    private void SetupCathedralPillars()
    {
        List<Vector3> targets = CollectFivePillarTargets();
        // Stagger 5 beams so the center pillar (index 2) hits right at ImpactTime = 1.25s
        float[] startTimes = { 0.88f, 1.04f, ImpactTime, 1.38f, 1.52f };
        float beamHeight = SkyHeight * _scale;

        for (int i = 0; i < PillarCount; i++)
        {
            Vector3 ground = targets[i];
            bool isCenter = i == 2;
            float outerTopR = (isCenter ? 0.34f : 0.22f) * _scale;
            float outerBotR = (isCenter ? 0.42f : 0.28f) * _scale;

            // Tasteful emission = 1.25f with hollow_center = 0.68f so rich golden-ivory hue never clips white
            MeshInstance3D outerBeam = VfxPrimitives.CreateEnergyCylinder(
                topRadius: outerTopR,
                bottomRadius: outerBotR,
                height: beamHeight,
                palette: CelestialGoldPalette,
                emission: 1.25f,
                scroll: new Vector2(0.18f, -3.4f));
            outerBeam.Position = ground + Vector3.Up * (beamHeight * 0.5f);
            VfxPrimitives.SetShaderParam(outerBeam, "hollow_center", 0.68f);
            outerBeam.Visible = false;
            AddChild(outerBeam);

            MeshInstance3D coreFilament = VfxPrimitives.CreateEnergyCylinder(
                topRadius: outerTopR * 0.36f,
                bottomRadius: outerBotR * 0.34f,
                height: beamHeight,
                palette: SacredIvoryPalette,
                emission: 1.25f,
                scroll: new Vector2(-0.12f, -4.5f));
            coreFilament.Position = ground + Vector3.Up * (beamHeight * 0.5f);
            VfxPrimitives.SetShaderParam(coreFilament, "hollow_center", 0.68f);
            coreFilament.Visible = false;
            AddChild(coreFilament);

            MeshInstance3D floorSeal = VfxPrimitives.CreateRuneSeal(
                radius: (isCenter ? 1.85f : 1.15f) * _scale,
                palette: isCenter ? CelestialGoldPalette : SacredIvoryPalette,
                starPoints: isCenter ? 8 : 6,
                spinSpeed: isCenter ? 1.25f : -1.1f,
                emission: 1.10f);
            floorSeal.Position = ground + new Vector3(0.0f, 0.065f, 0.0f);
            VfxPrimitives.SetShaderParam(floorSeal, "progress", 0.0f);
            floorSeal.Visible = false;
            AddChild(floorSeal);

            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(
                radius: (isCenter ? 2.15f : 1.25f) * _scale,
                palette: CelestialGoldPalette,
                patternType: 0,
                emission: 1.10f);
            scorch.Position = ground + new Vector3(0.0f, 0.045f, 0.0f);
            scorch.Visible = false;
            AddChild(scorch);

            MeshInstance3D halo = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.85f * _scale, SacredIvoryPalette, emission: 1.75f);
            halo.Position = ground + new Vector3(0.0f, 0.09f, 0.0f);
            halo.Visible = false;
            AddChild(halo);

            _pillars[i] = new CathedralPillar
            {
                GroundPos = ground,
                StartTime = startTimes[i],
                IsCenter = isCenter,
                OuterBeam = outerBeam,
                CoreFilament = coreFilament,
                FloorSeal = floorSeal,
                ScorchMark = scorch,
                HaloRing = halo,
                ImpactBurstSpawned = false
            };
        }
    }

    private void SetupStarlightAndLights()
    {
        _descendingStarlight = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 1.05f,
            speedMin: 0.6f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: SacredIvoryPalette.Core,
            endColor: CelestialGoldPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            direction: Vector3.Down,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _descendingStarlight.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _descendingStarlight.EmissionRingRadius = 2.8f * _scale;
        _descendingStarlight.EmissionRingInnerRadius = 0.25f * _scale;
        _descendingStarlight.Position = _skyCenterPos - Vector3.Up * (0.8f * _scale);
        _descendingStarlight.Emitting = false;
        AddChild(_descendingStarlight);

        _skyLight = VfxPrimitives.CreateDynamicLight(CelestialGoldPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _skyLight.Position = _skyCenterPos - Vector3.Up * (1.2f * _scale);
        AddChild(_skyLight);

        _groundLight = VfxPrimitives.CreateDynamicLight(SacredIvoryPalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _groundLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_groundLight);
    }

    private List<Vector3> CollectFivePillarTargets()
    {
        float minDist = 1.65f * _scale;
        List<Vector3> unique = new();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count && unique.Count < 4; i++)
        {
            Vector3 candidate = points[i];
            if (candidate.DistanceTo(Context.TargetPos) < minDist)
            {
                continue;
            }

            bool tooClose = false;
            for (int j = 0; j < unique.Count; j++)
            {
                if (unique[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                unique.Add(candidate);
            }
        }

        // Enforce symmetrical >= 1.65f * _scale outer spacing
        if (unique.Count < 4)
        {
            unique.Clear();
            float symDist = 1.90f * _scale;
            for (int k = 0; k < 4; k++)
            {
                float angle = (k / 4.0f) * Mathf.Tau + 0.785398f;
                unique.Add(Context.TargetPos + new Vector3(Mathf.Cos(angle) * symDist, 0.0f, Mathf.Sin(angle) * symDist));
            }
        }

        // Center pillar sits at index 2 (ImpactTime = 1.25s)
        return new List<Vector3>
        {
            unique[0],
            unique[1],
            Context.TargetPos,
            unique[2],
            unique[3]
        };
    }

    private void UpdateSkyCathedral(float t)
    {
        float skyEnv = VfxKit.Span(t, 0.0f, Duration, 0.25f);
        float openU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.55f));
        float closeFade = 1.0f - VfxKit.SmoothStep(BeamsFadeStart + 0.15f, Duration, t);
        float pulse = 1.0f + 0.15f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f);

        if (_skyCathedralRing is not null)
        {
            _skyCathedralRing.Visible = closeFade > 0.01f;
            if (_skyCathedralRing.Visible)
            {
                float s = Mathf.Lerp(0.35f, 1.0f, openU);
                _skyCathedralRing.Scale = new Vector3(s, 1.0f, s);
                _skyCathedralRing.Rotation = new Vector3(0.0f, t * 0.55f, 0.0f);
                VfxPrimitives.SetShaderParam(_skyCathedralRing, "progress", skyEnv * closeFade);
                VfxPrimitives.SetShaderParam(_skyCathedralRing, "emission_strength", 1.85f * pulse * closeFade);
                VfxPrimitives.SetShaderParam(_skyCathedralRing, "time_offset", t);
            }
        }

        if (_skyInnerSeal is not null)
        {
            _skyInnerSeal.Visible = closeFade > 0.01f;
            if (_skyInnerSeal.Visible)
            {
                float s = Mathf.Lerp(0.25f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.10f) / 0.45f)));
                _skyInnerSeal.Scale = new Vector3(s, 1.0f, s);
                _skyInnerSeal.Rotation = new Vector3(0.0f, -t * 0.90f, 0.0f);
                VfxPrimitives.SetShaderParam(_skyInnerSeal, "progress", skyEnv * closeFade);
                VfxPrimitives.SetShaderParam(_skyInnerSeal, "emission_strength", 1.55f * pulse * closeFade);
                VfxPrimitives.SetShaderParam(_skyInnerSeal, "time_offset", t);
            }
        }

        if (_targetFloorSeal is not null)
        {
            float floorEnv = VfxKit.Span(t, 0.18f, 2.35f, 0.25f);
            _targetFloorSeal.Visible = floorEnv > 0.01f;
            if (_targetFloorSeal.Visible)
            {
                float s = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.18f) / 0.45f)));
                _targetFloorSeal.Scale = new Vector3(s, 1.0f, s);
                _targetFloorSeal.Rotation = new Vector3(0.0f, -t * 0.65f, 0.0f);
                VfxPrimitives.SetShaderParam(_targetFloorSeal, "progress", floorEnv);
                VfxPrimitives.SetShaderParam(_targetFloorSeal, "emission_strength", 1.10f * floorEnv);
                VfxPrimitives.SetShaderParam(_targetFloorSeal, "time_offset", t);
            }
        }

        float spireDissolve = VfxKit.SmoothStep(BeamsFadeStart + 0.10f, Duration - 0.05f, t);
        float ascendY = VfxKit.EaseInCubic(VfxKit.SmoothStep(BeamsFadeStart, Duration - 0.05f, t)) * 1.8f * _scale;
        if (_centralFortressSpire is not null)
        {
            _centralFortressSpire.Visible = spireDissolve < 0.99f && openU > 0.01f;
            if (_centralFortressSpire.Visible)
            {
                _centralFortressSpire.Position = _skyCenterPos + Vector3.Up * (-0.20f * _scale + ascendY);
                _centralFortressSpire.Scale = Vector3.One * openU;
                _centralFortressSpire.Rotation = new Vector3(0.0f, t * 0.35f, 0.0f);
                if (_centralSpireMat is ShaderMaterial spireSm)
                {
                    spireSm.SetShaderParameter("alpha_val", 0.94f * (1.0f - spireDissolve));
                    spireSm.SetShaderParameter("dissolve", spireDissolve);
                    spireSm.SetShaderParameter("emission_strength", 1.35f * pulse * (1.0f - spireDissolve * 0.5f));
                }
            }
        }

        if (_skyGearHalo is not null)
        {
            _skyGearHalo.Visible = spireDissolve < 0.99f && openU > 0.01f;
            if (_skyGearHalo.Visible)
            {
                _skyGearHalo.Position = _skyCenterPos + Vector3.Up * (0.04f * _scale + ascendY);
                _skyGearHalo.Scale = Vector3.One * openU;
                _skyGearHalo.Rotation = new Vector3(0.0f, -t * 0.55f, 0.0f);
                if (_skyGearMat is ShaderMaterial gearSm)
                {
                    gearSm.SetShaderParameter("alpha_val", 0.92f * (1.0f - spireDissolve));
                    gearSm.SetShaderParameter("dissolve", spireDissolve);
                    gearSm.SetShaderParameter("emission_strength", 1.35f * pulse * (1.0f - spireDissolve * 0.5f));
                }
            }
        }
    }

    private void UpdateMonoliths(float t)
    {
        float emergeU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.08f) / 0.56f));
        float lockPulse = 1.0f + 0.12f * VfxKit.Bell(t - 0.68f, 0.03f, 0.14f);
        float ascendU = VfxKit.EaseInCubic(VfxKit.SmoothStep(BeamsFadeStart, Duration - 0.05f, t));
        float dissolve = VfxKit.SmoothStep(BeamsFadeStart + 0.10f, Duration - 0.05f, t);

        float baseY = SkyHeight * _scale;
        float currentY = Mathf.Lerp(baseY + 1.35f * _scale, baseY - 0.10f * _scale, emergeU) + ascendU * 2.1f * _scale;
        float orbitAngle = t * 0.32f;
        float cosO = Mathf.Cos(orbitAngle);
        float sinO = Mathf.Sin(orbitAngle);

        for (int i = 0; i < MonolithCount; i++)
        {
            FortressMonolith m = _monoliths[i];
            if (t < 0.06f || dissolve >= 0.99f)
            {
                m.Spire.Visible = false;
                m.HaloRing.Visible = false;
                continue;
            }

            Vector3 rotatedOffset = new(
                m.RadialOffset.X * cosO - m.RadialOffset.Z * sinO,
                0.0f,
                m.RadialOffset.X * sinO + m.RadialOffset.Z * cosO);
            Vector3 pos = Context.TargetPos + rotatedOffset + Vector3.Up * currentY;

            m.Spire.Visible = true;
            m.Spire.Position = pos;
            m.Spire.Rotation = new Vector3(Mathf.Pi, m.BaseAngle + orbitAngle, 0.0f);
            m.Spire.Scale = Vector3.One * (emergeU * lockPulse);

            if (m.Material is ShaderMaterial sm)
            {
                sm.SetShaderParameter("alpha_val", 0.94f * (1.0f - dissolve));
                sm.SetShaderParameter("dissolve", dissolve);
                sm.SetShaderParameter("emission_strength", 1.55f * lockPulse * (1.0f - dissolve * 0.5f));
            }

            float haloEnv = VfxKit.Span(t, 0.45f, 2.35f, 0.20f);
            m.HaloRing.Visible = haloEnv > 0.01f;
            if (m.HaloRing.Visible)
            {
                m.HaloRing.Position = pos - Vector3.Up * (0.65f * _scale);
                float hScale = Mathf.Lerp(0.55f, 1.15f, lockPulse - 1.0f + emergeU);
                m.HaloRing.Scale = new Vector3(hScale, 1.0f, hScale);
                ApplyShockRingAlpha(m.HaloRing, SacredIvoryPalette.Primary, haloEnv * 0.85f, 1.65f);
            }
        }
    }

    private void UpdateCathedralPillars(float t)
    {
        float beamHeight = SkyHeight * _scale;

        for (int i = 0; i < PillarCount; i++)
        {
            CathedralPillar p = _pillars[i];
            if (t < p.StartTime)
            {
                p.ImpactBurstSpawned = false;
                p.OuterBeam.Visible = false;
                p.CoreFilament.Visible = false;
                p.FloorSeal.Visible = false;
                p.ScorchMark.Visible = false;
                p.HaloRing.Visible = false;
                continue;
            }

            // Spawn a crisp star-spark burst once each staggered pillar hits its tile
            if (!p.ImpactBurstSpawned)
            {
                p.ImpactBurstSpawned = true;
                if (!p.IsCenter)
                {
                    CpuParticles3D tileBurst = VfxPrimitives.CreateParticleBurst(
                        count: 18,
                        lifetime: 0.65f,
                        speedMin: 1.8f * _scale,
                        speedMax: 4.5f * _scale,
                        scaleMin: 0.06f * _scale,
                        scaleMax: 0.16f * _scale,
                        startColor: SacredIvoryPalette.Core,
                        endColor: CelestialGoldPalette.Primary,
                        gravity: new Vector3(0.0f, -1.8f, 0.0f),
                        spread: 155.0f,
                        starSprite: true,
                        additive: true);
                    tileBurst.Position = p.GroundPos + Vector3.Up * (0.35f * _scale);
                    AddChild(tileBurst);
                }
            }

            float age = t - p.StartTime;
            float dropU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
            float fadeOut = 1.0f - VfxKit.SmoothStep(BeamsFadeStart + (i * 0.04f), Duration - 0.05f, t);

            // Beam descends swiftly from SkyHeight to ground
            float curH = beamHeight * dropU;
            float widthPulse = 1.0f + 0.16f * VfxKit.Bell(age - 0.12f, 0.03f, 0.25f);
            float widthShrink = Mathf.Lerp(1.0f, 0.12f, 1.0f - fadeOut);
            float radialS = widthPulse * widthShrink;

            bool showBeam = fadeOut > 0.01f;
            p.OuterBeam.Visible = showBeam;
            p.CoreFilament.Visible = showBeam;
            if (showBeam)
            {
                Vector3 beamPos = p.GroundPos + Vector3.Up * (beamHeight - curH * 0.5f);
                p.OuterBeam.Position = beamPos;
                p.OuterBeam.Scale = new Vector3(radialS, dropU, radialS);
                p.OuterBeam.Rotation = new Vector3(0.0f, t * 1.4f + i, 0.0f);
                VfxPrimitives.SetShaderParam(p.OuterBeam, "alpha_scale", 0.46f * fadeOut);
                VfxPrimitives.SetShaderParam(p.OuterBeam, "dissolve", (1.0f - fadeOut) * 0.85f);
                VfxPrimitives.SetShaderParam(p.OuterBeam, "time_offset", t);

                p.CoreFilament.Position = beamPos;
                p.CoreFilament.Scale = new Vector3(radialS, dropU, radialS);
                p.CoreFilament.Rotation = new Vector3(0.0f, -t * 2.1f - i, 0.0f);
                VfxPrimitives.SetShaderParam(p.CoreFilament, "alpha_scale", 0.36f * fadeOut);
                VfxPrimitives.SetShaderParam(p.CoreFilament, "dissolve", (1.0f - fadeOut) * 0.90f);
                VfxPrimitives.SetShaderParam(p.CoreFilament, "time_offset", t);
            }

            // Sacred floor seal & scorch mark at landing tile
            float hitAge = age - 0.10f;
            if (hitAge > 0.0f && fadeOut > 0.01f)
            {
                float sealGrow = VfxKit.EaseOutBack(VfxKit.Clamp01(hitAge / 0.28f));
                p.FloorSeal.Visible = true;
                p.FloorSeal.Scale = new Vector3(sealGrow, 1.0f, sealGrow);
                p.FloorSeal.Rotation = new Vector3(0.0f, (p.IsCenter ? 1.0f : -1.0f) * t * 1.2f, 0.0f);
                VfxPrimitives.SetShaderParam(p.FloorSeal, "progress", VfxKit.Clamp01(hitAge / 0.18f) * fadeOut);
                VfxPrimitives.SetShaderParam(p.FloorSeal, "emission_strength", 1.10f * fadeOut);
                VfxPrimitives.SetShaderParam(p.FloorSeal, "time_offset", t);

                p.ScorchMark.Visible = true;
                p.ScorchMark.Scale = new Vector3(sealGrow, 1.0f, sealGrow);
                VfxPrimitives.SetShaderParam(p.ScorchMark, "progress", VfxKit.Clamp01(hitAge / 0.22f));
                VfxPrimitives.SetShaderParam(p.ScorchMark, "fade", fadeOut);
                VfxPrimitives.SetShaderParam(p.ScorchMark, "time_offset", t);
            }
            else
            {
                p.FloorSeal.Visible = false;
                p.ScorchMark.Visible = false;
            }

            // Expanding golden halo shock ring on impact
            float haloDur = 0.65f;
            if (hitAge >= 0.0f && hitAge < haloDur)
            {
                float hu = VfxKit.Clamp01(hitAge / haloDur);
                float hRadius = Mathf.Lerp(0.45f, p.IsCenter ? 3.2f : 1.95f, VfxKit.EaseOutCubic(hu)) * _scale;
                float hAlpha = 1.0f - VfxKit.EaseOutQuad(hu);
                p.HaloRing.Visible = hAlpha > 0.01f;
                p.HaloRing.Scale = new Vector3(hRadius, 1.0f, hRadius);
                ApplyShockRingAlpha(p.HaloRing, SacredIvoryPalette.Primary, hAlpha, 1.75f);
            }
            else
            {
                p.HaloRing.Visible = false;
            }
        }
    }

    private void UpdateStarlightAndLights(float t)
    {
        if (_descendingStarlight is not null)
        {
            _descendingStarlight.Emitting = t >= 1.50f && t <= 2.55f;
        }

        if (_skyLight is not null)
        {
            float charge = VfxKit.Span(t, 0.0f, MonolithLockEnd + 0.3f, 0.22f) * 1.4f;
            float fire = VfxKit.Span(t, BeamsStart, BeamsFadeStart + 0.35f, 0.18f) * 1.8f;
            float fade = 1.0f - VfxKit.SmoothStep(BeamsFadeStart + 0.15f, Duration, t);
            _skyLight.LightEnergy = (charge + fire) * fade;
        }

        if (_groundLight is not null)
        {
            float blast = VfxKit.Bell(t - ImpactTime, 0.06f, 0.52f) * 1.50f;
            float sustain = VfxKit.Span(t, BeamsStart, BeamsFadeStart + 0.3f, 0.18f) * 1.00f;
            float fade = 1.0f - VfxKit.SmoothStep(BeamsFadeStart + 0.20f, Duration, t);
            _groundLight.LightEnergy = Mathf.Min(1.5f, (blast + sustain) * fade);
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
