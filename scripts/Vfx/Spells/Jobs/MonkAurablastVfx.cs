using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Monk Aurablast / Shockwave VFX: blazing golden-orange chi sphere condenses above
/// caster inside an inward-contracting martial energy halo, launches a surging golden-amber chi wave
/// along the ground line with 5 sequential rising vertical shockwave rings and a trailing energy
/// ribbon, and detonates in a blazing chi-blast sphere and radial ground shockwave at the target.
/// </summary>
[VfxSpell("monk_aurablast")]
public partial class MonkAurablastVfx : VfxBaseEffect
{
    private const int WaveRingCount = 5;
    private const int RibbonSamples = 14;
    private const float ChargeEndTime = 0.42f;
    private const float DetonateEndTime = 1.25f;

    private static readonly VfxPalette ChiCorePalette = new(
        Core: new Color(1.00f, 0.98f, 0.84f, 1.0f),
        Primary: new Color(1.00f, 0.68f, 0.12f, 1.0f),
        Secondary: new Color(0.96f, 0.34f, 0.04f, 1.0f),
        DarkAccent: new Color(0.26f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.78f, 0.28f, 1.0f));

    private static readonly VfxPalette ChiWavePalette = new(
        Core: new Color(1.00f, 0.95f, 0.74f, 1.0f),
        Primary: new Color(1.00f, 0.52f, 0.08f, 1.0f),
        Secondary: new Color(0.90f, 0.22f, 0.02f, 1.0f),
        DarkAccent: new Color(0.22f, 0.06f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.64f, 0.16f, 1.0f));

    private struct VerticalWaveRing
    {
        public MeshInstance3D Node;
        public StandardMaterial3D Material;
        public MeshInstance3D FissureMark;
        public Vector3 BaseGroundPos;
        public float TriggerTime;
    }

    private readonly VerticalWaveRing[] _waveRings = new VerticalWaveRing[WaveRingCount];
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private Vector3 _forward;
    private Vector3 _perp;
    private Vector3 _casterChiPos;
    private Vector3 _targetBlastPos;
    private float _scale;

    private MeshInstance3D? _casterChiSphere;
    private MeshInstance3D? _chargeHalo;
    private StandardMaterial3D? _chargeHaloMat;
    private MeshInstance3D? _chiRibbon;
    private MeshInstance3D? _fissureWakeRibbon;
    private StandardMaterial3D? _fissureWakeMat;
    private MeshInstance3D? _blastSphere;
    private MeshInstance3D? _groundShockRing;
    private StandardMaterial3D? _groundShockMat;
    private MeshInstance3D? _targetGroundMark;
    private OmniLight3D? _chiLight;
    private bool _aftermathSparksSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _aftermathSparksSpawned = false;

        Vector3 delta = Context.TargetPos - Context.CasterPos;
        Vector3 flat = new(delta.X, 0.0f, delta.Z);
        _forward = flat.LengthSquared() > 1e-5f ? flat.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _casterChiPos = Context.CasterPos + Vector3.Up * (0.95f * _scale);
        _targetBlastPos = Context.TargetPos + Vector3.Up * (0.65f * _scale);

        // Phase 1: Blazing golden-orange chi sphere at CasterPos + Vector3.Up * 0.95f
        _casterChiSphere = VfxPrimitives.CreateEnergySphere(0.36f * _scale, ChiCorePalette, emission: 3.8f, displaceAmp: 0.085f);
        _casterChiSphere.Position = _casterChiPos;
        AddChild(_casterChiSphere);

        // Inward-contracting martial energy halo
        _chargeHalo = VfxPrimitives.CreateShockRing(0.75f * _scale, 0.96f * _scale, ChiWavePalette, emission: 3.2f);
        _chargeHalo.Position = _casterChiPos;
        AddChild(_chargeHalo);
        _chargeHaloMat = _chargeHalo.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(ChiWavePalette.Primary, 3.2f);
        _chargeHalo.MaterialOverride = _chargeHaloMat;

