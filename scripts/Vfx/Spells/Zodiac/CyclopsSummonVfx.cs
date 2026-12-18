using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Summon — Cyclops (Eldritch Astral Eye Beam) VFX:
/// materializes a colossal spectral Astral Cyclops Eye above TargetPos at Y + 3.6 with a
/// bronze-gold almond torus frame, radiant 8-point emerald-amber rune seal, glowing emerald iris,
/// and stark pitch-black pupil that dilates open as green-gold energy gathers inward; at ImpactTime
/// blasts a thick pulsing emerald-gold laser beam wrapped in 3 helical eldritch ribbons straight
/// down onto TargetPos, detonating concentric emerald-bronze shock rings and cracked scorch marks
/// across affected tiles before blinking shut and dissolving into emerald-gold sparks.
/// </summary>
[VfxSpell("cyclops_summon")]
public sealed partial class CyclopsSummonVfx : VfxBaseEffect
{
    private const float EyeHeight = 3.6f;
    private const int HelixRibbonCount = 3;
    private const int HelixSamples = 22;
    private const int GatherThreadCount = 4;
    private const int GatherSamples = 10;

    private static readonly VfxPalette BronzeGoldPalette = new(
        Core: new Color(1.00f, 0.94f, 0.74f, 1.0f),
        Primary: new Color(0.92f, 0.68f, 0.22f, 1.0f),
        Secondary: new Color(0.62f, 0.38f, 0.08f, 1.0f),
        DarkAccent: new Color(0.14f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(0.64f, 1.00f, 0.68f, 1.0f));

    private static readonly VfxPalette EmeraldAmberSealPalette = new(
        Core: new Color(1.00f, 0.95f, 0.76f, 1.0f),
        Primary: new Color(0.22f, 0.92f, 0.50f, 1.0f),
        Secondary: new Color(0.90f, 0.66f, 0.18f, 1.0f),
        DarkAccent: new Color(0.05f, 0.18f, 0.10f, 1.0f),
        LightColor: new Color(0.54f, 1.00f, 0.68f, 1.0f));

    private static readonly VfxPalette EmeraldBeamPalette = new(
        Core: new Color(0.96f, 1.00f, 0.80f, 1.0f),
        Primary: new Color(0.16f, 0.94f, 0.48f, 1.0f),
        Secondary: new Color(0.06f, 0.46f, 0.24f, 1.0f),
        DarkAccent: new Color(0.03f, 0.14f, 0.08f, 1.0f),
        LightColor: new Color(0.42f, 1.00f, 0.62f, 1.0f));

    private static readonly VfxPalette PaleGoldCorePalette = new(
        Core: new Color(1.00f, 0.99f, 0.86f, 1.0f),
        Primary: new Color(0.98f, 0.90f, 0.46f, 1.0f),
        Secondary: new Color(0.45f, 0.88f, 0.42f, 1.0f),
        DarkAccent: new Color(0.16f, 0.18f, 0.06f, 1.0f),
        LightColor: new Color(1.00f, 0.96f, 0.70f, 1.0f));

    private readonly MeshInstance3D[] _helixRibbons = new MeshInstance3D[HelixRibbonCount];
    private readonly Vector3[] _helixBuffer = new Vector3[HelixSamples];
    private readonly MeshInstance3D[] _gatherRibbons = new MeshInstance3D[GatherThreadCount];
    private readonly Vector3[] _gatherBuffer = new Vector3[GatherSamples];
    private readonly List<GroundImpactSlot> _groundImpacts = new();

    private float _scale = 1.0f;
    private Vector3 _eyePos;

    private Node3D? _eyeRoot;
    private MeshInstance3D? _almondFrame;
    private MeshInstance3D? _upperLidArc;
    private MeshInstance3D? _lowerLidArc;
    private MeshInstance3D? _eyeRuneSeal;
    private MeshInstance3D? _emeraldIrisRing;
    private MeshInstance3D? _pupilMesh;
    private MeshInstance3D? _outerLaserBeam;
    private MeshInstance3D? _coreLaserBeam;
    private CpuParticles3D? _dissolveSparks;
    private OmniLight3D? _eyeLight;
    private OmniLight3D? _impactLight;

    private sealed class GroundImpactSlot
    {
        public Vector3 Center;
        public float Delay;
        public MeshInstance3D ScorchMark = null!;
        public MeshInstance3D EmeraldRing = null!;
        public MeshInstance3D BronzeRing = null!;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _eyePos = Context.TargetPos + Vector3.Up * (EyeHeight * _scale);

        SetupAstralCyclopsEye();
        SetupGatherEnergyAndLaserBeam();
        SetupGroundImpactsAndSparks();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.38f, -2.8f);

        CpuParticles3D impactBurst = VfxPrimitives.CreateParticleBurst(
            count: 50,
            lifetime: 0.78f,
            speedMin: 2.8f * _scale,
            speedMax: 7.0f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: PaleGoldCorePalette.Core,
            endColor: EmeraldBeamPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f * _scale, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        impactBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(impactBurst);

        CpuParticles3D scorchSmoke = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.65f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.26f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(0.18f, 0.26f, 0.14f, 0.52f),
            endColor: new Color(0.08f, 0.12f, 0.06f, 0.0f),
            gravity: new Vector3(0.0f, 0.5f * _scale, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        if (scorchSmoke.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D sm)
        {
            sm.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        scorchSmoke.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        AddChild(scorchSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateAstralCyclopsEye(t);
        UpdateGatherEnergyAndLaserBeam(t);
        UpdateGroundImpactsAndSparks(t);
        UpdateLights(t);
    }

    private void SetupAstralCyclopsEye()
    {
        _eyeRoot = new Node3D
        {
            Position = _eyePos,
            Basis = SafeLookingAt(ComputeEyeLookDirection()),
            Visible = false
        };
        AddChild(_eyeRoot);

        // Outer bronze-gold almond torus frame (scaled wider along X, narrower along Y for almond eye silhouette)
        _almondFrame = VfxPrimitives.CreateTorusRing(1.38f * _scale, 0.095f * _scale, BronzeGoldPalette, emission: 1.85f);
        _almondFrame.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        _almondFrame.Scale = new Vector3(1.35f, 1.0f, 0.78f);
        _eyeRoot.AddChild(_almondFrame);

        // Upper & lower bronze-gold almond brow arcs framing the eye
        _upperLidArc = VfxPrimitives.CreateSlashArc(1.48f * _scale, 150.0f, 0.24f * _scale, BronzeGoldPalette, emission: 1.80f);
        _upperLidArc.RotationDegrees = new Vector3(90.0f, 0.0f, 0.0f);
        _upperLidArc.Scale = new Vector3(1.22f, 1.0f, 0.68f);
        _eyeRoot.AddChild(_upperLidArc);

        _lowerLidArc = VfxPrimitives.CreateSlashArc(1.48f * _scale, 150.0f, 0.24f * _scale, BronzeGoldPalette, emission: 1.80f);
        _lowerLidArc.RotationDegrees = new Vector3(90.0f, 0.0f, 180.0f);
        _lowerLidArc.Scale = new Vector3(1.22f, 1.0f, 0.68f);
        _eyeRoot.AddChild(_lowerLidArc);

        // Radiant emerald-amber 8-point rune seal inside the almond frame
        _eyeRuneSeal = VfxPrimitives.CreateRuneSeal(1.16f * _scale, EmeraldAmberSealPalette, starPoints: 8, spinSpeed: 0.75f, emission: 1.75f);
        _eyeRuneSeal.Position = new Vector3(0.0f, 0.0f, -0.02f * _scale);
        _eyeRuneSeal.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        VfxPrimitives.SetShaderParam(_eyeRuneSeal, "ring_count", 3.0f);
        _eyeRoot.AddChild(_eyeRuneSeal);

        // Glowing emerald iris ring
        _emeraldIrisRing = VfxPrimitives.CreateTorusRing(0.62f * _scale, 0.11f * _scale, EmeraldBeamPalette, emission: 2.0f);
        _emeraldIrisRing.Position = new Vector3(0.0f, 0.0f, -0.04f * _scale);
        _emeraldIrisRing.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        _eyeRoot.AddChild(_emeraldIrisRing);

        // Stark pitch-black pupil (CreateDarkCoreMaterial with RenderPriority = 2 so additive iris cannot wash it out)
        CylinderMesh pupilDisc = new()
        {
            TopRadius = 0.34f * _scale,
            BottomRadius = 0.34f * _scale,
            Height = 0.05f * _scale,
            RadialSegments = 28
        };
        StandardMaterial3D pupilMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.01f, 0.01f, 0.02f, 1.0f),
            EmeraldBeamPalette.Primary,
            alpha: 0.99f);
        pupilMat.RenderPriority = 2;

        _pupilMesh = new MeshInstance3D
        {
            Mesh = pupilDisc,
            MaterialOverride = pupilMat,
            Position = new Vector3(0.0f, 0.0f, -0.07f * _scale),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f),
            Scale = new Vector3(0.72f, 1.0f, 1.24f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _eyeRoot.AddChild(_pupilMesh);
    }

    private void SetupGatherEnergyAndLaserBeam()
    {
        for (int i = 0; i < GatherThreadCount; i++)
        {
            MeshInstance3D thread = VfxPrimitives.CreateDynamicRibbon(EmeraldAmberSealPalette, emission: 2.05f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(thread, "core_width", 0.28f);
            thread.Visible = false;
            AddChild(thread);
            _gatherRibbons[i] = thread;
        }

        float beamH = (EyeHeight - 0.05f) * _scale;
        _outerLaserBeam = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.72f * _scale,
            bottomRadius: 0.72f * _scale,
            height: beamH,
            palette: EmeraldBeamPalette,
            emission: 1.90f,
            scroll: new Vector2(0.18f, -4.2f));
        VfxPrimitives.SetShaderParam(_outerLaserBeam, "fresnel_power", 2.2f);
        VfxPrimitives.SetShaderParam(_outerLaserBeam, "vertical_fade", 0.16f);
        _outerLaserBeam.Visible = false;
        AddChild(_outerLaserBeam);

        _coreLaserBeam = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.28f * _scale,
            bottomRadius: 0.28f * _scale,
            height: beamH,
            palette: PaleGoldCorePalette,
            emission: 2.35f,
            scroll: new Vector2(-0.14f, -5.2f));
        VfxPrimitives.SetShaderParam(_coreLaserBeam, "fresnel_power", 1.8f);
        VfxPrimitives.SetShaderParam(_coreLaserBeam, "vertical_fade", 0.16f);
        _coreLaserBeam.Visible = false;
        AddChild(_coreLaserBeam);

        for (int i = 0; i < HelixRibbonCount; i++)
        {
            MeshInstance3D helix = VfxPrimitives.CreateDynamicRibbon(
                i == 1 ? PaleGoldCorePalette : EmeraldBeamPalette,
                emission: 2.20f,
                jitterAmp: 0.035f);
            VfxPrimitives.SetShaderParam(helix, "core_width", 0.30f);
            helix.Visible = false;
            AddChild(helix);
            _helixRibbons[i] = helix;
        }
    }

    private void SetupGroundImpactsAndSparks()
    {
        _groundImpacts.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int maxCount = Math.Min(points.Count, 8);

        for (int i = 0; i < maxCount; i++)
        {
            Vector3 p = points[i];
            float delay = Mathf.Min(0.18f, p.DistanceTo(Context.TargetPos) * 0.03f);

            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(1.75f * _scale, EmeraldAmberSealPalette, patternType: 0, emission: 1.55f);
            scorch.Position = p + Vector3.Up * 0.045f;
            scorch.Visible = false;
            AddChild(scorch);

            MeshInstance3D emeraldRing = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.85f * _scale, EmeraldBeamPalette, emission: 1.95f);
            emeraldRing.Position = p + Vector3.Up * 0.08f;
            emeraldRing.Visible = false;
            AddChild(emeraldRing);

            MeshInstance3D bronzeRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.62f * _scale, BronzeGoldPalette, emission: 1.85f);
            bronzeRing.Position = p + Vector3.Up * 0.095f;
            bronzeRing.Visible = false;
            AddChild(bronzeRing);

            _groundImpacts.Add(new GroundImpactSlot
            {
                Center = p,
                Delay = delay,
                ScorchMark = scorch,
                EmeraldRing = emeraldRing,
                BronzeRing = bronzeRing
            });
        }

        _dissolveSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.72f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: PaleGoldCorePalette.Core,
            endColor: EmeraldBeamPalette.Primary,
            gravity: new Vector3(0.0f, 0.6f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _dissolveSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissolveSparks.EmissionBoxExtents = new Vector3(1.5f * _scale, 0.4f * _scale, 0.6f * _scale);
        _dissolveSparks.Position = _eyePos;
        _dissolveSparks.Emitting = false;
        AddChild(_dissolveSparks);
    }

    private void SetupLights()
    {
        _eyeLight = VfxPrimitives.CreateDynamicLight(EmeraldBeamPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _eyeLight.Position = _eyePos;
        AddChild(_eyeLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(BronzeGoldPalette.LightColor, energy: 0.0f, range: 10.5f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (0.8f * _scale);
        AddChild(_impactLight);
    }

    private Vector3 ComputeEyeLookDirection()
    {
        Camera3D? cam = GetViewport()?.GetCamera3D();
        if (cam is not null)
        {
            Vector3 toCam = cam.GlobalPosition - _eyePos;
            toCam.Y = 0.0f;
            if (toCam.LengthSquared() > 1e-4f)
            {
                return (toCam.Normalized() * 0.86f + Vector3.Down * 0.48f).Normalized();
            }
        }

        Vector3 fromTarget = Context.CasterPos - Context.TargetPos;
        fromTarget.Y = 0.0f;
        Vector3 horiz = fromTarget.LengthSquared() > 1e-4f
            ? fromTarget.Normalized()
            : new Vector3(0.45f, 0.0f, 0.89f).Normalized();
        return (horiz * 0.86f + Vector3.Down * 0.48f).Normalized();
    }

    private void UpdateAstralCyclopsEye(float t)
    {
        if (_eyeRoot is null)
        {
            return;
        }

        float openU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.45f));
        float blinkU = VfxKit.SmoothStep(1.95f, 2.38f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(2.15f, 2.52f, t);
        bool visible = fadeOut > 0.01f;
        _eyeRoot.Visible = visible;
        if (!visible)
        {
            return;
        }

        _eyeRoot.Basis = SafeLookingAt(ComputeEyeLookDirection());

        // Vertical scale collapse when eye blinks shut in Phase 3
        float eyeX = Mathf.Max(0.05f, openU * (1.0f + 0.12f * blinkU));
        float eyeY = Mathf.Max(0.02f, openU * (1.0f - 0.98f * blinkU));
        float eyeZ = Mathf.Max(0.05f, openU);
        _eyeRoot.Scale = new Vector3(eyeX, eyeY, eyeZ);

        // Pupil dilates open during Phase 1 (0.1 -> 1.0), pulses strongly during laser beam
        float dilateU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f) / 0.68f));
        float beamPulse = t >= 0.85f && t < 1.95f ? (1.0f + 0.10f * Mathf.Sin(t * 24.0f)) : 1.0f;
        if (_pupilMesh is not null)
        {
            float pScale = Mathf.Lerp(0.18f, 1.0f, dilateU) * beamPulse;
            _pupilMesh.Scale = new Vector3(0.74f * pScale, 1.0f, 1.26f * pScale);
        }

        VfxPrimitives.SetShaderParam(_eyeRuneSeal, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f)));
        VfxPrimitives.SetShaderParam(_eyeRuneSeal, "emission_strength", 1.75f * fadeOut);

        if (_almondFrame?.MaterialOverride is StandardMaterial3D frameMat)
        {
            frameMat.EmissionEnergyMultiplier = 1.85f * fadeOut;
        }
        if (_emeraldIrisRing?.MaterialOverride is StandardMaterial3D irisMat)
        {
            irisMat.EmissionEnergyMultiplier = 2.0f * (0.65f + 0.35f * dilateU) * fadeOut;
        }

        VfxPrimitives.SetShaderParam(_upperLidArc, "progress", 0.5f);
        VfxPrimitives.SetShaderParam(_upperLidArc, "alpha_scale", fadeOut);
        VfxPrimitives.SetShaderParam(_lowerLidArc, "progress", 0.5f);
        VfxPrimitives.SetShaderParam(_lowerLidArc, "alpha_scale", fadeOut);
    }

    private void UpdateGatherEnergyAndLaserBeam(float t)
    {
        Vector3? camPos = GetViewport()?.GetCamera3D()?.GlobalPosition;

        // Phase 1 inward-gathering green-gold energy tendrils (0.08..0.95s)
        float gatherSpan = VfxKit.Span(t, 0.08f, 0.96f, 0.16f);
        for (int i = 0; i < GatherThreadCount; i++)
        {
            MeshInstance3D thread = _gatherRibbons[i];
            if (gatherSpan <= 0.01f)
            {
                thread.Visible = false;
                continue;
            }

            thread.Visible = true;
            float baseAngle = (i / (float)GatherThreadCount) * Mathf.Tau + t * 2.4f;
            float outerR = Mathf.Lerp(2.45f, 1.05f, VfxKit.Clamp01(t / 0.85f)) * _scale;
            Vector3 start = _eyePos + new Vector3(Mathf.Cos(baseAngle) * outerR, 0.55f * _scale, Mathf.Sin(baseAngle) * outerR);
            Vector3 ctrl = _eyePos + new Vector3(Mathf.Cos(baseAngle + 1.2f) * outerR * 0.45f, -0.35f * _scale, Mathf.Sin(baseAngle + 1.2f) * outerR * 0.45f);

            for (int s = 0; s < GatherSamples; s++)
            {
                float u = s / (float)(GatherSamples - 1);
                _gatherBuffer[s] = VfxKit.BezierQuad(start, ctrl, _eyePos, u);
            }

            VfxPrimitives.UpdateRibbon(thread, _gatherBuffer, 0.16f * _scale * gatherSpan, 0.04f * _scale, camPos);
            VfxPrimitives.SetShaderParam(thread, "alpha_scale", gatherSpan * 0.92f);
        }

        // Phase 2 pulsing emerald-gold laser beam (0.85..1.95s)
        float fullH = (EyeHeight - 0.05f) * _scale;
        float descendU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.85f) / (ImpactTime - 0.85f)));
        float beamFade = 1.0f - VfxKit.SmoothStep(1.72f, 1.98f, t);
        bool beamActive = t >= 0.85f && beamFade > 0.01f;

        if (_outerLaserBeam is not null && _coreLaserBeam is not null)
        {
            _outerLaserBeam.Visible = beamActive;
            _coreLaserBeam.Visible = beamActive;
            if (beamActive)
            {
                float currentLen = Mathf.Max(0.18f, fullH * descendU);
                float centerY = Context.TargetPos.Y + EyeHeight * _scale - currentLen * 0.5f;
                float pulse = 1.0f + 0.11f * Mathf.Sin(t * 28.0f);
                float impactBoost = t >= ImpactTime ? (1.0f + 0.20f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.22f)) : 0.72f;
                float widthScale = pulse * impactBoost * (0.2f + 0.8f * beamFade);

                _outerLaserBeam.Position = new Vector3(Context.TargetPos.X, centerY, Context.TargetPos.Z);
                _outerLaserBeam.Scale = new Vector3(widthScale, descendU, widthScale);
                VfxPrimitives.SetShaderParam(_outerLaserBeam, "alpha_scale", 0.90f * beamFade);
                VfxPrimitives.SetShaderParam(_outerLaserBeam, "emission_strength", 1.90f * beamFade);

                _coreLaserBeam.Position = new Vector3(Context.TargetPos.X, centerY, Context.TargetPos.Z);
                _coreLaserBeam.Scale = new Vector3(widthScale, descendU, widthScale);
                VfxPrimitives.SetShaderParam(_coreLaserBeam, "alpha_scale", 0.95f * beamFade);
                VfxPrimitives.SetShaderParam(_coreLaserBeam, "emission_strength", 2.35f * beamFade);
            }
        }

        // 3 helical eldritch ribbons wrapping the beam
        for (int h = 0; h < HelixRibbonCount; h++)
        {
            MeshInstance3D helix = _helixRibbons[h];
            if (!beamActive)
            {
                helix.Visible = false;
                continue;
            }

            helix.Visible = true;
            float phaseOffset = (h / (float)HelixRibbonCount) * Mathf.Tau;
            float currentLen = Mathf.Max(0.25f, fullH * descendU);
            float topY = Context.TargetPos.Y + EyeHeight * _scale;
            float helixRadius = (0.86f + 0.10f * Mathf.Sin(t * 16.0f + h)) * _scale;

            for (int s = 0; s < HelixSamples; s++)
            {
                float u = s / (float)(HelixSamples - 1);
                float angle = phaseOffset + u * Mathf.Tau * 2.25f - t * 8.5f;
                float r = helixRadius * Mathf.Lerp(0.75f, 1.15f, u);
                float y = topY - u * currentLen;
                _helixBuffer[s] = new Vector3(
                    Context.TargetPos.X + Mathf.Cos(angle) * r,
                    y,
                    Context.TargetPos.Z + Mathf.Sin(angle) * r);
            }

            VfxPrimitives.UpdateRibbon(
                helix,
                _helixBuffer,
                0.20f * _scale * beamFade,
                0.12f * _scale * beamFade,
                camPos);
            VfxPrimitives.SetShaderParam(helix, "alpha_scale", beamFade);
        }
    }

    private void UpdateGroundImpactsAndSparks(float t)
    {
        float scorchFade = 1.0f - VfxKit.SmoothStep(1.95f, 2.50f, t);

        for (int i = 0; i < _groundImpacts.Count; i++)
        {
            GroundImpactSlot slot = _groundImpacts[i];
            float age = t - (ImpactTime + slot.Delay);

            // Cracked scorch mark (patternType = 0)
            if (age >= 0.0f && scorchFade > 0.01f)
            {
                slot.ScorchMark.Visible = true;
                float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.24f));
                VfxPrimitives.SetShaderParam(slot.ScorchMark, "progress", reveal);
                VfxPrimitives.SetShaderParam(slot.ScorchMark, "fade", scorchFade);
            }
            else
            {
                slot.ScorchMark.Visible = false;
            }

            UpdateShockRing(slot.EmeraldRing, slot.Center, age, 0.64f, 3.10f, 1.95f, 0.08f);
            UpdateShockRing(slot.BronzeRing, slot.Center, age - 0.06f, 0.62f, 2.55f, 1.85f, 0.095f);
        }

        if (_dissolveSparks is not null)
        {
            _dissolveSparks.Emitting = t >= 1.90f && t < Duration - 0.16f;
        }
    }

    private static void UpdateShockRing(
        MeshInstance3D ring,
        Vector3 center,
        float age,
        float lifetime,
        float maxScale,
        float baseEmission,
        float baseY)
    {
        float u = age / lifetime;
        if (age < 0.0f || u >= 1.0f)
        {
            ring.Visible = false;
            return;
        }

        ring.Visible = true;
        float expand = VfxKit.EaseOutCubic(u);
        float s = Mathf.Lerp(0.42f, maxScale, expand);
        ring.Position = center + Vector3.Up * (baseY + expand * 0.07f);
        ring.Scale = new Vector3(s, 1.0f, s);
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float alpha = (1.0f - VfxKit.EaseInCubic(u)) * 0.92f;
            std.AlbedoColor = new Color(std.AlbedoColor.R, std.AlbedoColor.G, std.AlbedoColor.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * (1.0f - u * 0.72f);
        }
    }

    private void UpdateLights(float t)
    {
        if (_eyeLight is not null)
        {
            float eyeEnv = VfxKit.Span(t, 0.05f, 2.25f, 0.25f);
            _eyeLight.LightEnergy = Mathf.Min(3.6f, 3.0f * eyeEnv);
        }

        if (_impactLight is not null)
        {
            float sustain = VfxKit.Span(t, 0.90f, 1.95f, 0.20f) * 2.7f;
            float flash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.04f, 0.45f) * 4.0f : 0.0f;
            _impactLight.LightEnergy = Mathf.Min(4.1f, Mathf.Max(sustain, flash));
        }
    }

    private static Basis SafeLookingAt(Vector3 dir)
    {
        Vector3 n = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.96f ? Vector3.Right : Vector3.Up;
        return Basis.LookingAt(n, up);
    }
}
