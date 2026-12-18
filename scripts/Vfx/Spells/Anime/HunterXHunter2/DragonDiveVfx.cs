using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Zeno Zoldyck's Dragon Dive (Rain of Golden Aura Spears) VFX:
/// a soaring luminous Golden Aura Dragon with serpentine spine, glowing head orb, and flowing whisker
/// ribbons spirals high above the battlefield, shattering at 0.85s in a blinding sky flash into 24
/// blazing golden Nen dragon-spears raining furiously straight down across every affected tile with
/// golden shock rings, ground cracks, and gold-white star sparks before dissolving into golden motes.
/// </summary>
[VfxSpell("dragon_dive")]
public partial class DragonDiveVfx : VfxBaseEffect
{
    private const int SpearCount = 24;
    private const int DragonSpineSamples = 28;
    private const int WhiskerSamples = 14;
    private const int SpearTrailSamples = 10;
    private const float ShatterTime = 0.85f;
    private const float DissolveStartTime = 2.10f;

    private static readonly VfxPalette DragonGoldPalette = new(
        Core: new Color(1.00f, 0.99f, 0.86f, 1.0f),
        Primary: new Color(1.00f, 0.82f, 0.22f, 1.0f),
        Secondary: new Color(0.96f, 0.54f, 0.10f, 1.0f),
        DarkAccent: new Color(0.28f, 0.16f, 0.02f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.48f, 1.0f));

    private static readonly VfxPalette WhiteGoldFlashPalette = new(
        Core: new Color(1.00f, 1.00f, 0.96f, 1.0f),
        Primary: new Color(1.00f, 0.94f, 0.62f, 1.0f),
        Secondary: new Color(0.88f, 0.64f, 0.16f, 1.0f),
        DarkAccent: new Color(0.24f, 0.16f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.96f, 0.78f, 1.0f));

    private sealed class SpearSpec
    {
        public required MeshInstance3D SpearMesh { get; init; }
        public required Material SpearMat { get; init; }
        public required MeshInstance3D StreakRibbon { get; init; }
        public required MeshInstance3D ImpactRing { get; init; }
        public required Vector3 SkyPos { get; init; }
        public required Vector3 LandPos { get; init; }
        public required Vector3 FallDir { get; init; }
        public required int TileIndex { get; init; }
        public required float StartTime { get; init; }
        public required float LandTime { get; init; }
        public bool ImpactSpawned { get; set; }
    }

    private sealed class TileCrackSlot
    {
        public required MeshInstance3D CrackMark { get; init; }
        public float ActivateTime { get; set; } = float.MaxValue;
    }

    private readonly List<SpearSpec> _spears = new();
    private readonly List<TileCrackSlot> _tileCracks = new();
    private readonly Vector3[] _spinePoints = new Vector3[DragonSpineSamples];
    private readonly Vector3[] _whiskerLeftPoints = new Vector3[WhiskerSamples];
    private readonly Vector3[] _whiskerRightPoints = new Vector3[WhiskerSamples];
    private readonly Vector3[] _spearTrailPoints = new Vector3[SpearTrailSamples];

    private MeshInstance3D? _dragonSpineRibbon;
    private MeshInstance3D? _dragonSpineCoreRibbon;
    private MeshInstance3D? _dragonHeadOrb;
    private MeshInstance3D? _dragonHornLeft;
    private MeshInstance3D? _dragonHornRight;
    private MeshInstance3D? _whiskerLeft;
    private MeshInstance3D? _whiskerRight;
    private MeshInstance3D? _skyAuraSeal;

    private MeshInstance3D? _shatterFlashOrb;
    private MeshInstance3D? _shatterShockRing;
    private MeshInstance3D? _mainImpactRing;

    private CpuParticles3D? _dragonSkyMotes;
    private CpuParticles3D? _dissolveMotes;
    private OmniLight3D? _skyLight;
    private OmniLight3D? _groundLight;

    private Vector3 _skyCenter;
    private float _scale;
    private bool _shatterBurstSpawned;
    private bool _dissolveMotesStarted;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.75f;
        ImpactTime = 1.25f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _skyCenter = Context.TargetPos + Vector3.Up * (4.4f * _scale);
        _shatterBurstSpawned = false;
        _dissolveMotesStarted = false;

