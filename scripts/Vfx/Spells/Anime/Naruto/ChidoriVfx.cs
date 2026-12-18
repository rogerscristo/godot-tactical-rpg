using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Naruto-inspired Chidori / Raikiri VFX:
/// flares a blinding chirping azure-white lightning orb in the caster's hand with 6 erratic
/// 24 Hz jagged lightning ribbons and ground sparks, blitzes across the battlefield in 0.33s
/// with a jagged lightning lance-ribbon and 3 glowing blue afterimages, and pierces through
/// the target with a blinding electric cone, shock ring, and 5 wild branching ground arcs.
/// </summary>
[VfxSpell("chidori")]
public partial class ChidoriVfx : VfxBaseEffect
{
    private const float ChargeEnd = 0.45f;
    private const float DashDuration = 0.33f;
    private const float DashEnd = ChargeEnd + DashDuration; // 0.78s (ImpactTime)
    private const float ThrustStart = 0.82f;
    private const float BoltFrameRate = 24.0f;

    private const int CasterArcCount = 6;
    private const int AfterimageCount = 3;
    private const int RadialBoltCount = 8;
    private const int BranchArcCount = 5;
    private const int BoltSamples = 14;
    private const int LanceSamples = 18;

    private static readonly VfxPalette ChidoriPalette = new(
        Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.24f, 0.74f, 1.00f, 1.0f),
        Secondary: new Color(0.06f, 0.34f, 0.96f, 1.0f),
        DarkAccent: new Color(0.03f, 0.08f, 0.24f, 1.0f),
        LightColor: new Color(0.64f, 0.90f, 1.00f, 1.0f));

    private static readonly VfxPalette AfterimagePalette = new(
        Core: new Color(0.76f, 0.94f, 1.00f, 1.0f),
        Primary: new Color(0.16f, 0.56f, 1.00f, 1.0f),
        Secondary: new Color(0.05f, 0.24f, 0.82f, 1.0f),
        DarkAccent: new Color(0.02f, 0.08f, 0.22f, 1.0f),
        LightColor: new Color(0.45f, 0.82f, 1.00f, 1.0f));

    private readonly List<MeshInstance3D> _casterArcs = new();
    private readonly List<MeshInstance3D> _afterimages = new();
    private readonly List<MeshInstance3D> _radialPierceBolts = new();
    private readonly List<MeshInstance3D> _branchArcs = new();
    private readonly List<Vector3> _branchTargets = new();
    private readonly Vector3[] _boltBuffer = new Vector3[BoltSamples];
    private readonly Vector3[] _lanceBuffer = new Vector3[LanceSamples];

    private float _scale;
    private Vector3 _casterOrbPos;
    private Vector3 _targetOrbPos;
    private Vector3 _thrustDir;

    private MeshInstance3D? _orbCore;
    private MeshInstance3D? _orbShell;
    private MeshInstance3D? _lanceRibbon;
    private MeshInstance3D? _pierceRing;
    private MeshInstance3D? _groundShockRing;
    private MeshInstance3D? _groundScorchMark;

    private CpuParticles3D? _casterSparks;
    private CpuParticles3D? _dashSparks;
    private CpuParticles3D? _impactSparks;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterOrbPos = Context.CasterPos + Vector3.Up * (0.9f * _scale);
        _targetOrbPos = Context.TargetPos + Vector3.Up * (0.9f * _scale);

        Vector3 flatDelta = new(Context.TargetPos.X - Context.CasterPos.X, 0.0f, Context.TargetPos.Z - Context.CasterPos.Z);
        _thrustDir = flatDelta.LengthSquared() > 1e-5f ? flatDelta.Normalized() : Vector3.Forward;

        _casterArcs.Clear();
        _afterimages.Clear();
        _radialPierceBolts.Clear();
        _branchArcs.Clear();
        _branchTargets.Clear();

        SetupOrbAndChargeArcs();
        SetupBlitzStreak();
        SetupPiercingThrustAndBranches();
        SetupParticlesAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.30f, -2.6f);

        CpuParticles3D ozoneBurst = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.68f,
            speedMin: 3.0f * _scale,
            speedMax: 8.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: ChidoriPalette.Core,
            endColor: ChidoriPalette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        ozoneBurst.Position = _targetOrbPos;
        AddChild(ozoneBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = Mathf.FloorToInt(Mathf.Max(0.0f, t) * BoltFrameRate);
        Vector3 orbPos = ComputeOrbPosition(t);

        UpdateChidoriOrb(t, frame, orbPos);
        UpdateCasterArcs(t, frame);
        UpdateBlitzStreak(t, frame, orbPos);
        UpdatePiercingThrust(t, frame);
        UpdateBranchArcs(t, frame);
        UpdateParticlesAndLight(t, orbPos);
    }

    private void SetupOrbAndChargeArcs()
    {
        _orbCore = VfxPrimitives.CreateEnergySphere(0.16f * _scale, ChidoriPalette, emission: 4.2f, displaceAmp: 0.03f * _scale);
        _orbCore.Position = _casterOrbPos;
        VfxPrimitives.SetShaderParam(_orbCore, "scroll_speed", new Vector2(3.5f, -4.5f));
        VfxPrimitives.SetShaderParam(_orbCore, "fresnel_power", 1.1f);
        AddChild(_orbCore);

        _orbShell = VfxPrimitives.CreateEnergySphere(0.28f * _scale, ChidoriPalette, emission: 1.8f, displaceAmp: 0.06f * _scale);
        _orbShell.Position = _casterOrbPos;
        VfxPrimitives.SetShaderParam(_orbShell, "scroll_speed", new Vector2(-4.0f, 3.8f));
        VfxPrimitives.SetShaderParam(_orbShell, "fresnel_power", 1.65f);
        VfxPrimitives.SetShaderParam(_orbShell, "alpha_scale", 0.40f);
        AddChild(_orbShell);

        for (int i = 0; i < CasterArcCount; i++)
        {
            MeshInstance3D arc = VfxPrimitives.CreateDynamicRibbon(ChidoriPalette, emission: 4.8f, jitterAmp: 0.03f);
            ConfigureLightningRibbon(arc, 0.36f);
            arc.Visible = false;
            AddChild(arc);
            _casterArcs.Add(arc);
        }
    }

    private void SetupBlitzStreak()
    {
        _lanceRibbon = VfxPrimitives.CreateDynamicRibbon(ChidoriPalette, emission: 5.2f, jitterAmp: 0.03f);
        ConfigureLightningRibbon(_lanceRibbon, 0.42f);
        _lanceRibbon.Visible = false;
        AddChild(_lanceRibbon);

        for (int i = 0; i < AfterimageCount; i++)
        {
            MeshInstance3D ghost = VfxPrimitives.CreateEnergySphere(
                radius: (0.36f - i * 0.04f) * _scale,
                palette: AfterimagePalette,
                emission: 2.6f,
                displaceAmp: 0.05f * _scale);
            ghost.Visible = false;
            VfxPrimitives.SetShaderParam(ghost, "fresnel_power", 1.5f);
            AddChild(ghost);
            _afterimages.Add(ghost);
        }
    }

    private void SetupPiercingThrustAndBranches()
    {
        // 8 crisp 24 Hz radial azure-white lightning bolts snapping outward up to 2.2m on impact
        for (int i = 0; i < RadialBoltCount; i++)
        {
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(ChidoriPalette, emission: 4.8f, jitterAmp: 0.03f);
            ConfigureLightningRibbon(bolt, 0.34f);
            bolt.Visible = false;
            AddChild(bolt);
            _radialPierceBolts.Add(bolt);
        }

        // Tilted shock ring oriented perpendicular to the piercing thrust vector
        _pierceRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.76f * _scale, ChidoriPalette, emission: 4.2f);
        _pierceRing.Visible = false;
        AddChild(_pierceRing);

        // Ground shock ring and electric scorch mark
        _groundShockRing = VfxPrimitives.CreateShockRing(0.36f * _scale, 0.86f * _scale, ChidoriPalette, emission: 3.8f);
        _groundShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _groundShockRing.Visible = false;
        AddChild(_groundShockRing);

        _groundScorchMark = VfxPrimitives.CreateGroundMark(2.2f * _scale, ChidoriPalette, patternType: 2, emission: 2.6f);
        _groundScorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _groundScorchMark.Visible = false;
        AddChild(_groundScorchMark);

        // Collect 5 target tiles/points for wild branching ground arcs
        CollectBranchTargets();
        for (int i = 0; i < BranchArcCount; i++)
        {
            MeshInstance3D branch = VfxPrimitives.CreateDynamicRibbon(ChidoriPalette, emission: 4.8f, jitterAmp: 0.03f);
            ConfigureLightningRibbon(branch, 0.35f);
            branch.Visible = false;
            AddChild(branch);
            _branchArcs.Add(branch);
        }
    }

    private void SetupParticlesAndLight()
    {
        _casterSparks = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.44f,
            speedMin: 1.6f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: ChidoriPalette.Core,
            endColor: ChidoriPalette.Primary,
            gravity: new Vector3(0.0f, -2.5f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _casterSparks.Position = Context.CasterPos + Vector3.Up * (0.28f * _scale);
        _casterSparks.Emitting = false;
        AddChild(_casterSparks);

        _dashSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.38f,
            speedMin: 1.8f * _scale,
            speedMax: 4.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: ChidoriPalette.Core,
            endColor: ChidoriPalette.Secondary,
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _dashSparks.Position = Context.CasterPos + Vector3.Up * (0.18f * _scale);
        _dashSparks.Emitting = false;
        AddChild(_dashSparks);

        _impactSparks = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.62f,
            speedMin: 1.5f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.05f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: ChidoriPalette.Core,
            endColor: ChidoriPalette.Primary,
            gravity: new Vector3(0.0f, -3.6f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _impactSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _impactSparks.EmissionRingRadius = 1.6f * _scale;
        _impactSparks.EmissionRingInnerRadius = 0.2f * _scale;
        _impactSparks.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        _impactSparks.Emitting = false;
        AddChild(_impactSparks);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(ChidoriPalette.LightColor, energy: 0.0f, range: 11.5f * _scale);
        _dynamicLight.Position = _casterOrbPos;
        AddChild(_dynamicLight);
    }

    private void CollectBranchTargets()
    {
        IReadOnlyList<Vector3> affected = GetImpactPoints();
        for (int i = 0; i < affected.Count && _branchTargets.Count < BranchArcCount; i++)
        {
            Vector3 p = affected[i];
            if (p.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            bool dup = false;
            for (int j = 0; j < _branchTargets.Count; j++)
            {
                if (_branchTargets[j].DistanceSquaredTo(p) < 0.04f)
                {
                    dup = true;
                    break;
                }
            }

            if (!dup)
            {
                _branchTargets.Add(p);
            }
        }

        int idx = 0;
        while (_branchTargets.Count < BranchArcCount)
        {
            float baseAngle = Mathf.Atan2(_thrustDir.Z, _thrustDir.X);
            float spreadAngle = baseAngle + Mathf.Lerp(-1.8f, 1.8f, idx / (float)Math.Max(1, BranchArcCount - 1));
            float dist = Mathf.Lerp(1.6f, 2.9f, VfxKit.Hash(idx, 23, 9)) * _scale;
            _branchTargets.Add(Context.TargetPos + new Vector3(Mathf.Cos(spreadAngle) * dist, 0.0f, Mathf.Sin(spreadAngle) * dist));
            idx++;
        }
    }

    private Vector3 ComputeOrbPosition(float t)
    {
        if (t <= ChargeEnd)
        {
            return _casterOrbPos;
        }

        if (t >= DashEnd)
        {
            return _targetOrbPos;
        }

        float u = VfxKit.Clamp01((t - ChargeEnd) / DashDuration);
        float dashCurve = Mathf.Lerp(u, VfxKit.EaseInCubic(u), 0.30f);
        return _casterOrbPos.Lerp(_targetOrbPos, dashCurve);
    }

    private void UpdateChidoriOrb(float t, int frame, Vector3 orbPos)
    {
        float orbFade = 1.0f - VfxKit.SmoothStep(ThrustStart + 0.05f, 1.25f, t);
        if (orbFade <= 0.01f)
        {
            if (_orbCore is not null) _orbCore.Visible = false;
            if (_orbShell is not null) _orbShell.Visible = false;
            return;
        }

        float chirpPulse = 0.85f + 0.32f * VfxKit.Hash(frame, 3, 19);
        float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.18f));
        float impactBurst = VfxKit.Bell(t - ImpactTime, 0.02f, 0.18f) * 0.65f;
        float scale = Mathf.Max(0.05f, open * chirpPulse * (1.0f + impactBurst) * orbFade);

        if (_orbCore is not null)
        {
            _orbCore.Visible = true;
            _orbCore.Position = orbPos;
            _orbCore.Scale = Vector3.One * scale;
            VfxPrimitives.SetShaderParam(_orbCore, "alpha_scale", orbFade);
        }

        if (_orbShell is not null)
        {
            _orbShell.Visible = true;
            _orbShell.Position = orbPos;
            _orbShell.Scale = Vector3.One * scale;
            VfxPrimitives.SetShaderParam(_orbShell, "alpha_scale", 0.40f * orbFade);
            VfxPrimitives.SetShaderParam(_orbShell, "emission_strength", 1.8f * chirpPulse);
        }
    }

    private void UpdateCasterArcs(float t, int frame)
    {
        float alpha = VfxKit.Span(t, 0.02f, ChargeEnd + 0.16f, 0.10f);
        for (int i = 0; i < _casterArcs.Count; i++)
        {
            MeshInstance3D arc = _casterArcs[i];
            if (alpha <= 0.02f)
            {
                arc.Visible = false;
                continue;
            }

            float gate = VfxKit.Hash(frame, i, 41);
            if (gate < 0.16f)
            {
                arc.Visible = false;
                continue;
            }

            float angle = (i / (float)CasterArcCount) * Mathf.Tau + (VfxKit.Hash(frame, i, 73) - 0.5f) * 0.8f;
            float r = Mathf.Lerp(1.1f, 2.25f, VfxKit.Hash(frame, i, 89)) * _scale;
            float endY = (i % 2 == 0)
                ? 0.08f * _scale
                : Mathf.Lerp(0.45f, 1.95f, VfxKit.Hash(frame, i, 107)) * _scale;

            Vector3 endPt = Context.CasterPos + new Vector3(Mathf.Cos(angle) * r, endY, Mathf.Sin(angle) * r);
            FillBoltPoints(_boltBuffer, _casterOrbPos, endPt, 0.34f * _scale, frame, 1100 + i * 37);

            arc.Visible = true;
            float w = 0.13f * _scale * alpha;
            VfxPrimitives.UpdateRibbon(arc, _boltBuffer, w * 1.1f, w * 0.45f);
            VfxPrimitives.SetShaderParam(arc, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(arc, "emission_strength", 4.8f * (0.75f + 0.45f * gate));
        }
    }

    private void UpdateBlitzStreak(float t, int frame, Vector3 orbPos)
    {
        float lanceEnd = ImpactTime + 0.35f;
        if (t < ChargeEnd || t > lanceEnd)
        {
            if (_lanceRibbon is not null) _lanceRibbon.Visible = false;
            for (int i = 0; i < _afterimages.Count; i++)
            {
                _afterimages[i].Visible = false;
            }
            return;
        }

        float dashU = VfxKit.Clamp01((t - ChargeEnd) / DashDuration);
        float trailFade = 1.0f - VfxKit.SmoothStep(ImpactTime + 0.10f, lanceEnd, t);

        // Blazing jagged lance-ribbon anchored near _casterOrbPos through ImpactTime + 0.35s
        if (_lanceRibbon is not null)
        {
            float tailU = t > ImpactTime ? VfxKit.Clamp01((t - ImpactTime) / 0.35f) * 0.12f : 0.0f;
            Vector3 tailPos = _casterOrbPos.Lerp(_targetOrbPos, tailU);
            Vector3 headPos = orbPos;

            if (headPos.DistanceSquaredTo(tailPos) > 0.02f && trailFade > 0.02f)
            {
                FillBoltPoints(_lanceBuffer, tailPos, headPos, 0.28f * _scale, frame, 2300);
                _lanceRibbon.Visible = true;
                VfxPrimitives.UpdateRibbon(_lanceRibbon, _lanceBuffer, 0.18f * _scale * trailFade, 0.42f * _scale * trailFade);
                VfxPrimitives.SetShaderParam(_lanceRibbon, "alpha_scale", trailFade);
                VfxPrimitives.SetShaderParam(_lanceRibbon, "emission_strength", 5.2f);
            }
            else
            {
                _lanceRibbon.Visible = false;
            }
        }

        // 3 glowing blue afterimage spheres trailing behind the dash
        for (int i = 0; i < _afterimages.Count; i++)
        {
            MeshInstance3D ghost = _afterimages[i];
            float lag = (i + 1) * 0.18f;
            float ghostU = VfxKit.Clamp01(dashU - lag);
            float ghostLife = VfxKit.Span(t, ChargeEnd + lag * DashDuration, DashEnd + 0.18f + i * 0.04f, 0.08f);

            if (ghostU <= 0.01f || ghostLife <= 0.02f)
            {
                ghost.Visible = false;
                continue;
            }

            ghost.Visible = true;
            ghost.Position = _casterOrbPos.Lerp(_targetOrbPos, ghostU);
            float gScale = Mathf.Lerp(1.0f, 0.55f, 1.0f - ghostLife);
            ghost.Scale = Vector3.One * gScale;
            VfxPrimitives.SetShaderParam(ghost, "alpha_scale", ghostLife * 0.72f);
            VfxPrimitives.SetShaderParam(ghost, "dissolve", (1.0f - ghostLife) * 0.75f);
        }
    }

    private void UpdatePiercingThrust(float t, int frame)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _radialPierceBolts.Count; i++) _radialPierceBolts[i].Visible = false;
            if (_pierceRing is not null) _pierceRing.Visible = false;
            if (_groundShockRing is not null) _groundShockRing.Visible = false;
            if (_groundScorchMark is not null) _groundScorchMark.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float boltFade = 1.0f - VfxKit.SmoothStep(0.18f, 0.62f, age);

        for (int i = 0; i < _radialPierceBolts.Count; i++)
        {
            MeshInstance3D bolt = _radialPierceBolts[i];
            if (boltFade <= 0.02f)
            {
                bolt.Visible = false;
                continue;
            }

            float gate = VfxKit.Hash(frame, i, 601);
            if (age > 0.26f && gate < 0.22f)
            {
                bolt.Visible = false;
                continue;
            }

            float extend = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.07f));
            float azim = (i / (float)RadialBoltCount) * Mathf.Tau + (VfxKit.Hash(frame, i, 709) - 0.5f) * 0.42f;
            float elev = Mathf.Lerp(-0.35f, 0.72f, VfxKit.Hash(frame, i, 811));
            Vector3 radialDir = (new Vector3(Mathf.Cos(azim), elev, Mathf.Sin(azim)) + _thrustDir * 0.35f).Normalized();
            float reach = Mathf.Lerp(1.45f, 2.20f, VfxKit.Hash(frame, i, 907)) * _scale * extend;

            Vector3 endPt = _targetOrbPos + radialDir * reach;
            FillBoltPoints(_boltBuffer, _targetOrbPos, endPt, 0.26f * _scale, frame, 6100 + i * 53);

            bolt.Visible = true;
            float w = 0.14f * _scale * boltFade;
            VfxPrimitives.UpdateRibbon(bolt, _boltBuffer, w, w * 0.28f);
            VfxPrimitives.SetShaderParam(bolt, "alpha_scale", boltFade);
            VfxPrimitives.SetShaderParam(bolt, "emission_strength", 4.8f * (0.80f + 0.35f * gate));
        }

        if (_pierceRing is not null)
        {
            const float ringLife = 0.54f;
            if (age < ringLife)
            {
                float ru = VfxKit.Clamp01(age / ringLife);
                float rScale = Mathf.Lerp(0.45f, 2.85f, VfxKit.EaseOutCubic(ru));
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ru);
                _pierceRing.Visible = rAlpha > 0.01f;
                _pierceRing.Transform = BuildAlignedTransform(
                    _targetOrbPos + _thrustDir * (0.35f * ru * _scale),
                    _thrustDir,
                    new Vector3(rScale, 1.0f, rScale));
                ApplyRingAlpha(_pierceRing, ChidoriPalette.Core, rAlpha, 4.2f);
            }
            else
            {
                _pierceRing.Visible = false;
            }
        }

        if (_groundShockRing is not null)
        {
            const float gLife = 0.65f;
            if (age < gLife)
            {
                float ru = VfxKit.Clamp01(age / gLife);
                float rScale = Mathf.Lerp(0.42f, 3.65f, VfxKit.EaseOutCubic(ru));
                float rAlpha = 1.0f - VfxKit.EaseOutQuad(ru);
                _groundShockRing.Visible = rAlpha > 0.01f;
                _groundShockRing.Scale = new Vector3(rScale, 1.0f, rScale);
                ApplyRingAlpha(_groundShockRing, ChidoriPalette.Primary, rAlpha, 3.8f);
            }
            else
            {
                _groundShockRing.Visible = false;
            }
        }

        if (_groundScorchMark is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.25f));
            float fade = 1.0f - VfxKit.SmoothStep(1.45f, Duration, t);
            _groundScorchMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundScorchMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_groundScorchMark, "fade", fade);
            VfxPrimitives.SetShaderParam(_groundScorchMark, "emission_strength", 2.6f * (0.85f + 0.2f * VfxKit.Hash(frame, 5, 11)));
        }
    }

    private void UpdateBranchArcs(float t, int frame)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < _branchArcs.Count; i++)
            {
                _branchArcs[i].Visible = false;
            }
            return;
        }

        float tailFade = 1.0f - VfxKit.SmoothStep(1.45f, Duration - 0.05f, t);
        for (int i = 0; i < _branchArcs.Count; i++)
        {
            MeshInstance3D branch = _branchArcs[i];
            float delay = i * 0.025f;
            float age = t - (ImpactTime + delay);
            if (age < 0.0f || tailFade <= 0.02f)
            {
                branch.Visible = false;
                continue;
            }

            float gate = VfxKit.Hash(frame, i, 313);
            if (t > 1.35f && gate < 0.35f)
            {
                branch.Visible = false;
                continue;
            }

            float extend = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.08f));
            Vector3 start = Context.TargetPos + Vector3.Up * (0.35f * _scale);
            Vector3 dest = _branchTargets[i] + Vector3.Up * (0.10f * _scale);
            Vector3 currentEnd = start.Lerp(dest, extend);

            FillBoltPoints(_boltBuffer, start, currentEnd, 0.42f * _scale, frame, 4400 + i * 67);

            branch.Visible = true;
            float w = 0.20f * _scale * tailFade;
            VfxPrimitives.UpdateRibbon(branch, _boltBuffer, w, w * 0.42f);
            VfxPrimitives.SetShaderParam(branch, "alpha_scale", tailFade);
            VfxPrimitives.SetShaderParam(branch, "emission_strength", 4.8f * (0.75f + 0.45f * gate));
        }
    }

    private void UpdateParticlesAndLight(float t, Vector3 orbPos)
    {
        if (_casterSparks is not null)
        {
            _casterSparks.Emitting = t >= 0.02f && t <= ChargeEnd + 0.08f;
        }

        if (_dashSparks is not null)
        {
            Vector3 groundDashPos = new(orbPos.X, Mathf.Lerp(Context.CasterPos.Y, Context.TargetPos.Y, VfxKit.Clamp01((t - ChargeEnd) / DashDuration)) + 0.16f * _scale, orbPos.Z);
            _dashSparks.Position = groundDashPos;
            _dashSparks.Emitting = t >= ChargeEnd && t <= DashEnd + 0.04f;
        }

        if (_impactSparks is not null)
        {
            _impactSparks.Emitting = t >= ImpactTime && t <= 1.72f;
        }

        if (_dynamicLight is not null)
        {
            _dynamicLight.Position = t < ImpactTime ? orbPos : _targetOrbPos;
            float chargeGlow = VfxKit.Span(t, 0.0f, 1.35f, 0.12f) * 3.4f;
            float flashSpike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.34f) * 7.8f;
            float tailFade = 1.0f - VfxKit.SmoothStep(1.50f, Duration, t);
            _dynamicLight.LightEnergy = (chargeGlow + flashSpike) * tailFade;
        }
    }

    private static void ConfigureLightningRibbon(MeshInstance3D ribbon, float coreWidth)
    {
        VfxPrimitives.SetShaderParam(ribbon, "core_width", coreWidth);
        VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.02f);
    }

    private static void FillBoltPoints(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count < 2)
        {
            return;
        }

        buffer[0] = start;
        buffer[count - 1] = end;

        Vector3 delta = end - start;
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
        {
            for (int i = 1; i < count - 1; i++)
            {
                buffer[i] = start;
            }
            return;
        }

        Vector3 dir = delta / Mathf.Sqrt(lenSq);
        Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(upRef).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        SubdivideBolt(buffer, 0, count - 1, jaggedness, perpA, perpB, frame, seed);
    }

    private static void SubdivideBolt(
        Span<Vector3> buffer,
        int lo,
        int hi,
        float displacement,
        Vector3 perpA,
        Vector3 perpB,
        int frame,
        int seed)
    {
        if (hi - lo <= 1)
        {
            return;
        }

        int mid = (lo + hi) >> 1;
        Vector3 midPt = (buffer[lo] + buffer[hi]) * 0.5f;
        float ox = VfxKit.Hash(frame, mid, seed) * 2.0f - 1.0f;
        float oy = VfxKit.Hash(frame, mid, seed + 7919) * 2.0f - 1.0f;
        buffer[mid] = midPt + (perpA * ox + perpB * oy) * displacement;

        float nextDisp = displacement * 0.56f;
        SubdivideBolt(buffer, lo, mid, nextDisp, perpA, perpB, frame, seed);
        SubdivideBolt(buffer, mid, hi, nextDisp, perpA, perpB, frame, seed);
    }

    private static Transform3D BuildAlignedTransform(Vector3 origin, Vector3 yDir, Vector3 localScale)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Transform3D(new Basis(x * localScale.X, y * localScale.Y, z * localScale.Z), origin);
    }

    private static void ApplyRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }
}
