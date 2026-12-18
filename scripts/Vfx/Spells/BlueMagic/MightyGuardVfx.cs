using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Mighty Guard (Protect + Shell + Haste/Regen) Blue Magic VFX:
/// triple-color harmonic 6-point rune seal beneath TargetPos, 3 distinct colored orbital rings
/// (Gold = Protect, Cyan = Shell, Emerald = Regen/Haste) spinning up around each ally tile,
/// nested twin crystalline hexagonal barrier domes (golden outer + cyan inner at crisp 1.45 emission),
/// shimmering star sparks with subtle FOV punch, and clean hex-cell dissolve.
/// </summary>
[VfxSpell("mighty_guard")]
public partial class MightyGuardVfx : VfxBaseEffect
{
    private const int MaxAllyUnits = 3;
    private const int OrbitalRingCount = 3;

    private static readonly VfxPalette GoldProtectPalette = new(
        Core: new Color(1.00f, 0.97f, 0.82f, 1.0f),
        Primary: new Color(0.98f, 0.78f, 0.20f, 1.0f),
        Secondary: new Color(0.76f, 0.44f, 0.08f, 1.0f),
        DarkAccent: new Color(0.24f, 0.13f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.48f, 1.0f));

    private static readonly VfxPalette CyanShellPalette = new(
        Core: new Color(0.92f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.24f, 0.86f, 0.98f, 1.0f),
        Secondary: new Color(0.08f, 0.44f, 0.86f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.28f, 1.0f),
        LightColor: new Color(0.48f, 0.94f, 1.00f, 1.0f));

    private static readonly VfxPalette EmeraldHastePalette = new(
        Core: new Color(0.92f, 1.00f, 0.90f, 1.0f),
        Primary: new Color(0.24f, 0.92f, 0.54f, 1.0f),
        Secondary: new Color(0.08f, 0.56f, 0.36f, 1.0f),
        DarkAccent: new Color(0.03f, 0.18f, 0.12f, 1.0f),
        LightColor: new Color(0.48f, 1.00f, 0.70f, 1.0f));

    private static readonly VfxPalette[] OrbitalPalettes =
    {
        GoldProtectPalette,
        CyanShellPalette,
        EmeraldHastePalette
    };

    private sealed class HarmonicSealLayer
    {
        public required MeshInstance3D Mesh { get; init; }
        public required VfxPalette Palette { get; init; }
        public required float SpinDir { get; init; }
        public required float BaseEmission { get; init; }
    }

    private sealed class AllyGuardRig
    {
        public required Vector3 BasePos { get; init; }
        public required MeshInstance3D[] OrbitalRings { get; init; }
        public required MeshInstance3D OuterGoldDome { get; init; }
        public required MeshInstance3D InnerCyanDome { get; init; }
        public required MeshInstance3D? AllySeal { get; init; }
    }

    private readonly List<Vector3> _allyPositions = new();
    private readonly List<HarmonicSealLayer> _targetHarmonicSeals = new();
    private readonly List<AllyGuardRig> _allyRigs = new();
    private readonly List<MeshInstance3D> _lockInPulseRings = new();

    private float _scale = 1.0f;
    private OmniLight3D? _guardLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        CollectAllyPositions();
        SetupHarmonicRuneSeals();
        SetupAllyGuardRigs();

        _guardLight = VfxPrimitives.CreateDynamicLight(
            GoldProtectPalette.LightColor,
            energy: 0.0f,
            range: 8.2f * _scale);
        _guardLight.Position = Context.TargetPos + new Vector3(0.0f, 1.25f * _scale, 0.0f);
        AddChild(_guardLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.14f, 0.18f, -1.1f);