        // Phase 2: 5 sequential rising vertical shockwave rings pitched upright facing forward
        float forwardYaw = Mathf.Atan2(_forward.X, _forward.Z);
        for (int i = 0; i < WaveRingCount; i++)
        {
            float frac = (i + 0.5f) / WaveRingCount;
            Vector3 station = Context.CasterPos.Lerp(Context.TargetPos, frac);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.30f * _scale, 0.48f * _scale, ChiWavePalette, emission: 3.5f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D ringMat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(ChiWavePalette.Primary, 3.5f);
            ring.MaterialOverride = ringMat;

            MeshInstance3D fissureMark = VfxPrimitives.CreateGroundMark(0.72f * _scale, ChiWavePalette, patternType: 2, emission: 2.2f);
            fissureMark.Position = station + new Vector3(0.0f, 0.044f, 0.0f);
            fissureMark.Rotation = new Vector3(0.0f, forwardYaw, 0.0f);
            fissureMark.Visible = false;
            AddChild(fissureMark);

            _waveRings[i] = new VerticalWaveRing
            {
                Node = ring,
                Material = ringMat,
                FissureMark = fissureMark,
                BaseGroundPos = station,
                TriggerTime = Mathf.Lerp(ChargeEndTime, ImpactTime - 0.03f, i / (float)(WaveRingCount - 1))
            };
        }

