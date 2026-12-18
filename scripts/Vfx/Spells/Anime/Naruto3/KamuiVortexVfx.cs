using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Kamui — Dimensional Spiral Vortex VFX:
/// opens a crimson Mangekyo pinwheel seal above the caster while tearing a pitch-black spatial
/// singularity over the target, coiling 6 logarithmic indigo/crimson spiral ribbons, 8 space
/// fragments, and 3 tilted distortion rings relentlessly inward into the void core before snapping
/// shut in a crisp violet-white dimensional shock ring.
/// </summary>
[VfxSpell("kamui_vortex")]
public sealed partial class KamuiVortexVfx : VfxBaseEffect
{
    private const int SpiralRibbonCount = 6;
    private const int SpiralSamples = 18;
    private const int FragmentCount = 8;
    private const int DistortionRingCount = 3;

    private static readonly VfxPalette MangekyoCrimsonPalette = new(
        Core: new Color(1.00f, 0.78f, 0.80f, 1.0f),
        Primary: new Color(0.92f, 0.12f, 0.22f, 1.0f),
        Secondary: new Color(0.46f, 0.03f, 0.12f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.04f, 1.0f),
        LightColor: new Color(0.96f, 0.24f, 0.30f, 1.0f));

    private static readonly VfxPalette KamuiIndigoPalette = new(
        Core: new Color(0.88f, 0.78f, 1.00f, 1.0f),
        Primary: new Color(0.48f, 0.22f, 0.94f, 1.0f),
        Secondary: new Color(0.18f, 0.06f, 0.48f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.08f, 1.0f),
        LightColor: new Color(0.58f, 0.34f, 1.00f, 1.0f));

    private static readonly VfxPalette KamuiSnapPalette = new(
        Core: new Color(0.98f, 0.95f, 1.00f, 1.0f),
        Primary: new Color(0.74f, 0.50f, 1.00f, 1.0f),
        Secondary: new Color(0.32f, 0.12f, 0.74f, 1.0f),
        DarkAccent: new Color(0.05f, 0.02f, 0.12f, 1.0f),
        LightColor: new Color(0.82f, 0.64f, 1.00f, 1.0f));

    private static readonly Color PitchBlackVoid = new(0.01f, 0.005f, 0.02f, 1.0f);

    private readonly struct FragmentSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly float StartRadius;
        public readonly float BaseAngle;
        public readonly float HeightOffset;
        public readonly float OrbitSpeed;
        public readonly float BaseScale;
        public readonly Vector3 SpinAxis;

