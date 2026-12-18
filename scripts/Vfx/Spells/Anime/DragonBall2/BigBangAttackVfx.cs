using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball Vegeta's Big Bang Attack VFX: an extended-palm blinding sapphire-cyan compressed ki sphere
/// with crackling electric blue halo rings swells to 0.85m, blasts straight into the target trailing a
/// thick cyan-white comet wake ribbon, and erupts in a blinding white flash into a colossal towering
/// sapphire-gold-white atomic mushroom explosion with triple stacked shockwaves and a glowing crater.
/// </summary>
[VfxSpell("big_bang_attack")]
public partial class BigBangAttackVfx : VfxBaseEffect
{
    private const float ChargeEnd = 0.65f;
    private const float StemFullHeight = 5.2f;
    private const int HaloArcCount = 4;
    private const int HaloArcPoints = 9;
    private const int WakeSamples = 14;
    private const int ShockwaveCount = 3;

    private static readonly Color DeepCobaltSecondary = new(0.03f, 0.16f, 0.75f, 1.0f);

    private static readonly VfxPalette SapphireCyanPalette = new(
        Core: new Color(0.88f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.14f, 0.68f, 1.00f, 1.0f),
        Secondary: DeepCobaltSecondary,
        DarkAccent: new Color(0.03f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.42f, 0.84f, 1.00f, 1.0f));

    private static readonly VfxPalette SapphireAzureCapPalette = new(
        Core: new Color(0.82f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.12f, 0.62f, 1.00f, 1.0f),
        Secondary: DeepCobaltSecondary,
        DarkAccent: new Color(0.02f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.38f, 0.80f, 1.00f, 1.0f));

    private static readonly VfxPalette AtomicCapGoldBluePalette = new(
        Core: new Color(1.00f, 0.96f, 0.78f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.30f, 1.0f),
        Secondary: DeepCobaltSecondary,
        DarkAccent: new Color(0.08f, 0.12f, 0.28f, 1.0f),
        LightColor: new Color(0.70f, 0.88f, 1.00f, 1.0f));

    private static readonly VfxPalette BlindingWhitePalette = new(
        Core: new Color(0.94f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.54f, 0.88f, 1.00f, 1.0f),
        Secondary: DeepCobaltSecondary,
        DarkAccent: new Color(0.04f, 0.12f, 0.32f, 1.0f),
        LightColor: new Color(0.76f, 0.92f, 1.00f, 1.0f));

    private readonly List<MeshInstance3D> _orbCrackles = new();
    private readonly Vector3[] _arcBuffer = new Vector3[HaloArcPoints];
    private readonly Vector3[] _wakeBuffer = new Vector3[WakeSamples];
    private readonly List<MeshInstance3D> _stackedShockwaves = new();

    private float _scale;
    private Vector3 _launchPos;
    private Vector3 _hitPos;
    private Vector3 _aimDir;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _kiSphereOuter;
    private MeshInstance3D? _kiSphereCore;
    private MeshInstance3D? _haloRingA;
    private MeshInstance3D? _haloRingB;
    private MeshInstance3D? _cometWakeRibbon;
    private CpuParticles3D? _cometParticles;

    private MeshInstance3D? _mushroomStem;
    private MeshInstance3D? _mushroomCapDome;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _risingAtomicEmbers;

