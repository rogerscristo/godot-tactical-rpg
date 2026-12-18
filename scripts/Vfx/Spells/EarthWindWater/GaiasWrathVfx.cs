using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for Gaia's Wrath (FFT Geomancer Carve Model / Earth Slash):
/// golden-terracotta 4-point geometric rune seal, 5 levitating leyline stone monoliths,
/// violent EaseInExpo slam with twin crisscrossing tectonic shockwaves, cracked earth decals, and heavy impact feel.
/// </summary>
[VfxSpell("gaias_wrath")]
public partial class GaiasWrathVfx : VfxBaseEffect
{
    private const int MonolithCount = 5;
    private const int MaxCrackMarks = 10;
    private const int SlashSampleCount = 12;

    private sealed class MonolithInstance
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 TilePos { get; init; }
        public required Vector3 TargetScale { get; init; }
        public required float EmbeddedCenterY { get; init; }
        public required float PeakHoverY { get; init; }
        public required float BaseYaw { get; init; }
        public required float TiltX { get; init; }
        public required float TiltZ { get; init; }
        public required float HoverPhase { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class CrossShockwave
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required Vector3 Axis { get; init; }
        public required float MaxHalfLen { get; init; }
    }

    private readonly List<MonolithInstance> _monoliths = new();
    private readonly List<MeshInstance3D> _crackMarks = new();
    private readonly List<CrossShockwave> _crossShockwaves = new();
    private readonly Vector3[] _slashPoints = new Vector3[SlashSampleCount];

    private float _scale;
    private Vector3 _centerPos;
    private VfxPalette _geomancyPalette;
    private MeshInstance3D? _earthRune;
    private MeshInstance3D? _tectonicRingPrimary;
    private MeshInstance3D? _tectonicRingSecondary;
    private CpuParticles3D? _leylineMotes;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _centerPos = Context.TargetPos;

        VfxPalette earthRef = Context.Theme == VfxTheme.Earth ? Palette : VfxPalettes.Get(VfxTheme.Earth);
        _geomancyPalette = new VfxPalette(
            Core: new Color(1.00f, 0.90f, 0.44f, 1.0f).Lerp(Palette.Core, 0.25f),
            Primary: new Color(0.88f, 0.48f, 0.18f, 1.0f).Lerp(earthRef.Primary, 0.35f),
            Secondary: new Color(0.28f, 0.17f, 0.12f, 1.0f),
            DarkAccent: new Color(0.12f, 0.08f, 0.06f, 1.0f),
            LightColor: new Color(1.00f, 0.72f, 0.26f, 1.0f));

