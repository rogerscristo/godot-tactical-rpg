using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Naruto Shippuden VFX — Giant Odama Rasengan:
/// Phase 1 (0.0-0.50s): A massive swirling royal-azure and cyan chakra sphere (radius 1.1f, emission = 1.65f)
/// wrapped by 5 high-speed intersecting orbital chakra stream ribbons spins wildly above CasterPos.
/// Phase 2 (0.50-1.50s): The Giant Odama Rasengan slams violently into TargetPos (0.85s), grinding into the
/// ground with spiraling blue-white hurricane shock rings, cracked earth (patternType = 2), and blasting
/// azure chakra sparks outward.
/// Phase 3 (1.50-2.25s): Swirling chakra streams unwind and dissolve cleanly.
/// </summary>
[VfxSpell("rasengan_barrage")]
public partial class RasenganBarrageVfx : VfxBaseEffect
{
    private const int OrbitStreamCount = 5;
    private const int OrbitSamples = 18;
    private const int HurricaneRingCount = 4;

    private const float SlamStart = 0.50f;
    private const float Phase3Start = 1.50f;

    private static readonly VfxPalette OdamaSpherePalette = new(
        Core: new Color(0.84f, 0.97f, 1.00f, 1.0f),
        Primary: new Color(0.14f, 0.68f, 1.00f, 1.0f),
        Secondary: new Color(0.05f, 0.24f, 0.88f, 1.0f),
        DarkAccent: new Color(0.02f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.32f, 0.82f, 1.00f, 1.0f));

    private static readonly VfxPalette CyanStreamPalette = new(
        Core: new Color(0.92f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.22f, 0.84f, 1.00f, 1.0f),
        Secondary: new Color(0.06f, 0.36f, 0.94f, 1.0f),
        DarkAccent: new Color(0.02f, 0.10f, 0.32f, 1.0f),
        LightColor: new Color(0.45f, 0.90f, 1.00f, 1.0f));

    private static readonly VfxPalette RoyalStreamPalette = new(
        Core: new Color(0.88f, 0.97f, 1.00f, 1.0f),
        Primary: new Color(0.10f, 0.46f, 0.98f, 1.0f),
        Secondary: new Color(0.04f, 0.16f, 0.68f, 1.0f),
        DarkAccent: new Color(0.02f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.28f, 0.66f, 1.00f, 1.0f));

    private static readonly VfxPalette CrackedGroundPalette = new(
        Core: new Color(0.74f, 0.95f, 1.00f, 1.0f),
        Primary: new Color(0.18f, 0.72f, 1.00f, 1.0f),
        Secondary: new Color(0.12f, 0.24f, 0.46f, 1.0f),
        DarkAccent: new Color(0.07f, 0.08f, 0.11f, 1.0f),
        LightColor: new Color(0.38f, 0.84f, 1.00f, 1.0f));

