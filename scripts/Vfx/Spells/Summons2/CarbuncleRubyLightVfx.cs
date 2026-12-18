using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Carbuncle Summon — Ruby Light (Party Reflect) VFX:
/// raises a gleaming faceted Crimson Ruby Prism above the target scattering warm rose-gold
/// star sparks, pulses brilliantly at impact to shoot curved ruby-gold light beams into every
/// ally position in <see cref="VfxBaseEffect.GetImpactPoints"/>, wraps each unit in an
/// iridescent rose-gold hexagonal Reflect dome and spinning floor rune ring, then ascends the
/// prism in a sparkle shower as domes shimmer and dissolve.
/// </summary>
[VfxSpell("carbuncle_ruby_light")]
public partial class CarbuncleRubyLightVfx : VfxBaseEffect
{
    private const int MaxAllyTargets = 3;
    private const int BeamSamples = 14;

    private const float PrismRiseEnd = 0.65f;
    private const float BeamsStart = 0.68f;
    private const float AscendStart = 1.65f;

    private static readonly VfxPalette CrimsonRubyPalette = new(
        Core: new Color(1.00f, 0.92f, 0.90f, 1.0f),
        Primary: new Color(0.96f, 0.16f, 0.34f, 1.0f),
        Secondary: new Color(0.56f, 0.04f, 0.18f, 1.0f),
        DarkAccent: new Color(0.20f, 0.02f, 0.08f, 1.0f),
        LightColor: new Color(1.00f, 0.44f, 0.56f, 1.0f));

    private static readonly VfxPalette RoseGoldPalette = new(
        Core: new Color(1.00f, 0.95f, 0.88f, 1.0f),
        Primary: new Color(1.00f, 0.62f, 0.58f, 1.0f),
        Secondary: new Color(0.84f, 0.22f, 0.42f, 1.0f),
        DarkAccent: new Color(0.26f, 0.06f, 0.14f, 1.0f),
        LightColor: new Color(1.00f, 0.72f, 0.68f, 1.0f));

    private readonly Vector3[] _beamBuffer = new Vector3[BeamSamples];
    private readonly List<AllyReflectUnit> _allies = new();

    private float _scale;
    private Vector3 _prismApexPos;

    private Node3D? _rubyPrismRoot;
    private Material? _rubyOuterMat;
    private Material? _roseInnerMat;
    private MeshInstance3D? _prismHaloRing;
    private MeshInstance3D? _prismPulseRing;
    private MeshInstance3D? _centerSummonSeal;
    private CpuParticles3D? _prismSparks;
    private OmniLight3D? _rubyLight;

    private sealed class AllyReflectUnit
    {
        public Vector3 GroundPos;
        public Vector3 BeamArcOffset;
        public MeshInstance3D LightBeam = null!;
        public MeshInstance3D ReflectDome = null!;
        public MeshInstance3D FloorRune = null!;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _prismApexPos = Context.TargetPos + Vector3.Up * (2.40f * _scale);
        _allies.Clear();

        SetupRubyPrism();
        SetupAllyReflectUnits();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.18f, 0.20f, -1.2f);

