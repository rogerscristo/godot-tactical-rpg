using System;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Runic Nova VFX: triple counter-rotating rune cathedral stacked vertically above the target,
/// synchronized by an arcane beam-pillar, 6 orbiting crystalline rune shards, and triple-tier shock rings.
/// </summary>
[VfxSpell("runic_nova")]
public partial class RunicNovaVfx : VfxBaseEffect
{
    private const int SealCount = 3;
    private const int ShardCount = 6;
    private const float Phase1End = 0.75f;
    private const float Phase2End = 1.65f;

    private static readonly VfxPalette IndigoCyanRune = new(
        Core: new Color(0.94f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.22f, 0.84f, 1.00f, 1.0f),
        Secondary: new Color(0.30f, 0.24f, 0.94f, 1.0f),
        DarkAccent: new Color(0.08f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.56f, 0.88f, 1.00f, 1.0f));

    private static readonly VfxPalette MagentaLavenderRune = new(
        Core: new Color(1.00f, 0.92f, 1.00f, 1.0f),
        Primary: new Color(0.86f, 0.32f, 0.98f, 1.0f),
        Secondary: new Color(0.38f, 0.22f, 0.92f, 1.0f),
        DarkAccent: new Color(0.12f, 0.05f, 0.26f, 1.0f),
        LightColor: new Color(0.84f, 0.56f, 1.00f, 1.0f));

    private static readonly float[] SealHeights = { 0.08f, 1.35f, 2.75f };
    private static readonly float[] SealRadii = { 1.85f, 1.50f, 1.15f };
    private static readonly int[] SealStarPoints = { 6, 8, 5 };
    private static readonly float[] SealSpinDirs = { 1.0f, -1.0f, 1.0f };

    private readonly MeshInstance3D[] _seals = new MeshInstance3D[SealCount];
    private readonly MeshInstance3D[] _shockRings = new MeshInstance3D[SealCount];
    private readonly MeshInstance3D[] _shards = new MeshInstance3D[ShardCount];

