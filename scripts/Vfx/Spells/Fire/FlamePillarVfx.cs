using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Towering Flame Pillar spell VFX inspired by spell-vfx-pack: draws a large fiery pentagram
/// ground seal with rising heat shimmer, erupts a 5.5m dual-layer roaring fire column with
/// climbing spin rings and secondary tile flame jets, then narrows and dissolves cleanly.
/// </summary>
[VfxSpell("flame_pillar")]
public partial class FlamePillarVfx : VfxBaseEffect
{
    private const float EruptionStartTime = 0.65f;
    private const float DissolveStartTime = 1.65f;
    private const float PillarBaseHeight = 5.5f;
    private const int ClimbingRingCount = 3;
    private const int MaxSecondaryJets = 4;

    private readonly MeshInstance3D[] _climbingRings = new MeshInstance3D[ClimbingRingCount];
    private readonly List<SecondaryJet> _secondaryJets = new();

    private float _scale;
    private float _pillarHeight;

    private MeshInstance3D? _pentagramSeal;
    private MeshInstance3D? _innerSeal;
    private MeshInstance3D? _scorchMark;
    private MeshInstance3D? _corePillar;
    private MeshInstance3D? _outerPillar;
    private MeshInstance3D? _baseFlare;
    private MeshInstance3D? _eruptionRing;

    private CpuParticles3D? _heatEmbers;
    private CpuParticles3D? _swirlEmbers;
    private OmniLight3D? _dynamicLight;

    private sealed class SecondaryJet
    {
        public Vector3 Position;
        public MeshInstance3D Cylinder = null!;
        public MeshInstance3D BaseRing = null!;
        public float Delay;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.3f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _pillarHeight = PillarBaseHeight * _scale;

        VfxPalette corePalette = new(
            Palette.Core,
            Palette.Primary,
            Palette.Secondary,
            Palette.DarkAccent,
            Palette.LightColor);

        _pentagramSeal = VfxPrimitives.CreateRuneSeal(1.8f * _scale, Palette, starPoints: 5, spinSpeed: 1.15f, emission: 3.1f);
        _pentagramSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_pentagramSeal);

        _innerSeal = VfxPrimitives.CreateRuneSeal(1.05f * _scale, corePalette, starPoints: 5, spinSpeed: -1.85f, emission: 2.6f);
        _innerSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        AddChild(_innerSeal);

