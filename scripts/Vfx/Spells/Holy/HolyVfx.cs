using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Holy spell VFX:
/// grand 8-pointed cathedral sigil with 6 converging ivory-gold beams, 7 spiraling pearl orbs,
/// pure-white supernova pearl implosion/explosion with triple tilted golden halo shock rings,
/// and descending sacred golden sparkles.
/// </summary>
[VfxSpell("holy")]
public partial class HolyVfx : VfxBaseEffect
{
    private const int ConvergingBeamCount = 6;
    private const int BeamSampleCount = 12;
    private const int PearlOrbCount = 7;
    private const int ShockRingCount = 3;

    private readonly List<MeshInstance3D> _convergingBeams = new();
    private readonly Vector3[] _beamStartPoints = new Vector3[ConvergingBeamCount];
    private readonly Vector3[] _beamControlPoints = new Vector3[ConvergingBeamCount];
    private readonly Vector3[] _ribbonBuffer = new Vector3[BeamSampleCount];

    private readonly List<MeshInstance3D> _pearlOrbs = new();
    private readonly float[] _orbBaseAngles = new float[PearlOrbCount];

    private readonly List<MeshInstance3D> _shockRings = new();
    private readonly Vector3[] _ringBaseTiltsDeg =
    {
        new(-14.0f, 0.0f, 16.0f),
        new(34.0f, 22.0f, -26.0f),
        new(-38.0f, -24.0f, 30.0f)
    };

    private float _scale = 1.0f;
    private Vector3 _coreCenter;
    private VfxPalette _goldPalette;
    private VfxPalette _ivoryPalette;
    private VfxPalette _pearlPalette;
    private VfxPalette _supernovaPalette;

    private MeshInstance3D? _outerSigil;
    private MeshInstance3D? _innerSigil;
    private MeshInstance3D? _lightPillar;
    private MeshInstance3D? _corePearl;
    private CpuParticles3D? _sacredSnow;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.4f;
        ImpactTime = 1.25f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _coreCenter = Context.TargetPos + new Vector3(0.0f, 1.05f * _scale, 0.0f);

        VfxPalette baseHoly = Context.Theme == VfxTheme.Holy
            ? Palette
            : VfxPalettes.Get(VfxTheme.Holy);

