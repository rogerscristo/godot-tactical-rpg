using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Volcanic magma fissure eruption VFX: glowing magma cracks fracture across the arena,
/// launching a central magma geyser cone and 8 procedural glowing basalt boulders along
/// parabolic trajectories that slam back down with spark bursts before cooling and dissolving.
/// </summary>
[VfxSpell("pyroclasm")]
public partial class PyroclasmEruptionVfx : VfxBaseEffect
{
    private const float EruptionStartTime = 0.70f;
    private const float CoolStartTime = 1.70f;
    private const int BoulderCount = 8;
    private const int MaxTileFissures = 8;

    private readonly List<TileFissure> _tileFissures = new();
    private readonly MagmaBoulder[] _boulders = new MagmaBoulder[BoulderCount];

    private float _scale;

    private MeshInstance3D? _mainFissure;
    private MeshInstance3D? _ventGlow;
    private MeshInstance3D? _geyserCore;
    private MeshInstance3D? _geyserOuter;
    private MeshInstance3D? _eruptionRing;

    private CpuParticles3D? _fissureSparks;
    private OmniLight3D? _dynamicLight;

    private sealed class TileFissure
    {
        public MeshInstance3D Mark = null!;
        public float StartTime;
    }

    private sealed class MagmaBoulder
    {
        public MeshInstance3D Mesh = null!;
        public Vector3 StartPos;
        public Vector3 LandPos;
        public float ArcHeight;
        public float LaunchTime;
        public float LandTime;
        public Vector3 SpinAxis;
        public float SpinSpeed;
        public bool Landed;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.82f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        VfxPalette corePalette = new(
            Palette.Core,
            Palette.Core,
            Palette.Primary,
            Palette.DarkAccent,
            Palette.LightColor);

        VfxPalette magmaRockPalette = new(
            Palette.Core,
            Palette.Primary,
            Palette.DarkAccent,
            Palette.DarkAccent,
            Palette.LightColor);

        _mainFissure = VfxPrimitives.CreateGroundMark(2.05f * _scale, Palette, patternType: 2, emission: 2.6f);
        _mainFissure.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_mainFissure);

        _ventGlow = VfxPrimitives.CreateEnergySphere(0.72f * _scale, Palette, emission: 3.2f, displaceAmp: 0.12f);
        _ventGlow.Position = Context.TargetPos + new Vector3(0.0f, -0.10f * _scale, 0.0f);
        _ventGlow.Visible = false;
        AddChild(_ventGlow);