    private OmniLight3D? _orbLight;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        ComputeTrajectory();
        SetupSphereAndWake();
        SetupAtomicMushroom();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.58f, 0.45f, -3.5f);

        // Torrent of blue-white sparks from atomic detonation
        CpuParticles3D sparkTorrent = VfxPrimitives.CreateParticleBurst(
            count: 84,
            lifetime: 0.95f,
            speedMin: 4.2f * _scale,
            speedMax: 11.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: BlindingWhitePalette.Core,
            endColor: SapphireCyanPalette.Primary,
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        sparkTorrent.Position = _hitPos;
        AddChild(sparkTorrent);

        CpuParticles3D goldBluePlume = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.88f,
            speedMin: 2.4f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.46f * _scale,
            startColor: AtomicCapGoldBluePalette.Primary,
            endColor: SapphireCyanPalette.Secondary,
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            spread: 130.0f,
            starSprite: false,
            additive: true);
        goldBluePlume.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        AddChild(goldBluePlume);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.62f,
                speedMin: 1.8f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: BlindingWhitePalette.Core,
                endColor: SapphireCyanPalette.Primary,
                gravity: new Vector3(0.0f, -1.8f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.3f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateSphereAndFlight(t);
        UpdateCometWake(t);
        UpdateAtomicDetonation(t);
        UpdateLights(t);
    }

    private void ComputeTrajectory()
    {
        _hitPos = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        Vector3 casterPalm = Context.CasterPos + Vector3.Up * (1.25f * _scale);
        Vector3 delta = _hitPos - casterPalm;

        if (delta.LengthSquared() < 0.25f)
        {
            _aimDir = Vector3.Forward;
            casterPalm = _hitPos - _aimDir * (4.8f * _scale);
        }
        else
        {
            _aimDir = new Vector3(delta.X, 0.0f, delta.Z).LengthSquared() > 1e-5f
                ? new Vector3(delta.X, 0.0f, delta.Z).Normalized()
                : delta.Normalized();
        }

        _launchPos = casterPalm + _aimDir * (0.65f * _scale);
    }

    private void SetupSphereAndWake()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.95f * _scale,
            SapphireCyanPalette,
            starPoints: 6,
            spinSpeed: 2.4f,
            emission: 1.9f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // Unit sphere scaled smoothly from 0.1f -> 0.85f * _scale
        _kiSphereOuter = VfxPrimitives.CreateEnergySphere(
            1.0f * _scale,
            SapphireCyanPalette,
            emission: 2.0f,
            displaceAmp: 0.07f * _scale);
        _kiSphereOuter.Position = _launchPos;
        AddChild(_kiSphereOuter);

        _kiSphereCore = VfxPrimitives.CreateEnergySphere(
            0.62f * _scale,
            BlindingWhitePalette,
            emission: 2.2f,
            displaceAmp: 0.03f * _scale);
        _kiSphereCore.Position = _launchPos;
        AddChild(_kiSphereCore);

        // Crackling electric blue halo rings around the compressed ki sphere
        _haloRingA = VfxPrimitives.CreateShockRing(0.86f * _scale, 1.06f * _scale, SapphireCyanPalette, emission: 2.0f);
        _haloRingA.Position = _launchPos;
        AddChild(_haloRingA);

        _haloRingB = VfxPrimitives.CreateShockRing(0.96f * _scale, 1.18f * _scale, BlindingWhitePalette, emission: 1.9f);
        _haloRingB.Position = _launchPos;
        AddChild(_haloRingB);

        _orbCrackles.Clear();
        for (int i = 0; i < HaloArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(BlindingWhitePalette, emission: 2.2f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(arc, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(arc, "fade_ends", 0.04f);
            AddChild(arc);
            _orbCrackles.Add(arc);
        }

        // Thick cyan-white comet wake ribbon
        _cometWakeRibbon = VfxPrimitives.CreateDynamicRibbon(SapphireCyanPalette, emission: 2.1f, jitterAmp: 0.06f);
        VfxPrimitives.SetShaderParam(_cometWakeRibbon, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_cometWakeRibbon, "fade_ends", 0.08f);
        _cometWakeRibbon.Visible = false;
        AddChild(_cometWakeRibbon);

        _cometParticles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.38f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: BlindingWhitePalette.Core,
            endColor: SapphireCyanPalette.Primary,
            gravity: Vector3.Zero,
            direction: -_aimDir,
            spread: 42.0f,
            starSprite: true,
            additive: true);
        _cometParticles.Position = _launchPos;
        AddChild(_cometParticles);
    }

    private void SetupAtomicMushroom()
    {
        // Atomic sapphire stem cylinder (height = 5.2f * _scale)
        _mushroomStem = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.92f * _scale,
            bottomRadius: 0.68f * _scale,
            height: StemFullHeight * _scale,
            palette: SapphireCyanPalette,
            emission: 1.85f,
            scroll: new Vector2(0.4f, -3.8f));
        _mushroomStem.Position = Context.TargetPos + Vector3.Up * (StemFullHeight * 0.5f * _scale);
        _mushroomStem.Visible = false;
        AddChild(_mushroomStem);

        // Sapphire-azure atomic mushroom cap dome (unit radius scaled up -> 2.6f)
        _mushroomCapDome = VfxPrimitives.CreateEnergySphere(
            1.0f * _scale,
            SapphireAzureCapPalette,
            emission: 2.0f,
            displaceAmp: 0.14f * _scale);
        _mushroomCapDome.Position = Context.TargetPos + Vector3.Up * (StemFullHeight * _scale);
        _mushroomCapDome.Visible = false;
        AddChild(_mushroomCapDome);

        // Triple stacked gold-cyan shockwave rings
        _stackedShockwaves.Clear();
        for (int i = 0; i < ShockwaveCount; i++)
        {
            VfxPalette ringPal = i == 1 ? AtomicCapGoldBluePalette : SapphireCyanPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.55f * _scale, 1.08f * _scale, ringPal, emission: 2.1f);
            ring.Position = Context.TargetPos + Vector3.Up * ((0.12f + i * 1.45f) * _scale);
            ring.Visible = false;
            AddChild(ring);
            _stackedShockwaves.Add(ring);
        }

        // Glowing cracked ground crater (patternType = 2)
        _craterMark = VfxPrimitives.CreateGroundMark(
            3.2f * _scale,
            AtomicCapGoldBluePalette,
            patternType: 2,
            emission: 1.8f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);

        _risingAtomicEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 36,
            lifetime: 0.85f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: AtomicCapGoldBluePalette.Core,
            endColor: SapphireCyanPalette.Primary,
            gravity: new Vector3(0.0f, 2.8f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _risingAtomicEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _risingAtomicEmbers.EmissionRingRadius = 2.4f * _scale;
        _risingAtomicEmbers.EmissionRingInnerRadius = 0.4f * _scale;
        _risingAtomicEmbers.EmissionRingHeight = 0.6f * _scale;
        _risingAtomicEmbers.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        _risingAtomicEmbers.Emitting = false;
        AddChild(_risingAtomicEmbers);
    }

    private void SetupLights()
    {
        _orbLight = VfxPrimitives.CreateDynamicLight(SapphireCyanPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _orbLight.Position = _launchPos;
        AddChild(_orbLight);

        _detonationLight = VfxPrimitives.CreateDynamicLight(BlindingWhitePalette.LightColor, energy: 0.0f, range: 15.0f * _scale);
        _detonationLight.Position = _hitPos;
        AddChild(_detonationLight);
    }

    private Vector3 EvaluateOrbPos(float t)
    {
        if (t <= ChargeEnd)
        {
            return _launchPos;
        }

        float flyU = VfxKit.Clamp01((t - ChargeEnd) / (ImpactTime - ChargeEnd));
        return _launchPos.Lerp(_hitPos, VfxKit.EaseInCubic(flyU) * 0.35f + flyU * 0.65f);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.18f));
        float fade = 1.0f - VfxKit.SmoothStep(ChargeEnd - 0.05f, ChargeEnd + 0.28f, t);
        float prog = VfxKit.Clamp01(t / 0.18f) * fade;

        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * open;
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
    }

    private void UpdateSphereAndFlight(float t)
    {
        if (t >= ImpactTime + 0.04f)
        {
            if (_kiSphereOuter is not null) _kiSphereOuter.Visible = false;
            if (_kiSphereCore is not null) _kiSphereCore.Visible = false;
            if (_haloRingA is not null) _haloRingA.Visible = false;
            if (_haloRingB is not null) _haloRingB.Visible = false;
            if (_cometParticles is not null) _cometParticles.Emitting = false;
            for (int i = 0; i < _orbCrackles.Count; i++)
            {
                _orbCrackles[i].Visible = false;
            }
            return;
        }

        Vector3 orbPos = EvaluateOrbPos(t);
        float chargeU = VfxKit.Clamp01(t / ChargeEnd);
        float pulse = 0.94f + 0.10f * Mathf.Sin(t * 32.0f);
        // Swell from 0.10f -> 0.85f in Phase 1
        float radius = Mathf.Lerp(0.10f, 0.85f, VfxKit.EaseOutCubic(chargeU)) * pulse;
        float endFade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.04f, t);

        if (_kiSphereOuter is not null)
        {
            _kiSphereOuter.Visible = true;
            _kiSphereOuter.Position = orbPos;
            _kiSphereOuter.Scale = Vector3.One * radius;
            _kiSphereOuter.Rotation = new Vector3(t * 2.6f, t * 4.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_kiSphereOuter, "alpha_scale", endFade);
            VfxPrimitives.SetShaderParam(_kiSphereOuter, "emission_strength", Mathf.Lerp(1.7f, 2.2f, chargeU));
        }

        if (_kiSphereCore is not null)
        {
            _kiSphereCore.Visible = true;
            _kiSphereCore.Position = orbPos;
            _kiSphereCore.Scale = Vector3.One * radius;
            VfxPrimitives.SetShaderParam(_kiSphereCore, "alpha_scale", endFade);
            VfxPrimitives.SetShaderParam(_kiSphereCore, "emission_strength", 2.2f);
        }

        float ringScale = Mathf.Lerp(0.28f, 1.05f, chargeU) * endFade;
        if (_haloRingA is not null)
        {
            _haloRingA.Visible = true;
            _haloRingA.Position = orbPos;
            _haloRingA.Scale = Vector3.One * ringScale;
            _haloRingA.Rotation = new Vector3(0.45f + t * 4.8f, t * 6.5f, 0.30f);
            ApplyRingAlpha(_haloRingA, SapphireCyanPalette.Primary, endFade, 2.0f);
        }

        if (_haloRingB is not null)
        {
            _haloRingB.Visible = true;
            _haloRingB.Position = orbPos;
            _haloRingB.Scale = Vector3.One * ringScale;
            _haloRingB.Rotation = new Vector3(-0.60f - t * 4.1f, -t * 5.8f, 1.10f);
            ApplyRingAlpha(_haloRingB, BlindingWhitePalette.Primary, endFade, 1.9f);
        }

        // Crackling electric arcs orbiting the compressed sphere at 24 Hz
        int frame = Mathf.FloorToInt(t * 24.0f);
        for (int i = 0; i < _orbCrackles.Count; i++)
        {
            MeshInstance3D arc = _orbCrackles[i];
            arc.Visible = true;

            float baseA = (i / (float)HaloArcCount) * Mathf.Tau + t * 3.8f;
            float arcRadius = radius * 1.18f * _scale;
            Vector3 pA = orbPos + new Vector3(Mathf.Cos(baseA) * arcRadius, Mathf.Sin(baseA * 1.7f) * arcRadius * 0.65f, Mathf.Sin(baseA) * arcRadius);
            Vector3 pB = orbPos + new Vector3(Mathf.Cos(baseA + 1.45f) * arcRadius, -Mathf.Sin(baseA * 1.3f) * arcRadius * 0.65f, Mathf.Sin(baseA + 1.45f) * arcRadius);

            FillSurfaceArc(_arcBuffer, orbPos, pA, pB, arcRadius, frame, 400 + i * 29);
            float w = Mathf.Lerp(0.05f, 0.12f, chargeU) * _scale;
            VfxPrimitives.UpdateRibbon(arc, _arcBuffer, w * 0.6f, w * 0.6f);
            VfxPrimitives.SetShaderParam(arc, "alpha_scale", endFade);
        }

        if (_cometParticles is not null)
        {
            _cometParticles.Position = orbPos;
            _cometParticles.Emitting = t >= 0.12f && t < ImpactTime;
        }
    }

    private void UpdateCometWake(float t)
    {
        if (_cometWakeRibbon is null)
        {
            return;
        }

        if (t <= ChargeEnd + 0.01f || t >= ImpactTime + 0.28f)
        {
            _cometWakeRibbon.Visible = false;
            return;
        }

        float tEnd = Mathf.Min(t, ImpactTime);
        float tStart = Mathf.Max(ChargeEnd, t - 0.30f);
        if (tEnd - tStart < 0.015f)
        {
            _cometWakeRibbon.Visible = false;
            return;
        }

        for (int i = 0; i < WakeSamples; i++)
        {
            float frac = i / (float)(WakeSamples - 1);
            _wakeBuffer[i] = EvaluateOrbPos(Mathf.Lerp(tStart, tEnd, frac));
        }

        float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.28f, t);
        _cometWakeRibbon.Visible = fade > 0.01f;
        VfxPrimitives.UpdateRibbon(_cometWakeRibbon, _wakeBuffer, 0.22f * _scale, 1.35f * _scale);
        VfxPrimitives.SetShaderParam(_cometWakeRibbon, "alpha_scale", fade * 0.95f);
        VfxPrimitives.SetShaderParam(_cometWakeRibbon, "emission_strength", 2.1f * fade);
    }

    private void UpdateAtomicDetonation(float t)
    {
        float detonationStart = ImpactTime - 0.06f;
        if (t < detonationStart)
        {
            if (_mushroomStem is not null) _mushroomStem.Visible = false;
            if (_mushroomCapDome is not null) _mushroomCapDome.Visible = false;
            if (_craterMark is not null) _craterMark.Visible = false;
            if (_risingAtomicEmbers is not null) _risingAtomicEmbers.Emitting = false;
            for (int i = 0; i < _stackedShockwaves.Count; i++)
            {
                _stackedShockwaves[i].Visible = false;
            }
            return;
        }

        float age = t - detonationStart;
        float postDuration = Duration - detonationStart;

        // Fast 0.14s rise from ImpactTime - 0.06s so stem, cap, and shock rings separate crisply at impact
        float stemRiseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.14f));
        float dissolveU = VfxKit.SmoothStep(1.80f, Duration - 0.04f, t);
        float mushroomAlpha = VfxKit.Clamp01(age / 0.05f) * (1.0f - dissolveU);

        // Sapphire atomic stem cylinder (height = 5.2m * _scale)
        if (_mushroomStem is not null)
        {
            _mushroomStem.Visible = mushroomAlpha > 0.01f;
            float hScale = Mathf.Max(0.08f, stemRiseU);
            float rScale = Mathf.Lerp(0.50f, 1.0f, stemRiseU) * (1.0f - 0.35f * dissolveU);
            _mushroomStem.Position = Context.TargetPos + Vector3.Up * (StemFullHeight * 0.5f * hScale * _scale);
            _mushroomStem.Scale = new Vector3(rScale, hScale, rScale);
            VfxPrimitives.SetShaderParam(_mushroomStem, "alpha_scale", mushroomAlpha * 0.90f);
            VfxPrimitives.SetShaderParam(_mushroomStem, "dissolve", dissolveU * 0.88f);
            VfxPrimitives.SetShaderParam(_mushroomStem, "emission_strength", 1.85f * mushroomAlpha);
        }

        // Sapphire-azure mushroom cap dome (radius = 2.6m * _scale)
        float capRiseY = Mathf.Lerp(1.2f, StemFullHeight * 0.96f, stemRiseU) * _scale;
        float capExpandU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f));
        float capRadius = Mathf.Lerp(0.55f, 2.6f, capExpandU) * (1.0f + 0.10f * dissolveU);

        if (_mushroomCapDome is not null)
        {
            _mushroomCapDome.Visible = mushroomAlpha > 0.01f;
            _mushroomCapDome.Position = Context.TargetPos + Vector3.Up * capRiseY;
            _mushroomCapDome.Scale = new Vector3(capRadius, capRadius * 0.64f, capRadius);
            _mushroomCapDome.Rotation = new Vector3(0.0f, age * 0.8f, 0.0f);
            VfxPrimitives.SetShaderParam(_mushroomCapDome, "alpha_scale", mushroomAlpha * 0.92f);
            VfxPrimitives.SetShaderParam(_mushroomCapDome, "dissolve", dissolveU * 0.90f);
            VfxPrimitives.SetShaderParam(_mushroomCapDome, "emission_strength", 2.0f * mushroomAlpha);
        }

        // Triple stacked gold-cyan shockwave rings
        for (int i = 0; i < _stackedShockwaves.Count; i++)
        {
            MeshInstance3D ring = _stackedShockwaves[i];
            float delay = i * 0.05f;
            float ringAge = age - delay;
            float ringU = VfxKit.Clamp01(ringAge / 0.78f);
            float alpha = ringAge >= 0.0f ? (1.0f - VfxKit.EaseOutQuad(ringU)) : 0.0f;

            ring.Visible = ringAge >= 0.0f && ringU < 0.98f;
            float maxExpand = (4.4f - i * 0.45f);
            float s = Mathf.Lerp(0.55f, maxExpand, VfxKit.EaseOutCubic(ringU));
            float ringY = i switch
            {
                0 => 0.10f * _scale,
                1 => Mathf.Lerp(0.8f, 2.5f, stemRiseU) * _scale,
                _ => Mathf.Lerp(1.4f, StemFullHeight * 0.86f, stemRiseU) * _scale
            };
            ring.Position = Context.TargetPos + Vector3.Up * ringY;
            ring.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(ring, i == 1 ? AtomicCapGoldBluePalette.Primary : SapphireCyanPalette.Primary, alpha, 2.1f);
        }

        // Glowing cracked ground crater (patternType = 2)
        if (_craterMark is not null)
        {
            float prog = VfxKit.Clamp01(age / 0.24f);
            float fade = 1.0f - VfxKit.SmoothStep(detonationStart + postDuration * 0.58f, Duration, t);
            _craterMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }

        if (_risingAtomicEmbers is not null)
        {
            _risingAtomicEmbers.Emitting = t >= ImpactTime && t < Duration - 0.65f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_orbLight is not null)
        {
            _orbLight.Position = EvaluateOrbPos(Mathf.Min(t, ImpactTime));
            float chargeRamp = VfxKit.SmoothStep(0.0f, ChargeEnd, t) * 2.4f;
            float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.12f, t);
            _orbLight.LightEnergy = chargeRamp * fade;
        }

        if (_detonationLight is not null)
        {
            float flash = t >= ImpactTime - 0.06f ? VfxKit.Bell(t - (ImpactTime - 0.06f), 0.03f, 0.42f) * 3.2f : 0.0f;
            float tailFade = 1.0f - VfxKit.SmoothStep(Duration - 0.45f, Duration - 0.05f, t);
            _detonationLight.LightEnergy = Mathf.Min(3.2f, flash * tailFade);
        }
    }

    private static void FillSurfaceArc(
        Span<Vector3> buffer,
        Vector3 center,
        Vector3 start,
        Vector3 end,
        float radius,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        for (int i = 0; i < count; i++)
        {
            float u = i / (float)(count - 1);
            Vector3 radialDir = start.Lerp(end, u) - center;
            radialDir = radialDir.LengthSquared() > 1e-6f ? radialDir.Normalized() : Vector3.Up;

            float env = Mathf.Sin(Mathf.Pi * u);
            float jitter = (VfxKit.Hash(frame, i, seed) * 2.0f - 1.0f) * radius * 0.24f * env;
            float lateral = (VfxKit.Hash(frame, i, seed + 211) * 2.0f - 1.0f) * radius * 0.16f * env;
            Vector3 perp = VfxKit.HorizontalPerpendicular(radialDir);
            buffer[i] = center + radialDir * (radius + jitter) + perp * lateral;
        }
    }

    private static void ApplyRingAlpha(MeshInstance3D? ring, Color tint, float alpha, float baseEmission)
    {
        if (ring?.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
