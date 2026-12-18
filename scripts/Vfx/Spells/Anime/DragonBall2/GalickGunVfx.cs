using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball Vegeta's Galick Gun VFX: intense royal-purple and electric-magenta ki aura flares
/// around the caster with crackling purple-white arcs pulling into a blinding violet-pink charge orb,
/// unleashing a massive blazing beam with 3 swirling ribbons and 3 backwards recoil shock rings into
/// a towering violet-magenta plasma explosion dome and scorched crater.
/// </summary>
[VfxSpell("galick_gun")]
public partial class GalickGunVfx : VfxBaseEffect
{
    private const float FireStart = 0.78f;
    private const float BeamShrinkStart = 1.95f;
    private const int ChargeArcCount = 5;
    private const int ChargeArcPoints = 9;
    private const int BeamRibbonCount = 3;
    private const int BeamRibbonSamples = 18;
    private const int RecoilRingCount = 3;

    private static readonly VfxPalette GalickPurplePalette = new(
        Core: new Color(1.00f, 0.90f, 1.00f, 1.0f),
        Primary: new Color(0.478f, 0.094f, 0.941f, 1.0f), // Rich royal purple #7A18F0
        Secondary: new Color(0.22f, 0.03f, 0.52f, 1.0f),   // Deep violet secondary
        DarkAccent: new Color(0.08f, 0.02f, 0.16f, 1.0f),
        LightColor: new Color(0.76f, 0.30f, 1.00f, 1.0f));

    private static readonly VfxPalette GalickMagentaCorePalette = new(
        Core: new Color(1.00f, 0.97f, 1.00f, 1.0f),
        Primary: new Color(1.00f, 0.36f, 0.88f, 1.0f),
        Secondary: new Color(0.72f, 0.12f, 0.96f, 1.0f),
        DarkAccent: new Color(0.16f, 0.02f, 0.22f, 1.0f),
        LightColor: new Color(1.00f, 0.60f, 0.96f, 1.0f));

    private readonly List<MeshInstance3D> _chargeArcs = new();
    private readonly Vector3[] _arcBuffer = new Vector3[ChargeArcPoints];
    private readonly List<MeshInstance3D> _swirlRibbons = new();
    private readonly Vector3[] _beamRibbonBuffer = new Vector3[BeamRibbonSamples];
    private readonly List<MeshInstance3D> _recoilRings = new();

    private float _scale;
    private Vector3 _muzzlePos;
    private Vector3 _hitPos;
    private Vector3 _aimDir;
    private float _beamLength;
    private Basis _beamBasis;

    private MeshInstance3D? _casterAuraCylinder;
    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _chargeOrb;
    private CpuParticles3D? _chargeSparks;

    private MeshInstance3D? _beamCore;
    private MeshInstance3D? _beamOuter;
    private MeshInstance3D? _explosionDome;
    private MeshInstance3D? _craterMark;
    private MeshInstance3D? _impactShockRing;
    private CpuParticles3D? _dissipateSparks;

