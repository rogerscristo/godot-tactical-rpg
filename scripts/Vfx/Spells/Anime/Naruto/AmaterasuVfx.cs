using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Naruto-inspired Amaterasu (Inextinguishable Black Flames) VFX:
/// flashes a crimson-scarlet 3-tomoe Sharingan eye-sigil facing forward above the caster,
/// instantaneously erupts pitch-black obsidian fire columns wrapped in eerie white-violet and
/// blood-crimson rimmed flame shells across the target and affected tiles, chars the ground
/// with black scorch decals and rising ash-crimson embers, then recedes smoothly into ash wisps.
/// </summary>
[VfxSpell("amaterasu")]
public partial class AmaterasuVfx : VfxBaseEffect
{
    private const float Phase1End = 0.55f;
    private const float Phase3Start = 1.95f;
    private const int MaxFlameClusters = 9;
    private const int TomoeCount = 3;
    private const int FlameLickCount = 5;
    private const int FlameLickSamples = 12;

    private static readonly VfxPalette SharinganCrimsonPalette = new(
        Core: new Color(1.00f, 0.84f, 0.86f, 1.0f),
        Primary: new Color(0.96f, 0.06f, 0.12f, 1.0f),
        Secondary: new Color(0.52f, 0.01f, 0.05f, 1.0f),
        DarkAccent: new Color(0.02f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.16f, 0.18f, 1.0f));

    private static readonly VfxPalette BlackFlameRimPalette = new(
        Core: new Color(1.00f, 0.28f, 0.48f, 1.0f),
        Primary: new Color(0.78f, 0.05f, 0.24f, 1.0f),
        Secondary: new Color(0.28f, 0.01f, 0.14f, 1.0f),
        DarkAccent: new Color(0.01f, 0.005f, 0.015f, 1.0f),
        LightColor: new Color(0.92f, 0.18f, 0.36f, 1.0f));

    private static readonly VfxPalette ScorchDecalPalette = new(
        Core: new Color(0.96f, 0.20f, 0.32f, 1.0f),
        Primary: new Color(0.76f, 0.06f, 0.24f, 1.0f),
        Secondary: new Color(0.18f, 0.02f, 0.12f, 1.0f),
        DarkAccent: new Color(0.02f, 0.015f, 0.025f, 1.0f),
        LightColor: new Color(0.90f, 0.14f, 0.26f, 1.0f));

    private sealed class FlameCluster
    {
        public Vector3 GroundPos;
        public float Delay;
        public float SizeScale;
        public float HeightScale;
        public float SeedOffset;
        public MeshInstance3D BlackColumn = null!;
        public StandardMaterial3D BlackColumnMat = null!;
        public MeshInstance3D BlackBaseSphere = null!;
        public StandardMaterial3D BlackBaseMat = null!;
        public MeshInstance3D RimShellCylinder = null!;
        public MeshInstance3D RimShellSphere = null!;
        public MeshInstance3D ScorchMark = null!;
    }

    private readonly List<FlameCluster> _clusters = new();
    private readonly List<MeshInstance3D> _flameLickRibbons = new();
    private readonly Vector3[] _lickBuffer = new Vector3[FlameLickSamples];
    private readonly List<MeshInstance3D> _tomoeNodes = new();
    private readonly List<StandardMaterial3D> _tomoeMaterials = new();

    private float _scale;
    private Vector3 _eyeCenter;
    private Vector3 _gazeForward;
    private Basis _eyeBaseBasis;

    private Node3D? _sharinganRoot;
    private MeshInstance3D? _eyeBackdrop;
    private StandardMaterial3D? _eyeBackdropMat;
    private MeshInstance3D? _eyePupil;
    private StandardMaterial3D? _eyePupilMat;
    private MeshInstance3D? _sharinganRune;
    private MeshInstance3D? _sharinganFlashRing;

    private CpuParticles3D? _blackAshWisps;
    private CpuParticles3D? _crimsonEmbers;
    private OmniLight3D? _casterEyeLight;
    private OmniLight3D? _targetFlameLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 0.75f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _eyeCenter = Context.CasterPos + Vector3.Up * (2.0f * _scale);

