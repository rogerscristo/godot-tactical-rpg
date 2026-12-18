using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Tactics Advance White Wind Blue Magic VFX:
/// crisp pearl-mint wind halo spinning around the caster, releasing 6 sweeping luminous
/// white-emerald breeze ribbons arching gracefully across every ally tile in GetImpactPoints(),
/// followed by refreshing mint-white healing updrafts, floating feather/star sparkles,
/// pearl-emerald shock rings, and warm mint illumination.
/// </summary>
[VfxSpell("white_wind")]
public partial class WhiteWindVfx : VfxBaseEffect
{
    private const int BreezeRibbonCount = 6;
    private const int RibbonSampleCount = 16;
    private const int MaxHealedUnits = 3;

    private static readonly VfxPalette PearlMintPalette = new(
        Core: new Color(0.96f, 1.00f, 0.98f, 1.0f),
        Primary: new Color(0.46f, 0.96f, 0.78f, 1.0f),
        Secondary: new Color(0.14f, 0.68f, 0.56f, 1.0f),
        DarkAccent: new Color(0.05f, 0.22f, 0.20f, 1.0f),
        LightColor: new Color(0.64f, 1.00f, 0.86f, 1.0f));

    private static readonly VfxPalette BreezeWhitePalette = new(
        Core: new Color(1.00f, 1.00f, 0.98f, 1.0f),
        Primary: new Color(0.30f, 0.90f, 0.68f, 1.0f),
        Secondary: new Color(0.28f, 0.84f, 0.68f, 1.0f),
        DarkAccent: new Color(0.08f, 0.26f, 0.22f, 1.0f),
        LightColor: new Color(0.74f, 1.00f, 0.88f, 1.0f));

    private sealed class BreezeRibbonSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 TargetAnchor { get; init; }
        public required float StartAngle { get; init; }
        public required float ArcHeight { get; init; }
        public required float LateralCurve { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class UnitWindRig
    {
        public required Vector3 BasePos { get; init; }
        public required MeshInstance3D UpdraftColumn { get; init; }
        public required MeshInstance3D[] ShockRings { get; init; }
        public required CpuParticles3D StarSparkles { get; init; }
    }

    private readonly List<Vector3> _allyPositions = new();
    private readonly List<BreezeRibbonSpec> _breezeRibbons = new();
    private readonly List<UnitWindRig> _unitRigs = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[RibbonSampleCount];

    private float _scale = 1.0f;
    private Vector3 _casterOrigin;
    private MeshInstance3D? _casterHaloSeal;
    private MeshInstance3D? _casterHaloRing;
    private MeshInstance3D? _centralRippleMark;
    private OmniLight3D? _windLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterOrigin = Context.CasterPos + new Vector3(0.0f, 0.90f * _scale, 0.0f);

        CollectAllyPositions();
        SetupCasterHalo();
        SetupBreezeRibbons();
        SetupUnitRigs();

        _windLight = VfxPrimitives.CreateDynamicLight(
            PearlMintPalette.LightColor,
            energy: 0.0f,
            range: 8.0f * _scale);
        _windLight.Position = Context.TargetPos + new Vector3(0.0f, 1.15f * _scale, 0.0f);
        AddChild(_windLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.10f, 0.16f, -0.7f);

        for (int i = 0; i < _allyPositions.Count; i++)
        {
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: i == 0 ? 22 : 14,
                lifetime: 0.72f,
                speedMin: 0.9f * _scale,
                speedMax: 2.5f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: BreezeWhitePalette.Core,
                endColor: PearlMintPalette.Primary,
                gravity: new Vector3(0.0f, 1.35f * _scale, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            burst.Position = _allyPositions[i] + new Vector3(0.0f, 0.75f * _scale, 0.0f);
            AddChild(burst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterHalo(t);
        UpdateBreezeRibbons(t);
        UpdateUnitRigs(t);
        UpdateWindLight(t);
    }

    private void CollectAllyPositions()
    {
        _allyPositions.Clear();

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < impactPoints.Count && _allyPositions.Count < MaxHealedUnits; i++)
        {
            AddUniquePosition(impactPoints[i]);
        }

        if (_allyPositions.Count == 0)
        {
            _allyPositions.Add(Context.TargetPos);
        }
    }

    private void AddUniquePosition(Vector3 candidate)
    {
        float minDist = 1.75f * _scale;
        for (int i = 0; i < _allyPositions.Count; i++)
        {
            if (_allyPositions[i].DistanceTo(candidate) < minDist)
            {
                return;
            }
        }

        _allyPositions.Add(candidate);
    }

    private void SetupCasterHalo()
    {
        _casterHaloSeal = VfxPrimitives.CreateRuneSeal(
            1.10f * _scale,
            PearlMintPalette,
            starPoints: 6,
            spinSpeed: 1.65f,
            emission: 1.85f);
        _casterHaloSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterHaloSeal, "ring_count", 3.0f);
        AddChild(_casterHaloSeal);

        _casterHaloRing = VfxPrimitives.CreateShockRing(
            0.66f * _scale,
            0.88f * _scale,
            BreezeWhitePalette,
            emission: 1.95f);
        _casterHaloRing.Position = _casterOrigin;
        AddChild(_casterHaloRing);
    }

    private void SetupBreezeRibbons()
    {
        for (int i = 0; i < BreezeRibbonCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? PearlMintPalette : BreezeWhitePalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.85f, jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.26f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 4.2f);
            ribbon.Visible = false;
            AddChild(ribbon);

            Vector3 targetTile = _allyPositions[i % _allyPositions.Count];
            float curveSign = i % 2 == 0 ? 1.0f : -1.0f;

            _breezeRibbons.Add(new BreezeRibbonSpec
            {
                Mesh = ribbon,
                TargetAnchor = targetTile,
                StartAngle = (i / (float)BreezeRibbonCount) * Mathf.Tau,
                ArcHeight = (1.35f + 0.35f * (i % 3)) * _scale,
                LateralCurve = curveSign * (0.75f + 0.22f * (i % 2)) * _scale,
                Delay = i * 0.045f
            });
        }
    }

