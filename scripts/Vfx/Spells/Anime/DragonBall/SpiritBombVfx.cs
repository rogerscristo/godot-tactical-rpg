using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Dragon Ball Spirit Bomb (Genki Dama) VFX: 16 twinkling turquoise-white genki energy motes
/// with curved trail ribbons rise from across the tactical arena into a colossal translucent celestial
/// sphere above the caster, hurl downward along an imposing arc casting sweeping cyan light and concentric
/// wind rings, and erupt in a Supernova Genki Detonation with a blinding 4.4-unit hemisphere, light pillar,
/// triple shockwaves, cracked glowing crater, and star-spark rain.
/// </summary>
[VfxSpell("spirit_bomb")]
public partial class SpiritBombVfx : VfxBaseEffect
{
    private const float GatherEndTime = 1.15f;
    private const int MoteCount = 16;
    private const int MoteTrailSamples = 10;
    private const int DescentRingCount = 4;
    private const int SupernovaRingCount = 3;

    private static readonly VfxPalette GenkiCorePalette = new(
        Core: Colors.White,
        Primary: new Color(0.76f, 0.99f, 1.00f, 1.0f),
        Secondary: new Color(0.22f, 0.92f, 1.00f, 1.0f),
        DarkAccent: new Color(0.04f, 0.18f, 0.34f, 1.0f),
        LightColor: new Color(0.72f, 0.99f, 1.00f, 1.0f));

    private static readonly VfxPalette GenkiTurquoisePalette = new(
        Core: new Color(0.84f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.10f, 0.68f, 1.00f, 1.0f),
        Secondary: new Color(0.03f, 0.34f, 0.88f, 1.0f),
        DarkAccent: new Color(0.02f, 0.12f, 0.28f, 1.0f),
        LightColor: new Color(0.32f, 0.84f, 1.00f, 1.0f));

    private readonly struct GenkiMoteSpec
    {
        public readonly MeshInstance3D Orb;
        public readonly MeshInstance3D Trail;
        public readonly Vector3 StartPos;
        public readonly Vector3 ControlPos;
        public readonly float LaunchDelay;
        public readonly float TravelDuration;
        public readonly float PhaseOffset;

        public GenkiMoteSpec(
            MeshInstance3D orb,
            MeshInstance3D trail,
            Vector3 startPos,
            Vector3 controlPos,
            float launchDelay,
            float travelDuration,
            float phaseOffset)
        {
            Orb = orb;
            Trail = trail;
            StartPos = startPos;
            ControlPos = controlPos;
            LaunchDelay = launchDelay;
            TravelDuration = travelDuration;
            PhaseOffset = phaseOffset;
        }
    }

    private readonly List<GenkiMoteSpec> _motes = new();
    private readonly List<MeshInstance3D> _descentRings = new();
    private readonly List<MeshInstance3D> _supernovaRings = new();
    private readonly Vector3[] _trailBuffer = new Vector3[MoteTrailSamples];

    private float _scale = 1.0f;
    private Vector3 _gatherPos;
    private Vector3 _bombTargetPos;

    private MeshInstance3D? _bombOuterShell;
    private MeshInstance3D? _bombEnergyBody;
    private MeshInstance3D? _bombInnerCore;
    private MeshInstance3D? _supernovaDome;
    private MeshInstance3D? _supernovaInnerFlash;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _swirlGenkiMotes;
    private CpuParticles3D? _starSparkRain;
    private OmniLight3D? _bombLight;
    private OmniLight3D? _detonationLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 3.0f;
        ImpactTime = 1.75f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _gatherPos = Context.CasterPos + Vector3.Up * (4.8f * _scale);
        _bombTargetPos = Context.TargetPos + Vector3.Up * (1.1f * _scale);

