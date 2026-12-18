using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Protect / Shell / Wall (Aegis Barrier) spell VFX:
/// sacred hex rune seal beneath the target, 2 orthogonal golden-cyan barrier rings,
/// crystalline hexagonal energy domes around the target and up to 4 allies,
/// crisp chime flash with star sparks and subtle FOV punch, and clean hex-cell dissolve.
/// </summary>
[VfxSpell("aegis_barrier")]
public partial class AegisBarrierVfx : VfxBaseEffect
{
    private const int MaxProtectedUnits = 5; // TargetPos + up to 4 additional GetImpactPoints()

    private readonly List<Vector3> _sealPositions = new();
    private readonly List<Vector3> _unitPositions = new();
    private readonly List<MeshInstance3D> _hexSeals = new();
    private readonly List<MeshInstance3D> _shieldDomes = new();

    private float _scale = 1.0f;
    private VfxPalette _goldPalette;
    private VfxPalette _cyanPalette;
    private VfxPalette _aegisPalette;

    private MeshInstance3D? _goldBarrierRing;
    private MeshInstance3D? _cyanBarrierRing;
    private MeshInstance3D? _chimeFlashRing;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        VfxPalette baseHoly = Context.Theme == VfxTheme.Holy
            ? Palette
            : VfxPalettes.Get(VfxTheme.Holy);

        _goldPalette = baseHoly;
        _cyanPalette = new VfxPalette(
            Core: new Color(0.95f, 1.00f, 1.00f, 1.0f),
            Primary: new Color(0.36f, 0.92f, 1.00f, 1.0f),
            Secondary: new Color(0.18f, 0.68f, 0.96f, 1.0f),
            DarkAccent: new Color(0.06f, 0.18f, 0.30f, 1.0f),
            LightColor: new Color(0.66f, 0.96f, 1.00f, 1.0f));

        _aegisPalette = new VfxPalette(
            Core: new Color(0.96f, 1.00f, 1.00f, 1.0f),
            Primary: new Color(0.42f, 0.92f, 1.00f, 1.0f),
            Secondary: baseHoly.Primary,
            DarkAccent: baseHoly.DarkAccent,
            LightColor: new Color(0.76f, 0.96f, 1.00f, 1.0f));

        CollectProtectedPositions();

        // Phase 1: Sacred hex rune seals beneath TargetPos (and subtle seals on affected tiles)
        _hexSeals.Clear();
        for (int i = 0; i < _sealPositions.Count; i++)
        {
            float radius = (i == 0 ? 1.18f : 0.96f) * _scale;
            VfxPalette sealPal = i == 0 ? _goldPalette : _aegisPalette;
            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(radius, sealPal, starPoints: 6, spinSpeed: 1.35f, emission: 2.6f);
            seal.Position = _sealPositions[i] + new Vector3(0.0f, 0.06f, 0.0f);
            VfxPrimitives.SetShaderParam(seal, "ring_count", 3.0f);
            AddChild(seal);
            _hexSeals.Add(seal);
        }

        // Phase 1: 2 orthogonal golden-cyan barrier rings around TargetPos
        Vector3 ringCenter = Context.TargetPos + new Vector3(0.0f, 0.90f * _scale, 0.0f);
        _goldBarrierRing = VfxPrimitives.CreateShockRing(0.78f * _scale, 0.95f * _scale, _goldPalette, emission: 2.9f);
        _goldBarrierRing.Position = ringCenter;
        _goldBarrierRing.Visible = false;
        AddChild(_goldBarrierRing);

        _cyanBarrierRing = VfxPrimitives.CreateShockRing(0.78f * _scale, 0.95f * _scale, _cyanPalette, emission: 2.9f);
        _cyanBarrierRing.Position = ringCenter;
        _cyanBarrierRing.Visible = false;
        AddChild(_cyanBarrierRing);

