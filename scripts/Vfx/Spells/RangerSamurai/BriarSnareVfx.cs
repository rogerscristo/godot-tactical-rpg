using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Geomancer / Nature Tanglevine / Briar Snare VFX: blooms a vibrant emerald-jade 5-point nature
/// sigil and mossy ground mark under the target, violently erupts 10 thin inward-coiled briar spikes
/// and 4 helically rising emerald vine ribbons with emerald leaf and golden pollen star bursts,
/// then retracts and dissolves the snare back into the earth.
/// </summary>
[VfxSpell("briar_snare")]
public partial class BriarSnareVfx : VfxBaseEffect
{
    private const int BriarSpikeCount = 10;
    private const int VineRibbonCount = 4;
    private const int VineSampleCount = 18;
    private const int MaxSecondaryMarks = 8;

    private static readonly VfxPalette BriarEmeraldPalette = new(
        Core: new Color(0.88f, 1.00f, 0.66f, 1.0f),
        Primary: new Color(0.09f, 0.65f, 0.25f, 1.0f),
        Secondary: new Color(0.03f, 0.20f, 0.09f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.08f, 1.0f),
        LightColor: new Color(0.46f, 1.00f, 0.58f, 1.0f));

    private static readonly VfxPalette VineRibbonPalette = new(
        Core: new Color(0.95f, 1.00f, 0.70f, 1.0f),
        Primary: new Color(0.24f, 0.96f, 0.48f, 1.0f),
        Secondary: new Color(0.08f, 0.56f, 0.26f, 1.0f),
        DarkAccent: new Color(0.03f, 0.16f, 0.09f, 1.0f),
        LightColor: new Color(0.54f, 1.00f, 0.64f, 1.0f));

    private static readonly VfxPalette PoisonVioletVinePalette = new(
        Core: new Color(0.92f, 0.78f, 1.00f, 1.0f),
        Primary: new Color(0.58f, 0.18f, 0.85f, 1.0f),
        Secondary: new Color(0.28f, 0.06f, 0.48f, 1.0f),
        DarkAccent: new Color(0.08f, 0.02f, 0.16f, 1.0f),
        LightColor: new Color(0.72f, 0.38f, 0.95f, 1.0f));

    private static readonly Color GoldenPollenCore = new(1.00f, 0.94f, 0.44f, 1.0f);
    private static readonly Color GoldenPollenEdge = new(0.94f, 0.70f, 0.12f, 1.0f);