        SetupGenkiMotes();
        SetupSpiritBombSphere();
        SetupDescentAndDetonation();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.60f, 0.50f, -3.6f);

        CpuParticles3D supernovaBurst = VfxPrimitives.CreateParticleBurst(
            count: 90,
            lifetime: 0.95f,
            speedMin: 3.8f * _scale,
            speedMax: 10.5f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: Colors.White,
            endColor: GenkiTurquoisePalette.Primary,
            gravity: new Vector3(0.0f, -2.0f * _scale, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        supernovaBurst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(supernovaBurst);

        CpuParticles3D turquoisePlasma = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.85f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.25f * _scale,
            scaleMax: 0.55f * _scale,
            startColor: GenkiTurquoisePalette.Primary,
            endColor: GenkiTurquoisePalette.Secondary,
            gravity: new Vector3(0.0f, 1.5f * _scale, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: true);
        turquoisePlasma.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(turquoisePlasma);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 14);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tilePop = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.65f,
                speedMin: 1.5f * _scale,
                speedMax: 4.5f * _scale,
                scaleMin: 0.09f * _scale,
                scaleMax: 0.22f * _scale,
                startColor: Colors.White,
                endColor: GenkiTurquoisePalette.Primary,
                gravity: new Vector3(0.0f, -1.6f * _scale, 0.0f),
                spread: 130.0f,
                starSprite: true,
                additive: true);
            tilePop.Position = points[i] + Vector3.Up * (0.30f * _scale);
            AddChild(tilePop);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGenkiMotes(t);
        UpdateSpiritBombSphere(t);
        UpdateDescentWindRings(t);
        UpdateSupernovaDetonation(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupGenkiMotes()
    {
        _motes.Clear();
        Vector3 arenaMid = Context.CasterPos.Lerp(Context.TargetPos, 0.45f);

        for (int i = 0; i < MoteCount; i++)
        {
            float angle = (i / (float)MoteCount) * Mathf.Tau + VfxKit.Hash(i, 11, 3) * 0.35f;
            float ringR = Mathf.Lerp(3.2f, 8.2f, VfxKit.Hash(i, 29, 7)) * _scale;
            float startY = Mathf.Lerp(0.18f, 0.95f, VfxKit.Hash(i, 41, 13)) * _scale;
            Vector3 startPos = arenaMid + new Vector3(Mathf.Cos(angle) * ringR, startY, Mathf.Sin(angle) * ringR);

            float swirlAngle = angle + 0.65f;
            Vector3 controlPos = _gatherPos + new Vector3(
                Mathf.Cos(swirlAngle) * (ringR * 0.55f),
                Mathf.Lerp(-1.2f, 1.4f, VfxKit.Hash(i, 59, 17)) * _scale,
                Mathf.Sin(swirlAngle) * (ringR * 0.55f));

            MeshInstance3D orb = VfxPrimitives.CreateEnergySphere(
                radius: 0.14f * _scale,
                palette: i % 2 == 0 ? GenkiCorePalette : GenkiTurquoisePalette,
                emission: 4.5f,
                displaceAmp: 0.02f);
            orb.Visible = false;
            AddChild(orb);

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(
                palette: GenkiTurquoisePalette,
                emission: 3.6f,
                jitterAmp: 0.03f);
            VfxPrimitives.SetShaderParam(trail, "scroll_speed", 5.5f);
            trail.Visible = false;
            AddChild(trail);

            float delay = (i / (float)MoteCount) * 0.42f;
            float travel = Mathf.Lerp(0.58f, 0.72f, VfxKit.Hash(i, 73, 23));
            _motes.Add(new GenkiMoteSpec(orb, trail, startPos, controlPos, delay, travel, angle));
        }
    }

    private void SetupSpiritBombSphere()
    {
        // Unit radius meshes scaled up to colossal 1.95f Spirit Bomb sphere
        _bombInnerCore = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: GenkiCorePalette,
            emission: 3.0f,
            displaceAmp: 0.03f);
        _bombInnerCore.Position = _gatherPos;
        AddChild(_bombInnerCore);

        _bombEnergyBody = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: GenkiTurquoisePalette,
            emission: 1.8f,
            displaceAmp: 0.07f);
        _bombEnergyBody.Position = _gatherPos;
        VfxPrimitives.SetShaderParam(_bombEnergyBody, "alpha_scale", 0.78f);
        VfxPrimitives.SetShaderParam(_bombEnergyBody, "fresnel_power", 1.8f);
        VfxPrimitives.SetShaderParam(_bombEnergyBody, "scroll_speed", new Vector2(1.4f, -2.2f));
        AddChild(_bombEnergyBody);

        _bombOuterShell = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: GenkiTurquoisePalette,
            emission: 1.55f,
            displaceAmp: 0.09f);
        _bombOuterShell.Position = _gatherPos;
        VfxPrimitives.SetShaderParam(_bombOuterShell, "hollow_center", 0.75f);
        VfxPrimitives.SetShaderParam(_bombOuterShell, "fresnel_power", 2.2f);
        VfxPrimitives.SetShaderParam(_bombOuterShell, "alpha_scale", 0.52f);
        VfxPrimitives.SetShaderParam(_bombOuterShell, "scroll_speed", new Vector2(-2.2f, 1.8f));
        AddChild(_bombOuterShell);
    }

    private void SetupDescentAndDetonation()
    {
        _descentRings.Clear();
        for (int i = 0; i < DescentRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.85f * _scale,
                outerRadius: 1.35f * _scale,
                palette: GenkiTurquoisePalette,
                emission: 3.5f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.12f + i * 0.12f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _descentRings.Add(ring);
        }

        // Sky-blue supernova shock dome kept compact so compressing Spirit Bomb dominates
        _supernovaDome = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: GenkiTurquoisePalette,
            emission: 1.8f,
            displaceAmp: 0.10f);
        _supernovaDome.Position = Context.TargetPos + Vector3.Up * (0.10f * _scale);
        _supernovaDome.Visible = false;
        AddChild(_supernovaDome);

        _supernovaInnerFlash = VfxPrimitives.CreateEnergySphere(
            radius: 1.0f,
            palette: GenkiCorePalette,
            emission: 2.4f,
            displaceAmp: 0.03f);
        _supernovaInnerFlash.Position = Context.TargetPos + Vector3.Up * (0.15f * _scale);
        _supernovaInnerFlash.Visible = false;
        AddChild(_supernovaInnerFlash);

        _supernovaRings.Clear();
        for (int i = 0; i < SupernovaRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                innerRadius: 0.55f * _scale,
                outerRadius: 0.92f * _scale,
                palette: i == 0 ? GenkiCorePalette : GenkiTurquoisePalette,
                emission: 2.6f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, (0.14f + i * 0.25f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _supernovaRings.Add(ring);
        }

        _craterMark = VfxPrimitives.CreateGroundMark(
            radius: 1.45f * _scale,
            palette: GenkiTurquoisePalette,
            patternType: 2,
            emission: 2.4f);
        _craterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.048f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);
    }

    private void SetupParticlesAndLights()
    {
        _swirlGenkiMotes = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.72f,
            speedMin: 0.6f * _scale,
            speedMax: 1.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: GenkiCorePalette.Core,
            endColor: GenkiTurquoisePalette.Primary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _swirlGenkiMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _swirlGenkiMotes.EmissionRingRadius = 2.35f * _scale;
        _swirlGenkiMotes.EmissionRingInnerRadius = 1.45f * _scale;
        _swirlGenkiMotes.EmissionRingHeight = 1.6f * _scale;
        _swirlGenkiMotes.TangentialAccelMin = 4.2f * _scale;
        _swirlGenkiMotes.TangentialAccelMax = 7.4f * _scale;
        _swirlGenkiMotes.RadialAccelMin = -2.2f * _scale;
        _swirlGenkiMotes.RadialAccelMax = -1.0f * _scale;
        _swirlGenkiMotes.Position = _gatherPos;
        _swirlGenkiMotes.Emitting = false;
        AddChild(_swirlGenkiMotes);
        _starSparkRain = VfxPrimitives.CreateContinuousParticles(
            count: 64,
            lifetime: 0.95f,
            speedMin: 1.0f * _scale,
            speedMax: 3.0f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: GenkiTurquoisePalette.Primary,
            gravity: new Vector3(0.0f, -2.4f * _scale, 0.0f),
            direction: Vector3.Down,
            spread: 140.0f,
            starSprite: true,
            additive: true);
        _starSparkRain.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _starSparkRain.EmissionBoxExtents = new Vector3(3.4f * _scale, 0.6f * _scale, 3.4f * _scale);
        _starSparkRain.Position = Context.TargetPos + Vector3.Up * (4.6f * _scale);
        _starSparkRain.Emitting = false;
        AddChild(_starSparkRain);

        _bombLight = VfxPrimitives.CreateDynamicLight(GenkiTurquoisePalette.LightColor, energy: 0.0f, range: 18.0f * _scale);
        _bombLight.Position = _gatherPos;
        AddChild(_bombLight);

        _detonationLight = VfxPrimitives.CreateDynamicLight(GenkiCorePalette.LightColor, energy: 0.0f, range: 20.0f * _scale);
        _detonationLight.Position = Context.TargetPos + Vector3.Up * (1.8f * _scale);
        AddChild(_detonationLight);
    }

    private void UpdateGenkiMotes(float t)
    {
        for (int i = 0; i < _motes.Count; i++)
        {
            GenkiMoteSpec m = _motes[i];
            float age = t - m.LaunchDelay;
            if (age <= 0.0f || age >= m.TravelDuration || t > GatherEndTime)
            {
                m.Orb.Visible = false;
                m.Trail.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / m.TravelDuration);
            float easeU = VfxKit.EaseInCubic(u) * 0.55f + u * 0.45f;
            float fade = VfxKit.SmoothStep(0.0f, 0.14f, u) * (1.0f - VfxKit.SmoothStep(0.86f, 1.0f, u));
            float twinkle = 0.72f + 0.42f * Mathf.Sin(t * 20.0f + m.PhaseOffset * 3.0f);

            Vector3 headPos = VfxKit.BezierQuad(m.StartPos, m.ControlPos, _gatherPos, easeU);
            m.Orb.Visible = fade > 0.02f;
            m.Orb.Position = headPos;
            m.Orb.Scale = Vector3.One * (twinkle * fade);
            VfxPrimitives.SetShaderParam(m.Orb, "alpha_scale", fade);

            float tailU = Mathf.Max(0.0f, easeU - 0.34f);
            for (int s = 0; s < MoteTrailSamples; s++)
            {
                float frac = s / (float)(MoteTrailSamples - 1);
                float sampleU = Mathf.Lerp(tailU, easeU, frac);
                _trailBuffer[s] = VfxKit.BezierQuad(m.StartPos, m.ControlPos, _gatherPos, sampleU);
            }

            m.Trail.Visible = fade > 0.02f && easeU - tailU > 0.02f;
            VfxPrimitives.UpdateRibbon(m.Trail, _trailBuffer, 0.03f * _scale * fade, 0.15f * _scale * fade);
            VfxPrimitives.SetShaderParam(m.Trail, "alpha_scale", fade * 0.90f);
        }
    }

    private void UpdateSpiritBombSphere(float t)
    {
        if (_bombInnerCore is null || _bombEnergyBody is null || _bombOuterShell is null)
        {
            return;
        }

        float compressEnd = ImpactTime + 0.65f;
        if (t >= compressEnd)
        {
            _bombInnerCore.Visible = false;
            _bombEnergyBody.Visible = false;
            _bombOuterShell.Visible = false;
            if (_swirlGenkiMotes is not null) _swirlGenkiMotes.Emitting = false;
            return;
        }

        Vector3 bombPos;
        float bombRadius;
        float energyBoost = 1.0f;
        float bombAlpha = 1.0f;

        if (t <= GatherEndTime)
        {
            float chargeU = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / GatherEndTime));
            bombRadius = Mathf.Lerp(0.18f, 1.95f, chargeU) * _scale;
            bombPos = _gatherPos;
            energyBoost = Mathf.Lerp(0.80f, 1.15f, chargeU);
        }
        else if (t <= ImpactTime)
        {
            float throwU = VfxKit.Clamp01((t - GatherEndTime) / (ImpactTime - GatherEndTime));
            float arcU = VfxKit.EaseInCubic(throwU) * 0.45f + throwU * 0.55f;
            bombPos = VfxKit.ArcPoint(_gatherPos, _bombTargetPos, 1.25f * _scale, arcU);
            bombRadius = 1.95f * _scale * (1.0f + 0.04f * throwU);
            energyBoost = 1.15f;
        }
        else
        {
            // Keep the colossal 1.95f Spirit Bomb visible and compressing onto target through ImpactTime + 0.65s
            float compressU = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
            bombPos = _bombTargetPos.Lerp(Context.TargetPos + Vector3.Up * (0.45f * _scale), VfxKit.EaseOutCubic(compressU));
            bombRadius = Mathf.Lerp(1.95f, 0.25f, VfxKit.EaseInCubic(compressU)) * _scale;
            bombAlpha = 1.0f - VfxKit.SmoothStep(0.55f, 1.0f, compressU);
            energyBoost = Mathf.Lerp(1.15f, 0.85f, compressU);
        }

        float pulse = 1.0f + 0.07f * Mathf.Sin(t * 22.0f);
        float shellPulse = 1.0f + 0.04f * Mathf.Cos(t * 17.0f);
        bool visible = bombRadius > 0.02f && bombAlpha > 0.01f;

        _bombInnerCore.Visible = visible;
        _bombInnerCore.Position = bombPos;
        _bombInnerCore.Scale = Vector3.One * (bombRadius * 0.55f * pulse);
        VfxPrimitives.SetShaderParam(_bombInnerCore, "emission_strength", 3.0f * energyBoost);
        VfxPrimitives.SetShaderParam(_bombInnerCore, "alpha_scale", bombAlpha);

        _bombEnergyBody.Visible = visible;
        _bombEnergyBody.Position = bombPos;
        _bombEnergyBody.Scale = Vector3.One * bombRadius;
        VfxPrimitives.SetShaderParam(_bombEnergyBody, "emission_strength", 1.8f * energyBoost);
        VfxPrimitives.SetShaderParam(_bombEnergyBody, "alpha_scale", 0.78f * bombAlpha);

        _bombOuterShell.Visible = visible;
        _bombOuterShell.Position = bombPos;
        _bombOuterShell.Scale = Vector3.One * (bombRadius * 1.10f * shellPulse);
        _bombOuterShell.Rotation = new Vector3(t * 0.6f, t * 1.15f, t * 0.35f);
        VfxPrimitives.SetShaderParam(_bombOuterShell, "emission_strength", 1.55f * energyBoost);
        VfxPrimitives.SetShaderParam(_bombOuterShell, "alpha_scale", 0.52f * bombAlpha);

        if (_swirlGenkiMotes is not null)
        {
            _swirlGenkiMotes.Position = bombPos;
            _swirlGenkiMotes.Emitting = t >= 0.25f && t <= ImpactTime + 0.45f;
        }
    }

    private void UpdateDescentWindRings(float t)
    {
        const float ringSpan = 0.45f;
        for (int i = 0; i < _descentRings.Count; i++)
        {
            MeshInstance3D ring = _descentRings[i];
            float start = GatherEndTime + 0.05f + i * 0.12f;
            float age = t - start;
            if (age <= 0.0f || age >= ringSpan)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / ringSpan);
            float expand = Mathf.Lerp(0.85f, 3.6f, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.88f;

            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(expand, 1.0f, expand);
            ApplyRingAlpha(ring, GenkiTurquoisePalette.Primary, alpha, 3.5f);
        }
    }

    private void UpdateSupernovaDetonation(float t)
    {
        if (t < ImpactTime)
        {
            if (_supernovaDome is not null) _supernovaDome.Visible = false;
            if (_supernovaInnerFlash is not null) _supernovaInnerFlash.Visible = false;
            if (_craterMark is not null) _craterMark.Visible = false;
            for (int i = 0; i < _supernovaRings.Count; i++)
            {
                _supernovaRings[i].Visible = false;
            }
            return;
        }

        float age = t - ImpactTime;

        if (_supernovaDome is not null && _supernovaInnerFlash is not null)
        {
            float swellU = VfxKit.Clamp01(age / 0.88f);
            float dissolve = VfxKit.SmoothStep(0.68f, 1.25f, age);
            float alpha = (1.0f - dissolve) * 0.48f;
            float radius = Mathf.Lerp(0.65f, 2.55f, VfxKit.EaseOutCubic(swellU)) * _scale;

            _supernovaDome.Visible = alpha > 0.01f;
            _supernovaDome.Scale = new Vector3(radius, radius * 0.72f, radius);
            VfxPrimitives.SetShaderParam(_supernovaDome, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_supernovaDome, "dissolve", dissolve * 0.90f);
            VfxPrimitives.SetShaderParam(_supernovaDome, "emission_strength", 1.8f * (1.0f - 0.5f * dissolve));

            float flashFade = 1.0f - VfxKit.SmoothStep(0.16f, 0.72f, age);
            _supernovaInnerFlash.Visible = flashFade > 0.01f;
            _supernovaInnerFlash.Scale = new Vector3(radius * 0.52f, radius * 0.45f, radius * 0.52f);
            VfxPrimitives.SetShaderParam(_supernovaInnerFlash, "alpha_scale", flashFade * 0.55f);
            VfxPrimitives.SetShaderParam(_supernovaInnerFlash, "emission_strength", 2.4f * flashFade);
        }

        for (int i = 0; i < _supernovaRings.Count; i++)
        {
            MeshInstance3D ring = _supernovaRings[i];
            float rAge = age - i * 0.11f;
            const float rSpan = 0.88f;
            if (rAge <= 0.0f || rAge >= rSpan)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(rAge / rSpan);
            float expand = Mathf.Lerp(0.65f, 3.8f - i * 0.45f, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            Color tint = i == 0 ? GenkiCorePalette.Core : GenkiTurquoisePalette.Primary;

            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(expand, 1.0f, expand);
            ApplyRingAlpha(ring, tint, alpha, 2.6f);
        }

        if (_craterMark is not null)
        {
            float prog = VfxKit.Clamp01(age / 0.24f);
            float fade = 1.0f - VfxKit.SmoothStep(2.35f, Duration, t);
            _craterMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_craterMark, "progress", prog);
            VfxPrimitives.SetShaderParam(_craterMark, "fade", fade);
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_starSparkRain is not null)
        {
            _starSparkRain.Emitting = t >= ImpactTime + 0.05f && t < 2.82f;
        }

        if (_bombLight is not null)
        {
            if (t <= GatherEndTime)
            {
                float chargeU = VfxKit.Clamp01(t / GatherEndTime);
                _bombLight.Position = _gatherPos;
                _bombLight.LightEnergy = Mathf.Lerp(1.2f, 6.2f, chargeU);
            }
            else if (t < ImpactTime)
            {
                float throwU = VfxKit.Clamp01((t - GatherEndTime) / (ImpactTime - GatherEndTime));
                float arcU = VfxKit.EaseInCubic(throwU) * 0.45f + throwU * 0.55f;
                _bombLight.Position = VfxKit.ArcPoint(_gatherPos, _bombTargetPos, 1.25f * _scale, arcU);
                _bombLight.LightEnergy = 7.4f + 1.2f * VfxKit.Flicker(t, 20.0f);
            }
            else
            {
                _bombLight.LightEnergy = 0.0f;
            }
        }

        if (_detonationLight is not null)
        {
            if (t < ImpactTime)
            {
                _detonationLight.LightEnergy = 0.0f;
            }
            else
            {
                float spike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.62f) * 13.5f;
                float fade = 1.0f - VfxKit.SmoothStep(2.30f, Duration, t);
                _detonationLight.LightEnergy = spike * fade;
            }
        }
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
