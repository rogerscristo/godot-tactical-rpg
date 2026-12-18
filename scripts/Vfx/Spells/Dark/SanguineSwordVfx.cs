using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for FFT Gaffgarion's Shadowblade / Night Sword (Sanguine Sword):
/// dark crimson-black greatsword wrapped in dark-red lightning hovering above TargetPos,
/// wide razor-sharp 220-degree horizontal and diagonal crimson-violet crescent slashes at 0.72s,
/// crimson splash sparks, and 4 ruby-magenta life-essence orbs trailing along BezierCubic ribbons
/// back into CasterPos, culminating in an emerald-crimson absorption pulse ring.
/// </summary>
[VfxSpell("sanguine_sword")]
public partial class SanguineSwordVfx : VfxBaseEffect
{
    private const int LightningStrandCount = 4;
    private const int LightningSamples = 14;
    private const int DrainOrbCount = 4;
    private const int DrainRibbonSamples = 16;

    private sealed class DrainOrbSpec
    {
        public required MeshInstance3D OrbMesh { get; init; }
        public required StandardMaterial3D OrbMat { get; init; }
        public required MeshInstance3D RibbonMesh { get; init; }
        public required Vector3 P0 { get; init; }
        public required Vector3 P1 { get; init; }
        public required Vector3 P2 { get; init; }
        public required Vector3 P3 { get; init; }
        public required float StartTime { get; init; }
        public required float EndTime { get; init; }
    }

    private readonly List<MeshInstance3D> _bladeLightning = new();
    private readonly List<DrainOrbSpec> _drainOrbs = new();
    private readonly Vector3[] _lightningBuffer = new Vector3[LightningSamples];
    private readonly Vector3[] _drainBuffer = new Vector3[DrainRibbonSamples];

    private float _scale;
    private Vector3 _attackDir;
    private Vector3 _perp;
    private float _baseYaw;
    private bool _absorbBurstTriggered;

    private VfxPalette _crimsonSlashPalette;
    private VfxPalette _darkLightningPalette;
    private VfxPalette _rubyDrainPalette;
    private VfxPalette _emeraldCrimsonPalette;

    private MeshInstance3D? _greatsword;
    private StandardMaterial3D? _swordMat;
    private MeshInstance3D? _swordScarletEdge;
    private StandardMaterial3D? _swordEdgeMat;
    private MeshInstance3D? _groundShadowMark;
    private MeshInstance3D? _slashHorizontal;
    private MeshInstance3D? _slashDiagonal;
    private MeshInstance3D? _slashImpactRing;

