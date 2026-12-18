using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Naruto-inspired Kirin (Thunder Dragon) VFX:
/// gathers a brooding dark thundercloud disc high above the arena flashing with sheet lightning
/// over a spinning sky-targeting electric seal, plunges a colossal sinuous serpentine Lightning Dragon
/// (thick glowing S-curve spine, twin flowing lightning whisker/mane ribbons, horned dragon head,
/// blazing eye sparks, and coiling 24 Hz storm arcs) straight down into the target, and unleashes
/// a cataclysmic sky-to-ground thunder pillar, triple mega shock rings, 3.2m cracked crater, and soaring lightning forks.
/// </summary>
[VfxSpell("kirin")]
public partial class KirinVfx : VfxBaseEffect
{
    private const float CloudHeight = 8.0f;
    private const float DragonOriginHeight = 8.5f;
    private const float Phase1End = 0.75f;
    private const float DiveStart = 0.75f;
    private const float DiveDuration = 0.50f; // Lands at ImpactTime = 1.25s
    private const float DragonFadeEnd = 1.72f;
    private const float TailFadeStart = 1.95f;
    private const float BoltFrameRate = 24.0f;

    private const int SpineSamples = 24;
    private const int WhiskerSamples = 14;
    private const int CoilArcCount = 3;
    private const int CoilSamples = 16;
    private const int GroundFissureCount = 6;
    private const int GroundFissureSamples = 10;
    private const int ForkCount = 6;
    private const int ForkSamples = 14;

