using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for Abyssal Rift:
/// large swirling abyssal void vortex (patternType 5, radius 2.3) and inverted 5-point pentagram seal,
/// 8 writhing spectral shadow-violet ribbon tendrils erupting around GetImpactPoints(),
/// central dark void cylinder, swirling purple-crimson soul sparks, eerie magenta light,
/// and a snap-shut seal slam with a final compression ring.
/// </summary>
[VfxSpell("abyssal_rift")]
public partial class AbyssalRiftVfx : VfxBaseEffect
{
    private const int TendrilCount = 8;
    private const int TendrilSamples = 16;

    private sealed class TendrilSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 RootPos { get; init; }
        public required Vector3 OutwardDir { get; init; }
        public required Vector3 TangentDir { get; init; }
        public required float MaxHeight { get; init; }
        public required float Delay { get; init; }
        public required float Phase { get; init; }
        public required float WaveFreq { get; init; }
        public required float SpiralTwist { get; init; }
    }

    private readonly List<TendrilSpec> _tendrils = new();
    private readonly List<MeshInstance3D> _subRiftMarks = new();
    private readonly Vector3[] _tendrilBuffer = new Vector3[TendrilSamples];

    private float _scale;
    private VfxPalette _voidPalette;
    private VfxPalette _pentagramPalette;
    private VfxPalette _tendrilPalette;

    private MeshInstance3D? _voidVortexMark;
    private MeshInstance3D? _invertedPentagram;
    private MeshInstance3D? _groundTearCore;
    private StandardMaterial3D? _groundTearCoreMat;
    private MeshInstance3D? _groundTearRim;
    private StandardMaterial3D? _groundTearRimMat;
    private MeshInstance3D? _voidCylinderOuter;
    private MeshInstance3D? _voidCylinderDarkCore;
    private StandardMaterial3D? _voidDarkCoreMat;
    private MeshInstance3D? _compressionRing;
    private MeshInstance3D? _slamSnapRing;

    private CpuParticles3D? _soulSparks;
    private CpuParticles3D? _abyssMist;
    private OmniLight3D? _magentaLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        _voidPalette = new VfxPalette(
            Core: new Color(0.82f, 0.42f, 1.00f, 1.0f),
            Primary: new Color(0.56f, 0.12f, 0.92f, 1.0f),
            Secondary: new Color(0.24f, 0.03f, 0.46f, 1.0f),
            DarkAccent: new Color(0.03f, 0.01f, 0.06f, 1.0f),
            LightColor: new Color(0.76f, 0.26f, 0.98f, 1.0f));

        _pentagramPalette = new VfxPalette(
            Core: new Color(1.00f, 0.76f, 0.94f, 1.0f),
            Primary: new Color(0.94f, 0.14f, 0.48f, 1.0f),
            Secondary: new Color(0.44f, 0.04f, 0.38f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.98f, 0.24f, 0.62f, 1.0f));

        _tendrilPalette = new VfxPalette(
            Core: new Color(0.94f, 0.68f, 1.00f, 1.0f),
            Primary: new Color(0.58f, 0.14f, 0.94f, 1.0f),
            Secondary: new Color(0.24f, 0.03f, 0.44f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.78f, 0.28f, 1.00f, 1.0f));

        // Phase 1: Large swirling abyssal void vortex (patternType 5, radius 2.3) + inverted pentagram
        _voidVortexMark = VfxPrimitives.CreateGroundMark(2.3f * _scale, _voidPalette, patternType: 5, emission: 2.35f);
        _voidVortexMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_voidVortexMark);

        _invertedPentagram = VfxPrimitives.CreateRuneSeal(2.15f * _scale, _pentagramPalette, starPoints: 5, spinSpeed: -0.75f, emission: 2.8f);
        _invertedPentagram.Position = Context.TargetPos + new Vector3(0.0f, 0.065f, 0.0f);
        _invertedPentagram.Rotation = new Vector3(0.0f, Mathf.Pi, 0.0f);
        AddChild(_invertedPentagram);

        // Elongated jagged dark void ground tear right across TargetPos with glowing violet rim
        ArrayMesh tearMesh = VfxPrimitives.CreateRockMesh(1.0f * _scale, seed: 41);
        _groundTearRimMat = VfxPrimitives.CreateEmissiveMaterial(_voidPalette.Primary, 2.0f, additive: false, unshaded: true);
        _groundTearRimMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _groundTearRim = new MeshInstance3D
        {
            Mesh = tearMesh,
            MaterialOverride = _groundTearRimMat,
            Position = Context.TargetPos + new Vector3(0.0f, 0.056f, 0.0f),
            Rotation = new Vector3(0.0f, 0.42f, 0.0f),
            Scale = new Vector3(2.45f, 0.025f, 0.68f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_groundTearRim);

        _groundTearCoreMat = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.02f, 0.01f, 0.04f), _voidPalette.Primary);
        _groundTearCoreMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _groundTearCore = new MeshInstance3D
        {
            Mesh = tearMesh,
            MaterialOverride = _groundTearCoreMat,
            Position = Context.TargetPos + new Vector3(0.0f, 0.068f, 0.0f),
            Rotation = new Vector3(0.0f, 0.42f, 0.0f),
            Scale = new Vector3(2.20f, 0.03f, 0.50f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_groundTearCore);

        SetupSubRiftsAndTendrils();

        // Central pitch-black obsidian void cylinder + crisp violet void-fire outer sheath
        _voidCylinderOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.74f * _scale,
            bottomRadius: 0.86f * _scale,
            height: 3.4f * _scale,
            _voidPalette,
            emission: 1.7f,
            scroll: new Vector2(1.4f, -2.5f));
        _voidCylinderOuter.Position = Context.TargetPos + Vector3.Up * (1.7f * _scale);
        _voidCylinderOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_voidCylinderOuter, "fresnel_power", 3.6f);
        AddChild(_voidCylinderOuter);

        _voidDarkCoreMat = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.03f, 0.01f, 0.06f), _voidPalette.Primary);
        _voidDarkCoreMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _voidCylinderDarkCore = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.55f * _scale,
                BottomRadius = 0.55f * _scale,
                Height = 3.1f * _scale,
                RadialSegments = 20,
                Rings = 2,
                CapTop = false,
                CapBottom = false
            },
            MaterialOverride = _voidDarkCoreMat,
            Position = Context.TargetPos + Vector3.Up * (1.55f * _scale),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_voidCylinderDarkCore);

        // Phase 3 final compression & snap-shut rings
        _compressionRing = VfxPrimitives.CreateShockRing(0.55f * _scale, 0.92f * _scale, _pentagramPalette, emission: 3.4f);
        _compressionRing.Position = Context.TargetPos + new Vector3(0.0f, 0.085f, 0.0f);
        _compressionRing.Visible = false;
        AddChild(_compressionRing);

        _slamSnapRing = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.48f * _scale, _voidPalette, emission: 3.2f);
        _slamSnapRing.Position = Context.TargetPos + new Vector3(0.0f, 0.095f, 0.0f);
        _slamSnapRing.Visible = false;
        AddChild(_slamSnapRing);

        // Swirling purple-crimson soul sparks + eerie abyss mist
        _soulSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.78f,
            speedMin: 1.6f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: _pentagramPalette.Core,
            endColor: _voidPalette.Primary,
            gravity: new Vector3(0.0f, 2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 58.0f,
            starSprite: true,
            additive: true);
        _soulSparks.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        _soulSparks.Emitting = false;
        AddChild(_soulSparks);

        _abyssMist = VfxPrimitives.CreateContinuousParticles(
            count: 20,
            lifetime: 0.85f,
            speedMin: 0.5f * _scale,
            speedMax: 1.6f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(_voidPalette.DarkAccent.R, _voidPalette.DarkAccent.G, _voidPalette.DarkAccent.B, 0.74f),
            endColor: new Color(0.32f, 0.04f, 0.44f, 0.0f),
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_abyssMist);
        _abyssMist.Position = Context.TargetPos + Vector3.Up * (0.18f * _scale);
        _abyssMist.Emitting = false;
        AddChild(_abyssMist);

        _magentaLight = VfxPrimitives.CreateDynamicLight(_voidPalette.LightColor, energy: 0.0f, range: 8.2f * _scale);
        _magentaLight.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        AddChild(_magentaLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.30f, -2.0f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int burstOrigins = Mathf.Min(points.Count, 4);
        for (int i = 0; i < burstOrigins; i++)
        {
            CpuParticles3D soulBurst = VfxPrimitives.CreateParticleBurst(
                count: i == 0 ? 32 : 16,
                lifetime: 0.76f,
                speedMin: 2.2f * _scale,
                speedMax: 5.6f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.21f * _scale,
                startColor: _pentagramPalette.Core,
                endColor: _pentagramPalette.Primary,
                gravity: new Vector3(0.0f, 1.8f, 0.0f),
                spread: 105.0f,
                starSprite: true,
                additive: true);
            soulBurst.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(soulBurst);
        }

        CpuParticles3D darkEruption = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.85f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.62f * _scale,
            startColor: new Color(_voidPalette.DarkAccent.R, _voidPalette.DarkAccent.G, _voidPalette.DarkAccent.B, 0.84f),
            endColor: new Color(0.28f, 0.03f, 0.38f, 0.0f),
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            spread: 120.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(darkEruption);
        darkEruption.Position = Context.TargetPos + Vector3.Up * (0.28f * _scale);
        AddChild(darkEruption);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateFloorRifts(t);
        UpdateVoidCylinder(t);
        UpdateTendrils(t);
        UpdateCompressionRings(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupSubRiftsAndTendrils()
    {
        _tendrils.Clear();
        _subRiftMarks.Clear();

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && i < 6; i++)
        {
            Vector3 p = impactPoints[i];
            if (p.DistanceSquaredTo(Context.TargetPos) > 0.12f)
            {
                MeshInstance3D subMark = VfxPrimitives.CreateGroundMark(0.85f * _scale, _voidPalette, patternType: 5, emission: 2.0f);
                subMark.Position = p + new Vector3(0.0f, 0.048f, 0.0f);
                subMark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 13, 5) * Mathf.Tau, 0.0f);
                AddChild(subMark);
                _subRiftMarks.Add(subMark);
            }
        }

        for (int i = 0; i < TendrilCount; i++)
        {
            Vector3 anchor = impactPoints[i % impactPoints.Count];
            float angle = (i / (float)TendrilCount) * Mathf.Tau + (VfxKit.Hash(i, 31, 7) - 0.5f) * 0.35f;
            float radialOffset = anchor.DistanceSquaredTo(Context.TargetPos) > 0.12f
                ? (0.28f + 0.35f * VfxKit.Hash(i, 17, 3)) * _scale
                : (0.72f + 0.92f * VfxKit.Hash(i, 19, 11)) * _scale;

            Vector3 outward = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)).Normalized();
            Vector3 tangent = new Vector3(-outward.Z, 0.0f, outward.X);
            Vector3 rootPos = anchor + outward * radialOffset + new Vector3(0.0f, 0.04f, 0.0f);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_tendrilPalette, emission: 3.1f, jitterAmp: 0.09f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.0f);
            AddChild(ribbon);

            _tendrils.Add(new TendrilSpec
            {
                Node = ribbon,
                RootPos = rootPos,
                OutwardDir = outward,
                TangentDir = tangent,
                MaxHeight = (2.35f + 1.05f * VfxKit.Hash(i, 43, 9)) * _scale,
                Delay = (i % 4) * 0.055f,
                Phase = VfxKit.Hash(i, 59, 23) * Mathf.Tau,
                WaveFreq = 5.4f + 1.8f * VfxKit.Hash(i, 71, 5),
                SpiralTwist = (i % 2 == 0 ? 1.0f : -1.0f) * (0.55f + 0.35f * VfxKit.Hash(i, 83, 13))
            });
        }
    }

    private void UpdateFloorRifts(float t)
    {
        float openProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f));
        float closeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.75f) / 0.45f));
        float scaleFactor = Mathf.Lerp(0.35f, 1.0f, openProg) * (1.0f - 0.88f * closeU);
        float fade = 1.0f - VfxKit.SmoothStep(1.92f, 2.26f, t);

        if (_voidVortexMark is not null)
        {
            _voidVortexMark.Visible = fade > 0.01f;
            _voidVortexMark.Scale = Vector3.One * Mathf.Max(0.05f, scaleFactor);
            _voidVortexMark.Rotation = new Vector3(0.0f, -t * 0.45f, 0.0f);
            VfxPrimitives.SetShaderParam(_voidVortexMark, "progress", openProg);
            VfxPrimitives.SetShaderParam(_voidVortexMark, "fade", fade);
        }

        if (_invertedPentagram is not null)
        {
            float sealReveal = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.06f) / 0.52f));
            float sealAlpha = sealReveal * fade;
            _invertedPentagram.Visible = sealAlpha > 0.01f;
            _invertedPentagram.Scale = Vector3.One * Mathf.Max(0.05f, scaleFactor);
            _invertedPentagram.Rotation = new Vector3(0.0f, Mathf.Pi - t * 0.32f, 0.0f);

            Color primary = new(
                _pentagramPalette.Primary.R,
                _pentagramPalette.Primary.G,
                _pentagramPalette.Primary.B,
                sealAlpha);
            VfxPrimitives.SetShaderParam(_invertedPentagram, "progress", sealReveal);
            VfxPrimitives.SetShaderParam(_invertedPentagram, "primary_color", primary);
            VfxPrimitives.SetShaderParam(_invertedPentagram, "emission_strength", 2.8f * sealAlpha);
        }

        if (_groundTearRim is not null && _groundTearRimMat is not null)
        {
            float tearLen = Mathf.Lerp(0.25f, 1.0f, openProg) * (1.0f - 0.88f * closeU);
            float tearWid = Mathf.Lerp(0.15f, 1.0f, openProg) * (1.0f - 0.92f * closeU);
            float rimPulse = 1.0f + 0.45f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f);

            _groundTearRim.Visible = fade > 0.01f;
            _groundTearRim.Scale = new Vector3(2.45f * tearLen, 0.025f, 0.68f * tearWid);
            _groundTearRimMat.AlbedoColor = new Color(
                _voidPalette.Primary.R,
                _voidPalette.Primary.G,
                _voidPalette.Primary.B,
                fade * 0.92f);
            _groundTearRimMat.EmissionEnergyMultiplier = 2.0f * rimPulse * fade;
        }

        if (_groundTearCore is not null && _groundTearCoreMat is not null)
        {
            float tearLen = Mathf.Lerp(0.20f, 1.0f, openProg) * (1.0f - 0.88f * closeU);
            float tearWid = Mathf.Lerp(0.12f, 1.0f, openProg) * (1.0f - 0.92f * closeU);

            _groundTearCore.Visible = fade > 0.01f;
            _groundTearCore.Scale = new Vector3(2.20f * tearLen, 0.03f, 0.50f * tearWid);
            _groundTearCoreMat.AlbedoColor = new Color(0.02f, 0.01f, 0.04f, 0.96f * fade);
        }

        for (int i = 0; i < _subRiftMarks.Count; i++)
        {
            MeshInstance3D sub = _subRiftMarks[i];
            sub.Visible = fade > 0.01f;
            sub.Scale = Vector3.One * Mathf.Max(0.05f, scaleFactor);
            VfxPrimitives.SetShaderParam(sub, "progress", openProg);
            VfxPrimitives.SetShaderParam(sub, "fade", fade);
        }
    }

    private void UpdateVoidCylinder(float t)
    {
        if (t < 0.58f || t > 2.08f)
        {
            if (_voidCylinderOuter is not null) _voidCylinderOuter.Visible = false;
            if (_voidCylinderDarkCore is not null) _voidCylinderDarkCore.Visible = false;
            return;
        }

        float emerge = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.58f) / 0.32f));
        float retract = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.68f) / 0.38f));
        float heightScale = Mathf.Clamp(emerge, 0.05f, 1.15f) * (1.0f - retract);
        float alpha = VfxKit.Clamp01(VfxKit.SmoothStep(0.58f, 0.72f, t) * (1.0f - retract));
        bool visible = heightScale > 0.02f && alpha > 0.01f;

        if (_voidCylinderOuter is not null)
        {
            _voidCylinderOuter.Visible = visible;
            _voidCylinderOuter.Position = Context.TargetPos + Vector3.Up * (1.7f * _scale * heightScale);
            _voidCylinderOuter.Scale = new Vector3(1.0f - 0.35f * retract, heightScale, 1.0f - 0.35f * retract);
            _voidCylinderOuter.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_voidCylinderOuter, "alpha_scale", alpha * 0.9f);
            VfxPrimitives.SetShaderParam(_voidCylinderOuter, "dissolve", retract * 0.75f);
        }

        if (_voidCylinderDarkCore is not null && _voidDarkCoreMat is not null)
        {
            _voidCylinderDarkCore.Visible = visible;
            _voidCylinderDarkCore.Position = Context.TargetPos + Vector3.Up * (1.55f * _scale * heightScale);
            _voidCylinderDarkCore.Scale = new Vector3(1.0f - 0.45f * retract, heightScale, 1.0f - 0.45f * retract);
            _voidDarkCoreMat.AlbedoColor = new Color(0.03f, 0.01f, 0.06f, alpha * 0.96f);
        }
    }

    private void UpdateTendrils(float t)
    {
        for (int i = 0; i < _tendrils.Count; i++)
        {
            TendrilSpec spec = _tendrils[i];
            float startT = 0.60f + spec.Delay;
            if (t <= startT || t >= 2.08f)
            {
                spec.Node.Visible = false;
                continue;
            }

            float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - startT) / 0.32f));
            float snapBackU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.70f) / 0.34f));
            float heightFactor = Mathf.Max(0.0f, eruptU * (1.0f - snapBackU));

            if (heightFactor <= 0.03f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float currentHeight = spec.MaxHeight * heightFactor;

            for (int s = 0; s < TendrilSamples; s++)
            {
                float u = s / (float)(TendrilSamples - 1);
                float whipAmp = (0.18f + 0.34f * u) * _scale * (1.0f - 0.55f * snapBackU);
                float wave1 = Mathf.Sin(u * spec.WaveFreq - t * 8.2f + spec.Phase);
                float wave2 = Mathf.Cos(u * (spec.WaveFreq * 0.72f) - t * 6.4f + spec.Phase * 1.7f);

                // Curve inward slightly around the central void cylinder while writhing
                Vector3 toCenter = (Context.TargetPos - spec.RootPos);
                toCenter.Y = 0.0f;
                Vector3 inward = toCenter.LengthSquared() > 1e-4f ? toCenter.Normalized() : -spec.OutwardDir;

                float inwardPull = Mathf.Sin(u * Mathf.Pi * 0.85f) * 0.35f * _scale;
                Vector3 pos = spec.RootPos
                    + Vector3.Up * (u * currentHeight)
                    + inward * inwardPull
                    + spec.OutwardDir * (wave1 * whipAmp * 0.75f)
                    + spec.TangentDir * ((wave2 + u * spec.SpiralTwist) * whipAmp);

                _tendrilBuffer[s] = pos;
            }

            float fade = VfxKit.Clamp01((t - startT) / 0.10f) * (1.0f - VfxKit.SmoothStep(1.88f, 2.06f, t));
            VfxPrimitives.UpdateRibbon(spec.Node, _tendrilBuffer, 0.24f * _scale * fade, 0.03f * _scale);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", fade);
            VfxPrimitives.SetShaderParam(spec.Node, "emission_strength", 3.1f + 0.7f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f));
        }
    }

    private void UpdateCompressionRings(float t)
    {
        // Inward compression ring as the rift snaps shut (1.92..2.22)
        if (_compressionRing is not null)
        {
            if (t < 1.92f || t > 2.22f)
            {
                _compressionRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 1.92f) / 0.30f);
                float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f);
                float s = Mathf.Lerp(2.75f, 0.20f, VfxKit.EaseInCubic(u));
                _compressionRing.Visible = alpha > 0.01f;
                _compressionRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_compressionRing, _pentagramPalette.Core, alpha, 3.4f);
            }
        }

        // Final seal-slam snap ring right as the rift closes (2.16..2.35)
        if (_slamSnapRing is not null)
        {
            if (t < 2.16f)
            {
                _slamSnapRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 2.16f) / 0.19f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.25f, 1.65f, VfxKit.EaseOutCubic(u));
                _slamSnapRing.Visible = u < 0.98f;
                _slamSnapRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_slamSnapRing, _voidPalette.Core, alpha, 3.2f);
            }
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_soulSparks is not null)
        {
            _soulSparks.Emitting = t >= 0.58f && t <= 1.78f;
        }

        if (_abyssMist is not null)
        {
            _abyssMist.Emitting = t >= 0.12f && t <= 1.85f;
        }

        if (_magentaLight is not null)
        {
            float riftOpen = VfxKit.SmoothStep(0.0f, 0.55f, t) * 2.2f;
            float eruption = VfxKit.Span(t, 0.58f, 1.75f, soft: 0.20f) * 3.0f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f) * 3.4f;
            float snapFlash = VfxKit.Bell(t - 2.16f, 0.02f, 0.12f) * 2.6f;
            float closeFade = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);

            _magentaLight.LightEnergy = (riftOpen + eruption + impactSpike) * closeFade + snapFlash;
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, VfxKit.Clamp01(alpha));
            std.EmissionEnergyMultiplier = baseEmission * VfxKit.Clamp01(alpha);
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
