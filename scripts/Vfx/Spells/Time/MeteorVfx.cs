using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Showstopper FFT Time Mage / spell-vfx-pack Meteor VFX: 8-point celestial target seal,
/// high crimson-gold sky rift, colossal volcanic meteor with churning HDR fireball shell,
/// blazing tail ribbon, sweeping battlefield OmniLight, and cataclysmic multi-shell detonation
/// with magma crater, triple shockwaves, towering fire plume, and 10 arcing molten rock fragments.
/// </summary>
[VfxSpell("meteor")]
public partial class MeteorVfx : VfxBaseEffect
{
    private const int ShockwaveCount = 3;
    private const int FragmentCount = 10;
    private const int TailSampleCount = 14;
    private const int SecondaryMeteorCount = 2;
    private const int SecondaryTailSamples = 10;

    private static readonly VfxPalette VolcanicBasaltPalette = new(
        Core: new Color(1.00f, 0.62f, 0.18f, 1.0f),
        Primary: new Color(1.00f, 0.36f, 0.05f, 1.0f),
        Secondary: new Color(0.07f, 0.03f, 0.02f, 1.0f),
        DarkAccent: new Color(0.04f, 0.02f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.12f, 1.0f));

    private static readonly VfxPalette MeteorFirePalette = new(
        Core: new Color(1.00f, 0.88f, 0.54f, 1.0f),
        Primary: new Color(1.00f, 0.38f, 0.05f, 1.0f),
        Secondary: new Color(0.84f, 0.09f, 0.03f, 1.0f),
        DarkAccent: new Color(0.12f, 0.03f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.52f, 0.14f, 1.0f));

    private static readonly VfxPalette BlindingCorePalette = new(
        Core: new Color(1.00f, 0.92f, 0.62f, 1.0f),
        Primary: new Color(1.00f, 0.68f, 0.18f, 1.0f),
        Secondary: new Color(0.92f, 0.24f, 0.05f, 1.0f),
        DarkAccent: new Color(0.20f, 0.05f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.78f, 0.34f, 1.0f));

    private static readonly VfxPalette SkyRiftPalette = new(
        Core: new Color(1.00f, 0.92f, 0.62f, 1.0f),
        Primary: new Color(0.96f, 0.18f, 0.12f, 1.0f),
        Secondary: new Color(0.48f, 0.04f, 0.24f, 1.0f),
        DarkAccent: new Color(0.10f, 0.02f, 0.06f, 1.0f),
        LightColor: new Color(1.00f, 0.36f, 0.16f, 1.0f));

    private readonly struct ShockwaveSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly float Delay;
        public readonly float MaxScale;

