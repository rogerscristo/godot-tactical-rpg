using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Bankai VFX — Shunsui Kyoraku's Katen Kyokotsu: Karamatsu Shinju:
/// Phase 1 (0.0-0.65s): Haunting shadow-ink vortex (patternType = 5, deep indigo-black + crimson border)
/// spreads across TargetPos while twin curved crimson-black shadow swords flank the target.
/// Phase 2 (0.65-1.85s): Twin dramatic theatrical black-and-scarlet crescent slash arcs scissor through
/// TargetPos while 6 glowing crimson spiritual theater-threads weave tautly across the AoE, snapping at
/// 1.05s in a haunting eruption of dark-shadow ink and rose-crimson petals.
/// Phase 3 (1.85-2.55s): Crimson threads snap into drifting scarlet sparks.
/// </summary>
[VfxSpell("katen_kyokotsu")]
public partial class KatenKyokotsuVfx : VfxBaseEffect
{
    private const int ThreadCount = 6;
    private const int ThreadSamples = 14;

    private const float Phase2Start = 0.65f;
    private const float Phase3Start = 1.85f;

    private static readonly VfxPalette ShadowInkVortexPalette = new(
        Core: new Color(0.95f, 0.14f, 0.28f, 1.0f),
        Primary: new Color(0.86f, 0.08f, 0.22f, 1.0f),
        Secondary: new Color(0.24f, 0.04f, 0.18f, 1.0f),
        DarkAccent: new Color(0.03f, 0.02f, 0.07f, 1.0f),
        LightColor: new Color(0.94f, 0.22f, 0.36f, 1.0f));

    private static readonly VfxPalette ShadowSwordPalette = new(
        Core: new Color(1.00f, 0.32f, 0.44f, 1.0f),
        Primary: new Color(0.92f, 0.08f, 0.20f, 1.0f),
        Secondary: new Color(0.04f, 0.02f, 0.08f, 1.0f),
        DarkAccent: new Color(0.02f, 0.01f, 0.05f, 1.0f),
        LightColor: new Color(0.95f, 0.20f, 0.34f, 1.0f));

    private static readonly VfxPalette ScarletThreadPalette = new(
        Core: new Color(1.00f, 0.56f, 0.64f, 1.0f),
        Primary: new Color(0.98f, 0.10f, 0.24f, 1.0f),
        Secondary: new Color(0.55f, 0.02f, 0.12f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.05f, 1.0f),
        LightColor: new Color(1.00f, 0.24f, 0.38f, 1.0f));

    private static readonly VfxPalette RoseSlashPalette = new(
        Core: new Color(1.00f, 0.46f, 0.58f, 1.0f),
        Primary: new Color(0.92f, 0.08f, 0.24f, 1.0f),
        Secondary: new Color(0.28f, 0.02f, 0.10f, 1.0f),
        DarkAccent: new Color(0.03f, 0.02f, 0.07f, 1.0f),
        LightColor: new Color(0.96f, 0.26f, 0.40f, 1.0f));

