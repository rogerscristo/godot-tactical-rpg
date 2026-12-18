using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Holy Sword — Hallowed Bolt VFX:
/// blooms a radiant emerald-gold 8-point holy rune seal beneath TargetPos while twin tilted celestial
/// lightning portals open at Y + 3.8, shatters 4 jagged electric-gold & emerald lightning ribbons
/// downward at ImpactTime, erupts a heroic glowing silver-gold cruciform holy blade ringed by
/// 6 outward-angled emerald-gold crystal spires and twin sweeping cross-slash arcs, then dissolves
/// upward into shimmering emerald-gold star sparks.
/// </summary>
[VfxSpell("hallowed_bolt")]
public sealed partial class HallowedBoltVfx : VfxBaseEffect
{
    private const int PortalCount = 2;
    private const int BoltCount = 4;
    private const int BoltSegmentCount = 11;
    private const int SpireCount = 6;
    private const float PortalHeight = 3.8f;

    private static readonly VfxPalette EmeraldGoldPalette = new(
        Core: new Color(0.96f, 1.00f, 0.90f, 1.0f),
        Primary: new Color(0.24f, 0.94f, 0.56f, 1.0f),
        Secondary: new Color(0.96f, 0.78f, 0.22f, 1.0f),
        DarkAccent: new Color(0.05f, 0.22f, 0.12f, 1.0f),
        LightColor: new Color(0.62f, 1.00f, 0.76f, 1.0f));

    private static readonly VfxPalette BoltRibbonPalette = new(
        Core: new Color(1.00f, 0.99f, 0.86f, 1.0f),
        Primary: new Color(0.98f, 0.84f, 0.22f, 1.0f),
        Secondary: new Color(0.18f, 0.90f, 0.52f, 1.0f),
        DarkAccent: new Color(0.06f, 0.20f, 0.10f, 1.0f),
        LightColor: new Color(0.84f, 1.00f, 0.64f, 1.0f));

    private static readonly VfxPalette BladeCrystalPalette = new(
        Core: new Color(1.00f, 0.99f, 0.92f, 1.0f),
        Primary: new Color(0.98f, 0.88f, 0.44f, 1.0f),
        Secondary: new Color(0.26f, 0.86f, 0.56f, 1.0f),
        DarkAccent: new Color(0.08f, 0.24f, 0.14f, 1.0f),
        LightColor: new Color(0.92f, 1.00f, 0.82f, 1.0f));

    private static readonly VfxPalette SpireCrystalPalette = new(
        Core: new Color(0.96f, 1.00f, 0.84f, 1.0f),
        Primary: new Color(0.96f, 0.80f, 0.24f, 1.0f),
        Secondary: new Color(0.14f, 0.76f, 0.46f, 1.0f),
        DarkAccent: new Color(0.04f, 0.20f, 0.12f, 1.0f),
        LightColor: new Color(0.56f, 0.98f, 0.70f, 1.0f));

    private readonly PortalSlot[] _portals = new PortalSlot[PortalCount];
    private readonly BoltSlot[] _bolts = new BoltSlot[BoltCount];
    private readonly SpireSlot[] _spires = new SpireSlot[SpireCount];
    private readonly List<ShockWaveSlot> _shockRings = new();
    private readonly Vector3[] _ribbonPoints = new Vector3[BoltSegmentCount];

    private float _scale = 1.0f;
    private Vector3 _rightAxis;
    private Vector3 _forwardAxis;

    private MeshInstance3D? _floorSeal;
    private MeshInstance3D? _groundMark;
    private Node3D? _swordPivot;
    private MeshInstance3D? _holySword;
    private Material? _swordMaterial;
    private MeshInstance3D? _crossSlashA;
    private MeshInstance3D? _crossSlashB;
    private CpuParticles3D? _dissolveSparks;
    private OmniLight3D? _portalLight;
    private OmniLight3D? _impactLight;

