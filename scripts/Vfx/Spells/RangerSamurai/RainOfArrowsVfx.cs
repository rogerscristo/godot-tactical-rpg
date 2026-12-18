using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Archer Barrage / Rain of Arrows VFX: fires 6 luminous green-gold volley arrows
/// steeply skyward with a crisp launch ring, rains 20 shimmering cyan-gold-trailed arrows steeply
/// down across all target tiles with staggered dust/spark impacts, and dissolves the impaled shafts.
/// </summary>
[VfxSpell("rain_of_arrows")]
public partial class RainOfArrowsVfx : VfxBaseEffect
{
    private const int VolleyArrowCount = 6;
    private const int RainArrowCount = 28;
    private const int TrailSamples = 8;
    private const int MaxTileRings = 10;

    private static readonly VfxPalette GreenGoldArrowPalette = new(
        Core: new Color(0.98f, 1.00f, 0.84f, 1.0f),
        Primary: new Color(0.56f, 0.98f, 0.36f, 1.0f),
        Secondary: new Color(0.96f, 0.78f, 0.22f, 1.0f),
        DarkAccent: new Color(0.14f, 0.28f, 0.08f, 1.0f),
        LightColor: new Color(0.78f, 1.00f, 0.56f, 1.0f));

    private static readonly VfxPalette CyanGoldStreakPalette = new(
        Core: new Color(0.96f, 1.00f, 0.94f, 1.0f),
        Primary: new Color(0.28f, 0.94f, 0.86f, 1.0f),
        Secondary: new Color(0.98f, 0.82f, 0.24f, 1.0f),
        DarkAccent: new Color(0.08f, 0.24f, 0.22f, 1.0f),
        LightColor: new Color(0.62f, 0.98f, 0.84f, 1.0f));

    private sealed class VolleyArrow
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Color BaseColor { get; init; }
        public required MeshInstance3D Trail { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 SkyPos { get; init; }
        public required float StartTime { get; init; }
        public required float EndTime { get; init; }
    }

    private sealed class RainArrow
    {
        public required MeshInstance3D Mesh { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public required Color BaseColor { get; init; }
        public required MeshInstance3D TipGlow { get; init; }
        public required MeshInstance3D Trail { get; init; }
        public required MeshInstance3D ImpactRing { get; init; }
        public required Vector3 SkyPos { get; init; }
        public required Vector3 LandPos { get; init; }
        public required Vector3 FallDir { get; init; }
        public required float StartTime { get; init; }
        public required float LandTime { get; init; }
        public required bool SpawnMiniBurst { get; init; }
        public bool MiniBurstSpawned { get; set; }
    }

    private readonly List<VolleyArrow> _volleyArrows = new();
    private readonly List<RainArrow> _rainArrows = new();
    private readonly List<MeshInstance3D> _tileMarks = new();
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];

    private float _scale;
    private Vector3 _launchOrigin;
    private Vector3 _forward;
    private Vector3 _right;
    private Vector3 _skyAimCenter;
    private bool _launchBurstTriggered;

    private MeshInstance3D? _launchRing;
    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _mainImpactRing;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.90f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _launchBurstTriggered = false;
        _launchOrigin = Context.CasterPos + Vector3.Up * (1.10f * _scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist > 0.25f ? flatDelta / dist : Vector3.Forward;
        _right = VfxKit.HorizontalPerpendicular(_forward);
        _skyAimCenter = _launchOrigin + _forward * (1.85f * _scale) + Vector3.Up * (7.8f * _scale);

        SetupLaunchVisuals();
        SetupVolleyArrows();
        SetupRainArrows();

        _dynamicLight = VfxPrimitives.CreateDynamicLight(
            GreenGoldArrowPalette.LightColor,
            energy: 1.6f,
            range: 7.5f * _scale);
        _dynamicLight.Position = _launchOrigin;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.28f, -1.5f);

        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int burstTiles = Mathf.Min(impactPoints.Count, 5);
        for (int i = 0; i < burstTiles; i++)
        {
            SpawnLandingBurst(impactPoints[i], sparkCount: i == 0 ? 28 : 14, dustCount: i == 0 ? 16 : 8, scaleBoost: i == 0 ? 1.15f : 0.85f);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        if (dt > 0.0f)
        {
            if (!_launchBurstTriggered && t >= 0.03f)
            {
                _launchBurstTriggered = true;
                SpawnLaunchBurst();
            }

            for (int i = 0; i < _rainArrows.Count; i++)
            {
                RainArrow arrow = _rainArrows[i];
                if (arrow.SpawnMiniBurst && !arrow.MiniBurstSpawned && t >= arrow.LandTime)
                {
                    arrow.MiniBurstSpawned = true;
                    SpawnLandingBurst(arrow.LandPos, sparkCount: 10, dustCount: 6, scaleBoost: 0.72f);
                }
            }
        }

        UpdateLaunchVisuals(t);
        UpdateVolleyArrows(t);
        UpdateRainArrows(t);
        UpdateTileMarksAndMainRing(t);
        UpdateLight(t);
    }

