using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach — Ulquiorra Cifer's Cero Oscuras VFX:
/// Phase 1 condenses a pitch-black core sphere rimmed by a blazing neon-emerald HDR corona in front of
/// the caster as 6 jagged neon-green lightning ribbons pull inward;
/// Phase 2 blasts a colossal pitch-black inner cylinder wrapped in a blazing neon-emerald outer plasma
/// cylinder and 3 helical lightning ribbons straight through the target and across the line, triggering
/// muzzle recoil rings and a massive black-emerald detonation dome + scorch crater at TargetPos;
/// Phase 3 snaps the beam razor-thin and dissolves it into lingering neon-emerald wisps.
/// </summary>
[VfxSpell("cero_oscuras")]
public partial class CeroOscurasVfx : VfxBaseEffect
{
    private const int InwardRibbonCount = 6;
    private const int InwardSamples = 14;
    private const int HelixRibbonCount = 3;
    private const int HelixSamples = 22;
    private const float FireStartTime = 0.78f;

    private static readonly VfxPalette ObsidianCorePalette = new(
        Core: new Color(0.01f, 0.035f, 0.018f, 1.0f),
        Primary: new Color(0.01f, 0.02f, 0.014f, 1.0f),
        Secondary: new Color(0.005f, 0.01f, 0.008f, 1.0f),
        DarkAccent: new Color(0.005f, 0.015f, 0.01f, 1.0f),
        LightColor: new Color(0.12f, 0.95f, 0.42f, 1.0f));

    private static readonly VfxPalette NeonEmeraldPalette = new(
        Core: new Color(0.20f, 1.00f, 0.50f, 1.0f),
        Primary: new Color(0.06f, 1.00f, 0.44f, 1.0f),
        Secondary: new Color(0.02f, 0.54f, 0.22f, 1.0f),
        DarkAccent: new Color(0.01f, 0.04f, 0.02f, 1.0f),
        LightColor: new Color(0.18f, 1.00f, 0.52f, 1.0f));

    private sealed class InwardLightningSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 Ctrl1 { get; init; }
        public required Vector3 Ctrl2 { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private readonly List<InwardLightningSpec> _inwardRibbons = new();
    private readonly List<MeshInstance3D> _helixRibbons = new();
    private readonly List<MeshInstance3D> _aoeImpactRings = new();
    private readonly Vector3[] _inwardBuffer = new Vector3[InwardSamples];
    private readonly Vector3[] _helixBuffer = new Vector3[HelixSamples];

    private float _scale;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _upOrtho;
    private float _beamLength;
    private Vector3 _muzzlePos;
    private bool _muzzleFireTriggered;

    private MeshInstance3D? _chargeBlackCore;
    private StandardMaterial3D? _chargeCoreMat;
    private MeshInstance3D? _chargeEmeraldCorona;

    private MeshInstance3D? _beamBlackCore;
    private StandardMaterial3D? _beamCoreMat;
    private MeshInstance3D? _beamEmeraldOuter;
    private MeshInstance3D? _muzzleRingA;
    private MeshInstance3D? _muzzleRingB;

    private MeshInstance3D? _detonationBlackDome;
    private StandardMaterial3D? _detonationBlackMat;
    private MeshInstance3D? _detonationEmeraldDome;
    private MeshInstance3D? _scorchCrater;
    private MeshInstance3D? _targetShockRing;
    private CpuParticles3D? _targetEmeraldSparks;
    private CpuParticles3D? _lingeringWisps;
    private OmniLight3D? _ceroLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.88f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _muzzleFireTriggered = false;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist > 0.08f ? flatDelta / dist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);
        _upOrtho = _right.Cross(_forward).Normalized();

        _muzzlePos = Context.CasterPos + _forward * (0.68f * _scale) + Vector3.Up * (1.15f * _scale);
        _beamLength = Mathf.Max(0.8f * _scale, dist + 0.5f * _scale);

