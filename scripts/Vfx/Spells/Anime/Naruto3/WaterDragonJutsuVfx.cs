using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Water Style: Water Dragon Bullet (Suiryuudan) VFX:
/// erupts sapphire-aqua water portal ripples beneath the caster to launch twin coiling cerulean
/// water dragons (dynamic body ribbons, sculpted faceted crystal heads with horns and whiskers,
/// and 6 dorsal water-fin crests) that helix through the air, crash onto the target while staying
/// coiled around impact amidst foaming splash spouts, sea-foam rings, wide water ripple marks, and
/// mix-blended sea spray before dissolving into aqua droplets.
/// </summary>
[VfxSpell("water_dragon_jutsu")]
public sealed partial class WaterDragonJutsuVfx : VfxBaseEffect
{
    private const int DragonCount = 2;
    private const int DragonSpineSamples = 18;
    private const int DragonMidSampleIndex = 6;
    private const int DorsalFinCount = 6;
    private const int SplashRingCount = 3;

    private static readonly VfxPalette SapphireDragonPalette = new(
        Core: new Color(0.722f, 0.957f, 1.000f, 1.0f),   // #B8F4FF
        Primary: new Color(0.063f, 0.471f, 0.902f, 1.0f), // #1078E6
        Secondary: new Color(0.031f, 0.220f, 0.651f, 1.0f),
        DarkAccent: new Color(0.020f, 0.080f, 0.240f, 1.0f),
        LightColor: new Color(0.240f, 0.780f, 1.000f, 1.0f));

    private static readonly VfxPalette FoamCrestPalette = new(
        Core: new Color(0.86f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.36f, 0.88f, 0.98f, 1.0f),
        Secondary: new Color(0.08f, 0.56f, 0.88f, 1.0f),
        DarkAccent: new Color(0.03f, 0.16f, 0.34f, 1.0f),
        LightColor: new Color(0.58f, 0.94f, 1.00f, 1.0f));

    private static readonly Color SprayMistBody = new(0.66f, 0.90f, 0.98f, 1.0f);
    private static readonly Color SprayMistRim = new(0.38f, 0.82f, 0.96f, 1.0f);

    private sealed class DragonRig
    {
        public readonly MeshInstance3D BodyFront;
        public readonly MeshInstance3D BodyBack;
        public readonly MeshInstance3D FoamCrestRibbon;
        public readonly Node3D HeadRoot;
        public readonly Material HeadCrystalMat;
        public readonly MeshInstance3D LeftWhisker;
        public readonly MeshInstance3D RightWhisker;
        public readonly MeshInstance3D[] DorsalFins;
        public readonly Vector3[] SpinePoints = new Vector3[DragonSpineSamples];
        public readonly Vector3[] FrontSegment = new Vector3[DragonMidSampleIndex + 1];
        public readonly Vector3[] BackSegment = new Vector3[DragonSpineSamples - DragonMidSampleIndex];
        public readonly Vector3[] WhiskerPoints = new Vector3[5];

        public DragonRig(
            MeshInstance3D bodyFront,
            MeshInstance3D bodyBack,
            MeshInstance3D foamCrestRibbon,
            Node3D headRoot,
            Material headCrystalMat,
            MeshInstance3D leftWhisker,
            MeshInstance3D rightWhisker,
            MeshInstance3D[] dorsalFins)
        {
            BodyFront = bodyFront;
            BodyBack = bodyBack;
            FoamCrestRibbon = foamCrestRibbon;
            HeadRoot = headRoot;
            HeadCrystalMat = headCrystalMat;
            LeftWhisker = leftWhisker;
            RightWhisker = rightWhisker;
            DorsalFins = dorsalFins;
        }
    }

    private readonly DragonRig[] _dragons = new DragonRig[DragonCount];
    private readonly MeshInstance3D[] _splashRings = new MeshInstance3D[SplashRingCount];
    private readonly List<MeshInstance3D> _aoeWaterMarks = new();
    private readonly List<MeshInstance3D> _aoeSplashRings = new();
    private readonly List<MeshInstance3D> _mistPuffs = new();
    private readonly List<StandardMaterial3D> _mistPuffMats = new();

    private float _scale;
    private Vector3 _launchOrigin;
    private Vector3 _targetCenter;
    private Vector3 _forward;
    private Vector3 _perp;