    private OmniLight3D? _muzzleLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.6f;
        ImpactTime = 1.05f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        ComputeBeamGeometry();
        SetupChargePhase();
        SetupBeamAndExplosion();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.54f, 0.42f, -3.2f);

        CpuParticles3D blastSparks = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 0.85f,
            speedMin: 3.4f * _scale,
            speedMax: 9.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: GalickMagentaCorePalette.Core,
            endColor: GalickPurplePalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        blastSparks.Position = _hitPos;
        AddChild(blastSparks);

        CpuParticles3D plasmaPlume = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.78f,
            speedMin: 2.0f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.42f * _scale,
            startColor: GalickMagentaCorePalette.Primary,
            endColor: GalickPurplePalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 120.0f,
            starSprite: false,
            additive: true);
        plasmaPlume.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(plasmaPlume);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.56f,
                speedMin: 1.8f * _scale,
                speedMax: 4.5f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: GalickMagentaCorePalette.Core,
                endColor: GalickPurplePalette.Primary,
                gravity: new Vector3(0.0f, -1.6f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateChargePhase(t);
        UpdateBeamAndRibbons(t);
        UpdateRecoilRings(t);
        UpdateExplosionAndCrater(t);
        UpdateParticlesAndLights(t);
    }

    private void ComputeBeamGeometry()
    {
        Vector3 casterShoulder = Context.CasterPos + Vector3.Up * (1.15f * _scale);
        _hitPos = Context.TargetPos + Vector3.Up * (1.05f * _scale);

        Vector3 delta = _hitPos - casterShoulder;
        if (delta.LengthSquared() < 0.25f)
        {
            _aimDir = Vector3.Forward;
            casterShoulder = _hitPos - _aimDir * (4.8f * _scale);
        }
        else
        {
            _aimDir = delta.Normalized();
        }

        _muzzlePos = casterShoulder + _aimDir * (0.45f * _scale);
        float maxProj = (_hitPos - _muzzlePos).Length();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count; i++)
        {
            Vector3 ptBeam = impactPoints[i] + Vector3.Up * (1.05f * _scale);
            float proj = (ptBeam - _muzzlePos).Dot(_aimDir);
            if (proj + 0.65f * _scale > maxProj)
            {
                maxProj = proj + 0.65f * _scale;
            }
        }

        _beamLength = Mathf.Max(7.5f * _scale, maxProj);
        _beamBasis = BuildAlignedYBasis(_aimDir);
    }

    private void SetupChargePhase()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            1.10f * _scale,
            GalickPurplePalette,
            starPoints: 6,
            spinSpeed: 2.2f,
            emission: 2.8f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // Flaring royal-purple & electric-magenta ki aura around CasterPos
        _casterAuraCylinder = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.95f * _scale,
            bottomRadius: 0.62f * _scale,
            height: 2.35f * _scale,
            palette: GalickPurplePalette,
            emission: 3.4f,
            scroll: new Vector2(0.8f, -3.6f));
        _casterAuraCylinder.Position = Context.CasterPos + Vector3.Up * (1.18f * _scale);
        AddChild(_casterAuraCylinder);

        // Blinding violet-pink charge orb
        _chargeOrb = VfxPrimitives.CreateEnergySphere(
            0.52f * _scale,
            GalickMagentaCorePalette,
            emission: 4.8f,
            displaceAmp: 0.08f * _scale);
        _chargeOrb.Position = _muzzlePos;
        AddChild(_chargeOrb);

        // Crackling purple-white lightning arcs pulling inward into the charge orb
        _chargeArcs.Clear();
        for (int i = 0; i < ChargeArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(GalickMagentaCorePalette, emission: 4.6f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(arc, "core_width", 0.36f);
            VfxPrimitives.SetShaderParam(arc, "fade_ends", 0.04f);
            AddChild(arc);
            _chargeArcs.Add(arc);
        }
    }

    private void SetupBeamAndExplosion()
    {
        // Slim incandescent pale-pink core cylinder (r = 0.20f)
        _beamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.20f * _scale,
            bottomRadius: 0.20f * _scale,
            height: _beamLength,
            palette: GalickMagentaCorePalette,
            emission: 4.8f,
            scroll: new Vector2(0.0f, -6.5f));
        _beamCore.Visible = false;
        AddChild(_beamCore);

        // Rich royal-purple outer plasma cylinder (r = 0.46f)
        _beamOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.46f * _scale,
            bottomRadius: 0.46f * _scale,
            height: _beamLength,
            palette: GalickPurplePalette,
            emission: 3.6f,
            scroll: new Vector2(1.2f, -4.8f));
        _beamOuter.Visible = false;
        AddChild(_beamOuter);

        // 3 swirling purple-white ribbons around the beam
        _swirlRibbons.Clear();
        for (int i = 0; i < BeamRibbonCount; i++)
        {
            VfxPalette ribPal = i == 0 ? GalickMagentaCorePalette : GalickPurplePalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(ribPal, emission: 4.2f, jitterAmp: 0.08f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 7.2f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _swirlRibbons.Add(ribbon);
        }

        // 3 backwards recoil shock rings
        _recoilRings.Clear();
        for (int i = 0; i < RecoilRingCount; i++)
        {
            VfxPalette ringPal = i % 2 == 0 ? GalickMagentaCorePalette : GalickPurplePalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.86f * _scale, ringPal, emission: 4.2f);
            ring.Transform = new Transform3D(_beamBasis, _muzzlePos);
            ring.Visible = false;
            AddChild(ring);
            _recoilRings.Add(ring);
        }

        // Capped royal-purple plasma explosion dome (radius <= 1.25f * _scale, emission: 2.2f)
        _explosionDome = VfxPrimitives.CreateEnergySphere(
            1.25f * _scale,
            GalickPurplePalette,
            emission: 2.2f,
            displaceAmp: 0.10f * _scale);
        _explosionDome.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        _explosionDome.Visible = false;
        AddChild(_explosionDome);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.60f * _scale, 1.15f * _scale, GalickMagentaCorePalette, emission: 4.4f);
        _impactShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _craterMark = VfxPrimitives.CreateGroundMark(
            2.65f * _scale,
            GalickPurplePalette,
            patternType: 0,
            emission: 2.8f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);
    }

    private void SetupParticlesAndLights()
    {
        _chargeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.36f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: GalickMagentaCorePalette.Core,
            endColor: GalickPurplePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargeSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _chargeSparks.EmissionSphereRadius = 1.25f * _scale;
        _chargeSparks.RadialAccelMin = -7.5f * _scale;
        _chargeSparks.RadialAccelMax = -4.0f * _scale;
        _chargeSparks.Position = _muzzlePos;
        AddChild(_chargeSparks);

        _dissipateSparks = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.65f,
            speedMin: 1.0f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: GalickMagentaCorePalette.Primary,
            endColor: GalickPurplePalette.Secondary,
            gravity: new Vector3(0.0f, 0.8f, 0.0f),
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _dissipateSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissipateSparks.EmissionBoxExtents = new Vector3(0.45f * _scale, 0.45f * _scale, _beamLength * 0.48f);
        _dissipateSparks.Transform = new Transform3D(Basis.LookingAt(_aimDir, Vector3.Up), _muzzlePos + _aimDir * (_beamLength * 0.5f));
        _dissipateSparks.Emitting = false;
        AddChild(_dissipateSparks);

        _muzzleLight = VfxPrimitives.CreateDynamicLight(GalickMagentaCorePalette.LightColor, energy: 0.0f, range: 8.0f * _scale);
        _muzzleLight.Position = _muzzlePos;
        AddChild(_muzzleLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(GalickPurplePalette.LightColor, energy: 0.0f, range: 11.5f * _scale);
        _impactLight.Position = _hitPos;
        AddChild(_impactLight);
    }

    private void UpdateChargePhase(float t)
    {
        float chargeU = VfxKit.Clamp01(t / FireStart);
        float auraFade = 1.0f - VfxKit.SmoothStep(FireStart, BeamShrinkStart, t);

        if (_casterSeal is not null)
        {
            float sealFade = 1.0f - VfxKit.SmoothStep(FireStart + 0.15f, FireStart + 0.65f, t);
            float prog = VfxKit.Clamp01(t / 0.20f) * sealFade;
            _casterSeal.Visible = prog > 0.01f;
            _casterSeal.Scale = Vector3.One * VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
            _casterSeal.Rotation = new Vector3(0.0f, t * 2.5f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
        }

        if (_casterAuraCylinder is not null)
        {
            float auraAlpha = VfxKit.SmoothStep(0.0f, 0.12f, t) * auraFade;
            _casterAuraCylinder.Visible = auraAlpha > 0.01f;
            float flicker = 0.90f + 0.20f * VfxKit.Flicker(t, 22.0f);
            float s = Mathf.Lerp(0.65f, 1.15f, chargeU) * flicker;
            _casterAuraCylinder.Scale = new Vector3(s, 0.85f + 0.35f * chargeU, s);
            VfxPrimitives.SetShaderParam(_casterAuraCylinder, "alpha_scale", auraAlpha * 0.85f);
            VfxPrimitives.SetShaderParam(_casterAuraCylinder, "emission_strength", 3.4f * (0.7f + 0.6f * chargeU));
        }

        if (_chargeOrb is not null)
        {
            float orbFade = 1.0f - VfxKit.SmoothStep(BeamShrinkStart, Duration - 0.10f, t);
            _chargeOrb.Visible = orbFade > 0.01f;
            float pulse = 0.92f + 0.14f * Mathf.Sin(t * 28.0f);
            float grow = t < FireStart
                ? Mathf.Lerp(0.22f, 1.18f, VfxKit.EaseOutCubic(chargeU))
                : Mathf.Lerp(1.18f, 0.85f, VfxKit.Clamp01((t - FireStart) / 0.25f)) * orbFade;
            _chargeOrb.Scale = Vector3.One * Mathf.Max(0.02f, grow * pulse);
            VfxPrimitives.SetShaderParam(_chargeOrb, "alpha_scale", orbFade);
            VfxPrimitives.SetShaderParam(_chargeOrb, "emission_strength", Mathf.Lerp(3.2f, 5.8f, chargeU) * orbFade);
        }

        int frame = Mathf.FloorToInt(t * 24.0f);
        bool arcsActive = t < FireStart + 0.08f;
        float arcFade = arcsActive ? (1.0f - VfxKit.SmoothStep(FireStart - 0.04f, FireStart + 0.08f, t)) : 0.0f;

        for (int i = 0; i < _chargeArcs.Count; i++)
        {
            MeshInstance3D arc = _chargeArcs[i];
            if (!arcsActive || arcFade <= 0.01f)
            {
                arc.Visible = false;
                continue;
            }

            arc.Visible = true;
            float angle = (i / (float)ChargeArcCount) * Mathf.Tau + t * 2.4f + VfxKit.Hash(frame / 2, i, 17) * 0.8f;
            float r = (1.15f + 0.45f * VfxKit.Hash(frame / 2, i, 41)) * _scale;
            float h = (-0.55f + 1.25f * VfxKit.Hash(frame / 2, i, 73)) * _scale;
            Vector3 outerStart = Context.CasterPos + Vector3.Up * (1.15f * _scale + h)
                + new Vector3(Mathf.Cos(angle) * r, 0.0f, Mathf.Sin(angle) * r);

            FillJaggedBolt(_arcBuffer, outerStart, _muzzlePos, 0.22f * _scale, frame, 700 + i * 37);
            float w = Mathf.Lerp(0.06f, 0.14f, chargeU) * _scale;
            VfxPrimitives.UpdateRibbon(arc, _arcBuffer, w * 0.5f, w);
            VfxPrimitives.SetShaderParam(arc, "alpha_scale", arcFade);
        }
    }

    private void UpdateBeamAndRibbons(float t)
    {
        if (t < FireStart || t >= Duration - 0.03f)
        {
            if (_beamCore is not null) _beamCore.Visible = false;
            if (_beamOuter is not null) _beamOuter.Visible = false;
            for (int i = 0; i < _swirlRibbons.Count; i++)
            {
                _swirlRibbons[i].Visible = false;
            }
            return;
        }

        float extendU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - FireStart) / 0.18f));
        float shrinkU = VfxKit.SmoothStep(BeamShrinkStart, Duration - 0.04f, t);
        float radialScale = (1.0f - shrinkU) * (0.94f + 0.10f * Mathf.Sin(t * 36.0f));
        float beamFade = 1.0f - VfxKit.EaseInCubic(shrinkU);

        float currentLen = Mathf.Max(0.1f * _scale, _beamLength * extendU);
        Vector3 midPos = _muzzlePos + _aimDir * (currentLen * 0.5f);
        Basis scaledBasis = new(_beamBasis.X * radialScale, _beamBasis.Y * extendU, _beamBasis.Z * radialScale);
        Transform3D beamXform = new(scaledBasis, midPos);

        if (_beamCore is not null)
        {
            _beamCore.Visible = beamFade > 0.01f;
            _beamCore.Transform = beamXform;
            VfxPrimitives.SetShaderParam(_beamCore, "alpha_scale", beamFade);
            VfxPrimitives.SetShaderParam(_beamCore, "emission_strength", 4.8f * beamFade);
        }

        if (_beamOuter is not null)
        {
            _beamOuter.Visible = beamFade > 0.01f;
            _beamOuter.Transform = beamXform;
            VfxPrimitives.SetShaderParam(_beamOuter, "alpha_scale", 0.90f * beamFade);
            VfxPrimitives.SetShaderParam(_beamOuter, "emission_strength", 3.6f * beamFade);
        }

        Vector3 perpA = _beamBasis.X;
        Vector3 perpB = _beamBasis.Z;
        float beamAge = t - FireStart;

        for (int i = 0; i < _swirlRibbons.Count; i++)
        {
            MeshInstance3D ribbon = _swirlRibbons[i];
            if (beamFade <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float phaseOffset = (i / (float)BeamRibbonCount) * Mathf.Tau;

            for (int s = 0; s < BeamRibbonSamples; s++)
            {
                float u = s / (float)(BeamRibbonSamples - 1);
                float dist = u * currentLen;
                float angle = phaseOffset + u * Mathf.Tau * 2.6f - beamAge * 13.5f;
                float envelope = Mathf.Sin(Mathf.Pi * u);
                float orbitR = (0.34f + 0.24f * envelope) * radialScale * _scale;
                Vector3 offset = (perpA * Mathf.Cos(angle) + perpB * Mathf.Sin(angle)) * orbitR;
                _beamRibbonBuffer[s] = _muzzlePos + _aimDir * dist + offset;
            }

            float w = 0.16f * _scale * Mathf.Max(0.25f, radialScale);
            VfxPrimitives.UpdateRibbon(ribbon, _beamRibbonBuffer, w * 0.7f, w);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", beamFade);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 4.0f * beamFade);
        }
    }

    private void UpdateRecoilRings(float t)
    {
        for (int i = 0; i < _recoilRings.Count; i++)
        {
            MeshInstance3D ring = _recoilRings[i];
            float fireAt = FireStart + i * 0.11f;
            float age = t - fireAt;
            float u = VfxKit.Clamp01(age / 0.48f);

            if (age < 0.0f || u >= 0.98f)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float radial = Mathf.Lerp(0.65f, 2.35f, VfxKit.EaseOutCubic(u));
            Vector3 recoilPos = _muzzlePos - _aimDir * (Mathf.Lerp(0.05f, 1.55f, VfxKit.EaseOutCubic(u)) * _scale);
            Basis b = _beamBasis.Rotated(_aimDir, age * 3.5f + i);
            ring.Transform = new Transform3D(new Basis(b.X * radial, b.Y, b.Z * radial), recoilPos);
            ApplyRingAlpha(ring, i % 2 == 0 ? GalickMagentaCorePalette.Core : GalickPurplePalette.Primary, alpha, 4.2f);
        }
    }

    private void UpdateExplosionAndCrater(float t)
    {
        float hitStart = ImpactTime - 0.09f;
        if (t < hitStart)
        {
            if (_explosionDome is not null) _explosionDome.Visible = false;
            if (_impactShockRing is not null) _impactShockRing.Visible = false;
            if (_craterMark is not null) _craterMark.Visible = false;
            return;
        }

        float age = t - hitStart;
        float growU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.34f));
        float dissolveU = VfxKit.SmoothStep(BeamShrinkStart, Duration - 0.04f, t);
        float alpha = VfxKit.Clamp01(age / 0.10f) * (1.0f - dissolveU);

        if (_explosionDome is not null)
        {
            _explosionDome.Visible = alpha > 0.01f;
            float pulse = 0.94f + 0.06f * Mathf.Sin(t * 24.0f);
            float s = Mathf.Lerp(0.38f, 1.0f, growU) * pulse;
            _explosionDome.Scale = new Vector3(s, s * 0.85f, s);
            VfxPrimitives.SetShaderParam(_explosionDome, "alpha_scale", alpha * 0.90f);
            VfxPrimitives.SetShaderParam(_explosionDome, "dissolve", dissolveU * 0.9f);
            VfxPrimitives.SetShaderParam(_explosionDome, "emission_strength", 2.2f * alpha);
        }

        if (_impactShockRing is not null)
        {
            float ringAge = t - ImpactTime;
            float ringU = VfxKit.Clamp01(ringAge / 0.68f);
            float ringAlpha = ringAge >= 0.0f ? (1.0f - VfxKit.EaseOutQuad(ringU)) : 0.0f;
            _impactShockRing.Visible = ringAge >= 0.0f && ringU < 0.98f;
            float s = Mathf.Lerp(0.5f, 3.8f, VfxKit.EaseOutCubic(ringU));
            _impactShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_impactShockRing, GalickMagentaCorePalette.Core, ringAlpha, 4.4f);
        }

        if (_craterMark is not null)
        {
            float prog = VfxKit.Clamp01((t - ImpactTime) / 0.26f);
            float fade = 1.0f - VfxKit.SmoothStep(BeamShrinkStart + 0.05f, Duration, t);
            _craterMark.Visible = t >= ImpactTime && fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_chargeSparks is not null)
        {
            _chargeSparks.Emitting = t < FireStart;
        }

        if (_dissipateSparks is not null)
        {
            _dissipateSparks.Emitting = t >= BeamShrinkStart - 0.15f && t < Duration - 0.55f;
        }

        if (_muzzleLight is not null)
        {
            float chargeRamp = VfxKit.SmoothStep(0.0f, FireStart, t) * 4.2f;
            float fireBoost = t >= FireStart ? 1.8f : 0.0f;
            float fade = 1.0f - VfxKit.SmoothStep(BeamShrinkStart, Duration - 0.06f, t);
            _muzzleLight.LightEnergy = (chargeRamp + fireBoost) * fade;
        }

        if (_impactLight is not null)
        {
            float flash = t >= ImpactTime - 0.08f
                ? (VfxKit.Bell(t - ImpactTime, 0.03f, 0.35f) * 6.5f + VfxKit.Span(t, ImpactTime - 0.08f, BeamShrinkStart + 0.15f, 0.15f) * 3.8f)
                : 0.0f;
            float fade = 1.0f - VfxKit.SmoothStep(BeamShrinkStart + 0.10f, Duration - 0.06f, t);
            _impactLight.LightEnergy = flash * fade;
        }
    }

    private static void FillJaggedBolt(Span<Vector3> buffer, Vector3 start, Vector3 end, float jaggedness, int frame, int seed)
    {
        int count = buffer.Length;
        Vector3 delta = end - start;
        Vector3 dir = delta.LengthSquared() > 1e-6f ? delta.Normalized() : Vector3.Forward;
        Vector3 refVec = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(refVec).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        for (int i = 0; i < count; i++)
        {
            float u = i / (float)(count - 1);
            float env = Mathf.Sin(Mathf.Pi * u);
            float ox = (VfxKit.Hash(frame, i, seed) * 2.0f - 1.0f) * jaggedness * env;
            float oy = (VfxKit.Hash(frame, i, seed + 503) * 2.0f - 1.0f) * jaggedness * env;
            buffer[i] = start.Lerp(end, u) + perpA * ox + perpB * oy;
        }
    }

    private static Basis BuildAlignedYBasis(Vector3 yDir)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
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
