using System;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Arcane Singularity VFX: a swirling void vortex opens beneath an obsidian-violet event horizon
/// ringed by 3 accelerating accretion rings and 16 inward-spiraling motes, pinching to a white-magenta
/// pinpoint before detonating into a massive indigo-magenta arcane shockwave.
/// </summary>
[VfxSpell("arcane_singularity")]
public partial class ArcaneSingularityVfx : VfxBaseEffect
{
    private const int AccretionRingCount = 3;
    private const int MoteCount = 16;
    private const float BuildEnd = 0.95f;
    private const float PinchPeak = 1.15f;
    private const float DetonateTime = 1.22f;

    private static readonly VfxPalette VoidSingularityPalette = new(
        Core: new Color(0.98f, 0.86f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.18f, 0.96f, 1.0f),
        Secondary: new Color(0.18f, 0.12f, 0.68f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.10f, 1.0f),
        LightColor: new Color(0.84f, 0.44f, 1.00f, 1.0f));

    private static readonly VfxPalette CyanPinchPalette = new(
        Core: new Color(1.00f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.24f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.86f, 0.24f, 0.98f, 1.0f),
        DarkAccent: new Color(0.08f, 0.06f, 0.24f, 1.0f),
        LightColor: new Color(0.76f, 0.84f, 1.00f, 1.0f));

    private struct MoteData
    {
        public MeshInstance3D Mesh;
        public float StartRadius;
        public float StartAngle;
        public float AngularSpeed;
        public float VerticalAmp;
        public float VerticalFreq;
        public float PhaseOffset;
        public float Delay;
    }

    private readonly MeshInstance3D[] _accretionRings = new MeshInstance3D[AccretionRingCount];
    private readonly Vector3[] _ringBaseTilts =
    {
        new(0.42f, 0.0f, -0.28f),
        new(-0.58f, 0.4f, 0.46f),
        new(0.22f, -0.5f, 0.74f)
    };
    private readonly MoteData[] _motes = new MoteData[MoteCount];

    private Vector3 _coreCenter;
    private float _scale;
    private bool _detonationTriggered;

    private MeshInstance3D? _voidVortexMark;
    private MeshInstance3D? _groundRuneRing;
    private MeshInstance3D? _obsidianCore;
    private MeshInstance3D? _eventHorizonShell;
    private MeshInstance3D? _pinchFlash;
    private MeshInstance3D? _detonationSphere;
    private MeshInstance3D? _shockRingGround;
    private MeshInstance3D? _shockRingTilted;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _coreCenter = Context.TargetPos + Vector3.Up * (1.20f * _scale);
        _detonationTriggered = false;