        _scorchMark = VfxPrimitives.CreateGroundMark(1.85f * _scale, Palette, patternType: 0, emission: 2.1f);
        _scorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_scorchMark);

        _heatEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.95f,
            speedMin: 0.7f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.12f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 48.0f,
            starSprite: true,
            additive: true);
        _heatEmbers.Position = Context.TargetPos + new Vector3(0.0f, 0.16f, 0.0f);
        AddChild(_heatEmbers);

        _corePillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.42f * _scale,
            bottomRadius: 0.58f * _scale,
            height: _pillarHeight,
            palette: corePalette,
            emission: 2.2f,
            scroll: new Vector2(0.0f, -3.8f));
        _corePillar.Position = Context.TargetPos + Vector3.Up * (_pillarHeight * 0.5f);
        _corePillar.Visible = false;
        AddChild(_corePillar);

        _outerPillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.52f * _scale,
            bottomRadius: 1.22f * _scale,
            height: _pillarHeight,
            palette: Palette,
            emission: 1.5f,
            scroll: new Vector2(0.9f, -2.6f));
        _outerPillar.Position = Context.TargetPos + Vector3.Up * (_pillarHeight * 0.5f);
        _outerPillar.Visible = false;
        AddChild(_outerPillar);

        float flareHeight = 1.65f * _scale;
        _baseFlare = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.40f * _scale,
            bottomRadius: 0.85f * _scale,
            height: flareHeight,
            palette: Palette,
            emission: 1.3f,
            scroll: new Vector2(-1.2f, -2.2f));
        _baseFlare.Position = Context.TargetPos + Vector3.Up * (flareHeight * 0.5f);
        _baseFlare.Visible = false;
        AddChild(_baseFlare);

        _eruptionRing = VfxPrimitives.CreateShockRing(0.55f * _scale, 1.05f * _scale, Palette, emission: 3.6f);
        _eruptionRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _eruptionRing.Visible = false;
        AddChild(_eruptionRing);

        for (int i = 0; i < ClimbingRingCount; i++)
        {
            VfxPalette ringPalette = (i % 2 == 0) ? corePalette : Palette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.52f * _scale, 0.96f * _scale, ringPalette, emission: 3.4f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.25f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _climbingRings[i] = ring;
        }

        _swirlEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.72f,
            speedMin: 3.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, 3.6f, 0.0f),
            direction: Vector3.Up,
            spread: 24.0f,
            starSprite: true,
            additive: true);
        _swirlEmbers.Position = Context.TargetPos + new Vector3(0.0f, 0.25f, 0.0f);
        _swirlEmbers.Emitting = false;
        AddChild(_swirlEmbers);

        SetupSecondaryJets(corePalette);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.8f, range: 8.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.9f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.35f, -2.2f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.75f,
            speedMin: 2.6f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 135.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * 0.35f;
        AddChild(burst);

        Color smokeStart = new(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, 0.72f);
        Color smokeEnd = new(0.08f, 0.03f, 0.03f, 0.0f);
        CpuParticles3D smoke = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 1.0f,
            speedMin: 1.0f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.40f * _scale,
            scaleMax: 0.85f * _scale,
            startColor: smokeStart,
            endColor: smokeEnd,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 110.0f,
            starSprite: false,
            additive: false);
        if (smoke.Mesh is QuadMesh quadMesh && quadMesh.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        smoke.Position = Context.TargetPos + Vector3.Up * 0.2f;
        AddChild(smoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSealsAndScorch(t);
        UpdateMainPillar(t);
        UpdateClimbingRings(t);
        UpdateSecondaryJets(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupSecondaryJets(VfxPalette corePalette)
    {
        _secondaryJets.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int added = 0;

        for (int i = 0; i < impactPoints.Count && added < MaxSecondaryJets; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.05f)
            {
                continue;
            }

            float jetHeight = 2.65f * _scale;
            MeshInstance3D cyl = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.22f * _scale,
                bottomRadius: 0.38f * _scale,
                height: jetHeight,
                palette: (added % 2 == 0) ? Palette : corePalette,
                emission: 2.9f,
                scroll: new Vector2(0.6f, -3.1f));
            cyl.Position = pt + Vector3.Up * (jetHeight * 0.5f);
            cyl.Visible = false;
            AddChild(cyl);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.42f * _scale, Palette, emission: 2.7f);
            ring.Position = pt + new Vector3(0.0f, 0.06f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            _secondaryJets.Add(new SecondaryJet
            {
                Position = pt,
                Cylinder = cyl,
                BaseRing = ring,
                Delay = 0.08f + added * 0.045f
            });
            added++;
        }
    }

    private void UpdateSealsAndScorch(float t)
    {
        float sealDraw = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.46f));
        float sealFade = 1.0f - VfxKit.SmoothStep(1.58f, 2.02f, t);
        float sealProgress = sealDraw * sealFade;

        if (_pentagramSeal is not null)
        {
            _pentagramSeal.Visible = sealProgress > 0.01f;
            _pentagramSeal.Scale = Vector3.One * Mathf.Lerp(0.65f, 1.0f, sealDraw);
            _pentagramSeal.Rotation = new Vector3(0.0f, t * 0.85f, 0.0f);
            VfxPrimitives.SetShaderParam(_pentagramSeal, "progress", sealProgress);
            VfxPrimitives.SetShaderParam(_pentagramSeal, "emission_strength", 3.1f * sealFade);
        }

        if (_innerSeal is not null)
        {
            _innerSeal.Visible = sealProgress > 0.01f;
            _innerSeal.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.0f, sealDraw);
            _innerSeal.Rotation = new Vector3(0.0f, -t * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_innerSeal, "progress", sealProgress);
            VfxPrimitives.SetShaderParam(_innerSeal, "emission_strength", 2.6f * sealFade);
        }

        if (_scorchMark is not null)
        {
            float preGlow = VfxKit.Clamp01(t / EruptionStartTime) * 0.65f;
            float surge = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - EruptionStartTime) / 0.28f));
            float progress = Mathf.Lerp(preGlow, 1.0f, surge);
            float preFade = Mathf.Lerp(0.15f, 0.72f, VfxKit.Clamp01(t / EruptionStartTime));
            float coolFade = 1.0f - VfxKit.SmoothStep(1.78f, Duration, t);
            float fade = (t < EruptionStartTime ? preFade : Mathf.Lerp(0.72f, 1.0f, surge)) * coolFade;

            _scorchMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_scorchMark, "progress", progress);
            VfxPrimitives.SetShaderParam(_scorchMark, "fade", fade);
            VfxPrimitives.SetShaderParam(_scorchMark, "emission_strength", Mathf.Lerp(2.3f, 0.4f, VfxKit.SmoothStep(1.50f, Duration, t)));
        }
    }

    private void UpdateMainPillar(float t)
    {
        bool active = t >= EruptionStartTime;
        if (!active)
        {
            if (_corePillar is not null) _corePillar.Visible = false;
            if (_outerPillar is not null) _outerPillar.Visible = false;
            if (_baseFlare is not null) _baseFlare.Visible = false;
            if (_eruptionRing is not null) _eruptionRing.Visible = false;
            return;
        }

        float age = t - EruptionStartTime;
        float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.24f));
        float dissolveU = VfxKit.SmoothStep(DissolveStartTime, 2.10f, t);
        float alpha = 1.0f - VfxKit.SmoothStep(DissolveStartTime + 0.05f, 2.14f, t);
        float flicker = 0.90f + 0.18f * VfxKit.Flicker(t, 24.0f);

        float widthScale = Mathf.Lerp(0.45f, 1.0f, riseU) * Mathf.Lerp(1.0f, 0.16f, dissolveU) * (0.94f + 0.10f * flicker);
        float heightScale = Mathf.Lerp(0.04f, 1.0f, riseU) * (1.0f + 0.18f * dissolveU);
        float upwardLift = dissolveU * 0.95f * _scale;

        if (_corePillar is not null)
        {
            _corePillar.Visible = alpha > 0.01f;
            _corePillar.Scale = new Vector3(widthScale * 0.95f, heightScale, widthScale * 0.95f);
            _corePillar.Position = Context.TargetPos + Vector3.Up * ((_pillarHeight * heightScale * 0.5f) + upwardLift);
            _corePillar.Rotation = new Vector3(0.0f, -age * 2.6f, 0.0f);
            VfxPrimitives.SetShaderParam(_corePillar, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(_corePillar, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_corePillar, "emission_strength", 2.2f * flicker * alpha);
        }

        if (_outerPillar is not null)
        {
            _outerPillar.Visible = alpha > 0.01f;
            _outerPillar.Scale = new Vector3(widthScale, heightScale, widthScale);
            _outerPillar.Position = Context.TargetPos + Vector3.Up * ((_pillarHeight * heightScale * 0.5f) + upwardLift * 0.85f);
            _outerPillar.Rotation = new Vector3(0.0f, age * 3.1f, 0.0f);
            VfxPrimitives.SetShaderParam(_outerPillar, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(_outerPillar, "alpha_scale", alpha * 0.92f);
            VfxPrimitives.SetShaderParam(_outerPillar, "emission_strength", 1.5f * flicker * alpha);
        }

        if (_baseFlare is not null)
        {
            float flareFade = 1.0f - VfxKit.SmoothStep(1.45f, 1.92f, t);
            _baseFlare.Visible = flareFade > 0.01f;
            float flareWidth = Mathf.Lerp(0.55f, 1.12f, riseU) * Mathf.Lerp(1.0f, 0.35f, dissolveU);
            float flareHeight = 1.65f * _scale * Mathf.Lerp(0.25f, 1.0f, riseU);
            _baseFlare.Scale = new Vector3(flareWidth, Mathf.Lerp(0.25f, 1.0f, riseU), flareWidth);
            _baseFlare.Position = Context.TargetPos + Vector3.Up * (flareHeight * 0.5f);
            _baseFlare.Rotation = new Vector3(0.0f, -age * 3.8f, 0.0f);
            VfxPrimitives.SetShaderParam(_baseFlare, "dissolve", VfxKit.SmoothStep(1.40f, 1.90f, t));
            VfxPrimitives.SetShaderParam(_baseFlare, "alpha_scale", flareFade);
        }

        if (_eruptionRing is not null)
        {
            float ringAge = t - ImpactTime;
            bool showRing = ringAge >= 0.0f && ringAge <= 0.65f;
            _eruptionRing.Visible = showRing;
            if (showRing)
            {
                float u = VfxKit.Clamp01(ringAge / 0.65f);
                float ringScale = Mathf.Lerp(0.45f, 2.55f, VfxKit.EaseOutCubic(u));
                float ringAlpha = 1.0f - VfxKit.EaseOutQuad(u);
                _eruptionRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                SetShockRingAlpha(_eruptionRing, Palette.Primary, 3.6f, ringAlpha);
            }
        }
    }

    private void UpdateClimbingRings(float t)
    {
        for (int i = 0; i < ClimbingRingCount; i++)
        {
            MeshInstance3D ring = _climbingRings[i];
            float start = EruptionStartTime + 0.06f + i * 0.22f;
            float ringDuration = 0.72f;
            float age = t - start;

            if (age < 0.0f || age > ringDuration || t > 2.02f)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / ringDuration);
            float climbY = Mathf.Lerp(0.20f * _scale, _pillarHeight * 0.90f, VfxKit.EaseOutQuad(u));
            float radiusScale = Mathf.Lerp(1.25f, 0.62f, u) * (1.0f + 0.16f * Mathf.Sin(u * Mathf.Pi));
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, 0.22f);

            ring.Visible = alpha > 0.01f;
            ring.Position = Context.TargetPos + Vector3.Up * climbY;
            ring.Scale = new Vector3(radiusScale, 1.0f, radiusScale);
            ring.Rotation = new Vector3(
                0.10f * Mathf.Sin(t * 4.0f + i),
                (i % 2 == 0 ? 1.0f : -1.0f) * age * 6.5f,
                0.10f * Mathf.Cos(t * 3.5f + i));

            Color c = (i % 2 == 0) ? Palette.Core : Palette.Primary;
            SetShockRingAlpha(ring, c, 3.4f, alpha);
        }
    }

    private void UpdateSecondaryJets(float t)
    {
        for (int i = 0; i < _secondaryJets.Count; i++)
        {
            SecondaryJet jet = _secondaryJets[i];
            float start = EruptionStartTime + jet.Delay;
            float end = 1.98f + jet.Delay * 0.4f;

            if (t < start || t > end)
            {
                jet.Cylinder.Visible = false;
                jet.BaseRing.Visible = false;
                continue;
            }

            float age = t - start;
            float rise = Mathf.Max(0.05f, VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.20f)));
            float dissolve = VfxKit.SmoothStep(DissolveStartTime - 0.10f, end, t);
            float alpha = 1.0f - dissolve;
            float width = Mathf.Lerp(0.4f, 1.0f, rise) * Mathf.Lerp(1.0f, 0.22f, dissolve);
            float jetHeight = 2.65f * _scale * rise;

            jet.Cylinder.Visible = alpha > 0.01f;
            jet.Cylinder.Scale = new Vector3(width, rise, width);
            jet.Cylinder.Position = jet.Position + Vector3.Up * (jetHeight * 0.5f + dissolve * 0.4f * _scale);
            jet.Cylinder.Rotation = new Vector3(0.0f, age * 2.8f, 0.0f);
            VfxPrimitives.SetShaderParam(jet.Cylinder, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(jet.Cylinder, "alpha_scale", alpha * 0.90f);

            float ringU = VfxKit.Clamp01(age / 0.55f);
            jet.BaseRing.Visible = ringU < 0.98f;
            if (jet.BaseRing.Visible)
            {
                float rScale = Mathf.Lerp(0.35f, 1.75f, VfxKit.EaseOutCubic(ringU));
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
                jet.BaseRing.Scale = new Vector3(rScale, 1.0f, rScale);
                SetShockRingAlpha(jet.BaseRing, Palette.Primary, 2.7f, rAlpha);
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_heatEmbers is not null)
        {
            _heatEmbers.Emitting = t <= 1.75f;
        }

        if (_swirlEmbers is not null)
        {
            _swirlEmbers.Emitting = t >= EruptionStartTime && t <= DissolveStartTime + 0.05f;
        }

        if (_dynamicLight is null)
        {
            return;
        }

        float flicker = 0.82f + 0.28f * VfxKit.Flicker(t, 18.0f);
        if (t < EruptionStartTime)
        {
            float charge = VfxKit.Clamp01(t / EruptionStartTime);
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.7f * _scale);
            _dynamicLight.LightEnergy = Mathf.Lerp(1.1f, 2.8f, charge) * flicker;
        }
        else
        {
            float erupt = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - EruptionStartTime) / 0.20f));
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.05f, 0.45f) * 3.2f;
            float sustain = VfxKit.Span(t, EruptionStartTime, 1.90f, 0.25f) * 3.8f;
            float cool = (1.0f - VfxKit.SmoothStep(1.65f, Duration, t)) * 0.7f;
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * Mathf.Lerp(0.7f, 2.2f, erupt) * _scale;
            _dynamicLight.LightEnergy = (impactSpike + sustain + cool) * flicker;
        }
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