        SetupGoldenDragon();
        SetupSkyShatterAndCracks();
        SetupDragonSpears();
        SetupParticlesAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.54f, 0.45f, -3.0f);

        CpuParticles3D centralSparks = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.78f,
            speedMin: 2.6f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: WhiteGoldFlashPalette.Core,
            endColor: DragonGoldPalette.Primary,
            gravity: new Vector3(0.0f, -2.6f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        centralSparks.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(centralSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f && !_shatterBurstSpawned && t >= ShatterTime)
        {
            _shatterBurstSpawned = true;
            SpawnSkyShatterBurst(EvaluateDragonHeadPos(ShatterTime));
        }

        if (dt > 0.0f && !_dissolveMotesStarted && t >= DissolveStartTime)
        {
            _dissolveMotesStarted = true;
            if (_dissolveMotes is not null)
            {
                _dissolveMotes.Emitting = true;
            }
        }

        UpdateGoldenDragon(t);
        UpdateSkyShatter(t);
        UpdateDragonSpears(t, dt);
        UpdateTileCracksAndMainRing(t);
        UpdateParticlesAndLights(t);
    }

    private void SetupGoldenDragon()
    {
        _skyAuraSeal = VfxPrimitives.CreateRuneSeal(2.6f * _scale, DragonGoldPalette, starPoints: 8, spinSpeed: 1.4f, emission: 2.8f);
        _skyAuraSeal.Position = _skyCenter - Vector3.Up * (0.25f * _scale);
        VfxPrimitives.SetShaderParam(_skyAuraSeal, "ring_count", 2.0f);
        AddChild(_skyAuraSeal);

        _dragonSpineRibbon = VfxPrimitives.CreateDynamicRibbon(DragonGoldPalette, emission: 3.8f, jitterAmp: 0.045f);
        VfxPrimitives.SetShaderParam(_dragonSpineRibbon, "core_width", 0.34f);
        VfxPrimitives.SetShaderParam(_dragonSpineRibbon, "scroll_speed", 5.2f);
        AddChild(_dragonSpineRibbon);

        _dragonSpineCoreRibbon = VfxPrimitives.CreateDynamicRibbon(WhiteGoldFlashPalette, emission: 4.4f, jitterAmp: 0.02f);
        VfxPrimitives.SetShaderParam(_dragonSpineCoreRibbon, "core_width", 0.45f);
        AddChild(_dragonSpineCoreRibbon);

        _dragonHeadOrb = VfxPrimitives.CreateEnergySphere(0.42f * _scale, WhiteGoldFlashPalette, emission: 4.5f, displaceAmp: 0.05f);
        AddChild(_dragonHeadOrb);

        ArrayMesh hornMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f * _scale, 0.72f * _scale, sides: 5);
        Material hornMat = VfxPrimitives.CreateCrystalMaterial(DragonGoldPalette, alpha: 0.96f, emission: 3.2f);
        _dragonHornLeft = new MeshInstance3D
        {
            Mesh = hornMesh,
            MaterialOverride = hornMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _dragonHornRight = new MeshInstance3D
        {
            Mesh = hornMesh,
            MaterialOverride = hornMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_dragonHornLeft);
        AddChild(_dragonHornRight);

        _whiskerLeft = VfxPrimitives.CreateDynamicRibbon(WhiteGoldFlashPalette, emission: 3.6f, jitterAmp: 0.03f);
        _whiskerRight = VfxPrimitives.CreateDynamicRibbon(WhiteGoldFlashPalette, emission: 3.6f, jitterAmp: 0.03f);
        AddChild(_whiskerLeft);
        AddChild(_whiskerRight);
    }

    private void SetupSkyShatterAndCracks()
    {
        _shatterFlashOrb = VfxPrimitives.CreateEnergySphere(1.45f * _scale, WhiteGoldFlashPalette, emission: 5.0f, displaceAmp: 0.12f);
        _shatterFlashOrb.Position = _skyCenter;
        _shatterFlashOrb.Visible = false;
        AddChild(_shatterFlashOrb);

        _shatterShockRing = VfxPrimitives.CreateShockRing(0.55f * _scale, 1.35f * _scale, WhiteGoldFlashPalette, emission: 4.2f);
        _shatterShockRing.Position = _skyCenter;
        _shatterShockRing.Visible = false;
        AddChild(_shatterShockRing);

        _mainImpactRing = VfxPrimitives.CreateShockRing(0.45f * _scale, 1.05f * _scale, WhiteGoldFlashPalette, emission: 1.9f);
        _mainImpactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _mainImpactRing.Visible = false;
        AddChild(_mainImpactRing);

        _tileCracks.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int crackCount = Mathf.Min(impactPoints.Count, SpearCount);
        for (int i = 0; i < crackCount; i++)
        {
            MeshInstance3D crack = VfxPrimitives.CreateGroundMark(0.88f * _scale, DragonGoldPalette, patternType: 2, emission: 2.2f);
            crack.Position = impactPoints[i] + new Vector3(0.0f, 0.045f, 0.0f);
            crack.Visible = false;
            AddChild(crack);
            _tileCracks.Add(new TileCrackSlot { CrackMark = crack });
        }
    }

    private void SetupDragonSpears()
    {
        _spears.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        ArrayMesh spearMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.11f, 1.15f, 5);

        for (int i = 0; i < SpearCount; i++)
        {
            int tileIndex = i % impactPoints.Count;
            Vector3 tileCenter = impactPoints[tileIndex];

            // Spread spears slightly within each tile when multiple spears share tiles
            float angle = VfxKit.Hash(i, 17, 43) * Mathf.Tau;
            float spreadR = impactPoints.Count == 1
                ? (0.18f + 1.05f * Mathf.Sqrt(VfxKit.Hash(i, 29, 7))) * _scale
                : (0.08f + 0.34f * Mathf.Sqrt(VfxKit.Hash(i, 29, 7))) * _scale;

            Vector3 landPos = tileCenter + new Vector3(
                Mathf.Cos(angle) * spreadR,
                0.03f,
                Mathf.Sin(angle) * spreadR);

            // Launch straight down from sky portal cluster around _skyCenter
            float skyJitterX = (VfxKit.Hash(i, 53, 11) - 0.5f) * 0.55f * _scale;
            float skyJitterZ = (VfxKit.Hash(i, 67, 19) - 0.5f) * 0.55f * _scale;
            float skyHeight = (4.2f + 0.85f * VfxKit.Hash(i, 73, 3)) * _scale;
            Vector3 skyPos = new(landPos.X + skyJitterX, tileCenter.Y + skyHeight, landPos.Z + skyJitterZ);
            Vector3 fallDir = (landPos - skyPos).Normalized();

            VfxPalette spearPal = i % 3 == 0 ? WhiteGoldFlashPalette : DragonGoldPalette;
            Material mat = VfxPrimitives.CreateCrystalMaterial(spearPal, alpha: 0.96f, emission: 2.2f);

            MeshInstance3D mesh = new()
            {
                Mesh = spearMesh,
                MaterialOverride = mat,
                Scale = Vector3.One * _scale,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(mesh);

            VfxPalette trailPal = i % 2 == 0 ? DragonGoldPalette : WhiteGoldFlashPalette;
            MeshInstance3D streak = VfxPrimitives.CreateDynamicRibbon(trailPal, emission: 3.8f, jitterAmp: 0.025f);
            VfxPrimitives.SetShaderParam(streak, "core_width", 0.38f);
            streak.Visible = false;
            AddChild(streak);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.16f * _scale, 0.38f * _scale, trailPal, emission: 3.4f);
            ring.Position = new Vector3(landPos.X, tileCenter.Y + 0.06f, landPos.Z);
            ring.Visible = false;
            AddChild(ring);

            // Staggered rapid barrage from 0.85s..1.65s; flight duration ~0.22s..0.28s
            float startTime = ShatterTime + i * 0.033f + VfxKit.Hash(i, 89, 5) * 0.02f;
            float flightDur = 0.21f + 0.06f * VfxKit.Hash(i, 97, 13);
            float landTime = Mathf.Min(2.02f, startTime + flightDur);

            if (tileIndex < _tileCracks.Count && landTime < _tileCracks[tileIndex].ActivateTime)
            {
                _tileCracks[tileIndex].ActivateTime = landTime;
            }

            _spears.Add(new SpearSpec
            {
                SpearMesh = mesh,
                SpearMat = mat,
                StreakRibbon = streak,
                ImpactRing = ring,
                SkyPos = skyPos,
                LandPos = landPos,
                FallDir = fallDir,
                TileIndex = tileIndex,
                StartTime = startTime,
                LandTime = landTime
            });
        }
    }

    private void SetupParticlesAndLights()
    {
        _dragonSkyMotes = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.65f,
            speedMin: 0.7f * _scale,
            speedMax: 2.1f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: WhiteGoldFlashPalette.Core,
            endColor: DragonGoldPalette.Primary,
            gravity: new Vector3(0.0f, 0.25f, 0.0f),
            direction: Vector3.Up,
            spread: 165.0f,
            starSprite: true,
            additive: true);
        _dragonSkyMotes.Position = _skyCenter;
        _dragonSkyMotes.Emitting = true;
        AddChild(_dragonSkyMotes);

        _dissolveMotes = VfxPrimitives.CreateContinuousParticles(
            count: 42,
            lifetime: 0.85f,
            speedMin: 0.55f * _scale,
            speedMax: 1.65f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: DragonGoldPalette.Core,
            endColor: DragonGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 1.35f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 75.0f,
            starSprite: true,
            additive: true);
        _dissolveMotes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _dissolveMotes.EmissionRingRadius = 1.65f * _scale;
        _dissolveMotes.EmissionRingInnerRadius = 0.25f * _scale;
        _dissolveMotes.EmissionRingHeight = 0.35f * _scale;
        _dissolveMotes.Position = Context.TargetPos + Vector3.Up * (0.25f * _scale);
        _dissolveMotes.Emitting = false;
        AddChild(_dissolveMotes);

        _skyLight = VfxPrimitives.CreateDynamicLight(DragonGoldPalette.LightColor, energy: 0.0f, range: 11.0f * _scale);
        _skyLight.Position = _skyCenter;
        AddChild(_skyLight);

        _groundLight = VfxPrimitives.CreateDynamicLight(WhiteGoldFlashPalette.LightColor, energy: 0.0f, range: 12.5f * _scale);
        _groundLight.Position = Context.TargetPos + Vector3.Up * (1.45f * _scale);
        AddChild(_groundLight);
    }

    private Vector3 EvaluateDragonPath(float pathTime)
    {
        float u = VfxKit.Clamp01(pathTime / ShatterTime);
        float angle = -0.6f + pathTime * 5.6f;
        float radius = Mathf.Lerp(2.9f, 1.85f, u) * _scale;
        float verticalWave = Mathf.Sin(pathTime * 6.4f) * (0.58f * _scale) + Mathf.Lerp(-0.7f, 0.45f, u) * _scale;

        return _skyCenter + new Vector3(
            Mathf.Cos(angle) * radius,
            verticalWave,
            Mathf.Sin(angle) * radius);
    }

    private Vector3 EvaluateDragonHeadPos(float t) => EvaluateDragonPath(Mathf.Min(t, ShatterTime));

    private void UpdateGoldenDragon(float t)
    {
        float dragonFade = 1.0f - VfxKit.SmoothStep(ShatterTime - 0.02f, ShatterTime + 0.14f, t);

        if (_skyAuraSeal is not null)
        {
            float sealIn = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.30f));
            float sealOut = 1.0f - VfxKit.SmoothStep(1.45f, 1.95f, t);
            float sealAlpha = sealIn * sealOut;
            _skyAuraSeal.Visible = sealAlpha > 0.01f;
            _skyAuraSeal.Scale = Vector3.One * Mathf.Lerp(0.4f, 1.15f, sealIn);
            _skyAuraSeal.Rotation = new Vector3(0.0f, t * 1.25f, 0.0f);
            VfxPrimitives.SetShaderParam(_skyAuraSeal, "progress", sealAlpha);
            VfxPrimitives.SetShaderParam(_skyAuraSeal, "emission_strength", 2.8f * sealAlpha);
        }

        if (dragonFade <= 0.01f)
        {
            if (_dragonSpineRibbon is not null) _dragonSpineRibbon.Visible = false;
            if (_dragonSpineCoreRibbon is not null) _dragonSpineCoreRibbon.Visible = false;
            if (_dragonHeadOrb is not null) _dragonHeadOrb.Visible = false;
            if (_dragonHornLeft is not null) _dragonHornLeft.Visible = false;
            if (_dragonHornRight is not null) _dragonHornRight.Visible = false;
            if (_whiskerLeft is not null) _whiskerLeft.Visible = false;
            if (_whiskerRight is not null) _whiskerRight.Visible = false;
            return;
        }

        float headTime = Mathf.Min(t, ShatterTime);
        float enterAlpha = VfxKit.SmoothStep(0.0f, 0.14f, t) * dragonFade;
        float bodyLengthTime = 0.56f;

        for (int s = 0; s < DragonSpineSamples; s++)
        {
            float frac = s / (float)(DragonSpineSamples - 1);
            float sampleTime = headTime - (1.0f - frac) * bodyLengthTime;
            Vector3 p = EvaluateDragonPath(Mathf.Max(0.0f, sampleTime));
            // Add serpentine lateral & vertical undulation along the body
            float wave = Mathf.Sin(frac * Mathf.Pi * 3.0f - t * 14.0f) * 0.22f * _scale * Mathf.Sin(frac * Mathf.Pi);
            _spinePoints[s] = p + new Vector3(0.0f, wave, 0.0f);
        }

        if (_dragonSpineRibbon is not null)
        {
            _dragonSpineRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(_dragonSpineRibbon, _spinePoints, 0.10f * _scale * enterAlpha, 0.58f * _scale * enterAlpha);
            VfxPrimitives.SetShaderParam(_dragonSpineRibbon, "alpha_scale", enterAlpha);
        }

        if (_dragonSpineCoreRibbon is not null)
        {
            _dragonSpineCoreRibbon.Visible = true;
            VfxPrimitives.UpdateRibbon(_dragonSpineCoreRibbon, _spinePoints, 0.04f * _scale * enterAlpha, 0.28f * _scale * enterAlpha);
            VfxPrimitives.SetShaderParam(_dragonSpineCoreRibbon, "alpha_scale", enterAlpha);
        }

        Vector3 headPos = _spinePoints[DragonSpineSamples - 1];
        Vector3 prevPos = _spinePoints[DragonSpineSamples - 2];
        Vector3 forward = (headPos - prevPos).LengthSquared() > 1e-6f
            ? (headPos - prevPos).Normalized()
            : Vector3.Forward;
        Vector3 right = VfxKit.HorizontalPerpendicular(forward);
        Vector3 up = right.Cross(forward).Normalized();

        if (_dragonHeadOrb is not null)
        {
            _dragonHeadOrb.Visible = true;
            _dragonHeadOrb.Position = headPos;
            _dragonHeadOrb.Scale = Vector3.One * (0.95f + 0.20f * Mathf.Sin(t * 22.0f)) * enterAlpha;
            VfxPrimitives.SetShaderParam(_dragonHeadOrb, "alpha_scale", enterAlpha);
        }

        // Swept-back dragon horns on the head
        Basis headBasis = new(right, up, -forward);
        if (_dragonHornLeft is not null && _dragonHornRight is not null)
        {
            _dragonHornLeft.Visible = true;
            _dragonHornRight.Visible = true;
            _dragonHornLeft.Transform = new Transform3D(
                headBasis.Rotated(up, -0.45f).Rotated(right, -1.15f),
                headPos - right * (0.14f * _scale) + up * (0.12f * _scale));
            _dragonHornRight.Transform = new Transform3D(
                headBasis.Rotated(up, 0.45f).Rotated(right, -1.15f),
                headPos + right * (0.14f * _scale) + up * (0.12f * _scale));
        }

        // 2 flowing whisker ribbons streaming backward from the head
        if (_whiskerLeft is not null && _whiskerRight is not null)
        {
            _whiskerLeft.Visible = true;
            _whiskerRight.Visible = true;

            for (int w = 0; w < WhiskerSamples; w++)
            {
                float frac = w / (float)(WhiskerSamples - 1);
                float flutterL = Mathf.Sin(t * 16.0f - frac * 6.5f) * 0.22f * _scale * frac;
                float flutterR = Mathf.Cos(t * 15.0f - frac * 6.2f) * 0.22f * _scale * frac;
                Vector3 back = -forward * (1.85f * frac * _scale);
                Vector3 outOffset = right * ((0.22f + 0.58f * frac) * _scale);
                Vector3 lift = up * (Mathf.Sin(frac * Mathf.Pi) * 0.25f * _scale);

                _whiskerLeftPoints[w] = headPos + back - outOffset + lift + up * flutterL;
                _whiskerRightPoints[w] = headPos + back + outOffset + lift + up * flutterR;
            }

            VfxPrimitives.UpdateRibbon(_whiskerLeft, _whiskerLeftPoints, 0.11f * _scale * enterAlpha, 0.015f * _scale * enterAlpha);
            VfxPrimitives.UpdateRibbon(_whiskerRight, _whiskerRightPoints, 0.11f * _scale * enterAlpha, 0.015f * _scale * enterAlpha);
            VfxPrimitives.SetShaderParam(_whiskerLeft, "alpha_scale", enterAlpha * 0.9f);
            VfxPrimitives.SetShaderParam(_whiskerRight, "alpha_scale", enterAlpha * 0.9f);
        }
    }

    private void UpdateSkyShatter(float t)
    {
        Vector3 shatterPos = EvaluateDragonHeadPos(ShatterTime);

        if (_shatterFlashOrb is not null)
        {
            if (t < ShatterTime - 0.03f)
            {
                _shatterFlashOrb.Visible = false;
            }
            else
            {
                float bell = VfxKit.Bell(t - ShatterTime, 0.03f, 0.18f);
                _shatterFlashOrb.Visible = bell > 0.01f;
                _shatterFlashOrb.Position = shatterPos;
                _shatterFlashOrb.Scale = Vector3.One * (0.65f + 1.85f * bell);
                VfxPrimitives.SetShaderParam(_shatterFlashOrb, "alpha_scale", VfxKit.Clamp01(bell * 1.4f));
                VfxPrimitives.SetShaderParam(_shatterFlashOrb, "emission_strength", 5.2f * bell);
            }
        }

        if (_shatterShockRing is not null)
        {
            if (t < ShatterTime)
            {
                _shatterShockRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ShatterTime) / 0.42f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.45f, 3.85f, VfxKit.EaseOutCubic(u));
                _shatterShockRing.Visible = u < 0.99f;
                _shatterShockRing.Position = shatterPos;
                _shatterShockRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_shatterShockRing, WhiteGoldFlashPalette.Core, alpha, 4.2f);
            }
        }
    }

    private void UpdateDragonSpears(float t, float dt)
    {
        float dissolveU = VfxKit.Clamp01((t - DissolveStartTime) / (Duration - DissolveStartTime));
        float dissolveAlpha = 1.0f - VfxKit.EaseInCubic(dissolveU);

        for (int i = 0; i < _spears.Count; i++)
        {
            SpearSpec s = _spears[i];
            if (t < s.StartTime)
            {
                s.SpearMesh.Visible = false;
                s.StreakRibbon.Visible = false;
                s.ImpactRing.Visible = false;
                continue;
            }

            // CreateCrystalSpikeMesh rises along +Y (0..1.15); rotate -PI/2 around local X so +Y maps to -Z (FallDir)
            Basis spearBasis = Basis.LookingAt(s.FallDir, Vector3.Forward) * new Basis(Vector3.Right, -Mathf.Pi * 0.5f);

            if (t < s.LandTime)
            {
                float rawU = VfxKit.Clamp01((t - s.StartTime) / Mathf.Max(0.05f, s.LandTime - s.StartTime));
                float fallU = Mathf.Lerp(rawU, rawU * rawU, 0.38f);
                Vector3 tipPos = s.SkyPos.Lerp(s.LandPos, fallU);
                Vector3 pos = tipPos - s.FallDir * (0.90f * _scale);

                s.SpearMesh.Visible = true;
                s.SpearMesh.Transform = new Transform3D(spearBasis, pos);
                s.SpearMesh.Scale = Vector3.One * _scale;
                ApplySpearMaterial(s.SpearMat, DragonGoldPalette.Primary, alpha: 0.96f, emission: 2.2f, dissolve: 0.0f);

                float tailU = Mathf.Max(0.0f, fallU - 0.38f);
                if (fallU - tailU > 0.02f)
                {
                    s.StreakRibbon.Visible = true;
                    for (int k = 0; k < SpearTrailSamples; k++)
                    {
                        float frac = k / (float)(SpearTrailSamples - 1);
                        _spearTrailPoints[k] = s.SkyPos.Lerp(s.LandPos, Mathf.Lerp(fallU, tailU, frac)) - s.FallDir * (0.65f * _scale);
                    }

                    VfxPrimitives.UpdateRibbon(s.StreakRibbon, _spearTrailPoints, 0.16f * _scale, 0.02f * _scale);
                    VfxPrimitives.SetShaderParam(s.StreakRibbon, "alpha_scale", 1.0f);
                }
                else
                {
                    s.StreakRibbon.Visible = false;
                }

                s.ImpactRing.Visible = false;
            }
            else
            {
                if (dt > 0.0f && !s.ImpactSpawned)
                {
                    s.ImpactSpawned = true;
                    SpawnSpearImpactBurst(s.LandPos, i);
                }

                float postLand = t - s.LandTime;
                float quiver = VfxKit.Bell(postLand, 0.01f, 0.10f) * Mathf.Sin(postLand * 68.0f + i) * 0.05f;
                float shimmer = 0.84f + 0.30f * VfxKit.Flicker(t + i * 0.21f, 16.0f);

                // Embed crystal lance tip ~0.25m into ground while tail rises upward along -FallDir
                Vector3 embeddedPos = s.LandPos - s.FallDir * (0.90f * _scale);
                Basis quiverBasis = spearBasis.Rotated(Vector3.Right, quiver);
                Vector3 dissolveScale = new(
                    _scale * (1.0f - 0.55f * dissolveU),
                    _scale * (1.0f - 0.22f * dissolveU),
                    _scale * (1.0f - 0.55f * dissolveU));

                s.SpearMesh.Visible = dissolveAlpha > 0.01f;
                s.SpearMesh.Transform = new Transform3D(quiverBasis, embeddedPos);
                s.SpearMesh.Scale = dissolveScale;
                ApplySpearMaterial(
                    s.SpearMat,
                    DragonGoldPalette.Primary,
                    alpha: 0.96f * dissolveAlpha,
                    emission: 2.2f * shimmer * dissolveAlpha,
                    dissolve: dissolveU * 0.95f);

                // Streak ribbon collapses smoothly into the impact point
                float trailFade = 1.0f - VfxKit.Clamp01(postLand / 0.14f);
                if (trailFade > 0.02f)
                {
                    s.StreakRibbon.Visible = true;
                    float tailU = Mathf.Lerp(0.65f, 1.0f, 1.0f - trailFade);
                    for (int k = 0; k < SpearTrailSamples; k++)
                    {
                        float frac = k / (float)(SpearTrailSamples - 1);
                        _spearTrailPoints[k] = s.SkyPos.Lerp(s.LandPos, Mathf.Lerp(1.0f, tailU, frac)) - s.FallDir * (0.65f * _scale);
                    }

                    VfxPrimitives.UpdateRibbon(s.StreakRibbon, _spearTrailPoints, 0.14f * _scale * trailFade, 0.02f * _scale * trailFade);
                    VfxPrimitives.SetShaderParam(s.StreakRibbon, "alpha_scale", trailFade);
                }
                else
                {
                    s.StreakRibbon.Visible = false;
                }

                float ringU = VfxKit.Clamp01(postLand / 0.36f);
                if (ringU < 0.98f)
                {
                    s.ImpactRing.Visible = true;
                    float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
                    float ringScale = Mathf.Lerp(0.35f, 2.05f, VfxKit.EaseOutCubic(ringU));
                    s.ImpactRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                    ApplyShockRingAlpha(s.ImpactRing, DragonGoldPalette.Primary, ringAlpha, 3.4f);
                }
                else
                {
                    s.ImpactRing.Visible = false;
                }
            }
        }
    }

    private void UpdateTileCracksAndMainRing(float t)
    {
        float crackFadeOut = 1.0f - VfxKit.SmoothStep(DissolveStartTime + 0.05f, Duration, t);
        for (int i = 0; i < _tileCracks.Count; i++)
        {
            TileCrackSlot slot = _tileCracks[i];
            if (t < slot.ActivateTime || crackFadeOut <= 0.01f)
            {
                slot.CrackMark.Visible = false;
                continue;
            }

            float crackProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - slot.ActivateTime) / 0.25f));
            slot.CrackMark.Visible = true;
            VfxPrimitives.SetShaderParam(slot.CrackMark, "progress", crackProg);
            VfxPrimitives.SetShaderParam(slot.CrackMark, "fade", crackFadeOut * 0.85f);
        }

        if (_mainImpactRing is not null)
        {
            if (t < ImpactTime)
            {
                _mainImpactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.65f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.55f, 3.85f, VfxKit.EaseOutCubic(u));
                _mainImpactRing.Visible = u < 0.99f;
                _mainImpactRing.Scale = new Vector3(s, 1.0f, s);
                ApplyShockRingAlpha(_mainImpactRing, WhiteGoldFlashPalette.Core, alpha, 1.9f);
            }
        }
    }

    private void UpdateParticlesAndLights(float t)
    {
        if (_dragonSkyMotes is not null)
        {
            _dragonSkyMotes.Emitting = t < ShatterTime + 0.22f;
        }

        if (_dissolveMotes is not null)
        {
            _dissolveMotes.Emitting = t >= DissolveStartTime && t < Duration - 0.18f;
        }

        if (_skyLight is not null)
        {
            float dragonGlow = VfxKit.Span(t, 0.0f, 1.05f, soft: 0.18f) * 2.4f;
            float shatterSpike = VfxKit.Bell(t - ShatterTime, 0.02f, 0.22f) * 4.8f;
            _skyLight.LightEnergy = dragonGlow + shatterSpike;
        }

        if (_groundLight is not null)
        {
            float barrageGlow = VfxKit.Span(t, 1.00f, 2.25f, soft: 0.20f) * 2.8f;
            float impactSpike = VfxKit.Bell(t - ImpactTime, 0.04f, 0.35f) * 4.2f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(DissolveStartTime, Duration, t);
            _groundLight.LightEnergy = (barrageGlow + impactSpike) * fadeOut;
        }
    }

    private void SpawnSkyShatterBurst(Vector3 pos)
    {
        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.65f,
            speedMin: 2.2f * _scale,
            speedMax: 6.5f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: WhiteGoldFlashPalette.Core,
            endColor: DragonGoldPalette.Primary,
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = pos;
        AddChild(burst);
    }

    private void SpawnSpearImpactBurst(Vector3 pos, int index)
    {
        // Stagger particle bursts across spears for crisp visual pop without overwhelming fill-rate
        int count = index % 2 == 0 ? 14 : 8;
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: count,
            lifetime: 0.44f,
            speedMin: 1.5f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: WhiteGoldFlashPalette.Core,
            endColor: DragonGoldPalette.Primary,
            gravity: new Vector3(0.0f, -3.5f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        sparks.Position = pos + Vector3.Up * (0.14f * _scale);
        AddChild(sparks);
    }

    private static void ApplySpearMaterial(Material mat, Color tint, float alpha, float emission, float dissolve)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("alpha_val", VfxKit.Clamp01(alpha));
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("dissolve", VfxKit.Clamp01(dissolve));
        }
        else if (mat is StandardMaterial3D std)
        {
            float c = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, c);
            std.EmissionEnergyMultiplier = emission * c;
        }
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float c = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, c);
            std.EmissionEnergyMultiplier = baseEmission * c;
        }
    }
}
