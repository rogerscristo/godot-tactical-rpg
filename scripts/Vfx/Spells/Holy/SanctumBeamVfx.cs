using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Angelic Sanctum Beam spell VFX:
/// synchronized sky portal and ground seal, gathering light motes,
/// towering incandescent white-gold cathedral pillar with outer radiant aura,
/// 4 counter-rotating descending golden halos, star-spark bursts, radiant floor splash,
/// and narrow-thread dissipation into floating golden motes.
/// </summary>
[VfxSpell("sanctum_beam")]
public partial class SanctumBeamVfx : VfxBaseEffect
{
    private const float BeamHeightBase = 3.4f;
    private const int HaloCount = 4;
    private const int FloorRingCount = 2;

    private readonly List<MeshInstance3D> _descendingHalos = new();
    private readonly List<MeshInstance3D> _floorSplashRings = new();

    private float _scale = 1.0f;
    private float _beamHeight;
    private VfxPalette _goldPalette;
    private VfxPalette _whiteGoldPalette;

    private MeshInstance3D? _skyPortal;
    private MeshInstance3D? _groundSeal;
    private MeshInstance3D? _innerBeamCore;
    private MeshInstance3D? _outerBeamAura;
    private MeshInstance3D? _floorSplashOrb;
    private CpuParticles3D? _gatherMotes;
    private CpuParticles3D? _splashSparks;
    private CpuParticles3D? _dissipateMotes;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.80f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _beamHeight = BeamHeightBase * _scale;

        VfxPalette baseHoly = Context.Theme == VfxTheme.Holy
            ? Palette
            : VfxPalettes.Get(VfxTheme.Holy);