        for (int i = 0; i < _allyPositions.Count; i++)
        {
            Vector3 pos = _allyPositions[i] + new Vector3(0.0f, 0.95f * _scale, 0.0f);
            for (int p = 0; p < OrbitalPalettes.Length; p++)
            {
                VfxPalette pal = OrbitalPalettes[p];
                CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
                    count: i == 0 ? 12 : 7,
                    lifetime: 0.62f,
                    speedMin: 1.3f * _scale,
                    speedMax: 3.4f * _scale,
                    scaleMin: 0.06f * _scale,
                    scaleMax: 0.14f * _scale,
                    startColor: pal.Core,
                    endColor: pal.Primary,
                    gravity: new Vector3(0.0f, 0.55f * _scale, 0.0f),
                    spread: 175.0f,
                    starSprite: true,
                    additive: true);
                sparks.Position = pos;
                AddChild(sparks);
            }
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateHarmonicSeals(t);
        UpdateOrbitalRings(t);
        UpdateTwinShieldDomes(t);
        UpdateLockInPulses(t);
        UpdateGuardLight(t);
    }

    private void CollectAllyPositions()
    {
        float minDist = 1.85f * _scale;
        _allyPositions.Clear();
        _allyPositions.Add(Context.TargetPos);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && _allyPositions.Count < MaxAllyUnits; i++)
        {
            Vector3 candidate = impactPoints[i];
            bool tooClose = false;
            for (int j = 0; j < _allyPositions.Count; j++)
            {
                if (_allyPositions[j].DistanceTo(candidate) < minDist)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                _allyPositions.Add(candidate);
            }
        }
    }

    private void SetupHarmonicRuneSeals()
    {
        float[] radii = { 1.48f, 1.18f, 0.88f };
        float[] spinDirs = { 0.85f, -1.15f, 1.45f };
        float[] emissions = { 1.10f, 1.15f, 1.25f };
        // Outer Emerald (Haste), Mid Cyan (Shell), Inner Gold (Protect)
        VfxPalette[] layerPalettes = { EmeraldHastePalette, CyanShellPalette, GoldProtectPalette };

        for (int l = 0; l < 3; l++)
        {
            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(
                radii[l] * _scale,
                layerPalettes[l],
                starPoints: 6,
                spinSpeed: spinDirs[l],
                emission: emissions[l]);
            seal.Position = Context.TargetPos + new Vector3(0.0f, 0.045f + l * 0.012f, 0.0f);
            VfxPrimitives.SetShaderParam(seal, "ring_count", l == 2 ? 3.0f : 2.0f);
            VfxPrimitives.SetShaderParam(seal, "time_offset", l * 0.75f);
            AddChild(seal);

            _targetHarmonicSeals.Add(new HarmonicSealLayer
            {
                Mesh = seal,
                Palette = layerPalettes[l],
                SpinDir = spinDirs[l],
                BaseEmission = emissions[l]
            });
        }
    }

    private void SetupAllyGuardRigs()
    {
        for (int i = 0; i < _allyPositions.Count; i++)
        {
            Vector3 pos = _allyPositions[i];
            Vector3 center = pos + new Vector3(0.0f, 0.92f * _scale, 0.0f);

            MeshInstance3D[] orbitalRings = new MeshInstance3D[OrbitalRingCount];
            for (int r = 0; r < OrbitalRingCount; r++)
            {
                VfxPalette pal = OrbitalPalettes[r];
                float inner = (0.76f + r * 0.08f) * _scale;
                float outer = inner + 0.14f * _scale;
                MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, pal, emission: 0.65f);
                ring.Position = center;
                ring.Visible = false;
                AddChild(ring);
                orbitalRings[r] = ring;
            }

            // Nested twin crystalline hexagonal barrier hemisphere domes (Gold outer + Cyan inner, crisp 1.15f emission)
            MeshInstance3D outerGoldDome = VfxPrimitives.CreateShieldDome(
                1.12f * _scale,
                GoldProtectPalette,
                hexScale: 8.5f,
                emission: 1.15f);
            if (outerGoldDome.Mesh is SphereMesh outerSphere)
            {
                outerSphere.IsHemisphere = true;
                outerSphere.Height = outerSphere.Radius;
            }
            outerGoldDome.Position = pos + new Vector3(0.0f, 0.05f, 0.0f);
            VfxPrimitives.SetShaderParam(outerGoldDome, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(outerGoldDome, "dissolve", 0.0f);
            VfxPrimitives.SetShaderParam(outerGoldDome, "fresnel_power", 3.8f);
            outerGoldDome.Visible = false;
            AddChild(outerGoldDome);

            MeshInstance3D innerCyanDome = VfxPrimitives.CreateShieldDome(
                0.94f * _scale,
                CyanShellPalette,
                hexScale: 10.5f,
                emission: 1.15f);
            if (innerCyanDome.Mesh is SphereMesh innerSphere)
            {
                innerSphere.IsHemisphere = true;
                innerSphere.Height = innerSphere.Radius;
            }
            innerCyanDome.Position = pos + new Vector3(0.0f, 0.05f, 0.0f);
            VfxPrimitives.SetShaderParam(innerCyanDome, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(innerCyanDome, "dissolve", 0.0f);
            VfxPrimitives.SetShaderParam(innerCyanDome, "fresnel_power", 3.8f);
            innerCyanDome.Visible = false;
            AddChild(innerCyanDome);

            MeshInstance3D? allySeal = null;
            if (i > 0)
            {
                VfxPalette sealPal = OrbitalPalettes[i % OrbitalPalettes.Length];
                allySeal = VfxPrimitives.CreateRuneSeal(
                    0.96f * _scale,
                    sealPal,
                    starPoints: 6,
                    spinSpeed: i % 2 == 0 ? 1.1f : -1.1f,
                    emission: 1.15f);
                allySeal.Position = pos + new Vector3(0.0f, 0.055f, 0.0f);
                VfxPrimitives.SetShaderParam(allySeal, "ring_count", 2.0f);
                AddChild(allySeal);
            }

            MeshInstance3D pulseRing = VfxPrimitives.CreateShockRing(
                0.86f * _scale,
                1.08f * _scale,
                EmeraldHastePalette,
                emission: 1.25f);
            pulseRing.Position = center;
            pulseRing.Visible = false;
            AddChild(pulseRing);
            _lockInPulseRings.Add(pulseRing);

            _allyRigs.Add(new AllyGuardRig
            {
                BasePos = pos,
                OrbitalRings = orbitalRings,
                OuterGoldDome = outerGoldDome,
                InnerCyanDome = innerCyanDome,
                AllySeal = allySeal
            });
        }
    }

    private void UpdateHarmonicSeals(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.48f);
        float revealProgress = VfxKit.EaseOutCubic(openU);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.65f, 2.20f, t);
        float impactBoost = 1.0f + 0.32f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.22f);

        for (int i = 0; i < _targetHarmonicSeals.Count; i++)
        {
            HarmonicSealLayer layer = _targetHarmonicSeals[i];
            float layerOpen = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.06f) / 0.42f));
            bool visible = fadeOut > 0.01f && layerOpen > 0.01f;

            layer.Mesh.Visible = visible;
            if (!visible)
            {
                continue;
            }

            layer.Mesh.Scale = Vector3.One * Mathf.Max(0.05f, layerOpen);
            layer.Mesh.Rotation = new Vector3(0.0f, t * layer.SpinDir, 0.0f);
            VfxPrimitives.SetShaderParam(layer.Mesh, "progress", revealProgress);
            VfxPrimitives.SetShaderParam(layer.Mesh, "emission_strength", layer.BaseEmission * impactBoost * fadeOut);
            VfxPrimitives.SetShaderParam(layer.Mesh, "primary_color", new Color(layer.Palette.Primary.R, layer.Palette.Primary.G, layer.Palette.Primary.B, fadeOut));
            VfxPrimitives.SetShaderParam(layer.Mesh, "core_color", new Color(layer.Palette.Core.R, layer.Palette.Core.G, layer.Palette.Core.B, fadeOut));
        }

        for (int i = 0; i < _allyRigs.Count; i++)
        {
            MeshInstance3D? allySeal = _allyRigs[i].AllySeal;
            if (allySeal is null)
            {
                continue;
            }

            VfxPalette pal = OrbitalPalettes[i % OrbitalPalettes.Length];
            allySeal.Visible = fadeOut > 0.01f && scaleIn > 0.01f;
            allySeal.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
            allySeal.Rotation = new Vector3(0.0f, t * 1.0f * (i % 2 == 0 ? 1.0f : -1.0f), 0.0f);
            VfxPrimitives.SetShaderParam(allySeal, "progress", revealProgress);
            VfxPrimitives.SetShaderParam(allySeal, "emission_strength", 1.65f * impactBoost * fadeOut);
            VfxPrimitives.SetShaderParam(allySeal, "primary_color", new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, fadeOut));
        }
    }

    private void UpdateOrbitalRings(float t)
    {
        float span = VfxKit.Span(t, 0.05f, 1.80f, 0.22f);
        float spinInU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.05f) / 0.50f));
        float ringScale = Mathf.Lerp(0.32f, 1.12f, spinInU);
        float lockPulse = 1.0f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.20f);

        Vector3[] baseTiltsDeg =
        {
            new(38.0f, 0.0f, -22.0f),
            new(-42.0f, 0.0f, 52.0f),
            new(14.0f, 0.0f, -68.0f)
        };
        float[] yawSpeeds = { 210.0f, -245.0f, 290.0f };

        for (int i = 0; i < _allyRigs.Count; i++)
        {
            AllyGuardRig rig = _allyRigs[i];
            for (int r = 0; r < OrbitalRingCount; r++)
            {
                MeshInstance3D ring = rig.OrbitalRings[r];
                float delay = r * 0.08f;
                float ringAlpha = VfxKit.Span(t, 0.05f + delay, 1.82f, 0.22f) * span;
                if (ringAlpha <= 0.01f)
                {
                    ring.Visible = false;
                    continue;
                }

                float localU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - (0.05f + delay)) / 0.45f));
                Vector3 tilt = baseTiltsDeg[r] * localU;

                ring.Visible = true;
                ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ring.RotationDegrees = new Vector3(
                    tilt.X,
                    t * yawSpeeds[r] + i * 35.0f,
                    tilt.Z);

                if (ring.MaterialOverride is StandardMaterial3D mat)
                {
                    VfxPalette pal = OrbitalPalettes[r];
                    mat.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, ringAlpha);
                    mat.EmissionEnergyMultiplier = 0.65f * ringAlpha;
                }
            }
        }
    }

    private void UpdateTwinShieldDomes(float t)
    {
        const float domeStart = 0.55f;
        if (t < domeStart || t >= Duration)
        {
            for (int i = 0; i < _allyRigs.Count; i++)
            {
                _allyRigs[i].OuterGoldDome.Visible = false;
                _allyRigs[i].InnerCyanDome.Visible = false;
            }
            return;
        }

        float snapU = VfxKit.Clamp01((t - domeStart) / (ImpactTime - domeStart));
        float outerScale = Mathf.Lerp(0.55f, 1.0f, VfxKit.EaseOutBack(snapU));
        float innerScale = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutBack(VfxKit.Clamp01((t - (domeStart + 0.06f)) / (ImpactTime - domeStart))));
        float alphaIn = VfxKit.SmoothStep(0.0f, 0.45f, snapU);

        float impactShimmer = VfxKit.Bell(t - ImpactTime, 0.03f, 0.18f);
        float idleShimmer = 0.94f + 0.06f * Mathf.Sin(t * 7.0f);
        float dissolve = VfxKit.SmoothStep(1.65f, 2.22f, t);

        // Keep emission crisp at ~1.15f so hex wireframes read cleanly without clipping white
        float emission = 1.15f * idleShimmer * (1.0f + 0.10f * impactShimmer);

        for (int i = 0; i < _allyRigs.Count; i++)
        {
            AllyGuardRig rig = _allyRigs[i];
            bool visible = dissolve < 0.995f;

            UpdateSingleDome(rig.OuterGoldDome, GoldProtectPalette, visible, outerScale, t * 0.28f, 0.30f * alphaIn, emission, dissolve);
            UpdateSingleDome(rig.InnerCyanDome, CyanShellPalette, visible, innerScale, -t * 0.36f, 0.24f * alphaIn, emission, dissolve);
        }
    }

    private static void UpdateSingleDome(
        MeshInstance3D dome,
        VfxPalette palette,
        bool visible,
        float scale,
        float yawRad,
        float alphaScale,
        float emission,
        float dissolve)
    {
        dome.Visible = visible;
        if (!visible)
        {
            return;
        }

        dome.Scale = Vector3.One * Mathf.Max(0.05f, scale);
        dome.Rotation = new Vector3(0.0f, yawRad, 0.0f);

        VfxPrimitives.SetShaderParam(dome, "dissolve", dissolve);
        VfxPrimitives.SetShaderParam(dome, "alpha_scale", alphaScale);
        VfxPrimitives.SetShaderParam(dome, "emission_strength", emission);

        if (dome.MaterialOverride is StandardMaterial3D std)
        {
            float fallbackAlpha = alphaScale * (1.0f - dissolve) * 0.38f;
            std.AlbedoColor = new Color(palette.Primary.R, palette.Primary.G, palette.Primary.B, fallbackAlpha);
            std.EmissionEnergyMultiplier = emission * (1.0f - dissolve);
        }
    }

    private void UpdateLockInPulses(float t)
    {
        float age = t - ImpactTime;
        const float pulseSpan = 0.48f;

        for (int i = 0; i < _lockInPulseRings.Count; i++)
        {
            MeshInstance3D ring = _lockInPulseRings[i];
            if (age <= 0.0f || age >= pulseSpan)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / pulseSpan);
            float expand = Mathf.Lerp(0.95f, 2.15f, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);

            ring.Visible = true;
            ring.Scale = new Vector3(expand, 1.0f, expand);

            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(EmeraldHastePalette.Core.R, EmeraldHastePalette.Core.G, EmeraldHastePalette.Core.B, alpha);
                mat.EmissionEnergyMultiplier = 1.95f * alpha;
            }
        }
    }

    private void UpdateGuardLight(float t)
    {
        if (_guardLight is null)
        {
            return;
        }

        float baseGlow = 1.05f * VfxKit.Span(t, 0.05f, 2.05f, 0.28f);
        float impactFlash = 0.85f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.24f);
        float cycle = 0.5f + 0.5f * Mathf.Sin(t * 4.5f);
        _guardLight.LightColor = GoldProtectPalette.LightColor.Lerp(CyanShellPalette.LightColor, cycle * 0.45f);
        _guardLight.LightEnergy = Mathf.Min(1.35f, baseGlow + impactFlash);
    }
}
