using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Urahara Shikai VFX — Benihime (Crimson Blood-Mist Shield &amp; Razor Web):
/// Phase 1 (0.0-0.60s): a deep ruby-crimson translucent hexagonal barrier dome flickers to
/// life in front of CasterPos, firing 8 razor-crisp glowing scarlet energy threads toward
/// TargetPos.
/// Phase 2 (0.60-1.75s): the 8 crimson threads weave into a tight glowing geometric blood-net
/// sphere/cage surrounding TargetPos and affected tiles, tightening rapidly and detonating at
/// 0.95s with crossed crimson slash arcs (backed by dark-crimson mix-blend arcs), billowing
/// ruby-charcoal mist plumes, and a 6-point scarlet ground rune seal.
/// Phase 3 (1.75-2.40s): net threads snap and fade into rising crimson ash embers.
/// </summary>
[VfxSpell("benihime_crimson")]
public sealed partial class BenihimeCrimsonVfx : VfxBaseEffect
{
    private const int ThreadCount = 8;
    private const int ThreadSamples = 16;
    private const int SlashPairCount = 4;
    private const int MistPlumeCount = 8;

    private const float Phase2Start = 0.60f;
    private const float Phase3Start = 1.75f;

    private static readonly Color DarkCrimsonCore = new(0.08f, 0.01f, 0.025f, 1.0f);
    private static readonly Color RubyMistBody = new(0.14f, 0.02f, 0.045f, 1.0f);
    private static readonly Color RubyMistRim = new(0.90f, 0.10f, 0.22f, 1.0f);

    // Rich ruby-crimson (#E61A38 / #7A0A1E)
    private static readonly VfxPalette BloodShieldPalette = new(
        Core: new Color(1.00f, 0.72f, 0.76f, 1.0f),
        Primary: new Color(0.902f, 0.102f, 0.220f, 1.0f),
        Secondary: new Color(0.478f, 0.039f, 0.118f, 1.0f),
        DarkAccent: new Color(0.10f, 0.01f, 0.03f, 1.0f),
        LightColor: new Color(0.95f, 0.20f, 0.30f, 1.0f));

    private static readonly VfxPalette ScarletThreadPalette = new(
        Core: new Color(1.00f, 0.80f, 0.82f, 1.0f),
        Primary: new Color(0.94f, 0.12f, 0.24f, 1.0f),
        Secondary: new Color(0.55f, 0.04f, 0.14f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.02f, 1.0f),
        LightColor: new Color(0.98f, 0.22f, 0.32f, 1.0f));