        // Phase 2: Crystalline hexagonal energy domes ONLY on TargetUnitPositions (fallback TargetPos)
        _shieldDomes.Clear();
        for (int i = 0; i < _unitPositions.Count; i++)
        {
            float domeRadius = (i == 0 ? 1.08f : 0.96f) * _scale;
            MeshInstance3D dome = VfxPrimitives.CreateShieldDome(domeRadius, _aegisPalette, hexScale: 9.0f, emission: 1.35f);
            dome.Position = _unitPositions[i] + new Vector3(0.0f, 0.88f * _scale, 0.0f);
            VfxPrimitives.SetShaderParam(dome, "fresnel_power", 4.0f);
            VfxPrimitives.SetShaderParam(dome, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(dome, "dissolve", 0.0f);
            dome.Visible = false;
            AddChild(dome);
            _shieldDomes.Add(dome);
        }

        // Phase 2: Chime lock-in flash ring at ImpactTime
        _chimeFlashRing = VfxPrimitives.CreateShockRing(0.86f * _scale, 1.12f * _scale, _cyanPalette, emission: 3.4f);
        _chimeFlashRing.Position = ringCenter;
        _chimeFlashRing.Visible = false;
        AddChild(_chimeFlashRing);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_aegisPalette.LightColor, energy: 0.0f, range: 6.8f * _scale);
        _dynamicLight.Position = ringCenter + new Vector3(0.0f, 0.35f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.14f, 0.18f, -1.0f);