    private void SetupLaunchVisuals()
    {
        _casterSeal = VfxPrimitives.CreateRuneSeal(
            0.78f * _scale,
            GreenGoldArrowPalette,
            starPoints: 6,
            spinSpeed: 2.0f,
            emission: 2.5f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        Vector3 skyDir = (_skyAimCenter - _launchOrigin).Normalized();
        _launchRing = VfxPrimitives.CreateShockRing(
            0.26f * _scale,
            0.46f * _scale,
            GreenGoldArrowPalette,
            emission: 3.4f);
        _launchRing.Transform = new Transform3D(BuildAlignedYBasis(skyDir), _launchOrigin + skyDir * (0.28f * _scale));
        AddChild(_launchRing);

        _mainImpactRing = VfxPrimitives.CreateShockRing(
            0.35f * _scale,
            0.72f * _scale,
            CyanGoldStreakPalette,
            emission: 3.2f);
        _mainImpactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.075f, 0.0f);
        _mainImpactRing.Visible = false;
        AddChild(_mainImpactRing);

        _tileMarks.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int markCount = Mathf.Min(impactPoints.Count, MaxTileRings);
        for (int i = 0; i < markCount; i++)
        {
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(
                0.76f * _scale,
                CyanGoldStreakPalette,
                patternType: 0,
                emission: 1.5f);
            mark.Position = impactPoints[i] + new Vector3(0.0f, 0.045f, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _tileMarks.Add(mark);
        }
    }

    private void SetupVolleyArrows()
    {
        _volleyArrows.Clear();
        ArrayMesh arrowMesh = VfxPrimitives.CreateArrowMesh(1.2f * _scale);

        for (int i = 0; i < VolleyArrowCount; i++)
        {
            float spreadFrac = (i - (VolleyArrowCount - 1) * 0.5f) / ((VolleyArrowCount - 1) * 0.5f);
            Vector3 startPos = _launchOrigin
                + _right * (spreadFrac * 0.24f * _scale)
                + Vector3.Up * ((VfxKit.Hash(i, 7, 13) - 0.5f) * 0.14f * _scale);

            Vector3 skyPos = _skyAimCenter
                + _right * (spreadFrac * 1.45f * _scale)
                + _forward * ((VfxKit.Hash(i, 19, 3) - 0.5f) * 0.85f * _scale);

            Color bodyColor = new(0.06f, 0.24f, 0.16f, 1.0f);
            Color rimColor = i % 2 == 0 ? CyanGoldStreakPalette.Secondary : GreenGoldArrowPalette.Primary;
            StandardMaterial3D mat = VfxPrimitives.CreateSmokePuffMaterial(bodyColor, rimColor, 0.98f);
            mat.EmissionEnergyMultiplier = 1.15f;

            MeshInstance3D mesh = new()
            {
                Mesh = arrowMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(mesh);

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(
                GreenGoldArrowPalette,
                emission: 3.0f,
                jitterAmp: 0.02f);
            trail.Visible = false;
            AddChild(trail);

            float startTime = 0.03f + i * 0.032f;
            _volleyArrows.Add(new VolleyArrow
            {
                Mesh = mesh,
                Material = mat,
                BaseColor = bodyColor,
                Trail = trail,
                StartPos = startPos,
                SkyPos = skyPos,
                StartTime = startTime,
                EndTime = startTime + 0.34f
            });
        }
    }

    private void SetupRainArrows()
    {
        _rainArrows.Clear();
        ArrayMesh arrowMesh = VfxPrimitives.CreateArrowMesh(1.2f * _scale);
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < RainArrowCount; i++)
        {
            Vector3 tileCenter = impactPoints[i % impactPoints.Count];
            float angle = VfxKit.Hash(i, 11, 29) * Mathf.Tau;
            float radius = (0.10f + 0.42f * Mathf.Sqrt(VfxKit.Hash(i, 37, 43))) * _scale;
            Vector3 landPos = tileCenter + new Vector3(
                Mathf.Cos(angle) * radius,
                0.02f,
                Mathf.Sin(angle) * radius);

            // Angled descent (~24 deg off vertical) so full 1.2f shafts read clearly.
            float angledForward = (3.15f + 0.45f * VfxKit.Hash(i, 53, 7)) * _scale;
            float angledLateral = (VfxKit.Hash(i, 61, 17) - 0.5f) * 0.85f * _scale;
            Vector3 skyPos = landPos
                - _forward * angledForward
                + _right * angledLateral
                + Vector3.Up * (7.5f * _scale);

            Vector3 fallDir = (landPos - skyPos).Normalized();

            bool isEmerald = i % 2 == 0;
            Color bodyColor = isEmerald
                ? new Color(0.05f, 0.22f, 0.14f, 1.0f)
                : new Color(0.24f, 0.18f, 0.05f, 1.0f);
            Color rimColor = (i % 3 == 0)
                ? CyanGoldStreakPalette.Primary
                : CyanGoldStreakPalette.Secondary;

            StandardMaterial3D mat = VfxPrimitives.CreateSmokePuffMaterial(bodyColor, rimColor, 0.98f);
            mat.EmissionEnergyMultiplier = 1.15f;

            MeshInstance3D mesh = new()
            {
                Mesh = arrowMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(mesh);

            VfxPalette tipPal = i % 2 == 0 ? CyanGoldStreakPalette : GreenGoldArrowPalette;
            MeshInstance3D tipGlow = VfxPrimitives.CreateEnergySphere(0.065f * _scale, tipPal, emission: 2.8f, displaceAmp: 0.01f);
            tipGlow.Visible = false;
            AddChild(tipGlow);

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(
                CyanGoldStreakPalette,
                emission: 3.4f,
                jitterAmp: 0.018f);
            trail.Visible = false;
            AddChild(trail);

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                0.11f * _scale,
                0.24f * _scale,
                CyanGoldStreakPalette,
                emission: 2.6f);
            ring.Position = new Vector3(landPos.X, tileCenter.Y + 0.055f, landPos.Z);
            ring.Visible = false;
            AddChild(ring);

            // Cluster flight timing densely across ImpactTime (0.72..1.05s)
            int cluster = i / 7; // 0..3
            int inCluster = i % 7;
            float fallDur = 0.20f + 0.03f * VfxKit.Hash(i, 83, 11);
            float landTime = Mathf.Clamp(0.72f + cluster * 0.085f + inCluster * 0.012f + VfxKit.Hash(i, 79, 5) * 0.02f, 0.72f, 1.05f);
            float startTime = landTime - fallDur;

            _rainArrows.Add(new RainArrow
            {
                Mesh = mesh,
                Material = mat,
                BaseColor = bodyColor,
                TipGlow = tipGlow,
                Trail = trail,
                ImpactRing = ring,
                SkyPos = skyPos,
                LandPos = landPos,
                FallDir = fallDir,
                StartTime = startTime,
                LandTime = landTime,
                SpawnMiniBurst = (i % 4 == 0)
            });
        }
    }

    private void UpdateLaunchVisuals(float t)
    {
        if (_casterSeal is not null)
        {
            float open = VfxKit.Clamp01(t / 0.20f);
            float fade = 1.0f - VfxKit.SmoothStep(0.32f, 0.62f, t);
            _casterSeal.Visible = fade > 0.01f;
            _casterSeal.Scale = Vector3.One * VfxKit.EaseOutBack(open);
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", open);
            VfxPrimitives.SetShaderParam(_casterSeal, "primary_color", new Color(
                GreenGoldArrowPalette.Primary.R,
                GreenGoldArrowPalette.Primary.G,
                GreenGoldArrowPalette.Primary.B,
                fade));
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.5f * fade);
        }

        if (_launchRing is not null)
        {
            float u = VfxKit.Clamp01(t / 0.36f);
            float fade = 1.0f - VfxKit.EaseOutQuad(u);
            float ringScale = Mathf.Lerp(0.45f, 2.75f, VfxKit.EaseOutCubic(u));
            _launchRing.Visible = u < 0.99f;
            _launchRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            ApplyRingAlpha(_launchRing, GreenGoldArrowPalette.Core, fade, 3.4f);
        }
    }

