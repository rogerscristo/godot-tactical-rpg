using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach — Sosuke Aizen's Hado #90: Kurohitsugi (Black Coffin) VFX:
/// Phase 1 locks a deep-violet gravity distortion seal (starPoints = 4) and void ground vortex around the target;
/// Phase 2 raises 4 colossal translucent obsidian-black monolith walls rimmed with glowing violet-magenta
/// runes that slam inward to seal the Black Coffin under a violet crown seal;
/// Phase 3 pierces all 4 walls simultaneously with 12 glowing violet-white spiritual spear-lances, then
/// fractures the coffin in blinding cross-flashes, obsidian shards, and purple gravity shockwaves.
/// </summary>
[VfxSpell("kurohitsugi")]
public partial class KurohitsugiVfx : VfxBaseEffect
{
    private const int WallCount = 4;
    private const int SpearsPerWall = 3;
    private const int SpearCount = WallCount * SpearsPerWall;
    private const int CrossSamples = 12;
    private const float CoffinHeightBase = 3.8f;

    private static readonly VfxPalette ObsidianCoffinPalette = new(
        Core: new Color(0.05f, 0.01f, 0.10f, 1.0f),
        Primary: new Color(0.04f, 0.01f, 0.08f, 1.0f),
        Secondary: new Color(0.02f, 0.005f, 0.04f, 1.0f),
        DarkAccent: new Color(0.015f, 0.004f, 0.03f, 1.0f),
        LightColor: new Color(0.56f, 0.14f, 0.92f, 1.0f));

    private static readonly VfxPalette VioletHadoPalette = new(
        Core: new Color(1.00f, 0.88f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.14f, 1.00f, 1.0f),
        Secondary: new Color(0.32f, 0.04f, 0.68f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.09f, 1.0f),
        LightColor: new Color(0.76f, 0.28f, 1.00f, 1.0f));

    private static readonly VfxPalette SpearLancePalette = new(
        Core: new Color(0.68f, 0.26f, 1.00f, 1.0f),
        Primary: new Color(0.42f, 0.08f, 0.84f, 1.0f),
        Secondary: new Color(0.18f, 0.02f, 0.42f, 1.0f),
        DarkAccent: new Color(0.06f, 0.01f, 0.14f, 1.0f),
        LightColor: new Color(0.64f, 0.22f, 0.96f, 1.0f));

    private sealed class CoffinWallSpec
    {
        public required Node3D Pivot { get; init; }
        public required StandardMaterial3D SlabMat { get; init; }
        public required StandardMaterial3D TrimMat { get; init; }
        public required Vector3 OutwardDir { get; init; }
        public required float Yaw { get; init; }
    }