        public FragmentSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            float startRadius,
            float baseAngle,
            float heightOffset,
            float orbitSpeed,
            float baseScale,
            Vector3 spinAxis)
        {
            Node = node;
            Material = material;
            StartRadius = startRadius;
            BaseAngle = baseAngle;
            HeightOffset = heightOffset;
            OrbitSpeed = orbitSpeed;
            BaseScale = baseScale;
            SpinAxis = spinAxis;
        }
    }

    private readonly MeshInstance3D[] _spiralRibbons = new MeshInstance3D[SpiralRibbonCount];
    private readonly Vector3[] _spiralPoints = new Vector3[SpiralSamples];
    private readonly MeshInstance3D[] _distortionRings = new MeshInstance3D[DistortionRingCount];
    private readonly Vector3[] _ringBaseTilts = new Vector3[DistortionRingCount];
    private readonly List<FragmentSpec> _fragments = new();
    private readonly List<MeshInstance3D> _aoeGroundMarks = new();

    private float _scale;
    private Vector3 _vortexCenter;
    private Vector3 _casterEyePos;
    private Vector3 _forward;
    private Basis _eyeSealBasis;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _kamuiCore;
    private StandardMaterial3D? _kamuiCoreMat;
    private MeshInstance3D? _eventHorizonHalo;
    private MeshInstance3D? _crimsonRimHalo;
    private MeshInstance3D? _groundVortex;
    private MeshInstance3D? _snapPinpoint;
    private MeshInstance3D? _snapShockRing;
    private MeshInstance3D? _snapTorusRing;
    private CpuParticles3D? _inwardMotes;
    private OmniLight3D? _vortexLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _vortexCenter = Context.TargetPos + Vector3.Up * Mathf.Min(1.15f * _scale, 2.2f);
        _casterEyePos = Context.CasterPos + Vector3.Up * Mathf.Min(1.40f * _scale, 2.4f);

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        Basis sealBase = SafeLookingAt(_forward);
        _eyeSealBasis = sealBase.Rotated(sealBase.X, Mathf.DegToRad(58.0f));

        SetupCasterSeal();
        SetupSingularityCore();
        SetupSpiralRibbons();
        SetupFragmentsAndRings();
        SetupGroundAndSnap();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.46f, 0.34f, -2.8f);

        // Imploding violet-crimson dimensional star sparks
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 0.72f,
            speedMin: 1.6f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: KamuiIndigoPalette.Core,
            endColor: MangekyoCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, -0.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = _vortexCenter;
        AddChild(burst);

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
                lifetime: 0.52f,
                speedMin: 1.1f * _scale,
                speedMax: 2.8f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: KamuiIndigoPalette.Primary,
                endColor: KamuiIndigoPalette.Secondary,
                gravity: new Vector3(0.0f, 0.4f, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            tileSpark.Position = points[i] + Vector3.Up * (0.28f * _scale);
            AddChild(tileSpark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateSingularityAndSpirals(t);
        UpdateFragmentsAndRings(t);
        UpdateGroundAndSnap(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupCasterSeal()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            radius: 1.2f * _scale,
            palette: MangekyoCrimsonPalette,
            starPoints: 3,
            spinSpeed: 2.2f,
            emission: 1.75f);
        _casterSeal.Position = _casterEyePos;
        _casterSeal.Basis = _eyeSealBasis;
        VfxPrimitives.SetShaderParam(_casterSeal, "ring_count", 2.0f);
        AddChild(_casterSeal);
    }

    private void SetupSingularityCore()
    {
        // Pitch-black spatial pinhole with RenderPriority = 2 so additive halos never wash it out
        _kamuiCoreMat = VfxPrimitives.CreateDarkCoreMaterial(
            PitchBlackVoid,
            KamuiIndigoPalette.Primary,
            alpha: 0.96f);
        _kamuiCoreMat.RenderPriority = 2;

        _kamuiCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.72f * _scale,
                Height = 1.44f * _scale,
                RadialSegments = 28,
                Rings = 16
            },
            MaterialOverride = _kamuiCoreMat,
            Position = _vortexCenter,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_kamuiCore);

        // Outer violet event-horizon halo with hollow_center = 0.90 and RenderPriority = 1
        _eventHorizonHalo = VfxPrimitives.CreateEnergySphere(
            radius: 0.92f * _scale,
            palette: KamuiIndigoPalette,
            emission: 1.65f,
            displaceAmp: 0.045f * _scale);
        _eventHorizonHalo.Position = _vortexCenter;
        VfxPrimitives.SetShaderParam(_eventHorizonHalo, "fresnel_power", 2.3f);
        VfxPrimitives.SetShaderParam(_eventHorizonHalo, "scroll_speed", new Vector2(1.4f, -2.8f));
        VfxPrimitives.SetShaderParam(_eventHorizonHalo, "hollow_center", 0.90f);
        if (_eventHorizonHalo.MaterialOverride is Material haloMat)
        {
            haloMat.RenderPriority = 1;
        }
        AddChild(_eventHorizonHalo);

        // Secondary crimson Mangekyo rim halo framing the black void
        _crimsonRimHalo = VfxPrimitives.CreateEnergySphere(
            radius: 1.04f * _scale,
            palette: MangekyoCrimsonPalette,
            emission: 1.35f,
            displaceAmp: 0.055f * _scale);
        _crimsonRimHalo.Position = _vortexCenter;
        VfxPrimitives.SetShaderParam(_crimsonRimHalo, "fresnel_power", 2.8f);
        VfxPrimitives.SetShaderParam(_crimsonRimHalo, "scroll_speed", new Vector2(-1.8f, 2.2f));
        VfxPrimitives.SetShaderParam(_crimsonRimHalo, "hollow_center", 0.91f);
        if (_crimsonRimHalo.MaterialOverride is Material crimsonMat)
        {
            crimsonMat.RenderPriority = 1;
        }
        AddChild(_crimsonRimHalo);
    }

    private void SetupSpiralRibbons()
    {
        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            bool isCrimson = (i % 2) == 1;
            VfxPalette pal = isCrimson ? MangekyoCrimsonPalette : KamuiIndigoPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                pal,
                emission: isCrimson ? 1.50f : 1.65f,
                jitterAmp: 0.035f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.2f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.10f);
            if (ribbon.MaterialOverride is Material mat)
            {
                mat.RenderPriority = 1;
            }
            AddChild(ribbon);
            _spiralRibbons[i] = ribbon;
        }
    }

    private void SetupFragmentsAndRings()
    {
        _fragments.Clear();
        for (int i = 0; i < FragmentCount; i++)
        {
            float rad = Mathf.Lerp(0.18f, 0.30f, VfxKit.Hash(i, 7, 19)) * _scale;
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(rad, seed: i + 17);
            StandardMaterial3D rockMat = VfxPrimitives.CreateSmokePuffMaterial(
                new Color(0.08f, 0.05f, 0.14f, 1.0f),
                (i % 2 == 0) ? KamuiIndigoPalette.Primary * 0.55f : MangekyoCrimsonPalette.Primary * 0.45f,
                alpha: 0.94f);
            rockMat.Roughness = 0.85f;

            MeshInstance3D node = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(node);

            Vector3 spinAxis = new Vector3(
                VfxKit.Hash(i, 3, 11) - 0.5f,
                0.4f + VfxKit.Hash(i, 5, 23),
                VfxKit.Hash(i, 9, 31) - 0.5f).Normalized();

            _fragments.Add(new FragmentSpec(
                node: node,
                material: rockMat,
                startRadius: Mathf.Lerp(2.15f, 2.95f, VfxKit.Hash(i, 13, 41)) * _scale,
                baseAngle: (i / (float)FragmentCount) * Mathf.Tau + VfxKit.Hash(i, 2, 5) * 0.35f,
                heightOffset: Mathf.Lerp(-0.75f, 1.45f, VfxKit.Hash(i, 19, 61)) * _scale,
                orbitSpeed: Mathf.Lerp(2.8f, 4.2f, VfxKit.Hash(i, 29, 71)),
                baseScale: Mathf.Lerp(0.82f, 1.18f, VfxKit.Hash(i, 37, 83)),
                spinAxis: spinAxis));
        }

        for (int i = 0; i < DistortionRingCount; i++)
        {
            VfxPalette ringPal = (i == 1) ? MangekyoCrimsonPalette : KamuiIndigoPalette;
            float ringRadius = (1.15f + i * 0.48f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateTorusRing(
                radius: ringRadius,
                tubeRadius: (0.042f - i * 0.006f) * _scale,
                palette: ringPal,
                emission: 1.55f - i * 0.12f);
            ring.Position = _vortexCenter;
            if (ring.MaterialOverride is Material mat)
            {
                mat.RenderPriority = 1;
            }
            AddChild(ring);
            _distortionRings[i] = ring;
            _ringBaseTilts[i] = i switch
            {
                0 => new Vector3(0.58f, 0.25f, 0.22f),
                1 => new Vector3(-0.62f, 0.72f, -0.44f),
                _ => new Vector3(0.28f, -0.52f, 0.76f)
            };
        }
    }

    private void SetupGroundAndSnap()
    {
        _groundVortex = VfxPrimitives.CreateGroundMark(
            radius: 2.8f * _scale,
            palette: KamuiIndigoPalette,
            patternType: 5,
            emission: 1.45f);
        _groundVortex.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_groundVortex);

        _aoeGroundMarks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D tileMark = VfxPrimitives.CreateGroundMark(
                radius: 1.05f * _scale,
                palette: KamuiIndigoPalette,
                patternType: 5,
                emission: 1.15f);
            tileMark.Position = points[i] + new Vector3(0.0f, 0.04f, 0.0f);
            tileMark.Visible = false;
            AddChild(tileMark);
            _aoeGroundMarks.Add(tileMark);
        }

        // Phase 3 pinpoint flash & crisp violet-white shock ring
        _snapPinpoint = VfxPrimitives.CreateEnergySphere(
            radius: 0.22f * _scale,
            palette: KamuiSnapPalette,
            emission: 2.35f,
            displaceAmp: 0.015f * _scale);
        _snapPinpoint.Position = _vortexCenter;
        _snapPinpoint.Visible = false;
        AddChild(_snapPinpoint);

        _snapShockRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.25f * _scale,
            outerRadius: 0.65f * _scale,
            palette: KamuiSnapPalette,
            emission: 1.75f);
        _snapShockRing.Position = _vortexCenter;
        _snapShockRing.Visible = false;
        AddChild(_snapShockRing);

        _snapTorusRing = VfxPrimitives.CreateTorusRing(
            radius: 0.72f * _scale,
            tubeRadius: 0.045f * _scale,
            palette: KamuiIndigoPalette,
            emission: 1.60f);
        _snapTorusRing.Position = _vortexCenter;
        _snapTorusRing.Visible = false;
        AddChild(_snapTorusRing);
    }

    private void SetupParticlesAndLight()
    {
        _inwardMotes = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.65f,
            speedMin: 0.6f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.12f * _scale,
            startColor: KamuiIndigoPalette.Core,
            endColor: MangekyoCrimsonPalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _inwardMotes.Position = _vortexCenter;
        AddChild(_inwardMotes);

        _vortexLight = VfxPrimitives.CreateDynamicLight(
            KamuiIndigoPalette.LightColor,
            energy: 3.4f,
            range: 7.0f * _scale);
        _vortexLight.Position = _vortexCenter + Vector3.Up * (0.25f * _scale);
        AddChild(_vortexLight);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float span = VfxKit.Span(t, 0.0f, 0.90f, soft: 0.18f);
        if (span <= 0.01f)
        {
            _casterSeal.Visible = false;
            return;
        }

        float pop = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.24f));
        _casterSeal.Visible = true;
        _casterSeal.Scale = Vector3.One * (pop * Mathf.Lerp(0.88f, 1.08f, span));
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", VfxKit.Clamp01(t / 0.22f));
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 1.75f * span);
        VfxPrimitives.SetShaderParam(_casterSeal, "time_offset", t);
    }

    private void UpdateSingularityAndSpirals(float t)
    {
        // Phase 1 (0..0.85): pinhole opens to 1.0; Phase 2 (0.85..1.80): peak torque swell; Phase 3 (1.80..2.02): collapse to pinpoint
        float growU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.52f));
        float peakPulse = 1.0f + 0.16f * VfxKit.Span(t, 0.85f, 1.78f, 0.22f)
            + 0.06f * Mathf.Sin(t * 14.0f) * VfxKit.Span(t, 0.65f, 1.80f, 0.2f);
        float snapCollapse = 1.0f - VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.76f) / 0.20f));
        float coreScale = growU * peakPulse * snapCollapse;

        if (_kamuiCore is not null && _kamuiCoreMat is not null)
        {
            _kamuiCore.Visible = coreScale > 0.015f;
            _kamuiCore.Scale = Vector3.One * Mathf.Max(0.01f, coreScale);
            _kamuiCoreMat.AlbedoColor = new Color(
                PitchBlackVoid.R,
                PitchBlackVoid.G,
                PitchBlackVoid.B,
                0.96f * VfxKit.Clamp01(coreScale * 1.4f));
        }

        if (_eventHorizonHalo is not null)
        {
            _eventHorizonHalo.Visible = coreScale > 0.015f;
            _eventHorizonHalo.Scale = Vector3.One * Mathf.Max(0.01f, coreScale * 1.04f);
            float torqueGlow = 1.45f + 0.30f * VfxKit.Span(t, 0.85f, 1.80f, 0.20f);
            VfxPrimitives.SetShaderParam(_eventHorizonHalo, "emission_strength", torqueGlow);
            VfxPrimitives.SetShaderParam(_eventHorizonHalo, "alpha_scale", 0.90f * VfxKit.Clamp01(coreScale * 1.3f));
            VfxPrimitives.SetShaderParam(_eventHorizonHalo, "time_offset", t);
        }

        if (_crimsonRimHalo is not null)
        {
            float rimGate = VfxKit.Span(t, 0.20f, 1.92f, 0.22f);
            _crimsonRimHalo.Visible = coreScale > 0.015f && rimGate > 0.01f;
            _crimsonRimHalo.Scale = Vector3.One * Mathf.Max(0.01f, coreScale * 1.08f);
            VfxPrimitives.SetShaderParam(_crimsonRimHalo, "emission_strength", 1.35f * rimGate);
            VfxPrimitives.SetShaderParam(_crimsonRimHalo, "alpha_scale", 0.84f * rimGate);
            VfxPrimitives.SetShaderParam(_crimsonRimHalo, "time_offset", t);
        }

        // 6 tightly coiling 3D logarithmic spiral ribbons sucking into _vortexCenter
        float spiralVis = VfxKit.Span(t, 0.04f, 1.94f, 0.16f);
        float torqueMult = 1.0f + 1.45f * VfxKit.SmoothStep(0.65f, 1.35f, t);
        float radialShrink = 1.0f - 0.88f * VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.72f) / 0.24f));
        float outerRadius = Mathf.Lerp(1.35f, 2.75f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f))) * radialShrink * _scale;
        float innerRadius = 0.26f * radialShrink * _scale;

        for (int i = 0; i < SpiralRibbonCount; i++)
        {
            MeshInstance3D ribbon = _spiralRibbons[i];
            if (spiralVis <= 0.01f || outerRadius < 0.04f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float baseAngle = (i / (float)SpiralRibbonCount) * Mathf.Tau;
            float spinPhase = t * (3.6f * torqueMult);
            float tiltAngle = (i - 2.5f) * 0.24f;
            float tiltCos = Mathf.Cos(tiltAngle);
            float tiltSin = Mathf.Sin(tiltAngle);

            for (int s = 0; s < SpiralSamples; s++)
            {
                // u=0 outer tail -> u=1 event-horizon core
                float u = s / (float)(SpiralSamples - 1);
                // Logarithmic inward contraction
                float logRadius = outerRadius * Mathf.Exp(-2.35f * u) + innerRadius * u;
                float theta = baseAngle + spinPhase + u * Mathf.Tau * (1.55f + 0.55f * torqueMult);

                float lx = Mathf.Cos(theta) * logRadius;
                float lz = Mathf.Sin(theta) * logRadius;
                float lyWave = Mathf.Sin(u * Mathf.Pi * 1.5f + baseAngle + t * 4.2f) * (1.0f - u) * 0.85f * _scale;

                // Apply per-arm 3D vortex tilt while clamping height strictly within Y = 0.15..4.1
                float yRot = lyWave * tiltCos - lz * tiltSin;
                float zRot = lyWave * tiltSin + lz * tiltCos;

                Vector3 worldPt = _vortexCenter + new Vector3(lx, yRot, zRot);
                worldPt.Y = Mathf.Clamp(worldPt.Y, 0.15f, 4.10f * _scale);
                _spiralPoints[s] = worldPt;
            }

            VfxPrimitives.UpdateRibbon(
                ribbon,
                _spiralPoints,
                widthStart: 0.28f * _scale * spiralVis,
                widthEnd: 0.05f * _scale * spiralVis);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", 0.92f * spiralVis);
            VfxPrimitives.SetShaderParam(ribbon, "time_offset", t);
        }
    }

    private void UpdateFragmentsAndRings(float t)
    {
        // 8 floating rock/space fragments spiraling into the dark Kamui core
        float fragVis = VfxKit.Span(t, 0.06f, 1.86f, 0.14f);
        for (int i = 0; i < _fragments.Count; i++)
        {
            FragmentSpec f = _fragments[i];
            if (fragVis <= 0.01f)
            {
                f.Node.Visible = false;
                continue;
            }

            // Staggered inward pull peaking during Phase 2 (0.85..1.80)
            float pullStart = 0.18f + (i % 4) * 0.08f;
            float pullU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - pullStart) / (1.68f - pullStart)));
            float radius = Mathf.Lerp(f.StartRadius, 0.10f * _scale, pullU);
            float theta = f.BaseAngle + t * f.OrbitSpeed * (1.0f + 1.8f * pullU);
            float height = f.HeightOffset * (1.0f - pullU) + Mathf.Sin(t * 3.2f + i) * 0.18f * (1.0f - pullU) * _scale;

            Vector3 pos = _vortexCenter + new Vector3(Mathf.Cos(theta) * radius, height, Mathf.Sin(theta) * radius);
            pos.Y = Mathf.Clamp(pos.Y, 0.20f, 4.00f * _scale);

            float sizeScale = f.BaseScale * (1.0f - 0.85f * pullU) * VfxKit.SmoothStep(0.05f, 0.30f, t);
            if (sizeScale <= 0.03f)
            {
                f.Node.Visible = false;
                continue;
            }

            f.Node.Visible = true;
            f.Node.Position = pos;
            f.Node.Scale = Vector3.One * sizeScale;
            f.Node.Basis = new Basis(f.SpinAxis, t * (3.5f + i * 0.45f));
            f.Material.AlbedoColor = new Color(0.08f, 0.05f, 0.14f, 0.94f * fragVis);
        }

        // 3 concentric tilted distortion rings spinning and contracting during Phase 2
        float ringVis = VfxKit.Span(t, 0.32f, 1.88f, 0.16f);
        float phase2Contract = 1.0f - 0.58f * VfxKit.SmoothStep(0.85f, 1.80f, t);
        float ringSnap = 1.0f - VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.72f) / 0.18f));
        for (int i = 0; i < DistortionRingCount; i++)
        {
            MeshInstance3D ring = _distortionRings[i];
            if (ringVis <= 0.01f || ringSnap <= 0.01f)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float appear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.30f - i * 0.07f) / 0.28f));
            float pulse = 1.0f + 0.08f * Mathf.Sin(t * 9.0f + i * 1.7f);
            ring.Scale = Vector3.One * (appear * phase2Contract * ringSnap * pulse);

            Vector3 tilt = _ringBaseTilts[i];
            ring.Rotation = new Vector3(
                tilt.X + Mathf.Sin(t * 2.2f + i) * 0.22f,
                tilt.Y + t * (2.6f + i * 0.8f),
                tilt.Z + Mathf.Cos(t * 2.5f + i) * 0.22f);

            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                Color c = (i == 1) ? MangekyoCrimsonPalette.Primary : KamuiIndigoPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, 0.85f * ringVis);
                mat.EmissionEnergyMultiplier = (1.55f - i * 0.12f) * ringVis;
            }
        }
    }

    private void UpdateGroundAndSnap(float t)
    {
        if (_groundVortex is not null)
        {
            float gSpan = VfxKit.Span(t, 0.25f, 2.38f, 0.24f);
            float gIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.25f) / 0.45f));
            float torqueScale = 1.0f + 0.14f * VfxKit.Span(t, 0.85f, 1.75f, 0.2f);
            _groundVortex.Visible = gSpan > 0.01f;
            _groundVortex.Scale = Vector3.One * (Mathf.Lerp(0.45f, 1.08f, gIn) * torqueScale);
            _groundVortex.Rotation = new Vector3(0.0f, -t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_groundVortex, "progress", gIn);
            VfxPrimitives.SetShaderParam(_groundVortex, "fade", gSpan);
            VfxPrimitives.SetShaderParam(_groundVortex, "time_offset", t);
        }

        float aoeSpan = VfxKit.Span(t, 0.85f, 2.32f, 0.22f);
        float aoeIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.85f) / 0.35f));
        for (int i = 0; i < _aoeGroundMarks.Count; i++)
        {
            MeshInstance3D m = _aoeGroundMarks[i];
            m.Visible = aoeSpan > 0.01f;
            if (!m.Visible)
            {
                continue;
            }

            m.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, aoeIn);
            VfxPrimitives.SetShaderParam(m, "progress", aoeIn);
            VfxPrimitives.SetShaderParam(m, "fade", aoeSpan * 0.85f);
            VfxPrimitives.SetShaderParam(m, "time_offset", t);
        }

        // Phase 3 crisp snap pinpoint & shock ring (1.80..2.45)
        float snapAge = t - 1.80f;
        if (_snapPinpoint is not null)
        {
            float pinBell = snapAge >= -0.06f ? VfxKit.Bell(snapAge + 0.06f, 0.05f, 0.11f) : 0.0f;
            _snapPinpoint.Visible = pinBell > 0.01f;
            _snapPinpoint.Scale = Vector3.One * Mathf.Lerp(0.25f, 1.8f, pinBell);
            VfxPrimitives.SetShaderParam(_snapPinpoint, "alpha_scale", pinBell);
            VfxPrimitives.SetShaderParam(_snapPinpoint, "emission_strength", 2.35f * pinBell);
            VfxPrimitives.SetShaderParam(_snapPinpoint, "time_offset", t);
        }

        if (_snapShockRing is not null)
        {
            if (snapAge < 0.0f || snapAge > 0.62f)
            {
                _snapShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(snapAge / 0.62f);
                float fade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, snapAge / 0.62f);
                _snapShockRing.Visible = true;
                _snapShockRing.Scale = Vector3.One * Mathf.Lerp(0.25f, 5.2f, u);
                if (_snapShockRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(KamuiSnapPalette.Core.R, KamuiSnapPalette.Core.G, KamuiSnapPalette.Core.B, fade);
                    mat.EmissionEnergyMultiplier = 1.75f * fade;
                }
            }
        }

        if (_snapTorusRing is not null)
        {
            if (snapAge < 0.02f || snapAge > 0.56f)
            {
                _snapTorusRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic((snapAge - 0.02f) / 0.54f);
                float fade = 1.0f - VfxKit.SmoothStep(0.25f, 1.0f, (snapAge - 0.02f) / 0.54f);
                _snapTorusRing.Visible = true;
                _snapTorusRing.Scale = Vector3.One * Mathf.Lerp(0.20f, 3.8f, u);
                _snapTorusRing.Rotation = new Vector3(0.35f, t * 4.5f, -0.25f);
                if (_snapTorusRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(KamuiIndigoPalette.Primary.R, KamuiIndigoPalette.Primary.G, KamuiIndigoPalette.Primary.B, fade);
                    mat.EmissionEnergyMultiplier = 1.60f * fade;
                }
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_inwardMotes is not null)
        {
            _inwardMotes.Emitting = t >= 0.12f && t <= 1.78f;
        }

        if (_vortexLight is not null)
        {
            float build = VfxKit.Span(t, 0.0f, 1.85f, 0.25f);
            float impactPulse = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.08f, 0.42f) : 0.0f;
            float snapPulse = t >= 1.80f ? VfxKit.Bell(t - 1.80f, 0.04f, 0.22f) : 0.0f;
            _vortexLight.LightEnergy = Mathf.Min(4.2f, 2.2f * build + 1.8f * impactPulse + 2.4f * snapPulse);
        }
    }

    private static Basis SafeLookingAt(Vector3 dir)
    {
        Vector3 n = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        return Basis.LookingAt(n, up);
    }
}