    private sealed class ThreadSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 ShieldOffset { get; init; }
        public required float CageInclination { get; init; }
        public required float CageAzimuth { get; init; }
        public required Vector3 TargetAnchor { get; init; }
        public required float Delay { get; init; }
        public required float SnapSpeed { get; init; }
    }

    private sealed class SlashPairSpec
    {
        public required MeshInstance3D DarkCore { get; init; }
        public required StandardMaterial3D DarkMat { get; init; }
        public required MeshInstance3D CrimsonGlow { get; init; }
        public required Basis Orientation { get; init; }
        public required Vector3 Offset { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class MistPlumeSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float BaseHeight { get; init; }
        public required float BaseScale { get; init; }
        public required float Phase { get; init; }
    }

    private readonly List<ThreadSpec> _threads = new();
    private readonly List<SlashPairSpec> _slashes = new();
    private readonly List<MistPlumeSpec> _mistPlumes = new();
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly Vector3[] _threadBuffer = new Vector3[ThreadSamples];

    private float _scale;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _shieldPos;

    private MeshInstance3D? _shieldDome;
    private MeshInstance3D? _shieldRimRing;
    private MeshInstance3D? _scarletSeal;
    private MeshInstance3D? _detonationRing;
    private MeshInstance3D? _cageCorePulse;

    private CpuParticles3D? _crimsonAshParticles;
    private CpuParticles3D? _crimsonEmberSparks;
    private OmniLight3D? _shieldLight;
    private OmniLight3D? _crimsonLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.40f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 0.04f ? flatDiff.Normalized() : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);
        _shieldPos = Context.CasterPos + _forward * (0.90f * _scale) + Vector3.Up * (1.18f * _scale);

        SetupPhase1ShieldAndThreads();
        SetupPhase2SlashesAndSeal();
        SetupMistParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.30f, -2.2f);

        // Razor scarlet sparks from the blood-net detonation
        CpuParticles3D scarletSparks = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.78f,
            speedMin: 2.6f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: ScarletThreadPalette.Core,
            endColor: BloodShieldPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        scarletSparks.Position = Context.TargetPos + Vector3.Up * (1.10f * _scale);
        AddChild(scarletSparks);

        // Billowing ruby-charcoal blood mist burst (mix-blended, additive: false)
        CpuParticles3D mistBurst = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.88f,
            speedMin: 1.5f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.50f * _scale,
            startColor: new Color(0.16f, 0.02f, 0.05f, 0.86f),
            endColor: new Color(0.54f, 0.04f, 0.10f, 0.0f),
            gravity: new Vector3(0.0f, 0.75f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(mistBurst);
        mistBurst.Position = Context.TargetPos + Vector3.Up * (0.70f * _scale);
        AddChild(mistBurst);

        // Secondary AoE tile bursts
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.58f,
                speedMin: 1.4f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: BloodShieldPalette.Primary,
                endColor: BloodShieldPalette.Secondary,
                gravity: new Vector3(0.0f, -1.5f, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateShieldDome(t);
        UpdateBloodThreadsAndCage(t);
        UpdateSlashesAndSeal(t);
        UpdateMistParticlesAndLights(t);
    }

    private void SetupPhase1ShieldAndThreads()
    {
        // Ruby-crimson translucent hexagonal barrier dome in front of CasterPos
        _shieldDome = VfxPrimitives.CreateShieldDome(1.25f * _scale, BloodShieldPalette, hexScale: 8.0f, emission: 1.70f);
        if (_shieldDome.MaterialOverride is Material domeMat)
        {
            domeMat.RenderPriority = 1;
        }
        float yaw = Mathf.Atan2(_forward.X, -_forward.Z);
        _shieldDome.Position = _shieldPos;
        _shieldDome.Rotation = new Vector3(0.0f, yaw, 0.0f);
        _shieldDome.Scale = new Vector3(1.05f, 1.0f, 0.62f);
        _shieldDome.Visible = false;
        AddChild(_shieldDome);

        _shieldRimRing = VfxPrimitives.CreateTorusRing(1.22f * _scale, 0.036f * _scale, ScarletThreadPalette, emission: 1.65f);
        _shieldRimRing.Position = _shieldPos;
        _shieldRimRing.Rotation = new Vector3(Mathf.Pi * 0.5f, yaw, 0.0f);
        _shieldRimRing.Visible = false;
        AddChild(_shieldRimRing);

        // 8 razor-crisp glowing scarlet energy threads firing toward TargetPos and GetImpactPoints()
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        _threads.Clear();
        for (int i = 0; i < ThreadCount; i++)
        {
            float rimAngle = (i / (float)ThreadCount) * Mathf.Tau;
            Vector3 shieldOffset = (_right * Mathf.Cos(rimAngle) + Vector3.Up * Mathf.Sin(rimAngle)) * (1.05f * _scale);

            MeshInstance3D threadNode = VfxPrimitives.CreateDynamicRibbon(ScarletThreadPalette, emission: 1.80f, jitterAmp: 0.045f);
            if (threadNode.MaterialOverride is Material threadMat)
            {
                threadMat.RenderPriority = 1;
            }
            VfxPrimitives.SetShaderParam(threadNode, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(threadNode, "scroll_speed", 6.5f);
            VfxPrimitives.SetShaderParam(threadNode, "fade_ends", 0.06f);
            threadNode.Visible = false;
            AddChild(threadNode);

            Vector3 anchor = impactPoints[i % impactPoints.Count];
            // Keep majority focused on TargetPos blood-net cage while outlying threads lace affected tiles
            if (i < 5 || impactPoints.Count <= 1)
            {
                anchor = Context.TargetPos;
            }

            _threads.Add(new ThreadSpec
            {
                Node = threadNode,
                ShieldOffset = shieldOffset,
                CageInclination = Mathf.DegToRad(-55.0f + 110.0f * (i / (float)(ThreadCount - 1))),
                CageAzimuth = rimAngle,
                TargetAnchor = anchor,
                Delay = 0.14f + i * 0.032f,
                SnapSpeed = 1.1f + 0.45f * VfxKit.Hash(i, 19, 37)
            });
        }
    }

    private void SetupPhase2SlashesAndSeal()
    {
        // Scarlet ground rune seal (starPoints = 6)
        _scarletSeal = VfxPrimitives.CreateRuneSeal(2.65f * _scale, BloodShieldPalette, starPoints: 6, spinSpeed: 1.15f, emission: 1.80f);
        _scarletSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.058f, 0.0f);
        VfxPrimitives.SetShaderParam(_scarletSeal, "progress", 0.0f);
        _scarletSeal.Visible = false;
        AddChild(_scarletSeal);

        _detonationRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.92f * _scale, ScarletThreadPalette, emission: 1.75f);
        _detonationRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _detonationRing.Visible = false;
        AddChild(_detonationRing);

        _cageCorePulse = VfxPrimitives.CreateEnergySphere(0.75f * _scale, BloodShieldPalette, emission: 1.65f, displaceAmp: 0.06f);
        if (_cageCorePulse.MaterialOverride is Material pulseMat)
        {
            pulseMat.RenderPriority = 1;
        }
        VfxPrimitives.SetShaderParam(_cageCorePulse, "hollow_center", 0.88f);
        _cageCorePulse.Position = Context.TargetPos + Vector3.Up * (1.15f * _scale);
        _cageCorePulse.Visible = false;
        AddChild(_cageCorePulse);

        // Crossed crimson CreateSlashArc bursts backed by dark-crimson mix-blend arcs
        _slashes.Clear();
        (float tiltX, float tiltY, float tiltZ, Vector3 off)[] slashConfigs =
        {
            (0.42f, 0.30f, 0.58f, new Vector3(0.0f, 1.25f, 0.0f)),
            (-0.48f, -1.10f, -0.52f, new Vector3(0.0f, 1.35f, 0.0f)),
            (0.18f, 1.85f, 0.95f, new Vector3(0.0f, 1.05f, 0.0f)),
            (-0.26f, 2.75f, -0.82f, new Vector3(0.0f, 1.45f, 0.0f))
        };

        for (int i = 0; i < SlashPairCount; i++)
        {
            (float tx, float ty, float tz, Vector3 off) = slashConfigs[i];
            Basis rot = Basis.FromEuler(new Vector3(tx, ty, tz));

            StandardMaterial3D darkMat = VfxPrimitives.CreateDarkCoreMaterial(DarkCrimsonCore, BloodShieldPalette.Primary, alpha: 0.94f);
            darkMat.RenderPriority = 2;
            darkMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            MeshInstance3D darkCore = VfxPrimitives.CreateSlashArc(
                radius: (1.72f + i * 0.08f) * _scale,
                arcAngleDeg: 170.0f,
                thickness: 0.42f * _scale,
                palette: BloodShieldPalette,
                emission: 0.0f);
            darkCore.MaterialOverride = darkMat;
            darkCore.Transform = new Transform3D(rot, Context.TargetPos + off * _scale);
            darkCore.Visible = false;
            AddChild(darkCore);

            MeshInstance3D crimsonGlow = VfxPrimitives.CreateSlashArc(
                radius: (1.76f + i * 0.08f) * _scale,
                arcAngleDeg: 185.0f,
                thickness: 0.66f * _scale,
                palette: ScarletThreadPalette,
                emission: 1.75f);
            if (crimsonGlow.MaterialOverride is Material glowMat)
            {
                glowMat.RenderPriority = 1;
            }
            VfxPrimitives.SetShaderParam(crimsonGlow, "trail_length", 0.68f);
            crimsonGlow.Transform = new Transform3D(rot, Context.TargetPos + off * _scale);
            crimsonGlow.Visible = false;
            AddChild(crimsonGlow);

            _slashes.Add(new SlashPairSpec
            {
                DarkCore = darkCore,
                DarkMat = darkMat,
                CrimsonGlow = crimsonGlow,
                Orientation = rot,
                Offset = off * _scale,
                Delay = ImpactTime - 0.04f + i * 0.048f
            });
        }

        // Secondary AoE shock rings
        _aoeRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (impactPoints[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.60f * _scale, BloodShieldPalette, emission: 1.65f);
            ring.Position = impactPoints[i] + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }
    }

    private void SetupMistParticlesAndLights()
    {
        // Billowing ruby-charcoal mist plumes (CreateSmokePuffMaterial, mix-blended)
        _mistPlumes.Clear();
        for (int i = 0; i < MistPlumeCount; i++)
        {
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(RubyMistBody, RubyMistRim * 0.65f, alpha: 0.84f);
            SphereMesh sphere = new()
            {
                Radius = 0.54f * _scale,
                Height = 0.94f * _scale,
                RadialSegments = 14,
                Rings = 10
            };

            MeshInstance3D puff = new()
            {
                Mesh = sphere,
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _mistPlumes.Add(new MistPlumeSpec
            {
                Node = puff,
                Material = puffMat,
                BaseAngle = (i / (float)MistPlumeCount) * Mathf.Tau + 0.25f,
                Radius = Mathf.Lerp(0.65f, 2.05f, VfxKit.Hash(i, 17, 43)) * _scale,
                BaseHeight = Mathf.Lerp(0.32f, 1.45f, VfxKit.Hash(i, 29, 59)) * _scale,
                BaseScale = Mathf.Lerp(0.85f, 1.35f, VfxKit.Hash(i, 53, 71)),
                Phase = VfxKit.Hash(i, 61, 83) * Mathf.Tau
            });
        }

        // Rising crimson ash particles (mix-blended smoke texture, additive: false)
        _crimsonAshParticles = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.92f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.14f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: new Color(0.16f, 0.02f, 0.05f, 0.85f),
            endColor: new Color(0.68f, 0.06f, 0.14f, 0.0f),
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 75.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_crimsonAshParticles);
        _crimsonAshParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _crimsonAshParticles.EmissionRingRadius = 1.85f * _scale;
        _crimsonAshParticles.EmissionRingInnerRadius = 0.35f * _scale;
        _crimsonAshParticles.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        _crimsonAshParticles.Emitting = false;
        AddChild(_crimsonAshParticles);

        _crimsonEmberSparks = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.85f,
            speedMin: 0.5f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: ScarletThreadPalette.Core,
            endColor: BloodShieldPalette.Primary,
            gravity: new Vector3(0.0f, 1.55f, 0.0f),
            direction: Vector3.Up,
            spread: 95.0f,
            starSprite: true,
            additive: true);
        _crimsonEmberSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _crimsonEmberSparks.EmissionRingRadius = 1.9f * _scale;
        _crimsonEmberSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _crimsonEmberSparks.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        _crimsonEmberSparks.Emitting = false;
        AddChild(_crimsonEmberSparks);

        _shieldLight = VfxPrimitives.CreateDynamicLight(BloodShieldPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _shieldLight.Position = _shieldPos;
        AddChild(_shieldLight);

        _crimsonLight = VfxPrimitives.CreateDynamicLight(ScarletThreadPalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _crimsonLight.Position = Context.TargetPos + Vector3.Up * (1.4f * _scale);
        AddChild(_crimsonLight);
    }

    private void UpdateShieldDome(float t)
    {
        if (_shieldDome is null || _shieldRimRing is null)
        {
            return;
        }

        float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
        float exit = 1.0f - VfxKit.SmoothStep(0.68f, 1.08f, t);
        float flicker = 0.72f + 0.28f * VfxKit.Flicker(t, 22.0f);
        bool visible = t <= 1.10f && exit > 0.01f;

        _shieldDome.Visible = visible;
        _shieldRimRing.Visible = visible;
        if (!visible)
        {
            return;
        }

        _shieldDome.Scale = new Vector3(1.05f * enter, enter, 0.62f * enter);
        VfxPrimitives.SetShaderParam(_shieldDome, "alpha_scale", 0.72f * exit * flicker);
        VfxPrimitives.SetShaderParam(_shieldDome, "dissolve", (1.0f - exit) * 0.90f);

        _shieldRimRing.Scale = new Vector3(enter, 1.0f, enter);
        if (_shieldRimRing.MaterialOverride is StandardMaterial3D rimMat)
        {
            float rimAlpha = exit * flicker;
            rimMat.AlbedoColor = new Color(ScarletThreadPalette.Primary.R, ScarletThreadPalette.Primary.G, ScarletThreadPalette.Primary.B, rimAlpha);
            rimMat.EmissionEnergyMultiplier = 1.65f * rimAlpha;
        }
    }

    private void UpdateBloodThreadsAndCage(float t)
    {
        float cageFadeOut = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration - 0.12f, t);
        float snapU = VfxKit.SmoothStep(Phase3Start, Phase3Start + 0.45f, t);
        float weaveBlend = VfxKit.SmoothStep(Phase2Start - 0.08f, Phase2Start + 0.16f, t);
        float tightenU = VfxKit.Clamp01((t - Phase2Start) / (ImpactTime - Phase2Start));
        float cageRadius = Mathf.Lerp(2.15f, 0.98f, VfxKit.EaseInCubic(tightenU)) * _scale;
        if (t > ImpactTime)
        {
            float recoil = VfxKit.Bell(t - ImpactTime, 0.06f, 0.22f) * 0.35f * _scale;
            cageRadius += recoil + snapU * 1.15f * _scale;
        }

        Vector3 cageCenter = Context.TargetPos + Vector3.Up * (1.18f * _scale);

        for (int i = 0; i < _threads.Count; i++)
        {
            ThreadSpec spec = _threads[i];
            if (t < spec.Delay || cageFadeOut <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float launchU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - spec.Delay) / 0.34f));
            Vector3 startOrigin = _shieldPos + spec.ShieldOffset;
            Vector3 targetSurface = spec.TargetAnchor + Vector3.Up * (1.15f * _scale);

            // Build geodesic ring/arc wrapping around cageCenter (or TargetAnchor for AoE tiles)
            Vector3 hoopCenter = Context.TargetPos.Lerp(spec.TargetAnchor, 0.5f) + Vector3.Up * (1.15f * _scale);
            if (spec.TargetAnchor.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                hoopCenter = cageCenter;
            }

            float rotSpeed = t * (i % 2 == 0 ? 1.85f : -1.65f);
            Basis hoopBasis = Basis.FromEuler(new Vector3(spec.CageInclination, spec.CageAzimuth + rotSpeed, 0.0f));

            for (int s = 0; s < ThreadSamples; s++)
            {
                float frac = s / (float)(ThreadSamples - 1);

                // Phase 1 flight ray from shield to target
                float rayProgress = frac * launchU;
                Vector3 rayMid = startOrigin.Lerp(targetSurface, 0.5f) + Vector3.Up * (0.45f * _scale) + spec.ShieldOffset * 0.45f;
                Vector3 rayPt = VfxKit.BezierQuad(startOrigin, rayMid, targetSurface, rayProgress);

                // Phase 2 geometric blood-net cage arc around target & affected tiles
                // In Phase 3, snap leaves a widening break gap at the ends
                float arcAngle = Mathf.Lerp(-Mathf.Pi * 0.85f, Mathf.Pi * 0.85f, frac) * (1.0f - snapU * 0.38f);
                Vector3 localCage = new(
                    Mathf.Cos(arcAngle) * cageRadius,
                    Mathf.Sin(arcAngle * 0.5f) * (0.35f * _scale),
                    Mathf.Sin(arcAngle) * cageRadius);
                Vector3 cagePt = hoopCenter + (hoopBasis * localCage);
                cagePt.Y = Mathf.Clamp(cagePt.Y, 0.14f * _scale, 3.85f * _scale);

                // Phase 3 snap outward recoil
                if (snapU > 0.0f)
                {
                    Vector3 outVec = cagePt - hoopCenter;
                    if (outVec.LengthSquared() > 1e-4f)
                    {
                        cagePt += outVec.Normalized() * (snapU * spec.SnapSpeed * 0.65f * _scale);
                    }
                }

                _threadBuffer[s] = rayPt.Lerp(cagePt, weaveBlend);
            }

            float width = 0.14f * _scale * cageFadeOut;
            VfxPrimitives.UpdateRibbon(spec.Node, _threadBuffer, width, width);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", cageFadeOut * 0.95f);
        }

        if (_cageCorePulse is not null)
        {
            float pulseAlpha = VfxKit.Span(t, Phase2Start + 0.10f, Phase3Start + 0.10f, 0.18f);
            _cageCorePulse.Visible = pulseAlpha > 0.01f;
            if (_cageCorePulse.Visible)
            {
                float s = Mathf.Lerp(1.6f, 0.85f, VfxKit.EaseInCubic(tightenU)) + 0.65f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.25f);
                _cageCorePulse.Scale = Vector3.One * s;
                VfxPrimitives.SetShaderParam(_cageCorePulse, "alpha_scale", 0.82f * pulseAlpha);
            }
        }
    }

    private void UpdateSlashesAndSeal(float t)
    {
        if (_scarletSeal is not null)
        {
            float sealIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.35f) / 0.45f));
            float sealFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);
            _scarletSeal.Visible = t >= 0.35f && sealFade > 0.01f;
            if (_scarletSeal.Visible)
            {
                VfxPrimitives.SetShaderParam(_scarletSeal, "progress", sealIn * sealFade);
                VfxPrimitives.SetShaderParam(_scarletSeal, "emission_strength", 1.80f * sealFade);
            }
        }

        for (int i = 0; i < _slashes.Count; i++)
        {
            SlashPairSpec slash = _slashes[i];
            float age = t - slash.Delay;
            if (age < 0.0f)
            {
                slash.DarkCore.Visible = false;
                slash.CrimsonGlow.Visible = false;
                continue;
            }

            float slashSpan = VfxKit.Span(t, slash.Delay, slash.Delay + 0.78f, soft: 0.14f);
            if (slashSpan <= 0.01f)
            {
                slash.DarkCore.Visible = false;
                slash.CrimsonGlow.Visible = false;
                continue;
            }

            slash.DarkCore.Visible = true;
            slash.CrimsonGlow.Visible = true;

            float sweep = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.26f));
            float scaleBoost = Mathf.Lerp(0.78f, 1.32f, sweep);
            Basis spun = slash.Orientation * new Basis(Vector3.Up, sweep * 0.45f);
            Transform3D xform = new(spun, Context.TargetPos + slash.Offset);

            slash.DarkCore.Transform = xform;
            slash.DarkCore.Scale = Vector3.One * scaleBoost;
            slash.DarkMat.AlbedoColor = new Color(DarkCrimsonCore.R, DarkCrimsonCore.G, DarkCrimsonCore.B, 0.94f * slashSpan);

            slash.CrimsonGlow.Transform = xform;
            slash.CrimsonGlow.Scale = Vector3.One * (scaleBoost * 1.03f);
            VfxPrimitives.SetShaderParam(slash.CrimsonGlow, "progress", Mathf.Lerp(0.28f, 0.94f, sweep));
            VfxPrimitives.SetShaderParam(slash.CrimsonGlow, "alpha_scale", slashSpan * 0.95f);
        }

        if (_detonationRing is not null)
        {
            float ringU = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
            float ringAlpha = t >= ImpactTime ? (1.0f - VfxKit.EaseOutQuad(ringU)) * 0.90f : 0.0f;
            _detonationRing.Visible = ringAlpha > 0.01f;
            if (_detonationRing.Visible)
            {
                float s = Mathf.Lerp(0.65f, 3.25f, VfxKit.EaseOutCubic(ringU));
                _detonationRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_detonationRing, ScarletThreadPalette.Primary, ringAlpha, 1.75f);
            }
        }

        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            float startT = ImpactTime + 0.04f + i * 0.04f;
            float u = VfxKit.Clamp01((t - startT) / 0.62f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.82f : 0.0f;
            ring.Visible = alpha > 0.01f;
            if (ring.Visible)
            {
                float s = Mathf.Lerp(0.55f, 2.15f, VfxKit.EaseOutCubic(u));
                ring.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(ring, BloodShieldPalette.Primary, alpha, 1.65f);
            }
        }
    }

    private void UpdateMistParticlesAndLights(float t)
    {
        float plumeSpan = VfxKit.Span(t, ImpactTime - 0.06f, Duration, soft: 0.28f);
        float riseU = VfxKit.Clamp01((t - (ImpactTime - 0.06f)) / (Duration - (ImpactTime - 0.06f)));

        for (int i = 0; i < _mistPlumes.Count; i++)
        {
            MistPlumeSpec puff = _mistPlumes[i];
            if (plumeSpan <= 0.01f)
            {
                puff.Node.Visible = false;
                continue;
            }

            puff.Node.Visible = true;
            float angle = puff.BaseAngle + t * 0.95f;
            float r = puff.Radius * (0.65f + 0.55f * VfxKit.EaseOutCubic(riseU));
            float y = Mathf.Min(puff.BaseHeight + riseU * 1.15f * _scale + Mathf.Sin(t * 2.2f + puff.Phase) * (0.12f * _scale), 3.1f * _scale);
            puff.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            puff.Node.Scale = Vector3.One * (puff.BaseScale * (0.72f + 0.52f * riseU));
            puff.Material.AlbedoColor = new Color(RubyMistBody.R, RubyMistBody.G, RubyMistBody.B, 0.84f * plumeSpan);
        }

        if (_crimsonAshParticles is not null)
        {
            _crimsonAshParticles.Emitting = t >= ImpactTime && t <= Duration - 0.18f;
        }

        if (_crimsonEmberSparks is not null)
        {
            _crimsonEmberSparks.Emitting = t >= Phase3Start - 0.12f && t <= Duration - 0.15f;
        }

        if (_shieldLight is not null)
        {
            float shieldGlow = VfxKit.Span(t, 0.02f, 1.05f, 0.18f) * 2.0f;
            _shieldLight.LightEnergy = Mathf.Min(2.4f, shieldGlow);
        }

        if (_crimsonLight is not null)
        {
            float netGlow = VfxKit.Span(t, Phase2Start, Phase3Start + 0.18f, 0.18f) * 1.9f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 2.2f;
            _crimsonLight.LightEnergy = Mathf.Min(3.8f, netGlow + impactSpike);
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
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
