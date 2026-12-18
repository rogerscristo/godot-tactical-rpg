using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Captain Yamamoto Bankai VFX — Zanka no Tachi / Ryujin Jakka (Fortress of Flame):
/// Phase 1 (0.0-0.65s): blazing solar-gold 8-point flame seal ignites beneath TargetPos as waves
/// of superheated ember cinders lift skyward.
/// Phase 2 (0.65-1.95s): 12 towering interconnected solar flame pillars erupt in a grand circular
/// fortress wall (radius = 2.4m) enclosing TargetPos while a blinding white-gold solar core sword
/// (3.2m x 0.42m) cleaves straight down the center at 1.05s, turning the ground to glowing magma
/// cracks (patternType = 2, radius = 3.2m) with a massive rising firestorm.
/// Phase 3 (1.95-2.7s): flame fortress collapses inward into incandescent white ash & golden embers.
/// </summary>
[VfxSpell("ryujin_jakka")]
public partial class RyujinJakkaVfx : VfxBaseEffect
{
    private const int PillarCount = 8;
    private const int BridgeSamples = 8;
    private const float FortressStart = 0.65f;
    private const float SwordDropStart = 0.72f;
    private const float CollapseStart = 1.95f;

    private static readonly VfxPalette SolarGoldPalette = new(
        Core: new Color(1.00f, 0.94f, 0.72f, 1.0f),
        Primary: new Color(0.98f, 0.62f, 0.10f, 1.0f),
        Secondary: new Color(0.72f, 0.11f, 0.02f, 1.0f),
        DarkAccent: new Color(0.05f, 0.015f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.80f, 0.32f, 1.0f));

    private static readonly VfxPalette BlazingFlamePalette = new(
        Core: new Color(1.00f, 0.88f, 0.56f, 1.0f),
        Primary: new Color(0.96f, 0.32f, 0.05f, 1.0f),
        Secondary: new Color(0.58f, 0.05f, 0.01f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.48f, 0.12f, 1.0f));

    private static readonly VfxPalette WhiteGoldCorePalette = new(
        Core: new Color(1.00f, 0.92f, 0.66f, 1.0f),
        Primary: new Color(1.00f, 0.38f, 0.08f, 1.0f),
        Secondary: new Color(0.74f, 0.08f, 0.02f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.86f, 0.48f, 1.0f));

    private sealed class FortressPillar
    {
        public required MeshInstance3D Cylinder { get; init; }
        public required MeshInstance3D BridgeRibbon { get; init; }
        public required float Angle { get; init; }
        public required float HeightScale { get; init; }
        public required float Phase { get; init; }
    }

    private readonly List<FortressPillar> _pillars = new();
    private readonly Vector3[] _bridgeBuffer = new Vector3[BridgeSamples];

    private float _scale;
    private float _attackYaw;
    private bool _collapseAshSpawned;

    private MeshInstance3D? _solarSeal;
    private MeshInstance3D? _magmaCracks;
    private MeshInstance3D? _solarSword;
    private StandardMaterial3D? _swordMat;
    private MeshInstance3D? _solarSwordRim;
    private StandardMaterial3D? _swordRimMat;
    private MeshInstance3D? _cleaveSlashArc;
    private MeshInstance3D? _centralFirestorm;
    private MeshInstance3D? _shockRingPrimary;
    private MeshInstance3D? _shockRingSecondary;

    private CpuParticles3D? _cinderWaves;
    private CpuParticles3D? _firestormParticles;
    private CpuParticles3D? _whiteAshEmbers;
    private OmniLight3D? _solarLight;
    private OmniLight3D? _fortressLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.7f;
        ImpactTime = 1.05f;
        _collapseAshSpawned = false;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        Vector3 attackDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _attackYaw = Mathf.Atan2(attackDir.X, -attackDir.Z);