        SetupPhase1CondenseOrb();
        SetupPhase2CeroBeam();
        SetupPhase3DetonationAndWisps();

        _ceroLight = VfxPrimitives.CreateDynamicLight(
            NeonEmeraldPalette.LightColor,
            energy: 0.0f,
            range: 10.5f * _scale);
        _ceroLight.Position = _muzzlePos;
        AddChild(_ceroLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.52f, 0.40f, -3.2f);

        CpuParticles3D emeraldBurst = VfxPrimitives.CreateParticleBurst(
            count: 58,
            lifetime: 0.76f,
            speedMin: 3.0f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: NeonEmeraldPalette.Core,
            endColor: NeonEmeraldPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        emeraldBurst.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(emeraldBurst);

        CpuParticles3D obsidianBlastSmoke = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.88f,
            speedMin: 1.6f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(0.01f, 0.03f, 0.015f, 0.90f),
            endColor: new Color(0.02f, 0.42f, 0.16f, 0.0f),
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(obsidianBlastSmoke);
        obsidianBlastSmoke.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(obsidianBlastSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_muzzleFireTriggered && t >= FireStartTime)
        {
            _muzzleFireTriggered = true;
            SpawnMuzzleBlastSparks();
        }

        UpdatePhase1CondenseOrb(t);
        UpdatePhase2CeroBeam(t);
        UpdatePhase3DetonationAndWisps(t);
        UpdateLight(t);
    }

    private void SetupPhase1CondenseOrb()
    {
        _chargeCoreMat = VfxPrimitives.CreateDarkCoreMaterial(
            ObsidianCorePalette.Core,
            NeonEmeraldPalette.Primary,
            alpha: 0.98f);
        _chargeCoreMat.RenderPriority = 2;

        _chargeBlackCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.44f * _scale,
                Height = 0.88f * _scale,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _chargeCoreMat,
            Position = _muzzlePos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_chargeBlackCore);

        _chargeEmeraldCorona = VfxPrimitives.CreateEnergySphere(
            radius: 0.58f * _scale,
            palette: NeonEmeraldPalette,
            emission: 2.0f,
            displaceAmp: 0.07f * _scale);
        _chargeEmeraldCorona.Position = _muzzlePos;
        VfxPrimitives.SetShaderParam(_chargeEmeraldCorona, "fresnel_power", 1.7f);
        VfxPrimitives.SetShaderParam(_chargeEmeraldCorona, "hollow_center", 0.85f);
        VfxPrimitives.SetShaderParam(_chargeEmeraldCorona, "scroll_speed", new Vector2(1.1f, -2.8f));
        if (_chargeEmeraldCorona.MaterialOverride is Material chargeCoronaMat)
        {
            chargeCoronaMat.RenderPriority = 1;
        }
        AddChild(_chargeEmeraldCorona);

        _inwardRibbons.Clear();
        for (int i = 0; i < InwardRibbonCount; i++)
        {
            float angle = (i / (float)InwardRibbonCount) * Mathf.Tau + 0.35f;
            float r = (2.15f + 0.42f * VfxKit.Hash(i, 19, 3)) * _scale;
            float yOff = (0.25f + 1.65f * VfxKit.Hash(i, 37, 7)) * _scale;

            Vector3 startPos = _muzzlePos + _right * (Mathf.Cos(angle) * r)
                + _forward * (Mathf.Sin(angle) * r * 0.65f)
                + Vector3.Up * (yOff - 0.85f * _scale);

            Vector3 ctrl1 = startPos.Lerp(_muzzlePos, 0.38f) + _right * (Mathf.Sin(angle * 2.0f) * 0.55f * _scale);
            Vector3 ctrl2 = startPos.Lerp(_muzzlePos, 0.72f) + Vector3.Up * ((i % 2 == 0 ? 0.32f : -0.28f) * _scale);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                NeonEmeraldPalette,
                emission: 4.2f,
                jitterAmp: 0.17f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 6.8f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.28f);
            AddChild(ribbon);

