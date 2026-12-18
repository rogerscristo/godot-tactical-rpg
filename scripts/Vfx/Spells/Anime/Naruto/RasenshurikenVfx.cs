using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Naruto-inspired Wind Style: Rasenshuriken VFX:
/// builds a hyper-compressed swirling cyan-white Rasengan core sprouted with 4 huge spinning
/// translucent shuriken blades and whining wind rings above the caster, rockets dead-straight
/// into the target trailing a spiraling wind wake, and detonates into a colossal 3.4m
/// wind-vortex dome shredded from within by 8 criss-crossing micro-wind slash ribbons.
/// </summary>
[VfxSpell("rasenshuriken")]
public partial class RasenshurikenVfx : VfxBaseEffect
{
    private const float Phase1End = 0.65f;
    private const float Phase2End = 1.05f;
    private const float BladeSpinRate = 22.0f;
    private const int BladeCount = 4;
    private const int ChargeRingCount = 3;
    private const int WakeSamples = 20;
    private const int MicroSlashCount = 8;
    private const int MicroSlashSamples = 8;

    private static readonly VfxPalette RasenCorePalette = new(
        Core: new Color(0.98f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.42f, 0.94f, 1.00f, 1.0f),
        Secondary: new Color(0.12f, 0.62f, 0.96f, 1.0f),
        DarkAccent: new Color(0.04f, 0.16f, 0.30f, 1.0f),
        LightColor: new Color(0.68f, 0.97f, 1.00f, 1.0f));

    private static readonly VfxPalette BladeWhiteCyanPalette = new(
        Core: new Color(1.00f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.42f, 0.90f, 1.00f, 1.0f),
        Secondary: new Color(0.06f, 0.62f, 0.96f, 1.0f),
        DarkAccent: new Color(0.06f, 0.24f, 0.36f, 1.0f),
        LightColor: new Color(0.84f, 0.99f, 1.00f, 1.0f));

    private static readonly VfxPalette VortexCyanPalette = new(
        Core: new Color(0.88f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.15f, 0.78f, 1.00f, 1.0f),
        Secondary: new Color(0.04f, 0.36f, 0.86f, 1.0f),
        DarkAccent: new Color(0.03f, 0.14f, 0.30f, 1.0f),
        LightColor: new Color(0.45f, 0.90f, 1.00f, 1.0f));

    private static readonly VfxPalette MicroSlashCyanPalette = new(
        Core: new Color(0.92f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.08f, 0.72f, 1.00f, 1.0f),
        Secondary: new Color(0.02f, 0.28f, 0.84f, 1.0f),
        DarkAccent: new Color(0.02f, 0.10f, 0.28f, 1.0f),
        LightColor: new Color(0.32f, 0.86f, 1.00f, 1.0f));

    private readonly List<MeshInstance3D> _blades = new();
    private readonly List<MeshInstance3D> _chargeRings = new();
    private readonly List<MeshInstance3D> _microSlashes = new();
    private readonly Vector3[] _wakeBuffer = new Vector3[WakeSamples];
    private readonly Vector3[] _microBuffer = new Vector3[MicroSlashSamples];

    private float _scale;
    private Vector3 _casterHover;
    private Vector3 _targetCenter;

    private Node3D? _shurikenAssembly;
    private MeshInstance3D? _coreInnerSphere;
    private MeshInstance3D? _coreOuterSphere;
    private MeshInstance3D? _flightWakeRibbon;

    private MeshInstance3D? _vortexInnerSphere;
    private MeshInstance3D? _vortexOuterDome;
    private MeshInstance3D? _groundGaleRingA;
    private MeshInstance3D? _groundGaleRingB;
    private MeshInstance3D? _groundVortexMark;

    private CpuParticles3D? _chargeWisps;
    private CpuParticles3D? _vortexSparks;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterHover = Context.CasterPos + Vector3.Up * (1.4f * _scale);
        _targetCenter = Context.TargetPos + Vector3.Up * (0.9f * _scale);

