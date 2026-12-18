using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Uchiha Susanoo — Spectral Ribcage &amp; Colossal Purple Sword Wave VFX:
/// manifests a towering 6-rib translucent violet-amethyst spectral chakra ribcage and samurai aura
/// around the caster, summons a colossal purple-cyan Susanoo greatsword that cleaves in a wide
/// 180-degree diagonal arc sending a towering violet crescent wave and tectonic fissure across the AoE,
/// then dissolves into drifting violet chakra flames.
/// </summary>
[VfxSpell("susanoo_slash")]
public partial class SusanooSlashVfx : VfxBaseEffect
{
    private const int RibCount = 6;
    private const int RibSamples = 14;
    private const int CrescentWaveSamples = 14;
    private const int ShockRingCount = 3;

    private static readonly VfxPalette SusanooVioletPalette = new(
        Core: new Color(0.98f, 0.88f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.22f, 1.00f, 1.0f),
        Secondary: new Color(0.42f, 0.06f, 0.78f, 1.0f),
        DarkAccent: new Color(0.10f, 0.02f, 0.20f, 1.0f),
        LightColor: new Color(0.76f, 0.36f, 1.00f, 1.0f));

    private static readonly VfxPalette SusanooMagentaPalette = new(
        Core: new Color(1.00f, 0.90f, 1.00f, 1.0f),
        Primary: new Color(0.90f, 0.22f, 0.96f, 1.0f),
        Secondary: new Color(0.48f, 0.08f, 0.72f, 1.0f),
        DarkAccent: new Color(0.12f, 0.02f, 0.20f, 1.0f),
        LightColor: new Color(0.92f, 0.38f, 1.00f, 1.0f));

    private static readonly VfxPalette SusanooBladePalette = new(
        Core: new Color(0.92f, 0.74f, 1.00f, 1.0f),
        Primary: new Color(0.56f, 0.14f, 0.96f, 1.0f),
        Secondary: new Color(0.24f, 0.03f, 0.52f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.18f, 1.0f),
        LightColor: new Color(0.68f, 0.28f, 1.00f, 1.0f));

    private readonly struct RibSpec
    {
        public readonly MeshInstance3D Node;
        public readonly float SideSign;
        public readonly float Height;
        public readonly float Width;
        public readonly float ForwardReach;
        public readonly float Delay;

        public RibSpec(MeshInstance3D node, float sideSign, float height, float width, float forwardReach, float delay)
        {
            Node = node;
            SideSign = sideSign;
            Height = height;
            Width = width;
            ForwardReach = forwardReach;
            Delay = delay;
        }
    }

    private readonly List<RibSpec> _ribs = new();
    private readonly Vector3[] _ribPoints = new Vector3[RibSamples];
    private readonly Vector3[] _trailPoints = new Vector3[CrescentWaveSamples];
    private readonly MeshInstance3D[] _shockRings = new MeshInstance3D[ShockRingCount];
    private readonly List<MeshInstance3D> _aoeRings = new();
    private readonly List<MeshInstance3D> _fissureMarks = new();

    private float _scale;
    private Vector3 _forward;
    private Vector3 _perp;
    private Basis _slashBasis;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _samuraiAuraOuter;
    private MeshInstance3D? _spineRibbon;
    private MeshInstance3D? _greatsword;
    private Material? _greatswordMat;
    private MeshInstance3D? _slashArcMain;
    private MeshInstance3D? _slashArcTrail;
    private MeshInstance3D? _crescentWave;
    private MeshInstance3D? _crescentEdge;
    private CpuParticles3D? _chakraFlames;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        // Diagonal sweeping slash plane tilted ~26 deg across the tactical arena
        Basis flatFacing = new(_perp, Vector3.Up, -_forward);
        _slashBasis = flatFacing.Rotated(_forward, -0.45f).Rotated(_perp, 0.14f);

