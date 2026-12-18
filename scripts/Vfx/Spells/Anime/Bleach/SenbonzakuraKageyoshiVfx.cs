using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach — Byakuya Kuchiki's Bankai Senbonzakura Kageyoshi VFX:
/// Phase 1 drops a gleaming silver katana blade-first into the ground at the caster, sending an expanding
/// rose-pink light ripple across the battlefield;
/// Phase 2 raises 10 colossal spectral silver-pink pillar blades in two parallel rows flanking the target,
/// gleaming brightly before dissolving into swirling light;
/// Phase 3 unleashes a breathtaking cherry-blossom petal storm with 6 sweeping luminous petal ribbons,
/// dense pink-white blossom particles, rapid miniature slash glints across targets, and radiant sakura light.
/// </summary>
[VfxSpell("senbonzakura_kageyoshi")]
public partial class SenbonzakuraKageyoshiVfx : VfxBaseEffect
{
    private const int PillarCount = 10;
    private const int StormRibbonCount = 6;
    private const int RibbonSamples = 32;
    private const int MiniSlashCount = 6;

    private static ImageTexture? _petalTexture;

    private static readonly VfxPalette SilverBladePalette = new(
        Core: new Color(1.00f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.86f, 0.90f, 0.98f, 1.0f),
        Secondary: new Color(0.48f, 0.54f, 0.68f, 1.0f),
        DarkAccent: new Color(0.14f, 0.16f, 0.24f, 1.0f),
        LightColor: new Color(0.94f, 0.96f, 1.00f, 1.0f));

    private static readonly VfxPalette PillarGleamPalette = new(
        Core: new Color(1.00f, 0.97f, 0.99f, 1.0f),
        Primary: new Color(0.98f, 0.66f, 0.84f, 1.0f),
        Secondary: new Color(0.62f, 0.66f, 0.80f, 1.0f),
        DarkAccent: new Color(0.18f, 0.12f, 0.22f, 1.0f),
        LightColor: new Color(1.00f, 0.74f, 0.88f, 1.0f));

    private static readonly VfxPalette SakuraPetalPalette = new(
        Core: new Color(1.00f, 0.96f, 0.98f, 1.0f),
        Primary: new Color(1.00f, 0.42f, 0.70f, 1.0f),
        Secondary: new Color(0.88f, 0.16f, 0.48f, 1.0f),
        DarkAccent: new Color(0.28f, 0.06f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.68f, 0.84f, 1.0f));

    private static readonly VfxPalette SakuraRibbonPalette = new(
        Core: new Color(1.00f, 0.58f, 0.80f, 1.0f),
        Primary: new Color(1.00f, 0.42f, 0.70f, 1.0f),
        Secondary: new Color(0.88f, 0.16f, 0.48f, 1.0f),
        DarkAccent: new Color(0.28f, 0.06f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.68f, 0.84f, 1.0f));

    private sealed class PillarBladeSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Material Mat { get; init; }
        public required Vector3 GroundPos { get; init; }
        public required float Yaw { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class StormRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required Vector3 Anchor { get; init; }
        public required float OrbitRadius { get; init; }
        public required float BaseHeight { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Tilt { get; init; }
    }

    private sealed class MiniSlashSpec
    {
        public required MeshInstance3D Arc { get; init; }
        public required float StartTime { get; init; }
        public required float SweepDuration { get; init; }
    }

    private readonly List<PillarBladeSpec> _pillars = new();
    private readonly List<StormRibbonSpec> _stormRibbons = new();
    private readonly List<MiniSlashSpec> _miniSlashes = new();
    private readonly Vector3[] _ribbonBuffer = new Vector3[RibbonSamples];

    private float _scale;
    private Vector3 _forward;
    private Vector3 _right;
    private bool _katanaPlantTriggered;

    private MeshInstance3D? _casterKatana;
    private Material? _casterKatanaMat;
    private MeshInstance3D? _rippleShockRing;
    private MeshInstance3D? _rippleRuneRing;

    private CpuParticles3D? _dissolveSwirlMotes;
    private CpuParticles3D? _petalStormSolid;
    private CpuParticles3D? _petalStormGlow;
    private MeshInstance3D? _impactSakuraRing;
    private OmniLight3D? _sakuraLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _katanaPlantTriggered = false;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist > 0.15f ? flatDelta / dist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);

