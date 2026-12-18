using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFTA Illusionist Stardust / Phantasm VFX: kaleidoscope of 5 iridescent tilted prism
/// rings blossoms over the battlefield while a glowing faceted double-ended diamond prism crystal
/// spins above the target, then shatters into pastel-gold-cyan crystal bursts, ascending prism rings,
/// and star-spark cascades across all affected tiles.
/// </summary>
[VfxSpell("illusionist_phantasm")]
public partial class IllusionistPhantasmVfx : VfxBaseEffect
{
    private const int KaleidoscopeRingCount = 5;
    private const int MaxImpactTiles = 10;
    private const float Phase1End = 0.65f;
    private const float ShatterEnd = 1.75f;

    private static readonly VfxPalette[] IridescentPalettes =
    {
        new(
            Core: new Color(1.00f, 0.94f, 1.00f, 1.0f),
            Primary: new Color(0.98f, 0.36f, 0.86f, 1.0f),
            Secondary: new Color(0.62f, 0.16f, 0.88f, 1.0f),
            DarkAccent: new Color(0.14f, 0.04f, 0.24f, 1.0f),
            LightColor: new Color(1.00f, 0.56f, 0.92f, 1.0f)),
        new(
            Core: new Color(0.94f, 1.00f, 1.00f, 1.0f),
            Primary: new Color(0.32f, 0.94f, 1.00f, 1.0f),
            Secondary: new Color(0.24f, 0.54f, 0.98f, 1.0f),
            DarkAccent: new Color(0.06f, 0.14f, 0.30f, 1.0f),
            LightColor: new Color(0.56f, 0.96f, 1.00f, 1.0f)),
        new(
            Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
            Primary: new Color(1.00f, 0.86f, 0.36f, 1.0f),
            Secondary: new Color(0.98f, 0.64f, 0.42f, 1.0f),
            DarkAccent: new Color(0.26f, 0.16f, 0.06f, 1.0f),
            LightColor: new Color(1.00f, 0.92f, 0.58f, 1.0f)),
        new(
            Core: new Color(0.96f, 0.92f, 1.00f, 1.0f),
            Primary: new Color(0.68f, 0.38f, 1.00f, 1.0f),
            Secondary: new Color(0.36f, 0.22f, 0.94f, 1.0f),
            DarkAccent: new Color(0.10f, 0.06f, 0.28f, 1.0f),
            LightColor: new Color(0.78f, 0.56f, 1.00f, 1.0f)),
        new(
            Core: new Color(0.96f, 1.00f, 0.96f, 1.0f),
            Primary: new Color(0.56f, 0.98f, 0.84f, 1.0f),
            Secondary: new Color(0.96f, 0.54f, 0.88f, 1.0f),
            DarkAccent: new Color(0.08f, 0.20f, 0.22f, 1.0f),
            LightColor: new Color(0.76f, 1.00f, 0.92f, 1.0f))
    };

    private static readonly VfxPalette PrismCrystalPalette = new(
        Core: new Color(1.00f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.78f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.96f, 0.56f, 0.94f, 1.0f),
        DarkAccent: new Color(0.16f, 0.12f, 0.32f, 1.0f),
        LightColor: new Color(0.92f, 0.88f, 1.00f, 1.0f));

    private struct KaleidoscopeRing
    {
        public MeshInstance3D Node;
        public StandardMaterial3D Material;
        public VfxPalette Palette;
        public Vector3 BaseTilt;
        public float SpinSpeed;
        public float Delay;
    }

    private struct TilePrismSpec
    {
        public Vector3 GroundPos;
        public MeshInstance3D MiniRing;
        public StandardMaterial3D RingMaterial;
        public VfxPalette Palette;
        public float Delay;
        public bool BurstSpawned;
    }

    private readonly KaleidoscopeRing[] _prismRings = new KaleidoscopeRing[KaleidoscopeRingCount];
    private readonly List<TilePrismSpec> _tilePrisms = new();

