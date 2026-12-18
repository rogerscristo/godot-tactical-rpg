using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Aizen Zanpakuto VFX — Kyoka Suigetsu (Shattered Mirror Hypnosis):
/// Phase 1 (0.0-0.85s): expanding calm aqua-silver water ripple ground mark beneath TargetPos
/// while 6 large vertical hexagonal translucent silver-aqua mirror panes with crisp torus
/// reflection frames materialize in an angled prism hall encircling TargetPos.
/// Phase 2 (0.85-1.85s): at ImpactTime = 1.05s, the 6 mirrors fracture cleanly, exploding
/// outward and spinning into 18 glittering faceted glass shards paired with shimmering
/// water-illusion distortion rings, swirling ghostly teal-indigo mist puffs, and star sparkles.
/// Phase 3 (1.85-2.45s): mirror shards dissolve into falling silver-violet motes and fading ripples.
/// </summary>
[VfxSpell("kyoka_suigetsu")]
public sealed partial class KyokaSuigetsuVfx : VfxBaseEffect
{
    private const int MirrorCount = 6;
    private const int ShardsPerMirror = 3;
    private const int ShardCount = MirrorCount * ShardsPerMirror;
    private const int DistortionRingCount = 3;
    private const int MistPuffCount = 8;

    private const float FracturePrepStart = 0.85f;
    private const float Phase3Start = 1.85f;

    private static readonly Color MistBodyColor = new(0.06f, 0.16f, 0.24f, 1.0f);
    private static readonly Color MistRimColor = new(0.36f, 0.72f, 0.94f, 1.0f);

    private static readonly VfxPalette AquaSilverPalette = new(
        Core: new Color(0.95f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.42f, 0.90f, 0.96f, 1.0f),
        Secondary: new Color(0.24f, 0.56f, 0.88f, 1.0f),
        DarkAccent: new Color(0.03f, 0.10f, 0.18f, 1.0f),
        LightColor: new Color(0.68f, 0.95f, 1.00f, 1.0f));

    private static readonly VfxPalette MirrorIridescentPalette = new(
        Core: new Color(0.94f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.56f, 0.92f, 0.98f, 1.0f),
        Secondary: new Color(0.52f, 0.42f, 0.94f, 1.0f),
        DarkAccent: new Color(0.08f, 0.14f, 0.28f, 1.0f),
        LightColor: new Color(0.76f, 0.88f, 1.00f, 1.0f));

    private static readonly VfxPalette SilverLavenderPalette = new(
        Core: new Color(0.96f, 0.95f, 1.00f, 1.0f),
        Primary: new Color(0.74f, 0.82f, 1.00f, 1.0f),
        Secondary: new Color(0.58f, 0.38f, 0.96f, 1.0f),
        DarkAccent: new Color(0.10f, 0.08f, 0.24f, 1.0f),
        LightColor: new Color(0.82f, 0.84f, 1.00f, 1.0f));

    private sealed class MirrorPaneSpec
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D Pane { get; init; }
        public required MeshInstance3D Frame { get; init; }
        public required float Angle { get; init; }
        public required float Radius { get; init; }
        public required float YawTilt { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class ShardSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 Origin { get; init; }
        public required Vector3 VelocityDir { get; init; }
        public required float Speed { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinRate { get; init; }
        public required float BaseScale { get; init; }
        public required float Phase { get; init; }
    }

    private sealed class MistPuffSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float BaseHeight { get; init; }
        public required float BaseScale { get; init; }
        public required float Phase { get; init; }
    }

    private readonly List<MirrorPaneSpec> _mirrors = new();
    private readonly List<ShardSpec> _shards = new();
    private readonly List<MeshInstance3D> _distortionRings = new();
    private readonly List<MeshInstance3D> _aoeRipples = new();
    private readonly List<MistPuffSpec> _mistPuffs = new();

    private float _scale;
    private float _mirrorRadius;

    private MeshInstance3D? _waterRippleMark;
    private MeshInstance3D? _shatterFlashRing;
    private CpuParticles3D? _ghostMistParticles;
    private CpuParticles3D? _silverFallingMotes;
    private OmniLight3D? _aquaLight;
    private OmniLight3D? _lavenderLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _mirrorRadius = 2.15f * _scale;

