using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Multi-layered blazing Fireball projectile spell VFX with caster ignition seal,
/// arcing dual-shell fire orb with trailing flame ribbon, explosive double-ring detonation,
/// rising dark smoke puffs, and cooling ground scorch crater.
/// </summary>
[VfxSpell("fireball")]
public partial class FireballVfx : VfxBaseEffect
{
    private const float GatherEndTime = 0.32f;
    private const float DissolveStartTime = 1.15f;
    private const int TrailSamples = 12;

    private readonly Vector3[] _trailPoints = new Vector3[TrailSamples];

    private Vector3 _startPos;
    private Vector3 _endPos;
    private float _arcHeight;
    private float _scale;
    private bool _isPointBlank;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _launchRing;
    private MeshInstance3D? _projCore;
    private MeshInstance3D? _projOuter;
    private MeshInstance3D? _trailRibbon;

    private MeshInstance3D? _blastCore;
    private MeshInstance3D? _blastDome;
    private MeshInstance3D? _shockRingFlat;
    private MeshInstance3D? _shockRingTilted;
    private MeshInstance3D? _scorchMark;

    private CpuParticles3D? _gatherSparks;
    private CpuParticles3D? _flightEmbers;
    private CpuParticles3D? _aftermathEmbers;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _startPos = Context.CasterPos + Vector3.Up * 0.9f;
        _endPos = Context.TargetPos + Vector3.Up * 0.6f;

        Vector3 delta = _endPos - _startPos;
        float horizontalDist = new Vector2(delta.X, delta.Z).Length();
        _isPointBlank = horizontalDist < 0.2f;
        _arcHeight = _isPointBlank
            ? 0.0f
            : Mathf.Clamp(0.85f + horizontalDist * 0.26f, 0.95f, 3.2f) * Mathf.Lerp(1.0f, _scale, 0.35f);

        VfxPalette corePalette = new(
            Palette.Core,
            Palette.Core,
            Palette.Primary,
            Palette.DarkAccent,
            Palette.LightColor);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.85f * _scale, Palette, starPoints: 6, spinSpeed: 1.6f, emission: 3.2f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        _gatherSparks = VfxPrimitives.CreateContinuousParticles(
            count: 22,
            lifetime: 0.40f,
            speedMin: 0.4f * _scale,
            speedMax: 1.3f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.13f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, 2.0f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: true,
            additive: true);
        _gatherSparks.Position = _startPos;
        _gatherSparks.Emitting = false;
        AddChild(_gatherSparks);

        _launchRing = VfxPrimitives.CreateShockRing(0.16f * _scale, 0.32f * _scale, Palette, emission: 3.0f);
        _launchRing.Position = _startPos;
        _launchRing.Visible = false;
        if (!_isPointBlank && delta.LengthSquared() > 1e-5f)
        {
            Vector3 dir = delta.Normalized();
            Vector3 right = VfxKit.HorizontalPerpendicular(dir);
            Vector3 forward = right.Cross(dir).Normalized();
            _launchRing.Basis = new Basis(right, dir, forward);
        }
        AddChild(_launchRing);

        _projCore = VfxPrimitives.CreateEnergySphere(0.14f * _scale, corePalette, emission: 4.6f, displaceAmp: 0.025f);
        _projCore.Position = _startPos;
        AddChild(_projCore);

        _projOuter = VfxPrimitives.CreateEnergySphere(0.27f * _scale, Palette, emission: 3.1f, displaceAmp: 0.075f);
        _projOuter.Position = _startPos;
        AddChild(_projOuter);

