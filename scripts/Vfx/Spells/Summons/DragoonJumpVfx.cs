using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Dragoon Jump / Dragon Dive VFX:
/// launches straight skyward from the caster inside a supersonic ring and azure-silver wind
/// streak ribbon, locks onto the target tile with a crimson-cyan 4-point crosshair rune seal,
/// plunges a blazing azure-gold dragon spear wrapped in a spiral energy cone and comet ribbon
/// vertically like a meteor, and detonates in a cracked earth crater, twin sonic shockwaves,
/// flung rock debris, and soaring azure-gold sparks.
/// </summary>
[VfxSpell("dragoon_jump")]
public partial class DragoonJumpVfx : VfxBaseEffect
{
    private const float LockStart = 0.45f;
    private const float DiveStart = 0.68f;
    private const float LaunchHeight = 4.6f;
    private const float DiveHeight = 5.0f;
    private const int StreakSamples = 14;
    private const int RockDebrisCount = 8;

    private static readonly VfxPalette AzureWindPalette = new(
        Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.28f, 0.78f, 1.00f, 1.0f),
        Secondary: new Color(0.68f, 0.86f, 1.00f, 1.0f),
        DarkAccent: new Color(0.06f, 0.16f, 0.36f, 1.0f),
        LightColor: new Color(0.60f, 0.90f, 1.00f, 1.0f));

    private static readonly VfxPalette DragonGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.80f, 0.24f, 1.0f),
        Secondary: new Color(0.12f, 0.36f, 0.82f, 1.0f),
        DarkAccent: new Color(0.14f, 0.12f, 0.26f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.56f, 1.0f));

    private static readonly VfxPalette CrosshairCrimsonPalette = new(
        Core: new Color(0.88f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(1.00f, 0.26f, 0.34f, 1.0f),
        Secondary: new Color(0.24f, 0.92f, 1.00f, 1.0f),
        DarkAccent: new Color(0.22f, 0.04f, 0.10f, 1.0f),
        LightColor: new Color(1.00f, 0.48f, 0.56f, 1.0f));

    private static readonly VfxPalette CraterEarthPalette = new(
        Core: new Color(0.32f, 0.78f, 1.00f, 1.0f),
        Primary: new Color(1.00f, 0.68f, 0.20f, 1.0f),
        Secondary: new Color(0.36f, 0.26f, 0.16f, 1.0f),
        DarkAccent: new Color(0.12f, 0.09f, 0.06f, 1.0f),
        LightColor: new Color(0.55f, 0.84f, 1.00f, 1.0f));

    private readonly Vector3[] _launchStreakBuffer = new Vector3[StreakSamples];
    private readonly Vector3[] _cometBuffer = new Vector3[StreakSamples];
    private readonly RockDebris[] _rocks = new RockDebris[RockDebrisCount];

    private float _scale;
    private Material? _spearMaterial;

    private MeshInstance3D? _launchRing;
    private MeshInstance3D? _launchWindRibbon;
    private MeshInstance3D? _crosshairSeal;
    private Node3D? _spearRoot;
    private MeshInstance3D? _dragonSpear;
    private MeshInstance3D? _spiralCone;
    private MeshInstance3D? _sonicWake;
    private MeshInstance3D? _cometRibbon;
    private MeshInstance3D? _craterMark;
    private MeshInstance3D? _sonicRingPrimary;
    private MeshInstance3D? _sonicRingSecondary;
    private MeshInstance3D? _machConeUpper;
    private MeshInstance3D? _machConeLower;
    private CpuParticles3D? _soaringSparks;
    private OmniLight3D? _launchLight;
    private OmniLight3D? _impactLight;

    private sealed class RockDebris
    {
        public MeshInstance3D Mesh = null!;
        public Vector3 StartPos;
        public Vector3 LandPos;
        public float ArcHeight;
        public float LandTime;
        public Vector3 SpinAxis;
        public float SpinSpeed;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 1.02f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        // Phase 1: Supersonic launch ring & rising azure-silver wind streak ribbon at CasterPos
        _launchRing = VfxPrimitives.CreateShockRing(0.34f * _scale, 0.70f * _scale, AzureWindPalette, emission: 3.8f);
        _launchRing.Position = Context.CasterPos + new Vector3(0.0f, 0.08f, 0.0f);
        _launchRing.Visible = false;
        AddChild(_launchRing);

        _launchWindRibbon = VfxPrimitives.CreateDynamicRibbon(AzureWindPalette, emission: 4.0f, jitterAmp: 0.06f);
        _launchWindRibbon.Visible = false;
        AddChild(_launchWindRibbon);

        // Phase 2: Crimson-cyan crosshair lock-on seal (starPoints = 4) & diving Dragon Spear
        _crosshairSeal = VfxPrimitives.CreateRuneSeal(1.65f * _scale, CrosshairCrimsonPalette, starPoints: 4, spinSpeed: 1.65f, emission: 3.2f);
        _crosshairSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _crosshairSeal.Visible = false;
        VfxPrimitives.SetShaderParam(_crosshairSeal, "progress", 0.0f);
        AddChild(_crosshairSeal);

        _spearRoot = new Node3D
        {
            Visible = false
        };
        AddChild(_spearRoot);

        ArrayMesh spearMesh = VfxPrimitives.CreateSwordMesh(3.4f * _scale, 0.42f * _scale);
        _spearMaterial = VfxPrimitives.CreateCrystalMaterial(DragonGoldPalette, alpha: 0.98f, emission: 1.6f);
        _dragonSpear = new MeshInstance3D
        {
            Mesh = spearMesh,
            MaterialOverride = _spearMaterial,
            Position = new Vector3(0.0f, 1.7f * _scale, 0.0f),
            Rotation = new Vector3(Mathf.Pi, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _spearRoot.AddChild(_dragonSpear);

        // Spiral energy cone sheathing the diving spear (narrow tip at bottom, wide wake at top)
        _spiralCone = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.72f * _scale,
            bottomRadius: 0.08f * _scale,
            height: 2.9f * _scale,
            palette: AzureWindPalette,
            emission: 4.2f,
            scroll: new Vector2(2.8f, -5.2f));
        _spiralCone.Visible = false;
        AddChild(_spiralCone);

        // Lingering vertical sonic wake along the dive column
        _sonicWake = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.52f * _scale,
            bottomRadius: 0.24f * _scale,
            height: DiveHeight * _scale,
            palette: AzureWindPalette,
            emission: 2.6f,
            scroll: new Vector2(1.4f, -4.6f));
        _sonicWake.Visible = false;
        AddChild(_sonicWake);

        _cometRibbon = VfxPrimitives.CreateDynamicRibbon(DragonGoldPalette, emission: 4.6f, jitterAmp: 0.09f);
        _cometRibbon.Visible = false;
        AddChild(_cometRibbon);

        // Phase 3: Cracked earth crater, twin sonic shockwave rings, rock debris & soaring sparks
        _craterMark = VfxPrimitives.CreateGroundMark(2.65f * _scale, CraterEarthPalette, patternType: 2, emission: 2.6f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);

        _sonicRingPrimary = VfxPrimitives.CreateShockRing(0.45f, 1.0f, AzureWindPalette, emission: 4.5f);
        _sonicRingPrimary.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _sonicRingPrimary.Visible = false;
        AddChild(_sonicRingPrimary);

        _sonicRingSecondary = VfxPrimitives.CreateShockRing(0.55f, 1.0f, DragonGoldPalette, emission: 3.6f);
        _sonicRingSecondary.Position = Context.TargetPos + new Vector3(0.0f, 0.15f, 0.0f);
        _sonicRingSecondary.Visible = false;
        AddChild(_sonicRingSecondary);

        _machConeUpper = VfxPrimitives.CreateShockRing(0.42f, 0.88f, AzureWindPalette, emission: 2.6f);
        _machConeUpper.Position = Context.TargetPos + new Vector3(0.0f, 1.6f * _scale, 0.0f);
        _machConeUpper.Visible = false;
        AddChild(_machConeUpper);

        _machConeLower = VfxPrimitives.CreateShockRing(0.48f, 0.92f, DragonGoldPalette, emission: 2.4f);
        _machConeLower.Position = Context.TargetPos + new Vector3(0.0f, 0.9f * _scale, 0.0f);
        _machConeLower.Visible = false;
        AddChild(_machConeLower);

        SetupRockDebris();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.36f, -3.0f);

        CpuParticles3D impactBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.2f * _scale,
            speedMax: 8.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: DragonGoldPalette.Core,
            endColor: AzureWindPalette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        impactBurst.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(impactBurst);

        Color dustStart = new(CraterEarthPalette.Secondary.R, CraterEarthPalette.Secondary.G, CraterEarthPalette.Secondary.B, 0.72f);
        Color dustEnd = new(0.16f, 0.12f, 0.08f, 0.0f);
        CpuParticles3D dustPlume = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.88f,
            speedMin: 1.6f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.38f * _scale,
            scaleMax: 0.86f * _scale,
            startColor: dustStart,
            endColor: dustEnd,
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            spread: 115.0f,
            starSprite: false,
            additive: false);
        if (dustPlume.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D dustMat)
        {
            dustMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        dustPlume.Position = Context.TargetPos + Vector3.Up * (0.20f * _scale);
        AddChild(dustPlume);

        // Secondary bursts on any extra AoE affected tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSpark = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.55f,
                speedMin: 1.8f * _scale,
                speedMax: 4.4f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: AzureWindPalette.Core,
                endColor: DragonGoldPalette.Primary,
                gravity: new Vector3(0.0f, -2.5f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + Vector3.Up * (0.20f * _scale);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateLaunchAscent(t);
        UpdateCrosshairSeal(t);
        UpdateDragonSpearDive(t);
        UpdateCraterAndShockwaves(t);
        UpdateRockDebris(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupRockDebris()
    {
        VfxPalette rockPal = new(
            CraterEarthPalette.Primary,
            CraterEarthPalette.Secondary,
            CraterEarthPalette.DarkAccent,
            CraterEarthPalette.DarkAccent,
            CraterEarthPalette.LightColor);

        for (int i = 0; i < RockDebrisCount; i++)
        {
            float sizeMul = Mathf.Lerp(0.75f, 1.30f, VfxKit.Hash(i, 13, 5));
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(0.22f * _scale * sizeMul, seed: 501 + i * 23);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(rockPal, alpha: 0.96f, emission: 1.2f);

            MeshInstance3D rock = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rock);

            float angle = (i / (float)RockDebrisCount) * Mathf.Tau + (VfxKit.Hash(i, 29, 7) - 0.5f) * 0.35f;
            float dist = Mathf.Lerp(1.25f, 2.55f, VfxKit.Hash(i, 37, 11)) * _scale;

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 43, 1) - 0.5f,
                VfxKit.Hash(i, 47, 3) - 0.5f,
                VfxKit.Hash(i, 53, 5) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _rocks[i] = new RockDebris
            {
                Mesh = rock,
                StartPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * 0.30f * _scale, 0.12f * _scale, Mathf.Sin(angle) * 0.30f * _scale),
                LandPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, 0.08f * _scale, Mathf.Sin(angle) * dist),
                ArcHeight = Mathf.Lerp(1.8f, 3.4f, VfxKit.Hash(i, 61, 9)) * _scale,
                LandTime = ImpactTime + Mathf.Lerp(0.45f, 0.68f, VfxKit.Hash(i, 71, 2)),
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(5.5f, 11.5f, VfxKit.Hash(i, 83, 4))
            };
        }
    }

    private void SetupParticlesAndLights()
    {
        _soaringSparks = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.78f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: DragonGoldPalette.Core,
            endColor: AzureWindPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 68.0f,
            starSprite: true,
            additive: true);
        _soaringSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _soaringSparks.EmissionRingRadius = 1.65f * _scale;
        _soaringSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _soaringSparks.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        _soaringSparks.Emitting = false;
        AddChild(_soaringSparks);

        _launchLight = VfxPrimitives.CreateDynamicLight(AzureWindPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _launchLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_launchLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(DragonGoldPalette.LightColor, energy: 0.0f, range: 13.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.3f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateLaunchAscent(float t)
    {
        if (_launchRing is not null)
        {
            const float ringDur = 0.45f;
            if (t >= ringDur)
            {
                _launchRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(t / ringDur);
                float scale = Mathf.Lerp(0.45f, 3.2f, VfxKit.EaseOutCubic(u));
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                _launchRing.Visible = alpha > 0.01f;
                _launchRing.Scale = new Vector3(scale, 1.0f, scale);
                ApplyShockRingAlpha(_launchRing, AzureWindPalette.Primary, alpha, 3.8f);
            }
        }

        if (_launchWindRibbon is not null)
        {
            const float streakEnd = 0.60f;
            if (t >= streakEnd)
            {
                _launchWindRibbon.Visible = false;
            }
            else
            {
                float ascendU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
                float tailU = VfxKit.SmoothStep(0.18f, 0.56f, t);
                float yBot = Mathf.Lerp(0.0f, LaunchHeight * 0.72f, tailU) * _scale;
                float yTop = Mathf.Lerp(0.35f, LaunchHeight, ascendU) * _scale;
                float alpha = 1.0f - VfxKit.SmoothStep(0.35f, streakEnd, t);

                _launchWindRibbon.Visible = alpha > 0.01f;
                for (int i = 0; i < StreakSamples; i++)
                {
                    float u = i / (float)(StreakSamples - 1);
                    float y = Mathf.Lerp(yBot, yTop, u);
                    float spiralR = 0.14f * _scale * Mathf.Sin(u * Mathf.Pi);
                    float ang = u * Mathf.Tau * 1.5f + t * 14.0f;
                    _launchStreakBuffer[i] = Context.CasterPos + new Vector3(Mathf.Cos(ang) * spiralR, y, Mathf.Sin(ang) * spiralR);
                }

                VfxPrimitives.UpdateRibbon(_launchWindRibbon, _launchStreakBuffer, 0.10f * _scale * alpha, 0.34f * _scale * alpha);
                VfxPrimitives.SetShaderParam(_launchWindRibbon, "alpha_scale", alpha);
            }
        }
    }

    private void UpdateCrosshairSeal(float t)
    {
        if (_crosshairSeal is null)
        {
            return;
        }

        if (t < LockStart || t >= 1.55f)
        {
            _crosshairSeal.Visible = false;
            return;
        }

        float snapIn = VfxKit.EaseOutBack(VfxKit.Clamp01((t - LockStart) / 0.18f));
        float fadeOut = 1.0f - VfxKit.SmoothStep(ImpactTime, 1.52f, t);
        float lockTighten = Mathf.Lerp(1.18f, 0.88f, VfxKit.Clamp01((t - LockStart) / 0.45f));
        float pulse = 1.0f + 0.25f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.18f);

        _crosshairSeal.Visible = fadeOut > 0.01f;
        _crosshairSeal.Scale = Vector3.One * (snapIn * lockTighten);
        _crosshairSeal.Rotation = new Vector3(0.0f, (t - LockStart) * 2.2f, 0.0f);
        VfxPrimitives.SetShaderParam(_crosshairSeal, "progress", VfxKit.Clamp01((t - LockStart) / 0.22f) * fadeOut);
        VfxPrimitives.SetShaderParam(_crosshairSeal, "emission_strength", 3.4f * pulse * fadeOut);
    }

    private void UpdateDragonSpearDive(float t)
    {
        if (_spearRoot is null || _dragonSpear is null || _spiralCone is null || _cometRibbon is null)
        {
            return;
        }

        if (t < DiveStart || t >= 1.92f)
        {
            _spearRoot.Visible = false;
            _spiralCone.Visible = false;
            _cometRibbon.Visible = false;
            if (_sonicWake is not null) _sonicWake.Visible = false;
            return;
        }

        float diveU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - DiveStart) / (ImpactTime - DiveStart)));
        float topY = DiveHeight * _scale;
        float plantY = 1.45f * _scale;
        float spearY = Mathf.Lerp(topY, plantY, diveU);
        Vector3 spearPos = Context.TargetPos + Vector3.Up * spearY;

        float dissolve = VfxKit.SmoothStep(1.40f, 1.88f, t);
        float spin = t < ImpactTime ? (t - DiveStart) * 16.0f : (ImpactTime - DiveStart) * 16.0f;

        // Point faceted dragon blade straight down (-Y) and spin around vertical axis
        _spearRoot.Visible = dissolve < 0.99f;
        _spearRoot.Position = spearPos;
        _spearRoot.Rotation = new Vector3(0.0f, spin, 0.0f);
        _spearRoot.Scale = Vector3.One * (1.0f - 0.15f * dissolve);

        float impactFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.16f);
        if (_spearMaterial is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", DragonGoldPalette.Secondary.Lerp(DragonGoldPalette.Primary, impactFlash * 0.35f));
            sm.SetShaderParameter("rim_color", DragonGoldPalette.Primary.Lerp(DragonGoldPalette.Core, impactFlash * 0.65f));
            sm.SetShaderParameter("emission_strength", (1.6f + 1.4f * impactFlash) * (1.0f - 0.5f * dissolve));
            sm.SetShaderParameter("alpha_val", 0.98f * (1.0f - dissolve));
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (_spearMaterial is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(DragonGoldPalette.Primary.R, DragonGoldPalette.Primary.G, DragonGoldPalette.Primary.B, 1.0f - dissolve);
        }

        // Spiral energy cone wrapping the spear during dive and impact burst
        float coneFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.05f, 1.48f, t);
        if (coneFade > 0.01f)
        {
            _spiralCone.Visible = true;
            _spiralCone.Position = spearPos + Vector3.Up * (0.25f * _scale);
            _spiralCone.Rotation = new Vector3(0.0f, -t * 14.0f, 0.0f);
            float coneScale = 1.0f + 0.45f * VfxKit.Clamp01((t - ImpactTime) / 0.25f);
            _spiralCone.Scale = new Vector3(coneScale, 1.0f, coneScale);
            VfxPrimitives.SetShaderParam(_spiralCone, "alpha_scale", 0.88f * coneFade);
            VfxPrimitives.SetShaderParam(_spiralCone, "dissolve", 1.0f - coneFade);
        }
        else
        {
            _spiralCone.Visible = false;
        }

        // Streaking meteor comet ribbon trailing from sky down to spear tail
        float cometFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.15f, 1.82f, t);
        if (cometFade > 0.01f)
        {
            _cometRibbon.Visible = true;
            float trailTopY = Mathf.Lerp(topY + 0.8f * _scale, plantY + 2.4f * _scale, VfxKit.SmoothStep(ImpactTime + 0.10f, 1.82f, t));
            Vector3 trailStart = Context.TargetPos + Vector3.Up * trailTopY;
            Vector3 trailEnd = spearPos + Vector3.Up * (0.95f * _scale);

            for (int i = 0; i < StreakSamples; i++)
            {
                float u = i / (float)(StreakSamples - 1);
                Vector3 pt = trailStart.Lerp(trailEnd, u);
                float wave = Mathf.Sin(u * Mathf.Pi * 3.0f - t * 22.0f) * 0.10f * _scale * (1.0f - u);
                _cometBuffer[i] = pt + new Vector3(wave, 0.0f, -wave * 0.7f);
            }

            VfxPrimitives.UpdateRibbon(_cometRibbon, _cometBuffer, 0.06f * _scale * cometFade, 0.48f * _scale * cometFade);
            VfxPrimitives.SetShaderParam(_cometRibbon, "alpha_scale", cometFade);
        }
        else
        {
            _cometRibbon.Visible = false;
        }

        // Lingering vertical sonic wake column
        if (_sonicWake is not null)
        {
            float wakeFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.18f, 1.88f, t);
            if (wakeFade <= 0.01f)
            {
                _sonicWake.Visible = false;
            }
            else
            {
                float wakeBottom = Mathf.Max(0.25f * _scale, spearY - 0.5f * _scale);
                float wakeTop = topY + 0.4f * _scale;
                float wakeSpan = Mathf.Max(0.2f * _scale, wakeTop - wakeBottom);
                float wakeExpand = 1.0f + 0.65f * VfxKit.Clamp01((t - ImpactTime) / 0.45f);
                _sonicWake.Visible = true;
                _sonicWake.Position = Context.TargetPos + Vector3.Up * ((wakeBottom + wakeTop) * 0.5f);
                _sonicWake.Scale = new Vector3(wakeExpand, wakeSpan / (DiveHeight * _scale), wakeExpand);
                _sonicWake.Rotation = new Vector3(0.0f, t * 4.5f, 0.0f);
                VfxPrimitives.SetShaderParam(_sonicWake, "alpha_scale", 0.75f * wakeFade);
                VfxPrimitives.SetShaderParam(_sonicWake, "dissolve", 1.0f - wakeFade);
                VfxPrimitives.SetShaderParam(_sonicWake, "emission_strength", 2.6f * wakeFade);
            }
        }
    }

    private void UpdateCraterAndShockwaves(float t)
    {
        float age = t - ImpactTime;
        if (age < 0.0f)
        {
            if (_craterMark is not null) _craterMark.Visible = false;
            if (_sonicRingPrimary is not null) _sonicRingPrimary.Visible = false;
            if (_sonicRingSecondary is not null) _sonicRingSecondary.Visible = false;
            if (_machConeUpper is not null) _machConeUpper.Visible = false;
            if (_machConeLower is not null) _machConeLower.Visible = false;
            return;
        }

        if (_craterMark is not null)
        {
            float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f));
            float fade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);
            _craterMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", spread);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }

        UpdateRing(_sonicRingPrimary, age, 0.60f, 3.8f * _scale, AzureWindPalette.Core, 4.5f);
        UpdateRing(_sonicRingSecondary, age - 0.06f, 0.72f, 4.5f * _scale, DragonGoldPalette.Primary, 3.6f);
        UpdateMachChevron(_machConeUpper, age, 0.42f, 1.6f * _scale, 0.72f * _scale, 2.35f * _scale, AzureWindPalette.Primary, 2.6f);
        UpdateMachChevron(_machConeLower, age, 0.38f, 0.9f * _scale, 0.28f * _scale, 2.85f * _scale, DragonGoldPalette.Primary, 2.4f);
    }

    private void UpdateRockDebris(float t)
    {
        float age = t - ImpactTime;
        float fadeDissolve = VfxKit.SmoothStep(1.78f, 2.20f, t);

        for (int i = 0; i < RockDebrisCount; i++)
        {
            RockDebris r = _rocks[i];
            if (age < 0.0f || fadeDissolve >= 0.99f)
            {
                r.Mesh.Visible = false;
                continue;
            }

            r.Mesh.Visible = true;
            if (t < r.LandTime)
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / Mathf.Max(0.05f, r.LandTime - ImpactTime));
                r.Mesh.Position = VfxKit.ArcPoint(r.StartPos, r.LandPos, r.ArcHeight, u);
                r.Mesh.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(u * 4.0f)));
                r.Mesh.Rotation = r.SpinAxis * (u * r.SpinSpeed);
                VfxPrimitives.SetShaderParam(r.Mesh, "dissolve", 0.0f);
            }
            else
            {
                r.Mesh.Position = r.LandPos;
                r.Mesh.Scale = Vector3.One * Mathf.Lerp(1.0f, 0.15f, fadeDissolve);
                r.Mesh.Rotation = r.SpinAxis * r.SpinSpeed;
                VfxPrimitives.SetShaderParam(r.Mesh, "dissolve", fadeDissolve);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_soaringSparks is not null)
        {
            _soaringSparks.Emitting = t >= ImpactTime && t <= 2.02f;
        }

        if (_launchLight is not null)
        {
            _launchLight.LightEnergy = VfxKit.Bell(t, 0.03f, 0.24f) * 4.2f;
        }

        if (_impactLight is not null)
        {
            float diveGlow = VfxKit.Span(t, DiveStart, 1.65f, 0.12f) * 2.8f;
            float blast = VfxKit.Bell(t - ImpactTime, 0.02f, 0.42f) * 8.5f;
            float fade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);
            _impactLight.LightEnergy = (diveGlow + blast) * fade;
        }
    }

    private void UpdateMachChevron(
        MeshInstance3D? ring,
        float age,
        float duration,
        float startY,
        float endY,
        float maxRadius,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / duration);
        float scale = Mathf.Lerp(0.35f * _scale, maxRadius, VfxKit.EaseOutCubic(u));
        float y = Mathf.Lerp(startY, endY, VfxKit.EaseOutQuad(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Position = Context.TargetPos + new Vector3(0.0f, y, 0.0f);
        ring.Scale = new Vector3(scale, 1.0f, scale);
        ApplyShockRingAlpha(ring, tint, alpha, baseEmission);
    }

    private static void UpdateRing(MeshInstance3D? ring, float age, float duration, float maxRadius, Color tint, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= duration)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / duration);
        float scale = Mathf.Lerp(0.45f, maxRadius, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Scale = new Vector3(scale, 1.0f, scale);
        ApplyShockRingAlpha(ring, tint, alpha, baseEmission);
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