    private sealed class PortalSlot
    {
        public Node3D Root = null!;
        public MeshInstance3D Seal = null!;
        public MeshInstance3D Rim = null!;
        public Vector3 Center;
        public float Sign;
    }

    private sealed class BoltSlot
    {
        public MeshInstance3D Ribbon = null!;
        public int PortalIndex;
        public float Delay;
        public Vector3 EndOffset;
    }

    private sealed class SpireSlot
    {
        public Node3D Pivot = null!;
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
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.45f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 toTarget = Context.TargetPos - Context.CasterPos;
        toTarget.Y = 0.0f;
        _forwardAxis = toTarget.LengthSquared() > 1e-4f ? toTarget.Normalized() : Vector3.Forward;
        _rightAxis = VfxKit.HorizontalPerpendicular(_forwardAxis);

        SetupFloorSealAndPortals();
        SetupLightningRibbons();
        SetupHolySwordAndCrossSlashes();
        SetupCrystalSpires();
        SetupShockRingsAndLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.45f, 0.34f, -2.6f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 54,
            lifetime: 0.78f,
            speedMin: 2.8f * _scale,
            speedMax: 7.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: BoltRibbonPalette.Core,
            endColor: EmeraldGoldPalette.Primary,
            gravity: new Vector3(0.0f, -1.5f * _scale, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * (0.65f * _scale);
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateFloorSealAndPortals(t);
        UpdateLightningRibbons(t);
        UpdateHolySwordAndCrossSlashes(t);
        UpdateCrystalSpires(t);
        UpdateShockRingsAndLights(t);
    }

    private void SetupFloorSealAndPortals()
    {
        _floorSeal = VfxPrimitives.CreateRuneSeal(
            radius: 2.1f * _scale,
            palette: EmeraldGoldPalette,
            starPoints: 8,
            spinSpeed: 0.95f,
            emission: 2.0f);
        _floorSeal.Position = Context.TargetPos + Vector3.Up * 0.06f;
        VfxPrimitives.SetShaderParam(_floorSeal, "ring_count", 3.0f);
        VfxPrimitives.SetShaderParam(_floorSeal, "progress", 0.0f);
        AddChild(_floorSeal);

        _groundMark = VfxPrimitives.CreateGroundMark(
            radius: 1.95f * _scale,
            palette: EmeraldGoldPalette,
            patternType: 0,
            emission: 1.35f);
        _groundMark.Position = Context.TargetPos + Vector3.Up * 0.045f;
        _groundMark.Visible = false;
        AddChild(_groundMark);

        for (int i = 0; i < PortalCount; i++)
        {
            float sign = i == 0 ? -1.0f : 1.0f;
            Vector3 center = Context.TargetPos
                + Vector3.Up * (PortalHeight * _scale)
                + _rightAxis * (sign * 1.18f * _scale)
                + _forwardAxis * (sign * 0.36f * _scale);

            Node3D root = new()
            {
                Position = center,
                Rotation = new Vector3(0.28f * sign, 0.22f * sign, -0.34f * sign),
                Visible = false
            };
            AddChild(root);

            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(
                radius: 1.05f * _scale,
                palette: BoltRibbonPalette,
                starPoints: 8,
                spinSpeed: 1.35f * sign,
                emission: 1.85f);
            seal.Position = Vector3.Zero;
            VfxPrimitives.SetShaderParam(seal, "ring_count", 2.0f);
            root.AddChild(seal);

            MeshInstance3D rim = VfxPrimitives.CreateTorusRing(
                radius: 0.98f * _scale,
                tubeRadius: 0.045f * _scale,
                palette: EmeraldGoldPalette,
                emission: 1.85f);
            root.AddChild(rim);

            _portals[i] = new PortalSlot
            {
                Root = root,
                Seal = seal,
                Rim = rim,
                Center = center,
                Sign = sign
            };
        }
    }

