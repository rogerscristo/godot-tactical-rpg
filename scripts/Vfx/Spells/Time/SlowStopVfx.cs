using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Time Mage Slow / Stop VFX: giant vertical tarnished-bronze and celestial-indigo
/// clockwork gears ticking down to a dead halt, deep indigo stasis flash, descending time-lock
/// rings, and drifting bronze motes.
/// </summary>
[VfxSpell("slow_stop")]
public partial class SlowStopVfx : VfxBaseEffect
{
    private const int LockRingsPerTarget = 3;
    private const int MaxTargets = 8;

    private static readonly VfxPalette IndigoGoldPalette = new(
        Core: new Color(0.86f, 0.84f, 1.00f, 1.0f),
        Primary: new Color(0.32f, 0.36f, 0.96f, 1.0f),
        Secondary: new Color(0.76f, 0.56f, 0.24f, 1.0f),
        DarkAccent: new Color(0.07f, 0.06f, 0.22f, 1.0f),
        LightColor: new Color(0.46f, 0.50f, 1.00f, 1.0f));

    private static readonly Color TarnishedBronzeAlbedo = new(0.62f, 0.44f, 0.22f, 1.0f);
    private static readonly Color BronzeEmission = new(0.78f, 0.52f, 0.20f, 1.0f);
    private static readonly Color CelestialIndigoAlbedo = new(0.24f, 0.28f, 0.78f, 1.0f);
    private static readonly Color IndigoEmission = new(0.38f, 0.44f, 1.00f, 1.0f);

    private readonly struct TimeLockRingSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Vector3 TilePos;
        public readonly int RingIndex;
        public readonly Color BaseColor;