    private sealed class ThreadSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 EndPos { get; init; }
        public required Vector3 BowOffset { get; init; }
        public required float WeaveDelay { get; init; }
        public required float PhaseSeed { get; init; }
    }

    private readonly List<MeshInstance3D> _aoeInkMarks = new();
    private readonly List<ThreadSpec> _threads = new();
    private readonly Vector3[] _threadBuffer = new Vector3[ThreadSamples];

    private float _scale;
    private float _aoeRadius;
    private Vector3 _forwardDir;
    private Vector3 _rightDir;

    private MeshInstance3D? _mainInkVortex;
    private MeshInstance3D? _leftSwordCore;
    private MeshInstance3D? _rightSwordCore;
    private MeshInstance3D? _leftSwordRim;
    private MeshInstance3D? _rightSwordRim;

    private MeshInstance3D? _slashDarkA;
    private MeshInstance3D? _slashDarkB;
    private StandardMaterial3D? _slashDarkMatA;
    private StandardMaterial3D? _slashDarkMatB;
    private MeshInstance3D? _slashScarletA;
    private MeshInstance3D? _slashScarletB;

    private MeshInstance3D? _snapShockRing;
    private StandardMaterial3D? _snapShockMat;
    private CpuParticles3D? _driftingSparks;
    private OmniLight3D? _theaterLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        _forwardDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _rightDir = VfxKit.HorizontalPerpendicular(_forwardDir);
        _aoeRadius = ComputeAoeRadius();

        SetupShadowInkVortex();
        SetupFlankingShadowSwords();
        SetupScissorSlashes();
        SetupTheaterThreads();
        SetupImpactAndAtmosphere();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.34f, -2.4f);

        // Haunting dark-shadow ink eruption (mix-blended deep indigo-black)
        CpuParticles3D shadowInkBurst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.95f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.78f * _scale,
            startColor: new Color(0.05f, 0.03f, 0.10f, 0.88f),
            endColor: new Color(0.02f, 0.01f, 0.05f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 175.0f,
            starSprite: false,
            additive: false);
        shadowInkBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(shadowInkBurst);

        // Rose-crimson petal & thread-snap spark eruption
        CpuParticles3D petalBurst = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 1.15f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: new Color(1.00f, 0.42f, 0.56f, 0.95f),
            endColor: new Color(0.82f, 0.06f, 0.20f, 0.0f),
            gravity: new Vector3(0.0f, -1.35f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        petalBurst.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(petalBurst);

        // Secondary rose-petal puffs across AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tilePetals = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.85f,
                speedMin: 1.2f * _scale,
                speedMax: 3.0f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: new Color(0.98f, 0.30f, 0.46f, 0.9f),
                endColor: new Color(0.55f, 0.02f, 0.14f, 0.0f),
                gravity: new Vector3(0.0f, -0.9f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tilePetals.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(tilePetals);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateShadowInkVortex(t);
        UpdateFlankingShadowSwords(t);
        UpdateScissorSlashes(t);
        UpdateTheaterThreads(t);
        UpdateImpactAndAtmosphere(t);
    }

    private float ComputeAoeRadius()
    {
        float maxDist = 2.6f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            float d = Context.TargetPos.DistanceTo(points[i]);
            if (d + 1.1f * _scale > maxDist)
            {
                maxDist = d + 1.1f * _scale;
            }
        }

        return Mathf.Min(maxDist, 5.4f * _scale);
    }

    private void SetupShadowInkVortex()
    {
        _mainInkVortex = VfxPrimitives.CreateGroundMark(
            _aoeRadius * 1.15f,
            ShadowInkVortexPalette,
            patternType: 5,
            emission: 1.65f);
        _mainInkVortex.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        VfxPrimitives.SetShaderParam(_mainInkVortex, "noise_scale", 5.5f);
        VfxPrimitives.SetShaderParam(_mainInkVortex, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_mainInkVortex, "fade", 1.0f);
        AddChild(_mainInkVortex);

        _aoeInkMarks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.08f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                1.05f * _scale,
                ShadowInkVortexPalette,
                patternType: 5,
                emission: 1.45f);
            mark.Position = points[i] + new Vector3(0.0f, 0.043f + i * 0.001f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _aoeInkMarks.Add(mark);
        }
    }

    private void SetupFlankingShadowSwords()
    {
        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(1.9f * _scale, 0.22f * _scale);
        Material swordCoreMat = VfxPrimitives.CreateCrystalMaterial(ShadowSwordPalette, alpha: 0.96f, emission: 1.55f);
        if (swordCoreMat is ShaderMaterial swordSm)
        {
            swordSm.SetShaderParameter("tip_glow", 0.7f);
            swordSm.SetShaderParameter("metallic_val", 0.6f);
            swordSm.SetShaderParameter("roughness_val", 0.18f);
        }

        Material swordRimMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.92f, 0.08f, 0.22f, 0.36f),
            emissionEnergy: 1.45f,
            additive: true,
            unshaded: true);
        if (swordRimMat is StandardMaterial3D rimStd)
        {
            rimStd.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        }

        _leftSwordCore = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = swordCoreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        _leftSwordRim = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = swordRimMat,
            Scale = new Vector3(1.14f, 1.02f, 1.22f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _leftSwordCore.AddChild(_leftSwordRim);
        AddChild(_leftSwordCore);

        _rightSwordCore = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = swordCoreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        _rightSwordRim = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = swordRimMat,
            Scale = new Vector3(1.14f, 1.02f, 1.22f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _rightSwordCore.AddChild(_rightSwordRim);
        AddChild(_rightSwordCore);
    }

    private void SetupScissorSlashes()
    {
        float slashR = 2.05f * _scale;
        float slashThick = 0.72f * _scale;

        // Obsidian mix-blended crescent underlayers for stark black-and-scarlet anime contrast
        _slashDarkA = CreateDarkCrescentOverlay(slashR * 0.98f, 165.0f, slashThick * 1.15f, out _slashDarkMatA);
        _slashDarkA.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashDarkA.Visible = false;
        AddChild(_slashDarkA);

        _slashDarkB = CreateDarkCrescentOverlay(slashR * 1.02f, 165.0f, slashThick * 1.15f, out _slashDarkMatB);
        _slashDarkB.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashDarkB.Visible = false;
        AddChild(_slashDarkB);

        // Twin scarlet-rose theatrical crescent slash arcs
        _slashScarletA = VfxPrimitives.CreateSlashArc(slashR, 165.0f, slashThick, RoseSlashPalette, emission: 1.85f);
        _slashScarletA.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashScarletA.Visible = false;
        AddChild(_slashScarletA);

        _slashScarletB = VfxPrimitives.CreateSlashArc(slashR * 1.04f, 165.0f, slashThick, RoseSlashPalette, emission: 1.75f);
        _slashScarletB.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashScarletB.Visible = false;
        AddChild(_slashScarletB);
    }

    private MeshInstance3D CreateDarkCrescentOverlay(
        float radius,
        float arcAngleDeg,
        float thickness,
        out StandardMaterial3D material)
    {
        MeshInstance3D baseMesh = VfxPrimitives.CreateSlashArc(radius, arcAngleDeg, thickness, RoseSlashPalette, emission: 1.0f);
        material = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.03f, 0.02f, 0.07f, 0.92f),
            emissionEnergy: 0.25f,
            additive: false,
            unshaded: true);
        material.VertexColorUseAsAlbedo = true;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        baseMesh.MaterialOverride = material;
        return baseMesh;
    }

    private void SetupTheaterThreads()
    {
        _threads.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        float spanR = Mathf.Max(2.35f * _scale, _aoeRadius * 0.92f);

        for (int i = 0; i < ThreadCount; i++)
        {
            float baseAngle = (i / (float)ThreadCount) * Mathf.Pi + 0.22f * i;
            float oppositeAngle = baseAngle + Mathf.Pi + (VfxKit.Hash(i, 19, 3) - 0.5f) * 0.42f;

            Vector3 dirA = new(Mathf.Cos(baseAngle), 0.0f, Mathf.Sin(baseAngle));
            Vector3 dirB = new(Mathf.Cos(oppositeAngle), 0.0f, Mathf.Sin(oppositeAngle));

            Vector3 anchorA = Context.TargetPos + dirA * spanR;
            Vector3 anchorB = Context.TargetPos + dirB * spanR;

            if (points.Count > 1)
            {
                Vector3 tileAnchor = points[i % points.Count];
                anchorA = anchorA.Lerp(tileAnchor, 0.38f);
            }

            float hA = (0.38f + 0.95f * VfxKit.Hash(i, 5, 11)) * _scale;
            float hB = (0.55f + 1.15f * VfxKit.Hash(i, 17, 23)) * _scale;

            Vector3 start = new(anchorA.X, Context.TargetPos.Y + hA, anchorA.Z);
            Vector3 end = new(anchorB.X, Context.TargetPos.Y + hB, anchorB.Z);

            Vector3 chord = (end - start).Normalized();
            Vector3 bowPerp = VfxKit.HorizontalPerpendicular(chord);
            float bowMag = (0.28f + 0.25f * VfxKit.Hash(i, 31, 7)) * _scale * (i % 2 == 0 ? 1.0f : -1.0f);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(ScarletThreadPalette, emission: 1.90f, jitterAmp: 0.015f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.5f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.05f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _threads.Add(new ThreadSpec
            {
                Ribbon = ribbon,
                StartPos = start,
                EndPos = end,
                BowOffset = bowPerp * bowMag + Vector3.Up * (0.14f * _scale),
                WeaveDelay = 0.04f * i,
                PhaseSeed = i * 1.73f
            });
        }
    }

    private void SetupImpactAndAtmosphere()
    {
        _snapShockRing = VfxPrimitives.CreateShockRing(0.55f * _scale, 1.05f * _scale, ScarletThreadPalette, emission: 1.75f);
        _snapShockRing.Position = Context.TargetPos + Vector3.Up * (0.16f * _scale);
        _snapShockRing.Visible = false;
        _snapShockMat = _snapShockRing.MaterialOverride as StandardMaterial3D;
        AddChild(_snapShockRing);

        _driftingSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.90f,
            speedMin: 0.45f * _scale,
            speedMax: 1.45f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: new Color(1.00f, 0.36f, 0.48f, 0.92f),
            endColor: new Color(0.84f, 0.06f, 0.20f, 0.0f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _driftingSparks.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        _driftingSparks.Emitting = false;
        AddChild(_driftingSparks);

        _theaterLight = VfxPrimitives.CreateDynamicLight(ScarletThreadPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _theaterLight.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
        AddChild(_theaterLight);
    }

    private void UpdateShadowInkVortex(float t)
    {
        float spreadProgress = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.62f));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.80f, Duration, t);

        if (_mainInkVortex is not null)
        {
            _mainInkVortex.Visible = fadeOut > 0.01f;
            _mainInkVortex.Rotation = new Vector3(0.0f, t * 0.45f, 0.0f);
            VfxPrimitives.SetShaderParam(_mainInkVortex, "progress", spreadProgress);
            VfxPrimitives.SetShaderParam(_mainInkVortex, "fade", fadeOut);
        }

        for (int i = 0; i < _aoeInkMarks.Count; i++)
        {
            float tileProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f - i * 0.04f) / 0.45f));
            _aoeInkMarks[i].Visible = tileProg > 0.01f && fadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_aoeInkMarks[i], "progress", tileProg);
            VfxPrimitives.SetShaderParam(_aoeInkMarks[i], "fade", fadeOut * 0.85f);
        }
    }

    private void UpdateFlankingShadowSwords(float t)
    {
        if (_leftSwordCore is null || _rightSwordCore is null)
        {
            return;
        }

        float vis = VfxKit.Span(t, 0.05f, 1.70f, 0.18f);
        if (vis <= 0.005f)
        {
            _leftSwordCore.Visible = false;
            _rightSwordCore.Visible = false;
            return;
        }

        _leftSwordCore.Visible = true;
        _rightSwordCore.Visible = true;

        float emerge = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.48f));
        float scissorU = VfxKit.EaseInOutSine(VfxKit.Clamp01((t - Phase2Start) / (ImpactTime - Phase2Start + 0.08f)));
        float recoilU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (ImpactTime + 0.06f)) / 0.52f));

        float yawBase = Mathf.Atan2(_forwardDir.X, _forwardDir.Z);

        // Left sword rises from flank, sweeps inward across TargetPos in a curved theatrical arc
        Vector3 leftFlank = Context.TargetPos - _rightDir * (1.55f * _scale) - _forwardDir * (0.45f * _scale) + Vector3.Up * ((0.15f + 0.45f * emerge) * _scale);
        Vector3 leftSweepEnd = Context.TargetPos + _rightDir * (1.25f * _scale) + _forwardDir * (0.75f * _scale) + Vector3.Up * (0.75f * _scale);
        Vector3 leftPos = leftFlank.Lerp(leftSweepEnd, scissorU) + _rightDir * (0.55f * recoilU * _scale);
        leftPos.Y += Mathf.Sin(scissorU * Mathf.Pi) * (0.42f * _scale);

        _leftSwordCore.Position = leftPos;
        _leftSwordCore.Scale = Vector3.One * (0.65f + 0.35f * emerge) * vis;
        _leftSwordCore.Rotation = new Vector3(
            Mathf.Lerp(-0.32f, 0.92f, scissorU),
            yawBase + Mathf.Lerp(0.45f, -1.45f, scissorU),
            Mathf.Lerp(0.48f, -1.10f, scissorU));

        // Right sword mirrors on the opposite flank and scissors through
        Vector3 rightFlank = Context.TargetPos + _rightDir * (1.55f * _scale) - _forwardDir * (0.45f * _scale) + Vector3.Up * ((0.15f + 0.45f * emerge) * _scale);
        Vector3 rightSweepEnd = Context.TargetPos - _rightDir * (1.25f * _scale) + _forwardDir * (0.75f * _scale) + Vector3.Up * (0.75f * _scale);
        Vector3 rightPos = rightFlank.Lerp(rightSweepEnd, scissorU) - _rightDir * (0.55f * recoilU * _scale);
        rightPos.Y += Mathf.Sin(scissorU * Mathf.Pi) * (0.42f * _scale);

        _rightSwordCore.Position = rightPos;
        _rightSwordCore.Scale = Vector3.One * (0.65f + 0.35f * emerge) * vis;
        _rightSwordCore.Rotation = new Vector3(
            Mathf.Lerp(-0.32f, 0.92f, scissorU),
            yawBase + Mathf.Lerp(-0.45f, 1.45f, scissorU),
            Mathf.Lerp(-0.48f, 1.10f, scissorU));
    }

    private void UpdateScissorSlashes(float t)
    {
        float slashAProgress = VfxKit.Clamp01((t - 0.68f) / 0.42f);
        float slashBProgress = VfxKit.Clamp01((t - 0.74f) / 0.42f);
        float fadeA = VfxKit.Span(t, 0.68f, 1.46f, 0.16f);
        float fadeB = VfxKit.Span(t, 0.74f, 1.52f, 0.16f);
        float yawBase = Mathf.Atan2(_forwardDir.X, _forwardDir.Z);

        UpdateSingleSlashPair(_slashDarkA, _slashDarkMatA, _slashScarletA, slashAProgress, fadeA, yawBase + 0.25f, 0.54f, 0.34f);
        UpdateSingleSlashPair(_slashDarkB, _slashDarkMatB, _slashScarletB, slashBProgress, fadeB, yawBase - 0.25f, -0.54f, -0.34f);
    }

    private void UpdateSingleSlashPair(
        MeshInstance3D? darkArc,
        StandardMaterial3D? darkMat,
        MeshInstance3D? scarletArc,
        float progress,
        float fade,
        float yaw,
        float tiltZ,
        float tiltX)
    {
        bool visible = progress > 0.01f && fade > 0.01f;
        if (darkArc is not null)
        {
            darkArc.Visible = visible;
            if (visible)
            {
                float arcScale = 0.85f + 0.28f * VfxKit.EaseOutCubic(progress);
                darkArc.Scale = Vector3.One * arcScale;
                darkArc.Rotation = new Vector3(tiltX, yaw + (progress - 0.5f) * 0.65f, tiltZ);
                if (darkMat is not null)
                {
                    darkMat.AlbedoColor = new Color(0.03f, 0.02f, 0.07f, 0.88f * fade);
                }
            }
        }

        if (scarletArc is not null)
        {
            scarletArc.Visible = visible;
            if (visible)
            {
                float arcScale = 0.85f + 0.28f * VfxKit.EaseOutCubic(progress);
                scarletArc.Scale = Vector3.One * arcScale;
                scarletArc.Rotation = new Vector3(tiltX, yaw + (progress - 0.5f) * 0.65f, tiltZ);
                VfxPrimitives.SetShaderParam(scarletArc, "progress", progress);
                VfxPrimitives.SetShaderParam(scarletArc, "alpha_scale", fade);
            }
        }
    }

    private void UpdateTheaterThreads(float t)
    {
        for (int i = 0; i < _threads.Count; i++)
        {
            ThreadSpec spec = _threads[i];
            float weaveStart = 0.52f + spec.WeaveDelay;
            if (t < weaveStart || t > Phase3Start + 0.12f)
            {
                spec.Ribbon.Visible = false;
                continue;
            }

            spec.Ribbon.Visible = true;

            if (t < ImpactTime)
            {
                // Phase 2 pre-snap: thread shoots tautly across the AoE and vibrates with mounting tension
                float weaveU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - weaveStart) / 0.30f));
                float tension = VfxKit.Clamp01((t - 0.78f) / (ImpactTime - 0.78f));
                float vibeAmp = tension * 0.06f * _scale;
                Vector3 currentEnd = spec.StartPos.Lerp(spec.EndPos, weaveU);

                for (int s = 0; s < ThreadSamples; s++)
                {
                    float u = s / (float)(ThreadSamples - 1);
                    float arch = Mathf.Sin(u * Mathf.Pi);
                    float bowFactor = (1.0f - 0.72f * tension) * arch;
                    float wave = Mathf.Sin(u * 14.0f + t * 38.0f + spec.PhaseSeed) * arch * vibeAmp;
                    _threadBuffer[s] = spec.StartPos.Lerp(currentEnd, u)
                        + spec.BowOffset * bowFactor
                        + Vector3.Up * wave;
                }

                float w = (0.042f + 0.014f * tension) * _scale;
                VfxPrimitives.SetShaderParam(spec.Ribbon, "jitter_amp", 0.015f + 0.055f * tension);
                VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", VfxKit.Clamp01(weaveU * 1.15f));
                VfxPrimitives.UpdateRibbon(spec.Ribbon, _threadBuffer, w, w * 0.85f);
            }
            else
            {
                // Post-snap (1.05s-1.85s): thread severs and whips violently toward its anchor, dissolving into sparks
                float snapAge = t - ImpactTime;
                float snapU = VfxKit.Clamp01(snapAge / (Phase3Start - ImpactTime));
                float recoilFade = 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, snapU);
                float retract = VfxKit.EaseOutCubic(snapU) * 0.72f;
                Vector3 snappedTip = spec.EndPos.Lerp(spec.StartPos, retract);

                for (int s = 0; s < ThreadSamples; s++)
                {
                    float u = s / (float)(ThreadSamples - 1);
                    float whip = Mathf.Sin(u * Mathf.Pi * 1.5f - snapAge * 24.0f + spec.PhaseSeed)
                        * Mathf.Exp(-snapAge * 3.2f)
                        * u * 0.42f * _scale;
                    _threadBuffer[s] = spec.StartPos.Lerp(snappedTip, u)
                        + spec.BowOffset * (whip / Mathf.Max(0.05f, spec.BowOffset.Length()))
                        + Vector3.Up * (whip * 0.45f);
                }

                float w = Mathf.Lerp(0.05f, 0.008f, snapU) * _scale;
                VfxPrimitives.SetShaderParam(spec.Ribbon, "jitter_amp", 0.14f * (1.0f - snapU));
                VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", recoilFade);
                VfxPrimitives.UpdateRibbon(spec.Ribbon, _threadBuffer, w, w * 0.45f);
            }
        }
    }

    private void UpdateImpactAndAtmosphere(float t)
    {
        if (_snapShockRing is not null)
        {
            float ringU = VfxKit.Clamp01((t - ImpactTime) / 0.58f);
            bool ringActive = t >= ImpactTime && ringU < 1.0f;
            _snapShockRing.Visible = ringActive;
            if (ringActive)
            {
                float ringScale = Mathf.Lerp(0.45f, _aoeRadius * 1.15f, VfxKit.EaseOutCubic(ringU));
                _snapShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                if (_snapShockMat is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.25f, 1.0f, ringU);
                    _snapShockMat.AlbedoColor = new Color(ScarletThreadPalette.Primary.R, ScarletThreadPalette.Primary.G, ScarletThreadPalette.Primary.B, a);
                    _snapShockMat.EmissionEnergyMultiplier = 1.75f * a;
                }
            }
        }

        if (_driftingSparks is not null)
        {
            _driftingSparks.Emitting = t >= ImpactTime && t < Duration - 0.30f;
        }

        if (_theaterLight is not null)
        {
            float preGlow = VfxKit.Span(t, 0.05f, 1.05f, 0.25f) * 1.35f;
            float snapFlash = VfxKit.Bell(t - ImpactTime, 0.04f, 0.45f) * 2.6f;
            float afterGlow = VfxKit.Span(t, 1.05f, Duration, 0.35f) * 0.9f;
            _theaterLight.LightEnergy = preGlow + snapFlash + afterGlow;
        }
    }
}