        _fissureSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.78f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _fissureSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.12f, 0.0f);
        AddChild(_fissureSparks);

        float outerH = 4.2f * _scale;
        _geyserOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.45f * _scale,
            bottomRadius: 0.95f * _scale,
            height: outerH,
            palette: Palette,
            emission: 3.2f,
            scroll: new Vector2(0.85f, -3.1f));
        _geyserOuter.Position = Context.TargetPos + Vector3.Up * (outerH * 0.5f);
        _geyserOuter.Visible = false;
        AddChild(_geyserOuter);

        float coreH = 3.6f * _scale;
        _geyserCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.26f * _scale,
            bottomRadius: 0.55f * _scale,
            height: coreH,
            palette: corePalette,
            emission: 2.0f,
            scroll: new Vector2(-0.4f, -4.0f));
        _geyserCore.Position = Context.TargetPos + Vector3.Up * (coreH * 0.5f);
        _geyserCore.Visible = false;
        AddChild(_geyserCore);

        _eruptionRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.96f * _scale, Palette, emission: 3.6f);
        _eruptionRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _eruptionRing.Visible = false;
        AddChild(_eruptionRing);

        SetupTileFissures();
        SetupMagmaBoulders(magmaRockPalette);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 2.0f, range: 9.0f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.36f, -2.4f);

        CpuParticles3D emberBurst = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 0.85f,
            speedMin: 3.2f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -5.8f, 0.0f),
            spread: 68.0f,
            starSprite: true,
            additive: true);
        emberBurst.Position = Context.TargetPos + Vector3.Up * 0.30f;
        AddChild(emberBurst);

        Color smokeStart = new(Palette.DarkAccent.R, Palette.DarkAccent.G, Palette.DarkAccent.B, 0.84f);
        Color smokeEnd = new(0.08f, 0.04f, 0.03f, 0.0f);
        CpuParticles3D smokeBurst = VfxPrimitives.CreateParticleBurst(
            count: 30,
            lifetime: 1.15f,
            speedMin: 1.2f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.45f * _scale,
            scaleMax: 0.96f * _scale,
            startColor: smokeStart,
            endColor: smokeEnd,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 115.0f,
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
        UpdateFissures(t);
        UpdateGeyserAndVent(t);
        UpdateBoulders(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupTileFissures()
    {
        _tileFissures.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int added = 0;

        for (int i = 0; i < impactPoints.Count && added < MaxTileFissures; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(0.95f * _scale, Palette, patternType: 2, emission: 2.2f);
            mark.Position = pt + new Vector3(0.0f, 0.04f, 0.0f);
            mark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 7, 41) * Mathf.Tau, 0.0f);
            AddChild(mark);

            _tileFissures.Add(new TileFissure
            {
                Mark = mark,
                StartTime = 0.12f + added * 0.05f
            });
            added++;
        }
    }

    private void SetupMagmaBoulders(VfxPalette magmaRockPalette)
    {
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < BoulderCount; i++)
        {
            float baseScale = Mathf.Lerp(0.80f, 1.25f, VfxKit.Hash(i, 23, 5));
            float radius = 0.24f * _scale * baseScale;
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(radius, seed: 101 + i * 17);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(magmaRockPalette, alpha: 0.98f, emission: 0.75f);

            MeshInstance3D boulderNode = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(boulderNode);

            float angle = (i / (float)BoulderCount) * Mathf.Tau + (VfxKit.Hash(i, 3, 9) - 0.5f) * 0.45f;
            float radialDist = Mathf.Lerp(1.05f, 2.35f, VfxKit.Hash(i, 31, 13)) * _scale;
            Vector3 radialLanding = Context.TargetPos + new Vector3(Mathf.Cos(angle) * radialDist, 0.08f * _scale, Mathf.Sin(angle) * radialDist);

            if (impactPoints.Count > 1 && i < impactPoints.Count)
            {
                Vector3 tilePt = impactPoints[i];
                if (tilePt.DistanceSquaredTo(Context.TargetPos) > 0.10f)
                {
                    radialLanding = tilePt + new Vector3(
                        (VfxKit.Hash(i, 41, 2) - 0.5f) * 0.35f * _scale,
                        0.08f * _scale,
                        (VfxKit.Hash(i, 43, 8) - 0.5f) * 0.35f * _scale);
                }
            }

            Vector3 startOffset = new(Mathf.Cos(angle) * 0.22f * _scale, 0.05f, Mathf.Sin(angle) * 0.22f * _scale);
            float launchTime = EruptionStartTime + 0.02f + i * 0.035f;
            float landTime = 1.38f + VfxKit.Hash(i, 19, 3) * 0.24f;
            float arcHeight = Mathf.Lerp(2.4f, 3.85f, VfxKit.Hash(i, 59, 11)) * _scale;

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 71, 1) - 0.5f,
                VfxKit.Hash(i, 73, 2) - 0.5f,
                VfxKit.Hash(i, 79, 3) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _boulders[i] = new MagmaBoulder
            {
                Mesh = boulderNode,
                StartPos = Context.TargetPos + startOffset,
                LandPos = radialLanding,
                ArcHeight = arcHeight,
                LaunchTime = launchTime,
                LandTime = landTime,
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(4.2f, 8.8f, VfxKit.Hash(i, 83, 6)),
                Landed = false
            };
        }
    }

    private void UpdateFissures(float t)
    {
        float coolT = VfxKit.SmoothStep(CoolStartTime, Duration, t);
        float fade = 1.0f - VfxKit.SmoothStep(CoolStartTime + 0.08f, Duration, t);
        float throb = 0.88f + 0.22f * VfxKit.Flicker(t, 16.0f);

        if (_mainFissure is not null)
        {
            float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.62f));
            _mainFissure.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_mainFissure, "progress", spread);
            VfxPrimitives.SetShaderParam(_mainFissure, "fade", fade);
            VfxPrimitives.SetShaderParam(_mainFissure, "emission_strength", Mathf.Lerp(2.8f * throb, 0.20f, coolT));
        }

        for (int i = 0; i < _tileFissures.Count; i++)
        {
            TileFissure tf = _tileFissures[i];
            if (t < tf.StartTime)
            {
                tf.Mark.Visible = false;
                continue;
            }

            float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - tf.StartTime) / 0.45f));
            tf.Mark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(tf.Mark, "progress", spread);
            VfxPrimitives.SetShaderParam(tf.Mark, "fade", fade);
            VfxPrimitives.SetShaderParam(tf.Mark, "emission_strength", Mathf.Lerp(2.2f * throb, 0.15f, coolT));
        }
    }

    private void UpdateGeyserAndVent(float t)
    {
        if (_ventGlow is not null)
        {
            float preBuild = VfxKit.Clamp01(t / EruptionStartTime);
            float ventFade = 1.0f - VfxKit.SmoothStep(1.48f, 1.92f, t);
            float ventScale = t < EruptionStartTime
                ? Mathf.Lerp(0.35f, 0.95f, preBuild)
                : Mathf.Lerp(1.35f, 0.45f, VfxKit.SmoothStep(1.35f, 1.92f, t));
            _ventGlow.Visible = ventFade > 0.01f;
            _ventGlow.Scale = new Vector3(ventScale, ventScale * 0.65f, ventScale);
            _ventGlow.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_ventGlow, "dissolve", VfxKit.SmoothStep(1.45f, 1.90f, t));
            VfxPrimitives.SetShaderParam(_ventGlow, "alpha_scale", ventFade * 0.90f);
        }

        if (t < EruptionStartTime)
        {
            if (_geyserOuter is not null) _geyserOuter.Visible = false;
            if (_geyserCore is not null) _geyserCore.Visible = false;
            if (_eruptionRing is not null) _eruptionRing.Visible = false;
            return;
        }

        float age = t - EruptionStartTime;
        float rise = Mathf.Max(0.05f, VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f)));
        float dissolve = VfxKit.SmoothStep(1.42f, 1.88f, t);
        float alpha = 1.0f - dissolve;
        float flicker = 0.88f + 0.22f * VfxKit.Flicker(t, 24.0f);
        float width = Mathf.Lerp(0.45f, 1.05f, rise) * Mathf.Lerp(1.0f, 0.24f, dissolve);

        if (_geyserOuter is not null)
        {
            float outerH = 4.2f * _scale;
            _geyserOuter.Visible = alpha > 0.01f;
            _geyserOuter.Scale = new Vector3(width, rise * (1.0f + 0.14f * dissolve), width);
            _geyserOuter.Position = Context.TargetPos + Vector3.Up * (outerH * rise * 0.5f + dissolve * 0.55f * _scale);
            _geyserOuter.Rotation = new Vector3(0.0f, age * 3.0f, 0.0f);
            VfxPrimitives.SetShaderParam(_geyserOuter, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_geyserOuter, "alpha_scale", alpha * 0.92f);
            VfxPrimitives.SetShaderParam(_geyserOuter, "emission_strength", 3.2f * flicker * alpha);
        }

        if (_geyserCore is not null)
        {
            float coreH = 3.6f * _scale;
            _geyserCore.Visible = alpha > 0.01f;
            _geyserCore.Scale = new Vector3(width * 0.94f, rise * (1.0f + 0.12f * dissolve), width * 0.94f);
            _geyserCore.Position = Context.TargetPos + Vector3.Up * (coreH * rise * 0.5f + dissolve * 0.45f * _scale);
            _geyserCore.Rotation = new Vector3(0.0f, -age * 3.6f, 0.0f);
            VfxPrimitives.SetShaderParam(_geyserCore, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_geyserCore, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_geyserCore, "emission_strength", 2.0f * flicker * alpha);
        }

        if (_eruptionRing is not null)
        {
            float ringAge = t - ImpactTime;
            bool showRing = ringAge >= 0.0f && ringAge <= 0.68f;
            _eruptionRing.Visible = showRing;
            if (showRing)
            {
                float u = VfxKit.Clamp01(ringAge / 0.68f);
                float rScale = Mathf.Lerp(0.42f, 3.15f, VfxKit.EaseOutCubic(u));
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(u);
                _eruptionRing.Scale = new Vector3(rScale, 1.0f, rScale);
                if (_eruptionRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, rAlpha);
                    std.EmissionEnergyMultiplier = 3.6f * rAlpha;
                }
            }
        }
    }

    private void UpdateBoulders(float t)
    {
        float coolDissolve = VfxKit.SmoothStep(CoolStartTime + 0.05f, 2.28f, t);

        for (int i = 0; i < BoulderCount; i++)
        {
            MagmaBoulder b = _boulders[i];
            if (t < b.LaunchTime)
            {
                b.Mesh.Visible = false;
                b.Landed = false;
                continue;
            }

            if (coolDissolve >= 0.99f)
            {
                b.Mesh.Visible = false;
                continue;
            }

            b.Mesh.Visible = true;
            if (t < b.LandTime)
            {
                b.Landed = false;
                float flightU = VfxKit.Clamp01((t - b.LaunchTime) / Mathf.Max(0.05f, b.LandTime - b.LaunchTime));
                b.Mesh.Position = VfxKit.ArcPoint(b.StartPos, b.LandPos, b.ArcHeight, flightU);
                float grow = Mathf.Lerp(0.35f, 1.0f, VfxKit.EaseOutCubic(VfxKit.Clamp01(flightU * 3.5f)));
                b.Mesh.Scale = Vector3.One * grow;
                b.Mesh.Rotation = b.SpinAxis * (flightU * b.SpinSpeed);
                VfxPrimitives.SetShaderParam(b.Mesh, "dissolve", 0.0f);
                VfxPrimitives.SetShaderParam(b.Mesh, "emission_strength", 0.75f);
            }
            else
            {
                if (!b.Landed)
                {
                    b.Landed = true;
                    SpawnBoulderLandingSparks(b.LandPos);
                }

                b.Mesh.Position = b.LandPos;
                float shrink = Mathf.Lerp(1.0f, 0.14f, coolDissolve);
                b.Mesh.Scale = Vector3.One * shrink;
                b.Mesh.Rotation = b.SpinAxis * b.SpinSpeed;
                VfxPrimitives.SetShaderParam(b.Mesh, "dissolve", coolDissolve);
                VfxPrimitives.SetShaderParam(b.Mesh, "emission_strength", Mathf.Lerp(0.75f, 0.20f, coolDissolve));
            }
        }
    }

    private void SpawnBoulderLandingSparks(Vector3 landPos)
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.42f,
            speedMin: 1.4f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.11f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 115.0f,
            starSprite: true,
            additive: true);
        sparks.Position = landPos + Vector3.Up * 0.08f;
        AddChild(sparks);
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_fissureSparks is not null)
        {
            _fissureSparks.Emitting = t >= 0.08f && t <= 1.68f;
        }

        if (_dynamicLight is null)
        {
            return;
        }

        float flicker = 0.84f + 0.28f * VfxKit.Flicker(t, 22.0f);
        if (t < EruptionStartTime)
        {
            float charge = VfxKit.Clamp01(t / EruptionStartTime);
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
            _dynamicLight.LightEnergy = Mathf.Lerp(1.4f, 3.6f, charge) * flicker;
        }
        else
        {
            float blast = VfxKit.Bell(t - ImpactTime, 0.05f, 0.45f) * 5.8f;
            float sustain = VfxKit.Span(t, EruptionStartTime, 1.85f, 0.22f) * 2.8f;
            float cool = (1.0f - VfxKit.SmoothStep(CoolStartTime, Duration, t)) * 0.9f;
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
            _dynamicLight.LightEnergy = (blast + sustain + cool) * flicker;
        }
    }
}
