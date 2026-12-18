using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Gon Freecss's <i>Jajanken: Rock (Guu)</i> VFX.
/// Phase 1 (0.0-0.85s): Violent blazing golden-orange Enhancer Nen aura erupts around the caster
/// with swirling ground dust rings while an incandescent amber-gold <i>Ko</i> sphere condenses at
/// the fist, crackling with 4 jagged aura ribbons and inward-streaming sparks.
/// Phase 2 (0.85-1.75s): A colossal golden-orange concussive punch-cannon shockwave cone and
/// 3 nested vertical shock rings roar into the target at 1.05s, detonating an incandescent
/// impact dome, cracked earth decal, flying rock rubble, and roaring orange-gold sparks.
/// Phase 3 (1.75-2.35s): Golden aura flames dissipate upward into embers.
/// </summary>
[VfxSpell("jajanken_rock")]
public partial class JajankenRockVfx : VfxBaseEffect
{
    private const int AuraRibbonCount = 4;
    private const int AuraRibbonSamples = 12;
    private const int ForwardRingCount = 3;
    private const int RubbleCount = 8;
    private const int GroundDustRingCount = 2;

    private const float ChargeEndTime = 0.85f;
    private const float PunchBlastEndTime = 1.75f;

    private static readonly VfxPalette EnhancerAuraPalette = new(
        Core: new Color(1.00f, 0.98f, 0.84f, 1.0f),
        Primary: new Color(1.00f, 0.62f, 0.08f, 1.0f),
        Secondary: new Color(0.90f, 0.22f, 0.02f, 1.0f),
        DarkAccent: new Color(0.24f, 0.08f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.74f, 0.24f, 1.0f));

    private static readonly VfxPalette KoCorePalette = new(
        Core: new Color(1.00f, 1.00f, 0.92f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.24f, 1.0f),
        Secondary: new Color(1.00f, 0.44f, 0.06f, 1.0f),
        DarkAccent: new Color(0.26f, 0.09f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.88f, 0.46f, 1.0f));

    private readonly struct RubblePiece
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly Vector3 StartOffset;
        public readonly Vector3 EndOffset;
        public readonly float ArcHeight;
        public readonly float FlightDuration;
        public readonly Vector3 SpinRate;

