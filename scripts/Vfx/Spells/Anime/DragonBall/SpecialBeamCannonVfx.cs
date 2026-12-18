using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Dragon Ball Special Beam Cannon (Makankosappo) VFX: a razor-bright golden-white ki spark
/// pulses intensely at the caster's forehead ringed by tightening concentric magenta-gold focusing rings,
/// drilling instantaneously as an incandescent razor-thin yellow-white piercing laser wrapped in a fast-spinning
/// corkscrew helical magenta-violet spiral ribbon through the target and line tiles, detonating 4 consecutive
/// piercing shock rings before unwinding in violet-gold sparks.
/// </summary>
[VfxSpell("special_beam_cannon")]
public partial class SpecialBeamCannonVfx : VfxBaseEffect
{
    private const float ChargeEndTime = 0.65f;
    private const float UnwindStartTime = 1.75f;
    private const int FocusRingCount = 3;
    private const int HelixSamples = 96;
    private const int PiercingRingCount = 4;

    private static readonly VfxPalette LaserCorePalette = new(
        Core: new Color(1.00f, 0.96f, 0.72f, 1.0f),
        Primary: new Color(1.00f, 0.78f, 0.05f, 1.0f),
        Secondary: new Color(0.92f, 0.52f, 0.02f, 1.0f),
        DarkAccent: new Color(0.28f, 0.16f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.35f, 1.0f));

    private static readonly VfxPalette MagentaHelixPalette = new(
        Core: new Color(0.92f, 0.38f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.05f, 0.95f, 1.0f),
        Secondary: new Color(0.36f, 0.02f, 0.72f, 1.0f),
        DarkAccent: new Color(0.18f, 0.03f, 0.28f, 1.0f),
        LightColor: new Color(0.76f, 0.22f, 0.98f, 1.0f));

    private readonly List<MeshInstance3D> _focusRings = new();
    private readonly List<MeshInstance3D> _piercingRings = new();
    private readonly Vector3[] _helixBuffer = new Vector3[HelixSamples];

    private float _scale = 1.0f;
    private Vector3 _chargePos;
    private Vector3 _targetHitPos;
    private Vector3 _aimDir;
    private Vector3 _beamRight;
    private Vector3 _beamUp;
    private float _distToTarget;
    private float _beamMaxLength;

    private MeshInstance3D? _chargeCore;
    private MeshInstance3D? _chargeHalo;
    private MeshInstance3D? _laserCore;
    private MeshInstance3D? _corkscrewRibbon;
    private MeshInstance3D? _impactFlashSphere;
    private MeshInstance3D? _impactGroundMark;
    private CpuParticles3D? _chargeSparks;
    private CpuParticles3D? _unwindSparks;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _chargePos = Context.CasterPos + Vector3.Up * (1.25f * _scale);
        _targetHitPos = Context.TargetPos + Vector3.Up * (1.05f * _scale);

        Vector3 delta = _targetHitPos - _chargePos;
        if (delta.LengthSquared() < 0.04f)
        {
            _aimDir = Vector3.Forward;
            _distToTarget = 4.0f * _scale;
            _targetHitPos = _chargePos + _aimDir * _distToTarget;
        }
        else
        {
            _distToTarget = delta.Length();
            _aimDir = delta / _distToTarget;
        }

        // Drill straight through TargetPos and all affected line tiles
        float furthestAlongLine = _distToTarget;
        IReadOnlyList<Vector3> affected = GetImpactPoints();
        for (int i = 0; i < affected.Count; i++)
        {
            Vector3 pt = affected[i] + Vector3.Up * (1.05f * _scale);
            float proj = (pt - _chargePos).Dot(_aimDir);
            if (proj > furthestAlongLine)
            {
                furthestAlongLine = proj;
            }
        }

        _beamMaxLength = furthestAlongLine + 0.45f * _scale;
        Basis aligned = BuildAlignedYBasis(_aimDir);
        _beamRight = aligned.X;
        _beamUp = aligned.Z;