        if (!_isPointBlank)
        {
            _trailRibbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 3.4f, jitterAmp: 0.07f);
            _trailRibbon.Visible = false;
            AddChild(_trailRibbon);
        }

        _flightEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.38f,
            speedMin: 0.5f * _scale,
            speedMax: 1.7f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, 1.3f, 0.0f),
            direction: Vector3.Up,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _flightEmbers.Position = _startPos;
        _flightEmbers.Emitting = false;
        AddChild(_flightEmbers);

        _blastCore = VfxPrimitives.CreateEnergySphere(0.46f * _scale, corePalette, emission: 2.3f, displaceAmp: 0.05f);
        _blastCore.Position = _endPos;
        _blastCore.Visible = false;
        AddChild(_blastCore);

        _blastDome = VfxPrimitives.CreateEnergySphere(0.74f * _scale, Palette, emission: 3.3f, displaceAmp: 0.22f);
        _blastDome.Position = _endPos;
        _blastDome.Visible = false;
        AddChild(_blastDome);

        _shockRingFlat = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.56f * _scale, Palette, emission: 3.6f);
        _shockRingFlat.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _shockRingFlat.Visible = false;
        AddChild(_shockRingFlat);

        _shockRingTilted = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.44f * _scale, corePalette, emission: 3.2f);
        _shockRingTilted.Position = _endPos;
        _shockRingTilted.Rotation = new Vector3(0.42f, 0.35f, -0.26f);
        _shockRingTilted.Visible = false;
        AddChild(_shockRingTilted);

        _scorchMark = VfxPrimitives.CreateGroundMark(1.45f * _scale, Palette, patternType: 0, emission: 2.2f);
        _scorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchMark.Visible = false;
        AddChild(_scorchMark);

        _aftermathEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 20,
            lifetime: 0.72f,
            speedMin: 0.6f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.11f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, 1.6f, 0.0f),
            direction: Vector3.Up,
            spread: 68.0f,
            starSprite: true,
            additive: true);
        _aftermathEmbers.Position = Context.TargetPos + new Vector3(0.0f, 0.15f, 0.0f);
        _aftermathEmbers.Emitting = false;
        AddChild(_aftermathEmbers);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.6f, range: 7.2f * _scale);
        _dynamicLight.Position = _startPos;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.28f, -1.8f);

        CpuParticles3D emberBurst = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -4.4f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        emberBurst.Position = _endPos;
        AddChild(emberBurst);

        Color smokeStart = new(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, 0.78f);
        Color smokeEnd = new(0.08f, 0.04f, 0.03f, 0.0f);
        CpuParticles3D smokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.95f,
            speedMin: 0.8f * _scale,
            speedMax: 2.1f * _scale,
            scaleMin: 0.36f * _scale,
            scaleMax: 0.78f * _scale,
            startColor: smokeStart,
            endColor: smokeEnd,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            spread: 120.0f,
            starSprite: false,
            additive: false);
        if (smokeBurst.Mesh is QuadMesh quadMesh && quadMesh.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        smokeBurst.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        smokeBurst.EmissionRingRadius = 0.78f * _scale;
        smokeBurst.EmissionRingInnerRadius = 0.56f * _scale;
        smokeBurst.Position = _endPos + Vector3.Up * 0.45f;
        AddChild(smokeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateProjectileAndTrail(t);
        UpdateExplosion(t);
        UpdateScorchAndAftermath(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.20f));
        float fadeOut = 1.0f - VfxKit.SmoothStep(GatherEndTime, GatherEndTime + 0.42f, t);
        float progress = reveal * fadeOut;

        _casterSeal.Visible = progress > 0.01f;
        _casterSeal.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.05f, reveal);
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.1f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", progress);
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 3.2f * fadeOut);

        if (_gatherSparks is not null)
        {
            _gatherSparks.Emitting = t <= GatherEndTime;
        }

        if (_launchRing is not null)
        {
            float launchAge = t - GatherEndTime;
            bool ringActive = launchAge >= 0.0f && launchAge <= 0.28f;
            _launchRing.Visible = ringActive;
            if (ringActive)
            {
                float u = VfxKit.Clamp01(launchAge / 0.28f);
                float ringScale = Mathf.Lerp(0.35f, 1.8f, VfxKit.EaseOutCubic(u));
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                _launchRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                SetShockRingAlpha(_launchRing, Palette.Primary, 3.0f, alpha);
            }
        }
    }

    private void UpdateProjectileAndTrail(float t)
    {
        bool preImpact = t <= ImpactTime;
        Vector3 orbPos = EvaluateProjectilePosition(t);

        if (_projCore is not null && _projOuter is not null)
        {
            _projCore.Visible = preImpact;
            _projOuter.Visible = preImpact;

            if (preImpact)
            {
                float flicker = 0.90f + 0.22f * VfxKit.Flicker(t, 22.0f);
                float gatherScale = t < GatherEndTime
                    ? Mathf.Lerp(0.18f, 1.0f, VfxKit.EaseOutBack(VfxKit.Clamp01(t / GatherEndTime)))
                    : 1.05f + 0.10f * Mathf.Sin(t * 28.0f);

                _projCore.Position = orbPos;
                _projOuter.Position = orbPos;

                _projCore.Scale = Vector3.One * (gatherScale * flicker);
                _projOuter.Scale = Vector3.One * (gatherScale * (0.96f + 0.14f * flicker));
                _projOuter.Rotation = new Vector3(t * 5.2f, t * 7.4f, t * 3.1f);

                VfxPrimitives.SetShaderParam(_projCore, "emission_strength", 4.6f * flicker);
                VfxPrimitives.SetShaderParam(_projOuter, "emission_strength", 3.1f * flicker);
            }
        }

        if (_flightEmbers is not null)
        {
            bool flying = t >= GatherEndTime && t <= ImpactTime;
            _flightEmbers.Emitting = flying;
            if (flying)
            {
                _flightEmbers.Position = orbPos;
            }
        }

        if (_trailRibbon is null)
        {
            return;
        }

        if (t < GatherEndTime)
        {
            _trailRibbon.Visible = false;
            return;
        }

        float flightSpan = Mathf.Max(0.05f, ImpactTime - GatherEndTime);
        float headU = VfxKit.Clamp01((t - GatherEndTime) / flightSpan);
        float tailU = VfxKit.Clamp01((t - GatherEndTime - flightSpan * 0.48f) / flightSpan);
        if (t > ImpactTime)
        {
            tailU = Mathf.Lerp(tailU, 1.0f, VfxKit.Clamp01((t - ImpactTime) / 0.24f));
        }

        if (headU - tailU < 0.02f)
        {
            _trailRibbon.Visible = false;
            return;
        }

        _trailRibbon.Visible = true;
        for (int i = 0; i < TrailSamples; i++)
        {
            float frac = i / (float)(TrailSamples - 1);
            float sampleU = Mathf.Lerp(headU, tailU, frac);
            _trailPoints[i] = VfxKit.ArcPoint(_startPos, _endPos, _arcHeight, sampleU);
        }

        float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.24f, t);
        VfxPrimitives.SetShaderParam(_trailRibbon, "alpha_scale", trailFade);
        VfxPrimitives.UpdateRibbon(_trailRibbon, _trailPoints, 0.34f * _scale * trailFade, 0.04f * _scale * trailFade);
    }

    private void UpdateExplosion(float t)
    {
        if (t < ImpactTime)
        {
            if (_blastCore is not null) _blastCore.Visible = false;
            if (_blastDome is not null) _blastDome.Visible = false;
            if (_shockRingFlat is not null) _shockRingFlat.Visible = false;
            if (_shockRingTilted is not null) _shockRingTilted.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float dissolveU = VfxKit.SmoothStep(DissolveStartTime, 1.72f, t);
        float rise = age * 0.38f * _scale;
        float expand = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.36f));

        if (_blastCore is not null)
        {
            float coreFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.10f, 1.38f, t);
            _blastCore.Visible = coreFade > 0.01f;
            _blastCore.Position = _endPos + Vector3.Up * (rise * 0.6f);
            float coreScale = Mathf.Lerp(0.25f, 1.55f, expand) * Mathf.Lerp(1.0f, 0.6f, dissolveU);
            _blastCore.Scale = Vector3.One * coreScale;
            VfxPrimitives.SetShaderParam(_blastCore, "dissolve", VfxKit.SmoothStep(ImpactTime + 0.20f, 1.35f, t));
            VfxPrimitives.SetShaderParam(_blastCore, "alpha_scale", coreFade);
            VfxPrimitives.SetShaderParam(_blastCore, "emission_strength", 2.3f * coreFade);
        }

        if (_blastDome is not null)
        {
            float domeAlpha = 1.0f - VfxKit.SmoothStep(1.22f, 1.75f, t);
            _blastDome.Visible = domeAlpha > 0.01f;
            _blastDome.Position = _endPos + Vector3.Up * rise;
            float domeScale = Mathf.Lerp(0.32f, 1.95f, expand) * (1.0f + 0.18f * dissolveU);
            _blastDome.Scale = Vector3.One * domeScale;
            _blastDome.Rotation = new Vector3(0.0f, age * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_blastDome, "dissolve", Mathf.Lerp(0.18f, 1.0f, dissolveU));
            VfxPrimitives.SetShaderParam(_blastDome, "alpha_scale", domeAlpha);
            VfxPrimitives.SetShaderParam(_blastDome, "emission_strength", 3.3f * (1.0f - dissolveU * 0.65f));
        }

        if (_shockRingFlat is not null)
        {
            float ringU = VfxKit.Clamp01(age / 0.56f);
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            _shockRingFlat.Visible = ringU < 0.99f;
            float ringScale = Mathf.Lerp(0.30f, 2.85f, VfxKit.EaseOutCubic(ringU));
            _shockRingFlat.Scale = new Vector3(ringScale, 1.0f, ringScale);
            SetShockRingAlpha(_shockRingFlat, Palette.Primary, 3.6f, ringAlpha);
        }

        if (_shockRingTilted is not null)
        {
            float ringU = VfxKit.Clamp01(age / 0.46f);
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            _shockRingTilted.Visible = ringU < 0.99f;
            float ringScale = Mathf.Lerp(0.28f, 2.40f, VfxKit.EaseOutCubic(ringU));
            _shockRingTilted.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _shockRingTilted.Rotation = new Vector3(0.42f, 0.35f + age * 2.4f, -0.26f);
            SetShockRingAlpha(_shockRingTilted, Palette.Core, 3.2f, ringAlpha);
        }
    }

    private void UpdateScorchAndAftermath(float t)
    {
        if (_aftermathEmbers is not null)
        {
            _aftermathEmbers.Emitting = t >= ImpactTime && t <= 1.62f;
        }

        if (_scorchMark is null)
        {
            return;
        }

        if (t < ImpactTime)
        {
            _scorchMark.Visible = false;
            return;
        }

        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.28f));
        float coolFade = 1.0f - VfxKit.SmoothStep(1.38f, Duration, t);
        _scorchMark.Visible = coolFade > 0.01f;
        VfxPrimitives.SetShaderParam(_scorchMark, "progress", spread);
        VfxPrimitives.SetShaderParam(_scorchMark, "fade", coolFade);
        VfxPrimitives.SetShaderParam(_scorchMark, "emission_strength", Mathf.Lerp(2.2f, 0.35f, VfxKit.SmoothStep(1.10f, Duration, t)));
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float flicker = 0.86f + 0.24f * VfxKit.Flicker(t, 20.0f);
        if (t < ImpactTime)
        {
            _dynamicLight.Position = EvaluateProjectilePosition(t);
            float ramp = Mathf.Lerp(1.5f, 3.8f, VfxKit.Clamp01(t / ImpactTime));
            _dynamicLight.LightEnergy = ramp * flicker;
        }
        else
        {
            _dynamicLight.Position = _endPos + Vector3.Up * 0.45f;
            float blastPulse = VfxKit.Bell(t - ImpactTime, 0.05f, 0.36f);
            float emberGlow = (1.0f - VfxKit.SmoothStep(1.15f, Duration, t)) * 0.85f;
            _dynamicLight.LightEnergy = (5.8f * blastPulse + emberGlow) * flicker;
        }
    }

    private Vector3 EvaluateProjectilePosition(float t)
    {
        if (t <= GatherEndTime)
        {
            float bob = Mathf.Sin(t * 14.0f) * 0.04f * _scale;
            return _startPos + Vector3.Up * bob;
        }

        float flightSpan = Mathf.Max(0.05f, ImpactTime - GatherEndTime);
        float u = VfxKit.Clamp01((t - GatherEndTime) / flightSpan);
        if (_isPointBlank)
        {
            Vector3 dropApex = Context.TargetPos + Vector3.Up * (1.75f * _scale);
            return dropApex.Lerp(_endPos, VfxKit.EaseInCubic(u));
        }

        return VfxKit.ArcPoint(_startPos, _endPos, _arcHeight, u);
    }

    private static void SetShockRingAlpha(MeshInstance3D ring, Color baseColor, float baseEmission, float alpha)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(baseColor.R, baseColor.G, baseColor.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }
}