    private float _scale;
    private MeshInstance3D? _outerPillar;
    private MeshInstance3D? _innerBeam;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.20f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        // Triple vertically stacked counter-rotating rune seals.
        for (int i = 0; i < SealCount; i++)
        {
            VfxPalette sealPal = (i == 1) ? MagentaLavenderRune : IndigoCyanRune;
            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(
                SealRadii[i] * _scale,
                sealPal,
                starPoints: SealStarPoints[i],
                spinSpeed: SealSpinDirs[i] * (1.1f + 0.3f * i),
                emission: 2.6f);
            seal.Position = Context.TargetPos + Vector3.Up * (SealHeights[i] * _scale);
            AddChild(seal);
            _seals[i] = seal;

            // Simultaneous shock ring emitter at each tier height.
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.32f * _scale,
                0.80f * _scale,
                sealPal,
                emission: 3.4f);
            ring.Position = Context.TargetPos + Vector3.Up * (SealHeights[i] * _scale);
            ring.Visible = false;
            AddChild(ring);
            _shockRings[i] = ring;
        }

        // Synchronized arcane beam-pillar connecting all 3 seals.
        float bottomY = SealHeights[0] * _scale;
        float topY = SealHeights[2] * _scale;
        float pillarHeight = (topY - bottomY) + 0.20f * _scale;
        float pillarCenterY = (bottomY + topY) * 0.5f;

        _outerPillar = VfxPrimitives.CreateEnergyCylinder(
            0.52f * _scale,
            0.64f * _scale,
            pillarHeight,
            MagentaLavenderRune,
            emission: 1.3f,
            scroll: new Vector2(0.4f, -2.6f));
        _outerPillar.Position = Context.TargetPos + Vector3.Up * pillarCenterY;
        VfxPrimitives.SetShaderParam(_outerPillar, "alpha_scale", 0.40f);
        VfxPrimitives.SetShaderParam(_outerPillar, "fresnel_power", 3.0f);
        _outerPillar.Visible = false;
        AddChild(_outerPillar);

        _innerBeam = VfxPrimitives.CreateEnergyCylinder(
            0.22f * _scale,
            0.26f * _scale,
            pillarHeight * 1.04f,
            IndigoCyanRune,
            emission: 2.0f,
            scroll: new Vector2(-0.6f, -3.8f));
        _innerBeam.Position = Context.TargetPos + Vector3.Up * pillarCenterY;
        VfxPrimitives.SetShaderParam(_innerBeam, "alpha_scale", 0.40f);
        VfxPrimitives.SetShaderParam(_innerBeam, "fresnel_power", 3.0f);
        _innerBeam.Visible = false;
        AddChild(_innerBeam);

        // 6 floating crystalline rune shards orbiting the AoE perimeter.
        ArrayMesh shardMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.14f * _scale, height: 0.88f * _scale, sides: 6);
        for (int i = 0; i < ShardCount; i++)
        {
            VfxPalette shardPal = (i % 2 == 0) ? IndigoCyanRune : MagentaLavenderRune;
            MeshInstance3D shard = new()
            {
                Mesh = shardMesh,
                MaterialOverride = VfxPrimitives.CreateCrystalMaterial(shardPal, alpha: 0.92f, emission: 1.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            VfxPrimitives.SetShaderParam(shard, "tip_glow", 0.25f);
            AddChild(shard);
            _shards[i] = shard;
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(MagentaLavenderRune.LightColor, energy: 2.2f, range: 7.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (SealHeights[1] * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.25f, -1.6f);

        // Vivid lavender-cyan star sparks erupting from the rune cathedral.
        CpuParticles3D upperSparks = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.72f,
            speedMin: 2.4f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.21f * _scale,
            startColor: IndigoCyanRune.Core,
            endColor: MagentaLavenderRune.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        upperSparks.Position = Context.TargetPos + Vector3.Up * (SealHeights[1] * _scale);
        AddChild(upperSparks);

        CpuParticles3D groundSparks = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: MagentaLavenderRune.Core,
            endColor: IndigoCyanRune.Primary,
            gravity: new Vector3(0.0f, 0.5f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        groundSparks.Position = Context.TargetPos + Vector3.Up * (0.28f * _scale);
        AddChild(groundSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSeals(t);
        UpdateBeamPillar(t);
        UpdateCrystalShards(t);
        UpdateShockRings(t);
        UpdateDynamicLight(t);
    }

    private void UpdateSeals(float t)
    {
        for (int i = 0; i < SealCount; i++)
        {
            MeshInstance3D seal = _seals[i];

            float staggerIn = i * 0.08f;
            float open = VfxKit.EaseOutBack(VfxKit.Clamp01((t - staggerIn) / 0.34f));

            // Phase 3: shrink and fade in staggered sequence from TOP (i=2) to BOTTOM (i=0).
            int topToBottomOrder = (SealCount - 1) - i;
            float fadeStart = Phase2End + topToBottomOrder * 0.11f;
            float fadeEnd = Mathf.Min(Duration, fadeStart + 0.33f);
            float exit = 1.0f - VfxKit.SmoothStep(fadeStart, fadeEnd, t);

            seal.Visible = open > 0.01f && exit > 0.01f;
            float surge = 1.0f + 0.10f * VfxKit.Bell(t - ImpactTime, 0.08f, 0.35f);
            float scaleVal = open * Mathf.Lerp(0.35f, 1.0f, exit) * surge;
            seal.Scale = Vector3.One * scaleVal;

            float spinRate = SealSpinDirs[i] * (1.25f + 1.85f * VfxKit.Clamp01(t / Phase2End));
            seal.Rotation = new Vector3(0.0f, t * spinRate, 0.0f);

            float intensityRamp = Mathf.Lerp(2.2f, 4.2f, VfxKit.SmoothStep(0.0f, ImpactTime, t));
            VfxPrimitives.SetShaderParam(seal, "progress", VfxKit.Clamp01(open * exit));
            VfxPrimitives.SetShaderParam(seal, "emission_strength", intensityRamp * exit);
        }
    }

    private void UpdateBeamPillar(float t)
    {
        if (_outerPillar is null || _innerBeam is null)
        {
            return;
        }

        if (t < Phase1End || t > Phase2End + 0.12f)
        {
            _outerPillar.Visible = false;
            _innerBeam.Visible = false;
            return;
        }

        float envelope = VfxKit.Span(t, Phase1End, Phase2End + 0.10f, soft: 0.14f);
        float impactBoost = 1.0f + 0.45f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f);
        float radialScale = Mathf.Lerp(0.18f, 1.15f, envelope) * impactBoost;

        _outerPillar.Visible = envelope > 0.01f;
        _outerPillar.Scale = new Vector3(radialScale, 1.0f, radialScale);
        _outerPillar.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
        VfxPrimitives.SetShaderParam(_outerPillar, "alpha_scale", 0.40f * envelope);
        VfxPrimitives.SetShaderParam(_outerPillar, "emission_strength", 1.3f * (0.90f + 0.10f * impactBoost));

        _innerBeam.Visible = envelope > 0.01f;
        _innerBeam.Scale = new Vector3(radialScale * 0.92f, 1.0f, radialScale * 0.92f);
        _innerBeam.Rotation = new Vector3(0.0f, -t * 3.6f, 0.0f);
        VfxPrimitives.SetShaderParam(_innerBeam, "alpha_scale", 0.40f * envelope);
        VfxPrimitives.SetShaderParam(_innerBeam, "emission_strength", 2.0f * (0.90f + 0.10f * impactBoost));
    }

    private void UpdateCrystalShards(float t)
    {
        float emerge = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.18f) / 0.36f));
        float flare = VfxKit.Bell(t - ImpactTime, 0.08f, 0.45f);
        float dissolve = VfxKit.SmoothStep(Phase2End, Duration - 0.15f, t);
        float alive = 1.0f - VfxKit.SmoothStep(Phase2End + 0.25f, Duration, t);

        float orbitRadius = Mathf.Lerp(1.62f, 1.88f, VfxKit.SmoothStep(Phase1End, ImpactTime + 0.25f, t)) * _scale;
        float baseSpin = t * (1.15f + 1.45f * VfxKit.Clamp01(t / Phase2End));

        for (int i = 0; i < ShardCount; i++)
        {
            MeshInstance3D shard = _shards[i];
            if (emerge <= 0.01f || alive <= 0.01f)
            {
                shard.Visible = false;
                continue;
            }

            shard.Visible = true;
            float angle = baseSpin + (i / (float)ShardCount) * Mathf.Tau;
            float heightWave = (0.72f + 0.38f * Mathf.Sin(t * 2.8f + i * 1.05f)) * _scale;
            float lift = heightWave + 0.35f * flare * _scale;

            shard.Position = Context.TargetPos + new Vector3(
                Mathf.Cos(angle) * orbitRadius,
                lift,
                Mathf.Sin(angle) * orbitRadius);

            // Tilt slightly inward toward the cathedral pillar while spinning.
            float tiltAngle = 0.28f + 0.18f * flare;
            Vector3 radialDir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            shard.Rotation = new Vector3(
                -radialDir.Z * tiltAngle,
                angle + t * 1.8f,
                radialDir.X * tiltAngle);

            float shardScale = emerge * (1.0f + 0.28f * flare) * Mathf.Lerp(1.0f, 0.55f, dissolve);
            shard.Scale = Vector3.One * shardScale;

            VfxPrimitives.SetShaderParam(shard, "emission_strength", 1.0f + 0.7f * flare);
            VfxPrimitives.SetShaderParam(shard, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(shard, "alpha_val", 0.92f * alive);
        }
    }

    private void UpdateShockRings(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < SealCount; i++)
            {
                _shockRings[i].Visible = false;
            }
            return;
        }

        // Fire wide radial shock rings from all 3 heights simultaneously at ImpactTime.
        float age = t - ImpactTime;
        const float ringDuration = 0.78f;
        float u = VfxKit.Clamp01(age / ringDuration);
        float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.94f;

        for (int i = 0; i < SealCount; i++)
        {
            MeshInstance3D ring = _shockRings[i];
            ring.Visible = u < 0.99f;
            float maxExpand = (5.4f - i * 0.75f) * _scale;
            float expand = Mathf.Lerp(0.45f, maxExpand, VfxKit.EaseOutCubic(u));
            ring.Scale = new Vector3(expand, 1.0f, expand);

            VfxPalette pal = (i == 1) ? MagentaLavenderRune : IndigoCyanRune;
            if (ring.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, alpha);
                std.EmissionEnergyMultiplier = 3.4f * (1.0f - u * 0.55f);
            }
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float surge = VfxKit.Bell(t - ImpactTime, 0.10f, 0.52f);
        float build = VfxKit.SmoothStep(0.0f, Phase1End, t);
        float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration, t);

        _dynamicLight.LightColor = IndigoCyanRune.LightColor.Lerp(MagentaLavenderRune.LightColor, 0.5f + 0.5f * Mathf.Sin(t * 7.0f));
        _dynamicLight.LightEnergy = (1.8f * build + 5.2f * surge) * fade;
    }
}