    private void SetupUnitRigs()
    {
        _centralRippleMark = VfxPrimitives.CreateGroundMark(
            1.75f * _scale,
            PearlMintPalette,
            patternType: 4,
            emission: 1.10f);
        _centralRippleMark.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        VfxPrimitives.SetShaderParam(_centralRippleMark, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_centralRippleMark, "fade", 0.0f);
        _centralRippleMark.Visible = false;
        AddChild(_centralRippleMark);

        for (int i = 0; i < _allyPositions.Count; i++)
        {
            Vector3 pos = _allyPositions[i];

            MeshInstance3D updraft = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.72f * _scale,
                bottomRadius: 0.44f * _scale,
                height: 2.25f * _scale,
                palette: PearlMintPalette,
                emission: 1.15f,
                scroll: new Vector2(0.35f, -1.55f));
            updraft.Position = pos + new Vector3(0.0f, 1.12f * _scale, 0.0f);
            VfxPrimitives.SetShaderParam(updraft, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(updraft, "fresnel_power", 1.65f);
            VfxPrimitives.SetShaderParam(updraft, "hollow_center", 0.78f);
            updraft.Visible = false;
            AddChild(updraft);

            MeshInstance3D[] shockRings = new MeshInstance3D[2];
            for (int r = 0; r < 2; r++)
            {
                VfxPalette ringPal = r == 0 ? PearlMintPalette : BreezeWhitePalette;
                MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                    0.40f * _scale,
                    0.62f * _scale,
                    ringPal,
                    emission: 1.85f);
                ring.Position = pos + new Vector3(0.0f, 0.25f * _scale, 0.0f);
                ring.Visible = false;
                AddChild(ring);
                shockRings[r] = ring;
            }

            CpuParticles3D sparkles = VfxPrimitives.CreateContinuousParticles(
                count: 16,
                lifetime: 0.95f,
                speedMin: 0.45f * _scale,
                speedMax: 1.25f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: BreezeWhitePalette.Core,
                endColor: PearlMintPalette.Primary,
                gravity: new Vector3(0.0f, 1.15f * _scale, 0.0f),
                direction: Vector3.Up,
                spread: 32.0f,
                starSprite: true,
                additive: true);
            sparkles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
            sparkles.EmissionRingRadius = 0.65f * _scale;
            sparkles.EmissionRingInnerRadius = 0.20f * _scale;
            sparkles.EmissionRingHeight = 0.40f * _scale;
            sparkles.Position = pos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            sparkles.Emitting = false;
            AddChild(sparkles);

            _unitRigs.Add(new UnitWindRig
            {
                BasePos = pos,
                UpdraftColumn = updraft,
                ShockRings = shockRings,
                StarSparkles = sparkles
            });
        }
    }

    private void UpdateCasterHalo(float t)
    {
        float haloSpan = VfxKit.Span(t, 0.0f, 0.95f, 0.18f);
        float openU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));

        if (_casterHaloSeal is not null)
        {
            _casterHaloSeal.Visible = haloSpan > 0.01f;
            _casterHaloSeal.Scale = Vector3.One * Mathf.Max(0.1f, openU);
            _casterHaloSeal.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterHaloSeal, "progress", VfxKit.Clamp01(t / 0.25f));
            VfxPrimitives.SetShaderParam(_casterHaloSeal, "emission_strength", 1.85f * haloSpan);
            VfxPrimitives.SetShaderParam(_casterHaloSeal, "primary_color", new Color(PearlMintPalette.Primary.R, PearlMintPalette.Primary.G, PearlMintPalette.Primary.B, haloSpan));
        }

        if (_casterHaloRing is not null)
        {
            _casterHaloRing.Visible = haloSpan > 0.01f;
            float ringScale = Mathf.Lerp(0.45f, 1.35f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.50f)));
            _casterHaloRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _casterHaloRing.Position = _casterOrigin + new Vector3(0.0f, Mathf.Sin(t * 6.0f) * 0.08f * _scale, 0.0f);
            _casterHaloRing.RotationDegrees = new Vector3(12.0f * Mathf.Sin(t * 5.0f), t * 260.0f, 10.0f * Mathf.Cos(t * 4.5f));
            if (_casterHaloRing.MaterialOverride is StandardMaterial3D mat)
            {
                float ringAlpha = haloSpan * 0.50f;
                mat.AlbedoColor = new Color(BreezeWhitePalette.Core.R, BreezeWhitePalette.Core.G, BreezeWhitePalette.Core.B, ringAlpha);
                mat.EmissionEnergyMultiplier = 1.95f * ringAlpha;
            }
        }
    }

    private void UpdateBreezeRibbons(float t)
    {
        float skyLiftU = VfxKit.SmoothStep(1.58f, 2.18f, t);

        for (int i = 0; i < _breezeRibbons.Count; i++)
        {
            BreezeRibbonSpec spec = _breezeRibbons[i];
            float span = VfxKit.Span(t, spec.Delay, 2.18f, 0.20f);
            if (span <= 0.01f)
            {
                spec.Mesh.Visible = false;
                continue;
            }

            float travelU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - spec.Delay) / 0.65f));
            Vector3 haloStart = _casterOrigin + new Vector3(
                Mathf.Cos(spec.StartAngle + t * 2.8f) * 0.72f * _scale,
                0.08f * _scale,
                Mathf.Sin(spec.StartAngle + t * 2.8f) * 0.72f * _scale);
            Vector3 targetHover = spec.TargetAnchor + new Vector3(0.0f, (0.85f + 1.9f * skyLiftU) * _scale, 0.0f);

            Vector3 dir = targetHover - haloStart;
            Vector3 side = dir.LengthSquared() > 0.01f
                ? VfxKit.HorizontalPerpendicular(dir)
                : new Vector3(Mathf.Cos(spec.StartAngle), 0.0f, Mathf.Sin(spec.StartAngle));

            // When self-casting on same tile, ensure graceful sweeping loop around caster/target
            bool sameSpot = new Vector2(dir.X, dir.Z).LengthSquared() < 0.05f;
            float headU = travelU;
            float tailU = VfxKit.SmoothStep(0.60f, 1.95f, t) * 0.65f;

            for (int s = 0; s < RibbonSampleCount; s++)
            {
                float frac = s / (float)(RibbonSampleCount - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                Vector3 pt;
                if (sameSpot)
                {
                    float orbitAngle = spec.StartAngle + u * Mathf.Tau * 1.15f + t * 2.2f;
                    float orbitR = Mathf.Lerp(0.70f, 1.15f, Mathf.Sin(u * Mathf.Pi)) * _scale;
                    pt = spec.TargetAnchor + new Vector3(
                        Mathf.Cos(orbitAngle) * orbitR,
                        (0.45f + u * 1.45f + skyLiftU * 1.6f) * _scale,
                        Mathf.Sin(orbitAngle) * orbitR);
                }
                else
                {
                    Vector3 arc = VfxKit.ArcPoint(haloStart, targetHover, spec.ArcHeight, u);
                    float swirl = Mathf.Sin(u * Mathf.Pi) * spec.LateralCurve;
                    float wave = Mathf.Sin(u * Mathf.Tau * 1.5f - t * 5.0f + i) * 0.14f * _scale;
                    pt = arc + side * (swirl + wave) + Vector3.Up * (skyLiftU * frac * 1.35f * _scale);
                }

                _ribbonBuffer[s] = pt;
            }

            spec.Mesh.Visible = true;
            float widthFade = span * (1.0f - 0.55f * skyLiftU);
            VfxPrimitives.UpdateRibbon(spec.Mesh, _ribbonBuffer, 0.08f * _scale * widthFade, 0.24f * _scale * widthFade);
            VfxPrimitives.SetShaderParam(spec.Mesh, "alpha_scale", 0.88f * span);
            VfxPrimitives.SetShaderParam(spec.Mesh, "emission_strength", 1.85f * span);
        }
    }

    private void UpdateUnitRigs(float t)
    {
        float updraftSpan = VfxKit.Span(t, 0.48f, 1.98f, 0.26f);
        float sealSpan = VfxKit.Span(t, 0.42f, 1.85f, 0.22f);
        float dissolve = VfxKit.SmoothStep(1.60f, 2.15f, t);
        bool emitSparkles = t >= 0.50f && t <= 1.68f;

        if (_centralRippleMark is not null)
        {
            if (sealSpan <= 0.01f)
            {
                _centralRippleMark.Visible = false;
            }
            else
            {
                float openU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.42f) / 0.30f));
                _centralRippleMark.Visible = true;
                _centralRippleMark.Scale = Vector3.One * Mathf.Max(0.1f, openU);
                VfxPrimitives.SetShaderParam(_centralRippleMark, "progress", openU);
                VfxPrimitives.SetShaderParam(_centralRippleMark, "fade", sealSpan);
                VfxPrimitives.SetShaderParam(_centralRippleMark, "emission_strength", 1.10f * sealSpan);
                VfxPrimitives.SetShaderParam(_centralRippleMark, "time_offset", t);
            }
        }

        for (int i = 0; i < _unitRigs.Count; i++)
        {
            UnitWindRig rig = _unitRigs[i];
            rig.StarSparkles.Emitting = emitSparkles;

            // Updraft cylinder
            if (updraftSpan <= 0.01f || dissolve >= 0.995f)
            {
                rig.UpdraftColumn.Visible = false;
            }
            else
            {
                float riseScale = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.48f) / 0.35f));
                rig.UpdraftColumn.Visible = true;
                rig.UpdraftColumn.Scale = new Vector3(
                    Mathf.Lerp(0.65f, 1.08f, riseScale),
                    Mathf.Lerp(0.25f, 1.05f + 0.35f * dissolve, riseScale),
                    Mathf.Lerp(0.65f, 1.08f, riseScale));
                rig.UpdraftColumn.Rotation = new Vector3(0.0f, t * 1.65f * (i % 2 == 0 ? 1.0f : -1.0f), 0.0f);
                VfxPrimitives.SetShaderParam(rig.UpdraftColumn, "alpha_scale", 0.26f * updraftSpan);
                VfxPrimitives.SetShaderParam(rig.UpdraftColumn, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(rig.UpdraftColumn, "emission_strength", 1.15f * updraftSpan);
            }

            // Ascending shock rings
            for (int r = 0; r < rig.ShockRings.Length; r++)
            {
                MeshInstance3D ring = rig.ShockRings[r];
                float start = 0.62f + r * 0.28f;
                const float ringDur = 0.95f;
                float age = t - start;
                if (age <= 0.0f || age >= ringDur)
                {
                    ring.Visible = false;
                    continue;
                }

                float u = VfxKit.Clamp01(age / ringDur);
                float alpha = VfxKit.Span(u, 0.0f, 1.0f, 0.25f) * (1.0f - dissolve) * 0.50f;
                float expand = Mathf.Lerp(0.75f, 1.65f, VfxKit.EaseOutCubic(u));

                ring.Visible = alpha > 0.01f;
                ring.Position = rig.BasePos + new Vector3(0.0f, (0.20f + 1.85f * u) * _scale, 0.0f);
                ring.Scale = new Vector3(expand, 1.0f, expand);
                ring.Rotation = new Vector3(0.0f, t * (r == 0 ? 1.8f : -1.8f), 0.0f);

                if (ring.MaterialOverride is StandardMaterial3D mat)
                {
                    VfxPalette pal = r == 0 ? PearlMintPalette : BreezeWhitePalette;
                    mat.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, alpha);
                    mat.EmissionEnergyMultiplier = 1.85f * alpha;
                }
            }
        }
    }

    private void UpdateWindLight(float t)
    {
        if (_windLight is null)
        {
            return;
        }

        float baseGlow = 0.95f * VfxKit.Span(t, 0.05f, 2.05f, 0.30f);
        float impactBloom = 0.65f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f);
        _windLight.LightEnergy = Mathf.Min(1.25f, baseGlow + impactBloom);
    }
}
