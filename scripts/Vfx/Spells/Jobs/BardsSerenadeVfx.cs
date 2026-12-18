using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Bard / Dancer Aria Serenade VFX: luminous golden 6-point floor seal beneath caster,
/// 3 staggered treble-ripple soundwave rings pulsing outward, 6 glowing gold/amber/rose-gold melodic
/// light-note orbs dancing along sinusoidal wave ribbons across ally tiles, showering allies in
/// warm golden musical star-sparks and serene buff halos.
/// </summary>
[VfxSpell("bards_serenade")]
public partial class BardsSerenadeVfx : VfxBaseEffect
{
    private const int PulseRingCount = 3;
    private const int NoteOrbCount = 6;
    private const int RibbonSamples = 16;
    private const int MaxAllyTiles = 10;
    private const float Phase1End = 0.55f;
    private const float Phase2End = 1.65f;

    private static readonly VfxPalette[] NotePalettes =
    {
        // Warm Gold
        new(
            Core: new Color(1.00f, 0.98f, 0.88f, 1.0f),
            Primary: new Color(1.00f, 0.84f, 0.28f, 1.0f),
            Secondary: new Color(0.94f, 0.62f, 0.14f, 1.0f),
            DarkAccent: new Color(0.28f, 0.16f, 0.04f, 1.0f),
            LightColor: new Color(1.00f, 0.90f, 0.52f, 1.0f)),
        // Rose-Gold
        new(
            Core: new Color(1.00f, 0.95f, 0.92f, 1.0f),
            Primary: new Color(1.00f, 0.62f, 0.58f, 1.0f),
            Secondary: new Color(0.92f, 0.40f, 0.48f, 1.0f),
            DarkAccent: new Color(0.28f, 0.10f, 0.12f, 1.0f),
            LightColor: new Color(1.00f, 0.76f, 0.68f, 1.0f)),
        // Harmonic Teal Accent
        new(
            Core: new Color(0.88f, 1.00f, 0.98f, 1.0f),
            Primary: new Color(0.20f, 0.90f, 0.84f, 1.0f),
            Secondary: new Color(0.08f, 0.52f, 0.62f, 1.0f),
            DarkAccent: new Color(0.04f, 0.18f, 0.22f, 1.0f),
            LightColor: new Color(0.52f, 0.96f, 0.92f, 1.0f)),
        // Honey Amber Gold
        new(
            Core: new Color(1.00f, 0.96f, 0.82f, 1.0f),
            Primary: new Color(1.00f, 0.70f, 0.20f, 1.0f),
            Secondary: new Color(0.90f, 0.44f, 0.12f, 1.0f),
            DarkAccent: new Color(0.26f, 0.12f, 0.03f, 1.0f),
            LightColor: new Color(1.00f, 0.78f, 0.36f, 1.0f)),
        // Harmonic Magenta Accent
        new(
            Core: new Color(1.00f, 0.90f, 0.98f, 1.0f),
            Primary: new Color(0.96f, 0.32f, 0.78f, 1.0f),
            Secondary: new Color(0.64f, 0.14f, 0.68f, 1.0f),
            DarkAccent: new Color(0.22f, 0.04f, 0.24f, 1.0f),
            LightColor: new Color(1.00f, 0.54f, 0.88f, 1.0f)),
        // Luminous Rose
        new(
            Core: new Color(1.00f, 0.94f, 0.94f, 1.0f),
            Primary: new Color(1.00f, 0.56f, 0.62f, 1.0f),
            Secondary: new Color(0.88f, 0.34f, 0.52f, 1.0f),
            DarkAccent: new Color(0.26f, 0.08f, 0.14f, 1.0f),
            LightColor: new Color(1.00f, 0.70f, 0.76f, 1.0f))
    };

    private struct PulseRingSpec
    {
        public MeshInstance3D Node;
        public StandardMaterial3D Material;
        public float StartTime;
    }

    private struct NoteWaveSpec
    {
        public MeshInstance3D Orb;
        public StandardMaterial3D NoteMaterial;
        public MeshInstance3D Ribbon;
        public VfxPalette Palette;
        public Vector3 StartPos;
        public Vector3 AllyPos;
        public Vector3 SideAxis;
        public float Delay;
        public float WaveFreq;
        public float WaveAmp;
        public float PhaseOffset;
    }

    private struct AllyHaloSpec
    {
        public Vector3 GroundPos;
        public MeshInstance3D HaloRing;
        public StandardMaterial3D HaloMaterial;
        public float Delay;
        public bool SparkBurstSpawned;
    }