    private void SetupLightningRibbons()
    {
        for (int i = 0; i < BoltCount; i++)
        {
            int portalIdx = i % PortalCount;
            float angle = (i / (float)BoltCount) * Mathf.Tau + 0.35f;
            Vector3 endOffset = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)) * (0.32f * _scale);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(
                palette: i % 2 == 0 ? BoltRibbonPalette : EmeraldGoldPalette,
                emission: 2.35f,
                jitterAmp: 0.055f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.30f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _bolts[i] = new BoltSlot
            {
                Ribbon = ribbon,
                PortalIndex = portalIdx,
                Delay = (i * 0.055f),
                EndOffset = endOffset
            };
        }
    }

    private void SetupHolySwordAndCrossSlashes()
    {
        // Pivot anchored above cliff surface so blade tip rests cleanly at Y = 0.14*scale and crossguard rises to Y ~ 2.9*scale
        _swordPivot = new Node3D
        {
            Position = Context.TargetPos + Vector3.Up * (0.14f * _scale),
            Visible = false
        };
        AddChild(_swordPivot);

        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(3.4f * _scale, 0.62f * _scale);
        _swordMaterial = VfxPrimitives.CreateCrystalMaterial(BladeCrystalPalette, alpha: 0.95f, emission: 2.1f);
        _holySword = new MeshInstance3D
        {
            Mesh = swordMesh,
            MaterialOverride = _swordMaterial,
            Position = new Vector3(0.0f, 3.4f * _scale, 0.0f),
            Rotation = new Vector3(Mathf.Pi, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _swordPivot.AddChild(_holySword);

        _crossSlashA = VfxPrimitives.CreateSlashArc(
            radius: 1.85f * _scale,
            arcAngleDeg: 205.0f,
            thickness: 0.38f * _scale,
            palette: EmeraldGoldPalette,
            emission: 2.2f);
        _crossSlashA.Position = Context.TargetPos + Vector3.Up * (1.55f * _scale);
        _crossSlashA.Visible = false;
        AddChild(_crossSlashA);

        _crossSlashB = VfxPrimitives.CreateSlashArc(
            radius: 1.85f * _scale,
            arcAngleDeg: 205.0f,
            thickness: 0.38f * _scale,
            palette: BoltRibbonPalette,
            emission: 2.2f);
        _crossSlashB.Position = Context.TargetPos + Vector3.Up * (1.55f * _scale);
        _crossSlashB.Visible = false;
        AddChild(_crossSlashB);
    }

    private void SetupCrystalSpires()
    {
        ArrayMesh spireMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.20f * _scale,
            height: 1.50f * _scale,
            sides: 6);
        float ringRadius = 1.38f * _scale;

        for (int i = 0; i < SpireCount; i++)
        {
            float angle = (i / (float)SpireCount) * Mathf.Tau + 0.26f;
            Vector3 offset = new(Mathf.Cos(angle) * ringRadius, 0.0f, Mathf.Sin(angle) * ringRadius);
            Vector3 radialDir = new(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));

            Node3D pivot = new()
            {
                Position = Context.TargetPos + offset + Vector3.Up * 0.04f,
                Basis = SafeLookingAt(radialDir),
                Visible = false
            };
            AddChild(pivot);

            Material mat = VfxPrimitives.CreateCrystalMaterial(SpireCrystalPalette, alpha: 0.92f, emission: 1.65f);
            MeshInstance3D mesh = new()
            {
                Mesh = spireMesh,
                MaterialOverride = mat,
                // Outward-angled crystal spire leaning along -Z (radial outward)
                Rotation = new Vector3(-0.36f, 0.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            pivot.AddChild(mesh);

            _spires[i] = new SpireSlot
            {
                Pivot = pivot,
                Mesh = mesh,
                Material = mat,
                BaseOffset = offset,
                Angle = angle,
                Delay = 0.02f * i
            };
        }
    }

    private void SetupShockRingsAndLights()
    {
        _shockRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int maxCount = Math.Min(points.Count, 8);
        for (int i = 0; i < maxCount; i++)
        {
            Vector3 p = points[i];
            float delay = Mathf.Min(0.16f, p.DistanceTo(Context.TargetPos) * 0.03f);
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.78f * _scale, EmeraldGoldPalette, emission: 1.95f);
            ring.Position = p + Vector3.Up * 0.08f;
            ring.Visible = false;
            AddChild(ring);
            _shockRings.Add(new ShockWaveSlot { Ring = ring, Center = p, Delay = delay });
        }

        _dissolveSparks = VfxPrimitives.CreateContinuousParticles(
            count: 32,
            lifetime: 0.75f,
            speedMin: 1.0f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: BoltRibbonPalette.Core,
            endColor: EmeraldGoldPalette.Primary,
            gravity: new Vector3(0.0f, 2.1f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 32.0f,
            starSprite: true,
            additive: true);
        _dissolveSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _dissolveSparks.EmissionBoxExtents = new Vector3(1.5f * _scale, 0.9f * _scale, 1.5f * _scale);
        _dissolveSparks.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
        _dissolveSparks.Emitting = false;
        AddChild(_dissolveSparks);

        _portalLight = VfxPrimitives.CreateDynamicLight(EmeraldGoldPalette.LightColor, energy: 0.0f, range: 8.5f * _scale);
        _portalLight.Position = Context.TargetPos + Vector3.Up * (PortalHeight * _scale);
        AddChild(_portalLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(BoltRibbonPalette.LightColor, energy: 0.0f, range: 10.0f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
        AddChild(_impactLight);
    }

    private void UpdateFloorSealAndPortals(float t)
    {
        float sealIn = VfxKit.Clamp01(t / 0.45f);
        float sealFade = 1.0f - VfxKit.SmoothStep(1.80f, 2.38f, t);

        if (_floorSeal is not null)
        {
            _floorSeal.Visible = sealFade > 0.01f;
            _floorSeal.Scale = Vector3.One * Mathf.Max(0.05f, VfxKit.EaseOutBack(sealIn));
            VfxPrimitives.SetShaderParam(_floorSeal, "progress", VfxKit.EaseOutCubic(sealIn));
            VfxPrimitives.SetShaderParam(_floorSeal, "emission_strength", 2.0f * sealFade);
        }

        if (_groundMark is not null)
        {
            float markU = VfxKit.Clamp01((t - ImpactTime) / 0.20f);
            float markFade = 1.0f - VfxKit.SmoothStep(1.80f, 2.35f, t);
            _groundMark.Visible = t >= ImpactTime && markFade > 0.01f;
            VfxPrimitives.SetShaderParam(_groundMark, "progress", VfxKit.EaseOutCubic(markU));
            VfxPrimitives.SetShaderParam(_groundMark, "fade", markFade);
        }

        float portalSpan = VfxKit.Span(t, 0.12f, 1.78f, 0.22f);
        for (int i = 0; i < PortalCount; i++)
        {
            PortalSlot portal = _portals[i];
            portal.Root.Visible = portalSpan > 0.01f;
            if (!portal.Root.Visible)
            {
                continue;
            }

            float openScale = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.12f) / 0.34f));
            float s = Mathf.Max(0.05f, openScale * (0.3f + 0.7f * portalSpan));
            portal.Root.Scale = Vector3.One * s;
            portal.Root.Position = portal.Center + Vector3.Up * (0.10f * Mathf.Sin(t * 3.2f + i) * _scale);
            VfxPrimitives.SetShaderParam(portal.Seal, "progress", VfxKit.Clamp01((t - 0.12f) / 0.32f));
            VfxPrimitives.SetShaderParam(portal.Seal, "emission_strength", 1.85f * portalSpan);
            if (portal.Rim.MaterialOverride is StandardMaterial3D rimMat)
            {
                rimMat.EmissionEnergyMultiplier = 1.85f * portalSpan;
            }
        }
    }

    private void UpdateLightningRibbons(float t)
    {
        Vector3? camPos = GetViewport()?.GetCamera3D()?.GlobalPosition;
        float flicker = VfxKit.Flicker(t, 28.0f);

        for (int i = 0; i < BoltCount; i++)
        {
            BoltSlot bolt = _bolts[i];
            float startT = 0.65f + bolt.Delay;
            float endT = 1.55f + bolt.Delay * 0.5f;
            if (t < startT || t > endT)
            {
                bolt.Ribbon.Visible = false;
                continue;
            }

            float strikeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - startT) / (ImpactTime - 0.65f)));
            float fade = 1.0f - VfxKit.SmoothStep(1.22f, endT, t);
            bolt.Ribbon.Visible = fade > 0.02f;
            if (!bolt.Ribbon.Visible)
            {
                continue;
            }

