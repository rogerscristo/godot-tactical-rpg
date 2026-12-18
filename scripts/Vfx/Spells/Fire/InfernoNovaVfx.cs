using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Firaga-inspired AoE detonation VFX: caster raises a blazing solar
/// flare orb while an amber target ring expands over the blast zone, then a sweeping ring-wall
/// of fire ignites twin-layer flame cones across up to 13 affected tiles with raining cinders.
/// </summary>
[VfxSpell("inferno_nova")]
public partial class InfernoNovaVfx : VfxBaseEffect
{
    private const float RingStartTime = 0.55f;
    private const float DissolveStartTime = 1.55f;
    private const int MaxTileCones = 13;
    private const int PlungeSamples = 10;

    private readonly List<TileFlameCone> _tileCones = new();
    private readonly Vector3[] _plungePoints = new Vector3[PlungeSamples];

    private float _scale;
    private Vector3 _casterLiftStart;
    private Vector3 _casterLiftApex;
    private Vector3 _detonationCenter;
    private bool _isPointBlank;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _solarCore;
    private MeshInstance3D? _solarOuter;
    private MeshInstance3D? _plungeRibbon;

    private MeshInstance3D? _targetRing;
    private MeshInstance3D? _targetRune;
    private MeshInstance3D? _novaWallOuter;
    private MeshInstance3D? _megaShockRing;

    private CpuParticles3D? _casterSparks;
    private CpuParticles3D? _cinderRain;
    private OmniLight3D? _dynamicLight;

    private sealed class TileFlameCone
    {
        public Vector3 Position;
        public MeshInstance3D OuterCone = null!;
        public MeshInstance3D InnerCone = null!;
        public MeshInstance3D ScorchMark = null!;
        public float IgniteTime;
        public float HeightScale;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.72f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterLiftStart = Context.CasterPos + Vector3.Up * 0.9f;
        _casterLiftApex = Context.CasterPos + Vector3.Up * (2.25f * _scale);
        _detonationCenter = Context.TargetPos + Vector3.Up * 0.45f;

        float horizDist = new Vector2(_detonationCenter.X - _casterLiftApex.X, _detonationCenter.Z - _casterLiftApex.Z).Length();
        _isPointBlank = horizDist < 0.25f;

        VfxPalette corePalette = new(
            Palette.Core,
            Palette.Core,
            Palette.Primary,
            Palette.DarkAccent,
            Palette.LightColor);

        VfxPalette amberPalette = new(
            Palette.Core,
            new Color(1.00f, 0.72f, 0.16f, 1.0f),
            Palette.Primary,
            Palette.DarkAccent,
            Palette.LightColor);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.82f * _scale, amberPalette, starPoints: 6, spinSpeed: 1.5f, emission: 2.8f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        _solarCore = VfxPrimitives.CreateEnergySphere(0.18f * _scale, corePalette, emission: 4.8f, displaceAmp: 0.025f);
        _solarCore.Position = _casterLiftStart;
        AddChild(_solarCore);

        _solarOuter = VfxPrimitives.CreateEnergySphere(0.32f * _scale, amberPalette, emission: 3.2f, displaceAmp: 0.07f);
        _solarOuter.Position = _casterLiftStart;
        AddChild(_solarOuter);

        _plungeRibbon = VfxPrimitives.CreateDynamicRibbon(amberPalette, emission: 3.4f, jitterAmp: 0.06f);
        _plungeRibbon.Visible = false;
        AddChild(_plungeRibbon);

        _casterSparks = VfxPrimitives.CreateContinuousParticles(
            count: 20,
            lifetime: 0.45f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.11f * _scale,
            startColor: Palette.Core,
            endColor: amberPalette.Primary,
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            direction: Vector3.Up,
            spread: 95.0f,
            starSprite: true,
            additive: true);
        _casterSparks.Position = _casterLiftStart;
        AddChild(_casterSparks);