        SetupWaterRipplesAndMirrors();
        SetupShatterShardsAndRings();
        SetupMistParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.28f, -2.0f);

        // Glittering silver-aqua star sparkles from the shattered prism hall
        CpuParticles3D starSparkles = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.85f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: AquaSilverPalette.Core,
            endColor: SilverLavenderPalette.Secondary,
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        starSparkles.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
        AddChild(starSparkles);

        // Ghostly teal-indigo mist burst (mix-blended, additive: false)
        CpuParticles3D mistBurst = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.90f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(0.10f, 0.34f, 0.44f, 0.80f),
            endColor: new Color(0.18f, 0.14f, 0.46f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(mistBurst);
        mistBurst.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(mistBurst);

        // Star glints on secondary AoE points
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.65f,
                speedMin: 1.2f * _scale,
                speedMax: 3.4f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: MirrorIridescentPalette.Primary,
                endColor: SilverLavenderPalette.Secondary,
                gravity: new Vector3(0.0f, -1.2f, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + Vector3.Up * (0.45f * _scale);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateWaterGroundAndMirrors(t);
        UpdateShatteredShards(t);
        UpdateDistortionRingsAndMist(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupWaterRipplesAndMirrors()
    {
        // Expanding calm aqua-silver water ripple ground mark (patternType = 4)
        _waterRippleMark = VfxPrimitives.CreateGroundMark(3.05f * _scale, AquaSilverPalette, patternType: 4, emission: 1.55f);
        _waterRippleMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_waterRippleMark, "progress", 0.0f);
        AddChild(_waterRippleMark);

        // 6 large vertical hexagonal translucent silver-aqua mirror panes in an angled prism hall
        ArrayMesh hexMirrorMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.72f * _scale, height: 2.55f * _scale, sides: 6);
        _mirrors.Clear();

        for (int i = 0; i < MirrorCount; i++)
        {
            float angle = (i / (float)MirrorCount) * Mathf.Tau + 0.22f;
            float radius = _mirrorRadius * (0.94f + 0.14f * VfxKit.Hash(i, 7, 19));
            Vector3 offset = new(Mathf.Cos(angle) * radius, 0.18f * _scale, Mathf.Sin(angle) * radius);

            // Face inward toward TargetPos with subtle angled prism cant
            Vector3 toCenter = new(-Mathf.Cos(angle), 0.0f, -Mathf.Sin(angle));
            float inwardYaw = Mathf.Atan2(toCenter.X, -toCenter.Z);
            float prismCant = (i % 2 == 0 ? 1.0f : -1.0f) * 0.22f;

            Node3D pivot = new()
            {
                Position = Context.TargetPos + offset,
                Rotation = new Vector3(0.0f, inwardYaw + prismCant, 0.0f),
                Visible = false
            };
            AddChild(pivot);

            Material paneMat = VfxPrimitives.CreateCrystalMaterial(MirrorIridescentPalette, alpha: 0.72f, emission: 1.50f);
            MeshInstance3D pane = new()
            {
                Mesh = hexMirrorMesh,
                MaterialOverride = paneMat,
                Scale = new Vector3(1.05f, 1.0f, 0.08f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            VfxPrimitives.SetShaderParam(pane, "roughness_val", 0.06f);
            VfxPrimitives.SetShaderParam(pane, "metallic_val", 0.78f);
            pivot.AddChild(pane);

            // Crisp torus reflection frame tilted vertically around the mirror face
            MeshInstance3D frame = VfxPrimitives.CreateTorusRing(
                radius: 0.78f * _scale,
                tubeRadius: 0.032f * _scale,
                palette: AquaSilverPalette,
                emission: 1.68f);
            frame.Position = new Vector3(0.0f, 1.24f * _scale, 0.0f);
            frame.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
            frame.Scale = new Vector3(0.92f, 1.0f, 1.52f);
            pivot.AddChild(frame);

            _mirrors.Add(new MirrorPaneSpec
            {
                Pivot = pivot,
                Pane = pane,
                Frame = frame,
                Angle = angle,
                Radius = radius,
                YawTilt = inwardYaw + prismCant,
                Delay = i * 0.055f
            });
        }
    }

    private void SetupShatterShardsAndRings()
    {
        // 18 glittering faceted glass shards exploding outward from the 6 mirrors
        ArrayMesh shardMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.19f * _scale, height: 0.86f * _scale, sides: 5);
        _shards.Clear();

        for (int m = 0; m < MirrorCount; m++)
        {
            MirrorPaneSpec mirror = _mirrors[m];
            Vector3 radialDir = new(Mathf.Cos(mirror.Angle), 0.0f, Mathf.Sin(mirror.Angle));
            Vector3 tangentDir = new(-radialDir.Z, 0.0f, radialDir.X);

            for (int s = 0; s < ShardsPerMirror; s++)
            {
                int idx = m * ShardsPerMirror + s;
                VfxPalette shardPal = (idx % 3) switch
                {
                    0 => AquaSilverPalette,
                    1 => MirrorIridescentPalette,
                    _ => SilverLavenderPalette
                };

                Material shardMat = VfxPrimitives.CreateCrystalMaterial(shardPal, alpha: 0.86f, emission: 1.60f);
                MeshInstance3D shardNode = new()
                {
                    Mesh = shardMesh,
                    MaterialOverride = shardMat,
                    Visible = false,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                VfxPrimitives.SetShaderParam(shardNode, "roughness_val", 0.05f);
                VfxPrimitives.SetShaderParam(shardNode, "metallic_val", 0.82f);
                AddChild(shardNode);

                float heightFrac = 0.45f + s * 0.72f + 0.25f * VfxKit.Hash(idx, 11, 29);
                Vector3 origin = Context.TargetPos + radialDir * mirror.Radius + Vector3.Up * (heightFrac * _scale);

                float spreadAngle = (s - 1) * 0.48f + (VfxKit.Hash(idx, 23, 41) - 0.5f) * 0.35f;
                Vector3 outDir = (radialDir * Mathf.Cos(spreadAngle) + tangentDir * Mathf.Sin(spreadAngle) + Vector3.Up * (0.28f + 0.42f * VfxKit.Hash(idx, 37, 53))).Normalized();

                Vector3 spinAxis = new Vector3(
                    VfxKit.Hash(idx, 5, 17) * 2.0f - 1.0f,
                    VfxKit.Hash(idx, 13, 29) * 2.0f - 1.0f,
                    VfxKit.Hash(idx, 19, 43) * 2.0f - 1.0f);
                if (spinAxis.LengthSquared() < 1e-4f)
                {
                    spinAxis = Vector3.Up;
                }
                else
                {
                    spinAxis = spinAxis.Normalized();
                }

                _shards.Add(new ShardSpec
                {
                    Node = shardNode,
                    Origin = origin,
                    VelocityDir = outDir,
                    Speed = Mathf.Lerp(2.1f, 4.2f, VfxKit.Hash(idx, 61, 71)) * _scale,
                    SpinAxis = spinAxis,
                    SpinRate = Mathf.Lerp(5.5f, 11.5f, VfxKit.Hash(idx, 73, 89)),
                    BaseScale = Mathf.Lerp(0.78f, 1.32f, VfxKit.Hash(idx, 31, 97)),
                    Phase = VfxKit.Hash(idx, 47, 83) * Mathf.Tau
                });
            }
        }

        // 3 concentric shimmering water-illusion distortion rings
        _distortionRings.Clear();
        for (int i = 0; i < DistortionRingCount; i++)
        {
            VfxPalette ringPal = i % 2 == 0 ? AquaSilverPalette : SilverLavenderPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.52f * _scale,
                0.96f * _scale,
                ringPal,
                emission: 1.68f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.10f + i * 0.24f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _distortionRings.Add(ring);
        }

        _shatterFlashRing = VfxPrimitives.CreateTorusRing(
            radius: _mirrorRadius,
            tubeRadius: 0.048f * _scale,
            palette: MirrorIridescentPalette,
            emission: 1.75f);
        _shatterFlashRing.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
        _shatterFlashRing.Visible = false;
        AddChild(_shatterFlashRing);

        // Secondary AoE ripple rings on affected tiles
        _aoeRipples.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (impactPoints[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ripple = VfxPrimitives.CreateShockRing(0.30f * _scale, 0.62f * _scale, AquaSilverPalette, emission: 1.55f);
            ripple.Position = impactPoints[i] + new Vector3(0.0f, 0.06f, 0.0f);
            ripple.Visible = false;
            AddChild(ripple);
            _aoeRipples.Add(ripple);
        }
    }

    private void SetupMistParticlesAndLights()
    {
        // Swirling ghostly teal-indigo mist puffs (CreateSmokePuffMaterial, mix-blended)
        _mistPuffs.Clear();
        for (int i = 0; i < MistPuffCount; i++)
        {
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(MistBodyColor, MistRimColor, alpha: 0.78f);
            SphereMesh sphere = new()
            {
                Radius = 0.56f * _scale,
                Height = 0.92f * _scale,
                RadialSegments = 14,
                Rings = 10
            };

            MeshInstance3D puff = new()
            {
                Mesh = sphere,
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _mistPuffs.Add(new MistPuffSpec
            {
                Node = puff,
                Material = puffMat,
                BaseAngle = (i / (float)MistPuffCount) * Mathf.Tau,
                Radius = Mathf.Lerp(0.95f, 2.35f, VfxKit.Hash(i, 17, 43)) * _scale,
                BaseHeight = Mathf.Lerp(0.32f, 1.45f, VfxKit.Hash(i, 29, 59)) * _scale,
                BaseScale = Mathf.Lerp(0.85f, 1.38f, VfxKit.Hash(i, 53, 71)),
                Phase = VfxKit.Hash(i, 61, 83) * Mathf.Tau
            });
        }

        _ghostMistParticles = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.90f,
            speedMin: 0.5f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.42f * _scale,
            startColor: new Color(0.12f, 0.36f, 0.46f, 0.75f),
            endColor: new Color(0.18f, 0.12f, 0.42f, 0.0f),
            gravity: new Vector3(0.0f, 0.65f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_ghostMistParticles);
        _ghostMistParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _ghostMistParticles.EmissionRingRadius = _mirrorRadius;
        _ghostMistParticles.EmissionRingInnerRadius = 0.6f * _scale;
        _ghostMistParticles.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        _ghostMistParticles.Emitting = false;
        AddChild(_ghostMistParticles);

        _silverFallingMotes = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.85f,
            speedMin: 0.35f * _scale,
            speedMax: 1.15f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: SilverLavenderPalette.Core,
            endColor: SilverLavenderPalette.Secondary,
            gravity: new Vector3(0.0f, -1.35f, 0.0f),
            direction: Vector3.Down,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _silverFallingMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _silverFallingMotes.EmissionBoxExtents = new Vector3(2.2f * _scale, 0.9f * _scale, 2.2f * _scale);
        _silverFallingMotes.Position = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        _silverFallingMotes.Emitting = false;
        AddChild(_silverFallingMotes);

        _aquaLight = VfxPrimitives.CreateDynamicLight(AquaSilverPalette.LightColor, energy: 0.0f, range: 10.0f * _scale);
        _aquaLight.Position = Context.TargetPos + Vector3.Up * (1.4f * _scale);
        AddChild(_aquaLight);

        _lavenderLight = VfxPrimitives.CreateDynamicLight(SilverLavenderPalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _lavenderLight.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        AddChild(_lavenderLight);
    }

    private void UpdateWaterGroundAndMirrors(float t)
    {
        if (_waterRippleMark is not null)
        {
            float rippleProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.72f));
            float rippleFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _waterRippleMark.Visible = rippleFade > 0.01f;
            VfxPrimitives.SetShaderParam(_waterRippleMark, "progress", rippleProg);
            VfxPrimitives.SetShaderParam(_waterRippleMark, "fade", rippleFade);
        }

        float shatterT = ImpactTime;
        float fractureVib = t >= FracturePrepStart && t < shatterT
            ? VfxKit.Clamp01((t - FracturePrepStart) / (shatterT - FracturePrepStart))
            : 0.0f;

        for (int i = 0; i < _mirrors.Count; i++)
        {
            MirrorPaneSpec mirror = _mirrors[i];
            if (t < mirror.Delay)
            {
                mirror.Pivot.Visible = false;
                continue;
            }

            // Clean fracture disappear shortly after ImpactTime as 18 shards erupt
            float shatterFade = t >= shatterT
                ? 1.0f - VfxKit.SmoothStep(shatterT, shatterT + 0.14f, t)
                : 1.0f;

            if (shatterFade <= 0.01f)
            {
                mirror.Pivot.Visible = false;
                continue;
            }

            mirror.Pivot.Visible = true;
            float riseU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - mirror.Delay) / 0.34f));
            float jitter = fractureVib > 0.0f ? Mathf.Sin(t * 58.0f + i * 1.9f) * (0.045f * _scale * fractureVib) : 0.0f;
            float orbitDrift = t * 0.18f;
            float curAngle = mirror.Angle + orbitDrift;
            Vector3 radial = new(Mathf.Cos(curAngle), 0.0f, Mathf.Sin(curAngle));

            mirror.Pivot.Position = Context.TargetPos
                + radial * (mirror.Radius + jitter)
                + Vector3.Up * ((0.16f + 0.08f * Mathf.Sin(t * 2.2f + i)) * _scale);

            Vector3 toCenter = -radial;
            float yaw = Mathf.Atan2(toCenter.X, -toCenter.Z) + (i % 2 == 0 ? 0.22f : -0.22f);
            mirror.Pivot.Rotation = new Vector3(0.0f, yaw, 0.0f);

            float expandSnap = t >= shatterT ? 1.0f + 0.22f * VfxKit.Clamp01((t - shatterT) / 0.14f) : 1.0f;
            mirror.Pivot.Scale = new Vector3(riseU * expandSnap, riseU, riseU * expandSnap);

            float dissolve = t >= shatterT
                ? VfxKit.Clamp01((t - shatterT) / 0.12f)
                : fractureVib * 0.24f;
            VfxPrimitives.SetShaderParam(mirror.Pane, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(mirror.Pane, "alpha_val", 0.72f * shatterFade);
            VfxPrimitives.SetShaderParam(mirror.Pane, "emission_strength", Mathf.Lerp(1.50f, 2.35f, fractureVib) * shatterFade);

            if (mirror.Frame.MaterialOverride is StandardMaterial3D frameMat)
            {
                frameMat.AlbedoColor = new Color(AquaSilverPalette.Primary.R, AquaSilverPalette.Primary.G, AquaSilverPalette.Primary.B, shatterFade);
                frameMat.EmissionEnergyMultiplier = 1.68f * shatterFade;
            }
        }
    }

    private void UpdateShatteredShards(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _shards.Count; i++)
            {
                _shards[i].Node.Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;
        float dissolveU = VfxKit.SmoothStep(Phase3Start - 0.10f, Duration, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(Phase3Start + 0.08f, Duration, t);

        for (int i = 0; i < _shards.Count; i++)
        {
            ShardSpec shard = _shards[i];
            if (alphaFade <= 0.01f)
            {
                shard.Node.Visible = false;
                continue;
            }

            shard.Node.Visible = true;
            // Fast outward burst at t=ImpactTime+0.14s, then decelerating hypnotic drift & downward settle
            float burstTravel = shard.Speed * (0.48f * VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.55f)) + 0.18f * age);
            float gravityDrop = 0.72f * age * age * _scale;
            Vector3 pos = shard.Origin + shard.VelocityDir * burstTravel + Vector3.Down * gravityDrop;
            pos.Y = Mathf.Clamp(pos.Y, 0.22f * _scale, 4.15f * _scale);

            shard.Node.Position = pos;
            float angle = shard.Phase + age * shard.SpinRate;
            shard.Node.Basis = new Basis(shard.SpinAxis, angle);
            float curScale = shard.BaseScale * (1.0f - dissolveU * 0.45f);
            shard.Node.Scale = Vector3.One * curScale;

            VfxPrimitives.SetShaderParam(shard.Node, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(shard.Node, "alpha_val", 0.86f * alphaFade);
        }
    }

    private void UpdateDistortionRingsAndMist(float t)
    {
        if (_shatterFlashRing is not null)
        {
            float flashU = VfxKit.Clamp01((t - ImpactTime) / 0.45f);
            float flashAlpha = t >= ImpactTime ? (1.0f - VfxKit.EaseOutQuad(flashU)) * 0.90f : 0.0f;
            _shatterFlashRing.Visible = flashAlpha > 0.01f;
            if (_shatterFlashRing.Visible)
            {
                float s = Mathf.Lerp(1.0f, 1.95f, VfxKit.EaseOutCubic(flashU));
                _shatterFlashRing.Scale = new Vector3(s, 1.0f, s);
                if (_shatterFlashRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(MirrorIridescentPalette.Primary.R, MirrorIridescentPalette.Primary.G, MirrorIridescentPalette.Primary.B, flashAlpha);
                    std.EmissionEnergyMultiplier = 1.75f * flashAlpha;
                }
            }
        }

        for (int i = 0; i < _distortionRings.Count; i++)
        {
            MeshInstance3D ring = _distortionRings[i];
            float startT = ImpactTime + i * 0.11f;
            float u = VfxKit.Clamp01((t - startT) / 0.72f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.86f : 0.0f;
            ring.Visible = alpha > 0.01f;
            if (ring.Visible)
            {
                float s = Mathf.Lerp(0.75f, 3.35f - i * 0.25f, VfxKit.EaseOutCubic(u));
                ring.Scale = new Vector3(s, 1.0f, s);
                Color col = i % 2 == 0 ? AquaSilverPalette.Primary : SilverLavenderPalette.Primary;
                ApplyShockRingAlpha(ring, col, alpha, 1.68f);
            }
        }

        for (int i = 0; i < _aoeRipples.Count; i++)
        {
            MeshInstance3D ripple = _aoeRipples[i];
            float startT = ImpactTime + 0.05f + i * 0.04f;
            float u = VfxKit.Clamp01((t - startT) / 0.65f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.78f : 0.0f;
            ripple.Visible = alpha > 0.01f;
            if (ripple.Visible)
            {
                float s = Mathf.Lerp(0.55f, 2.05f, VfxKit.EaseOutCubic(u));
                ripple.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(ripple, AquaSilverPalette.Primary, alpha, 1.55f);
            }
        }

        float mistSpan = VfxKit.Span(t, FracturePrepStart - 0.10f, Duration, soft: 0.28f);
        for (int i = 0; i < _mistPuffs.Count; i++)
        {
            MistPuffSpec puff = _mistPuffs[i];
            if (mistSpan <= 0.01f)
            {
                puff.Node.Visible = false;
                continue;
            }

            puff.Node.Visible = true;
            float swirl = puff.BaseAngle + t * 1.15f;
            float expand = t >= ImpactTime ? 1.0f + 0.45f * VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.85f)) : 0.85f;
            float r = puff.Radius * expand;
            float y = Mathf.Min(puff.BaseHeight + Mathf.Sin(t * 1.8f + puff.Phase) * (0.22f * _scale), 2.8f * _scale);
            puff.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(swirl) * r, y, Mathf.Sin(swirl) * r);
            puff.Node.Scale = Vector3.One * (puff.BaseScale * (0.75f + 0.35f * mistSpan));
            puff.Material.AlbedoColor = new Color(MistBodyColor.R, MistBodyColor.G, MistBodyColor.B, 0.76f * mistSpan);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_ghostMistParticles is not null)
        {
            _ghostMistParticles.Emitting = t >= FracturePrepStart - 0.05f && t <= Phase3Start + 0.12f;
        }

        if (_silverFallingMotes is not null)
        {
            _silverFallingMotes.Emitting = t >= ImpactTime + 0.05f && t <= Duration - 0.20f;
        }

        if (_aquaLight is not null)
        {
            float hallGlow = VfxKit.Span(t, 0.05f, Phase3Start, 0.22f) * 2.1f;
            float shatterSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 1.6f;
            _aquaLight.LightEnergy = Mathf.Min(3.4f, hallGlow + shatterSpike);
        }

        if (_lavenderLight is not null)
        {
            float illusionSpike = VfxKit.Bell(t - ImpactTime, 0.05f, 0.36f) * 2.8f;
            float linger = VfxKit.Span(t, ImpactTime, Duration - 0.15f, 0.25f) * 1.2f;
            _lavenderLight.LightEnergy = Mathf.Min(3.5f, illusionSpike + linger);
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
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