            _inwardRibbons.Add(new InwardLightningSpec
            {
                Node = ribbon,
                StartPos = startPos,
                Ctrl1 = ctrl1,
                Ctrl2 = ctrl2,
                PhaseOffset = i * 0.038f
            });
        }
    }

    private void SetupPhase2CeroBeam()
    {
        _beamCoreMat = VfxPrimitives.CreateDarkCoreMaterial(
            ObsidianCorePalette.Core,
            NeonEmeraldPalette.Primary,
            alpha: 0.98f);
        _beamCoreMat.RenderPriority = 0;
        _beamCoreMat.CullMode = BaseMaterial3D.CullModeEnum.Back;

        _beamBlackCore = new MeshInstance3D
        {
            Mesh = new CapsuleMesh
            {
                Radius = 0.26f * _scale,
                Height = 0.88f * _beamLength,
                RadialSegments = 22,
                Rings = 8
            },
            MaterialOverride = _beamCoreMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_beamBlackCore);

        _beamEmeraldOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.76f * _scale,
            bottomRadius: 0.66f * _scale,
            height: _beamLength,
            palette: NeonEmeraldPalette,
            emission: 2.0f,
            scroll: new Vector2(0.55f, -5.2f));
        VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "fresnel_power", 1.6f);
        VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "hollow_center", 0.78f);
        VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "vertical_fade", 0.05f);
        if (_beamEmeraldOuter.MaterialOverride is Material outerMat)
        {
            outerMat.RenderPriority = 1;
        }
        _beamEmeraldOuter.Visible = false;
        AddChild(_beamEmeraldOuter);

        _helixRibbons.Clear();
        for (int i = 0; i < HelixRibbonCount; i++)
        {
            MeshInstance3D helix = VfxPrimitives.CreateDynamicRibbon(
                NeonEmeraldPalette,
                emission: 4.6f,
                jitterAmp: 0.14f);
            VfxPrimitives.SetShaderParam(helix, "scroll_speed", 7.2f);
            VfxPrimitives.SetShaderParam(helix, "core_width", 0.30f);
            if (helix.MaterialOverride is Material helixMat)
            {
                helixMat.RenderPriority = 2;
            }
            helix.Visible = false;
            AddChild(helix);
            _helixRibbons.Add(helix);
        }

        _muzzleRingA = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.78f * _scale,
            NeonEmeraldPalette,
            emission: 4.0f);
        _muzzleRingA.Visible = false;
        AddChild(_muzzleRingA);

        _muzzleRingB = VfxPrimitives.CreateShockRing(
            0.30f * _scale,
            0.66f * _scale,
            NeonEmeraldPalette,
            emission: 3.4f);
        _muzzleRingB.Visible = false;
        AddChild(_muzzleRingB);
    }

    private void SetupPhase3DetonationAndWisps()
    {
        _detonationBlackMat = VfxPrimitives.CreateDarkCoreMaterial(
            ObsidianCorePalette.Core,
            NeonEmeraldPalette.Primary,
            alpha: 0.96f);
        _detonationBlackMat.RenderPriority = 0;

        _detonationBlackDome = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 1.12f * _scale,
                Height = 2.24f * _scale,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _detonationBlackMat,
            Position = Context.TargetPos + Vector3.Up * (0.45f * _scale),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_detonationBlackDome);

        _detonationEmeraldDome = VfxPrimitives.CreateEnergySphere(
            radius: 1.62f * _scale,
            palette: NeonEmeraldPalette,
            emission: 2.0f,
            displaceAmp: 0.14f * _scale);
        _detonationEmeraldDome.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        VfxPrimitives.SetShaderParam(_detonationEmeraldDome, "fresnel_power", 1.6f);
        VfxPrimitives.SetShaderParam(_detonationEmeraldDome, "hollow_center", 0.78f);
        if (_detonationEmeraldDome.MaterialOverride is Material domeMat)
        {
            domeMat.RenderPriority = 1;
        }
        _detonationEmeraldDome.Visible = false;
        AddChild(_detonationEmeraldDome);

        _scorchCrater = VfxPrimitives.CreateGroundMark(
            radius: 2.45f * _scale,
            palette: NeonEmeraldPalette,
            patternType: 0,
            emission: 1.6f);
        _scorchCrater.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _scorchCrater.Visible = false;
        AddChild(_scorchCrater);

        _targetShockRing = VfxPrimitives.CreateShockRing(
            0.42f * _scale,
            0.96f * _scale,
            NeonEmeraldPalette,
            emission: 2.2f);
        _targetShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.088f, 0.0f);
        _targetShockRing.Visible = false;
        AddChild(_targetShockRing);

        _aoeImpactRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.05f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.26f * _scale,
                0.56f * _scale,
                NeonEmeraldPalette,
                emission: 3.2f);
            ring.Position = pt + new Vector3(0.0f, 0.072f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeImpactRings.Add(ring);
        }

        _targetEmeraldSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.56f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: NeonEmeraldPalette.Core,
            endColor: NeonEmeraldPalette.Secondary,
            gravity: new Vector3(0.0f, -2.0f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: true,
            additive: true);
        _targetEmeraldSparks.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        _targetEmeraldSparks.Emitting = false;
        AddChild(_targetEmeraldSparks);

        _lingeringWisps = VfxPrimitives.CreateContinuousParticles(
            count: 36,
            lifetime: 0.78f,
            speedMin: 0.35f * _scale,
            speedMax: 1.35f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: NeonEmeraldPalette.Primary,
            endColor: new Color(0.02f, 0.25f, 0.10f, 0.0f),
            gravity: new Vector3(0.0f, 1.3f, 0.0f),
            direction: Vector3.Up,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _lingeringWisps.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _lingeringWisps.EmissionBoxExtents = new Vector3(0.55f * _scale, 0.55f * _scale, _beamLength * 0.45f);
        _lingeringWisps.Transform = new Transform3D(
            new Basis(_right, _upOrtho, -_forward),
            _muzzlePos + _forward * (_beamLength * 0.5f));
        _lingeringWisps.Emitting = false;
        AddChild(_lingeringWisps);
    }

    private void UpdatePhase1CondenseOrb(float t)
    {
        if (_chargeBlackCore is not null && _chargeCoreMat is not null && _chargeEmeraldCorona is not null)
        {
            if (t > FireStartTime + 0.10f)
            {
                _chargeBlackCore.Visible = false;
                _chargeEmeraldCorona.Visible = false;
            }
            else
            {
                float growU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.62f));
                float pinchU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - 0.64f) / 0.14f));
                float postFade = 1.0f - VfxKit.Clamp01((t - FireStartTime) / 0.10f);

                float orbScale = Mathf.Lerp(0.18f, 1.08f, growU) * (1.0f - 0.45f * pinchU);
                float alpha = VfxKit.SmoothStep(0.0f, 0.12f, t) * postFade;

                _chargeBlackCore.Visible = alpha > 0.01f;
                _chargeBlackCore.Scale = Vector3.One * Mathf.Max(0.05f, orbScale * 0.96f);
                _chargeCoreMat.AlbedoColor = new Color(
                    ObsidianCorePalette.Core.R,
                    ObsidianCorePalette.Core.G,
                    ObsidianCorePalette.Core.B,
                    alpha);

                _chargeEmeraldCorona.Visible = alpha > 0.01f;
                _chargeEmeraldCorona.Scale = Vector3.One * Mathf.Max(0.05f, orbScale * (1.02f + 0.08f * Mathf.Sin(t * 28.0f)));
                _chargeEmeraldCorona.Rotation = new Vector3(t * 2.1f, t * 3.6f, 0.0f);
                VfxPrimitives.SetShaderParam(_chargeEmeraldCorona, "emission_strength", Mathf.Lerp(1.9f, 2.6f, pinchU));
                VfxPrimitives.SetShaderParam(_chargeEmeraldCorona, "alpha_scale", alpha * 0.95f);
            }
        }

        for (int i = 0; i < _inwardRibbons.Count; i++)
        {
            InwardLightningSpec spec = _inwardRibbons[i];
            if (t >= FireStartTime)
            {
                spec.Node.Visible = false;
                continue;
            }

            float win = VfxKit.Clamp01((t - spec.PhaseOffset) / (0.72f - spec.PhaseOffset));
            if (win <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            float headU = VfxKit.Clamp01(win * 1.32f);
            float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((win - 0.16f) / 0.84f));
            if (headU - tailU < 0.03f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            for (int s = 0; s < InwardSamples; s++)
            {
                float frac = s / (float)(InwardSamples - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                Vector3 pt = VfxKit.BezierCubic(spec.StartPos, spec.Ctrl1, spec.Ctrl2, _muzzlePos, u);
                float jag = Mathf.Sin(u * 18.0f - t * 24.0f + i * 2.1f) * 0.11f * _scale * (1.0f - u);
                pt += _right * jag + Vector3.Up * (jag * 0.65f);
                _inwardBuffer[s] = pt;
            }

            float fade = VfxKit.Span(win, 0.0f, 1.0f, soft: 0.14f);
            VfxPrimitives.UpdateRibbon(spec.Node, _inwardBuffer, 0.05f * _scale, 0.16f * _scale);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", fade);
        }
    }

    private void UpdatePhase2CeroBeam(float t)
    {
        if (t < FireStartTime)
        {
            if (_beamBlackCore is not null) _beamBlackCore.Visible = false;
            if (_beamEmeraldOuter is not null) _beamEmeraldOuter.Visible = false;
            if (_muzzleRingA is not null) _muzzleRingA.Visible = false;
            if (_muzzleRingB is not null) _muzzleRingB.Visible = false;
            for (int i = 0; i < _helixRibbons.Count; i++) _helixRibbons[i].Visible = false;
            return;
        }

        // Fast blast out to full length (0.78 -> 0.88s), sustained roar (0.88 -> 1.70s), snap thin & dissolve (1.70 -> 2.28s)
        float shootU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - FireStartTime) / 0.10f));
        float snapU = t >= 1.70f ? VfxKit.Clamp01((t - 1.70f) / 0.56f) : 0.0f;
        float widthScale = Mathf.Lerp(1.0f, 0.03f, VfxKit.EaseInCubic(snapU));
        float beamAlpha = 1.0f - VfxKit.SmoothStep(1.96f, 2.28f, t);
        float pulse = 0.94f + 0.10f * VfxKit.Flicker(t, 26.0f);

        Basis beamBasis = new(_right, _forward, _upOrtho);
        Vector3 beamCenter = _muzzlePos + _forward * (_beamLength * 0.5f * shootU);

        if (_beamBlackCore is not null && _beamCoreMat is not null)
        {
            _beamBlackCore.Visible = beamAlpha > 0.01f && widthScale > 0.04f;
            _beamBlackCore.Transform = new Transform3D(
                new Basis(beamBasis.X * widthScale, beamBasis.Y * shootU, beamBasis.Z * widthScale),
                beamCenter);
            _beamCoreMat.AlbedoColor = new Color(
                ObsidianCorePalette.Core.R,
                ObsidianCorePalette.Core.G,
                ObsidianCorePalette.Core.B,
                beamAlpha * 0.98f);
        }

        if (_beamEmeraldOuter is not null)
        {
            _beamEmeraldOuter.Visible = beamAlpha > 0.01f && widthScale > 0.04f;
            float outerW = widthScale * pulse;
            _beamEmeraldOuter.Transform = new Transform3D(
                new Basis(beamBasis.X * outerW, beamBasis.Y * shootU, beamBasis.Z * outerW),
                beamCenter);
            VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "alpha_scale", beamAlpha * 0.94f);
            VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "dissolve", snapU * 0.88f);
            VfxPrimitives.SetShaderParam(_beamEmeraldOuter, "emission_strength", Mathf.Lerp(2.0f, 1.2f, snapU));
        }

        for (int i = 0; i < _helixRibbons.Count; i++)
        {
            MeshInstance3D helix = _helixRibbons[i];
            float helixFade = beamAlpha * (1.0f - VfxKit.SmoothStep(1.68f, 2.02f, t));
            if (helixFade <= 0.01f || shootU < 0.08f)
            {
                helix.Visible = false;
                continue;
            }

            helix.Visible = true;
            float phase = (i / (float)HelixRibbonCount) * Mathf.Tau - t * 14.0f;
            float activeLen = _beamLength * shootU;

            for (int s = 0; s < HelixSamples; s++)
            {
                float u = s / (float)(HelixSamples - 1);
                float theta = phase + u * Mathf.Tau * 2.6f;
                float r = (0.78f * _scale) * widthScale * (0.75f + 0.25f * Mathf.Sin(u * Mathf.Pi));
                _helixBuffer[s] = _muzzlePos
                    + _forward * (u * activeLen)
                    + _right * (Mathf.Cos(theta) * r)
                    + _upOrtho * (Mathf.Sin(theta) * r);
            }

            float w = 0.22f * _scale * widthScale;
            VfxPrimitives.UpdateRibbon(helix, _helixBuffer, w, w * 0.45f);
            VfxPrimitives.SetShaderParam(helix, "alpha_scale", helixFade);
        }

        UpdateMuzzleRing(_muzzleRingA, t, FireStartTime, 0.45f, 2.8f, beamBasis);
        UpdateMuzzleRing(_muzzleRingB, t, FireStartTime + 0.08f, 0.42f, 2.3f, beamBasis);
    }

    private void UpdateMuzzleRing(MeshInstance3D? ring, float t, float startTime, float life, float maxScale, Basis beamBasis)
    {
        if (ring is null)
        {
            return;
        }

        float age = t - startTime;
        if (age < 0.0f || age > life)
        {
            ring.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01(age / life);
        float s = Mathf.Lerp(0.45f, maxScale, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        ring.Visible = true;
        // BeamBasis has Y=forward, so XZ lies perpendicular to the beam direction!
        Vector3 pos = _muzzlePos + _forward * (age * 1.4f * _scale);
        ring.Transform = new Transform3D(new Basis(beamBasis.X * s, beamBasis.Y, beamBasis.Z * s), pos);
        ApplyAdditiveRing(ring, NeonEmeraldPalette.Primary, alpha, 4.0f);
    }

    private void UpdatePhase3DetonationAndWisps(float t)
    {
        if (_lingeringWisps is not null)
        {
            _lingeringWisps.Emitting = t >= 1.68f && t <= 2.22f;
        }

        if (t < ImpactTime)
        {
            if (_detonationBlackDome is not null) _detonationBlackDome.Visible = false;
            if (_detonationEmeraldDome is not null) _detonationEmeraldDome.Visible = false;
            if (_scorchCrater is not null) _scorchCrater.Visible = false;
            if (_targetShockRing is not null) _targetShockRing.Visible = false;
            if (_targetEmeraldSparks is not null) _targetEmeraldSparks.Emitting = false;
            for (int i = 0; i < _aoeImpactRings.Count; i++) _aoeImpactRings[i].Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float domeU = VfxKit.Clamp01(age / 0.85f);
        float domeFade = 1.0f - VfxKit.SmoothStep(0.35f, 0.85f, domeU);
        float domeScale = Mathf.Lerp(0.32f, 1.85f, VfxKit.EaseOutCubic(domeU));

        if (_detonationBlackDome is not null && _detonationBlackMat is not null)
        {
            _detonationBlackDome.Visible = domeFade > 0.01f;
            _detonationBlackDome.Scale = Vector3.One * (domeScale * 0.92f);
            _detonationBlackMat.AlbedoColor = new Color(
                ObsidianCorePalette.Core.R,
                ObsidianCorePalette.Core.G,
                ObsidianCorePalette.Core.B,
                domeFade * 0.94f);
        }

        if (_detonationEmeraldDome is not null)
        {
            _detonationEmeraldDome.Visible = domeFade > 0.01f;
            _detonationEmeraldDome.Scale = Vector3.One * domeScale;
            _detonationEmeraldDome.Rotation = new Vector3(0.0f, age * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_detonationEmeraldDome, "alpha_scale", domeFade * 0.92f);
            VfxPrimitives.SetShaderParam(_detonationEmeraldDome, "dissolve", VfxKit.SmoothStep(0.25f, 0.92f, domeU));
        }

        if (_scorchCrater is not null)
        {
            float craterOpen = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
            float craterFade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _scorchCrater.Visible = craterFade > 0.01f;
            VfxPrimitives.SetShaderParam(_scorchCrater, "progress", craterOpen);
            VfxPrimitives.SetShaderParam(_scorchCrater, "fade", craterFade);
        }

        if (_targetShockRing is not null)
        {
            float ringU = VfxKit.Clamp01(age / 0.68f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(ringU);
            float s = Mathf.Lerp(0.45f, 4.15f, VfxKit.EaseOutCubic(ringU));
            _targetShockRing.Visible = ringU < 0.98f;
            _targetShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyAdditiveRing(_targetShockRing, NeonEmeraldPalette.Core, alpha, 2.2f);
        }

        for (int i = 0; i < _aoeImpactRings.Count; i++)
        {
            MeshInstance3D ring = _aoeImpactRings[i];
            float delay = (i % 3) * 0.05f;
            float ringU = VfxKit.Clamp01((age - delay) / 0.54f);
            float alpha = age >= delay ? (1.0f - VfxKit.EaseOutQuad(ringU)) : 0.0f;
            float s = Mathf.Lerp(0.35f, 2.25f, VfxKit.EaseOutCubic(ringU));
            ring.Visible = age >= delay && ringU < 0.98f;
            ring.Scale = new Vector3(s, 1.0f, s);
            ApplyAdditiveRing(ring, NeonEmeraldPalette.Primary, alpha, 3.2f);
        }

        if (_targetEmeraldSparks is not null)
        {
            _targetEmeraldSparks.Emitting = t >= ImpactTime && t <= 1.72f;
        }
    }

    private void UpdateLight(float t)
    {
        if (_ceroLight is null)
        {
            return;
        }

        if (t < FireStartTime)
        {
            _ceroLight.Position = _muzzlePos;
            _ceroLight.LightEnergy = Mathf.Lerp(0.8f, 2.4f, VfxKit.Clamp01(t / FireStartTime));
        }
        else
        {
            float shiftU = VfxKit.Clamp01((t - FireStartTime) / 0.16f);
            _ceroLight.Position = _muzzlePos.Lerp(Context.TargetPos + Vector3.Up * (1.1f * _scale), shiftU);
            float beamGlow = VfxKit.Span(t, FireStartTime, 1.78f, soft: 0.12f) * 2.2f;
            float impactSpike = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.03f, 0.38f) * 2.0f : 0.0f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.70f, Duration, t);
            _ceroLight.LightEnergy = (beamGlow + impactSpike) * fadeOut;
        }
    }

    private void SpawnMuzzleBlastSparks()
    {
        Context.Feel?.Shake(0.28f, 0.22f);

        CpuParticles3D muzzleSparks = VfxPrimitives.CreateParticleBurst(
            count: 30,
            lifetime: 0.44f,
            speedMin: 2.4f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: NeonEmeraldPalette.Core,
            endColor: NeonEmeraldPalette.Primary,
            gravity: Vector3.Zero,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        muzzleSparks.Direction = _forward;
        muzzleSparks.Position = _muzzlePos;
        AddChild(muzzleSparks);
    }

    private static void ApplyAdditiveRing(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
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
