using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball Kienzan (Destructo Disc) VFX: a razor-sharp blazing golden-yellow saw-blade energy disc
/// spins at shrieking high RPM overhead, hurls dead-flat across the target line trailing a wide golden
/// ribbon wake, slices cleanly through the target with a blinding horizontal razor-cut slash arc, and
/// spins out into the distance before vanishing in a bright golden spark burst.
/// </summary>
[VfxSpell("destructo_disc")]
public partial class DestructoDiscVfx : VfxBaseEffect
{
    private const float ChargeEnd = 0.55f;
    private const float LineSweepEnd = 1.05f;
    private const float Phase2End = 1.35f;
    private const float VanishTime = 1.65f;
    private const float DiscSpinRadPerSec = 30.0f;
    private const int TrailSamples = 16;
    private const float TrailWindowSeconds = 0.22f;

    private static readonly VfxPalette DiscGoldPalette = new(
        Core: new Color(1.00f, 1.00f, 0.94f, 1.0f),
        Primary: new Color(1.00f, 0.86f, 0.14f, 1.0f),
        Secondary: new Color(1.00f, 0.56f, 0.06f, 1.0f),
        DarkAccent: new Color(0.28f, 0.14f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.36f, 1.0f));

    private static readonly VfxPalette WhiteCorePalette = new(
        Core: Colors.White,
        Primary: new Color(1.00f, 0.98f, 0.72f, 1.0f),
        Secondary: new Color(1.00f, 0.82f, 0.18f, 1.0f),
        DarkAccent: new Color(0.32f, 0.20f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.96f, 0.74f, 1.0f));

    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];
    private readonly List<MeshInstance3D> _lineSlashRings = new();

    private float _scale;
    private Vector3 _overheadPos;
    private Vector3 _sliceTargetPos;
    private Vector3 _lineEndPos;
    private Vector3 _farVanishPos;
    private Vector3 _forwardDir;
    private bool _vanishBurstSpawned;

    private Node3D? _discRoot;
    private MeshInstance3D? _sawGearMesh;
    private StandardMaterial3D? _sawGearMat;
    private MeshInstance3D? _outerRimRing;
    private MeshInstance3D? _innerBuzzRing;
    private MeshInstance3D? _whiteCoreDisc;
    private CpuParticles3D? _discSparks;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _wakeRibbon;
    private MeshInstance3D? _targetSlashArc;
    private MeshInstance3D? _impactShockRing;
    private MeshInstance3D? _vanishFlareSphere;
    private MeshInstance3D? _vanishShockRing;
    private OmniLight3D? _discLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.85f;
        _scale = Mathf.Max(0.45f, Context.Scale);
        _vanishBurstSpawned = false;

        ComputeTrajectory();
        SetupDiscAssembly();
        SetupWakeAndSlice();
        SetupVanishAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.28f, -2.2f);

        SpawnGoldenBurst(_sliceTargetPos, count: 52, speedMin: 3.4f, speedMax: 9.2f, spread: 165.0f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            Vector3 pt = points[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            SpawnGoldenBurst(pt + Vector3.Up * (1.05f * _scale), count: 14, speedMin: 2.0f, speedMax: 5.4f, spread: 140.0f);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateDiscAndSparks(t);
        UpdateWakeRibbon(t);
        UpdateTargetSlice(t);
        UpdateVanish(t);
        UpdateLights(t);
    }

    private void ComputeTrajectory()
    {
        _overheadPos = Context.CasterPos + Vector3.Up * (1.9f * _scale);
        _sliceTargetPos = Context.TargetPos + Vector3.Up * (1.05f * _scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float targetDist = flatDelta.Length();

        if (targetDist < 0.35f)
        {
            _forwardDir = Vector3.Forward;
            Vector3 backStart = Context.TargetPos - _forwardDir * (3.6f * _scale);
            _overheadPos = backStart + Vector3.Up * (1.9f * _scale);
            targetDist = 3.6f * _scale;
        }
        else
        {
            _forwardDir = flatDelta / targetDist;
        }

        // At ImpactTime = 0.85s, normalized sweep u = (0.85 - 0.55) / (1.05 - 0.55) = 0.60.
        // Place lineEndPos so the disc slices squarely through TargetPos right at t = 0.85s.
        const float impactSweepU = (0.85f - ChargeEnd) / (LineSweepEnd - ChargeEnd);
        float totalSweepDist = targetDist / impactSweepU;

        // Also ensure line sweep reaches past any line AoE points ahead of TargetPos.
        IReadOnlyList<Vector3> points = GetImpactPoints();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 offset = points[i] - new Vector3(_overheadPos.X, points[i].Y, _overheadPos.Z);
            float proj = new Vector3(offset.X, 0.0f, offset.Z).Dot(_forwardDir);
            if (proj + 1.1f * _scale > totalSweepDist)
            {
                totalSweepDist = proj + 1.1f * _scale;
            }
        }

        _lineEndPos = new Vector3(_overheadPos.X, _sliceTargetPos.Y, _overheadPos.Z) + _forwardDir * totalSweepDist;
        _farVanishPos = _lineEndPos + _forwardDir * (5.2f * _scale);
    }

    private void SetupDiscAssembly()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.78f * _scale,
            DiscGoldPalette,
            starPoints: 6,
            spinSpeed: 2.6f,
            emission: 2.6f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        _discRoot = new Node3D
        {
            Position = _overheadPos
        };
        AddChild(_discRoot);

        // Flat, razor-sharp saw-blade energy disc (24 teeth)
        _sawGearMat = VfxPrimitives.CreateEmissiveMaterial(
            DiscGoldPalette.Primary,
            emissionEnergy: 4.4f,
            additive: true,
            unshaded: true);
        _sawGearMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _sawGearMesh = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(0.85f * _scale, 0.42f * _scale, 24, 0.04f * _scale),
            MaterialOverride = _sawGearMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _discRoot.AddChild(_sawGearMesh);

        // Bright concentric outer razor ring and inner buzz ring
        _outerRimRing = VfxPrimitives.CreateShockRing(
            0.56f * _scale,
            0.88f * _scale,
            DiscGoldPalette,
            emission: 4.8f);
        _outerRimRing.Position = new Vector3(0.0f, 0.01f * _scale, 0.0f);
        _discRoot.AddChild(_outerRimRing);

        _innerBuzzRing = VfxPrimitives.CreateShockRing(
            0.24f * _scale,
            0.44f * _scale,
            WhiteCorePalette,
            emission: 5.2f);
        _innerBuzzRing.Position = new Vector3(0.0f, 0.015f * _scale, 0.0f);
        _discRoot.AddChild(_innerBuzzRing);

        // Blinding white core disc flattened onto the Kienzan plane
        _whiteCoreDisc = VfxPrimitives.CreateEnergySphere(
            0.42f * _scale,
            WhiteCorePalette,
            emission: 6.0f,
            displaceAmp: 0.02f * _scale);
        _whiteCoreDisc.Scale = new Vector3(1.0f, 0.11f, 1.0f);
        _discRoot.AddChild(_whiteCoreDisc);

        // Continuous golden sparks flung centrifugally from the spinning saw disc
        _discSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.36f,
            speedMin: 2.2f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: WhiteCorePalette.Core,
            endColor: DiscGoldPalette.Secondary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _discSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _discSparks.EmissionRingRadius = 0.82f * _scale;
        _discSparks.EmissionRingInnerRadius = 0.48f * _scale;
        _discSparks.EmissionRingHeight = 0.06f * _scale;
        _discSparks.EmissionRingAxis = Vector3.Up;
        _discRoot.AddChild(_discSparks);
    }

    private void SetupWakeAndSlice()
    {
        // Wide golden horizontal ribbon wake trailing the hurled disc
        _wakeRibbon = VfxPrimitives.CreateDynamicRibbon(DiscGoldPalette, emission: 3.9f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_wakeRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_wakeRibbon, "fade_ends", 0.10f);
        _wakeRibbon.Visible = false;
        AddChild(_wakeRibbon);

        // Blinding horizontal razor-cut slash arc at TargetPos
        _targetSlashArc = VfxPrimitives.CreateSlashArc(
            radius: 1.55f * _scale,
            arcAngleDeg: 215.0f,
            thickness: 0.46f * _scale,
            palette: WhiteCorePalette,
            emission: 5.2f);
        _targetSlashArc.Transform = new Transform3D(BuildYawBasis(_forwardDir), _sliceTargetPos);
        _targetSlashArc.Visible = false;
        AddChild(_targetSlashArc);

        _impactShockRing = VfxPrimitives.CreateShockRing(
            0.34f * _scale,
            0.68f * _scale,
            DiscGoldPalette,
            emission: 4.4f);
        _impactShockRing.Position = _sliceTargetPos;
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        // Secondary crisp golden rings on additional line tiles
        _lineSlashRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            Vector3 pt = points[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.48f * _scale, DiscGoldPalette, emission: 3.6f);
            ring.Position = pt + Vector3.Up * (1.05f * _scale);
            ring.Visible = false;
            AddChild(ring);
            _lineSlashRings.Add(ring);
        }
    }

    private void SetupVanishAndLights()
    {
        _vanishFlareSphere = VfxPrimitives.CreateEnergySphere(
            0.75f * _scale,
            WhiteCorePalette,
            emission: 5.4f,
            displaceAmp: 0.06f * _scale);
        _vanishFlareSphere.Position = _farVanishPos;
        _vanishFlareSphere.Visible = false;
        AddChild(_vanishFlareSphere);

        _vanishShockRing = VfxPrimitives.CreateShockRing(
            0.30f * _scale,
            0.64f * _scale,
            DiscGoldPalette,
            emission: 4.2f);
        _vanishShockRing.Position = _farVanishPos;
        _vanishShockRing.Visible = false;
        AddChild(_vanishShockRing);

        _discLight = VfxPrimitives.CreateDynamicLight(DiscGoldPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _discLight.Position = _overheadPos;
        AddChild(_discLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(WhiteCorePalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _impactLight.Position = _sliceTargetPos;
        AddChild(_impactLight);
    }

    private Vector3 EvaluateDiscPos(float t)
    {
        if (t <= ChargeEnd)
        {
            float bob = Mathf.Sin(t * 24.0f) * 0.03f * _scale;
            return _overheadPos + Vector3.Up * bob;
        }

        if (t <= LineSweepEnd)
        {
            float u = VfxKit.Clamp01((t - ChargeEnd) / (LineSweepEnd - ChargeEnd));
            // Drop cleanly into flat slicing plane in the first 25% of the throw, then slice dead-flat
            float yDrop = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.25f));
            Vector3 horizontal = new Vector3(_overheadPos.X, _sliceTargetPos.Y, _overheadPos.Z).Lerp(_lineEndPos, u);
            horizontal.Y = Mathf.Lerp(_overheadPos.Y, _sliceTargetPos.Y, yDrop);
            return horizontal;
        }

        float outU = VfxKit.Clamp01((t - LineSweepEnd) / (VanishTime - LineSweepEnd));
        return _lineEndPos.Lerp(_farVanishPos, VfxKit.EaseOutQuad(outU));
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.16f));
        float fade = 1.0f - VfxKit.SmoothStep(ChargeEnd - 0.10f, ChargeEnd + 0.18f, t);
        float prog = VfxKit.Clamp01(t / 0.16f) * fade;

        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * open;
        _casterSeal.Rotation = new Vector3(0.0f, t * 3.8f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
    }

    private void UpdateDiscAndSparks(float t)
    {
        if (_discRoot is null)
        {
            return;
        }

        if (t >= VanishTime + 0.08f)
        {
            _discRoot.Visible = false;
            if (_discSparks is not null)
            {
                _discSparks.Emitting = false;
            }
            return;
        }

        Vector3 pos = EvaluateDiscPos(t);
        float chargeGrow = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.20f));
        float vanishShrink = 1.0f - VfxKit.SmoothStep(VanishTime - 0.12f, VanishTime + 0.04f, t);
        float scaleFactor = chargeGrow * vanishShrink;

        _discRoot.Visible = scaleFactor > 0.01f;
        _discRoot.Position = pos;
        _discRoot.Scale = Vector3.One * Mathf.Max(0.02f, scaleFactor);
        _discRoot.Rotation = new Vector3(0.0f, t * DiscSpinRadPerSec, 0.0f);

        float flicker = 0.92f + 0.16f * VfxKit.Flicker(t, 28.0f);
        float intensity = scaleFactor * flicker;

        if (_sawGearMat is not null)
        {
            _sawGearMat.AlbedoColor = new Color(
                DiscGoldPalette.Primary.R,
                DiscGoldPalette.Primary.G,
                DiscGoldPalette.Primary.B,
                intensity);
            _sawGearMat.EmissionEnergyMultiplier = 4.5f * intensity;
        }

        ApplyRingAlpha(_outerRimRing, DiscGoldPalette.Primary, intensity, 4.8f);
        ApplyRingAlpha(_innerBuzzRing, WhiteCorePalette.Core, intensity, 5.2f);
        VfxPrimitives.SetShaderParam(_whiteCoreDisc, "alpha_scale", intensity);
        VfxPrimitives.SetShaderParam(_whiteCoreDisc, "emission_strength", 6.0f * intensity);

        if (_discSparks is not null)
        {
            _discSparks.Emitting = t >= 0.06f && t < VanishTime - 0.04f;
        }
    }

    private void UpdateWakeRibbon(float t)
    {
        if (_wakeRibbon is null)
        {
            return;
        }

        if (t <= ChargeEnd + 0.01f || t > VanishTime + 0.18f)
        {
            _wakeRibbon.Visible = false;
            return;
        }

        float tEnd = Mathf.Min(t, VanishTime);
        float tStart = Mathf.Max(ChargeEnd, t - TrailWindowSeconds);
        if (tEnd - tStart < 0.015f)
        {
            _wakeRibbon.Visible = false;
            return;
        }

        for (int i = 0; i < TrailSamples; i++)
        {
            float frac = i / (float)(TrailSamples - 1);
            float sampleT = Mathf.Lerp(tStart, tEnd, frac);
            _trailBuffer[i] = EvaluateDiscPos(sampleT);
        }

        float fadeOut = 1.0f - VfxKit.SmoothStep(VanishTime - 0.08f, VanishTime + 0.18f, t);
        _wakeRibbon.Visible = fadeOut > 0.01f;
        VfxPrimitives.UpdateRibbon(_wakeRibbon, _trailBuffer, 0.22f * _scale, 1.48f * _scale);
        VfxPrimitives.SetShaderParam(_wakeRibbon, "alpha_scale", 0.92f * fadeOut);
        VfxPrimitives.SetShaderParam(_wakeRibbon, "emission_strength", 4.0f * fadeOut);
    }

    private void UpdateTargetSlice(float t)
    {
        float sliceAge = t - (ImpactTime - 0.03f);
        if (_targetSlashArc is not null)
        {
            float alpha = VfxKit.Span(t, ImpactTime - 0.03f, Phase2End + 0.12f, soft: 0.06f);
            if (sliceAge < 0.0f || alpha <= 0.01f)
            {
                _targetSlashArc.Visible = false;
            }
            else
            {
                _targetSlashArc.Visible = true;
                float sweep = VfxKit.EaseOutCubic(VfxKit.Clamp01(sliceAge / 0.16f));
                VfxPrimitives.SetShaderParam(_targetSlashArc, "progress", sweep);
                VfxPrimitives.SetShaderParam(_targetSlashArc, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_targetSlashArc, "emission_strength", 5.4f);
            }
        }

        if (_impactShockRing is not null)
        {
            float ringAge = t - ImpactTime;
            float u = VfxKit.Clamp01(ringAge / 0.45f);
            float alpha = ringAge >= 0.0f ? (1.0f - VfxKit.EaseOutQuad(u)) : 0.0f;
            _impactShockRing.Visible = ringAge >= 0.0f && u < 0.98f;
            float s = Mathf.Lerp(0.45f, 3.1f, VfxKit.EaseOutCubic(u));
            _impactShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_impactShockRing, WhiteCorePalette.Core, alpha, 4.4f);
        }

        for (int i = 0; i < _lineSlashRings.Count; i++)
        {
            MeshInstance3D ring = _lineSlashRings[i];
            float delay = 0.04f * i;
            float ringAge = t - (ImpactTime - 0.08f + delay);
            float u = VfxKit.Clamp01(ringAge / 0.38f);
            float alpha = ringAge >= 0.0f ? (1.0f - VfxKit.EaseOutQuad(u)) : 0.0f;
            ring.Visible = ringAge >= 0.0f && u < 0.98f;
            float s = Mathf.Lerp(0.4f, 2.2f, VfxKit.EaseOutCubic(u));
            ring.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(ring, DiscGoldPalette.Primary, alpha, 3.6f);
        }
    }

    private void UpdateVanish(float t)
    {
        if (t >= VanishTime && !_vanishBurstSpawned)
        {
            _vanishBurstSpawned = true;
            SpawnGoldenBurst(_farVanishPos, count: 44, speedMin: 2.6f, speedMax: 7.4f, spread: 180.0f);
        }

        float age = t - VanishTime;
        if (_vanishFlareSphere is not null)
        {
            if (age < 0.0f || age > 0.42f)
            {
                _vanishFlareSphere.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / 0.42f);
                float alpha = VfxKit.Bell(age, 0.02f, 0.14f);
                _vanishFlareSphere.Visible = alpha > 0.01f;
                _vanishFlareSphere.Scale = Vector3.One * Mathf.Lerp(0.45f, 2.15f, VfxKit.EaseOutCubic(u));
                VfxPrimitives.SetShaderParam(_vanishFlareSphere, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_vanishFlareSphere, "dissolve", u * 0.85f);
            }
        }

        if (_vanishShockRing is not null)
        {
            float u = VfxKit.Clamp01(age / 0.42f);
            float alpha = age >= 0.0f ? (1.0f - VfxKit.EaseOutQuad(u)) : 0.0f;
            _vanishShockRing.Visible = age >= 0.0f && u < 0.98f;
            float s = Mathf.Lerp(0.5f, 2.8f, VfxKit.EaseOutCubic(u));
            _vanishShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyRingAlpha(_vanishShockRing, DiscGoldPalette.Primary, alpha, 4.2f);
        }
    }

    private void UpdateLights(float t)
    {
        if (_discLight is not null)
        {
            _discLight.Position = EvaluateDiscPos(Mathf.Min(t, VanishTime));
            float chargeRamp = VfxKit.SmoothStep(0.0f, 0.25f, t);
            float vanishFade = 1.0f - VfxKit.SmoothStep(VanishTime - 0.05f, Duration - 0.08f, t);
            float flashBoost = VfxKit.Bell(t - VanishTime, 0.02f, 0.14f) * 3.8f;
            _discLight.LightEnergy = (3.4f * chargeRamp + flashBoost) * vanishFade;
        }

        if (_impactLight is not null)
        {
            float impactFlash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.02f, 0.22f) * 6.5f : 0.0f;
            float tailFade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.08f, t);
            _impactLight.LightEnergy = impactFlash * tailFade;
        }
    }

    private void SpawnGoldenBurst(Vector3 pos, int count, float speedMin, float speedMax, float spread)
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: count,
            lifetime: 0.56f,
            speedMin: speedMin * _scale,
            speedMax: speedMax * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: WhiteCorePalette.Core,
            endColor: DiscGoldPalette.Secondary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            spread: spread,
            starSprite: true,
            additive: true);
        burst.Position = pos;
        AddChild(burst);
    }

    private static Basis BuildYawBasis(Vector3 forwardDir)
    {
        Vector3 fwd = new Vector3(forwardDir.X, 0.0f, forwardDir.Z);
        if (fwd.LengthSquared() < 1e-6f)
        {
            fwd = Vector3.Forward;
        }
        else
        {
            fwd = fwd.Normalized();
        }

        Vector3 right = fwd.Cross(Vector3.Up).Normalized();
        return new Basis(right, Vector3.Up, -fwd);
    }

    private static void ApplyRingAlpha(MeshInstance3D? ring, Color tint, float alpha, float baseEmission)
    {
        if (ring?.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