        _goldPalette = baseHoly;
        _whiteGoldPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(1.00f, 0.98f, 0.86f, 1.0f),
            Secondary: baseHoly.Primary,
            DarkAccent: baseHoly.DarkAccent,
            LightColor: Colors.White);

        // Phase 1: Luminous golden sky portal & matching ground seal
        _skyPortal = VfxPrimitives.CreateRuneSeal(1.75f * _scale, _goldPalette, starPoints: 8, spinSpeed: 1.05f, emission: 3.1f);
        _skyPortal.Position = Context.TargetPos + Vector3.Up * _beamHeight;
        VfxPrimitives.SetShaderParam(_skyPortal, "ring_count", 4.0f);
        AddChild(_skyPortal);

        _groundSeal = VfxPrimitives.CreateRuneSeal(1.75f * _scale, _goldPalette, starPoints: 8, spinSpeed: -1.05f, emission: 2.8f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_groundSeal, "ring_count", 4.0f);
        AddChild(_groundSeal);

        // Phase 1: Gathering light motes
        _gatherMotes = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.55f,
            speedMin: 0.40f * _scale,
            speedMax: 1.15f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: _whiteGoldPalette.Core,
            endColor: _goldPalette.Primary,
            gravity: new Vector3(0.0f, 2.2f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 25.0f,
            starSprite: true,
            additive: true);
        _gatherMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _gatherMotes.EmissionRingRadius = 1.45f * _scale;
        _gatherMotes.EmissionRingInnerRadius = 0.55f * _scale;
        _gatherMotes.EmissionRingHeight = 0.4f * _scale;
        _gatherMotes.Position = Context.TargetPos + new Vector3(0.0f, 0.25f * _scale, 0.0f);
        _gatherMotes.Emitting = false;
        AddChild(_gatherMotes);

        // Phase 2: Towering cathedral pillar (inner white-gold core + wider radiant outer aura)
        _innerBeamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.34f * _scale,
            bottomRadius: 0.38f * _scale,
            height: _beamHeight,
            palette: _whiteGoldPalette,
            emission: 2.4f,
            scroll: new Vector2(0.0f, -3.4f));
        VfxPrimitives.SetShaderParam(_innerBeamCore, "fresnel_power", 1.2f);
        _innerBeamCore.Visible = false;
        AddChild(_innerBeamCore);

        _outerBeamAura = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.85f * _scale,
            bottomRadius: 1.02f * _scale,
            height: _beamHeight,
            palette: _goldPalette,
            emission: 2.4f,
            scroll: new Vector2(0.32f, -2.0f));
        VfxPrimitives.SetShaderParam(_outerBeamAura, "alpha_scale", 0.72f);
        VfxPrimitives.SetShaderParam(_outerBeamAura, "fresnel_power", 1.8f);
        _outerBeamAura.Visible = false;
        AddChild(_outerBeamAura);

        // Phase 2: 4 counter-rotating golden halos descending along the beam
        _descendingHalos.Clear();
        for (int i = 0; i < HaloCount; i++)
        {
            MeshInstance3D halo = VfxPrimitives.CreateShockRing(0.78f * _scale, 1.12f * _scale, _goldPalette, emission: 3.1f);
            halo.Visible = false;
            AddChild(halo);
            _descendingHalos.Add(halo);
        }

        // Phase 2: Radiant floor splash dome & expanding ground shock rings
        float splashRadius = 0.42f * _scale;
        _floorSplashOrb = VfxPrimitives.CreateEnergySphere(splashRadius, _goldPalette, emission: 1.6f, displaceAmp: 0.06f);
        if (_floorSplashOrb.Mesh is SphereMesh splashMesh)
        {
            splashMesh.IsHemisphere = true;
            splashMesh.Height = splashRadius;
        }
        VfxPrimitives.SetShaderParam(_floorSplashOrb, "alpha_scale", 0.32f);
        _floorSplashOrb.Position = Context.TargetPos + new Vector3(0.0f, 0.14f * _scale, 0.0f);
        _floorSplashOrb.Visible = false;
        AddChild(_floorSplashOrb);

        _floorSplashRings.Clear();
        for (int i = 0; i < FloorRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.78f * _scale, _goldPalette, emission: 3.2f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.08f + i * 0.02f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _floorSplashRings.Add(ring);
        }

        _splashSparks = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.52f,
            speedMin: 1.6f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: Colors.White,
            endColor: _goldPalette.Primary,
            gravity: new Vector3(0.0f, -2.8f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 78.0f,
            starSprite: true,
            additive: true);
        _splashSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _splashSparks.EmissionRingRadius = 0.75f * _scale;
        _splashSparks.EmissionRingInnerRadius = 0.25f * _scale;
        _splashSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.18f * _scale, 0.0f);
        _splashSparks.Emitting = false;
        AddChild(_splashSparks);

        // Phase 3: Floating golden motes left as beam vanishes
        _dissipateMotes = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.85f,
            speedMin: 0.20f * _scale,
            speedMax: 0.75f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: _whiteGoldPalette.Core,
            endColor: _goldPalette.Secondary,
            gravity: new Vector3(0.0f, 0.35f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _dissipateMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissipateMotes.EmissionBoxExtents = new Vector3(0.45f * _scale, _beamHeight * 0.45f, 0.45f * _scale);
        _dissipateMotes.Position = Context.TargetPos + Vector3.Up * (_beamHeight * 0.5f);
        _dissipateMotes.Emitting = false;
        AddChild(_dissipateMotes);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_goldPalette.LightColor, energy: 0.0f, range: 9.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + new Vector3(0.0f, 1.45f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.30f, 0.25f, -1.8f);

        CpuParticles3D impactStarBurst = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.68f,
            speedMin: 2.2f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: _goldPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f * _scale, 0.0f),
            spread: 115.0f,
            starSprite: true,
            additive: true);
        impactStarBurst.Direction = Vector3.Up;
        impactStarBurst.Position = Context.TargetPos + new Vector3(0.0f, 0.24f * _scale, 0.0f);
        AddChild(impactStarBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePortals(t);
        UpdateBeamPillar(t);
        UpdateDescendingHalos(t);
        UpdateFloorSplash(t);
        UpdateParticleEmitters(t);
        UpdateDynamicLight(t);
    }

    private void UpdatePortals(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.45f);
        float revealProgress = VfxKit.EaseOutCubic(openU);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.75f, 2.22f, t);
        float beamSurge = 1.0f + 0.45f * VfxKit.Span(t, 0.42f, 1.65f, 0.15f);

        UpdateSealNode(_skyPortal, t * 0.95f, revealProgress, scaleIn, fadeOut, 3.1f * beamSurge);
        UpdateSealNode(_groundSeal, -t * 0.95f, revealProgress, scaleIn, fadeOut, 2.8f * beamSurge);
    }

    private void UpdateSealNode(
        MeshInstance3D? seal,
        float rotY,
        float revealProgress,
        float scaleIn,
        float fadeOut,
        float emission)
    {
        if (seal is null)
        {
            return;
        }

        seal.Visible = fadeOut > 0.01f && revealProgress > 0.005f;
        seal.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
        seal.Rotation = new Vector3(0.0f, rotY, 0.0f);

        VfxPrimitives.SetShaderParam(seal, "progress", revealProgress);
        VfxPrimitives.SetShaderParam(seal, "emission_strength", emission * fadeOut);
        VfxPrimitives.SetShaderParam(seal, "primary_color", new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, fadeOut));
        if (seal.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, fadeOut);
            std.EmissionEnergyMultiplier = emission * fadeOut;
        }
    }

    private void UpdateBeamPillar(float t)
    {
        const float beamStart = 0.42f;
        const float beamLand = 0.62f;
        const float beamEnd = 2.15f;

        if (t <= beamStart || t >= beamEnd)
        {
            if (_innerBeamCore is not null)
            {
                _innerBeamCore.Visible = false;
            }
            if (_outerBeamAura is not null)
            {
                _outerBeamAura.Visible = false;
            }
            return;
        }

        // Descend from sky seal (3.4 * scale) to ground between 0.42s and 0.62s (< ImpactTime = 0.80s)
        float descendU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - beamStart) / (beamLand - beamStart)));
        float lengthFrac = Mathf.Max(0.02f, descendU);
        float centerY = _beamHeight * (1.0f - lengthFrac * 0.5f);

        // Phase 3: Narrow into a crisp thread of light (1.65s -> 2.15s)
        float narrowU = VfxKit.Clamp01((t - 1.65f) / 0.50f);
        float innerWidth = Mathf.Lerp(1.0f, 0.05f, VfxKit.EaseInCubic(narrowU));
        float outerWidth = Mathf.Lerp(1.0f, 0.03f, VfxKit.EaseOutCubic(narrowU));
        float pulse = 0.94f + 0.08f * VfxKit.Flicker(t, 19.0f);
        float dissolve = VfxKit.SmoothStep(1.88f, 2.15f, t);
        float fadeAlpha = 1.0f - VfxKit.SmoothStep(1.92f, 2.15f, t);

        if (_innerBeamCore is not null)
        {
            _innerBeamCore.Visible = true;
            _innerBeamCore.Position = Context.TargetPos + Vector3.Up * centerY;
            _innerBeamCore.Scale = new Vector3(innerWidth * pulse, lengthFrac, innerWidth * pulse);
            VfxPrimitives.SetShaderParam(_innerBeamCore, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_innerBeamCore, "alpha_scale", fadeAlpha);
            VfxPrimitives.SetShaderParam(_innerBeamCore, "emission_strength", Mathf.Lerp(2.4f, 1.5f, narrowU));
        }

        if (_outerBeamAura is not null)
        {
            _outerBeamAura.Visible = outerWidth > 0.04f;
            _outerBeamAura.Position = Context.TargetPos + Vector3.Up * centerY;
            _outerBeamAura.Scale = new Vector3(outerWidth * pulse, lengthFrac, outerWidth * pulse);
            VfxPrimitives.SetShaderParam(_outerBeamAura, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_outerBeamAura, "alpha_scale", 0.72f * fadeAlpha * (1.0f - narrowU * 0.75f));
            VfxPrimitives.SetShaderParam(_outerBeamAura, "emission_strength", Mathf.Lerp(2.4f, 1.0f, narrowU));
        }
    }

    private void UpdateDescendingHalos(float t)
    {
        for (int i = 0; i < _descendingHalos.Count; i++)
        {
            MeshInstance3D halo = _descendingHalos[i];
            float start = 0.46f + i * 0.16f;
            const float travelDuration = 0.72f;
            float age = t - start;

            if (age <= 0.0f || age >= travelDuration)
            {
                halo.Visible = false;
                continue;
            }

            halo.Visible = true;
            float u = VfxKit.Clamp01(age / travelDuration);
            float y = Mathf.Lerp(_beamHeight - 0.35f * _scale, 0.18f * _scale, VfxKit.EaseInOutSine(u));
            float radiusScale = Mathf.Lerp(0.85f, 1.40f, Mathf.Sin(u * Mathf.Pi * 0.7f));
            float alpha = VfxKit.SmoothStep(0.0f, 0.15f, u) * (1.0f - VfxKit.SmoothStep(0.75f, 1.0f, u));
            float dir = i % 2 == 0 ? 1.0f : -1.0f;

            halo.Position = Context.TargetPos + new Vector3(0.0f, y, 0.0f);
            halo.Scale = new Vector3(radiusScale, 1.0f, radiusScale);
            halo.RotationDegrees = new Vector3(
                (i % 2 == 0 ? 7.0f : -7.0f),
                age * 210.0f * dir,
                (i < 2 ? 5.0f : -5.0f));

            if (halo.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, alpha);
                std.EmissionEnergyMultiplier = 3.1f * alpha;
            }
        }
    }

    private void UpdateFloorSplash(float t)
    {
        if (_floorSplashOrb is not null)
        {
            float splashSpan = VfxKit.Span(t, 0.62f, 1.78f, 0.14f);
            if (splashSpan <= 0.01f)
            {
                _floorSplashOrb.Visible = false;
            }
            else
            {
                _floorSplashOrb.Visible = true;
                float burstBump = 1.0f + 0.25f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.18f);
                _floorSplashOrb.Scale = new Vector3(burstBump, 0.65f * burstBump, burstBump);
                VfxPrimitives.SetShaderParam(_floorSplashOrb, "alpha_scale", 0.32f * splashSpan);
                VfxPrimitives.SetShaderParam(_floorSplashOrb, "dissolve", VfxKit.SmoothStep(1.52f, 1.78f, t));
            }
        }

        for (int i = 0; i < _floorSplashRings.Count; i++)
        {
            MeshInstance3D ring = _floorSplashRings[i];
            float age = t - (ImpactTime + i * 0.22f);
            const float ringSpan = 0.65f;

            if (age <= 0.0f || age >= ringSpan)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float u = VfxKit.Clamp01(age / ringSpan);
            float expand = Mathf.Lerp(0.55f, 3.1f * _scale, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            ring.Scale = new Vector3(expand, 1.0f, expand);

            if (ring.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, alpha);
                std.EmissionEnergyMultiplier = 3.2f * alpha;
            }
        }
    }

    private void UpdateParticleEmitters(float t)
    {
        if (_gatherMotes is not null)
        {
            _gatherMotes.Emitting = t >= 0.02f && t <= 0.46f;
        }

        if (_splashSparks is not null)
        {
            _splashSparks.Emitting = t >= 0.62f && t <= 1.62f;
        }

        if (_dissipateMotes is not null)
        {
            _dissipateMotes.Emitting = t >= 1.55f && t <= 2.02f;
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float chargeGlow = 1.4f * VfxKit.Span(t, 0.05f, 0.62f, 0.20f);
        float beamFlood = 2.6f * VfxKit.Span(t, 0.45f, 1.75f, 0.18f);
        float impactSpike = 1.8f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f);
        _dynamicLight.LightEnergy = Mathf.Min(4.4f, chargeGlow + beamFlood + impactSpike);
    }
}
