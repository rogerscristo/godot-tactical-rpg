using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Bankai VFX — Tensa Zangetsu Burst (Final Getsuga Reiatsu Burst):
/// Phase 1 (0.0-0.65s): crushing pitch-black spiritual pressure cylinder (mix-blended obsidian core)
/// wrapped in a blazing crimson-white outer pressure vortex condenses around CasterPos while
/// 6 jagged crimson-black reiatsu lightning ribbons whip downward into magma floor cracks.
/// Phase 2 (0.65-1.75s): Bankai explosion at 0.92s blasts a towering 7.5m black-crimson reiatsu
/// pillar skyward while 3 massive obsidian-rimmed crimson shockwave rings sweep across the AoE,
/// flinging crimson-black slash arcs and sparks while lighting the sky crimson.
/// Phase 3 (1.75-2.4s): pillar compresses and dissolves into floating scarlet embers.
/// </summary>
[VfxSpell("tensa_zangetsu_burst")]
public partial class TensaZangetsuBurstVfx : VfxBaseEffect
{
    private const int LightningCount = 6;
    private const int LightningSamples = 14;
    private const int ShockwaveCount = 3;
    private const int SlashBurstCount = 5;

    private const float Phase2Start = 0.65f;
    private const float Phase3Start = 1.75f;

    private static readonly Color ObsidianColor = new(0.03f, 0.01f, 0.02f, 1.0f);

    private static readonly VfxPalette BankaiCrimsonPalette = new(
        Core: new Color(1.00f, 0.94f, 0.95f, 1.0f),
        Primary: new Color(0.96f, 0.08f, 0.16f, 1.0f),
        Secondary: new Color(0.46f, 0.02f, 0.08f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.16f, 0.24f, 1.0f));

    private static readonly VfxPalette CrimsonBlackLightningPalette = new(
        Core: new Color(1.00f, 0.72f, 0.76f, 1.0f),
        Primary: new Color(0.92f, 0.06f, 0.14f, 1.0f),
        Secondary: new Color(0.14f, 0.01f, 0.03f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(0.98f, 0.14f, 0.20f, 1.0f));

    private static readonly VfxPalette ObsidianRimPalette = new(
        Core: new Color(0.03f, 0.01f, 0.02f, 0.96f),
        Primary: new Color(0.06f, 0.01f, 0.03f, 0.92f),
        Secondary: new Color(0.02f, 0.01f, 0.01f, 0.85f),
        DarkAccent: new Color(0.02f, 0.01f, 0.01f, 1.0f),
        LightColor: new Color(0.88f, 0.10f, 0.16f, 1.0f));

    private sealed class LightningSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required float BaseAngle { get; init; }
        public required float GroundRadius { get; init; }
        public required float SeedOffset { get; init; }
    }

    private sealed class ObsidianShockwave
    {
        public required MeshInstance3D ObsidianRim { get; init; }
        public required StandardMaterial3D ObsidianMat { get; init; }
        public required MeshInstance3D CrimsonInner { get; init; }
        public required float TriggerTime { get; init; }
        public required float MaxScale { get; init; }
    }

