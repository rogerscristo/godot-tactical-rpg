using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Serpentarius — Zodiac Ultimate Summon VFX:
/// expands a grand 12-point sapphire-gold astrological floor mandala ringed by 12 vertical celestial
/// starlight obelisks beneath a translucent upper-hemisphere constellation dome, drops a majestic
/// royal-amethyst & gold prism beam from a tilted overhead golden gyroscope onto TargetPos,
/// ignites concentric indigo-gold shock rings across affected tiles, and dissolves into rising golden stars.
/// </summary>
[VfxSpell("zodiac_summon")]
public sealed partial class ZodiacSummonVfx : VfxBaseEffect
{
    private const int ObeliskCount = 12;
    private const int RisingStarCount = 18;
    private const float GyroHeight = 4.1f;

    private static readonly VfxPalette SapphireGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.80f, 1.0f),
        Primary: new Color(0.98f, 0.78f, 0.24f, 1.0f),
        Secondary: new Color(0.16f, 0.44f, 0.96f, 1.0f),
        DarkAccent: new Color(0.05f, 0.08f, 0.24f, 1.0f),
        LightColor: new Color(0.68f, 0.80f, 1.00f, 1.0f));

    private static readonly VfxPalette SapphireCrystalPalette = new(
        Core: new Color(0.98f, 0.92f, 0.64f, 1.0f),
        Primary: new Color(0.96f, 0.78f, 0.26f, 1.0f),
        Secondary: new Color(0.12f, 0.36f, 0.88f, 1.0f),
        DarkAccent: new Color(0.04f, 0.08f, 0.22f, 1.0f),
        LightColor: new Color(0.56f, 0.78f, 1.00f, 1.0f));

    private static readonly VfxPalette DomeIndigoPalette = new(
        Core: new Color(0.56f, 0.90f, 1.00f, 1.0f),
        Primary: new Color(0.18f, 0.56f, 0.96f, 1.0f),
        Secondary: new Color(0.08f, 0.14f, 0.48f, 1.0f),
        DarkAccent: new Color(0.03f, 0.05f, 0.18f, 1.0f),
        LightColor: new Color(0.46f, 0.78f, 1.00f, 1.0f));

    private static readonly VfxPalette AmethystBeamPalette = new(
        Core: new Color(1.00f, 0.92f, 0.76f, 1.0f),
        Primary: new Color(0.68f, 0.30f, 0.98f, 1.0f),
        Secondary: new Color(0.28f, 0.14f, 0.68f, 1.0f),
        DarkAccent: new Color(0.08f, 0.04f, 0.20f, 1.0f),
        LightColor: new Color(0.84f, 0.64f, 1.00f, 1.0f));

    private static readonly VfxPalette GoldCorePalette = new(
        Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.28f, 1.0f),
        Secondary: new Color(0.86f, 0.52f, 0.10f, 1.0f),
        DarkAccent: new Color(0.24f, 0.13f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.58f, 1.0f));

    private readonly ObeliskSlot[] _obelisks = new ObeliskSlot[ObeliskCount];
    private readonly List<ShockWaveSlot> _shockRings = new();
    private readonly StarMoteSlot[] _risingStars = new StarMoteSlot[RisingStarCount];

    private float _scale = 1.0f;
    private Vector3 _gyroPos;

    private MeshInstance3D? _outerMandala;
    private MeshInstance3D? _innerMandala;
    private MeshInstance3D? _constellationDome;
    private Node3D? _gyroRoot;
    private MeshInstance3D? _gyroOuterRing;
    private MeshInstance3D? _gyroInnerRing;
    private MeshInstance3D? _gyroSeal;
    private MeshInstance3D? _prismOuterBeam;
    private MeshInstance3D? _prismCoreBeam;
    private MeshInstance3D? _groundMark;
    private CpuParticles3D? _risingStarParticles;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _impactLight;

    private sealed class ObeliskSlot
    {
        public MeshInstance3D Mesh = null!;
        public Material Material = null!;
        public Vector3 BaseOffset;
        public float Angle;
        public float Delay;
    }

    private sealed class ShockWaveSlot
    {
        public MeshInstance3D Ring = null!;
        public Vector3 Center;
        public float Delay;
        public bool IsGold;
    }

    private sealed class StarMoteSlot
    {
        public MeshInstance3D Mesh = null!;
        public float Angle;
        public float Radius;
        public float Speed;
        public float Phase;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.85f;
        ImpactTime = 1.30f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _gyroPos = Context.TargetPos + Vector3.Up * (GyroHeight * _scale);

        SetupFloorMandalaAndDome();
        SetupCelestialObelisks();
        SetupGyroscopeAndPrismBeam();
        SetupImpactRingsAndStars();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.55f, 0.44f, -3.4f);

        CpuParticles3D impactStars = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.85f,
            speedMin: 2.6f * _scale,
            speedMax: 7.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: GoldCorePalette.Core,
            endColor: SapphireGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.4f * _scale, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        impactStars.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(impactStars);

        CpuParticles3D dustMist = VfxPrimitives.CreateParticleBurst(
            count: 16,
            lifetime: 0.65f,
            speedMin: 1.6f * _scale,
            speedMax: 4.0f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(0.32f, 0.28f, 0.62f, 0.48f),
            endColor: new Color(0.14f, 0.18f, 0.42f, 0.0f),
            gravity: new Vector3(0.0f, 0.4f * _scale, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: false);
        if (dustMist.Mesh is QuadMesh qm && qm.Material is StandardMaterial3D sm)
        {
            sm.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        dustMist.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        AddChild(dustMist);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateFloorMandalaAndDome(t);
        UpdateCelestialObelisks(t);
        UpdateGyroscopeAndPrismBeam(t);
        UpdateShockRingsAndStars(t);
        UpdateLights(t);
    }

    private void SetupFloorMandalaAndDome()
    {
        _outerMandala = VfxPrimitives.CreateRuneSeal(
            radius: 3.0f * _scale,
            palette: SapphireGoldPalette,
            starPoints: 12,
            spinSpeed: 0.42f,
            emission: 2.0f);
        _outerMandala.Position = Context.TargetPos + Vector3.Up * 0.06f;
        VfxPrimitives.SetShaderParam(_outerMandala, "ring_count", 4.0f);
        VfxPrimitives.SetShaderParam(_outerMandala, "progress", 0.0f);
        AddChild(_outerMandala);

        _innerMandala = VfxPrimitives.CreateRuneSeal(
            radius: 1.65f * _scale,
            palette: DomeIndigoPalette,
            starPoints: 6,
            spinSpeed: -0.78f,
            emission: 1.50f);
        _innerMandala.Position = Context.TargetPos + Vector3.Up * 0.075f;
        VfxPrimitives.SetShaderParam(_innerMandala, "ring_count", 2.0f);
        VfxPrimitives.SetShaderParam(_innerMandala, "progress", 0.0f);
        AddChild(_innerMandala);

        _groundMark = VfxPrimitives.CreateGroundMark(
            radius: 2.4f * _scale,
            palette: SapphireGoldPalette,
            patternType: 1,
            emission: 1.35f);
        _groundMark.Position = Context.TargetPos + Vector3.Up * 0.045f;
        _groundMark.Visible = false;
        AddChild(_groundMark);

        // Metal 4.0 rule: upper-hemisphere dome centered near ground Y = 0.05f, alpha <= 0.32, emission <= 1.55, fresnel >= 3.2
        float domeR = 3.2f * _scale;
        SphereMesh hemiMesh = new()
        {
            IsHemisphere = true,
            Radius = domeR,
            Height = domeR,
            RadialSegments = 40,
            Rings = 18
        };
        Material domeMat = VfxPrimitives.CreateEnergyMaterial(
            palette: DomeIndigoPalette,
            emission: 1.40f,
            noiseScale: 5.8f,
            scroll: new Vector2(0.08f, 0.16f),
            displaceAmp: 0.0f,
            fresnelPower: 3.5f);
        if (domeMat is ShaderMaterial dsm)
        {
            dsm.SetShaderParameter("alpha_scale", 0.28f);
            dsm.SetShaderParameter("vertical_fade", 0.15f);
        }

        _constellationDome = new MeshInstance3D
        {
            Mesh = hemiMesh,
            MaterialOverride = domeMat,
            Position = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_constellationDome);
    }

    private void SetupCelestialObelisks()
    {
        ArrayMesh obeliskMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.14f * _scale,
            height: 1.55f * _scale,
            sides: 6);
        float ringRadius = 2.85f * _scale;

        for (int i = 0; i < ObeliskCount; i++)
        {
            float angle = (i / (float)ObeliskCount) * Mathf.Tau;
            Vector3 offset = new(Mathf.Cos(angle) * ringRadius, 0.0f, Mathf.Sin(angle) * ringRadius);
            Material mat = VfxPrimitives.CreateCrystalMaterial(SapphireCrystalPalette, alpha: 0.92f, emission: 1.45f);

            MeshInstance3D mesh = new()
            {
                Mesh = obeliskMesh,
                MaterialOverride = mat,
                Position = Context.TargetPos + offset + Vector3.Up * 0.02f,
                Rotation = new Vector3(0.0f, -angle, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(mesh);

            _obelisks[i] = new ObeliskSlot
            {
                Mesh = mesh,
                Material = mat,
                BaseOffset = offset,
                Angle = angle,
                Delay = 0.08f + (i / (float)ObeliskCount) * 0.36f
            };
        }
    }

    private void SetupGyroscopeAndPrismBeam()
    {
        _gyroRoot = new Node3D
        {
            Position = _gyroPos,
            Visible = false
        };
        AddChild(_gyroRoot);

        _gyroOuterRing = VfxPrimitives.CreateTorusRing(1.45f * _scale, 0.065f * _scale, GoldCorePalette, emission: 1.95f);
        _gyroRoot.AddChild(_gyroOuterRing);

        _gyroInnerRing = VfxPrimitives.CreateTorusRing(1.05f * _scale, 0.048f * _scale, SapphireGoldPalette, emission: 1.75f);
        _gyroRoot.AddChild(_gyroInnerRing);

        _gyroSeal = VfxPrimitives.CreateRuneSeal(1.32f * _scale, GoldCorePalette, starPoints: 12, spinSpeed: -0.9f, emission: 1.75f);
        _gyroSeal.Position = Vector3.Zero;
        _gyroRoot.AddChild(_gyroSeal);

        float beamHeight = (GyroHeight - 0.05f) * _scale;
        _prismOuterBeam = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.85f * _scale,
            bottomRadius: 1.25f * _scale,
            height: beamHeight,
            palette: AmethystBeamPalette,
            emission: 1.85f,
            scroll: new Vector2(0.14f, -3.2f));
        VfxPrimitives.SetShaderParam(_prismOuterBeam, "fresnel_power", 2.4f);
        VfxPrimitives.SetShaderParam(_prismOuterBeam, "vertical_fade", 0.22f);
        _prismOuterBeam.Visible = false;
        AddChild(_prismOuterBeam);

        _prismCoreBeam = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 0.34f * _scale,
            bottomRadius: 0.34f * _scale,
            height: beamHeight,
            palette: GoldCorePalette,
            emission: 2.5f,
            scroll: new Vector2(-0.10f, -4.4f));
        VfxPrimitives.SetShaderParam(_prismCoreBeam, "fresnel_power", 2.0f);
        VfxPrimitives.SetShaderParam(_prismCoreBeam, "vertical_fade", 0.20f);
        _prismCoreBeam.Visible = false;
        AddChild(_prismCoreBeam);
    }

    private void SetupImpactRingsAndStars()
    {
        _shockRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int maxPoints = Math.Min(impactPoints.Count, 9);

        for (int i = 0; i < maxPoints; i++)
        {
            Vector3 p = impactPoints[i];
            float distDelay = Mathf.Min(0.18f, p.DistanceTo(Context.TargetPos) * 0.03f);

            MeshInstance3D indigoRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.88f * _scale, SapphireGoldPalette, emission: 1.85f);
            indigoRing.Position = p + Vector3.Up * 0.08f;
            indigoRing.Visible = false;
            AddChild(indigoRing);
            _shockRings.Add(new ShockWaveSlot { Ring = indigoRing, Center = p, Delay = distDelay, IsGold = false });

            MeshInstance3D goldRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.62f * _scale, GoldCorePalette, emission: 1.95f);
            goldRing.Position = p + Vector3.Up * 0.10f;
            goldRing.Visible = false;
            AddChild(goldRing);
            _shockRings.Add(new ShockWaveSlot { Ring = goldRing, Center = p, Delay = distDelay + 0.06f, IsGold = true });
        }

        // Deterministic rising golden star motes visible during both playback and SeekTo captures
        ArrayMesh starMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.055f * _scale, 0.18f * _scale, 4);
        Material starMat = VfxPrimitives.CreateEmissiveMaterial(GoldCorePalette.Core, emissionEnergy: 2.1f, additive: true, unshaded: true);
        for (int i = 0; i < RisingStarCount; i++)
        {
            MeshInstance3D star = new()
            {
                Mesh = starMesh,
                MaterialOverride = starMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(star);

            _risingStars[i] = new StarMoteSlot
            {
                Mesh = star,
                Angle = (i / (float)RisingStarCount) * Mathf.Tau + VfxKit.Hash(i, 7, 3) * 0.4f,
                Radius = (0.75f + 2.25f * VfxKit.Hash(i, 19, 11)) * _scale,
                Speed = 0.85f + 0.65f * VfxKit.Hash(i, 29, 5),
                Phase = VfxKit.Hash(i, 41, 13)
            };
        }

        _risingStarParticles = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.95f,
            speedMin: 1.1f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: GoldCorePalette.Core,
            endColor: SapphireGoldPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 26.0f,
            starSprite: true,
            additive: true);
        _risingStarParticles.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _risingStarParticles.EmissionBoxExtents = new Vector3(2.4f * _scale, 0.25f * _scale, 2.4f * _scale);
        _risingStarParticles.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        _risingStarParticles.Emitting = false;
        AddChild(_risingStarParticles);
    }

    private void SetupLights()
    {
        _skyLight = VfxPrimitives.CreateDynamicLight(SapphireGoldPalette.LightColor, energy: 0.0f, range: 9.0f * _scale);
        _skyLight.Position = _gyroPos - Vector3.Up * (0.4f * _scale);
        AddChild(_skyLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(GoldCorePalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateFloorMandalaAndDome(float t)
    {
        float openU = VfxKit.Clamp01(t / 0.65f);
        float scaleIn = VfxKit.EaseOutBack(openU);
        float fadeOut = 1.0f - VfxKit.SmoothStep(2.20f, 2.82f, t);

        if (_outerMandala is not null)
        {
            _outerMandala.Visible = fadeOut > 0.01f;
            _outerMandala.Scale = Vector3.One * Mathf.Max(0.05f, scaleIn);
            VfxPrimitives.SetShaderParam(_outerMandala, "progress", VfxKit.EaseOutCubic(openU));
            VfxPrimitives.SetShaderParam(_outerMandala, "emission_strength", 2.0f * fadeOut);
        }

        if (_innerMandala is not null)
        {
            _innerMandala.Visible = fadeOut > 0.01f;
            _innerMandala.Scale = Vector3.One * Mathf.Max(0.05f, VfxKit.EaseOutCubic(openU));
            VfxPrimitives.SetShaderParam(_innerMandala, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.10f) / 0.55f)));
            VfxPrimitives.SetShaderParam(_innerMandala, "emission_strength", 1.50f * fadeOut);
        }

        if (_groundMark is not null)
        {
            float markU = VfxKit.Clamp01((t - ImpactTime) / 0.25f);
            float markFade = 1.0f - VfxKit.SmoothStep(2.15f, 2.80f, t);
            _groundMark.Visible = t >= ImpactTime && markFade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundMark, "progress", VfxKit.EaseOutCubic(markU));
            VfxPrimitives.SetShaderParam(_groundMark, "fade", markFade);
        }

        if (_constellationDome is not null)
        {
            float domeIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.12f) / 0.72f));
            float domeDissolve = VfxKit.SmoothStep(2.15f, 2.78f, t);
            float domeAlpha = 0.28f * domeIn * (1.0f - domeDissolve);
            _constellationDome.Visible = domeAlpha > 0.005f;
            float domeScale = Mathf.Lerp(0.45f, 1.0f, domeIn);
            _constellationDome.Scale = new Vector3(domeScale, domeScale, domeScale);
            _constellationDome.Rotation = new Vector3(0.0f, t * 0.14f, 0.0f);
            VfxPrimitives.SetShaderParam(_constellationDome, "alpha_scale", domeAlpha);
            VfxPrimitives.SetShaderParam(_constellationDome, "dissolve", domeDissolve * 0.92f);
            VfxPrimitives.SetShaderParam(_constellationDome, "emission_strength", 1.40f * (1.0f - domeDissolve * 0.65f));
        }
    }

    private void UpdateCelestialObelisks(float t)
    {
        float dissolve = VfxKit.SmoothStep(2.15f, 2.75f, t);
        float floatUp = dissolve * 0.65f * _scale;

        for (int i = 0; i < ObeliskCount; i++)
        {
            ObeliskSlot slot = _obelisks[i];
            float riseU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - slot.Delay) / 0.42f));
            bool visible = t >= slot.Delay && dissolve < 0.99f;
            slot.Mesh.Visible = visible;
            if (!visible)
            {
                continue;
            }

            float pulse = 1.0f + 0.04f * Mathf.Sin(t * 5.0f + slot.Angle * 2.0f);
            slot.Mesh.Position = Context.TargetPos + slot.BaseOffset + Vector3.Up * (0.02f + floatUp);
            slot.Mesh.Scale = new Vector3(1.0f - dissolve * 0.35f, Mathf.Max(0.04f, riseU) * pulse, 1.0f - dissolve * 0.35f);

            if (slot.Material is ShaderMaterial sm)
            {
                sm.SetShaderParameter("dissolve", dissolve);
                sm.SetShaderParameter("alpha_val", 0.92f * (1.0f - dissolve * 0.6f));
                sm.SetShaderParameter("emission_strength", 1.45f + (t >= ImpactTime ? 0.35f * (1.0f - dissolve) : 0.0f));
            }
        }
    }

    private void UpdateGyroscopeAndPrismBeam(float t)
    {
        float gyroSpan = VfxKit.Span(t, 0.72f, 2.45f, 0.22f);
        if (_gyroRoot is not null)
        {
            _gyroRoot.Visible = gyroSpan > 0.01f;
            if (_gyroRoot.Visible)
            {
                float gyroIn = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.72f) / 0.35f));
                _gyroRoot.Scale = Vector3.One * Mathf.Max(0.05f, gyroIn * (0.25f + 0.75f * gyroSpan));
                _gyroRoot.Rotation = new Vector3(0.32f + 0.14f * Mathf.Sin(t * 2.2f), t * 1.15f, -0.22f);
            }
        }

        if (_gyroOuterRing is not null)
        {
            _gyroOuterRing.Rotation = new Vector3(0.28f * Mathf.Cos(t * 1.7f), t * 1.4f, 0.18f);
        }
        if (_gyroInnerRing is not null)
        {
            _gyroInnerRing.Rotation = new Vector3(-0.48f + 0.25f * Mathf.Sin(t * 2.6f), -t * 2.1f, 0.42f);
        }
        if (_gyroSeal is not null)
        {
            VfxPrimitives.SetShaderParam(_gyroSeal, "progress", VfxKit.Clamp01((t - 0.72f) / 0.32f));
            VfxPrimitives.SetShaderParam(_gyroSeal, "emission_strength", 1.75f * gyroSpan);
        }

        // Phase 2 Prism Beam: descends from GyroHeight down onto TargetPos between 0.95s and 1.30s, sustains to 2.15s
        float fullHeight = (GyroHeight - 0.05f) * _scale;
        float descendU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.95f) / (ImpactTime - 0.95f)));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.92f, 2.25f, t);
        bool beamActive = t >= 0.95f && fadeOut > 0.01f;

        if (_prismOuterBeam is not null && _prismCoreBeam is not null)
        {
            _prismOuterBeam.Visible = beamActive;
            _prismCoreBeam.Visible = beamActive;

            if (beamActive)
            {
                float currentLen = Mathf.Max(0.15f, fullHeight * descendU);
                float topY = Context.TargetPos.Y + GyroHeight * _scale;
                float centerY = topY - currentLen * 0.5f;
                float pulse = 1.0f + 0.07f * Mathf.Sin(t * 22.0f);
                float impactBoost = t >= ImpactTime ? (1.0f + 0.22f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f)) : 0.72f;
                float widthScale = pulse * impactBoost * (0.25f + 0.75f * fadeOut);

                _prismOuterBeam.Position = new Vector3(Context.TargetPos.X, centerY, Context.TargetPos.Z);
                _prismOuterBeam.Scale = new Vector3(widthScale, descendU, widthScale);
                VfxPrimitives.SetShaderParam(_prismOuterBeam, "alpha_scale", 0.88f * fadeOut);
                VfxPrimitives.SetShaderParam(_prismOuterBeam, "emission_strength", 1.85f * (0.55f + 0.45f * impactBoost));

                float coreWidthScale = pulse * impactBoost * (0.22f + 0.78f * fadeOut);
                _prismCoreBeam.Position = new Vector3(Context.TargetPos.X, centerY, Context.TargetPos.Z);
                _prismCoreBeam.Scale = new Vector3(coreWidthScale, descendU, coreWidthScale);
                VfxPrimitives.SetShaderParam(_prismCoreBeam, "alpha_scale", 0.94f * fadeOut);
                VfxPrimitives.SetShaderParam(_prismCoreBeam, "emission_strength", 2.5f * (0.65f + 0.35f * impactBoost));
            }
        }
    }

    private void UpdateShockRingsAndStars(float t)
    {
        for (int i = 0; i < _shockRings.Count; i++)
        {
            ShockWaveSlot slot = _shockRings[i];
            float age = t - (ImpactTime + slot.Delay);
            float u = age / 0.68f;
            if (age < 0.0f || u >= 1.0f)
            {
                slot.Ring.Visible = false;
                continue;
            }

            slot.Ring.Visible = true;
            float expand = VfxKit.EaseOutCubic(u);
            float s = Mathf.Lerp(0.45f, slot.IsGold ? 2.65f : 3.25f, expand);
            slot.Ring.Position = slot.Center + Vector3.Up * (0.08f + expand * 0.08f);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            if (slot.Ring.MaterialOverride is StandardMaterial3D std)
            {
                float alpha = (1.0f - VfxKit.EaseInCubic(u)) * 0.92f;
                std.AlbedoColor = new Color(std.AlbedoColor.R, std.AlbedoColor.G, std.AlbedoColor.B, alpha);
                std.EmissionEnergyMultiplier = (slot.IsGold ? 1.95f : 1.85f) * (1.0f - u * 0.75f);
            }
        }

        // Deterministic rising golden stars (active from impact through Phase 3)
        float starWindow = VfxKit.Span(t, ImpactTime - 0.05f, Duration - 0.04f, 0.22f);
        for (int i = 0; i < RisingStarCount; i++)
        {
            StarMoteSlot m = _risingStars[i];
            if (starWindow <= 0.01f)
            {
                m.Mesh.Visible = false;
                continue;
            }

            float age = Mathf.Max(0.0f, t - (ImpactTime - 0.05f));
            float cycle = (age * m.Speed * 0.55f + m.Phase) % 1.0f;
            float height = Mathf.Lerp(0.18f, 3.85f, cycle) * _scale;
            float swirlAngle = m.Angle + t * 0.85f;
            float radial = m.Radius * (0.75f + 0.35f * Mathf.Sin(cycle * Mathf.Pi));
            float twinkle = Mathf.Sin(cycle * Mathf.Pi) * (0.65f + 0.35f * Mathf.Sin(t * 14.0f + i));

            m.Mesh.Visible = true;
            m.Mesh.Position = Context.TargetPos + new Vector3(
                Mathf.Cos(swirlAngle) * radial,
                height,
                Mathf.Sin(swirlAngle) * radial);
            m.Mesh.Rotation = new Vector3(t * 2.2f + i, swirlAngle, t * 1.6f);
            m.Mesh.Scale = Vector3.One * Mathf.Max(0.05f, twinkle * starWindow);
        }

        if (_risingStarParticles is not null)
        {
            _risingStarParticles.Emitting = t >= ImpactTime && t < Duration - 0.25f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_skyLight is not null)
        {
            float skyEnv = VfxKit.Span(t, 0.65f, 2.35f, 0.25f);
            _skyLight.LightEnergy = Mathf.Min(3.4f, 2.6f * skyEnv);
        }

        if (_impactLight is not null)
        {
            float preGlow = VfxKit.Span(t, 0.05f, ImpactTime, 0.25f) * 1.4f;
            float impactFlash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.05f, 0.55f) * 4.0f : 0.0f;
            _impactLight.LightEnergy = Mathf.Min(4.1f, Mathf.Max(preGlow, impactFlash));
        }
    }
}
