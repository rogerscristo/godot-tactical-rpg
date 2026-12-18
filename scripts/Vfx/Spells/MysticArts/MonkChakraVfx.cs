using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Monk Chakra VFX: an 8-petal lotus-gold seal blooms beneath the caster as 8 elongated
/// golden-emerald chi petals spiral inward to the caster's core, erupting into a radiant amber-emerald
/// cross-shaped healing pulse across the 5-tile Monk cross with vertical restorative light pillars,
/// rising gold-green star sparks, and a serene ascending golden halo.
/// </summary>
[VfxSpell("monk_chakra")]
public partial class MonkChakraVfx : VfxBaseEffect
{
    private const int ChiPetalCount = 8;
    private const int CrossArmCount = 4;
    private const int CrossRibbonSamples = 8;
    private const int MaxHealedTiles = 9;

    private sealed class HealedTileRig
    {
        public Vector3 BasePos;
        public MeshInstance3D LightPillar = null!;
        public MeshInstance3D PulseRing = null!;
        public CpuParticles3D StarSparks = null!;
    }

    private readonly MeshInstance3D[] _chiPetals = new MeshInstance3D[ChiPetalCount];
    private readonly float[] _petalStartAngles = new float[ChiPetalCount];
    private readonly MeshInstance3D[] _crossRibbons = new MeshInstance3D[CrossArmCount];
    private readonly Vector3[] _crossRibbonPoints = new Vector3[CrossRibbonSamples];
    private readonly List<HealedTileRig> _tileRigs = new();

    private VfxPalette _lotusGoldPalette;
    private VfxPalette _emeraldChiPalette;
    private MeshInstance3D? _lotusSeal;
    private MeshInstance3D? _chiCore;
    private MeshInstance3D? _crossMark;
    private MeshInstance3D? _sereneHalo;
    private OmniLight3D? _dynamicLight;

    private Vector3 _chiCenter;
    private Vector3 _crossOrigin;
    private float _scale;
    private bool _pulseStartBurst;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.0f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _chiCenter = Context.CasterPos + Vector3.Up * (0.9f * _scale);
        _pulseStartBurst = false;

        _lotusGoldPalette = new VfxPalette(
            Core: new Color(1.00f, 0.98f, 0.84f, 1.0f),
            Primary: new Color(1.00f, 0.80f, 0.24f, 1.0f),
            Secondary: new Color(0.96f, 0.56f, 0.14f, 1.0f),
            DarkAccent: new Color(0.28f, 0.16f, 0.04f, 1.0f),
            LightColor: new Color(1.00f, 0.90f, 0.52f, 1.0f));

        _emeraldChiPalette = new VfxPalette(
            Core: new Color(0.84f, 1.00f, 0.88f, 1.0f),
            Primary: new Color(0.10f, 0.68f, 0.38f, 1.0f),
            Secondary: new Color(0.04f, 0.34f, 0.22f, 1.0f),
            DarkAccent: new Color(0.02f, 0.14f, 0.08f, 1.0f),
            LightColor: new Color(0.46f, 0.94f, 0.64f, 1.0f));

        List<Vector3> healedTiles = CollectUniqueImpactPoints();
        _crossOrigin = InferCrossOrigin(healedTiles);

