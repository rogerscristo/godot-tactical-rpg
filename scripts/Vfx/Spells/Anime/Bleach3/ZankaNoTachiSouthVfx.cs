using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Bleach Captain Yamamoto Bankai VFX — Zanka no Tachi: South (Kaka Jumanokuokushi Daisojin / Ashen Legion):
/// Phase 1 (0.0-0.75s): scorching magma crust cracks split open across TargetPos and affected
/// tiles, venting billowing dark charcoal volcanic ash clouds and rising orange-gold cinders.
/// Phase 2 (0.75-1.95s): at 1.15s, 7 jagged charred-obsidian skeletal ash-blades/monoliths
/// (tall tilted sword + crystal spike clusters with charred ash-black bodies and glowing
/// ember-orange tip accents) burst upward from the cracked tiles in a spectral ring, wreathed
/// in 6 swirling dark-ash &amp; molten-ember ribbons and glowing shock rings.
/// Phase 3 (1.95-2.65s): charred obsidian blades crumble into rising grey ash puffs and cooling
/// orange sparks.
/// </summary>
[VfxSpell("zanka_no_tachi_south")]
public sealed partial class ZankaNoTachiSouthVfx : VfxBaseEffect
{
    private const int BladeCount = 7;
    private const int SwirlRibbonCount = 6;
    private const int SwirlSamples = 18;
    private const int AshCloudCount = 9;
    private const int ShockRingCount = 3;

    private const float Phase2Start = 0.75f;
    private const float Phase3Start = 1.95f;

    private static readonly Color CharredObsidianColor = new(0.024f, 0.018f, 0.018f, 1.0f);
    private static readonly Color VolcanicAshBodyColor = new(0.09f, 0.07f, 0.07f, 1.0f);
    private static readonly Color CoolingAshBodyColor = new(0.24f, 0.21f, 0.20f, 1.0f);

    private static readonly VfxPalette MagmaCrustPalette = new(
        Core: new Color(1.00f, 0.76f, 0.28f, 1.0f),
        Primary: new Color(0.96f, 0.36f, 0.06f, 1.0f),
        Secondary: new Color(0.52f, 0.08f, 0.02f, 1.0f),
        DarkAccent: new Color(0.035f, 0.018f, 0.015f, 1.0f),
        LightColor: new Color(1.00f, 0.50f, 0.14f, 1.0f));

    private static readonly VfxPalette EmberTipPalette = new(
        Core: new Color(1.00f, 0.86f, 0.42f, 1.0f),
        Primary: new Color(0.98f, 0.44f, 0.08f, 1.0f),
        Secondary: new Color(0.26f, 0.06f, 0.03f, 1.0f),
        DarkAccent: new Color(0.03f, 0.015f, 0.015f, 1.0f),
        LightColor: new Color(1.00f, 0.58f, 0.18f, 1.0f));

    private static readonly VfxPalette DarkAshEmberPalette = new(
        Core: new Color(1.00f, 0.64f, 0.22f, 1.0f),
        Primary: new Color(0.84f, 0.24f, 0.05f, 1.0f),
        Secondary: new Color(0.14f, 0.05f, 0.04f, 1.0f),
        DarkAccent: new Color(0.03f, 0.02f, 0.02f, 1.0f),
        LightColor: new Color(0.94f, 0.38f, 0.10f, 1.0f));

