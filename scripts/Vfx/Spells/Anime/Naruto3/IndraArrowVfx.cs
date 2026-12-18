using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Indra's Arrow (Susanoo Thunder Bow) VFX:
/// manifests a towering curved translucent electric-violet Susanoo chakra bow above the caster
/// with a taut glowing bowstring, draws back a colossal faceted lightning great-arrow wrapped in
/// 4 jagged helical lightning ribbons, fires it across the battlefield into the target at ImpactTime,
/// and unleashes a towering indigo-violet thunderbolt column, 6 branching ground lightning ribbons,
/// concentric violet-blue shock rings, scorched earth marks, and electric star bursts.
/// </summary>
[VfxSpell("indra_arrow")]
public sealed partial class IndraArrowVfx : VfxBaseEffect
{
    private const int BowSpineSamples = 20;
    private const int HelicalLightningCount = 4;
    private const int HelicalSamples = 14;
    private const int GroundLightningCount = 6;
    private const int GroundLightningSamples = 12;
    private const int ShockRingCount = 3;

    private static readonly VfxPalette SusanooVioletPalette = new(
        Core: new Color(0.92f, 0.88f, 1.00f, 1.0f),
        Primary: new Color(0.416f, 0.169f, 1.000f, 1.0f),   // #6A2BFF
        Secondary: new Color(0.240f, 0.060f, 0.680f, 1.0f),
        DarkAccent: new Color(0.080f, 0.020f, 0.220f, 1.0f),
        LightColor: new Color(0.550f, 0.340f, 1.000f, 1.0f));

    private static readonly VfxPalette IndraElectricPalette = new(
        Core: new Color(0.94f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.710f, 0.580f, 1.000f, 1.0f),   // #B594FF
        Secondary: new Color(0.280f, 0.420f, 0.980f, 1.0f),
        DarkAccent: new Color(0.070f, 0.050f, 0.240f, 1.0f),
        LightColor: new Color(0.680f, 0.620f, 1.000f, 1.0f));

    private readonly Vector3[] _bowSpinePoints = new Vector3[BowSpineSamples];
    private readonly Vector3[] _bowstringPoints = new Vector3[3];
    private readonly MeshInstance3D[] _helicalRibbons = new MeshInstance3D[HelicalLightningCount];
    private readonly Vector3[] _helicalPoints = new Vector3[HelicalSamples];
    private readonly MeshInstance3D[] _groundLightning = new MeshInstance3D[GroundLightningCount];
    private readonly Vector3[] _groundBoltPoints = new Vector3[GroundLightningSamples];
    private readonly Vector3[] _groundBoltDirs = new Vector3[GroundLightningCount];
    private readonly float[] _groundBoltLengths = new float[GroundLightningCount];
    private readonly MeshInstance3D[] _shockRings = new MeshInstance3D[ShockRingCount];
    private readonly List<MeshInstance3D> _aoeScorchMarks = new();
    private readonly List<MeshInstance3D> _aoeShockRings = new();

    private float _scale;
    private float _bowRadius;
    private Vector3 _bowCenter;
    private Vector3 _impactPoint;
    private Vector3 _flightDir;
    private Vector3 _flightRight;
    private Vector3 _flightUp;
    private Basis _bowSlashBasis;

    private MeshInstance3D? _bowArcMesh;
    private MeshInstance3D? _bowSpineRibbon;
    private MeshInstance3D? _bowstringRibbon;
    private MeshInstance3D? _greatArrowLance;
    private Material? _greatArrowMat;
    private MeshInstance3D? _arrowWakeRibbon;
    private readonly Vector3[] _wakePoints = new Vector3[8];

    private MeshInstance3D? _thunderColumnOuter;
    private MeshInstance3D? _thunderColumnCore;
    private MeshInstance3D? _scorchCrater;
    private CpuParticles3D? _bowChargeSparks;
    private OmniLight3D? _bowLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.65f;
        ImpactTime = 1.15f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _bowRadius = 2.0f * _scale;
        _bowCenter = Context.CasterPos + Vector3.Up * Mathf.Min(2.2f * _scale, 2.35f);
        _impactPoint = Context.TargetPos + Vector3.Up * (0.28f * _scale);