        SetupRibcageAndAura();
        SetupColossalBladeAndWave();
        SetupGroundAndParticles();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.42f, -3.2f);

        // Shattering amethyst star sparks at target impact
        CpuParticles3D amethystSparks = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.2f * _scale,
            speedMax: 8.4f * _scale,
            scaleMin: 0.11f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: SusanooBladePalette.Core,
            endColor: SusanooVioletPalette.Primary,
            gravity: new Vector3(0.0f, -3.4f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        amethystSparks.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(amethystSparks);

        // Violet chakra shock plume
        CpuParticles3D chakraBurst = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.85f,
            speedMin: 2.0f * _scale,
            speedMax: 5.5f * _scale,
            scaleMin: 0.18f * _scale,
            scaleMax: 0.42f * _scale,
            startColor: SusanooMagentaPalette.Primary,
            endColor: SusanooVioletPalette.Secondary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 130.0f,
            starSprite: false,
            additive: true);
        chakraBurst.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(chakraBurst);

        // Secondary shattering sparks on AoE tiles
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
                lifetime: 0.62f,
                speedMin: 1.6f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: SusanooBladePalette.Secondary,
                endColor: SusanooVioletPalette.Primary,
                gravity: new Vector3(0.0f, -2.0f, 0.0f),
                spread: 120.0f,
                starSprite: true,
                additive: true);
            tileSparks.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tileSparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateRibcageAndAura(t);
        UpdateColossalBladeAndSlash(t);
        UpdateCrescentWaveAndFissure(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupRibcageAndAura()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(1.35f * _scale, SusanooVioletPalette, starPoints: 6, spinSpeed: 1.2f, emission: 2.5f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        _samuraiAuraOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.15f * _scale,
            bottomRadius: 1.45f * _scale,
            height: 3.1f * _scale,
            SusanooVioletPalette,
            emission: 1.1f,
            scroll: new Vector2(0.25f, -2.4f));
        _samuraiAuraOuter.Position = Context.CasterPos + Vector3.Up * (1.55f * _scale);
        VfxPrimitives.SetShaderParam(_samuraiAuraOuter, "fresnel_power", 2.1f);
        VfxPrimitives.SetShaderParam(_samuraiAuraOuter, "alpha_scale", 0.22f);
        AddChild(_samuraiAuraOuter);

        _spineRibbon = VfxPrimitives.CreateDynamicRibbon(SusanooVioletPalette, emission: 3.8f, jitterAmp: 0.05f);
        VfxPrimitives.SetShaderParam(_spineRibbon, "core_width", 0.34f);
        AddChild(_spineRibbon);

        _ribs.Clear();
        for (int i = 0; i < RibCount; i++)
        {
            int tier = i / 2;
            float sideSign = (i % 2 == 0) ? -1.0f : 1.0f;
            float height = (0.78f + tier * 0.68f) * _scale;
            float width = (1.18f + tier * 0.16f) * _scale;
            float reach = (0.72f - tier * 0.08f) * _scale;
            float delay = tier * 0.09f;

            MeshInstance3D ribNode = VfxPrimitives.CreateDynamicRibbon(SusanooVioletPalette, emission: 4.0f, jitterAmp: 0.04f);
            VfxPrimitives.SetShaderParam(ribNode, "core_width", 0.36f);
            AddChild(ribNode);
            _ribs.Add(new RibSpec(ribNode, sideSign, height, width, reach, delay));
        }
    }

    private void SetupColossalBladeAndWave()
    {
        _greatswordMat = VfxPrimitives.CreateCrystalMaterial(SusanooBladePalette, alpha: 0.94f, emission: 2.8f);
        _greatsword = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(4.2f * _scale, 0.82f * _scale),
            MaterialOverride = _greatswordMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_greatsword);

        _slashArcMain = VfxPrimitives.CreateSlashArc(3.2f * _scale, 180.0f, 0.92f * _scale, SusanooBladePalette, emission: 4.0f);
        _slashArcMain.Visible = false;
        AddChild(_slashArcMain);

        _slashArcTrail = VfxPrimitives.CreateSlashArc(3.55f * _scale, 180.0f, 0.48f * _scale, SusanooMagentaPalette, emission: 3.5f);
        _slashArcTrail.Visible = false;
        AddChild(_slashArcTrail);

        // Towering violet crescent wave that surges across the AoE
        _crescentWave = VfxPrimitives.CreateSlashArc(2.35f * _scale, 155.0f, 0.72f * _scale, SusanooVioletPalette, emission: 4.2f);
        VfxPrimitives.SetShaderParam(_crescentWave, "trail_length", 0.85f);
        _crescentWave.Visible = false;
        AddChild(_crescentWave);

        _crescentEdge = VfxPrimitives.CreateDynamicRibbon(SusanooBladePalette, emission: 3.8f, jitterAmp: 0.06f);
        _crescentEdge.Visible = false;
        AddChild(_crescentEdge);
    }

    private void SetupGroundAndParticles()
    {
        _fissureMarks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            MeshInstance3D fissure = VfxPrimitives.CreateGroundMark(0.88f * _scale, SusanooVioletPalette, patternType: 2, emission: 2.7f);
            fissure.Position = points[i] + new Vector3(0.0f, 0.05f, 0.0f);
            fissure.Visible = false;
            AddChild(fissure);
            _fissureMarks.Add(fissure);
        }

        for (int i = 0; i < ShockRingCount; i++)
        {
            VfxPalette pal = (i == 0) ? SusanooBladePalette : SusanooVioletPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.76f * _scale, pal, emission: 3.4f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.07f + i * 0.02f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _shockRings[i] = ring;
        }

        _aoeRings.Clear();
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aoeRing = VfxPrimitives.CreateShockRing(0.20f * _scale, 0.42f * _scale, SusanooVioletPalette, emission: 2.8f);
            aoeRing.Position = points[i] + new Vector3(0.0f, 0.065f, 0.0f);
            aoeRing.Visible = false;
            AddChild(aoeRing);
            _aoeRings.Add(aoeRing);
        }

        _chakraFlames = VfxPrimitives.CreateContinuousParticles(
            count: 48,
            lifetime: 0.95f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: SusanooMagentaPalette.Core,
            endColor: SusanooVioletPalette.Primary,
            gravity: new Vector3(0.0f, 2.2f, 0.0f),
            direction: Vector3.Up,
            spread: 42.0f,
            starSprite: false,
            additive: true);
        _chakraFlames.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _chakraFlames.EmissionRingRadius = 1.35f * _scale;
        _chakraFlames.EmissionRingInnerRadius = 0.45f * _scale;
        _chakraFlames.Position = Context.CasterPos + Vector3.Up * (0.30f * _scale);
        AddChild(_chakraFlames);

        _casterLight = VfxPrimitives.CreateDynamicLight(SusanooVioletPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.6f * _scale);
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(SusanooBladePalette.LightColor, energy: 0.0f, range: 10.5f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.3f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateRibcageAndAura(float t)
    {
        float dissolveOut = 1.0f - VfxKit.SmoothStep(1.85f, 2.50f, t);
        float auraIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
        float auraPulse = 1.0f + 0.06f * Mathf.Sin(t * 11.0f);

        if (_casterSeal is not null)
        {
            float sealFade = 1.0f - VfxKit.SmoothStep(1.80f, 2.40f, t);
            float sealScale = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.25f));
            _casterSeal.Visible = sealFade > 0.01f;
            _casterSeal.Scale = Vector3.One * sealScale;
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", VfxKit.Clamp01(t / 0.35f));
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.5f * sealFade);
        }

        UpdateAuraCylinder(_samuraiAuraOuter, auraIn * auraPulse, dissolveOut, 0.22f, 1.1f, t, 1.85f);

        // Central spine column behind caster
        if (_spineRibbon is not null)
        {
            float spineProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.40f));
            if (dissolveOut <= 0.01f || spineProg <= 0.01f)
            {
                _spineRibbon.Visible = false;
            }
            else
            {
                _spineRibbon.Visible = true;
                Vector3 spineBase = Context.CasterPos - _forward * (0.85f * _scale) + Vector3.Up * (0.15f * _scale);
                Vector3 spineTop = Context.CasterPos - _forward * (0.65f * _scale) + Vector3.Up * ((0.15f + 2.75f * spineProg) * _scale);
                Vector3 ctrl1 = spineBase + Vector3.Up * (0.95f * spineProg * _scale) - _forward * (0.28f * _scale);
                Vector3 ctrl2 = spineTop - Vector3.Up * (0.75f * spineProg * _scale) - _forward * (0.18f * _scale);
                for (int s = 0; s < RibSamples; s++)
                {
                    float u = s / (float)(RibSamples - 1);
                    _ribPoints[s] = VfxKit.BezierCubic(spineBase, ctrl1, ctrl2, spineTop, u);
                }
                VfxPrimitives.SetShaderParam(_spineRibbon, "alpha_scale", dissolveOut * 0.95f);
                VfxPrimitives.UpdateRibbon(_spineRibbon, _ribPoints, 0.34f * _scale * dissolveOut, 0.20f * _scale * dissolveOut);
            }
        }

        // 6 spectral chakra rib-arches curving forward and upward around caster
        for (int i = 0; i < _ribs.Count; i++)
        {
            RibSpec rib = _ribs[i];
            float growU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - rib.Delay) / 0.42f));
            if (growU <= 0.01f || dissolveOut <= 0.01f)
            {
                rib.Node.Visible = false;
                continue;
            }

            rib.Node.Visible = true;
            float breathe = 1.0f + 0.04f * Mathf.Sin(t * 7.5f + i * 0.8f);
            Vector3 p0 = Context.CasterPos - _forward * (0.80f * _scale) + Vector3.Up * (rib.Height * 0.82f);
            Vector3 p1 = Context.CasterPos - _forward * (0.55f * _scale) + _perp * (rib.SideSign * rib.Width * 0.95f * breathe) + Vector3.Up * (rib.Height * 1.02f);
            Vector3 p2 = Context.CasterPos + _forward * (rib.ForwardReach * 0.45f) + _perp * (rib.SideSign * rib.Width * 1.05f * breathe) + Vector3.Up * (rib.Height * 1.15f);
            Vector3 p3 = Context.CasterPos + _forward * (rib.ForwardReach * 0.95f) + _perp * (rib.SideSign * 0.26f * _scale) + Vector3.Up * (rib.Height * 1.08f);

            for (int s = 0; s < RibSamples; s++)
            {
                float u = (s / (float)(RibSamples - 1)) * growU;
                _ribPoints[s] = VfxKit.BezierCubic(p0, p1, p2, p3, u);
            }

            float wStart = 0.34f * _scale * dissolveOut;
            float wEnd = 0.14f * _scale * dissolveOut;
            VfxPrimitives.SetShaderParam(rib.Node, "alpha_scale", dissolveOut * 0.95f);
            VfxPrimitives.UpdateRibbon(rib.Node, _ribPoints, wStart, wEnd);
        }
    }

    private void UpdateColossalBladeAndSlash(float t)
    {
        if (_greatsword is not null)
        {
            float bladeIn = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.56f) / 0.16f));
            float bladeOut = 1.0f - VfxKit.SmoothStep(1.75f, 2.35f, t);

            if (t < 0.56f || bladeOut <= 0.01f)
            {
                _greatsword.Visible = false;
            }
            else
            {
                _greatsword.Visible = true;
                // Swing from raised back-right diagonal down across forward-left between 0.72s and 1.10s
                float swingU = VfxKit.EaseInOutSine(VfxKit.Clamp01((t - 0.72f) / 0.36f));
                float followAngle = Mathf.Lerp(-1.45f, 1.55f, swingU);
                Vector3 pivot = Context.CasterPos + Vector3.Up * (1.55f * _scale) + _forward * (0.45f * _scale);
                Vector3 localSwingDir = new Vector3(Mathf.Sin(followAngle), 0.0f, -Mathf.Cos(followAngle));
                Vector3 worldDir = (_slashBasis * localSwingDir).Normalized();
                Vector3 hiltPos = pivot + worldDir * (0.35f * _scale);

                float scaleFactor = bladeIn * Mathf.Lerp(0.85f, 1.0f, bladeOut);
                _greatsword.Transform = TransformFromDirection(hiltPos, worldDir, scaleFactor);

                if (_greatswordMat is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("alpha_val", 0.92f * bladeOut);
                    sm.SetShaderParameter("dissolve", 1.0f - bladeOut);
                }
            }
        }

        // Giant 180-degree sweeping diagonal slash arc
        UpdateSlashArc(_slashArcMain, t, 0.72f, 1.55f, 0.32f, 1.0f);
        UpdateSlashArc(_slashArcTrail, t, 0.76f, 1.68f, 0.38f, 0.85f);
    }

    private void UpdateSlashArc(MeshInstance3D? arc, float t, float startTime, float endTime, float sweepDuration, float maxAlpha)
    {
        if (arc is null)
        {
            return;
        }

        if (t < startTime || t > endTime)
        {
            arc.Visible = false;
            return;
        }

        arc.Visible = true;
        float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - startTime) / sweepDuration));
        float fade = 1.0f - VfxKit.SmoothStep(startTime + sweepDuration * 0.65f, endTime, t);
        Vector3 arcOrigin = Context.CasterPos + Vector3.Up * (1.45f * _scale) + _forward * (0.75f * _scale);

        arc.Transform = new Transform3D(_slashBasis, arcOrigin);
        VfxPrimitives.SetShaderParam(arc, "progress", prog);
        VfxPrimitives.SetShaderParam(arc, "alpha_scale", fade * maxAlpha);
    }

    private void UpdateCrescentWaveAndFissure(float t)
    {
        // Towering violet crescent wave slicing across the AoE from 0.88s to 1.85s
        if (_crescentWave is not null && _crescentEdge is not null)
        {
            if (t < 0.88f || t > 1.92f)
            {
                _crescentWave.Visible = false;
                _crescentEdge.Visible = false;
            }
            else
            {
                float travelU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.88f) / 0.65f));
                float fade = 1.0f - VfxKit.SmoothStep(1.38f, 1.92f, t);

                Vector3 startOrigin = Context.CasterPos + _forward * (0.8f * _scale) + Vector3.Up * (1.35f * _scale);
                Vector3 endOrigin = Context.TargetPos + _forward * (2.1f * _scale) + Vector3.Up * (1.55f * _scale);
                Vector3 wavePos = startOrigin.Lerp(endOrigin, travelU);

                // Stand the crescent upright/tilted like an advancing vertical shockblade wave
                Basis waveBasis = new Basis(_perp, -_forward, Vector3.Up).Rotated(_forward, -0.35f);
                float waveScale = Mathf.Lerp(0.75f, 1.45f, travelU);

                _crescentWave.Visible = true;
                _crescentWave.Transform = new Transform3D(waveBasis.Scaled(Vector3.One * waveScale), wavePos);
                VfxPrimitives.SetShaderParam(_crescentWave, "progress", 0.52f);
                VfxPrimitives.SetShaderParam(_crescentWave, "alpha_scale", fade * 0.96f);

                _crescentEdge.Visible = true;
                for (int s = 0; s < CrescentWaveSamples; s++)
                {
                    float frac = s / (float)(CrescentWaveSamples - 1);
                    float a = Mathf.Lerp(-1.25f, 1.25f, frac);
                    Vector3 local = new Vector3(Mathf.Sin(a), 0.0f, -Mathf.Cos(a)) * (2.35f * _scale * waveScale);
                    _trailPoints[s] = wavePos + waveBasis * local;
                }
                VfxPrimitives.SetShaderParam(_crescentEdge, "alpha_scale", fade * 0.9f);
                VfxPrimitives.UpdateRibbon(_crescentEdge, _trailPoints, 0.28f * _scale * fade, 0.14f * _scale * fade);
            }
        }

        // Per-tile glowing violet fissures splitting affected tiles at ImpactTime
        if (t < ImpactTime - 0.04f)
        {
            for (int i = 0; i < _fissureMarks.Count; i++)
            {
                _fissureMarks[i].Visible = false;
            }
        }
        else
        {
            float age = t - (ImpactTime - 0.04f);
            float crackIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f));
            float crackFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.50f, t);
            bool crackVis = crackFade > 0.01f;
            Vector3 crackScale = Vector3.One * Mathf.Lerp(0.55f, 1.05f, crackIn);

            for (int i = 0; i < _fissureMarks.Count; i++)
            {
                MeshInstance3D fissure = _fissureMarks[i];
                fissure.Visible = crackVis;
                fissure.Scale = crackScale;
                VfxPrimitives.SetShaderParam(fissure, "progress", crackIn);
                VfxPrimitives.SetShaderParam(fissure, "fade", crackFade);
            }
        }

        // Triple concentric shockwave rings
        for (int i = 0; i < ShockRingCount; i++)
        {
            float ringStart = ImpactTime + i * 0.08f;
            float ringAge = t - ringStart;
            float ringDur = 0.62f;
            MeshInstance3D ring = _shockRings[i];

            if (ringAge < 0.0f || ringAge > ringDur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(ringAge / ringDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, ringAge / ringDur);
            ring.Visible = true;
            ring.Scale = Vector3.One * Mathf.Lerp(0.45f, 5.4f + i * 0.7f, u);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(SusanooVioletPalette.Primary.R, SusanooVioletPalette.Primary.G, SusanooVioletPalette.Primary.B, fade);
                mat.EmissionEnergyMultiplier = 3.4f * fade;
            }
        }

        // Per-tile AoE shock rings
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            float aStart = ImpactTime + 0.03f + (i % 4) * 0.04f;
            float aAge = t - aStart;
            float aDur = 0.55f;
            MeshInstance3D aRing = _aoeRings[i];

            if (aAge < 0.0f || aAge > aDur)
            {
                aRing.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(aAge / aDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, aAge / aDur);
            aRing.Visible = true;
            aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.2f, u);
            if (aRing.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(SusanooBladePalette.Secondary.R, SusanooBladePalette.Secondary.G, SusanooBladePalette.Secondary.B, fade);
                mat.EmissionEnergyMultiplier = 2.8f * fade;
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_chakraFlames is not null)
        {
            _chakraFlames.Emitting = t >= 0.05f && t <= 2.15f;
        }

        if (_casterLight is not null)
        {
            float casterIn = VfxKit.Clamp01(t / 0.25f);
            float casterOut = 1.0f - VfxKit.SmoothStep(1.80f, 2.45f, t);
            float flicker = 0.88f + 0.12f * VfxKit.Flicker(t, 14.0f);
            _casterLight.LightEnergy = 4.2f * casterIn * casterOut * flicker;
        }

        if (_impactLight is not null)
        {
            if (t < ImpactTime - 0.08f)
            {
                _impactLight.LightEnergy = 0.0f;
            }
            else
            {
                float age = t - (ImpactTime - 0.08f);
                _impactLight.LightEnergy = 7.5f * VfxKit.Bell(age, 0.08f, 0.45f);
            }
        }
    }

    private static void UpdateAuraCylinder(
        MeshInstance3D? cylinder,
        float radialScale,
        float fade,
        float baseAlpha,
        float baseEmission,
        float t,
        float dissolveStart)
    {
        if (cylinder is null)
        {
            return;
        }

        if (fade <= 0.01f)
        {
            cylinder.Visible = false;
            return;
        }

        cylinder.Visible = true;
        cylinder.Scale = new Vector3(radialScale, radialScale, radialScale);
        float dissolve = VfxKit.SmoothStep(dissolveStart, dissolveStart + 0.65f, t);
        VfxPrimitives.SetShaderParam(cylinder, "alpha_scale", baseAlpha * fade);
        VfxPrimitives.SetShaderParam(cylinder, "emission_strength", baseEmission * fade);
        VfxPrimitives.SetShaderParam(cylinder, "dissolve", dissolve * 0.85f);
    }

    private static Transform3D TransformFromDirection(Vector3 origin, Vector3 direction, float scale)
    {
        Vector3 up = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(up.Dot(Vector3.Forward)) > 0.94f ? Vector3.Right : Vector3.Forward;
        Vector3 right = up.Cross(refVec).Normalized();
        Vector3 forward = right.Cross(up).Normalized();
        return new Transform3D(new Basis(right * scale, up * scale, forward * scale), origin);
    }
}
