using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Cure / Curaga spell VFX:
/// soft emerald-gold 6-pointed healing circles across targets, 3 ascending helical light ribbons,
/// warm translucent emerald-gold column of light, rising star-spark healing motes,
/// warm golden-green OmniLight, and an ascending serene blessing halo ring.
/// </summary>
[VfxSpell("curaga")]
public partial class CuragaVfx : VfxBaseEffect
{
    private const int MaxFullUnitRigs = 5; // Primary + up to 4 AoE positions
    private const int MaxMagicCircles = 12;
    private const int HelicesPerUnit = 3;
    private const int HelixSampleCount = 14;

    private sealed class UnitHealingRig
    {
        public Vector3 BasePos;
        public MeshInstance3D LightColumn = null!;
        public MeshInstance3D BlessingHalo = null!;
        public CpuParticles3D HealingMotes = null!;
        public MeshInstance3D[] HelicalRibbons = new MeshInstance3D[HelicesPerUnit];
    }

    private readonly List<MeshInstance3D> _magicCircles = new();
    private readonly List<UnitHealingRig> _unitRigs = new();
    private readonly Vector3[] _helixBuffer = new Vector3[HelixSampleCount];

    private float _scale = 1.0f;
    private VfxPalette _emeraldGoldPalette;
    private VfxPalette _warmGoldPalette;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        VfxPalette baseHealing = Context.Theme == VfxTheme.Healing
            ? Palette
            : VfxPalettes.Get(VfxTheme.Healing);

        _emeraldGoldPalette = new VfxPalette(
            Core: new Color(0.96f, 1.00f, 0.88f, 1.0f),
            Primary: new Color(0.36f, 0.96f, 0.56f, 1.0f),
            Secondary: new Color(0.98f, 0.84f, 0.28f, 1.0f),
            DarkAccent: baseHealing.DarkAccent,
            LightColor: new Color(0.72f, 1.00f, 0.60f, 1.0f));

        _warmGoldPalette = new VfxPalette(
            Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
            Primary: new Color(1.00f, 0.86f, 0.34f, 1.0f),
            Secondary: _emeraldGoldPalette.Primary,
            DarkAccent: baseHealing.DarkAccent,
            LightColor: _emeraldGoldPalette.LightColor);

        List<Vector3> sealPositions = CollectUniquePositions();
        List<Vector3> unitPositions = CollectTargetUnitPositions();

        _magicCircles.Clear();
        int circleCount = Mathf.Min(sealPositions.Count, MaxMagicCircles);
        for (int i = 0; i < circleCount; i++)
        {
            MeshInstance3D circle = VfxPrimitives.CreateRuneSeal(
                1.08f * _scale,
                _emeraldGoldPalette,
                starPoints: 6,
                spinSpeed: i % 2 == 0 ? 0.75f : -0.75f,
                emission: 1.8f);
            circle.Position = sealPositions[i] + new Vector3(0.0f, 0.06f, 0.0f);
            VfxPrimitives.SetShaderParam(circle, "ring_count", 3.0f);
            AddChild(circle);
            _magicCircles.Add(circle);
        }

        _unitRigs.Clear();
        int rigCount = Mathf.Min(unitPositions.Count, MaxFullUnitRigs);
        for (int i = 0; i < rigCount; i++)
        {
            Vector3 pos = unitPositions[i];
            UnitHealingRig rig = new() { BasePos = pos };

            // Warm translucent emerald-gold column of light
            rig.LightColumn = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.44f * _scale,
                bottomRadius: 0.56f * _scale,
                height: 2.35f * _scale,
                palette: _emeraldGoldPalette,
                emission: 1.15f,
                scroll: new Vector2(0.22f, -1.35f));
            rig.LightColumn.Position = pos + new Vector3(0.0f, 1.18f * _scale, 0.0f);
            VfxPrimitives.SetShaderParam(rig.LightColumn, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(rig.LightColumn, "fresnel_power", 3.2f);
            rig.LightColumn.Visible = false;
            AddChild(rig.LightColumn);

            // 3 graceful helical light ribbons spiraling upward
            for (int h = 0; h < HelicesPerUnit; h++)
            {
                VfxPalette ribbonPal = h == 1 ? _warmGoldPalette : _emeraldGoldPalette;
                MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(ribbonPal, emission: 2.9f, jitterAmp: 0.015f);
                VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.30f);
                ribbon.Visible = false;
                AddChild(ribbon);
                rig.HelicalRibbons[h] = ribbon;
            }