        Vector3 rawFlight = _impactPoint - _bowCenter;
        if (rawFlight.LengthSquared() < 0.09f)
        {
            rawFlight = Vector3.Forward + Vector3.Down * 0.45f;
        }
        _flightDir = rawFlight.Normalized();
        Vector3 upRef = Mathf.Abs(_flightDir.Dot(Vector3.Up)) > 0.94f ? Vector3.Forward : Vector3.Up;
        _flightRight = _flightDir.Cross(upRef).Normalized();
        _flightUp = _flightRight.Cross(_flightDir).Normalized();

        // CreateSlashArc lies in XZ with a=0 pointing along -Z and span along +-X.
        // Map local X -> _flightUp, local Y -> _flightRight, local -Z -> _flightDir (det = +1).
        _bowSlashBasis = new Basis(_flightUp, _flightRight, -_flightDir);

        SetupSusanooBow();
        SetupGreatArrow();
        SetupThunderboltImpact();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.44f, -3.4f);

        // Electric violet-blue star spark explosion
        CpuParticles3D starBurst = VfxPrimitives.CreateParticleBurst(
            count: 64,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 9.2f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: IndraElectricPalette.Core,
            endColor: SusanooVioletPalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        starBurst.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(starBurst);

        // Secondary electric bursts across AoE tiles
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileSparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.60f,
                speedMin: 1.8f * _scale,
                speedMax: 4.5f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.18f * _scale,
                startColor: IndraElectricPalette.Primary,
                endColor: SusanooVioletPalette.Secondary,
                gravity: new Vector3(0.0f, -1.8f, 0.0f),
                spread: 145.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.35f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSusanooBow(t);
        UpdateGreatArrowAndFlight(t);
        UpdateThunderboltImpact(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupSusanooBow()
    {
        // Curved translucent electric-violet Susanoo chakra bow (145 deg, vertical facing TargetPos)
        _bowArcMesh = VfxPrimitives.CreateSlashArc(
            radius: _bowRadius,
            arcAngleDeg: 145.0f,
            thickness: 0.44f * _scale,
            palette: SusanooVioletPalette,
            emission: 1.80f);
        _bowArcMesh.Position = _bowCenter;
        _bowArcMesh.Basis = _bowSlashBasis;
        VfxPrimitives.SetShaderParam(_bowArcMesh, "progress", 1.0f);
        VfxPrimitives.SetShaderParam(_bowArcMesh, "trail_length", 18.0f);
        VfxPrimitives.SetShaderParam(_bowArcMesh, "alpha_scale", 0.85f);
        AddChild(_bowArcMesh);

        // Luminous inner bow limb spine ensuring crisp symmetrical silhouette from tip to tip
        _bowSpineRibbon = VfxPrimitives.CreateDynamicRibbon(
            IndraElectricPalette,
            emission: 1.65f,
            jitterAmp: 0.025f);
        VfxPrimitives.SetShaderParam(_bowSpineRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_bowSpineRibbon, "fade_ends", 0.10f);
        AddChild(_bowSpineRibbon);

        // Taut glowing bowstring ribbon
        _bowstringRibbon = VfxPrimitives.CreateDynamicRibbon(
            IndraElectricPalette,
            emission: 1.75f,
            jitterAmp: 0.015f);
        VfxPrimitives.SetShaderParam(_bowstringRibbon, "core_width", 0.40f);
        VfxPrimitives.SetShaderParam(_bowstringRibbon, "fade_ends", 0.02f);
        AddChild(_bowstringRibbon);
    }

    private void SetupGreatArrow()
    {
        // Colossal faceted lightning great-arrow (length = 2.6f, tip along +Y in mesh space)
        _greatArrowMat = VfxPrimitives.CreateCrystalMaterial(IndraElectricPalette, alpha: 0.94f, emission: 1.80f);
        _greatArrowLance = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.24f * _scale, height: 2.6f * _scale, sides: 6),
            MaterialOverride = _greatArrowMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_greatArrowLance);

        // 4 jagged helical lightning ribbons coiling around the arrow shaft
        for (int i = 0; i < HelicalLightningCount; i++)
        {
            MeshInstance3D helix = VfxPrimitives.CreateDynamicRibbon(
                IndraElectricPalette,
                emission: 1.70f,
                jitterAmp: 0.065f);
            VfxPrimitives.SetShaderParam(helix, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(helix, "scroll_speed", 7.2f);
            VfxPrimitives.SetShaderParam(helix, "fade_ends", 0.08f);
            AddChild(helix);
            _helicalRibbons[i] = helix;
        }

        // High-velocity flight wake ribbon
        _arrowWakeRibbon = VfxPrimitives.CreateDynamicRibbon(
            SusanooVioletPalette,
            emission: 1.60f,
            jitterAmp: 0.05f);
        VfxPrimitives.SetShaderParam(_arrowWakeRibbon, "core_width", 0.28f);
        VfxPrimitives.SetShaderParam(_arrowWakeRibbon, "fade_ends", 0.12f);
        _arrowWakeRibbon.Visible = false;
        AddChild(_arrowWakeRibbon);
    }

    private void SetupThunderboltImpact()
    {
        // Towering indigo-violet thunderbolt impact column (topRadius 0.35, bottomRadius 1.6, capped <= Y=4.15)
        _thunderColumnOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.35f * _scale,
            bottomRadius: 1.60f * _scale,
            height: 4.10f * _scale,
            palette: SusanooVioletPalette,
            emission: 1.80f,
            scroll: new Vector2(0.45f, -5.2f));
        _thunderColumnOuter.Position = Context.TargetPos + Vector3.Up * (2.05f * _scale);
        _thunderColumnOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_thunderColumnOuter, "hollow_center", 0.45f);
        AddChild(_thunderColumnOuter);

        _thunderColumnCore = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.14f * _scale,
            bottomRadius: 0.46f * _scale,
            height: 4.20f * _scale,
            palette: IndraElectricPalette,
            emission: 2.15f,
            scroll: new Vector2(-0.6f, -6.5f));
        _thunderColumnCore.Position = Context.TargetPos + Vector3.Up * (2.10f * _scale);
        _thunderColumnCore.Visible = false;
        AddChild(_thunderColumnCore);

        // 6 branching crackling ground lightning ribbons shooting outward across ImpactPoints
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int aimIdx = 0;
        for (int i = 0; i < GroundLightningCount; i++)
        {
            Vector3 dir = Vector3.Zero;
            while (aimIdx < points.Count)
            {
                Vector3 candidate = points[aimIdx++] - Context.TargetPos;
                candidate.Y = 0.0f;
                if (candidate.LengthSquared() > 0.09f)
                {
                    dir = candidate.Normalized();
                    _groundBoltLengths[i] = Mathf.Clamp(candidate.Length() + 0.45f * _scale, 1.8f * _scale, 3.6f * _scale);
                    break;
                }
            }

            if (dir.LengthSquared() < 1e-5f)
            {
                float angle = (i / (float)GroundLightningCount) * Mathf.Tau + 0.25f;
                dir = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
                _groundBoltLengths[i] = Mathf.Lerp(2.3f, 3.3f, VfxKit.Hash(i, 7, 19)) * _scale;
            }

            _groundBoltDirs[i] = dir;

            VfxPalette pal = (i % 2 == 0) ? IndraElectricPalette : SusanooVioletPalette;
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(
                pal,
                emission: 1.72f,
                jitterAmp: 0.08f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(bolt, "scroll_speed", 8.0f);
            VfxPrimitives.SetShaderParam(bolt, "fade_ends", 0.10f);
            bolt.Visible = false;
            AddChild(bolt);
            _groundLightning[i] = bolt;
        }

        // Concentric violet-blue shock rings
        for (int i = 0; i < ShockRingCount; i++)
        {
            VfxPalette pal = (i == 1) ? IndraElectricPalette : SusanooVioletPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.30f * _scale,
                outerRadius: 0.85f * _scale,
                palette: pal,
                emission: 1.65f);
            ring.Position = Context.TargetPos + Vector3.Up * ((0.10f + i * 0.05f) * _scale);
            ring.Visible = false;
            AddChild(ring);
            _shockRings[i] = ring;
        }

        // Scorched earth mark (patternType = 0)
        _scorchCrater = VfxPrimitives.CreateGroundMark(
            radius: 3.0f * _scale,
            palette: SusanooVioletPalette,
            patternType: 0,
            emission: 1.50f);
        _scorchCrater.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchCrater.Visible = false;
        AddChild(_scorchCrater);

        _aoeScorchMarks.Clear();
        _aoeShockRings.Clear();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                radius: 1.15f * _scale,
                palette: SusanooVioletPalette,
                patternType: 0,
                emission: 1.25f);
            mark.Position = points[i] + new Vector3(0.0f, 0.04f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _aoeScorchMarks.Add(mark);

            MeshInstance3D aRing = VfxPrimitives.CreateShockRing(
                innerRadius: 0.25f * _scale,
                outerRadius: 0.60f * _scale,
                palette: IndraElectricPalette,
                emission: 1.45f);
            aRing.Position = points[i] + Vector3.Up * (0.08f * _scale);
            aRing.Visible = false;
            AddChild(aRing);
            _aoeShockRings.Add(aRing);
        }
    }

    private void SetupParticlesAndLights()
    {
        _bowChargeSparks = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.55f,
            speedMin: 0.8f * _scale,
            speedMax: 2.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: IndraElectricPalette.Core,
            endColor: SusanooVioletPalette.Primary,
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            direction: _flightDir,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _bowChargeSparks.Position = _bowCenter;
        AddChild(_bowChargeSparks);

        _bowLight = VfxPrimitives.CreateDynamicLight(
            SusanooVioletPalette.LightColor,
            energy: 2.8f,
            range: 6.5f * _scale);
        _bowLight.Position = _bowCenter;
        AddChild(_bowLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(
            IndraElectricPalette.LightColor,
            energy: 0.0f,
            range: 9.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.5f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateSusanooBow(float t)
    {
        // Phase 1 (0.0..0.85) materializes bow; stays active through 1.95; dissolves 1.95..2.65
        float bowAppear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.35f));
        float bowFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.55f, t);
        float bowVis = bowAppear * bowFade;
        float dissolveDrift = VfxKit.EaseInQuad(VfxKit.Clamp01((t - 1.90f) / 0.70f)) * 0.45f * _scale;
        Vector3 center = _bowCenter + Vector3.Up * dissolveDrift;

        float halfArc = Mathf.DegToRad(145.0f * 0.5f);
        // Flex limbs slightly back during draw (0.20..0.85), release forward at 0.85
        float drawU = VfxKit.EaseInOutSine(VfxKit.Clamp01((t - 0.18f) / 0.67f));
        float releaseU = t >= 0.85f ? 1.0f - VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.85f) / 0.14f)) : 1.0f;
        float drawFactor = drawU * releaseU;

        if (_bowArcMesh is not null)
        {
            _bowArcMesh.Visible = bowVis > 0.02f;
            _bowArcMesh.Position = center;
            float flex = 1.0f - 0.05f * drawFactor;
            _bowArcMesh.Scale = new Vector3(bowAppear * flex, bowAppear, bowAppear);
            VfxPrimitives.SetShaderParam(_bowArcMesh, "alpha_scale", 0.85f * bowFade);
        }

        if (_bowSpineRibbon is not null)
        {
            _bowSpineRibbon.Visible = bowVis > 0.02f;
            if (_bowSpineRibbon.Visible)
            {
                for (int i = 0; i < BowSpineSamples; i++)
                {
                    float u = i / (float)(BowSpineSamples - 1);
                    float a = Mathf.Lerp(-halfArc, halfArc, u);
                    float r = _bowRadius * bowAppear * (1.0f - 0.04f * drawFactor * Mathf.Sin(u * Mathf.Pi));
                    _bowSpinePoints[i] = center
                        + _flightUp * (Mathf.Sin(a) * r)
                        + _flightDir * (Mathf.Cos(a) * r);
                }
                VfxPrimitives.UpdateRibbon(
                    _bowSpineRibbon,
                    _bowSpinePoints,
                    widthStart: 0.06f * _scale,
                    widthEnd: 0.06f * _scale);
                VfxPrimitives.SetShaderParam(_bowSpineRibbon, "alpha_scale", 0.82f * bowFade);
                VfxPrimitives.SetShaderParam(_bowSpineRibbon, "time_offset", t);
            }
        }

        if (_bowstringRibbon is not null)
        {
            _bowstringRibbon.Visible = bowVis > 0.02f;
            if (_bowstringRibbon.Visible)
            {
                float rTip = _bowRadius * bowAppear;
                Vector3 tipTop = center + _flightUp * (Mathf.Sin(halfArc) * rTip) + _flightDir * (Mathf.Cos(halfArc) * rTip);
                Vector3 tipBot = center - _flightUp * (Mathf.Sin(halfArc) * rTip) + _flightDir * (Mathf.Cos(halfArc) * rTip);
                Vector3 stringMid = (tipTop + tipBot) * 0.5f;
                float twang = t >= 0.85f
                    ? Mathf.Sin((t - 0.85f) * 42.0f) * Mathf.Exp(-(t - 0.85f) * 5.0f) * 0.25f * _scale
                    : 0.0f;
                Vector3 nockPos = stringMid - _flightDir * (1.05f * _scale * drawFactor - twang);

                _bowstringPoints[0] = tipTop;
                _bowstringPoints[1] = nockPos;
                _bowstringPoints[2] = tipBot;

                VfxPrimitives.UpdateRibbon(
                    _bowstringRibbon,
                    _bowstringPoints,
                    widthStart: 0.065f * _scale,
                    widthEnd: 0.065f * _scale);
                VfxPrimitives.SetShaderParam(_bowstringRibbon, "alpha_scale", 0.90f * bowFade);
                VfxPrimitives.SetShaderParam(_bowstringRibbon, "time_offset", t);
            }
        }
    }

    private void UpdateGreatArrowAndFlight(float t)
    {
        if (_greatArrowLance is null)
        {
            return;
        }

        // Visible 0.08..1.16 (draws back 0.08..0.85, blasts across battlefield 0.85..1.15)
        if (t < 0.08f || t > ImpactTime + 0.02f)
        {
            _greatArrowLance.Visible = false;
            if (_arrowWakeRibbon is not null) _arrowWakeRibbon.Visible = false;
            for (int i = 0; i < HelicalLightningCount; i++) _helicalRibbons[i].Visible = false;
            return;
        }

        float arrowAppear = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.08f) / 0.24f));
        float halfArc = Mathf.DegToRad(145.0f * 0.5f);
        Vector3 stringRest = _bowCenter + _flightDir * (Mathf.Cos(halfArc) * _bowRadius);

        Vector3 tailPos;
        if (t < 0.85f)
        {
            float drawU = VfxKit.EaseInOutSine(VfxKit.Clamp01((t - 0.18f) / 0.67f));
            tailPos = stringRest - _flightDir * (1.05f * _scale * drawU);
        }
        else
        {
            float flightU = VfxKit.EaseInQuad(VfxKit.Clamp01((t - 0.85f) / 0.30f));
            Vector3 startTail = stringRest - _flightDir * (1.05f * _scale);
            Vector3 endTail = _impactPoint - _flightDir * (1.85f * _scale);
            tailPos = startTail.Lerp(endTail, flightU);
        }

        // CreateCrystalSpikeMesh rises along +Y from Y=0 to Y=height. Map local Y -> _flightDir (det = +1).
        Basis lanceBasis = new(_flightUp, _flightDir, -_flightRight);
        _greatArrowLance.Visible = true;
        _greatArrowLance.Position = tailPos;
        _greatArrowLance.Basis = lanceBasis;
        _greatArrowLance.Scale = new Vector3(arrowAppear, arrowAppear, arrowAppear);

        if (_greatArrowMat is ShaderMaterial csm)
        {
            csm.SetShaderParameter("alpha_val", 0.94f * arrowAppear);
        }

        float lanceLen = 2.6f * _scale * arrowAppear;

        // 4 jagged helical lightning ribbons coiling around the great-arrow
        for (int i = 0; i < HelicalLightningCount; i++)
        {
            MeshInstance3D helix = _helicalRibbons[i];
            helix.Visible = arrowAppear > 0.1f;
            if (!helix.Visible)
            {
                continue;
            }

            float baseAngle = (i / (float)HelicalLightningCount) * Mathf.Tau;
            for (int s = 0; s < HelicalSamples; s++)
            {
                float u = s / (float)(HelicalSamples - 1);
                float theta = baseAngle + u * Mathf.Tau * 2.2f + t * 14.0f;
                float r = Mathf.Lerp(0.36f, 0.10f, u) * _scale * arrowAppear;
                float jag = (VfxKit.Hash(i * 17 + s, Mathf.FloorToInt(t * 24.0f), 11) - 0.5f) * 0.12f * _scale;
                Vector3 radial = _flightUp * (Mathf.Cos(theta) * r + jag) + _flightRight * (Mathf.Sin(theta) * r - jag * 0.6f);
                _helicalPoints[s] = tailPos + _flightDir * (u * lanceLen) + radial;
            }

            VfxPrimitives.UpdateRibbon(
                helix,
                _helicalPoints,
                widthStart: 0.10f * _scale,
                widthEnd: 0.04f * _scale);
            VfxPrimitives.SetShaderParam(helix, "alpha_scale", 0.90f * arrowAppear);
            VfxPrimitives.SetShaderParam(helix, "time_offset", t);
        }

        // Flight wake ribbon during 0.85..1.16
        if (_arrowWakeRibbon is not null)
        {
            if (t < 0.85f)
            {
                _arrowWakeRibbon.Visible = false;
            }
            else
            {
                float flightU = VfxKit.Clamp01((t - 0.85f) / 0.30f);
                Vector3 startTail = stringRest - _flightDir * (1.05f * _scale);
                _arrowWakeRibbon.Visible = true;
                for (int s = 0; s < _wakePoints.Length; s++)
                {
                    float u = s / (float)(_wakePoints.Length - 1);
                    _wakePoints[s] = startTail.Lerp(tailPos + _flightDir * (0.45f * _scale), u);
                }
                VfxPrimitives.UpdateRibbon(
                    _arrowWakeRibbon,
                    _wakePoints,
                    widthStart: 0.10f * _scale,
                    widthEnd: 0.42f * _scale * (0.5f + 0.5f * flightU));
                VfxPrimitives.SetShaderParam(_arrowWakeRibbon, "alpha_scale", 0.88f);
                VfxPrimitives.SetShaderParam(_arrowWakeRibbon, "time_offset", t);
            }
        }
    }

    private void UpdateThunderboltImpact(float t)
    {
        float age = t - ImpactTime;
        if (age < 0.0f)
        {
            if (_thunderColumnOuter is not null) _thunderColumnOuter.Visible = false;
            if (_thunderColumnCore is not null) _thunderColumnCore.Visible = false;
            if (_scorchCrater is not null) _scorchCrater.Visible = false;
            for (int i = 0; i < GroundLightningCount; i++) _groundLightning[i].Visible = false;
            for (int i = 0; i < ShockRingCount; i++) _shockRings[i].Visible = false;
            for (int i = 0; i < _aoeScorchMarks.Count; i++) _aoeScorchMarks[i].Visible = false;
            for (int i = 0; i < _aoeShockRings.Count; i++) _aoeShockRings[i].Visible = false;
            return;
        }

        // Towering indigo-violet thunderbolt column (1.15..2.45)
        float colFade = 1.0f - VfxKit.SmoothStep(1.78f, 2.48f, t);
        float colRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.14f));
        float colDissolve = VfxKit.SmoothStep(1.65f, 2.42f, t);
        float flicker = 0.88f + 0.12f * VfxKit.Flicker(t, 24.0f);

        if (_thunderColumnOuter is not null)
        {
            _thunderColumnOuter.Visible = colFade > 0.01f;
            float w = Mathf.Lerp(0.65f, 1.08f, colRise) * (1.0f + 0.18f * (1.0f - colFade));
            _thunderColumnOuter.Scale = new Vector3(w, colRise, w);
            _thunderColumnOuter.Position = Context.TargetPos + Vector3.Up * (2.05f * _scale * colRise);
            VfxPrimitives.SetShaderParam(_thunderColumnOuter, "alpha_scale", 0.88f * colFade * flicker);
            VfxPrimitives.SetShaderParam(_thunderColumnOuter, "dissolve", colDissolve);
            VfxPrimitives.SetShaderParam(_thunderColumnOuter, "time_offset", t);
        }

        if (_thunderColumnCore is not null)
        {
            _thunderColumnCore.Visible = colFade > 0.01f;
            float w = Mathf.Lerp(0.75f, 1.02f, colRise) * (1.0f - 0.35f * colDissolve);
            _thunderColumnCore.Scale = new Vector3(w, colRise, w);
            _thunderColumnCore.Position = Context.TargetPos + Vector3.Up * (2.10f * _scale * colRise);
            VfxPrimitives.SetShaderParam(_thunderColumnCore, "alpha_scale", 0.92f * colFade * flicker);
            VfxPrimitives.SetShaderParam(_thunderColumnCore, "dissolve", colDissolve);
            VfxPrimitives.SetShaderParam(_thunderColumnCore, "time_offset", t);
        }

        // 6 branching crackling ground lightning ribbons shooting outward across ImpactPoints
        float boltVis = VfxKit.Span(t, ImpactTime, 2.38f, 0.22f);
        float boltReach = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f));
        int snapTick = Mathf.FloorToInt(t * 20.0f);

        for (int i = 0; i < GroundLightningCount; i++)
        {
            MeshInstance3D bolt = _groundLightning[i];
            if (boltVis <= 0.01f)
            {
                bolt.Visible = false;
                continue;
            }

            Vector3 dir = _groundBoltDirs[i];
            Vector3 perp = VfxKit.HorizontalPerpendicular(dir);
            float totalLen = _groundBoltLengths[i] * boltReach;

            bolt.Visible = true;
            for (int s = 0; s < GroundLightningSamples; s++)
            {
                float u = s / (float)(GroundLightningSamples - 1);
                float endAnchor = Mathf.Sin(u * Mathf.Pi);
                float zig = (VfxKit.Hash(i * 31 + s, snapTick, 7) - 0.5f) * 0.58f * endAnchor * _scale;
                float hopY = (0.14f + 0.32f * VfxKit.Hash(i * 19 + s, snapTick, 23) * endAnchor) * _scale;
                _groundBoltPoints[s] = Context.TargetPos + dir * (u * totalLen) + perp * zig + Vector3.Up * hopY;
            }

            VfxPrimitives.UpdateRibbon(
                bolt,
                _groundBoltPoints,
                widthStart: 0.24f * _scale * boltVis,
                widthEnd: 0.05f * _scale * boltVis);
            VfxPrimitives.SetShaderParam(bolt, "alpha_scale", 0.92f * boltVis * flicker);
            VfxPrimitives.SetShaderParam(bolt, "time_offset", t);
        }

        // Concentric violet-blue shock rings
        for (int i = 0; i < ShockRingCount; i++)
        {
            float rAge = age - i * 0.10f;
            float rDur = 0.78f;
            MeshInstance3D ring = _shockRings[i];
            if (rAge < 0.0f || rAge > rDur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(rAge / rDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, rAge / rDur);
            ring.Visible = true;
            ring.Scale = Vector3.One * Mathf.Lerp(0.45f, 4.8f + i * 0.55f, u);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                Color c = (i == 1) ? IndraElectricPalette.Primary : SusanooVioletPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, fade);
                mat.EmissionEnergyMultiplier = 1.65f * fade;
            }
        }

        // Scorched earth marks across ImpactPoints
        float scorchFade = 1.0f - VfxKit.SmoothStep(1.88f, 2.58f, t);
        float scorchIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
        if (_scorchCrater is not null)
        {
            _scorchCrater.Visible = scorchFade > 0.01f;
            _scorchCrater.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.08f, scorchIn);
            VfxPrimitives.SetShaderParam(_scorchCrater, "progress", scorchIn);
            VfxPrimitives.SetShaderParam(_scorchCrater, "fade", scorchFade);
            VfxPrimitives.SetShaderParam(_scorchCrater, "time_offset", t);
        }

        for (int i = 0; i < _aoeScorchMarks.Count; i++)
        {
            MeshInstance3D mark = _aoeScorchMarks[i];
            mark.Visible = scorchFade > 0.01f;
            if (mark.Visible)
            {
                mark.Scale = Vector3.One * Mathf.Lerp(0.50f, 1.02f, scorchIn);
                VfxPrimitives.SetShaderParam(mark, "progress", scorchIn);
                VfxPrimitives.SetShaderParam(mark, "fade", scorchFade * 0.90f);
                VfxPrimitives.SetShaderParam(mark, "time_offset", t);
            }

            MeshInstance3D aRing = _aoeShockRings[i];
            float aAge = age - 0.04f - (i % 3) * 0.04f;
            if (aAge < 0.0f || aAge > 0.62f)
            {
                aRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(aAge / 0.62f);
                float rFade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, aAge / 0.62f);
                aRing.Visible = true;
                aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.2f, u);
                if (aRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(IndraElectricPalette.Primary.R, IndraElectricPalette.Primary.G, IndraElectricPalette.Primary.B, rFade);
                    mat.EmissionEnergyMultiplier = 1.45f * rFade;
                }
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_bowChargeSparks is not null)
        {
            _bowChargeSparks.Emitting = t >= 0.08f && t <= 1.25f;
        }

        if (_bowLight is not null)
        {
            _bowLight.LightEnergy = Mathf.Min(3.4f, 3.0f * VfxKit.Span(t, 0.0f, 2.15f, 0.25f));
        }

        if (_impactLight is not null)
        {
            float age = t - ImpactTime;
            _impactLight.LightEnergy = age >= 0.0f ? Mathf.Min(4.2f, 4.1f * VfxKit.Bell(age, 0.07f, 0.58f)) : 0.0f;
        }
    }
}
