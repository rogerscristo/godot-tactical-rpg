using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Final Fantasy Tactics Holy Sword — Divine Ruination (Holy Explosion Line) VFX:
/// flares a golden-rose cathedral rune seal under CasterPos and sweeps a radiant sword arc
/// launching holy energy toward TargetPos, then erupts 5 sequential golden-magenta cathedral
/// light columns and floor rune seals tile-by-tile through TargetPos and beyond, each crowned
/// by a spinning golden-white holy cross with rose-gold shock rings and angelic star sparks,
/// before tapering into floating golden motes.
/// </summary>
[VfxSpell("divine_ruination")]
public sealed partial class DivineRuinationVfx : VfxBaseEffect
{
    private const int ColumnCount = 5;
    private const int LineSamples = 10;
    private const int GoldenMoteCount = 16;
    private const float ColumnHeight = 3.2f;

    private static readonly VfxPalette RoseGoldPalette = new(
        Core: new Color(1.00f, 0.96f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.76f, 0.30f, 1.0f),
        Secondary: new Color(0.94f, 0.24f, 0.58f, 1.0f),
        DarkAccent: new Color(0.28f, 0.06f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.72f, 0.78f, 1.0f));

    private static readonly VfxPalette HolyCrossPalette = new(
        Core: new Color(1.00f, 0.99f, 0.94f, 1.0f),
        Primary: new Color(1.00f, 0.88f, 0.46f, 1.0f),
        Secondary: new Color(0.92f, 0.30f, 0.62f, 1.0f),
        DarkAccent: new Color(0.28f, 0.08f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.90f, 0.68f, 1.0f));

    private readonly CathedralColumn[] _columns = new CathedralColumn[ColumnCount];
    private readonly List<ShockWaveSlot> _affectedShockRings = new();
    private readonly Vector3[] _lineBuffer = new Vector3[LineSamples];
    private readonly MoteSlot[] _motes = new MoteSlot[GoldenMoteCount];

    private float _scale = 1.0f;
    private Vector3 _lineDir;

    private MeshInstance3D? _casterSeal;
    private Node3D? _casterSlashPivot;
    private MeshInstance3D? _casterSlashArc;
    private MeshInstance3D? _launchRibbon;
    private CpuParticles3D? _angelicSparks;
    private OmniLight3D? _casterLight;
    private OmniLight3D? _impactLight;

    private sealed class CathedralColumn
    {
        public Vector3 GroundPos;
        public float StartTime;
        public MeshInstance3D Beam = null!;
        public MeshInstance3D Core = null!;
        public MeshInstance3D FloorSeal = null!;
        public MeshInstance3D ShockRing = null!;
        public Node3D CrossPivot = null!;
        public Material CrossMaterial = null!;
    }

    private sealed class ShockWaveSlot
    {
        public MeshInstance3D Ring = null!;
        public Vector3 Center;
        public float Delay;
    }

    private sealed class MoteSlot
    {
        public MeshInstance3D Mesh = null!;
        public Vector3 Origin;
        public float Phase;
        public float DriftRadius;
        public float Speed;
    }

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.50f;
        ImpactTime = 1.00f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        Vector3 delta = Context.TargetPos - Context.CasterPos;
        delta.Y = 0.0f;
        _lineDir = delta.LengthSquared() > 1e-4f ? delta.Normalized() : Vector3.Forward;