        _blades.Clear();
        _chargeRings.Clear();
        _microSlashes.Clear();

        SetupShurikenProjectile();
        SetupChargeWindRings();
        SetupVortexDetonation();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.42f, -3.0f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.2f * _scale,
            speedMax: 8.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: RasenCorePalette.Core,
            endColor: RasenCorePalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = _targetCenter;
        AddChild(burst);

        CpuParticles3D windBurst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.85f,
            speedMin: 2.6f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.52f * _scale,
            startColor: new Color(BladeWhiteCyanPalette.Primary.R, BladeWhiteCyanPalette.Primary.G, BladeWhiteCyanPalette.Primary.B, 0.65f),
            endColor: new Color(RasenCorePalette.Secondary.R, RasenCorePalette.Secondary.G, RasenCorePalette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: true);
        windBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(windBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        Vector3 shurikenPos = ComputeShurikenPosition(t);

        UpdateShurikenProjectile(t, shurikenPos);
        UpdateChargeWindRings(t);
        UpdateFlightWakeRibbon(t, shurikenPos);
        UpdateVortexDetonation(t);
        UpdateMicroSlashes(t);
        UpdateParticlesAndLight(t, shurikenPos);
    }

    private void SetupShurikenProjectile()
    {
        _shurikenAssembly = new Node3D
        {
            Position = _casterHover
        };
        AddChild(_shurikenAssembly);

        // Dense blinding white Rasengan nucleus
        _coreInnerSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.22f * _scale,
            palette: BladeWhiteCyanPalette,
            emission: 4.6f,
            displaceAmp: 0.03f * _scale);
        VfxPrimitives.SetShaderParam(_coreInnerSphere, "scroll_speed", new Vector2(2.6f, -3.4f));
        VfxPrimitives.SetShaderParam(_coreInnerSphere, "fresnel_power", 1.2f);
        _shurikenAssembly.AddChild(_coreInnerSphere);

        // Outer turbulent swirling cyan-white chakra shell
        _coreOuterSphere = VfxPrimitives.CreateEnergySphere(
            radius: 0.38f * _scale,
            palette: RasenCorePalette,
            emission: 3.3f,
            displaceAmp: 0.07f * _scale);
        VfxPrimitives.SetShaderParam(_coreOuterSphere, "scroll_speed", new Vector2(-3.2f, 2.8f));
        VfxPrimitives.SetShaderParam(_coreOuterSphere, "fresnel_power", 1.8f);
        _shurikenAssembly.AddChild(_coreOuterSphere);

        // 4 huge curved translucent white-cyan shuriken blades at 0, 90, 180, 270 deg
        for (int i = 0; i < BladeCount; i++)
        {
            MeshInstance3D blade = VfxPrimitives.CreateSlashArc(
                radius: 1.15f * _scale,
                arcAngleDeg: 82.0f,
                thickness: 0.46f * _scale,
                palette: BladeWhiteCyanPalette,
                emission: 2.2f);
            blade.Rotation = new Vector3(0.0f, i * Mathf.Pi * 0.5f, 0.0f);
            // Set high trail_length + calibrated progress so the full razor crescent glows
            VfxPrimitives.SetShaderParam(blade, "trail_length", 4.0f);
            VfxPrimitives.SetShaderParam(blade, "progress", 0.22f);
            VfxPrimitives.SetShaderParam(blade, "noise_scale", 7.5f);
            _shurikenAssembly.AddChild(blade);
            _blades.Add(blade);
        }