    private sealed class SlashSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 OutDir { get; init; }
        public required float BaseYaw { get; init; }
        public required float TiltX { get; init; }
        public required float TiltZ { get; init; }
        public required float Delay { get; init; }
    }

    private readonly List<LightningSpec> _ribbons = new();
    private readonly List<ObsidianShockwave> _shockwaves = new();
    private readonly List<SlashSpec> _slashBursts = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[LightningSamples];

    private float _scale;
    private float _aoeMaxRadius;
    private Vector3 _epicenter;

    private MeshInstance3D? _condenseDarkCore;
    private StandardMaterial3D? _condenseDarkMat;
    private MeshInstance3D? _condenseOuterVortex;
    private MeshInstance3D? _casterFloorCracks;
    private MeshInstance3D? _aoeFloorCracks;

    private MeshInstance3D? _pillarDarkCore;
    private StandardMaterial3D? _pillarDarkMat;
    private MeshInstance3D? _pillarCrimsonOuter;

    private CpuParticles3D? _pressureSparks;
    private CpuParticles3D? _scarletEmbers;
    private OmniLight3D? _crimsonLight;
    private OmniLight3D? _skyLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.4f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _epicenter = Context.CasterPos;
        _aoeMaxRadius = ComputeAoeRadius();

        SetupPhase1Condensation();
        SetupPhase2BankaiPillar();
        SetupShockwavesAndSlashes();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.52f, 0.38f, -3.0f);

        // Blazing crimson-black reiatsu detonation sparks from epicenter
        CpuParticles3D crimsonBurst = VfxPrimitives.CreateParticleBurst(
            count: 76,
            lifetime: 0.85f,
            speedMin: 3.6f * _scale,
            speedMax: 9.8f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: BankaiCrimsonPalette.Core,
            endColor: BankaiCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        crimsonBurst.Position = _epicenter + Vector3.Up * (0.65f * _scale);
        AddChild(crimsonBurst);

        // Pitch-black spiritual pressure smoke / ink shards (additive: false)
        CpuParticles3D darkBurst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.92f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(0.05f, 0.01f, 0.02f, 0.92f),
            endColor: new Color(0.32f, 0.02f, 0.05f, 0.0f),
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        darkBurst.Position = _epicenter + Vector3.Up * (0.45f * _scale);
        AddChild(darkBurst);

        // Fling crimson-black slash sparks across all affected AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.62f,
                speedMin: 1.8f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: BankaiCrimsonPalette.Primary,
                endColor: BankaiCrimsonPalette.Secondary,
                gravity: new Vector3(0.0f, -1.8f, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1Condense(t);
        UpdateReiatsuLightning(t);
        UpdateBankaiPillar(t);
        UpdateShockwavesAndSlashes(t);
        UpdateParticlesAndLights(t);
    }

    private float ComputeAoeRadius()
    {
        float maxDist = 4.2f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = _epicenter.DistanceTo(points[i]);
            if (d + 1.2f * _scale > maxDist)
            {
                maxDist = d + 1.2f * _scale;
            }
        }

        return maxDist;
    }

    private void SetupPhase1Condensation()
    {
        // Crushing pitch-black spiritual pressure cylinder (additive: false, obsidian core!)
        float condenseHeight = 3.8f * _scale;
        _condenseDarkMat = VfxPrimitives.CreateEmissiveMaterial(ObsidianColor, 0.22f, additive: false, unshaded: true);
        _condenseDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _condenseDarkCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.72f * _scale,
            bottomRadius: 0.92f * _scale,
            height: condenseHeight,
            palette: ObsidianRimPalette,
            emission: 0.2f);
        _condenseDarkCore.MaterialOverride = _condenseDarkMat;
        _condenseDarkCore.Position = _epicenter + Vector3.Up * (condenseHeight * 0.5f);
        _condenseDarkCore.Visible = false;
        AddChild(_condenseDarkCore);

        // Blazing crimson-white outer pressure vortex wrapping the obsidian core
        _condenseOuterVortex = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.45f * _scale,
            bottomRadius: 1.05f * _scale,
            height: condenseHeight * 1.08f,
            palette: BankaiCrimsonPalette,
            emission: 3.4f,
            scroll: new Vector2(1.8f, -3.6f));
        _condenseOuterVortex.Position = _epicenter + Vector3.Up * (condenseHeight * 0.54f);
        _condenseOuterVortex.Visible = false;
        VfxPrimitives.SetShaderParam(_condenseOuterVortex, "fresnel_power", 1.6f);
        AddChild(_condenseOuterVortex);

        // Magma floor cracks beneath CasterPos (patternType = 2)
        _casterFloorCracks = VfxPrimitives.CreateGroundMark(2.6f * _scale, BankaiCrimsonPalette, patternType: 2, emission: 2.7f);
        _casterFloorCracks.Position = _epicenter + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterFloorCracks, "progress", 0.0f);
        AddChild(_casterFloorCracks);

        // Optional secondary floor crack mark at TargetPos when TargetPos is separated from CasterPos
        if (_epicenter.DistanceSquaredTo(Context.TargetPos) > 0.25f)
        {
            _aoeFloorCracks = VfxPrimitives.CreateGroundMark(2.8f * _scale, BankaiCrimsonPalette, patternType: 2, emission: 2.6f);
            _aoeFloorCracks.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
            _aoeFloorCracks.Visible = false;
            AddChild(_aoeFloorCracks);
        }

        // 6 jagged crimson-black reiatsu lightning ribbons whipping downward into the floor cracks
        _ribbons.Clear();
        for (int i = 0; i < LightningCount; i++)
        {
            float angle = (i / (float)LightningCount) * Mathf.Tau;
            VfxPalette ribPal = i % 2 == 0 ? BankaiCrimsonPalette : CrimsonBlackLightningPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(ribPal, emission: 3.8f, jitterAmp: 0.26f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 8.5f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.22f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _ribbons.Add(new LightningSpec
            {
                Node = ribbon,
                BaseAngle = angle,
                GroundRadius = Mathf.Lerp(1.35f, 2.25f, VfxKit.Hash(i, 11, 29)) * _scale,
                SeedOffset = VfxKit.Hash(i, 37, 53) * Mathf.Tau
            });
        }
    }

    private void SetupPhase2BankaiPillar()
    {
        float pillarHeight = 7.5f * _scale;

        // Inner pitch-black obsidian Bankai core pillar (mix-blended with render priority)
        _pillarDarkMat = VfxPrimitives.CreateDarkCoreMaterial(ObsidianColor, BankaiCrimsonPalette.Primary, alpha: 0.96f);
        _pillarDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _pillarDarkCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.68f * _scale,
            bottomRadius: 0.86f * _scale,
            height: pillarHeight,
            palette: ObsidianRimPalette,
            emission: 0.2f);
        _pillarDarkCore.MaterialOverride = _pillarDarkMat;
        _pillarDarkCore.Position = _epicenter + Vector3.Up * (pillarHeight * 0.5f);
        _pillarDarkCore.Visible = false;
        AddChild(_pillarDarkCore);

        // Outer hollow-center crimson rim sheath wrapping the pitch-black Bankai core
        _pillarCrimsonOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.48f * _scale,
            bottomRadius: 1.25f * _scale,
            height: pillarHeight,
            palette: BankaiCrimsonPalette,
            emission: 2.6f,
            scroll: new Vector2(0.85f, -5.2f));
        _pillarCrimsonOuter.Position = _epicenter + Vector3.Up * (pillarHeight * 0.5f);
        _pillarCrimsonOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_pillarCrimsonOuter, "fresnel_power", 2.6f);
        VfxPrimitives.SetShaderParam(_pillarCrimsonOuter, "hollow_center", 0.92f);
        AddChild(_pillarCrimsonOuter);
    }

    private void SetupShockwavesAndSlashes()
    {
        // 3 massive obsidian-rimmed crimson shockwave rings blasting across the entire AoE
        _shockwaves.Clear();
        for (int i = 0; i < ShockwaveCount; i++)
        {
            MeshInstance3D obsidianRim = VfxPrimitives.CreateShockRing(0.64f, 1.04f, ObsidianRimPalette, emission: 0.25f);
            StandardMaterial3D obsMat = VfxPrimitives.CreateEmissiveMaterial(ObsidianColor, 0.22f, additive: false, unshaded: true);
            obsMat.VertexColorUseAsAlbedo = false;
            obsMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            obsidianRim.MaterialOverride = obsMat;
            obsidianRim.Position = _epicenter + new Vector3(0.0f, (0.09f + i * 0.16f) * _scale, 0.0f);
            obsidianRim.Visible = false;
            AddChild(obsidianRim);

            MeshInstance3D crimsonInner = VfxPrimitives.CreateShockRing(0.42f, 0.92f, BankaiCrimsonPalette, emission: 4.4f);
            crimsonInner.Position = _epicenter + new Vector3(0.0f, (0.11f + i * 0.16f) * _scale, 0.0f);
            crimsonInner.Visible = false;
            AddChild(crimsonInner);

            _shockwaves.Add(new ObsidianShockwave
            {
                ObsidianRim = obsidianRim,
                ObsidianMat = obsMat,
                CrimsonInner = crimsonInner,
                TriggerTime = Phase2Start + 0.16f + i * 0.13f,
                MaxScale = _aoeMaxRadius * (1.06f - i * 0.08f)
            });
        }

        // Flinging crimson-black slash sparks (crescent Getsuga slash arcs)
        _slashBursts.Clear();
        for (int i = 0; i < SlashBurstCount; i++)
        {
            float angle = (i / (float)SlashBurstCount) * Mathf.Tau + 0.35f;
            Vector3 outDir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            MeshInstance3D slash = VfxPrimitives.CreateSlashArc(
                radius: 1.55f * _scale,
                arcAngleDeg: 175.0f,
                thickness: 0.44f * _scale,
                palette: BankaiCrimsonPalette,
                emission: 4.0f);
            slash.Visible = false;
            AddChild(slash);

            _slashBursts.Add(new SlashSpec
            {
                Node = slash,
                OutDir = outDir,
                BaseYaw = -angle + Mathf.Pi * 0.5f,
                TiltX = Mathf.DegToRad(-28.0f + 56.0f * VfxKit.Hash(i, 7, 13)),
                TiltZ = Mathf.DegToRad(-32.0f + 64.0f * VfxKit.Hash(i, 19, 23)),
                Delay = ImpactTime + i * 0.055f
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _pressureSparks = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.46f,
            speedMin: 1.8f * _scale,
            speedMax: 4.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: BankaiCrimsonPalette.Core,
            endColor: BankaiCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 3.2f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _pressureSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _pressureSparks.EmissionRingRadius = 1.6f * _scale;
        _pressureSparks.EmissionRingInnerRadius = 0.5f * _scale;
        _pressureSparks.Position = _epicenter + Vector3.Up * (0.25f * _scale);
        _pressureSparks.Emitting = false;
        AddChild(_pressureSparks);

        _scarletEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 52,
            lifetime: 1.05f,
            speedMin: 0.7f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: BankaiCrimsonPalette.Core,
            endColor: BankaiCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 130.0f,
            starSprite: true,
            additive: true);
        _scarletEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _scarletEmbers.EmissionRingRadius = 2.0f * _scale;
        _scarletEmbers.EmissionRingInnerRadius = 0.15f * _scale;
        _scarletEmbers.Position = _epicenter + Vector3.Up * (1.2f * _scale);
        _scarletEmbers.Emitting = false;
        AddChild(_scarletEmbers);

        _crimsonLight = VfxPrimitives.CreateDynamicLight(BankaiCrimsonPalette.LightColor, energy: 0.0f, range: 13.0f * _scale);
        _crimsonLight.Position = _epicenter + Vector3.Up * (1.6f * _scale);
        AddChild(_crimsonLight);

        _skyLight = VfxPrimitives.CreateDynamicLight(BankaiCrimsonPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _skyLight.Position = _epicenter + Vector3.Up * (5.5f * _scale);
        AddChild(_skyLight);
    }

    private void UpdatePhase1Condense(float t)
    {
        float condenseU = VfxKit.Clamp01(t / Phase2Start);
        float condenseOut = 1.0f - VfxKit.SmoothStep(Phase2Start - 0.06f, Phase2Start + 0.10f, t);

        if (_condenseDarkCore is not null && _condenseDarkMat is not null)
        {
            bool active = t < Phase2Start + 0.10f && condenseOut > 0.01f;
            _condenseDarkCore.Visible = active;
            if (active)
            {
                float radiusScale = Mathf.Lerp(1.55f, 0.52f, VfxKit.EaseInCubic(condenseU));
                float pulse = 1.0f + 0.08f * Mathf.Sin(t * 34.0f);
                _condenseDarkCore.Scale = new Vector3(radiusScale * pulse, Mathf.Lerp(0.45f, 1.05f, condenseU), radiusScale * pulse);
                _condenseDarkMat.AlbedoColor = new Color(ObsidianColor.R, ObsidianColor.G, ObsidianColor.B, 0.94f * condenseOut);
            }
        }

        if (_condenseOuterVortex is not null)
        {
            bool active = t < Phase2Start + 0.10f && condenseOut > 0.01f;
            _condenseOuterVortex.Visible = active;
            if (active)
            {
                float radiusScale = Mathf.Lerp(1.70f, 0.58f, VfxKit.EaseInCubic(condenseU));
                float heightScale = Mathf.Lerp(0.40f, 1.10f, VfxKit.EaseOutCubic(condenseU));
                _condenseOuterVortex.Scale = new Vector3(radiusScale, heightScale, radiusScale);
                _condenseOuterVortex.Rotation = new Vector3(0.0f, t * 5.2f, 0.0f);
                VfxPrimitives.SetShaderParam(_condenseOuterVortex, "alpha_scale", 0.92f * condenseOut);
                VfxPrimitives.SetShaderParam(_condenseOuterVortex, "emission_strength", Mathf.Lerp(2.8f, 5.2f, condenseU) * condenseOut);
            }
        }

        float crackProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f) / 0.58f));
        float crackFade = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);
        if (_casterFloorCracks is not null)
        {
            _casterFloorCracks.Visible = t >= 0.12f && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_casterFloorCracks, "progress", crackProg);
            VfxPrimitives.SetShaderParam(_casterFloorCracks, "fade", crackFade);
        }

        if (_aoeFloorCracks is not null)
        {
            float aoeProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.30f));
            _aoeFloorCracks.Visible = t >= ImpactTime && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_aoeFloorCracks, "progress", aoeProg);
            VfxPrimitives.SetShaderParam(_aoeFloorCracks, "fade", crackFade);
        }
    }

    private void UpdateReiatsuLightning(float t)
    {
        float fadeIn = VfxKit.Clamp01((t - 0.06f) / 0.18f);
        float phase2Stretch = VfxKit.SmoothStep(Phase2Start, Phase2Start + 0.35f, t);

        for (int i = 0; i < _ribbons.Count; i++)
        {
            LightningSpec spec = _ribbons[i];
            bool keepThroughPhase2 = i < 4;
            float fadeOut = keepThroughPhase2
                ? 1.0f - VfxKit.SmoothStep(1.42f, 1.65f, t)
                : 1.0f - VfxKit.SmoothStep(Phase2Start + 0.04f, Phase2Start + 0.25f, t);
            float alpha = fadeIn * fadeOut;

            if (t < 0.06f || (keepThroughPhase2 && t >= 1.65f) || alpha <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float whipU = VfxKit.Clamp01((t - 0.06f) / 0.45f);
            float spin = spec.BaseAngle + t * 2.1f;

            float topRadius = Mathf.Lerp(0.78f, 1.38f, phase2Stretch) * _scale;
            float topHeight = Mathf.Lerp(3.4f - 0.8f * whipU, 6.4f, phase2Stretch) * _scale;
            float ctrl1Height = Mathf.Lerp(2.1f, 4.4f, phase2Stretch) * _scale;

            Vector3 topPos = _epicenter + new Vector3(
                Mathf.Cos(spin) * topRadius,
                topHeight,
                Mathf.Sin(spin) * topRadius);
            Vector3 floorPos = _epicenter + new Vector3(
                Mathf.Cos(spec.BaseAngle + 0.4f) * spec.GroundRadius,
                0.08f * _scale,
                Mathf.Sin(spec.BaseAngle + 0.4f) * spec.GroundRadius);
            Vector3 ctrl1 = _epicenter + new Vector3(
                Mathf.Cos(spin + 0.7f) * (1.85f * _scale),
                ctrl1Height,
                Mathf.Sin(spin + 0.7f) * (1.85f * _scale));
            Vector3 ctrl2 = _epicenter + new Vector3(
                Mathf.Cos(spec.BaseAngle - 0.35f) * (spec.GroundRadius * 0.95f),
                0.85f * _scale,
                Mathf.Sin(spec.BaseAngle - 0.35f) * (spec.GroundRadius * 0.95f));

            for (int s = 0; s < LightningSamples; s++)
            {
                float u = s / (float)(LightningSamples - 1);
                Vector3 basePt = VfxKit.BezierCubic(topPos, ctrl1, ctrl2, floorPos, u * whipU);
                float jagged = Mathf.Sin(u * 15.0f + t * 26.0f + spec.SeedOffset) * 0.18f * _scale * Mathf.Sin(u * Mathf.Pi);
                Vector3 radial = new Vector3(Mathf.Cos(spec.BaseAngle), 0.25f, Mathf.Sin(spec.BaseAngle)).Normalized();
                _ribbonBuffer[s] = basePt + radial * jagged;
            }

            VfxPrimitives.UpdateRibbon(spec.Node, _ribbonBuffer, 0.24f * _scale * alpha, 0.08f * _scale * alpha);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", alpha);
        }
    }

    private void UpdateBankaiPillar(float t)
    {
        if (t < Phase2Start || t >= Duration)
        {
            if (_pillarDarkCore is not null) _pillarDarkCore.Visible = false;
            if (_pillarCrimsonOuter is not null) _pillarCrimsonOuter.Visible = false;
            return;
        }

        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - Phase2Start) / 0.18f));
        float burstSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.32f);
        float compressU = VfxKit.SmoothStep(Phase3Start, Duration, t);
        float dissolve = VfxKit.SmoothStep(Phase3Start + 0.06f, Duration - 0.04f, t);

        float pillarHeight = 7.5f * _scale;
        float heightMul = riseU * Mathf.Lerp(1.0f, 1.06f, burstSpike) * Mathf.Lerp(1.0f, 0.72f, compressU);
        float widthMul = Mathf.Lerp(0.45f, 1.15f, riseU) * (1.0f + 0.32f * burstSpike) * Mathf.Lerp(1.0f, 0.05f, compressU);
        float fadeAlpha = 1.0f - compressU;

        float centerY = _epicenter.Y + pillarHeight * heightMul * 0.5f;

        if (_pillarDarkCore is not null && _pillarDarkMat is not null)
        {
            _pillarDarkCore.Visible = fadeAlpha > 0.02f;
            _pillarDarkCore.Position = new Vector3(_epicenter.X, centerY, _epicenter.Z);
            _pillarDarkCore.Scale = new Vector3(widthMul * 0.92f, heightMul, widthMul * 0.92f);
            _pillarDarkMat.AlbedoColor = new Color(ObsidianColor.R, ObsidianColor.G, ObsidianColor.B, 0.96f * fadeAlpha);
        }

        if (_pillarCrimsonOuter is not null)
        {
            _pillarCrimsonOuter.Visible = fadeAlpha > 0.02f;
            _pillarCrimsonOuter.Position = new Vector3(_epicenter.X, centerY, _epicenter.Z);
            _pillarCrimsonOuter.Scale = new Vector3(widthMul, heightMul, widthMul);
            _pillarCrimsonOuter.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_pillarCrimsonOuter, "alpha_scale", 0.94f * fadeAlpha);
            VfxPrimitives.SetShaderParam(_pillarCrimsonOuter, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_pillarCrimsonOuter, "emission_strength", 2.6f);
        }
    }

    private void UpdateShockwavesAndSlashes(float t)
    {
        for (int i = 0; i < _shockwaves.Count; i++)
        {
            ObsidianShockwave sw = _shockwaves[i];
            float age = t - sw.TriggerTime;
            float dur = 0.76f;
            if (age < 0.0f || age >= dur)
            {
                sw.ObsidianRim.Visible = false;
                sw.CrimsonInner.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / dur);
            float scale = Mathf.Lerp(0.45f * _scale, sw.MaxScale, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);

            sw.ObsidianRim.Visible = alpha > 0.01f;
            sw.ObsidianRim.Scale = new Vector3(scale, 1.0f, scale);
            sw.ObsidianMat.AlbedoColor = new Color(ObsidianColor.R, ObsidianColor.G, ObsidianColor.B, 0.94f * alpha);

            sw.CrimsonInner.Visible = alpha > 0.01f;
            sw.CrimsonInner.Scale = new Vector3(scale * 0.96f, 1.0f, scale * 0.96f);
            if (sw.CrimsonInner.MaterialOverride is StandardMaterial3D cMat)
            {
                cMat.AlbedoColor = new Color(BankaiCrimsonPalette.Primary.R, BankaiCrimsonPalette.Primary.G, BankaiCrimsonPalette.Primary.B, alpha);
                cMat.EmissionEnergyMultiplier = 4.6f * alpha;
            }
        }

        for (int i = 0; i < _slashBursts.Count; i++)
        {
            SlashSpec s = _slashBursts[i];
            float age = t - s.Delay;
            float dur = 0.48f;
            if (age < 0.0f || age >= dur)
            {
                s.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / dur);
            float dist = Mathf.Lerp(0.6f, 3.4f, VfxKit.EaseOutCubic(u)) * _scale;
            float alpha = 1.0f - VfxKit.SmoothStep(0.45f, 1.0f, u);

            s.Node.Visible = alpha > 0.01f;
            s.Node.Position = _epicenter + s.OutDir * dist + Vector3.Up * ((0.85f + u * 0.85f) * _scale);
            s.Node.Rotation = new Vector3(s.TiltX, s.BaseYaw + u * 0.65f, s.TiltZ);
            s.Node.Scale = Vector3.One * Mathf.Lerp(0.65f, 1.35f, u);
            VfxPrimitives.SetShaderParam(s.Node, "progress", u);
            VfxPrimitives.SetShaderParam(s.Node, "alpha_scale", alpha);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_pressureSparks is not null)
        {
            _pressureSparks.Emitting = t >= 0.04f && t < Phase3Start;
        }

        if (_scarletEmbers is not null)
        {
            _scarletEmbers.Emitting = t >= Phase3Start - 0.15f && t < Duration - 0.15f;
        }

        if (_crimsonLight is not null)
        {
            float charge = VfxKit.Span(t, 0.04f, Phase2Start + 0.2f, 0.18f) * 3.8f;
            float blast = VfxKit.Bell(t - ImpactTime, 0.05f, 0.58f) * 11.5f;
            float tailFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _crimsonLight.LightEnergy = (charge + blast) * tailFade;
        }

        if (_skyLight is not null)
        {
            float skyGlow = VfxKit.Bell(t - Phase2Start, 0.12f, 0.62f) * 8.5f;
            float tailFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _skyLight.LightEnergy = skyGlow * tailFade;
        }
    }
}
