using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Time Mage Haste VFX: 12-point clock-dial rune seal, 3 interlocking accelerating golden
/// clockwork gears, ascending golden speed rings, star-spark column, and warm gold illumination.
/// </summary>
[VfxSpell("haste")]
public partial class HasteVfx : VfxBaseEffect
{
    private const int SpeedRingsPerUnit = 5;
    private const int MaxBuffedUnits = 8;

    private static readonly VfxPalette HasteGoldPalette = new(
        Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.24f, 1.0f),
        Secondary: new Color(0.92f, 0.54f, 0.10f, 1.0f),
        DarkAccent: new Color(0.28f, 0.16f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.44f, 1.0f));

    private readonly struct GearSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Vector3 BaseOffset;
        public readonly Vector3 LiftOffset;
        public readonly Vector3 BaseTilt;
        public readonly float SpeedMultiplier;
        public readonly float BaseEmission;

        public GearSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            Vector3 baseOffset,
            Vector3 liftOffset,
            Vector3 baseTilt,
            float speedMultiplier,
            float baseEmission)
        {
            Node = node;
            Material = material;
            BaseOffset = baseOffset;
            LiftOffset = liftOffset;
            BaseTilt = baseTilt;
            SpeedMultiplier = speedMultiplier;
            BaseEmission = baseEmission;
        }
    }

    private readonly struct SpeedRingSpec
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Vector3 UnitPos;
        public readonly float Delay;
        public readonly float SpiralPhase;

        public SpeedRingSpec(
            MeshInstance3D node,
            StandardMaterial3D material,
            Vector3 unitPos,
            float delay,
            float spiralPhase)
        {
            Node = node;
            Material = material;
            UnitPos = unitPos;
            Delay = delay;
            SpiralPhase = spiralPhase;
        }
    }

    private readonly List<GearSpec> _gears = new();
    private readonly List<SpeedRingSpec> _speedRings = new();
    private readonly List<MeshInstance3D> _secondarySeals = new();
    private readonly List<CpuParticles3D> _sparkColumns = new();

    private float _scale;
    private Node3D? _astrolabePivot;
    private MeshInstance3D? _clockSeal;
    private OmniLight3D? _goldLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.85f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        // Phase 1 centerpiece: 12-point clock-dial rune seal under TargetPos
        _clockSeal = VfxPrimitives.CreateRuneSeal(
            1.15f * _scale,
            HasteGoldPalette,
            starPoints: 12,
            spinSpeed: 1.0f,
            emission: 2.8f);
        _clockSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_clockSeal);

        // 3 interlocking burnished-brass clockwork gears (12, 10, and 8 teeth) on a 62-degree tilted astrolabe pivot
        _astrolabePivot = new Node3D
        {
            Position = Context.TargetPos + new Vector3(0.0f, 1.85f * _scale, 0.0f),
            Rotation = new Vector3(Mathf.DegToRad(62.0f), Mathf.DegToRad(-45.0f), 0.0f)
        };
        AddChild(_astrolabePivot);

        Color burnishedBrass = new(0.76f, 0.50f, 0.10f, 1.0f);
        _gears.Clear();
        CreateGear(
            outerRadius: 0.92f * _scale,
            innerRadius: 0.58f * _scale,
            teeth: 12,
            thickness: 0.085f * _scale,
            baseOffset: new Vector3(0.0f, 0.0f, 0.0f),
            liftOffset: new Vector3(0.0f, 0.0f, 0.0f),
            baseTilt: Vector3.Zero,
            speedMultiplier: 1.0f,
            color: burnishedBrass,
            emissionColor: HasteGoldPalette.Secondary,
            baseEmission: 0.85f);

        CreateGear(
            outerRadius: 0.68f * _scale,
            innerRadius: 0.42f * _scale,
            teeth: 10,
            thickness: 0.075f * _scale,
            baseOffset: new Vector3(1.18f * _scale, 0.02f * _scale, 0.36f * _scale),
            liftOffset: new Vector3(1.18f * _scale, 0.04f * _scale, 0.36f * _scale),
            baseTilt: Vector3.Zero,
            speedMultiplier: -1.2f, // -12 / 10 interlocking ratio
            color: burnishedBrass,
            emissionColor: HasteGoldPalette.Secondary,
            baseEmission: 0.80f);

        CreateGear(
            outerRadius: 0.50f * _scale,
            innerRadius: 0.30f * _scale,
            teeth: 8,
            thickness: 0.065f * _scale,
            baseOffset: new Vector3(-0.96f * _scale, -0.02f * _scale, -0.44f * _scale),
            liftOffset: new Vector3(-0.96f * _scale, -0.04f * _scale, -0.44f * _scale),
            baseTilt: Vector3.Zero,
            speedMultiplier: 1.5f, // +12 / 8 interlocking ratio
            color: burnishedBrass,
            emissionColor: HasteGoldPalette.Primary,
            baseEmission: 0.90f);

        // Collect buffed unit positions (TargetPos + any extra affected tiles)
        IReadOnlyList<Vector3> unitPoints = GetBuffTargetPositions();
        _secondarySeals.Clear();
        _speedRings.Clear();
        _sparkColumns.Clear();

        for (int u = 0; u < unitPoints.Count; u++)
        {
            Vector3 unitPos = unitPoints[u];

            if (unitPos.DistanceSquaredTo(Context.TargetPos) >= 0.04f)
            {
                MeshInstance3D secSeal = VfxPrimitives.CreateRuneSeal(
                    0.78f * _scale,
                    HasteGoldPalette,
                    starPoints: 12,
                    spinSpeed: 1.15f,
                    emission: 2.3f);
                secSeal.Position = unitPos + new Vector3(0.0f, 0.055f, 0.0f);
                AddChild(secSeal);
                _secondarySeals.Add(secSeal);
            }

            // 5 ascending golden speed rings spiraling upward around each buffed unit
            for (int r = 0; r < SpeedRingsPerUnit; r++)
            {
                float ringRadius = Mathf.Lerp(0.46f, 0.66f, r / (float)(SpeedRingsPerUnit - 1)) * _scale;
                MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                    ringRadius * 0.72f,
                    ringRadius,
                    HasteGoldPalette,
                    emission: 3.1f);
                ring.Visible = false;
                AddChild(ring);

                StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                    ?? VfxPrimitives.CreateEmissiveMaterial(HasteGoldPalette.Primary, 3.1f);
                ring.MaterialOverride = mat;

                _speedRings.Add(new SpeedRingSpec(
                    ring,
                    mat,
                    unitPos,
                    delay: r * 0.12f,
                    spiralPhase: r * (Mathf.Tau / SpeedRingsPerUnit) + u * 0.9f));
            }

            // Glittering gold-white star-spark column
            CpuParticles3D column = VfxPrimitives.CreateContinuousParticles(
                count: 28,
                lifetime: 0.68f,
                speedMin: 2.4f * _scale,
                speedMax: 4.8f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.19f * _scale,
                startColor: HasteGoldPalette.Core,
                endColor: HasteGoldPalette.Primary,
                gravity: new Vector3(0.0f, 2.2f, 0.0f),
                direction: Vector3.Up,
                spread: 18.0f,
                starSprite: true,
                additive: true);
            column.Position = unitPos + new Vector3(0.0f, 0.18f, 0.0f);
            column.Emitting = false;
            AddChild(column);
            _sparkColumns.Add(column);
        }

        _goldLight = VfxPrimitives.CreateDynamicLight(
            HasteGoldPalette.LightColor,
            energy: 0.0f,
            range: 7.2f * _scale);
        _goldLight.Position = Context.TargetPos + new Vector3(0.0f, 1.15f * _scale, 0.0f);
        AddChild(_goldLight);
    }

    protected override void OnImpactBeat()
    {
        // Subtle crisp FOV punch (-1.2f) as Haste acceleration locks in
        Context.Feel?.Impact(0.14f, 0.22f, -1.2f);

        IReadOnlyList<Vector3> unitPoints = GetBuffTargetPositions();
        for (int i = 0; i < unitPoints.Count; i++)
        {
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: 24,
                lifetime: 0.62f,
                speedMin: 1.6f * _scale,
                speedMax: 4.0f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: HasteGoldPalette.Core,
                endColor: HasteGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.8f, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            burst.Position = unitPoints[i] + new Vector3(0.0f, 0.55f * _scale, 0.0f);
            AddChild(burst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateRuneSeals(t);
        UpdateClockworkGears(t);
        UpdateSpeedRings(t);
        UpdateSparkColumns(t);
        UpdateLight(t);
    }

    private void CreateGear(
        float outerRadius,
        float innerRadius,
        int teeth,
        float thickness,
        Vector3 baseOffset,
        Vector3 liftOffset,
        Vector3 baseTilt,
        float speedMultiplier,
        Color color,
        Color emissionColor,
        float baseEmission)
    {
        ArrayMesh mesh = VfxPrimitives.CreateGearMesh(outerRadius, innerRadius, teeth, thickness);
        StandardMaterial3D mat = new()
        {
            AlbedoColor = color,
            Metallic = 0.85f,
            Roughness = 0.22f,
            EmissionEnabled = true,
            Emission = emissionColor,
            EmissionEnergyMultiplier = baseEmission,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        MeshInstance3D node = new()
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = baseOffset,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        (_astrolabePivot ?? (Node)this).AddChild(node);

        _gears.Add(new GearSpec(node, mat, baseOffset, liftOffset, baseTilt, speedMultiplier, baseEmission));
    }

    private IReadOnlyList<Vector3> GetBuffTargetPositions()
    {
        if (Context.TargetUnitPositions is { Count: > 0 } targets)
        {
            int count = Mathf.Min(targets.Count, MaxBuffedUnits);
            List<Vector3> list = new(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(targets[i]);
            }

            return list;
        }

        IReadOnlyList<Vector3> affected = GetImpactPoints();
        int cap = Mathf.Min(affected.Count, MaxBuffedUnits);
        List<Vector3> result = new(cap);
        for (int i = 0; i < cap; i++)
        {
            result.Add(affected[i]);
        }

        return result;
    }

    private void UpdateRuneSeals(float t)
    {
        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
        float fade = 1.0f - VfxKit.SmoothStep(1.40f, 1.95f, t);
        float sealAlpha = reveal * fade;

        UpdateSingleSeal(_clockSeal, reveal, sealAlpha, 2.8f, t * 0.85f);

        for (int i = 0; i < _secondarySeals.Count; i++)
        {
            UpdateSingleSeal(_secondarySeals[i], reveal, sealAlpha * 0.85f, 2.3f, t * 0.95f);
        }
    }

    private static void UpdateSingleSeal(
        MeshInstance3D? seal,
        float reveal,
        float alpha,
        float baseEmission,
        float yaw)
    {
        if (seal is null)
        {
            return;
        }

        seal.Visible = alpha > 0.01f;
        seal.Scale = Vector3.One * Mathf.Lerp(0.65f, 1.0f, reveal);
        seal.Rotation = new Vector3(0.0f, yaw, 0.0f);

        Color primary = new(
            HasteGoldPalette.Primary.R,
            HasteGoldPalette.Primary.G,
            HasteGoldPalette.Primary.B,
            alpha);
        VfxPrimitives.SetShaderParam(seal, "progress", reveal);
        VfxPrimitives.SetShaderParam(seal, "primary_color", primary);
        VfxPrimitives.SetShaderParam(seal, "emission_strength", baseEmission * alpha);
    }

    private void UpdateClockworkGears(float t)
    {
        // Deterministic integral of angular velocity:
        // Phase 1 (0..0.55): rapidly accelerating; Phase 2 (0.55..1.50): golden blur; Phase 3 (1.50..2.0): graceful slow-down.
        float spinPhase = EvaluateGearSpinIntegral(t);

        float materialize = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));
        float riseT = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.55f));
        float phase3Lift = VfxKit.EaseInOutSine(VfxKit.Clamp01((t - 1.50f) / 0.50f));
        float phase3Fade = 1.0f - VfxKit.SmoothStep(1.50f, 1.98f, t);

        // Energy glow peaks during the Phase 2 golden blur
        float blurGlow = VfxKit.Span(t, 0.50f, 1.55f, soft: 0.20f);

        if (_astrolabePivot is not null)
        {
            _astrolabePivot.Visible = phase3Fade > 0.01f;
            _astrolabePivot.Position = Context.TargetPos + new Vector3(0.0f, (1.85f + 0.28f * phase3Lift) * _scale, 0.0f);
        }

        for (int i = 0; i < _gears.Count; i++)
        {
            GearSpec gear = _gears[i];
            gear.Node.Visible = phase3Fade > 0.01f;

            gear.Node.Position = gear.BaseOffset.Lerp(gear.LiftOffset, riseT);

            float angleY = spinPhase * gear.SpeedMultiplier;
            float scalePulse = materialize * (1.0f + 0.05f * blurGlow);
            gear.Node.Scale = Vector3.One * scalePulse;
            gear.Node.Rotation = new Vector3(
                gear.BaseTilt.X,
                angleY,
                gear.BaseTilt.Z);

            Color albedo = gear.Material.AlbedoColor;
            gear.Material.AlbedoColor = new Color(albedo.R, albedo.G, albedo.B, phase3Fade);
            gear.Material.EmissionEnergyMultiplier = Mathf.Min(1.25f, gear.BaseEmission + 0.35f * blurGlow) * phase3Fade;
        }
    }

    private static float EvaluateGearSpinIntegral(float t)
    {
        const float t1 = 0.55f;
        const float t2 = 1.50f;
        const float t3 = 2.00f;

        const float wStart = 1.2f;
        const float wBlur = 17.5f;
        const float wEnd = 2.0f;

        if (t <= t1)
        {
            // w(s) = wStart + (wBlur - wStart) * (s / t1)^2
            float u = VfxKit.Clamp01(t / t1);
            return wStart * t + ((wBlur - wStart) * t1 / 3.0f) * u * u * u;
        }

        float angleAtT1 = wStart * t1 + ((wBlur - wStart) * t1 / 3.0f);
        if (t <= t2)
        {
            float dt2 = t - t1;
            float ramp = (t - t1) / (t2 - t1);
            // Slight continued boost up to 22 rad/s in the golden blur window
            return angleAtT1 + wBlur * dt2 + 2.25f * dt2 * ramp;
        }

        float d2 = t2 - t1;
        float angleAtT2 = angleAtT1 + wBlur * d2 + 2.25f * d2;
        float wPeak = wBlur + 4.5f;

        float u3 = VfxKit.Clamp01((t - t2) / (t3 - t2));
        float span3 = t3 - t2;
        // Integral of smooth deceleration from wPeak down to wEnd
        return angleAtT2 + span3 * (wPeak * u3 - (wPeak - wEnd) * (u3 * u3 - (u3 * u3 * u3) / 3.0f));
    }

    private void UpdateSpeedRings(float t)
    {
        const float ringWindowStart = 0.55f;
        const float ringTravelDuration = 0.56f;

        for (int i = 0; i < _speedRings.Count; i++)
        {
            SpeedRingSpec ring = _speedRings[i];
            float localT = t - (ringWindowStart + ring.Delay);
            if (localT <= 0.0f || localT >= ringTravelDuration)
            {
                ring.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(localT / ringTravelDuration);
            float easeU = VfxKit.EaseOutCubic(u);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f);

            float spiralAngle = ring.SpiralPhase + u * Mathf.Tau * 1.4f;
            float spiralRadius = 0.09f * _scale * (1.0f - u * 0.5f);
            float height = Mathf.Lerp(0.14f, 2.35f, easeU) * _scale;

            ring.Node.Visible = alpha > 0.01f;
            ring.Node.Position = ring.UnitPos + new Vector3(
                Mathf.Cos(spiralAngle) * spiralRadius,
                height,
                Mathf.Sin(spiralAngle) * spiralRadius);

            float ringScale = Mathf.Lerp(1.18f, 0.78f, u) * (1.0f + 0.12f * Mathf.Sin(u * Mathf.Pi));
            ring.Node.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ring.Node.Rotation = new Vector3(
                0.08f * Mathf.Sin(spiralAngle),
                spiralAngle,
                0.08f * Mathf.Cos(spiralAngle));

            ring.Material.AlbedoColor = new Color(
                HasteGoldPalette.Primary.R,
                HasteGoldPalette.Primary.G,
                HasteGoldPalette.Primary.B,
                alpha);
            ring.Material.EmissionEnergyMultiplier = 3.2f * alpha;
        }
    }

    private void UpdateSparkColumns(float t)
    {
        bool active = t >= 0.55f && t <= 1.45f;
        for (int i = 0; i < _sparkColumns.Count; i++)
        {
            _sparkColumns[i].Emitting = active;
        }
    }

    private void UpdateLight(float t)
    {
        if (_goldLight is null)
        {
            return;
        }

        float phase1 = VfxKit.SmoothStep(0.0f, 0.55f, t) * 1.8f;
        float phase2 = VfxKit.Span(t, 0.52f, 1.55f, soft: 0.22f) * 3.8f;
        float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f) * 3.4f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.50f, 1.98f, t);

        _goldLight.LightEnergy = (phase1 + phase2 + impactSpike) * fadeOut;
    }
}
