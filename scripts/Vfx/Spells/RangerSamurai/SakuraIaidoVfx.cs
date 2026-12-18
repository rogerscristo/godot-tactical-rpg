using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Samurai Iaido (Muramasa / Kiyomori / Ashura) VFX: serene cherry-blossom pink
/// and gold spirit ring with a sharp 0.15s iaido draw glint at the caster, four overlapping 3D
/// sakura-pink and incandescent white katana slash arcs across the target AoE, a swirling vortex
/// of custom-tinted cherry blossom petals that lazily drift across the arena, and a radiant pink-gold OmniLight.
/// </summary>
[VfxSpell("sakura_iaido")]
public partial class SakuraIaidoVfx : VfxBaseEffect
{
    private const int SlashCount = 4;
    private const int GlintTrailSamples = 10;

    private static ImageTexture? _petalTexture;

    private static readonly VfxPalette SakuraPalette = new(
        Core: new Color(1.00f, 0.97f, 0.99f, 1.0f),
        Primary: new Color(1.00f, 0.46f, 0.72f, 1.0f),
        Secondary: new Color(0.92f, 0.20f, 0.54f, 1.0f),
        DarkAccent: new Color(0.28f, 0.06f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.72f, 0.86f, 1.0f));

    private static readonly VfxPalette IaidoGoldPinkPalette = new(
        Core: new Color(1.00f, 0.98f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.80f, 0.54f, 1.0f),
        Secondary: new Color(1.00f, 0.46f, 0.72f, 1.0f),
        DarkAccent: new Color(0.26f, 0.10f, 0.14f, 1.0f),
        LightColor: new Color(1.00f, 0.84f, 0.68f, 1.0f));

    private sealed class SlashSpec
    {
        public required MeshInstance3D Arc { get; init; }
        public required MeshInstance3D BackingArc { get; init; }
        public required StandardMaterial3D BackingMaterial { get; init; }
        public required Vector3 CenterPos { get; init; }
        public required Vector3 BaseRotation { get; init; }
        public required float StartTime { get; init; }
        public required float SweepDuration { get; init; }
        public required float FadeEnd { get; init; }
        public required float SpinDirection { get; init; }
        public required float BaseEmission { get; init; }
    }

    private readonly List<SlashSpec> _slashes = new();
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly Vector3[] _dashBuffer = new Vector3[GlintTrailSamples];

