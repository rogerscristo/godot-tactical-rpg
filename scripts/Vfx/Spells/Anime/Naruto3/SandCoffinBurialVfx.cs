using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Sand Coffin &amp; Sand Burial (Sabaku Kyu / Sabaku Soso) VFX:
/// whips 6 golden desert-sand stream ribbons from a swirling vortex to encase the target inside a
/// sculpted 4-sided sandstone sarcophagus pyramid orbited by 10 sandstone chunks, violently
/// implodes the prison at ImpactTime, and detonates into billowing mix-blended desert dust clouds,
/// fractured earth cracks, ballistic sandstone boulders, and a heavy seismic dust ring.
/// </summary>
[VfxSpell("sand_coffin_burial")]
public sealed partial class SandCoffinBurialVfx : VfxBaseEffect
{
    private const int SandRibbonCount = 6;
    private const int SandRibbonSamples = 16;
    private const int ChunkCount = 10;
    private const int DustCloudCount = 12;

    // Warm desert-sand palette (ochre gold, warm sandstone, deep umber — earthy, non-neon)
    private static readonly Color OchreGold = new(0.878f, 0.706f, 0.392f, 1.0f);     // #E0B464
    private static readonly Color WarmSandstone = new(0.710f, 0.490f, 0.208f, 1.0f); // #B57D35
    private static readonly Color DeepUmber = new(0.361f, 0.231f, 0.078f, 1.0f);     // #5C3B14

    private static readonly VfxPalette DesertSandPalette = new(
        Core: OchreGold,
        Primary: WarmSandstone,
        Secondary: DeepUmber,
        DarkAccent: new Color(0.18f, 0.11f, 0.04f, 1.0f),
        LightColor: new Color(0.92f, 0.75f, 0.44f, 1.0f));

    private sealed class ChunkSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly float BaseAngle;
        public readonly float OrbitRadius;
        public readonly float OrbitHeight;
        public readonly float EjectDistance;
        public readonly float EjectHeight;
        public readonly float BaseScale;
        public readonly Vector3 SpinAxis;