        for (int i = 0; i < _unitPositions.Count; i++)
        {
            int sparkCount = i == 0 ? 28 : 14;
            CpuParticles3D chimeSparks = VfxPrimitives.CreateParticleBurst(
                count: sparkCount,
                lifetime: 0.56f,
                speedMin: 1.5f * _scale,
                speedMax: 3.6f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: _aegisPalette.Core,
                endColor: i % 2 == 0 ? _goldPalette.Primary : _cyanPalette.Primary,
                gravity: new Vector3(0.0f, 0.45f * _scale, 0.0f),
                spread: 170.0f,
                starSprite: true,
                additive: true);
            chimeSparks.Position = _unitPositions[i] + new Vector3(0.0f, 0.90f * _scale, 0.0f);
            AddChild(chimeSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateHexSeals(t);
        UpdateBarrierRings(t);
        UpdateShieldDomes(t);
        UpdateChimeFlashRing(t);
        UpdateDynamicLight(t);
    }

    private void CollectProtectedPositions()
    {
        _sealPositions.Clear();
        _unitPositions.Clear();

        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            for (int i = 0; i < unitTargets.Count && _unitPositions.Count < MaxProtectedUnits; i++)
            {
                AddUniquePosition(_unitPositions, unitTargets[i]);
            }
        }

        if (_unitPositions.Count == 0)
        {
            _unitPositions.Add(Context.TargetPos);
        }

        for (int i = 0; i < _unitPositions.Count; i++)
        {
            AddUniquePosition(_sealPositions, _unitPositions[i]);
        }

        AddUniquePosition(_sealPositions, Context.TargetPos);
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && _sealPositions.Count < MaxProtectedUnits; i++)
        {
            AddUniquePosition(_sealPositions, impactPoints[i]);
        }
    }

    private static void AddUniquePosition(List<Vector3> list, Vector3 candidate)
    {
        for (int j = 0; j < list.Count; j++)
        {
            if (list[j].DistanceSquaredTo(candidate) < 0.04f)
            {
                return;
            }
        }

        list.Add(candidate);
    }

    private void UpdateHexSeals(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.42f);
        float revealProgress = VfxKit.EaseOutCubic(openU);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.48f, 1.98f, t);
        float chimePulse = 1.0f + 0.45f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.20f);

        for (int i = 0; i < _hexSeals.Count; i++)
        {
            MeshInstance3D seal = _hexSeals[i];
            VfxPalette pal = i == 0 ? _goldPalette : _aegisPalette;

            seal.Visible = fadeOut > 0.01f && revealProgress > 0.005f;
            seal.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
            seal.Rotation = new Vector3(0.0f, t * 1.15f * (i % 2 == 0 ? 1.0f : -1.0f), 0.0f);

            float emission = 2.6f * chimePulse * fadeOut;
            VfxPrimitives.SetShaderParam(seal, "progress", revealProgress);
            VfxPrimitives.SetShaderParam(seal, "emission_strength", emission);
            VfxPrimitives.SetShaderParam(seal, "primary_color", new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, fadeOut));
            if (seal.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, fadeOut);
                std.EmissionEnergyMultiplier = emission;
            }
        }
    }

    private void UpdateBarrierRings(float t)
    {
        float span = VfxKit.Span(t, 0.04f, 1.32f, 0.16f);
        if (span <= 0.01f)
        {
            if (_goldBarrierRing is not null)
            {
                _goldBarrierRing.Visible = false;
            }
            if (_cyanBarrierRing is not null)
            {
                _cyanBarrierRing.Visible = false;
            }
            return;
        }

        float expandU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.04f) / 0.50f));
        float ringScale = Mathf.Lerp(0.28f, 1.18f, expandU);
        float tiltU = VfxKit.SmoothStep(0.06f, 0.55f, t);
        float chimeBoost = 1.0f + 0.55f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.18f);

        if (_goldBarrierRing is not null)
        {
            _goldBarrierRing.Visible = true;
            _goldBarrierRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _goldBarrierRing.RotationDegrees = new Vector3(
                Mathf.Lerp(0.0f, 48.0f, tiltU),
                t * 195.0f,
                Mathf.Lerp(0.0f, -24.0f, tiltU));
            if (_goldBarrierRing.MaterialOverride is StandardMaterial3D gMat)
            {
                gMat.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, span);
                gMat.EmissionEnergyMultiplier = 2.9f * chimeBoost * span;
            }
        }

        if (_cyanBarrierRing is not null)
        {
            _cyanBarrierRing.Visible = true;
            _cyanBarrierRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _cyanBarrierRing.RotationDegrees = new Vector3(
                Mathf.Lerp(0.0f, -48.0f, tiltU),
                -t * 195.0f,
                Mathf.Lerp(0.0f, 66.0f, tiltU));
            if (_cyanBarrierRing.MaterialOverride is StandardMaterial3D cMat)
            {
                cMat.AlbedoColor = new Color(_cyanPalette.Primary.R, _cyanPalette.Primary.G, _cyanPalette.Primary.B, span);
                cMat.EmissionEnergyMultiplier = 2.9f * chimeBoost * span;
            }
        }
    }

    private void UpdateShieldDomes(float t)
    {
        const float domeStart = 0.54f;
        if (t < domeStart || t >= Duration)
        {
            for (int i = 0; i < _shieldDomes.Count; i++)
            {
                _shieldDomes[i].Visible = false;
            }
            return;
        }

        float snapU = VfxKit.Clamp01((t - domeStart) / (ImpactTime - domeStart));
        float domeScale = Mathf.Lerp(0.62f, 1.0f, VfxKit.EaseOutBack(snapU));
        float alphaIn = VfxKit.SmoothStep(0.0f, 0.45f, snapU);

        // Chime flash right at ImpactTime (0.78s), settling to steady crystalline shimmer
        float chimeFlash = VfxKit.Bell(t - ImpactTime, 0.03f, 0.16f);
        float shimmer = 0.92f + 0.08f * Mathf.Sin(t * 7.5f);

        // Phase 3 (1.50 -> 2.0s): Shimmer & dissolve cleanly (0 -> 1)
        float dissolve = VfxKit.SmoothStep(1.50f, 1.98f, t);
        float emission = (1.15f * shimmer) + (0.20f * chimeFlash) + (0.35f * dissolve * (1.0f - dissolve) * 4.0f);
        float alphaScale = 0.38f * alphaIn;

        for (int i = 0; i < _shieldDomes.Count; i++)
        {
            MeshInstance3D dome = _shieldDomes[i];
            dome.Visible = dissolve < 0.995f;
            dome.Scale = Vector3.One * domeScale;
            dome.Rotation = new Vector3(0.0f, t * 0.35f, 0.0f);

            VfxPrimitives.SetShaderParam(dome, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(dome, "alpha_scale", alphaScale);
            VfxPrimitives.SetShaderParam(dome, "emission_strength", emission);

            if (dome.MaterialOverride is StandardMaterial3D std)
            {
                float fallbackAlpha = alphaScale * (1.0f - dissolve) * 0.42f;
                std.AlbedoColor = new Color(_aegisPalette.Primary.R, _aegisPalette.Primary.G, _aegisPalette.Primary.B, fallbackAlpha);
                std.EmissionEnergyMultiplier = emission * (1.0f - dissolve);
            }
        }
    }

    private void UpdateChimeFlashRing(float t)
    {
        if (_chimeFlashRing is null)
        {
            return;
        }

        float age = t - ImpactTime;
        const float flashSpan = 0.42f;
        if (age <= 0.0f || age >= flashSpan)
        {
            _chimeFlashRing.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / flashSpan);
        float expand = Mathf.Lerp(0.95f, 2.35f, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);

        _chimeFlashRing.Visible = true;
        _chimeFlashRing.Scale = new Vector3(expand, 1.0f, expand);

        if (_chimeFlashRing.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(_cyanPalette.Core.R, _cyanPalette.Core.G, _cyanPalette.Core.B, alpha);
            std.EmissionEnergyMultiplier = 3.4f * alpha;
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float baseGlow = 1.3f * VfxKit.Span(t, 0.05f, 1.75f, 0.25f);
        float chimeFlash = 4.2f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.22f);
        _dynamicLight.LightEnergy = baseGlow + chimeFlash;
    }
}