    private readonly PulseRingSpec[] _pulseRings = new PulseRingSpec[PulseRingCount];
    private readonly NoteWaveSpec[] _notes = new NoteWaveSpec[NoteOrbCount];
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly List<AllyHaloSpec> _allyHalos = new();

    private float _scale;
    private MeshInstance3D? _casterSeal;
    private OmniLight3D? _warmLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        VfxPalette gold = NotePalettes[0];

        // Luminous golden floor seal (starPoints = 6) beneath CasterPos
        _casterSeal = VfxPrimitives.CreateRuneSeal(1.05f * _scale, gold, starPoints: 6, spinSpeed: 1.0f, emission: 2.6f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.055f, 0.0f);
        AddChild(_casterSeal);

        // 3 staggered warm golden treble-ripple soundwave rings expanding from CasterPos
        for (int i = 0; i < PulseRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.56f * _scale, gold, emission: 2.9f);
            ring.Position = Context.CasterPos + new Vector3(0.0f, 0.08f, 0.0f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(gold.Primary, 2.9f);
            ring.MaterialOverride = mat;

            _pulseRings[i] = new PulseRingSpec
            {
                Node = ring,
                Material = mat,
                StartTime = 0.04f + i * 0.16f
            };
        }

        IReadOnlyList<Vector3> allyTargets = GetImpactPoints();
        ArrayMesh eighthNoteMesh = CreateEighthNoteMesh(0.38f * _scale);