    private sealed class AshBladeSpec
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D SwordBody { get; init; }
        public required MeshInstance3D SpikeCluster { get; init; }
        public required StandardMaterial3D CharredMat { get; init; }
        public required MeshInstance3D EmberTip { get; init; }
        public required MeshInstance3D BaseCollar { get; init; }
        public required Vector3 AnchorPos { get; init; }
        public required float OutYaw { get; init; }
        public required float TiltX { get; init; }
        public required float TiltZ { get; init; }
        public required float HeightScale { get; init; }
        public required float Delay { get; init; }
    }

    private sealed class SwirlRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required float BaseAngle { get; init; }
        public required float RadiusBias { get; init; }
        public required float HeightOffset { get; init; }
        public required float Speed { get; init; }
    }

    private sealed class AshCloudSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float BaseHeight { get; init; }
        public required float BaseScale { get; init; }
        public required float Phase { get; init; }
    }

    private readonly List<MeshInstance3D> _magmaCracks = new();
    private readonly List<AshBladeSpec> _blades = new();
    private readonly List<SwirlRibbonSpec> _swirlRibbons = new();
    private readonly List<AshCloudSpec> _ashClouds = new();
    private readonly List<MeshInstance3D> _shockRings = new();
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly Vector3[] _swirlBuffer = new Vector3[SwirlSamples];

    private float _scale;
    private float _ringRadius;

    private CpuParticles3D? _risingCinders;
    private CpuParticles3D? _volcanicAshPlume;
    private CpuParticles3D? _coolingAshParticles;
    private OmniLight3D? _magmaLight;
    private OmniLight3D? _emberLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _ringRadius = 1.85f * _scale;

        SetupMagmaCracks();
        SetupObsidianAshBlades();
        SetupSwirlRibbonsAndRings();
        SetupAshCloudsParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.38f, -2.8f);

        // Volcanic charcoal ash explosion (mix-blended, additive: false)
        CpuParticles3D ashBlast = VfxPrimitives.CreateParticleBurst(
            count: 40,
            lifetime: 0.96f,
            speedMin: 2.0f * _scale,
            speedMax: 5.6f * _scale,
            scaleMin: 0.24f * _scale,
            scaleMax: 0.54f * _scale,
            startColor: new Color(0.10f, 0.07f, 0.07f, 0.90f),
            endColor: new Color(0.32f, 0.14f, 0.06f, 0.0f),
            gravity: new Vector3(0.0f, 0.85f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(ashBlast);
        ashBlast.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(ashBlast);

        // Molten ember-gold sparks
        CpuParticles3D emberBlast = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.88f,
            speedMin: 2.8f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: MagmaCrustPalette.Core,
            endColor: MagmaCrustPalette.Primary,
            gravity: new Vector3(0.0f, -1.9f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        emberBlast.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(emberBlast);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileCinders = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.65f,
                speedMin: 1.4f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: EmberTipPalette.Core,
                endColor: EmberTipPalette.Primary,
                gravity: new Vector3(0.0f, 1.2f, 0.0f),
                spread: 130.0f,
                starSprite: true,
                additive: true);
            tileCinders.Position = points[i] + Vector3.Up * (0.25f * _scale);
            AddChild(tileCinders);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateMagmaCracks(t);
        UpdateAshBlades(t);
        UpdateSwirlRibbonsAndRings(t);
        UpdateAshCloudsParticlesAndLights(t);
    }

    private void SetupMagmaCracks()
    {
        _magmaCracks.Clear();

        MeshInstance3D primaryCrack = VfxPrimitives.CreateGroundMark(3.05f * _scale, MagmaCrustPalette, patternType: 2, emission: 1.72f);
        primaryCrack.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        VfxPrimitives.SetShaderParam(primaryCrack, "progress", 0.0f);
        AddChild(primaryCrack);
        _magmaCracks.Add(primaryCrack);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (impactPoints[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D tileCrack = VfxPrimitives.CreateGroundMark(1.45f * _scale, MagmaCrustPalette, patternType: 2, emission: 1.58f);
            tileCrack.Position = impactPoints[i] + new Vector3(0.0f, 0.047f, 0.0f);
            VfxPrimitives.SetShaderParam(tileCrack, "progress", 0.0f);
            AddChild(tileCrack);
            _magmaCracks.Add(tileCrack);
        }
    }

    private void SetupObsidianAshBlades()
    {
        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(length: 3.15f * _scale, width: 0.38f * _scale);
        ArrayMesh spikeMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.30f * _scale, height: 1.85f * _scale, sides: 5);
        ArrayMesh tipMesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.19f * _scale, height: 1.15f * _scale, sides: 5);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        _blades.Clear();

        for (int i = 0; i < BladeCount; i++)
        {
            float angle = (i / (float)BladeCount) * Mathf.Tau + 0.18f;
            float radiusJitter = _ringRadius * (0.86f + 0.28f * VfxKit.Hash(i, 11, 23));
            Vector3 ringPos = Context.TargetPos + new Vector3(Mathf.Cos(angle) * radiusJitter, 0.0f, Mathf.Sin(angle) * radiusJitter);

            // If extra AoE points exist, pull 2 outer blades slightly toward outlying tiles while preserving the spectral ring
            if (impactPoints.Count > 2 && (i == 2 || i == 5))
            {
                Vector3 aoePt = impactPoints[(i + 1) % impactPoints.Count];
                if (aoePt.DistanceSquaredTo(Context.TargetPos) > 0.25f)
                {
                    ringPos = ringPos.Lerp(aoePt, 0.35f);
                }
            }

            Node3D pivot = new()
            {
                Position = ringPos,
                Visible = false
            };
            AddChild(pivot);

            StandardMaterial3D charredMat = VfxPrimitives.CreateDarkCoreMaterial(CharredObsidianColor, EmberTipPalette.Primary, alpha: 0.96f);
            charredMat.RenderPriority = 2;
            charredMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            MeshInstance3D swordBody = new()
            {
                Mesh = swordMesh,
                MaterialOverride = charredMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(swordBody);

            MeshInstance3D spikeCluster = new()
            {
                Mesh = spikeMesh,
                MaterialOverride = charredMat,
                Position = new Vector3(0.14f * _scale, 0.0f, -0.08f * _scale),
                Rotation = new Vector3(0.18f, 0.55f, -0.22f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(spikeCluster);

            // Glowing ember-orange tip accent capping the charred monolith blade (RenderPriority = 1)
            Material tipMat = VfxPrimitives.CreateCrystalMaterial(EmberTipPalette, alpha: 0.84f, emission: 1.65f);
            tipMat.RenderPriority = 1;
            MeshInstance3D emberTip = new()
            {
                Mesh = tipMesh,
                MaterialOverride = tipMat,
                Position = new Vector3(0.0f, 2.22f * _scale, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            VfxPrimitives.SetShaderParam(emberTip, "tip_glow", 1.85f);
            pivot.AddChild(emberTip);

            // Hollow-center ember aura collar framing the base of each charred monolith
            MeshInstance3D baseCollar = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.14f * _scale,
                bottomRadius: 0.42f * _scale,
                height: 1.45f * _scale,
                palette: DarkAshEmberPalette,
                emission: 1.62f,
                scroll: new Vector2(0.5f, -2.8f));
            if (baseCollar.MaterialOverride is Material collarMat)
            {
                collarMat.RenderPriority = 1;
            }
            VfxPrimitives.SetShaderParam(baseCollar, "hollow_center", 0.90f);
            baseCollar.Position = new Vector3(0.0f, 0.72f * _scale, 0.0f);
            pivot.AddChild(baseCollar);

            Vector3 inward = Context.TargetPos - ringPos;
            float outYaw = inward.LengthSquared() > 1e-4f
                ? Mathf.Atan2(-inward.X, inward.Z)
                : angle;

            _blades.Add(new AshBladeSpec
            {
                Pivot = pivot,
                SwordBody = swordBody,
                SpikeCluster = spikeCluster,
                CharredMat = charredMat,
                EmberTip = emberTip,
                BaseCollar = baseCollar,
                AnchorPos = ringPos,
                OutYaw = outYaw,
                TiltX = Mathf.DegToRad(-14.0f + 26.0f * VfxKit.Hash(i, 31, 47)),
                TiltZ = Mathf.DegToRad(-16.0f + 32.0f * VfxKit.Hash(i, 53, 67)),
                HeightScale = 0.88f + 0.24f * VfxKit.Hash(i, 19, 73),
                Delay = Phase2Start + i * 0.045f
            });
        }
    }

    private void SetupSwirlRibbonsAndRings()
    {
        // 6 swirling dark-ash & molten-ember ribbons around the spectral blade ring
        _swirlRibbons.Clear();
        for (int i = 0; i < SwirlRibbonCount; i++)
        {
            VfxPalette pal = i % 2 == 0 ? DarkAshEmberPalette : EmberTipPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.78f, jitterAmp: 0.08f);
            if (ribbon.MaterialOverride is Material ribMat)
            {
                ribMat.RenderPriority = 1;
            }
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.26f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.8f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _swirlRibbons.Add(new SwirlRibbonSpec
            {
                Node = ribbon,
                BaseAngle = (i / (float)SwirlRibbonCount) * Mathf.Tau,
                RadiusBias = 0.86f + 0.28f * VfxKit.Hash(i, 7, 29),
                HeightOffset = (0.35f + i * 0.34f) * _scale,
                Speed = (i % 2 == 0 ? 1.0f : -1.0f) * (2.8f + 0.9f * VfxKit.Hash(i, 41, 61))
            });
        }

        // 3 glowing shock rings expanding across TargetPos at ImpactTime
        _shockRings.Clear();
        for (int i = 0; i < ShockRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.50f * _scale,
                0.96f * _scale,
                i % 2 == 0 ? MagmaCrustPalette : DarkAshEmberPalette,
                emission: 1.70f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.09f + i * 0.22f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockRings.Add(ring);
        }

        _aoeRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (impactPoints[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.58f * _scale, EmberTipPalette, emission: 1.60f);
            ring.Position = impactPoints[i] + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }
    }

    private void SetupAshCloudsParticlesAndLights()
    {
        // Billowing dark charcoal volcanic ash clouds (CreateSmokePuffMaterial, mix-blended)
        _ashClouds.Clear();
        for (int i = 0; i < AshCloudCount; i++)
        {
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(
                VolcanicAshBodyColor,
                new Color(0.86f, 0.34f, 0.06f, 1.0f) * 0.55f,
                alpha: 0.86f);
            SphereMesh sphere = new()
            {
                Radius = 0.56f * _scale,
                Height = 0.96f * _scale,
                RadialSegments = 14,
                Rings = 10
            };

            MeshInstance3D puff = new()
            {
                Mesh = sphere,
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);

            _ashClouds.Add(new AshCloudSpec
            {
                Node = puff,
                Material = puffMat,
                BaseAngle = (i / (float)AshCloudCount) * Mathf.Tau + 0.15f,
                Radius = Mathf.Lerp(0.55f, 2.25f, VfxKit.Hash(i, 17, 43)) * _scale,
                BaseHeight = Mathf.Lerp(0.28f, 1.35f, VfxKit.Hash(i, 29, 59)) * _scale,
                BaseScale = Mathf.Lerp(0.85f, 1.42f, VfxKit.Hash(i, 53, 71)),
                Phase = VfxKit.Hash(i, 61, 83) * Mathf.Tau
            });
        }

        _risingCinders = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.92f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: MagmaCrustPalette.Core,
            endColor: MagmaCrustPalette.Primary,
            gravity: new Vector3(0.0f, 2.1f, 0.0f),
            direction: Vector3.Up,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _risingCinders.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _risingCinders.EmissionRingRadius = 2.1f * _scale;
        _risingCinders.EmissionRingInnerRadius = 0.25f * _scale;
        _risingCinders.Position = Context.TargetPos + Vector3.Up * (0.20f * _scale);
        _risingCinders.Emitting = false;
        AddChild(_risingCinders);

        _volcanicAshPlume = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.95f,
            speedMin: 0.6f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.42f * _scale,
            startColor: new Color(0.10f, 0.07f, 0.07f, 0.86f),
            endColor: new Color(0.28f, 0.14f, 0.08f, 0.0f),
            gravity: new Vector3(0.0f, 1.3f, 0.0f),
            direction: Vector3.Up,
            spread: 85.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_volcanicAshPlume);
        _volcanicAshPlume.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _volcanicAshPlume.EmissionRingRadius = 2.1f * _scale;
        _volcanicAshPlume.EmissionRingInnerRadius = 0.4f * _scale;
        _volcanicAshPlume.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _volcanicAshPlume.Emitting = false;
        AddChild(_volcanicAshPlume);

        _coolingAshParticles = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.90f,
            speedMin: 0.5f * _scale,
            speedMax: 1.5f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.38f * _scale,
            startColor: new Color(0.28f, 0.25f, 0.24f, 0.82f),
            endColor: new Color(0.45f, 0.28f, 0.16f, 0.0f),
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 70.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_coolingAshParticles);
        _coolingAshParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _coolingAshParticles.EmissionRingRadius = 2.0f * _scale;
        _coolingAshParticles.EmissionRingInnerRadius = 0.4f * _scale;
        _coolingAshParticles.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        _coolingAshParticles.Emitting = false;
        AddChild(_coolingAshParticles);

        _magmaLight = VfxPrimitives.CreateDynamicLight(MagmaCrustPalette.LightColor, energy: 0.0f, range: 10.5f * _scale);
        _magmaLight.Position = Context.TargetPos + Vector3.Up * (0.9f * _scale);
        AddChild(_magmaLight);

        _emberLight = VfxPrimitives.CreateDynamicLight(EmberTipPalette.LightColor, energy: 0.0f, range: 12.0f * _scale);
        _emberLight.Position = Context.TargetPos + Vector3.Up * (2.1f * _scale);
        AddChild(_emberLight);
    }

    private void UpdateMagmaCracks(float t)
    {
        float crackProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.68f));
        float crackFade = 1.0f - VfxKit.SmoothStep(Phase3Start, Duration, t);

        for (int i = 0; i < _magmaCracks.Count; i++)
        {
            MeshInstance3D crack = _magmaCracks[i];
            float delay = i == 0 ? 0.0f : 0.08f + (i - 1) * 0.03f;
            float tileProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - delay) / 0.58f));
            bool visible = t >= delay && crackFade > 0.01f;
            crack.Visible = visible;
            if (visible)
            {
                VfxPrimitives.SetShaderParam(crack, "progress", i == 0 ? crackProg : tileProg);
                VfxPrimitives.SetShaderParam(crack, "fade", crackFade);
            }
        }
    }

    private void UpdateAshBlades(float t)
    {
        float crumbleU = VfxKit.SmoothStep(Phase3Start, Duration, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(Phase3Start + 0.14f, Duration, t);

        for (int i = 0; i < _blades.Count; i++)
        {
            AshBladeSpec blade = _blades[i];
            if (t < blade.Delay || alphaFade <= 0.01f)
            {
                blade.Pivot.Visible = false;
                continue;
            }

            blade.Pivot.Visible = true;
            float age = t - blade.Delay;

            // Phase 2 pre-erupt push (0.75..1.15s) then explosive snap at ImpactTime = 1.15s
            float preRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.34f)) * 0.55f;
            float impactSnap = t >= ImpactTime
                ? VfxKit.EaseOutBack(VfxKit.Clamp01((t - ImpactTime) / 0.18f)) * 0.45f
                : 0.0f;
            float totalRise = Mathf.Clamp(preRise + impactSnap, 0.0f, 1.12f);

            // Crumble sink in Phase 3
            float sinkY = crumbleU * 1.15f * _scale;
            float yOffset = Mathf.Lerp(-1.10f * _scale, 0.0f, Mathf.Min(totalRise, 1.0f)) - sinkY;
            blade.Pivot.Position = blade.AnchorPos + Vector3.Up * yOffset;

            float crumbleTilt = crumbleU * 0.32f;
            blade.Pivot.Rotation = new Vector3(blade.TiltX + crumbleTilt, blade.OutYaw, blade.TiltZ);

            float scaleY = blade.HeightScale * Mathf.Lerp(0.45f, 1.08f, totalRise) * (1.0f - crumbleU * 0.45f);
            float scaleXZ = Mathf.Lerp(0.65f, 1.0f, totalRise) * (1.0f - crumbleU * 0.35f);
            blade.Pivot.Scale = new Vector3(scaleXZ, Mathf.Max(0.05f, scaleY), scaleXZ);

            blade.CharredMat.AlbedoColor = new Color(
                CharredObsidianColor.R,
                CharredObsidianColor.G,
                CharredObsidianColor.B,
                0.96f * alphaFade);

            VfxPrimitives.SetShaderParam(blade.EmberTip, "dissolve", crumbleU * 0.92f);
            VfxPrimitives.SetShaderParam(blade.EmberTip, "alpha_val", 0.84f * alphaFade);

            float collarFade = VfxKit.Span(t, blade.Delay, Phase3Start + 0.18f, 0.18f);
            blade.BaseCollar.Visible = collarFade > 0.01f;
            VfxPrimitives.SetShaderParam(blade.BaseCollar, "alpha_scale", 0.88f * collarFade);
        }
    }

    private void UpdateSwirlRibbonsAndRings(float t)
    {
        float ribbonSpan = VfxKit.Span(t, Phase2Start + 0.08f, Phase3Start + 0.22f, soft: 0.20f);
        float burstBoost = t >= ImpactTime ? 1.0f + 0.22f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f) : 0.82f;

        for (int i = 0; i < _swirlRibbons.Count; i++)
        {
            SwirlRibbonSpec spec = _swirlRibbons[i];
            if (ribbonSpan <= 0.01f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            float baseAngle = spec.BaseAngle + t * spec.Speed;
            for (int s = 0; s < SwirlSamples; s++)
            {
                float u = s / (float)(SwirlSamples - 1);
                float angle = baseAngle + u * Mathf.Tau * 0.92f * Mathf.Sign(spec.Speed);
                float r = _ringRadius * spec.RadiusBias * burstBoost * (1.12f - 0.22f * u);
                float y = spec.HeightOffset + u * (1.85f * _scale) + Mathf.Sin(u * 6.0f + t * 5.0f) * (0.14f * _scale);
                y = Mathf.Clamp(y, 0.12f * _scale, 4.10f * _scale);
                _swirlBuffer[s] = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            }

            VfxPrimitives.UpdateRibbon(spec.Node, _swirlBuffer, 0.20f * _scale * ribbonSpan, 0.07f * _scale * ribbonSpan);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", ribbonSpan * 0.94f);
        }

        for (int i = 0; i < _shockRings.Count; i++)
        {
            MeshInstance3D ring = _shockRings[i];
            float startT = ImpactTime + i * 0.11f;
            float u = VfxKit.Clamp01((t - startT) / 0.72f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.88f : 0.0f;
            ring.Visible = alpha > 0.01f;
            if (ring.Visible)
            {
                float s = Mathf.Lerp(0.70f, 3.45f - i * 0.25f, VfxKit.EaseOutCubic(u));
                ring.Scale = new Vector3(s, 1.0f, s);
                Color col = i % 2 == 0 ? MagmaCrustPalette.Primary : EmberTipPalette.Primary;
                ApplyShockRingAlpha(ring, col, alpha, 1.70f);
            }
        }

        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            float startT = ImpactTime + 0.05f + i * 0.04f;
            float u = VfxKit.Clamp01((t - startT) / 0.65f);
            float alpha = t >= startT ? (1.0f - VfxKit.EaseOutQuad(u)) * 0.78f : 0.0f;
            ring.Visible = alpha > 0.01f;
            if (ring.Visible)
            {
                float s = Mathf.Lerp(0.50f, 2.05f, VfxKit.EaseOutCubic(u));
                ring.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(ring, EmberTipPalette.Primary, alpha, 1.60f);
            }
        }
    }

    private void UpdateAshCloudsParticlesAndLights(float t)
    {
        float cloudSpan = VfxKit.Span(t, 0.08f, Duration, soft: 0.26f);
        float coolU = VfxKit.SmoothStep(Phase3Start, Duration, t);

        for (int i = 0; i < _ashClouds.Count; i++)
        {
            AshCloudSpec puff = _ashClouds[i];
            if (cloudSpan <= 0.01f)
            {
                puff.Node.Visible = false;
                continue;
            }

            puff.Node.Visible = true;
            float cycle = (t * 0.62f + puff.Phase / Mathf.Tau) % 1.0f;
            float angle = puff.BaseAngle + t * 0.75f;
            float r = puff.Radius * (0.78f + 0.35f * cycle);
            float y = Mathf.Min(puff.BaseHeight + cycle * 1.45f * _scale + coolU * 0.95f * _scale, 3.65f * _scale);

            puff.Node.Position = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            puff.Node.Scale = Vector3.One * (puff.BaseScale * (0.68f + 0.56f * cycle));

            Color body = VolcanicAshBodyColor.Lerp(CoolingAshBodyColor, coolU);
            float puffAlpha = cloudSpan * Mathf.Sin(Mathf.Pi * Mathf.Clamp(cycle, 0.08f, 0.92f)) * 0.86f;
            puff.Material.AlbedoColor = new Color(body.R, body.G, body.B, puffAlpha);
            puff.Material.EmissionEnergyMultiplier = Mathf.Lerp(0.55f, 0.14f, coolU);
        }

        if (_risingCinders is not null)
        {
            _risingCinders.Emitting = t >= 0.04f && t <= Duration - 0.18f;
        }

        if (_volcanicAshPlume is not null)
        {
            _volcanicAshPlume.Emitting = t >= 0.06f && t <= Phase3Start + 0.10f;
        }

        if (_coolingAshParticles is not null)
        {
            _coolingAshParticles.Emitting = t >= Phase3Start - 0.12f && t <= Duration - 0.16f;
        }

        if (_magmaLight is not null)
        {
            float crustGlow = VfxKit.Span(t, 0.02f, Phase3Start + 0.15f, 0.22f) * 2.1f;
            float impactFlash = VfxKit.Bell(t - ImpactTime, 0.05f, 0.32f) * 1.9f;
            _magmaLight.LightEnergy = Mathf.Min(3.8f, crustGlow + impactFlash);
        }

        if (_emberLight is not null)
        {
            float ringGlow = VfxKit.Span(t, Phase2Start, Phase3Start + 0.20f, 0.22f) * 1.7f;
            float impactPeak = VfxKit.Bell(t - ImpactTime, 0.04f, 0.28f) * 2.1f;
            _emberLight.LightEnergy = Mathf.Min(3.8f, ringGlow + impactPeak);
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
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
