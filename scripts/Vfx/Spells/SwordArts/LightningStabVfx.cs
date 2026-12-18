using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// FFT Hallowed Bolt / Lightning Stab VFX: a golden holy-lightning greatsword manifests vertically inside a spinning
/// rune halo above the target, plunges straight down to unleash twin crisscrossing 3D crescent slash arcs, 3 jagged
/// sky-to-ground lightning ribbons across the AoE, and a shockwave before dissolving into rising golden sparks.
/// </summary>
[VfxSpell("lightning_stab")]
public partial class LightningStabVfx : VfxBaseEffect
{
    private const int BoltCount = 3;
    private const int BoltSegments = 12;
    private const int CrystalSpireCount = 6;
    private const float SwordLength = 3.5f;
    private const float SwordWidth = 0.68f;
    private const float HaloHeight = 3.8f;
    private const float PlungeStart = 0.38f;
    private const float EmbedTime = 0.76f;

    private readonly MeshInstance3D[] _bolts = new MeshInstance3D[BoltCount];
    private readonly Vector3[] _boltTargets = new Vector3[BoltCount];
    private readonly Vector3[] _boltPoints = new Vector3[BoltSegments];
    private readonly MeshInstance3D[] _spires = new MeshInstance3D[CrystalSpireCount];
    private readonly Material[] _spireMats = new Material[CrystalSpireCount];
    private readonly Vector3[] _spireOrigins = new Vector3[CrystalSpireCount];
    private readonly Vector3[] _spireDirs = new Vector3[CrystalSpireCount];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private VfxPalette _goldPalette;
    private VfxPalette _boltPalette;
    private MeshInstance3D? _skyHalo;
    private MeshInstance3D? _groundSeal;
    private MeshInstance3D? _holySword;
    private Material? _holySwordMat;
    private MeshInstance3D? _slashA;
    private MeshInstance3D? _slashB;
    private MeshInstance3D? _shockRing;
    private CpuParticles3D? _risingSparks;
    private OmniLight3D? _dynamicLight;

    private Vector3 _forward;
    private Vector3 _perp;
    private float _scale;
    private bool _sparksSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _sparksSpawned = false;

        _goldPalette = new VfxPalette(
            Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
            Primary: new Color(1.00f, 0.85f, 0.22f, 1.0f),
            Secondary: new Color(0.92f, 0.68f, 0.10f, 1.0f),
            DarkAccent: new Color(0.28f, 0.16f, 0.04f, 1.0f),
            LightColor: new Color(1.00f, 0.92f, 0.55f, 1.0f));

        _boltPalette = new VfxPalette(
            Core: new Color(1.00f, 1.00f, 0.92f, 1.0f),
            Primary: new Color(0.98f, 0.88f, 0.28f, 1.0f),
            Secondary: new Color(0.32f, 0.84f, 1.00f, 1.0f),
            DarkAccent: new Color(0.10f, 0.16f, 0.34f, 1.0f),
            LightColor: new Color(0.88f, 0.95f, 1.00f, 1.0f));

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _skyHalo = VfxPrimitives.CreateRuneSeal(1.45f * _scale, _goldPalette, starPoints: 8, spinSpeed: 2.2f, emission: 3.2f);
        _skyHalo.Position = Context.TargetPos + Vector3.Up * (HaloHeight * _scale);
        AddChild(_skyHalo);

        _groundSeal = VfxPrimitives.CreateRuneSeal(1.15f * _scale, _goldPalette, starPoints: 6, spinSpeed: -1.5f, emission: 2.4f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_groundSeal);

