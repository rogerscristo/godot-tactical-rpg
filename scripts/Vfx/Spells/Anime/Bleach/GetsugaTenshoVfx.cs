using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach — Ichigo's Bankai Getsuga Tensho VFX:
/// Phase 1 flares an obsidian-black and blood-crimson reiatsu vortex around the caster with crackling sparks;
/// Phase 2 launches a towering vertically-pitched crescent moon wave (pitch-black core rimmed by blazing
/// crimson HDR spiritual pressure) straight through the target and beyond, tearing a glowing ground fissure;
/// Phase 3 expands and dissolves the crescent into drifting red-black reiatsu embers.
/// </summary>
[VfxSpell("getsuga_tensho")]
public partial class GetsugaTenshoVfx : VfxBaseEffect
{
    private const int FissureSamples = 20;
    private const int SpiralRibbonCount = 2;
    private const int SpiralSamples = 14;

    private static readonly VfxPalette ObsidianCorePalette = new(
        Core: new Color(0.02f, 0.005f, 0.01f, 1.0f),
        Primary: new Color(0.05f, 0.01f, 0.015f, 1.0f),
        Secondary: new Color(0.14f, 0.01f, 0.03f, 1.0f),
        DarkAccent: new Color(0.01f, 0.004f, 0.008f, 1.0f),
        LightColor: new Color(0.85f, 0.08f, 0.14f, 1.0f));

    private static readonly VfxPalette CrimsonReiatsuPalette = new(
        Core: new Color(1.00f, 0.16f, 0.22f, 1.0f),
        Primary: new Color(1.00f, 0.07f, 0.14f, 1.0f),
        Secondary: new Color(0.62f, 0.02f, 0.07f, 1.0f),
        DarkAccent: new Color(0.04f, 0.005f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.16f, 0.22f, 1.0f));

    private const int TargetFissureSamples = 16;
    private readonly Vector3[] _fissurePoints = new Vector3[FissureSamples];
    private readonly Vector3[] _targetFissurePoints = new Vector3[TargetFissureSamples];
    private readonly Vector3[] _spiralBuffer = new Vector3[SpiralSamples];
    private readonly List<MeshInstance3D> _spiralRibbons = new();
    private readonly List<MeshInstance3D> _aoeSlashRings = new();

    private float _scale;
    private Vector3 _forward;
    private Vector3 _right;
    private float _targetDist;
    private float _totalTravelDist;
    private Vector3 _launchOrigin;
    private bool _launchBurstSpawned;

    private MeshInstance3D? _casterAuraOuter;
    private MeshInstance3D? _casterAuraDarkCore;
    private StandardMaterial3D? _casterDarkMat;
    private MeshInstance3D? _casterDustRing;
    private CpuParticles3D? _chargeSparks;

    private MeshInstance3D? _launchSlashFlash;
    private Node3D? _crescentPivot;
    private MeshInstance3D? _crescentBlackCore;
    private MeshInstance3D? _crescentBlackCoreCross;
    private StandardMaterial3D? _crescentBlackMat;
    private MeshInstance3D? _crescentCrimsonOuter;
    private MeshInstance3D? _crescentCrimsonOuterCross;
    private MeshInstance3D? _crescentCrimsonHalo;
    private MeshInstance3D? _crescentCrimsonHaloCross;
    private CpuParticles3D? _waveSparks;