    private float _scale;
    private Vector3 _prismApexPos;
    private Node3D? _prismPivot;
    private Material? _prismUpperMat;
    private Material? _prismLowerMat;
    private MeshInstance3D? _groundSeal;
    private OmniLight3D? _rainbowLight;
    private bool _shatterBurstSpawned;
    private bool _dissolveSparklesSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _prismApexPos = Context.TargetPos + Vector3.Up * (1.95f * _scale);
        _shatterBurstSpawned = false;
        _dissolveSparklesSpawned = false;

        _groundSeal = VfxPrimitives.CreateRuneSeal(1.15f * _scale, PrismCrystalPalette, starPoints: 8, spinSpeed: 1.2f, emission: 2.3f);
        _groundSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_groundSeal);

        // Glowing double-ended faceted diamond crystal high above TargetPos
        _prismPivot = new Node3D
        {
            Position = _prismApexPos
        };
        AddChild(_prismPivot);

        ArrayMesh halfCrystal = VfxPrimitives.CreateCrystalSpikeMesh(0.36f * _scale, 0.72f * _scale, sides: 6);
        _prismUpperMat = VfxPrimitives.CreateCrystalMaterial(PrismCrystalPalette, alpha: 0.92f, emission: 1.5f);
        _prismLowerMat = VfxPrimitives.CreateCrystalMaterial(IridescentPalettes[1], alpha: 0.92f, emission: 1.5f);

        MeshInstance3D upperHalf = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _prismUpperMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _prismPivot.AddChild(upperHalf);

        MeshInstance3D lowerHalf = new()
        {
            Mesh = halfCrystal,
            MaterialOverride = _prismLowerMat,
            Rotation = new Vector3(Mathf.Pi, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _prismPivot.AddChild(lowerHalf);

        // Kaleidoscope of 5 iridescent tilted prism rings blossoming over the battlefield
        for (int i = 0; i < KaleidoscopeRingCount; i++)
        {
            VfxPalette pal = IridescentPalettes[i % IridescentPalettes.Length];
            float innerR = (0.72f + i * 0.24f) * _scale;
            float outerR = innerR + 0.13f * _scale;

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(innerR, outerR, pal, emission: 3.1f);
            ring.Position = Context.TargetPos + Vector3.Up * ((1.15f + i * 0.09f) * _scale);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(pal.Primary, 3.1f);
            ring.MaterialOverride = mat;

            float tiltAngle = 0.42f + 0.18f * i;
            float yawAngle = i * (Mathf.Tau / KaleidoscopeRingCount);
            _prismRings[i] = new KaleidoscopeRing
            {
                Node = ring,
                Material = mat,
                Palette = pal,
                BaseTilt = new Vector3(
                    Mathf.Sin(yawAngle) * tiltAngle,
                    yawAngle,
                    Mathf.Cos(yawAngle) * tiltAngle),
                SpinSpeed = ((i % 2 == 0) ? 1.0f : -1.0f) * (1.8f + i * 0.45f),
                Delay = i * 0.07f
            };
        }

        // Per-tile mini ascending prism rings for every position in GetImpactPoints() (up to 10)
        _tilePrisms.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, MaxImpactTiles);
        for (int i = 0; i < count; i++)
        {
            VfxPalette tilePal = IridescentPalettes[(i + 1) % IridescentPalettes.Length];
            MeshInstance3D miniRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.44f * _scale, tilePal, emission: 3.2f);
            miniRing.Visible = false;
            AddChild(miniRing);

            StandardMaterial3D miniMat = miniRing.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(tilePal.Primary, 3.2f);
            miniRing.MaterialOverride = miniMat;

            _tilePrisms.Add(new TilePrismSpec
            {
                GroundPos = impactPoints[i],
                MiniRing = miniRing,
                RingMaterial = miniMat,
                Palette = tilePal,
                Delay = i * 0.032f,
                BurstSpawned = false
            });
        }

        _rainbowLight = VfxPrimitives.CreateDynamicLight(PrismCrystalPalette.LightColor, energy: 2.0f, range: 8.5f * _scale);
        _rainbowLight.Position = _prismApexPos;
        AddChild(_rainbowLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.28f, -2.0f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGroundSeal(t);
        UpdatePrismDiamond(t);
        UpdateKaleidoscopeRings(t);
        UpdateTilePrismCascades(t);
        UpdateDissolveSparkles(t);
        UpdateRainbowLight(t);
    }

    private void UpdateGroundSeal(float t)
    {
        if (_groundSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.28f));
        float fade = 1.0f - VfxKit.SmoothStep(1.45f, 2.05f, t);
        _groundSeal.Visible = fade > 0.01f;
        _groundSeal.Scale = Vector3.One * reveal;
        VfxPrimitives.SetShaderParam(_groundSeal, "progress", reveal);
        VfxPrimitives.SetShaderParam(_groundSeal, "emission_strength", 2.3f * fade);
    }

    private void UpdatePrismDiamond(float t)
    {
        if (_prismPivot is null)
        {
            return;
        }

        if (t >= ImpactTime)
        {
            _prismPivot.Visible = false;
            if (!_shatterBurstSpawned)
            {
                _shatterBurstSpawned = true;
                SpawnPrismShatterBurst();
            }
            return;
        }

        _prismPivot.Visible = true;
        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.34f));
        float chargeU = VfxKit.Clamp01((t - Phase1End) / (ImpactTime - Phase1End));
        float pulse = 1.0f + 0.16f * Mathf.Sin(t * 16.0f) * chargeU;
        float bob = Mathf.Sin(t * 3.8f) * 0.10f * _scale;

        _prismPivot.Position = _prismApexPos + Vector3.Up * bob;
        _prismPivot.Scale = Vector3.One * (appear * pulse);
        _prismPivot.Rotation = new Vector3(
            0.14f * Mathf.Sin(t * 2.4f),
            t * (2.6f + 6.5f * chargeU),
            0.14f * Mathf.Cos(t * 2.1f));

        float emission = 1.5f + 1.6f * chargeU;
        if (_prismUpperMat is ShaderMaterial smTop)
        {
            smTop.SetShaderParameter("emission_strength", emission);
        }
        if (_prismLowerMat is ShaderMaterial smBot)
        {
            smBot.SetShaderParameter("emission_strength", emission);
        }
    }

    private void UpdateKaleidoscopeRings(float t)
    {
        for (int i = 0; i < KaleidoscopeRingCount; i++)
        {
            KaleidoscopeRing ring = _prismRings[i];
            float localT = t - ring.Delay;
            if (localT <= 0.0f)
            {
                ring.Node.Visible = false;
                continue;
            }

            float openU = VfxKit.EaseOutBack(VfxKit.Clamp01(localT / 0.45f));
            float phase3U = VfxKit.Clamp01((t - ShatterEnd) / (Duration - ShatterEnd));
            float phase3Expand = Mathf.Lerp(1.0f, 1.85f, VfxKit.EaseOutCubic(phase3U));
            float fade = 1.0f - VfxKit.SmoothStep(ShatterEnd, Duration, t);

            ring.Node.Visible = fade > 0.01f;
            float hueMix = 0.5f + 0.5f * Mathf.Sin(t * 4.2f + i * 1.15f);
            Color tint = ring.Palette.Primary.Lerp(ring.Palette.Core, hueMix * 0.55f);

            float ringScale = openU * phase3Expand;
            ring.Node.Scale = Vector3.One * ringScale;
            ring.Node.Rotation = new Vector3(
                ring.BaseTilt.X + Mathf.Sin(t * 1.4f + i) * 0.18f,
                ring.BaseTilt.Y + t * ring.SpinSpeed,
                ring.BaseTilt.Z + Mathf.Cos(t * 1.3f + i) * 0.18f);

            float impactBoost = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f) * 2.2f : 0.0f;
            ring.Material.AlbedoColor = new Color(tint.R, tint.G, tint.B, fade * 0.90f);
            ring.Material.EmissionEnergyMultiplier = (3.1f + impactBoost) * fade;
        }
    }

    private void UpdateTilePrismCascades(float t)
    {
        const float cascadeStart = 0.92f;
        const float ringClimbDuration = 0.85f;

        for (int i = 0; i < _tilePrisms.Count; i++)
        {
            TilePrismSpec spec = _tilePrisms[i];
            float burstTime = ImpactTime + spec.Delay;

            if (t >= burstTime && !spec.BurstSpawned)
            {
                spec.BurstSpawned = true;
                _tilePrisms[i] = spec;
                SpawnTileCrystalCascade(spec.GroundPos, spec.Palette);
            }

            float ringAge = t - (cascadeStart + spec.Delay);
            if (ringAge <= 0.0f || ringAge >= ringClimbDuration)
            {
                spec.MiniRing.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(ringAge / ringClimbDuration);
            float easeU = VfxKit.EaseOutCubic(u);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.20f);

            spec.MiniRing.Visible = alpha > 0.01f;
            spec.MiniRing.Position = spec.GroundPos + Vector3.Up * (Mathf.Lerp(0.10f, 1.90f, easeU) * _scale);
            float s = Mathf.Lerp(0.75f, 1.45f, easeU);
            spec.MiniRing.Scale = new Vector3(s, 1.0f, s);
            spec.MiniRing.Rotation = new Vector3(0.12f * Mathf.Sin(u * Mathf.Tau), u * 3.5f + i, 0.12f * Mathf.Cos(u * Mathf.Tau));

            Color c = spec.Palette.Primary.Lerp(spec.Palette.Core, 0.35f);
            spec.RingMaterial.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
            spec.RingMaterial.EmissionEnergyMultiplier = 3.2f * alpha;
        }
    }

    private void UpdateDissolveSparkles(float t)
    {
        if (t < ShatterEnd || _dissolveSparklesSpawned)
        {
            return;
        }

        _dissolveSparklesSpawned = true;
        CpuParticles3D floatSparkles = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.68f,
            speedMin: 0.8f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: new Color(1.00f, 0.96f, 0.86f, 1.0f),
            endColor: new Color(0.56f, 0.94f, 1.00f, 0.0f),
            gravity: new Vector3(0.0f, 0.8f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        floatSparkles.Position = Context.TargetPos + Vector3.Up * (1.65f * _scale);
        AddChild(floatSparkles);
    }

    private void UpdateRainbowLight(float t)
    {
        if (_rainbowLight is null)
        {
            return;
        }

        float cycle = t * 3.4f;
        int idxA = Mathf.FloorToInt(cycle) % IridescentPalettes.Length;
        int idxB = (idxA + 1) % IridescentPalettes.Length;
        float frac = cycle - Mathf.Floor(cycle);
        _rainbowLight.LightColor = IridescentPalettes[idxA].LightColor.Lerp(IridescentPalettes[idxB].LightColor, frac);

        float phase1 = VfxKit.SmoothStep(0.0f, Phase1End, t) * 2.2f;
        float impactSpike = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.05f, 0.38f) * 5.2f : 0.0f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(ShatterEnd, Duration, t);
        _rainbowLight.LightEnergy = (phase1 + impactSpike) * fadeOut;
    }

    private void SpawnPrismShatterBurst()
    {
        CpuParticles3D shatter = VfxPrimitives.CreateParticleBurst(
            count: 38,
            lifetime: 0.72f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: new Color(1.00f, 0.95f, 0.82f, 1.0f),
            endColor: new Color(0.40f, 0.94f, 1.00f, 0.0f),
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        shatter.Position = _prismApexPos;
        AddChild(shatter);
    }

    private void SpawnTileCrystalCascade(Vector3 groundPos, VfxPalette tilePalette)
    {
        Color pastelGold = new(1.00f, 0.94f, 0.72f, 1.0f);
        Color pastelCyan = new(0.62f, 0.98f, 1.00f, 1.0f);

        CpuParticles3D crystalBurst = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.75f,
            speedMin: 1.6f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: pastelGold,
            endColor: tilePalette.Primary.Lerp(pastelCyan, 0.5f),
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        crystalBurst.Position = groundPos + Vector3.Up * (0.45f * _scale);
        AddChild(crystalBurst);
    }
}