        SetupSealAndFortress();
        SetupSolarSwordAndFirestorm();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Solar core sword cleave detonation
        CpuParticles3D coreSparks = VfxPrimitives.CreateParticleBurst(
            count: 84,
            lifetime: 0.90f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: Colors.White,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        coreSparks.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(coreSparks);

        // Secondary firestorm bursts across affected tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileFlame = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.65f,
                speedMin: 1.6f * _scale,
                speedMax: 4.5f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.24f * _scale,
                startColor: WhiteGoldCorePalette.Primary,
                endColor: BlazingFlamePalette.Primary,
                gravity: new Vector3(0.0f, 2.2f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileFlame.Position = points[i] + Vector3.Up * (0.25f * _scale);
            AddChild(tileFlame);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= CollapseStart && !_collapseAshSpawned)
        {
            _collapseAshSpawned = true;
            SpawnCollapseAshBurst();
        }
        else if (t < CollapseStart)
        {
            _collapseAshSpawned = false;
        }

        UpdateSealAndGround(t);
        UpdateFlameFortress(t);
        UpdateSolarSwordAndFirestorm(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupSealAndFortress()
    {
        // Phase 1: Blazing solar-gold 8-point flame seal beneath TargetPos
        _solarSeal = VfxPrimitives.CreateRuneSeal(2.75f * _scale, SolarGoldPalette, starPoints: 8, spinSpeed: 1.05f, emission: 3.3f);
        _solarSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_solarSeal, "progress", 0.0f);
        AddChild(_solarSeal);

        // Glowing magma cracks (patternType = 2, radius = 3.2f)
        _magmaCracks = VfxPrimitives.CreateGroundMark(3.2f * _scale, BlazingFlamePalette, patternType: 2, emission: 2.9f);
        _magmaCracks.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        _magmaCracks.Visible = false;
        AddChild(_magmaCracks);

        // Phase 2: 8 tapered solar flame spires in a circular fortress wall (radius = 2.4f)
        _pillars.Clear();
        for (int i = 0; i < PillarCount; i++)
        {
            float angle = (i / (float)PillarCount) * Mathf.Tau;
            VfxPalette pillarPal = i % 2 == 0 ? BlazingFlamePalette : SolarGoldPalette;
            float baseH = 4.6f * _scale;
            MeshInstance3D cyl = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.10f * _scale,
                bottomRadius: 0.46f * _scale,
                height: baseH,
                palette: pillarPal,
                emission: 1.85f,
                scroll: new Vector2(i % 2 == 0 ? 0.9f : -0.9f, -4.2f));
            cyl.Visible = false;
            VfxPrimitives.SetShaderParam(cyl, "fresnel_power", 1.7f);
            AddChild(cyl);

            MeshInstance3D bridge = VfxPrimitives.CreateDynamicRibbon(SolarGoldPalette, emission: 1.9f, jitterAmp: 0.14f);
            VfxPrimitives.SetShaderParam(bridge, "scroll_speed", 6.0f);
            VfxPrimitives.SetShaderParam(bridge, "core_width", 0.32f);
            bridge.Visible = false;
            AddChild(bridge);

            _pillars.Add(new FortressPillar
            {
                Cylinder = cyl,
                BridgeRibbon = bridge,
                Angle = angle,
                HeightScale = 0.92f + 0.22f * VfxKit.Hash(i, 19, 31),
                Phase = VfxKit.Hash(i, 41, 59) * Mathf.Tau
            });
        }
    }

