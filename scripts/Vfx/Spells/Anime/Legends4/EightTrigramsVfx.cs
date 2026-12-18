using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Naruto — Eight Trigrams 64 Palms (Hakke Rokujuyon Sho) VFX:
/// Phase 1 (0.0–0.65s): Giant Eight Trigrams / Bagua floor mandala (radius = 3.0m) blooms beneath
/// TargetPos with outer cyan-gold 8-point rune seal, concentric golden torus divisions, 8 radial
/// trigram spokes + outer Bagua trigram bar triads, and a contrasting dark-navy &amp; cyan yin-yang center disc.
/// Phase 2 (0.65–1.85s): 8 staggered Gentle Fist chakra palm bursts strike TargetPos from alternating
/// octants around the Bagua ring (climax ImpactTime = 1.05s) with forward-tilted cyan-white shock rings,
/// dark-backed palm slash arcs, twin spiraling cerulean-azure chakra wind ribbons (Twin Lion Fists),
/// and crisp blue-white chakra star sparks.
/// Phase 3 (1.85–2.55s): Final golden-cyan expanding palm shockwave sweeps to the Bagua edge before fading.
/// </summary>
[VfxSpell("eight_trigrams_64_palms")]
public sealed partial class EightTrigramsVfx : VfxBaseEffect
{
    private const float Phase1End = 0.65f;
    private const float Phase3Start = 1.85f;
    private const int OctantCount = 8;
    private const int TwinRibbonSamples = 26;
    private const int PalmStrikeSamples = 8;

    private static readonly int[] OctantStrikeOrder = { 0, 4, 2, 6, 1, 5, 3, 7 };

    private static readonly Color DarkNavyColor = new(0.025f, 0.055f, 0.16f, 1.0f);

    private static readonly VfxPalette ByakuganCyanPalette = new(
        Core: new Color(0.95f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.24f, 0.86f, 1.00f, 1.0f),
        Secondary: new Color(0.09f, 0.42f, 0.95f, 1.0f),
        DarkAccent: new Color(0.025f, 0.075f, 0.22f, 1.0f),
        LightColor: new Color(0.50f, 0.92f, 1.00f, 1.0f));