    private static readonly VfxPalette KirinCyanPalette = new(
        Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.28f, 0.84f, 1.00f, 1.0f),
        Secondary: new Color(0.08f, 0.34f, 0.92f, 1.0f),
        DarkAccent: new Color(0.06f, 0.08f, 0.16f, 1.0f),
        LightColor: new Color(0.68f, 0.94f, 1.00f, 1.0f));

    private static readonly VfxPalette StormCloudPalette = new(
        Core: new Color(0.76f, 0.92f, 1.00f, 1.0f),
        Primary: new Color(0.18f, 0.44f, 0.84f, 1.0f),
        Secondary: new Color(0.08f, 0.12f, 0.28f, 1.0f),
        DarkAccent: new Color(0.05f, 0.06f, 0.12f, 1.0f),
        LightColor: new Color(0.54f, 0.84f, 1.00f, 1.0f));

    private static readonly VfxPalette KirinCobaltPalette = new(
        Core: new Color(0.84f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.12f, 0.52f, 1.00f, 1.0f),
        Secondary: new Color(0.04f, 0.20f, 0.85f, 1.0f),
        DarkAccent: new Color(0.04f, 0.08f, 0.22f, 1.0f),
        LightColor: new Color(0.45f, 0.84f, 1.00f, 1.0f));

    private readonly Vector3[] _spineBuffer = new Vector3[SpineSamples];
    private readonly Vector3[] _whiskerBuffer = new Vector3[WhiskerSamples];
    private readonly Vector3[] _coilBuffer = new Vector3[CoilSamples];
    private readonly Vector3[] _fissureBuffer = new Vector3[GroundFissureSamples];
    private readonly Vector3[] _forkBuffer = new Vector3[ForkSamples];

    private readonly List<MeshInstance3D> _coilArcs = new();
    private readonly List<MeshInstance3D> _groundFissures = new();
    private readonly List<MeshInstance3D> _shockRings = new();
    private readonly List<MeshInstance3D> _soaringForks = new();
    private readonly List<Vector3> _forkTargets = new();

    private float _scale;
    private Vector3 _cloudPos;
    private Vector3 _dragonOrigin;
    private Vector3 _lateralAxis;
    private Vector3 _depthAxis;

    private MeshInstance3D? _cloudDarkDisc;
    private StandardMaterial3D? _cloudDarkMat;
    private MeshInstance3D? _cloudStormShell;

    private MeshInstance3D? _dragonSpineRibbon;
    private MeshInstance3D? _whiskerLeftRibbon;
    private MeshInstance3D? _whiskerRightRibbon;
    private Node3D? _dragonHeadNode;
    private MeshInstance3D? _dragonHeadCore;
    private MeshInstance3D? _dragonEyeLeft;
    private MeshInstance3D? _dragonEyeRight;

    private MeshInstance3D? _thunderPillarCore;
    private MeshInstance3D? _centralBoltRibbon;
    private MeshInstance3D? _crackedCrater;

    private CpuParticles3D? _stormSparks;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _groundLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.7f;
        ImpactTime = 1.25f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _cloudPos = Context.TargetPos + Vector3.Up * (CloudHeight * _scale);
        _dragonOrigin = Context.TargetPos + Vector3.Up * (DragonOriginHeight * _scale);

        Vector3 flatDir = new(Context.TargetPos.X - Context.CasterPos.X, 0.0f, Context.TargetPos.Z - Context.CasterPos.Z);
        Vector3 fwd = flatDir.LengthSquared() > 1e-5f ? flatDir.Normalized() : Vector3.Forward;
        _lateralAxis = VfxKit.HorizontalPerpendicular(fwd);
        _depthAxis = _lateralAxis.Cross(Vector3.Up).Normalized();

        _coilArcs.Clear();
        _groundFissures.Clear();
        _shockRings.Clear();
        _soaringForks.Clear();
        _forkTargets.Clear();

        SetupThundercloudAndSeal();
        SetupLightningDragon();
        SetupCataclysmImpact();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.58f, 0.45f, -3.4f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 74,
            lifetime: 0.85f,
            speedMin: 3.6f * _scale,
            speedMax: 10.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: KirinCyanPalette.Core,
            endColor: KirinCyanPalette.Primary,
            gravity: new Vector3(0.0f, -3.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = Mathf.FloorToInt(Mathf.Max(0.0f, t) * BoltFrameRate);

        UpdateThundercloudAndSeal(t, frame);
        UpdateLightningDragon(t, frame);
        UpdateCataclysmImpact(t, frame);
        UpdateParticlesAndLights(t, frame);
    }

    private void SetupThundercloudAndSeal()
    {
        // Brooding dark charcoal-indigo thundercloud anvil disc high above arena
        _cloudDarkMat = VfxPrimitives.CreateEmissiveMaterial(
            StormCloudPalette.DarkAccent,
            emissionEnergy: 0.25f,
            additive: false,
            unshaded: true);
        _cloudDarkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _cloudDarkDisc = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 3.8f * _scale,
                Height = 1.6f * _scale,
                RadialSegments = 28,
                Rings = 12
            },
            MaterialOverride = _cloudDarkMat,
            Position = _cloudPos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_cloudDarkDisc);

        // Swirling electric storm energy shell around the dark thundercloud
        _cloudStormShell = VfxPrimitives.CreateEnergySphere(
            radius: 4.1f * _scale,
            palette: StormCloudPalette,
            emission: 2.2f,
            displaceAmp: 0.14f * _scale);
        _cloudStormShell.Position = _cloudPos;
        _cloudStormShell.Scale = new Vector3(1.0f, 0.24f, 1.0f);
        VfxPrimitives.SetShaderParam(_cloudStormShell, "scroll_speed", new Vector2(1.4f, -1.8f));
        VfxPrimitives.SetShaderParam(_cloudStormShell, "noise_scale", 3.5f);
        VfxPrimitives.SetShaderParam(_cloudStormShell, "fresnel_power", 1.7f);
        AddChild(_cloudStormShell);

        // Jagged radial lightning fissures cracking the target ground
        for (int i = 0; i < GroundFissureCount; i++)
        {
            MeshInstance3D fissure = VfxPrimitives.CreateDynamicRibbon(KirinCobaltPalette, emission: 2.8f, jitterAmp: 0.04f);
            ConfigureRibbon(fissure, 0.34f, 0.08f);
            fissure.Visible = false;
            AddChild(fissure);
            _groundFissures.Add(fissure);
        }
    }

    private void SetupLightningDragon()
    {
        // Colossal sinuous serpentine ribbon spine
        _dragonSpineRibbon = VfxPrimitives.CreateDynamicRibbon(KirinCyanPalette, emission: 5.4f, jitterAmp: 0.05f);
        ConfigureRibbon(_dragonSpineRibbon, 0.44f, 0.04f);
        _dragonSpineRibbon.Visible = false;
        AddChild(_dragonSpineRibbon);

        // 2 flowing lightning whisker / mane ribbons
        _whiskerLeftRibbon = VfxPrimitives.CreateDynamicRibbon(KirinCyanPalette, emission: 4.6f, jitterAmp: 0.06f);
        ConfigureRibbon(_whiskerLeftRibbon, 0.34f, 0.08f);
        _whiskerLeftRibbon.Visible = false;
        AddChild(_whiskerLeftRibbon);

        _whiskerRightRibbon = VfxPrimitives.CreateDynamicRibbon(KirinCyanPalette, emission: 4.6f, jitterAmp: 0.06f);
        ConfigureRibbon(_whiskerRightRibbon, 0.34f, 0.08f);
        _whiskerRightRibbon.Visible = false;
        AddChild(_whiskerRightRibbon);

        // Fierce glowing dragon-head node with horned spikes & blazing cyan-white eyes
        _dragonHeadNode = new Node3D
        {
            Position = _dragonOrigin,
            Visible = false
        };
        AddChild(_dragonHeadNode);

        _dragonHeadCore = VfxPrimitives.CreateEnergySphere(
            radius: 0.62f * _scale,
            palette: KirinCyanPalette,
            emission: 4.8f,
            displaceAmp: 0.06f * _scale);
        _dragonHeadCore.Scale = new Vector3(0.88f, 1.38f, 0.96f);
        _dragonHeadNode.AddChild(_dragonHeadCore);

        ArrayMesh hornMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.14f * _scale, height: 1.05f * _scale, sides: 5);
        Material hornMat = VfxPrimitives.CreateCrystalMaterial(KirinCyanPalette, alpha: 0.95f, emission: 3.8f);

        MeshInstance3D hornLeft = new()
        {
            Mesh = hornMesh,
            MaterialOverride = hornMat,
            Position = new Vector3(-0.30f * _scale, 0.25f * _scale, -0.18f * _scale),
            Rotation = new Vector3(-0.42f, 0.0f, 0.38f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(hornLeft);

        MeshInstance3D hornRight = new()
        {
            Mesh = hornMesh,
            MaterialOverride = hornMat,
            Position = new Vector3(0.30f * _scale, 0.25f * _scale, -0.18f * _scale),
            Rotation = new Vector3(-0.42f, 0.0f, -0.38f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHeadNode.AddChild(hornRight);

        // 2 blazing cyan-white eye sparks
        _dragonEyeLeft = VfxPrimitives.CreateEnergySphere(0.14f * _scale, KirinCyanPalette, emission: 6.0f, displaceAmp: 0.01f);
        _dragonEyeLeft.Position = new Vector3(-0.24f * _scale, -0.20f * _scale, 0.42f * _scale);
        _dragonHeadNode.AddChild(_dragonEyeLeft);

        _dragonEyeRight = VfxPrimitives.CreateEnergySphere(0.14f * _scale, KirinCyanPalette, emission: 6.0f, displaceAmp: 0.01f);
        _dragonEyeRight.Position = new Vector3(0.24f * _scale, -0.20f * _scale, 0.42f * _scale);
        _dragonHeadNode.AddChild(_dragonEyeRight);

        // 3 jagged 24 Hz cobalt-cyan storm arcs coiling around the dragon body
        for (int i = 0; i < CoilArcCount; i++)
        {
            MeshInstance3D coil = VfxPrimitives.CreateDynamicRibbon(KirinCobaltPalette, emission: 4.4f, jitterAmp: 0.03f);
            ConfigureRibbon(coil, 0.36f, 0.02f);
            coil.Visible = false;
            AddChild(coil);
            _coilArcs.Add(coil);
        }
    }

    private void SetupCataclysmImpact()
    {
        float pillarH = DragonOriginHeight * _scale;

        // Slim 0.18m thunder core so the serpentine Lightning Dragon dominates
        _thunderPillarCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.18f * _scale,
            bottomRadius: 0.18f * _scale,
            height: pillarH,
            palette: KirinCyanPalette,
            emission: 1.9f,
            scroll: new Vector2(-2.2f, -8.0f));
        _thunderPillarCore.Position = Context.TargetPos + Vector3.Up * (pillarH * 0.5f);
        _thunderPillarCore.Visible = false;
        VfxPrimitives.SetShaderParam(_thunderPillarCore, "fresnel_power", 1.2f);
        VfxPrimitives.SetShaderParam(_thunderPillarCore, "alpha_scale", 0.35f);
        AddChild(_thunderPillarCore);

        _centralBoltRibbon = VfxPrimitives.CreateDynamicRibbon(KirinCyanPalette, emission: 6.0f, jitterAmp: 0.03f);
        ConfigureRibbon(_centralBoltRibbon, 0.45f, 0.02f);
        _centralBoltRibbon.Visible = false;
        AddChild(_centralBoltRibbon);

        // Triple mega shock rings across the entire arena
        for (int i = 0; i < 3; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: (0.42f + i * 0.08f) * _scale,
                outerRadius: (0.96f + i * 0.14f) * _scale,
                palette: KirinCyanPalette,
                emission: 4.4f - i * 0.4f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.08f + i * 0.04f), 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockRings.Add(ring);
        }

        // Massive cracked glowing crater (patternType = 2, radius = 3.2f)
        _crackedCrater = VfxPrimitives.CreateGroundMark(
            radius: 3.2f * _scale,
            palette: KirinCyanPalette,
            patternType: 2,
            emission: 3.2f);
        _crackedCrater.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _crackedCrater.Visible = false;
        AddChild(_crackedCrater);

        // 6 soaring blue-white lightning forks across arena/impact tiles
        CollectForkTargets();
        for (int i = 0; i < ForkCount; i++)
        {
            MeshInstance3D fork = VfxPrimitives.CreateDynamicRibbon(KirinCyanPalette, emission: 5.2f, jitterAmp: 0.03f);
            ConfigureRibbon(fork, 0.36f, 0.02f);
            fork.Visible = false;
            AddChild(fork);
            _soaringForks.Add(fork);
        }
    }

    private void SetupParticlesAndLights()
    {
        _stormSparks = VfxPrimitives.CreateContinuousParticles(
            count: 56,
            lifetime: 0.80f,
            speedMin: 1.8f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: KirinCyanPalette.Core,
            endColor: KirinCyanPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _stormSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _stormSparks.EmissionRingRadius = 3.0f * _scale;
        _stormSparks.EmissionRingInnerRadius = 0.3f * _scale;
        _stormSparks.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        _stormSparks.Emitting = false;
        AddChild(_stormSparks);

        _skyLight = VfxPrimitives.CreateDynamicLight(KirinCyanPalette.LightColor, energy: 0.0f, range: 18.0f * _scale);
        _skyLight.Position = _cloudPos - Vector3.Up * (1.2f * _scale);
        AddChild(_skyLight);

        _groundLight = VfxPrimitives.CreateDynamicLight(KirinCyanPalette.LightColor, energy: 0.0f, range: 16.0f * _scale);
        _groundLight.Position = Context.TargetPos + Vector3.Up * (1.4f * _scale);
        AddChild(_groundLight);
    }

    private void CollectForkTargets()
    {
        IReadOnlyList<Vector3> affected = GetImpactPoints();
        for (int i = 0; i < affected.Count && _forkTargets.Count < ForkCount; i++)
        {
            Vector3 p = affected[i];
            if (p.DistanceSquaredTo(Context.TargetPos) < 0.09f)
            {
                continue;
            }

            bool dup = false;
            for (int j = 0; j < _forkTargets.Count; j++)
            {
                if (_forkTargets[j].DistanceSquaredTo(p) < 0.09f)
                {
                    dup = true;
                    break;
                }
            }

            if (!dup)
            {
                _forkTargets.Add(p);
            }
        }

        int idx = 0;
        while (_forkTargets.Count < ForkCount)
        {
            float angle = (idx / (float)ForkCount) * Mathf.Tau + 0.25f;
            float dist = Mathf.Lerp(2.4f, 4.2f, VfxKit.Hash(idx, 19, 37)) * _scale;
            float liftY = (idx % 2 == 0) ? 0.15f * _scale : Mathf.Lerp(1.2f, 2.8f, VfxKit.Hash(idx, 53, 71)) * _scale;
            _forkTargets.Add(Context.TargetPos + new Vector3(Mathf.Cos(angle) * dist, liftY, Mathf.Sin(angle) * dist));
            idx++;
        }
    }

    private void UpdateThundercloudAndSeal(float t, int frame)
    {
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
        float tailFade = 1.0f - VfxKit.SmoothStep(TailFadeStart, Duration, t);
        float sheetFlash = VfxKit.Hash(frame, 7, 29) > 0.72f ? 1.85f : 0.85f;
        float impactFlash = VfxKit.Bell(t - ImpactTime, 0.02f, 0.26f) * 2.5f;

        if (_cloudDarkDisc is not null && _cloudDarkMat is not null)
        {
            _cloudDarkDisc.Visible = tailFade > 0.01f;
            float cScale = Mathf.Lerp(0.35f, 1.0f, open);
            _cloudDarkDisc.Scale = new Vector3(cScale, cScale * 0.22f, cScale);
            _cloudDarkMat.AlbedoColor = new Color(
                StormCloudPalette.DarkAccent.R,
                StormCloudPalette.DarkAccent.G,
                StormCloudPalette.DarkAccent.B,
                0.92f * tailFade);
        }

        if (_cloudStormShell is not null)
        {
            _cloudStormShell.Visible = tailFade > 0.01f;
            float sScale = Mathf.Lerp(0.38f, 1.0f, open);
            _cloudStormShell.Scale = new Vector3(sScale, sScale * 0.24f, sScale);
            _cloudStormShell.Rotation = new Vector3(0.0f, t * 0.65f, 0.0f);
            VfxPrimitives.SetShaderParam(_cloudStormShell, "alpha_scale", 0.88f * open * tailFade);
            VfxPrimitives.SetShaderParam(_cloudStormShell, "emission_strength", (2.2f * sheetFlash + impactFlash) * tailFade);
            VfxPrimitives.SetShaderParam(_cloudStormShell, "dissolve", 1.0f - tailFade);
        }

        float fissureFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.25f, TailFadeStart, t);
        float fissureExpand = Mathf.Lerp(0.45f, 2.85f, open) * _scale;
        Vector3 groundCam = Context.TargetPos + Vector3.Up * 12.0f;
        for (int i = 0; i < _groundFissures.Count; i++)
        {
            MeshInstance3D fissure = _groundFissures[i];
            if (fissureFade <= 0.01f)
            {
                fissure.Visible = false;
                continue;
            }

            float angle = (i / (float)GroundFissureCount) * Mathf.Tau + (VfxKit.Hash(i, 19, 43) - 0.5f) * 0.35f;
            Vector3 dir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            Vector3 start = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f) + dir * (0.18f * _scale);
            Vector3 end = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f) + dir * fissureExpand;

            FillBoltPoints(_fissureBuffer, start, end, 0.24f * _scale, 100 + i * 17, 4100 + i * 31);
            for (int s = 0; s < GroundFissureSamples; s++)
            {
                _fissureBuffer[s].Y = Context.TargetPos.Y + 0.06f;
            }

            fissure.Visible = true;
            float w = 0.22f * _scale * fissureFade;
            VfxPrimitives.UpdateRibbon(fissure, _fissureBuffer, w, w * 0.22f, groundCam);
            VfxPrimitives.SetShaderParam(fissure, "alpha_scale", fissureFade * 0.92f);
            VfxPrimitives.SetShaderParam(fissure, "emission_strength", (2.6f + impactFlash) * fissureFade);
        }
    }

    private Vector3 EvaluateDragonCurve(float pathU, float t)
    {
        Vector3 p = _dragonOrigin.Lerp(Context.TargetPos, pathU);
        // Sinuous S-curve tapering cleanly to endpoints so head strikes dead-center at TargetPos
        float envelope = Mathf.Sin(Mathf.Pi * pathU);
        float swayA = Mathf.Sin(pathU * Mathf.Tau * 1.35f - t * 6.5f) * 1.25f * _scale * envelope;
        float swayB = Mathf.Cos(pathU * Mathf.Tau * 0.95f + t * 4.5f) * 0.72f * _scale * envelope;
        return p + _lateralAxis * swayA + _depthAxis * swayB;
    }

    private void UpdateLightningDragon(float t, int frame)
    {
        if (t < DiveStart || t > DragonFadeEnd)
        {
            if (_dragonSpineRibbon is not null) _dragonSpineRibbon.Visible = false;
            if (_whiskerLeftRibbon is not null) _whiskerLeftRibbon.Visible = false;
            if (_whiskerRightRibbon is not null) _whiskerRightRibbon.Visible = false;
            if (_dragonHeadNode is not null) _dragonHeadNode.Visible = false;
            for (int i = 0; i < _coilArcs.Count; i++)
            {
                _coilArcs[i].Visible = false;
            }
            return;
        }

        float diveU = VfxKit.Clamp01((t - DiveStart) / DiveDuration);
        float headU = VfxKit.EaseInExpo(diveU);
        float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - DiveStart - 0.24f) / (DragonFadeEnd - DiveStart - 0.16f))) * 0.55f;
        float alpha = VfxKit.Clamp01(VfxKit.SmoothStep(DiveStart, DiveStart + 0.08f, t) * (1.0f - VfxKit.SmoothStep(1.46f, DragonFadeEnd, t)));

        if (headU - tailU < 0.03f || alpha <= 0.02f)
        {
            if (_dragonSpineRibbon is not null) _dragonSpineRibbon.Visible = false;
            if (_whiskerLeftRibbon is not null) _whiskerLeftRibbon.Visible = false;
            if (_whiskerRightRibbon is not null) _whiskerRightRibbon.Visible = false;
            if (_dragonHeadNode is not null) _dragonHeadNode.Visible = false;
            for (int i = 0; i < _coilArcs.Count; i++)
            {
                _coilArcs[i].Visible = false;
            }
            return;
        }

        // Colossal serpentine spine ribbon
        for (int i = 0; i < SpineSamples; i++)
        {
            float frac = i / (float)(SpineSamples - 1);
            float u = Mathf.Lerp(tailU, headU, frac);
            _spineBuffer[i] = EvaluateDragonCurve(u, t);
        }

        if (_dragonSpineRibbon is not null)
        {
            _dragonSpineRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(_dragonSpineRibbon, _spineBuffer, 0.28f * _scale * alpha, 0.96f * _scale * alpha);
            VfxPrimitives.SetShaderParam(_dragonSpineRibbon, "alpha_scale", alpha);
        }

        // Twin flowing lightning whisker / mane ribbons streaming backward from the head
        float whiskerTailU = Mathf.Max(tailU, headU - 0.42f);
        UpdateWhisker(_whiskerLeftRibbon, whiskerTailU, headU, -1.0f, t, alpha);
        UpdateWhisker(_whiskerRightRibbon, whiskerTailU, headU, 1.0f, t, alpha);

        // Dragon head oriented along its dive tangent
        if (_dragonHeadNode is not null)
        {
            Vector3 headPos = _spineBuffer[SpineSamples - 1];
            Vector3 prevPos = _spineBuffer[SpineSamples - 2];
            Vector3 diveTangent = (headPos - prevPos).LengthSquared() > 1e-6f
                ? (headPos - prevPos).Normalized()
                : Vector3.Down;
            // Head mesh has snout/dive direction along -Y so horns angle backward (+Y)
            float headAlpha = 1.0f - VfxKit.SmoothStep(1.42f, 1.70f, t);
            _dragonHeadNode.Visible = headAlpha > 0.02f;
            _dragonHeadNode.Transform = BuildAlignedTransform(headPos, -diveTangent, Vector3.One * Mathf.Max(0.25f, headAlpha));
        }

        // 3 jagged 24 Hz storm arcs coiling around the dragon body
        for (int c = 0; c < _coilArcs.Count; c++)
        {
            MeshInstance3D coil = _coilArcs[c];
            float phase = (c / (float)CoilArcCount) * Mathf.Tau + frame * 0.55f;
            for (int i = 0; i < CoilSamples; i++)
            {
                float frac = i / (float)(CoilSamples - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                Vector3 center = EvaluateDragonCurve(u, t);
                float angle = phase + frac * Mathf.Tau * 2.2f;
                float r = (0.55f + 0.45f * VfxKit.Hash(frame, i, 700 + c * 41)) * _scale * Mathf.Sin(Mathf.Pi * frac);
                _coilBuffer[i] = center + (_lateralAxis * Mathf.Cos(angle) + _depthAxis * Mathf.Sin(angle)) * r;
            }

            coil.Visible = true;
            float w = 0.16f * _scale * alpha;
            VfxPrimitives.UpdateRibbon(coil, _coilBuffer, w * 0.6f, w);
            VfxPrimitives.SetShaderParam(coil, "alpha_scale", alpha * 0.92f);
        }
    }

    private void UpdateWhisker(MeshInstance3D? ribbon, float startU, float endU, float sideSign, float t, float alpha)
    {
        if (ribbon is null)
        {
            return;
        }

        if (endU - startU < 0.02f)
        {
            ribbon.Visible = false;
            return;
        }

        for (int i = 0; i < WhiskerSamples; i++)
        {
            float frac = i / (float)(WhiskerSamples - 1);
            float u = Mathf.Lerp(startU, endU, frac);
            Vector3 basePt = EvaluateDragonCurve(u, t);
            float flare = (1.0f - frac) * 1.15f * _scale;
            float wave = Mathf.Sin(frac * 9.0f - t * 18.0f + sideSign) * 0.25f * _scale * (1.0f - frac);
            _whiskerBuffer[i] = basePt + _lateralAxis * (sideSign * flare + wave) + _depthAxis * (wave * 0.7f);
        }

        ribbon.Visible = true;
        VfxPrimitives.UpdateRibbon(ribbon, _whiskerBuffer, 0.08f * _scale * alpha, 0.26f * _scale * alpha);
        VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", alpha * 0.90f);
    }

    private void UpdateCataclysmImpact(float t, int frame)
    {
        if (t < ImpactTime)
        {
            if (_thunderPillarCore is not null) _thunderPillarCore.Visible = false;
            if (_centralBoltRibbon is not null) _centralBoltRibbon.Visible = false;
            if (_crackedCrater is not null) _crackedCrater.Visible = false;
            for (int i = 0; i < _shockRings.Count; i++) _shockRings[i].Visible = false;
            for (int i = 0; i < _soaringForks.Count; i++) _soaringForks[i].Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float tailDissolve = VfxKit.SmoothStep(TailFadeStart, Duration, t);
        float alpha = 1.0f - tailDissolve;
        float flicker = t >= TailFadeStart
            ? (VfxKit.Hash(frame, 13, 89) > 0.35f ? 0.9f : 0.2f) * alpha
            : 0.85f + 0.25f * VfxKit.Hash(frame, 17, 101);

        // Slim 0.18m thunder core so the Lightning Dragon dominates through t = 1.70s
        float pillarBell = VfxKit.Bell(age, 0.03f, 0.55f) + VfxKit.Span(t, ImpactTime, TailFadeStart + 0.20f, 0.10f) * 0.45f;
        float pillarAlpha = VfxKit.Clamp01(pillarBell * alpha);
        float widthScale = Mathf.Lerp(1.0f, 0.35f, tailDissolve) * (0.95f + 0.10f * VfxKit.Hash(frame, 23, 37));

        if (_thunderPillarCore is not null)
        {
            _thunderPillarCore.Visible = pillarAlpha > 0.02f;
            _thunderPillarCore.Scale = new Vector3(widthScale, 1.0f, widthScale);
            VfxPrimitives.SetShaderParam(_thunderPillarCore, "alpha_scale", pillarAlpha * 0.35f);
            VfxPrimitives.SetShaderParam(_thunderPillarCore, "dissolve", tailDissolve);
            VfxPrimitives.SetShaderParam(_thunderPillarCore, "emission_strength", 1.9f * flicker);
        }

        if (_centralBoltRibbon is not null)
        {
            float boltAlpha = VfxKit.Clamp01(flicker * (1.0f - VfxKit.SmoothStep(TailFadeStart + 0.08f, Duration - 0.12f, t)));
            if (boltAlpha > 0.02f)
            {
                FillBoltPoints(_coilBuffer, _dragonOrigin, Context.TargetPos, 0.65f * _scale, frame, 9100);
                _centralBoltRibbon.Visible = true;
                float w = 0.55f * _scale * boltAlpha;
                VfxPrimitives.UpdateRibbon(_centralBoltRibbon, _coilBuffer, w, w * 0.85f);
                VfxPrimitives.SetShaderParam(_centralBoltRibbon, "alpha_scale", boltAlpha);
            }
            else
            {
                _centralBoltRibbon.Visible = false;
            }
        }

        // Triple mega shock rings across the entire arena
        float[] ringDelays = { 0.0f, 0.09f, 0.18f };
        float[] ringMaxScales = { 5.8f, 4.9f, 4.1f };
        for (int i = 0; i < _shockRings.Count; i++)
        {
            MeshInstance3D ring = _shockRings[i];
            float rAge = age - ringDelays[i];
            const float rLife = 0.85f;
            if (rAge < 0.0f || rAge >= rLife)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(rAge / rLife);
            float s = Mathf.Lerp(0.45f, ringMaxScales[i], VfxKit.EaseOutCubic(u));
            float rAlpha = 1.0f - VfxKit.EaseOutQuad(u);
            ring.Visible = rAlpha > 0.01f;
            ring.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(ring, i == 0 ? KirinCyanPalette.Core : KirinCyanPalette.Primary, rAlpha, 4.4f);
        }

        // Massive cracked glowing crater (3.2f radius)
        if (_crackedCrater is not null)
        {
            float craterProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.25f));
            _crackedCrater.Visible = alpha > 0.01f;
            VfxPrimitives.SetShaderParam(_crackedCrater, "progress", craterProg);
            VfxPrimitives.SetShaderParam(_crackedCrater, "fade", alpha);
            VfxPrimitives.SetShaderParam(_crackedCrater, "emission_strength", 3.2f * (0.75f + 0.35f * flicker));
        }

        // Soaring blue-white lightning forks
        float forkFade = 1.0f - VfxKit.SmoothStep(1.85f, Duration - 0.15f, t);
        for (int i = 0; i < _soaringForks.Count; i++)
        {
            MeshInstance3D fork = _soaringForks[i];
            float delay = i * 0.025f;
            float fAge = age - delay;
            if (fAge < 0.0f || forkFade <= 0.02f)
            {
                fork.Visible = false;
                continue;
            }

            float gate = VfxKit.Hash(frame, i, 521);
            if (t > 1.75f && gate < 0.38f)
            {
                fork.Visible = false;
                continue;
            }

            float extend = VfxKit.EaseOutCubic(VfxKit.Clamp01(fAge / 0.09f));
            Vector3 start = Context.TargetPos + Vector3.Up * (0.35f * _scale);
            Vector3 end = start.Lerp(_forkTargets[i], extend);
            FillBoltPoints(_forkBuffer, start, end, 0.54f * _scale, frame, 7700 + i * 71);

            fork.Visible = true;
            float w = 0.24f * _scale * forkFade;
            VfxPrimitives.UpdateRibbon(fork, _forkBuffer, w, w * 0.40f);
            VfxPrimitives.SetShaderParam(fork, "alpha_scale", forkFade);
            VfxPrimitives.SetShaderParam(fork, "emission_strength", 5.2f * (0.75f + 0.45f * gate));
        }
    }

    private void UpdateParticlesAndLights(float t, int frame)
    {
        if (_stormSparks is not null)
        {
            _stormSparks.Emitting = t >= ImpactTime && t <= 2.40f;
        }

        float flash = 0.80f + 0.35f * VfxKit.Hash(frame, 31, 61);
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.45f);
        float tailFade = 1.0f - VfxKit.SmoothStep(TailFadeStart, Duration, t);

        if (_skyLight is not null)
        {
            float gather = VfxKit.Span(t, 0.05f, TailFadeStart + 0.30f, 0.20f) * 3.6f;
            _skyLight.LightEnergy = (gather + 7.5f * impactSpike) * flash * tailFade;
        }

        if (_groundLight is not null)
        {
            float sustain = VfxKit.Span(t, Phase1End, TailFadeStart + 0.25f, 0.14f) * 3.8f;
            _groundLight.LightEnergy = (sustain + 9.5f * impactSpike) * flash * tailFade;
        }
    }

    private static void ConfigureRibbon(MeshInstance3D ribbon, float coreWidth, float fadeEnds)
    {
        VfxPrimitives.SetShaderParam(ribbon, "core_width", coreWidth);
        VfxPrimitives.SetShaderParam(ribbon, "fade_ends", fadeEnds);
    }

    private static void FillBoltPoints(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count < 2)
        {
            return;
        }

        buffer[0] = start;
        buffer[count - 1] = end;

        Vector3 delta = end - start;
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
        {
            for (int i = 1; i < count - 1; i++)
            {
                buffer[i] = start;
            }
            return;
        }

        Vector3 dir = delta / Mathf.Sqrt(lenSq);
        Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(upRef).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        SubdivideBolt(buffer, 0, count - 1, jaggedness, perpA, perpB, frame, seed);
    }

    private static void SubdivideBolt(
        Span<Vector3> buffer,
        int lo,
        int hi,
        float displacement,
        Vector3 perpA,
        Vector3 perpB,
        int frame,
        int seed)
    {
        if (hi - lo <= 1)
        {
            return;
        }

        int mid = (lo + hi) >> 1;
        Vector3 midPt = (buffer[lo] + buffer[hi]) * 0.5f;
        float ox = VfxKit.Hash(frame, mid, seed) * 2.0f - 1.0f;
        float oy = VfxKit.Hash(frame, mid, seed + 7919) * 2.0f - 1.0f;
        buffer[mid] = midPt + (perpA * ox + perpB * oy) * displacement;

        float nextDisp = displacement * 0.56f;
        SubdivideBolt(buffer, lo, mid, nextDisp, perpA, perpB, frame, seed);
        SubdivideBolt(buffer, mid, hi, nextDisp, perpA, perpB, frame, seed);
    }

    private static Transform3D BuildAlignedTransform(Vector3 origin, Vector3 yDir, Vector3 localScale)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Transform3D(new Basis(x * localScale.X, y * localScale.Y, z * localScale.Z), origin);
    }

    private static void ApplyRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }
}