    private sealed class SpearSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Material Mat { get; init; }
        public required Vector3 InwardDir { get; init; }
        public required Vector3 EntryPoint { get; init; }
        public required float Delay { get; init; }
    }

    private readonly List<CoffinWallSpec> _walls = new();
    private readonly List<SpearSpec> _spears = new();
    private readonly Vector3[] _crossBufferA = new Vector3[CrossSamples];
    private readonly Vector3[] _crossBufferB = new Vector3[CrossSamples];

    private float _scale;
    private float _coffinHeight;
    private bool _spearFlashSpawned;

    private MeshInstance3D? _gravitySeal;
    private MeshInstance3D? _voidVortex;
    private CpuParticles3D? _gravityMotes;

    private MeshInstance3D? _crossFlashA;
    private MeshInstance3D? _crossFlashB;
    private MeshInstance3D? _fractureFlashOrb;
    private MeshInstance3D? _groundShockwave;
    private MeshInstance3D? _midShockwave;
    private OmniLight3D? _hadoLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.45f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _coffinHeight = CoffinHeightBase * _scale;
        _spearFlashSpawned = false;

        SetupPhase1GravitySeal();
        SetupPhase2BlackCoffin();
        SetupPhase3SpearsAndShatter();

        _hadoLight = VfxPrimitives.CreateDynamicLight(
            VioletHadoPalette.LightColor,
            energy: 0.0f,
            range: 9.8f * _scale);
        _hadoLight.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        AddChild(_hadoLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.40f, -3.0f);

        // Obsidian monolith shards + dark void smoke
        CpuParticles3D obsidianShards = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.90f,
            speedMin: 2.4f * _scale,
            speedMax: 7.0f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.30f * _scale,
            startColor: new Color(0.03f, 0.01f, 0.06f, 0.96f),
            endColor: new Color(0.28f, 0.04f, 0.48f, 0.0f),
            gravity: new Vector3(0.0f, -6.5f, 0.0f),
            spread: 175.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(obsidianShards);
        obsidianShards.Position = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.45f);
        AddChild(obsidianShards);

        // Blinding violet-white spiritual shatter sparks
        CpuParticles3D violetShatter = VfxPrimitives.CreateParticleBurst(
            count: 64,
            lifetime: 0.85f,
            speedMin: 3.2f * _scale,
            speedMax: 9.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SpearLancePalette.Core,
            endColor: VioletHadoPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        violetShatter.Position = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.48f);
        AddChild(violetShatter);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_spearFlashSpawned && t >= 1.35f)
        {
            _spearFlashSpawned = true;
            SpawnSpearPierceGlints();
        }

        UpdatePhase1GravitySeal(t);
        UpdatePhase2BlackCoffin(t);
        UpdatePhase3SpearsAndShatter(t);
        UpdateLight(t);
    }

    private void SetupPhase1GravitySeal()
    {
        _gravitySeal = VfxPrimitives.CreateRuneSeal(
            radius: 2.0f * _scale,
            palette: VioletHadoPalette,
            starPoints: 4,
            spinSpeed: -0.92f,
            emission: 3.0f);
        _gravitySeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_gravitySeal, "ring_count", 4.0f);
        AddChild(_gravitySeal);

        _voidVortex = VfxPrimitives.CreateGroundMark(
            radius: 2.25f * _scale,
            palette: VioletHadoPalette,
            patternType: 5,
            emission: 2.3f);
        _voidVortex.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_voidVortex);

        _gravityMotes = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.65f,
            speedMin: 0.5f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: VioletHadoPalette.Core,
            endColor: VioletHadoPalette.Primary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            direction: Vector3.Down,
            spread: 35.0f,
            starSprite: true,
            additive: true);
        _gravityMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _gravityMotes.EmissionRingRadius = 1.65f * _scale;
        _gravityMotes.EmissionRingInnerRadius = 0.55f * _scale;
        _gravityMotes.Position = Context.TargetPos + Vector3.Up * (2.6f * _scale);
        _gravityMotes.Emitting = false;
        AddChild(_gravityMotes);
    }

    private void SetupPhase2BlackCoffin()
    {
        _walls.Clear();

        float wallWidth = 1.94f * _scale;
        float wallThick = 0.14f * _scale;
        float trimThick = 0.055f * _scale;

        BoxMesh slabMesh = new() { Size = new Vector3(wallWidth, _coffinHeight, wallThick) };
        BoxMesh vertTrimMesh = new() { Size = new Vector3(trimThick, _coffinHeight, wallThick + 0.03f * _scale) };
        BoxMesh horizTrimMesh = new() { Size = new Vector3(wallWidth + trimThick, trimThick, wallThick + 0.03f * _scale) };
        BoxMesh runeSpineMesh = new() { Size = new Vector3(trimThick * 0.7f, _coffinHeight * 0.84f, wallThick + 0.035f * _scale) };

        for (int i = 0; i < WallCount; i++)
        {
            float angle = i * Mathf.Pi * 0.5f + Mathf.Pi * 0.25f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)).Normalized();
            float yaw = Mathf.Atan2(outward.X, outward.Z);

            StandardMaterial3D slabMat = new()
            {
                AlbedoColor = new Color(0.02f, 0.005f, 0.04f, 0.96f),
                EmissionEnabled = true,
                Emission = ObsidianCoffinPalette.Secondary,
                EmissionEnergyMultiplier = 0.14f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                RenderPriority = 1
            };

            StandardMaterial3D trimMat = VfxPrimitives.CreateEmissiveMaterial(
                VioletHadoPalette.Primary,
                emissionEnergy: 2.0f,
                additive: true,
                unshaded: true);
            trimMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            Node3D pivot = new()
            {
                Visible = false,
                Rotation = new Vector3(0.0f, yaw, 0.0f)
            };
            AddChild(pivot);

            Vector3 localMid = Vector3.Up * (_coffinHeight * 0.5f);

            MeshInstance3D slab = new()
            {
                Mesh = slabMesh,
                MaterialOverride = slabMat,
                Position = localMid,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(slab);

            // Glowing violet-magenta perimeter trims & central rune spine
            MeshInstance3D leftTrim = new()
            {
                Mesh = vertTrimMesh,
                MaterialOverride = trimMat,
                Position = localMid + new Vector3(-wallWidth * 0.5f, 0.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(leftTrim);

            MeshInstance3D rightTrim = new()
            {
                Mesh = vertTrimMesh,
                MaterialOverride = trimMat,
                Position = localMid + new Vector3(wallWidth * 0.5f, 0.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(rightTrim);

            MeshInstance3D topTrim = new()
            {
                Mesh = horizTrimMesh,
                MaterialOverride = trimMat,
                Position = Vector3.Up * _coffinHeight,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(topTrim);

            MeshInstance3D botTrim = new()
            {
                Mesh = horizTrimMesh,
                MaterialOverride = trimMat,
                Position = Vector3.Up * (trimThick * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(botTrim);

            MeshInstance3D spine = new()
            {
                Mesh = runeSpineMesh,
                MaterialOverride = trimMat,
                Position = localMid,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(spine);

            // Procedural black cross-stanchion spikes along the top wall rim
            ArrayMesh stanchionSpikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(
                radius: 0.055f * _scale,
                height: 0.62f * _scale,
                sides: 4);
            BoxMesh crossBarMesh = new()
            {
                Size = new Vector3(0.46f * _scale, 0.048f * _scale, 0.065f * _scale)
            };

            for (int k = -1; k <= 1; k++)
            {
                float xOff = k * (wallWidth * 0.34f);
                Vector3 stanchionBase = new(xOff, _coffinHeight + 0.02f * _scale, 0.0f);

                MeshInstance3D centerSpike = new()
                {
                    Mesh = stanchionSpikeMesh,
                    MaterialOverride = slabMat,
                    Position = stanchionBase,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                pivot.AddChild(centerSpike);

                MeshInstance3D crossBar = new()
                {
                    Mesh = crossBarMesh,
                    MaterialOverride = slabMat,
                    Position = stanchionBase + Vector3.Up * (0.30f * _scale),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                pivot.AddChild(crossBar);

                for (int side = -1; side <= 1; side += 2)
                {
                    MeshInstance3D diagSpike = new()
                    {
                        Mesh = stanchionSpikeMesh,
                        MaterialOverride = slabMat,
                        Position = stanchionBase,
                        Rotation = new Vector3(0.0f, 0.0f, side * 0.56f),
                        Scale = new Vector3(0.85f, 0.82f, 0.85f),
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                    };
                    pivot.AddChild(diagSpike);
                }
            }

            _walls.Add(new CoffinWallSpec
            {
                Pivot = pivot,
                SlabMat = slabMat,
                TrimMat = trimMat,
                OutwardDir = outward,
                Yaw = yaw
            });
        }
    }

    private void SetupPhase3SpearsAndShatter()
    {
        _spears.Clear();
        ArrayMesh spearMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.068f * _scale,
            height: 2.75f * _scale,
            sides: 6);

        for (int w = 0; w < WallCount; w++)
        {
            Vector3 outward = _walls[w].OutwardDir;
            Vector3 wallRight = VfxKit.HorizontalPerpendicular(outward);
            Vector3 inward = -outward;

            for (int s = 0; s < SpearsPerWall; s++)
            {
                int idx = w * SpearsPerWall + s;
                float heightFrac = 0.24f + s * 0.26f;
                float lateral = (s - 1) * 0.42f * _scale;
                Vector3 entryPoint = Context.TargetPos
                    + outward * (0.98f * _scale)
                    + wallRight * lateral
                    + Vector3.Up * (_coffinHeight * heightFrac);

                Vector3 spearDir = (inward + Vector3.Down * ((s - 1) * 0.08f)).Normalized();
                Material mat = VfxPrimitives.CreateCrystalMaterial(SpearLancePalette, alpha: 0.96f, emission: 2.0f);

                MeshInstance3D spear = new()
                {
                    Mesh = spearMesh,
                    MaterialOverride = mat,
                    Visible = false,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(spear);

                _spears.Add(new SpearSpec
                {
                    Node = spear,
                    Mat = mat,
                    InwardDir = spearDir,
                    EntryPoint = entryPoint,
                    Delay = (idx % 3) * 0.015f
                });
            }
        }

        _crossFlashA = VfxPrimitives.CreateDynamicRibbon(SpearLancePalette, emission: 5.4f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_crossFlashA, "core_width", 0.46f);
        _crossFlashA.Visible = false;
        AddChild(_crossFlashA);

        _crossFlashB = VfxPrimitives.CreateDynamicRibbon(VioletHadoPalette, emission: 5.2f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_crossFlashB, "core_width", 0.46f);
        _crossFlashB.Visible = false;
        AddChild(_crossFlashB);

        _fractureFlashOrb = VfxPrimitives.CreateEnergySphere(
            radius: 1.25f * _scale,
            palette: SpearLancePalette,
            emission: 4.8f,
            displaceAmp: 0.12f * _scale);
        _fractureFlashOrb.Position = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.48f);
        _fractureFlashOrb.Visible = false;
        AddChild(_fractureFlashOrb);

        _groundShockwave = VfxPrimitives.CreateShockRing(
            0.40f * _scale,
            0.92f * _scale,
            VioletHadoPalette,
            emission: 3.9f);
        _groundShockwave.Position = Context.TargetPos + new Vector3(0.0f, 0.085f, 0.0f);
        _groundShockwave.Visible = false;
        AddChild(_groundShockwave);

        _midShockwave = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.78f * _scale,
            SpearLancePalette,
            emission: 3.6f);
        _midShockwave.Position = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.48f);
        _midShockwave.Visible = false;
        AddChild(_midShockwave);
    }

    private void UpdatePhase1GravitySeal(float t)
    {
        float openU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float fade = 1.0f - VfxKit.SmoothStep(1.95f, Duration, t);

        if (_gravitySeal is not null)
        {
            _gravitySeal.Visible = fade > 0.01f;
            _gravitySeal.Scale = Vector3.One * VfxKit.EaseOutBack(openU);
            VfxPrimitives.SetShaderParam(_gravitySeal, "progress", openU);
            VfxPrimitives.SetShaderParam(_gravitySeal, "emission_strength", 3.0f * fade);
            VfxPrimitives.SetShaderParam(_gravitySeal, "primary_color", new Color(
                VioletHadoPalette.Primary.R,
                VioletHadoPalette.Primary.G,
                VioletHadoPalette.Primary.B,
                fade));
        }

        if (_voidVortex is not null)
        {
            _voidVortex.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_voidVortex, "progress", openU);
            VfxPrimitives.SetShaderParam(_voidVortex, "fade", fade);
        }

        if (_gravityMotes is not null)
        {
            _gravityMotes.Emitting = t >= 0.04f && t <= 1.32f;
        }
    }

    private void UpdatePhase2BlackCoffin(float t)
    {
        if (t < 0.60f)
        {
            for (int i = 0; i < _walls.Count; i++)
            {
                _walls[i].Pivot.Visible = false;
            }
            return;
        }

        float sealHoldEnd = ImpactTime + 0.28f;
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.60f) / 0.36f));
        float slamU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.96f) / 0.28f));
        float shatterU = t >= sealHoldEnd ? VfxKit.EaseOutCubic(VfxKit.Clamp01((t - sealHoldEnd) / 0.56f)) : 0.0f;
        float wallAlpha = t >= sealHoldEnd ? 1.0f - VfxKit.SmoothStep(sealHoldEnd + 0.06f, sealHoldEnd + 0.56f, t) : 1.0f;

        float dist = Mathf.Lerp(1.75f * _scale, 0.97f * _scale, slamU) + shatterU * (2.5f * _scale);
        float yRise = Mathf.Lerp(-_coffinHeight, 0.0f, riseU) + shatterU * (0.45f * _scale);
        float tiltOut = shatterU * 0.68f;

        for (int i = 0; i < _walls.Count; i++)
        {
            CoffinWallSpec w = _walls[i];
            if (wallAlpha <= 0.01f)
            {
                w.Pivot.Visible = false;
                continue;
            }

            w.Pivot.Visible = true;
            w.Pivot.Position = Context.TargetPos + w.OutwardDir * dist + new Vector3(0.0f, yRise, 0.0f);
            w.Pivot.Rotation = new Vector3(0.0f, w.Yaw, 0.0f);
            w.Pivot.RotateObjectLocal(Vector3.Right, tiltOut);

            w.SlabMat.AlbedoColor = new Color(0.02f, 0.005f, 0.04f, 0.96f * wallAlpha);
            w.SlabMat.Emission = ObsidianCoffinPalette.Secondary;
            w.SlabMat.EmissionEnergyMultiplier = 0.14f * wallAlpha;

            Color trimTint = VioletHadoPalette.Primary;
            w.TrimMat.AlbedoColor = new Color(trimTint.R, trimTint.G, trimTint.B, wallAlpha);
            w.TrimMat.Emission = trimTint;
            w.TrimMat.EmissionEnergyMultiplier = 2.0f * wallAlpha;
        }
    }

    private void UpdatePhase3SpearsAndShatter(float t)
    {
        for (int i = 0; i < _spears.Count; i++)
        {
            SpearSpec sp = _spears[i];
            float startT = 1.32f + sp.Delay;
            if (t < startT || t > 1.98f)
            {
                sp.Node.Visible = false;
                continue;
            }

            float thrustU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - startT) / 0.12f));
            float dissolveU = VfxKit.SmoothStep(1.66f, 1.96f, t);
            if (dissolveU >= 0.995f)
            {
                sp.Node.Visible = false;
                continue;
            }

            sp.Node.Visible = true;
            // Spear starts outside wall (-dir * 2.5) and pierces straight through into the coffin center (+dir * 1.45)
            float offsetAlongDir = Mathf.Lerp(-2.55f * _scale, 1.25f * _scale, thrustU);
            Vector3 basePos = sp.EntryPoint + sp.InwardDir * (offsetAlongDir - 2.75f * _scale);
            sp.Node.Transform = new Transform3D(BuildYAlignedBasis(sp.InwardDir), basePos);

            float glint = VfxKit.Bell(t - ImpactTime, 0.02f, 0.18f);
            if (sp.Mat is ShaderMaterial sm)
            {
                sm.SetShaderParameter("emission_strength", Mathf.Min(2.0f, 1.65f + 0.35f * glint));
                sm.SetShaderParameter("dissolve", dissolveU);
                sm.SetShaderParameter("alpha_val", 0.96f * (1.0f - dissolveU * 0.4f));
            }
        }

        float shatterStart = ImpactTime + 0.28f;
        if (t < shatterStart)
        {
            if (_crossFlashA is not null) _crossFlashA.Visible = false;
            if (_crossFlashB is not null) _crossFlashB.Visible = false;
            if (_fractureFlashOrb is not null) _fractureFlashOrb.Visible = false;
            if (_groundShockwave is not null) _groundShockwave.Visible = false;
            if (_midShockwave is not null) _midShockwave.Visible = false;
            return;
        }

        float age = t - shatterStart;
        float crossBell = VfxKit.Bell(age, 0.03f, 0.24f);
        Vector3 center = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.48f);

        if (_crossFlashA is not null)
        {
            _crossFlashA.Visible = crossBell > 0.02f;
            if (_crossFlashA.Visible)
            {
                Vector3 axisA = new Vector3(1.0f, 0.68f, 1.0f).Normalized();
                float halfLen = 2.8f * _scale * (0.35f + 0.65f * VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.12f)));
                for (int i = 0; i < CrossSamples; i++)
                {
                    float u = i / (float)(CrossSamples - 1);
                    _crossBufferA[i] = (center - axisA * halfLen).Lerp(center + axisA * halfLen, u);
                }
                VfxPrimitives.UpdateRibbon(_crossFlashA, _crossBufferA, 0.65f * _scale * crossBell, 0.65f * _scale * crossBell);
                VfxPrimitives.SetShaderParam(_crossFlashA, "alpha_scale", VfxKit.Clamp01(crossBell * 1.4f));
            }
        }

        if (_crossFlashB is not null)
        {
            _crossFlashB.Visible = crossBell > 0.02f;
            if (_crossFlashB.Visible)
            {
                Vector3 axisB = new Vector3(-1.0f, 0.68f, 1.0f).Normalized();
                float halfLen = 2.8f * _scale * (0.35f + 0.65f * VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.12f)));
                for (int i = 0; i < CrossSamples; i++)
                {
                    float u = i / (float)(CrossSamples - 1);
                    _crossBufferB[i] = (center - axisB * halfLen).Lerp(center + axisB * halfLen, u);
                }
                VfxPrimitives.UpdateRibbon(_crossFlashB, _crossBufferB, 0.65f * _scale * crossBell, 0.65f * _scale * crossBell);
                VfxPrimitives.SetShaderParam(_crossFlashB, "alpha_scale", VfxKit.Clamp01(crossBell * 1.4f));
            }
        }

        if (_fractureFlashOrb is not null)
        {
            float orbU = VfxKit.Clamp01(age / 0.50f);
            _fractureFlashOrb.Visible = orbU < 0.98f;
            _fractureFlashOrb.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.2f, VfxKit.EaseOutCubic(orbU));
            VfxPrimitives.SetShaderParam(_fractureFlashOrb, "alpha_scale", (1.0f - orbU) * 0.92f);
            VfxPrimitives.SetShaderParam(_fractureFlashOrb, "dissolve", VfxKit.SmoothStep(0.15f, 0.95f, orbU));
        }

        if (_groundShockwave is not null)
        {
            float ringU = VfxKit.Clamp01(age / 0.72f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            float s = Mathf.Lerp(0.5f, 4.4f, VfxKit.EaseOutCubic(ringU));
            _groundShockwave.Visible = ringU < 0.98f;
            _groundShockwave.Scale = new Vector3(s, 1.0f, s);
            ApplyAdditiveRing(_groundShockwave, VioletHadoPalette.Primary, alpha, 3.9f);
        }

        if (_midShockwave is not null)
        {
            float ringU = VfxKit.Clamp01((age - 0.04f) / 0.60f);
            float alpha = age >= 0.04f ? (1.0f - VfxKit.EaseOutQuad(ringU)) : 0.0f;
            float s = Mathf.Lerp(0.45f, 3.8f, VfxKit.EaseOutCubic(ringU));
            _midShockwave.Visible = age >= 0.04f && ringU < 0.98f;
            _midShockwave.Scale = new Vector3(s, 1.0f, s);
            _midShockwave.Rotation = new Vector3(0.28f, age * 1.8f, -0.22f);
            ApplyAdditiveRing(_midShockwave, SpearLancePalette.Core, alpha, 3.6f);
        }
    }

    private void UpdateLight(float t)
    {
        if (_hadoLight is null)
        {
            return;
        }

        float sealHum = VfxKit.Span(t, 0.0f, 1.45f, soft: 0.18f) * 2.4f;
        float spearSpike = VfxKit.Bell(t - 1.35f, 0.02f, 0.14f) * 3.4f;
        float fractureBlast = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.03f, 0.36f) * 6.8f : 0.0f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);

        _hadoLight.LightEnergy = (sealHum + spearSpike) * fadeOut + fractureBlast;
    }

    private void SpawnSpearPierceGlints()
    {
        Context.Feel?.Shake(0.24f, 0.16f);

        CpuParticles3D spearSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.38f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: SpearLancePalette.Core,
            endColor: VioletHadoPalette.Primary,
            gravity: Vector3.Zero,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        spearSparks.Position = Context.TargetPos + Vector3.Up * (_coffinHeight * 0.50f);
        AddChild(spearSparks);
    }

    private static Basis BuildYAlignedBasis(Vector3 yDir)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Forward;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void ApplyAdditiveRing(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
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