            Vector3 origin = _portals[bolt.PortalIndex].Center;
            Vector3 target = Context.TargetPos + Vector3.Up * (0.14f * _scale) + bolt.EndOffset;
            Vector3 tip = origin.Lerp(target, strikeU);

            int frameSeed = Mathf.FloorToInt(t * 22.0f) + i * 31;
            for (int s = 0; s < BoltSegmentCount; s++)
            {
                float u = s / (float)(BoltSegmentCount - 1);
                Vector3 basePos = origin.Lerp(tip, u);
                float env = Mathf.Sin(u * Mathf.Pi);
                float jx = (VfxKit.Hash(frameSeed, s, 11) - 0.5f) * 0.72f * _scale * env;
                float jz = (VfxKit.Hash(frameSeed, s, 29) - 0.5f) * 0.72f * _scale * env;
                _ribbonPoints[s] = basePos + new Vector3(jx, 0.0f, jz);
            }

            float widthMult = (0.78f + 0.35f * flicker) * fade;
            VfxPrimitives.UpdateRibbon(
                bolt.Ribbon,
                _ribbonPoints,
                0.28f * _scale * widthMult,
                0.14f * _scale * widthMult,
                camPos);
            VfxPrimitives.SetShaderParam(bolt.Ribbon, "alpha_scale", fade);
            VfxPrimitives.SetShaderParam(bolt.Ribbon, "emission_strength", 2.35f * (0.7f + 0.3f * flicker) * fade);
        }
    }

    private void UpdateHolySwordAndCrossSlashes(float t)
    {
        float dissolve = VfxKit.SmoothStep(1.80f, 2.42f, t);
        float eruptStart = ImpactTime - 0.06f;

        if (_swordPivot is not null)
        {
            bool visible = t >= eruptStart && dissolve < 0.99f;
            _swordPivot.Visible = visible;
            if (visible)
            {
                float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - eruptStart) / 0.18f));
                float yScale = Mathf.Clamp(eruptU, 0.08f, 1.06f);
                float xzScale = 1.0f - dissolve * 0.35f;
                _swordPivot.Position = Context.TargetPos + Vector3.Up * ((0.14f + dissolve * 0.75f) * _scale);
                _swordPivot.Scale = new Vector3(xzScale, yScale, xzScale);
                _swordPivot.Rotation = new Vector3(0.0f, (t - eruptStart) * 1.15f, 0.0f);

                if (_swordMaterial is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("dissolve", dissolve);
                    sm.SetShaderParameter("alpha_val", 0.95f * (1.0f - dissolve * 0.6f));
                    sm.SetShaderParameter("emission_strength", 2.1f * (1.0f - dissolve * 0.45f));
                }
            }
        }

        // Twin sweeping cross-slash arcs around ImpactTime + 0.14s
        UpdateCrossSlash(_crossSlashA, t, ImpactTime - 0.07f, 0.62f, tiltXDeg: 36.0f, tiltZDeg: 28.0f, spinSign: 1.0f);
        UpdateCrossSlash(_crossSlashB, t, ImpactTime - 0.02f, 0.62f, tiltXDeg: -36.0f, tiltZDeg: -28.0f, spinSign: -1.0f);
    }

    private void UpdateCrossSlash(
        MeshInstance3D? slash,
        float t,
        float startTime,
        float spanDur,
        float tiltXDeg,
        float tiltZDeg,
        float spinSign)
    {
        if (slash is null)
        {
            return;
        }

        float u = (t - startTime) / spanDur;
        if (u < 0.0f || u >= 1.0f)
        {
            slash.Visible = false;
            return;
        }

        slash.Visible = true;
        float sweep = VfxKit.EaseOutCubic(u);
        float alpha = 1.0f - VfxKit.SmoothStep(0.55f, 1.0f, u);
        slash.RotationDegrees = new Vector3(tiltXDeg, spinSign * Mathf.Lerp(-70.0f, 155.0f, sweep), tiltZDeg);
        slash.Scale = Vector3.One * Mathf.Lerp(0.75f, 1.28f, sweep);
        VfxPrimitives.SetShaderParam(slash, "progress", sweep);
        VfxPrimitives.SetShaderParam(slash, "alpha_scale", alpha);
        VfxPrimitives.SetShaderParam(slash, "emission_strength", 2.2f * alpha);
    }

    private void UpdateCrystalSpires(float t)
    {
        float dissolve = VfxKit.SmoothStep(1.80f, 2.40f, t);
        float lift = dissolve * 0.55f * _scale;
        float eruptStart = ImpactTime - 0.04f;

        for (int i = 0; i < SpireCount; i++)
        {
            SpireSlot spire = _spires[i];
            float startT = eruptStart + spire.Delay;
            if (t < startT || dissolve >= 0.99f)
            {
                spire.Pivot.Visible = false;
                continue;
            }

            spire.Pivot.Visible = true;
            float riseU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - startT) / 0.18f));
            spire.Pivot.Position = Context.TargetPos + spire.BaseOffset + Vector3.Up * (0.04f + lift);
            spire.Pivot.Scale = new Vector3(1.0f - dissolve * 0.3f, Mathf.Max(0.06f, riseU), 1.0f - dissolve * 0.3f);

            if (spire.Material is ShaderMaterial sm)
            {
                sm.SetShaderParameter("dissolve", dissolve);
                sm.SetShaderParameter("alpha_val", 0.92f * (1.0f - dissolve * 0.55f));
                sm.SetShaderParameter("emission_strength", 1.65f * (1.0f - dissolve * 0.35f));
            }
        }
    }

    private void UpdateShockRingsAndLights(float t)
    {
        for (int i = 0; i < _shockRings.Count; i++)
        {
            ShockWaveSlot slot = _shockRings[i];
            float age = t - (ImpactTime + slot.Delay);
            float u = age / 0.62f;
            if (age < 0.0f || u >= 1.0f)
            {
                slot.Ring.Visible = false;
                continue;
            }

            slot.Ring.Visible = true;
            float expand = VfxKit.EaseOutCubic(u);
            float s = Mathf.Lerp(0.45f, 2.85f, expand);
            slot.Ring.Position = slot.Center + Vector3.Up * (0.08f + expand * 0.06f);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            if (slot.Ring.MaterialOverride is StandardMaterial3D std)
            {
                float alpha = (1.0f - VfxKit.EaseInCubic(u)) * 0.92f;
                std.AlbedoColor = new Color(std.AlbedoColor.R, std.AlbedoColor.G, std.AlbedoColor.B, alpha);
                std.EmissionEnergyMultiplier = 1.95f * (1.0f - u * 0.72f);
            }
        }

        if (_dissolveSparks is not null)
        {
            _dissolveSparks.Emitting = t >= 1.68f && t < Duration - 0.18f;
        }

        if (_portalLight is not null)
        {
            _portalLight.LightEnergy = Mathf.Min(3.4f, 2.8f * VfxKit.Span(t, 0.12f, 1.75f, 0.25f));
        }

        if (_impactLight is not null)
        {
            float flash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.04f, 0.48f) * 3.9f : 0.0f;
            _impactLight.LightEnergy = Mathf.Min(4.0f, flash);
        }
    }

    private static Basis SafeLookingAt(Vector3 dir)
    {
        Vector3 n = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.96f ? Vector3.Right : Vector3.Up;
        return Basis.LookingAt(n, up);
    }
}
