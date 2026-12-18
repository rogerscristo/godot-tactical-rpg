using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Isaac Netero's <i>100-Type Guanyin Bodhisattva &amp; Zero Hand</i> VFX.
/// Phase 1 (0.0-0.75s): A colossal radiant golden Buddhist mandala halo (12-point seal, radius 3.2,
/// pitched vertically behind the caster at Y + 3.4) and towering golden lotus aura illuminate
/// behind the caster like molten gold.
/// Phase 2 (0.75-1.40s): 6 thunderous golden palm-strike arcs and shockwaves sweep rapidly from
/// above onto affected tiles in blistering staggered strikes (gap = 0.09s), shaking the arena.
/// Phase 3 (1.40-2.8s): <i>Zero Hand!</i> A blinding pure-gold-white star-beam erupts straight
/// from the mandala core across the target at 1.45s, detonating a golden supernova dome and
/// star-spark rain.
/// </summary>
[VfxSpell("hyakushiki_kannon")]
public partial class HyakushikiKannonVfx : VfxBaseEffect
{
    private const int PalmStrikeCount = 6;
    private const int BodhisattvaArmCount = 10;
    private const float PalmStrikeStart = 1.15f;
    private const float PalmStrikeGap = 0.085f;
    private const float ZeroHandStart = 1.40f;

    private static readonly VfxPalette MoltenGoldPalette = new(
        Core: new Color(1.00f, 0.94f, 0.62f, 1.0f),
        Primary: new Color(0.98f, 0.72f, 0.10f, 1.0f),
        Secondary: new Color(0.72f, 0.34f, 0.02f, 1.0f),
        DarkAccent: new Color(0.28f, 0.12f, 0.01f, 1.0f),
        LightColor: new Color(1.00f, 0.84f, 0.34f, 1.0f));

    private static readonly VfxPalette ZeroHandPalette = new(
        Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
        Primary: new Color(1.00f, 0.86f, 0.30f, 1.0f),
        Secondary: new Color(0.86f, 0.46f, 0.04f, 1.0f),
        DarkAccent: new Color(0.28f, 0.15f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.56f, 1.0f));

    private sealed class PalmStrikeSpec
    {
        public required MeshInstance3D Arc { get; init; }
        public required MeshInstance3D ShockRing { get; init; }
        public required StandardMaterial3D RingMaterial { get; init; }
        public required Vector3 ImpactPos { get; init; }
        public required Vector3 BaseRotation { get; init; }
        public required float StartTime { get; init; }
        public required float SpinDirection { get; init; }
        public bool BurstTriggered { get; set; }
    }

    private readonly List<PalmStrikeSpec> _palmStrikes = new();
    private readonly List<Node3D> _bodhisattvaArms = new();
    private readonly List<Material> _bodhisattvaArmMats = new();
    private readonly List<MeshInstance3D> _zeroRings = new();
    private readonly List<StandardMaterial3D> _zeroRingMats = new();

    private float _scale;
    private float _zeroBeamLength;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _mandalaPos;
    private Vector3 _targetCorePos;
    private Basis _mandalaBasis;
    private Basis _zeroBeamBasis;

    private MeshInstance3D? _mandalaHalo;
    private MeshInstance3D? _mandalaInnerHalo;
    private Node3D? _bodhisattvaArmsRoot;
    private MeshInstance3D? _lotusBaseRing;
    private StandardMaterial3D? _lotusBaseRingMat;