    private sealed class OrbitStreamSpec
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required Basis PlaneBasis { get; init; }
        public required float Speed { get; init; }
        public required float PhaseOffset { get; init; }
        public required float RadiusOffset { get; init; }
    }

    private readonly List<OrbitStreamSpec> _orbitStreams = new();
    private readonly List<MeshInstance3D> _aoeGroundMarks = new();
    private readonly MeshInstance3D[] _hurricaneRings = new MeshInstance3D[HurricaneRingCount];
    private readonly StandardMaterial3D?[] _hurricaneRingMats = new StandardMaterial3D?[HurricaneRingCount];
    private readonly Basis[] _hurricaneTilts = new Basis[HurricaneRingCount];
    private readonly Vector3[] _streamBuffer = new Vector3[OrbitSamples];

    private float _scale;
    private Vector3 _casterOrbPos;
    private Vector3 _targetGrindPos;

    private MeshInstance3D? _odamaDepthCore;
    private StandardMaterial3D? _odamaDepthMat;
    private MeshInstance3D? _odamaOuterSphere;
    private MeshInstance3D? _windHurricaneCyl;
    private MeshInstance3D? _targetCrackMark;

    private CpuParticles3D? _grindSparks;
    private OmniLight3D? _rasenganLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterOrbPos = Context.CasterPos + Vector3.Up * (2.05f * _scale);
        _targetGrindPos = Context.TargetPos + Vector3.Up * (1.22f * _scale);

        SetupOdamaSphereAndStreams();
        SetupGroundHurricaneAndCracks();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.36f, -2.8f);

        // Blasting azure-white chakra sparks outward on slam
        CpuParticles3D slamBurst = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.72f,
            speedMin: 3.2f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: new Color(0.90f, 0.99f, 1.00f, 0.96f),
            endColor: new Color(0.10f, 0.48f, 0.98f, 0.0f),
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        slamBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(slamBurst);

        // Mix-blended dust shockwave ring puff on crater slam
        CpuParticles3D craterDust = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.78f,
            speedMin: 2.0f * _scale,
            speedMax: 5.0f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(0.48f, 0.56f, 0.64f, 0.68f),
            endColor: new Color(0.20f, 0.24f, 0.30f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        craterDust.Position = Context.TargetPos + Vector3.Up * (0.24f * _scale);
        AddChild(craterDust);
    }

    protected override void OnUpdate(float t, float dt)
    {
        Vector3 orbPos = EvaluateOdamaPosition(t);
        UpdateOdamaSphere(t, orbPos);
        UpdateOrbitalStreams(t, orbPos);
        UpdateGroundHurricaneAndCracks(t);
        UpdateParticlesAndLight(t, orbPos);
    }

    private void SetupOdamaSphereAndStreams()
    {
        // Mix-blended deep royal-azure core sphere for crisp blue contrast beneath scrolling shell
        _odamaDepthMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(0.03f, 0.14f, 0.52f, 0.72f),
            emissionEnergy: 0.45f,
            additive: false,
            unshaded: true);
        _odamaDepthCore = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.76f * _scale,
                Height = 1.52f * _scale,
                RadialSegments = 22,
                Rings = 14
            },
            MaterialOverride = _odamaDepthMat,
            Position = _casterOrbPos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_odamaDepthCore);

        // Giant Odama Rasengan sphere (radius 1.1f, emission = 1.35f)
        _odamaOuterSphere = VfxPrimitives.CreateEnergySphere(
            radius: 1.1f * _scale,
            OdamaSpherePalette,
            emission: 1.35f,
            displaceAmp: 0.055f * _scale);
        _odamaOuterSphere.Position = _casterOrbPos;
        VfxPrimitives.SetShaderParam(_odamaOuterSphere, "fresnel_power", 2.15f);
        VfxPrimitives.SetShaderParam(_odamaOuterSphere, "noise_scale", 5.5f);
        VfxPrimitives.SetShaderParam(_odamaOuterSphere, "scroll_speed", new Vector2(2.6f, -3.4f));
        VfxPrimitives.SetShaderParam(_odamaOuterSphere, "hollow_center", 0.62f);
        VfxPrimitives.SetShaderParam(_odamaOuterSphere, "alpha_scale", 0.68f);
        AddChild(_odamaOuterSphere);

        // 5 high-speed intersecting orbital chakra stream ribbons
        _orbitStreams.Clear();
        (float tiltX, float tiltZ, float speed)[] planes =
        {
            (0.28f, 0.12f, 12.5f),
            (-0.62f, 0.54f, -14.0f),
            (0.88f, -0.48f, 15.2f),
            (-1.12f, -0.68f, -13.4f),
            (0.45f, 1.05f, 16.0f)
        };

        for (int i = 0; i < OrbitStreamCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? CyanStreamPalette : RoyalStreamPalette;
            MeshInstance3D rib = VfxPrimitives.CreateDynamicRibbon(pal, emission: 1.75f - (i % 2) * 0.15f, jitterAmp: 0.045f);
            VfxPrimitives.SetShaderParam(rib, "scroll_speed", 7.8f);
            VfxPrimitives.SetShaderParam(rib, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(rib, "fade_ends", 0.14f);
            AddChild(rib);

            Basis planeBasis = Basis.Identity
                .Rotated(Vector3.Right, planes[i].tiltX)
                .Rotated(Vector3.Forward, planes[i].tiltZ);

            _orbitStreams.Add(new OrbitStreamSpec
            {
                Ribbon = rib,
                PlaneBasis = planeBasis,
                Speed = planes[i].speed,
                PhaseOffset = i * 1.26f,
                RadiusOffset = (0.14f + 0.05f * (i % 3)) * _scale
            });
        }
    }

    private void SetupGroundHurricaneAndCracks()
    {
        _windHurricaneCyl = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.40f * _scale,
            bottomRadius: 1.15f * _scale,
            height: 1.60f * _scale,
            CyanStreamPalette,
            emission: 1.50f,
            scroll: new Vector2(2.2f, -3.6f));
        _windHurricaneCyl.Position = Context.TargetPos + Vector3.Up * (0.80f * _scale);
        _windHurricaneCyl.Visible = false;
        VfxPrimitives.SetShaderParam(_windHurricaneCyl, "fresnel_power", 1.9f);
        VfxPrimitives.SetShaderParam(_windHurricaneCyl, "hollow_center", 0.85f);
        VfxPrimitives.SetShaderParam(_windHurricaneCyl, "vertical_fade", 0.45f);
        VfxPrimitives.SetShaderParam(_windHurricaneCyl, "alpha_scale", 0.30f);
        AddChild(_windHurricaneCyl);

        for (int i = 0; i < HurricaneRingCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? CyanStreamPalette : OdamaSpherePalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.68f * _scale, 1.18f * _scale, pal, emission: 1.70f);
            ring.Position = Context.TargetPos + Vector3.Up * ((0.18f + i * 0.24f) * _scale);
            ring.Visible = false;
            AddChild(ring);

            _hurricaneRings[i] = ring;
            _hurricaneRingMats[i] = ring.MaterialOverride as StandardMaterial3D;
            _hurricaneTilts[i] = Basis.Identity
                .Rotated(Vector3.Right, (i - 1.5f) * 0.14f)
                .Rotated(Vector3.Forward, (i % 2 == 0 ? 1.0f : -1.0f) * 0.12f);
        }

        _targetCrackMark = VfxPrimitives.CreateGroundMark(2.0f * _scale, CrackedGroundPalette, patternType: 2, emission: 1.75f);
        _targetCrackMark.Position = Context.TargetPos + new Vector3(0.0f, 0.046f, 0.0f);
        _targetCrackMark.Visible = false;
        AddChild(_targetCrackMark);

        _aoeGroundMarks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.08f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(1.25f * _scale, CrackedGroundPalette, patternType: 2, emission: 1.50f);
            mark.Position = points[i] + new Vector3(0.0f, 0.043f + i * 0.001f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _aoeGroundMarks.Add(mark);
        }
    }

    private void SetupParticlesAndLight()
    {
        _grindSparks = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.52f,
            speedMin: 3.4f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: new Color(0.88f, 0.98f, 1.00f, 0.95f),
            endColor: new Color(0.08f, 0.44f, 0.96f, 0.0f),
            gravity: new Vector3(0.0f, -1.5f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _grindSparks.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _grindSparks.Emitting = false;
        AddChild(_grindSparks);

        _rasenganLight = VfxPrimitives.CreateDynamicLight(OdamaSpherePalette.LightColor, energy: 0.0f, range: 8.0f * _scale);
        _rasenganLight.Position = _casterOrbPos;
        AddChild(_rasenganLight);
    }

    private Vector3 EvaluateOdamaPosition(float t)
    {
        if (t <= SlamStart)
        {
            float hoverBob = Mathf.Sin(t * 14.0f) * 0.06f * _scale;
            return _casterOrbPos + Vector3.Up * hoverBob;
        }

        if (t <= ImpactTime)
        {
            float slamU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - SlamStart) / (ImpactTime - SlamStart)));
            return VfxKit.ArcPoint(_casterOrbPos, _targetGrindPos, 0.55f * _scale, slamU);
        }

        // Grinding vibration into TargetPos during Phase 2
        float grindDecay = 1.0f - VfxKit.SmoothStep(ImpactTime, Phase3Start, t);
        Vector3 tremor = new Vector3(
            Mathf.Sin(t * 58.0f),
            Mathf.Abs(Mathf.Cos(t * 46.0f)) * 0.5f,
            Mathf.Cos(t * 62.0f)) * (0.055f * _scale * grindDecay);
        return _targetGrindPos + tremor;
    }

    private void UpdateOdamaSphere(float t, Vector3 orbPos)
    {
        float emerge = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));
        float dissolveU = VfxKit.SmoothStep(Phase3Start, Duration - 0.12f, t);
        float grindExpand = VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.16f, t) * (1.0f - dissolveU) * 0.16f;
        float sphereScale = (0.35f + 0.65f * emerge + grindExpand) * (1.0f - 0.55f * dissolveU);
        bool visible = dissolveU < 0.99f;

        if (_odamaDepthCore is not null)
        {
            _odamaDepthCore.Visible = visible;
            _odamaDepthCore.Position = orbPos;
            _odamaDepthCore.Scale = Vector3.One * sphereScale;
            if (_odamaDepthMat is not null)
            {
                _odamaDepthMat.AlbedoColor = new Color(0.03f, 0.14f, 0.52f, 0.72f * (1.0f - dissolveU));
            }
        }

        if (_odamaOuterSphere is not null)
        {
            _odamaOuterSphere.Visible = visible;
            _odamaOuterSphere.Position = orbPos;
            _odamaOuterSphere.Scale = Vector3.One * sphereScale;
            _odamaOuterSphere.Rotation = new Vector3(t * 4.5f, t * 8.2f, t * 3.1f);
            VfxPrimitives.SetShaderParam(_odamaOuterSphere, "dissolve", dissolveU);
            VfxPrimitives.SetShaderParam(_odamaOuterSphere, "alpha_scale", 0.68f * (1.0f - dissolveU));
        }
    }

    private void UpdateOrbitalStreams(float t, Vector3 orbPos)
    {
        float emerge = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.25f));
        float unwindU = VfxKit.Clamp01((t - Phase3Start) / (Duration - Phase3Start));
        float unwindEase = VfxKit.EaseOutCubic(unwindU);
        float fade = 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, unwindU);

        if (fade <= 0.01f)
        {
            for (int i = 0; i < _orbitStreams.Count; i++)
            {
                _orbitStreams[i].Ribbon.Visible = false;
            }
            return;
        }

        float arcSpan = Mathf.Lerp(Mathf.Tau * 0.72f, Mathf.Tau * 0.42f, unwindEase);

        for (int i = 0; i < _orbitStreams.Count; i++)
        {
            OrbitStreamSpec spec = _orbitStreams[i];
            spec.Ribbon.Visible = true;

            float baseRadius = (1.18f * _scale + spec.RadiusOffset) * (0.6f + 0.4f * emerge) + unwindEase * (1.65f * _scale);
            float baseAngle = t * spec.Speed + spec.PhaseOffset;
            Basis spinPlane = new Basis(Vector3.Up, t * 2.4f * (i % 2 == 0 ? 1.0f : -1.0f)) * spec.PlaneBasis;

            for (int s = 0; s < OrbitSamples; s++)
            {
                float u = s / (float)(OrbitSamples - 1);
                float a = baseAngle + (u - 0.5f) * arcSpan;
                float radialFlare = baseRadius * (1.0f + 0.22f * unwindEase * u);
                Vector3 localPt = new(Mathf.Cos(a) * radialFlare, Mathf.Sin(u * Mathf.Pi * 2.0f) * 0.08f * _scale, Mathf.Sin(a) * radialFlare);
                _streamBuffer[s] = orbPos + spinPlane * localPt;
            }

            float wStart = Mathf.Lerp(0.15f, 0.03f, unwindEase) * _scale;
            float wEnd = Mathf.Lerp(0.05f, 0.01f, unwindEase) * _scale;
            VfxPrimitives.SetShaderParam(spec.Ribbon, "alpha_scale", fade);
            VfxPrimitives.UpdateRibbon(spec.Ribbon, _streamBuffer, wStart, wEnd);
        }
    }

    private void UpdateGroundHurricaneAndCracks(float t)
    {
        if (_windHurricaneCyl is not null)
        {
            float cylVis = VfxKit.Span(t, ImpactTime, Phase3Start + 0.22f, 0.16f);
            _windHurricaneCyl.Visible = cylVis > 0.01f;
            if (_windHurricaneCyl.Visible)
            {
                float swell = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.28f));
                _windHurricaneCyl.Scale = new Vector3(0.75f + 0.45f * swell, 0.70f + 0.35f * swell, 0.75f + 0.45f * swell);
                _windHurricaneCyl.Rotation = new Vector3(0.0f, t * 8.5f, 0.0f);
                VfxPrimitives.SetShaderParam(_windHurricaneCyl, "alpha_scale", 0.30f * cylVis);
            }
        }

        for (int i = 0; i < HurricaneRingCount; i++)
        {
            float trigger = ImpactTime + i * 0.12f;
            float ringU = VfxKit.Clamp01((t - trigger) / 0.52f);
            bool active = t >= trigger && ringU < 1.0f;
            _hurricaneRings[i].Visible = active;
            if (active)
            {
                float s = Mathf.Lerp(0.65f, 3.35f, VfxKit.EaseOutCubic(ringU));
                Basis spin = new Basis(Vector3.Up, t * (6.0f + i * 1.4f));
                _hurricaneRings[i].Basis = _hurricaneTilts[i] * spin * Basis.FromScale(new Vector3(s, 1.0f, s));
                if (_hurricaneRingMats[i] is not null)
                {
                    float a = 1.0f - VfxKit.SmoothStep(0.24f, 1.0f, ringU);
                    _hurricaneRingMats[i]!.AlbedoColor = new Color(CyanStreamPalette.Primary.R, CyanStreamPalette.Primary.G, CyanStreamPalette.Primary.B, a);
                    _hurricaneRingMats[i]!.EmissionEnergyMultiplier = 1.70f * a;
                }
            }
        }

        float crackFade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
        if (_targetCrackMark is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.32f));
            _targetCrackMark.Visible = t >= ImpactTime && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_targetCrackMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_targetCrackMark, "fade", crackFade);
        }

        for (int i = 0; i < _aoeGroundMarks.Count; i++)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime - 0.05f - i * 0.03f) / 0.30f));
            _aoeGroundMarks[i].Visible = t >= ImpactTime && crackFade > 0.01f;
            VfxPrimitives.SetShaderParam(_aoeGroundMarks[i], "progress", prog);
            VfxPrimitives.SetShaderParam(_aoeGroundMarks[i], "fade", crackFade * 0.85f);
        }
    }

    private void UpdateParticlesAndLight(float t, Vector3 orbPos)
    {
        if (_grindSparks is not null)
        {
            _grindSparks.Emitting = t >= ImpactTime && t < Phase3Start + 0.05f;
        }

        if (_rasenganLight is not null)
        {
            _rasenganLight.Position = orbPos;
            float baseGlow = VfxKit.Span(t, 0.0f, Phase3Start + 0.35f, 0.22f) * 0.9f;
            float slamFlash = VfxKit.Bell(t - ImpactTime, 0.04f, 0.38f) * 0.8f;
            _rasenganLight.LightEnergy = Mathf.Min(1.7f, baseGlow + slamFlash);
        }
    }
}