    private void SetupSolarSwordAndFirestorm()
    {
        // Charred obsidian core greatsword wrapped in a vivid crimson-gold rim sheath
        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(3.2f, 0.42f);
        Color swordObsidian = new(0.03f, 0.01f, 0.015f, 1.0f);
        Color swordCrimsonGold = new(1.00f, 0.30f, 0.06f, 1.0f);

        _swordMat = VfxPrimitives.CreateDarkCoreMaterial(swordObsidian, swordCrimsonGold, alpha: 0.98f);
        _swordMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _solarSword = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = _swordMat,
            Scale = Vector3.One * _scale,
            Rotation = new Vector3(Mathf.Pi, _attackYaw, 0.0f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_solarSword);

        _swordRimMat = VfxPrimitives.CreateEmissiveMaterial(swordCrimsonGold, emissionEnergy: 3.4f, additive: true, unshaded: true);
        _swordRimMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _solarSwordRim = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = _swordRimMat,
            Scale = new Vector3(1.20f, 1.02f, 1.28f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _solarSword.AddChild(_solarSwordRim);

        _cleaveSlashArc = VfxPrimitives.CreateSlashArc(
            radius: 2.0f * _scale,
            arcAngleDeg: 210.0f,
            thickness: 0.56f * _scale,
            palette: WhiteGoldCorePalette,
            emission: 3.4f);
        _cleaveSlashArc.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
        _cleaveSlashArc.Rotation = new Vector3(Mathf.DegToRad(84.0f), _attackYaw, Mathf.DegToRad(14.0f));
        _cleaveSlashArc.Visible = false;
        AddChild(_cleaveSlashArc);

        // Central rising firestorm inferno pillar
        _centralFirestorm = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.65f * _scale,
            bottomRadius: 0.85f * _scale,
            height: 6.2f * _scale,
            palette: SolarGoldPalette,
            emission: 1.85f,
            scroll: new Vector2(1.1f, -5.2f));
        _centralFirestorm.Position = Context.TargetPos + Vector3.Up * (3.1f * _scale);
        _centralFirestorm.Visible = false;
        AddChild(_centralFirestorm);

        _shockRingPrimary = VfxPrimitives.CreateShockRing(0.55f, 1.0f, WhiteGoldCorePalette, emission: 4.8f);
        _shockRingPrimary.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _shockRingPrimary.Visible = false;
        AddChild(_shockRingPrimary);

        _shockRingSecondary = VfxPrimitives.CreateShockRing(0.48f, 1.0f, BlazingFlamePalette, emission: 3.8f);
        _shockRingSecondary.Position = Context.TargetPos + new Vector3(0.0f, 0.16f, 0.0f);
        _shockRingSecondary.Visible = false;
        AddChild(_shockRingSecondary);
    }