    private static readonly VfxPalette BaguaGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
        Primary: new Color(0.98f, 0.78f, 0.22f, 1.0f),
        Secondary: new Color(0.76f, 0.46f, 0.10f, 1.0f),
        DarkAccent: new Color(0.12f, 0.08f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.86f, 0.42f, 1.0f));

    private sealed class PalmBurstSpec
    {
        public required int OctantIndex { get; init; }
        public required float StartTime { get; init; }
        public required float Duration { get; init; }
        public required Vector3 Origin { get; init; }
        public required Vector3 HitPoint { get; init; }
        public required Vector3 StrikeDir { get; init; }
        public required MeshInstance3D StreakRibbon { get; init; }
        public required MeshInstance3D ShockRing { get; init; }
        public required StandardMaterial3D ShockRingMat { get; init; }
        public required MeshInstance3D SlashBacking { get; init; }
        public required StandardMaterial3D SlashBackingMat { get; init; }
        public required MeshInstance3D SlashArc { get; init; }
    }

    private readonly List<MeshInstance3D> _spokes = new();
    private readonly List<MeshInstance3D> _trigramBars = new();
    private readonly List<StandardMaterial3D> _trigramBarMats = new();
    private readonly List<PalmBurstSpec> _palmBursts = new();
    private readonly Vector3[] _twinBufferA = new Vector3[TwinRibbonSamples];
    private readonly Vector3[] _twinBufferB = new Vector3[TwinRibbonSamples];
    private readonly Vector3[] _strikeBuffer = new Vector3[PalmStrikeSamples];

    private float _scale;
    private float _mandalaRadius;
    private Vector3 _targetPos;

    private MeshInstance3D? _mandalaBacking;
    private StandardMaterial3D? _mandalaBackingMat;
    private MeshInstance3D? _baguaRuneSeal;
    private MeshInstance3D? _innerGoldRing;
    private StandardMaterial3D? _innerGoldRingMat;
    private MeshInstance3D? _midGoldRing;
    private StandardMaterial3D? _midGoldRingMat;
    private Node3D? _yinYangRoot;
    private StandardMaterial3D? _yinYangDarkMat;
    private StandardMaterial3D? _yinYangLightMat;

    private MeshInstance3D? _twinRibbonA;
    private MeshInstance3D? _twinRibbonB;
    private MeshInstance3D? _twinBackA;
    private MeshInstance3D? _twinBackB;
    private Node3D? _lionFistHeadA;
    private Node3D? _lionFistHeadB;

    private MeshInstance3D? _finalShockRing;
    private StandardMaterial3D? _finalShockMat;
    private MeshInstance3D? _finalTorusRing;
    private StandardMaterial3D? _finalTorusMat;

    private CpuParticles3D? _continuousChakraSparks;
    private OmniLight3D? _mandalaLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _mandalaRadius = 3.0f * _scale;
        _targetPos = Context.TargetPos;

        SetupBaguaMandala();
        SetupYinYangDisc();
        SetupPalmBursts();
        SetupTwinLionRibbons();
        SetupFinalWaveAndParticles();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.30f, -2.2f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            bool isCenter = points[i].DistanceSquaredTo(_targetPos) < 0.09f;
            CpuParticles3D chakraSparks = VfxPrimitives.CreateParticleBurst(
                count: isCenter ? 52 : 16,
                lifetime: isCenter ? 0.80f : 0.62f,
                speedMin: 2.8f * _scale,
                speedMax: (isCenter ? 7.6f : 4.5f) * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.22f * _scale,
                startColor: ByakuganCyanPalette.Core,
                endColor: ByakuganCyanPalette.Primary,
                gravity: new Vector3(0.0f, -1.6f, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            chakraSparks.Position = points[i] + Vector3.Up * (0.75f * _scale);
            AddChild(chakraSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateBaguaMandala(t);
        UpdatePalmBursts(t);
        UpdateTwinLionRibbons(t);
        UpdateFinalWaveAndLights(t);
    }

    private void SetupBaguaMandala()
    {
        // Subtle dark-navy floor backing so cyan-gold Bagua lines stay razor-crisp over sunlit grass
        _mandalaBackingMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(DarkNavyColor.R, DarkNavyColor.G, DarkNavyColor.B, 0.56f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            RenderPriority = 0
        };
        _mandalaBacking = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = _mandalaRadius * 0.98f,
                BottomRadius = _mandalaRadius * 0.98f,
                Height = 0.014f,
                RadialSegments = 48
            },
            MaterialOverride = _mandalaBackingMat,
            Position = _targetPos + Vector3.Up * 0.036f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_mandalaBacking);

        _baguaRuneSeal = VfxPrimitives.CreateRuneSeal(
            radius: _mandalaRadius,
            palette: ByakuganCyanPalette,
            starPoints: 8,
            spinSpeed: 0.28f,
            emission: 1.80f);
        VfxPrimitives.SetShaderParam(_baguaRuneSeal, "ring_count", 4.0f);
        _baguaRuneSeal.Position = _targetPos + Vector3.Up * 0.058f;
        AddChild(_baguaRuneSeal);

        _innerGoldRing = VfxPrimitives.CreateTorusRing(1.18f * _scale, 0.032f * _scale, BaguaGoldPalette, emission: 1.65f);
        _innerGoldRingMat = _innerGoldRing.MaterialOverride as StandardMaterial3D;
        _innerGoldRing.Position = _targetPos + Vector3.Up * 0.072f;
        _innerGoldRing.Scale = new Vector3(1.0f, 0.25f, 1.0f);
        AddChild(_innerGoldRing);

        _midGoldRing = VfxPrimitives.CreateTorusRing(2.12f * _scale, 0.038f * _scale, BaguaGoldPalette, emission: 1.68f);
        _midGoldRingMat = _midGoldRing.MaterialOverride as StandardMaterial3D;
        _midGoldRing.Position = _targetPos + Vector3.Up * 0.072f;
        _midGoldRing.Scale = new Vector3(1.0f, 0.25f, 1.0f);
        AddChild(_midGoldRing);

        // 8 radial golden-cyan trigram spokes & Bagua bar triads
        Vector3[] spokePts = new Vector3[2];
        for (int i = 0; i < OctantCount; i++)
        {
            float angle = (i / (float)OctantCount) * Mathf.Tau;
            Vector3 dir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            MeshInstance3D spoke = VfxPrimitives.CreateDynamicRibbon(
                i % 2 == 0 ? BaguaGoldPalette : ByakuganCyanPalette,
                emission: 1.68f,
                jitterAmp: 0.01f);
            VfxPrimitives.SetShaderParam(spoke, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(spoke, "fade_ends", 0.06f);
            spokePts[0] = _targetPos + dir * (0.76f * _scale) + Vector3.Up * 0.076f;
            spokePts[1] = _targetPos + dir * (2.88f * _scale) + Vector3.Up * 0.076f;
            VfxPrimitives.UpdateRibbon(spoke, spokePts, 0.08f * _scale, 0.08f * _scale);
            AddChild(spoke);
            _spokes.Add(spoke);

            // 3 trigram lines per octant (yin/yang split pattern)
            float trigramAngle = angle + Mathf.Tau / (OctantCount * 2.0f);
            Vector3 triDir = new(Mathf.Cos(trigramAngle), 0.0f, Mathf.Sin(trigramAngle));
            for (int line = 0; line < 3; line++)
            {
                bool broken = ((i >> line) & 1) == 1;
                float rLine = (2.32f + line * 0.16f) * _scale;
                Color barCol = line == 1 ? ByakuganCyanPalette.Primary : BaguaGoldPalette.Primary;
                StandardMaterial3D barMat = VfxPrimitives.CreateEmissiveMaterial(barCol, emissionEnergy: 1.55f, additive: true, unshaded: true);

                if (broken)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        MeshInstance3D halfBar = CreateTrigramBar(0.24f * _scale, 0.045f * _scale, barMat);
                        Vector3 tangent = new(-triDir.Z, 0.0f, triDir.X);
                        halfBar.Position = _targetPos + triDir * rLine + tangent * (side * 0.17f * _scale) + Vector3.Up * 0.078f;
                        halfBar.Basis = SafeLookAt(triDir, Vector3.Up);
                        AddChild(halfBar);
                        _trigramBars.Add(halfBar);
                        _trigramBarMats.Add(barMat);
                    }
                }
                else
                {
                    MeshInstance3D solidBar = CreateTrigramBar(0.58f * _scale, 0.045f * _scale, barMat);
                    solidBar.Position = _targetPos + triDir * rLine + Vector3.Up * 0.078f;
                    solidBar.Basis = SafeLookAt(triDir, Vector3.Up);
                    AddChild(solidBar);
                    _trigramBars.Add(solidBar);
                    _trigramBarMats.Add(barMat);
                }
            }
        }
    }

    private void SetupYinYangDisc()
    {
        _yinYangRoot = new Node3D
        {
            Position = _targetPos + Vector3.Up * 0.084f
        };

        float radius = 0.72f * _scale;
        ArrayMesh halfMesh = CreateYinYangHalfMesh(radius);

        _yinYangLightMat = VfxPrimitives.CreateEmissiveMaterial(ByakuganCyanPalette.Primary, emissionEnergy: 1.55f, additive: true, unshaded: true);
        _yinYangLightMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _yinYangLightMat.RenderPriority = 1;

        _yinYangDarkMat = VfxPrimitives.CreateDarkCoreMaterial(DarkNavyColor, ByakuganCyanPalette.Primary, alpha: 0.96f);
        _yinYangDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _yinYangDarkMat.RenderPriority = 2;

        MeshInstance3D lightHalf = new()
        {
            Mesh = halfMesh,
            MaterialOverride = _yinYangLightMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        MeshInstance3D darkHalf = new()
        {
            Mesh = halfMesh,
            MaterialOverride = _yinYangDarkMat,
            Basis = new Basis(Vector3.Up, Mathf.Pi),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        CylinderMesh eyeDotMesh = new()
        {
            TopRadius = radius * 0.14f,
            BottomRadius = radius * 0.14f,
            Height = 0.01f,
            RadialSegments = 18
        };
        MeshInstance3D darkDot = new()
        {
            Mesh = eyeDotMesh,
            MaterialOverride = _yinYangDarkMat,
            Position = new Vector3(0.0f, 0.004f, -radius * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        MeshInstance3D lightDot = new()
        {
            Mesh = eyeDotMesh,
            MaterialOverride = _yinYangLightMat,
            Position = new Vector3(0.0f, 0.004f, radius * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        _yinYangRoot.AddChild(lightHalf);
        _yinYangRoot.AddChild(darkHalf);
        _yinYangRoot.AddChild(darkDot);
        _yinYangRoot.AddChild(lightDot);
        AddChild(_yinYangRoot);
    }

    private void SetupPalmBursts()
    {
        for (int i = 0; i < OctantCount; i++)
        {
            int octant = OctantStrikeOrder[i];
            float angle = (octant / (float)OctantCount) * Mathf.Tau;
            Vector3 octDir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            float hOrigin = (0.72f + (i % 3) * 0.24f) * _scale;
            float hHit = (0.86f + (i % 2) * 0.20f) * _scale;
            Vector3 origin = _targetPos + octDir * (2.25f * _scale) + Vector3.Up * hOrigin;
            Vector3 hitPoint = _targetPos - octDir * (0.18f * _scale) + Vector3.Up * hHit;
            Vector3 strikeDir = (hitPoint - origin).Normalized();

            MeshInstance3D streak = VfxPrimitives.CreateDynamicRibbon(
                i % 2 == 0 ? ByakuganCyanPalette : BaguaGoldPalette,
                emission: 1.78f,
                jitterAmp: 0.04f);
            VfxPrimitives.SetShaderParam(streak, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(streak, "fade_ends", 0.08f);
            streak.Visible = false;
            AddChild(streak);

            MeshInstance3D shockRing = VfxPrimitives.CreateShockRing(
                0.22f * _scale,
                0.68f * _scale,
                ByakuganCyanPalette,
                emission: 1.72f);
            StandardMaterial3D? shockMat = shockRing.MaterialOverride as StandardMaterial3D;
            shockRing.Position = hitPoint;
            shockRing.Basis = SafeLookAt(strikeDir, Vector3.Up) * new Basis(Vector3.Right, Mathf.Pi * 0.5f);
            shockRing.Visible = false;
            AddChild(shockRing);

            float slashRoll = (i % 2 == 0 ? 1.0f : -1.0f) * (0.28f + (i % 3) * 0.14f);
            Basis slashBasis = SafeLookAt(strikeDir, Vector3.Up) * new Basis(Vector3.Forward, slashRoll);

            MeshInstance3D slashBacking = VfxPrimitives.CreateSlashArc(
                radius: 1.15f * _scale,
                arcAngleDeg: 135.0f,
                thickness: 0.42f * _scale,
                palette: ByakuganCyanPalette,
                emission: 0.0f);
            StandardMaterial3D backingMat = VfxPrimitives.CreateDarkCoreMaterial(DarkNavyColor, ByakuganCyanPalette.Primary, alpha: 0.86f);
            backingMat.RenderPriority = 0;
            backingMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            slashBacking.MaterialOverride = backingMat;
            slashBacking.Position = hitPoint;
            slashBacking.Basis = slashBasis;
            slashBacking.Visible = false;
            AddChild(slashBacking);

            MeshInstance3D slashArc = VfxPrimitives.CreateSlashArc(
                radius: 1.15f * _scale,
                arcAngleDeg: 130.0f,
                thickness: 0.32f * _scale,
                palette: i % 2 == 0 ? ByakuganCyanPalette : BaguaGoldPalette,
                emission: 1.78f);
            if (slashArc.MaterialOverride is Material slashMat)
            {
                slashMat.RenderPriority = 1;
            }
            slashArc.Position = hitPoint;
            slashArc.Basis = slashBasis;
            slashArc.Visible = false;
            AddChild(slashArc);

            _palmBursts.Add(new PalmBurstSpec
            {
                OctantIndex = octant,
                StartTime = Phase1End + i * 0.092f,
                Duration = 0.42f,
                Origin = origin,
                HitPoint = hitPoint,
                StrikeDir = strikeDir,
                StreakRibbon = streak,
                ShockRing = shockRing,
                ShockRingMat = shockMat!,
                SlashBacking = slashBacking,
                SlashBackingMat = backingMat,
                SlashArc = slashArc
            });
        }
    }

    private void SetupTwinLionRibbons()
    {
        // Twin spiraling cerulean-azure chakra wind ribbons (width 0.34f) + dark-navy contrast backing
        _twinBackA = VfxPrimitives.CreateDynamicRibbon(ByakuganCyanPalette, emission: 0.0f, jitterAmp: 0.0f);
        _twinBackB = VfxPrimitives.CreateDynamicRibbon(ByakuganCyanPalette, emission: 0.0f, jitterAmp: 0.0f);
        StandardMaterial3D darkRibMat = VfxPrimitives.CreateDarkCoreMaterial(DarkNavyColor, ByakuganCyanPalette.Primary, alpha: 0.78f);
        darkRibMat.RenderPriority = 0;
        darkRibMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _twinBackA.MaterialOverride = darkRibMat;
        _twinBackB.MaterialOverride = darkRibMat;
        _twinBackA.Visible = false;
        _twinBackB.Visible = false;
        AddChild(_twinBackA);
        AddChild(_twinBackB);

        _twinRibbonA = VfxPrimitives.CreateDynamicRibbon(ByakuganCyanPalette, emission: 2.15f, jitterAmp: 0.05f);
        _twinRibbonB = VfxPrimitives.CreateDynamicRibbon(ByakuganCyanPalette, emission: 2.15f, jitterAmp: 0.05f);
        if (_twinRibbonA.MaterialOverride is Material matA)
        {
            matA.RenderPriority = 1;
        }
        if (_twinRibbonB.MaterialOverride is Material matB)
        {
            matB.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_twinRibbonA, "core_width", 0.32f);
        VfxPrimitives.SetShaderParam(_twinRibbonB, "core_width", 0.32f);
        VfxPrimitives.SetShaderParam(_twinRibbonA, "fade_ends", 0.08f);
        VfxPrimitives.SetShaderParam(_twinRibbonB, "fade_ends", 0.08f);
        _twinRibbonA.Visible = false;
        _twinRibbonB.Visible = false;
        AddChild(_twinRibbonA);
        AddChild(_twinRibbonB);

        // Twin Lion Fist chakra crests riding at the ribbon leading tips
        _lionFistHeadA = BuildLionFistCrest();
        _lionFistHeadB = BuildLionFistCrest();
        _lionFistHeadA.Visible = false;
        _lionFistHeadB.Visible = false;
        AddChild(_lionFistHeadA);
        AddChild(_lionFistHeadB);
    }

    private Node3D BuildLionFistCrest()
    {
        Node3D root = new();
        Material crystalMat = VfxPrimitives.CreateCrystalMaterial(ByakuganCyanPalette, alpha: 0.90f, emission: 1.75f);
        StandardMaterial3D darkManeMat = VfxPrimitives.CreateDarkCoreMaterial(DarkNavyColor, ByakuganCyanPalette.Primary, alpha: 0.94f);
        darkManeMat.RenderPriority = 2;

        ArrayMesh snoutMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.22f * _scale, 0.70f * _scale, 5);
        ArrayMesh maneMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f * _scale, 0.44f * _scale, 4);

        MeshInstance3D snout = new()
        {
            Mesh = snoutMesh,
            MaterialOverride = crystalMat,
            Basis = new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
            Position = new Vector3(0.0f, 0.0f, 0.25f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(snout);

        for (int m = 0; m < 4; m++)
        {
            float roll = (m / 4.0f) * Mathf.Tau + 0.35f;
            MeshInstance3D mane = new()
            {
                Mesh = maneMesh,
                MaterialOverride = m % 2 == 0 ? crystalMat : darkManeMat,
                Basis = new Basis(Vector3.Forward, roll) * new Basis(Vector3.Right, 0.72f),
                Position = new Vector3(Mathf.Cos(roll) * 0.12f * _scale, Mathf.Sin(roll) * 0.12f * _scale, 0.10f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            root.AddChild(mane);
        }

        return root;
    }

    private void SetupFinalWaveAndParticles()
    {
        _finalShockRing = VfxPrimitives.CreateShockRing(0.35f * _scale, 1.10f * _scale, BaguaGoldPalette, emission: 1.75f);
        _finalShockMat = _finalShockRing.MaterialOverride as StandardMaterial3D;
        _finalShockRing.Position = _targetPos + Vector3.Up * 0.10f;
        _finalShockRing.Visible = false;
        AddChild(_finalShockRing);

        _finalTorusRing = VfxPrimitives.CreateTorusRing(1.0f * _scale, 0.055f * _scale, ByakuganCyanPalette, emission: 1.70f);
        _finalTorusMat = _finalTorusRing.MaterialOverride as StandardMaterial3D;
        _finalTorusRing.Position = _targetPos + Vector3.Up * 0.16f;
        _finalTorusRing.Scale = new Vector3(1.0f, 0.32f, 1.0f);
        _finalTorusRing.Visible = false;
        AddChild(_finalTorusRing);

        _continuousChakraSparks = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.58f,
            speedMin: 2.0f * _scale,
            speedMax: 5.5f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ByakuganCyanPalette.Core,
            endColor: ByakuganCyanPalette.Primary,
            gravity: new Vector3(0.0f, 1.2f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _continuousChakraSparks.Position = _targetPos + Vector3.Up * (0.75f * _scale);
        _continuousChakraSparks.Emitting = false;
        AddChild(_continuousChakraSparks);

        _mandalaLight = VfxPrimitives.CreateDynamicLight(ByakuganCyanPalette.LightColor, energy: 0.0f, range: 6.2f * _scale);
        _mandalaLight.Position = _targetPos + Vector3.Up * (0.95f * _scale);
        AddChild(_mandalaLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(BaguaGoldPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _impactLight.Position = _targetPos + Vector3.Up * (1.25f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateBaguaMandala(float t)
    {
        float bloom = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float fade = 1.0f - VfxKit.SmoothStep(Phase3Start + 0.15f, Duration, t);
        float alpha = VfxKit.Clamp01(bloom * fade);

        if (_mandalaBacking is not null && _mandalaBackingMat is not null)
        {
            _mandalaBacking.Visible = alpha > 0.01f;
            _mandalaBacking.Scale = new Vector3(bloom, 1.0f, bloom);
            _mandalaBackingMat.AlbedoColor = new Color(DarkNavyColor.R, DarkNavyColor.G, DarkNavyColor.B, 0.56f * alpha);
        }

        if (_baguaRuneSeal is not null)
        {
            _baguaRuneSeal.Visible = alpha > 0.01f;
            float s = Mathf.Lerp(0.32f, 1.0f, bloom);
            _baguaRuneSeal.Scale = new Vector3(s, 1.0f, s);
            VfxPrimitives.SetShaderParam(_baguaRuneSeal, "progress", alpha);
        }

        if (_innerGoldRing is not null && _innerGoldRingMat is not null)
        {
            _innerGoldRing.Visible = alpha > 0.01f;
            _innerGoldRing.Scale = new Vector3(bloom, 0.25f, bloom);
            _innerGoldRing.Basis = new Basis(Vector3.Up, t * 0.45f);
            Color c = BaguaGoldPalette.Primary;
            _innerGoldRingMat.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
        }

        if (_midGoldRing is not null && _midGoldRingMat is not null)
        {
            _midGoldRing.Visible = alpha > 0.01f;
            _midGoldRing.Scale = new Vector3(bloom, 0.25f, bloom);
            _midGoldRing.Basis = new Basis(Vector3.Up, -t * 0.32f);
            Color c = BaguaGoldPalette.Primary;
            _midGoldRingMat.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
        }

        for (int i = 0; i < _spokes.Count; i++)
        {
            _spokes[i].Visible = alpha > 0.02f;
            VfxPrimitives.SetShaderParam(_spokes[i], "alpha_scale", alpha * 0.90f);
        }

        float trigramReveal = VfxKit.SmoothStep(0.18f, 0.55f, t) * fade;
        for (int i = 0; i < _trigramBars.Count; i++)
        {
            _trigramBars[i].Visible = trigramReveal > 0.02f;
            Color c = _trigramBarMats[i].Emission;
            _trigramBarMats[i].AlbedoColor = new Color(c.R, c.G, c.B, trigramReveal);
        }

        if (_yinYangRoot is not null && _yinYangDarkMat is not null && _yinYangLightMat is not null)
        {
            _yinYangRoot.Visible = alpha > 0.02f;
            float discScale = Mathf.Lerp(0.15f, 1.0f, bloom);
            _yinYangRoot.Scale = new Vector3(discScale, 1.0f, discScale);
            _yinYangRoot.Basis = new Basis(Vector3.Up, t * 0.72f);
            _yinYangDarkMat.AlbedoColor = new Color(DarkNavyColor.R, DarkNavyColor.G, DarkNavyColor.B, 0.96f * alpha);
            Color lc = ByakuganCyanPalette.Primary;
            _yinYangLightMat.AlbedoColor = new Color(lc.R, lc.G, lc.B, alpha);
        }
    }

    private void UpdatePalmBursts(float t)
    {
        for (int i = 0; i < _palmBursts.Count; i++)
        {
            PalmBurstSpec spec = _palmBursts[i];
            float age = t - spec.StartTime;
            bool active = age >= 0.0f && age <= spec.Duration;

            spec.StreakRibbon.Visible = active;
            spec.ShockRing.Visible = active;
            spec.SlashBacking.Visible = active;
            spec.SlashArc.Visible = active;

            if (!active)
            {
                continue;
            }

            float u = VfxKit.Clamp01(age / spec.Duration);
            float punch = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.35f));
            float fade = 1.0f - VfxKit.SmoothStep(0.45f, 1.0f, u);

            Vector3 tip = spec.Origin.Lerp(spec.HitPoint, punch);
            Vector3 tail = spec.Origin.Lerp(spec.HitPoint, VfxKit.Clamp01(punch - 0.55f));
            for (int k = 0; k < PalmStrikeSamples; k++)
            {
                float frac = k / (float)(PalmStrikeSamples - 1);
                _strikeBuffer[k] = tail.Lerp(tip, frac);
            }
            VfxPrimitives.UpdateRibbon(spec.StreakRibbon, _strikeBuffer, 0.08f * _scale, 0.24f * _scale);
            VfxPrimitives.SetShaderParam(spec.StreakRibbon, "alpha_scale", fade);

            float ringScale = Mathf.Lerp(0.32f, 1.55f, VfxKit.EaseOutCubic(u));
            spec.ShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            spec.ShockRing.Position = spec.HitPoint + spec.StrikeDir * (u * 0.28f * _scale);
            Color rc = ByakuganCyanPalette.Primary;
            spec.ShockRingMat.AlbedoColor = new Color(rc.R, rc.G, rc.B, fade * 0.92f);

            spec.SlashBackingMat.AlbedoColor = new Color(DarkNavyColor.R, DarkNavyColor.G, DarkNavyColor.B, 0.86f * fade);
            VfxPrimitives.SetShaderParam(spec.SlashArc, "progress", 0.20f + 0.80f * VfxKit.Clamp01(u * 1.45f));
            VfxPrimitives.SetShaderParam(spec.SlashArc, "alpha_scale", fade);
        }

        if (_continuousChakraSparks is not null)
        {
            _continuousChakraSparks.Emitting = t >= Phase1End && t <= 1.58f;
        }
    }

    private void UpdateTwinLionRibbons(float t)
    {
        float env = VfxKit.Span(t, Phase1End - 0.08f, Phase3Start + 0.25f, 0.20f);
        bool visible = env > 0.02f;

        if (_twinRibbonA is not null)
        {
            _twinRibbonA.Visible = visible;
        }
        if (_twinRibbonB is not null)
        {
            _twinRibbonB.Visible = visible;
        }
        if (_twinBackA is not null)
        {
            _twinBackA.Visible = visible;
        }
        if (_twinBackB is not null)
        {
            _twinBackB.Visible = visible;
        }
        if (_lionFistHeadA is not null)
        {
            _lionFistHeadA.Visible = visible;
        }
        if (_lionFistHeadB is not null)
        {
            _lionFistHeadB.Visible = visible;
        }

        if (!visible)
        {
            return;
        }

        float growth = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (Phase1End - 0.08f)) / 0.45f));
        float spinPhase = t * 5.4f;

        for (int k = 0; k < TwinRibbonSamples; k++)
        {
            float u = (k / (float)(TwinRibbonSamples - 1)) * growth;
            float angleA = spinPhase + u * Mathf.Tau * 1.85f;
            float angleB = angleA + Mathf.Pi;
            float r = Mathf.Lerp(1.65f, 0.82f, u * 0.65f) * _scale;
            float y = Mathf.Clamp((0.25f + u * 2.75f) * _scale, 0.10f, 3.85f);

            _twinBufferA[k] = _targetPos + new Vector3(Mathf.Cos(angleA) * r, y, Mathf.Sin(angleA) * r);
            _twinBufferB[k] = _targetPos + new Vector3(Mathf.Cos(angleB) * r, y, Mathf.Sin(angleB) * r);
        }

        VfxPrimitives.UpdateRibbon(_twinRibbonA!, _twinBufferA, 0.10f * _scale, 0.34f * _scale);
        VfxPrimitives.UpdateRibbon(_twinRibbonB!, _twinBufferB, 0.10f * _scale, 0.34f * _scale);
        VfxPrimitives.UpdateRibbon(_twinBackA!, _twinBufferA, 0.08f * _scale, 0.24f * _scale);
        VfxPrimitives.UpdateRibbon(_twinBackB!, _twinBufferB, 0.08f * _scale, 0.24f * _scale);
        VfxPrimitives.SetShaderParam(_twinRibbonA, "alpha_scale", env);
        VfxPrimitives.SetShaderParam(_twinRibbonB, "alpha_scale", env);

        Vector3 headPosA = _twinBufferA[TwinRibbonSamples - 1];
        Vector3 headTanA = headPosA - _twinBufferA[TwinRibbonSamples - 2];
        if (_lionFistHeadA is not null)
        {
            _lionFistHeadA.Position = headPosA;
            _lionFistHeadA.Basis = SafeLookAt(headTanA, Vector3.Up);
            _lionFistHeadA.Scale = Vector3.One * env;
        }

        Vector3 headPosB = _twinBufferB[TwinRibbonSamples - 1];
        Vector3 headTanB = headPosB - _twinBufferB[TwinRibbonSamples - 2];
        if (_lionFistHeadB is not null)
        {
            _lionFistHeadB.Position = headPosB;
            _lionFistHeadB.Basis = SafeLookAt(headTanB, Vector3.Up);
            _lionFistHeadB.Scale = Vector3.One * env;
        }
    }

    private void UpdateFinalWaveAndLights(float t)
    {
        float waveAge = t - (Phase3Start - 0.10f);
        const float waveDur = 0.68f;
        bool waveVisible = waveAge >= 0.0f && waveAge <= waveDur;

        if (_finalShockRing is not null && _finalShockMat is not null)
        {
            _finalShockRing.Visible = waveVisible;
            if (waveVisible)
            {
                float u = VfxKit.Clamp01(waveAge / waveDur);
                float s = Mathf.Lerp(0.32f, 2.75f, VfxKit.EaseOutCubic(u));
                _finalShockRing.Scale = new Vector3(s, 1.0f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u);
                Color c = BaguaGoldPalette.Primary;
                _finalShockMat.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }

        if (_finalTorusRing is not null && _finalTorusMat is not null)
        {
            _finalTorusRing.Visible = waveVisible;
            if (waveVisible)
            {
                float u = VfxKit.Clamp01(waveAge / waveDur);
                float s = Mathf.Lerp(0.35f, 3.05f, VfxKit.EaseOutCubic(u));
                _finalTorusRing.Scale = new Vector3(s, 0.30f, s);
                float a = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, u);
                Color c = ByakuganCyanPalette.Primary;
                _finalTorusMat.AlbedoColor = new Color(c.R, c.G, c.B, a);
            }
        }

        if (_mandalaLight is not null)
        {
            float env = VfxKit.Span(t, 0.0f, Duration, 0.25f);
            _mandalaLight.LightEnergy = Mathf.Min(4.2f, 2.2f * env);
        }

        if (_impactLight is not null)
        {
            float env = VfxKit.Span(t, Phase1End, Phase3Start + 0.20f, 0.22f);
            _impactLight.LightEnergy = Mathf.Min(4.2f, 3.5f * env);
        }
    }

    private static MeshInstance3D CreateTrigramBar(float length, float width, Material mat)
    {
        return new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(length, 0.014f, width) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    private static ArrayMesh CreateYinYangHalfMesh(float radius)
    {
        const int steps = 28;
        float halfR = radius * 0.5f;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 prevInner = EvaluateSCurve(0.0f, radius, halfR);
        Vector3 prevOuter = EvaluateOuterArc(0.0f, radius);

        for (int i = 1; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector3 currInner = EvaluateSCurve(u, radius, halfR);
            Vector3 currOuter = EvaluateOuterArc(u, radius);

            AddFlatTri(st, prevInner, prevOuter, currOuter);
            AddFlatTri(st, prevInner, currOuter, currInner);

            prevInner = currInner;
            prevOuter = currOuter;
        }

        return st.Commit();
    }

    private static Vector3 EvaluateOuterArc(float u, float r)
    {
        float theta = Mathf.Lerp(-Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, u);
        return new Vector3(Mathf.Cos(theta) * r, 0.0f, Mathf.Sin(theta) * r);
    }

    private static Vector3 EvaluateSCurve(float u, float r, float halfR)
    {
        if (u <= 0.5f)
        {
            float s = u * 2.0f;
            float ang = Mathf.Lerp(-Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, s);
            return new Vector3(Mathf.Cos(ang) * halfR, 0.0f, -halfR + Mathf.Sin(ang) * halfR);
        }
        else
        {
            float s = (u - 0.5f) * 2.0f;
            float ang = Mathf.Lerp(-Mathf.Pi * 0.5f, -Mathf.Pi * 1.5f, s);
            return new Vector3(Mathf.Cos(ang) * halfR, 0.0f, halfR + Mathf.Sin(ang) * halfR);
        }
    }

    private static void AddFlatTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c)
    {
        st.SetNormal(Vector3.Up);
        st.SetUV(Vector2.Zero);
        st.AddVertex(a);
        st.SetNormal(Vector3.Up);
        st.SetUV(Vector2.Right);
        st.AddVertex(b);
        st.SetNormal(Vector3.Up);
        st.SetUV(Vector2.One);
        st.AddVertex(c);
    }

    private static Basis SafeLookAt(Vector3 forward, Vector3? preferredUp = null)
    {
        Vector3 dir = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
        Vector3 up = preferredUp.HasValue && preferredUp.Value.LengthSquared() > 1e-6f
            ? preferredUp.Value.Normalized()
            : Vector3.Up;

        if (Mathf.Abs(dir.Dot(up)) > 0.985f)
        {
            up = Mathf.Abs(dir.Dot(Vector3.Forward)) < 0.95f ? Vector3.Forward : Vector3.Right;
        }

        return Basis.LookingAt(dir, up);
    }
}