    private sealed class BriarSpike
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Material Material { get; init; }
        public required Vector3 AnchorPos { get; init; }
        public required Vector3 AimDir { get; init; }
        public required float Height { get; init; }
        public required float Roll { get; init; }
        public required float StartTime { get; init; }
        public required float CurlPhase { get; init; }
    }

    private sealed class VineRibbon
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 Center { get; init; }
        public required float BaseAngle { get; init; }
        public required float StartTime { get; init; }
        public required float BaseRadius { get; init; }
        public required float TopRadius { get; init; }
        public required float MaxHeight { get; init; }
    }

    private readonly List<BriarSpike> _spikes = new();
    private readonly List<VineRibbon> _vines = new();
    private readonly List<MeshInstance3D> _secondaryMarks = new();
    private readonly Vector3[] _vinePoints = new Vector3[VineSampleCount];

    private float _scale;
    private MeshInstance3D? _natureSeal;
    private MeshInstance3D? _mossMark;
    private MeshInstance3D? _gatherRing;
    private MeshInstance3D? _impactRing;
    private CpuParticles3D? _pollenDrift;
    private OmniLight3D? _emeraldLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        SetupPhase1NatureMarks();
        SetupPhase2BriarSpikes();
        SetupPhase2VineRibbons();

        _pollenDrift = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.78f,
            speedMin: 0.5f * _scale,
            speedMax: 1.5f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: GoldenPollenCore,
            endColor: new Color(BriarEmeraldPalette.Primary.R, BriarEmeraldPalette.Primary.G, BriarEmeraldPalette.Primary.B, 0.0f),
            gravity: new Vector3(0.0f, 1.35f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: true,
            additive: true);
        _pollenDrift.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _pollenDrift.EmissionRingRadius = 0.95f * _scale;
        _pollenDrift.EmissionRingInnerRadius = 0.20f * _scale;
        _pollenDrift.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _pollenDrift.Emitting = false;
        AddChild(_pollenDrift);

        _emeraldLight = VfxPrimitives.CreateDynamicLight(
            BriarEmeraldPalette.LightColor,
            energy: 1.2f,
            range: 6.4f * _scale);
        _emeraldLight.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        AddChild(_emeraldLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.26f, 0.22f, -1.4f);

        CpuParticles3D leafBurst = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.65f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: BriarEmeraldPalette.Core,
            endColor: BriarEmeraldPalette.Secondary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: true);
        leafBurst.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(leafBurst);

        CpuParticles3D pollenBurst = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.72f,
            speedMin: 1.4f * _scale,
            speedMax: 4.0f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: GoldenPollenCore,
            endColor: GoldenPollenEdge,
            gravity: new Vector3(0.0f, 1.1f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        pollenBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(pollenBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1NatureMarks(t);
        UpdatePhase2BriarSpikes(t);
        UpdatePhase2VineRibbons(t);
        UpdateImpactRingParticlesAndLight(t);
    }

    private void SetupPhase1NatureMarks()
    {
        _natureSeal = VfxPrimitives.CreateRuneSeal(
            0.95f * _scale,
            BriarEmeraldPalette,
            starPoints: 5,
            spinSpeed: 1.35f,
            emission: 2.5f);
        _natureSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_natureSeal);

        _mossMark = VfxPrimitives.CreateGroundMark(
            1.05f * _scale,
            BriarEmeraldPalette,
            patternType: 3,
            emission: 2.1f);
        _mossMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_mossMark);

        _gatherRing = VfxPrimitives.CreateShockRing(
            0.34f * _scale,
            0.58f * _scale,
            BriarEmeraldPalette,
            emission: 2.8f);
        _gatherRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        AddChild(_gatherRing);

        _impactRing = VfxPrimitives.CreateShockRing(
            0.30f * _scale,
            0.62f * _scale,
            BriarEmeraldPalette,
            emission: 3.3f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _secondaryMarks.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, MaxSecondaryMarks);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                0.85f * _scale,
                BriarEmeraldPalette,
                patternType: 3,
                emission: 1.75f);
            mark.Position = pt + new Vector3(0.0f, 0.043f, 0.0f);
            mark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 17, 5) * Mathf.Tau, 0.0f);
            AddChild(mark);
            _secondaryMarks.Add(mark);
        }
    }

    private void SetupPhase2BriarSpikes()
    {
        _spikes.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        Vector3 snareCrown = Context.TargetPos + Vector3.Up * (1.28f * _scale);

        for (int i = 0; i < BriarSpikeCount; i++)
        {
            bool isInnerRing = i >= 6;
            float ringIdx = isInnerRing ? (i - 6) : i;
            float ringTotal = isInnerRing ? 4.0f : 6.0f;
            float angle = (ringIdx / ringTotal) * Mathf.Tau + (isInnerRing ? 0.38f : 0.0f) + (VfxKit.Hash(i, 13, 7) - 0.5f) * 0.22f;

            Vector3 tileBase = (impactPoints.Count > 1 && i < 6 && i % 2 == 1)
                ? Context.TargetPos.Lerp(impactPoints[i % impactPoints.Count], 0.45f)
                : Context.TargetPos;

            float ringRadius = (isInnerRing ? 0.48f : 0.88f) * _scale + (VfxKit.Hash(i, 29, 3) - 0.5f) * 0.12f * _scale;
            Vector3 anchorPos = tileBase + new Vector3(
                Mathf.Cos(angle) * ringRadius,
                -0.06f * _scale,
                Mathf.Sin(angle) * ringRadius);

            // Thin, thorny briar lances curved/angled sharply inward to form a coiled snare cage.
            float radius = (isInnerRing ? 0.075f : 0.095f) * _scale;
            float height = (isInnerRing ? 1.88f : 1.54f) * _scale + 0.22f * VfxKit.Hash(i, 41, 11) * _scale;
            Vector3 radialOut = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
            Vector3 tangent = new(-radialOut.Z, 0.0f, radialOut.X);
            Vector3 targetCrown = snareCrown + tangent * (0.28f * _scale * (isInnerRing ? -1.0f : 1.0f));
            Vector3 aimDir = (targetCrown - anchorPos).Normalized();

            ArrayMesh mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius, height, sides: 5);
            Material mat = VfxPrimitives.CreateCrystalMaterial(BriarEmeraldPalette, alpha: 0.96f, emission: 0.90f);
            MeshInstance3D node = new()
            {
                Mesh = mesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };

            VfxPrimitives.SetShaderParam(node, "roughness_val", 0.36f);
            VfxPrimitives.SetShaderParam(node, "metallic_val", 0.08f);
            VfxPrimitives.SetShaderParam(node, "tip_glow", 0.30f);
            AddChild(node);

            _spikes.Add(new BriarSpike
            {
                Mesh = node,
                Material = mat,
                AnchorPos = anchorPos,
                AimDir = aimDir,
                Height = height,
                Roll = VfxKit.Hash(i, 53, 19) * Mathf.Tau,
                StartTime = 0.45f + i * 0.026f,
                CurlPhase = i * 0.65f
            });
        }
    }

    private void SetupPhase2VineRibbons()
    {
        _vines.Clear();
        for (int i = 0; i < VineRibbonCount; i++)
        {
            VfxPalette vinePal = (i % 2 == 1) ? PoisonVioletVinePalette : VineRibbonPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                vinePal,
                emission: 3.1f,
                jitterAmp: 0.045f);
            ribbon.Visible = false;
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 3.8f + i * 0.4f);
            AddChild(ribbon);

            _vines.Add(new VineRibbon
            {
                Mesh = ribbon,
                Center = Context.TargetPos,
                BaseAngle = i * (Mathf.Tau / VineRibbonCount),
                StartTime = 0.46f + i * 0.035f,
                BaseRadius = (0.92f + 0.08f * (i % 2)) * _scale,
                TopRadius = (0.38f + 0.06f * (i % 2)) * _scale,
                MaxHeight = (1.92f + 0.14f * (i % 2)) * _scale
            });
        }
    }

    private void UpdatePhase1NatureMarks(float t)
    {
        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
        float fade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);

        if (_natureSeal is not null)
        {
            _natureSeal.Visible = fade > 0.01f;
            _natureSeal.Scale = Vector3.One * Mathf.Lerp(0.42f, 1.0f, reveal);
            _natureSeal.Rotation = new Vector3(0.0f, t * 0.85f, 0.0f);
            VfxPrimitives.SetShaderParam(_natureSeal, "progress", reveal);
            VfxPrimitives.SetShaderParam(_natureSeal, "primary_color", new Color(
                BriarEmeraldPalette.Primary.R,
                BriarEmeraldPalette.Primary.G,
                BriarEmeraldPalette.Primary.B,
                fade));
            VfxPrimitives.SetShaderParam(_natureSeal, "emission_strength", 2.5f * fade);
        }

        if (_mossMark is not null)
        {
            _mossMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_mossMark, "progress", reveal);
            VfxPrimitives.SetShaderParam(_mossMark, "fade", fade);
        }

        for (int i = 0; i < _secondaryMarks.Count; i++)
        {
            MeshInstance3D mark = _secondaryMarks[i];
            mark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", reveal);
            VfxPrimitives.SetShaderParam(mark, "fade", fade * 0.85f);
        }

        if (_gatherRing is not null)
        {
            float u = VfxKit.Clamp01(t / 0.45f);
            if (t >= 0.48f)
            {
                _gatherRing.Visible = false;
            }
            else
            {
                float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.20f);
                float ringScale = Mathf.Lerp(2.35f, 0.65f, VfxKit.EaseInCubic(u));
                _gatherRing.Visible = alpha > 0.01f;
                _gatherRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyRingAlpha(_gatherRing, BriarEmeraldPalette.Core, alpha, 2.8f);
            }
        }
    }

    private void UpdatePhase2BriarSpikes(float t)
    {
        float retractU = VfxKit.SmoothStep(1.55f, Duration, t);
        float retractEase = VfxKit.EaseInCubic(retractU);

        for (int i = 0; i < _spikes.Count; i++)
        {
            BriarSpike s = _spikes[i];
            if (t < s.StartTime || retractU >= 0.99f)
            {
                s.Mesh.Visible = false;
                continue;
            }

            float emergeU = VfxKit.Clamp01((t - s.StartTime) / 0.24f);
            float emergeEase = VfxKit.EaseOutBack(emergeU);

            float ySlide = Mathf.Lerp(-s.Height * 0.95f, 0.0f, emergeEase) - s.Height * 1.10f * retractEase;
            Vector3 origin = s.AnchorPos + s.AimDir * ySlide;

            // Subtle organic whip/coil sway as the briars lock around the target.
            float sway = Mathf.Sin(t * 7.0f + s.CurlPhase) * 0.06f * (1.0f - retractU);
            Vector3 curDir = (s.AimDir + Vector3.Up * (0.14f * (1.0f - emergeU)) + new Vector3(sway, 0.0f, -sway)).Normalized();
            float lengthScale = Mathf.Clamp(emergeEase, 0.12f, 1.16f) * (1.0f - 0.35f * retractEase);
            Vector3 spikeScale = new(1.0f - 0.25f * retractEase, lengthScale, 1.0f - 0.25f * retractEase);

            s.Mesh.Visible = true;
            s.Mesh.Transform = BuildSpikeTransform(origin, curDir, spikeScale, s.Roll + emergeU * 0.45f);

            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.03f, 0.25f);
            float emission = (0.90f + 0.75f * impactPulse) * (1.0f - 0.65f * retractU);
            UpdateBriarMaterial(s.Material, emission, 0.96f * (1.0f - retractU * 0.45f), retractU * 0.92f);
        }
    }

    private void UpdatePhase2VineRibbons(float t)
    {
        float retractU = VfxKit.SmoothStep(1.55f, Duration, t);
        float alphaFade = 1.0f - retractU;

        for (int i = 0; i < _vines.Count; i++)
        {
            VineRibbon v = _vines[i];
            if (t < v.StartTime || alphaFade <= 0.01f)
            {
                v.Mesh.Visible = false;
                continue;
            }

            float growU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - v.StartTime) / 0.38f));
            float heightFactor = growU * (1.0f - VfxKit.EaseInCubic(retractU));
            if (heightFactor <= 0.03f)
            {
                v.Mesh.Visible = false;
                continue;
            }

            v.Mesh.Visible = true;
            float maxY = v.MaxHeight * heightFactor;
            float spinTwist = t * 1.15f;

            for (int s = 0; s < VineSampleCount; s++)
            {
                float frac = s / (float)(VineSampleCount - 1);
                float angle = v.BaseAngle + frac * Mathf.Tau * 1.45f + spinTwist;
                float r = Mathf.Lerp(v.BaseRadius, v.TopRadius, frac) * (1.0f - 0.12f * retractU);
                float y = Mathf.Lerp(0.06f * _scale, maxY, frac);
                float thornWobble = Mathf.Sin(frac * 14.0f + t * 6.0f + i) * 0.045f * _scale;

                _vinePoints[s] = v.Center + new Vector3(
                    Mathf.Cos(angle) * (r + thornWobble),
                    y,
                    Mathf.Sin(angle) * (r + thornWobble));
            }

            float wStart = 0.14f * _scale * alphaFade;
            float wEnd = 0.035f * _scale * alphaFade;
            VfxPrimitives.UpdateRibbon(v.Mesh, _vinePoints, wStart, wEnd);
            VfxPrimitives.SetShaderParam(v.Mesh, "alpha_scale", alphaFade);
        }
    }

    private void UpdateImpactRingParticlesAndLight(float t)
    {
        if (_impactRing is not null)
        {
            if (t < ImpactTime)
            {
                _impactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.56f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.45f, 3.0f, VfxKit.EaseOutCubic(u));
                _impactRing.Visible = u < 0.99f;
                _impactRing.Scale = new Vector3(s, 1.0f, s);
                ApplyRingAlpha(_impactRing, GoldenPollenCore, alpha, 3.3f);
            }
        }

        if (_pollenDrift is not null)
        {
            _pollenDrift.Emitting = t >= 0.50f && t <= 1.62f;
        }

        if (_emeraldLight is not null)
        {
            float bloomGlow = VfxKit.Span(t, 0.05f, 1.65f, soft: 0.20f) * 2.2f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.30f) * 3.4f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _emeraldLight.LightEnergy = (bloomGlow + impactSpike) * fadeOut;
        }
    }

    private static void UpdateBriarMaterial(Material mat, float emission, float alpha, float dissolve)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            Color c = BriarEmeraldPalette.Primary;
            std.AlbedoColor = new Color(c.R, c.G, c.B, alpha * (1.0f - dissolve));
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static Transform3D BuildSpikeTransform(Vector3 origin, Vector3 yDir, Vector3 localScale, float roll)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        Basis b = new(x, y, z);
        if (Mathf.Abs(roll) > 1e-5f)
        {
            b = b.Rotated(y, roll);
        }

        return new Transform3D(new Basis(b.X * localScale.X, b.Y * localScale.Y, b.Z * localScale.Z), origin);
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
