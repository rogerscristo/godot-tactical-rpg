using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Dragon Ball — Vegito's Spirit Sword (Beam Blade) VFX:
/// a blinding golden-cyan ki spark ignites at the caster's hand and telescopes rapidly into a
/// colossal 4.5-meter translucent golden-amber energy greatsword blade, then sweeps violently
/// downward and forward straight through the target with a huge golden-white slash arc crescent,
/// cleaving a blazing golden fissure with exploding golden star-sparks before retracting and dissolving.
/// </summary>
[VfxSpell("spirit_sword")]
public partial class SpiritSwordVfx : VfxBaseEffect
{
    private const float TelescopeEnd = 0.45f;
    private const float SlashStart = 0.45f;
    private const float SlashEnd = 1.05f;
    private const float RetractStart = 1.45f;
    private const int TrailSamples = 16;
    private const int FissureSamples = 12;
    private const int MaxTileMarks = 5;

    private static readonly VfxPalette SpiritGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.72f, 1.0f),
        Primary: new Color(1.00f, 0.74f, 0.12f, 1.0f),
        Secondary: new Color(0.92f, 0.42f, 0.05f, 1.0f),
        DarkAccent: new Color(0.24f, 0.11f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.84f, 0.34f, 1.0f));

    private static readonly VfxPalette KiCyanSparkPalette = new(
        Core: new Color(0.95f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.40f, 0.92f, 1.00f, 1.0f),
        Secondary: new Color(0.14f, 0.54f, 0.96f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.32f, 1.0f),
        LightColor: new Color(0.62f, 0.95f, 1.00f, 1.0f));

    private readonly List<MeshInstance3D> _tileCracks = new();
    private readonly Vector3[] _tipTrailBuffer = new Vector3[TrailSamples];
    private readonly Vector3[] _fissureBuffer = new Vector3[FissureSamples];

    private float _scale;
    private Vector3 _handPos;
    private Vector3 _forwardDir;
    private Vector3 _rightDir;
    private Vector3 _cleaveStart;
    private Vector3 _cleaveEnd;
    private float _bladeLength;

    private Node3D? _swordPivot;
    private MeshInstance3D? _swordCoreMesh;
    private MeshInstance3D? _swordSheathMesh;
    private MeshInstance3D? _handKiSphere;
    private MeshInstance3D? _handCyanSpark;
    private MeshInstance3D? _handFocusRing;
    private MeshInstance3D? _slashArc;
    private MeshInstance3D? _tipTrailRibbon;
    private MeshInstance3D? _fissureRibbon;
    private MeshInstance3D? _impactShockRing;
    private CpuParticles3D? _bladeKiSparks;
    private OmniLight3D? _handLight;
    private OmniLight3D? _cleaveLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        ComputeGeometry();
        SetupHandAndBlade();
        SetupCleaveVisuals();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.50f, 0.35f, -3.0f);

        // Exploding golden star-sparks along the cleaved target point
        CpuParticles3D goldStars = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 9.6f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: SpiritGoldPalette.Core,
            endColor: SpiritGoldPalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 160.0f,
            starSprite: true,
            additive: true);
        goldStars.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(goldStars);

        // Cyan-gold ki flare sparks on cleave impact
        CpuParticles3D cyanSparks = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.56f,
            speedMin: 2.8f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: KiCyanSparkPalette.Core,
            endColor: KiCyanSparkPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 135.0f,
            starSprite: true,
            additive: true);
        cyanSparks.Position = Context.TargetPos + Vector3.Up * (0.55f * _scale);
        AddChild(cyanSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateHandSpark(t);
        UpdateSpiritBlade(t);
        UpdateSlashArcAndTrail(t);
        UpdateFissureAndTiles(t);
        UpdateParticlesAndLights(t);
    }

    private void ComputeGeometry()
    {
        Vector3 delta = Context.TargetPos - Context.CasterPos;
        Vector3 horiz = new(delta.X, 0.0f, delta.Z);

        _forwardDir = horiz.LengthSquared() > 1e-4f ? horiz.Normalized() : Vector3.Forward;
        _rightDir = new Vector3(-_forwardDir.Z, 0.0f, _forwardDir.X).Normalized();
        _handPos = Context.CasterPos + _forwardDir * (0.48f * _scale) + Vector3.Up * (0.92f * _scale);

        float targetDist = horiz.Length();
        _bladeLength = Mathf.Max(4.5f * _scale, targetDist + 1.35f * _scale);

        _cleaveStart = Context.CasterPos + _forwardDir * (0.75f * _scale) + new Vector3(0.0f, 0.08f, 0.0f);
        _cleaveEnd = Context.TargetPos + _forwardDir * (1.65f * _scale) + new Vector3(0.0f, 0.08f, 0.0f);
    }

    private void SetupHandAndBlade()
    {
        _handKiSphere = VfxPrimitives.CreateEnergySphere(
            0.20f * _scale,
            SpiritGoldPalette,
            emission: 1.85f,
            displaceAmp: 0.04f * _scale);
        _handKiSphere.Position = _handPos;
        AddChild(_handKiSphere);

        _handCyanSpark = VfxPrimitives.CreateEnergySphere(
            0.18f * _scale,
            KiCyanSparkPalette,
            emission: 1.75f,
            displaceAmp: 0.02f * _scale);
        _handCyanSpark.Position = _handPos;
        AddChild(_handCyanSpark);

        _handFocusRing = VfxPrimitives.CreateShockRing(
            0.32f * _scale,
            0.52f * _scale,
            KiCyanSparkPalette,
            emission: 1.65f);
        _handFocusRing.Position = _handPos;
        AddChild(_handFocusRing);

        // Guardless pure-ki tapered Vegito beam blade (+Y from hand=0 to tip=4.5)
        float meshScaleRatio = _bladeLength / (4.5f * _scale);
        ArrayMesh swordMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.22f * _scale, 4.5f * _scale, sides: 4);

        _swordPivot = new Node3D
        {
            Position = _handPos
        };
        AddChild(_swordPivot);

        Material coreMat = VfxPrimitives.CreateEnergyMaterial(
            SpiritGoldPalette,
            emission: 1.85f,
            noiseScale: 4.5f,
            scroll: new Vector2(0.0f, -2.8f),
            displaceAmp: 0.025f,
            fresnelPower: 2.0f);

        _swordCoreMesh = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = coreMat,
            Scale = new Vector3(0.88f, meshScaleRatio, 0.88f * 0.38f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _swordPivot.AddChild(_swordCoreMesh);

        Material sheathMat = VfxPrimitives.CreateEnergyMaterial(
            SpiritGoldPalette,
            emission: 1.45f,
            noiseScale: 3.4f,
            scroll: new Vector2(0.25f, -3.6f),
            displaceAmp: 0.045f,
            fresnelPower: 2.6f);
        if (sheathMat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("hollow_center", 0.65f);
            sm.SetShaderParameter("alpha_scale", 0.36f);
        }

        _swordSheathMesh = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = sheathMat,
            Scale = new Vector3(1.26f, meshScaleRatio * 1.03f, 1.26f * 0.38f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _swordPivot.AddChild(_swordSheathMesh);
    }

    private void SetupCleaveVisuals()
    {
        _slashArc = VfxPrimitives.CreateSlashArc(
            radius: 1.80f * _scale,
            arcAngleDeg: 115.0f,
            thickness: 0.70f * _scale,
            palette: SpiritGoldPalette,
            emission: 1.95f);
        _slashArc.Position = Context.TargetPos + Vector3.Up * (1.35f * _scale);
        _slashArc.Visible = false;
        AddChild(_slashArc);

        _tipTrailRibbon = VfxPrimitives.CreateDynamicRibbon(SpiritGoldPalette, emission: 1.80f, jitterAmp: 0.03f);
        VfxPrimitives.SetShaderParam(_tipTrailRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_tipTrailRibbon, "fade_ends", 0.10f);
        _tipTrailRibbon.Visible = false;
        AddChild(_tipTrailRibbon);

        _fissureRibbon = VfxPrimitives.CreateDynamicRibbon(SpiritGoldPalette, emission: 1.85f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_fissureRibbon, "core_width", 0.38f);
        VfxPrimitives.SetShaderParam(_fissureRibbon, "fade_ends", 0.06f);
        _fissureRibbon.Visible = false;
        AddChild(_fissureRibbon);

        _impactShockRing = VfxPrimitives.CreateShockRing(
            0.48f * _scale,
            0.96f * _scale,
            SpiritGoldPalette,
            emission: 1.80f);
        _impactShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _tileCracks.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxTileMarks);
        for (int i = 0; i < count; i++)
        {
            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(
                1.05f * _scale,
                SpiritGoldPalette,
                patternType: 2,
                emission: 1.20f);
            crack.Position = points[i] + new Vector3(0.0f, 0.048f, 0.0f);
            crack.Visible = false;
            AddChild(crack);
            _tileCracks.Add(crack);
        }
    }

    private void SetupParticlesAndLights()
    {
        _bladeKiSparks = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.42f,
            speedMin: 1.6f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: KiCyanSparkPalette.Core,
            endColor: SpiritGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.2f, 0.0f),
            direction: Vector3.Up,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _bladeKiSparks.Position = _handPos;
        AddChild(_bladeKiSparks);

        _handLight = VfxPrimitives.CreateDynamicLight(KiCyanSparkPalette.LightColor, energy: 0.0f, range: 6.5f * _scale);
        _handLight.Position = _handPos;
        AddChild(_handLight);

        _cleaveLight = VfxPrimitives.CreateDynamicLight(SpiritGoldPalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _cleaveLight.Position = Context.TargetPos + Vector3.Up * (1.2f * _scale);
        AddChild(_cleaveLight);
    }

    private Vector3 EvaluateBladeDirection(float t)
    {
        // Raised overhead-right during Phase 1 -> violently sweeps downward & forward through TargetPos at 0.85s -> follow-through
        float swingU;
        if (t <= SlashStart)
        {
            swingU = 0.0f;
        }
        else if (t <= SlashEnd)
        {
            float raw = (t - SlashStart) / (SlashEnd - SlashStart);
            // Accelerates sharply into ImpactTime (0.85s is raw=0.667) then settles into follow-through
            swingU = VfxKit.SmoothStep(0.0f, 1.0f, Mathf.Pow(raw, 1.35f));
        }
        else
        {
            swingU = 1.0f;
        }

        // Yaw sweeps from -42 deg (right) across center (0 at ImpactTime) to +40 deg (left)
        float yaw = Mathf.Lerp(Mathf.DegToRad(-42.0f), Mathf.DegToRad(40.0f), swingU);
        // Pitch sweeps from +66 deg (raised high) down through -14 deg (cleaving straight through TargetPos)
        float pitch = Mathf.Lerp(Mathf.DegToRad(66.0f), Mathf.DegToRad(-14.0f), swingU);

        Vector3 horizAim = (_forwardDir * Mathf.Cos(yaw) + _rightDir * Mathf.Sin(yaw)).Normalized();
        return (horizAim * Mathf.Cos(pitch) + Vector3.Up * Mathf.Sin(pitch)).Normalized();
    }

    private void UpdateHandSpark(float t)
    {
        float handFade = 1.0f - VfxKit.SmoothStep(RetractStart + 0.10f, Duration - 0.05f, t);
        float igniteBurst = 1.0f + 0.45f * VfxKit.Bell(t, 0.06f, 0.20f);

        if (_handKiSphere is not null)
        {
            _handKiSphere.Visible = handFade > 0.01f;
            _handKiSphere.Scale = Vector3.One * (0.85f * igniteBurst * handFade);
            _handKiSphere.Rotation = new Vector3(t * 2.4f, t * 3.2f, 0.0f);
            VfxPrimitives.SetShaderParam(_handKiSphere, "alpha_scale", handFade);
        }

        if (_handCyanSpark is not null)
        {
            float cyanFade = 1.0f - VfxKit.SmoothStep(0.30f, 0.72f, t);
            _handCyanSpark.Visible = cyanFade > 0.01f;
            _handCyanSpark.Scale = Vector3.One * (1.25f * VfxKit.Bell(t, 0.04f, 0.22f) + 0.35f * cyanFade);
            VfxPrimitives.SetShaderParam(_handCyanSpark, "alpha_scale", cyanFade);
        }

        if (_handFocusRing is not null)
        {
            float ringAge = t;
            float ringU = VfxKit.Clamp01(ringAge / 0.42f);
            float ringAlpha = (1.0f - VfxKit.SmoothStep(0.18f, 0.44f, ringAge));
            _handFocusRing.Visible = ringAlpha > 0.01f;
            _handFocusRing.Scale = Vector3.One * Mathf.Lerp(0.45f, 2.25f, VfxKit.EaseOutCubic(ringU));
            if (_handFocusRing.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(KiCyanSparkPalette.Primary.R, KiCyanSparkPalette.Primary.G, KiCyanSparkPalette.Primary.B, 0.85f * ringAlpha);
                mat.EmissionEnergyMultiplier = 1.65f * ringAlpha;
            }
        }
    }

    private void UpdateSpiritBlade(float t)
    {
        if (_swordPivot is null || _swordCoreMesh is null || _swordSheathMesh is null)
        {
            return;
        }

        // Telescope extension 0.05 -> 1.0 in Phase 1 (0.04s..0.45s); retract & dissolve in Phase 3 (1.45s..2.25s)
        float extendU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.04f) / (TelescopeEnd - 0.04f)));
        float retractU = VfxKit.Clamp01((t - RetractStart) / (Duration - RetractStart));
        float lengthFactor = Mathf.Max(0.02f, extendU * (1.0f - 0.88f * VfxKit.EaseInCubic(retractU)));
        float dissolve = VfxKit.SmoothStep(0.25f, 0.96f, retractU);
        float alpha = (1.0f - VfxKit.SmoothStep(0.45f, 1.0f, retractU)) * VfxKit.SmoothStep(0.01f, 0.08f, t);

        bool visible = alpha > 0.01f;
        _swordPivot.Visible = visible;
        if (!visible)
        {
            return;
        }

        Vector3 bladeDir = EvaluateBladeDirection(t);
        Vector3 bladeSide = bladeDir.Cross(Vector3.Up);
        if (bladeSide.LengthSquared() < 1e-4f)
        {
            bladeSide = _rightDir;
        }
        else
        {
            bladeSide = bladeSide.Normalized();
        }
        Vector3 bladeNormal = bladeSide.Cross(bladeDir).Normalized();

        _swordPivot.Basis = new Basis(bladeSide, bladeDir, bladeNormal);

        float meshScaleRatio = _bladeLength / (4.5f * _scale);
        float widthPulse = 1.0f + 0.14f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.18f);
        _swordCoreMesh.Scale = new Vector3(0.88f * widthPulse, meshScaleRatio * lengthFactor, 0.88f * 0.38f * widthPulse);
        _swordSheathMesh.Scale = new Vector3(1.26f * widthPulse, meshScaleRatio * 1.03f * lengthFactor, 1.26f * 0.38f * widthPulse);

        VfxPrimitives.SetShaderParam(_swordCoreMesh, "alpha_scale", 0.92f * alpha);
        VfxPrimitives.SetShaderParam(_swordCoreMesh, "dissolve", dissolve);
        VfxPrimitives.SetShaderParam(_swordCoreMesh, "emission_strength", 1.85f * alpha);

        VfxPrimitives.SetShaderParam(_swordSheathMesh, "alpha_scale", 0.36f * alpha);
        VfxPrimitives.SetShaderParam(_swordSheathMesh, "dissolve", dissolve);
        VfxPrimitives.SetShaderParam(_swordSheathMesh, "emission_strength", 1.45f * alpha);
    }

    private void UpdateSlashArcAndTrail(float t)
    {
        if (_slashArc is not null)
        {
            float arcU = VfxKit.Clamp01((t - 0.56f) / 0.58f);
            float arcFade = VfxKit.SmoothStep(0.54f, 0.66f, t) * (1.0f - VfxKit.SmoothStep(0.95f, 1.38f, t));
            _slashArc.Visible = arcFade > 0.01f;
            if (_slashArc.Visible)
            {
                // Orient crescent along the diagonal downward cleave plane with ribbon normal tilted 35 deg toward +Y to face the isometric camera cleanly
                Vector3 planeForward = (_forwardDir * 0.92f - Vector3.Up * 0.39f).Normalized();
                Vector3 planeRight = _rightDir;
                Vector3 planeUp = planeRight.Cross(planeForward).Normalized();
                Camera3D? cam = GetViewport()?.GetCamera3D();
                float camSide = cam is not null && (cam.GlobalPosition - _slashArc.GlobalPosition).Dot(planeRight) < 0.0f
                    ? 1.0f
                    : -1.0f;
                Basis roll = new(planeForward, camSide * Mathf.DegToRad(55.0f));
                _slashArc.Basis = roll * new Basis(planeRight, planeUp, -planeForward);
                _slashArc.Scale = Vector3.One * Mathf.Lerp(0.88f, 1.05f, arcU);

                VfxPrimitives.SetShaderParam(_slashArc, "progress", Mathf.Lerp(0.18f, 0.88f, arcU));
                VfxPrimitives.SetShaderParam(_slashArc, "alpha_scale", arcFade);
                VfxPrimitives.SetShaderParam(_slashArc, "emission_strength", 1.95f * arcFade);
            }
        }

        if (_tipTrailRibbon is not null)
        {
            float trailVis = VfxKit.Span(t, SlashStart + 0.04f, 1.34f, 0.16f);
            if (trailVis <= 0.01f)
            {
                _tipTrailRibbon.Visible = false;
            }
            else
            {
                _tipTrailRibbon.Visible = true;
                float trailWindow = 0.24f;
                for (int i = 0; i < TrailSamples; i++)
                {
                    float u = i / (float)(TrailSamples - 1);
                    float sampleT = Mathf.Max(SlashStart, t - (1.0f - u) * trailWindow);
                    Vector3 dir = EvaluateBladeDirection(sampleT);
                    _tipTrailBuffer[i] = _handPos + dir * (_bladeLength * 0.92f);
                }

                VfxPrimitives.UpdateRibbon(_tipTrailRibbon, _tipTrailBuffer, 0.06f * _scale, 0.42f * _scale);
                VfxPrimitives.SetShaderParam(_tipTrailRibbon, "alpha_scale", 0.88f * trailVis);
            }
        }
    }

    private void UpdateFissureAndTiles(float t)
    {
        if (_fissureRibbon is not null)
        {
            float fissureAge = t - (ImpactTime - 0.06f);
            float fissureFade = VfxKit.SmoothStep(0.0f, 0.14f, fissureAge) * (1.0f - VfxKit.SmoothStep(1.55f, Duration - 0.06f, t));
            if (fissureFade <= 0.01f)
            {
                _fissureRibbon.Visible = false;
            }
            else
            {
                _fissureRibbon.Visible = true;
                float grow = VfxKit.EaseOutCubic(VfxKit.Clamp01(fissureAge / 0.22f));
                Vector3 end = _cleaveStart.Lerp(_cleaveEnd, grow);
                for (int i = 0; i < FissureSamples; i++)
                {
                    float u = i / (float)(FissureSamples - 1);
                    float zig = Mathf.Sin(u * Mathf.Pi * 5.0f) * 0.10f * _scale * (1.0f - MathF.Abs(u - 0.5f) * 1.4f);
                    _fissureBuffer[i] = _cleaveStart.Lerp(end, u) + _rightDir * zig;
                }

                VfxPrimitives.UpdateRibbon(_fissureRibbon, _fissureBuffer, 0.22f * _scale, 0.34f * _scale);
                VfxPrimitives.SetShaderParam(_fissureRibbon, "alpha_scale", fissureFade);
            }
        }

        if (_impactShockRing is not null)
        {
            float age = t - ImpactTime;
            float ringDur = 0.65f;
            if (age <= 0.0f || age >= ringDur)
            {
                _impactShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(age / ringDur);
                float fade = 1.0f - VfxKit.SmoothStep(0.30f, 1.0f, u);
                float scale = Mathf.Lerp(0.55f, 3.6f, VfxKit.EaseOutCubic(u));
                _impactShockRing.Visible = true;
                _impactShockRing.Scale = new Vector3(scale, 1.0f, scale);
                if (_impactShockRing.MaterialOverride is StandardMaterial3D mat)
                {
                    mat.AlbedoColor = new Color(SpiritGoldPalette.Primary.R, SpiritGoldPalette.Primary.G, SpiritGoldPalette.Primary.B, 0.85f * fade);
                    mat.EmissionEnergyMultiplier = 1.80f * fade;
                }
            }
        }

        for (int i = 0; i < _tileCracks.Count; i++)
        {
            MeshInstance3D crack = _tileCracks[i];
            float age = t - (ImpactTime - 0.04f + i * 0.03f);
            if (age <= 0.0f || t >= Duration - 0.05f)
            {
                crack.Visible = false;
                continue;
            }

            float enter = VfxKit.SmoothStep(0.0f, 0.16f, age);
            float exit = 1.0f - VfxKit.SmoothStep(1.62f, Duration - 0.06f, t);
            float vis = enter * exit;
            crack.Visible = vis > 0.01f;
            if (crack.Visible)
            {
                VfxPrimitives.SetShaderParam(crack, "progress", enter);
                VfxPrimitives.SetShaderParam(crack, "fade", exit);
                VfxPrimitives.SetShaderParam(crack, "emission_strength", 1.20f * vis);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_bladeKiSparks is not null)
        {
            Vector3 tipDir = EvaluateBladeDirection(t);
            _bladeKiSparks.Position = _handPos + tipDir * (_bladeLength * 0.45f);
            _bladeKiSparks.Emitting = t <= RetractStart + 0.45f;
        }

        if (_handLight is not null)
        {
            float env = VfxKit.Span(t, 0.0f, Duration - 0.10f, 0.20f);
            _handLight.LightEnergy = 2.4f * env;
        }

        if (_cleaveLight is not null)
        {
            float cleaveEnv = VfxKit.Bell(t - ImpactTime, 0.06f, 0.46f);
            _cleaveLight.LightEnergy = 1.5f * cleaveEnv;
        }
    }
}