    private MeshInstance3D? _zeroChargeOrb;
    private MeshInstance3D? _zeroBeamCore;
    private MeshInstance3D? _zeroBeamSheath;
    private MeshInstance3D? _supernovaDome;
    private MeshInstance3D? _supernovaCore;
    private MeshInstance3D? _goldenGroundMark;
    private CpuParticles3D? _starSparkRain;
    private OmniLight3D? _kannonLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.8f;
        ImpactTime = 1.45f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float flatDist = flatDelta.Length();
        _forward = flatDist > 1e-4f ? flatDelta / flatDist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);

        // Mandala halo pitched vertically behind CasterPos at Y + 3.4f
        _mandalaPos = Context.CasterPos - _forward * (0.65f * _scale) + Vector3.Up * (3.4f * _scale);
        _targetCorePos = Context.TargetPos + Vector3.Up * (0.65f * _scale);

        Vector3 mandalaNormal = _forward;
        _mandalaBasis = new Basis(_right, mandalaNormal, _right.Cross(mandalaNormal).Normalized());

        Vector3 beamVec = _targetCorePos - _mandalaPos;
        float distToTarget = beamVec.Length();
        Vector3 beamDir = distToTarget > 1e-4f ? beamVec / distToTarget : _forward;
        _zeroBeamLength = Mathf.Max(4.2f * _scale, distToTarget + 1.4f * _scale);

        Vector3 beamRefUp = Mathf.Abs(beamDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 beamX = beamDir.Cross(beamRefUp).Normalized();
        Vector3 beamZ = beamX.Cross(beamDir).Normalized();
        _zeroBeamBasis = new Basis(beamX, beamDir, beamZ);

        _palmStrikes.Clear();
        _bodhisattvaArms.Clear();
        _bodhisattvaArmMats.Clear();
        _zeroRings.Clear();
        _zeroRingMats.Clear();

        SetupPhase1BodhisattvaMandala();
        SetupPhase2PalmStrikes();
        SetupPhase3ZeroHandAndSupernova();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.45f, -3.4f);

        CpuParticles3D zeroBurst = VfxPrimitives.CreateParticleBurst(
            count: 72,
            lifetime: 0.95f,
            speedMin: 3.2f * _scale,
            speedMax: 9.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: ZeroHandPalette.Core,
            endColor: MoltenGoldPalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        zeroBurst.Position = _targetCorePos;
        AddChild(zeroBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1BodhisattvaMandala(t);
        UpdatePhase2PalmStrikes(t, dt);
        UpdatePhase3ZeroHandAndSupernova(t);
        UpdateLights(t);
    }

    private void SetupPhase1BodhisattvaMandala()
    {
        // Colossal 12-point golden Buddhist mandala halo (radius 3.2f, vertical behind caster at Y + 3.4f)
        _mandalaHalo = VfxPrimitives.CreateRuneSeal(
            radius: 3.2f * _scale,
            palette: MoltenGoldPalette,
            starPoints: 12,
            spinSpeed: 0.55f,
            emission: 1.9f);
        _mandalaHalo.Position = _mandalaPos;
        _mandalaHalo.Basis = _mandalaBasis;
        VfxPrimitives.SetShaderParam(_mandalaHalo, "ring_count", 4.0f);
        AddChild(_mandalaHalo);

        _mandalaInnerHalo = VfxPrimitives.CreateRuneSeal(
            radius: 1.65f * _scale,
            palette: MoltenGoldPalette,
            starPoints: 12,
            spinSpeed: -1.1f,
            emission: 2.2f);
        _mandalaInnerHalo.Position = _mandalaPos + _forward * (0.08f * _scale);
        _mandalaInnerHalo.Basis = _mandalaBasis;
        VfxPrimitives.SetShaderParam(_mandalaInnerHalo, "ring_count", 3.0f);
        AddChild(_mandalaInnerHalo);

        // Radial fan of 10 golden Bodhisattva arms/palms framing _mandalaHalo
        _bodhisattvaArmsRoot = new Node3D
        {
            Position = _mandalaPos - _forward * (0.12f * _scale),
            Basis = _mandalaBasis
        };
        AddChild(_bodhisattvaArmsRoot);

        ArrayMesh armMesh = CreateBodhisattvaArmMesh(2.35f * _scale, 0.34f * _scale);
        for (int i = 0; i < BodhisattvaArmCount; i++)
        {
            float fanFrac = i / (float)(BodhisattvaArmCount - 1);
            float fanAngle = Mathf.Lerp(-2.05f, 2.05f, fanFrac);
            float radialBase = 1.65f * _scale;
            Vector3 radialDir = new(Mathf.Sin(fanAngle), 0.0f, Mathf.Cos(fanAngle));

            Material armMat = VfxPrimitives.CreateCrystalMaterial(MoltenGoldPalette, alpha: 0.94f, emission: 1.9f);
            MeshInstance3D armMeshNode = new()
            {
                Mesh = armMesh,
                MaterialOverride = armMat,
                Position = radialDir * radialBase,
                Rotation = new Vector3(0.0f, -fanAngle, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _bodhisattvaArmsRoot.AddChild(armMeshNode);
            _bodhisattvaArms.Add(armMeshNode);
            _bodhisattvaArmMats.Add(armMat);
        }

        _lotusBaseRing = VfxPrimitives.CreateShockRing(0.75f * _scale, 1.35f * _scale, MoltenGoldPalette, emission: 1.9f);
        _lotusBaseRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_lotusBaseRing);
        _lotusBaseRingMat = _lotusBaseRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(MoltenGoldPalette.Primary, 1.9f);
        _lotusBaseRing.MaterialOverride = _lotusBaseRingMat;
    }

    private void SetupPhase2PalmStrikes()
    {
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        float baseYaw = Mathf.Atan2(_forward.X, -_forward.Z);

        // 6 blistering golden palm-strike arcs sweeping down from above onto GetImpactPoints()
        (float pitch, float yawOff, float roll, float spinDir)[] angles =
        {
            ( 1.18f, -0.42f,  0.48f,  1.0f),
            ( 1.24f,  0.52f, -0.52f, -1.0f),
            (-1.12f,  1.15f,  0.34f,  1.0f),
            ( 1.28f, -1.05f, -0.42f, -1.0f),
            (-1.20f, -0.18f,  0.62f,  1.0f),
            ( 1.32f,  0.14f, -0.22f, -1.0f)
        };

        for (int i = 0; i < PalmStrikeCount; i++)
        {
            Vector3 impactPt = impactPoints[i % impactPoints.Count];
            var ang = angles[i];
            VfxPalette arcPal = (i % 2 == 0) ? MoltenGoldPalette : ZeroHandPalette;

            MeshInstance3D arc = VfxPrimitives.CreateSlashArc(
                radius: (1.85f + (i % 2) * 0.25f) * _scale,
                arcAngleDeg: 185.0f,
                thickness: 0.56f * _scale,
                palette: arcPal,
                emission: 4.8f);
            arc.Position = impactPt + Vector3.Up * (1.25f * _scale);
            arc.Rotation = new Vector3(ang.pitch, baseYaw + ang.yawOff, ang.roll);
            arc.Visible = false;
            VfxPrimitives.SetShaderParam(arc, "trail_length", 0.50f);
            AddChild(arc);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.58f * _scale, arcPal, emission: 3.8f);
            ring.Position = impactPt + new Vector3(0.0f, 0.075f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            StandardMaterial3D ringMat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(arcPal.Primary, 3.8f);
            ring.MaterialOverride = ringMat;

            _palmStrikes.Add(new PalmStrikeSpec
            {
                Arc = arc,
                ShockRing = ring,
                RingMaterial = ringMat,
                ImpactPos = impactPt,
                BaseRotation = arc.Rotation,
                StartTime = PalmStrikeStart + i * PalmStrikeGap,
                SpinDirection = ang.spinDir,
                BurstTriggered = false
            });
        }
    }

    private void SetupPhase3ZeroHandAndSupernova()
    {
        _zeroChargeOrb = VfxPrimitives.CreateEnergySphere(0.75f * _scale, ZeroHandPalette, emission: 6.0f, displaceAmp: 0.10f);
        _zeroChargeOrb.Position = _mandalaPos;
        _zeroChargeOrb.Visible = false;
        AddChild(_zeroChargeOrb);

        // Zero Hand star-beam (slim burnished gold core + outer sheath)
        _zeroBeamCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.20f * _scale,
            bottomRadius: 0.20f * _scale,
            height: _zeroBeamLength,
            palette: ZeroHandPalette,
            emission: 2.8f,
            scroll: new Vector2(0.0f, -5.8f));
        _zeroBeamCore.Visible = false;
        VfxPrimitives.SetShaderParam(_zeroBeamCore, "fresnel_power", 1.2f);
        AddChild(_zeroBeamCore);

        _zeroBeamSheath = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.42f * _scale,
            bottomRadius: 0.42f * _scale,
            height: _zeroBeamLength,
            palette: MoltenGoldPalette,
            emission: 1.6f,
            scroll: new Vector2(0.45f, -4.0f));
        _zeroBeamSheath.Visible = false;
        VfxPrimitives.SetShaderParam(_zeroBeamSheath, "fresnel_power", 1.7f);
        AddChild(_zeroBeamSheath);

        // Golden supernova dome at TargetPos
        _supernovaDome = VfxPrimitives.CreateEnergySphere(1.25f * _scale, MoltenGoldPalette, emission: 2.2f, displaceAmp: 0.13f);
        _supernovaDome.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _supernovaDome.Visible = false;
        AddChild(_supernovaDome);

        _supernovaCore = VfxPrimitives.CreateEnergySphere(0.85f * _scale, ZeroHandPalette, emission: 2.8f, displaceAmp: 0.08f);
        _supernovaCore.Position = _targetCorePos;
        _supernovaCore.Visible = false;
        AddChild(_supernovaCore);

        _goldenGroundMark = VfxPrimitives.CreateGroundMark(2.75f * _scale, MoltenGoldPalette, patternType: 0, emission: 3.0f);
        _goldenGroundMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _goldenGroundMark.Visible = false;
        AddChild(_goldenGroundMark);

        for (int i = 0; i < 2; i++)
        {
            VfxPalette pal = i == 0 ? ZeroHandPalette : MoltenGoldPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing((0.40f + i * 0.18f) * _scale, (0.78f + i * 0.24f) * _scale, pal, emission: 4.2f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.08f + i * 0.025f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(pal.Primary, 4.2f);
            ring.MaterialOverride = mat;
            _zeroRings.Add(ring);
            _zeroRingMats.Add(mat);
        }

        // Star-spark rain across the arena after Zero Hand
        _starSparkRain = VfxPrimitives.CreateContinuousParticles(
            count: 54,
            lifetime: 1.05f,
            speedMin: 0.8f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: ZeroHandPalette.Core,
            endColor: MoltenGoldPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            direction: Vector3.Down,
            spread: 65.0f,
            starSprite: true,
            additive: true);
        _starSparkRain.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _starSparkRain.EmissionBoxExtents = new Vector3(2.8f * _scale, 0.6f * _scale, 2.8f * _scale);
        _starSparkRain.Position = Context.TargetPos + Vector3.Up * (4.2f * _scale);
        _starSparkRain.Emitting = false;
        AddChild(_starSparkRain);

        _kannonLight = VfxPrimitives.CreateDynamicLight(MoltenGoldPalette.LightColor, energy: 2.0f, range: 13.5f * _scale);
        _kannonLight.Position = _mandalaPos;
        AddChild(_kannonLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(ZeroHandPalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _impactLight.Position = _targetCorePos;
        AddChild(_impactLight);
    }

    private void UpdatePhase1BodhisattvaMandala(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.42f);
        float openScale = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(2.05f, 2.62f, t);
        float zeroSurge = 1.0f + 0.25f * VfxKit.Bell(t - ZeroHandStart, 0.04f, 0.28f);

        if (_mandalaHalo is not null)
        {
            _mandalaHalo.Visible = fadeOut > 0.01f;
            Basis spin = new(Vector3.Up, t * 0.55f);
            _mandalaHalo.Basis = (_mandalaBasis * spin).Scaled(Vector3.One * openScale);
            VfxPrimitives.SetShaderParam(_mandalaHalo, "progress", VfxKit.EaseOutCubic(openU));
            VfxPrimitives.SetShaderParam(_mandalaHalo, "primary_color", new Color(MoltenGoldPalette.Primary.R, MoltenGoldPalette.Primary.G, MoltenGoldPalette.Primary.B, fadeOut));
            VfxPrimitives.SetShaderParam(_mandalaHalo, "emission_strength", 1.9f * zeroSurge * fadeOut);
        }

        if (_mandalaInnerHalo is not null)
        {
            _mandalaInnerHalo.Visible = fadeOut > 0.01f;
            Basis spin = new(Vector3.Up, -t * 1.15f);
            _mandalaInnerHalo.Basis = (_mandalaBasis * spin).Scaled(Vector3.One * (openScale * (1.0f + 0.08f * Mathf.Sin(t * 8.0f))));
            VfxPrimitives.SetShaderParam(_mandalaInnerHalo, "progress", VfxKit.EaseOutCubic(openU));
            VfxPrimitives.SetShaderParam(_mandalaInnerHalo, "primary_color", new Color(MoltenGoldPalette.Primary.R, MoltenGoldPalette.Primary.G, MoltenGoldPalette.Primary.B, fadeOut));
            VfxPrimitives.SetShaderParam(_mandalaInnerHalo, "emission_strength", 2.2f * zeroSurge * fadeOut);
        }

        float armDissolve = VfxKit.SmoothStep(2.00f, 2.58f, t);
        if (_bodhisattvaArmsRoot is not null)
        {
            _bodhisattvaArmsRoot.Visible = fadeOut > 0.01f;
            _bodhisattvaArmsRoot.Basis = _mandalaBasis.Scaled(Vector3.One * openScale);

            for (int i = 0; i < _bodhisattvaArms.Count; i++)
            {
                float armOpen = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.025f) / 0.28f));
                float pulse = 1.0f + 0.06f * Mathf.Sin(t * 10.0f + i * 0.8f);
                _bodhisattvaArms[i].Scale = new Vector3(1.0f, 1.0f, Mathf.Max(0.05f, armOpen * pulse));

                if (_bodhisattvaArmMats[i] is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("emission_strength", 1.9f * zeroSurge * fadeOut);
                    sm.SetShaderParameter("alpha_val", 0.94f * fadeOut);
                    sm.SetShaderParameter("dissolve", armDissolve);
                }
            }
        }

        float auraFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.52f, t);
        if (_lotusBaseRing is not null && _lotusBaseRingMat is not null)
        {
            float basePulse = 1.0f + 0.10f * Mathf.Sin(t * 7.0f);
            _lotusBaseRing.Visible = auraFade > 0.01f;
            _lotusBaseRing.Scale = new Vector3(openScale * basePulse, 1.0f, openScale * basePulse);
            _lotusBaseRingMat.AlbedoColor = new Color(MoltenGoldPalette.Primary.R, MoltenGoldPalette.Primary.G, MoltenGoldPalette.Primary.B, auraFade);
            _lotusBaseRingMat.EmissionEnergyMultiplier = 1.9f * auraFade;
        }
    }

    private void UpdatePhase2PalmStrikes(float t, float dt)
    {
        const float sweepDuration = 0.16f;
        const float arcLife = 0.34f;
        const float ringLife = 0.40f;

        for (int i = 0; i < _palmStrikes.Count; i++)
        {
            PalmStrikeSpec strike = _palmStrikes[i];
            float age = t - strike.StartTime;

            if (age < 0.0f)
            {
                strike.Arc.Visible = false;
                strike.ShockRing.Visible = false;
                continue;
            }

            // Trigger arena shake and golden impact burst once on live playback when each palm lands
            if (dt > 0.0f && !strike.BurstTriggered && age >= 0.05f)
            {
                strike.BurstTriggered = true;
                Context.Feel?.Shake(0.22f, 0.12f);

                CpuParticles3D palmBurst = VfxPrimitives.CreateParticleBurst(
                    count: 18,
                    lifetime: 0.38f,
                    speedMin: 2.0f * _scale,
                    speedMax: 5.2f * _scale,
                    scaleMin: 0.07f * _scale,
                    scaleMax: 0.16f * _scale,
                    startColor: ZeroHandPalette.Core,
                    endColor: MoltenGoldPalette.Primary,
                    gravity: new Vector3(0.0f, -3.5f, 0.0f),
                    spread: 155.0f,
                    starSprite: true,
                    additive: true);
                palmBurst.Position = strike.ImpactPos + Vector3.Up * (0.35f * _scale);
                AddChild(palmBurst);
            }

            // Sweeping golden palm-strike arc from above onto impact point
            if (age <= arcLife)
            {
                float sweepU = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / sweepDuration));
                float fade = 1.0f - VfxKit.SmoothStep(sweepDuration * 0.65f, arcLife, age);
                strike.Arc.Visible = fade > 0.01f;
                strike.Arc.Position = strike.ImpactPos + Vector3.Up * (Mathf.Lerp(1.85f, 0.52f, sweepU) * _scale);
                strike.Arc.Rotation = strike.BaseRotation + new Vector3(0.0f, strike.SpinDirection * sweepU * 0.52f, 0.0f);
                strike.Arc.Scale = Vector3.One * (0.85f + 0.35f * sweepU);

                VfxPrimitives.SetShaderParam(strike.Arc, "progress", sweepU);
                VfxPrimitives.SetShaderParam(strike.Arc, "alpha_scale", fade);
                VfxPrimitives.SetShaderParam(strike.Arc, "emission_strength", 4.8f * fade);
            }
            else
            {
                strike.Arc.Visible = false;
            }

            // Golden shockwave ring at the struck tile
            float ringAge = age - 0.04f;
            if (ringAge > 0.0f && ringAge < ringLife)
            {
                float ru = VfxKit.Clamp01(ringAge / ringLife);
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ru);
                float rScale = Mathf.Lerp(0.42f, 2.25f, VfxKit.EaseOutCubic(ru));
                strike.ShockRing.Visible = rAlpha > 0.01f;
                strike.ShockRing.Scale = new Vector3(rScale, 1.0f, rScale);
                strike.RingMaterial.AlbedoColor = new Color(MoltenGoldPalette.Primary.R, MoltenGoldPalette.Primary.G, MoltenGoldPalette.Primary.B, rAlpha);
                strike.RingMaterial.EmissionEnergyMultiplier = 3.8f * rAlpha;
            }
            else
            {
                strike.ShockRing.Visible = false;
            }
        }
    }

    private void UpdatePhase3ZeroHandAndSupernova(float t)
    {
        if (t < ZeroHandStart)
        {
            HidePhase3Nodes();
            return;
        }

        // Brief incandescent charge orb at mandala core (1.40 -> 1.52s)
        if (_zeroChargeOrb is not null)
        {
            float chargeBell = VfxKit.Bell(t - ZeroHandStart, 0.04f, 0.16f);
            _zeroChargeOrb.Visible = chargeBell > 0.02f;
            _zeroChargeOrb.Scale = Vector3.One * (0.65f + 0.95f * chargeBell);
            VfxPrimitives.SetShaderParam(_zeroChargeOrb, "alpha_scale", chargeBell);
            VfxPrimitives.SetShaderParam(_zeroChargeOrb, "emission_strength", 6.2f * chargeBell);
        }

        // Zero Hand star-beam erupts from mandala core across TargetPos at 1.45s
        const float beamEnd = 2.45f;
        if (t >= ImpactTime - 0.03f && t <= beamEnd)
        {
            float shootU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - (ImpactTime - 0.03f)) / 0.08f));
            float narrowU = VfxKit.SmoothStep(1.88f, beamEnd, t);
            float beamAlpha = 1.0f - VfxKit.SmoothStep(2.05f, beamEnd, t);
            float flicker = 0.92f + 0.12f * VfxKit.Flicker(t, 24.0f);

            float lenFrac = Mathf.Max(0.06f, shootU);
            float widthFrac = Mathf.Lerp(1.0f, 0.08f, narrowU) * flicker * (1.0f + 0.20f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.20f));
            Vector3 beamCenter = _mandalaPos + _zeroBeamBasis.Y * (_zeroBeamLength * lenFrac * 0.5f);

            if (_zeroBeamCore is not null)
            {
                _zeroBeamCore.Visible = beamAlpha > 0.01f;
                _zeroBeamCore.Position = beamCenter;
                _zeroBeamCore.Basis = _zeroBeamBasis;
                _zeroBeamCore.Scale = new Vector3(widthFrac, lenFrac, widthFrac);
                VfxPrimitives.SetShaderParam(_zeroBeamCore, "alpha_scale", beamAlpha);
                VfxPrimitives.SetShaderParam(_zeroBeamCore, "dissolve", narrowU);
                VfxPrimitives.SetShaderParam(_zeroBeamCore, "emission_strength", 2.8f * beamAlpha);
            }

            if (_zeroBeamSheath is not null)
            {
                _zeroBeamSheath.Visible = beamAlpha > 0.01f;
                _zeroBeamSheath.Position = beamCenter;
                _zeroBeamSheath.Basis = _zeroBeamBasis;
                _zeroBeamSheath.Scale = new Vector3(widthFrac * 1.05f, lenFrac, widthFrac * 1.05f);
                VfxPrimitives.SetShaderParam(_zeroBeamSheath, "alpha_scale", beamAlpha * 0.80f);
                VfxPrimitives.SetShaderParam(_zeroBeamSheath, "dissolve", narrowU);
                VfxPrimitives.SetShaderParam(_zeroBeamSheath, "emission_strength", 1.6f * beamAlpha);
            }
        }
        else
        {
            if (_zeroBeamCore is not null) _zeroBeamCore.Visible = false;
            if (_zeroBeamSheath is not null) _zeroBeamSheath.Visible = false;
        }

        // Supernova dome & ground mark at TargetPos for t >= ImpactTime
        if (t >= ImpactTime)
        {
            float age = t - ImpactTime;
            float domeU = VfxKit.Clamp01(age / 0.82f);
            float domeAlpha = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, domeU);
            float domeDissolve = VfxKit.SmoothStep(0.42f, 1.0f, domeU);

            if (_supernovaDome is not null)
            {
                _supernovaDome.Visible = domeAlpha > 0.01f;
                float s = Mathf.Lerp(0.48f, 2.55f, VfxKit.EaseOutCubic(domeU));
                _supernovaDome.Scale = new Vector3(s, s * 0.82f, s);
                VfxPrimitives.SetShaderParam(_supernovaDome, "alpha_scale", domeAlpha * 0.85f);
                VfxPrimitives.SetShaderParam(_supernovaDome, "dissolve", domeDissolve);
                VfxPrimitives.SetShaderParam(_supernovaDome, "emission_strength", 2.2f * domeAlpha);
            }

            if (_supernovaCore is not null)
            {
                float coreU = VfxKit.Clamp01(age / 0.42f);
                float coreAlpha = 1.0f - VfxKit.EaseOutQuad(coreU);
                _supernovaCore.Visible = coreAlpha > 0.01f;
                _supernovaCore.Scale = Vector3.One * Mathf.Lerp(0.55f, 2.25f, VfxKit.EaseOutCubic(coreU));
                VfxPrimitives.SetShaderParam(_supernovaCore, "alpha_scale", coreAlpha);
                VfxPrimitives.SetShaderParam(_supernovaCore, "emission_strength", 2.8f * coreAlpha);
            }

            if (_goldenGroundMark is not null)
            {
                float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.16f));
                float fade = 1.0f - VfxKit.SmoothStep(2.05f, Duration - 0.08f, t);
                _goldenGroundMark.Visible = fade > 0.01f;
                _goldenGroundMark.Scale = Vector3.One * reveal;
                VfxPrimitives.SetShaderParam(_goldenGroundMark, "progress", reveal);
                VfxPrimitives.SetShaderParam(_goldenGroundMark, "fade", fade);
            }

            for (int i = 0; i < _zeroRings.Count; i++)
            {
                float rAge = age - i * 0.14f;
                const float rLife = 0.72f;
                MeshInstance3D ring = _zeroRings[i];
                StandardMaterial3D mat = _zeroRingMats[i];

                if (rAge <= 0.0f || rAge >= rLife)
                {
                    ring.Visible = false;
                    continue;
                }

                float ru = VfxKit.Clamp01(rAge / rLife);
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ru);
                float rScale = Mathf.Lerp(0.45f, 3.65f + i * 0.6f, VfxKit.EaseOutCubic(ru));
                ring.Visible = rAlpha > 0.01f;
                ring.Scale = new Vector3(rScale, 1.0f, rScale);
                Color c = i == 0 ? ZeroHandPalette.Core : MoltenGoldPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, rAlpha);
                mat.EmissionEnergyMultiplier = 4.2f * rAlpha;
            }
        }
        else
        {
            if (_supernovaDome is not null) _supernovaDome.Visible = false;
            if (_supernovaCore is not null) _supernovaCore.Visible = false;
            if (_goldenGroundMark is not null) _goldenGroundMark.Visible = false;
            for (int i = 0; i < _zeroRings.Count; i++) _zeroRings[i].Visible = false;
        }

        if (_starSparkRain is not null)
        {
            _starSparkRain.Emitting = t >= 1.52f && t <= 2.48f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_kannonLight is not null)
        {
            float buildup = VfxKit.Span(t, 0.0f, 2.55f, soft: 0.25f) * 3.2f;
            float zeroPulse = VfxKit.Bell(t - ZeroHandStart, 0.04f, 0.35f) * 5.6f;
            _kannonLight.LightEnergy = buildup + zeroPulse;
        }

        if (_impactLight is not null)
        {
            float palmGlow = VfxKit.Span(t, PalmStrikeStart, ImpactTime, soft: 0.12f) * 2.8f;
            float zeroFlood = VfxKit.Span(t, ImpactTime - 0.02f, 2.35f, soft: 0.16f) * 3.6f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.38f) * 8.4f;
            _impactLight.LightEnergy = palmGlow + zeroFlood + impactSpike;
        }
    }

    private void HidePhase3Nodes()
    {
        if (_zeroChargeOrb is not null) _zeroChargeOrb.Visible = false;
        if (_zeroBeamCore is not null) _zeroBeamCore.Visible = false;
        if (_zeroBeamSheath is not null) _zeroBeamSheath.Visible = false;
        if (_supernovaDome is not null) _supernovaDome.Visible = false;
        if (_supernovaCore is not null) _supernovaCore.Visible = false;
        if (_goldenGroundMark is not null) _goldenGroundMark.Visible = false;
        for (int i = 0; i < _zeroRings.Count; i++) _zeroRings[i].Visible = false;
        if (_starSparkRain is not null) _starSparkRain.Emitting = false;
    }

    private static ArrayMesh CreateBodhisattvaArmMesh(float length, float width)
    {
        float armLen = length * 0.72f;
        float palmLen = length * 0.28f;
        float armW = width * 0.28f;
        float palmW = width * 0.56f;
        float halfD = width * 0.14f;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Tapered forearm prism extending along +Z from 0 to armLen, terminating in a flared open Bodhisattva palm
        AddBoxSection(st, new Vector3(0.0f, 0.0f, armLen * 0.5f), new Vector3(armW, halfD * 2.0f, armLen));
        AddBoxSection(st, new Vector3(0.0f, 0.0f, armLen + palmLen * 0.42f), new Vector3(palmW, halfD * 1.5f, palmLen * 0.72f));

        // Stylized splayed fingertips at outer tip of the palm
        for (int f = -1; f <= 1; f++)
        {
            float fx = f * palmW * 0.34f;
            float fz = armLen + palmLen * 0.86f;
            AddBoxSection(st, new Vector3(fx, 0.0f, fz), new Vector3(palmW * 0.22f, halfD * 1.2f, palmLen * 0.34f));
        }

        return st.Commit();
    }

    private static void AddBoxSection(SurfaceTool st, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3 p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = center + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p110 = center + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p010 = center + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p001 = center + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = center + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p111 = center + new Vector3(h.X, h.Y, h.Z);
        Vector3 p011 = center + new Vector3(-h.X, h.Y, h.Z);

        AddQuad(st, p001, p101, p111, p011, 0.6f, 0.9f);
        AddQuad(st, p100, p000, p010, p110, 0.1f, 0.4f);
        AddQuad(st, p101, p100, p110, p111, 0.3f, 0.7f);
        AddQuad(st, p000, p001, p011, p010, 0.3f, 0.7f);
        AddQuad(st, p011, p111, p110, p010, 0.5f, 0.95f);
        AddQuad(st, p000, p100, p101, p001, 0.2f, 0.6f);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;
        st.SetNormal(n); st.SetUV(new Vector2(0.0f, v0)); st.AddVertex(a);
        st.SetNormal(n); st.SetUV(new Vector2(1.0f, v0)); st.AddVertex(b);
        st.SetNormal(n); st.SetUV(new Vector2(1.0f, v1)); st.AddVertex(c);
        st.SetNormal(n); st.SetUV(new Vector2(0.0f, v0)); st.AddVertex(a);
        st.SetNormal(n); st.SetUV(new Vector2(1.0f, v1)); st.AddVertex(c);
        st.SetNormal(n); st.SetUV(new Vector2(0.0f, v1)); st.AddVertex(d);
    }
}