    private MeshInstance3D? _groundFissureRibbon;
    private MeshInstance3D? _targetSlashFissureGlow;
    private MeshInstance3D? _targetSlashFissureCore;
    private Material? _targetFissureCoreMat;
    private MeshInstance3D? _impactShockRing;
    private CpuParticles3D? _dissolveEmbers;
    private OmniLight3D? _reiatsuLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _launchBurstSpawned = false;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float rawDist = flatDelta.Length();
        _forward = rawDist > 0.05f ? flatDelta / rawDist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);

        _targetDist = Mathf.Max(2.2f * _scale, rawDist);
        _totalTravelDist = _targetDist + 4.4f * _scale;
        _launchOrigin = Context.CasterPos + _forward * (0.25f * _scale) + Vector3.Up * (1.25f * _scale);

        SetupPhase1CasterReiatsu();
        SetupPhase2CrescentWave();
        SetupPhase3FissureAndEmbers();

        _reiatsuLight = VfxPrimitives.CreateDynamicLight(
            CrimsonReiatsuPalette.LightColor,
            energy: 0.0f,
            range: 9.2f * _scale);
        _reiatsuLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_reiatsuLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.34f, -2.5f);

        CpuParticles3D crimsonBurst = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.64f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: CrimsonReiatsuPalette.Core,
            endColor: CrimsonReiatsuPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        crimsonBurst.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        AddChild(crimsonBurst);

        CpuParticles3D blackSmokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.78f,
            speedMin: 1.5f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.58f * _scale,
            startColor: new Color(0.02f, 0.005f, 0.01f, 0.88f),
            endColor: new Color(0.42f, 0.02f, 0.06f, 0.0f),
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            spread: 140.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(blackSmokeBurst);
        blackSmokeBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(blackSmokeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_launchBurstSpawned && t >= 0.42f)
        {
            _launchBurstSpawned = true;
            SpawnLaunchBurst();
        }

        UpdatePhase1CasterReiatsu(t);
        float currentDist = EvaluateWaveTravelDistance(t);
        UpdatePhase2CrescentWave(t, currentDist);
        UpdatePhase3FissureAndEmbers(t, currentDist);
        UpdateLight(t, currentDist);
    }

    private void SetupPhase1CasterReiatsu()
    {
        _casterAuraOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.05f * _scale,
            bottomRadius: 0.58f * _scale,
            height: 2.8f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 3.1f,
            scroll: new Vector2(1.4f, -3.2f));
        _casterAuraOuter.Position = Context.CasterPos + Vector3.Up * (1.4f * _scale);
        VfxPrimitives.SetShaderParam(_casterAuraOuter, "fresnel_power", 1.6f);
        AddChild(_casterAuraOuter);

        _casterDarkMat = VfxPrimitives.CreateEmissiveMaterial(
            ObsidianCorePalette.DarkAccent,
            emissionEnergy: 0.18f,
            additive: false,
            unshaded: true);
        _casterDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _casterAuraDarkCore = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.62f * _scale,
                BottomRadius = 0.34f * _scale,
                Height = 2.55f * _scale,
                RadialSegments = 20,
                Rings = 2,
                CapTop = false,
                CapBottom = false
            },
            MaterialOverride = _casterDarkMat,
            Position = Context.CasterPos + Vector3.Up * (1.28f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_casterAuraDarkCore);

        _spiralRibbons.Clear();
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            MeshInstance3D spiral = VfxPrimitives.CreateDynamicRibbon(
                CrimsonReiatsuPalette,
                emission: 3.6f,
                jitterAmp: 0.09f);
            VfxPrimitives.SetShaderParam(spiral, "scroll_speed", 5.8f);
            AddChild(spiral);
            _spiralRibbons.Add(spiral);
        }

        _casterDustRing = VfxPrimitives.CreateShockRing(
            0.42f * _scale,
            0.86f * _scale,
            CrimsonReiatsuPalette,
            emission: 2.9f);
        _casterDustRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_casterDustRing);

        _chargeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.38f,
            speedMin: 1.8f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: CrimsonReiatsuPalette.Core,
            endColor: CrimsonReiatsuPalette.Primary,
            gravity: new Vector3(0.0f, 2.6f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _chargeSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _chargeSparks.EmissionRingRadius = 0.85f * _scale;
        _chargeSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _chargeSparks.Position = Context.CasterPos + Vector3.Up * (0.35f * _scale);
        _chargeSparks.Emitting = false;
        AddChild(_chargeSparks);
    }

    private void SetupPhase2CrescentWave()
    {
        // Angle crescent ~50° toward the elevated tactical camera so its silhouette & dark core read clearly
        Basis angledSlashBasis = BuildCrescentBasis(_forward, _right, tiltDeg: 50.0f);

        _launchSlashFlash = VfxPrimitives.CreateSlashArc(
            radius: 1.75f * _scale,
            arcAngleDeg: 170.0f,
            thickness: 0.45f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 2.2f);
        _launchSlashFlash.Transform = new Transform3D(angledSlashBasis, _launchOrigin);
        _launchSlashFlash.Visible = false;
        AddChild(_launchSlashFlash);

        _crescentPivot = new Node3D
        {
            Transform = new Transform3D(angledSlashBasis, _launchOrigin),
            Visible = false
        };
        AddChild(_crescentPivot);

        // Outer blazing crimson HDR crescent rim (RenderPriority = 1 underneath opaque black core)
        _crescentCrimsonOuter = VfxPrimitives.CreateSlashArc(
            radius: 2.10f * _scale,
            arcAngleDeg: 162.0f,
            thickness: 1.15f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 2.2f);
        Material outerBeamMat = VfxPrimitives.CreateBeamMaterial(
            CrimsonReiatsuPalette,
            emission: 2.2f,
            scrollSpeed: 6.5f,
            jitterAmp: 0.08f);
        outerBeamMat.RenderPriority = 1;
        if (outerBeamMat is ShaderMaterial outerSm)
        {
            outerSm.SetShaderParameter("core_width", 0.34f);
            outerSm.SetShaderParameter("fade_ends", 0.14f);
        }
        _crescentCrimsonOuter.MaterialOverride = outerBeamMat;
        _crescentPivot.AddChild(_crescentCrimsonOuter);

        _crescentCrimsonOuterCross = VfxPrimitives.CreateSlashArc(
            radius: 2.10f * _scale,
            arcAngleDeg: 158.0f,
            thickness: 0.92f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 2.2f);
        _crescentCrimsonOuterCross.MaterialOverride = outerBeamMat;
        _crescentCrimsonOuterCross.Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f);
        _crescentPivot.AddChild(_crescentCrimsonOuterCross);

        // Secondary fiery crimson rim aura for wide silhouette contrast
        _crescentCrimsonHalo = VfxPrimitives.CreateSlashArc(
            radius: 2.16f * _scale,
            arcAngleDeg: 168.0f,
            thickness: 1.38f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 1.6f);
        Material haloBeamMat = VfxPrimitives.CreateBeamMaterial(
            CrimsonReiatsuPalette with { Core = CrimsonReiatsuPalette.Primary },
            emission: 1.6f,
            scrollSpeed: 5.2f,
            jitterAmp: 0.11f);
        haloBeamMat.RenderPriority = 0;
        if (haloBeamMat is ShaderMaterial haloSm)
        {
            haloSm.SetShaderParameter("core_width", 0.22f);
            haloSm.SetShaderParameter("fade_ends", 0.16f);
        }
        _crescentCrimsonHalo.MaterialOverride = haloBeamMat;
        _crescentCrimsonHalo.Position = new Vector3(0.0f, 0.0f, 0.04f * _scale);
        _crescentPivot.AddChild(_crescentCrimsonHalo);

        _crescentCrimsonHaloCross = VfxPrimitives.CreateSlashArc(
            radius: 2.16f * _scale,
            arcAngleDeg: 162.0f,
            thickness: 1.08f * _scale,
            palette: CrimsonReiatsuPalette,
            emission: 1.6f);
        _crescentCrimsonHaloCross.MaterialOverride = haloBeamMat;
        _crescentCrimsonHaloCross.Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f);
        _crescentPivot.AddChild(_crescentCrimsonHaloCross);

        // Opaque pitch-black crescent core (RenderPriority = 2 OVER additive crimson rim)
        _crescentBlackCore = VfxPrimitives.CreateSlashArc(
            radius: 2.02f * _scale,
            arcAngleDeg: 148.0f,
            thickness: 0.85f * _scale,
            palette: ObsidianCorePalette,
            emission: 0.0f);
        _crescentBlackMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.01f, 0.004f, 0.008f, 1.0f),
            CrimsonReiatsuPalette.Primary,
            alpha: 0.98f);
        _crescentBlackMat.RenderPriority = 2;
        _crescentBlackMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _crescentBlackCore.MaterialOverride = _crescentBlackMat;
        _crescentBlackCore.Position = new Vector3(0.0f, 0.0f, -0.02f * _scale);
        _crescentPivot.AddChild(_crescentBlackCore);

        _crescentBlackCoreCross = VfxPrimitives.CreateSlashArc(
            radius: 2.02f * _scale,
            arcAngleDeg: 146.0f,
            thickness: 0.68f * _scale,
            palette: ObsidianCorePalette,
            emission: 0.0f);
        _crescentBlackCoreCross.MaterialOverride = _crescentBlackMat;
        _crescentBlackCoreCross.Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f);
        _crescentPivot.AddChild(_crescentBlackCoreCross);

        _waveSparks = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.42f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: CrimsonReiatsuPalette.Core,
            endColor: CrimsonReiatsuPalette.Secondary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            direction: -_forward,
            spread: 68.0f,
            starSprite: true,
            additive: true);
        _waveSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _waveSparks.EmissionBoxExtents = new Vector3(0.25f * _scale, 1.55f * _scale, 0.35f * _scale);
        _waveSparks.Emitting = false;
        AddChild(_waveSparks);
    }

    private void SetupPhase3FissureAndEmbers()
    {
        _groundFissureRibbon = VfxPrimitives.CreateDynamicRibbon(
            CrimsonReiatsuPalette,
            emission: 3.9f,
            jitterAmp: 0.08f);
        VfxPrimitives.SetShaderParam(_groundFissureRibbon, "core_width", 0.32f);
        VfxPrimitives.SetShaderParam(_groundFissureRibbon, "fade_ends", 0.05f);
        _groundFissureRibbon.Visible = false;
        AddChild(_groundFissureRibbon);

        _targetSlashFissureGlow = VfxPrimitives.CreateDynamicRibbon(
            CrimsonReiatsuPalette,
            emission: 2.2f,
            jitterAmp: 0.06f);
        if (_targetSlashFissureGlow.MaterialOverride is Material glowFissureMat)
        {
            glowFissureMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_targetSlashFissureGlow, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_targetSlashFissureGlow, "fade_ends", 0.14f);
        _targetSlashFissureGlow.Visible = false;
        AddChild(_targetSlashFissureGlow);

        StandardMaterial3D fissureDarkMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.01f, 0.004f, 0.008f, 1.0f),
            CrimsonReiatsuPalette.Primary,
            alpha: 0.96f);
        fissureDarkMat.RenderPriority = 2;
        fissureDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _targetFissureCoreMat = fissureDarkMat;

        _targetSlashFissureCore = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = fissureDarkMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_targetSlashFissureCore);

        _impactShockRing = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.78f * _scale,
            CrimsonReiatsuPalette,
            emission: 3.8f);
        _impactShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.085f, 0.0f);
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _aoeSlashRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.24f * _scale,
                0.50f * _scale,
                CrimsonReiatsuPalette,
                emission: 3.0f);
            ring.Position = pt + new Vector3(0.0f, 0.07f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeSlashRings.Add(ring);
        }

        _dissolveEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.72f,
            speedMin: 0.5f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: CrimsonReiatsuPalette.Primary,
            endColor: new Color(0.08f, 0.01f, 0.02f, 0.0f),
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: true,
            additive: true);
        _dissolveEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissolveEmbers.EmissionBoxExtents = new Vector3(0.65f * _scale, 1.65f * _scale, 0.65f * _scale);
        _dissolveEmbers.Emitting = false;
        AddChild(_dissolveEmbers);
    }

    private float EvaluateWaveTravelDistance(float t)
    {
        if (t < 0.42f)
        {
            return 0.0f;
        }

        if (t <= ImpactTime)
        {
            float u = VfxKit.Clamp01((t - 0.42f) / (ImpactTime - 0.42f));
            float accel = 0.62f * u + 0.38f * VfxKit.EaseInCubic(u);
            return Mathf.Lerp(0.0f, _targetDist, accel);
        }

        if (t <= 1.35f)
        {
            float u = VfxKit.Clamp01((t - ImpactTime) / (1.35f - ImpactTime));
            return Mathf.Lerp(_targetDist, _totalTravelDist, VfxKit.EaseOutCubic(u));
        }

        float driftU = VfxKit.Clamp01((t - 1.35f) / (Duration - 1.35f));
        return _totalTravelDist + 0.95f * _scale * VfxKit.EaseOutCubic(driftU);
    }

    private void UpdatePhase1CasterReiatsu(float t)
    {
        float chargeFade = 1.0f - VfxKit.SmoothStep(0.36f, 0.56f, t);
        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.22f));
        float pulse = 0.92f + 0.14f * Mathf.Sin(t * 26.0f);
        bool visible = chargeFade > 0.01f && t <= 0.58f;

        if (_casterAuraOuter is not null)
        {
            _casterAuraOuter.Visible = visible;
            _casterAuraOuter.Scale = new Vector3(reveal * pulse, Mathf.Lerp(0.35f, 1.08f, reveal), reveal * pulse);
            _casterAuraOuter.Rotation = new Vector3(0.0f, -t * 5.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterAuraOuter, "alpha_scale", 0.90f * chargeFade);
            VfxPrimitives.SetShaderParam(_casterAuraOuter, "dissolve", (1.0f - chargeFade) * 0.85f);
        }

        if (_casterAuraDarkCore is not null && _casterDarkMat is not null)
        {
            _casterAuraDarkCore.Visible = visible;
            _casterAuraDarkCore.Scale = new Vector3(reveal * 0.94f, Mathf.Lerp(0.35f, 1.05f, reveal), reveal * 0.94f);
            _casterAuraDarkCore.Rotation = new Vector3(0.0f, t * 4.4f, 0.0f);
            _casterDarkMat.AlbedoColor = new Color(
                ObsidianCorePalette.DarkAccent.R,
                ObsidianCorePalette.DarkAccent.G,
                ObsidianCorePalette.DarkAccent.B,
                0.92f * chargeFade);
        }

        for (int i = 0; i < _spiralRibbons.Count; i++)
        {
            MeshInstance3D spiral = _spiralRibbons[i];
            if (!visible)
            {
                spiral.Visible = false;
                continue;
            }

            spiral.Visible = true;
            float baseAngle = i * Mathf.Pi + t * 7.5f;
            for (int s = 0; s < SpiralSamples; s++)
            {
                float frac = s / (float)(SpiralSamples - 1);
                float angle = baseAngle + frac * Mathf.Tau * 1.15f;
                float r = Mathf.Lerp(1.12f, 0.42f, frac) * _scale * reveal;
                float y = (0.12f + frac * 2.55f) * _scale;
                _spiralBuffer[s] = Context.CasterPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }

            VfxPrimitives.UpdateRibbon(spiral, _spiralBuffer, 0.22f * _scale * chargeFade, 0.04f * _scale);
            VfxPrimitives.SetShaderParam(spiral, "alpha_scale", chargeFade * 0.95f);
        }

        if (_casterDustRing is not null)
        {
            float ringU = VfxKit.Clamp01(t / 0.48f);
            float ringAlpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * 0.9f;
            float ringScale = Mathf.Lerp(0.55f, 2.35f, VfxKit.EaseOutCubic(ringU));
            _casterDustRing.Visible = ringAlpha > 0.01f;
            _casterDustRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyAdditiveRing(_casterDustRing, CrimsonReiatsuPalette.Primary, ringAlpha, 2.9f);
        }

        if (_chargeSparks is not null)
        {
            _chargeSparks.Emitting = t >= 0.02f && t <= 0.42f;
        }
    }

    private void UpdatePhase2CrescentWave(float t, float currentDist)
    {
        if (_launchSlashFlash is not null)
        {
            float flashAlpha = VfxKit.Span(t, 0.40f, 0.64f, soft: 0.06f);
            if (flashAlpha <= 0.01f)
            {
                _launchSlashFlash.Visible = false;
            }
            else
            {
                _launchSlashFlash.Visible = true;
                float sweep = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.40f) / 0.16f));
                VfxPrimitives.SetShaderParam(_launchSlashFlash, "progress", sweep);
                VfxPrimitives.SetShaderParam(_launchSlashFlash, "alpha_scale", flashAlpha);
            }
        }

        if (_crescentPivot is null)
        {
            return;
        }

        if (t < 0.42f)
        {
            _crescentPivot.Visible = false;
            if (_waveSparks is not null) _waveSparks.Emitting = false;
            return;
        }

        float dissolveU = t >= 1.35f ? VfxKit.Clamp01((t - 1.35f) / (Duration - 1.35f)) : 0.0f;
        float fadeOut = 1.0f - VfxKit.EaseInCubic(dissolveU);
        float spawnIn = VfxKit.SmoothStep(0.42f, 0.48f, t);
        float waveAlpha = spawnIn * fadeOut;

        if (waveAlpha <= 0.01f)
        {
            _crescentPivot.Visible = false;
            if (_waveSparks is not null) _waveSparks.Emitting = false;
            return;
        }

        _crescentPivot.Visible = true;
        Vector3 wavePos = _launchOrigin + _forward * currentDist;
        _crescentPivot.Position = wavePos;

        float expandScale = 1.0f + 0.52f * VfxKit.EaseOutCubic(dissolveU);
        float launchStretch = Mathf.Lerp(0.75f, 1.05f, spawnIn);
        _crescentPivot.Scale = new Vector3(
            launchStretch * expandScale,
            launchStretch * expandScale,
            (1.0f + 0.25f * dissolveU) * launchStretch);

        if (_crescentBlackCore is not null && _crescentBlackMat is not null)
        {
            float coreAlpha = waveAlpha * (1.0f - VfxKit.SmoothStep(0.15f, 0.72f, dissolveU));
            bool showCore = coreAlpha > 0.01f;
            _crescentBlackCore.Visible = showCore;
            if (_crescentBlackCoreCross is not null) _crescentBlackCoreCross.Visible = showCore;
            _crescentBlackMat.AlbedoColor = new Color(0.01f, 0.004f, 0.008f, coreAlpha * 0.98f);
        }

        if (_crescentCrimsonOuter is not null)
        {
            float flicker = 0.92f + 0.14f * VfxKit.Flicker(t, 24.0f);
            VfxPrimitives.SetShaderParam(_crescentCrimsonOuter, "alpha_scale", waveAlpha);
            VfxPrimitives.SetShaderParam(_crescentCrimsonOuter, "emission_strength", 2.2f * flicker * fadeOut);
        }

        if (_crescentCrimsonHalo is not null)
        {
            VfxPrimitives.SetShaderParam(_crescentCrimsonHalo, "alpha_scale", waveAlpha * 0.85f);
            VfxPrimitives.SetShaderParam(_crescentCrimsonHalo, "emission_strength", 1.6f * fadeOut);
        }

        if (_waveSparks is not null)
        {
            _waveSparks.Position = wavePos;
            _waveSparks.Emitting = t >= 0.42f && t <= 1.38f;
        }
    }

    private void UpdatePhase3FissureAndEmbers(float t, float currentDist)
    {
        if (_groundFissureRibbon is not null)
        {
            float fissureFade = 1.0f - VfxKit.SmoothStep(1.42f, 2.08f, t);
            if (t < 0.44f || fissureFade <= 0.01f)
            {
                _groundFissureRibbon.Visible = false;
            }
            else
            {
                _groundFissureRibbon.Visible = true;
                float trailLen = Mathf.Max(0.4f * _scale, currentDist);
                Vector3 groundStart = Context.CasterPos + new Vector3(0.0f, 0.08f, 0.0f);
                Vector3 groundEnd = groundStart + _forward * trailLen;

                for (int i = 0; i < FissureSamples; i++)
                {
                    float u = i / (float)(FissureSamples - 1);
                    float jag = Mathf.Sin(u * 23.0f + 1.4f) * 0.10f * _scale * Mathf.Sin(u * Mathf.Pi);
                    _fissurePoints[i] = groundStart.Lerp(groundEnd, u) + _right * jag;
                }

                float width = 0.56f * _scale * fissureFade;
                VfxPrimitives.UpdateRibbon(_groundFissureRibbon, _fissurePoints, width * 0.35f, width);
                VfxPrimitives.SetShaderParam(_groundFissureRibbon, "alpha_scale", fissureFade * 0.92f);
            }
        }

        if (_targetSlashFissureGlow is not null && _targetSlashFissureCore is not null)
        {
            if (t < ImpactTime - 0.06f)
            {
                _targetSlashFissureGlow.Visible = false;
                _targetSlashFissureCore.Visible = false;
            }
            else
            {
                float open = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (ImpactTime - 0.06f)) / 0.22f));
                float fade = 1.0f - VfxKit.SmoothStep(1.45f, Duration, t);
                bool show = fade > 0.01f;
                _targetSlashFissureGlow.Visible = show;
                _targetSlashFissureCore.Visible = show;
                if (show)
                {
                    float halfSlash = Mathf.Lerp(0.45f, 2.35f, open) * _scale;
                    Vector3 slashCenter = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
                    Vector3 slashA = slashCenter - _forward * halfSlash;
                    Vector3 slashB = slashCenter + _forward * halfSlash;
                    for (int i = 0; i < TargetFissureSamples; i++)
                    {
                        float u = i / (float)(TargetFissureSamples - 1);
                        float envelope = Mathf.Sin(u * Mathf.Pi);
                        float jag = Mathf.Sin(u * 29.0f + 0.8f) * 0.14f * _scale * envelope;
                        _targetFissurePoints[i] = slashA.Lerp(slashB, u) + _right * jag;
                    }

                    float glowW = 0.72f * _scale * fade;
                    VfxPrimitives.UpdateRibbon(_targetSlashFissureGlow, _targetFissurePoints, glowW * 0.25f, glowW * 0.25f, Context.TargetPos + Vector3.Up * 12.0f);
                    VfxPrimitives.SetShaderParam(_targetSlashFissureGlow, "alpha_scale", fade * 0.94f);
                    VfxPrimitives.SetShaderParam(_targetSlashFissureGlow, "emission_strength", 2.2f * fade);

                    float coreW = 0.34f * _scale * fade;
                    VfxPrimitives.UpdateRibbon(_targetSlashFissureCore, _targetFissurePoints, coreW * 0.15f, coreW * 0.15f, Context.TargetPos + Vector3.Up * 12.0f);
                    if (_targetFissureCoreMat is StandardMaterial3D darkMat)
                    {
                        darkMat.AlbedoColor = new Color(0.01f, 0.004f, 0.008f, 0.96f * fade);
                    }
                }
            }
        }

        if (_impactShockRing is not null)
        {
            if (t < ImpactTime)
            {
                _impactShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.58f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float ringScale = Mathf.Lerp(0.45f, 3.65f, VfxKit.EaseOutCubic(u));
                _impactShockRing.Visible = u < 0.98f;
                _impactShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyAdditiveRing(_impactShockRing, CrimsonReiatsuPalette.Core, alpha, 3.8f);
            }
        }

        for (int i = 0; i < _aoeSlashRings.Count; i++)
        {
            MeshInstance3D ring = _aoeSlashRings[i];
            if (t < ImpactTime)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - ImpactTime - (i % 3) * 0.04f) / 0.48f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float ringScale = Mathf.Lerp(0.35f, 2.05f, VfxKit.EaseOutCubic(u));
            ring.Visible = u > 0.0f && u < 0.98f;
            ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyAdditiveRing(ring, CrimsonReiatsuPalette.Primary, alpha, 3.0f);
        }

        if (_dissolveEmbers is not null)
        {
            _dissolveEmbers.Position = _launchOrigin + _forward * currentDist;
            _dissolveEmbers.Emitting = t >= 1.30f && t <= 1.98f;
        }
    }

    private void UpdateLight(float t, float currentDist)
    {
        if (_reiatsuLight is null)
        {
            return;
        }

        float chargeEnergy = VfxKit.Span(t, 0.0f, 0.48f, soft: 0.14f) * 3.2f;
        float travelEnergy = VfxKit.Span(t, 0.42f, 1.48f, soft: 0.14f) * 4.4f;
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.28f) * 4.8f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.45f, Duration, t);

        _reiatsuLight.Position = t < 0.42f
            ? Context.CasterPos + Vector3.Up * (1.25f * _scale)
            : _launchOrigin + _forward * currentDist;
        _reiatsuLight.LightEnergy = (chargeEnergy + travelEnergy + impactSpike) * fadeOut;
    }

    private void SpawnLaunchBurst()
    {
        Context.Feel?.Shake(0.24f, 0.18f);

        CpuParticles3D launchSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.46f,
            speedMin: 2.2f * _scale,
            speedMax: 6.0f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: CrimsonReiatsuPalette.Core,
            endColor: CrimsonReiatsuPalette.Primary,
            gravity: Vector3.Zero,
            spread: 85.0f,
            starSprite: true,
            additive: true);
        launchSparks.Direction = _forward;
        launchSparks.Position = _launchOrigin;
        AddChild(launchSparks);
    }

    private static Basis BuildCrescentBasis(Vector3 forward, Vector3 right, float tiltDeg)
    {
        Vector3 z = -forward.Normalized();
        Vector3 y = Vector3.Up;
        Vector3 x = y.Cross(z).Normalized();
        if (x.LengthSquared() < 1e-5f)
        {
            x = right.Normalized();
        }
        y = z.Cross(x).Normalized();
        Basis baseBasis = new(x, y, z);
        return baseBasis.Rotated(forward.Normalized(), Mathf.DegToRad(tiltDeg));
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