        _earthRune = VfxPrimitives.CreateRuneSeal(2.25f * _scale, _geomancyPalette, starPoints: 4, spinSpeed: 0.55f, emission: 3.0f);
        _earthRune.Position = _centerPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_earthRune);

        SetupMonoliths();
        SetupCrackMarks();
        SetupTectonicShockwaves();

        _leylineMotes = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.68f,
            speedMin: 1.0f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: _geomancyPalette.Core,
            endColor: new Color(_geomancyPalette.Primary.R, _geomancyPalette.Primary.G, _geomancyPalette.Primary.B, 0.0f),
            gravity: new Vector3(0.0f, 1.6f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: true,
            additive: true);
        _leylineMotes.Position = _centerPos + new Vector3(0.0f, 0.25f, 0.0f);
        _leylineMotes.Emitting = false;
        AddChild(_leylineMotes);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_geomancyPalette.LightColor, energy: 2.2f, range: 8.0f * _scale);
        _dynamicLight.Position = _centerPos + new Vector3(0.0f, 1.8f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.35f, -2.5f);

        CpuParticles3D amberShards = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.78f,
            speedMin: 2.8f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: _geomancyPalette.Core,
            endColor: _geomancyPalette.Primary,
            gravity: new Vector3(0.0f, -6.4f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        amberShards.Position = _centerPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(amberShards);

        CpuParticles3D dustPlume = VfxPrimitives.CreateParticleBurst(
            count: 30,
            lifetime: 0.90f,
            speedMin: 1.5f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.72f * _scale,
            startColor: new Color(0.74f, 0.56f, 0.36f, 0.72f),
            endColor: new Color(0.22f, 0.15f, 0.10f, 0.0f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(dustPlume);
        dustPlume.Position = _centerPos + new Vector3(0.0f, 0.22f, 0.0f);
        AddChild(dustPlume);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateEarthRune(t);
        UpdateMonoliths(t);
        UpdateCrackMarks(t);
        UpdateTectonicShockwaves(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupMonoliths()
    {
        _monoliths.Clear();

        List<Vector3> targets = CollectMonolithTargets();
        for (int i = 0; i < targets.Count; i++)
        {
            bool isCenter = i == 0;
            float baseRadius = (isCenter ? 0.54f : 0.40f) * _scale;
            float yStretch = isCenter ? 2.45f : 1.90f;
            float xzStretch = isCenter ? 0.92f : 0.78f;

            ArrayMesh mesh = VfxPrimitives.CreateRockMesh(baseRadius, seed: 101 + i * 37);
            Material mat = VfxPrimitives.CreateCrystalMaterial(_geomancyPalette, alpha: 0.98f, emission: 1.05f);

            MeshInstance3D node = new()
            {
                Mesh = mesh,
                MaterialOverride = mat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };

            VfxPrimitives.SetShaderParam(node, "roughness_val", 0.52f);
            VfxPrimitives.SetShaderParam(node, "metallic_val", 0.12f);
            VfxPrimitives.SetShaderParam(node, "tip_glow", 0.15f);
            AddChild(node);

            float halfHeight = baseRadius * yStretch;
            _monoliths.Add(new MonolithInstance
            {
                Mesh = node,
                TilePos = targets[i],
                TargetScale = new Vector3(xzStretch, yStretch, xzStretch),
                EmbeddedCenterY = targets[i].Y + halfHeight * 0.58f,
                PeakHoverY = targets[i].Y + 2.1f * _scale,
                BaseYaw = VfxKit.Hash(i, 17, 29) * Mathf.Tau,
                TiltX = isCenter ? 0.04f : (VfxKit.Hash(i, 5, 11) - 0.5f) * 0.24f,
                TiltZ = isCenter ? -0.03f : (VfxKit.Hash(i, 9, 23) - 0.5f) * 0.24f,
                HoverPhase = i * 1.15f,
                Delay = isCenter ? 0.0f : 0.02f + (i - 1) * 0.015f
            });
        }
    }

    private List<Vector3> CollectMonolithTargets()
    {
        List<Vector3> result = new(MonolithCount) { _centerPos };

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && result.Count < MonolithCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(_centerPos) > 0.09f)
            {
                result.Add(pt);
            }
        }

        int fallbackIdx = 0;
        while (result.Count < MonolithCount)
        {
            float angle = fallbackIdx * (Mathf.Pi * 0.5f) + Mathf.Pi * 0.25f;
            float dist = 1.45f * _scale;
            result.Add(_centerPos + new Vector3(Mathf.Cos(angle) * dist, 0.0f, Mathf.Sin(angle) * dist));
            fallbackIdx++;
        }

        return result;
    }

    private void SetupCrackMarks()
    {
        _crackMarks.Clear();

        MeshInstance3D centerMark = VfxPrimitives.CreateGroundMark(2.2f * _scale, _geomancyPalette, patternType: 2, emission: 2.6f);
        centerMark.Position = _centerPos + new Vector3(0.0f, 0.05f, 0.0f);
        centerMark.Visible = false;
        AddChild(centerMark);
        _crackMarks.Add(centerMark);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, MaxCrackMarks);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(_centerPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(1.05f * _scale, _geomancyPalette, patternType: 2, emission: 2.2f);
            mark.Position = pt + new Vector3(0.0f, 0.046f, 0.0f);
            mark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 41, 3) * Mathf.Tau, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _crackMarks.Add(mark);
        }
    }

    private void SetupTectonicShockwaves()
    {
        _crossShockwaves.Clear();
        float[] angles = { Mathf.Pi * 0.25f, -Mathf.Pi * 0.25f };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 axis = new(Mathf.Cos(angles[i]), 0.0f, Mathf.Sin(angles[i]));
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_geomancyPalette, emission: 3.6f, jitterAmp: 0.16f);
            ribbon.Visible = false;
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 7.0f);
            AddChild(ribbon);

            _crossShockwaves.Add(new CrossShockwave
            {
                Ribbon = ribbon,
                Axis = axis,
                MaxHalfLen = 3.2f * _scale
            });
        }

        _tectonicRingPrimary = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.92f * _scale, _geomancyPalette, emission: 3.4f);
        _tectonicRingPrimary.Position = _centerPos + new Vector3(0.0f, 0.08f, 0.0f);
        _tectonicRingPrimary.Visible = false;
        AddChild(_tectonicRingPrimary);

        _tectonicRingSecondary = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.68f * _scale, _geomancyPalette, emission: 2.8f);
        _tectonicRingSecondary.Position = _centerPos + new Vector3(0.0f, 0.09f, 0.0f);
        _tectonicRingSecondary.Visible = false;
        AddChild(_tectonicRingSecondary);
    }

    private void UpdateEarthRune(float t)
    {
        if (_earthRune is null)
        {
            return;
        }

        float carveU = VfxKit.Clamp01(t / 0.45f);
        float fade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
        float impactFlare = VfxKit.Bell(t - ImpactTime, 0.04f, 0.32f) * 1.4f;

        _earthRune.Visible = fade > 0.01f;
        _earthRune.Scale = Vector3.One * VfxKit.EaseOutBack(carveU);
        _earthRune.Rotation = new Vector3(0.0f, t * 0.65f, 0.0f);

        VfxPrimitives.SetShaderParam(_earthRune, "progress", carveU);
        VfxPrimitives.SetShaderParam(_earthRune, "primary_color", new Color(_geomancyPalette.Primary.R, _geomancyPalette.Primary.G, _geomancyPalette.Primary.B, fade));
        VfxPrimitives.SetShaderParam(_earthRune, "emission_strength", (3.0f + impactFlare) * fade);
    }

    private void UpdateMonoliths(float t)
    {
        float sinkU = VfxKit.SmoothStep(1.65f, Duration, t);
        float sinkEase = VfxKit.EaseInCubic(sinkU);

        for (int i = 0; i < _monoliths.Count; i++)
        {
            MonolithInstance m = _monoliths[i];
            if (sinkU >= 0.99f)
            {
                m.Mesh.Visible = false;
                continue;
            }

            m.Mesh.Visible = true;
            float riseStart = m.Delay;
            float riseEnd = 0.60f;
            float slamStart = 0.60f;
            float slamEnd = ImpactTime - 0.05f;

            float y;
            float spinYaw = m.BaseYaw;
            float leylineGlow = 0.95f;

            if (t < riseEnd)
            {
                float riseU = VfxKit.Clamp01((t - riseStart) / Mathf.Max(0.1f, riseEnd - riseStart));
                float startY = m.TilePos.Y - 1.15f * _scale;
                y = Mathf.Lerp(startY, m.PeakHoverY, VfxKit.EaseOutCubic(riseU));
                spinYaw += riseU * 0.65f;
                leylineGlow = Mathf.Lerp(0.80f, 1.10f, riseU);
            }
            else if (t < slamEnd)
            {
                float slamU = VfxKit.Clamp01((t - slamStart) / (slamEnd - slamStart));
                float slamEase = VfxKit.EaseInCubic(slamU);
                float hoverJitter = Mathf.Sin(t * 14.0f + m.HoverPhase) * 0.05f * _scale * (1.0f - slamU);
                y = Mathf.Lerp(m.PeakHoverY, m.EmbeddedCenterY, slamEase) + hoverJitter;
                spinYaw += 0.65f * (1.0f - slamEase * 0.25f);
                leylineGlow = Mathf.Lerp(1.10f, 1.20f, slamU);
            }
            else
            {
                float impactRecoil = VfxKit.Bell(t - ImpactTime, 0.03f, 0.16f) * 0.14f * _scale;
                float sinkDepth = sinkEase * 2.8f * _scale;
                y = m.EmbeddedCenterY + impactRecoil - sinkDepth;
                spinYaw += 0.48f;
                leylineGlow = Mathf.Min(1.2f, (0.90f + 0.30f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f)) * (1.0f - sinkU * 0.75f));
            }

            m.Mesh.Position = new Vector3(m.TilePos.X, y, m.TilePos.Z);
            m.Mesh.Scale = m.TargetScale * (1.0f - 0.18f * sinkEase);
            m.Mesh.Rotation = new Vector3(m.TiltX, spinYaw, m.TiltZ);

            VfxPrimitives.SetShaderParam(m.Mesh, "emission_strength", Mathf.Min(1.2f, leylineGlow));
            VfxPrimitives.SetShaderParam(m.Mesh, "dissolve", sinkU * 0.94f);
            VfxPrimitives.SetShaderParam(m.Mesh, "alpha_val", 1.0f - sinkU * 0.35f);
        }
    }

    private void UpdateCrackMarks(float t)
    {
        if (t < ImpactTime - 0.03f)
        {
            for (int i = 0; i < _crackMarks.Count; i++)
            {
                _crackMarks[i].Visible = false;
            }

            return;
        }

        float prog = VfxKit.Clamp01((t - (ImpactTime - 0.03f)) / 0.22f);
        float fade = 1.0f - VfxKit.SmoothStep(1.68f, Duration, t);
        float heat = 2.6f + 1.5f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.45f);

        for (int i = 0; i < _crackMarks.Count; i++)
        {
            MeshInstance3D mark = _crackMarks[i];
            mark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", prog);
            VfxPrimitives.SetShaderParam(mark, "fade", fade);
            VfxPrimitives.SetShaderParam(mark, "emission_strength", heat);
        }
    }

    private void UpdateTectonicShockwaves(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _crossShockwaves.Count; i++)
            {
                _crossShockwaves[i].Ribbon.Visible = false;
            }

            if (_tectonicRingPrimary is not null)
            {
                _tectonicRingPrimary.Visible = false;
            }

            if (_tectonicRingSecondary is not null)
            {
                _tectonicRingSecondary.Visible = false;
            }

            return;
        }

        float age = t - ImpactTime;
        float slashU = VfxKit.Clamp01(age / 0.65f);
        float slashFade = 1.0f - VfxKit.EaseOutQuad(slashU);
        float halfSpan = Mathf.Lerp(0.35f * _scale, 3.2f * _scale, VfxKit.EaseOutCubic(slashU));

        for (int i = 0; i < _crossShockwaves.Count; i++)
        {
            CrossShockwave wave = _crossShockwaves[i];
            if (slashFade <= 0.02f)
            {
                wave.Ribbon.Visible = false;
                continue;
            }

            wave.Ribbon.Visible = true;
            Vector3 perp = VfxKit.HorizontalPerpendicular(wave.Axis);
            for (int p = 0; p < SlashSampleCount; p++)
            {
                float frac = (p / (float)(SlashSampleCount - 1)) * 2.0f - 1.0f;
                float arcLift = (1.0f - frac * frac) * 0.45f * _scale * (1.0f - slashU * 0.5f);
                float jag = Mathf.Sin(frac * 9.0f + i * 2.1f) * 0.14f * _scale;
                _slashPoints[p] = _centerPos
                    + wave.Axis * (frac * halfSpan)
                    + perp * jag
                    + new Vector3(0.0f, 0.22f + arcLift, 0.0f);
            }

            float w = 0.40f * _scale * slashFade;
            VfxPrimitives.UpdateRibbon(wave.Ribbon, _slashPoints, w, w);
            VfxPrimitives.SetShaderParam(wave.Ribbon, "alpha_scale", slashFade);
        }

        if (_tectonicRingPrimary is not null)
        {
            float u1 = VfxKit.Clamp01(age / 0.70f);
            float a1 = 1.0f - VfxKit.EaseOutQuad(u1);
            float s1 = Mathf.Lerp(0.55f, 3.65f, VfxKit.EaseOutCubic(u1));
            _tectonicRingPrimary.Visible = u1 < 0.99f;
            _tectonicRingPrimary.Scale = new Vector3(s1, 1.0f, s1);
            ApplyShockRingAlpha(_tectonicRingPrimary, _geomancyPalette.Core, a1, 3.4f);
        }

        if (_tectonicRingSecondary is not null)
        {
            float u2 = VfxKit.Clamp01((age - 0.10f) / 0.70f);
            float a2 = age >= 0.10f ? 1.0f - VfxKit.EaseOutQuad(u2) : 0.0f;
            float s2 = Mathf.Lerp(0.45f, 2.85f, VfxKit.EaseOutCubic(u2));
            _tectonicRingSecondary.Visible = age >= 0.10f && u2 < 0.99f;
            _tectonicRingSecondary.Scale = new Vector3(s2, 1.0f, s2);
            ApplyShockRingAlpha(_tectonicRingSecondary, _geomancyPalette.Primary, a2, 2.8f);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_leylineMotes is not null)
        {
            _leylineMotes.Emitting = t >= 0.05f && t <= 1.45f;
        }

        if (_dynamicLight is not null)
        {
            float fade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            float charge = VfxKit.SmoothStep(0.0f, 0.75f, t) * 2.4f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.42f) * 4.8f;
            _dynamicLight.LightEnergy = (charge + impactSpike) * fade;
            _dynamicLight.Position = _centerPos + new Vector3(0.0f, t < ImpactTime ? 2.1f * _scale : 0.95f * _scale, 0.0f);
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

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