    private MeshInstance3D? _casterPortalMark;
    private MeshInstance3D? _casterPortalRing;
    private MeshInstance3D? _splashSpoutOuter;
    private MeshInstance3D? _splashSpoutInner;
    private MeshInstance3D? _targetWaterMark;
    private CpuParticles3D? _dropletTrail;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.55f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _launchOrigin = Context.CasterPos + Vector3.Up * (0.28f * _scale);
        _targetCenter = Context.TargetPos + Vector3.Up * (0.42f * _scale);

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flat = new(diff.X, 0.0f, diff.Z);
        _forward = flat.LengthSquared() > 1e-5f ? flat.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        SetupCasterPortal();
        SetupWaterDragons();
        SetupImpactSplashAndGround();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.35f, -2.5f);

        // Mix-blended sea-spray mist burst using smoke texture (no additive whiteout)
        CpuParticles3D seaSpray = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.92f,
            speedMin: 2.0f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.64f * _scale,
            startColor: new Color(0.84f, 0.96f, 1.00f, 0.78f),
            endColor: new Color(0.42f, 0.80f, 0.96f, 0.0f),
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 140.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(seaSpray);
        seaSpray.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(seaSpray);

        // Shimmering cyan-aqua droplet burst
        CpuParticles3D droplets = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.85f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: FoamCrestPalette.Core,
            endColor: SapphireDragonPalette.Primary,
            gravity: new Vector3(0.0f, -6.5f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        droplets.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(droplets);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileMist = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.68f,
                speedMin: 1.2f * _scale,
                speedMax: 3.0f * _scale,
                scaleMin: 0.18f * _scale,
                scaleMax: 0.36f * _scale,
                startColor: new Color(0.80f, 0.95f, 1.00f, 0.70f),
                endColor: new Color(0.36f, 0.78f, 0.96f, 0.0f),
                gravity: new Vector3(0.0f, -1.4f, 0.0f),
                spread: 120.0f,
                starSprite: false,
                additive: false);
            ApplySmokeTexture(tileMist);
            tileMist.Position = points[i] + Vector3.Up * (0.25f * _scale);
            AddChild(tileMist);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterPortal(t);
        UpdateWaterDragons(t);
        UpdateImpactSplashAndGround(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupCasterPortal()
    {
        _casterPortalMark = VfxPrimitives.CreateGroundMark(
            radius: 2.0f * _scale,
            palette: SapphireDragonPalette,
            patternType: 4,
            emission: 1.45f);
        _casterPortalMark.Position = Context.CasterPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_casterPortalMark);

        _casterPortalRing = VfxPrimitives.CreateShockRing(
            innerRadius: 0.35f * _scale,
            outerRadius: 0.85f * _scale,
            palette: FoamCrestPalette,
            emission: 1.55f);
        _casterPortalRing.Position = Context.CasterPos + Vector3.Up * (0.08f * _scale);
        AddChild(_casterPortalRing);
    }

    private void SetupWaterDragons()
    {
        for (int d = 0; d < DragonCount; d++)
        {
            MeshInstance3D bodyFront = VfxPrimitives.CreateDynamicRibbon(
                SapphireDragonPalette,
                emission: 1.65f,
                jitterAmp: 0.045f);
            VfxPrimitives.SetShaderParam(bodyFront, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(bodyFront, "scroll_speed", 4.8f);
            VfxPrimitives.SetShaderParam(bodyFront, "fade_ends", 0.02f);
            AddChild(bodyFront);

            MeshInstance3D bodyBack = VfxPrimitives.CreateDynamicRibbon(
                SapphireDragonPalette,
                emission: 1.65f,
                jitterAmp: 0.055f);
            VfxPrimitives.SetShaderParam(bodyBack, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(bodyBack, "scroll_speed", 5.2f);
            VfxPrimitives.SetShaderParam(bodyBack, "fade_ends", 0.08f);
            AddChild(bodyBack);

            MeshInstance3D foamRibbon = VfxPrimitives.CreateDynamicRibbon(
                FoamCrestPalette,
                emission: 1.45f,
                jitterAmp: 0.06f);
            VfxPrimitives.SetShaderParam(foamRibbon, "core_width", 0.24f);
            VfxPrimitives.SetShaderParam(foamRibbon, "scroll_speed", 6.2f);
            VfxPrimitives.SetShaderParam(foamRibbon, "fade_ends", 0.10f);
            AddChild(foamRibbon);

            // Sculpted crystalline dragon head at 1.5x readable scale
            Node3D headRoot = new();
            AddChild(headRoot);
            float headScale = 1.5f * _scale;
            Material headMat = VfxPrimitives.CreateCrystalMaterial(SapphireDragonPalette, alpha: 0.92f, emission: 1.55f);

            // Upper snout (+Z forward in local space; oriented via SafeLookingAt along tangent)
            MeshInstance3D upperSnout = new()
            {
                Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.20f * headScale, height: 0.72f * headScale, sides: 6),
                MaterialOverride = headMat,
                Position = new Vector3(0.0f, 0.05f * headScale, 0.0f),
                Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            headRoot.AddChild(upperSnout);

            // Lower jaw
            MeshInstance3D lowerJaw = new()
            {
                Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.14f * headScale, height: 0.52f * headScale, sides: 5),
                MaterialOverride = headMat,
                Position = new Vector3(0.0f, -0.07f * headScale, -0.04f * headScale),
                Rotation = new Vector3(Mathf.Pi * 0.5f + 0.26f, 0.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            headRoot.AddChild(lowerJaw);

            // Twin swept-back dragon horns
            for (int side = -1; side <= 1; side += 2)
            {
                MeshInstance3D horn = new()
                {
                    Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.075f * headScale, height: 0.62f * headScale, sides: 5),
                    MaterialOverride = headMat,
                    Position = new Vector3(side * 0.12f * headScale, 0.14f * headScale, -0.08f * headScale),
                    Rotation = new Vector3(-0.78f, side * 0.22f, side * -0.28f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                headRoot.AddChild(horn);

                // Glowing cyan eye orb
                StandardMaterial3D eyeMat = VfxPrimitives.CreateEmissiveMaterial(FoamCrestPalette.Core, 2.2f, additive: true, unshaded: true);
                MeshInstance3D eye = new()
                {
                    Mesh = new SphereMesh { Radius = 0.048f * headScale, Height = 0.096f * headScale, RadialSegments = 10, Rings = 6 },
                    MaterialOverride = eyeMat,
                    Position = new Vector3(side * 0.11f * headScale, 0.11f * headScale, 0.20f * headScale),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                headRoot.AddChild(eye);
            }

            // Twin glowing cyan whiskers
            MeshInstance3D leftWhisker = VfxPrimitives.CreateDynamicRibbon(FoamCrestPalette, emission: 1.65f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(leftWhisker, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(leftWhisker, "fade_ends", 0.08f);
            AddChild(leftWhisker);

            MeshInstance3D rightWhisker = VfxPrimitives.CreateDynamicRibbon(FoamCrestPalette, emission: 1.65f, jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(rightWhisker, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(rightWhisker, "fade_ends", 0.08f);
            AddChild(rightWhisker);

            // 6 dorsal water-fin crests along the dragon's spine
            MeshInstance3D[] fins = new MeshInstance3D[DorsalFinCount];
            for (int f = 0; f < DorsalFinCount; f++)
            {
                float finHeight = Mathf.Lerp(0.58f, 0.32f, f / (float)(DorsalFinCount - 1)) * _scale;
                MeshInstance3D fin = new()
                {
                    Mesh = VfxPrimitives.CreateCrystalSpikeMesh(radius: 0.10f * _scale, height: finHeight, sides: 4),
                    MaterialOverride = headMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(fin);
                fins[f] = fin;
            }

            _dragons[d] = new DragonRig(
                bodyFront,
                bodyBack,
                foamRibbon,
                headRoot,
                headMat,
                leftWhisker,
                rightWhisker,
                fins);
        }
    }

    private void SetupImpactSplashAndGround()
    {
        // Foaming turquoise splash spouts (tapered cylinders capped inside Y = 0..4.5)
        _splashSpoutOuter = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.48f * _scale,
            bottomRadius: 0.56f * _scale,
            height: 2.85f * _scale,
            palette: SapphireDragonPalette,
            emission: 1.60f,
            scroll: new Vector2(0.8f, -3.2f));
        _splashSpoutOuter.Position = Context.TargetPos + Vector3.Up * (1.42f * _scale);
        _splashSpoutOuter.Visible = false;
        VfxPrimitives.SetShaderParam(_splashSpoutOuter, "hollow_center", 0.65f);
        AddChild(_splashSpoutOuter);

        _splashSpoutInner = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.72f * _scale,
            bottomRadius: 0.28f * _scale,
            height: 3.35f * _scale,
            palette: FoamCrestPalette,
            emission: 1.75f,
            scroll: new Vector2(-0.6f, -4.4f));
        _splashSpoutInner.Position = Context.TargetPos + Vector3.Up * (1.68f * _scale);
        _splashSpoutInner.Visible = false;
        AddChild(_splashSpoutInner);

        for (int i = 0; i < SplashRingCount; i++)
        {
            VfxPalette pal = (i % 2 == 0) ? FoamCrestPalette : SapphireDragonPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.35f * _scale,
                outerRadius: 0.90f * _scale,
                palette: pal,
                emission: 1.55f);
            ring.Position = Context.TargetPos + Vector3.Up * ((0.10f + i * 0.05f) * _scale);
            ring.Visible = false;
            AddChild(ring);
            _splashRings[i] = ring;
        }

        // Mix-blended sea-spray mist puffs around impact base
        _mistPuffs.Clear();
        _mistPuffMats.Clear();
        for (int i = 0; i < 6; i++)
        {
            StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(SprayMistBody, SprayMistRim, alpha: 0.76f);
            MeshInstance3D puff = new()
            {
                Mesh = new SphereMesh { Radius = 0.52f * _scale, Height = 0.78f * _scale, RadialSegments = 16, Rings = 10 },
                MaterialOverride = puffMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);
            _mistPuffs.Add(puff);
            _mistPuffMats.Add(puffMat);
        }

        _targetWaterMark = VfxPrimitives.CreateGroundMark(
            radius: 2.9f * _scale,
            palette: SapphireDragonPalette,
            patternType: 4,
            emission: 1.45f);
        _targetWaterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _targetWaterMark.Visible = false;
        AddChild(_targetWaterMark);

        _aoeWaterMarks.Clear();
        _aoeSplashRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                radius: 1.25f * _scale,
                palette: SapphireDragonPalette,
                patternType: 4,
                emission: 1.25f);
            mark.Position = points[i] + new Vector3(0.0f, 0.04f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _aoeWaterMarks.Add(mark);

            MeshInstance3D aRing = VfxPrimitives.CreateShockRing(
                innerRadius: 0.25f * _scale,
                outerRadius: 0.60f * _scale,
                palette: FoamCrestPalette,
                emission: 1.35f);
            aRing.Position = points[i] + Vector3.Up * (0.08f * _scale);
            aRing.Visible = false;
            AddChild(aRing);
            _aoeSplashRings.Add(aRing);
        }
    }

    private void SetupParticlesAndLights()
    {
        _dropletTrail = VfxPrimitives.CreateContinuousParticles(
            count: 30,
            lifetime: 0.55f,
            speedMin: 1.0f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: FoamCrestPalette.Core,
            endColor: SapphireDragonPalette.Primary,
            gravity: new Vector3(0.0f, -4.5f, 0.0f),
            direction: Vector3.Up,
            spread: 145.0f,
            starSprite: false,
            additive: true);
        _dropletTrail.Position = _launchOrigin;
        AddChild(_dropletTrail);

        _casterLight = VfxPrimitives.CreateDynamicLight(
            SapphireDragonPalette.LightColor,
            energy: 2.8f,
            range: 5.5f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(
            FoamCrestPalette.LightColor,
            energy: 0.0f,
            range: 8.5f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateCasterPortal(float t)
    {
        if (_casterPortalMark is not null)
        {
            float span = VfxKit.Span(t, 0.0f, 1.05f, 0.20f);
            float pIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
            _casterPortalMark.Visible = span > 0.01f;
            _casterPortalMark.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.08f, pIn);
            VfxPrimitives.SetShaderParam(_casterPortalMark, "progress", pIn);
            VfxPrimitives.SetShaderParam(_casterPortalMark, "fade", span);
            VfxPrimitives.SetShaderParam(_casterPortalMark, "time_offset", t);
        }

        if (_casterPortalRing is not null)
        {
            if (t > 0.72f)
            {
                _casterPortalRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(t / 0.72f);
                float fade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, t / 0.72f);
                _casterPortalRing.Visible = true;
                _casterPortalRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.6f, u);
                if (_casterPortalRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(FoamCrestPalette.Primary.R, FoamCrestPalette.Primary.G, FoamCrestPalette.Primary.B, fade);
                    mat.EmissionEnergyMultiplier = 1.55f * fade;
                }
            }
        }
    }

    private void UpdateWaterDragons(float t)
    {
        float bodyVis = VfxKit.Span(t, 0.05f, 2.48f, 0.22f);
        float dissolve = VfxKit.SmoothStep(1.82f, 2.48f, t);
        float sinkOffset = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 1.85f) / 0.65f)) * 0.95f * _scale;

        for (int d = 0; d < DragonCount; d++)
        {
            DragonRig rig = _dragons[d];
            if (bodyVis <= 0.01f)
            {
                rig.BodyFront.Visible = false;
                rig.BodyBack.Visible = false;
                rig.FoamCrestRibbon.Visible = false;
                rig.HeadRoot.Visible = false;
                rig.LeftWhisker.Visible = false;
                rig.RightWhisker.Visible = false;
                for (int f = 0; f < DorsalFinCount; f++) rig.DorsalFins[f].Visible = false;
                continue;
            }

            float phaseShift = d * Mathf.Pi;
            // Sample spine from head (s=0) backward to tail (s=DragonSpineSamples-1)
            for (int s = 0; s < DragonSpineSamples; s++)
            {
                float backDelay = s * 0.022f;
                float ts = Mathf.Max(0.0f, t - backDelay);
                Vector3 pt = EvaluateDragonPath(ts, phaseShift, s * 0.25f) - Vector3.Up * sinkOffset;
                pt.Y = Mathf.Clamp(pt.Y, 0.14f, 3.85f * _scale);
                rig.SpinePoints[s] = pt;
            }

            for (int s = 0; s <= DragonMidSampleIndex; s++)
            {
                rig.FrontSegment[s] = rig.SpinePoints[s];
            }
            for (int s = DragonMidSampleIndex; s < DragonSpineSamples; s++)
            {
                rig.BackSegment[s - DragonMidSampleIndex] = rig.SpinePoints[s];
            }

            float taper = 1.0f - 0.65f * dissolve;
            rig.BodyFront.Visible = true;
            VfxPrimitives.UpdateRibbon(
                rig.BodyFront,
                rig.FrontSegment,
                widthStart: 0.55f * _scale * taper,
                widthEnd: 0.85f * _scale * taper);
            VfxPrimitives.SetShaderParam(rig.BodyFront, "alpha_scale", 0.94f * bodyVis);
            VfxPrimitives.SetShaderParam(rig.BodyFront, "time_offset", t);

            rig.BodyBack.Visible = true;
            VfxPrimitives.UpdateRibbon(
                rig.BodyBack,
                rig.BackSegment,
                widthStart: 0.85f * _scale * taper,
                widthEnd: 0.25f * _scale * taper);
            VfxPrimitives.SetShaderParam(rig.BodyBack, "alpha_scale", 0.94f * bodyVis);
            VfxPrimitives.SetShaderParam(rig.BodyBack, "time_offset", t);

            rig.FoamCrestRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(
                rig.FoamCrestRibbon,
                rig.SpinePoints,
                widthStart: 0.34f * _scale * taper,
                widthEnd: 0.12f * _scale * taper);
            VfxPrimitives.SetShaderParam(rig.FoamCrestRibbon, "alpha_scale", 0.78f * bodyVis);
            VfxPrimitives.SetShaderParam(rig.FoamCrestRibbon, "time_offset", t * 1.2f);

            // Head orientation along forward tangent (spine[0] - spine[1])
            Vector3 headPos = rig.SpinePoints[0];
            Vector3 headForward = (rig.SpinePoints[0] - rig.SpinePoints[1]).LengthSquared() > 1e-6f
                ? (rig.SpinePoints[0] - rig.SpinePoints[1]).Normalized()
                : _forward;

            // HeadRoot children point +Z forward; SafeLookingAt aligns -Z, so pass -headForward
            Basis headBasis = SafeLookingAt(-headForward);
            rig.HeadRoot.Visible = bodyVis > 0.05f;
            rig.HeadRoot.Position = headPos;
            rig.HeadRoot.Basis = headBasis;
            rig.HeadRoot.Scale = Vector3.One * (VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.22f)) * (1.0f - 0.55f * dissolve));

            if (rig.HeadCrystalMat is ShaderMaterial csm)
            {
                csm.SetShaderParameter("alpha_val", 0.92f * bodyVis);
                csm.SetShaderParameter("dissolve", dissolve);
            }

            // Twin glowing cyan whiskers trailing behind head
            Vector3 headRight = headBasis.X;
            Vector3 headUp = headBasis.Y;
            UpdateWhiskerRibbon(rig.LeftWhisker, rig.WhiskerPoints, headPos, headForward, headRight, headUp, -1.0f, t, bodyVis);
            UpdateWhiskerRibbon(rig.RightWhisker, rig.WhiskerPoints, headPos, headForward, headRight, headUp, 1.0f, t, bodyVis);

            // 6 dorsal water-fin crests along spine samples
            for (int f = 0; f < DorsalFinCount; f++)
            {
                int idx = 2 + f * 2;
                Vector3 finPos = rig.SpinePoints[idx];
                Vector3 prev = rig.SpinePoints[Math.Max(0, idx - 1)];
                Vector3 next = rig.SpinePoints[Math.Min(DragonSpineSamples - 1, idx + 1)];
                Vector3 tangent = (prev - next).LengthSquared() > 1e-6f
                    ? (prev - next).Normalized()
                    : headForward;

                // Orient fin +Y upward and swept backward along -tangent
                Vector3 finUp = (Vector3.Up * 0.85f - tangent * 0.52f).Normalized();
                Vector3 finRight = tangent.Cross(finUp);
                if (finRight.LengthSquared() < 1e-6f)
                {
                    finRight = _perp;
                }
                else
                {
                    finRight = finRight.Normalized();
                }
                Vector3 finBack = finRight.Cross(finUp).Normalized();

                MeshInstance3D fin = rig.DorsalFins[f];
                fin.Visible = bodyVis > 0.05f;
                fin.Position = finPos + Vector3.Up * (0.12f * _scale);
                fin.Basis = new Basis(finRight, finUp, finBack);
                fin.Scale = Vector3.One * (1.0f - 0.5f * dissolve);
            }
        }
    }

    private Vector3 EvaluateDragonPath(float t, float phaseShift, float waveLag)
    {
        // 0.0..1.05: launch out of caster water portal, helix dynamically up to Y = 3.6f, wrap into TargetPos at 1.05s
        // 1.05..1.85: stay coiled orbiting around TargetPos (peaking tightly at 1.05..1.45s!)
        // 1.85..2.55: widen & sink gently into water pool
        float impactAngle = phaseShift + Mathf.Tau * 2.15f - waveLag;
        float impactRadius = 1.05f * _scale;
        Vector3 impactRadial = new(Mathf.Cos(impactAngle) * impactRadius, 0.0f, Mathf.Sin(impactAngle) * impactRadius);
        float impactY = (0.85f + 0.42f * Mathf.Sin(impactAngle)) * _scale;

        if (t <= ImpactTime)
        {
            float u = VfxKit.Clamp01(t / ImpactTime);
            float pathU = VfxKit.EaseInOutSine(u);
            Vector3 basePos = _launchOrigin.Lerp(_targetCenter, pathU);

            float arcLift = Mathf.Sin(Mathf.Pi * pathU) * 2.85f * _scale;
            float helixRadius = Mathf.Sin(Mathf.Pi * pathU) * 0.90f * _scale + (1.0f - pathU) * 0.35f * _scale;
            float helixAngle = phaseShift + pathU * Mathf.Tau * 2.15f - waveLag;

            Vector3 flightOffset = _perp * (Mathf.Cos(helixAngle) * helixRadius)
                + Vector3.Up * (Mathf.Sin(helixAngle) * helixRadius * 0.55f);
            Vector3 flightPos = basePos + Vector3.Up * arcLift + flightOffset;

            Vector3 coilPos = Context.TargetPos + impactRadial + Vector3.Up * impactY;
            float coilBlend = VfxKit.SmoothStep(0.74f, 1.0f, u);
            return flightPos.Lerp(coilPos, coilBlend);
        }
        else
        {
            float postAge = t - ImpactTime;
            float expand = VfxKit.SmoothStep(1.45f, 2.50f, t);
            float coilRadius = Mathf.Lerp(1.05f, 2.10f, expand) * _scale;
            float orbitAngle = impactAngle + postAge * 4.8f;
            float coilHeight = (0.85f + 0.42f * Mathf.Sin(orbitAngle)) * Mathf.Lerp(1.0f, 0.55f, expand) * _scale;

            return Context.TargetPos
                + new Vector3(Mathf.Cos(orbitAngle) * coilRadius, Mathf.Max(0.25f, coilHeight), Mathf.Sin(orbitAngle) * coilRadius);
        }
    }

    private void UpdateWhiskerRibbon(
        MeshInstance3D whisker,
        Vector3[] buffer,
        Vector3 headPos,
        Vector3 headForward,
        Vector3 headRight,
        Vector3 headUp,
        float sideSign,
        float t,
        float alpha)
    {
        whisker.Visible = alpha > 0.05f;
        if (!whisker.Visible)
        {
            return;
        }

        Vector3 basePt = headPos + headForward * (0.28f * _scale) + headRight * (sideSign * 0.16f * _scale);
        for (int i = 0; i < buffer.Length; i++)
        {
            float u = i / (float)(buffer.Length - 1);
            float flutter = Mathf.Sin(t * 14.0f + u * 4.5f + sideSign) * 0.10f * u * _scale;
            buffer[i] = basePt
                - headForward * (u * 0.95f * _scale)
                + headRight * (sideSign * (0.22f + 0.25f * u) * _scale + flutter)
                + headUp * (Mathf.Sin(u * Mathf.Pi) * 0.18f * _scale);
        }

        VfxPrimitives.UpdateRibbon(whisker, buffer, widthStart: 0.07f * _scale, widthEnd: 0.015f * _scale);
        VfxPrimitives.SetShaderParam(whisker, "alpha_scale", 0.90f * alpha);
        VfxPrimitives.SetShaderParam(whisker, "time_offset", t);
    }

    private void UpdateImpactSplashAndGround(float t)
    {
        float age = t - ImpactTime;
        if (age < 0.0f)
        {
            if (_splashSpoutOuter is not null) _splashSpoutOuter.Visible = false;
            if (_splashSpoutInner is not null) _splashSpoutInner.Visible = false;
            if (_targetWaterMark is not null) _targetWaterMark.Visible = false;
            for (int i = 0; i < SplashRingCount; i++) _splashRings[i].Visible = false;
            for (int i = 0; i < _mistPuffs.Count; i++) _mistPuffs[i].Visible = false;
            for (int i = 0; i < _aoeWaterMarks.Count; i++) _aoeWaterMarks[i].Visible = false;
            for (int i = 0; i < _aoeSplashRings.Count; i++) _aoeSplashRings[i].Visible = false;
            return;
        }

        float spoutFade = 1.0f - VfxKit.SmoothStep(1.65f, 2.38f, t);
        float spoutRise = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.22f));
        float spoutDissolve = VfxKit.SmoothStep(1.55f, 2.35f, t);

        if (_splashSpoutOuter is not null)
        {
            _splashSpoutOuter.Visible = spoutFade > 0.01f;
            float rScale = Mathf.Lerp(0.65f, 1.15f, spoutRise);
            _splashSpoutOuter.Scale = new Vector3(rScale, spoutRise, rScale);
            _splashSpoutOuter.Position = Context.TargetPos + Vector3.Up * (1.42f * _scale * spoutRise);
            VfxPrimitives.SetShaderParam(_splashSpoutOuter, "alpha_scale", 0.78f * spoutFade);
            VfxPrimitives.SetShaderParam(_splashSpoutOuter, "dissolve", spoutDissolve);
            VfxPrimitives.SetShaderParam(_splashSpoutOuter, "time_offset", t);
        }

        if (_splashSpoutInner is not null)
        {
            _splashSpoutInner.Visible = spoutFade > 0.01f;
            float rScale = Mathf.Lerp(0.60f, 1.05f, spoutRise);
            _splashSpoutInner.Scale = new Vector3(rScale, spoutRise, rScale);
            _splashSpoutInner.Position = Context.TargetPos + Vector3.Up * (1.68f * _scale * spoutRise);
            VfxPrimitives.SetShaderParam(_splashSpoutInner, "alpha_scale", 0.85f * spoutFade);
            VfxPrimitives.SetShaderParam(_splashSpoutInner, "dissolve", spoutDissolve);
            VfxPrimitives.SetShaderParam(_splashSpoutInner, "time_offset", t);
        }

        // Mix-blended sea spray mist puffs billowing outward around base
        float mistVis = VfxKit.Span(t, ImpactTime, 2.35f, 0.25f);
        float mistSpread = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.65f));
        for (int i = 0; i < _mistPuffs.Count; i++)
        {
            MeshInstance3D puff = _mistPuffs[i];
            if (mistVis <= 0.01f)
            {
                puff.Visible = false;
                continue;
            }

            float angle = (i / (float)_mistPuffs.Count) * Mathf.Tau + 0.35f;
            float r = Mathf.Lerp(0.65f, 2.25f, mistSpread) * _scale;
            float h = Mathf.Lerp(0.35f, 0.95f, Mathf.Sin(mistSpread * Mathf.Pi * 0.75f)) * _scale;
            puff.Visible = true;
            puff.Position = Context.TargetPos + new Vector3(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r);
            puff.Scale = Vector3.One * Mathf.Lerp(0.65f, 1.45f, mistSpread);
            _mistPuffMats[i].AlbedoColor = new Color(SprayMistBody.R, SprayMistBody.G, SprayMistBody.B, 0.74f * mistVis);
            _mistPuffMats[i].EmissionEnergyMultiplier = 0.45f * mistVis;
        }

        // 3 expanding sea-foam shock rings
        for (int i = 0; i < SplashRingCount; i++)
        {
            float rAge = age - i * 0.12f;
            float rDur = 0.78f;
            MeshInstance3D ring = _splashRings[i];
            if (rAge < 0.0f || rAge > rDur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(rAge / rDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, rAge / rDur);
            ring.Visible = true;
            ring.Scale = Vector3.One * Mathf.Lerp(0.42f, 4.4f + i * 0.55f, u);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                Color c = (i % 2 == 0) ? FoamCrestPalette.Primary : SapphireDragonPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, fade);
                mat.EmissionEnergyMultiplier = 1.55f * fade;
            }
        }

        // Wide water ripple ground marks
        float gFade = 1.0f - VfxKit.SmoothStep(1.75f, 2.50f, t);
        float gIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.28f));
        if (_targetWaterMark is not null)
        {
            _targetWaterMark.Visible = gFade > 0.01f;
            _targetWaterMark.Scale = Vector3.One * Mathf.Lerp(0.55f, 1.12f, gIn);
            VfxPrimitives.SetShaderParam(_targetWaterMark, "progress", gIn);
            VfxPrimitives.SetShaderParam(_targetWaterMark, "fade", gFade);
            VfxPrimitives.SetShaderParam(_targetWaterMark, "time_offset", t);
        }

        for (int i = 0; i < _aoeWaterMarks.Count; i++)
        {
            MeshInstance3D mark = _aoeWaterMarks[i];
            mark.Visible = gFade > 0.01f;
            if (mark.Visible)
            {
                mark.Scale = Vector3.One * Mathf.Lerp(0.50f, 1.02f, gIn);
                VfxPrimitives.SetShaderParam(mark, "progress", gIn);
                VfxPrimitives.SetShaderParam(mark, "fade", gFade * 0.88f);
                VfxPrimitives.SetShaderParam(mark, "time_offset", t);
            }

            MeshInstance3D aRing = _aoeSplashRings[i];
            float aAge = age - 0.05f - (i % 3) * 0.05f;
            if (aAge < 0.0f || aAge > 0.62f)
            {
                aRing.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(aAge / 0.62f);
                float rFade = 1.0f - VfxKit.SmoothStep(0.28f, 1.0f, aAge / 0.62f);
                aRing.Visible = true;
                aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.2f, u);
                if (aRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(FoamCrestPalette.Primary.R, FoamCrestPalette.Primary.G, FoamCrestPalette.Primary.B, rFade);
                    mat.EmissionEnergyMultiplier = 1.35f * rFade;
                }
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_dropletTrail is not null)
        {
            _dropletTrail.Emitting = t >= 0.05f && t <= 1.85f;
            _dropletTrail.Position = _dragons[0].SpinePoints[0];
        }

        if (_casterLight is not null)
        {
            _casterLight.LightEnergy = 2.8f * VfxKit.Span(t, 0.0f, 1.05f, 0.25f);
        }

        if (_impactLight is not null)
        {
            float age = t - ImpactTime;
            _impactLight.LightEnergy = age >= 0.0f ? Mathf.Min(4.0f, 3.8f * VfxKit.Bell(age, 0.08f, 0.55f)) : 0.0f;
        }
    }

    private static Basis SafeLookingAt(Vector3 dir)
    {
        Vector3 n = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        return Basis.LookingAt(n, up);
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