    private MeshInstance3D? _healPulseRing;
    private MeshInstance3D? _healPulseInnerRing;
    private MeshInstance3D? _casterAbsorbHalo;
    private OmniLight3D? _dynamicLight;
    private OmniLight3D? _casterLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.72f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _absorbBurstTriggered = false;

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        _attackDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_attackDir);
        _baseYaw = Mathf.Atan2(_attackDir.X, -_attackDir.Z);

        _crimsonSlashPalette = new VfxPalette(
            Core: new Color(1.00f, 0.84f, 0.92f, 1.0f),
            Primary: new Color(0.96f, 0.10f, 0.36f, 1.0f),
            Secondary: new Color(0.48f, 0.04f, 0.56f, 1.0f),
            DarkAccent: new Color(0.07f, 0.01f, 0.04f, 1.0f),
            LightColor: new Color(0.98f, 0.22f, 0.44f, 1.0f));

        _darkLightningPalette = new VfxPalette(
            Core: new Color(1.00f, 0.48f, 0.56f, 1.0f),
            Primary: new Color(0.78f, 0.05f, 0.20f, 1.0f),
            Secondary: new Color(0.24f, 0.01f, 0.10f, 1.0f),
            DarkAccent: new Color(0.06f, 0.01f, 0.02f, 1.0f),
            LightColor: new Color(0.88f, 0.12f, 0.28f, 1.0f));

        _rubyDrainPalette = new VfxPalette(
            Core: new Color(1.00f, 0.56f, 0.58f, 1.0f),
            Primary: new Color(0.90f, 0.06f, 0.20f, 1.0f),
            Secondary: new Color(0.42f, 0.02f, 0.12f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.96f, 0.16f, 0.28f, 1.0f));

        _emeraldCrimsonPalette = new VfxPalette(
            Core: new Color(0.86f, 1.00f, 0.88f, 1.0f),
            Primary: new Color(0.22f, 0.94f, 0.58f, 1.0f),
            Secondary: new Color(0.90f, 0.18f, 0.46f, 1.0f),
            DarkAccent: new Color(0.06f, 0.22f, 0.14f, 1.0f),
            LightColor: new Color(0.36f, 0.98f, 0.68f, 1.0f));

        // Deep arterial blood crimson ground pool beneath TargetPos (emission 1.2f, no pastel pink blowout)
        VfxPalette bloodGroundPalette = new(
            Core: new Color(0.58f, 0.03f, 0.08f, 1.0f),
            Primary: new Color(0.42f, 0.01f, 0.05f, 1.0f),
            Secondary: new Color(0.18f, 0.005f, 0.02f, 1.0f),
            DarkAccent: new Color(0.04f, 0.005f, 0.01f, 1.0f),
            LightColor: new Color(0.65f, 0.06f, 0.10f, 1.0f));
        _groundShadowMark = VfxPrimitives.CreateGroundMark(1.75f * _scale, bloodGroundPalette, patternType: 5, emission: 1.2f);
        _groundShadowMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        AddChild(_groundShadowMark);

        // Phase 1-2: Giant FFT Night Sword (3.2f x 0.72f) with dark crimson-black blade + vivid scarlet glowing edge
        _swordMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.06f, 0.01f, 0.02f, 1.0f),
            Metallic = 0.82f,
            Roughness = 0.22f,
            EmissionEnabled = true,
            Emission = new Color(0.45f, 0.02f, 0.06f, 1.0f),
            EmissionEnergyMultiplier = 1.05f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(3.2f, 0.72f);
        _greatsword = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = _swordMat,
            Position = Context.TargetPos + Vector3.Up * (4.6f * _scale),
            Scale = Vector3.One * _scale,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_greatsword);

        _swordEdgeMat = VfxPrimitives.CreateEmissiveMaterial(
            new Color(1.00f, 0.08f, 0.14f, 1.0f),
            2.8f,
            additive: true,
            unshaded: true);
        _swordEdgeMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _swordScarletEdge = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = _swordEdgeMat,
            Scale = new Vector3(1.10f, 1.015f, 0.55f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _greatsword.AddChild(_swordScarletEdge);

        // Dark-red lightning coils wrapping the hovering greatsword
        _bladeLightning.Clear();
        for (int i = 0; i < LightningStrandCount; i++)
        {
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(_darkLightningPalette, emission: 3.3f, jitterAmp: 0.18f);
            VfxPrimitives.SetShaderParam(bolt, "scroll_speed", 7.2f);
            VfxPrimitives.SetShaderParam(bolt, "core_width", 0.20f);
            AddChild(bolt);
            _bladeLightning.Add(bolt);
        }

        // Phase 2: Wide razor-sharp horizontal & diagonal crescent slash arcs (radius 1.65, 220 deg)
        _slashHorizontal = VfxPrimitives.CreateSlashArc(1.65f * _scale, 220.0f, 0.44f * _scale, _crimsonSlashPalette, emission: 3.5f);
        _slashHorizontal.Position = Context.TargetPos + Vector3.Up * (0.78f * _scale);
        _slashHorizontal.Rotation = new Vector3(Mathf.DegToRad(8.0f), _baseYaw, Mathf.DegToRad(-12.0f));
        _slashHorizontal.Visible = false;
        AddChild(_slashHorizontal);

        _slashDiagonal = VfxPrimitives.CreateSlashArc(1.65f * _scale, 220.0f, 0.38f * _scale, _crimsonSlashPalette, emission: 3.2f);
        _slashDiagonal.Position = Context.TargetPos + Vector3.Up * (0.92f * _scale);
        _slashDiagonal.Rotation = new Vector3(Mathf.DegToRad(-38.0f), _baseYaw + 0.42f, Mathf.DegToRad(32.0f));
        _slashDiagonal.Visible = false;
        AddChild(_slashDiagonal);

        _slashImpactRing = VfxPrimitives.CreateShockRing(0.40f * _scale, 0.85f * _scale, _crimsonSlashPalette, emission: 3.3f);
        _slashImpactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _slashImpactRing.Visible = false;
        AddChild(_slashImpactRing);

        // Phase 3: 4 ruby-magenta life-essence orbs + BezierCubic return ribbons + Caster absorption rings
        SetupLifeDrainOrbs();

        _healPulseRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.68f * _scale, _emeraldCrimsonPalette, emission: 3.1f);
        _healPulseRing.Position = Context.CasterPos + new Vector3(0.0f, 0.09f, 0.0f);
        _healPulseRing.Visible = false;
        AddChild(_healPulseRing);

        _healPulseInnerRing = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.46f * _scale, _rubyDrainPalette, emission: 2.8f);
        _healPulseInnerRing.Position = Context.CasterPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
        _healPulseInnerRing.Visible = false;
        AddChild(_healPulseInnerRing);

        _casterAbsorbHalo = VfxPrimitives.CreateEnergySphere(0.75f * _scale, _emeraldCrimsonPalette, emission: 2.4f, displaceAmp: 0.06f * _scale);
        _casterAbsorbHalo.Position = Context.CasterPos + Vector3.Up * (0.92f * _scale);
        _casterAbsorbHalo.Visible = false;
        AddChild(_casterAbsorbHalo);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_crimsonSlashPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.15f * _scale);
        AddChild(_dynamicLight);

        _casterLight = VfxPrimitives.CreateDynamicLight(_emeraldCrimsonPalette.LightColor, energy: 0.0f, range: 5.5f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_casterLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.25f, -1.8f);

        // Crimson splash sparks
        CpuParticles3D crimsonSparks = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.62f,
            speedMin: 2.4f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.21f * _scale,
            startColor: _crimsonSlashPalette.Core,
            endColor: _crimsonSlashPalette.Primary,
            gravity: new Vector3(0.0f, -4.8f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        crimsonSparks.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(crimsonSparks);

        // Dark blood-shadow droplets
        CpuParticles3D shadowBlood = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 0.72f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.44f * _scale,
            startColor: new Color(0.38f, 0.02f, 0.14f, 0.85f),
            endColor: new Color(0.10f, 0.01f, 0.06f, 0.0f),
            gravity: new Vector3(0.0f, -2.5f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(shadowBlood);
        shadowBlood.Position = Context.TargetPos + Vector3.Up * (0.72f * _scale);
        AddChild(shadowBlood);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_absorbBurstTriggered && t >= 1.46f)
        {
            _absorbBurstTriggered = true;
            SpawnCasterAbsorptionBurst();
        }

        UpdateGreatswordAndLightning(t);
        UpdateSlashArcs(t);
        UpdateLifeDrainReturn(t);
        UpdateCasterAbsorption(t);
        UpdateLights(t);
    }

    private void SetupLifeDrainOrbs()
    {
        _drainOrbs.Clear();
        Vector3 start = Context.TargetPos + Vector3.Up * (0.88f * _scale);
        Vector3 end = Context.CasterPos + Vector3.Up * (0.95f * _scale);
        bool sameSpot = Context.CasterPos.DistanceSquaredTo(Context.TargetPos) < 0.25f;
        float dist = sameSpot ? 2.8f * _scale : start.DistanceTo(end);

        for (int i = 0; i < DrainOrbCount; i++)
        {
            float sideSign = (i % 2 == 0) ? 1.0f : -1.0f;
            float tier = (i / 2 == 0) ? 1.0f : 1.55f;
            float lateralSpread = sideSign * (0.55f + 0.48f * tier) * _scale;
            float archHeight = (1.15f + 0.45f * tier + 0.15f * dist) * _scale;

            Vector3 p1;
            Vector3 p2;
            if (sameSpot)
            {
                Vector3 outDir = (_perp * sideSign - _attackDir * 0.85f).Normalized();
                p1 = start + outDir * (1.85f * _scale) + Vector3.Up * archHeight;
                p2 = end + (_perp * (-sideSign * 1.1f) - _attackDir * 1.35f) * _scale + Vector3.Up * (archHeight * 0.65f);
            }
            else
            {
                p1 = start.Lerp(end, 0.28f) + _perp * lateralSpread + Vector3.Up * archHeight;
                p2 = start.Lerp(end, 0.72f) + _perp * (lateralSpread * 0.55f) + Vector3.Up * (archHeight * 0.55f);
            }

            StandardMaterial3D orbMat = VfxPrimitives.CreateEmissiveMaterial(_rubyDrainPalette.Core, 3.4f, additive: true, unshaded: true);
            MeshInstance3D orbMesh = new()
            {
                Mesh = new SphereMesh
                {
                    Radius = 0.14f * _scale,
                    Height = 0.28f * _scale,
                    RadialSegments = 14,
                    Rings = 10
                },
                MaterialOverride = orbMat,
                Position = start,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(orbMesh);

            MeshInstance3D ribbonMesh = VfxPrimitives.CreateDynamicRibbon(_rubyDrainPalette, emission: 3.1f, jitterAmp: 0.06f);
            VfxPrimitives.SetShaderParam(ribbonMesh, "scroll_speed", 5.5f);
            ribbonMesh.Visible = false;
            AddChild(ribbonMesh);

            float delay = i * 0.075f;
            _drainOrbs.Add(new DrainOrbSpec
            {
                OrbMesh = orbMesh,
                OrbMat = orbMat,
                RibbonMesh = ribbonMesh,
                P0 = start,
                P1 = p1,
                P2 = p2,
                P3 = end,
                StartTime = (ImpactTime - 0.04f) + delay,
                EndTime = 1.48f + delay
            });
        }
    }

    private void UpdateGreatswordAndLightning(float t)
    {
        if (_groundShadowMark is not null)
        {
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.35f));
            float fade = 1.0f - VfxKit.SmoothStep(1.10f, 1.65f, t);
            _groundShadowMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundShadowMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_groundShadowMark, "fade", fade);
        }

        if (_greatsword is null || _swordMat is null || _swordEdgeMat is null)
        {
            return;
        }

        // Phase 1 (0..0.58): materialize vertically point-down above TargetPos and windup;
        // Impact (0.58..0.72): slam straight down to impale TargetPos;
        // Hold (0.72..1.30): remain impaled vertically into TargetPos, then dissolve cleanly (1.30..1.44).
        const float windupStart = 0.46f;
        const float plungeStart = 0.58f;
        const float dissolveStart = 1.28f;
        const float dissolveEnd = 1.44f;

        if (t > dissolveEnd)
        {
            _greatsword.Visible = false;
            for (int i = 0; i < _bladeLightning.Count; i++)
            {
                _bladeLightning[i].Visible = false;
            }
            return;
        }

        float emergeU = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));
        float dissolveU = VfxKit.SmoothStep(dissolveStart, dissolveEnd, t);
        float alpha = VfxKit.Clamp01(VfxKit.SmoothStep(0.0f, 0.12f, t) * (1.0f - dissolveU));

        float windupU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - windupStart) / (plungeStart - windupStart)));
        float plungeU = VfxKit.EaseInExpo(VfxKit.Clamp01((t - plungeStart) / (ImpactTime - plungeStart)));

        float hoverHeight = 4.60f + 0.60f * windupU;
        float impaledHeight = 2.75f; // tip (3.2m from hilt) buries 0.45m into TargetPos
        float curHeight = t < plungeStart
            ? hoverHeight + Mathf.Sin(t * 5.0f) * 0.06f * (1.0f - windupU)
            : Mathf.Lerp(hoverHeight, impaledHeight, plungeU);

        // Subtle shudder right on impale impact
        float shudder = t >= ImpactTime
            ? Mathf.Sin((t - ImpactTime) * 65.0f) * 0.035f * Mathf.Exp(-(t - ImpactTime) * 14.0f)
            : 0.0f;

        _greatsword.Visible = alpha > 0.01f;
        _greatsword.Position = Context.TargetPos + Vector3.Up * (curHeight * _scale) + _perp * (shudder * _scale);

        // Vertical point-down (180 deg around X) with slight dramatic cant while hovering, dead-vertical on impale
        float hoverSpin = t < plungeStart ? t * 1.1f * (1.0f - windupU) : 0.0f;
        float pitch = Mathf.Pi + Mathf.DegToRad(4.0f) * (1.0f - plungeU);
        float yaw = _baseYaw + hoverSpin;
        float roll = shudder * 0.8f;
        _greatsword.Rotation = new Vector3(pitch, yaw, roll);
        _greatsword.Scale = Vector3.One * (_scale * Mathf.Clamp(emergeU, 0.1f, 1.05f));

        float impactPulse = VfxKit.Bell(t - ImpactTime, 0.03f, 0.30f);
        _swordMat.AlbedoColor = new Color(0.06f, 0.01f, 0.02f, alpha);
        _swordMat.EmissionEnergyMultiplier = (1.05f + 0.95f * impactPulse) * alpha;
        _swordEdgeMat.AlbedoColor = new Color(1.00f, 0.08f, 0.14f, alpha);
        _swordEdgeMat.EmissionEnergyMultiplier = (2.8f + 1.4f * impactPulse) * alpha;

        // Update dark-red lightning coils around the 3.2m x 0.72m Night Sword
        Transform3D bladeXform = _greatsword.Transform;
        float boltAlpha = alpha * (1.0f - VfxKit.SmoothStep(0.95f, 1.24f, t));
        for (int b = 0; b < _bladeLightning.Count; b++)
        {
            MeshInstance3D bolt = _bladeLightning[b];
            if (boltAlpha <= 0.02f)
            {
                bolt.Visible = false;
                continue;
            }

            bolt.Visible = true;
            float phaseOffset = b * (Mathf.Tau / LightningStrandCount);
            float spinSpeed = (b % 2 == 0 ? 1.0f : -1.0f) * 9.5f;

            for (int s = 0; s < LightningSamples; s++)
            {
                float u = s / (float)(LightningSamples - 1);
                float yLocal = Mathf.Lerp(0.55f, 3.12f, u);
                float radiusLocal = Mathf.Lerp(0.54f, 0.12f, u);
                float theta = phaseOffset + u * Mathf.Tau * 2.1f + t * spinSpeed;
                float jag = (VfxKit.Flicker(t * 2.0f + s * 0.37f + b, 26.0f) - 0.5f) * 0.16f;

                Vector3 localPt = new(
                    Mathf.Cos(theta) * (radiusLocal + jag),
                    yLocal,
                    Mathf.Sin(theta) * (radiusLocal + jag));
                _lightningBuffer[s] = bladeXform * localPt;
            }

            VfxPrimitives.UpdateRibbon(bolt, _lightningBuffer, 0.065f * _scale, 0.026f * _scale);
            VfxPrimitives.SetShaderParam(bolt, "alpha_scale", boltAlpha);
        }
    }

    private void UpdateSlashArcs(float t)
    {
        // Horizontal crescent arc sweeps across ImpactTime = 0.72s (0.62..0.96)
        if (_slashHorizontal is not null)
        {
            if (t < 0.62f || t > 0.98f)
            {
                _slashHorizontal.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 0.62f) / 0.28f);
                float fade = 1.0f - VfxKit.SmoothStep(0.80f, 0.98f, t);
                _slashHorizontal.Visible = fade > 0.01f;
                _slashHorizontal.Scale = Vector3.One * Mathf.Lerp(0.92f, 1.12f, u);
                VfxPrimitives.SetShaderParam(_slashHorizontal, "progress", VfxKit.EaseOutCubic(u));
                VfxPrimitives.SetShaderParam(_slashHorizontal, "alpha_scale", fade);
            }
        }

        // Diagonal cross-cleave arc follows tightly (0.68..1.05)
        if (_slashDiagonal is not null)
        {
            if (t < 0.68f || t > 1.05f)
            {
                _slashDiagonal.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - 0.68f) / 0.28f);
                float fade = 1.0f - VfxKit.SmoothStep(0.86f, 1.05f, t);
                _slashDiagonal.Visible = fade > 0.01f;
                _slashDiagonal.Scale = Vector3.One * Mathf.Lerp(0.90f, 1.14f, u);
                VfxPrimitives.SetShaderParam(_slashDiagonal, "progress", VfxKit.EaseOutCubic(u));
                VfxPrimitives.SetShaderParam(_slashDiagonal, "alpha_scale", fade);
            }
        }

        if (_slashImpactRing is not null)
        {
            if (t < ImpactTime || t > 1.25f)
            {
                _slashImpactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.45f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.42f, 2.55f, VfxKit.EaseOutCubic(u));
                _slashImpactRing.Visible = u < 0.98f;
                _slashImpactRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_slashImpactRing, _crimsonSlashPalette.Core, alpha, 3.3f);
            }
        }
    }

    private void UpdateLifeDrainReturn(float t)
    {
        for (int i = 0; i < _drainOrbs.Count; i++)
        {
            DrainOrbSpec spec = _drainOrbs[i];
            if (t < spec.StartTime || t > spec.EndTime + 0.24f)
            {
                spec.OrbMesh.Visible = false;
                spec.RibbonMesh.Visible = false;
                continue;
            }

            float span = Mathf.Max(0.20f, spec.EndTime - spec.StartTime);
            float headU = VfxKit.Clamp01((t - spec.StartTime) / span);
            float easeHead = VfxKit.EaseInOutSine(headU);
            float tailU = VfxKit.Clamp01((t - (spec.StartTime + 0.16f)) / span);
            float easeTail = VfxKit.EaseInOutSine(tailU);

            // Orb visibility & arrival shrink at CasterPos
            float orbFade = VfxKit.Clamp01(headU / 0.12f) * (1.0f - VfxKit.SmoothStep(0.88f, 1.0f, headU));
            if (orbFade > 0.01f && t <= spec.EndTime)
            {
                Vector3 orbPos = VfxKit.BezierCubic(spec.P0, spec.P1, spec.P2, spec.P3, easeHead);
                spec.OrbMesh.Visible = true;
                spec.OrbMesh.Position = orbPos;
                spec.OrbMesh.Scale = Vector3.One * (0.85f + 0.35f * Mathf.Sin(t * 14.0f + i)) * orbFade;
                spec.OrbMat.AlbedoColor = new Color(_rubyDrainPalette.Core.R, _rubyDrainPalette.Core.G, _rubyDrainPalette.Core.B, orbFade);
                spec.OrbMat.EmissionEnergyMultiplier = 3.4f * orbFade;
            }
            else
            {
                spec.OrbMesh.Visible = false;
            }

            // Trailing BezierCubic ribbon flowing back into CasterPos
            float ribbonFade = 1.0f - VfxKit.SmoothStep(spec.EndTime, spec.EndTime + 0.22f, t);
            float segStart = Mathf.Max(0.0f, easeHead - 0.38f);
            float trailStart = Mathf.Max(segStart, easeTail);
            if (easeHead - trailStart < 0.02f || ribbonFade <= 0.01f)
            {
                spec.RibbonMesh.Visible = false;
                continue;
            }

            spec.RibbonMesh.Visible = true;
            for (int s = 0; s < DrainRibbonSamples; s++)
            {
                float frac = s / (float)(DrainRibbonSamples - 1);
                float u = Mathf.Lerp(trailStart, easeHead, frac);
                _drainBuffer[s] = VfxKit.BezierCubic(spec.P0, spec.P1, spec.P2, spec.P3, u);
            }

            VfxPrimitives.UpdateRibbon(spec.RibbonMesh, _drainBuffer, 0.03f * _scale, 0.16f * _scale);
            VfxPrimitives.SetShaderParam(spec.RibbonMesh, "alpha_scale", ribbonFade);
        }
    }

    private void UpdateCasterAbsorption(float t)
    {
        const float absorbStart = 1.42f;
        if (t < absorbStart)
        {
            if (_healPulseRing is not null) _healPulseRing.Visible = false;
            if (_healPulseInnerRing is not null) _healPulseInnerRing.Visible = false;
            if (_casterAbsorbHalo is not null) _casterAbsorbHalo.Visible = false;
            return;
        }

        float age = t - absorbStart;
        float pulseDuration = Duration - absorbStart;

        if (_healPulseRing is not null)
        {
            float u = VfxKit.Clamp01(age / (pulseDuration * 0.92f));
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.20f);
            float s = Mathf.Lerp(0.45f, 2.35f, VfxKit.EaseOutCubic(u));
            _healPulseRing.Visible = alpha > 0.01f;
            _healPulseRing.Position = Context.CasterPos + Vector3.Up * ((0.10f + 0.85f * u) * _scale);
            _healPulseRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_healPulseRing, _emeraldCrimsonPalette.Primary, alpha, 3.1f);
        }

        if (_healPulseInnerRing is not null)
        {
            float u = VfxKit.Clamp01((age - 0.08f) / (pulseDuration * 0.85f));
            float alpha = age >= 0.08f ? VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f) : 0.0f;
            float s = Mathf.Lerp(0.35f, 1.85f, VfxKit.EaseOutCubic(u));
            _healPulseInnerRing.Visible = age >= 0.08f && alpha > 0.01f;
            _healPulseInnerRing.Position = Context.CasterPos + Vector3.Up * ((0.25f + 1.15f * u) * _scale);
            _healPulseInnerRing.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(_healPulseInnerRing, _emeraldCrimsonPalette.Secondary, alpha, 2.8f);
        }

        if (_casterAbsorbHalo is not null)
        {
            float u = VfxKit.Clamp01(age / pulseDuration);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.26f);
            float s = Mathf.Lerp(0.65f, 1.28f, VfxKit.EaseOutCubic(u));
            _casterAbsorbHalo.Visible = alpha > 0.01f;
            _casterAbsorbHalo.Scale = Vector3.One * s;
            _casterAbsorbHalo.Rotation = new Vector3(0.0f, age * 2.5f, 0.0f);
            VfxPrimitives.SetShaderParam(_casterAbsorbHalo, "alpha_scale", alpha * 0.80f);
            VfxPrimitives.SetShaderParam(_casterAbsorbHalo, "dissolve", VfxKit.SmoothStep(0.45f, 1.0f, u) * 0.85f);
        }
    }

    private void SpawnCasterAbsorptionBurst()
    {
        CpuParticles3D healBurst = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.58f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: _emeraldCrimsonPalette.Core,
            endColor: _emeraldCrimsonPalette.Primary,
            gravity: new Vector3(0.0f, 2.4f, 0.0f),
            spread: 115.0f,
            starSprite: true,
            additive: true);
        healBurst.Position = Context.CasterPos + Vector3.Up * (0.75f * _scale);
        AddChild(healBurst);
    }

    private void UpdateLights(float t)
    {
        if (_dynamicLight is not null)
        {
            float summon = VfxKit.SmoothStep(0.0f, 0.45f, t) * 2.0f;
            float slashSpike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.26f) * 4.4f;
            float fade = 1.0f - VfxKit.SmoothStep(0.95f, 1.55f, t);
            _dynamicLight.LightEnergy = (summon + slashSpike) * fade;
        }

        if (_casterLight is not null)
        {
            float absorbGlow = VfxKit.Bell(t - 1.42f, 0.08f, 0.32f) * 3.4f;
            _casterLight.LightEnergy = absorbGlow * (1.0f - VfxKit.SmoothStep(1.85f, Duration, t));
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, VfxKit.Clamp01(alpha));
            std.EmissionEnergyMultiplier = baseEmission * VfxKit.Clamp01(alpha);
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