        SetupPhase1KatanaDrop();
        SetupPhase2PillarBlades();
        SetupPhase3PetalStorm();

        _sakuraLight = VfxPrimitives.CreateDynamicLight(
            SakuraPetalPalette.LightColor,
            energy: 0.0f,
            range: 9.8f * _scale);
        _sakuraLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_sakuraLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.32f, -2.2f);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int burstCount = Mathf.Min(points.Count, 4);
        for (int i = 0; i < burstCount; i++)
        {
            CpuParticles3D petalExplosion = CreatePetalBurst(
                count: i == 0 ? 52 : 24,
                lifetime: 1.25f,
                speedMin: 2.2f * _scale,
                speedMax: 6.2f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.21f * _scale,
                gravity: new Vector3(0.22f, -0.45f, 0.15f),
                spread: 175.0f);
            petalExplosion.Position = points[i] + Vector3.Up * (0.95f * _scale);
            AddChild(petalExplosion);
        }

        CpuParticles3D luminousSparks = VfxPrimitives.CreateParticleBurst(
            count: 40,
            lifetime: 0.65f,
            speedMin: 2.4f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: SakuraPetalPalette.Core,
            endColor: SakuraPetalPalette.Primary,
            gravity: Vector3.Zero,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        luminousSparks.Position = Context.TargetPos + Vector3.Up * (1.05f * _scale);
        AddChild(luminousSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_katanaPlantTriggered && t >= 0.24f)
        {
            _katanaPlantTriggered = true;
            SpawnKatanaPlantSparks();
        }

        UpdatePhase1KatanaAndRipple(t);
        UpdatePhase2PillarBlades(t);
        UpdatePhase3PetalStorm(t);
        UpdateLight(t);
    }

    private void SetupPhase1KatanaDrop()
    {
        ArrayMesh katanaMesh = VfxPrimitives.CreateSwordMesh(1.6f * _scale, 0.14f * _scale);
        _casterKatanaMat = VfxPrimitives.CreateCrystalMaterial(SilverBladePalette, alpha: 0.98f, emission: 1.55f);

        // Rotate 180 deg around X so Y=length tip points straight downward (-Y) blade-first.
        float yaw = Mathf.Atan2(_forward.X, -_forward.Z);
        _casterKatana = new MeshInstance3D
        {
            Mesh = katanaMesh,
            MaterialOverride = _casterKatanaMat,
            Rotation = new Vector3(Mathf.Pi, yaw, 0.0f),
            Position = Context.CasterPos + Vector3.Up * (3.6f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_casterKatana);

        _rippleShockRing = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.78f * _scale,
            SakuraPetalPalette,
            emission: 3.2f);
        _rippleShockRing.Position = Context.CasterPos + new Vector3(0.0f, 0.075f, 0.0f);
        _rippleShockRing.Visible = false;
        AddChild(_rippleShockRing);

        _rippleRuneRing = VfxPrimitives.CreateRuneSeal(
            2.4f * _scale,
            SakuraPetalPalette,
            starPoints: 6,
            spinSpeed: 0.65f,
            emission: 2.3f);
        _rippleRuneRing.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        _rippleRuneRing.Visible = false;
        AddChild(_rippleRuneRing);
    }

    private void SetupPhase2PillarBlades()
    {
        _pillars.Clear();
        ArrayMesh pillarMesh = VfxPrimitives.CreateSwordMesh(3.4f * _scale, 0.38f * _scale);
        float baseYaw = Mathf.Atan2(_forward.X, -_forward.Z);

        // 10 colossal spectral silver-pink pillar blades in 2 parallel rows flanking TargetPos
        for (int i = 0; i < PillarCount; i++)
        {
            int rowSide = i < 5 ? -1 : 1;
            int slot = i % 5;
            float along = (slot - 2) * (1.12f * _scale);
            float lateral = rowSide * (1.88f * _scale);

            Vector3 groundPos = Context.TargetPos + _right * lateral + _forward * along;
            Material mat = VfxPrimitives.CreateCrystalMaterial(PillarGleamPalette, alpha: 0.94f, emission: 1.65f);

            MeshInstance3D blade = new()
            {
                Mesh = pillarMesh,
                MaterialOverride = mat,
                Position = groundPos + new Vector3(0.0f, -3.4f * _scale, 0.0f),
                Rotation = new Vector3(0.0f, baseYaw + (rowSide < 0 ? 0.14f : -0.14f), 0.0f),
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(blade);

            _pillars.Add(new PillarBladeSpec
            {
                Node = blade,
                Mat = mat,
                GroundPos = groundPos,
                Yaw = blade.Rotation.Y,
                Delay = slot * 0.025f
            });
        }

        _dissolveSwirlMotes = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.55f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: SakuraPetalPalette.Core,
            endColor: SakuraPetalPalette.Primary,
            gravity: new Vector3(0.0f, 1.5f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _dissolveSwirlMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissolveSwirlMotes.EmissionBoxExtents = new Vector3(2.1f * _scale, 1.6f * _scale, 2.2f * _scale);
        _dissolveSwirlMotes.Position = Context.TargetPos + Vector3.Up * (1.7f * _scale);
        _dissolveSwirlMotes.Emitting = false;
        AddChild(_dissolveSwirlMotes);
    }

    private void SetupPhase3PetalStorm()
    {
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        _stormRibbons.Clear();
        for (int i = 0; i < StormRibbonCount; i++)
        {
            Vector3 anchor = impactPoints[i % impactPoints.Count];
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                SakuraRibbonPalette,
                emission: 2.0f,
                jitterAmp: 0.06f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 6.2f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _stormRibbons.Add(new StormRibbonSpec
            {
                Node = ribbon,
                Anchor = anchor,
                OrbitRadius = (1.35f + 0.95f * VfxKit.Hash(i, 17, 3)) * _scale,
                BaseHeight = (0.45f + 0.85f * VfxKit.Hash(i, 29, 7)) * _scale,
                Phase = (i / (float)StormRibbonCount) * Mathf.Tau,
                Speed = (i % 2 == 0 ? 1.0f : -1.0f) * (3.8f + 1.1f * VfxKit.Hash(i, 41, 11)),
                Tilt = (VfxKit.Hash(i, 53, 19) - 0.5f) * 0.9f
            });
        }

        _petalStormSolid = CreateContinuousPetals(
            count: 95,
            lifetime: 1.15f,
            speedMin: 1.8f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            additive: false);
        _petalStormSolid.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _petalStormSolid.EmissionRingRadius = 2.65f * _scale;
        _petalStormSolid.EmissionRingInnerRadius = 0.35f * _scale;
        _petalStormSolid.EmissionRingHeight = 1.65f * _scale;
        _petalStormSolid.TangentialAccelMin = 5.4f * _scale;
        _petalStormSolid.TangentialAccelMax = 8.8f * _scale;
        _petalStormSolid.Position = Context.TargetPos + Vector3.Up * (0.95f * _scale);
        _petalStormSolid.Emitting = false;
        AddChild(_petalStormSolid);

        _petalStormGlow = CreateContinuousPetals(
            count: 42,
            lifetime: 0.95f,
            speedMin: 2.2f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            additive: true);
        _petalStormGlow.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _petalStormGlow.EmissionRingRadius = 2.35f * _scale;
        _petalStormGlow.EmissionRingInnerRadius = 0.35f * _scale;
        _petalStormGlow.EmissionRingHeight = 1.45f * _scale;
        _petalStormGlow.TangentialAccelMin = -6.2f * _scale;
        _petalStormGlow.TangentialAccelMax = -3.6f * _scale;
        _petalStormGlow.Position = Context.TargetPos + Vector3.Up * (1.05f * _scale);
        _petalStormGlow.Emitting = false;
        AddChild(_petalStormGlow);

        _miniSlashes.Clear();
        float baseYaw = Mathf.Atan2(_forward.X, -_forward.Z);
        for (int i = 0; i < MiniSlashCount; i++)
        {
            Vector3 anchor = impactPoints[i % impactPoints.Count];
            Vector3 slashPos = anchor + new Vector3(
                (VfxKit.Hash(i, 71, 3) - 0.5f) * 0.7f * _scale,
                (0.55f + 0.75f * VfxKit.Hash(i, 83, 5)) * _scale,
                (VfxKit.Hash(i, 97, 7) - 0.5f) * 0.7f * _scale);

            MeshInstance3D arc = VfxPrimitives.CreateSlashArc(
                radius: (0.72f + 0.35f * VfxKit.Hash(i, 101, 9)) * _scale,
                arcAngleDeg: 140.0f,
                thickness: 0.18f * _scale,
                palette: SakuraPetalPalette,
                emission: 4.2f);
            arc.Position = slashPos;
            arc.Rotation = new Vector3(
                (VfxKit.Hash(i, 113, 13) - 0.5f) * 1.4f,
                baseYaw + VfxKit.Hash(i, 127, 17) * Mathf.Tau,
                (VfxKit.Hash(i, 139, 19) - 0.5f) * 1.2f);
            arc.Visible = false;
            AddChild(arc);

            _miniSlashes.Add(new MiniSlashSpec
            {
                Arc = arc,
                StartTime = 1.18f + i * 0.13f,
                SweepDuration = 0.24f
            });
        }

        _impactSakuraRing = VfxPrimitives.CreateShockRing(
            0.40f * _scale,
            0.85f * _scale,
            SakuraPetalPalette,
            emission: 1.7f);
        _impactSakuraRing.Position = Context.TargetPos + new Vector3(0.0f, 0.085f, 0.0f);
        _impactSakuraRing.Visible = false;
        AddChild(_impactSakuraRing);
    }

    private void UpdatePhase1KatanaAndRipple(float t)
    {
        if (_casterKatana is not null && _casterKatanaMat is not null)
        {
            float fade = 1.0f - VfxKit.SmoothStep(0.42f, 0.56f, t);
            if (fade <= 0.01f || t > 0.58f)
            {
                _casterKatana.Visible = false;
            }
            else
            {
                _casterKatana.Visible = true;
                float dropU = VfxKit.EaseInCubic(VfxKit.Clamp01(t / 0.24f));
                float y = Mathf.Lerp(3.6f * _scale, 1.24f * _scale, dropU);
                // Sinks smoothly into the ground as it activates Bankai
                float sink = t >= 0.36f ? VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.36f) / 0.20f)) * 0.65f * _scale : 0.0f;
                _casterKatana.Position = Context.CasterPos + Vector3.Up * (y - sink);

                float dissolve = VfxKit.SmoothStep(0.40f, 0.56f, t);
                UpdateCrystalMaterial(_casterKatanaMat, SilverBladePalette, 1.55f + 1.8f * VfxKit.Bell(t - 0.24f, 0.02f, 0.12f), fade, dissolve);
            }
        }

        if (_rippleShockRing is not null)
        {
            if (t < 0.24f || t > 0.85f)
            {
                _rippleShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 0.24f) / 0.56f);
                float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.92f;
                float ringScale = Mathf.Lerp(0.4f, 5.2f, VfxKit.EaseOutCubic(u));
                _rippleShockRing.Visible = alpha > 0.01f;
                _rippleShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyAdditiveRing(_rippleShockRing, SakuraPetalPalette.Primary, alpha, 3.2f);
            }
        }

        if (_rippleRuneRing is not null)
        {
            if (t < 0.24f || t > 0.92f)
            {
                _rippleRuneRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 0.24f) / 0.66f);
                float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.85f;
                _rippleRuneRing.Visible = alpha > 0.01f;
                _rippleRuneRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.25f, VfxKit.EaseOutCubic(u));
                VfxPrimitives.SetShaderParam(_rippleRuneRing, "progress", VfxKit.Clamp01(u * 1.4f));
                VfxPrimitives.SetShaderParam(_rippleRuneRing, "emission_strength", 2.3f * alpha);
            }
        }
    }

    private void UpdatePhase2PillarBlades(float t)
    {
        for (int i = 0; i < _pillars.Count; i++)
        {
            PillarBladeSpec p = _pillars[i];
            float startT = 0.55f + p.Delay;
            if (t < startT || t > 1.46f)
            {
                p.Node.Visible = false;
                continue;
            }

            float riseU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - startT) / 0.34f));
            float dissolveU = VfxKit.SmoothStep(1.08f, 1.45f, t);
            if (dissolveU >= 0.995f)
            {
                p.Node.Visible = false;
                continue;
            }

            p.Node.Visible = true;
            float y = Mathf.Lerp(-3.4f * _scale, -0.18f * _scale, riseU);
            p.Node.Position = p.GroundPos + new Vector3(0.0f, y, 0.0f);
            p.Node.Rotation = new Vector3(0.0f, p.Yaw, 0.0f);

            float gleam = VfxKit.Bell(t - 0.90f, 0.08f, 0.22f);
            float emission = Mathf.Lerp(1.65f, 3.4f, gleam);
            UpdateCrystalMaterial(p.Mat, PillarGleamPalette, emission, 0.94f * (1.0f - dissolveU * 0.4f), dissolveU);
        }

        if (_dissolveSwirlMotes is not null)
        {
            _dissolveSwirlMotes.Emitting = t >= 0.92f && t <= 1.45f;
        }
    }

    private void UpdatePhase3PetalStorm(float t)
    {
        float stormAlpha = VfxKit.Span(t, 0.75f, Duration - 0.04f, soft: 0.28f);
        bool stormActive = t >= 0.75f && stormAlpha > 0.01f;

        for (int i = 0; i < _stormRibbons.Count; i++)
        {
            StormRibbonSpec spec = _stormRibbons[i];
            if (!stormActive)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float sweepOffset = (t - 0.75f) * spec.Speed + spec.Phase;
            float expand = Mathf.Lerp(0.65f, 1.28f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.75f) / 0.65f)));

            for (int s = 0; s < RibbonSamples; s++)
            {
                float u = s / (float)(RibbonSamples - 1);
                float angle = sweepOffset + u * Mathf.Tau * 0.85f;
                float r = spec.OrbitRadius * expand * (0.72f + 0.34f * Mathf.Sin(u * Mathf.Pi + t * 2.5f));
                float y = spec.BaseHeight
                    + Mathf.Sin(angle * 2.0f + spec.Phase) * (0.65f * _scale)
                    + (u - 0.5f) * spec.Tilt * (1.4f * _scale);
                _ribbonBuffer[s] = spec.Anchor + new Vector3(Mathf.Cos(angle) * r, Mathf.Max(0.15f * _scale, y), Mathf.Sin(angle) * r);
            }

            float w = 0.42f * _scale * stormAlpha;
            VfxPrimitives.UpdateRibbon(spec.Node, _ribbonBuffer, w * 0.35f, w);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", stormAlpha * 0.92f);
            VfxPrimitives.SetShaderParam(spec.Node, "emission_strength", 2.0f * stormAlpha);
        }

        if (_petalStormSolid is not null)
        {
            _petalStormSolid.Emitting = t >= 0.75f && t <= 2.25f;
        }

        if (_petalStormGlow is not null)
        {
            _petalStormGlow.Emitting = t >= 0.75f && t <= 2.15f;
        }

        for (int i = 0; i < _miniSlashes.Count; i++)
        {
            MiniSlashSpec s = _miniSlashes[i];
            float age = t - s.StartTime;
            if (age < 0.0f || age > s.SweepDuration)
            {
                s.Arc.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / s.SweepDuration);
            float alpha = VfxKit.Bell(age, 0.03f, 0.12f) * 1.4f;
            s.Arc.Visible = alpha > 0.02f;
            VfxPrimitives.SetShaderParam(s.Arc, "progress", VfxKit.EaseOutCubic(u));
            VfxPrimitives.SetShaderParam(s.Arc, "alpha_scale", VfxKit.Clamp01(alpha));
        }

        if (_impactSakuraRing is not null)
        {
            if (t < ImpactTime)
            {
                _impactSakuraRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float ringScale = Mathf.Lerp(0.45f, 3.85f, VfxKit.EaseOutCubic(u));
                _impactSakuraRing.Visible = u < 0.98f;
                _impactSakuraRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                ApplyAdditiveRing(_impactSakuraRing, SakuraPetalPalette.Core, alpha, 1.7f);
            }
        }
    }

    private void UpdateLight(float t)
    {
        if (_sakuraLight is null)
        {
            return;
        }

        if (t < 0.55f)
        {
            _sakuraLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
            _sakuraLight.LightColor = SilverBladePalette.LightColor.Lerp(SakuraPetalPalette.LightColor, VfxKit.SmoothStep(0.20f, 0.55f, t));
            _sakuraLight.LightEnergy = 1.6f * VfxKit.Span(t, 0.0f, 0.55f, soft: 0.10f) + 2.8f * VfxKit.Bell(t - 0.24f, 0.02f, 0.18f);
        }
        else
        {
            float moveU = VfxKit.Clamp01((t - 0.55f) / 0.20f);
            _sakuraLight.Position = (Context.CasterPos + Vector3.Up * (1.2f * _scale))
                .Lerp(Context.TargetPos + Vector3.Up * (1.4f * _scale), moveU);
            _sakuraLight.LightColor = SakuraPetalPalette.LightColor;
            float pillarGlow = VfxKit.Span(t, 0.55f, 1.15f, soft: 0.15f) * 2.6f;
            float stormGlow = VfxKit.Span(t, 1.10f, Duration, soft: 0.25f) * 3.8f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f) * 4.2f;
            _sakuraLight.LightEnergy = pillarGlow + stormGlow + impactSpike;
        }
    }

    private void SpawnKatanaPlantSparks()
    {
        Context.Feel?.Shake(0.18f, 0.16f);

        CpuParticles3D plantSparks = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.44f,
            speedMin: 1.5f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: SakuraPetalPalette.Core,
            endColor: SakuraPetalPalette.Primary,
            gravity: new Vector3(0.0f, -2.0f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        plantSparks.Position = Context.CasterPos + new Vector3(0.0f, 0.18f * _scale, 0.0f);
        AddChild(plantSparks);
    }

    private static CpuParticles3D CreateContinuousPetals(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        bool additive)
    {
        CpuParticles3D p = VfxPrimitives.CreateContinuousParticles(
            count: count,
            lifetime: lifetime,
            speedMin: speedMin,
            speedMax: speedMax,
            scaleMin: scaleMin,
            scaleMax: scaleMax,
            startColor: new Color(1.00f, 0.96f, 0.98f, 0.96f),
            endColor: new Color(1.00f, 0.40f, 0.68f, 0.0f),
            gravity: new Vector3(0.15f, -0.35f, 0.10f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: false,
            additive: additive);
        ConfigurePetalVisuals(p);
        return p;
    }

    private static CpuParticles3D CreatePetalBurst(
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
            startColor: new Color(1.00f, 0.96f, 0.98f, 0.98f),
            endColor: new Color(0.98f, 0.38f, 0.68f, 0.0f),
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
        particles.AngularVelocityMin = -220.0f;
        particles.AngularVelocityMax = 220.0f;

        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = GetSakuraPetalTexture();
            mat.EmissionEnabled = true;
            mat.Emission = new Color(1.00f, 0.56f, 0.78f, 1.0f);
            mat.EmissionEnergyMultiplier = 1.45f;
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

                float widthProfile = Mathf.Lerp(0.58f, 0.22f, VfxKit.Clamp01((dy + 0.8f) * 0.55f));
                float nx = dx / Mathf.Max(0.15f, widthProfile);
                float ny = dy * 1.12f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float notch = (dy < -0.35f) ? Mathf.Exp(-dx * dx * 18.0f) * 0.24f : 0.0f;

                float alpha = VfxKit.SmoothStep(0.95f, 0.58f, dist + notch);
                float shade = Mathf.Lerp(0.86f, 1.0f, 1.0f - VfxKit.Clamp01(dist));
                img.SetPixel(x, y, new Color(1.0f, shade, 0.96f, alpha));
            }
        }

        _petalTexture = ImageTexture.CreateFromImage(img);
        return _petalTexture;
    }

    private static void UpdateCrystalMaterial(Material mat, VfxPalette pal, float emission, float alpha, float dissolve)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", pal.Secondary);
            sm.SetShaderParameter("rim_color", pal.Primary);
            sm.SetShaderParameter("core_color", pal.Core);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", VfxKit.Clamp01(alpha));
            sm.SetShaderParameter("dissolve", VfxKit.Clamp01(dissolve));
        }
        else if (mat is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, VfxKit.Clamp01(alpha * (1.0f - dissolve)));
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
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
}