        Vector3 flatDir = new(Context.TargetPos.X - Context.CasterPos.X, 0.0f, Context.TargetPos.Z - Context.CasterPos.Z);
        _gazeForward = flatDir.LengthSquared() > 1e-5f ? flatDir.Normalized() : Vector3.Forward;
        _eyeBaseBasis = BuildFacingBasis(_gazeForward);

        _clusters.Clear();
        _flameLickRibbons.Clear();
        _tomoeNodes.Clear();
        _tomoeMaterials.Clear();

        SetupSharinganSigil();
        SetupBlackFlameClusters();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.32f, -2.0f);

        // Obsidian black soot burst
        CpuParticles3D blackBurst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.85f,
            speedMin: 1.6f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(0.02f, 0.015f, 0.025f, 0.92f),
            endColor: new Color(0.08f, 0.02f, 0.08f, 0.0f),
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(blackBurst);
        blackBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(blackBurst);

        // Eerie white-violet & blood-crimson spark eruption
        CpuParticles3D rimSparkBurst = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.72f,
            speedMin: 2.2f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: BlackFlameRimPalette.Core,
            endColor: BlackFlameRimPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 160.0f,
            starSprite: true,
            additive: true);
        rimSparkBurst.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(rimSparkBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSharinganSigil(t);
        UpdateBlackFlames(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupSharinganSigil()
    {
        _sharinganRoot = new Node3D
        {
            Transform = new Transform3D(_eyeBaseBasis, _eyeCenter)
        };
        AddChild(_sharinganRoot);

        // Mix-blended blood-crimson iris backing disc so black pupil and tomoe pop cleanly
        _eyeBackdropMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.45f, 0.02f, 0.06f, 0.88f),
            emissionEnergy: 1.2f,
            additive: false,
            unshaded: true);
        _eyeBackdropMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _eyeBackdrop = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.72f * _scale,
                BottomRadius = 0.72f * _scale,
                Height = 0.02f * _scale,
                RadialSegments = 28
            },
            MaterialOverride = _eyeBackdropMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _sharinganRoot.AddChild(_eyeBackdrop);

        // Pitch-black Sharingan center pupil
        _eyePupilMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.01f, 0.008f, 0.015f, 1.0f),
            emissionEnergy: 0.0f,
            additive: false,
            unshaded: true);
        _eyePupil = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.14f * _scale,
                Height = 0.28f * _scale,
                RadialSegments = 16,
                Rings = 10
            },
            MaterialOverride = _eyePupilMat,
            Scale = new Vector3(1.0f, 0.35f, 1.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _sharinganRoot.AddChild(_eyePupil);

        // 3 black tomoe orbs orbiting around the pupil
        for (int i = 0; i < TomoeCount; i++)
        {
            StandardMaterial3D tomoeMat = VfxPrimitives.CreateEmissiveMaterial(
                new Color(0.01f, 0.008f, 0.015f, 1.0f),
                emissionEnergy: 0.0f,
                additive: false,
                unshaded: true);
            float angle = (i / (float)TomoeCount) * Mathf.Tau;
            float r = 0.38f * _scale;
            MeshInstance3D tomoe = new()
            {
                Mesh = new SphereMesh
                {
                    Radius = 0.095f * _scale,
                    Height = 0.19f * _scale,
                    RadialSegments = 12,
                    Rings = 8
                },
                MaterialOverride = tomoeMat,
                Position = new Vector3(Mathf.Cos(angle) * r, 0.015f * _scale, Mathf.Sin(angle) * r),
                Scale = new Vector3(1.0f, 0.35f, 1.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _sharinganRoot.AddChild(tomoe);
            _tomoeNodes.Add(tomoe);
            _tomoeMaterials.Add(tomoeMat);
        }

        // Vivid blood-red 3-point rune seal framing the Sharingan outer ring
        _sharinganRune = VfxPrimitives.CreateRuneSeal(
            radius: 0.96f * _scale,
            palette: SharinganCrimsonPalette,
            starPoints: 3,
            spinSpeed: 2.6f,
            emission: 3.6f);
        _sharinganRune.Position = Vector3.Zero;
        VfxPrimitives.SetShaderParam(_sharinganRune, "progress", 0.0f);
        _sharinganRoot.AddChild(_sharinganRune);

        // Sharp scarlet pulse flash ring
        _sharinganFlashRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.42f * _scale,
            outerRadius: 0.78f * _scale,
            palette: SharinganCrimsonPalette,
            emission: 4.4f);
        _sharinganFlashRing.Position = Vector3.Zero;
        _sharinganFlashRing.Visible = false;
        _sharinganRoot.AddChild(_sharinganFlashRing);
    }

    private void SetupBlackFlameClusters()
    {
        List<Vector3> points = CollectUniqueImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 ground = points[i];
            bool isPrimary = i < 3;
            float sizeScale = isPrimary
                ? (i == 0 ? 1.0f : Mathf.Lerp(0.84f, 0.96f, VfxKit.Hash(i, 17, 31)))
                : Mathf.Lerp(0.62f, 0.88f, VfxKit.Hash(i, 17, 31));
            float heightScale = isPrimary
                ? (i == 0 ? 1.0f : Mathf.Lerp(0.86f, 0.98f, VfxKit.Hash(i, 43, 59)))
                : Mathf.Lerp(0.65f, 0.95f, VfxKit.Hash(i, 43, 59));
            float delay = isPrimary ? i * 0.015f : 0.03f + i * 0.022f;

            // Pitch-black obsidian flame column rendered OVER bright crimson-magenta Fresnel rim wisps
            StandardMaterial3D colMat = VfxPrimitives.CreateDarkCoreMaterial(
                new Color(0.01f, 0.005f, 0.015f, 1.0f),
                BlackFlameRimPalette.Primary,
                alpha: 0.98f);
            colMat.RenderPriority = 2;
            colMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            float colHeight = 2.65f * heightScale * _scale;
            MeshInstance3D blackCol = new()
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.015f,
                    BottomRadius = 0.30f * sizeScale * _scale,
                    Height = colHeight,
                    RadialSegments = 20,
                    Rings = 4,
                    CapTop = false,
                    CapBottom = false
                },
                MaterialOverride = colMat,
                Position = ground + Vector3.Up * (colHeight * 0.5f),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(blackCol);

            // Pitch-black flame base core sphere (RenderPriority = 2)
            StandardMaterial3D baseMat = VfxPrimitives.CreateDarkCoreMaterial(
                new Color(0.01f, 0.005f, 0.015f, 1.0f),
                BlackFlameRimPalette.Primary,
                alpha: 0.98f);
            baseMat.RenderPriority = 2;
            MeshInstance3D blackBase = new()
            {
                Mesh = new SphereMesh
                {
                    Radius = 0.32f * sizeScale * _scale,
                    Height = 0.64f * sizeScale * _scale,
                    RadialSegments = 20,
                    Rings = 12
                },
                MaterialOverride = baseMat,
                Position = ground + Vector3.Up * (0.30f * sizeScale * _scale),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(blackBase);

            // Vivid crimson-magenta Fresnel rim wisps behind the pitch-black flame core (RenderPriority = 1)
            MeshInstance3D rimCyl = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.14f * sizeScale * _scale,
                bottomRadius: 0.44f * sizeScale * _scale,
                height: colHeight * 1.12f,
                palette: BlackFlameRimPalette,
                emission: 2.5f,
                scroll: new Vector2(0.8f + i * 0.15f, -3.6f));
            rimCyl.Position = ground + Vector3.Up * (colHeight * 0.56f);
            rimCyl.Visible = false;
            VfxPrimitives.SetShaderParam(rimCyl, "vertical_fade", 0.06f);
            VfxPrimitives.SetShaderParam(rimCyl, "displace_amp", 0.15f * _scale);
            VfxPrimitives.SetShaderParam(rimCyl, "fresnel_power", 1.85f);
            VfxPrimitives.SetShaderParam(rimCyl, "hollow_center", 0.78f);
            VfxPrimitives.SetShaderParam(rimCyl, "noise_scale", 5.5f);
            if (rimCyl.MaterialOverride is Material rimCylMat)
            {
                rimCylMat.RenderPriority = 1;
            }
            AddChild(rimCyl);

            MeshInstance3D rimSphere = VfxPrimitives.CreateEnergySphere(
                radius: 0.46f * sizeScale * _scale,
                palette: BlackFlameRimPalette,
                emission: 2.5f,
                displaceAmp: 0.12f * _scale);
            rimSphere.Position = ground + Vector3.Up * (0.34f * sizeScale * _scale);
            rimSphere.Visible = false;
            VfxPrimitives.SetShaderParam(rimSphere, "fresnel_power", 1.85f);
            VfxPrimitives.SetShaderParam(rimSphere, "hollow_center", 0.78f);
            VfxPrimitives.SetShaderParam(rimSphere, "scroll_speed", new Vector2(-1.1f, -3.2f));
            if (rimSphere.MaterialOverride is Material rimSphereMat)
            {
                rimSphereMat.RenderPriority = 1;
            }
            AddChild(rimSphere);

            // Charring black scorch decal (patternType = 0)
            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(
                radius: (i == 0 ? 1.85f : 1.05f * sizeScale) * _scale,
                palette: ScorchDecalPalette,
                patternType: 0,
                emission: 2.0f);
            scorch.Position = (i == 0 ? Context.TargetPos : ground) + new Vector3(0.0f, 0.045f, 0.0f);
            scorch.Visible = false;
            AddChild(scorch);

            _clusters.Add(new FlameCluster
            {
                GroundPos = ground,
                Delay = delay,
                SizeScale = sizeScale,
                HeightScale = heightScale,
                SeedOffset = VfxKit.Hash(i, 71, 93) * Mathf.Tau,
                BlackColumn = blackCol,
                BlackColumnMat = colMat,
                BlackBaseSphere = blackBase,
                BlackBaseMat = baseMat,
                RimShellCylinder = rimCyl,
                RimShellSphere = rimSphere,
                ScorchMark = scorch
            });
        }

        for (int i = 0; i < FlameLickCount; i++)
        {
            MeshInstance3D lick = VfxPrimitives.CreateDynamicRibbon(
                BlackFlameRimPalette,
                emission: 2.5f,
                jitterAmp: 0.14f);
            VfxPrimitives.SetShaderParam(lick, "scroll_speed", 6.2f);
            VfxPrimitives.SetShaderParam(lick, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(lick, "fade_ends", 0.12f);
            if (lick.MaterialOverride is Material lickMat)
            {
                lickMat.RenderPriority = 2;
            }
            lick.Visible = false;
            AddChild(lick);
            _flameLickRibbons.Add(lick);
        }
    }

    private void SetupParticlesAndLights()
    {
        // Rising pitch-black ash/soot wisps
        _blackAshWisps = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.88f,
            speedMin: 1.2f * _scale,
            speedMax: 3.0f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.36f * _scale,
            startColor: new Color(0.015f, 0.01f, 0.02f, 0.90f),
            endColor: new Color(0.06f, 0.02f, 0.04f, 0.0f),
            gravity: new Vector3(0.0f, 2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 62.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_blackAshWisps);
        _blackAshWisps.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _blackAshWisps.EmissionRingRadius = 1.6f * _scale;
        _blackAshWisps.EmissionRingInnerRadius = 0.15f * _scale;
        _blackAshWisps.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        _blackAshWisps.Emitting = false;
        AddChild(_blackAshWisps);

        // Rising eerie white-violet & crimson embers
        _crimsonEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 36,
            lifetime: 0.78f,
            speedMin: 1.6f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: BlackFlameRimPalette.Core,
            endColor: BlackFlameRimPalette.Primary,
            gravity: new Vector3(0.0f, 2.9f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _crimsonEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _crimsonEmbers.EmissionRingRadius = 1.7f * _scale;
        _crimsonEmbers.EmissionRingInnerRadius = 0.15f * _scale;
        _crimsonEmbers.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _crimsonEmbers.Emitting = false;
        AddChild(_crimsonEmbers);

        _casterEyeLight = VfxPrimitives.CreateDynamicLight(SharinganCrimsonPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _casterEyeLight.Position = _eyeCenter;
        AddChild(_casterEyeLight);

        _targetFlameLight = VfxPrimitives.CreateDynamicLight(BlackFlameRimPalette.LightColor, energy: 0.0f, range: 10.0f * _scale);
        _targetFlameLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_targetFlameLight);
    }

    private List<Vector3> CollectUniqueImpactPoints()
    {
        List<Vector3> result = new(MaxFlameClusters);
        float ringR = 0.38f * _scale;
        float baseAngle = Mathf.Atan2(_gazeForward.Z, _gazeForward.X) + 0.52f;
        for (int k = 0; k < 3; k++)
        {
            float angle = baseAngle + k * (Mathf.Tau / 3.0f);
            result.Add(Context.TargetPos + new Vector3(Mathf.Cos(angle) * ringR, 0.0f, Mathf.Sin(angle) * ringR));
        }

        IReadOnlyList<Vector3> affected = GetImpactPoints();
        for (int i = 0; i < affected.Count && result.Count < MaxFlameClusters; i++)
        {
            Vector3 candidate = affected[i];
            if (candidate.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            bool dup = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (result[j].DistanceSquaredTo(candidate) < 0.04f)
                {
                    dup = true;
                    break;
                }
            }

            if (!dup)
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    private void UpdateSharinganSigil(float t)
    {
        if (_sharinganRoot is null)
        {
            return;
        }

        if (t > 1.05f)
        {
            _sharinganRoot.Visible = false;
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.16f));
        float close = 1.0f - VfxKit.SmoothStep(0.76f, 1.05f, t);
        float alpha = VfxKit.Clamp01(VfxKit.SmoothStep(0.0f, 0.06f, t) * close);
        float scale = Mathf.Max(0.05f, open * Mathf.Lerp(1.0f, 1.18f, 1.0f - close));

        _sharinganRoot.Visible = alpha > 0.01f;
        float spinAngle = t * 5.2f;
        _sharinganRoot.Transform = new Transform3D(
            (_eyeBaseBasis * new Basis(Vector3.Up, spinAngle)).Scaled(Vector3.One * scale),
            _eyeCenter);

        if (_eyeBackdropMat is not null)
        {
            _eyeBackdropMat.AlbedoColor = new Color(0.52f, 0.02f, 0.06f, 0.88f * alpha);
            _eyeBackdropMat.EmissionEnergyMultiplier = 1.35f * alpha;
        }

        if (_eyePupilMat is not null)
        {
            _eyePupilMat.AlbedoColor = new Color(0.01f, 0.008f, 0.015f, alpha);
        }

        for (int i = 0; i < _tomoeMaterials.Count; i++)
        {
            _tomoeMaterials[i].AlbedoColor = new Color(0.01f, 0.008f, 0.015f, alpha);
        }

        if (_sharinganRune is not null)
        {
            float flashBoost = 1.0f + 0.85f * VfxKit.Bell(t - 0.14f, 0.03f, 0.18f);
            VfxPrimitives.SetShaderParam(_sharinganRune, "progress", VfxKit.Clamp01(open * close));
            VfxPrimitives.SetShaderParam(_sharinganRune, "primary_color", new Color(
                SharinganCrimsonPalette.Primary.R,
                SharinganCrimsonPalette.Primary.G,
                SharinganCrimsonPalette.Primary.B,
                alpha));
            VfxPrimitives.SetShaderParam(_sharinganRune, "emission_strength", 3.6f * flashBoost * alpha);
        }

        if (_sharinganFlashRing is not null)
        {
            float ringAge = t - 0.12f;
            const float ringLife = 0.42f;
            if (ringAge >= 0.0f && ringAge < ringLife)
            {
                float ru = VfxKit.Clamp01(ringAge / ringLife);
                float rScale = Mathf.Lerp(0.45f, 2.25f, VfxKit.EaseOutCubic(ru));
                float rAlpha = (1.0f - VfxKit.EaseOutQuad(ru)) * close;
                _sharinganFlashRing.Visible = rAlpha > 0.01f;
                _sharinganFlashRing.Scale = new Vector3(rScale, 1.0f, rScale);
                if (_sharinganFlashRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(SharinganCrimsonPalette.Primary.R, SharinganCrimsonPalette.Primary.G, SharinganCrimsonPalette.Primary.B, rAlpha);
                    std.EmissionEnergyMultiplier = 4.4f * rAlpha;
                }
            }
            else
            {
                _sharinganFlashRing.Visible = false;
            }
        }
    }

    private void UpdateBlackFlames(float t)
    {
        float dissolve = VfxKit.SmoothStep(Phase3Start, Duration, t);
        float globalFade = 1.0f - dissolve;

        for (int i = 0; i < _clusters.Count; i++)
        {
            FlameCluster c = _clusters[i];
            float startT = Phase1End + c.Delay;
            float age = t - startT;

            if (age < 0.0f || globalFade <= 0.01f)
            {
                c.BlackColumn.Visible = false;
                c.BlackBaseSphere.Visible = false;
                c.RimShellCylinder.Visible = false;
                c.RimShellSphere.Visible = false;
                c.ScorchMark.Visible = false;
                continue;
            }

            // Instantaneous snap eruption over 0.11s
            float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01(age / 0.14f));
            float flicker = 0.92f + 0.10f * Mathf.Sin(t * 21.0f + c.SeedOffset) + 0.06f * Mathf.Cos(t * 33.0f - c.SeedOffset);
            float heightGrow = Mathf.Max(0.08f, eruptU * flicker * Mathf.Lerp(1.0f, 0.25f, VfxKit.EaseInCubic(dissolve)));
            float widthGrow = Mathf.Max(0.08f, VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.10f)) * Mathf.Lerp(1.0f, 0.28f, dissolve));
            float swayX = Mathf.Sin(t * 7.5f + c.SeedOffset) * 0.07f;
            float swayZ = Mathf.Cos(t * 6.8f + c.SeedOffset) * 0.07f;

            float colHalfH = 1.325f * c.HeightScale * _scale * heightGrow;
            c.BlackColumn.Visible = true;
            c.BlackColumn.Position = c.GroundPos + Vector3.Up * colHalfH;
            c.BlackColumn.Scale = new Vector3(widthGrow, heightGrow, widthGrow);
            c.BlackColumn.Rotation = new Vector3(swayX, t * 2.2f + c.SeedOffset, swayZ);
            c.BlackColumnMat.AlbedoColor = new Color(0.01f, 0.005f, 0.015f, 0.98f * globalFade);

            c.BlackBaseSphere.Visible = true;
            c.BlackBaseSphere.Scale = new Vector3(widthGrow, Mathf.Lerp(0.85f, 1.15f, heightGrow) * widthGrow, widthGrow);
            c.BlackBaseMat.AlbedoColor = new Color(0.01f, 0.005f, 0.015f, 0.98f * globalFade);

            c.RimShellCylinder.Visible = true;
            c.RimShellCylinder.Position = c.GroundPos + Vector3.Up * (colHalfH * 1.12f);
            c.RimShellCylinder.Scale = new Vector3(widthGrow * 1.04f, heightGrow, widthGrow * 1.04f);
            c.RimShellCylinder.Rotation = new Vector3(swayX, -t * 3.1f + c.SeedOffset, swayZ);
            VfxPrimitives.SetShaderParam(c.RimShellCylinder, "alpha_scale", 0.75f * globalFade);
            VfxPrimitives.SetShaderParam(c.RimShellCylinder, "dissolve", dissolve * 0.95f);

            c.RimShellSphere.Visible = true;
            c.RimShellSphere.Scale = new Vector3(widthGrow * 1.04f, widthGrow * 1.12f, widthGrow * 1.04f);
            VfxPrimitives.SetShaderParam(c.RimShellSphere, "alpha_scale", 0.72f * globalFade);
            VfxPrimitives.SetShaderParam(c.RimShellSphere, "dissolve", dissolve * 0.95f);

            float scorchProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.24f));
            c.ScorchMark.Visible = true;
            VfxPrimitives.SetShaderParam(c.ScorchMark, "progress", scorchProg);
            VfxPrimitives.SetShaderParam(c.ScorchMark, "fade", globalFade);
        }

        UpdateFlameLickRibbons(t, dissolve, globalFade);
    }

    private void UpdateFlameLickRibbons(float t, float dissolve, float globalFade)
    {
        float age = t - Phase1End;
        if (age < 0.0f || globalFade <= 0.01f)
        {
            for (int i = 0; i < _flameLickRibbons.Count; i++)
            {
                _flameLickRibbons[i].Visible = false;
            }
            return;
        }

        float eruptU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
        float heightFade = Mathf.Lerp(1.0f, 0.35f, VfxKit.EaseInCubic(dissolve));

        for (int i = 0; i < _flameLickRibbons.Count; i++)
        {
            MeshInstance3D lick = _flameLickRibbons[i];
            lick.Visible = true;

            float baseAngle = (i / (float)FlameLickCount) * Mathf.Tau + t * 2.4f;
            float maxHeight = (2.15f + 0.55f * VfxKit.Hash(i, 19, 37)) * _scale * eruptU * heightFade;

            for (int s = 0; s < FlameLickSamples; s++)
            {
                float u = s / (float)(FlameLickSamples - 1);
                float angle = baseAngle + u * 3.6f + Mathf.Sin(t * 14.0f + u * 6.5f + i * 1.3f) * 0.48f;
                float r = Mathf.Lerp(0.46f, 0.10f, u) * _scale + Mathf.Cos(t * 18.0f - u * 8.0f + i) * (0.06f * _scale);
                float y = (0.12f * _scale) + u * maxHeight;
                _lickBuffer[s] = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }

            VfxPrimitives.UpdateRibbon(lick, _lickBuffer, 0.15f * _scale * globalFade, 0.03f * _scale * globalFade);
            VfxPrimitives.SetShaderParam(lick, "alpha_scale", 0.90f * globalFade);
            VfxPrimitives.SetShaderParam(lick, "emission_strength", 2.5f * globalFade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_blackAshWisps is not null)
        {
            _blackAshWisps.Emitting = t >= Phase1End + 0.04f && t <= Duration - 0.12f;
        }

        if (_crimsonEmbers is not null)
        {
            _crimsonEmbers.Emitting = t >= Phase1End + 0.04f && t <= Phase3Start + 0.15f;
        }

        if (_casterEyeLight is not null)
        {
            float eyeGlow = VfxKit.Span(t, 0.0f, 1.02f, 0.12f) * 3.8f;
            float eyePulse = VfxKit.Bell(t - 0.14f, 0.03f, 0.22f) * 4.5f;
            _casterEyeLight.LightEnergy = eyeGlow + eyePulse;
        }

        if (_targetFlameLight is not null)
        {
            float burnEnvelope = VfxKit.Span(t, Phase1End, Duration, 0.12f);
            float igniteSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.36f) * 4.8f;
            float flicker = 0.85f + 0.20f * VfxKit.Flicker(t, 16.0f);
            _targetFlameLight.LightEnergy = (2.8f + igniteSpike) * burnEnvelope * flicker;
        }
    }

    private static Basis BuildFacingBasis(Vector3 forward)
    {
        Vector3 y = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
        Vector3 x = y.Cross(Vector3.Up);
        if (x.LengthSquared() < 1e-6f)
        {
            x = Vector3.Right;
        }
        else
        {
            x = x.Normalized();
        }

        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