        SetupPhase1FocusCharge();
        SetupPhase2LaserAndCorkscrew();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.34f, -2.6f);

        CpuParticles3D impactBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.2f * _scale,
            speedMax: 8.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: Colors.White,
            endColor: MagentaHelixPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f * _scale, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        impactBurst.Position = _targetHitPos;
        AddChild(impactBurst);

        CpuParticles3D goldPiercingSparks = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.65f,
            speedMin: 2.4f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: LaserCorePalette.Primary,
            endColor: LaserCorePalette.Secondary,
            gravity: Vector3.Zero,
            spread: 45.0f,
            starSprite: true,
            additive: true);
        goldPiercingSparks.Direction = _aimDir;
        goldPiercingSparks.Position = _targetHitPos;
        AddChild(goldPiercingSparks);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D lineBurst = VfxPrimitives.CreateParticleBurst(
                count: 16,
                lifetime: 0.54f,
                speedMin: 1.8f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: LaserCorePalette.Core,
                endColor: MagentaHelixPalette.Primary,
                gravity: new Vector3(0.0f, -1.6f * _scale, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            lineBurst.Position = points[i] + Vector3.Up * (0.95f * _scale);
            AddChild(lineBurst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1Charge(t);
        UpdatePhase2LaserAndCorkscrew(t);
        UpdatePhase2PiercingRingsAndImpact(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupPhase1FocusCharge()
    {
        _chargeCore = VfxPrimitives.CreateEnergySphere(
            radius: 0.15f * _scale,
            palette: LaserCorePalette,
            emission: 6.2f,
            displaceAmp: 0.02f);
        _chargeCore.Position = _chargePos;
        AddChild(_chargeCore);

        _chargeHalo = VfxPrimitives.CreateEnergySphere(
            radius: 0.28f * _scale,
            palette: MagentaHelixPalette,
            emission: 3.8f,
            displaceAmp: 0.05f);
        _chargeHalo.Position = _chargePos;
        AddChild(_chargeHalo);

        _focusRings.Clear();
        for (int i = 0; i < FocusRingCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? MagentaHelixPalette : LaserCorePalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.52f * _scale,
                outerRadius: 0.72f * _scale,
                palette: pal,
                emission: 3.8f);
            ring.Visible = false;
            AddChild(ring);
            _focusRings.Add(ring);
        }
    }

    private void SetupPhase2LaserAndCorkscrew()
    {
        _laserCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.08f * _scale,
            bottomRadius: 0.08f * _scale,
            height: _beamMaxLength,
            palette: LaserCorePalette,
            emission: 3.0f,
            scroll: new Vector2(0.0f, -9.0f));
        VfxPrimitives.SetShaderParam(_laserCore, "fresnel_power", 1.0f);
        _laserCore.Visible = false;
        AddChild(_laserCore);

        _corkscrewRibbon = VfxPrimitives.CreateDynamicRibbon(
            palette: MagentaHelixPalette,
            emission: 2.4f,
            jitterAmp: 0.03f);
        VfxPrimitives.SetShaderParam(_corkscrewRibbon, "scroll_speed", 9.0f);
        VfxPrimitives.SetShaderParam(_corkscrewRibbon, "core_width", 0.34f);
        _corkscrewRibbon.Visible = false;
        AddChild(_corkscrewRibbon);

        _piercingRings.Clear();
        for (int i = 0; i < PiercingRingCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? MagentaHelixPalette : LaserCorePalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.40f * _scale,
                outerRadius: 0.78f * _scale,
                palette: pal,
                emission: 4.4f);
            ring.Visible = false;
            AddChild(ring);
            _piercingRings.Add(ring);
        }

        _impactFlashSphere = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: MagentaHelixPalette,
            emission: 4.8f,
            displaceAmp: 0.09f);
        _impactFlashSphere.Position = _targetHitPos;
        _impactFlashSphere.Visible = false;
        AddChild(_impactFlashSphere);

        _impactGroundMark = VfxPrimitives.CreateGroundMark(
            radius: 1.75f * _scale,
            palette: MagentaHelixPalette,
            patternType: 2,
            emission: 2.8f);
        _impactGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _impactGroundMark.Visible = false;
        AddChild(_impactGroundMark);
    }

    private void SetupParticlesAndLights()
    {
        _chargeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.32f,
            speedMin: 0.3f * _scale,
            speedMax: 0.9f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Colors.White,
            endColor: MagentaHelixPalette.Primary,
            gravity: Vector3.Zero,
            direction: _aimDir,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargeSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _chargeSparks.EmissionSphereRadius = 0.95f * _scale;
        _chargeSparks.RadialAccelMin = -9.5f * _scale;
        _chargeSparks.RadialAccelMax = -5.5f * _scale;
        _chargeSparks.Position = _chargePos;
        _chargeSparks.Emitting = false;
        AddChild(_chargeSparks);

        _unwindSparks = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.58f,
            speedMin: 0.8f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: LaserCorePalette.Primary,
            endColor: MagentaHelixPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 160.0f,
            starSprite: true,
            additive: true);
        _unwindSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _unwindSparks.EmissionBoxExtents = new Vector3(0.55f * _scale, 0.55f * _scale, _beamMaxLength * 0.45f);
        Vector3 upRef = Mathf.Abs(_aimDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        _unwindSparks.Transform = new Transform3D(
            Basis.LookingAt(_aimDir, upRef),
            _chargePos + _aimDir * (_beamMaxLength * 0.48f));
        _unwindSparks.Emitting = false;
        AddChild(_unwindSparks);

        _casterLight = VfxPrimitives.CreateDynamicLight(LaserCorePalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _casterLight.Position = _chargePos;
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(MagentaHelixPalette.LightColor, energy: 0.0f, range: 13.0f * _scale);
        _impactLight.Position = _targetHitPos;
        AddChild(_impactLight);
    }

    private void UpdatePhase1Charge(float t)
    {
        float chargeU = VfxKit.Clamp01(t / ChargeEndTime);
        float coreFade = t <= ChargeEndTime
            ? 1.0f
            : 1.0f - VfxKit.SmoothStep(ChargeEndTime, ChargeEndTime + 0.14f, t);

        if (_chargeCore is not null && _chargeHalo is not null)
        {
            _chargeCore.Visible = coreFade > 0.01f;
            _chargeHalo.Visible = coreFade > 0.01f;
            if (coreFade > 0.01f)
            {
                float pulse = 0.86f + 0.34f * Mathf.Abs(Mathf.Sin(t * 28.0f));
                float grow = Mathf.Lerp(0.45f, 1.35f, VfxKit.EaseOutCubic(chargeU)) * pulse * coreFade;
                _chargeCore.Scale = Vector3.One * grow;
                _chargeHalo.Scale = Vector3.One * (grow * 1.15f);
                VfxPrimitives.SetShaderParam(_chargeCore, "emission_strength", (4.5f + 3.5f * chargeU) * coreFade);
                VfxPrimitives.SetShaderParam(_chargeHalo, "alpha_scale", 0.85f * coreFade);
            }
        }

        // Tightening concentric magenta-gold focusing rings around _chargePos
        Basis ringBasis = BuildAlignedYBasis(_aimDir);
        const float ringCycle = 0.34f;
        for (int i = 0; i < _focusRings.Count; i++)
        {
            MeshInstance3D ring = _focusRings[i];
            float age = t - i * 0.13f;
            if (age <= 0.0f || age >= ringCycle || t > ChargeEndTime + 0.04f)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / ringCycle);
            float contract = Mathf.Lerp(1.85f, 0.22f, VfxKit.EaseInCubic(u));
            float alpha = VfxKit.SmoothStep(0.0f, 0.20f, u) * (1.0f - VfxKit.SmoothStep(0.75f, 1.0f, u));
            Basis b = ringBasis.Rotated(_aimDir, (i % 2 == 0 ? 1.0f : -1.0f) * t * 5.0f);

            ring.Visible = alpha > 0.01f;
            ring.Transform = new Transform3D(
                new Basis(b.X * contract, b.Y, b.Z * contract),
                _chargePos + _aimDir * (0.28f * _scale * (1.0f - u)));
            ApplyRingAlpha(ring, i % 2 == 0 ? MagentaHelixPalette.Primary : LaserCorePalette.Primary, alpha, 3.8f);
        }
    }

    private void UpdatePhase2LaserAndCorkscrew(float t)
    {
        if (_laserCore is null || _corkscrewRibbon is null)
        {
            return;
        }

        if (t < ChargeEndTime || t >= Duration)
        {
            _laserCore.Visible = false;
            _corkscrewRibbon.Visible = false;
            return;
        }

        float fireAge = t - ChargeEndTime;
        float drillSpan = ImpactTime - ChargeEndTime;

        float currentLength;
        if (t <= ImpactTime)
        {
            float drillU = VfxKit.EaseOutCubic(VfxKit.Clamp01(fireAge / drillSpan));
            currentLength = Mathf.Lerp(0.35f * _scale, _distToTarget, drillU);
        }
        else
        {
            float pierceU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.14f));
            currentLength = Mathf.Lerp(_distToTarget, _beamMaxLength, pierceU);
        }

        float lengthFrac = VfxKit.Clamp01(currentLength / _beamMaxLength);

        // Phase 3 (1.75-2.35s): corkscrew unwinds and laser vanishes in violet-gold sparks
        float unwindU = VfxKit.Clamp01((t - UnwindStartTime) / (Duration - UnwindStartTime));
        float laserRadiusMul = Mathf.Lerp(1.0f, 0.05f, VfxKit.EaseInCubic(unwindU));
        float laserAlpha = 1.0f - VfxKit.SmoothStep(UnwindStartTime + 0.08f, Duration - 0.10f, t);

        Basis baseBasis = BuildAlignedYBasis(_aimDir);
        Vector3 mid = _chargePos + _aimDir * (currentLength * 0.5f);
        float pulse = 0.94f + 0.12f * Mathf.Sin(t * 50.0f);

        _laserCore.Visible = laserAlpha > 0.01f;
        _laserCore.Transform = new Transform3D(
            new Basis(baseBasis.X * (laserRadiusMul * pulse), baseBasis.Y * lengthFrac, baseBasis.Z * (laserRadiusMul * pulse)),
            mid);
        VfxPrimitives.SetShaderParam(_laserCore, "alpha_scale", laserAlpha);
        VfxPrimitives.SetShaderParam(_laserCore, "emission_strength", 3.0f * laserAlpha);

        // High-frequency royal-violet corkscrew spiral ribbon (8.5 full twists)
        float ribbonAlpha = VfxKit.Clamp01(fireAge / 0.05f) * (1.0f - VfxKit.SmoothStep(UnwindStartTime + 0.05f, Duration, t));
        if (ribbonAlpha <= 0.01f || currentLength < 0.25f * _scale)
        {
            _corkscrewRibbon.Visible = false;
            return;
        }

        _corkscrewRibbon.Visible = true;
        float twists = Mathf.Lerp(8.5f, 3.8f, unwindU);
        float spin = -fireAge * 26.0f;
        float unwindExpand = 1.0f + 1.45f * VfxKit.EaseOutCubic(unwindU);

        for (int s = 0; s < HelixSamples; s++)
        {
            float u = s / (float)(HelixSamples - 1);
            float dist = u * currentLength;
            float taper = Mathf.Sin(u * Mathf.Pi * 0.94f + 0.06f);
            float radius = (0.46f * _scale) * (0.45f + 0.55f * taper) * unwindExpand;
            float angle = spin + u * twists * Mathf.Tau;

            Vector3 radialOffset = (_beamRight * Mathf.Cos(angle) + _beamUp * Mathf.Sin(angle)) * radius;
            _helixBuffer[s] = _chargePos + _aimDir * dist + radialOffset;
        }

        float w = Mathf.Lerp(0.16f, 0.05f, unwindU) * _scale * ribbonAlpha;
        VfxPrimitives.UpdateRibbon(_corkscrewRibbon, _helixBuffer, w * 0.75f, w);
        VfxPrimitives.SetShaderParam(_corkscrewRibbon, "alpha_scale", ribbonAlpha);
        VfxPrimitives.SetShaderParam(_corkscrewRibbon, "emission_strength", 2.4f * ribbonAlpha);
    }

    private void UpdatePhase2PiercingRingsAndImpact(float t)
    {
        Basis ringBasis = BuildAlignedYBasis(_aimDir);
        const float ringLife = 0.48f;

        for (int i = 0; i < _piercingRings.Count; i++)
        {
            MeshInstance3D ring = _piercingRings[i];
            float frac = 0.28f + i * 0.26f;
            float trigger = Mathf.Lerp(ChargeEndTime + 0.04f, ImpactTime + 0.12f, i / (float)(PiercingRingCount - 1));
            float age = t - trigger;

            if (age <= 0.0f || age >= ringLife)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / ringLife);
            float expand = Mathf.Lerp(0.38f, 2.25f, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            Vector3 pos = _chargePos + _aimDir * (_distToTarget * frac);

            ring.Visible = alpha > 0.01f;
            ring.Transform = new Transform3D(
                new Basis(ringBasis.X * expand, ringBasis.Y, ringBasis.Z * expand),
                pos);
            ApplyRingAlpha(ring, i % 2 == 0 ? MagentaHelixPalette.Primary : LaserCorePalette.Primary, alpha, 4.4f);
        }

        if (_impactFlashSphere is not null)
        {
            if (t < ImpactTime || t >= Duration)
            {
                _impactFlashSphere.Visible = false;
            }
            else
            {
                float age = t - ImpactTime;
                float u = VfxKit.Clamp01(age / 0.72f);
                float dissolve = VfxKit.SmoothStep(0.35f, 0.85f, age);
                float alpha = (1.0f - dissolve) * 0.86f;
                float radius = Mathf.Lerp(0.25f, 0.75f, VfxKit.EaseOutCubic(u)) * _scale;

                _impactFlashSphere.Visible = alpha > 0.01f;
                _impactFlashSphere.Scale = Vector3.One * radius;
                VfxPrimitives.SetShaderParam(_impactFlashSphere, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_impactFlashSphere, "dissolve", dissolve * 0.90f);
                VfxPrimitives.SetShaderParam(_impactFlashSphere, "emission_strength", 2.4f * (1.0f - 0.5f * dissolve));
            }
        }

        if (_impactGroundMark is not null)
        {
            if (t < ImpactTime)
            {
                _impactGroundMark.Visible = false;
            }
            else
            {
                float age = t - ImpactTime;
                float prog = VfxKit.Clamp01(age / 0.20f);
                float fade = 1.0f - VfxKit.SmoothStep(UnwindStartTime, Duration, t);
                _impactGroundMark.Visible = fade > 0.01f;
                VfxPrimitives.SetShaderParam(_impactGroundMark, "progress", prog);
                VfxPrimitives.SetShaderParam(_impactGroundMark, "fade", fade);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_chargeSparks is not null)
        {
            _chargeSparks.Emitting = t >= 0.02f && t < ChargeEndTime;
        }

        if (_unwindSparks is not null)
        {
            _unwindSparks.Emitting = t >= UnwindStartTime - 0.05f && t < Duration - 0.14f;
        }

        if (_casterLight is not null)
        {
            if (t < ChargeEndTime)
            {
                float u = VfxKit.Clamp01(t / ChargeEndTime);
                _casterLight.LightEnergy = Mathf.Lerp(1.2f, 5.2f, u) * (0.80f + 0.40f * VfxKit.Flicker(t, 28.0f));
            }
            else
            {
                float fade = 1.0f - VfxKit.SmoothStep(UnwindStartTime, Duration, t);
                _casterLight.LightEnergy = 4.4f * fade;
            }
        }

        if (_impactLight is not null)
        {
            if (t < ImpactTime)
            {
                _impactLight.LightEnergy = 0.0f;
            }
            else
            {
                float spike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.44f) * 9.8f;
                float fade = 1.0f - VfxKit.SmoothStep(UnwindStartTime, Duration, t);
                _impactLight.LightEnergy = spike * fade;
            }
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