    private void UpdateVolleyArrows(float t)
    {
        for (int i = 0; i < _volleyArrows.Count; i++)
        {
            VolleyArrow v = _volleyArrows[i];
            if (t < v.StartTime || t > v.EndTime + 0.08f)
            {
                v.Mesh.Visible = false;
                v.Trail.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - v.StartTime) / (v.EndTime - v.StartTime));
            float flyU = VfxKit.EaseOutQuad(u);
            float fade = 1.0f - VfxKit.SmoothStep(0.72f, 1.0f, u);

            Vector3 pos = v.StartPos.Lerp(v.SkyPos, flyU);
            Vector3 dir = (v.SkyPos - v.StartPos).Normalized();
            Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;

            v.Mesh.Visible = fade > 0.01f;
            v.Mesh.Transform = new Transform3D(Basis.LookingAt(dir, up), pos);
            v.Material.AlbedoColor = new Color(
                v.BaseColor.R,
                v.BaseColor.G,
                v.BaseColor.B,
                fade);
            v.Material.EmissionEnergyMultiplier = 1.15f * fade;

            float tailU = Mathf.Max(0.0f, flyU - 0.34f);
            if (flyU - tailU > 0.02f && fade > 0.02f)
            {
                v.Trail.Visible = true;
                for (int s = 0; s < TrailSamples; s++)
                {
                    float frac = s / (float)(TrailSamples - 1);
                    _trailBuffer[s] = v.StartPos.Lerp(v.SkyPos, Mathf.Lerp(flyU, tailU, frac));
                }

                VfxPrimitives.UpdateRibbon(v.Trail, _trailBuffer, 0.20f * _scale * fade, 0.03f * _scale * fade);
                VfxPrimitives.SetShaderParam(v.Trail, "alpha_scale", fade);
            }
            else
            {
                v.Trail.Visible = false;
            }
        }
    }

    private void UpdateRainArrows(float t)
    {
        float dissolveU = VfxKit.SmoothStep(1.55f, Duration, t);

        for (int i = 0; i < _rainArrows.Count; i++)
        {
            RainArrow r = _rainArrows[i];
            if (t < r.StartTime || dissolveU >= 0.995f)
            {
                r.Mesh.Visible = false;
                r.TipGlow.Visible = false;
                r.Trail.Visible = false;
                r.ImpactRing.Visible = false;
                continue;
            }

            Vector3 up = Mathf.Abs(r.FallDir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
            Basis arrowBasis = Basis.LookingAt(r.FallDir, up);

            if (t < r.LandTime)
            {
                float rawU = VfxKit.Clamp01((t - r.StartTime) / Mathf.Max(0.05f, r.LandTime - r.StartTime));
                float flyU = Mathf.Lerp(rawU, rawU * rawU, 0.45f);
                Vector3 pos = r.SkyPos.Lerp(r.LandPos, flyU);

                r.Mesh.Visible = true;
                r.Mesh.Transform = new Transform3D(arrowBasis, pos);
                r.Material.AlbedoColor = new Color(r.BaseColor.R, r.BaseColor.G, r.BaseColor.B, 0.98f);
                r.Material.EmissionEnergyMultiplier = 1.25f;

                r.TipGlow.Visible = true;
                r.TipGlow.Position = pos + r.FallDir * (0.48f * _scale);
                VfxPrimitives.SetShaderParam(r.TipGlow, "alpha_scale", 0.95f);

                float tailU = Mathf.Max(0.0f, flyU - 0.36f);
                if (flyU - tailU > 0.02f)
                {
                    r.Trail.Visible = true;
                    for (int s = 0; s < TrailSamples; s++)
                    {
                        float frac = s / (float)(TrailSamples - 1);
                        _trailBuffer[s] = r.SkyPos.Lerp(r.LandPos, Mathf.Lerp(flyU, tailU, frac));
                    }

                    VfxPrimitives.UpdateRibbon(r.Trail, _trailBuffer, 0.22f * _scale, 0.03f * _scale);
                    VfxPrimitives.SetShaderParam(r.Trail, "alpha_scale", 1.0f);
                }
                else
                {
                    r.Trail.Visible = false;
                }

                r.ImpactRing.Visible = false;
            }
            else
            {
                float postLand = t - r.LandTime;
                float quiver = VfxKit.Bell(postLand, 0.01f, 0.10f) * Mathf.Sin(postLand * 65.0f + i) * 0.05f;
                float shimmer = 0.78f + 0.35f * VfxKit.Flicker(t + i * 0.19f, 16.0f);
                float alpha = 1.0f - VfxKit.EaseInCubic(dissolveU);

                // Embed tip cleanly into tile while full 1.2f shaft + broadhead + fletching stand crisply above floor.
                Vector3 embeddedPos = r.LandPos - r.FallDir * (0.42f * _scale);
                Basis quiverBasis = arrowBasis.Rotated(_right, quiver);
                Vector3 dissolveScale = new(1.0f - 0.55f * dissolveU, 1.0f - 0.55f * dissolveU, 1.0f - 0.25f * dissolveU);
                Basis finalBasis = new(
                    quiverBasis.X * dissolveScale.X,
                    quiverBasis.Y * dissolveScale.Y,
                    quiverBasis.Z * dissolveScale.Z);

                r.Mesh.Visible = alpha > 0.01f;
                r.Mesh.Transform = new Transform3D(finalBasis, embeddedPos);
                r.Material.AlbedoColor = new Color(r.BaseColor.R, r.BaseColor.G, r.BaseColor.B, alpha * 0.98f);
                r.Material.EmissionEnergyMultiplier = 1.15f * shimmer * alpha;

                r.TipGlow.Visible = alpha > 0.02f;
                r.TipGlow.Position = embeddedPos + r.FallDir * (0.36f * _scale);
                VfxPrimitives.SetShaderParam(r.TipGlow, "alpha_scale", alpha * 0.85f);

                // Trail collapses swiftly into the tile on impact.
                float trailFade = 1.0f - VfxKit.Clamp01(postLand / 0.14f);
                if (trailFade > 0.02f)
                {
                    r.Trail.Visible = true;
                    float tailU = Mathf.Lerp(0.64f, 1.0f, 1.0f - trailFade);
                    for (int s = 0; s < TrailSamples; s++)
                    {
                        float frac = s / (float)(TrailSamples - 1);
                        _trailBuffer[s] = r.SkyPos.Lerp(r.LandPos, Mathf.Lerp(1.0f, tailU, frac));
                    }

                    VfxPrimitives.UpdateRibbon(r.Trail, _trailBuffer, 0.20f * _scale * trailFade, 0.03f * _scale * trailFade);
                    VfxPrimitives.SetShaderParam(r.Trail, "alpha_scale", trailFade);
                }
                else
                {
                    r.Trail.Visible = false;
                }

                float ringU = VfxKit.Clamp01(postLand / 0.34f);
                if (ringU < 0.98f)
                {
                    r.ImpactRing.Visible = true;
                    float ringAlpha = 1.0f - VfxKit.EaseOutQuad(ringU);
                    float ringScale = Mathf.Lerp(0.32f, 1.75f, VfxKit.EaseOutCubic(ringU));
                    r.ImpactRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                    ApplyRingAlpha(r.ImpactRing, CyanGoldStreakPalette.Core, ringAlpha, 2.6f);
                }
                else
                {
                    r.ImpactRing.Visible = false;
                }
            }
        }
    }

    private void UpdateTileMarksAndMainRing(float t)
    {
        float markProg = VfxKit.Clamp01((t - 0.55f) / 0.45f);
        float markFade = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
        for (int i = 0; i < _tileMarks.Count; i++)
        {
            MeshInstance3D mark = _tileMarks[i];
            mark.Visible = t >= 0.55f && markFade > 0.01f;
            VfxPrimitives.SetShaderParam(mark, "progress", markProg);
            VfxPrimitives.SetShaderParam(mark, "fade", markFade * 0.72f);
        }

        if (_mainImpactRing is not null)
        {
            if (t < ImpactTime)
            {
                _mainImpactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.62f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.45f, 3.35f, VfxKit.EaseOutCubic(u));
                _mainImpactRing.Visible = u < 0.99f;
                _mainImpactRing.Scale = new Vector3(s, 1.0f, s);
                ApplyRingAlpha(_mainImpactRing, CyanGoldStreakPalette.Core, alpha, 3.2f);
            }
        }
    }

    private void UpdateLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < 0.45f)
        {
            _dynamicLight.Position = _launchOrigin.Lerp(_skyAimCenter, VfxKit.Clamp01(t / 0.45f) * 0.35f);
            _dynamicLight.LightColor = GreenGoldArrowPalette.LightColor;
            _dynamicLight.LightEnergy = 2.6f * VfxKit.Span(t, 0.0f, 0.48f, soft: 0.12f);
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.25f * _scale);
            _dynamicLight.LightColor = CyanGoldStreakPalette.LightColor;
            float sustain = VfxKit.Span(t, 0.45f, 1.65f, soft: 0.20f) * 2.2f;
            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.05f, 0.30f) * 3.2f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _dynamicLight.LightEnergy = (sustain + impactPulse) * fadeOut;
        }
    }

    private void SpawnLaunchBurst()
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.42f,
            speedMin: 1.8f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: GreenGoldArrowPalette.Core,
            endColor: GreenGoldArrowPalette.Primary,
            gravity: new Vector3(0.0f, -1.6f, 0.0f),
            spread: 55.0f,
            starSprite: true,
            additive: true);
        sparks.Direction = (_skyAimCenter - _launchOrigin).Normalized();
        sparks.Position = _launchOrigin;
        AddChild(sparks);
    }

    private void SpawnLandingBurst(Vector3 pos, int sparkCount, int dustCount, float scaleBoost)
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: sparkCount,
            lifetime: 0.45f,
            speedMin: 1.4f * _scale * scaleBoost,
            speedMax: 3.8f * _scale * scaleBoost,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: CyanGoldStreakPalette.Core,
            endColor: CyanGoldStreakPalette.Secondary,
            gravity: new Vector3(0.0f, -4.4f, 0.0f),
            spread: 150.0f,
            starSprite: true,
            additive: true);
        sparks.Position = pos + new Vector3(0.0f, 0.14f * _scale, 0.0f);
        AddChild(sparks);

        CpuParticles3D dust = VfxPrimitives.CreateParticleBurst(
            count: dustCount,
            lifetime: 0.55f,
            speedMin: 0.7f * _scale,
            speedMax: 1.9f * _scale,
            scaleMin: 0.16f * _scale,
            scaleMax: 0.34f * _scale,
            startColor: new Color(0.76f, 0.68f, 0.54f, 0.52f),
            endColor: new Color(0.32f, 0.28f, 0.22f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        if (dust.Mesh is QuadMesh q && q.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        dust.Position = pos + new Vector3(0.0f, 0.10f * _scale, 0.0f);
        AddChild(dust);
    }

    private static Basis BuildAlignedYBasis(Vector3 yDir)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void ApplyRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float clamped = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, clamped);
            std.EmissionEnergyMultiplier = baseEmission * clamped;
        }
    }
}