        // Progressive ground fissure wake ribbon along the wave path
        _fissureWakeMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.08f, 0.03f, 0.01f, 0.88f),
            ChiWavePalette.Primary,
            alpha: 0.88f);
        _fissureWakeMat.VertexColorUseAsAlbedo = true;
        _fissureWakeMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _fissureWakeMat.RenderPriority = -1;
        _fissureWakeRibbon = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = _fissureWakeMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_fissureWakeRibbon);

        // Trailing golden energy ribbon racing along ground line
        _chiRibbon = VfxPrimitives.CreateDynamicRibbon(ChiCorePalette, emission: 4.0f, jitterAmp: 0.045f);
        _chiRibbon.Visible = false;
        AddChild(_chiRibbon);

        // Blazing chi-blast detonation sphere & radial ground shockwave at TargetPos
        _blastSphere = VfxPrimitives.CreateEnergySphere(0.72f * _scale, ChiCorePalette, emission: 4.4f, displaceAmp: 0.12f);
        _blastSphere.Position = _targetBlastPos;
        _blastSphere.Visible = false;
        AddChild(_blastSphere);

        _groundShockRing = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.72f * _scale, ChiCorePalette, emission: 3.8f);
        _groundShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _groundShockRing.Visible = false;
        AddChild(_groundShockRing);
        _groundShockMat = _groundShockRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(ChiCorePalette.Primary, 3.8f);
        _groundShockRing.MaterialOverride = _groundShockMat;

        _targetGroundMark = VfxPrimitives.CreateGroundMark(1.35f * _scale, ChiWavePalette, patternType: 2, emission: 2.2f);
        _targetGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _targetGroundMark.Visible = false;
        AddChild(_targetGroundMark);

        _aoeRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aoe = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.42f * _scale, ChiWavePalette, emission: 3.0f);
            aoe.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            aoe.Visible = false;
            AddChild(aoe);
            _aoeRings.Add(aoe);
        }

        _chiLight = VfxPrimitives.CreateDynamicLight(ChiCorePalette.LightColor, energy: 2.4f, range: 7.5f * _scale);
        _chiLight.Position = _casterChiPos;
        AddChild(_chiLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.28f, -2.0f);

        CpuParticles3D blastSparks = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.65f,
            speedMin: 2.6f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: ChiCorePalette.Core,
            endColor: ChiWavePalette.Secondary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        blastSparks.Position = _targetBlastPos;
        AddChild(blastSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterCharge(t);
        UpdateSurgingChiWave(t);
        UpdateDetonation(t);
        UpdateAftermathSparks(t);
        UpdateChiLight(t);
    }

    private void UpdateCasterCharge(float t)
    {
        if (_casterChiSphere is not null)
        {
            if (t < ChargeEndTime)
            {
                float u = VfxKit.Clamp01(t / ChargeEndTime);
                float condenseScale = Mathf.Lerp(1.25f, 0.62f, VfxKit.EaseInCubic(u));
                float pulse = 1.0f + 0.14f * Mathf.Sin(t * 32.0f);
                _casterChiSphere.Visible = true;
                _casterChiSphere.Position = _casterChiPos;
                _casterChiSphere.Scale = Vector3.One * (condenseScale * pulse);
                VfxPrimitives.SetShaderParam(_casterChiSphere, "emission_strength", 2.6f + 3.2f * u);
            }
            else if (t < ImpactTime)
            {
                float launchU = VfxKit.Clamp01((t - ChargeEndTime) / (ImpactTime - ChargeEndTime));
                Vector3 waveHead = _casterChiPos.Lerp(Context.TargetPos + Vector3.Up * (0.48f * _scale), launchU);
                _casterChiSphere.Visible = true;
                _casterChiSphere.Position = waveHead;
                _casterChiSphere.Scale = Vector3.One * Mathf.Lerp(0.65f, 0.92f, launchU);
                VfxPrimitives.SetShaderParam(_casterChiSphere, "emission_strength", 5.2f);
            }
            else
            {
                _casterChiSphere.Visible = false;
            }
        }

        if (_chargeHalo is not null && _chargeHaloMat is not null)
        {
            if (t <= ChargeEndTime)
            {
                float u = VfxKit.Clamp01(t / ChargeEndTime);
                float haloScale = Mathf.Lerp(2.35f, 0.32f, VfxKit.EaseInCubic(u));
                float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.18f);
                _chargeHalo.Visible = alpha > 0.01f;
                _chargeHalo.Position = _casterChiPos;
                _chargeHalo.Scale = new Vector3(haloScale, 1.0f, haloScale);
                _chargeHalo.Rotation = new Vector3(0.20f * Mathf.Sin(t * 6.0f), t * 4.5f, 0.20f * Mathf.Cos(t * 5.0f));
                _chargeHaloMat.AlbedoColor = new Color(ChiWavePalette.Primary.R, ChiWavePalette.Primary.G, ChiWavePalette.Primary.B, alpha);
                _chargeHaloMat.EmissionEnergyMultiplier = 3.2f * alpha;
            }
            else
            {
                _chargeHalo.Visible = false;
            }
        }
    }

    private void UpdateSurgingChiWave(float t)
    {
        // 5 sequential upright shockwave rings pitched perpendicular to ground travel direction
        const float ringLife = 0.42f;
        Basis b = new(_perp, _forward, -Vector3.Up);
        float wakeFade = 1.0f - VfxKit.SmoothStep(DetonateEndTime - 0.15f, Duration - 0.10f, t);

        for (int i = 0; i < WaveRingCount; i++)
        {
            VerticalWaveRing ring = _waveRings[i];
            float age = t - ring.TriggerTime;
            if (age <= 0.0f || age >= ringLife)
            {
                ring.Node.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / ringLife);
                float easeU = VfxKit.EaseOutCubic(u);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);

                float ringScale = Mathf.Lerp(0.55f, 2.35f, easeU);
                float rise = Mathf.Lerp(0.38f, 1.05f, easeU) * _scale;

                ring.Node.Visible = alpha > 0.01f;
                ring.Node.Transform = new Transform3D(
                    new Basis(b.X * ringScale, b.Y, b.Z * ringScale),
                    ring.BaseGroundPos + Vector3.Up * rise);

                ring.Material.AlbedoColor = new Color(ChiWavePalette.Primary.R, ChiWavePalette.Primary.G, ChiWavePalette.Primary.B, alpha);
                ring.Material.EmissionEnergyMultiplier = 3.5f * alpha;
            }

            if (age <= 0.0f || wakeFade <= 0.01f)
            {
                ring.FissureMark.Visible = false;
            }
            else
            {
                float fissureProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.15f));
                ring.FissureMark.Visible = true;
                ring.FissureMark.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, fissureProg);
                VfxPrimitives.SetShaderParam(ring.FissureMark, "progress", fissureProg);
                VfxPrimitives.SetShaderParam(ring.FissureMark, "fade", wakeFade * 0.90f);
            }
        }

        // Progressive ground fissure wake ribbon carved along ground behind the surging wave
        if (_fissureWakeRibbon is not null && _fissureWakeMat is not null)
        {
            if (t < ChargeEndTime || wakeFade <= 0.01f)
            {
                _fissureWakeRibbon.Visible = false;
            }
            else
            {
                float travelSpan = ImpactTime - ChargeEndTime;
                float wakeHeadU = VfxKit.Clamp01((t - ChargeEndTime) / travelSpan);
                if (wakeHeadU < 0.03f)
                {
                    _fissureWakeRibbon.Visible = false;
                }
                else
                {
                    _fissureWakeRibbon.Visible = true;
                    Vector3 gStart = Context.CasterPos + Vector3.Up * 0.055f;
                    Vector3 gEnd = Context.CasterPos.Lerp(Context.TargetPos, wakeHeadU) + Vector3.Up * 0.055f;
                    for (int s = 0; s < RibbonSamples; s++)
                    {
                        float frac = s / (float)(RibbonSamples - 1);
                        float zig = Mathf.Sin(frac * 18.0f) * 0.05f * _scale * Mathf.Sin(frac * Mathf.Pi);
                        _ribbonPoints[s] = gStart.Lerp(gEnd, frac) + _perp * zig;
                    }

                    VfxPrimitives.UpdateRibbon(_fissureWakeRibbon, _ribbonPoints, 0.34f * _scale, 0.44f * _scale);
                    _fissureWakeMat.AlbedoColor = new Color(0.08f, 0.03f, 0.01f, 0.88f * wakeFade);
                    _fissureWakeMat.EmissionEnergyMultiplier = 0.4f * wakeFade;
                }
            }
        }

        // Trailing golden energy ribbon along the ground line
        if (_chiRibbon is null)
        {
            return;
        }

        if (t < ChargeEndTime || t > ImpactTime + 0.34f)
        {
            _chiRibbon.Visible = false;
            return;
        }

        float headU;
        float tailU;
        float ribbonFade;
        float chiTravelSpan = ImpactTime - ChargeEndTime;

        if (t <= ImpactTime)
        {
            headU = VfxKit.Clamp01((t - ChargeEndTime) / chiTravelSpan);
            tailU = Mathf.Max(0.0f, headU - 0.55f);
            ribbonFade = 1.0f;
        }
        else
        {
            float reelU = VfxKit.Clamp01((t - ImpactTime) / 0.34f);
            headU = 1.0f;
            tailU = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(reelU));
            ribbonFade = 1.0f - reelU;
        }

        if (headU - tailU < 0.02f || ribbonFade <= 0.02f)
        {
            _chiRibbon.Visible = false;
            return;
        }

        _chiRibbon.Visible = true;
        Vector3 waveStart = Context.CasterPos + Vector3.Up * (0.45f * _scale);
        Vector3 waveEnd = Context.TargetPos + Vector3.Up * (0.45f * _scale);

        for (int s = 0; s < RibbonSamples; s++)
        {
            float frac = s / (float)(RibbonSamples - 1);
            float sampleU = Mathf.Lerp(headU, tailU, frac);
            _ribbonPoints[s] = waveStart.Lerp(waveEnd, sampleU)
                + Vector3.Up * (Mathf.Sin(sampleU * Mathf.Pi) * 0.14f * _scale);
        }

        VfxPrimitives.SetShaderParam(_chiRibbon, "alpha_scale", ribbonFade);
        VfxPrimitives.UpdateRibbon(_chiRibbon, _ribbonPoints, 0.58f * _scale * ribbonFade, 0.08f * _scale * ribbonFade);
    }

    private void UpdateDetonation(float t)
    {
        if (t < ImpactTime)
        {
            if (_blastSphere is not null)
            {
                _blastSphere.Visible = false;
            }
            if (_groundShockRing is not null)
            {
                _groundShockRing.Visible = false;
            }
            if (_targetGroundMark is not null)
            {
                _targetGroundMark.Visible = false;
            }
            for (int i = 0; i < _aoeRings.Count; i++)
            {
                _aoeRings[i].Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;
        float detSpan = DetonateEndTime - ImpactTime;
        float sphereU = VfxKit.Clamp01(age / (detSpan * 1.15f));
        float ringU = VfxKit.Clamp01(age / 0.65f);

        if (_blastSphere is not null)
        {
            float alpha = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, sphereU);
            float expand = Mathf.Lerp(0.45f, 1.75f, VfxKit.EaseOutCubic(sphereU));
            _blastSphere.Visible = alpha > 0.01f;
            _blastSphere.Scale = Vector3.One * expand;
            VfxPrimitives.SetShaderParam(_blastSphere, "alpha_scale", alpha * 0.92f);
            VfxPrimitives.SetShaderParam(_blastSphere, "dissolve", VfxKit.SmoothStep(0.40f, 1.0f, sphereU));
            VfxPrimitives.SetShaderParam(_blastSphere, "emission_strength", 4.6f * alpha);
        }

        if (_groundShockRing is not null && _groundShockMat is not null)
        {
            float alpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            float expand = Mathf.Lerp(0.40f, 3.2f * _scale, VfxKit.EaseOutCubic(ringU));
            _groundShockRing.Visible = ringU < 0.99f;
            _groundShockRing.Scale = new Vector3(expand, 1.0f, expand);
            _groundShockMat.AlbedoColor = new Color(ChiCorePalette.Primary.R, ChiCorePalette.Primary.G, ChiCorePalette.Primary.B, alpha);
            _groundShockMat.EmissionEnergyMultiplier = 3.8f * alpha;
        }

        if (_targetGroundMark is not null)
        {
            float markReveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
            float markFade = 1.0f - VfxKit.SmoothStep(DetonateEndTime - 0.15f, Duration - 0.10f, t);
            _targetGroundMark.Visible = markFade > 0.01f;
            _targetGroundMark.Scale = Vector3.One * markReveal;
            VfxPrimitives.SetShaderParam(_targetGroundMark, "progress", markReveal);
            VfxPrimitives.SetShaderParam(_targetGroundMark, "fade", markFade);
        }

        float aoeExpand = Mathf.Lerp(0.32f, 1.85f * _scale, VfxKit.EaseOutCubic(ringU));
        float aoeAlpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * 0.85f;
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D aoe = _aoeRings[i];
            aoe.Visible = ringU < 0.99f;
            aoe.Scale = new Vector3(aoeExpand, 1.0f, aoeExpand);
            if (aoe.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(ChiWavePalette.Primary.R, ChiWavePalette.Primary.G, ChiWavePalette.Primary.B, aoeAlpha);
                std.EmissionEnergyMultiplier = 3.0f * aoeAlpha;
            }
        }
    }

    private void UpdateAftermathSparks(float t)
    {
        if (t < DetonateEndTime || _aftermathSparksSpawned)
        {
            return;
        }

        _aftermathSparksSpawned = true;
        CpuParticles3D martialSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.68f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ChiCorePalette.Core,
            endColor: ChiWavePalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        martialSparks.Position = _targetBlastPos;
        AddChild(martialSparks);
    }

    private void UpdateChiLight(float t)
    {
        if (_chiLight is null)
        {
            return;
        }

        if (t < ChargeEndTime)
        {
            _chiLight.Position = _casterChiPos;
            _chiLight.LightEnergy = Mathf.Lerp(1.0f, 3.6f, VfxKit.Clamp01(t / ChargeEndTime));
        }
        else if (t < ImpactTime)
        {
            float travelU = VfxKit.Clamp01((t - ChargeEndTime) / (ImpactTime - ChargeEndTime));
            _chiLight.Position = _casterChiPos.Lerp(_targetBlastPos, travelU);
            _chiLight.LightEnergy = 3.8f + 1.2f * VfxKit.Flicker(t, 26.0f);
        }
        else
        {
            _chiLight.Position = _targetBlastPos;
            float spike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 6.4f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(DetonateEndTime, Duration, t);
            _chiLight.LightEnergy = (1.6f + spike) * fadeOut;
        }
    }
}