        public ShockwaveSpec(MeshInstance3D node, StandardMaterial3D material, float delay, float maxScale)
        {
            Node = node;
            Material = material;
            Delay = delay;
            MaxScale = maxScale;
        }
    }

    private readonly struct FragmentSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Vector3 StartOffset;
        public readonly Vector3 EndOffset;
        public readonly float ArcHeight;
        public readonly float FlightDuration;
        public readonly Vector3 SpinRate;

        public FragmentSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            Vector3 startOffset,
            Vector3 endOffset,
            float arcHeight,
            float flightDuration,
            Vector3 spinRate)
        {
            Node = node;
            Material = material;
            StartOffset = startOffset;
            EndOffset = endOffset;
            ArcHeight = arcHeight;
            FlightDuration = flightDuration;
            SpinRate = spinRate;
        }
    }

    private sealed class SecondaryMeteorSpec
    {
        public required Node3D Root { get; init; }
        public required MeshInstance3D Rock { get; init; }
        public required MeshInstance3D FireShell { get; init; }
        public required MeshInstance3D TailRibbon { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required float Delay { get; init; }
        public bool Impacted { get; set; }
    }

    private readonly Vector3[] _tailPoints = new Vector3[TailSampleCount];
    private readonly Vector3[] _secondaryTailPoints = new Vector3[SecondaryTailSamples];
    private readonly List<ShockwaveSpec> _shockwaves = new();
    private readonly List<FragmentSpec> _fragments = new();
    private readonly List<SecondaryMeteorSpec> _secondaryMeteors = new();

    private float _scale;
    private Vector3 _skyRiftPos;
    private Vector3 _impactGroundPos;

    private MeshInstance3D? _targetSeal;
    private Node3D? _skyRiftRoot;
    private MeshInstance3D? _skyRiftOrb;
    private MeshInstance3D? _skyRiftSeal;

    private Node3D? _meteorRoot;
    private MeshInstance3D? _meteorRock;
    private MeshInstance3D? _meteorFireShell;
    private MeshInstance3D? _meteorTailRibbon;
    private CpuParticles3D? _meteorTrailParticles;

    private MeshInstance3D? _detonationCoreSphere;
    private MeshInstance3D? _detonationMushroomSphere;
    private MeshInstance3D? _firePlume;
    private MeshInstance3D? _magmaCraterMark;
    private CpuParticles3D? _risingCinders;

    private OmniLight3D? _skyRiftLight;
    private OmniLight3D? _meteorLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.7f;
        ImpactTime = 1.15f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        _impactGroundPos = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _skyRiftPos = Context.TargetPos + new Vector3(-5.5f, 11.5f, -4.5f) * Mathf.Max(0.65f, _scale);

        // Phase 1: Massive 8-point fiery celestial target seal locking onto the AoE
        _targetSeal = VfxPrimitives.CreateRuneSeal(
            2.6f * _scale,
            MeteorFirePalette,
            starPoints: 8,
            spinSpeed: 1.2f,
            emission: 3.1f);
        _targetSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_targetSeal);

        // Cosmic crimson-gold rift high in the sky
        _skyRiftRoot = new Node3D
        {
            Position = _skyRiftPos
        };
        AddChild(_skyRiftRoot);

        Vector3 descentDir = (Context.TargetPos - _skyRiftPos).Normalized();
        _skyRiftRoot.Basis = Basis.LookingAt(descentDir, Vector3.Up);

        _skyRiftOrb = VfxPrimitives.CreateEnergySphere(
            1.15f * _scale,
            SkyRiftPalette,
            emission: 3.6f,
            displaceAmp: 0.14f);
        _skyRiftRoot.AddChild(_skyRiftOrb);

        _skyRiftSeal = VfxPrimitives.CreateRuneSeal(
            2.15f * _scale,
            SkyRiftPalette,
            starPoints: 8,
            spinSpeed: 1.8f,
            emission: 3.2f);
        _skyRiftSeal.Position = Vector3.Zero;
        _skyRiftSeal.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        _skyRiftRoot.AddChild(_skyRiftSeal);

        _skyRiftLight = VfxPrimitives.CreateDynamicLight(
            SkyRiftPalette.LightColor,
            energy: 0.0f,
            range: 12.0f * _scale);
        _skyRiftLight.Position = _skyRiftPos;
        AddChild(_skyRiftLight);

        // Phase 2: Colossal volcanic meteor + churning HDR fireball shell + tail ribbon + streaming fire particles
        _meteorRoot = new Node3D
        {
            Position = _skyRiftPos,
            Visible = false
        };
        AddChild(_meteorRoot);

        Material meteorRockMat = VfxPrimitives.CreateCrystalMaterial(VolcanicBasaltPalette, alpha: 1.0f, emission: 1.0f);
        if (meteorRockMat is ShaderMaterial rockSm)
        {
            rockSm.SetShaderParameter("tip_glow", 0.0f);
            rockSm.SetShaderParameter("roughness_val", 0.78f);
        }

        _meteorRock = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateRockMesh(1.05f * 1.25f * _scale, seed: 7),
            MaterialOverride = meteorRockMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _meteorRoot.AddChild(_meteorRock);

        _meteorFireShell = VfxPrimitives.CreateEnergySphere(
            1.42f * _scale,
            MeteorFirePalette,
            emission: 2.2f,
            displaceAmp: 0.16f);
        VfxPrimitives.SetShaderParam(_meteorFireShell, "alpha_scale", 0.38f);
        VfxPrimitives.SetShaderParam(_meteorFireShell, "fresnel_power", 2.8f);
        VfxPrimitives.SetShaderParam(_meteorFireShell, "dissolve", 0.25f);
        _meteorRoot.AddChild(_meteorFireShell);

        _meteorTrailParticles = VfxPrimitives.CreateContinuousParticles(
            count: 44,
            lifetime: 0.42f,
            speedMin: 2.0f * _scale,
            speedMax: 5.5f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: BlindingCorePalette.Core,
            endColor: MeteorFirePalette.Secondary,
            gravity: new Vector3(0.0f, 1.2f, 0.0f),
            direction: -descentDir,
            spread: 26.0f,
            starSprite: false,
            additive: true);
        _meteorTrailParticles.Emitting = false;
        _meteorRoot.AddChild(_meteorTrailParticles);

        _meteorTailRibbon = VfxPrimitives.CreateDynamicRibbon(
            MeteorFirePalette,
            emission: 3.8f,
            jitterAmp: 0.14f);
        _meteorTailRibbon.Visible = false;
        AddChild(_meteorTailRibbon);

        // Phase 3-4: Multi-shell detonation dome, fire plume, dark volcanic soot puffs, shockwaves, magma crater, 10 flying rock fragments
        _detonationCoreSphere = VfxPrimitives.CreateEnergySphere(
            0.95f * _scale,
            BlindingCorePalette,
            emission: 2.2f,
            displaceAmp: 0.10f);
        _detonationCoreSphere.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        _detonationCoreSphere.Visible = false;
        AddChild(_detonationCoreSphere);

        // Outer mushroom sphere: base radius 1.0f * _scale, scaled up to 3.6f during detonation
        _detonationMushroomSphere = VfxPrimitives.CreateEnergySphere(
            1.0f * _scale,
            MeteorFirePalette,
            emission: 1.8f,
            displaceAmp: 0.14f);
        _detonationMushroomSphere.Position = Context.TargetPos + new Vector3(0.0f, 0.40f * _scale, 0.0f);
        _detonationMushroomSphere.Visible = false;
        AddChild(_detonationMushroomSphere);

        _firePlume = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.15f * _scale,
            bottomRadius: 1.35f * _scale,
            height: 2.8f * _scale,
            MeteorFirePalette,
            emission: 2.0f,
            scroll: new Vector2(0.35f, -2.6f));
        VfxPrimitives.SetShaderParam(_firePlume, "displace_amp", 0.20f);
        VfxPrimitives.SetShaderParam(_firePlume, "dissolve", 0.25f);
        _firePlume.Position = Context.TargetPos + new Vector3(0.0f, 1.4f * _scale, 0.0f);
        _firePlume.Visible = false;
        AddChild(_firePlume);

        SetupSecondaryMeteors();

        _shockwaves.Clear();
        for (int i = 0; i < ShockwaveCount; i++)
        {
            float inner = (0.45f + i * 0.14f) * _scale;
            float outer = inner + (0.42f - i * 0.06f) * _scale;
            VfxPalette wavePalette = i == 0 ? BlindingCorePalette : MeteorFirePalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, wavePalette, emission: 2.4f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.08f + i * 0.04f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D ringMat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(wavePalette.Primary, 3.8f);
            ring.MaterialOverride = ringMat;

            _shockwaves.Add(new ShockwaveSpec(
                ring,
                ringMat,
                delay: i * 0.11f,
                maxScale: 3.8f + i * 0.55f));
        }

        // Glowing magma crater ground mark (patternType = 2, radius = 2.8f)
        _magmaCraterMark = VfxPrimitives.CreateGroundMark(
            2.8f * _scale,
            MeteorFirePalette,
            patternType: 2,
            emission: 2.9f);
        _magmaCraterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _magmaCraterMark.Visible = false;
        AddChild(_magmaCraterMark);

        // 10 flaming meteor rock fragments flying outward along parabolic arcs
        _fragments.Clear();
        for (int i = 0; i < FragmentCount; i++)
        {
            float angle = (i / (float)FragmentCount) * Mathf.Tau + (VfxKit.Hash(i, 11, 29) - 0.5f) * 0.42f;
            float dist = Mathf.Lerp(1.85f, 4.10f, VfxKit.Hash(i, 31, 47)) * _scale;
            float arcH = Mathf.Lerp(1.55f, 3.75f, VfxKit.Hash(i, 53, 71)) * _scale;
            float rockR = Mathf.Lerp(0.14f, 0.28f, VfxKit.Hash(i, 79, 97)) * _scale;
            float flightDur = Mathf.Lerp(0.56f, 0.92f, VfxKit.Hash(i, 101, 131));

            StandardMaterial3D fragMat = new()
            {
                AlbedoColor = new Color(0.20f, 0.06f, 0.03f, 1.0f),
                Roughness = 0.68f,
                EmissionEnabled = true,
                Emission = MeteorFirePalette.Primary,
                EmissionEnergyMultiplier = 2.8f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };

            MeshInstance3D fragNode = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(rockR, seed: i + 15),
                MaterialOverride = fragMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(fragNode);

            Vector3 startOff = new(
                Mathf.Cos(angle) * 0.28f * _scale,
                0.24f * _scale,
                Mathf.Sin(angle) * 0.28f * _scale);
            Vector3 endOff = new(
                Mathf.Cos(angle) * dist,
                0.08f * _scale,
                Mathf.Sin(angle) * dist);
            Vector3 spin = new(
                Mathf.Lerp(5.0f, 11.0f, VfxKit.Hash(i, 3, 5)),
                Mathf.Lerp(4.0f, 9.5f, VfxKit.Hash(i, 7, 13)),
                Mathf.Lerp(5.0f, 10.5f, VfxKit.Hash(i, 19, 23)));

            _fragments.Add(new FragmentSpec(fragNode, fragMat, startOff, endOff, arcH, flightDur, spin));
        }

        // Rising cinders during Phase 3-4 cooling
        _risingCinders = VfxPrimitives.CreateContinuousParticles(
            count: 40,
            lifetime: 1.05f,
            speedMin: 1.1f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: BlindingCorePalette.Core,
            endColor: MeteorFirePalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _risingCinders.Position = Context.TargetPos + new Vector3(0.0f, 0.28f * _scale, 0.0f);
        _risingCinders.Emitting = false;
        AddChild(_risingCinders);

        // Sweeping battlefield dynamic OmniLight3D
        _meteorLight = VfxPrimitives.CreateDynamicLight(
            MeteorFirePalette.LightColor,
            energy: 0.0f,
            range: 18.0f * _scale);
        _meteorLight.Position = _skyRiftPos;
        AddChild(_meteorLight);
    }

    protected override void OnImpactBeat()
    {
        // Cataclysmic camera shake + FOV punch
        Context.Feel?.Impact(0.55f, 0.45f, -3.2f);

        // Blazing radial spark/ember burst
        CpuParticles3D emberBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.92f,
            speedMin: 3.5f * _scale,
            speedMax: 9.8f * _scale,
            scaleMin: 0.11f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: BlindingCorePalette.Core,
            endColor: MeteorFirePalette.Secondary,
            gravity: new Vector3(0.0f, -6.5f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        emberBurst.Position = Context.TargetPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
        AddChild(emberBurst);

        // Heavy billowing volcanic soot smoke burst
        CpuParticles3D smokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 1.15f,
            speedMin: 1.8f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.42f * _scale,
            scaleMax: 0.95f * _scale,
            startColor: new Color(0.09f, 0.05f, 0.05f, 0.78f),
            endColor: new Color(0.04f, 0.02f, 0.02f, 0.0f),
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        if (smokeBurst.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        smokeBurst.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(smokeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateTargetSeal(t);
        UpdateSkyRift(t);
        UpdateMeteorDescent(t);
        UpdateSecondaryMeteors(t, dt);
        UpdateDetonation(t);
        UpdateShockwaves(t);
        UpdateMagmaCrater(t);
        UpdateFragments(t);
        UpdateRisingCinders(t);
        UpdateLights(t);
    }

    private void SetupSecondaryMeteors()
    {
        _secondaryMeteors.Clear();
        float[] delays = { 0.12f, 0.24f };
        Vector3[] skyOffsets =
        {
            new Vector3(3.1f, 1.3f, -1.7f) * _scale,
            new Vector3(-2.6f, 0.9f, 2.4f) * _scale
        };
        Vector3[] impactOffsets =
        {
            new Vector3(0.92f, 0.06f, -0.58f) * _scale,
            new Vector3(-0.84f, 0.06f, 0.68f) * _scale
        };

        for (int i = 0; i < SecondaryMeteorCount; i++)
        {
            Node3D root = new() { Visible = false };
            AddChild(root);

            Material rockMat = VfxPrimitives.CreateCrystalMaterial(VolcanicBasaltPalette, alpha: 1.0f, emission: 1.0f);
            if (rockMat is ShaderMaterial secRockSm)
            {
                secRockSm.SetShaderParameter("tip_glow", 0.0f);
                secRockSm.SetShaderParameter("roughness_val", 0.78f);
            }

            MeshInstance3D rock = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(0.58f * 1.25f * _scale, seed: 23 + i * 17),
                MaterialOverride = rockMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            root.AddChild(rock);

            MeshInstance3D fireShell = VfxPrimitives.CreateEnergySphere(
                0.80f * _scale,
                MeteorFirePalette,
                emission: 2.2f,
                displaceAmp: 0.12f);
            VfxPrimitives.SetShaderParam(fireShell, "alpha_scale", 0.38f);
            VfxPrimitives.SetShaderParam(fireShell, "fresnel_power", 2.8f);
            VfxPrimitives.SetShaderParam(fireShell, "dissolve", 0.25f);
            root.AddChild(fireShell);

            MeshInstance3D tailRibbon = VfxPrimitives.CreateDynamicRibbon(
                MeteorFirePalette,
                emission: 2.4f,
                jitterAmp: 0.10f);
            tailRibbon.Visible = false;
            AddChild(tailRibbon);

            _secondaryMeteors.Add(new SecondaryMeteorSpec
            {
                Root = root,
                Rock = rock,
                FireShell = fireShell,
                TailRibbon = tailRibbon,
                StartPos = _skyRiftPos + skyOffsets[i],
                EndPos = Context.TargetPos + impactOffsets[i],
                Delay = delays[i],
                Impacted = false
            });
        }
    }

    private void UpdateTargetSeal(float t)
    {
        if (_targetSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.38f));
        float lockPulse = 1.0f + 0.04f * Mathf.Sin(t * 14.0f) * VfxKit.Span(t, 0.35f, 1.15f, soft: 0.12f);
        float fade = 1.0f - VfxKit.SmoothStep(1.12f, 1.48f, t);

        _targetSeal.Visible = fade > 0.01f;
        _targetSeal.Scale = Vector3.One * (Mathf.Lerp(0.75f, 1.0f, reveal) * lockPulse);
        _targetSeal.Rotation = new Vector3(0.0f, t * 0.95f, 0.0f);

        Color primary = new(
            MeteorFirePalette.Primary.R,
            MeteorFirePalette.Primary.G,
            MeteorFirePalette.Primary.B,
            fade);
        VfxPrimitives.SetShaderParam(_targetSeal, "progress", reveal);
        VfxPrimitives.SetShaderParam(_targetSeal, "primary_color", primary);
        VfxPrimitives.SetShaderParam(_targetSeal, "emission_strength", 3.1f * fade);
    }

    private void UpdateSkyRift(float t)
    {
        if (_skyRiftRoot is null || _skyRiftOrb is null || _skyRiftSeal is null)
        {
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.35f));
        float fade = 1.0f - VfxKit.SmoothStep(1.05f, 1.45f, t);
        bool visible = fade > 0.01f;

        _skyRiftRoot.Visible = visible;
        if (!visible)
        {
            return;
        }

        float swell = 1.0f + 0.18f * VfxKit.Bell(t - 0.55f, 0.08f, 0.25f);
        _skyRiftOrb.Scale = Vector3.One * (open * swell);
        _skyRiftSeal.Basis = (new Basis(Vector3.Right, Mathf.Pi * 0.5f) * new Basis(Vector3.Up, t * 1.8f))
            .Scaled(Vector3.One * (open * 1.15f));

        VfxPrimitives.SetShaderParam(_skyRiftOrb, "alpha_scale", fade * 0.95f);
        VfxPrimitives.SetShaderParam(_skyRiftOrb, "emission_strength", 3.6f * fade);

        Color riftPrimary = new(
            SkyRiftPalette.Primary.R,
            SkyRiftPalette.Primary.G,
            SkyRiftPalette.Primary.B,
            fade);
        VfxPrimitives.SetShaderParam(_skyRiftSeal, "progress", VfxKit.Clamp01(t / 0.32f));
        VfxPrimitives.SetShaderParam(_skyRiftSeal, "primary_color", riftPrimary);
        VfxPrimitives.SetShaderParam(_skyRiftSeal, "emission_strength", 3.2f * fade);
    }

    private void UpdateMeteorDescent(float t)
    {
        const float dropStart = 0.55f;
        bool descending = t >= dropStart && t <= ImpactTime;

        if (_meteorRoot is not null)
        {
            _meteorRoot.Visible = descending;
            if (descending)
            {
                float u = VfxKit.Clamp01((t - dropStart) / (ImpactTime - dropStart));
                float accel = Mathf.Lerp(u, VfxKit.EaseInCubic(u), 0.55f);
                _meteorRoot.Position = _skyRiftPos.Lerp(_impactGroundPos, accel);

                float grow = Mathf.Lerp(0.45f, 1.08f, VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.32f)));
                _meteorRoot.Scale = Vector3.One * grow;
                if (_meteorRock is not null)
                {
                    _meteorRock.Rotation = new Vector3(t * 4.2f, t * 3.1f, t * 2.4f);
                }
            }
        }

        if (_meteorTrailParticles is not null)
        {
            _meteorTrailParticles.Emitting = t >= dropStart && t < ImpactTime - 0.03f;
        }

        if (_meteorTailRibbon is null)
        {
            return;
        }

        if (t < dropStart || t > ImpactTime + 0.25f)
        {
            _meteorTailRibbon.Visible = false;
            return;
        }

        float headU = VfxKit.Clamp01((t - dropStart) / (ImpactTime - dropStart));
        float headAccel = Mathf.Lerp(headU, VfxKit.EaseInCubic(headU), 0.55f);
        float tailU = VfxKit.Clamp01((t - dropStart - 0.20f) / (ImpactTime - dropStart));
        float tailAccel = Mathf.Lerp(tailU, VfxKit.EaseInCubic(tailU), 0.55f);

        if (t > ImpactTime)
        {
            tailAccel = Mathf.Lerp(tailAccel, 1.0f, VfxKit.Clamp01((t - ImpactTime) / 0.22f));
        }

        if (headAccel - tailAccel < 0.02f)
        {
            _meteorTailRibbon.Visible = false;
            return;
        }

        _meteorTailRibbon.Visible = true;
        for (int i = 0; i < _tailPoints.Length; i++)
        {
            float frac = i / (float)(_tailPoints.Length - 1);
            float sampleU = Mathf.Lerp(headAccel, tailAccel, frac);
            _tailPoints[i] = _skyRiftPos.Lerp(_impactGroundPos, sampleU);
        }

        float tailFade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.24f, t);
        VfxPrimitives.UpdateRibbon(
            _meteorTailRibbon,
            _tailPoints,
            1.45f * _scale * tailFade,
            0.12f * _scale * tailFade);
        VfxPrimitives.SetShaderParam(_meteorTailRibbon, "alpha_scale", tailFade);
    }

    private void UpdateSecondaryMeteors(float t, float dt)
    {
        const float baseDropStart = 0.55f;

        for (int i = 0; i < _secondaryMeteors.Count; i++)
        {
            SecondaryMeteorSpec spec = _secondaryMeteors[i];
            float dropStart = baseDropStart + spec.Delay;
            float impactAt = ImpactTime + spec.Delay;

            if (dt > 0.0f && !spec.Impacted && t >= impactAt)
            {
                spec.Impacted = true;
                Context.Feel?.Impact(0.24f, 0.20f, -1.2f);
                CpuParticles3D subBurst = VfxPrimitives.CreateParticleBurst(
                    count: 22,
                    lifetime: 0.65f,
                    speedMin: 2.2f * _scale,
                    speedMax: 6.2f * _scale,
                    scaleMin: 0.10f * _scale,
                    scaleMax: 0.24f * _scale,
                    startColor: MeteorFirePalette.Core,
                    endColor: MeteorFirePalette.Secondary,
                    gravity: new Vector3(0.0f, -5.0f, 0.0f),
                    spread: 155.0f,
                    starSprite: true,
                    additive: true);
                subBurst.Position = spec.EndPos + Vector3.Up * (0.25f * _scale);
                AddChild(subBurst);
            }

            bool descending = t >= dropStart && t <= impactAt + 0.08f;
            spec.Root.Visible = descending;
            if (descending)
            {
                float u = VfxKit.Clamp01((t - dropStart) / (impactAt - dropStart));
                float accel = Mathf.Lerp(u, VfxKit.EaseInCubic(u), 0.55f);
                float postFade = t > impactAt ? 1.0f - VfxKit.Clamp01((t - impactAt) / 0.08f) : 1.0f;

                spec.Root.Position = spec.StartPos.Lerp(spec.EndPos, accel);
                float grow = Mathf.Lerp(0.42f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.30f)));
                spec.Root.Scale = Vector3.One * (grow * postFade);
                spec.Rock.Rotation = new Vector3(t * 5.2f + i, t * 3.8f, t * 2.9f);
                VfxPrimitives.SetShaderParam(spec.FireShell, "alpha_scale", postFade * 0.38f);
            }

            if (t < dropStart || t > impactAt + 0.20f)
            {
                spec.TailRibbon.Visible = false;
                continue;
            }

            float headU = VfxKit.Clamp01((t - dropStart) / (impactAt - dropStart));
            float headAccel = Mathf.Lerp(headU, VfxKit.EaseInCubic(headU), 0.55f);
            float tailU = VfxKit.Clamp01((t - dropStart - 0.18f) / (impactAt - dropStart));
            float tailAccel = Mathf.Lerp(tailU, VfxKit.EaseInCubic(tailU), 0.55f);
            if (t > impactAt)
            {
                tailAccel = Mathf.Lerp(tailAccel, 1.0f, VfxKit.Clamp01((t - impactAt) / 0.18f));
            }

            if (headAccel - tailAccel < 0.02f)
            {
                spec.TailRibbon.Visible = false;
                continue;
            }

            spec.TailRibbon.Visible = true;
            for (int s = 0; s < _secondaryTailPoints.Length; s++)
            {
                float frac = s / (float)(_secondaryTailPoints.Length - 1);
                float sampleU = Mathf.Lerp(headAccel, tailAccel, frac);
                _secondaryTailPoints[s] = spec.StartPos.Lerp(spec.EndPos, sampleU);
            }

            float tailFade = 1.0f - VfxKit.SmoothStep(impactAt, impactAt + 0.18f, t);
            VfxPrimitives.UpdateRibbon(
                spec.TailRibbon,
                _secondaryTailPoints,
                0.85f * _scale * tailFade,
                0.08f * _scale * tailFade);
            VfxPrimitives.SetShaderParam(spec.TailRibbon, "alpha_scale", tailFade);
        }
    }

    private void UpdateDetonation(float t)
    {
        if (t < ImpactTime)
        {
            if (_detonationCoreSphere is not null) _detonationCoreSphere.Visible = false;
            if (_detonationMushroomSphere is not null) _detonationMushroomSphere.Visible = false;
            if (_firePlume is not null) _firePlume.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float dissolveU = VfxKit.SmoothStep(2.05f, 2.68f, t);

        // Rich molten gold-crimson core sphere (capped at 2.2f emission to avoid whiteout)
        if (_detonationCoreSphere is not null)
        {
            float coreU = VfxKit.Clamp01(age / 0.55f);
            float coreAlpha = 1.0f - VfxKit.EaseOutQuad(coreU);
            _detonationCoreSphere.Visible = coreAlpha > 0.01f;
            _detonationCoreSphere.Scale = Vector3.One * Mathf.Lerp(0.55f, 2.55f, VfxKit.EaseOutCubic(coreU));
            VfxPrimitives.SetShaderParam(_detonationCoreSphere, "alpha_scale", coreAlpha);
            VfxPrimitives.SetShaderParam(_detonationCoreSphere, "dissolve", VfxKit.SmoothStep(0.35f, 1.0f, coreU));
            VfxPrimitives.SetShaderParam(_detonationCoreSphere, "emission_strength", 2.2f * coreAlpha);
        }

        // Rich crimson-orange outer mushroom sphere (emission 1.8f)
        if (_detonationMushroomSphere is not null)
        {
            float expandU = VfxKit.Clamp01(age / 0.90f);
            float domeAlpha = (1.0f - dissolveU) * (1.0f - 0.35f * expandU);
            float curRadiusScale = Mathf.Lerp(0.65f, 3.60f, VfxKit.EaseOutCubic(expandU));

            _detonationMushroomSphere.Visible = domeAlpha > 0.01f;
            _detonationMushroomSphere.Position = Context.TargetPos + new Vector3(
                0.0f,
                Mathf.Lerp(0.35f, 1.35f, VfxKit.EaseOutCubic(expandU)) * _scale,
                0.0f);
            _detonationMushroomSphere.Scale = new Vector3(curRadiusScale, curRadiusScale * 0.86f, curRadiusScale);

            VfxPrimitives.SetShaderParam(_detonationMushroomSphere, "alpha_scale", domeAlpha);
            VfxPrimitives.SetShaderParam(_detonationMushroomSphere, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(_detonationMushroomSphere, "emission_strength", Mathf.Lerp(1.8f, 0.9f, dissolveU));
        }

        // Towering upward fire plume
        if (_firePlume is not null)
        {
            float plumeU = VfxKit.Clamp01(age / 0.72f);
            float plumeAlpha = (1.0f - dissolveU) * VfxKit.SmoothStep(0.0f, 0.10f, age);
            float heightScale = Mathf.Lerp(0.25f, 1.35f, VfxKit.EaseOutCubic(plumeU));
            float widthScale = Mathf.Lerp(0.65f, 1.25f, VfxKit.EaseOutCubic(plumeU));

            _firePlume.Visible = plumeAlpha > 0.01f;
            _firePlume.Position = Context.TargetPos + new Vector3(0.0f, 1.4f * _scale * heightScale, 0.0f);
            _firePlume.Scale = new Vector3(widthScale, heightScale, widthScale);

            VfxPrimitives.SetShaderParam(_firePlume, "alpha_scale", plumeAlpha * 0.92f);
            VfxPrimitives.SetShaderParam(_firePlume, "dissolve", Mathf.Lerp(0.25f, 0.95f, dissolveU));
            VfxPrimitives.SetShaderParam(_firePlume, "emission_strength", 2.0f * plumeAlpha);
        }
    }

    private void UpdateShockwaves(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _shockwaves.Count; i++)
            {
                _shockwaves[i].Node.Visible = false;
            }

            return;
        }

        for (int i = 0; i < _shockwaves.Count; i++)
        {
            ShockwaveSpec wave = _shockwaves[i];
            float age = t - (ImpactTime + wave.Delay);
            if (age <= 0.0f || age >= 0.85f)
            {
                wave.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / 0.85f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float ringScale = Mathf.Lerp(0.45f, wave.MaxScale, VfxKit.EaseOutCubic(u));

            wave.Node.Visible = alpha > 0.01f;
            wave.Node.Scale = new Vector3(ringScale, 1.0f, ringScale);

            Color c = i == 0 ? BlindingCorePalette.Core : MeteorFirePalette.Primary;
            wave.Material.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
            wave.Material.EmissionEnergyMultiplier = 2.4f * alpha;
        }
    }

    private void UpdateMagmaCrater(float t)
    {
        if (_magmaCraterMark is null)
        {
            return;
        }

        if (t < ImpactTime)
        {
            _magmaCraterMark.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.30f));

        // Glowing cracked magma cools smoothly in Phase 4 (2.05-2.7s)
        float coolT = VfxKit.Clamp01((t - 2.05f) / 0.65f);
        float fade = 1.0f - VfxKit.SmoothStep(2.10f, 2.68f, t);
        float emission = Mathf.Lerp(2.9f, 0.35f, coolT);

        _magmaCraterMark.Visible = fade > 0.01f;
        _magmaCraterMark.Scale = Vector3.One * Mathf.Lerp(0.40f, 1.0f, spread);

        VfxPrimitives.SetShaderParam(_magmaCraterMark, "progress", spread);
        VfxPrimitives.SetShaderParam(_magmaCraterMark, "fade", fade);
        VfxPrimitives.SetShaderParam(_magmaCraterMark, "emission_strength", emission);
    }

    private void UpdateFragments(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _fragments.Count; i++)
            {
                _fragments[i].Node.Visible = false;
            }

            return;
        }

        float age = t - ImpactTime;
        float coolFade = 1.0f - VfxKit.SmoothStep(2.15f, 2.68f, t);

        for (int i = 0; i < _fragments.Count; i++)
        {
            FragmentSpec frag = _fragments[i];
            float u = VfxKit.Clamp01(age / frag.FlightDuration);
            Vector3 offset = VfxKit.ArcPoint(frag.StartOffset, frag.EndOffset, frag.ArcHeight, u);

            frag.Node.Visible = coolFade > 0.01f;
            frag.Node.Position = Context.TargetPos + offset;

            // Tumble fast in midair, settle on landing
            float spinT = Mathf.Min(age, frag.FlightDuration);
            frag.Node.Rotation = frag.SpinRate * spinT;

            float glow = Mathf.Lerp(2.8f, 0.45f, VfxKit.Clamp01((t - 1.55f) / 0.90f)) * coolFade;
            frag.Material.AlbedoColor = new Color(0.20f, 0.06f, 0.03f, coolFade);
            frag.Material.EmissionEnergyMultiplier = glow;
        }
    }

    private void UpdateRisingCinders(float t)
    {
        if (_risingCinders is null)
        {
            return;
        }

        _risingCinders.Emitting = t >= ImpactTime && t <= 2.45f;
    }

    private void UpdateLights(float t)
    {
        if (_skyRiftLight is not null)
        {
            float riftGlow = VfxKit.Span(t, 0.0f, 1.35f, soft: 0.25f);
            _skyRiftLight.LightEnergy = 3.2f * riftGlow;
        }

        if (_meteorLight is null)
        {
            return;
        }

        if (t < 0.55f)
        {
            _meteorLight.Position = _skyRiftPos;
            _meteorLight.LightEnergy = VfxKit.SmoothStep(0.0f, 0.55f, t) * 2.2f;
        }
        else if (t < ImpactTime)
        {
            float u = VfxKit.Clamp01((t - 0.55f) / (ImpactTime - 0.55f));
            float accel = Mathf.Lerp(u, VfxKit.EaseInCubic(u), 0.55f);
            _meteorLight.Position = _skyRiftPos.Lerp(Context.TargetPos + Vector3.Up * 0.8f, accel);
            _meteorLight.LightEnergy = Mathf.Min(5.0f, Mathf.Lerp(2.4f, 4.6f, u));
        }
        else
        {
            _meteorLight.Position = Context.TargetPos + new Vector3(0.0f, 1.6f * _scale, 0.0f);
            float blastPeak = VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f) * 4.4f;
            float emberGlow = 1.4f * (1.0f - VfxKit.SmoothStep(2.05f, 2.68f, t));
            _meteorLight.LightEnergy = Mathf.Min(5.0f, blastPeak + emberGlow);
        }
    }
}