        // Phase 1: Warm lotus-gold 8-petal floor seal under CasterPos
        _lotusSeal = VfxPrimitives.CreateRuneSeal(1.45f * _scale, _lotusGoldPalette, starPoints: 8, spinSpeed: 0.75f, emission: 2.6f);
        _lotusSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_lotusSeal, "ring_count", 3.0f);
        AddChild(_lotusSeal);

        // Central chi convergence orb
        _chiCore = VfxPrimitives.CreateEnergySphere(0.36f * _scale, _lotusGoldPalette, emission: 3.4f, displaceAmp: 0.05f);
        _chiCore.Position = _chiCenter;
        _chiCore.Visible = false;
        AddChild(_chiCore);

        // 8 luminous golden-emerald chi petals drawing inward
        for (int i = 0; i < ChiPetalCount; i++)
        {
            _petalStartAngles[i] = (i / (float)ChiPetalCount) * Mathf.Tau;
            VfxPalette petalPal = (i % 2 == 0) ? _lotusGoldPalette : _emeraldChiPalette;
            MeshInstance3D petal = VfxPrimitives.CreateEnergySphere(0.14f * _scale, petalPal, emission: 3.6f, displaceAmp: 0.02f);
            petal.Visible = false;
            AddChild(petal);
            _chiPetals[i] = petal;
        }

        // Phase 2: Cross-shaped amber-emerald pulse ground mark & 4 cardinal cross ribbons
        _crossMark = VfxPrimitives.CreateGroundMark(2.25f * _scale, _emeraldChiPalette, patternType: 2, emission: 2.4f);
        _crossMark.Position = _crossOrigin + new Vector3(0.0f, 0.05f, 0.0f);
        _crossMark.Visible = false;
        AddChild(_crossMark);

        for (int i = 0; i < CrossArmCount; i++)
        {
            VfxPalette armPal = (i % 2 == 0) ? _lotusGoldPalette : _emeraldChiPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(armPal, emission: 3.3f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.34f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _crossRibbons[i] = ribbon;
        }

        // Per-tile restorative light pillars, shock rings, and rising gold-green star sparks
        _tileRigs.Clear();
        int rigCount = Mathf.Min(healedTiles.Count, MaxHealedTiles);
        for (int i = 0; i < rigCount; i++)
        {
            Vector3 tilePos = healedTiles[i];
            VfxPalette tilePal = (i % 2 == 0) ? _emeraldChiPalette : _lotusGoldPalette;

            MeshInstance3D pillar = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.24f * _scale,
                bottomRadius: 0.40f * _scale,
                height: 2.45f * _scale,
                palette: tilePal,
                emission: 1.45f,
                scroll: new Vector2(0.18f, -1.65f));
            pillar.Position = tilePos + new Vector3(0.0f, 1.22f * _scale, 0.0f);
            VfxPrimitives.SetShaderParam(pillar, "alpha_scale", 0.0f);
            VfxPrimitives.SetShaderParam(pillar, "fresnel_power", 1.85f);
            VfxPrimitives.SetShaderParam(pillar, "hollow_center", 0.70f);
            VfxPrimitives.SetShaderParam(pillar, "vertical_fade", 0.32f);
            pillar.Visible = false;
            AddChild(pillar);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.58f * _scale, _lotusGoldPalette, emission: 3.0f);
            ring.Position = tilePos + new Vector3(0.0f, 0.07f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            CpuParticles3D sparks = VfxPrimitives.CreateContinuousParticles(
                count: 16,
                lifetime: 0.85f,
                speedMin: 0.65f * _scale,
                speedMax: 1.55f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: _lotusGoldPalette.Core,
                endColor: _emeraldChiPalette.Primary,
                gravity: new Vector3(0.0f, 1.45f * _scale, 0.0f),
                direction: Vector3.Up,
                spread: 32.0f,
                starSprite: true,
                additive: true);
            sparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
            sparks.EmissionRingRadius = 0.56f * _scale;
            sparks.EmissionRingInnerRadius = 0.18f * _scale;
            sparks.EmissionRingHeight = 0.30f * _scale;
            sparks.Position = tilePos + new Vector3(0.0f, 0.25f * _scale, 0.0f);
            sparks.Emitting = false;
            AddChild(sparks);

            _tileRigs.Add(new HealedTileRig
            {
                BasePos = tilePos,
                LightPillar = pillar,
                PulseRing = ring,
                StarSparks = sparks
            });
        }

        // Phase 3: Serene golden halo floating upward
        _sereneHalo = VfxPrimitives.CreateShockRing(0.56f * _scale, 0.86f * _scale, _lotusGoldPalette, emission: 2.9f);
        _sereneHalo.Position = _chiCenter;
        _sereneHalo.Visible = false;
        AddChild(_sereneHalo);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_lotusGoldPalette.LightColor, energy: 2.0f, range: 7.5f * _scale);
        _dynamicLight.Position = _chiCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Shake(0.10f, 0.18f);

        for (int i = 0; i < _tileRigs.Count; i++)
        {
            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: 18,
                lifetime: 0.72f,
                speedMin: 1.1f * _scale,
                speedMax: 2.8f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.17f * _scale,
                startColor: _lotusGoldPalette.Core,
                endColor: _emeraldChiPalette.Primary,
                gravity: new Vector3(0.0f, 1.35f * _scale, 0.0f),
                spread: 110.0f,
                starSprite: true,
                additive: true);
            burst.Position = _tileRigs[i].BasePos + Vector3.Up * (0.40f * _scale);
            AddChild(burst);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1LotusAndPetals(t);
        UpdatePhase2CrossPulseAndPillars(t);
        UpdatePhase3SereneHalo(t);
        UpdateDynamicLight(t);
    }

    private void UpdatePhase1LotusAndPetals(float t)
    {
        if (_lotusSeal is not null)
        {
            float enter = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.24f));
            float exit = 1.0f - VfxKit.SmoothStep(1.25f, 1.65f, t);
            float prog = enter * exit;
            _lotusSeal.Visible = prog > 0.01f;
            _lotusSeal.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, enter);
            _lotusSeal.Rotation = new Vector3(0.0f, t * 0.65f, 0.0f);
            VfxPrimitives.SetShaderParam(_lotusSeal, "progress", prog);
            VfxPrimitives.SetShaderParam(_lotusSeal, "emission_strength", 2.6f * (0.7f + 0.5f * VfxKit.Span(t, 0.15f, 0.90f, 0.25f)) * exit);
        }

        // 8 chi petals draw inward toward CasterPos + Up * 0.9f during 0.0 - 0.65s
        float gatherU = VfxKit.Clamp01(t / 0.65f);
        float petalFadeIn = VfxKit.SmoothStep(0.0f, 0.12f, t);
        float petalFadeOut = 1.0f - VfxKit.SmoothStep(0.54f, 0.67f, t);
        float petalAlpha = petalFadeIn * petalFadeOut;
        float radiusCurve = Mathf.Lerp(2.15f, 0.12f, VfxKit.EaseInCubic(gatherU)) * _scale;
        float heightCurve = Mathf.Lerp(0.32f, 0.90f, VfxKit.EaseOutCubic(gatherU)) * _scale;

        for (int i = 0; i < ChiPetalCount; i++)
        {
            MeshInstance3D petal = _chiPetals[i];
            if (t > 0.68f || petalAlpha <= 0.01f)
            {
                petal.Visible = false;
                continue;
            }

            petal.Visible = true;
            float spiralAngle = _petalStartAngles[i] + gatherU * 1.45f;
            float bob = Mathf.Sin(gatherU * Mathf.Pi * 2.0f + i * 0.75f) * (0.14f * _scale) * (1.0f - gatherU);
            Vector3 offset = new(
                Mathf.Cos(spiralAngle) * radiusCurve,
                heightCurve + bob,
                Mathf.Sin(spiralAngle) * radiusCurve);
            Vector3 worldPos = Context.CasterPos + offset;

            Vector3 inwardDir = (_chiCenter - worldPos);
            Vector3 flatDir = new(inwardDir.X, 0.0f, inwardDir.Z);
            float yaw = flatDir.LengthSquared() > 1e-5f ? Mathf.Atan2(flatDir.X, flatDir.Z) : spiralAngle;

            // Subtle elongated lotus petal silhouette pointing toward the caster core
            float grow = (0.65f + 0.50f * Mathf.Sin(gatherU * Mathf.Pi)) * petalAlpha;
            petal.Position = worldPos;
            petal.Rotation = new Vector3(0.42f, yaw, 0.0f);
            petal.Scale = new Vector3(0.55f * grow, 1.65f * grow, 0.55f * grow);
            VfxPrimitives.SetShaderParam(petal, "alpha_scale", petalAlpha * 0.92f);
            VfxPrimitives.SetShaderParam(petal, "emission_strength", 3.6f * (0.8f + 0.7f * gatherU));
        }

        if (_chiCore is not null)
        {
            float coreGrow = VfxKit.SmoothStep(0.18f, 0.65f, t);
            float coreBurst = VfxKit.Bell(t - 0.65f, 0.08f, 0.25f);
            float coreVis = (t < 0.65f ? coreGrow * 0.7f : coreBurst * 1.35f);
            _chiCore.Visible = coreVis > 0.01f && t < 1.15f;
            _chiCore.Position = _chiCenter;
            _chiCore.Scale = Vector3.One * (0.35f + 1.15f * coreVis);
            VfxPrimitives.SetShaderParam(_chiCore, "alpha_scale", VfxKit.Clamp01(coreVis));
        }
    }

    private void UpdatePhase2CrossPulseAndPillars(float t)
    {
        if (t >= 0.65f && !_pulseStartBurst)
        {
            _pulseStartBurst = true;
            CpuParticles3D pulseBurst = VfxPrimitives.CreateParticleBurst(
                count: 24,
                lifetime: 0.62f,
                speedMin: 1.8f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.15f * _scale,
                startColor: _lotusGoldPalette.Core,
                endColor: _emeraldChiPalette.Primary,
                gravity: new Vector3(0.0f, 0.9f * _scale, 0.0f),
                spread: 135.0f,
                starSprite: true,
                additive: true);
            pulseBurst.Position = _chiCenter;
            AddChild(pulseBurst);
        }

        // Cross-shaped amber-emerald pulse radiating outward during 0.65 - 1.50s
        float crossU = VfxKit.Clamp01((t - 0.65f) / 0.50f);
        float crossAlpha = VfxKit.Span(t, 0.65f, 1.48f, 0.20f);

        if (_crossMark is not null)
        {
            _crossMark.Visible = t >= 0.65f && crossAlpha > 0.01f;
            _crossMark.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.15f, VfxKit.EaseOutCubic(crossU));
            VfxPrimitives.SetShaderParam(_crossMark, "progress", VfxKit.EaseOutCubic(crossU));
            VfxPrimitives.SetShaderParam(_crossMark, "fade", crossAlpha);
        }

        Vector3[] cardinals =
        {
            Vector3.Forward,
            Vector3.Back,
            Vector3.Right,
            Vector3.Left
        };

        float armLen = Mathf.Lerp(0.25f, 2.35f, VfxKit.EaseOutCubic(crossU)) * _scale;
        float ribbonFade = VfxKit.Span(t, 0.65f, 1.35f, 0.18f);
        for (int arm = 0; arm < CrossArmCount; arm++)
        {
            MeshInstance3D ribbon = _crossRibbons[arm];
            if (t < 0.65f || ribbonFade <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            for (int s = 0; s < CrossRibbonSamples; s++)
            {
                float frac = s / (float)(CrossRibbonSamples - 1);
                float lift = Mathf.Sin(frac * Mathf.Pi) * (0.16f * _scale) + 0.14f * _scale;
                _crossRibbonPoints[s] = _crossOrigin + cardinals[arm] * (armLen * frac) + Vector3.Up * lift;
            }

            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", ribbonFade);
            VfxPrimitives.UpdateRibbon(
                ribbon,
                _crossRibbonPoints,
                0.38f * _scale * ribbonFade,
                0.10f * _scale * ribbonFade);
        }

        // Restorative vertical pillars, tile rings, and rising star sparks across GetImpactPoints()
        float pillarFade = VfxKit.Span(t, 0.65f, 1.52f, 0.22f);
        float pillarRise = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.65f) / 0.26f));
        float ringU = VfxKit.Clamp01((t - 0.68f) / 0.75f);
        float ringAlpha = t >= 0.68f ? (1.0f - VfxKit.EaseOutCubic(ringU)) : 0.0f;
        float ringScale = Mathf.Lerp(0.35f, 1.95f, VfxKit.EaseOutCubic(ringU));
        bool emitSparks = t >= 0.68f && t <= 1.38f;

        for (int i = 0; i < _tileRigs.Count; i++)
        {
            HealedTileRig rig = _tileRigs[i];

            if (t < 0.65f || pillarFade <= 0.01f)
            {
                rig.LightPillar.Visible = false;
            }
            else
            {
                rig.LightPillar.Visible = true;
                float breathe = 0.92f + 0.10f * Mathf.Sin(t * 7.5f + i * 1.1f);
                float radiusScale = Mathf.Lerp(0.45f, 1.0f, pillarRise) * breathe;
                rig.LightPillar.Scale = new Vector3(radiusScale, pillarRise, radiusScale);
                rig.LightPillar.Position = rig.BasePos + new Vector3(0.0f, (1.22f * pillarRise) * _scale, 0.0f);
                VfxPrimitives.SetShaderParam(rig.LightPillar, "alpha_scale", 0.42f * pillarFade);
                VfxPrimitives.SetShaderParam(rig.LightPillar, "emission_strength", 1.45f * (0.85f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.08f, 0.30f)));
            }

            if (t < 0.68f || ringAlpha <= 0.01f)
            {
                rig.PulseRing.Visible = false;
            }
            else
            {
                rig.PulseRing.Visible = true;
                rig.PulseRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                if (rig.PulseRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(_lotusGoldPalette.Core.R, _lotusGoldPalette.Core.G, _lotusGoldPalette.Core.B, ringAlpha * 0.90f);
                }
            }

            rig.StarSparks.Emitting = emitSparks;
        }
    }

    private void UpdatePhase3SereneHalo(float t)
    {
        if (_sereneHalo is null)
        {
            return;
        }

        if (t < 1.35f)
        {
            _sereneHalo.Visible = false;
            return;
        }

        float haloU = VfxKit.Clamp01((t - 1.35f) / (Duration - 1.35f));
        float fadeIn = VfxKit.SmoothStep(1.35f, 1.54f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.70f, Duration, t);
        float alpha = fadeIn * fadeOut;

        _sereneHalo.Visible = alpha > 0.01f;
        float floatY = Mathf.Lerp(0.90f, 2.75f, VfxKit.EaseOutCubic(haloU)) * _scale;
        float radiusScale = Mathf.Lerp(0.78f, 1.35f, VfxKit.EaseOutCubic(haloU));
        _sereneHalo.Position = Context.CasterPos + Vector3.Up * floatY;
        _sereneHalo.Scale = new Vector3(radiusScale, 1.0f, radiusScale);
        _sereneHalo.Rotation = new Vector3(0.0f, t * 0.9f, 0.0f);

        if (_sereneHalo.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(_lotusGoldPalette.Core.R, _lotusGoldPalette.Core.G, _lotusGoldPalette.Core.B, alpha);
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float gather = VfxKit.Span(t, 0.0f, 0.65f, 0.22f) * 2.0f;
        float pulse = VfxKit.Bell(t - 0.65f, 0.16f, 0.48f) * 4.4f;
        float serene = VfxKit.Span(t, 1.35f, Duration, 0.24f) * 1.4f;
        _dynamicLight.LightColor = _lotusGoldPalette.LightColor.Lerp(_emeraldChiPalette.LightColor, 0.35f * VfxKit.Span(t, 0.65f, 1.45f, 0.2f));
        _dynamicLight.LightEnergy = gather + pulse + serene;
        _dynamicLight.Position = _chiCenter + Vector3.Up * (0.4f * _scale * VfxKit.Clamp01((t - 1.35f) / 0.65f));
    }

    private List<Vector3> CollectUniqueImpactPoints()
    {
        IReadOnlyList<Vector3> source = GetImpactPoints();
        List<Vector3> unique = new(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            Vector3 pt = source[i];
            bool duplicate = false;
            for (int j = 0; j < unique.Count; j++)
            {
                if (unique[j].DistanceSquaredTo(pt) < 0.04f)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                unique.Add(pt);
            }
        }

        if (unique.Count == 0)
        {
            unique.Add(Context.CasterPos);
        }

        return unique;
    }

    private Vector3 InferCrossOrigin(List<Vector3> tiles)
    {
        if (tiles.Count <= 1)
        {
            return tiles.Count == 1 ? tiles[0] : Context.CasterPos;
        }

        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < tiles.Count; i++)
        {
            sum += tiles[i];
        }

        return sum / tiles.Count;
    }
}