        _flightWakeRibbon = VfxPrimitives.CreateDynamicRibbon(BladeWhiteCyanPalette, emission: 3.8f, jitterAmp: 0.07f);
        _flightWakeRibbon.Visible = false;
        VfxPrimitives.SetShaderParam(_flightWakeRibbon, "scroll_speed", 7.5f);
        VfxPrimitives.SetShaderParam(_flightWakeRibbon, "core_width", 0.32f);
        AddChild(_flightWakeRibbon);
    }

    private void SetupChargeWindRings()
    {
        for (int i = 0; i < ChargeRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.45f * _scale,
                outerRadius: 0.78f * _scale,
                palette: RasenCorePalette,
                emission: 3.0f);
            ring.Position = _casterHover;
            AddChild(ring);
            _chargeRings.Add(ring);
        }
    }

    private void SetupVortexDetonation()
    {
        // Unit-radius base spheres scaled smoothly up to radius = 1.85f * _scale
        _vortexInnerSphere = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: VortexCyanPalette,
            emission: 1.85f,
            displaceAmp: 0.03f);
        _vortexInnerSphere.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _vortexInnerSphere.Visible = false;
        VfxPrimitives.SetShaderParam(_vortexInnerSphere, "noise_scale", 9.5f);
        VfxPrimitives.SetShaderParam(_vortexInnerSphere, "scroll_speed", new Vector2(11.0f, -1.0f));
        VfxPrimitives.SetShaderParam(_vortexInnerSphere, "fresnel_power", 1.75f);
        VfxPrimitives.SetShaderParam(_vortexInnerSphere, "hollow_center", 0.72f);
        VfxPrimitives.SetShaderParam(_vortexInnerSphere, "alpha_scale", 0.45f);
        AddChild(_vortexInnerSphere);

        _vortexOuterDome = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: VortexCyanPalette,
            emission: 1.55f,
            displaceAmp: 0.03f);
        _vortexOuterDome.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _vortexOuterDome.Visible = false;
        VfxPrimitives.SetShaderParam(_vortexOuterDome, "noise_scale", 9.5f);
        VfxPrimitives.SetShaderParam(_vortexOuterDome, "scroll_speed", new Vector2(11.0f, -1.0f));
        VfxPrimitives.SetShaderParam(_vortexOuterDome, "fresnel_power", 2.0f);
        VfxPrimitives.SetShaderParam(_vortexOuterDome, "hollow_center", 0.72f);
        VfxPrimitives.SetShaderParam(_vortexOuterDome, "alpha_scale", 0.50f);
        AddChild(_vortexOuterDome);

        // Dual ground gale shockwaves
        _groundGaleRingA = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.95f * _scale, BladeWhiteCyanPalette, emission: 2.0f);
        _groundGaleRingA.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _groundGaleRingA.Visible = false;
        AddChild(_groundGaleRingA);

        _groundGaleRingB = VfxPrimitives.CreateShockRing(0.38f * _scale, 0.85f * _scale, RasenCorePalette, emission: 2.4f);
        _groundGaleRingB.Position = Context.TargetPos + new Vector3(0.0f, 0.11f, 0.0f);
        _groundGaleRingB.Visible = false;
        AddChild(_groundGaleRingB);

        _groundVortexMark = VfxPrimitives.CreateGroundMark(3.2f * _scale, RasenCorePalette, patternType: 5, emission: 1.3f);
        _groundVortexMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _groundVortexMark.Visible = false;
        AddChild(_groundVortexMark);

        // 8 rapid criss-crossing micro-wind slash ribbons with crisp cyan contrast inside the dome
        for (int i = 0; i < MicroSlashCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? MicroSlashCyanPalette : VortexCyanPalette;
            MeshInstance3D slash = VfxPrimitives.CreateDynamicRibbon(pal, emission: 2.8f, jitterAmp: 0.03f);
            slash.Visible = false;
            VfxPrimitives.SetShaderParam(slash, "core_width", 0.22f);
            VfxPrimitives.SetShaderParam(slash, "fade_ends", 0.12f);
            VfxPrimitives.SetShaderParam(slash, "scroll_speed", 8.5f);
            AddChild(slash);
            _microSlashes.Add(slash);
        }
    }

    private void SetupParticlesAndLight()
    {
        _chargeWisps = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.42f,
            speedMin: 1.4f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: BladeWhiteCyanPalette.Core,
            endColor: RasenCorePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _chargeWisps.Position = _casterHover;
        _chargeWisps.Emitting = false;
        AddChild(_chargeWisps);

        _vortexSparks = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.65f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: BladeWhiteCyanPalette.Core,
            endColor: RasenCorePalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _vortexSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _vortexSparks.EmissionRingRadius = 2.6f * _scale;
        _vortexSparks.EmissionRingInnerRadius = 0.4f * _scale;
        _vortexSparks.Position = Context.TargetPos + Vector3.Up * (0.9f * _scale);
        _vortexSparks.Emitting = false;
        AddChild(_vortexSparks);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(RasenCorePalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _dynamicLight.Position = _casterHover;
        AddChild(_dynamicLight);
    }

    private Vector3 ComputeShurikenPosition(float t)
    {
        if (t <= Phase1End)
        {
            return _casterHover;
        }

        float flightU = VfxKit.Clamp01((t - Phase1End) / (Phase2End - Phase1End));
        float speedBlend = Mathf.Lerp(flightU, VfxKit.EaseInCubic(flightU), 0.25f);
        return _casterHover.Lerp(_targetCenter, speedBlend);
    }

    private void UpdateShurikenProjectile(float t, Vector3 pos)
    {
        if (_shurikenAssembly is null)
        {
            return;
        }

        float postImpactU = t >= Phase2End ? VfxKit.Clamp01((t - Phase2End) / 0.45f) : 0.0f;
        float coreFade = 1.0f - VfxKit.Clamp01((t - Phase2End) / 0.18f);
        float bladePostFade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, postImpactU);

        if (t > Phase2End + 0.45f || bladePostFade <= 0.01f)
        {
            _shurikenAssembly.Visible = false;
            return;
        }

        _shurikenAssembly.Visible = true;
        _shurikenAssembly.Position = pos;

        // Slight dramatic tilt so blades read crisply from tactical camera while spinning at 22 rad/s
        const float tiltX = 0.30f;
        float tiltZ = Mathf.Sin(t * 9.0f) * 0.06f;
        _shurikenAssembly.Rotation = new Vector3(tiltX, t * BladeSpinRate, tiltZ);

        float coreBuild = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.36f));
        float corePulse = 1.0f + 0.08f * Mathf.Sin(t * 32.0f);
        float coreScale = Mathf.Lerp(0.18f, 1.0f, coreBuild) * corePulse * coreFade;

        if (_coreInnerSphere is not null)
        {
            _coreInnerSphere.Visible = coreFade > 0.01f;
            _coreInnerSphere.Scale = Vector3.One * Mathf.Max(0.04f, coreScale);
            VfxPrimitives.SetShaderParam(_coreInnerSphere, "alpha_scale", coreFade);
        }

        if (_coreOuterSphere is not null)
        {
            _coreOuterSphere.Visible = coreFade > 0.01f;
            _coreOuterSphere.Scale = Vector3.One * Mathf.Max(0.04f, coreScale);
            VfxPrimitives.SetShaderParam(_coreOuterSphere, "alpha_scale", 0.92f * coreFade);
        }

        // Blades sprout outward starting around t=0.10s, lock at 1.0x, then expand 1.0x -> 2.65x over 0.45s post-impact
        float bladeSprout = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.10f) / 0.45f));
        float bladeExpand = t >= Phase2End ? Mathf.Lerp(1.0f, 2.65f, VfxKit.EaseOutCubic(postImpactU)) : 1.0f;
        float bladeAlpha = VfxKit.SmoothStep(0.08f, 0.24f, t) * bladePostFade;
        float bladeScale = Mathf.Max(0.04f, bladeSprout * bladeExpand);

        for (int i = 0; i < _blades.Count; i++)
        {
            MeshInstance3D blade = _blades[i];
            blade.Visible = bladeAlpha > 0.01f;
            blade.Scale = new Vector3(bladeScale, 1.0f, bladeScale);
            VfxPrimitives.SetShaderParam(blade, "alpha_scale", bladeAlpha * 0.95f);
            VfxPrimitives.SetShaderParam(blade, "emission_strength", 2.2f * (0.85f + 0.25f * Mathf.Sin(t * 24.0f + i)));
        }
    }

    private void UpdateChargeWindRings(float t)
    {
        for (int i = 0; i < _chargeRings.Count; i++)
        {
            MeshInstance3D ring = _chargeRings[i];
            float cycleStart = i * 0.18f;
            float u = (t - cycleStart) / 0.42f;
            if (t > Phase1End + 0.05f || u < 0.0f || u > 1.0f)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float rScale = Mathf.Lerp(2.1f, 0.45f, VfxKit.EaseOutCubic(u));
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, 0.22f) * (1.0f - VfxKit.SmoothStep(Phase1End - 0.08f, Phase1End + 0.05f, t));
            ring.Position = _casterHover + new Vector3(0.0f, (u - 0.5f) * 0.35f * _scale, 0.0f);
            ring.Scale = new Vector3(rScale, 1.0f, rScale);
            ring.Rotation = new Vector3(
                0.28f * Mathf.Sin(i * 2.1f + t * 5.0f),
                t * 14.0f + i * 1.4f,
                0.28f * Mathf.Cos(i * 1.7f + t * 4.5f));
            ApplyRingAlpha(ring, RasenCorePalette.Primary, alpha * 0.85f, 3.0f);
        }
    }

    private void UpdateFlightWakeRibbon(float t, Vector3 shurikenPos)
    {
        if (_flightWakeRibbon is null)
        {
            return;
        }

        if (t < Phase1End + 0.02f || t > Phase2End + 0.22f)
        {
            _flightWakeRibbon.Visible = false;
            return;
        }

        float flightSpan = Phase2End - Phase1End;
        float headU = VfxKit.Clamp01((t - Phase1End) / flightSpan);
        float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - Phase1End - 0.06f) / (flightSpan + 0.14f)));
        if (headU - tailU < 0.02f)
        {
            _flightWakeRibbon.Visible = false;
            return;
        }

        Vector3 dir = (_targetCenter - _casterHover);
        Vector3 fwd = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 side = VfxKit.HorizontalPerpendicular(fwd);
        Vector3 up = side.Cross(fwd).Normalized();

        for (int i = 0; i < WakeSamples; i++)
        {
            float frac = i / (float)(WakeSamples - 1);
            float u = Mathf.Lerp(tailU, headU, frac);
            Vector3 axis = _casterHover.Lerp(_targetCenter, u);
            float spiralAngle = u * 18.0f - t * 26.0f;
            float spiralR = 0.26f * _scale * (1.0f - frac * 0.65f) * Mathf.Sin(Mathf.Pi * frac);
            _wakeBuffer[i] = axis + (side * Mathf.Cos(spiralAngle) + up * Mathf.Sin(spiralAngle)) * spiralR;
        }

        // Ensure tip connects directly to current shuriken position before impact
        if (t <= Phase2End)
        {
            _wakeBuffer[WakeSamples - 1] = shurikenPos;
        }

        float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Phase2End + 0.22f, t);
        _flightWakeRibbon.Visible = fade > 0.02f;
        VfxPrimitives.UpdateRibbon(_flightWakeRibbon, _wakeBuffer, 0.12f * _scale * fade, 0.68f * _scale * fade);
        VfxPrimitives.SetShaderParam(_flightWakeRibbon, "alpha_scale", fade * 0.95f);
    }

    private void UpdateVortexDetonation(float t)
    {
        if (t < Phase2End)
        {
            if (_vortexInnerSphere is not null) _vortexInnerSphere.Visible = false;
            if (_vortexOuterDome is not null) _vortexOuterDome.Visible = false;
            if (_groundGaleRingA is not null) _groundGaleRingA.Visible = false;
            if (_groundGaleRingB is not null) _groundGaleRingB.Visible = false;
            if (_groundVortexMark is not null) _groundVortexMark.Visible = false;
            return;
        }

        float age = t - Phase2End;
        float swellU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.36f));
        float dissolveU = VfxKit.SmoothStep(2.00f, Duration, t);
        float alpha = (1.0f - dissolveU) * VfxKit.Clamp01(age / 0.06f);
        float breath = 1.0f + 0.035f * Mathf.Sin(age * 16.0f);
        float radius = Mathf.Lerp(0.55f, 1.85f, swellU) * _scale * breath;

        if (_vortexInnerSphere is not null)
        {
            _vortexInnerSphere.Visible = alpha > 0.01f;
            _vortexInnerSphere.Scale = new Vector3(radius * 0.92f, radius * 0.62f * 0.92f, radius * 0.92f);
            _vortexInnerSphere.Rotation = new Vector3(0.0f, age * 5.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_vortexInnerSphere, "alpha_scale", 0.45f * alpha);
            VfxPrimitives.SetShaderParam(_vortexInnerSphere, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(_vortexInnerSphere, "emission_strength", Mathf.Lerp(2.1f, 1.5f, swellU));
        }

        if (_vortexOuterDome is not null)
        {
            _vortexOuterDome.Visible = alpha > 0.01f;
            _vortexOuterDome.Scale = new Vector3(radius, radius * 0.62f, radius);
            _vortexOuterDome.Rotation = new Vector3(0.0f, -age * 3.8f, 0.0f);
            VfxPrimitives.SetShaderParam(_vortexOuterDome, "alpha_scale", 0.50f * alpha);
            VfxPrimitives.SetShaderParam(_vortexOuterDome, "dissolve", dissolveU * 0.95f);
            VfxPrimitives.SetShaderParam(_vortexOuterDome, "emission_strength", 1.55f);
        }

        UpdateGroundGaleRing(_groundGaleRingA, age, 0.0f, 0.78f, 4.3f, BladeWhiteCyanPalette.Core, 2.0f);
        UpdateGroundGaleRing(_groundGaleRingB, age, 0.16f, 0.82f, 3.7f, RasenCorePalette.Primary, 2.4f);

        if (_groundVortexMark is not null)
        {
            float markProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.35f));
            _groundVortexMark.Visible = alpha > 0.01f;
            _groundVortexMark.Rotation = new Vector3(0.0f, -age * 3.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_groundVortexMark, "progress", markProg);
            VfxPrimitives.SetShaderParam(_groundVortexMark, "fade", alpha * 0.9f);
        }
    }

    private void UpdateGroundGaleRing(
        MeshInstance3D? ring,
        float age,
        float delay,
        float life,
        float maxScale,
        Color tint,
        float baseEmission)
    {
        if (ring is null)
        {
            return;
        }

        float localAge = age - delay;
        if (localAge < 0.0f || localAge >= life)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(localAge / life);
        float rScale = Mathf.Lerp(0.45f, maxScale, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = alpha > 0.01f;
        ring.Scale = new Vector3(rScale, 1.0f, rScale);
        ring.Rotation = new Vector3(0.0f, localAge * 7.5f, 0.0f);
        ApplyRingAlpha(ring, tint, alpha, baseEmission);
    }

    private void UpdateMicroSlashes(float t)
    {
        if (t < Phase2End)
        {
            for (int i = 0; i < _microSlashes.Count; i++)
            {
                _microSlashes[i].Visible = false;
            }
            return;
        }

        float domeAge = t - Phase2End;
        float domeGrow = VfxKit.EaseOutCubic(VfxKit.Clamp01(domeAge / 0.32f));
        float domeFade = 1.0f - VfxKit.SmoothStep(2.05f, Duration - 0.05f, t);
        if (domeFade <= 0.02f)
        {
            for (int i = 0; i < _microSlashes.Count; i++)
            {
                _microSlashes[i].Visible = false;
            }
            return;
        }

        float maxDomeR = Mathf.Lerp(0.65f, 1.78f, domeGrow) * _scale;
        const float cyclePeriod = 0.24f;

        for (int i = 0; i < _microSlashes.Count; i++)
        {
            MeshInstance3D slash = _microSlashes[i];
            float localTime = domeAge + i * (cyclePeriod / MicroSlashCount);
            int cycleIdx = Mathf.FloorToInt(localTime / cyclePeriod);
            float cycleU = (localTime - cycleIdx * cyclePeriod) / cyclePeriod;

            // Deterministic pseudo-random slash chord inside the dome
            float a0 = VfxKit.Hash(cycleIdx, i, 13) * Mathf.Tau;
            float a1 = a0 + Mathf.Lerp(1.15f, 2.35f, VfxKit.Hash(cycleIdx, i, 29));
            float r = Mathf.Lerp(0.32f, 0.96f, VfxKit.Hash(cycleIdx, i, 47)) * maxDomeR;
            float y0 = Mathf.Lerp(0.28f, 2.35f, VfxKit.Hash(cycleIdx, i, 61)) * _scale * Mathf.Lerp(0.55f, 1.0f, domeGrow);
            float y1 = Mathf.Lerp(0.28f, 2.35f, VfxKit.Hash(cycleIdx, i, 83)) * _scale * Mathf.Lerp(0.55f, 1.0f, domeGrow);

            Vector3 pStart = Context.TargetPos + new Vector3(Mathf.Cos(a0) * r, y0, Mathf.Sin(a0) * r);
            Vector3 pEnd = Context.TargetPos + new Vector3(Mathf.Cos(a1) * r, y1, Mathf.Sin(a1) * r);
            Vector3 midOffset = (pStart - Context.TargetPos).Normalized() * (0.45f * _scale);
            Vector3 pCtrl = (pStart + pEnd) * 0.5f + midOffset;

            float headU = VfxKit.EaseOutCubic(VfxKit.Clamp01(cycleU * 1.45f));
            float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((cycleU - 0.16f) / 0.84f));
            if (headU - tailU < 0.03f)
            {
                slash.Visible = false;
                continue;
            }

            for (int s = 0; s < MicroSlashSamples; s++)
            {
                float frac = s / (float)(MicroSlashSamples - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                _microBuffer[s] = VfxKit.BezierQuad(pStart, pCtrl, pEnd, u);
            }

            float slashAlpha = VfxKit.Span(cycleU, 0.0f, 1.0f, 0.18f) * domeFade;
            slash.Visible = slashAlpha > 0.02f;
            VfxPrimitives.UpdateRibbon(slash, _microBuffer, 0.05f * _scale * slashAlpha, 0.16f * _scale * slashAlpha);
            VfxPrimitives.SetShaderParam(slash, "alpha_scale", slashAlpha);
        }
    }

    private void UpdateParticlesAndLight(float t, Vector3 shurikenPos)
    {
        if (_chargeWisps is not null)
        {
            _chargeWisps.Position = shurikenPos;
            _chargeWisps.Emitting = t >= 0.06f && t <= Phase2End;
        }

        if (_vortexSparks is not null)
        {
            _vortexSparks.Emitting = t >= Phase2End && t <= 2.25f;
        }

        if (_dynamicLight is not null)
        {
            _dynamicLight.Position = t < Phase2End ? shurikenPos : Context.TargetPos + Vector3.Up * (1.5f * _scale);
            float chargeGlow = VfxKit.Span(t, 0.0f, Phase2End + 0.15f, 0.18f) * 2.0f;
            float impactSpike = VfxKit.Bell(t - Phase2End, 0.04f, 0.50f) * 2.2f;
            float tailFade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);
            _dynamicLight.LightEnergy = (chargeGlow + impactSpike) * tailFade;
        }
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
