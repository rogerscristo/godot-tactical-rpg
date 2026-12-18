using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Multi-hop chain lightning spell VFX inspired by <c>spell-vfx-pack</c>.
/// Charges a crackling sphere with orbiting mini-arcs at the caster, snaps blazing 24 Hz
/// cyan-white jagged ribbons and secondary forks across up to 5 targets with triple double-flash
/// pulses, then fades lingering scorch marks and ozone sparks.
/// </summary>
[VfxSpell("chain_lightning")]
public partial class ChainLightningVfx : VfxBaseEffect
{
    private const int MaxAdditionalTargets = 4;
    private const int OrbitArcCount = 4;
    private const int ForksPerHop = 2;
    private const int MainBoltPoints = 17;
    private const int SubBoltPoints = 9;

    private static readonly VfxPalette CyanBoltPalette = new(
        Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.28f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.06f, 0.22f, 0.88f, 1.0f),
        DarkAccent: new Color(0.04f, 0.09f, 0.28f, 1.0f),
        LightColor: new Color(0.55f, 0.92f, 1.00f, 1.0f));

    private readonly Vector3[] _mainBuffer = new Vector3[MainBoltPoints];
    private readonly Vector3[] _subBuffer = new Vector3[SubBoltPoints];
    private readonly List<Vector3> _groundTargets = new();
    private readonly List<Vector3> _hitAnchors = new();
    private readonly List<MeshInstance3D> _orbitArcs = new();
    private readonly List<HopVisual> _hops = new();
    private readonly List<TargetImpactVisual> _impactVisuals = new();

    private Vector3 _casterAnchor;
    private float _scale;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _chargeSphere;
    private OmniLight3D? _casterLight;
    private CpuParticles3D? _ozoneSparks;

    private sealed class HopVisual
    {
        public Vector3 Start;
        public Vector3 End;
        public float StartTime;
        public float Jaggedness;
        public int Seed;
        public MeshInstance3D MainRibbon = null!;
        public MeshInstance3D[] ForkRibbons = Array.Empty<MeshInstance3D>();
    }

    private sealed class TargetImpactVisual
    {
        public Vector3 GroundPos;
        public Vector3 HitAnchor;
        public float ActivateTime;
        public MeshInstance3D ScorchMark = null!;
        public MeshInstance3D ShockRing = null!;
        public OmniLight3D ImpactLight = null!;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.62f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterAnchor = Context.CasterPos + Vector3.Up * 1.1f;

        _groundTargets.Clear();
        _hitAnchors.Clear();
        _orbitArcs.Clear();
        _hops.Clear();
        _impactVisuals.Clear();

        List<Vector3> distinctGround = LightningBoltBuilder.CollectDistinctTargets(
            Context.TargetPos,
            GetImpactPoints(),
            1 + MaxAdditionalTargets);

        for (int i = 0; i < distinctGround.Count; i++)
        {
            _groundTargets.Add(distinctGround[i]);
            _hitAnchors.Add(distinctGround[i] + Vector3.Up * 0.8f);
        }

        // Phase 1: Caster rune seal, charge sphere, and orbiting mini arcs
        _casterSeal = VfxPrimitives.CreateRuneSeal(0.75f * _scale, CyanBoltPalette, starPoints: 6, spinSpeed: 1.8f, emission: 2.6f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        _chargeSphere = VfxPrimitives.CreateEnergySphere(0.24f * _scale, CyanBoltPalette, emission: 4.0f, displaceAmp: 0.07f);
        _chargeSphere.Position = _casterAnchor;
        AddChild(_chargeSphere);

        for (int i = 0; i < OrbitArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(CyanBoltPalette, emission: 3.6f, jitterAmp: 0.02f);
            LightningBoltBuilder.ConfigureBoltRibbon(arc, coreWidth: 0.36f, fadeEnds: 0.03f);
            AddChild(arc);
            _orbitArcs.Add(arc);
        }

        _casterLight = VfxPrimitives.CreateDynamicLight(CyanBoltPalette.LightColor, energy: 0.0f, range: 5.5f * _scale);
        _casterLight.Position = _casterAnchor;
        AddChild(_casterLight);

        // Phase 2: Primary bolt + up to 4 chained hops, each with 2 branching fork bolts
        for (int i = 0; i < _hitAnchors.Count; i++)
        {
            Vector3 hopStart = i == 0 ? _casterAnchor : _hitAnchors[i - 1];
            Vector3 hopEnd = _hitAnchors[i];
            float hopDist = hopStart.DistanceTo(hopEnd);
            float hopDelay = i == 0 ? 0.42f : 0.49f + (i - 1) * 0.055f;

            MeshInstance3D mainRibbon = VfxPrimitives.CreateDynamicRibbon(CyanBoltPalette, emission: 4.8f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(mainRibbon, coreWidth: 0.24f, fadeEnds: 0.015f);
            mainRibbon.Visible = false;
            AddChild(mainRibbon);

            MeshInstance3D[] forks = new MeshInstance3D[ForksPerHop];
            for (int f = 0; f < ForksPerHop; f++)
            {
                MeshInstance3D fork = VfxPrimitives.CreateDynamicRibbon(CyanBoltPalette, emission: 3.4f, jitterAmp: 0.02f);
                LightningBoltBuilder.ConfigureBoltRibbon(fork, coreWidth: 0.22f, fadeEnds: 0.06f);
                fork.Visible = false;
                AddChild(fork);
                forks[f] = fork;
            }

            _hops.Add(new HopVisual
            {
                Start = hopStart,
                End = hopEnd,
                StartTime = hopDelay,
                Jaggedness = Mathf.Clamp(hopDist * 0.14f, 0.24f, 0.62f) * _scale,
                Seed = 101 + i * 73,
                MainRibbon = mainRibbon,
                ForkRibbons = forks
            });

            MeshInstance3D scorch = VfxPrimitives.CreateGroundMark(0.88f * _scale, Palette, patternType: 0, emission: 2.1f);
            scorch.Position = _groundTargets[i] + new Vector3(0.0f, 0.045f, 0.0f);
            scorch.Visible = false;
            AddChild(scorch);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.20f * _scale, 0.44f * _scale, CyanBoltPalette, emission: 3.4f);
            ring.Position = _groundTargets[i] + new Vector3(0.0f, 0.06f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            OmniLight3D light = VfxPrimitives.CreateDynamicLight(CyanBoltPalette.LightColor, energy: 0.0f, range: 6.2f * _scale);
            light.Position = _hitAnchors[i];
            AddChild(light);

            _impactVisuals.Add(new TargetImpactVisual
            {
                GroundPos = _groundTargets[i],
                HitAnchor = _hitAnchors[i],
                ActivateTime = hopDelay + 0.04f,
                ScorchMark = scorch,
                ShockRing = ring,
                ImpactLight = light
            });
        }

        // Continuous drifting ozone sparks active through discharge and fade
        _ozoneSparks = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.55f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.11f * _scale,
            startColor: CyanBoltPalette.Core,
            endColor: CyanBoltPalette.Secondary,
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _ozoneSparks.Position = Context.TargetPos + Vector3.Up * 0.7f;
        _ozoneSparks.Emitting = false;
        AddChild(_ozoneSparks);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.25f, -1.6f);

        for (int i = 0; i < _impactVisuals.Count; i++)
        {
            TargetImpactVisual target = _impactVisuals[i];
            int count = i == 0 ? 30 : 18;
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: count,
                lifetime: 0.48f,
                speedMin: 2.2f * _scale,
                speedMax: 5.4f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: CyanBoltPalette.Core,
                endColor: CyanBoltPalette.Primary,
                gravity: new Vector3(0.0f, -5.0f, 0.0f),
                spread: 175.0f,
                starSprite: true,
                additive: true);
            burst.Position = target.HitAnchor;
            AddChild(burst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = LightningBoltBuilder.QuantizeFrame(t);
        float pulse = ComputeTripleDoublePulse(t);

        UpdateChargePhase(t, frame);
        UpdateChainHops(t, frame, pulse);
        UpdateImpactsAndFade(t, frame, pulse);

        if (_ozoneSparks is not null)
        {
            _ozoneSparks.Emitting = t >= 0.44f && t <= 1.55f;
        }
    }

    private void UpdateChargePhase(float t, int frame)
    {
        float chargeIn = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.24f));
        float chargeHoldFade = 1.0f - VfxKit.SmoothStep(0.45f, 0.85f, t);
        float sphereAlpha = chargeIn * chargeHoldFade;

        if (_casterSeal is not null)
        {
            float sealFade = 1.0f - VfxKit.SmoothStep(0.55f, 1.05f, t);
            float prog = VfxKit.Clamp01(t / 0.22f) * sealFade;
            _casterSeal.Visible = prog > 0.01f;
            _casterSeal.Scale = Vector3.One * VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f));
            _casterSeal.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
        }

        if (_chargeSphere is not null)
        {
            _chargeSphere.Visible = sphereAlpha > 0.01f;
            float surge = t >= 0.34f && t < 0.48f ? 1.0f + 0.32f * VfxKit.Bell(t - 0.34f, 0.04f, 0.08f) : 1.0f;
            float vib = 0.92f + 0.16f * VfxKit.Hash(frame, 5, 19);
            _chargeSphere.Scale = Vector3.One * chargeIn * surge * vib;
            VfxPrimitives.SetShaderParam(_chargeSphere, "alpha_scale", sphereAlpha);
            VfxPrimitives.SetShaderParam(_chargeSphere, "dissolve", 1.0f - chargeHoldFade);
        }

        float arcAlpha = VfxKit.SmoothStep(0.04f, 0.16f, t) * (1.0f - VfxKit.SmoothStep(0.42f, 0.72f, t));
        float orbitRadius = 0.40f * _scale * (0.65f + 0.35f * chargeIn);
        for (int i = 0; i < _orbitArcs.Count; i++)
        {
            MeshInstance3D arc = _orbitArcs[i];
            if (arcAlpha <= 0.02f)
            {
                arc.Visible = false;
                continue;
            }

            arc.Visible = true;
            float baseAngle = i * (Mathf.Tau / OrbitArcCount) + t * (4.2f + i * 0.7f);
            float tilt = (i % 2 == 0 ? 0.55f : -0.65f);
            Vector3 p0 = _casterAnchor + new Vector3(
                Mathf.Cos(baseAngle) * orbitRadius,
                Mathf.Sin(baseAngle) * orbitRadius * tilt,
                Mathf.Sin(baseAngle) * orbitRadius);
            Vector3 p1 = _casterAnchor + new Vector3(
                Mathf.Cos(baseAngle + 1.45f) * orbitRadius,
                Mathf.Sin(baseAngle + 1.45f) * orbitRadius * tilt,
                Mathf.Sin(baseAngle + 1.45f) * orbitRadius);

            LightningBoltBuilder.FillBoltPoints(_subBuffer, p0, p1, 0.14f * _scale, frame, 400 + i * 31);
            float w = 0.09f * _scale * arcAlpha;
            VfxPrimitives.UpdateRibbon(arc, _subBuffer, w, w * 0.7f);
            LightningBoltBuilder.SetRibbonIntensity(arc, arcAlpha, 3.6f * arcAlpha);
        }

        if (_casterLight is not null)
        {
            float chargeGlow = VfxKit.SmoothStep(0.0f, 0.38f, t) * (1.0f - VfxKit.SmoothStep(0.45f, 0.90f, t));
            float snapFlicker = 0.75f + 0.35f * VfxKit.Hash(frame, 11, 77);
            _casterLight.LightEnergy = 3.2f * chargeGlow * snapFlicker;
        }
    }

    private void UpdateChainHops(float t, int frame, float pulse)
    {
        float phase3Fade = 1.0f - VfxKit.SmoothStep(1.45f, 1.76f, t);
        float phase3Flicker = t >= 1.45f ? (0.35f + 0.65f * VfxKit.Hash(frame, 91, 13)) : 1.0f;

        for (int i = 0; i < _hops.Count; i++)
        {
            HopVisual hop = _hops[i];
            if (t < hop.StartTime || phase3Fade <= 0.01f)
            {
                hop.MainRibbon.Visible = false;
                for (int f = 0; f < hop.ForkRibbons.Length; f++)
                {
                    hop.ForkRibbons[f].Visible = false;
                }

                continue;
            }

            float travel = VfxKit.Clamp01((t - hop.StartTime) / 0.055f);
            Vector3 currentEnd = hop.Start.Lerp(hop.End, VfxKit.EaseOutCubic(travel));
            float hopIntensity = phase3Fade * phase3Flicker * (0.72f + 0.65f * pulse);

            hop.MainRibbon.Visible = true;
            LightningBoltBuilder.FillBoltPoints(_mainBuffer, hop.Start, currentEnd, hop.Jaggedness, frame, hop.Seed);
            for (int p = 1; p < _mainBuffer.Length - 1; p++)
            {
                float u = p / (float)(_mainBuffer.Length - 1);
                _mainBuffer[p] += Vector3.Up * (4.0f * u * (1.0f - u) * 0.35f * _scale);
            }

            float headW = (i == 0 ? 0.58f : 0.44f) * _scale * (0.75f + 0.45f * pulse) * phase3Fade;
            float tailW = headW * 0.72f;
            VfxPrimitives.UpdateRibbon(hop.MainRibbon, _mainBuffer, headW, tailW);
            LightningBoltBuilder.SetRibbonIntensity(hop.MainRibbon, hopIntensity, 4.6f + 2.8f * pulse);

            // Branching fork bolts shoot out once the primary bolt reaches mid-span
            for (int f = 0; f < hop.ForkRibbons.Length; f++)
            {
                MeshInstance3D fork = hop.ForkRibbons[f];
                if (travel < 0.5f || phase3Fade <= 0.02f)
                {
                    fork.Visible = false;
                    continue;
                }

                fork.Visible = true;
                int anchorIdx = f == 0 ? _mainBuffer.Length / 3 : (_mainBuffer.Length * 2) / 3;
                Vector3 forkStart = _mainBuffer[anchorIdx];

                float hA = VfxKit.Hash(frame / 2, i * 11 + f, 503) * 2.0f - 1.0f;
                float hB = VfxKit.Hash(frame / 2, i * 11 + f, 809) * 2.0f - 1.0f;
                float hY = VfxKit.Hash(frame / 2, i * 11 + f, 991);
                Vector3 hopDir = (hop.End - hop.Start).Normalized();
                Vector3 forkDir = (hopDir * 0.55f + new Vector3(hA * 0.85f, -0.35f - 0.55f * hY, hB * 0.85f)).Normalized();
                Vector3 forkEnd = forkStart + forkDir * (0.95f + 0.55f * hY) * _scale;

                LightningBoltBuilder.FillBoltPoints(_subBuffer, forkStart, forkEnd, hop.Jaggedness * 0.55f, frame, hop.Seed + 500 + f * 37);
                float forkW = 0.24f * _scale * phase3Fade * (0.7f + 0.4f * pulse);
                VfxPrimitives.UpdateRibbon(fork, _subBuffer, forkW, 0.05f * _scale);
                LightningBoltBuilder.SetRibbonIntensity(fork, hopIntensity * 0.85f, 3.2f + 1.8f * pulse);
            }
        }
    }

    private void UpdateImpactsAndFade(float t, int frame, float pulse)
    {
        float scorchFade = 1.0f - VfxKit.SmoothStep(1.48f, Duration, t);

        for (int i = 0; i < _impactVisuals.Count; i++)
        {
            TargetImpactVisual target = _impactVisuals[i];
            if (t < target.ActivateTime)
            {
                target.ScorchMark.Visible = false;
                target.ShockRing.Visible = false;
                target.ImpactLight.LightEnergy = 0.0f;
                continue;
            }

            float age = t - target.ActivateTime;

            // Scorch mark spreads rapidly on hit, then lingers and fades in Phase 3
            target.ScorchMark.Visible = scorchFade > 0.01f;
            VfxPrimitives.SetShaderParam(target.ScorchMark, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.20f)));
            VfxPrimitives.SetShaderParam(target.ScorchMark, "fade", scorchFade);

            // Shock ring expands on impact and pulses slightly on secondary flashes
            float ringU = VfxKit.Clamp01(age / 0.52f);
            float ringAlpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * (0.85f + 0.25f * pulse);
            target.ShockRing.Visible = ringU < 0.99f;
            float ringScale = Mathf.Lerp(0.35f, (i == 0 ? 2.5f : 1.75f) * _scale, VfxKit.EaseOutCubic(ringU));
            target.ShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            LightningBoltBuilder.SetRingColor(target.ShockRing, CyanBoltPalette.Primary, ringAlpha);

            // Bright pulsing OmniLight at impact point
            float lightDecay = 1.0f - VfxKit.SmoothStep(1.38f, 1.75f, t);
            float flicker = 0.72f + 0.28f * VfxKit.Hash(frame, i, 613);
            float baseEnergy = i == 0 ? 3.2f : 2.1f;
            target.ImpactLight.LightEnergy = (baseEnergy + 4.4f * pulse) * lightDecay * flicker;
        }
    }

    private static float ComputeTripleDoublePulse(float t)
    {
        float p1 = DoubleFlash(t, 0.62f);
        float p2 = DoubleFlash(t, 0.85f);
        float p3 = DoubleFlash(t, 1.08f);
        return Mathf.Clamp(Mathf.Max(p1, Mathf.Max(p2, p3)), 0.0f, 1.25f);
    }

    private static float DoubleFlash(float t, float beatTime)
    {
        float first = VfxKit.Bell(t - beatTime, 0.015f, 0.045f);
        float second = VfxKit.Bell(t - (beatTime + 0.055f), 0.012f, 0.075f) * 0.95f;
        return Mathf.Max(first, second);
    }
}