        public ChunkSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            float baseAngle,
            float orbitRadius,
            float orbitHeight,
            float ejectDistance,
            float ejectHeight,
            float baseScale,
            Vector3 spinAxis)
        {
            Node = node;
            Material = material;
            BaseAngle = baseAngle;
            OrbitRadius = orbitRadius;
            OrbitHeight = orbitHeight;
            EjectDistance = ejectDistance;
            EjectHeight = ejectHeight;
            BaseScale = baseScale;
            SpinAxis = spinAxis;
        }
    }

    private sealed class DustPuffSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Color BaseColor;
        public readonly Vector3 RadialDir;
        public readonly float MaxRadius;
        public readonly float PeakHeight;
        public readonly float MaxScale;
        public readonly float Delay;

        public DustPuffSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            Color baseColor,
            Vector3 radialDir,
            float maxRadius,
            float peakHeight,
            float maxScale,
            float delay)
        {
            Node = node;
            Material = material;
            BaseColor = baseColor;
            RadialDir = radialDir;
            MaxRadius = maxRadius;
            PeakHeight = peakHeight;
            MaxScale = maxScale;
            Delay = delay;
        }
    }

    private readonly MeshInstance3D[] _sandRibbons = new MeshInstance3D[SandRibbonCount];
    private readonly Vector3[] _ribbonPoints = new Vector3[SandRibbonSamples];
    private readonly List<ChunkSpec> _chunks = new();
    private readonly List<DustPuffSpec> _dustClouds = new();
    private readonly List<MeshInstance3D> _aoeEarthCracks = new();
    private readonly List<MeshInstance3D> _aoeDustRings = new();

    private float _scale;
    private MeshInstance3D? _sandVortexMark;
    private MeshInstance3D? _sarcophagusPyramid;
    private StandardMaterial3D? _sarcophagusMat;
    private MeshInstance3D? _earthCracksMark;
    private MeshInstance3D? _seismicDustRing;
    private MeshInstance3D? _seismicShockRing;
    private CpuParticles3D? _swirlSandGrit;
    private OmniLight3D? _sandLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.50f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        SetupVortexAndSarcophagus();
        SetupSandRibbonsAndChunks();
        SetupBurialDetonationAndCracks();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.52f, 0.38f, -2.8f);

        // Mix-blended billowing golden-tan desert sand cloud using GetSmokeTexture()
        CpuParticles3D sandCloud = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 1.10f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.78f * _scale,
            startColor: new Color(OchreGold.R, OchreGold.G, OchreGold.B, 0.84f),
            endColor: new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, 0.0f),
            gravity: new Vector3(0.0f, -1.35f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(sandCloud);
        sandCloud.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(sandCloud);

        // Dense mix-blended coarse desert grit burst
        CpuParticles3D sandGrit = VfxPrimitives.CreateParticleBurst(
            count: 56,
            lifetime: 0.88f,
            speedMin: 3.0f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: new Color(OchreGold.R, OchreGold.G, OchreGold.B, 0.92f),
            endColor: new Color(DeepUmber.R, DeepUmber.G, DeepUmber.B, 0.0f),
            gravity: new Vector3(0.0f, -7.2f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(sandGrit);
        sandGrit.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(sandGrit);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileDust = VfxPrimitives.CreateParticleBurst(
                count: 12,
                lifetime: 0.82f,
                speedMin: 1.1f * _scale,
                speedMax: 3.2f * _scale,
                scaleMin: 0.22f * _scale,
                scaleMax: 0.44f * _scale,
                startColor: new Color(OchreGold.R, OchreGold.G, OchreGold.B, 0.76f),
                endColor: new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, 0.0f),
                gravity: new Vector3(0.0f, -1.2f, 0.0f),
                spread: 125.0f,
                starSprite: false,
                additive: false);
            ApplySmokeTexture(tileDust);
            tileDust.Position = points[i] + Vector3.Up * (0.28f * _scale);
            AddChild(tileDust);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateVortexAndRibbons(t);
        UpdateSarcophagusAndChunks(t);
        UpdateDustDetonationAndCracks(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupVortexAndSarcophagus()
    {
        _sandVortexMark = VfxPrimitives.CreateGroundMark(
            radius: 2.6f * _scale,
            palette: DesertSandPalette,
            patternType: 5,
            emission: 1.00f);
        _sandVortexMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_sandVortexMark);

        // Sculpted 4-sided faceted sandstone sarcophagus pyramid (matte/embossed sandstone)
        _sarcophagusMat = VfxPrimitives.CreateSmokePuffMaterial(
            WarmSandstone,
            OchreGold * 0.35f,
            alpha: 0.95f);
        _sarcophagusMat.Roughness = 0.88f;
        _sarcophagusMat.EmissionEnergyMultiplier = 0.38f;

        _sarcophagusPyramid = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 1.15f * _scale, height: 2.3f * _scale, sides: 4),
            MaterialOverride = _sarcophagusMat,
            Position = Context.TargetPos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_sarcophagusPyramid);
    }

    private void SetupSandRibbonsAndChunks()
    {
        for (int i = 0; i < SandRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                DesertSandPalette,
                emission: 1.15f,
                jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.28f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 3.6f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.10f);
            AddChild(ribbon);
            _sandRibbons[i] = ribbon;
        }

        _chunks.Clear();
        for (int i = 0; i < ChunkCount; i++)
        {
            float rad = Mathf.Lerp(0.22f, 0.36f, VfxKit.Hash(i, 11, 29)) * _scale;
            Color bodyCol = (i % 2 == 0) ? WarmSandstone : DeepUmber.Lerp(WarmSandstone, 0.45f);
            StandardMaterial3D rockMat = VfxPrimitives.CreateSmokePuffMaterial(bodyCol, OchreGold * 0.30f, alpha: 0.96f);
            rockMat.Roughness = 0.90f;
            rockMat.EmissionEnergyMultiplier = 0.28f;

            MeshInstance3D node = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(rad, seed: i + 31),
                MaterialOverride = rockMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(node);

            Vector3 spinAxis = new Vector3(
                VfxKit.Hash(i, 5, 17) - 0.5f,
                0.45f + VfxKit.Hash(i, 7, 23),
                VfxKit.Hash(i, 13, 37) - 0.5f).Normalized();

            _chunks.Add(new ChunkSpec(
                node: node,
                material: rockMat,
                baseAngle: (i / (float)ChunkCount) * Mathf.Tau + VfxKit.Hash(i, 3, 7) * 0.3f,
                orbitRadius: Mathf.Lerp(1.65f, 2.35f, VfxKit.Hash(i, 17, 43)) * _scale,
                orbitHeight: Mathf.Lerp(0.55f, 2.35f, VfxKit.Hash(i, 19, 53)) * _scale,
                ejectDistance: Mathf.Lerp(1.85f, 3.35f, VfxKit.Hash(i, 23, 61)) * _scale,
                ejectHeight: Mathf.Lerp(1.85f, 3.40f, VfxKit.Hash(i, 29, 73)) * _scale,
                baseScale: Mathf.Lerp(0.85f, 1.25f, VfxKit.Hash(i, 31, 89)),
                spinAxis: spinAxis));
        }
    }

    private void SetupBurialDetonationAndCracks()
    {
        // Towering golden-tan desert dust cloud spheres (mix-blended, inside Y = 0..4.0)
        _dustClouds.Clear();
        for (int i = 0; i < DustCloudCount; i++)
        {
            bool innerPlume = i < 4;
            Color bodyColor = innerPlume ? OchreGold : WarmSandstone.Lerp(OchreGold, 0.45f);
            Color rimColor = innerPlume ? WarmSandstone * 0.48f : DeepUmber * 0.52f;
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(bodyColor, rimColor, alpha: 0.84f);
            puffMat.EmissionEnergyMultiplier = 0.36f;

            float sphereR = (innerPlume ? 0.82f : 0.68f) * _scale;
            MeshInstance3D puff = new()
            {
                Mesh = new SphereMesh { Radius = sphereR, Height = sphereR * 1.55f, RadialSegments = 18, Rings = 12 },
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            float angle = (i / (float)Math.Max(1, DustCloudCount - 4)) * Mathf.Tau + VfxKit.Hash(i, 9, 17) * 0.4f;
            Vector3 radialDir = innerPlume
                ? new Vector3(Mathf.Cos(i * 1.57f) * 0.45f, 0.0f, Mathf.Sin(i * 1.57f) * 0.45f)
                : new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            _dustClouds.Add(new DustPuffSpec(
                node: puff,
                material: puffMat,
                baseColor: bodyColor,
                radialDir: radialDir,
                maxRadius: (innerPlume ? 0.72f : Mathf.Lerp(1.65f, 2.75f, VfxKit.Hash(i, 41, 67))) * _scale,
                peakHeight: (innerPlume ? Mathf.Lerp(2.15f, 3.25f, i / 3.0f) : Mathf.Lerp(0.65f, 1.85f, VfxKit.Hash(i, 13, 37))) * _scale,
                maxScale: innerPlume ? 1.48f : Mathf.Lerp(1.15f, 1.65f, VfxKit.Hash(i, 19, 59)),
                delay: (i % 4) * 0.035f));
        }

        // Fractured earth cracks (patternType = 2)
        _earthCracksMark = VfxPrimitives.CreateGroundMark(
            radius: 3.1f * _scale,
            palette: DesertSandPalette,
            patternType: 2,
            emission: 1.05f);
        _earthCracksMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _earthCracksMark.Visible = false;
        AddChild(_earthCracksMark);

        // Heavy seismic dust ring (torus + shock ring at warm low emission)
        _seismicDustRing = VfxPrimitives.CreateTorusRing(
            radius: 1.0f * _scale,
            tubeRadius: 0.14f * _scale,
            palette: DesertSandPalette,
            emission: 0.95f);
        StandardMaterial3D seismicMat = VfxPrimitives.CreateSmokePuffMaterial(OchreGold, WarmSandstone * 0.45f, alpha: 0.80f);
        seismicMat.EmissionEnergyMultiplier = 0.35f;
        _seismicDustRing.MaterialOverride = seismicMat;
        _seismicDustRing.Position = Context.TargetPos + Vector3.Up * (0.18f * _scale);
        _seismicDustRing.Visible = false;
        AddChild(_seismicDustRing);

        _seismicShockRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.35f * _scale,
            outerRadius: 0.95f * _scale,
            palette: DesertSandPalette,
            emission: 1.05f);
        _seismicShockRing.Position = Context.TargetPos + Vector3.Up * (0.09f * _scale);
        _seismicShockRing.Visible = false;
        AddChild(_seismicShockRing);

        _aoeEarthCracks.Clear();
        _aoeDustRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(
                radius: 1.20f * _scale,
                palette: DesertSandPalette,
                patternType: 2,
                emission: 0.95f);
            crack.Position = points[i] + new Vector3(0.0f, 0.042f, 0.0f);
            crack.Visible = false;
            AddChild(crack);
            _aoeEarthCracks.Add(crack);

            MeshInstance3D aRing = VfxPrimitives.CreateShockRing(
                innerRadius: 0.25f * _scale,
                outerRadius: 0.65f * _scale,
                palette: DesertSandPalette,
                emission: 0.95f);
            aRing.Position = points[i] + Vector3.Up * (0.08f * _scale);
            aRing.Visible = false;
            AddChild(aRing);
            _aoeDustRings.Add(aRing);
        }
    }

    private void SetupParticlesAndLight()
    {
        _swirlSandGrit = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.68f,
            speedMin: 1.2f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: new Color(OchreGold.R, OchreGold.G, OchreGold.B, 0.72f),
            endColor: new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, 0.0f),
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_swirlSandGrit);
        _swirlSandGrit.Position = Context.TargetPos + Vector3.Up * (0.40f * _scale);
        AddChild(_swirlSandGrit);

        _sandLight = VfxPrimitives.CreateDynamicLight(
            DesertSandPalette.LightColor,
            energy: 1.4f,
            range: 6.5f * _scale);
        _sandLight.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
        AddChild(_sandLight);
    }

    private void UpdateVortexAndRibbons(float t)
    {
        if (_sandVortexMark is not null)
        {
            float vSpan = VfxKit.Span(t, 0.0f, 1.38f, 0.20f);
            float vIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.40f));
            _sandVortexMark.Visible = vSpan > 0.01f;
            _sandVortexMark.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.05f, vIn);
            _sandVortexMark.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_sandVortexMark, "progress", vIn);
            VfxPrimitives.SetShaderParam(_sandVortexMark, "fade", vSpan);
            VfxPrimitives.SetShaderParam(_sandVortexMark, "time_offset", t);
        }

        // 6 thick golden sand stream ribbons spiraling upward around TargetPos (0.0..1.15)
        float ribbonVis = VfxKit.Span(t, 0.02f, 1.24f, 0.14f);
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.72f));
        float implodeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.85f) / 0.30f));
        float radiusMult = Mathf.Lerp(1.0f, 0.24f, implodeU);

        for (int i = 0; i < SandRibbonCount; i++)
        {
            MeshInstance3D ribbon = _sandRibbons[i];
            if (ribbonVis <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float baseAngle = (i / (float)SandRibbonCount) * Mathf.Tau;
            float spin = t * (3.8f + 2.4f * implodeU);

            for (int s = 0; s < SandRibbonSamples; s++)
            {
                float u = s / (float)(SandRibbonSamples - 1);
                float r = Mathf.Lerp(2.45f, 0.55f, u) * radiusMult * _scale;
                float y = (0.12f + u * 2.45f * riseU) * _scale;
                float theta = baseAngle + spin + u * Mathf.Tau * 1.35f;

                _ribbonPoints[s] = Context.TargetPos + new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
            }

            VfxPrimitives.UpdateRibbon(
                ribbon,
                _ribbonPoints,
                widthStart: 0.42f * _scale * ribbonVis,
                widthEnd: 0.18f * _scale * ribbonVis);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", 0.88f * ribbonVis);
            VfxPrimitives.SetShaderParam(ribbon, "time_offset", t);
        }
    }

    private void UpdateSarcophagusAndChunks(float t)
    {
        // Sarcophagus pyramid forms 0.15..0.85, implodes violently 0.85..1.15, shatters at 1.15
        if (_sarcophagusPyramid is not null && _sarcophagusMat is not null)
        {
            if (t >= ImpactTime + 0.03f)
            {
                _sarcophagusPyramid.Visible = false;
            }
            else
            {
                float formU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.14f) / 0.56f));
                float crushU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.85f) / 0.30f));
                float shudder = crushU > 0.01f ? Mathf.Sin(t * 58.0f) * 0.06f * crushU * _scale : 0.0f;

                float xzScale = formU * Mathf.Lerp(1.0f, 0.36f, crushU);
                float yScale = formU * Mathf.Lerp(1.0f, 1.18f, crushU);
                _sarcophagusPyramid.Visible = formU > 0.02f;
                _sarcophagusPyramid.Scale = new Vector3(xzScale, yScale, xzScale);
                _sarcophagusPyramid.Position = Context.TargetPos
                    + new Vector3(shudder, Mathf.Lerp(-0.6f, 0.0f, formU) * _scale, -shudder * 0.7f);
                _sarcophagusPyramid.Rotation = new Vector3(0.0f, 0.45f + t * 0.4f, 0.0f);
                _sarcophagusMat.AlbedoColor = new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, 0.95f * formU);
            }
        }

        // 10 sandstone chunks: orbit & converge during Phase 1..1.15, then blast outward on ballistic arcs after 1.15
        float postFade = 1.0f - VfxKit.SmoothStep(1.88f, 2.45f, t);
        for (int i = 0; i < _chunks.Count; i++)
        {
            ChunkSpec c = _chunks[i];
            if (postFade <= 0.01f)
            {
                c.Node.Visible = false;
                continue;
            }

            if (t < ImpactTime)
            {
                float appear = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.25f));
                float pullU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.60f) / 0.55f));
                float r = Mathf.Lerp(c.OrbitRadius, 0.48f * _scale, pullU);
                float theta = c.BaseAngle + t * (3.2f + 2.5f * pullU);
                float h = Mathf.Lerp(c.OrbitHeight, 1.15f * _scale, pullU * 0.75f);

                c.Node.Visible = appear > 0.02f;
                c.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(theta) * r, h, Mathf.Sin(theta) * r);
                c.Node.Scale = Vector3.One * (c.BaseScale * appear);
                c.Node.Basis = new Basis(c.SpinAxis, t * 4.2f);
                c.Material.AlbedoColor = new Color(c.Material.AlbedoColor.R, c.Material.AlbedoColor.G, c.Material.AlbedoColor.B, 0.96f * appear);
            }
            else
            {
                float age = t - ImpactTime;
                float flightU = VfxKit.Clamp01(age / 0.82f);
                float dist = Mathf.Lerp(0.45f * _scale, c.EjectDistance, VfxKit.EaseOutQuad(flightU));
                float arcY = Mathf.Lerp(1.05f * _scale, 0.16f * _scale, flightU)
                    + 4.0f * flightU * (1.0f - flightU) * (c.EjectHeight * 0.55f);
                float theta = c.BaseAngle + 2.6f + flightU * 0.35f;

                c.Node.Visible = true;
                c.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(theta) * dist, Mathf.Clamp(arcY, 0.12f, 3.9f * _scale), Mathf.Sin(theta) * dist);
                c.Node.Scale = Vector3.One * (c.BaseScale * Mathf.Lerp(1.0f, 0.78f, flightU));
                c.Node.Basis = new Basis(c.SpinAxis, t * (5.5f * (1.0f - 0.75f * flightU)));
                c.Material.AlbedoColor = new Color(c.Material.AlbedoColor.R, c.Material.AlbedoColor.G, c.Material.AlbedoColor.B, 0.96f * postFade);
            }
        }
    }

    private void UpdateDustDetonationAndCracks(float t)
    {
        float age = t - ImpactTime;
        if (age < 0.0f)
        {
            if (_earthCracksMark is not null) _earthCracksMark.Visible = false;
            if (_seismicDustRing is not null) _seismicDustRing.Visible = false;
            if (_seismicShockRing is not null) _seismicShockRing.Visible = false;
            for (int i = 0; i < _dustClouds.Count; i++) _dustClouds[i].Node.Visible = false;
            for (int i = 0; i < _aoeEarthCracks.Count; i++) _aoeEarthCracks[i].Visible = false;
            for (int i = 0; i < _aoeDustRings.Count; i++) _aoeDustRings[i].Visible = false;
            return;
        }

        // Towering golden-tan desert dust clouds surging up then drifting down to settle onto tiles
        float dustFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.48f, t);
        for (int i = 0; i < _dustClouds.Count; i++)
        {
            DustPuffSpec p = _dustClouds[i];
            float pAge = age - p.Delay;
            if (pAge < 0.0f || dustFade <= 0.01f)
            {
                p.Node.Visible = false;
                continue;
            }

            float surgeU = VfxKit.EaseOutCubic(VfxKit.Clamp01(pAge / 0.36f));
            float settleU = VfxKit.SmoothStep(0.65f, 1.35f, pAge);
            float radius = Mathf.Lerp(0.30f * _scale, p.MaxRadius, surgeU) * (1.0f + 0.18f * settleU);
            float height = Mathf.Lerp(0.35f * _scale, p.PeakHeight, surgeU) * Mathf.Lerp(1.0f, 0.38f, settleU);

            p.Node.Visible = true;
            p.Node.Position = Context.TargetPos + p.RadialDir * radius + Vector3.Up * Mathf.Clamp(height, 0.18f, 3.85f * _scale);
            float puffScale = Mathf.Lerp(0.55f, p.MaxScale, surgeU) * (1.0f + 0.15f * settleU);
            p.Node.Scale = Vector3.One * puffScale;
            p.Material.AlbedoColor = new Color(p.BaseColor.R, p.BaseColor.G, p.BaseColor.B, 0.84f * dustFade);
            p.Material.EmissionEnergyMultiplier = 0.36f * dustFade;
        }

        // Seismic dust rings
        if (_seismicDustRing is not null)
        {
            if (age > 0.92f)
            {
                _seismicDustRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(age / 0.92f);
                float rFade = 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, age / 0.92f);
                _seismicDustRing.Visible = true;
                _seismicDustRing.Scale = new Vector3(Mathf.Lerp(0.5f, 4.2f, u), Mathf.Lerp(0.8f, 0.45f, u), Mathf.Lerp(0.5f, 4.2f, u));
                if (_seismicDustRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(OchreGold.R, OchreGold.G, OchreGold.B, 0.80f * rFade);
                    mat.EmissionEnergyMultiplier = 0.35f * rFade;
                }
            }
        }

        if (_seismicShockRing is not null)
        {
            if (age > 0.72f)
            {
                _seismicShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(age / 0.72f);
                float rFade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, age / 0.72f);
                _seismicShockRing.Visible = true;
                _seismicShockRing.Scale = Vector3.One * Mathf.Lerp(0.45f, 4.6f, u);
                if (_seismicShockRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, rFade);
                    mat.EmissionEnergyMultiplier = 1.05f * rFade;
                }
            }
        }

        // Fractured earth cracks across ImpactPoints
        float crackFade = 1.0f - VfxKit.SmoothStep(1.80f, 2.48f, t);
        float crackIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
        if (_earthCracksMark is not null)
        {
            _earthCracksMark.Visible = crackFade > 0.01f;
            _earthCracksMark.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.08f, crackIn);
            VfxPrimitives.SetShaderParam(_earthCracksMark, "progress", crackIn);
            VfxPrimitives.SetShaderParam(_earthCracksMark, "fade", crackFade);
            VfxPrimitives.SetShaderParam(_earthCracksMark, "time_offset", t);
        }

        for (int i = 0; i < _aoeEarthCracks.Count; i++)
        {
            MeshInstance3D crack = _aoeEarthCracks[i];
            crack.Visible = crackFade > 0.01f;
            if (crack.Visible)
            {
                crack.Scale = Vector3.One * Mathf.Lerp(0.50f, 1.02f, crackIn);
                VfxPrimitives.SetShaderParam(crack, "progress", crackIn);
                VfxPrimitives.SetShaderParam(crack, "fade", crackFade * 0.90f);
                VfxPrimitives.SetShaderParam(crack, "time_offset", t);
            }

            MeshInstance3D aRing = _aoeDustRings[i];
            float aAge = age - 0.04f - (i % 3) * 0.04f;
            if (aAge < 0.0f || aAge > 0.60f)
            {
                aRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(aAge / 0.60f);
                float rFade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, aAge / 0.60f);
                aRing.Visible = true;
                aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.2f, u);
                if (aRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(WarmSandstone.R, WarmSandstone.G, WarmSandstone.B, rFade);
                    mat.EmissionEnergyMultiplier = 0.95f * rFade;
                }
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_swirlSandGrit is not null)
        {
            _swirlSandGrit.Emitting = t >= 0.08f && t <= 1.15f;
        }

        if (_sandLight is not null)
        {
            float build = 1.4f * VfxKit.Span(t, 0.0f, 1.15f, 0.20f);
            float impactPulse = t >= ImpactTime ? 2.4f * VfxKit.Bell(t - ImpactTime, 0.08f, 0.48f) : 0.0f;
            _sandLight.LightEnergy = Mathf.Min(2.8f, build + impactPulse);
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