            // Rising star-spark healing motes with upward gentle gravity
            rig.HealingMotes = VfxPrimitives.CreateContinuousParticles(
                count: 18,
                lifetime: 0.90f,
                speedMin: 0.45f * _scale,
                speedMax: 1.10f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: _warmGoldPalette.Core,
                endColor: _emeraldGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.25f * _scale, 0.0f),
                direction: Vector3.Up,
                spread: 26.0f,
                starSprite: true,
                additive: true);
            rig.HealingMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
            rig.HealingMotes.EmissionRingRadius = 0.62f * _scale;
            rig.HealingMotes.EmissionRingInnerRadius = 0.22f * _scale;
            rig.HealingMotes.EmissionRingHeight = 0.35f * _scale;
            rig.HealingMotes.Position = pos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            rig.HealingMotes.Emitting = false;
            AddChild(rig.HealingMotes);

            // Phase 3: Serene blessing halo ring
            rig.BlessingHalo = VfxPrimitives.CreateShockRing(0.42f * _scale, 0.64f * _scale, _warmGoldPalette, emission: 2.5f);
            rig.BlessingHalo.Position = pos + new Vector3(0.0f, 0.25f * _scale, 0.0f);
            rig.BlessingHalo.Visible = false;
            AddChild(rig.BlessingHalo);

            _unitRigs.Add(rig);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_emeraldGoldPalette.LightColor, energy: 0.0f, range: 7.2f * _scale);
        _dynamicLight.Position = Context.TargetPos + new Vector3(0.0f, 1.15f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.FovPunch(0.65f, 0.24f);

        for (int i = 0; i < _unitRigs.Count; i++)
        {
            CpuParticles3D chimeBurst = VfxPrimitives.CreateParticleBurst(
                count: 18,
                lifetime: 0.72f,
                speedMin: 0.75f * _scale,
                speedMax: 1.85f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: _warmGoldPalette.Core,
                endColor: _emeraldGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.45f * _scale, 0.0f),
                spread: 85.0f,
                starSprite: true,
                additive: true);
            chimeBurst.Position = _unitRigs[i].BasePos + new Vector3(0.0f, 0.65f * _scale, 0.0f);
            AddChild(chimeBurst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateMagicCircles(t);
        UpdateUnitRigs(t);
        UpdateDynamicLight(t);
    }

    private List<Vector3> CollectUniquePositions()
    {
        List<Vector3> positions = new() { Context.TargetPos };
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count; i++)
        {
            Vector3 candidate = impactPoints[i];
            bool duplicate = false;
            for (int j = 0; j < positions.Count; j++)
            {
                if (positions[j].DistanceSquaredTo(candidate) < 0.04f)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                positions.Add(candidate);
            }
        }

        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            for (int i = 0; i < unitTargets.Count; i++)
            {
                AddUniquePosition(positions, unitTargets[i]);
            }
        }

        return positions;
    }

    private List<Vector3> CollectTargetUnitPositions()
    {
        List<Vector3> positions = new();
        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            for (int i = 0; i < unitTargets.Count; i++)
            {
                AddUniquePosition(positions, unitTargets[i]);
            }
        }

        if (positions.Count == 0)
        {
            positions.Add(Context.TargetPos);
        }

        return positions;
    }

    private static void AddUniquePosition(List<Vector3> positions, Vector3 candidate)
    {
        for (int j = 0; j < positions.Count; j++)
        {
            if (positions[j].DistanceSquaredTo(candidate) < 0.04f)
            {
                return;
            }
        }

        positions.Add(candidate);
    }

    private void UpdateMagicCircles(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.44f);
        float revealProgress = VfxKit.EaseOutCubic(openU);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.45f, 1.98f, t);
        float impactPulse = 1.0f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.06f, 0.25f);

        for (int i = 0; i < _magicCircles.Count; i++)
        {
            MeshInstance3D circle = _magicCircles[i];
            circle.Visible = fadeOut > 0.01f && revealProgress > 0.005f;
            circle.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
            float dir = i % 2 == 0 ? 1.0f : -1.0f;
            circle.Rotation = new Vector3(0.0f, t * 0.55f * dir, 0.0f);

            float emission = 1.8f * impactPulse * fadeOut;
            VfxPrimitives.SetShaderParam(circle, "progress", revealProgress);
            VfxPrimitives.SetShaderParam(circle, "emission_strength", emission);
            VfxPrimitives.SetShaderParam(circle, "primary_color", new Color(
                _emeraldGoldPalette.Primary.R,
                _emeraldGoldPalette.Primary.G,
                _emeraldGoldPalette.Primary.B,
                fadeOut));

            if (circle.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_emeraldGoldPalette.Primary.R, _emeraldGoldPalette.Primary.G, _emeraldGoldPalette.Primary.B, fadeOut);
                std.EmissionEnergyMultiplier = emission;
            }
        }
    }

    private void UpdateUnitRigs(float t)
    {
        for (int i = 0; i < _unitRigs.Count; i++)
        {
            UnitHealingRig rig = _unitRigs[i];
            UpdateLightColumn(rig, t);
            UpdateHelicalRibbons(rig, t);
            UpdateHealingMotes(rig, t);
            UpdateBlessingHalo(rig, t);
        }
    }

    private void UpdateLightColumn(UnitHealingRig rig, float t)
    {
        float colSpan = VfxKit.Span(t, 0.44f, 1.52f, 0.22f);
        if (colSpan <= 0.01f)
        {
            rig.LightColumn.Visible = false;
            return;
        }

        rig.LightColumn.Visible = true;
        float openU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.44f) / 0.30f));
        float dissolve = VfxKit.SmoothStep(1.22f, 1.52f, t);
        float radiusPulse = 0.92f + 0.08f * Mathf.Sin(t * 5.0f);

        rig.LightColumn.Scale = new Vector3(radiusPulse, Mathf.Max(0.08f, openU), radiusPulse);
        rig.LightColumn.Position = rig.BasePos + new Vector3(0.0f, 1.18f * _scale * openU, 0.0f);

        VfxPrimitives.SetShaderParam(rig.LightColumn, "alpha_scale", 0.22f * colSpan);
        VfxPrimitives.SetShaderParam(rig.LightColumn, "dissolve", dissolve);
        VfxPrimitives.SetShaderParam(rig.LightColumn, "emission_strength", 1.15f);

        if (rig.LightColumn.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(_emeraldGoldPalette.Primary.R, _emeraldGoldPalette.Primary.G, _emeraldGoldPalette.Primary.B, 0.22f * colSpan);
        }
    }

    private void UpdateHelicalRibbons(UnitHealingRig rig, float t)
    {
        const float start = 0.46f;
        const float end = 1.48f;

        if (t <= start || t >= end)
        {
            for (int h = 0; h < HelicesPerUnit; h++)
            {
                rig.HelicalRibbons[h].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - start) / (end - start));
        float headU = VfxKit.EaseOutCubic(VfxKit.Clamp01(u * 1.32f));
        float tailU = VfxKit.EaseInOutSine(VfxKit.Clamp01((u - 0.24f) / 0.76f));

        if (headU - tailU <= 0.02f)
        {
            for (int h = 0; h < HelicesPerUnit; h++)
            {
                rig.HelicalRibbons[h].Visible = false;
            }
            return;
        }

        float fade = VfxKit.Span(t, start, end, 0.16f);
        float maxHeight = 2.45f * _scale;

        for (int h = 0; h < HelicesPerUnit; h++)
        {
            MeshInstance3D ribbon = rig.HelicalRibbons[h];
            ribbon.Visible = true;
            float basePhase = h * (Mathf.Tau / HelicesPerUnit);

            for (int s = 0; s < HelixSampleCount; s++)
            {
                float frac = s / (float)(HelixSampleCount - 1);
                float sampleU = Mathf.Lerp(tailU, headU, frac);
                float angle = basePhase + sampleU * Mathf.Tau * 2.1f;
                float radius = Mathf.Lerp(0.74f, 0.40f, sampleU) * _scale;
                float y = 0.08f * _scale + sampleU * maxHeight;

                _helixBuffer[s] = rig.BasePos + new Vector3(
                    Mathf.Cos(angle) * radius,
                    y,
                    Mathf.Sin(angle) * radius);
            }

            VfxPrimitives.UpdateRibbon(ribbon, _helixBuffer, 0.04f * _scale * fade, 0.14f * _scale * fade);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", fade);
        }
    }

    private static void UpdateHealingMotes(UnitHealingRig rig, float t)
    {
        rig.HealingMotes.Emitting = t >= 0.42f && t <= 1.42f;
    }

    private void UpdateBlessingHalo(UnitHealingRig rig, float t)
    {
        const float start = 1.42f;
        const float end = 2.0f;

        if (t < start || t >= end)
        {
            rig.BlessingHalo.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - start) / (end - start));
        float lift = Mathf.Lerp(0.25f * _scale, 2.25f * _scale, VfxKit.EaseOutCubic(u));
        float expand = Mathf.Lerp(0.85f, 1.95f, VfxKit.EaseOutCubic(u));
        float alpha = VfxKit.SmoothStep(0.0f, 0.18f, u) * (1.0f - VfxKit.EaseOutQuad(u));

        rig.BlessingHalo.Visible = alpha > 0.01f;
        rig.BlessingHalo.Position = rig.BasePos + new Vector3(0.0f, lift, 0.0f);
        rig.BlessingHalo.Scale = new Vector3(expand, 1.0f, expand);
        rig.BlessingHalo.Rotation = new Vector3(0.0f, u * 2.4f, 0.0f);

        if (rig.BlessingHalo.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(_warmGoldPalette.Primary.R, _warmGoldPalette.Primary.G, _warmGoldPalette.Primary.B, alpha);
            std.EmissionEnergyMultiplier = 2.5f * alpha;
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float circleGlow = 1.1f * VfxKit.Span(t, 0.05f, 1.75f, 0.35f);
        float healSurge = 3.6f * VfxKit.Bell(t - 0.50f, 0.35f, 0.42f);
        _dynamicLight.LightEnergy = circleGlow + healSurge;
    }
}