        public RubblePiece(
            MeshInstance3D node,
            StandardMaterial3D material,
            Vector3 startOffset,
            Vector3 endOffset,
            float arcHeight,
            float flightDuration,
            Vector3 spinRate)
        {
            Node = node;
            Material = material;
            StartOffset = startOffset;
            EndOffset = endOffset;
            ArcHeight = arcHeight;
            FlightDuration = flightDuration;
            SpinRate = spinRate;
        }
    }

    private readonly Vector3[] _ribbonBuffer = new Vector3[AuraRibbonSamples];
    private readonly List<MeshInstance3D> _auraRibbons = new();
    private readonly List<MeshInstance3D> _groundDustRings = new();
    private readonly List<StandardMaterial3D> _groundDustRingMats = new();
    private readonly List<MeshInstance3D> _forwardShockRings = new();
    private readonly List<StandardMaterial3D> _forwardShockRingMats = new();
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly List<StandardMaterial3D> _aoeRingMats = new();
    private readonly List<RubblePiece> _rubblePieces = new();

    private float _scale;
    private float _punchDistance;
    private Vector3 _forward;
    private Vector3 _perp;
    private Vector3 _koFistPos;
    private Vector3 _impactCenterPos;
    private Basis _punchCylBasis;
    private Basis _uprightRingBasis;

    private MeshInstance3D? _casterAuraOuter;
    private MeshInstance3D? _casterAuraInner;
    private MeshInstance3D? _koSphere;
    private MeshInstance3D? _koHaloRing;
    private StandardMaterial3D? _koHaloMat;
    private CpuParticles3D? _inwardSparks;

    private MeshInstance3D? _punchConeOuter;
    private MeshInstance3D? _punchConeCore;
    private MeshInstance3D? _impactDome;
    private MeshInstance3D? _impactCoreFlash;
    private MeshInstance3D? _crackedEarthMark;
    private CpuParticles3D? _dissipateEmbers;
    private OmniLight3D? _nenLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float flatDist = flatDelta.Length();
        _forward = flatDist > 1e-4f ? flatDelta / flatDist : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _koFistPos = Context.CasterPos + _forward * (0.6f * _scale) + Vector3.Up * (0.9f * _scale);
        _impactCenterPos = Context.TargetPos + Vector3.Up * (0.65f * _scale);

        Vector3 punchVec = _impactCenterPos - _koFistPos;
        float punchLen = punchVec.Length();
        _punchDistance = Mathf.Max(2.2f * _scale, punchLen);
        Vector3 punchDir = punchLen > 1e-4f ? punchVec / punchLen : _forward;
        Vector3 refUp = Mathf.Abs(punchDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 axisX = punchDir.Cross(refUp).Normalized();
        Vector3 axisZ = axisX.Cross(punchDir).Normalized();
        _punchCylBasis = new Basis(axisX, punchDir, axisZ);
        _uprightRingBasis = new Basis(_perp, _forward, _perp.Cross(_forward).Normalized());

        _auraRibbons.Clear();
        _groundDustRings.Clear();
        _groundDustRingMats.Clear();
        _forwardShockRings.Clear();
        _forwardShockRingMats.Clear();
        _aoeRings.Clear();
        _aoeRingMats.Clear();
        _rubblePieces.Clear();

        SetupPhase1CasterAuraAndKo();
        SetupPhase2PunchCannonAndDetonation();
        SetupPhase3EmbersAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.40f, -3.2f);

        // Roaring orange-gold impact sparks
        CpuParticles3D sparkBurst = VfxPrimitives.CreateParticleBurst(
            count: 62,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: KoCorePalette.Core,
            endColor: EnhancerAuraPalette.Secondary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        sparkBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(sparkBurst);

        // Concussive dust blast puff
        CpuParticles3D dustBlast = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.85f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: EnhancerAuraPalette.Primary,
            endColor: EnhancerAuraPalette.DarkAccent,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 150.0f,
            starSprite: false,
            additive: false);
        dustBlast.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(dustBlast);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1CasterAuraAndKo(t);
        UpdatePhase2PunchCannonAndDetonation(t);
        UpdateRubble(t);
        UpdatePhase3EmbersAndLight(t);
    }

    private void SetupPhase1CasterAuraAndKo()
    {
        // Violent blazing golden-orange Enhancer Nen aura cylinder around CasterPos
        _casterAuraOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.05f * _scale,
            bottomRadius: 0.72f * _scale,
            height: 2.65f * _scale,
            palette: EnhancerAuraPalette,
            emission: 3.4f,
            scroll: new Vector2(0.55f, -3.6f));
        _casterAuraOuter.Position = Context.CasterPos + Vector3.Up * (1.32f * _scale);
        VfxPrimitives.SetShaderParam(_casterAuraOuter, "fresnel_power", 1.4f);
        AddChild(_casterAuraOuter);

        _casterAuraInner = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.68f * _scale,
            bottomRadius: 0.52f * _scale,
            height: 2.35f * _scale,
            palette: KoCorePalette,
            emission: 4.2f,
            scroll: new Vector2(-0.65f, -4.4f));
        _casterAuraInner.Position = Context.CasterPos + Vector3.Up * (1.18f * _scale);
        VfxPrimitives.SetShaderParam(_casterAuraInner, "fresnel_power", 1.6f);
        AddChild(_casterAuraInner);

        // Swirling ground dust rings around CasterPos
        for (int i = 0; i < GroundDustRingCount; i++)
        {
            float inner = (0.48f + i * 0.28f) * _scale;
            float outer = inner + (0.34f + i * 0.14f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, EnhancerAuraPalette, emission: 3.2f);
            ring.Position = Context.CasterPos + new Vector3(0.0f, 0.07f + i * 0.03f, 0.0f);
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(EnhancerAuraPalette.Primary, 3.2f);
            ring.MaterialOverride = mat;
            _groundDustRings.Add(ring);
            _groundDustRingMats.Add(mat);
        }

        // Blindingly dense incandescent amber-gold Ko sphere at CasterPos + forward * 0.6f + Up * 0.9f
        _koSphere = VfxPrimitives.CreateEnergySphere(0.46f * _scale, KoCorePalette, emission: 4.8f, displaceAmp: 0.11f);
        _koSphere.Position = _koFistPos;
        AddChild(_koSphere);

        _koHaloRing = VfxPrimitives.CreateShockRing(0.40f * _scale, 0.58f * _scale, KoCorePalette, emission: 3.8f);
        _koHaloRing.Position = _koFistPos;
        AddChild(_koHaloRing);
        _koHaloMat = _koHaloRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(KoCorePalette.Primary, 3.8f);
        _koHaloRing.MaterialOverride = _koHaloMat;

        // 4 jagged golden-orange aura ribbons crackling around caster and Ko fist
        for (int i = 0; i < AuraRibbonCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? EnhancerAuraPalette : KoCorePalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 4.4f, jitterAmp: 0.075f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.32f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.08f);
            AddChild(ribbon);
            _auraRibbons.Add(ribbon);
        }

        // Inward-streaming sparks condensing into Ko fist
        _inwardSparks = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.42f,
            speedMin: 0.35f * _scale,
            speedMax: 1.10f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: KoCorePalette.Core,
            endColor: EnhancerAuraPalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _inwardSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        _inwardSparks.EmissionSphereRadius = 1.65f * _scale;
        _inwardSparks.RadialAccelMin = -6.8f * _scale;
        _inwardSparks.RadialAccelMax = -3.6f * _scale;
        _inwardSparks.Position = _koFistPos;
        _inwardSparks.Emitting = true;
        AddChild(_inwardSparks);
    }

    private void SetupPhase2PunchCannonAndDetonation()
    {
        // Concussive punch-cannon shockwave cone tightened to 0.80m topRadius with deep-orange outer contrast
        _punchConeOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.80f * _scale,
            bottomRadius: 0.20f * _scale,
            height: _punchDistance,
            palette: EnhancerAuraPalette,
            emission: 2.1f,
            scroll: new Vector2(0.0f, -5.2f));
        _punchConeOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_punchConeOuter, "fresnel_power", 1.4f);
        AddChild(_punchConeOuter);

        _punchConeCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.42f * _scale,
            bottomRadius: 0.12f * _scale,
            height: _punchDistance,
            palette: KoCorePalette,
            emission: 2.8f,
            scroll: new Vector2(0.35f, -6.4f));
        _punchConeCore.Visible = false;
        VfxPrimitives.SetShaderParam(_punchConeCore, "fresnel_power", 1.2f);
        AddChild(_punchConeCore);

        // 3 nested forward-blasting vertical shock rings
        for (int i = 0; i < ForwardRingCount; i++)
        {
            float inner = (0.34f + i * 0.10f) * _scale;
            float outer = inner + (0.32f - i * 0.04f) * _scale;
            VfxPalette ringPal = i == 0 ? KoCorePalette : EnhancerAuraPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, ringPal, emission: 4.2f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(ringPal.Primary, 4.2f);
            ring.MaterialOverride = mat;
            _forwardShockRings.Add(ring);
            _forwardShockRingMats.Add(mat);
        }

        // Blazing golden-white impact dome (kept compact so flying basalt rubble pops clearly)
        _impactDome = VfxPrimitives.CreateEnergySphere(1.0f * _scale, EnhancerAuraPalette, emission: 2.4f, displaceAmp: 0.10f);
        _impactDome.Position = Context.TargetPos + Vector3.Up * (0.32f * _scale);
        _impactDome.Visible = false;
        AddChild(_impactDome);

        _impactCoreFlash = VfxPrimitives.CreateEnergySphere(0.65f * _scale, KoCorePalette, emission: 3.0f, displaceAmp: 0.06f);
        _impactCoreFlash.Position = Context.TargetPos + Vector3.Up * (0.42f * _scale);
        _impactCoreFlash.Visible = false;
        AddChild(_impactCoreFlash);

        // Cracked earth decal (patternType = 2)
        _crackedEarthMark = VfxPrimitives.CreateGroundMark(2.45f * _scale, EnhancerAuraPalette, patternType: 2, emission: 2.8f);
        _crackedEarthMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _crackedEarthMark.Visible = false;
        AddChild(_crackedEarthMark);

        // Secondary AoE tile shock rings
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aoe = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.46f * _scale, EnhancerAuraPalette, emission: 3.4f);
            aoe.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            aoe.Visible = false;
            AddChild(aoe);

            StandardMaterial3D mat = aoe.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(EnhancerAuraPalette.Primary, 3.4f);
            aoe.MaterialOverride = mat;
            _aoeRings.Add(aoe);
            _aoeRingMats.Add(mat);
        }

        // Flying rock rubble
        for (int i = 0; i < RubbleCount; i++)
        {
            float angle = (i / (float)RubbleCount) * Mathf.Tau + (VfxKit.Hash(i, 19, 37) - 0.5f) * 0.45f;
            float dist = Mathf.Lerp(1.35f, 3.35f, VfxKit.Hash(i, 41, 61)) * _scale;
            float arcH = Mathf.Lerp(1.25f, 2.95f, VfxKit.Hash(i, 71, 89)) * _scale;
            float rockRadius = Mathf.Lerp(0.11f, 0.23f, VfxKit.Hash(i, 103, 127)) * _scale;
            float flightDur = Mathf.Lerp(0.50f, 0.82f, VfxKit.Hash(i, 149, 173));

            StandardMaterial3D rockMat = new()
            {
                AlbedoColor = new Color(0.28f, 0.16f, 0.08f, 1.0f),
                Roughness = 0.78f,
                EmissionEnabled = true,
                Emission = EnhancerAuraPalette.Primary,
                EmissionEnergyMultiplier = 1.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };

            MeshInstance3D rockNode = new()
            {
                Mesh = VfxPrimitives.CreateRockMesh(rockRadius, seed: i + 31),
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(rockNode);

            Vector3 startOff = new(Mathf.Cos(angle) * 0.22f * _scale, 0.22f * _scale, Mathf.Sin(angle) * 0.22f * _scale);
            Vector3 endOff = new(Mathf.Cos(angle) * dist, 0.06f * _scale, Mathf.Sin(angle) * dist);
            Vector3 spin = new(
                Mathf.Lerp(5.5f, 12.0f, VfxKit.Hash(i, 5, 11)),
                Mathf.Lerp(4.5f, 10.0f, VfxKit.Hash(i, 13, 23)),
                Mathf.Lerp(5.0f, 11.5f, VfxKit.Hash(i, 29, 43)));

            _rubblePieces.Add(new RubblePiece(rockNode, rockMat, startOff, endOff, arcH, flightDur, spin));
        }
    }

    private void SetupPhase3EmbersAndLight()
    {
        _dissipateEmbers = VfxPrimitives.CreateContinuousParticles(
            count: 38,
            lifetime: 0.78f,
            speedMin: 0.9f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: KoCorePalette.Core,
            endColor: EnhancerAuraPalette.Secondary,
            gravity: new Vector3(0.0f, 2.4f, 0.0f),
            direction: Vector3.Up,
            spread: 68.0f,
            starSprite: true,
            additive: true);
        _dissipateEmbers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _dissipateEmbers.EmissionRingRadius = 1.65f * _scale;
        _dissipateEmbers.EmissionRingInnerRadius = 0.25f * _scale;
        _dissipateEmbers.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _dissipateEmbers.Emitting = false;
        AddChild(_dissipateEmbers);

        _nenLight = VfxPrimitives.CreateDynamicLight(EnhancerAuraPalette.LightColor, energy: 1.5f, range: 11.5f * _scale);
        _nenLight.Position = _koFistPos;
        AddChild(_nenLight);
    }

    private void UpdatePhase1CasterAuraAndKo(float t)
    {
        float chargeRamp = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.28f));
        float chargePeak = VfxKit.Clamp01(t / ChargeEndTime);
        // Fade caster open cylinders completely before ImpactTime while keeping Ko fist flare & ribbons
        float auraFade = 1.0f - VfxKit.SmoothStep(ChargeEndTime - 0.10f, ImpactTime - 0.03f, t);
        float dissolve = VfxKit.SmoothStep(ChargeEndTime - 0.06f, ImpactTime - 0.03f, t);
        float flicker = 0.88f + 0.18f * VfxKit.Flicker(t, 24.0f);

        if (_casterAuraOuter is not null)
        {
            _casterAuraOuter.Visible = auraFade > 0.01f;
            float sXZ = Mathf.Lerp(0.55f, 1.24f, chargeRamp) * flicker * (1.0f + 0.25f * dissolve);
            float sY = Mathf.Lerp(0.35f, 1.18f, chargeRamp) * (1.0f + 0.22f * chargePeak);
            _casterAuraOuter.Scale = new Vector3(sXZ, sY, sXZ);
            _casterAuraOuter.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterAuraOuter, "alpha_scale", auraFade * 0.88f);
            VfxPrimitives.SetShaderParam(_casterAuraOuter, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_casterAuraOuter, "emission_strength", (3.2f + 1.8f * chargePeak) * auraFade);
        }

        if (_casterAuraInner is not null)
        {
            _casterAuraInner.Visible = auraFade > 0.01f;
            float sXZ = Mathf.Lerp(0.45f, 1.10f, chargeRamp) * flicker;
            float sY = Mathf.Lerp(0.30f, 1.12f, chargeRamp);
            _casterAuraInner.Scale = new Vector3(sXZ, sY, sXZ);
            _casterAuraInner.Rotation = new Vector3(0.0f, -t * 3.1f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterAuraInner, "alpha_scale", auraFade * 0.92f);
            VfxPrimitives.SetShaderParam(_casterAuraInner, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_casterAuraInner, "emission_strength", (4.0f + 2.2f * chargePeak) * auraFade);
        }

        // Swirling ground dust rings around CasterPos
        for (int i = 0; i < _groundDustRings.Count; i++)
        {
            MeshInstance3D ring = _groundDustRings[i];
            StandardMaterial3D mat = _groundDustRingMats[i];
            float cycle = ((t * 1.85f) + i * 0.5f) % 1.0f;
            float rScale = Mathf.Lerp(0.65f, 2.05f, VfxKit.EaseOutCubic(cycle));
            float rAlpha = (1.0f - cycle) * VfxKit.Span(t, 0.0f, 1.15f, 0.14f);
            ring.Visible = rAlpha > 0.01f;
            ring.Scale = new Vector3(rScale, 1.0f, rScale);
            ring.Rotation = new Vector3(0.0f, (i % 2 == 0 ? 1.0f : -1.0f) * t * 3.8f, 0.0f);
            mat.AlbedoColor = new Color(EnhancerAuraPalette.Primary.R, EnhancerAuraPalette.Primary.G, EnhancerAuraPalette.Primary.B, rAlpha);
            mat.EmissionEnergyMultiplier = 3.2f * rAlpha;
        }

        // Incandescent Ko sphere condenses violently at fist, then surges forward at 0.85 -> 1.05s
        if (_koSphere is not null)
        {
            if (t <= ChargeEndTime)
            {
                float condense = Mathf.Lerp(1.38f, 0.78f, VfxKit.EaseInCubic(chargePeak));
                float pulse = 1.0f + 0.16f * Mathf.Sin(t * 36.0f);
                _koSphere.Visible = true;
                _koSphere.Position = _koFistPos;
                _koSphere.Scale = Vector3.One * (condense * pulse);
                VfxPrimitives.SetShaderParam(_koSphere, "emission_strength", 4.2f + 4.4f * chargePeak);
                VfxPrimitives.SetShaderParam(_koSphere, "alpha_scale", 0.96f);
            }
            else if (t <= ImpactTime + 0.08f)
            {
                float thrustU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - ChargeEndTime) / (ImpactTime - ChargeEndTime)));
                Vector3 punchTip = _koFistPos.Lerp(_impactCenterPos, thrustU);
                float punchAlpha = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.08f, t);
                _koSphere.Visible = punchAlpha > 0.01f;
                _koSphere.Position = punchTip;
                _koSphere.Scale = Vector3.One * Mathf.Lerp(0.82f, 1.45f, thrustU);
                VfxPrimitives.SetShaderParam(_koSphere, "emission_strength", 8.5f * punchAlpha);
                VfxPrimitives.SetShaderParam(_koSphere, "alpha_scale", punchAlpha);
            }
            else
            {
                _koSphere.Visible = false;
            }
        }

        if (_koHaloRing is not null && _koHaloMat is not null)
        {
            float haloFade = 1.0f - VfxKit.SmoothStep(ChargeEndTime - 0.05f, ImpactTime, t);
            if (haloFade <= 0.01f)
            {
                _koHaloRing.Visible = false;
            }
            else
            {
                float contract = Mathf.Lerp(1.65f, 0.52f, VfxKit.EaseInCubic(chargePeak));
                _koHaloRing.Visible = true;
                _koHaloRing.Position = _koFistPos;
                _koHaloRing.Basis = _uprightRingBasis * new Basis(Vector3.Up, t * 5.2f);
                _koHaloRing.Scale = new Vector3(contract, 1.0f, contract);
                _koHaloMat.AlbedoColor = new Color(KoCorePalette.Core.R, KoCorePalette.Core.G, KoCorePalette.Core.B, haloFade);
                _koHaloMat.EmissionEnergyMultiplier = 4.2f * haloFade;
            }
        }

        if (_inwardSparks is not null)
        {
            _inwardSparks.Emitting = t < ChargeEndTime;
        }

        // 4 jagged golden-orange aura ribbons crackling around caster and Ko fist
        float ribbonSpan = VfxKit.Span(t, 0.02f, 1.18f, soft: 0.14f);
        int frame = Mathf.FloorToInt(t * 24.0f);
        for (int i = 0; i < _auraRibbons.Count; i++)
        {
            MeshInstance3D ribbon = _auraRibbons[i];
            if (ribbonSpan <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float baseAngle = i * (Mathf.Tau / AuraRibbonCount) + t * (3.2f + i * 0.45f);
            float radius = Mathf.Lerp(0.95f, 0.42f, chargePeak) * _scale;
            Vector3 start = Context.CasterPos + new Vector3(Mathf.Cos(baseAngle) * radius, 0.15f * _scale, Mathf.Sin(baseAngle) * radius);
            Vector3 end = _koFistPos + new Vector3(Mathf.Cos(baseAngle + 1.4f) * 0.36f * _scale, (0.2f + 0.35f * (i % 2)) * _scale, Mathf.Sin(baseAngle + 1.4f) * 0.36f * _scale);

            for (int s = 0; s < AuraRibbonSamples; s++)
            {
                float u = s / (float)(AuraRibbonSamples - 1);
                float env = Mathf.Sin(u * Mathf.Pi);
                float spiralA = baseAngle + u * 3.8f;
                Vector3 swirl = new Vector3(Mathf.Cos(spiralA), 0.35f * Mathf.Sin(u * Mathf.Tau), Mathf.Sin(spiralA)) * (0.28f * _scale * env);
                float jitterX = (VfxKit.Hash(frame, s, 400 + i * 31) * 2.0f - 1.0f) * 0.16f * _scale * env;
                float jitterY = (VfxKit.Hash(frame, s, 700 + i * 31) * 2.0f - 1.0f) * 0.14f * _scale * env;
                _ribbonBuffer[s] = start.Lerp(end, u) + swirl + new Vector3(jitterX, jitterY, -jitterX * 0.7f);
            }

            float w = (0.11f + 0.05f * chargePeak) * _scale * ribbonSpan;
            VfxPrimitives.UpdateRibbon(ribbon, _ribbonBuffer, w, w * 0.45f);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", ribbonSpan);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 4.4f + 1.8f * chargePeak);
        }
    }

    private void UpdatePhase2PunchCannonAndDetonation(float t)
    {
        if (t < ChargeEndTime)
        {
            HidePhase2Nodes();
            return;
        }

        // Concussive punch-cannon shockwave cone blasts from Ko fist toward TargetPos (peaks at 1.05s)
        float blastStart = ImpactTime - 0.08f;
        float blastAge = t - blastStart;
        float blastFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.16f, PunchBlastEndTime - 0.12f, t);
        float coneDissolve = VfxKit.SmoothStep(ImpactTime + 0.12f, PunchBlastEndTime - 0.10f, t);

        if (blastAge > 0.0f && blastFade > 0.01f)
        {
            float extendU = VfxKit.EaseOutCubic(VfxKit.Clamp01(blastAge / 0.12f));
            float curLenFrac = Mathf.Max(0.08f, extendU);
            float flareWidth = Mathf.Lerp(0.55f, 1.0f, extendU) * (1.0f + 0.12f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.18f));
            Vector3 coneOrigin = _koFistPos + _punchCylBasis.Y * (_punchDistance * curLenFrac * 0.5f);

            if (_punchConeOuter is not null)
            {
                _punchConeOuter.Visible = true;
                _punchConeOuter.Position = coneOrigin;
                _punchConeOuter.Basis = _punchCylBasis;
                _punchConeOuter.Scale = new Vector3(flareWidth, curLenFrac, flareWidth);
                VfxPrimitives.SetShaderParam(_punchConeOuter, "alpha_scale", blastFade * 0.88f);
                VfxPrimitives.SetShaderParam(_punchConeOuter, "dissolve", coneDissolve);
                VfxPrimitives.SetShaderParam(_punchConeOuter, "emission_strength", 2.1f * blastFade);
            }

            if (_punchConeCore is not null)
            {
                _punchConeCore.Visible = true;
                _punchConeCore.Position = coneOrigin;
                _punchConeCore.Basis = _punchCylBasis;
                _punchConeCore.Scale = new Vector3(flareWidth * 0.92f, curLenFrac, flareWidth * 0.92f);
                VfxPrimitives.SetShaderParam(_punchConeCore, "alpha_scale", blastFade);
                VfxPrimitives.SetShaderParam(_punchConeCore, "dissolve", coneDissolve);
                VfxPrimitives.SetShaderParam(_punchConeCore, "emission_strength", 2.8f * blastFade);
            }
        }
        else
        {
            if (_punchConeOuter is not null) _punchConeOuter.Visible = false;
            if (_punchConeCore is not null) _punchConeCore.Visible = false;
        }

        // 3 nested forward-blasting vertical shock rings roaring straight into TargetPos
        for (int i = 0; i < _forwardShockRings.Count; i++)
        {
            MeshInstance3D ring = _forwardShockRings[i];
            StandardMaterial3D mat = _forwardShockRingMats[i];
            float ringStart = ImpactTime - 0.04f + i * 0.06f;
            float ringAge = t - ringStart;
            const float ringLife = 0.52f;

            if (ringAge <= 0.0f || ringAge >= ringLife)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(ringAge / ringLife);
            float travelU = VfxKit.EaseOutCubic(VfxKit.Clamp01(ringAge / 0.24f));
            float ringExpand = Mathf.Lerp(0.55f, 3.25f + i * 0.55f, VfxKit.EaseOutCubic(u));
            float ringAlpha = 1.0f - VfxKit.EaseOutQuad(u);
            Vector3 ringPos = _koFistPos.Lerp(_impactCenterPos + _forward * (0.45f * _scale), travelU);

            ring.Visible = ringAlpha > 0.01f;
            ring.Position = ringPos;
            ring.Basis = _uprightRingBasis;
            ring.Scale = new Vector3(ringExpand, 1.0f, ringExpand);
            Color col = i == 0 ? KoCorePalette.Core : EnhancerAuraPalette.Primary;
            mat.AlbedoColor = new Color(col.R, col.G, col.B, ringAlpha);
            mat.EmissionEnergyMultiplier = 4.2f * ringAlpha;
        }

        // Impact detonation dome + cracked earth decal + secondary AoE shock rings
        if (t < ImpactTime)
        {
            if (_impactDome is not null) _impactDome.Visible = false;
            if (_impactCoreFlash is not null) _impactCoreFlash.Visible = false;
            if (_crackedEarthMark is not null) _crackedEarthMark.Visible = false;
            for (int i = 0; i < _aoeRings.Count; i++) _aoeRings[i].Visible = false;
            return;
        }

        float impactAge = t - ImpactTime;
        float domeU = VfxKit.Clamp01(impactAge / 0.68f);
        float domeAlpha = 1.0f - VfxKit.SmoothStep(0.28f, 1.0f, domeU);
        float domeDissolve = VfxKit.SmoothStep(0.36f, 1.0f, domeU);

        if (_impactDome is not null)
        {
            _impactDome.Visible = domeAlpha > 0.01f;
            float domeScale = Mathf.Lerp(0.32f, 0.90f, VfxKit.EaseOutCubic(domeU));
            _impactDome.Scale = new Vector3(domeScale, domeScale * 0.82f, domeScale);
            VfxPrimitives.SetShaderParam(_impactDome, "alpha_scale", domeAlpha * 0.88f);
            VfxPrimitives.SetShaderParam(_impactDome, "dissolve", domeDissolve);
            VfxPrimitives.SetShaderParam(_impactDome, "emission_strength", 2.4f * domeAlpha);
        }

        if (_impactCoreFlash is not null)
        {
            float flashU = VfxKit.Clamp01(impactAge / 0.34f);
            float flashAlpha = 1.0f - VfxKit.EaseOutQuad(flashU);
            _impactCoreFlash.Visible = flashAlpha > 0.01f;
            _impactCoreFlash.Scale = Vector3.One * Mathf.Lerp(0.40f, 0.90f, VfxKit.EaseOutCubic(flashU));
            VfxPrimitives.SetShaderParam(_impactCoreFlash, "alpha_scale", flashAlpha);
            VfxPrimitives.SetShaderParam(_impactCoreFlash, "emission_strength", 3.0f * flashAlpha);
        }

        if (_crackedEarthMark is not null)
        {
            float crackReveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(impactAge / 0.14f));
            float crackFade = 1.0f - VfxKit.SmoothStep(1.65f, Duration - 0.08f, t);
            _crackedEarthMark.Visible = crackFade > 0.01f;
            _crackedEarthMark.Scale = Vector3.One * Mathf.Lerp(0.6f, 1.0f, crackReveal);
            VfxPrimitives.SetShaderParam(_crackedEarthMark, "progress", crackReveal);
            VfxPrimitives.SetShaderParam(_crackedEarthMark, "fade", crackFade);
        }

        float aoeU = VfxKit.Clamp01(impactAge / 0.58f);
        float aoeAlpha = (1.0f - VfxKit.EaseOutQuad(aoeU)) * 0.88f;
        float aoeScale = Mathf.Lerp(0.4f, 2.1f * _scale, VfxKit.EaseOutCubic(aoeU));
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            StandardMaterial3D mat = _aoeRingMats[i];
            ring.Visible = aoeU < 0.99f;
            ring.Scale = new Vector3(aoeScale, 1.0f, aoeScale);
            mat.AlbedoColor = new Color(EnhancerAuraPalette.Primary.R, EnhancerAuraPalette.Primary.G, EnhancerAuraPalette.Primary.B, aoeAlpha);
            mat.EmissionEnergyMultiplier = 3.4f * aoeAlpha;
        }
    }

    private void UpdateRubble(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _rubblePieces.Count; i++)
            {
                _rubblePieces[i].Node.Visible = false;
            }
            return;
        }

        float impactAge = t - ImpactTime;
        float rubbleFade = 1.0f - VfxKit.SmoothStep(1.68f, 2.18f, t);

        for (int i = 0; i < _rubblePieces.Count; i++)
        {
            RubblePiece piece = _rubblePieces[i];
            if (rubbleFade <= 0.01f)
            {
                piece.Node.Visible = false;
                continue;
            }

            float flightU = VfxKit.Clamp01(impactAge / piece.FlightDuration);
            Vector3 localPos = VfxKit.ArcPoint(piece.StartOffset, piece.EndOffset, piece.ArcHeight, flightU);
            piece.Node.Visible = true;
            piece.Node.Position = Context.TargetPos + localPos;

            float spinProgress = Mathf.Min(impactAge, piece.FlightDuration);
            piece.Node.Rotation = piece.SpinRate * spinProgress;

            float shrink = Mathf.Lerp(1.0f, 0.2f, VfxKit.SmoothStep(1.75f, 2.18f, t));
            piece.Node.Scale = Vector3.One * shrink;
            piece.Material.AlbedoColor = new Color(0.28f, 0.16f, 0.08f, rubbleFade);
            piece.Material.EmissionEnergyMultiplier = 1.6f * (1.0f - flightU * 0.7f) * rubbleFade;
        }
    }

    private void UpdatePhase3EmbersAndLight(float t)
    {
        if (_dissipateEmbers is not null)
        {
            _dissipateEmbers.Emitting = t >= 1.55f && t <= 2.12f;
        }

        if (_nenLight is null)
        {
            return;
        }

        if (t < ChargeEndTime)
        {
            _nenLight.Position = _koFistPos;
            _nenLight.LightColor = EnhancerAuraPalette.LightColor;
            _nenLight.LightEnergy = Mathf.Lerp(1.4f, 4.6f, VfxKit.Clamp01(t / ChargeEndTime))
                * (0.88f + 0.18f * VfxKit.Flicker(t, 24.0f));
        }
        else if (t < ImpactTime)
        {
            float u = VfxKit.Clamp01((t - ChargeEndTime) / (ImpactTime - ChargeEndTime));
            _nenLight.Position = _koFistPos.Lerp(_impactCenterPos, u);
            _nenLight.LightColor = KoCorePalette.LightColor;
            _nenLight.LightEnergy = Mathf.Lerp(4.6f, 6.2f, u);
        }
        else
        {
            _nenLight.Position = _impactCenterPos;
            float spike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.34f) * 8.2f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            _nenLight.LightEnergy = (2.0f + spike) * fadeOut;
            _nenLight.LightColor = KoCorePalette.LightColor.Lerp(EnhancerAuraPalette.LightColor, VfxKit.Clamp01((t - ImpactTime) / 0.45f));
        }
    }

    private void HidePhase2Nodes()
    {
        if (_punchConeOuter is not null) _punchConeOuter.Visible = false;
        if (_punchConeCore is not null) _punchConeCore.Visible = false;
        if (_impactDome is not null) _impactDome.Visible = false;
        if (_impactCoreFlash is not null) _impactCoreFlash.Visible = false;
        if (_crackedEarthMark is not null) _crackedEarthMark.Visible = false;
        for (int i = 0; i < _forwardShockRings.Count; i++) _forwardShockRings[i].Visible = false;
        for (int i = 0; i < _aoeRings.Count; i++) _aoeRings[i].Visible = false;
    }
}