        // 6 procedural 3D eighth-note meshes dancing upward along graceful golden-rose & harmonic staff ribbons
        for (int i = 0; i < NoteOrbCount; i++)
        {
            VfxPalette notePal = NotePalettes[i % NotePalettes.Length];
            Vector3 allyPos = allyTargets[i % allyTargets.Count];
            Vector3 startPos = Context.CasterPos + Vector3.Up * ((0.85f + 0.12f * (i % 3)) * _scale);
            Vector3 span = allyPos - Context.CasterPos;
            Vector3 sideAxis = VfxKit.HorizontalPerpendicular(span);

            StandardMaterial3D noteMat = VfxPrimitives.CreateEmissiveMaterial(notePal.Primary, emissionEnergy: 2.6f, additive: false, unshaded: true);
            noteMat.Emission = notePal.Core;
            noteMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

            MeshInstance3D orb = new()
            {
                Mesh = eighthNoteMesh,
                MaterialOverride = noteMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(orb);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(notePal, emission: 3.1f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.34f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _notes[i] = new NoteWaveSpec
            {
                Orb = orb,
                NoteMaterial = noteMat,
                Ribbon = ribbon,
                Palette = notePal,
                StartPos = startPos,
                AllyPos = allyPos,
                SideAxis = sideAxis,
                Delay = i * 0.055f,
                WaveFreq = 2.4f + (i % 2) * 0.6f,
                WaveAmp = (0.48f + 0.14f * (i % 3)) * _scale * ((i % 2 == 0) ? 1.0f : -1.0f),
                PhaseOffset = i * 1.05f
            };
        }

        // Serene buff halos across GetImpactPoints() ally positions (up to 10)
        _allyHalos.Clear();
        int allyCap = Mathf.Min(allyTargets.Count, MaxAllyTiles);
        for (int i = 0; i < allyCap; i++)
        {
            VfxPalette haloPal = NotePalettes[i % NotePalettes.Length];
            MeshInstance3D halo = VfxPrimitives.CreateShockRing(0.46f * _scale, 0.64f * _scale, haloPal, emission: 2.8f);
            halo.Visible = false;
            AddChild(halo);

            StandardMaterial3D haloMat = halo.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(haloPal.Primary, 2.8f);
            halo.MaterialOverride = haloMat;

            _allyHalos.Add(new AllyHaloSpec
            {
                GroundPos = allyTargets[i],
                HaloRing = halo,
                HaloMaterial = haloMat,
                Delay = i * 0.04f,
                SparkBurstSpawned = false
            });
        }

        _warmLight = VfxPrimitives.CreateDynamicLight(gold.LightColor, energy: 1.6f, range: 7.5f * _scale);
        _warmLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_warmLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.12f, 0.20f, -1.0f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateTreblePulseRings(t);
        UpdateMelodicNotesAndRibbons(t);
        UpdateAllyBuffHalos(t);
        UpdateWarmLight(t);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.26f));
        float fade = 1.0f - VfxKit.SmoothStep(1.45f, 2.15f, t);
        _casterSeal.Visible = fade > 0.01f;
        _casterSeal.Scale = Vector3.One * reveal;
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", reveal);
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.6f * fade);
    }

    private void UpdateTreblePulseRings(float t)
    {
        const float pulseDur = 0.62f;

        for (int i = 0; i < PulseRingCount; i++)
        {
            PulseRingSpec pulse = _pulseRings[i];
            float age = t - pulse.StartTime;
            if (age <= 0.0f || age >= pulseDur)
            {
                pulse.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / pulseDur);
            float easeU = VfxKit.EaseOutCubic(u);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.18f);
            float ringScale = Mathf.Lerp(0.45f, 3.1f * _scale, easeU);

            pulse.Node.Visible = alpha > 0.01f;
            pulse.Node.Position = Context.CasterPos + Vector3.Up * ((0.08f + 0.35f * easeU) * _scale);
            pulse.Node.Scale = new Vector3(ringScale, 1.0f, ringScale);

            Color c = NotePalettes[0].Primary;
            pulse.Material.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
            pulse.Material.EmissionEnergyMultiplier = 2.9f * alpha;
        }
    }

    private void UpdateMelodicNotesAndRibbons(float t)
    {
        const float noteStartBase = 0.48f;
        const float noteLife = 1.68f;
        const float trailWindow = 0.34f;

        Camera3D? cam = GetViewport()?.GetCamera3D();

        for (int i = 0; i < NoteOrbCount; i++)
        {
            NoteWaveSpec note = _notes[i];
            float startTime = noteStartBase + note.Delay;
            float endTime = Mathf.Min(Duration, startTime + noteLife);

            if (t < startTime || t > endTime)
            {
                note.Orb.Visible = false;
                note.Ribbon.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - startTime) / (endTime - startTime));
            float fade = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.16f);
            float pop = VfxKit.EaseOutBack(VfxKit.Clamp01((t - startTime) / 0.18f));
            float pulse = 1.0f + 0.16f * Mathf.Sin(t * 14.0f + note.PhaseOffset);

            Vector3 notePos = EvaluateMelodicWavePos(in note, t - startTime, endTime - startTime);
            note.Orb.Visible = fade > 0.01f;
            note.Orb.Position = notePos;

            // Face the 3D eighth-note toward the camera with a gentle musical sway
            Basis faceBasis = Basis.Identity;
            if (cam is not null)
            {
                Vector3 toCam = cam.GlobalPosition - note.Orb.GlobalPosition;
                if (toCam.LengthSquared() > 1e-4f)
                {
                    faceBasis = Basis.LookingAt(-toCam.Normalized(), Vector3.Up);
                }
            }
            float swayAngle = Mathf.Sin(t * 5.2f + note.PhaseOffset) * 0.16f;
            faceBasis = faceBasis.Rotated(faceBasis.Z, swayAngle);
            float noteScale = pop * pulse * fade;
            note.Orb.Basis = new Basis(faceBasis.X * noteScale, faceBasis.Y * noteScale, faceBasis.Z * noteScale);
            note.NoteMaterial.AlbedoColor = new Color(note.Palette.Primary.R, note.Palette.Primary.G, note.Palette.Primary.B, fade);
            note.NoteMaterial.EmissionEnergyMultiplier = 2.6f * fade;

            float headAge = t - startTime;
            float tailAge = Mathf.Max(0.0f, headAge - trailWindow);
            if (headAge - tailAge < 0.015f || fade <= 0.02f)
            {
                note.Ribbon.Visible = false;
                continue;
            }

            note.Ribbon.Visible = true;
            float totalSpan = endTime - startTime;
            for (int s = 0; s < RibbonSamples; s++)
            {
                float frac = s / (float)(RibbonSamples - 1);
                float sampleAge = Mathf.Lerp(headAge, tailAge, frac);
                _ribbonPoints[s] = EvaluateMelodicWavePos(in note, sampleAge, totalSpan);
            }

            VfxPrimitives.SetShaderParam(note.Ribbon, "alpha_scale", fade);
            VfxPrimitives.UpdateRibbon(note.Ribbon, _ribbonPoints, 0.22f * _scale * fade, 0.04f * _scale * fade);
        }
    }

    private Vector3 EvaluateMelodicWavePos(in NoteWaveSpec note, float age, float totalSpan)
    {
        float u = VfxKit.Clamp01(age / Mathf.Max(0.05f, totalSpan));
        float sweepU = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.58f));
        float danceU = VfxKit.Clamp01((u - 0.35f) / 0.65f);

        Vector3 basePos = note.StartPos.Lerp(note.AllyPos + Vector3.Up * (0.65f * _scale), sweepU);
        float sway = Mathf.Sin(u * Mathf.Tau * note.WaveFreq + note.PhaseOffset) * note.WaveAmp * (1.0f - 0.45f * danceU);
        float verticalWave = Mathf.Sin(u * Mathf.Tau * 1.5f + note.PhaseOffset) * (0.28f * _scale);
        float floatUp = danceU * (1.75f * _scale);

        Vector3 spiralOffset = new Vector3(
            Mathf.Cos(u * Mathf.Tau * 1.8f + note.PhaseOffset),
            0.0f,
            Mathf.Sin(u * Mathf.Tau * 1.8f + note.PhaseOffset)) * (0.36f * _scale * danceU);

        return basePos + note.SideAxis * sway + spiralOffset + Vector3.Up * (verticalWave + floatUp);
    }

    private void UpdateAllyBuffHalos(float t)
    {
        const float haloDuration = 1.25f;

        for (int i = 0; i < _allyHalos.Count; i++)
        {
            AllyHaloSpec spec = _allyHalos[i];
            float beatTime = ImpactTime + spec.Delay;

            if (t >= beatTime && !spec.SparkBurstSpawned)
            {
                spec.SparkBurstSpawned = true;
                _allyHalos[i] = spec;
                SpawnAllyMusicalBurst(spec.GroundPos, NotePalettes[i % NotePalettes.Length]);
            }

            float age = t - beatTime;
            if (age <= 0.0f || age >= haloDuration)
            {
                spec.HaloRing.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(age / haloDuration);
            float easeU = VfxKit.EaseOutCubic(u);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f);

            spec.HaloRing.Visible = alpha > 0.01f;
            spec.HaloRing.Position = spec.GroundPos + Vector3.Up * (Mathf.Lerp(0.16f, 2.05f, easeU) * _scale);
            float haloScale = Mathf.Lerp(1.15f, 0.78f, u) * (1.0f + 0.08f * Mathf.Sin(u * Mathf.Tau));
            spec.HaloRing.Scale = new Vector3(haloScale, 1.0f, haloScale);
            spec.HaloRing.Rotation = new Vector3(0.0f, u * 2.8f + i * 0.7f, 0.0f);

            VfxPalette pal = NotePalettes[i % NotePalettes.Length];
            spec.HaloMaterial.AlbedoColor = new Color(pal.Primary.R, pal.Primary.G, pal.Primary.B, alpha);
            spec.HaloMaterial.EmissionEnergyMultiplier = 2.8f * alpha;
        }
    }

    private void UpdateWarmLight(float t)
    {
        if (_warmLight is null)
        {
            return;
        }

        float travelU = VfxKit.Clamp01((t - Phase1End * 0.5f) / (ImpactTime - Phase1End * 0.5f));
        _warmLight.Position = Context.CasterPos.Lerp(Context.TargetPos, travelU) + Vector3.Up * (1.35f * _scale);

        float phase1 = VfxKit.SmoothStep(0.0f, Phase1End, t) * 2.0f;
        float impactGlow = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.08f, 0.42f) * 3.0f : 0.0f;
        float fadeOut = 1.0f - VfxKit.SmoothStep(Phase2End, Duration, t);
        _warmLight.LightEnergy = (phase1 + impactGlow) * fadeOut;
    }

    private void SpawnAllyMusicalBurst(Vector3 allyPos, VfxPalette palette)
    {
        CpuParticles3D notes = VfxPrimitives.CreateParticleBurst(
            count: 24,
            lifetime: 0.78f,
            speedMin: 1.3f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: palette.Core,
            endColor: palette.Primary,
            gravity: new Vector3(0.0f, 1.6f, 0.0f),
            spread: 145.0f,
            starSprite: true,
            additive: true);
        notes.Position = allyPos + Vector3.Up * (0.50f * _scale);
        AddChild(notes);
    }

    private static ArrayMesh CreateEighthNoteMesh(float totalHeight = 0.38f)
    {
        float s = totalHeight / 0.38f;
        float halfZ = 0.018f * s;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Tilted oval note head centered at (-0.045, -0.115)
        const int segs = 12;
        Vector2 headCenter = new(-0.045f * s, -0.115f * s);
        float rx = 0.082f * s;
        float ry = 0.056f * s;
        float tilt = 0.34f;
        float ct = Mathf.Cos(tilt);
        float stilt = Mathf.Sin(tilt);

        Vector3 fCenter = new(headCenter.X, headCenter.Y, halfZ);
        Vector3 bCenter = new(headCenter.X, headCenter.Y, -halfZ);
        for (int i = 0; i < segs; i++)
        {
            float a0 = (i / (float)segs) * Mathf.Tau;
            float a1 = ((i + 1) / (float)segs) * Mathf.Tau;
            Vector2 p0 = new(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry);
            Vector2 p1 = new(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry);
            Vector2 r0 = headCenter + new Vector2(p0.X * ct - p0.Y * stilt, p0.X * stilt + p0.Y * ct);
            Vector2 r1 = headCenter + new Vector2(p1.X * ct - p1.Y * stilt, p1.X * stilt + p1.Y * ct);

            AddNoteTri(st, fCenter, new Vector3(r0.X, r0.Y, halfZ), new Vector3(r1.X, r1.Y, halfZ));
            AddNoteTri(st, bCenter, new Vector3(r1.X, r1.Y, -halfZ), new Vector3(r0.X, r0.Y, -halfZ));
            AddNoteQuad(
                st,
                new Vector3(r0.X, r0.Y, -halfZ),
                new Vector3(r1.X, r1.Y, -halfZ),
                new Vector3(r1.X, r1.Y, halfZ),
                new Vector3(r0.X, r0.Y, halfZ));
        }

        // Vertical stem on right side of note head up to y = +0.19 * s
        AddNoteBox(st, new Vector3(0.022f * s, 0.035f * s, 0.0f), new Vector3(0.030f * s, 0.310f * s, halfZ * 1.8f));

        // Curved eighth-note flag sweeping down-right from top of stem
        Vector2[] flagTop =
        {
            new(0.022f * s, 0.190f * s),
            new(0.115f * s, 0.135f * s),
            new(0.165f * s, 0.065f * s),
            new(0.125f * s, -0.015f * s)
        };
        Vector2[] flagBot =
        {
            new(0.022f * s, 0.140f * s),
            new(0.095f * s, 0.095f * s),
            new(0.132f * s, 0.042f * s),
            new(0.105f * s, -0.020f * s)
        };

        for (int i = 0; i < flagTop.Length - 1; i++)
        {
            Vector3 t0f = new(flagTop[i].X, flagTop[i].Y, halfZ * 0.85f);
            Vector3 t1f = new(flagTop[i + 1].X, flagTop[i + 1].Y, halfZ * 0.85f);
            Vector3 b1f = new(flagBot[i + 1].X, flagBot[i + 1].Y, halfZ * 0.85f);
            Vector3 b0f = new(flagBot[i].X, flagBot[i].Y, halfZ * 0.85f);

            Vector3 t0b = new(flagTop[i].X, flagTop[i].Y, -halfZ * 0.85f);
            Vector3 t1b = new(flagTop[i + 1].X, flagTop[i + 1].Y, -halfZ * 0.85f);
            Vector3 b1b = new(flagBot[i + 1].X, flagBot[i + 1].Y, -halfZ * 0.85f);
            Vector3 b0b = new(flagBot[i].X, flagBot[i].Y, -halfZ * 0.85f);

            AddNoteQuad(st, b0f, b1f, t1f, t0f);
            AddNoteQuad(st, t0b, t1b, b1b, b0b);
            AddNoteQuad(st, t0b, t0f, t1f, t1b);
            AddNoteQuad(st, b1b, b1f, b0f, b0b);
        }

        return st.Commit();
    }

    private static void AddNoteBox(SurfaceTool st, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3 p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = center + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p110 = center + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p010 = center + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p001 = center + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = center + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p111 = center + new Vector3(h.X, h.Y, h.Z);
        Vector3 p011 = center + new Vector3(-h.X, h.Y, h.Z);

        AddNoteQuad(st, p001, p101, p111, p011);
        AddNoteQuad(st, p100, p000, p010, p110);
        AddNoteQuad(st, p101, p100, p110, p111);
        AddNoteQuad(st, p000, p001, p011, p010);
        AddNoteQuad(st, p011, p111, p110, p010);
        AddNoteQuad(st, p000, p100, p101, p001);
    }

    private static void AddNoteTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Back;
        st.SetNormal(n);
        st.AddVertex(a);
        st.SetNormal(n);
        st.AddVertex(b);
        st.SetNormal(n);
        st.AddVertex(c);
    }

    private static void AddNoteQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        AddNoteTri(st, a, b, c);
        AddNoteTri(st, a, c, d);
    }
}
