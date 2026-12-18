using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Itachi's Tsukuyomi (Blood-Moon Genjutsu Realm) VFX:
/// raises a colossal crimson-black Blood Moon crowned by a spinning 3-point scarlet Sharingan rune seal
/// bathing the arena in crimson light, locks the target zone in a surreal scarlet-and-black cross-grid
/// of vertical crimson pillars and crossing shadow-red slash ribbons, shatters reality in a crimson-white
/// mental burst with fluttering black-crimson crow feathers, then eclipses into darkness.
/// </summary>
[VfxSpell("tsukuyomi")]
public partial class TsukuyomiVfx : VfxBaseEffect
{
    private const int CrossGridRibbonCount = 8;
    private const int RibbonSamples = 12;
    private const int PillarCount = 6;
    private const int ShatterShardCount = 16;
    private const int CrucifixRibbonCount = 4;

    private static readonly Color PitchBlackColor = new(0.015f, 0.005f, 0.01f, 1.0f);
    private static readonly Color DeepBloodCoreColor = new(0.28f, 0.01f, 0.03f, 1.0f);

    private static readonly VfxPalette BloodMoonPalette = new(
        Core: new Color(1.00f, 0.86f, 0.86f, 1.0f),
        Primary: new Color(0.94f, 0.06f, 0.12f, 1.0f),
        Secondary: new Color(0.38f, 0.01f, 0.04f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.12f, 0.16f, 1.0f));

    private static readonly VfxPalette SharinganSealPalette = new(
        Core: new Color(1.00f, 0.92f, 0.92f, 1.0f),
        Primary: new Color(1.00f, 0.08f, 0.14f, 1.0f),
        Secondary: new Color(0.45f, 0.02f, 0.05f, 1.0f),
        DarkAccent: new Color(0.02f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.16f, 0.20f, 1.0f));

    private static readonly VfxPalette ShadowBladePalette = new(
        Core: new Color(0.98f, 0.28f, 0.34f, 1.0f),
        Primary: new Color(0.68f, 0.03f, 0.10f, 1.0f),
        Secondary: new Color(0.10f, 0.01f, 0.03f, 1.0f),
        DarkAccent: new Color(0.02f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(0.96f, 0.14f, 0.18f, 1.0f));

    private static readonly VfxPalette MentalShatterPalette = new(
        Core: new Color(0.96f, 0.14f, 0.18f, 1.0f),
        Primary: new Color(0.68f, 0.02f, 0.06f, 1.0f),
        Secondary: new Color(0.14f, 0.01f, 0.03f, 1.0f),
        DarkAccent: new Color(0.02f, 0.005f, 0.01f, 1.0f),
        LightColor: new Color(0.90f, 0.14f, 0.18f, 1.0f));

    private readonly struct GridRibbonSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 Start;
        public readonly Vector3 End;
        public readonly Vector3 CurveOffset;
        public readonly float Delay;

        public GridRibbonSpec(MeshInstance3D node, Vector3 start, Vector3 end, Vector3 curveOffset, float delay)
        {
            Node = node;
            Start = start;
            End = end;
            CurveOffset = curveOffset;
            Delay = delay;
        }
    }

    private readonly struct ShardSpec
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 Dir;
        public readonly Vector3 SpinAxis;
        public readonly float Speed;