        public TimeLockRingSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            Vector3 tilePos,
            int ringIndex,
            Color baseColor)
        {
            Node = node;
            Material = material;
            TilePos = tilePos;
            RingIndex = ringIndex;
            BaseColor = baseColor;
        }
    }

    private readonly List<TimeLockRingSpec> _lockRings = new();
    private readonly List<CpuParticles3D> _bronzeMotes = new();

    private float _scale;
    private Node3D? _clockPivot;
    private MeshInstance3D? _outerGear;
    private StandardMaterial3D? _outerGearMat;
    private MeshInstance3D? _innerGear;
    private StandardMaterial3D? _innerGearMat;
    private Node3D? _hourHandPivot;
    private Node3D? _minuteHandPivot;
    private StandardMaterial3D? _handMat;
    private MeshInstance3D? _indigoFlashSphere;
    private MeshInstance3D? _groundSeal;
    private OmniLight3D? _indigoLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.90f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        // Ground stasis seal under TargetPos
        _groundSeal = VfxPrimitives.CreateRuneSeal(
            1.15f * _scale,
            IndigoGoldPalette,
            starPoints: 12,
            spinSpeed: 0.45f,
            emission: 2.1f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_groundSeal);

        // Vertical clockwork assembly suspended at Y + 2.5f above TargetPos
        _clockPivot = new Node3D
        {
            Position = Context.TargetPos + new Vector3(0.0f, 2.5f * _scale, 0.0f),
            Rotation = new Vector3(Mathf.DegToRad(78.0f), 0.0f, 0.0f)
        };
        AddChild(_clockPivot);

        // Giant tarnished bronze outer clockwork gear
        _outerGearMat = new StandardMaterial3D
        {
            AlbedoColor = TarnishedBronzeAlbedo,
            Metallic = 0.82f,
            Roughness = 0.18f,
            EmissionEnabled = true,
            Emission = BronzeEmission,
            EmissionEnergyMultiplier = 0.65f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _outerGear = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(1.45f * _scale, 0.95f * _scale, 12, 0.10f * _scale),
            MaterialOverride = _outerGearMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _clockPivot.AddChild(_outerGear);

        // Smaller counter-rotating celestial-indigo inner gear
        _innerGearMat = new StandardMaterial3D
        {
            AlbedoColor = CelestialIndigoAlbedo,
            Metallic = 0.72f,
            Roughness = 0.18f,
            EmissionEnabled = true,
            Emission = IndigoEmission,
            EmissionEnergyMultiplier = 0.90f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _innerGear = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(0.88f * _scale, 0.54f * _scale, 8, 0.08f * _scale),
            MaterialOverride = _innerGearMat,
            Position = new Vector3(0.0f, 0.11f * _scale, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _clockPivot.AddChild(_innerGear);

        // Procedural brass hour & minute clock hands on _clockPivot
        _handMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.74f, 0.30f, 1.0f),
            Metallic = 0.88f,
            Roughness = 0.18f,
            EmissionEnabled = true,
            Emission = new Color(0.96f, 0.74f, 0.24f, 1.0f),
            EmissionEnergyMultiplier = 1.05f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _hourHandPivot = new Node3D { Position = new Vector3(0.0f, 0.17f * _scale, 0.0f) };
        _clockPivot.AddChild(_hourHandPivot);
        _hourHandPivot.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.07f * _scale, 0.03f * _scale, 0.78f * _scale) },
            MaterialOverride = _handMat,
            Position = new Vector3(0.0f, 0.0f, -0.32f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _minuteHandPivot = new Node3D { Position = new Vector3(0.0f, 0.21f * _scale, 0.0f) };
        _clockPivot.AddChild(_minuteHandPivot);
        _minuteHandPivot.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.045f * _scale, 0.025f * _scale, 1.18f * _scale) },
            MaterialOverride = _handMat,
            Position = new Vector3(0.0f, 0.0f, -0.50f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        // Deep indigo flash sphere centered on the clockwork hub for ImpactTime = 0.90s
        _indigoFlashSphere = VfxPrimitives.CreateEnergySphere(
            0.55f * _scale,
            IndigoGoldPalette,
            emission: 3.4f,
            displaceAmp: 0.06f);
        _indigoFlashSphere.Position = _clockPivot.Position;
        _indigoFlashSphere.Visible = false;
        AddChild(_indigoFlashSphere);

        // 3 heavy concentric indigo-gold time-lock rings per target tile
        _lockRings.Clear();
        _bronzeMotes.Clear();
        IReadOnlyList<Vector3> targets = GetTargetPositions();

        for (int tIdx = 0; tIdx < targets.Count; tIdx++)
        {
            Vector3 tilePos = targets[tIdx];
            for (int r = 0; r < LockRingsPerTarget; r++)
            {
                float inner = (0.42f + r * 0.22f) * _scale;
                float outer = inner + (0.16f - r * 0.015f) * _scale;
                Color ringCol = r == 1 ? IndigoGoldPalette.Secondary : IndigoGoldPalette.Primary;

                VfxPalette ringPalette = IndigoGoldPalette with
                {
                    Primary = ringCol,
                    Core = r == 1 ? new Color(1.00f, 0.88f, 0.52f, 1.0f) : IndigoGoldPalette.Core
                };

                MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, ringPalette, emission: 2.7f);
                ring.Visible = false;
                AddChild(ring);

                StandardMaterial3D ringMat = ring.MaterialOverride as StandardMaterial3D
                    ?? VfxPrimitives.CreateEmissiveMaterial(ringCol, 2.7f);
                ring.MaterialOverride = ringMat;

                _lockRings.Add(new TimeLockRingSpec(ring, ringMat, tilePos, r, ringCol));
            }

            // Drifting bronze spark motes suspended in stasis
            CpuParticles3D motes = VfxPrimitives.CreateContinuousParticles(
                count: 20,
                lifetime: 1.05f,
                speedMin: 0.15f * _scale,
                speedMax: 0.55f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: new Color(1.00f, 0.82f, 0.36f, 1.0f),
                endColor: IndigoGoldPalette.Primary,
                gravity: new Vector3(0.0f, 0.08f, 0.0f),
                direction: Vector3.Up,
                spread: 180.0f,
                starSprite: true,
                additive: true);
            motes.Position = tilePos + new Vector3(0.0f, 0.65f * _scale, 0.0f);
            motes.Emitting = false;
            AddChild(motes);
            _bronzeMotes.Add(motes);
        }

        _indigoLight = VfxPrimitives.CreateDynamicLight(
            IndigoGoldPalette.LightColor,
            energy: 0.0f,
            range: 7.5f * _scale);
        _indigoLight.Position = _clockPivot.Position;
        AddChild(_indigoLight);
    }

    protected override void OnImpactBeat()
    {
        // Clockwork snaps to a dead halt with a deep indigo flash and positive FOV zoom-out feel (1.4f)
        Context.Feel?.Impact(0.25f, 0.20f, 1.4f);

        CpuParticles3D haltBurst = VfxPrimitives.CreateParticleBurst(
            count: 32,
            lifetime: 0.65f,
            speedMin: 1.4f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: IndigoGoldPalette.Core,
            endColor: IndigoGoldPalette.Primary,
            gravity: new Vector3(0.0f, -0.8f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        haltBurst.Position = Context.TargetPos + new Vector3(0.0f, 2.5f * _scale, 0.0f);
        AddChild(haltBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGroundSeal(t);
        UpdateClockwork(t);
        UpdateIndigoFlash(t);
        UpdateTimeLockRings(t);
        UpdateMotes(t);
        UpdateLight(t);
    }

    private IReadOnlyList<Vector3> GetTargetPositions()
    {
        if (Context.TargetUnitPositions is { Count: > 0 } unitTargets)
        {
            int count = Mathf.Min(unitTargets.Count, MaxTargets);
            List<Vector3> list = new(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(unitTargets[i]);
            }

            return list;
        }

        IReadOnlyList<Vector3> affected = GetImpactPoints();
        int cap = Mathf.Min(affected.Count, MaxTargets);
        List<Vector3> result = new(cap);
        for (int i = 0; i < cap; i++)
        {
            result.Add(affected[i]);
        }

        return result;
    }

    private void UpdateGroundSeal(float t)
    {
        if (_groundSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
        float fade = 1.0f - VfxKit.SmoothStep(1.55f, 2.12f, t);
        float alpha = reveal * fade;

        // Seal freezes its rotation at ImpactTime
        float spinTime = Mathf.Min(t, ImpactTime);
        _groundSeal.Visible = alpha > 0.01f;
        _groundSeal.Scale = Vector3.One * Mathf.Lerp(0.75f, 1.0f, reveal);
        _groundSeal.Rotation = new Vector3(0.0f, spinTime * 0.65f, 0.0f);

        Color primary = new(
            IndigoGoldPalette.Primary.R,
            IndigoGoldPalette.Primary.G,
            IndigoGoldPalette.Primary.B,
            alpha);
        VfxPrimitives.SetShaderParam(_groundSeal, "progress", reveal);
        VfxPrimitives.SetShaderParam(_groundSeal, "primary_color", primary);
        VfxPrimitives.SetShaderParam(_groundSeal, "emission_strength", 2.1f * alpha);
    }

    private void UpdateClockwork(float t)
    {
        if (_clockPivot is null || _outerGear is null || _innerGear is null ||
            _outerGearMat is null || _innerGearMat is null)
        {
            return;
        }

        float materialize = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.32f));
        float fractureU = VfxKit.Clamp01((t - 1.55f) / 0.60f);
        float dissolveAlpha = 1.0f - VfxKit.SmoothStep(1.55f, 2.12f, t);

        // Tick-step deceleration using Mathf.Sin escapement modulation until dead halt at ImpactTime = 0.90s
        float tickAngle = EvaluateDeceleratingTickAngle(t);

        // Subtle halt jolt right at ImpactTime
        float haltSnap = VfxKit.Bell(t - ImpactTime, 0.02f, 0.14f);
        float scalePunch = materialize * (1.0f + 0.07f * haltSnap) * Mathf.Lerp(1.0f, 0.90f, fractureU);

        _clockPivot.Visible = dissolveAlpha > 0.01f;
        _clockPivot.Scale = Vector3.One * scalePunch;
        _clockPivot.Position = Context.TargetPos + new Vector3(
            0.0f,
            (2.5f + 0.25f * fractureU) * _scale,
            0.0f);

        // Phase 3 fracture/tilt separation as the clockwork breaks apart and dissolves
        float tiltEase = VfxKit.EaseInCubic(fractureU);
        _outerGear.Position = new Vector3(-0.22f * _scale * tiltEase, -0.10f * _scale * tiltEase, 0.0f);
        _outerGear.Rotation = new Vector3(
            0.38f * tiltEase,
            tickAngle,
            -0.32f * tiltEase);

        _innerGear.Position = new Vector3(
            0.26f * _scale * tiltEase,
            (0.11f + 0.22f * tiltEase) * _scale,
            0.16f * _scale * tiltEase);
        _innerGear.Rotation = new Vector3(
            -0.46f * tiltEase,
            -tickAngle * 1.5f,
            0.36f * tiltEase);

        _outerGearMat.AlbedoColor = new Color(
            TarnishedBronzeAlbedo.R,
            TarnishedBronzeAlbedo.G,
            TarnishedBronzeAlbedo.B,
            dissolveAlpha);
        _outerGearMat.EmissionEnergyMultiplier = (0.65f + 0.85f * haltSnap) * dissolveAlpha;

        _innerGearMat.AlbedoColor = new Color(
            CelestialIndigoAlbedo.R,
            CelestialIndigoAlbedo.G,
            CelestialIndigoAlbedo.B,
            dissolveAlpha);
        _innerGearMat.EmissionEnergyMultiplier = (0.90f + 1.05f * haltSnap) * dissolveAlpha;

        if (_hourHandPivot is not null && _minuteHandPivot is not null && _handMat is not null)
        {
            // Hands tick down and snap to a crisp 10:10-style halt at ImpactTime (tickAngle == Pi)
            _hourHandPivot.Rotation = new Vector3(
                0.15f * tiltEase,
                Mathf.DegToRad(58.0f) + (Mathf.Pi - tickAngle) * 0.45f,
                -0.12f * tiltEase);
            _minuteHandPivot.Rotation = new Vector3(
                -0.18f * tiltEase,
                Mathf.DegToRad(-15.0f) + (Mathf.Pi - tickAngle) * 2.2f,
                0.16f * tiltEase);
            _handMat.AlbedoColor = new Color(0.92f, 0.74f, 0.30f, dissolveAlpha);
            _handMat.EmissionEnergyMultiplier = (1.05f + 1.4f * haltSnap) * dissolveAlpha;
        }
    }

    private float EvaluateDeceleratingTickAngle(float t)
    {
        if (t <= 0.0f)
        {
            return 0.0f;
        }

        // Decelerating tick schedule: 6 discrete clock ticks that slow down into a dead stop at ImpactTime (0.90s)
        float u = VfxKit.Clamp01(t / ImpactTime);
        const float totalTicks = 6.0f;
        float decelerated = (1.0f - MathF.Pow(1.0f - u, 2.35f)) * totalTicks;

        float wholeTick = Mathf.Floor(decelerated);
        float frac = decelerated - wholeTick;

        // Sharp mechanical escapement step + sinusoidal spring settle on each tick
        float stepCurve = VfxKit.SmoothStep(0.0f, 0.34f, frac)
            + 0.10f * Mathf.Sin(frac * Mathf.Tau) * (1.0f - frac);

        float tickProgress = u >= 1.0f ? totalTicks : wholeTick + stepCurve;
        return tickProgress * (Mathf.Tau / 12.0f);
    }

    private void UpdateIndigoFlash(float t)
    {
        if (_indigoFlashSphere is null)
        {
            return;
        }

        if (t < ImpactTime)
        {
            _indigoFlashSphere.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float u = VfxKit.Clamp01(age / 0.42f);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        _indigoFlashSphere.Visible = alpha > 0.01f;
        _indigoFlashSphere.Scale = Vector3.One * Mathf.Lerp(0.4f, 2.9f, VfxKit.EaseOutCubic(u));

        VfxPrimitives.SetShaderParam(_indigoFlashSphere, "alpha_scale", alpha);
        VfxPrimitives.SetShaderParam(_indigoFlashSphere, "dissolve", VfxKit.SmoothStep(0.2f, 1.0f, u));
        VfxPrimitives.SetShaderParam(_indigoFlashSphere, "emission_strength", 3.8f * alpha);
    }

    private void UpdateTimeLockRings(float t)
    {
        const float descendStart = 0.65f;
        const float lockEnd = 1.55f;

        for (int i = 0; i < _lockRings.Count; i++)
        {
            TimeLockRingSpec spec = _lockRings[i];
            float stagger = spec.RingIndex * 0.09f;
            float ringStart = descendStart + stagger;
            if (t < ringStart)
            {
                spec.Node.Visible = false;
                continue;
            }

            float descendU = VfxKit.Clamp01((t - ringStart) / 0.40f);
            float easeDescend = VfxKit.EaseOutCubic(descendU);

            float fadeIn = VfxKit.SmoothStep(ringStart, ringStart + 0.14f, t);
            float fadeOut = 1.0f - VfxKit.SmoothStep(lockEnd, 2.10f, t);
            float alpha = fadeIn * fadeOut;

            float startY = (2.10f - spec.RingIndex * 0.18f) * _scale;
            float lockedY = (0.14f + spec.RingIndex * 0.16f) * _scale;
            float curY = Mathf.Lerp(startY, lockedY, easeDescend);

            // Clamps inward as it locks onto the target tile
            float clampScale = Mathf.Lerp(1.38f, 0.94f, easeDescend);
            float lockSnap = VfxKit.Bell(t - (ImpactTime + stagger * 0.6f), 0.03f, 0.18f);

            spec.Node.Visible = alpha > 0.01f;
            spec.Node.Position = spec.TilePos + new Vector3(0.0f, curY, 0.0f);
            spec.Node.Scale = new Vector3(clampScale, 1.0f, clampScale);
            spec.Node.Rotation = new Vector3(
                0.0f,
                (1.0f - easeDescend) * (spec.RingIndex % 2 == 0 ? 1.2f : -1.2f),
                0.0f);

            spec.Material.AlbedoColor = new Color(
                spec.BaseColor.R,
                spec.BaseColor.G,
                spec.BaseColor.B,
                alpha);
            spec.Material.EmissionEnergyMultiplier = (2.5f + 1.8f * lockSnap) * alpha;
        }
    }

    private void UpdateMotes(float t)
    {
        bool active = t >= 0.75f && t <= 1.65f;
        for (int i = 0; i < _bronzeMotes.Count; i++)
        {
            _bronzeMotes[i].Emitting = active;
        }
    }

    private void UpdateLight(float t)
    {
        if (_indigoLight is null)
        {
            return;
        }

        float charge = VfxKit.SmoothStep(0.0f, 0.70f, t) * 1.8f;
        float haltFlash = VfxKit.Bell(t - ImpactTime, 0.03f, 0.30f) * 6.5f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.45f, 2.12f, t);

        _indigoLight.LightEnergy = (charge + haltFlash) * fadeOut;
    }
}