        // Brilliant ruby-gold star spark burst from the Prism
        CpuParticles3D prismBurst = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.72f,
            speedMin: 2.0f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: RoseGoldPalette.Core,
            endColor: CrimsonRubyPalette.Primary,
            gravity: new Vector3(0.0f, -0.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        prismBurst.Position = _prismApexPos;
        AddChild(prismBurst);

        // Chime spark bursts wrapping each ally unit
        for (int i = 0; i < _allies.Count; i++)
        {
            CpuParticles3D allyBurst = VfxPrimitives.CreateParticleBurst(
                count: 16,
                lifetime: 0.58f,
                speedMin: 1.3f * _scale,
                speedMax: 3.2f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: RoseGoldPalette.Core,
                endColor: RoseGoldPalette.Primary,
                gravity: new Vector3(0.0f, 0.45f * _scale, 0.0f),
                spread: 165.0f,
                starSprite: true,
                additive: true);
            allyBurst.Position = _allies[i].GroundPos + Vector3.Up * (0.90f * _scale);
            AddChild(allyBurst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateRubyPrism(t);
        UpdateAllyBeamsAndDomes(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupRubyPrism()
    {
        _centerSummonSeal = VfxPrimitives.CreateRuneSeal(1.65f * _scale, CrimsonRubyPalette, starPoints: 6, spinSpeed: 1.05f, emission: 1.50f);
        _centerSummonSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_centerSummonSeal, "progress", 0.0f);
        AddChild(_centerSummonSeal);

        // Faceted Crimson Ruby Prism formed by opposed double CreateCrystalSpikeMesh diamond halves
        _rubyPrismRoot = new Node3D { Visible = false };
        AddChild(_rubyPrismRoot);

        ArrayMesh halfCrystal = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.42f * _scale, height: 0.80f * _scale, sides: 6);
        _rubyOuterMat = VfxPrimitives.CreateCrystalMaterial(CrimsonRubyPalette, alpha: 0.92f, emission: 1.65f);

        MeshInstance3D upperHalf = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _rubyOuterMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _rubyPrismRoot.AddChild(upperHalf);

        MeshInstance3D lowerHalf = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _rubyOuterMat,
            Rotation = new Vector3(Mathf.Pi, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _rubyPrismRoot.AddChild(lowerHalf);

        // Inner faceted rose-gold prism core for rich 3-value ruby/rose-gold contrast
        _roseInnerMat = VfxPrimitives.CreateCrystalMaterial(RoseGoldPalette, alpha: 0.85f, emission: 1.75f);
        MeshInstance3D innerUpper = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _roseInnerMat,
            Scale = Vector3.One * 0.54f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _rubyPrismRoot.AddChild(innerUpper);

        MeshInstance3D innerLower = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _roseInnerMat,
            Rotation = new Vector3(Mathf.Pi, 0.0f, 0.0f),
            Scale = Vector3.One * 0.54f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _rubyPrismRoot.AddChild(innerLower);

        _prismHaloRing = VfxPrimitives.CreateShockRing(0.58f * _scale, 0.78f * _scale, RoseGoldPalette, emission: 1.65f);
        _prismHaloRing.Rotation = new Vector3(Mathf.DegToRad(18.0f), 0.0f, Mathf.DegToRad(-12.0f));
        _rubyPrismRoot.AddChild(_prismHaloRing);

        _prismPulseRing = VfxPrimitives.CreateShockRing(0.88f, 1.0f, CrimsonRubyPalette, emission: 1.75f);
        _prismPulseRing.Position = _prismApexPos;
        _prismPulseRing.Visible = false;
        AddChild(_prismPulseRing);
    }

    private void SetupAllyReflectUnits()
    {
        float minDist = 1.85f * _scale;
        IReadOnlyList<Vector3> points = GetImpactPoints();
        List<Vector3> selected = new();
        for (int i = 0; i < points.Count && selected.Count < MaxAllyTargets; i++)
        {
            Vector3 candidate = points[i];
            bool tooClose = false;
            for (int j = 0; j < selected.Count; j++)
            {
                if (selected[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                selected.Add(candidate);
            }
        }

        if (selected.Count == 0)
        {
            selected.Add(Context.TargetPos);
        }

        for (int i = 0; i < selected.Count; i++)
        {
            Vector3 pos = selected[i];

            // Ruby-gold light beam shooting from the Ruby Prism into each ally position
            VfxPalette beamPal = i % 2 == 0 ? RoseGoldPalette : CrimsonRubyPalette;
            MeshInstance3D beam = VfxPrimitives.CreateDynamicRibbon(beamPal, emission: 1.80f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(beam, "core_width", 0.32f);
            VfxPrimitives.SetShaderParam(beam, "scroll_speed", 4.0f);
            beam.Visible = false;
            AddChild(beam);

            // Iridescent rose-gold hexagonal Reflect hemisphere dome near floor
            MeshInstance3D dome = VfxPrimitives.CreateShieldDome(0.85f * _scale, RoseGoldPalette, hexScale: 8.5f, emission: 1.15f);
            if (dome.Mesh is SphereMesh domeSphere)
            {
                domeSphere.IsHemisphere = true;
                domeSphere.Height = domeSphere.Radius;
            }
            dome.Position = pos + new Vector3(0.0f, 0.05f, 0.0f);
            VfxPrimitives.SetShaderParam(dome, "fresnel_power", 3.8f);
            VfxPrimitives.SetShaderParam(dome, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(dome, "dissolve", 0.0f);
            dome.Visible = false;
            AddChild(dome);

            // Spinning floor rune ring beneath each ally
            MeshInstance3D rune = VfxPrimitives.CreateRuneSeal(1.16f * _scale, RoseGoldPalette, starPoints: 6, spinSpeed: i % 2 == 0 ? 1.35f : -1.35f, emission: 1.10f);
            rune.Position = pos + new Vector3(0.0f, 0.06f, 0.0f);
            VfxPrimitives.SetShaderParam(rune, "progress", 0.0f);
            rune.Visible = false;
            AddChild(rune);

            Vector3 radial = pos - Context.TargetPos;
            radial.Y = 0.0f;
            if (radial.LengthSquared() < 0.04f)
            {
                radial = Vector3.Right;
            }
            else
            {
                radial = radial.Normalized();
            }

            _allies.Add(new AllyReflectUnit
            {
                GroundPos = pos,
                BeamArcOffset = radial * (0.65f * _scale),
                LightBeam = beam,
                ReflectDome = dome,
                FloorRune = rune
            });
        }
    }

    private void SetupParticlesAndLight()
    {
        _prismSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.78f,
            speedMin: 0.8f * _scale,
            speedMax: 2.3f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: RoseGoldPalette.Core,
            endColor: CrimsonRubyPalette.Primary,
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            direction: Vector3.Up,
            spread: 170.0f,
            starSprite: true,
            additive: true);
        _prismSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _prismSparks.EmissionSphereRadius = 0.45f * _scale;
        _prismSparks.Position = _prismApexPos;
        _prismSparks.Emitting = false;
        AddChild(_prismSparks);

        _rubyLight = VfxPrimitives.CreateDynamicLight(RoseGoldPalette.LightColor, energy: 0.0f, range: 11.5f * _scale);
        _rubyLight.Position = _prismApexPos;
        AddChild(_rubyLight);
    }

    private void UpdateRubyPrism(float t)
    {
        if (_centerSummonSeal is not null)
        {
            float sealEnv = VfxKit.Span(t, 0.0f, 1.85f, 0.22f);
            _centerSummonSeal.Visible = sealEnv > 0.01f;
            if (_centerSummonSeal.Visible)
            {
                float s = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.38f)));
                _centerSummonSeal.Scale = new Vector3(s, 1.0f, s);
                _centerSummonSeal.Rotation = new Vector3(0.0f, t * 0.95f, 0.0f);
                VfxPrimitives.SetShaderParam(_centerSummonSeal, "progress", sealEnv);
                VfxPrimitives.SetShaderParam(_centerSummonSeal, "emission_strength", 1.50f * sealEnv);
                VfxPrimitives.SetShaderParam(_centerSummonSeal, "time_offset", t);
            }
        }

        if (_rubyPrismRoot is not null)
        {
            float dissolve = VfxKit.SmoothStep(AscendStart + 0.10f, Duration - 0.04f, t);
            if (dissolve >= 0.99f)
            {
                _rubyPrismRoot.Visible = false;
            }
            else
            {
                float riseU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / PrismRiseEnd));
                float ascendU = VfxKit.EaseInCubic(VfxKit.SmoothStep(AscendStart, Duration, t));
                float hoverY = Mathf.Lerp(0.35f, 2.40f, riseU) + Mathf.Sin(t * 4.0f) * 0.08f + ascendU * 2.50f;

                float pulse = 1.0f + 0.26f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.22f);
                float appearScale = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.24f));

                _rubyPrismRoot.Visible = true;
                _rubyPrismRoot.Position = Context.TargetPos + Vector3.Up * (hoverY * _scale);
                _rubyPrismRoot.Rotation = new Vector3(0.0f, t * 2.4f + ascendU * 4.0f, 0.0f);
                _rubyPrismRoot.Scale = Vector3.One * (appearScale * pulse * (1.0f - 0.25f * dissolve));

                if (_rubyOuterMat is ShaderMaterial outerSm)
                {
                    outerSm.SetShaderParameter("alpha_val", 0.92f * (1.0f - dissolve));
                    outerSm.SetShaderParameter("dissolve", dissolve);
                    outerSm.SetShaderParameter("emission_strength", 1.65f * pulse * (1.0f - 0.45f * dissolve));
                }

                if (_roseInnerMat is ShaderMaterial innerSm)
                {
                    innerSm.SetShaderParameter("alpha_val", 0.85f * (1.0f - dissolve));
                    innerSm.SetShaderParameter("dissolve", dissolve);
                    innerSm.SetShaderParameter("emission_strength", 1.75f * pulse * (1.0f - 0.45f * dissolve));
                }

                if (_prismHaloRing is not null)
                {
                    ApplyShockRingAlpha(_prismHaloRing, RoseGoldPalette.Primary, (1.0f - dissolve) * 0.85f, 1.65f);
                }

                if (_prismSparks is not null)
                {
                    _prismSparks.Position = _rubyPrismRoot.Position;
                }
            }
        }

        // Expanding pulse shock ring from the Ruby Prism at ImpactTime
        if (_prismPulseRing is not null)
        {
            float pulseAge = t - ImpactTime;
            const float pulseDur = 0.55f;
            if (pulseAge < 0.0f || pulseAge >= pulseDur)
            {
                _prismPulseRing.Visible = false;
            }
            else
            {
                float pu = VfxKit.Clamp01(pulseAge / pulseDur);
                float pScale = Mathf.Lerp(0.45f, 1.8f, VfxKit.EaseOutCubic(pu)) * _scale;
                float pAlpha = 1.0f - VfxKit.EaseOutQuad(pu);
                _prismPulseRing.Visible = pAlpha > 0.01f;
                _prismPulseRing.Scale = new Vector3(pScale, 1.0f, pScale);
                ApplyShockRingAlpha(_prismPulseRing, CrimsonRubyPalette.Primary, pAlpha, 1.75f);
            }
        }
    }

    private void UpdateAllyBeamsAndDomes(float t)
    {
        Vector3 prismPos = _rubyPrismRoot is not null ? _rubyPrismRoot.Position : _prismApexPos;

        for (int i = 0; i < _allies.Count; i++)
        {
            AllyReflectUnit ally = _allies[i];

            // Phase 2: Curved ruby-gold light beam shooting into ally dome
            float beamDelay = i * 0.025f;
            float beamStart = BeamsStart + beamDelay;
            float beamEnd = 1.48f + beamDelay;
            float beamEnv = VfxKit.Span(t, beamStart, beamEnd, 0.14f);

            if (beamEnv > 0.01f)
            {
                float extendU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - beamStart) / 0.24f));
                Vector3 endTarget = ally.GroundPos + Vector3.Up * (0.92f * _scale);
                Vector3 ctrl1 = prismPos + Vector3.Up * (0.55f * _scale) + ally.BeamArcOffset;
                Vector3 ctrl2 = endTarget + Vector3.Up * (0.95f * _scale) + ally.BeamArcOffset * 0.6f;

                for (int s = 0; s < BeamSamples; s++)
                {
                    float frac = (s / (float)(BeamSamples - 1)) * extendU;
                    _beamBuffer[s] = VfxKit.BezierCubic(prismPos, ctrl1, ctrl2, endTarget, frac);
                }

                ally.LightBeam.Visible = true;
                VfxPrimitives.UpdateRibbon(ally.LightBeam, _beamBuffer, 0.16f * _scale * beamEnv, 0.28f * _scale * beamEnv);
                VfxPrimitives.SetShaderParam(ally.LightBeam, "alpha_scale", 0.88f * beamEnv);
                VfxPrimitives.SetShaderParam(ally.LightBeam, "time_offset", t);
            }
            else
            {
                ally.LightBeam.Visible = false;
            }

            // Phase 2 -> Phase 3: Iridescent rose-gold hexagonal Reflect dome + spinning floor rune ring
            float domeStart = ImpactTime - 0.06f + beamDelay;
            if (t < domeStart)
            {
                ally.ReflectDome.Visible = false;
                ally.FloorRune.Visible = false;
                continue;
            }

            float snapU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - domeStart) / 0.22f));
            float dissolve = VfxKit.SmoothStep(AscendStart + 0.05f, Duration - 0.02f, t);
            float domeAlpha = 0.36f * (1.0f - dissolve);

            if (domeAlpha > 0.01f)
            {
                float shimmer = 1.0f + 0.08f * Mathf.Sin(t * 7.0f + i * 1.1f);
                ally.ReflectDome.Visible = true;
                ally.ReflectDome.Scale = Vector3.One * (snapU * shimmer);
                VfxPrimitives.SetShaderParam(ally.ReflectDome, "alpha_scale", domeAlpha);
                VfxPrimitives.SetShaderParam(ally.ReflectDome, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(ally.ReflectDome, "emission_strength", 1.15f * (1.0f - 0.35f * dissolve));

                ally.FloorRune.Visible = true;
                ally.FloorRune.Scale = new Vector3(snapU, 1.0f, snapU);
                ally.FloorRune.Rotation = new Vector3(0.0f, (i % 2 == 0 ? 1.0f : -1.0f) * t * 1.4f, 0.0f);
                VfxPrimitives.SetShaderParam(ally.FloorRune, "progress", VfxKit.Clamp01((t - domeStart) / 0.18f) * (1.0f - dissolve));
                VfxPrimitives.SetShaderParam(ally.FloorRune, "emission_strength", 1.10f * (1.0f - dissolve));
                VfxPrimitives.SetShaderParam(ally.FloorRune, "time_offset", t);
            }
            else
            {
                ally.ReflectDome.Visible = false;
                ally.FloorRune.Visible = false;
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_prismSparks is not null)
        {
            _prismSparks.Emitting = t >= 0.06f && t <= Duration - 0.25f;
        }

        if (_rubyLight is not null)
        {
            float riseGlow = VfxKit.Span(t, 0.0f, 1.85f, 0.20f) * 1.35f;
            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f) * 1.65f;
            float fade = 1.0f - VfxKit.SmoothStep(AscendStart + 0.15f, Duration, t);
            _rubyLight.LightEnergy = (riseGlow + impactPulse) * fade;
            if (_rubyPrismRoot is not null)
            {
                _rubyLight.Position = _rubyPrismRoot.Position;
            }
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }
}