        public ShardSpec(MeshInstance3D node, Vector3 dir, Vector3 spinAxis, float speed)
        {
            Node = node;
            Dir = dir;
            SpinAxis = spinAxis;
            Speed = speed;
        }
    }

    private sealed class CrucifixRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Vector3 Start { get; init; }
        public required Vector3 End { get; init; }
        public required float Width { get; init; }
        public required float Delay { get; init; }
    }

    private readonly List<GridRibbonSpec> _gridRibbons = new();
    private readonly List<MeshInstance3D> _crimsonPillars = new();
    private readonly List<ShardSpec> _shatterShards = new();
    private readonly List<CrucifixRibbonSpec> _crucifixRibbons = new();
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly Vector3[] _crucifixPoints = new Vector3[RibbonSamples];

    private float _scale;
    private Vector3 _moonBasePos;
    private Vector3 _moonAnchorPos;

    private MeshInstance3D? _bloodMoonCore;
    private StandardMaterial3D? _bloodMoonCoreMat;
    private MeshInstance3D? _bloodMoonCorona;
    private MeshInstance3D? _eclipseMask;
    private StandardMaterial3D? _eclipseMaskMat;
    private MeshInstance3D? _sharinganSkySeal;
    private StandardMaterial3D? _sharinganPupilMat;
    private Node3D? _sharinganTomoeGroup;
    private StandardMaterial3D? _sharinganTomoeBlackMat;
    private StandardMaterial3D? _sharinganTomoeScarletMat;
    private MeshInstance3D? _sharinganGroundSeal;
    private MeshInstance3D? _voidGroundMark;
    private MeshInstance3D? _shatterRingOuter;
    private MeshInstance3D? _shatterRingInner;
    private CpuParticles3D? _ambientFeathers;
    private OmniLight3D? _arenaCrimsonLight;
    private OmniLight3D? _shatterLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.6f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _moonAnchorPos = Context.TargetPos + Vector3.Up * (4.2f * _scale);
        _moonBasePos = Context.TargetPos + Vector3.Up * (1.8f * _scale);

        SetupBloodMoonAndSeals();
        SetupCrossGridAndPillars();
        SetupShatterAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.35f, -2.5f);

        // Stark crimson-white mental shatter sparks
        CpuParticles3D shatterSparks = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.72f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: MentalShatterPalette.Core,
            endColor: BloodMoonPalette.Primary,
            gravity: new Vector3(0.0f, -1.4f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        shatterSparks.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
        AddChild(shatterSparks);

        // Fluttering pitch-black & dark-crimson crow-feather dark sparks scattering outward
        CpuParticles3D crowFeathersBlack = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 1.05f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: new Color(0.04f, 0.01f, 0.02f, 0.96f),
            endColor: new Color(0.32f, 0.02f, 0.06f, 0.65f),
            gravity: new Vector3(0.0f, -0.55f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        crowFeathersBlack.Position = Context.TargetPos + Vector3.Up * (1.1f * _scale);
        AddChild(crowFeathersBlack);

        // Secondary dark-crimson feather & shatter bursts across AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileFeathers = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.82f,
                speedMin: 1.2f * _scale,
                speedMax: 3.2f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.22f * _scale,
                startColor: new Color(0.05f, 0.01f, 0.02f, 0.92f),
                endColor: BloodMoonPalette.Primary,
                gravity: new Vector3(0.0f, -0.45f, 0.0f),
                spread: 145.0f,
                starSprite: false,
                additive: false);
            tileFeathers.Position = points[i] + Vector3.Up * (0.65f * _scale);
            AddChild(tileFeathers);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateBloodMoonAndSeals(t);
        UpdateCrossGridAndPillars(t);
        UpdateShatterAndLights(t);
    }

    private void SetupBloodMoonAndSeals()
    {
        // Colossal Crimson Blood Moon (deep blood-crimson core + high-Fresnel crimson corona rim)
        float moonR = 1.38f * _scale;
        _bloodMoonCoreMat = VfxPrimitives.CreateEmissiveMaterial(DeepBloodCoreColor, 1.0f, additive: false, unshaded: true);
        _bloodMoonCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = moonR,
                Height = moonR * 2.0f,
                RadialSegments = 28,
                Rings = 16
            },
            MaterialOverride = _bloodMoonCoreMat,
            Position = _moonBasePos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_bloodMoonCore);

        _bloodMoonCorona = VfxPrimitives.CreateEnergySphere(moonR * 1.12f, BloodMoonPalette, emission: 1.4f, displaceAmp: 0.06f * _scale);
        _bloodMoonCorona.Position = _moonBasePos;
        VfxPrimitives.SetShaderParam(_bloodMoonCorona, "fresnel_power", 3.2f);
        VfxPrimitives.SetShaderParam(_bloodMoonCorona, "scroll_speed", new Vector2(0.25f, -0.55f));
        AddChild(_bloodMoonCorona);

        // Eclipse shadow orb that engulfs the Blood Moon in Phase 3
        _eclipseMaskMat = VfxPrimitives.CreateEmissiveMaterial(new Color(0.02f, 0.005f, 0.01f, 0.98f), 0.1f, additive: false, unshaded: true);
        _eclipseMask = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = moonR * 1.04f,
                Height = moonR * 2.08f,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _eclipseMaskMat,
            Position = _moonAnchorPos,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_eclipseMask);

        // Giant spinning 3-point scarlet Sharingan seal anchored closely on the Blood Moon disk
        _sharinganSkySeal = VfxPrimitives.CreateRuneSeal(1.85f * _scale, SharinganSealPalette, starPoints: 3, spinSpeed: 1.75f, emission: 3.4f);
        _sharinganSkySeal.Rotation = new Vector3(Mathf.DegToRad(52.0f), 0.0f, 0.0f);
        if (_sharinganSkySeal.MaterialOverride is ShaderMaterial sealMat)
        {
            sealMat.RenderPriority = 2;
        }
        AddChild(_sharinganSkySeal);

        // Pitch-black Sharingan pupil sphere centered on the moon disk
        _sharinganPupilMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, SharinganSealPalette.Primary, alpha: 0.98f);
        _sharinganPupilMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _sharinganPupilMat.RenderPriority = 3;
        float pupilR = 0.24f * _scale;
        MeshInstance3D pupil = new()
        {
            Mesh = new SphereMesh
            {
                Radius = pupilR,
                Height = pupilR * 2.0f,
                RadialSegments = 18,
                Rings = 10
            },
            MaterialOverride = _sharinganPupilMat,
            Position = new Vector3(0.0f, 0.03f * _scale, 0.0f),
            Scale = new Vector3(1.0f, 0.45f, 1.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _sharinganSkySeal.AddChild(pupil);

        // 3 curved black/scarlet Sharingan tomoe orbiting the pupil
        _sharinganTomoeGroup = new Node3D();
        _sharinganSkySeal.AddChild(_sharinganTomoeGroup);

        _sharinganTomoeBlackMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, SharinganSealPalette.Primary, alpha: 0.98f);
        _sharinganTomoeBlackMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _sharinganTomoeBlackMat.RenderPriority = 3;

        _sharinganTomoeScarletMat = VfxPrimitives.CreateEmissiveMaterial(SharinganSealPalette.Primary, emissionEnergy: 2.6f, additive: true, unshaded: true);
        _sharinganTomoeScarletMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _sharinganTomoeScarletMat.RenderPriority = 2;

        ArrayMesh tomoeMesh = CreateTomoeCommaMesh(orbitRadius: 0.68f * _scale, headRadius: 0.145f * _scale);
        for (int i = 0; i < 3; i++)
        {
            float baseYaw = i * (Mathf.Tau / 3.0f);

            MeshInstance3D scarletRim = new()
            {
                Mesh = tomoeMesh,
                MaterialOverride = _sharinganTomoeScarletMat,
                Position = new Vector3(0.0f, 0.02f * _scale, 0.0f),
                Rotation = new Vector3(0.0f, baseYaw, 0.0f),
                Scale = new Vector3(1.08f, 1.0f, 1.08f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _sharinganTomoeGroup.AddChild(scarletRim);

            MeshInstance3D blackTomoe = new()
            {
                Mesh = tomoeMesh,
                MaterialOverride = _sharinganTomoeBlackMat,
                Position = new Vector3(0.0f, 0.035f * _scale, 0.0f),
                Rotation = new Vector3(0.0f, baseYaw, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _sharinganTomoeGroup.AddChild(blackTomoe);
        }

        // Ground Sharingan projection & void ground mark
        _sharinganGroundSeal = VfxPrimitives.CreateRuneSeal(2.4f * _scale, SharinganSealPalette, starPoints: 3, spinSpeed: -1.35f, emission: 2.4f);
        _sharinganGroundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_sharinganGroundSeal);

        _voidGroundMark = VfxPrimitives.CreateGroundMark(2.75f * _scale, ShadowBladePalette, patternType: 5, emission: 2.2f);
        _voidGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _voidGroundMark.Visible = false;
        AddChild(_voidGroundMark);
    }

    private void SetupCrossGridAndPillars()
    {
        // Vertical crimson light pillars around TargetPos and AoE tiles
        _crimsonPillars.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int aoeUsed = 0;
        for (int i = 0; i < impactPoints.Count && aoeUsed < 4; i++)
        {
            if (impactPoints[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aoePillar = CreateCrimsonPillar(impactPoints[i], 0.14f * _scale, 3.6f * _scale);
            _crimsonPillars.Add(aoePillar);
            aoeUsed++;
        }

        for (int i = 0; i < PillarCount; i++)
        {
            float angle = (i / (float)PillarCount) * Mathf.Tau + 0.25f;
            float r = (1.65f + (i % 2) * 0.65f) * _scale;
            Vector3 pos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, 0.0f, Mathf.Sin(angle) * r);
            _crimsonPillars.Add(CreateCrimsonPillar(pos, 0.11f * _scale, (3.8f + (i % 2) * 0.8f) * _scale));
        }

        // Surreal crossing shadow-red slash ribbons forming a genjutsu blade cage around TargetPos
        _gridRibbons.Clear();
        for (int i = 0; i < CrossGridRibbonCount; i++)
        {
            float frac = i / (float)CrossGridRibbonCount;
            float angle = frac * Mathf.Tau;
            float radius = 2.45f * _scale;
            float yLow = (0.25f + (i % 3) * 0.35f) * _scale;
            float yHigh = (2.65f - (i % 2) * 0.55f) * _scale;

            Vector3 start = Context.TargetPos + new Vector3(Mathf.Cos(angle) * radius, yLow, Mathf.Sin(angle) * radius);
            Vector3 end = Context.TargetPos + new Vector3(Mathf.Cos(angle + Mathf.Pi * 0.82f) * radius, yHigh, Mathf.Sin(angle + Mathf.Pi * 0.82f) * radius);
            Vector3 perp = new Vector3(-Mathf.Sin(angle), 0.25f, Mathf.Cos(angle)) * (0.45f * _scale * ((i % 2 == 0) ? 1.0f : -1.0f));

            VfxPalette pal = (i % 2 == 0) ? SharinganSealPalette : ShadowBladePalette;
            MeshInstance3D rib = VfxPrimitives.CreateDynamicRibbon(pal, emission: 3.4f, jitterAmp: 0.04f);
            rib.Visible = false;
            AddChild(rib);
            _gridRibbons.Add(new GridRibbonSpec(rib, start, end, perp, 0.68f + (i % 4) * 0.055f));
        }
    }

    private MeshInstance3D CreateCrimsonPillar(Vector3 groundPos, float radius, float height)
    {
        MeshInstance3D pillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: radius * 0.72f,
            bottomRadius: radius,
            height: height,
            BloodMoonPalette,
            emission: 3.2f,
            scroll: new Vector2(0.0f, -3.4f));
        pillar.Position = groundPos + Vector3.Up * (height * 0.5f);
        pillar.Visible = false;
        AddChild(pillar);
        return pillar;
    }

    private void SetupShatterAndLights()
    {
        // Stark pitch-black cross-crucifixion shadow ribbons replacing the white-pink flash sphere
        _crucifixRibbons.Clear();
        Vector3 crossCenter = Context.TargetPos + Vector3.Up * (1.85f * _scale);
        (Vector3 start, Vector3 end, float width, float delay)[] crossDefs =
        {
            // Tall vertical crucifixion pillar
            (Context.TargetPos + Vector3.Down * (0.10f * _scale), Context.TargetPos + Vector3.Up * (4.10f * _scale), 0.34f * _scale, 0.0f),
            // Wide horizontal cross-beam
            (crossCenter - new Vector3(2.15f * _scale, 0.0f, 0.0f), crossCenter + new Vector3(2.15f * _scale, 0.0f, 0.0f), 0.28f * _scale, 0.03f),
            // Orthogonal cross-beam for 3D tactical readability
            (crossCenter - new Vector3(0.0f, 0.0f, 2.15f * _scale), crossCenter + new Vector3(0.0f, 0.0f, 2.15f * _scale), 0.24f * _scale, 0.05f),
            // Diagonal shadow-binding slash beam
            (Context.TargetPos + new Vector3(-1.55f * _scale, 0.35f * _scale, -1.25f * _scale), Context.TargetPos + new Vector3(1.55f * _scale, 3.25f * _scale, 1.25f * _scale), 0.20f * _scale, 0.07f)
        };

        for (int i = 0; i < CrucifixRibbonCount; i++)
        {
            StandardMaterial3D darkRibMat = VfxPrimitives.CreateDarkCoreMaterial(PitchBlackColor, BloodMoonPalette.Primary, alpha: 0.96f);
            darkRibMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            MeshInstance3D rib = new()
            {
                Mesh = new ImmediateMesh(),
                MaterialOverride = darkRibMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rib);

            _crucifixRibbons.Add(new CrucifixRibbonSpec
            {
                Node = rib,
                Material = darkRibMat,
                Start = crossDefs[i].start,
                End = crossDefs[i].end,
                Width = crossDefs[i].width,
                Delay = crossDefs[i].delay
            });
        }

        _shatterRingOuter = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.82f * _scale, MentalShatterPalette, emission: 3.4f);
        _shatterRingOuter.Position = Context.TargetPos + new Vector3(0.0f, 0.09f, 0.0f);
        _shatterRingOuter.Visible = false;
        AddChild(_shatterRingOuter);

        _shatterRingInner = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.56f * _scale, ShadowBladePalette, emission: 2.8f);
        _shatterRingInner.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _shatterRingInner.Visible = false;
        AddChild(_shatterRingInner);

        // Dark pitch-black & blood-crimson crow-feather shards scattering outward
        _shatterShards.Clear();
        ArrayMesh featherMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.09f * _scale, 0.64f * _scale, sides: 4);
        for (int i = 0; i < ShatterShardCount; i++)
        {
            float a = (i / (float)ShatterShardCount) * Mathf.Tau + VfxKit.Hash(i, 11, 3) * 0.35f;
            float elev = Mathf.Lerp(0.14f, 0.62f, VfxKit.Hash(i, 19, 7));
            Vector3 dir = new Vector3(Mathf.Cos(a), elev, Mathf.Sin(a)).Normalized();
            Vector3 spin = new Vector3(
                VfxKit.Hash(i, 23, 5) - 0.5f,
                VfxKit.Hash(i, 29, 9) - 0.5f,
                VfxKit.Hash(i, 31, 13) - 0.5f).Normalized();

            StandardMaterial3D featherMat = VfxPrimitives.CreateDarkCoreMaterial(
                PitchBlackColor,
                i % 3 == 0 ? BloodMoonPalette.Primary : ShadowBladePalette.Secondary,
                alpha: 0.96f);
            featherMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            MeshInstance3D shard = new()
            {
                Mesh = featherMesh,
                MaterialOverride = featherMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(shard);
            _shatterShards.Add(new ShardSpec(shard, dir, spin, Mathf.Lerp(3.2f, 5.8f, VfxKit.Hash(i, 41, 2)) * _scale));
        }

        _ambientFeathers = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 1.1f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: new Color(0.05f, 0.01f, 0.02f, 0.90f),
            endColor: new Color(0.55f, 0.03f, 0.08f, 0.60f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: false,
            additive: false);
        _ambientFeathers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _ambientFeathers.EmissionSphereRadius = 1.9f * _scale;
        _ambientFeathers.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_ambientFeathers);

        // Eerie crimson OmniLight3D bathing the entire arena
        _arenaCrimsonLight = VfxPrimitives.CreateDynamicLight(BloodMoonPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _arenaCrimsonLight.Position = _moonAnchorPos;
        AddChild(_arenaCrimsonLight);

        _shatterLight = VfxPrimitives.CreateDynamicLight(MentalShatterPalette.Core, energy: 0.0f, range: 10.0f * _scale);
        _shatterLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_shatterLight);
    }

    private void UpdateBloodMoonAndSeals(float t)
    {
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.65f));
        float eclipseU = VfxKit.SmoothStep(1.85f, 2.48f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(2.05f, 2.58f, t);

        Vector3 currentMoonPos = _moonBasePos.Lerp(_moonAnchorPos, riseU);
        float moonScale = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.45f)) * Mathf.Lerp(1.0f, 0.72f, eclipseU);

        if (_bloodMoonCore is not null && _bloodMoonCoreMat is not null)
        {
            _bloodMoonCore.Visible = fadeOut > 0.01f;
            _bloodMoonCore.Position = currentMoonPos;
            _bloodMoonCore.Scale = Vector3.One * moonScale;
            Color col = new Color(DeepBloodCoreColor.R, DeepBloodCoreColor.G, DeepBloodCoreColor.B, fadeOut)
                .Lerp(new Color(0.02f, 0.005f, 0.01f, fadeOut), eclipseU);
            _bloodMoonCoreMat.AlbedoColor = col;
            _bloodMoonCoreMat.Emission = col;
            _bloodMoonCoreMat.EmissionEnergyMultiplier = 1.0f * (1.0f - eclipseU) * fadeOut;
        }

        if (_bloodMoonCorona is not null)
        {
            _bloodMoonCorona.Visible = fadeOut > 0.01f && eclipseU < 0.98f;
            _bloodMoonCorona.Position = currentMoonPos;
            _bloodMoonCorona.Scale = Vector3.One * moonScale;
            VfxPrimitives.SetShaderParam(_bloodMoonCorona, "alpha_scale", 0.90f * (1.0f - eclipseU) * fadeOut);
            VfxPrimitives.SetShaderParam(_bloodMoonCorona, "dissolve", eclipseU * 0.9f);
            VfxPrimitives.SetShaderParam(_bloodMoonCorona, "emission_strength", 1.4f);
        }

        if (_eclipseMask is not null && _eclipseMaskMat is not null)
        {
            if (t < 1.80f || fadeOut <= 0.01f)
            {
                _eclipseMask.Visible = false;
            }
            else
            {
                _eclipseMask.Visible = true;
                // Dark shadow disk slides across and swallows the moon
                Vector3 slideOffset = new Vector3(Mathf.Lerp(2.1f, 0.0f, eclipseU) * _scale, 0.0f, 0.16f * _scale);
                _eclipseMask.Position = currentMoonPos + slideOffset;
                _eclipseMask.Scale = Vector3.One * Mathf.Lerp(0.85f, 1.08f, eclipseU) * fadeOut;
                _eclipseMaskMat.AlbedoColor = new Color(0.02f, 0.005f, 0.01f, 0.98f * fadeOut);
            }
        }

        if (_sharinganSkySeal is not null)
        {
            float sealIn = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.10f) / 0.35f));
            float sealFade = (1.0f - eclipseU) * fadeOut;
            _sharinganSkySeal.Visible = sealFade > 0.01f && t >= 0.10f;
            Vector3 frontNormal = new Vector3(0.0f, 0.62f, 0.78f).Normalized();
            _sharinganSkySeal.Position = currentMoonPos + frontNormal * (0.35f * _scale * moonScale);
            _sharinganSkySeal.Scale = Vector3.One * (sealIn * moonScale);
            VfxPrimitives.SetShaderParam(_sharinganSkySeal, "progress", VfxKit.Clamp01((t - 0.10f) / 0.45f));
            VfxPrimitives.SetShaderParam(_sharinganSkySeal, "emission_strength", 3.4f * sealFade);

            if (_sharinganTomoeGroup is not null)
            {
                _sharinganTomoeGroup.Rotation = new Vector3(0.0f, t * 1.75f, 0.0f);
            }
            if (_sharinganPupilMat is not null)
            {
                _sharinganPupilMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.98f * sealFade);
            }
            if (_sharinganTomoeBlackMat is not null)
            {
                _sharinganTomoeBlackMat.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.98f * sealFade);
            }
            if (_sharinganTomoeScarletMat is not null)
            {
                _sharinganTomoeScarletMat.AlbedoColor = new Color(SharinganSealPalette.Primary.R, SharinganSealPalette.Primary.G, SharinganSealPalette.Primary.B, sealFade);
                _sharinganTomoeScarletMat.EmissionEnergyMultiplier = 2.6f * sealFade;
            }
        }

        if (_sharinganGroundSeal is not null)
        {
            float gIn = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.38f));
            float gFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.50f, t);
            _sharinganGroundSeal.Visible = gFade > 0.01f;
            _sharinganGroundSeal.Scale = Vector3.One * gIn;
            VfxPrimitives.SetShaderParam(_sharinganGroundSeal, "progress", VfxKit.Clamp01(t / 0.42f));
            VfxPrimitives.SetShaderParam(_sharinganGroundSeal, "emission_strength", 2.4f * gFade);
        }

        if (_voidGroundMark is not null)
        {
            if (t < 0.68f)
            {
                _voidGroundMark.Visible = false;
            }
            else
            {
                float vIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.68f) / 0.35f));
                float vFade = 1.0f - VfxKit.SmoothStep(1.90f, 2.55f, t);
                _voidGroundMark.Visible = vFade > 0.01f;
                VfxPrimitives.SetShaderParam(_voidGroundMark, "progress", vIn);
                VfxPrimitives.SetShaderParam(_voidGroundMark, "fade", vFade);
            }
        }
    }

    private void UpdateCrossGridAndPillars(float t)
    {
        float gridFade = 1.0f - VfxKit.SmoothStep(1.70f, 2.25f, t);

        // Vertical crimson light pillars snap in during Phase 2
        for (int i = 0; i < _crimsonPillars.Count; i++)
        {
            MeshInstance3D pillar = _crimsonPillars[i];
            float pStart = 0.68f + (i % 4) * 0.05f;
            if (t < pStart || gridFade <= 0.01f)
            {
                pillar.Visible = false;
                continue;
            }

            pillar.Visible = true;
            float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - pStart) / 0.22f));
            float pulse = 1.0f + 0.14f * Mathf.Sin(t * 22.0f + i);
            pillar.Scale = new Vector3(pulse, rise, pulse);
            VfxPrimitives.SetShaderParam(pillar, "alpha_scale", 0.85f * gridFade);
            VfxPrimitives.SetShaderParam(pillar, "emission_strength", 3.2f * gridFade);
        }

        // Crossing shadow-red slash ribbons
        for (int i = 0; i < _gridRibbons.Count; i++)
        {
            GridRibbonSpec spec = _gridRibbons[i];
            float drawU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - spec.Delay) / 0.24f));
            if (t < spec.Delay || drawU <= 0.01f || gridFade <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            Vector3 mid = (spec.Start + spec.End) * 0.5f + spec.CurveOffset;
            for (int s = 0; s < RibbonSamples; s++)
            {
                float u = (s / (float)(RibbonSamples - 1)) * drawU;
                _ribbonPoints[s] = VfxKit.BezierQuad(spec.Start, mid, spec.End, u);
            }

            float width = 0.15f * _scale * gridFade;
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", 0.92f * gridFade);
            VfxPrimitives.UpdateRibbon(spec.Node, _ribbonPoints, width, width * 0.55f);
        }
    }

    private void UpdateShatterAndLights(float t)
    {
        float age = t - ImpactTime;

        // Stark pitch-black cross-crucifixion shadow ribbons snapping across TargetPos
        for (int i = 0; i < _crucifixRibbons.Count; i++)
        {
            CrucifixRibbonSpec cr = _crucifixRibbons[i];
            float cAge = age - cr.Delay;
            float cDur = 0.85f;
            if (cAge < 0.0f || cAge > cDur)
            {
                cr.Node.Visible = false;
                continue;
            }

            float snapIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(cAge / 0.12f));
            float fade = 1.0f - VfxKit.SmoothStep(0.45f, cDur, cAge);
            if (fade <= 0.01f)
            {
                cr.Node.Visible = false;
                continue;
            }

            cr.Node.Visible = true;
            Vector3 mid = (cr.Start + cr.End) * 0.5f;
            Vector3 curStart = mid.Lerp(cr.Start, snapIn);
            Vector3 curEnd = mid.Lerp(cr.End, snapIn);
            for (int s = 0; s < RibbonSamples; s++)
            {
                float u = s / (float)(RibbonSamples - 1);
                _crucifixPoints[s] = curStart.Lerp(curEnd, u);
            }

            float w = cr.Width * fade;
            cr.Material.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * fade);
            VfxPrimitives.UpdateRibbon(cr.Node, _crucifixPoints, w, w * 0.82f);
        }

        UpdateRing(_shatterRingOuter, age, 0.58f, 0.4f, 4.6f, MentalShatterPalette.Primary, 3.4f);
        UpdateRing(_shatterRingInner, age, 0.48f, 0.3f, 3.2f, ShadowBladePalette.Core, 2.8f);

        // Pitch-black & dark-crimson crow-feather shards bursting outward
        for (int i = 0; i < _shatterShards.Count; i++)
        {
            ShardSpec shard = _shatterShards[i];
            if (age < 0.0f || age > 0.82f)
            {
                shard.Node.Visible = false;
                continue;
            }

            float u = age / 0.82f;
            float fade = 1.0f - VfxKit.SmoothStep(0.38f, 1.0f, u);
            shard.Node.Visible = true;
            shard.Node.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale) + shard.Dir * (shard.Speed * age * (1.0f - 0.35f * u));
            shard.Node.Basis = new Basis(shard.SpinAxis, age * 9.5f);
            float scaleU = Mathf.Lerp(1.0f, 0.32f, u);
            shard.Node.Scale = new Vector3(1.18f * scaleU, 1.0f * scaleU, 0.24f * scaleU);

            if (shard.Node.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(PitchBlackColor.R, PitchBlackColor.G, PitchBlackColor.B, 0.96f * fade);
            }
        }

        if (_ambientFeathers is not null)
        {
            _ambientFeathers.Emitting = t >= 0.45f && t <= 1.95f;
        }

        if (_arenaCrimsonLight is not null)
        {
            float lightIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
            float lightOut = 1.0f - VfxKit.SmoothStep(1.85f, 2.55f, t);
            float pulse = 0.88f + 0.12f * Mathf.Sin(t * 6.0f);
            _arenaCrimsonLight.LightEnergy = 5.4f * lightIn * lightOut * pulse;
        }

        if (_shatterLight is not null)
        {
            _shatterLight.LightEnergy = age >= 0.0f ? 7.8f * VfxKit.Bell(age, 0.04f, 0.32f) : 0.0f;
        }
    }

    private static void UpdateRing(MeshInstance3D? ring, float age, float dur, float startScale, float endScale, Color baseColor, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age > dur)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.EaseOutCubic(age / dur);
        float fade = 1.0f - VfxKit.SmoothStep(0.28f, 1.0f, age / dur);
        ring.Visible = true;
        ring.Scale = Vector3.One * Mathf.Lerp(startScale, endScale, u);
        if (ring.MaterialOverride is StandardMaterial3D mat)
        {
            mat.AlbedoColor = new Color(baseColor.R, baseColor.G, baseColor.B, fade);
            mat.EmissionEnergyMultiplier = baseEmission * fade;
        }
    }

    private static ArrayMesh CreateTomoeCommaMesh(float orbitRadius, float headRadius)
    {
        const int tailSteps = 12;
        const int headSteps = 12;
        float tailArc = 0.78f;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Curved tapered comma tail sweeping backward along the orbit circle
        for (int i = 0; i < tailSteps; i++)
        {
            float u0 = i / (float)tailSteps;
            float u1 = (i + 1) / (float)tailSteps;
            float a0 = u0 * tailArc;
            float a1 = u1 * tailArc;

            float hw0 = headRadius * (1.0f - 0.88f * u0);
            float hw1 = headRadius * (1.0f - 0.88f * u1);

            Vector3 dir0 = new(Mathf.Cos(a0), 0.0f, Mathf.Sin(a0));
            Vector3 dir1 = new(Mathf.Cos(a1), 0.0f, Mathf.Sin(a1));

            Vector3 in0 = dir0 * Mathf.Max(0.02f, orbitRadius - hw0);
            Vector3 out0 = dir0 * (orbitRadius + hw0);
            Vector3 in1 = dir1 * Mathf.Max(0.02f, orbitRadius - hw1);
            Vector3 out1 = dir1 * (orbitRadius + hw1);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u0, 0.0f));
            st.AddVertex(in0);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u0, 1.0f));
            st.AddVertex(out0);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u1, 1.0f));
            st.AddVertex(out1);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u0, 0.0f));
            st.AddVertex(in0);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u1, 1.0f));
            st.AddVertex(out1);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(u1, 0.0f));
            st.AddVertex(in1);
        }

        // Circular comma head centered at (orbitRadius, 0, 0)
        Vector3 center = new(orbitRadius, 0.0f, 0.0f);
        for (int i = 0; i < headSteps; i++)
        {
            float th0 = (i / (float)headSteps) * Mathf.Tau;
            float th1 = ((i + 1) / (float)headSteps) * Mathf.Tau;
            Vector3 p0 = center + new Vector3(Mathf.Cos(th0) * headRadius, 0.0f, Mathf.Sin(th0) * headRadius);
            Vector3 p1 = center + new Vector3(Mathf.Cos(th1) * headRadius, 0.0f, Mathf.Sin(th1) * headRadius);

            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(0.5f, 0.5f));
            st.AddVertex(center);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(0.0f, 0.5f));
            st.AddVertex(p0);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(1.0f, 0.5f));
            st.AddVertex(p1);
        }

        return st.Commit();
    }
}
