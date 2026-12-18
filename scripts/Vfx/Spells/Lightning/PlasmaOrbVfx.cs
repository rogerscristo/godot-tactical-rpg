using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Traveling ball-lightning and electromagnetic pulse detonation VFX.
/// Condenses a high-voltage plasma sphere with twin rotating halo rings at the caster, glides
/// toward the target while firing 3 ground-tether lightning arcs at 24 Hz, then detonates in
/// an expanding EMP sphere flash, twin perpendicular shock rings, and heavy spark shower.
/// </summary>
[VfxSpell("plasma_orb")]
public partial class PlasmaOrbVfx : VfxBaseEffect
{
    private const int TetherCount = 3;
    private const int TetherPoints = 11;
    private const int EmpBoltCount = 6;
    private const int EmpBoltPoints = 13;
    private const int MaxSecondaryRings = 10;

    private static readonly VfxPalette PlasmaPalette = new(
        Core: new Color(0.98f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.32f, 0.86f, 1.00f, 1.0f),
        Secondary: new Color(0.44f, 0.34f, 1.00f, 1.0f),
        DarkAccent: new Color(0.08f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.62f, 0.88f, 1.00f, 1.0f));

    private readonly Vector3[] _tetherBuffer = new Vector3[TetherPoints];
    private readonly Vector3[] _empBoltBuffer = new Vector3[EmpBoltPoints];
    private readonly List<MeshInstance3D> _tetherRibbons = new();
    private readonly List<MeshInstance3D> _empBolts = new();
    private readonly List<MeshInstance3D> _secondaryRings = new();

    private Vector3 _startPos;
    private Vector3 _endPos;
    private float _scale;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _plasmaSphere;
    private MeshInstance3D? _haloRingA;
    private MeshInstance3D? _haloRingB;
    private MeshInstance3D? _empFlashSphere;
    private MeshInstance3D? _empCoreSphere;
    private MeshInstance3D? _empRingHoriz;
    private MeshInstance3D? _empRingVert;
    private MeshInstance3D? _scorchMark;
    private OmniLight3D? _orbLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.82f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _startPos = Context.CasterPos + Vector3.Up * 1.0f;
        _endPos = Context.TargetPos + Vector3.Up * 0.9f;

        _tetherRibbons.Clear();
        _empBolts.Clear();
        _secondaryRings.Clear();

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.65f * _scale, PlasmaPalette, starPoints: 4, spinSpeed: 2.0f, emission: 2.4f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // Phase 1 & 2: Traveling ball lightning + twin rotating electric halo rings
        _plasmaSphere = VfxPrimitives.CreateEnergySphere(0.52f * _scale, PlasmaPalette, emission: 2.3f, displaceAmp: 0.09f);
        _plasmaSphere.Position = _startPos;
        VfxPrimitives.SetShaderParam(_plasmaSphere, "scroll_speed", new Vector2(1.4f, -2.2f));
        AddChild(_plasmaSphere);

        _haloRingA = VfxPrimitives.CreateShockRing(0.58f * _scale, 0.70f * _scale, PlasmaPalette, emission: 3.2f);
        _haloRingA.Position = _startPos;
        AddChild(_haloRingA);

        _haloRingB = VfxPrimitives.CreateShockRing(0.62f * _scale, 0.74f * _scale, PlasmaPalette, emission: 3.0f);
        _haloRingB.Position = _startPos;
        AddChild(_haloRingB);

        // 3 ground-tether lightning arcs
        for (int i = 0; i < TetherCount; i++)
        {
            MeshInstance3D tether = VfxPrimitives.CreateDynamicRibbon(PlasmaPalette, emission: 4.2f, jitterAmp: 0.025f);
            LightningBoltBuilder.ConfigureBoltRibbon(tether, coreWidth: 0.34f, fadeEnds: 0.03f);
            tether.Visible = false;
            AddChild(tether);
            _tetherRibbons.Add(tether);
        }

        // Phase 3: EMP detonation flash spheres + 6 radial discharge bolts + twin perpendicular shock rings + scorch
        _empFlashSphere = VfxPrimitives.CreateEnergySphere(1.0f, PlasmaPalette, emission: 2.8f, displaceAmp: 0.06f);
        _empFlashSphere.Position = _endPos;
        _empFlashSphere.Visible = false;
        AddChild(_empFlashSphere);