        SetupCasterPhase();
        SetupCathedralColumns();
        SetupAffectedRingsAndMotes();
        SetupLights();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.48f, 0.36f, -2.8f);

        CpuParticles3D angelBurst = VfxPrimitives.CreateParticleBurst(
            count: 48,
            lifetime: 0.85f,
            speedMin: 2.2f * _scale,
            speedMax: 6.0f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: HolyCrossPalette.Core,
            endColor: RoseGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 2.2f * _scale, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        angelBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(angelBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterPhase(t);
        UpdateCathedralColumns(t);
        UpdateAffectedRingsAndMotes(t);
        UpdateLights(t);
    }

    private void SetupCasterPhase()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            radius: 1.65f * _scale,
            palette: RoseGoldPalette,
            starPoints: 8,
            spinSpeed: 1.05f,
            emission: 1.95f);
        _casterSeal.Position = Context.CasterPos + Vector3.Up * 0.06f;
        VfxPrimitives.SetShaderParam(_casterSeal, "ring_count", 3.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", 0.0f);
        AddChild(_casterSeal);

        _casterSlashPivot = new Node3D
        {
            Position = Context.CasterPos + Vector3.Up * (1.05f * _scale),
            Basis = SafeLookingAt(_lineDir),
            Visible = false
        };
        AddChild(_casterSlashPivot);

        _casterSlashArc = VfxPrimitives.CreateSlashArc(
            radius: 1.55f * _scale,
            arcAngleDeg: 190.0f,
            thickness: 0.34f * _scale,
            palette: RoseGoldPalette,
            emission: 2.25f);
        _casterSlashArc.RotationDegrees = new Vector3(18.0f, 0.0f, -14.0f);
        _casterSlashPivot.AddChild(_casterSlashArc);

        _launchRibbon = VfxPrimitives.CreateDynamicRibbon(RoseGoldPalette, emission: 2.1f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_launchRibbon, "core_width", 0.32f);
        _launchRibbon.Visible = false;
        AddChild(_launchRibbon);
    }

    private void SetupCathedralColumns()
    {
        List<Vector3> positions = BuildLineColumnPositions();
        float[] startTimes = { 0.55f, 0.68f, 0.82f, 0.96f, 1.08f };
        float colH = ColumnHeight * _scale;

        ArrayMesh vertBlade = VfxPrimitives.CreateSwordMesh(1.30f * _scale, 0.22f * _scale);
        ArrayMesh armBlade = VfxPrimitives.CreateSwordMesh(0.58f * _scale, 0.17f * _scale);

        for (int i = 0; i < ColumnCount; i++)
        {
            Vector3 ground = positions[i];

            MeshInstance3D beam = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.42f * _scale,
                bottomRadius: 0.82f * _scale,
                height: colH,
                palette: RoseGoldPalette,
                emission: 1.85f,
                scroll: new Vector2(0.14f, -3.1f));
            beam.Position = ground + Vector3.Up * (colH * 0.5f);
            VfxPrimitives.SetShaderParam(beam, "fresnel_power", 2.3f);
            VfxPrimitives.SetShaderParam(beam, "vertical_fade", 0.22f);
            beam.Visible = false;
            AddChild(beam);

            MeshInstance3D core = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.16f * _scale,
                bottomRadius: 0.26f * _scale,
                height: colH,
                palette: HolyCrossPalette,
                emission: 2.15f,
                scroll: new Vector2(-0.10f, -4.2f));
            core.Position = ground + Vector3.Up * (colH * 0.5f);
            VfxPrimitives.SetShaderParam(core, "fresnel_power", 1.9f);
            VfxPrimitives.SetShaderParam(core, "vertical_fade", 0.22f);
            core.Visible = false;
            AddChild(core);

            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(
                radius: 1.18f * _scale,
                palette: RoseGoldPalette,
                starPoints: 6,
                spinSpeed: i % 2 == 0 ? 1.15f : -1.15f,
                emission: 1.80f);
            seal.Position = ground + Vector3.Up * 0.065f;
            VfxPrimitives.SetShaderParam(seal, "progress", 0.0f);
            seal.Visible = false;
            AddChild(seal);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.72f * _scale, RoseGoldPalette, emission: 1.90f);
            ring.Position = ground + Vector3.Up * 0.085f;
            ring.Visible = false;
            AddChild(ring);

            // Spinning golden-white holy cross crowning the light column (within Y <= 4.1 * _scale)
            Node3D crossPivot = new()
            {
                Position = ground + Vector3.Up * (colH + 0.15f * _scale),
                Visible = false
            };
            AddChild(crossPivot);

            Material crossMat = VfxPrimitives.CreateCrystalMaterial(HolyCrossPalette, alpha: 0.96f, emission: 1.95f);

            MeshInstance3D shaft = new()
            {
                Mesh = vertBlade,
                MaterialOverride = crossMat,
                Position = new Vector3(0.0f, -0.58f * _scale, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            crossPivot.AddChild(shaft);

            MeshInstance3D leftArm = new()
            {
                Mesh = armBlade,
                MaterialOverride = crossMat,
                Position = new Vector3(0.0f, 0.12f * _scale, 0.0f),
                Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            crossPivot.AddChild(leftArm);

            MeshInstance3D rightArm = new()
            {
                Mesh = armBlade,
                MaterialOverride = crossMat,
                Position = new Vector3(0.0f, 0.12f * _scale, 0.0f),
                Rotation = new Vector3(0.0f, 0.0f, -Mathf.Pi * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            crossPivot.AddChild(rightArm);

            _columns[i] = new CathedralColumn
            {
                GroundPos = ground,
                StartTime = startTimes[i],
                Beam = beam,
                Core = core,
                FloorSeal = seal,
                ShockRing = ring,
                CrossPivot = crossPivot,
                CrossMaterial = crossMat
            };
        }
    }

    private void SetupAffectedRingsAndMotes()
    {
        _affectedShockRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int maxCount = Math.Min(points.Count, 8);
        for (int i = 0; i < maxCount; i++)
        {
            Vector3 p = points[i];
            float delay = Mathf.Min(0.22f, p.DistanceTo(Context.TargetPos) * 0.03f);
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.38f * _scale, 0.80f * _scale, HolyCrossPalette, emission: 1.85f);
            ring.Position = p + Vector3.Up * 0.09f;
            ring.Visible = false;
            AddChild(ring);
            _affectedShockRings.Add(new ShockWaveSlot { Ring = ring, Center = p, Delay = delay });
        }

        _angelicSparks = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.90f,
            speedMin: 1.1f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: HolyCrossPalette.Core,
            endColor: RoseGoldPalette.Secondary,
            gravity: new Vector3(0.0f, 2.0f * _scale, 0.0f),
            direction: Vector3.Up,
            spread: 34.0f,
            starSprite: true,
            additive: true);
        _angelicSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _angelicSparks.EmissionBoxExtents = new Vector3(2.8f * _scale, 0.35f * _scale, 2.8f * _scale);
        _angelicSparks.Position = Context.TargetPos + Vector3.Up * (0.4f * _scale);
        _angelicSparks.Emitting = false;
        AddChild(_angelicSparks);

        ArrayMesh moteMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.05f * _scale, 0.16f * _scale, 4);
        Material moteMat = VfxPrimitives.CreateEmissiveMaterial(HolyCrossPalette.Primary, 2.0f, additive: true, unshaded: true);
        for (int i = 0; i < GoldenMoteCount; i++)
        {
            Vector3 colOrigin = _columns[i % ColumnCount].GroundPos;
            MeshInstance3D mesh = new()
            {
                Mesh = moteMesh,
                MaterialOverride = moteMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(mesh);

            _motes[i] = new MoteSlot
            {
                Mesh = mesh,
                Origin = colOrigin,
                Phase = VfxKit.Hash(i, 17, 43),
                DriftRadius = (0.35f + 0.55f * VfxKit.Hash(i, 23, 7)) * _scale,
                Speed = 0.75f + 0.55f * VfxKit.Hash(i, 31, 19)
            };
        }
    }

    private void SetupLights()
    {
        _casterLight = VfxPrimitives.CreateDynamicLight(RoseGoldPalette.LightColor, energy: 0.0f, range: 7.5f * _scale);
        _casterLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_casterLight);

        _impactLight = VfxPrimitives.CreateDynamicLight(HolyCrossPalette.LightColor, energy: 0.0f, range: 11.5f * _scale);
        _impactLight.Position = Context.TargetPos + Vector3.Up * (1.5f * _scale);
        AddChild(_impactLight);
    }

    private List<Vector3> BuildLineColumnPositions()
    {
        IReadOnlyList<Vector3> affected = GetImpactPoints();
        if (affected.Count >= ColumnCount)
        {
            List<Vector3> sorted = new(affected);
            sorted.Sort((a, b) =>
            {
                float pa = (a - Context.CasterPos).Dot(_lineDir);
                float pb = (b - Context.CasterPos).Dot(_lineDir);
                return pa.CompareTo(pb);
            });

            List<Vector3> picked = new(ColumnCount);
            for (int i = 0; i < ColumnCount; i++)
            {
                int idx = Mathf.RoundToInt((i / (float)(ColumnCount - 1)) * (sorted.Count - 1));
                picked.Add(sorted[idx]);
            }
            return picked;
        }

        float dist = (Context.TargetPos - Context.CasterPos).Length();
        float step = Mathf.Clamp(dist * 0.34f, 1.15f * _scale, 1.75f * _scale);
        Vector3 p0 = dist > 1.2f * _scale
            ? Context.CasterPos.Lerp(Context.TargetPos, 0.32f)
            : Context.TargetPos - _lineDir * (step * 2.0f);
        Vector3 p1 = dist > 1.2f * _scale
            ? Context.CasterPos.Lerp(Context.TargetPos, 0.66f)
            : Context.TargetPos - _lineDir * step;

        return new List<Vector3>(ColumnCount)
        {
            p0,
            p1,
            Context.TargetPos,
            Context.TargetPos + _lineDir * step,
            Context.TargetPos + _lineDir * (step * 2.0f)
        };
    }

    private void UpdateCasterPhase(float t)
    {
        float sealSpan = VfxKit.Span(t, 0.0f, 1.35f, 0.18f);
        if (_casterSeal is not null)
        {
            _casterSeal.Visible = sealSpan > 0.01f;
            float openU = VfxKit.Clamp01(t / 0.35f);
            _casterSeal.Scale = Vector3.One * Mathf.Max(0.05f, VfxKit.EaseOutBack(openU));
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", VfxKit.EaseOutCubic(openU));
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 1.95f * sealSpan);
        }

        if (_casterSlashPivot is not null && _casterSlashArc is not null)
        {
            float slashU = (t - 0.14f) / 0.45f;
            bool slashVis = slashU >= 0.0f && slashU < 1.0f;
            _casterSlashPivot.Visible = slashVis;
            if (slashVis)
            {
                float sweep = VfxKit.EaseOutCubic(slashU);
                float alpha = 1.0f - VfxKit.SmoothStep(0.55f, 1.0f, slashU);
                _casterSlashArc.RotationDegrees = new Vector3(18.0f, Mathf.Lerp(-80.0f, 120.0f, sweep), -14.0f);
                VfxPrimitives.SetShaderParam(_casterSlashArc, "progress", sweep);
                VfxPrimitives.SetShaderParam(_casterSlashArc, "alpha_scale", alpha);
                VfxPrimitives.SetShaderParam(_casterSlashArc, "emission_strength", 2.25f * alpha);
            }
        }

        if (_launchRibbon is not null)
        {
            float lineSpan = VfxKit.Span(t, 0.25f, 1.18f, 0.16f);
            _launchRibbon.Visible = lineSpan > 0.01f;
            if (_launchRibbon.Visible)
            {
                float travelU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.25f) / 0.55f));
                Vector3 start = Context.CasterPos + Vector3.Up * (0.28f * _scale);
                Vector3 end = _columns[ColumnCount - 1].GroundPos + Vector3.Up * (0.28f * _scale);
                Vector3 currentTip = start.Lerp(end, travelU);

                for (int s = 0; s < LineSamples; s++)
                {
                    float u = s / (float)(LineSamples - 1);
                    _lineBuffer[s] = start.Lerp(currentTip, u);
                }

                VfxPrimitives.UpdateRibbon(
                    _launchRibbon,
                    _lineBuffer,
                    0.34f * _scale * lineSpan,
                    0.18f * _scale * lineSpan,
                    GetViewport()?.GetCamera3D()?.GlobalPosition);
                VfxPrimitives.SetShaderParam(_launchRibbon, "alpha_scale", lineSpan);
            }
        }
    }

    private void UpdateCathedralColumns(float t)
    {
        float colH = ColumnHeight * _scale;
        float globalFade = 1.0f - VfxKit.SmoothStep(1.85f, 2.46f, t);

        for (int i = 0; i < ColumnCount; i++)
        {
            CathedralColumn col = _columns[i];
            float age = t - col.StartTime;
            if (age < 0.0f || globalFade <= 0.01f)
            {
                col.Beam.Visible = false;
                col.Core.Visible = false;
                col.FloorSeal.Visible = false;
                col.ShockRing.Visible = false;
                col.CrossPivot.Visible = false;
                continue;
            }

            float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01(age / 0.22f));
            float taperFade = 1.0f - VfxKit.SmoothStep(1.85f + i * 0.04f, 2.45f, t);
            float heightScale = Mathf.Clamp(eruptU, 0.08f, 1.05f);
            float widthScale = (0.85f + 0.15f * Mathf.Sin(t * 14.0f + i)) * taperFade;

            col.Beam.Visible = taperFade > 0.01f;
            col.Core.Visible = taperFade > 0.01f;
            col.FloorSeal.Visible = taperFade > 0.01f;
            col.CrossPivot.Visible = taperFade > 0.01f;

            float currentH = colH * heightScale;
            col.Beam.Position = col.GroundPos + Vector3.Up * (currentH * 0.5f);
            col.Beam.Scale = new Vector3(Mathf.Max(0.04f, widthScale), heightScale, Mathf.Max(0.04f, widthScale));
            VfxPrimitives.SetShaderParam(col.Beam, "alpha_scale", 0.90f * taperFade);
            VfxPrimitives.SetShaderParam(col.Beam, "emission_strength", 1.85f * taperFade);

            col.Core.Position = col.GroundPos + Vector3.Up * (currentH * 0.5f);
            col.Core.Scale = new Vector3(Mathf.Max(0.04f, widthScale), heightScale, Mathf.Max(0.04f, widthScale));
            VfxPrimitives.SetShaderParam(col.Core, "alpha_scale", 0.94f * taperFade);
            VfxPrimitives.SetShaderParam(col.Core, "emission_strength", 2.15f * taperFade);

            VfxPrimitives.SetShaderParam(col.FloorSeal, "progress", VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.20f)));
            VfxPrimitives.SetShaderParam(col.FloorSeal, "emission_strength", 1.80f * taperFade);

            // Spinning golden-white holy cross crowning each column
            float crossDissolve = VfxKit.SmoothStep(1.85f, 2.42f, t);
            col.CrossPivot.Position = col.GroundPos + Vector3.Up * (currentH + (0.14f + crossDissolve * 0.45f) * _scale);
            col.CrossPivot.Rotation = new Vector3(0.0f, age * 3.1f + i * 0.6f, 0.0f);
            col.CrossPivot.Scale = Vector3.One * Mathf.Max(0.05f, eruptU * (1.0f - crossDissolve * 0.35f));
            if (col.CrossMaterial is ShaderMaterial csm)
            {
                csm.SetShaderParameter("dissolve", crossDissolve);
                csm.SetShaderParameter("alpha_val", 0.96f * (1.0f - crossDissolve * 0.65f));
                csm.SetShaderParameter("emission_strength", 1.95f * taperFade);
            }

            // Per-column expanding rose-gold shock ring
            float ringU = age / 0.60f;
            if (ringU >= 0.0f && ringU < 1.0f)
            {
                col.ShockRing.Visible = true;
                float expand = VfxKit.EaseOutCubic(ringU);
                float s = Mathf.Lerp(0.45f, 2.45f, expand);
                col.ShockRing.Position = col.GroundPos + Vector3.Up * (0.085f + expand * 0.06f);
                col.ShockRing.Scale = new Vector3(s, 1.0f, s);
                if (col.ShockRing.MaterialOverride is StandardMaterial3D rstd)
                {
                    float alpha = (1.0f - VfxKit.EaseInCubic(ringU)) * 0.90f;
                    rstd.AlbedoColor = new Color(rstd.AlbedoColor.R, rstd.AlbedoColor.G, rstd.AlbedoColor.B, alpha);
                    rstd.EmissionEnergyMultiplier = 1.90f * (1.0f - ringU * 0.72f);
                }
            }
            else
            {
                col.ShockRing.Visible = false;
            }
        }
    }

    private void UpdateAffectedRingsAndMotes(float t)
    {
        for (int i = 0; i < _affectedShockRings.Count; i++)
        {
            ShockWaveSlot slot = _affectedShockRings[i];
            float age = t - (ImpactTime + slot.Delay);
            float u = age / 0.64f;
            if (age < 0.0f || u >= 1.0f)
            {
                slot.Ring.Visible = false;
                continue;
            }

            slot.Ring.Visible = true;
            float expand = VfxKit.EaseOutCubic(u);
            float s = Mathf.Lerp(0.50f, 2.80f, expand);
            slot.Ring.Position = slot.Center + Vector3.Up * (0.09f + expand * 0.06f);
            slot.Ring.Scale = new Vector3(s, 1.0f, s);
            if (slot.Ring.MaterialOverride is StandardMaterial3D std)
            {
                float alpha = (1.0f - VfxKit.EaseInCubic(u)) * 0.88f;
                std.AlbedoColor = new Color(std.AlbedoColor.R, std.AlbedoColor.G, std.AlbedoColor.B, alpha);
                std.EmissionEnergyMultiplier = 1.85f * (1.0f - u * 0.72f);
            }
        }

        float moteWindow = VfxKit.Span(t, 0.75f, Duration - 0.05f, 0.22f);
        for (int i = 0; i < GoldenMoteCount; i++)
        {
            MoteSlot m = _motes[i];
            if (moteWindow <= 0.01f)
            {
                m.Mesh.Visible = false;
                continue;
            }

            float age = Mathf.Max(0.0f, t - 0.75f);
            float cycle = (age * m.Speed * 0.6f + m.Phase) % 1.0f;
            float angle = t * 1.4f + i * 0.9f;
            float y = Mathf.Lerp(0.25f, 3.65f, cycle) * _scale;
            float twinkle = Mathf.Sin(cycle * Mathf.Pi);

            m.Mesh.Visible = true;
            m.Mesh.Position = m.Origin + new Vector3(
                Mathf.Cos(angle) * m.DriftRadius,
                y,
                Mathf.Sin(angle) * m.DriftRadius);
            m.Mesh.Rotation = new Vector3(t * 2.5f + i, angle, 0.0f);
            m.Mesh.Scale = Vector3.One * Mathf.Max(0.05f, twinkle * moteWindow);
        }

        if (_angelicSparks is not null)
        {
            _angelicSparks.Emitting = t >= 0.75f && t < Duration - 0.20f;
        }
    }

    private void UpdateLights(float t)
    {
        if (_casterLight is not null)
        {
            _casterLight.LightEnergy = Mathf.Min(3.2f, 2.5f * VfxKit.Span(t, 0.02f, 0.85f, 0.20f));
        }

        if (_impactLight is not null)
        {
            float sustain = VfxKit.Span(t, 0.58f, 2.15f, 0.22f) * 2.8f;
            float flash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.04f, 0.45f) * 3.9f : 0.0f;
            _impactLight.LightEnergy = Mathf.Min(4.0f, Mathf.Max(sustain, flash));
        }
    }

    private static Basis SafeLookingAt(Vector3 dir)
    {
        Vector3 n = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.96f ? Vector3.Right : Vector3.Up;
        return Basis.LookingAt(n, up);
    }
}