    private float _scale;
    private Vector3 _forward;
    private Vector3 _right;
    private bool _drawGlintTriggered;
    private bool _earlySwirlBurstTriggered;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _casterRing;
    private MeshInstance3D? _glintFlareH;
    private MeshInstance3D? _glintFlareV;
    private MeshInstance3D? _iaidoDashRibbon;
    private MeshInstance3D? _targetShockRing;
    private CpuParticles3D? _vortexPetals;
    private CpuParticles3D? _driftPetals;
    private OmniLight3D? _sakuraLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.75f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _drawGlintTriggered = false;
        _earlySwirlBurstTriggered = false;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist > 0.25f ? flatDelta / dist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);

        SetupPhase1CasterIaido();
        SetupPhase2SlashesAndAoe();
        SetupCherryBlossomPetals();

        _sakuraLight = VfxPrimitives.CreateDynamicLight(
            IaidoGoldPinkPalette.LightColor,
            energy: 1.4f,
            range: 7.4f * _scale);
        _sakuraLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_sakuraLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.28f, -2.0f);

        CpuParticles3D petalNova = CreatePetalParticleBurst(
            count: 34,
            lifetime: 1.05f,
            speedMin: 2.2f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.44f * _scale,
            gravity: new Vector3(0.18f, -0.55f, 0.12f),
            spread: 165.0f);
        petalNova.Position = Context.TargetPos + Vector3.Up * (0.72f * _scale);
        AddChild(petalNova);

        CpuParticles3D spiritSparks = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.52f,
            speedMin: 2.0f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: SakuraPalette.Core,
            endColor: SakuraPalette.Primary,
            gravity: new Vector3(0.0f, -2.2f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        spiritSparks.Position = Context.TargetPos + Vector3.Up * (0.72f * _scale);
        AddChild(spiritSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_drawGlintTriggered && t >= 0.15f)
        {
            _drawGlintTriggered = true;
            SpawnDrawGlintBurst();
        }

        if (!_earlySwirlBurstTriggered && t >= 0.55f)
        {
            _earlySwirlBurstTriggered = true;
            SpawnEarlyPetalSwirlBurst();
        }

        UpdatePhase1CasterIaido(t);
        UpdatePhase2SlashesAndAoe(t);
        UpdateCherryBlossomPetals(t);
        UpdateLight(t);
    }

    private void SetupPhase1CasterIaido()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.82f * _scale,
            IaidoGoldPinkPalette,
            starPoints: 8,
            spinSpeed: 1.6f,
            emission: 2.5f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        _casterRing = VfxPrimitives.CreateShockRing(
            0.46f * _scale,
            0.68f * _scale,
            IaidoGoldPinkPalette,
            emission: 3.1f);
        _casterRing.Position = Context.CasterPos + new Vector3(0.0f, 0.08f, 0.0f);
        AddChild(_casterRing);

        // Crisp 0.15s katana-hilt draw cross-glint
        Vector3 glintPos = Context.CasterPos + _right * (0.28f * _scale) + Vector3.Up * (0.95f * _scale);
        _glintFlareH = CreateGlintDiamond(0.82f * _scale, 0.075f * _scale, IaidoGoldPinkPalette.Core);
        _glintFlareH.Position = glintPos;
        _glintFlareH.Rotation = new Vector3(0.0f, Mathf.Atan2(_forward.X, _forward.Z), 0.18f);
        _glintFlareH.Visible = false;
        AddChild(_glintFlareH);

        _glintFlareV = CreateGlintDiamond(0.065f * _scale, 0.56f * _scale, SakuraPalette.Primary);
        _glintFlareV.Position = glintPos;
        _glintFlareV.Rotation = _glintFlareH.Rotation;
        _glintFlareV.Visible = false;
        AddChild(_glintFlareV);

        _iaidoDashRibbon = VfxPrimitives.CreateDynamicRibbon(SakuraPalette, emission: 3.6f, jitterAmp: 0.03f);
        _iaidoDashRibbon.Visible = false;
        AddChild(_iaidoDashRibbon);
    }

    private void SetupPhase2SlashesAndAoe()
    {
        _slashes.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        float baseYaw = Mathf.Atan2(_forward.X, -_forward.Z);

        // Four overlapping 3D katana slash arcs with distinct angles, clamped pitches, radii, and clustered timings.
        (float radius, float arcDeg, float thick, float pitch, float yawOff, float roll, float startT, float sweepDur, float fadeEnd, float spinDir)[] specs =
        {
            (1.65f, 205.0f, 0.42f, -0.22f, -0.35f,  0.52f, 0.55f, 0.34f, 1.48f,  1.0f),
            (1.88f, 220.0f, 0.46f,  0.24f,  0.95f, -0.58f, 0.62f, 0.34f, 1.56f, -1.0f),
            (2.10f, 235.0f, 0.50f,  0.10f,  2.15f,  0.18f, 0.69f, 0.34f, 1.64f,  1.0f),
            (1.96f, 248.0f, 0.54f, -0.24f, -1.45f, -0.34f, 0.76f, 0.34f, 1.74f, -1.0f)
        };

        for (int i = 0; i < SlashCount; i++)
        {
            var s = specs[i];
            Vector3 anchor = impactPoints[i % impactPoints.Count];
            Vector3 centerPos = Context.TargetPos.Lerp(anchor, 0.32f) + Vector3.Up * ((0.72f + i * 0.14f) * _scale);

            VfxPalette arcPalette = (i % 2 == 0) ? SakuraPalette : IaidoGoldPinkPalette;
            MeshInstance3D arc = VfxPrimitives.CreateSlashArc(
                s.radius * _scale,
                s.arcDeg,
                s.thick * _scale,
                arcPalette,
                emission: 2.4f);
            arc.Position = centerPos;
            arc.Rotation = new Vector3(s.pitch, baseYaw + s.yawOff, s.roll);
            arc.Visible = false;
            VfxPrimitives.SetShaderParam(arc, "trail_length", 0.85f);
            AddChild(arc);

            MeshInstance3D backingShape = VfxPrimitives.CreateSlashArc(
                s.radius * _scale,
                s.arcDeg,
                (s.thick + 0.16f) * _scale,
                arcPalette,
                emission: 0.5f);
            StandardMaterial3D backingMat = VfxPrimitives.CreateEmissiveMaterial(
                new Color(0.24f, 0.02f, 0.09f, 0.76f),
                emissionEnergy: 0.45f,
                additive: false,
                unshaded: true);
            backingMat.VertexColorUseAsAlbedo = true;
            backingMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            backingMat.RenderPriority = -1;

            MeshInstance3D backingArc = new()
            {
                Mesh = backingShape.Mesh,
                MaterialOverride = backingMat,
                Position = centerPos,
                Rotation = arc.Rotation,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            backingShape.QueueFree();
            AddChild(backingArc);

            _slashes.Add(new SlashSpec
            {
                Arc = arc,
                BackingArc = backingArc,
                BackingMaterial = backingMat,
                CenterPos = centerPos,
                BaseRotation = arc.Rotation,
                StartTime = s.startT,
                SweepDuration = s.sweepDur,
                FadeEnd = s.fadeEnd,
                SpinDirection = s.spinDir,
                BaseEmission = 2.4f
            });
        }

        _targetShockRing = VfxPrimitives.CreateShockRing(
            0.34f * _scale,
            0.68f * _scale,
            SakuraPalette,
            emission: 1.8f);
        _targetShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _targetShockRing.Visible = false;
        AddChild(_targetShockRing);

        _aoeRings.Clear();
        int aoeCount = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < aoeCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.24f * _scale,
                0.46f * _scale,
                SakuraPalette,
                emission: 2.5f);
            ring.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }
    }

    private void SetupCherryBlossomPetals()
    {
        // Swirling Phase 2 vortex emitter rising upward and outward around TargetPos.
        _vortexPetals = CreateContinuousPetalEmitter(
            count: 54,
            lifetime: 1.05f,
            speedMin: 1.4f * _scale,
            speedMax: 3.2f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.44f * _scale,
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            spread: 85.0f);
        _vortexPetals.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _vortexPetals.EmissionRingRadius = 1.45f * _scale;
        _vortexPetals.EmissionRingInnerRadius = 0.35f * _scale;
        _vortexPetals.EmissionRingHeight = 0.45f * _scale;
        _vortexPetals.TangentialAccelMin = 4.2f * _scale;
        _vortexPetals.TangentialAccelMax = 6.8f * _scale;
        _vortexPetals.RadialAccelMin = 1.1f * _scale;
        _vortexPetals.RadialAccelMax = 2.4f * _scale;
        _vortexPetals.Position = Context.TargetPos + Vector3.Up * (0.30f * _scale);
        _vortexPetals.Emitting = false;
        AddChild(_vortexPetals);

        // Lazy Phase 3 breeze drift across the tactical arena.
        _driftPetals = CreateContinuousPetalEmitter(
            count: 34,
            lifetime: 1.35f,
            speedMin: 0.45f * _scale,
            speedMax: 1.25f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.44f * _scale,
            gravity: new Vector3(0.38f, -0.45f, 0.22f),
            spread: 155.0f);
        _driftPetals.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _driftPetals.EmissionRingRadius = 2.25f * _scale;
        _driftPetals.EmissionRingInnerRadius = 0.25f * _scale;
        _driftPetals.EmissionRingHeight = 1.65f * _scale;
        _driftPetals.DampingMin = 0.8f;
        _driftPetals.DampingMax = 1.6f;
        _driftPetals.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
        _driftPetals.Emitting = false;
        AddChild(_driftPetals);
    }

    private void UpdatePhase1CasterIaido(float t)
    {
        if (_casterSeal is not null)
        {
            float reveal = VfxKit.Clamp01(t / 0.18f);
            float fade = 1.0f - VfxKit.SmoothStep(0.35f, 0.65f, t);
            _casterSeal.Visible = fade > 0.01f;
            _casterSeal.Scale = Vector3.One * VfxKit.EaseOutBack(reveal);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", reveal);
            VfxPrimitives.SetShaderParam(_casterSeal, "primary_color", new Color(
                IaidoGoldPinkPalette.Primary.R,
                IaidoGoldPinkPalette.Primary.G,
                IaidoGoldPinkPalette.Primary.B,
                fade));
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.5f * fade);
        }

        if (_casterRing is not null)
        {
            // Serene ring contracts lightly toward caster before flashing outward at 0.15s draw glint.
            float contractU = VfxKit.Clamp01(t / 0.15f);
            float flashPulse = VfxKit.Bell(t - 0.15f, 0.02f, 0.14f);
            float fade = 1.0f - VfxKit.SmoothStep(0.28f, 0.48f, t);
            float s = Mathf.Lerp(1.18f, 0.82f, contractU) + 0.52f * flashPulse;

            _casterRing.Visible = fade > 0.01f;
            _casterRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_casterRing, IaidoGoldPinkPalette.Core, fade, 3.1f + 2.4f * flashPulse);
        }

        float glintPulse = VfxKit.Bell(t - 0.15f, 0.015f, 0.09f);
        if (_glintFlareH is not null)
        {
            _glintFlareH.Visible = glintPulse > 0.02f;
            _glintFlareH.Scale = new Vector3(0.4f + 1.6f * glintPulse, 0.7f + 0.8f * glintPulse, 1.0f);
            if (_glintFlareH.MaterialOverride is StandardMaterial3D matH)
            {
                matH.AlbedoColor = new Color(IaidoGoldPinkPalette.Core.R, IaidoGoldPinkPalette.Core.G, IaidoGoldPinkPalette.Core.B, glintPulse);
                matH.EmissionEnergyMultiplier = 5.5f * glintPulse;
            }
        }

        if (_glintFlareV is not null)
        {
            _glintFlareV.Visible = glintPulse > 0.02f;
            _glintFlareV.Scale = new Vector3(0.7f + 0.8f * glintPulse, 0.4f + 1.5f * glintPulse, 1.0f);
            if (_glintFlareV.MaterialOverride is StandardMaterial3D matV)
            {
                matV.AlbedoColor = new Color(SakuraPalette.Primary.R, SakuraPalette.Primary.G, SakuraPalette.Primary.B, glintPulse);
                matV.EmissionEnergyMultiplier = 4.8f * glintPulse;
            }
        }

        if (_iaidoDashRibbon is not null)
        {
            float dashSpan = VfxKit.Span(t, 0.26f, 0.54f, soft: 0.08f);
            float distSq = Context.CasterPos.DistanceSquaredTo(Context.TargetPos);
            if (dashSpan <= 0.01f || distSq < 0.09f)
            {
                _iaidoDashRibbon.Visible = false;
            }
            else
            {
                _iaidoDashRibbon.Visible = true;
                Vector3 start = Context.CasterPos + Vector3.Up * (0.85f * _scale);
                Vector3 end = Context.TargetPos + Vector3.Up * (0.75f * _scale);
                float headU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.26f) / 0.16f));
                float tailU = VfxKit.Clamp01((t - 0.34f) / 0.18f);

                for (int i = 0; i < GlintTrailSamples; i++)
                {
                    float frac = i / (float)(GlintTrailSamples - 1);
                    float u = Mathf.Lerp(tailU, headU, frac);
                    float sway = Mathf.Sin(u * Mathf.Pi) * 0.26f * _scale;
                    _dashBuffer[i] = start.Lerp(end, u) + _right * sway;
                }

                VfxPrimitives.UpdateRibbon(_iaidoDashRibbon, _dashBuffer, 0.04f * _scale, 0.22f * _scale * dashSpan);
                VfxPrimitives.SetShaderParam(_iaidoDashRibbon, "alpha_scale", dashSpan);
            }
        }
    }

    private void UpdatePhase2SlashesAndAoe(float t)
    {
        float globalFade = 1.0f - VfxKit.SmoothStep(1.45f, 1.95f, t);

        for (int i = 0; i < _slashes.Count; i++)
        {
            SlashSpec s = _slashes[i];
            if (t < s.StartTime || t > s.FadeEnd || globalFade <= 0.01f)
            {
                s.Arc.Visible = false;
                s.BackingArc.Visible = false;
                continue;
            }

            float sweepU = VfxKit.Clamp01((t - s.StartTime) / s.SweepDuration);
            float easeSweep = VfxKit.EaseOutCubic(sweepU);
            float clampedProgress = Mathf.Min(0.84f, easeSweep);
            float localFade = 1.0f - VfxKit.SmoothStep(s.StartTime + s.SweepDuration * 0.72f, s.FadeEnd, t);
            float alpha = localFade * globalFade;

            bool vis = alpha > 0.01f;
            float scaleBoost = 0.76f + 0.32f * easeSweep;
            Vector3 rot = s.BaseRotation + new Vector3(0.0f, s.SpinDirection * easeSweep * 0.48f, 0.0f);

            s.Arc.Visible = vis;
            s.Arc.Scale = Vector3.One * scaleBoost;
            s.Arc.Rotation = rot;

            VfxPrimitives.SetShaderParam(s.Arc, "progress", clampedProgress);
            VfxPrimitives.SetShaderParam(s.Arc, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(s.Arc, "emission_strength", s.BaseEmission * (0.6f + 0.4f * localFade));

            float backingReveal = VfxKit.SmoothStep(0.0f, 0.35f, sweepU);
            s.BackingArc.Visible = vis;
            s.BackingArc.Scale = Vector3.One * scaleBoost;
            s.BackingArc.Rotation = rot;
            s.BackingMaterial.AlbedoColor = new Color(0.24f, 0.02f, 0.09f, 0.76f * alpha * backingReveal);
            s.BackingMaterial.EmissionEnergyMultiplier = 0.45f * alpha * backingReveal;
        }

        if (_targetShockRing is not null)
        {
            if (t < ImpactTime)
            {
                _targetShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float ringScale = Mathf.Lerp(0.45f, 3.45f, VfxKit.EaseOutCubic(u));
                _targetShockRing.Visible = u < 0.99f;
                _targetShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyRingAlpha(_targetShockRing, SakuraPalette.Primary, alpha, 1.8f);
            }
        }

        for (int i = 0; i < _aoeRings.Count; i++)
        {
            float startT = 0.55f + (i % 3) * 0.08f;
            float u = VfxKit.Clamp01((t - startT) / 0.58f);
            MeshInstance3D ring = _aoeRings[i];
            if (t < startT || u >= 0.98f)
            {
                ring.Visible = false;
                continue;
            }

            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float ringScale = Mathf.Lerp(0.35f, 1.95f, VfxKit.EaseOutCubic(u));
            ring.Visible = true;
            ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyRingAlpha(ring, SakuraPalette.Primary, alpha, 2.5f);
        }
    }

    private void UpdateCherryBlossomPetals(float t)
    {
        if (_vortexPetals is not null)
        {
            _vortexPetals.Emitting = t >= 0.38f && t <= 1.45f;
        }

        if (_driftPetals is not null)
        {
            _driftPetals.Emitting = t >= 0.35f && t <= 2.02f;
        }
    }

    private void UpdateLight(float t)
    {
        if (_sakuraLight is null)
        {
            return;
        }

        if (t < 0.38f)
        {
            _sakuraLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
            _sakuraLight.LightColor = IaidoGoldPinkPalette.LightColor;
            float glint = VfxKit.Bell(t - 0.15f, 0.02f, 0.14f) * 3.0f;
            _sakuraLight.LightEnergy = Mathf.Min(3.2f, 1.2f * VfxKit.Span(t, 0.0f, 0.42f, 0.10f) + glint);
        }
        else
        {
            float shiftU = VfxKit.Clamp01((t - 0.38f) / 0.16f);
            _sakuraLight.Position = (Context.CasterPos + Vector3.Up * (1.0f * _scale))
                .Lerp(Context.TargetPos + Vector3.Up * (1.15f * _scale), shiftU);
            _sakuraLight.LightColor = SakuraPalette.LightColor.Lerp(IaidoGoldPinkPalette.LightColor, 0.35f);

            float stormGlow = VfxKit.Span(t, 0.38f, 1.50f, soft: 0.18f) * 2.2f;
            float impactFlash = VfxKit.Bell(t - ImpactTime, 0.03f, 0.28f) * 2.4f;
            float phase3Fade = 1.0f - VfxKit.SmoothStep(1.45f, Duration, t);
            _sakuraLight.LightEnergy = Mathf.Min(3.2f, (stormGlow + impactFlash) * phase3Fade);
        }
    }

    private void SpawnDrawGlintBurst()
    {
        CpuParticles3D glint = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.34f,
            speedMin: 1.2f * _scale,
            speedMax: 3.0f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: IaidoGoldPinkPalette.Core,
            endColor: SakuraPalette.Primary,
            gravity: Vector3.Zero,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        glint.Position = Context.CasterPos + _right * (0.28f * _scale) + Vector3.Up * (0.95f * _scale);
        AddChild(glint);
    }

    private void SpawnEarlyPetalSwirlBurst()
    {
        CpuParticles3D swirlBurst = CreatePetalParticleBurst(
            count: 30,
            lifetime: 0.95f,
            speedMin: 1.6f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.44f * _scale,
            gravity: new Vector3(0.15f, 0.45f, 0.10f),
            spread: 155.0f);
        swirlBurst.TangentialAccelMin = 3.6f * _scale;
        swirlBurst.TangentialAccelMax = 5.8f * _scale;
        swirlBurst.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(swirlBurst);
    }

    private static CpuParticles3D CreateContinuousPetalEmitter(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Vector3 gravity,
        float spread)
    {
        CpuParticles3D p = VfxPrimitives.CreateContinuousParticles(
            count: count,
            lifetime: lifetime,
            speedMin: speedMin,
            speedMax: speedMax,
            scaleMin: scaleMin,
            scaleMax: scaleMax,
            startColor: new Color(1.00f, 0.38f, 0.66f, 0.98f),
            endColor: new Color(0.82f, 0.12f, 0.44f, 0.0f),
            gravity: gravity,
            direction: Vector3.Up,
            spread: spread,
            starSprite: false,
            additive: false);

        ConfigurePetalVisuals(p);
        return p;
    }

    private static CpuParticles3D CreatePetalParticleBurst(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Vector3 gravity,
        float spread)
    {
        CpuParticles3D p = VfxPrimitives.CreateParticleBurst(
            count: count,
            lifetime: lifetime,
            speedMin: speedMin,
            speedMax: speedMax,
            scaleMin: scaleMin,
            scaleMax: scaleMax,
            startColor: new Color(1.00f, 0.38f, 0.66f, 0.98f),
            endColor: new Color(0.82f, 0.12f, 0.44f, 0.0f),
            gravity: gravity,
            spread: spread,
            starSprite: false,
            additive: false);

        ConfigurePetalVisuals(p);
        return p;
    }

    private static void ConfigurePetalVisuals(CpuParticles3D particles)
    {
        particles.AngleMin = -180.0f;
        particles.AngleMax = 180.0f;
        particles.AngularVelocityMin = -210.0f;
        particles.AngularVelocityMax = 210.0f;

        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = GetSakuraPetalTexture();
            mat.EmissionEnabled = true;
            mat.Emission = new Color(1.00f, 0.30f, 0.60f, 1.0f);
            mat.EmissionEnergyMultiplier = 0.85f;
        }
    }

    private static ImageTexture GetSakuraPetalTexture()
    {
        if (_petalTexture is not null)
        {
            return _petalTexture;
        }

        const int size = 64;
        Image img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;

                // Teardrop / cherry-blossom petal contour with subtle tip notch at top (-dy).
                float widthProfile = Mathf.Lerp(0.58f, 0.22f, VfxKit.Clamp01((dy + 0.8f) * 0.55f));
                float nx = dx / Mathf.Max(0.15f, widthProfile);
                float ny = dy * 1.12f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float notch = (dy < -0.35f) ? Mathf.Exp(-dx * dx * 18.0f) * 0.24f : 0.0f;

                float alpha = VfxKit.SmoothStep(0.95f, 0.58f, dist + notch);
                float core = 1.0f - VfxKit.Clamp01(dist);
                float g = Mathf.Lerp(0.38f, 0.68f, core);
                float b = Mathf.Lerp(0.66f, 0.84f, core);
                img.SetPixel(x, y, new Color(1.0f, g, b, alpha));
            }
        }

        _petalTexture = ImageTexture.CreateFromImage(img);
        return _petalTexture;
    }

    private static MeshInstance3D CreateGlintDiamond(float width, float height, Color color)
    {
        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 top = new(0.0f, height * 0.5f, 0.0f);
        Vector3 bot = new(0.0f, -height * 0.5f, 0.0f);
        Vector3 left = new(-width * 0.5f, 0.0f, 0.0f);
        Vector3 right = new(width * 0.5f, 0.0f, 0.0f);

        st.SetNormal(Vector3.Back);
        st.AddVertex(left);
        st.AddVertex(top);
        st.AddVertex(right);

        st.SetNormal(Vector3.Back);
        st.AddVertex(left);
        st.AddVertex(right);
        st.AddVertex(bot);

        StandardMaterial3D mat = VfxPrimitives.CreateEmissiveMaterial(color, emissionEnergy: 5.0f, additive: true, unshaded: true);
        mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        return new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    private static void ApplyRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