        _goldPalette = baseHoly;
        _ivoryPalette = new VfxPalette(
            Core: new Color(1.00f, 0.99f, 0.95f, 1.0f),
            Primary: new Color(1.00f, 0.94f, 0.72f, 1.0f),
            Secondary: baseHoly.Primary,
            DarkAccent: baseHoly.DarkAccent,
            LightColor: baseHoly.LightColor);
        _pearlPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(1.00f, 0.93f, 0.64f, 0.92f),
            Secondary: new Color(0.88f, 0.52f, 0.10f, 0.90f),
            DarkAccent: baseHoly.DarkAccent,
            LightColor: baseHoly.LightColor);
        _supernovaPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(1.00f, 0.99f, 0.92f, 1.0f),
            Secondary: new Color(0.88f, 0.52f, 0.10f, 1.0f),
            DarkAccent: baseHoly.DarkAccent,
            LightColor: Colors.White);

        // Phase 1: Grand 8-pointed golden cathedral sigil + inner counter-rotating rose
        _outerSigil = VfxPrimitives.CreateRuneSeal(2.2f * _scale, _goldPalette, starPoints: 8, spinSpeed: 0.55f, emission: 3.0f);
        _outerSigil.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_outerSigil, "ring_count", 4.0f);
        AddChild(_outerSigil);

        _innerSigil = VfxPrimitives.CreateRuneSeal(1.18f * _scale, _ivoryPalette, starPoints: 8, spinSpeed: -0.95f, emission: 2.3f);
        _innerSigil.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        VfxPrimitives.SetShaderParam(_innerSigil, "ring_count", 2.0f);
        AddChild(_innerSigil);

        // Phase 1: 6 converging ivory-gold beams from high perimeter into the target
        _convergingBeams.Clear();
        for (int i = 0; i < ConvergingBeamCount; i++)
        {
            float angle = (i / (float)ConvergingBeamCount) * Mathf.Tau + 0.25f;
            float perimRadius = (2.65f + 0.25f * VfxKit.Hash(i, 11, 3)) * _scale;
            float perimHeight = (3.85f + 0.75f * VfxKit.Hash(i, 23, 7)) * _scale;

            Vector3 start = Context.TargetPos + new Vector3(
                Mathf.Cos(angle) * perimRadius,
                perimHeight,
                Mathf.Sin(angle) * perimRadius);
            Vector3 tangentDir = new(-Mathf.Sin(angle), 0.0f, Mathf.Cos(angle));
            Vector3 mid = start.Lerp(_coreCenter, 0.45f)
                + tangentDir * (0.95f * _scale)
                + Vector3.Up * (0.65f * _scale);

            _beamStartPoints[i] = start;
            _beamControlPoints[i] = mid;

            MeshInstance3D beam = VfxPrimitives.CreateDynamicRibbon(_ivoryPalette, emission: 3.4f, jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(beam, "core_width", 0.34f);
            beam.Visible = false;
            AddChild(beam);
            _convergingBeams.Add(beam);
        }

        // Phase 2: 7 luminous translucent pearl-gold spheres spiraling inward
        _pearlOrbs.Clear();
        for (int i = 0; i < PearlOrbCount; i++)
        {
            _orbBaseAngles[i] = (i / (float)PearlOrbCount) * Mathf.Tau;
            MeshInstance3D orb = VfxPrimitives.CreateEnergySphere(0.16f * _scale, _pearlPalette, emission: 1.7f, displaceAmp: 0.035f);
            VfxPrimitives.SetShaderParam(orb, "alpha_scale", 0.78f);
            VfxPrimitives.SetShaderParam(orb, "fresnel_power", 1.8f);
            orb.Visible = false;
            AddChild(orb);
            _pearlOrbs.Add(orb);
        }

        // Phase 2/3: Crisp translucent vertical golden cathedral light pillar
        _lightPillar = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.44f * _scale,
            bottomRadius: 0.62f * _scale,
            height: 3.8f * _scale,
            palette: _goldPalette,
            emission: 1.75f,
            scroll: new Vector2(0.18f, -1.9f));
        _lightPillar.Position = Context.TargetPos + Vector3.Up * (1.9f * _scale);
        VfxPrimitives.SetShaderParam(_lightPillar, "fresnel_power", 2.8f);
        VfxPrimitives.SetShaderParam(_lightPillar, "vertical_fade", 0.28f);
        VfxPrimitives.SetShaderParam(_lightPillar, "alpha_scale", 0.0f);
        _lightPillar.Visible = false;
        AddChild(_lightPillar);

        // Phase 2/3: Singular incandescent core -> supernova pearl
        _corePearl = VfxPrimitives.CreateEnergySphere(0.32f * _scale, _supernovaPalette, emission: 4.2f, displaceAmp: 0.05f);
        _corePearl.Position = _coreCenter;
        _corePearl.Visible = false;
        AddChild(_corePearl);

        // Phase 3: Triple tilted golden halo shock rings
        _shockRings.Clear();
        for (int i = 0; i < ShockRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.34f * _scale, 0.56f * _scale, _goldPalette, emission: 3.4f);
            ring.Position = _coreCenter;
            ring.RotationDegrees = _ringBaseTiltsDeg[i];
            ring.Visible = false;
            AddChild(ring);
            _shockRings.Add(ring);
        }

        // Phase 4: Descending sacred golden sparkles drifting like snow
        _sacredSnow = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 1.05f,
            speedMin: 0.25f * _scale,
            speedMax: 0.75f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: _ivoryPalette.Core,
            endColor: _goldPalette.Secondary,
            gravity: new Vector3(0.0f, -0.52f * _scale, 0.0f),
            direction: Vector3.Down,
            spread: 40.0f,
            starSprite: true,
            additive: true);
        _sacredSnow.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _sacredSnow.EmissionBoxExtents = new Vector3(2.15f * _scale, 0.35f * _scale, 2.15f * _scale);
        _sacredSnow.Position = Context.TargetPos + new Vector3(0.0f, 3.25f * _scale, 0.0f);
        _sacredSnow.Emitting = false;
        AddChild(_sacredSnow);

        // Dynamic arena-flooding golden-white OmniLight
        _dynamicLight = VfxPrimitives.CreateDynamicLight(_goldPalette.LightColor, energy: 0.0f, range: 11.5f * _scale);
        _dynamicLight.Position = _coreCenter + new Vector3(0.0f, 0.4f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.30f, -2.4f);

        CpuParticles3D starBurst = VfxPrimitives.CreateParticleBurst(
            count: 56,
            lifetime: 0.75f,
            speedMin: 2.6f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: Colors.White,
            endColor: _goldPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f * _scale, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        starBurst.Position = _coreCenter;
        AddChild(starBurst);

        CpuParticles3D radiantHaloBurst = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.55f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.45f * _scale,
            startColor: _supernovaPalette.Core,
            endColor: _goldPalette.Secondary,
            gravity: new Vector3(0.0f, 0.35f * _scale, 0.0f),
            spread: 175.0f,
            starSprite: false,
            additive: true);
        radiantHaloBurst.Position = _coreCenter;
        AddChild(radiantHaloBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCathedralSigils(t);
        UpdateConvergingBeams(t);
        UpdatePearlSpheres(t);
        UpdateLightPillar(t);
        UpdateSupernovaCore(t);
        UpdateShockRings(t);
        UpdateSacredSnow(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCathedralSigils(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.48f);
        float revealProgress = VfxKit.EaseOutCubic(openU);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.85f, 2.38f, t);
        float surge = 1.0f + 0.65f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.26f);

        UpdateSigilNode(_outerSigil, _goldPalette, t * 0.45f, revealProgress, scaleIn, fadeOut, 3.0f * surge);
        UpdateSigilNode(_innerSigil, _ivoryPalette, -t * 0.72f, revealProgress, scaleIn, fadeOut, 2.3f * surge);
    }

    private static void UpdateSigilNode(
        MeshInstance3D? sigil,
        VfxPalette pal,
        float rotY,
        float revealProgress,
        float scaleIn,
        float fadeOut,
        float emission)
    {
        if (sigil is null)
        {
            return;
        }

        sigil.Visible = fadeOut > 0.01f && revealProgress > 0.005f;
        sigil.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
        sigil.Rotation = new Vector3(0.0f, rotY, 0.0f);

        VfxPrimitives.SetShaderParam(sigil, "progress", revealProgress);
        VfxPrimitives.SetShaderParam(sigil, "emission_strength", emission * fadeOut);
        VfxPrimitives.SetShaderParam(sigil, "primary_color", new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, fadeOut));
        if (sigil.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, fadeOut);
            std.EmissionEnergyMultiplier = emission * fadeOut;
        }
    }

    private void UpdateConvergingBeams(float t)
    {
        for (int i = 0; i < _convergingBeams.Count; i++)
        {
            MeshInstance3D beam = _convergingBeams[i];
            float delay = i * 0.035f;
            float localT = t - delay;
            const float beamEnd = 1.42f;

            if (localT <= 0.0f || localT >= beamEnd)
            {
                beam.Visible = false;
                continue;
            }

            float travelU = VfxKit.Clamp01(localT / 0.95f);
            float headU = VfxKit.EaseOutCubic(travelU);
            float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((localT - 0.38f) / (beamEnd - 0.38f)));

            if (headU - tailU <= 0.02f)
            {
                beam.Visible = false;
                continue;
            }

            beam.Visible = true;
            Vector3 p0 = _beamStartPoints[i];
            Vector3 p1 = _beamControlPoints[i];

            for (int s = 0; s < BeamSampleCount; s++)
            {
                float frac = s / (float)(BeamSampleCount - 1);
                float sampleU = Mathf.Lerp(tailU, headU, frac);
                _ribbonBuffer[s] = VfxKit.BezierQuad(p0, p1, _coreCenter, sampleU);
            }

            float fade = VfxKit.Span(localT, 0.0f, beamEnd, 0.14f);
            float wHead = 0.22f * _scale * fade;
            float wTail = 0.05f * _scale * fade;
            VfxPrimitives.UpdateRibbon(beam, _ribbonBuffer, wTail, wHead);
            VfxPrimitives.SetShaderParam(beam, "alpha_scale", fade);
        }
    }

    private void UpdatePearlSpheres(float t)
    {
        const float start = 0.65f;
        float span = ImpactTime - start;

        if (t < start || t >= ImpactTime)
        {
            for (int i = 0; i < _pearlOrbs.Count; i++)
            {
                _pearlOrbs[i].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - start) / span);
        float inward = VfxKit.EaseInCubic(u);
        float rise = VfxKit.EaseOutCubic(VfxKit.Clamp01(u * 1.25f));
        float appear = VfxKit.SmoothStep(0.0f, 0.18f, u);
        float radius = Mathf.Lerp(1.85f * _scale, 0.04f * _scale, inward);
        float spinAngle = u * u * 5.6f;

        for (int i = 0; i < _pearlOrbs.Count; i++)
        {
            MeshInstance3D orb = _pearlOrbs[i];
            orb.Visible = true;

            float angle = _orbBaseAngles[i] + spinAngle;
            float heightOffset = Mathf.Lerp(-0.75f * _scale, 0.45f * _scale, rise)
                + 0.14f * _scale * Mathf.Sin(u * Mathf.Pi * 2.0f + i);
            float y = Mathf.Lerp(_coreCenter.Y + heightOffset, _coreCenter.Y, VfxKit.EaseInExpo(u));

            orb.Position = new Vector3(
                _coreCenter.X + Mathf.Cos(angle) * radius,
                y,
                _coreCenter.Z + Mathf.Sin(angle) * radius);

            float orbScale = appear * Mathf.Lerp(0.85f, 1.35f, Mathf.Sin(u * Mathf.Pi)) * Mathf.Lerp(1.0f, 0.42f, VfxKit.EaseInExpo(u));
            orb.Scale = Vector3.One * Mathf.Max(0.1f, orbScale);
            VfxPrimitives.SetShaderParam(orb, "alpha_scale", 0.80f * appear);
            VfxPrimitives.SetShaderParam(orb, "emission_strength", Mathf.Lerp(1.25f, 1.7f, u));
        }
    }

    private void UpdateLightPillar(float t)
    {
        if (_lightPillar is null)
        {
            return;
        }

        const float start = 0.85f;
        const float end = 1.98f;
        float span = VfxKit.Span(t, start, end, 0.22f);
        if (span <= 0.01f)
        {
            _lightPillar.Visible = false;
            return;
        }

        _lightPillar.Visible = true;
        float openU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - start) / 0.32f));
        float impactFlare = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f);
        float widthScale = Mathf.Lerp(0.75f, 1.05f, openU) * (1.0f + 0.28f * impactFlare);
        float dissolve = VfxKit.SmoothStep(1.55f, end, t);

        _lightPillar.Scale = new Vector3(widthScale, Mathf.Max(0.15f, openU), widthScale);
        _lightPillar.Position = Context.TargetPos + Vector3.Up * (1.9f * _scale * Mathf.Max(0.15f, openU));
        _lightPillar.Rotation = new Vector3(0.0f, t * 0.65f, 0.0f);

        VfxPrimitives.SetShaderParam(_lightPillar, "alpha_scale", 0.38f * span);
        VfxPrimitives.SetShaderParam(_lightPillar, "dissolve", dissolve);
        VfxPrimitives.SetShaderParam(_lightPillar, "emission_strength", (1.65f + 0.55f * impactFlare) * span);
    }

    private void UpdateSupernovaCore(float t)
    {
        if (_corePearl is null)
        {
            return;
        }

        if (t < 0.65f || t >= 1.88f)
        {
            _corePearl.Visible = false;
            return;
        }

        _corePearl.Visible = true;

        if (t < ImpactTime)
        {
            // Charge then sharp implosion right before ImpactTime
            float chargeU = VfxKit.Clamp01((t - 0.65f) / 0.50f);
            float implodeU = VfxKit.Clamp01((t - 1.15f) / (ImpactTime - 1.15f));
            float chargeScale = Mathf.Lerp(0.12f, 1.15f, VfxKit.EaseOutCubic(chargeU));
            float scale = Mathf.Lerp(chargeScale, 0.16f, VfxKit.EaseInCubic(implodeU));

            _corePearl.Scale = Vector3.One * scale;
            VfxPrimitives.SetShaderParam(_corePearl, "dissolve", 0.0f);
            VfxPrimitives.SetShaderParam(_corePearl, "alpha_scale", Mathf.Lerp(0.45f, 1.0f, chargeU));
            VfxPrimitives.SetShaderParam(_corePearl, "emission_strength", Mathf.Lerp(2.5f, 6.2f, chargeU + implodeU * 0.5f));
        }
        else
        {
            // Blinding pure-white supernova outward expansion
            float expU = VfxKit.Clamp01((t - ImpactTime) / 0.60f);
            float scale = Mathf.Lerp(0.20f, 7.6f, VfxKit.EaseOutCubic(expU));
            float dissolve = VfxKit.SmoothStep(0.30f, 1.0f, expU);
            float emission = Mathf.Lerp(6.4f, 1.2f, expU);
            float alpha = 1.0f - VfxKit.EaseInCubic(VfxKit.Clamp01((expU - 0.55f) / 0.45f));

            _corePearl.Scale = Vector3.One * scale;
            VfxPrimitives.SetShaderParam(_corePearl, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_corePearl, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_corePearl, "emission_strength", emission);

            if (_corePearl.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(1.0f, 1.0f, 1.0f, alpha);
                std.EmissionEnergyMultiplier = emission * alpha;
            }
        }
    }

    private void UpdateShockRings(float t)
    {
        for (int i = 0; i < _shockRings.Count; i++)
        {
            MeshInstance3D ring = _shockRings[i];
            float delay = i * 0.055f;
            float age = t - (ImpactTime + delay);
            const float ringDuration = 0.60f;

            if (age <= 0.0f || age >= ringDuration)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float u = VfxKit.Clamp01(age / ringDuration);
            float expand = Mathf.Lerp(0.45f, (6.4f + i * 0.75f) * _scale, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);

            ring.Scale = new Vector3(expand, 1.0f, expand);
            Vector3 tilt = _ringBaseTiltsDeg[i];
            ring.RotationDegrees = new Vector3(tilt.X, tilt.Y + age * (95.0f * (i % 2 == 0 ? 1.0f : -1.0f)), tilt.Z);

            if (ring.MaterialOverride is StandardMaterial3D std)
            {
                Color col = i == 0 ? _ivoryPalette.Primary : _goldPalette.Primary;
                std.AlbedoColor = new Color(col.R, col.G, col.B, alpha);
                std.EmissionEnergyMultiplier = 3.4f * alpha;
            }
        }
    }

    private void UpdateSacredSnow(float t)
    {
        if (_sacredSnow is null)
        {
            return;
        }

        _sacredSnow.Emitting = t >= 1.50f && t <= 2.12f;
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float chargeGlow = 1.6f * VfxKit.Span(t, 0.05f, ImpactTime + 0.10f, 0.30f);
        float implosionSurge = 2.4f * VfxKit.SmoothStep(0.85f, ImpactTime, t) * (1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.15f, t));
        float supernovaFlood = 9.8f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.28f);

        _dynamicLight.LightEnergy = chargeGlow + implosionSurge + supernovaFlood;
    }
}