        _holySwordMat = VfxPrimitives.CreateCrystalMaterial(_goldPalette, alpha: 0.94f, emission: 2.2f);
        _holySword = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(SwordLength * _scale, SwordWidth * _scale),
            MaterialOverride = _holySwordMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_holySword);

        ArrayMesh spireMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.20f * _scale, 1.35f * _scale, sides: 6);
        for (int i = 0; i < CrystalSpireCount; i++)
        {
            float angle = (i / (float)CrystalSpireCount) * Mathf.Tau + 0.25f;
            Vector3 radial = (_perp * Mathf.Cos(angle) + _forward * Mathf.Sin(angle)).Normalized();
            float ringR = (0.88f + 0.18f * VfxKit.Hash(i, 11, 43)) * _scale;
            _spireOrigins[i] = Context.TargetPos + radial * ringR;
            _spireDirs[i] = (Vector3.Up + radial * (0.46f + 0.14f * VfxKit.Hash(i, 17, 61))).Normalized();

            Material spireMat = VfxPrimitives.CreateCrystalMaterial(_goldPalette, alpha: 0.90f, emission: 1.85f);
            _spireMats[i] = spireMat;

            MeshInstance3D spire = new()
            {
                Mesh = spireMesh,
                MaterialOverride = spireMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            VfxPrimitives.SetShaderParam(spire, "tip_glow", 0.24f);
            AddChild(spire);
            _spires[i] = spire;
        }

        _slashA = VfxPrimitives.CreateSlashArc(2.05f * _scale, 210.0f, 0.54f * _scale, _boltPalette, emission: 4.0f);
        _slashA.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashA.Visible = false;
        AddChild(_slashA);

        _slashB = VfxPrimitives.CreateSlashArc(2.05f * _scale, 210.0f, 0.54f * _scale, _boltPalette, emission: 4.0f);
        _slashB.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _slashB.Visible = false;
        AddChild(_slashB);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < BoltCount; i++)
        {
            if (impactPoints.Count > 1)
            {
                _boltTargets[i] = impactPoints[(i * 2) % impactPoints.Count];
            }
            else
            {
                float angle = i * (Mathf.Tau / BoltCount) + 0.4f;
                float r = (i == 0 ? 0.15f : 1.05f) * _scale;
                _boltTargets[i] = Context.TargetPos + new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)) * r;
            }

            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(_boltPalette, emission: 4.4f, jitterAmp: 0.14f);
            bolt.Visible = false;
            AddChild(bolt);
            _bolts[i] = bolt;
        }

        _shockRing = VfxPrimitives.CreateShockRing(0.36f * _scale, 0.72f * _scale, _goldPalette, emission: 2.6f);
        _shockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _shockRing.Visible = false;
        AddChild(_shockRing);

        _aoeRings.Clear();
        int ringCount = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < ringCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.40f * _scale, _goldPalette, emission: 2.8f);
            ring.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_goldPalette.LightColor, energy: 2.5f, range: 7.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (HaloHeight * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.40f, 0.32f, -2.2f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.62f,
            speedMin: 2.5f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: _boltPalette.Core,
            endColor: _boltPalette.Secondary,
            gravity: new Vector3(0.0f, -3.8f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateHalos(t);
        UpdateSword(t);
        UpdateCrystalSpires(t);
        UpdateCrisscrossSlashes(t);
        UpdateLightningBolts(t);
        UpdateShockRings(t);
        UpdateDissolveSparks(t);
        UpdateDynamicLight(t);
    }

    private void UpdateHalos(float t)
    {
        if (_skyHalo is not null)
        {
            float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.24f));
            float fade = 1.0f - VfxKit.SmoothStep(0.95f, 1.50f, t);
            _skyHalo.Visible = fade > 0.01f;
            _skyHalo.Scale = Vector3.One * open;
            VfxPrimitives.SetShaderParam(_skyHalo, "progress", VfxKit.Clamp01(t / 0.34f));
            VfxPrimitives.SetShaderParam(_skyHalo, "emission_strength", 3.2f * fade);
        }

        if (_groundSeal is not null)
        {
            float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.28f));
            float fade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.15f, 1.55f, t);
            _groundSeal.Visible = fade > 0.01f;
            _groundSeal.Scale = Vector3.One * open;
            VfxPrimitives.SetShaderParam(_groundSeal, "progress", VfxKit.Clamp01(t / 0.36f));
            VfxPrimitives.SetShaderParam(_groundSeal, "emission_strength", 2.4f * fade);
        }
    }

    private void UpdateSword(float t)
    {
        if (_holySword is null)
        {
            return;
        }

        float dissolve = VfxKit.SmoothStep(1.50f, 2.08f, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);
        if (alphaFade <= 0.01f)
        {
            _holySword.Visible = false;
            return;
        }

        _holySword.Visible = true;
        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
        float swordLen = SwordLength * _scale;
        float hoverTipY = (HaloHeight - 0.55f) * _scale;
        float embedTipY = -0.38f * _scale;

        float tipY;
        float tremorX = 0.0f;
        float tremorZ = 0.0f;

        if (t < PlungeStart)
        {
            float hoverBob = Mathf.Sin(t * 9.0f) * 0.08f * _scale;
            tipY = hoverTipY + hoverBob;
        }
        else if (t < EmbedTime)
        {
            float u = VfxKit.Clamp01((t - PlungeStart) / (EmbedTime - PlungeStart));
            float plungeU = u * u; // EaseInQuad
            tipY = Mathf.Lerp(hoverTipY, embedTipY, plungeU);
        }
        else
        {
            tipY = embedTipY;
            float ringOut = Mathf.Exp(-(t - EmbedTime) * 14.0f);
            tremorX = Mathf.Sin(t * 65.0f) * 0.04f * ringOut;
            tremorZ = Mathf.Cos(t * 58.0f) * 0.04f * ringOut;
        }

        Vector3 tipPos = Context.TargetPos + new Vector3(tremorX, tipY, tremorZ);
        Vector3 hiltPos = tipPos + Vector3.Up * swordLen;
        Basis swordBasis = TransformFromDirection(Vector3.Zero, Vector3.Down, appear).Basis
            .Rotated(Vector3.Up, Mathf.DegToRad(-45.0f));
        _holySword.Transform = new Transform3D(swordBasis, hiltPos);

        if (_holySwordMat is ShaderMaterial sm)
        {
            float impactFlash = t >= EmbedTime ? VfxKit.Bell(t - EmbedTime, 0.03f, 0.18f) : 0.0f;
            sm.SetShaderParameter("emission_strength", 2.2f + impactFlash * 2.4f);
            sm.SetShaderParameter("alpha_val", 0.94f * alphaFade);
            sm.SetShaderParameter("dissolve", dissolve);
        }
    }

    private void UpdateCrystalSpires(float t)
    {
        float dissolve = VfxKit.SmoothStep(1.50f, 2.08f, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);

        for (int i = 0; i < CrystalSpireCount; i++)
        {
            float spireStart = EmbedTime + i * 0.02f;
            MeshInstance3D spire = _spires[i];
            if (t < spireStart || alphaFade <= 0.01f)
            {
                spire.Visible = false;
                continue;
            }

            spire.Visible = true;
            float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - spireStart) / 0.20f));
            Vector3 origin = _spireOrigins[i] - _spireDirs[i] * (0.18f * _scale);
            spire.Transform = TransformFromDirection(origin, _spireDirs[i], eruptU);

            if (_spireMats[i] is ShaderMaterial sm)
            {
                float impactFlash = VfxKit.Bell(t - ImpactTime, 0.03f, 0.18f);
                sm.SetShaderParameter("emission_strength", 1.85f + impactFlash * 1.8f);
                sm.SetShaderParameter("alpha_val", 0.90f * alphaFade);
                sm.SetShaderParameter("dissolve", dissolve);
            }
        }
    }

    private void UpdateCrisscrossSlashes(float t)
    {
        UpdateSingleSlash(_slashA, t, EmbedTime, 0.26f, 0.72f);
        UpdateSingleSlash(_slashB, t, EmbedTime + 0.06f, 0.26f, -0.72f);
    }

    private void UpdateSingleSlash(MeshInstance3D? slash, float t, float startTime, float sweepDur, float rollRad)
    {
        if (slash is null)
        {
            return;
        }

        float endTime = startTime + sweepDur + 0.22f;
        if (t < startTime || t > endTime)
        {
            slash.Visible = false;
            return;
        }

        slash.Visible = true;
        float progress = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - startTime) / sweepDur));
        float alpha = 1.0f - VfxKit.SmoothStep(startTime + sweepDur * 0.55f, endTime, t);

        Basis baseBasis = new(_perp, Vector3.Up, -_forward);
        slash.Transform = new Transform3D(
            baseBasis.Rotated(_forward, rollRad).Rotated(_perp, 0.18f),
            Context.TargetPos + Vector3.Up * (0.95f * _scale));

        VfxPrimitives.SetShaderParam(slash, "progress", progress);
        VfxPrimitives.SetShaderParam(slash, "alpha_scale", alpha);
    }

    private void UpdateLightningBolts(float t)
    {
        for (int b = 0; b < BoltCount; b++)
        {
            MeshInstance3D bolt = _bolts[b];
            float boltStart = EmbedTime + b * 0.09f;
            float boltDur = 0.44f;

            if (t < boltStart || t > boltStart + boltDur)
            {
                bolt.Visible = false;
                continue;
            }

            bolt.Visible = true;
            float age = t - boltStart;
            float env = VfxKit.Bell(age, 0.03f, 0.16f);
            float flicker = 0.65f + 0.35f * VfxKit.Flicker(t + b * 1.7f, 28.0f);
            int stepSeed = Mathf.FloorToInt(t * 24.0f) + b * 97;

            Vector3 ground = _boltTargets[b];
            Vector3 sky = ground + Vector3.Up * (3.4f * _scale) + _perp * ((b - 1) * 0.7f * _scale);

            for (int s = 0; s < BoltSegments; s++)
            {
                float frac = s / (float)(BoltSegments - 1);
                float endPin = Mathf.Sin(Mathf.Pi * frac);
                float jx = (VfxKit.Hash(stepSeed, s, 11) - 0.5f) * 1.15f * _scale * endPin;
                float jz = (VfxKit.Hash(stepSeed, s, 29) - 0.5f) * 1.15f * _scale * endPin;
                _boltPoints[s] = sky.Lerp(ground, frac) + new Vector3(jx, 0.0f, jz);
            }

            float alpha = env * flicker;
            VfxPrimitives.SetShaderParam(bolt, "alpha_scale", alpha);
            VfxPrimitives.UpdateRibbon(bolt, _boltPoints, 0.24f * _scale * env, 0.14f * _scale * env);
        }
    }

    private void UpdateShockRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_shockRing is not null)
            {
                _shockRing.Visible = false;
            }
            for (int i = 0; i < _aoeRings.Count; i++)
            {
                _aoeRings[i].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
        float alpha = 1.0f - VfxKit.EaseOutCubic(u);
        float primaryScale = Mathf.Lerp(0.35f, 3.4f * _scale, VfxKit.EaseOutCubic(u));

        if (_shockRing is not null)
        {
            _shockRing.Visible = u < 0.99f;
            _shockRing.Scale = new Vector3(primaryScale, 1.0f, primaryScale);
            if (_shockRing.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, alpha);
                std.EmissionEnergyMultiplier = 2.6f * alpha;
            }
        }

        float aoeScale = Mathf.Lerp(0.30f, 1.80f * _scale, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(aoeScale, 1.0f, aoeScale);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(_goldPalette.Primary.R, _goldPalette.Primary.G, _goldPalette.Primary.B, alpha * 0.85f);
            }
        }
    }

    private void UpdateDissolveSparks(float t)
    {
        if (t >= 1.48f && !_sparksSpawned)
        {
            _sparksSpawned = true;
            _risingSparks = VfxPrimitives.CreateContinuousParticles(
                count: 26,
                lifetime: 0.58f,
                speedMin: 1.4f * _scale,
                speedMax: 3.4f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: _goldPalette.Core,
                endColor: _goldPalette.Secondary,
                gravity: new Vector3(0.0f, 2.8f, 0.0f),
                direction: Vector3.Up,
                spread: 38.0f,
                starSprite: true,
                additive: true);
            _risingSparks.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
            AddChild(_risingSparks);
        }

        if (_risingSparks is not null)
        {
            _risingSparks.Emitting = t < 1.92f;
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < PlungeStart)
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (HaloHeight * 0.85f * _scale);
            _dynamicLight.LightColor = _goldPalette.LightColor;
            _dynamicLight.LightEnergy = Mathf.Lerp(0.8f, 3.4f, VfxKit.Clamp01(t / PlungeStart));
        }
        else if (t < EmbedTime)
        {
            float raw = VfxKit.Clamp01((t - PlungeStart) / (EmbedTime - PlungeStart));
            float u = raw * raw; // EaseInQuad
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (Mathf.Lerp(HaloHeight * 0.85f, 0.9f, u) * _scale);
            _dynamicLight.LightEnergy = 4.0f;
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
            _dynamicLight.LightColor = _boltPalette.Core;
            float flicker = 0.80f + 0.20f * VfxKit.Flicker(t, 22.0f);
            _dynamicLight.LightEnergy = 3.2f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.34f) * flicker;
        }
    }

    private static Transform3D TransformFromDirection(Vector3 origin, Vector3 direction, float scale)
    {
        Vector3 up = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(up.Dot(Vector3.Forward)) > 0.94f ? Vector3.Right : Vector3.Forward;
        Vector3 right = up.Cross(refVec).Normalized();
        Vector3 forward = right.Cross(up).Normalized();
        return new Transform3D(new Basis(right * scale, up * scale, forward * scale), origin);
    }
}