        _voidVortexMark = VfxPrimitives.CreateGroundMark(1.85f * _scale, VoidSingularityPalette, patternType: 5, emission: 2.4f);
        _voidVortexMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_voidVortexMark);

        _groundRuneRing = VfxPrimitives.CreateRuneSeal(1.95f * _scale, CyanPinchPalette, starPoints: 8, spinSpeed: -1.1f, emission: 2.0f);
        _groundRuneRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_groundRuneRing);

        // Obsidian-violet event horizon core (dark void sphere + swirling energy mantle).
        _obsidianCore = CreateObsidianCoreMesh(0.62f * _scale);
        _obsidianCore.Position = _coreCenter;
        AddChild(_obsidianCore);

        _eventHorizonShell = VfxPrimitives.CreateEnergySphere(0.78f * _scale, VoidSingularityPalette, emission: 3.0f, displaceAmp: 0.06f);
        _eventHorizonShell.Position = _coreCenter;
        VfxPrimitives.SetShaderParam(_eventHorizonShell, "hollow_center", 0.90f);
        VfxPrimitives.SetShaderParam(_eventHorizonShell, "fresnel_power", 4.2f);
        AddChild(_eventHorizonShell);

        // 3 tilted accelerating accretion rings.
        for (int i = 0; i < AccretionRingCount; i++)
        {
            float inner = (1.05f + i * 0.21f) * _scale;
            float outer = inner + (0.16f + 0.01f * i) * _scale;
            VfxPalette ringPal = (i == 1) ? CyanPinchPalette : VoidSingularityPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, ringPal, emission: 3.2f);
            ring.Position = _coreCenter;
            ring.Rotation = _ringBaseTilts[i];
            AddChild(ring);
            _accretionRings[i] = ring;
        }

        // 16 luminous arcane motes spiraling inward toward the core.
        for (int i = 0; i < MoteCount; i++)
        {
            VfxPalette motePal = (i % 3 == 0) ? CyanPinchPalette : VoidSingularityPalette;
            MeshInstance3D mote = VfxPrimitives.CreateEnergySphere(0.065f * _scale, motePal, emission: 3.8f, displaceAmp: 0.01f);
            AddChild(mote);

            _motes[i] = new MoteData
            {
                Mesh = mote,
                StartRadius = (1.75f + 1.15f * VfxKit.Hash(i, 11, 29)) * _scale,
                StartAngle = (i / (float)MoteCount) * Mathf.Tau + 0.4f * VfxKit.Hash(i, 3, 7),
                AngularSpeed = (3.6f + 2.4f * VfxKit.Hash(i, 17, 43)) * ((i % 2 == 0) ? 1.0f : 0.85f),
                VerticalAmp = (0.45f + 0.55f * VfxKit.Hash(i, 23, 5)) * _scale,
                VerticalFreq = 2.5f + 2.0f * VfxKit.Hash(i, 31, 13),
                PhaseOffset = VfxKit.Hash(i, 41, 19) * Mathf.Tau,
                Delay = 0.22f * VfxKit.Hash(i, 53, 9)
            };
        }

        // Blinding white-magenta pinpoint core for the compression pinch.
        _pinchFlash = VfxPrimitives.CreateEnergySphere(0.32f * _scale, CyanPinchPalette, emission: 6.5f, displaceAmp: 0.02f);
        _pinchFlash.Position = _coreCenter;
        _pinchFlash.Visible = false;
        AddChild(_pinchFlash);

        // Huge translucent indigo-magenta shock sphere (0.2 -> 3.0f) for Phase 3 detonation.
        _detonationSphere = VfxPrimitives.CreateEnergySphere(1.0f * _scale, VoidSingularityPalette, emission: 3.6f, displaceAmp: 0.12f);
        _detonationSphere.Position = _coreCenter;
        _detonationSphere.Visible = false;
        AddChild(_detonationSphere);

        // Twin shockwave rings blasting outward in Phase 3.
        _shockRingGround = VfxPrimitives.CreateShockRing(0.36f * _scale, 0.72f * _scale, VoidSingularityPalette, emission: 3.6f);
        _shockRingGround.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _shockRingGround.Visible = false;
        AddChild(_shockRingGround);

        _shockRingTilted = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.64f * _scale, CyanPinchPalette, emission: 3.4f);
        _shockRingTilted.Position = _coreCenter;
        _shockRingTilted.Rotation = new Vector3(0.34f, 0.25f, -0.28f);
        _shockRingTilted.Visible = false;
        AddChild(_shockRingTilted);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(VoidSingularityPalette.LightColor, energy: 2.0f, range: 7.5f * _scale);
        _dynamicLight.Position = _coreCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        // Pinch compression pulse at ImpactTime (1.15s); full detonation shock triggers at 1.22s.
        Context.Feel?.Shake(0.14f, 0.12f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (t >= DetonateTime && !_detonationTriggered)
        {
            _detonationTriggered = true;
            TriggerDetonationNova();
        }

        UpdateVoidGround(t);
        UpdateCoreAndPinch(t);
        UpdateAccretionRings(t);
        UpdateInwardMotes(t);
        UpdateDetonationWave(t);
        UpdateDynamicLight(t);
    }

    private void TriggerDetonationNova()
    {
        Context.Feel?.Impact(0.40f, 0.32f, -2.4f);

        CpuParticles3D novaStars = VfxPrimitives.CreateParticleBurst(
            count: 56,
            lifetime: 0.85f,
            speedMin: 3.2f * _scale,
            speedMax: 8.6f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: CyanPinchPalette.Core,
            endColor: VoidSingularityPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        novaStars.Position = _coreCenter;
        AddChild(novaStars);

        CpuParticles3D indigoSparks = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.72f,
            speedMin: 2.0f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: VoidSingularityPalette.Primary,
            endColor: VoidSingularityPalette.Secondary,
            gravity: new Vector3(0.0f, 0.3f, 0.0f),
            spread: 180.0f,
            starSprite: false,
            additive: true);
        indigoSparks.Position = _coreCenter;
        AddChild(indigoSparks);
    }

    private void UpdateVoidGround(float t)
    {
        if (_voidVortexMark is not null)
        {
            float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.42f));
            float pinchShrink = 1.0f - 0.35f * VfxKit.SmoothStep(BuildEnd, DetonateTime, t) * (1.0f - VfxKit.SmoothStep(DetonateTime, DetonateTime + 0.16f, t));
            float fade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            _voidVortexMark.Visible = fade > 0.01f;
            _voidVortexMark.Scale = Vector3.One * (open * pinchShrink);
            VfxPrimitives.SetShaderParam(_voidVortexMark, "progress", open);
            VfxPrimitives.SetShaderParam(_voidVortexMark, "fade", fade);
            VfxPrimitives.SetShaderParam(_voidVortexMark, "emission_strength", 2.4f + 1.4f * VfxKit.SmoothStep(0.75f, DetonateTime, t));
        }

        if (_groundRuneRing is not null)
        {
            float reveal = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.32f));
            float exit = 1.0f - VfxKit.SmoothStep(1.40f, 1.95f, t);
            _groundRuneRing.Visible = exit > 0.01f;
            _groundRuneRing.Scale = Vector3.One * reveal;
            _groundRuneRing.Rotation = new Vector3(0.0f, -t * (1.2f + 1.8f * VfxKit.Clamp01(t / DetonateTime)), 0.0f);
            VfxPrimitives.SetShaderParam(_groundRuneRing, "progress", reveal * exit);
            VfxPrimitives.SetShaderParam(_groundRuneRing, "emission_strength", 2.0f * exit);
        }
    }

    private void UpdateCoreAndPinch(float t)
    {
        if (_obsidianCore is null || _eventHorizonShell is null)
        {
            return;
        }

        if (t < BuildEnd)
        {
            float grow = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / BuildEnd));
            float coreScale = Mathf.Lerp(0.08f, 1.0f, grow);
            _obsidianCore.Visible = true;
            _obsidianCore.Scale = Vector3.One * coreScale;
            _eventHorizonShell.Visible = true;
            _eventHorizonShell.Scale = Vector3.One * (coreScale * (1.0f + 0.06f * Mathf.Sin(t * 14.0f)));
            VfxPrimitives.SetShaderParam(_eventHorizonShell, "alpha_scale", 0.90f);
            VfxPrimitives.SetShaderParam(_eventHorizonShell, "dissolve", 0.0f);
        }
        else if (t < DetonateTime)
        {
            // Phase 2: dramatic compression pinch to tiny blinding pinpoint.
            float pinchU = VfxKit.Clamp01((t - BuildEnd) / (PinchPeak - BuildEnd));
            float squeeze = Mathf.Lerp(1.0f, 0.07f, VfxKit.EaseInExpo(pinchU));
            _obsidianCore.Visible = squeeze > 0.04f;
            _obsidianCore.Scale = Vector3.One * squeeze;
            _eventHorizonShell.Visible = true;
            _eventHorizonShell.Scale = Vector3.One * Mathf.Max(0.06f, squeeze * 1.1f);
            VfxPrimitives.SetShaderParam(_eventHorizonShell, "emission_strength", Mathf.Lerp(3.0f, 6.2f, pinchU));
        }
        else
        {
            _obsidianCore.Visible = false;
            _eventHorizonShell.Visible = false;
        }

        if (_pinchFlash is not null)
        {
            bool inPinch = t >= BuildEnd && t <= DetonateTime + 0.14f;
            _pinchFlash.Visible = inPinch;
            if (inPinch)
            {
                float buildPinch = VfxKit.SmoothStep(BuildEnd, PinchPeak, t);
                float postFade = 1.0f - VfxKit.SmoothStep(DetonateTime, DetonateTime + 0.14f, t);
                float jitter = 1.0f + 0.25f * VfxKit.Flicker(t, 36.0f);
                float s = Mathf.Lerp(0.05f, 0.42f, buildPinch) * jitter * postFade;
                _pinchFlash.Scale = Vector3.One * Mathf.Max(0.04f, s);
                VfxPrimitives.SetShaderParam(_pinchFlash, "alpha_scale", buildPinch * postFade);
            }
        }
    }

    private void UpdateAccretionRings(float t)
    {
        for (int i = 0; i < AccretionRingCount; i++)
        {
            MeshInstance3D ring = _accretionRings[i];
            if (t >= DetonateTime)
            {
                ring.Visible = false;
                continue;
            }

            ring.Visible = true;
            float baseAppear = VfxKit.EaseOutBack(VfxKit.Clamp01((t - i * 0.06f) / 0.28f));
            float pinchU = VfxKit.Clamp01((t - BuildEnd) / (PinchPeak - BuildEnd));
            float collapse = 1.0f - 0.94f * VfxKit.EaseInExpo(pinchU);
            float ringScale = baseAppear * collapse;

            ring.Scale = new Vector3(ringScale, 1.0f, ringScale);

            // Accelerating spin angle integrated smoothly as a function of t.
            float spinDir = (i % 2 == 0) ? 1.0f : -1.0f;
            float spinAngle = spinDir * t * (2.6f + 4.8f * t + i * 0.8f);
            Vector3 tilt = _ringBaseTilts[i];
            ring.Rotation = new Vector3(
                tilt.X + 0.14f * Mathf.Sin(t * 2.2f + i),
                tilt.Y + spinAngle,
                tilt.Z + 0.14f * Mathf.Cos(t * 1.9f + i));

            if (ring.MaterialOverride is StandardMaterial3D std)
            {
                Color c = (i == 1) ? CyanPinchPalette.Primary : VoidSingularityPalette.Primary;
                Color targetCol = c.Lerp(Colors.White, pinchU * 0.75f);
                std.AlbedoColor = new Color(targetCol.R, targetCol.G, targetCol.B, VfxKit.Clamp01(baseAppear));
                std.EmissionEnergyMultiplier = Mathf.Lerp(3.0f, 6.0f, pinchU);
            }
        }
    }

    private void UpdateInwardMotes(float t)
    {
        for (int i = 0; i < MoteCount; i++)
        {
            ref readonly MoteData m = ref _motes[i];
            if (t < m.Delay || t >= PinchPeak + 0.03f)
            {
                m.Mesh.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - m.Delay) / (PinchPeak - m.Delay));
            float inward = 1.0f - VfxKit.EaseInCubic(u);
            float radius = Mathf.Lerp(0.05f * _scale, m.StartRadius, inward);

            // Spiral angular velocity accelerates sharply as radius shrinks.
            float angle = m.StartAngle + t * m.AngularSpeed * (1.0f + 1.8f * u);
            float vertical = Mathf.Sin(t * m.VerticalFreq + m.PhaseOffset) * m.VerticalAmp * inward;

            m.Mesh.Visible = true;
            m.Mesh.Position = _coreCenter + new Vector3(
                Mathf.Cos(angle) * radius,
                vertical,
                Mathf.Sin(angle) * radius);

            float appear = VfxKit.SmoothStep(m.Delay, m.Delay + 0.14f, t);
            float stretch = 0.65f + 0.55f * (1.0f - u);
            m.Mesh.Scale = Vector3.One * (appear * stretch);
        }
    }

    private void UpdateDetonationWave(float t)
    {
        if (t < DetonateTime)
        {
            if (_detonationSphere is not null)
            {
                _detonationSphere.Visible = false;
            }
            if (_shockRingGround is not null)
            {
                _shockRingGround.Visible = false;
            }
            if (_shockRingTilted is not null)
            {
                _shockRingTilted.Visible = false;
            }
            return;
        }

        float age = t - DetonateTime;
        float span = Mathf.Max(0.2f, Duration - DetonateTime);
        float u = VfxKit.Clamp01(age / span);

        if (_detonationSphere is not null)
        {
            _detonationSphere.Visible = u < 0.99f;
            float radiusScale = Mathf.Lerp(0.20f, 3.00f, VfxKit.EaseOutCubic(u));
            _detonationSphere.Scale = Vector3.One * radiusScale;
            float dissolve = VfxKit.SmoothStep(0.18f, 0.95f, u);
            float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.72f;
            VfxPrimitives.SetShaderParam(_detonationSphere, "dissolve", dissolve);
            VfxPrimitives.SetShaderParam(_detonationSphere, "alpha_scale", alpha);
            VfxPrimitives.SetShaderParam(_detonationSphere, "emission_strength", Mathf.Lerp(4.2f, 1.4f, u));
        }

        float ringU = VfxKit.Clamp01(age / 0.85f);
        float ringAlpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * 0.95f;
        float ringScale1 = Mathf.Lerp(0.25f, 4.4f * _scale, VfxKit.EaseOutCubic(ringU));
        float ringScale2 = Mathf.Lerp(0.20f, 3.7f * _scale, VfxKit.EaseOutCubic(ringU));

        if (_shockRingGround is not null)
        {
            _shockRingGround.Visible = ringU < 0.99f;
            _shockRingGround.Scale = new Vector3(ringScale1, 1.0f, ringScale1);
            if (_shockRingGround.MaterialOverride is StandardMaterial3D std1)
            {
                std1.AlbedoColor = new Color(VoidSingularityPalette.Primary.R, VoidSingularityPalette.Primary.G, VoidSingularityPalette.Primary.B, ringAlpha);
                std1.EmissionEnergyMultiplier = 3.6f * (1.0f - ringU * 0.6f);
            }
        }

        if (_shockRingTilted is not null)
        {
            _shockRingTilted.Visible = ringU < 0.99f;
            _shockRingTilted.Scale = new Vector3(ringScale2, 1.0f, ringScale2);
            _shockRingTilted.Rotation = new Vector3(0.34f, 0.25f + age * 2.2f, -0.28f);
            if (_shockRingTilted.MaterialOverride is StandardMaterial3D std2)
            {
                std2.AlbedoColor = new Color(CyanPinchPalette.Primary.R, CyanPinchPalette.Primary.G, CyanPinchPalette.Primary.B, ringAlpha * 0.88f);
                std2.EmissionEnergyMultiplier = 3.4f * (1.0f - ringU * 0.6f);
            }
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < BuildEnd)
        {
            float u = VfxKit.Clamp01(t / BuildEnd);
            _dynamicLight.LightColor = VoidSingularityPalette.LightColor;
            _dynamicLight.LightEnergy = Mathf.Lerp(1.2f, 3.6f, u);
        }
        else if (t < DetonateTime)
        {
            float pinchU = VfxKit.Clamp01((t - BuildEnd) / (DetonateTime - BuildEnd));
            _dynamicLight.LightColor = VoidSingularityPalette.LightColor.Lerp(Colors.White, pinchU * 0.85f);
            _dynamicLight.LightEnergy = Mathf.Lerp(3.6f, 6.8f, pinchU);
        }
        else
        {
            float age = t - DetonateTime;
            float decay = VfxKit.Bell(age, 0.04f, 0.34f);
            _dynamicLight.LightColor = CyanPinchPalette.LightColor.Lerp(VoidSingularityPalette.LightColor, VfxKit.Clamp01(age / 0.6f));
            _dynamicLight.LightEnergy = 7.2f * decay;
        }
    }

    private static MeshInstance3D CreateObsidianCoreMesh(float radius)
    {
        float r = Mathf.Max(0.05f, radius);
        SphereMesh mesh = new()
        {
            Radius = r,
            Height = r * 2.0f,
            RadialSegments = 24,
            Rings = 14
        };

        StandardMaterial3D mat = VfxPrimitives.CreateDarkCoreMaterial(Colors.Black, Colors.Black, alpha: 1.0f);
        mat.EmissionEnergyMultiplier = 0.0f;
        mat.RenderPriority = 1;

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }
}