        _targetRing = VfxPrimitives.CreateShockRing(1.95f * _scale, 2.38f * _scale, amberPalette, emission: 3.0f);
        _targetRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_targetRing);

        _targetRune = VfxPrimitives.CreateRuneSeal(2.45f * _scale, amberPalette, starPoints: 8, spinSpeed: 0.95f, emission: 2.3f);
        _targetRune.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_targetRune);

        _novaWallOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.45f * _scale,
            bottomRadius: 0.75f * _scale,
            height: 2.0f * _scale,
            palette: Palette,
            emission: 1.5f,
            scroll: new Vector2(1.1f, -2.9f));
        _novaWallOuter.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
        _novaWallOuter.Visible = false;
        AddChild(_novaWallOuter);

        _megaShockRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.92f * _scale, corePalette, emission: 4.0f);
        _megaShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.09f, 0.0f);
        _megaShockRing.Visible = false;
        AddChild(_megaShockRing);

        _cinderRain = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.85f,
            speedMin: 1.6f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            direction: Vector3.Down,
            spread: 85.0f,
            starSprite: true,
            additive: true);
        _cinderRain.Position = Context.TargetPos + Vector3.Up * (3.6f * _scale);
        _cinderRain.Emitting = false;
        AddChild(_cinderRain);

        SetupTileCones(corePalette);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(amberPalette.Primary, energy: 1.8f, range: 9.5f * _scale);
        _dynamicLight.Position = _casterLiftStart;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.34f, -2.1f);

        CpuParticles3D flareBurst = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.72f,
            speedMin: 3.0f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -3.0f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        flareBurst.Position = _detonationCenter;
        AddChild(flareBurst);

        Color smokeStart = new(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, 0.65f);
        Color smokeEnd = new(0.08f, 0.03f, 0.02f, 0.0f);
        CpuParticles3D smokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.95f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.42f * _scale,
            scaleMax: 0.88f * _scale,
            startColor: smokeStart,
            endColor: smokeEnd,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        if (smokeBurst.Mesh is QuadMesh quadMesh && quadMesh.Material is StandardMaterial3D smokeMat)
        {
            smokeMat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        smokeBurst.Position = Context.TargetPos + Vector3.Up * 0.25f;
        AddChild(smokeBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSolarInvocation(t);
        UpdateTargetRing(t);
        UpdateNovaWall(t);
        UpdateTileCones(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupTileCones(VfxPalette corePalette)
    {
        _tileCones.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, MaxTileCones);
        Color deepCrimson = new(0.42f, 0.04f, 0.05f, 1.0f);
        VfxPalette tileOuterPalette = Palette with { Secondary = deepCrimson };
        VfxPalette tileInnerPalette = new(
            Palette.Core,
            Palette.Primary,
            deepCrimson,
            Palette.DarkAccent,
            Palette.LightColor);

        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            float dist = new Vector2(pt.X - Context.TargetPos.X, pt.Z - Context.TargetPos.Z).Length();
            float heightVar = 0.88f + 0.28f * VfxKit.Hash(i, 11, 29);
            float outerH = 2.35f * _scale * heightVar;
            float innerH = 1.85f * _scale * heightVar;

            MeshInstance3D outerCone = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.14f * _scale,
                bottomRadius: 0.62f * _scale,
                height: outerH,
                palette: tileOuterPalette,
                emission: 1.4f,
                scroll: new Vector2(0.75f * (i % 2 == 0 ? 1.0f : -1.0f), -3.1f));
            outerCone.Position = pt + Vector3.Up * (outerH * 0.5f);
            outerCone.Visible = false;
            AddChild(outerCone);

            MeshInstance3D innerCone = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.06f * _scale,
                bottomRadius: 0.34f * _scale,
                height: innerH,
                palette: tileInnerPalette,
                emission: 1.9f,
                scroll: new Vector2(-0.55f, -3.9f));
            innerCone.Position = pt + Vector3.Up * (innerH * 0.5f);
            innerCone.Visible = false;
            AddChild(innerCone);

            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(0.88f * _scale, Palette, patternType: 0, emission: 2.0f);
            scorch.Position = pt + new Vector3(0.0f, 0.045f, 0.0f);
            scorch.Visible = false;
            AddChild(scorch);

            float radialDelay = Mathf.Clamp(dist / (4.2f * _scale), 0.0f, 0.24f);
            _tileCones.Add(new TileFlameCone
            {
                Position = pt,
                OuterCone = outerCone,
                InnerCone = innerCone,
                ScorchMark = scorch,
                IgniteTime = RingStartTime + 0.08f + radialDelay,
                HeightScale = heightVar
            });
        }
    }

    private void UpdateSolarInvocation(float t)
    {
        if (_casterSeal is not null)
        {
            float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.18f));
            float fade = 1.0f - VfxKit.SmoothStep(0.45f, 0.80f, t);
            float prog = reveal * fade;
            _casterSeal.Visible = prog > 0.01f;
            _casterSeal.Scale = Vector3.One * Mathf.Lerp(0.4f, 1.0f, reveal);
            _casterSeal.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.8f * fade);
        }

        Vector3 orbPos = EvaluateSolarOrbPosition(t);
        bool orbVisible = t <= ImpactTime;

        if (_solarCore is not null && _solarOuter is not null)
        {
            _solarCore.Visible = orbVisible;
            _solarOuter.Visible = orbVisible;

            if (orbVisible)
            {
                float liftGrow = Mathf.Lerp(0.22f, 1.25f, VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.44f)));
                float flicker = 0.90f + 0.24f * VfxKit.Flicker(t, 24.0f);

                _solarCore.Position = orbPos;
                _solarOuter.Position = orbPos;
                _solarCore.Scale = Vector3.One * (liftGrow * flicker);
                _solarOuter.Scale = Vector3.One * (liftGrow * (0.95f + 0.15f * flicker));
                _solarOuter.Rotation = new Vector3(t * 4.5f, t * 6.2f, 0.0f);

                VfxPrimitives.SetShaderParam(_solarCore, "emission_strength", 4.8f * flicker);
                VfxPrimitives.SetShaderParam(_solarOuter, "emission_strength", 3.2f * flicker);
            }
        }

        if (_casterSparks is not null)
        {
            _casterSparks.Emitting = t <= 0.48f;
            _casterSparks.Position = orbPos;
        }

        if (_plungeRibbon is not null)
        {
            const float plungeStart = 0.44f;
            if (t < plungeStart || _isPointBlank)
            {
                _plungeRibbon.Visible = false;
                return;
            }

            float span = Mathf.Max(0.05f, ImpactTime - plungeStart);
            float headU = VfxKit.Clamp01((t - plungeStart) / span);
            float tailU = VfxKit.Clamp01((t - plungeStart - span * 0.55f) / span);
            if (t > ImpactTime)
            {
                tailU = Mathf.Lerp(tailU, 1.0f, VfxKit.Clamp01((t - ImpactTime) / 0.20f));
            }

            if (headU - tailU < 0.02f)
            {
                _plungeRibbon.Visible = false;
                return;
            }

            _plungeRibbon.Visible = true;
            for (int i = 0; i < PlungeSamples; i++)
            {
                float frac = i / (float)(PlungeSamples - 1);
                float sampleU = Mathf.Lerp(headU, tailU, frac);
                _plungePoints[i] = VfxKit.ArcPoint(_casterLiftApex, _detonationCenter, 0.65f * _scale, sampleU);
            }

            float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.20f, t);
            VfxPrimitives.SetShaderParam(_plungeRibbon, "alpha_scale", fade);
            VfxPrimitives.UpdateRibbon(_plungeRibbon, _plungePoints, 0.36f * _scale * fade, 0.05f * _scale * fade);
        }
    }

    private void UpdateTargetRing(float t)
    {
        float expand = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / RingStartTime));
        float fadeOut = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.38f, t);

        if (_targetRing is not null)
        {
            _targetRing.Visible = fadeOut > 0.01f;
            float scale = Mathf.Lerp(0.24f, 1.05f, expand);
            _targetRing.Scale = new Vector3(scale, 1.0f, scale);
            _targetRing.Rotation = new Vector3(0.0f, t * 1.4f, 0.0f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(t * 16.0f);
            SetShockRingAlpha(_targetRing, new Color(1.00f, 0.72f, 0.16f, 1.0f), 3.0f, fadeOut * pulse);
        }

        if (_targetRune is not null)
        {
            float progress = expand * fadeOut;
            _targetRune.Visible = progress > 0.01f;
            _targetRune.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.0f, expand);
            _targetRune.Rotation = new Vector3(0.0f, -t * 0.9f, 0.0f);
            VfxPrimitives.SetShaderParam(_targetRune, "progress", progress);
            VfxPrimitives.SetShaderParam(_targetRune, "emission_strength", 2.3f * fadeOut);
        }
    }

    private void UpdateNovaWall(float t)
    {
        if (t < RingStartTime)
        {
            if (_novaWallOuter is not null) _novaWallOuter.Visible = false;
            if (_megaShockRing is not null) _megaShockRing.Visible = false;
            return;
        }

        float wallSpan = 0.95f;
        float wallU = VfxKit.Clamp01((t - RingStartTime) / wallSpan);
        float radiusFactor = Mathf.Lerp(0.3f, 2.8f, VfxKit.EaseOutCubic(wallU));
        float heightPulse = VfxKit.Span(wallU, 0.0f, 1.0f, 0.22f) * Mathf.Lerp(0.65f, 1.25f, wallU);
        float wallDissolve = VfxKit.SmoothStep(0.52f, 0.98f, wallU);
        float wallAlpha = 1.0f - VfxKit.SmoothStep(0.60f, 1.0f, wallU);

        if (_novaWallOuter is not null)
        {
            _novaWallOuter.Visible = wallAlpha > 0.01f;
            float h = Mathf.Max(0.15f, heightPulse);
            _novaWallOuter.Scale = new Vector3(radiusFactor, h, radiusFactor);
            _novaWallOuter.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale * h);
            _novaWallOuter.Rotation = new Vector3(0.0f, (t - RingStartTime) * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_novaWallOuter, "dissolve", wallDissolve);
            VfxPrimitives.SetShaderParam(_novaWallOuter, "alpha_scale", wallAlpha * 0.92f);
        }

        if (_megaShockRing is not null)
        {
            float ringAge = t - ImpactTime;
            bool showRing = ringAge >= 0.0f && ringAge <= 0.78f;
            _megaShockRing.Visible = showRing;
            if (showRing)
            {
                float u = VfxKit.Clamp01(ringAge / 0.78f);
                float rScale = Mathf.Lerp(0.4f, 4.2f, VfxKit.EaseOutCubic(u));
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(u);
                _megaShockRing.Scale = new Vector3(rScale, 1.0f, rScale);
                SetShockRingAlpha(_megaShockRing, Palette.Core, 4.0f, rAlpha);
            }
        }
    }

    private void UpdateTileCones(float t)
    {
        for (int i = 0; i < _tileCones.Count; i++)
        {
            TileFlameCone tile = _tileCones[i];
            if (t < tile.IgniteTime)
            {
                tile.OuterCone.Visible = false;
                tile.InnerCone.Visible = false;
                tile.ScorchMark.Visible = false;
                continue;
            }

            float age = t - tile.IgniteTime;
            float rise = Mathf.Max(0.05f, VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f)));
            float dissolve = VfxKit.SmoothStep(DissolveStartTime - 0.12f, 2.02f, t);
            float coneAlpha = 1.0f - dissolve;
            float flicker = 0.88f + 0.22f * VfxKit.Flicker(t + i * 0.17f, 21.0f);

            float width = Mathf.Lerp(0.35f, 1.05f, rise) * Mathf.Lerp(1.0f, 0.22f, dissolve);
            float hScale = rise * (1.0f + 0.15f * dissolve) * (0.94f + 0.10f * flicker);

            float outerH = 2.35f * _scale * tile.HeightScale;
            tile.OuterCone.Visible = coneAlpha > 0.01f;
            tile.OuterCone.Scale = new Vector3(width, hScale, width);
            tile.OuterCone.Position = tile.Position + Vector3.Up * (outerH * hScale * 0.5f + dissolve * 0.35f * _scale);
            tile.OuterCone.Rotation = new Vector3(0.0f, age * 2.5f + i, 0.0f);
            VfxPrimitives.SetShaderParam(tile.OuterCone, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(tile.OuterCone, "alpha_scale", coneAlpha * 0.90f);
            VfxPrimitives.SetShaderParam(tile.OuterCone, "emission_strength", 1.4f * flicker * coneAlpha);

            float innerH = 1.85f * _scale * tile.HeightScale;
            tile.InnerCone.Visible = coneAlpha > 0.01f;
            tile.InnerCone.Scale = new Vector3(width * 0.95f, hScale, width * 0.95f);
            tile.InnerCone.Position = tile.Position + Vector3.Up * (innerH * hScale * 0.5f + dissolve * 0.30f * _scale);
            tile.InnerCone.Rotation = new Vector3(0.0f, -age * 3.2f - i, 0.0f);
            VfxPrimitives.SetShaderParam(tile.InnerCone, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(tile.InnerCone, "alpha_scale", coneAlpha);
            VfxPrimitives.SetShaderParam(tile.InnerCone, "emission_strength", 1.9f * flicker * coneAlpha);

            float scorchProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.28f));
            float scorchFade = 1.0f - VfxKit.SmoothStep(1.62f, Duration, t);
            tile.ScorchMark.Visible = scorchFade > 0.01f;
            VfxPrimitives.SetShaderParam(tile.ScorchMark, "progress", scorchProg);
            VfxPrimitives.SetShaderParam(tile.ScorchMark, "fade", scorchFade);
            VfxPrimitives.SetShaderParam(tile.ScorchMark, "emission_strength", Mathf.Lerp(2.0f, 0.35f, VfxKit.SmoothStep(1.45f, Duration, t)));
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_cinderRain is not null)
        {
            _cinderRain.Emitting = t >= ImpactTime && t <= DissolveStartTime + 0.05f;
        }

        if (_dynamicLight is null)
        {
            return;
        }

        float flicker = 0.85f + 0.25f * VfxKit.Flicker(t, 20.0f);
        if (t < ImpactTime)
        {
            _dynamicLight.Position = EvaluateSolarOrbPosition(t);
            _dynamicLight.LightEnergy = Mathf.Lerp(1.6f, 4.2f, VfxKit.Clamp01(t / ImpactTime)) * flicker;
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.4f * _scale);
            float flare = VfxKit.Bell(t - ImpactTime, 0.05f, 0.42f) * 6.4f;
            float linger = (1.0f - VfxKit.SmoothStep(1.45f, Duration, t)) * 1.4f;
            _dynamicLight.LightEnergy = (flare + linger) * flicker;
        }
    }

    private Vector3 EvaluateSolarOrbPosition(float t)
    {
        const float plungeStart = 0.44f;
        if (t <= plungeStart)
        {
            float u = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / plungeStart));
            return _casterLiftStart.Lerp(_casterLiftApex, u);
        }

        float span = Mathf.Max(0.05f, ImpactTime - plungeStart);
        float pU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - plungeStart) / span));
        if (_isPointBlank)
        {
            return _casterLiftApex.Lerp(_detonationCenter, pU);
        }

        return VfxKit.ArcPoint(_casterLiftApex, _detonationCenter, 0.65f * _scale, pU);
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