        _empCoreSphere = VfxPrimitives.CreateEnergySphere(0.48f, PlasmaPalette, emission: 2.3f, displaceAmp: 0.03f);
        _empCoreSphere.Position = _endPos;
        _empCoreSphere.Visible = false;
        AddChild(_empCoreSphere);

        for (int i = 0; i < EmpBoltCount; i++)
        {
            MeshInstance3D bolt = VfxPrimitives.CreateDynamicRibbon(PlasmaPalette, emission: 4.4f, jitterAmp: 0.03f);
            LightningBoltBuilder.ConfigureBoltRibbon(bolt, coreWidth: 0.30f, fadeEnds: 0.03f);
            bolt.Visible = false;
            AddChild(bolt);
            _empBolts.Add(bolt);
        }

        _empRingHoriz = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.54f * _scale, PlasmaPalette, emission: 4.0f);
        _empRingHoriz.Position = _endPos;
        _empRingHoriz.Visible = false;
        AddChild(_empRingHoriz);

        _empRingVert = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.52f * _scale, PlasmaPalette, emission: 3.8f);
        _empRingVert.Position = _endPos;
        _empRingVert.Visible = false;
        AddChild(_empRingVert);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int extraCount = Mathf.Min(impactPoints.Count, MaxSecondaryRings);
        for (int i = 0; i < extraCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D secRing = VfxPrimitives.CreateShockRing(0.20f * _scale, 0.36f * _scale, PlasmaPalette, emission: 2.8f);
            secRing.Position = pt + new Vector3(0.0f, 0.06f, 0.0f);
            secRing.Visible = false;
            AddChild(secRing);
            _secondaryRings.Add(secRing);
        }

        _scorchMark = VfxPrimitives.CreateGroundMark(1.45f * _scale, Palette, patternType: 0, emission: 2.4f);
        _scorchMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _scorchMark.Visible = false;
        AddChild(_scorchMark);

        _orbLight = VfxPrimitives.CreateDynamicLight(PlasmaPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _orbLight.Position = _startPos;
        AddChild(_orbLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.35f, 0.28f, -1.8f);

        CpuParticles3D empShower = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.65f,
            speedMin: 2.8f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: PlasmaPalette.Core,
            endColor: PlasmaPalette.Secondary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        empShower.Position = _endPos;
        AddChild(empShower);
    }

    protected override void OnUpdate(float t, float dt)
    {
        int frame = LightningBoltBuilder.QuantizeFrame(t);

        UpdateCasterSeal(t);
        if (t < ImpactTime)
        {
            UpdateFlightAndTethers(t, frame);
            HideEmpDetonation();
        }
        else
        {
            HideTravelingOrb();
            UpdateEmpDetonation(t, frame);
        }
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.20f));
        float fade = 1.0f - VfxKit.SmoothStep(0.32f, 0.62f, t);
        float prog = VfxKit.Clamp01(t / 0.20f) * fade;
        _casterSeal.Visible = prog > 0.01f;
        _casterSeal.Scale = Vector3.One * open;
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.4f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", prog);
    }

    private void UpdateFlightAndTethers(float t, int frame)
    {
        float condense = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.30f));
        float flightU = t <= 0.30f ? 0.0f : VfxKit.Clamp01((t - 0.30f) / (ImpactTime - 0.30f));
        Vector3 basePos = _startPos.Lerp(_endPos, flightU);
        float bob = t > 0.30f ? Mathf.Sin(t * 16.0f) * 0.07f * Mathf.Sin(Mathf.Pi * flightU) : 0.0f;
        Vector3 orbPos = basePos + Vector3.Up * bob;

        if (_plasmaSphere is not null)
        {
            _plasmaSphere.Visible = true;
            _plasmaSphere.Position = orbPos;
            float pulse = 0.94f + 0.14f * Mathf.Sin(t * 28.0f);
            _plasmaSphere.Scale = Vector3.One * condense * pulse;
            VfxPrimitives.SetShaderParam(_plasmaSphere, "alpha_scale", 1.0f);
            VfxPrimitives.SetShaderParam(_plasmaSphere, "dissolve", 0.0f);
        }

        if (_haloRingA is not null)
        {
            _haloRingA.Visible = true;
            _haloRingA.Position = orbPos;
            _haloRingA.Scale = Vector3.One * condense;
            _haloRingA.Rotation = new Vector3(0.45f + t * 5.2f, t * 7.5f, 0.25f);
            LightningBoltBuilder.SetRingColor(_haloRingA, PlasmaPalette.Primary, 0.95f * condense);
        }

        if (_haloRingB is not null)
        {
            _haloRingB.Visible = true;
            _haloRingB.Position = orbPos;
            _haloRingB.Scale = Vector3.One * condense;
            _haloRingB.Rotation = new Vector3(-0.55f - t * 4.4f, -t * 6.3f, 1.15f);
            LightningBoltBuilder.SetRingColor(_haloRingB, PlasmaPalette.Secondary, 0.90f * condense);
        }

        // Phase 2 (0.30 - 1.10s): 3 dynamic ground-tether lightning arcs at 24 Hz
        bool tethersActive = t >= 0.30f;
        float groundY = Mathf.Lerp(Context.CasterPos.Y, Context.TargetPos.Y, flightU);
        float tetherEnvelope = tethersActive ? VfxKit.SmoothStep(0.30f, 0.38f, t) : 0.0f;

        for (int i = 0; i < _tetherRibbons.Count; i++)
        {
            MeshInstance3D tether = _tetherRibbons[i];
            if (!tethersActive)
            {
                tether.Visible = false;
                continue;
            }

            tether.Visible = true;
            int anchorStep = frame / 2;
            float angle = i * (Mathf.Tau / TetherCount) + VfxKit.Hash(anchorStep, i, 37) * 1.4f + t * 2.2f;
            float rad = (0.45f + 0.65f * VfxKit.Hash(anchorStep, i, 91)) * _scale;
            Vector3 groundHit = new Vector3(
                orbPos.X + Mathf.Cos(angle) * rad,
                groundY + 0.04f,
                orbPos.Z + Mathf.Sin(angle) * rad);

            LightningBoltBuilder.FillBoltPoints(_tetherBuffer, orbPos, groundHit, 0.24f * _scale, frame, 1200 + i * 53);
            float w = 0.30f * _scale * tetherEnvelope;
            VfxPrimitives.UpdateRibbon(tether, _tetherBuffer, w, w * 0.45f);
            LightningBoltBuilder.SetRibbonIntensity(tether, tetherEnvelope, 4.2f);
        }

        if (_orbLight is not null)
        {
            float flicker = 0.80f + 0.20f * VfxKit.Hash(frame, 3, 67);
            _orbLight.Position = orbPos;
            _orbLight.LightEnergy = Mathf.Lerp(1.8f, 3.8f, Mathf.Max(condense * 0.5f, flightU)) * flicker;
        }
    }

    private void UpdateEmpDetonation(float t, int frame)
    {
        float age = t - ImpactTime;
        float span = Mathf.Max(0.1f, Duration - ImpactTime);

        // Bright spherical plasma flash expands (0.3 -> 2.4f) then dissolves cleanly
        float expandU = VfxKit.Clamp01(age / 0.48f);
        float empRadiusScale = Mathf.Lerp(0.3f, 2.4f, VfxKit.EaseOutCubic(expandU)) * _scale;
        float sphereFade = 1.0f - VfxKit.SmoothStep(0.16f, 0.72f, age);

        if (_empFlashSphere is not null)
        {
            _empFlashSphere.Visible = sphereFade > 0.01f;
            _empFlashSphere.Scale = Vector3.One * empRadiusScale;
            VfxPrimitives.SetShaderParam(_empFlashSphere, "alpha_scale", sphereFade * 0.92f);
            VfxPrimitives.SetShaderParam(_empFlashSphere, "dissolve", VfxKit.SmoothStep(0.22f, 0.72f, age));
        }

        if (_empCoreSphere is not null)
        {
            float coreFade = 1.0f - VfxKit.SmoothStep(0.05f, 0.36f, age);
            _empCoreSphere.Visible = coreFade > 0.01f;
            _empCoreSphere.Scale = Vector3.One * Mathf.Lerp(0.45f, 2.2f, VfxKit.EaseOutQuad(VfxKit.Clamp01(age / 0.28f))) * _scale;
            VfxPrimitives.SetShaderParam(_empCoreSphere, "alpha_scale", coreFade);
            VfxPrimitives.SetShaderParam(_empCoreSphere, "dissolve", 1.0f - coreFade);
        }

        // Twin perpendicular shock rings race outward
        float ringU = VfxKit.Clamp01(age / 0.68f);
        float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
        float ringScale = Mathf.Lerp(0.45f, 4.4f * _scale, VfxKit.EaseOutCubic(ringU));

        if (_empRingHoriz is not null)
        {
            _empRingHoriz.Visible = ringU < 0.99f;
            _empRingHoriz.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _empRingHoriz.Rotation = new Vector3(0.12f, age * 1.8f, 0.08f);
            LightningBoltBuilder.SetRingColor(_empRingHoriz, PlasmaPalette.Primary, ringAlpha);
        }

        if (_empRingVert is not null)
        {
            _empRingVert.Visible = ringU < 0.99f;
            _empRingVert.Scale = new Vector3(ringScale, 1.0f, ringScale);
            _empRingVert.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.65f + age * 1.5f, 0.15f);
            LightningBoltBuilder.SetRingColor(_empRingVert, PlasmaPalette.Core, ringAlpha * 0.92f);
        }

        for (int i = 0; i < _secondaryRings.Count; i++)
        {
            MeshInstance3D sec = _secondaryRings[i];
            sec.Visible = ringU < 0.99f;
            float secScale = Mathf.Lerp(0.35f, 1.9f * _scale, VfxKit.EaseOutCubic(ringU));
            sec.Scale = new Vector3(secScale, 1.0f, secScale);
            LightningBoltBuilder.SetRingColor(sec, PlasmaPalette.Secondary, ringAlpha * 0.8f);
        }

        // 6 radial jagged EMP discharge bolts
        float boltFade = 1.0f - VfxKit.SmoothStep(0.12f, 0.72f, age);
        float boltReach = Mathf.Lerp(0.4f, 2.55f, VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f))) * _scale;
        float boltFlicker = 0.70f + 0.30f * VfxKit.Hash(frame, 17, 43);
        for (int i = 0; i < _empBolts.Count; i++)
        {
            MeshInstance3D bolt = _empBolts[i];
            if (boltFade <= 0.02f)
            {
                bolt.Visible = false;
                continue;
            }

            bolt.Visible = true;
            float angle = (i / (float)EmpBoltCount) * Mathf.Tau + 0.25f;
            Vector3 boltEnd = new Vector3(
                _endPos.X + Mathf.Cos(angle) * boltReach,
                Context.TargetPos.Y + 0.18f * _scale,
                _endPos.Z + Mathf.Sin(angle) * boltReach);

            LightningBoltBuilder.FillBoltPoints(_empBoltBuffer, _endPos, boltEnd, 0.34f * _scale, frame, 3100 + i * 67);
            float w = 0.32f * _scale * boltFade;
            VfxPrimitives.UpdateRibbon(bolt, _empBoltBuffer, w, 0.06f * _scale * boltFade);
            LightningBoltBuilder.SetRibbonIntensity(bolt, boltFade * boltFlicker, 4.4f * boltFade);
        }

        if (_scorchMark is not null)
        {
            float scorchFade = 1.0f - VfxKit.SmoothStep(0.35f, span, age);
            _scorchMark.Visible = scorchFade > 0.01f;
            VfxPrimitives.SetShaderParam(_scorchMark, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.18f)));
            VfxPrimitives.SetShaderParam(_scorchMark, "fade", scorchFade);
        }

        if (_orbLight is not null)
        {
            float empPulse = VfxKit.Bell(age, 0.02f, 0.24f);
            float flicker = 0.78f + 0.22f * VfxKit.Hash(frame, 8, 99);
            _orbLight.Position = _endPos;
            _orbLight.LightEnergy = 9.0f * empPulse * flicker;
        }
    }

    private void HideTravelingOrb()
    {
        if (_plasmaSphere is not null)
        {
            _plasmaSphere.Visible = false;
        }

        if (_haloRingA is not null)
        {
            _haloRingA.Visible = false;
        }

        if (_haloRingB is not null)
        {
            _haloRingB.Visible = false;
        }

        for (int i = 0; i < _tetherRibbons.Count; i++)
        {
            _tetherRibbons[i].Visible = false;
        }
    }

    private void HideEmpDetonation()
    {
        if (_empFlashSphere is not null)
        {
            _empFlashSphere.Visible = false;
        }

        if (_empCoreSphere is not null)
        {
            _empCoreSphere.Visible = false;
        }

        if (_empRingHoriz is not null)
        {
            _empRingHoriz.Visible = false;
        }

        if (_empRingVert is not null)
        {
            _empRingVert.Visible = false;
        }

        for (int i = 0; i < _empBolts.Count; i++)
        {
            _empBolts[i].Visible = false;
        }

        for (int i = 0; i < _secondaryRings.Count; i++)
        {
            _secondaryRings[i].Visible = false;
        }

        if (_scorchMark is not null)
        {
            _scorchMark.Visible = false;
        }
    }
}