    private void SetupParticlesAndLights()
    {
        // Phase 1 superheated ember cinders lifting skyward
        _cinderWaves = VfxPrimitives.CreateContinuousParticles(
            count: 44,
            lifetime: 0.85f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: WhiteGoldCorePalette.Primary,
            endColor: BlazingFlamePalette.Primary,
            gravity: new Vector3(0.0f, 2.8f, 0.0f),
            direction: Vector3.Up,
            spread: 48.0f,
            starSprite: true,
            additive: true);
        _cinderWaves.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _cinderWaves.EmissionRingRadius = 2.6f * _scale;
        _cinderWaves.EmissionRingInnerRadius = 0.6f * _scale;
        _cinderWaves.Position = Context.TargetPos + Vector3.Up * (0.18f * _scale);
        _cinderWaves.Emitting = false;
        AddChild(_cinderWaves);

        // Phase 2 massive rising firestorm
        _firestormParticles = VfxPrimitives.CreateContinuousParticles(
            count: 68,
            lifetime: 0.92f,
            speedMin: 2.8f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: Colors.White,
            endColor: BlazingFlamePalette.Secondary,
            gravity: new Vector3(0.0f, 4.2f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _firestormParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _firestormParticles.EmissionRingRadius = 2.4f * _scale;
        _firestormParticles.EmissionRingInnerRadius = 0.3f * _scale;
        _firestormParticles.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _firestormParticles.Emitting = false;
        AddChild(_firestormParticles);

        // Phase 3 incandescent white ash & golden embers
        _whiteAshEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 58,
            lifetime: 1.05f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: Colors.White,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _whiteAshEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _whiteAshEmbers.EmissionRingRadius = 2.2f * _scale;
        _whiteAshEmbers.EmissionRingInnerRadius = 0.1f * _scale;
        _whiteAshEmbers.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        _whiteAshEmbers.Emitting = false;
        AddChild(_whiteAshEmbers);

        _solarLight = VfxPrimitives.CreateDynamicLight(WhiteGoldCorePalette.LightColor, energy: 0.0f, range: 15.0f * _scale);
        _solarLight.Position = Context.TargetPos + Vector3.Up * (2.2f * _scale);
        AddChild(_solarLight);

        _fortressLight = VfxPrimitives.CreateDynamicLight(BlazingFlamePalette.LightColor, energy: 0.0f, range: 13.0f * _scale);
        _fortressLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_fortressLight);
    }

    private void SpawnCollapseAshBurst()
    {
        CpuParticles3D ashBurst = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.78f,
            speedMin: 1.5f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: Colors.White,
            endColor: SolarGoldPalette.Primary,
            gravity: new Vector3(0.0f, 2.0f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        ashBurst.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
        AddChild(ashBurst);
    }

    private void UpdateSealAndGround(float t)
    {
        if (_solarSeal is not null)
        {
            float sealIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
            float sealOut = 1.0f - VfxKit.SmoothStep(CollapseStart, Duration, t);
            _solarSeal.Visible = sealOut > 0.01f;
            _solarSeal.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.0f, sealIn);
            _solarSeal.Rotation = new Vector3(0.0f, t * 0.95f, 0.0f);
            VfxPrimitives.SetShaderParam(_solarSeal, "progress", sealIn);
            VfxPrimitives.SetShaderParam(_solarSeal, "emission_strength", 3.3f * sealOut);
        }

        if (_magmaCracks is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.25f));
            float fade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);
            _magmaCracks.Visible = t >= ImpactTime && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_magmaCracks, "progress", prog);
            VfxPrimitives.SetShaderParam(_magmaCracks, "fade", fade);
        }
    }

    private void UpdateFlameFortress(float t)
    {
        if (t < FortressStart || t >= Duration)
        {
            for (int i = 0; i < _pillars.Count; i++)
            {
                _pillars[i].Cylinder.Visible = false;
                _pillars[i].BridgeRibbon.Visible = false;
            }
            return;
        }

        float eruptU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - FortressStart) / 0.28f));
        float collapseU = VfxKit.SmoothStep(CollapseStart, Duration, t);
        float dissolve = VfxKit.SmoothStep(CollapseStart + 0.08f, Duration - 0.02f, t);

        float fortressRadius = 2.4f * _scale * Mathf.Lerp(1.0f, 0.14f, VfxKit.EaseInCubic(collapseU));
        float spinAngle = t * 0.22f + collapseU * 1.4f;
        float baseHeight = 4.6f * _scale;
        float impactBoost = VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f);
        float alpha = (1.0f - collapseU) * 0.92f;

        Vector3[] pillarTops = new Vector3[_pillars.Count];
        Vector3[] pillarMids = new Vector3[_pillars.Count];

        for (int i = 0; i < _pillars.Count; i++)
        {
            FortressPillar p = _pillars[i];
            float a = p.Angle + spinAngle;
            Vector3 radial = new(Mathf.Cos(a), 0.0f, Mathf.Sin(a));
            Vector3 basePos = Context.TargetPos + radial * fortressRadius;

            float flicker = 1.0f + 0.10f * Mathf.Sin(t * 14.0f + p.Phase);
            float hMul = eruptU * p.HeightScale * flicker * Mathf.Lerp(1.0f, 0.45f, collapseU) * (1.0f + 0.22f * impactBoost);
            float wMul = Mathf.Lerp(0.45f, 1.0f, eruptU) * Mathf.Lerp(1.0f, 0.15f, collapseU);
            float curH = baseHeight * hMul;

            p.Cylinder.Visible = alpha > 0.02f;
            p.Cylinder.Position = basePos + Vector3.Up * (curH * 0.5f);
            p.Cylinder.Scale = new Vector3(wMul, hMul, wMul);
            p.Cylinder.Rotation = new Vector3(0.0f, -a + t * 1.8f, 0.0f);
            VfxPrimitives.SetShaderParam(p.Cylinder, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(p.Cylinder, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(p.Cylinder, "emission_strength", 1.75f + 0.25f * impactBoost);

            pillarTops[i] = basePos + Vector3.Up * (curH * 0.85f);
            pillarMids[i] = basePos + Vector3.Up * (curH * 0.48f);
        }

        // Interconnecting solar flame wall ribbons linking adjacent fortress pillars
        for (int i = 0; i < _pillars.Count; i++)
        {
            FortressPillar p = _pillars[i];
            if (alpha <= 0.02f || eruptU < 0.2f)
            {
                p.BridgeRibbon.Visible = false;
                continue;
            }

            int next = (i + 1) % _pillars.Count;
            Vector3 pA = pillarMids[i];
            Vector3 pB = pillarMids[next];
            Vector3 midArch = (pillarTops[i] + pillarTops[next]) * 0.5f;

            for (int s = 0; s < BridgeSamples; s++)
            {
                float u = s / (float)(BridgeSamples - 1);
                _bridgeBuffer[s] = VfxKit.BezierQuad(pA, midArch, pB, u);
            }

            p.BridgeRibbon.Visible = true;
            float ribW = 0.72f * _scale * eruptU * (1.0f - collapseU);
            VfxPrimitives.UpdateRibbon(p.BridgeRibbon, _bridgeBuffer, ribW, ribW);
            VfxPrimitives.SetShaderParam(p.BridgeRibbon, "alpha_scale", alpha * 0.85f);
        }
    }

    private void UpdateSolarSwordAndFirestorm(float t)
    {
        if (_solarSword is not null && _swordMat is not null && _swordRimMat is not null)
        {
            if (t < SwordDropStart || t >= 1.95f)
            {
                _solarSword.Visible = false;
            }
            else
            {
                // Manifests high overhead and cleaves straight down so tip slams TargetPos at ImpactTime (1.05s)
                float dropU = VfxKit.Clamp01((t - SwordDropStart) / (ImpactTime - SwordDropStart));
                float fadeOut = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.25f, 1.92f, t);
                float swordScale = _scale * Mathf.Lerp(0.75f, 1.08f, dropU);
                float swordLen = 3.2f * swordScale;
                float tipY = Mathf.Lerp(7.2f * _scale, 0.05f * _scale, VfxKit.EaseInExpo(dropU));
                // Tip is at local +Y = swordLen, rotated by Pi around X so tip is at hiltY - swordLen
                float hiltY = Context.TargetPos.Y + tipY + swordLen;

                _solarSword.Visible = fadeOut > 0.01f;
                _solarSword.Position = new Vector3(Context.TargetPos.X, hiltY, Context.TargetPos.Z);
                _solarSword.Scale = Vector3.One * swordScale;
                float impactGlow = 1.0f + 0.8f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.20f);
                _swordMat.AlbedoColor = new Color(0.03f, 0.01f, 0.015f, 0.98f * fadeOut);
                _swordMat.EmissionEnergyMultiplier = 0.4f * impactGlow * fadeOut;
                _swordRimMat.AlbedoColor = new Color(1.00f, 0.34f, 0.06f, 0.92f * fadeOut);
                _swordRimMat.Emission = new Color(1.00f, 0.46f, 0.08f, 1.0f);
                _swordRimMat.EmissionEnergyMultiplier = 3.2f * impactGlow * fadeOut;
            }
        }

        if (_cleaveSlashArc is not null)
        {
            float age = t - (ImpactTime - 0.08f);
            float dur = 0.42f;
            if (age < 0.0f || age >= dur)
            {
                _cleaveSlashArc.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / dur);
                _cleaveSlashArc.Visible = true;
                _cleaveSlashArc.Scale = Vector3.One * Mathf.Lerp(0.8f, 1.35f, u);
                VfxPrimitives.SetShaderParam(_cleaveSlashArc, "progress", u);
                VfxPrimitives.SetShaderParam(_cleaveSlashArc, "alpha_scale", 1.0f - VfxKit.SmoothStep(0.5f, 1.0f, u));
            }
        }

        if (_centralFirestorm is not null)
        {
            float age = t - ImpactTime;
            if (age < 0.0f || t >= Duration)
            {
                _centralFirestorm.Visible = false;
            }
            else
            {
                float eruptU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
                float collapseU = VfxKit.SmoothStep(CollapseStart, Duration, t);
                float hMul = eruptU * Mathf.Lerp(1.0f, 0.35f, collapseU);
                float wMul = Mathf.Lerp(0.4f, 1.25f, eruptU) * Mathf.Lerp(1.0f, 0.08f, collapseU);
                float centerY = Context.TargetPos.Y + 6.2f * _scale * hMul * 0.5f;

                _centralFirestorm.Visible = (1.0f - collapseU) > 0.02f;
                _centralFirestorm.Position = new Vector3(Context.TargetPos.X, centerY, Context.TargetPos.Z);
                _centralFirestorm.Scale = new Vector3(wMul, hMul, wMul);
                _centralFirestorm.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
                VfxPrimitives.SetShaderParam(_centralFirestorm, "alpha_scale", 0.92f * (1.0f - collapseU));
                VfxPrimitives.SetShaderParam(_centralFirestorm, "dissolve", collapseU);
                VfxPrimitives.SetShaderParam(_centralFirestorm, "emission_strength", 1.85f * (1.0f - 0.25f * collapseU));
            }
        }

        UpdateShockRing(_shockRingPrimary, t - ImpactTime, 0.78f, 4.6f * _scale, Colors.White, 4.8f);
        UpdateShockRing(_shockRingSecondary, t - (ImpactTime + 0.12f), 0.88f, 5.2f * _scale, BlazingFlamePalette.Primary, 3.8f);
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_cinderWaves is not null)
        {
            _cinderWaves.Emitting = t >= 0.04f && t < ImpactTime;
        }

        if (_firestormParticles is not null)
        {
            _firestormParticles.Emitting = t >= ImpactTime && t < CollapseStart + 0.15f;
        }

        if (_whiteAshEmbers is not null)
        {
            _whiteAshEmbers.Emitting = t >= CollapseStart - 0.10f && t < Duration - 0.18f;
        }

        if (_solarLight is not null)
        {
            float charge = VfxKit.Span(t, 0.05f, ImpactTime, 0.2f) * 2.2f;
            float cleave = VfxKit.Bell(t - ImpactTime, 0.04f, 0.55f) * 4.8f;
            float tail = 1.0f - VfxKit.SmoothStep(CollapseStart, Duration, t);
            _solarLight.LightEnergy = Mathf.Min(5.0f, (charge + cleave) * tail);
        }

        if (_fortressLight is not null)
        {
            float wallGlow = VfxKit.Span(t, FortressStart, CollapseStart + 0.35f, 0.22f) * 3.8f;
            float tail = 1.0f - VfxKit.SmoothStep(CollapseStart, Duration, t);
            _fortressLight.LightEnergy = Mathf.Min(5.0f, wallGlow * tail);
        }
    }

    private static void UpdateShockRing(MeshInstance3D? ring, float age, float dur, float maxRadius, Color tint, float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        if (age < 0.0f || age >= dur)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / dur);
        float radius = Mathf.Lerp(0.45f, maxRadius, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Scale = new Vector3(radius, 1.0f, radius);
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }
}
