using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for Tidal Surge (FFT Waterga / Tsunami): expanding cerulean ripple decals,
/// a directional surging cresting wave wall built from 3 layered extruded curling wave-crest sheets,
/// tapered AoE water geysers with dense seafoam mist, billowing white seafoam crest ribbons hugging
/// the curling wave lip, and sparkling ocean spray.
/// </summary>
[VfxSpell("tidal_surge")]
public partial class TidalSurgeVfx : VfxBaseEffect
{
    private const int MaxAoeTiles = 12;
    private const int WaveSheetCount = 3;
    private const int SplashRingCount = 3;
    private const int CrestRibbonCount = 5;
    private const int CrestPointCount = 14;
    private const float WaveStartTime = 0.40f;
    private const float CrashStartTime = 1.50f;

    private static readonly Color DeepOceanBlue = new(0.02f, 0.18f, 0.52f, 1.0f);
    private static readonly Color OceanRimBlue = new(0.08f, 0.58f, 0.96f, 1.0f);

    private sealed class WaveSheetSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required float BaseAlpha { get; init; }
        public required float BaseEmission { get; init; }
        public required float PitchStart { get; init; }
        public required float PitchEnd { get; init; }
    }

    private sealed class TileWaterGeyser
    {
        public required MeshInstance3D GeyserMesh { get; init; }
        public required MeshInstance3D FoamArc { get; init; }
        public required Vector3 BasePos { get; init; }
        public required Vector3 TiltAngles { get; init; }
        public required float StartDelay { get; init; }
    }

    private sealed class CrestArc
    {
        public required MeshInstance3D Ribbon { get; init; }
        public required float LateralFrac { get; init; }
        public required float Reach { get; init; }
        public required float PeakHeight { get; init; }
        public required float StartTime { get; init; }
    }

    private readonly List<MeshInstance3D> _rippleMarks = new();
    private readonly List<WaveSheetSpec> _waveSheets = new();
    private readonly List<TileWaterGeyser> _tileGeysers = new();
    private readonly List<MeshInstance3D> _splashRings = new();
    private readonly List<MeshInstance3D> _crashRings = new();
    private readonly List<CrestArc> _crestArcs = new();
    private readonly Vector3[] _crestPoints = new Vector3[CrestPointCount];

    private float _scale;
    private Vector3 _centerPos;
    private Vector3 _forward;
    private Vector3 _perp;
    private Color _foamColor;
    private VfxPalette _oceanPalette;
    private VfxPalette _foamPalette;

    private Node3D? _waveWallRoot;
    private CpuParticles3D? _risingDroplets;
    private CpuParticles3D? _surfMist;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.85f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _centerPos = Context.TargetPos;

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist >= 0.25f ? flatDelta / dist : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _foamColor = new Color(0.95f, 0.99f, 1.00f, 1.0f);
        _oceanPalette = new VfxPalette(
            Core: _foamColor,
            Primary: OceanRimBlue,
            Secondary: DeepOceanBlue,
            DarkAccent: new Color(0.01f, 0.08f, 0.24f, 1.0f),
            LightColor: new Color(0.24f, 0.72f, 0.98f, 1.0f));
        _foamPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(0.56f, 0.90f, 1.00f, 1.0f),
            Secondary: OceanRimBlue,
            DarkAccent: DeepOceanBlue,
            LightColor: _foamColor);

        SetupRippleMarks();
        SetupCrestingWaveWall();
        SetupTileGeysers();
        SetupSplashAndCrashRings();
        SetupCrestRibbons();

        _risingDroplets = VfxPrimitives.CreateContinuousParticles(
            count: 34,
            lifetime: 0.65f,
            speedMin: 1.6f * _scale,
            speedMax: 3.8f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: _foamColor,
            endColor: new Color(OceanRimBlue.R, OceanRimBlue.G, OceanRimBlue.B, 0.0f),
            gravity: new Vector3(0.0f, -3.2f, 0.0f),
            direction: (_forward * 0.45f + Vector3.Up).Normalized(),
            spread: 68.0f,
            starSprite: true,
            additive: true);
        _risingDroplets.Position = _centerPos + new Vector3(0.0f, 0.35f * _scale, 0.0f);
        _risingDroplets.Emitting = false;
        AddChild(_risingDroplets);

        _surfMist = VfxPrimitives.CreateContinuousParticles(
            count: 55,
            lifetime: 0.82f,
            speedMin: 1.1f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.30f * _scale,
            scaleMax: 0.64f * _scale,
            startColor: new Color(_foamColor.R, _foamColor.G, _foamColor.B, 0.62f),
            endColor: new Color(OceanRimBlue.R, OceanRimBlue.G, OceanRimBlue.B, 0.0f),
            gravity: new Vector3(0.0f, 0.42f, 0.0f),
            direction: _forward * 0.35f + Vector3.Up * 0.65f,
            spread: 150.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_surfMist);
        _surfMist.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _surfMist.EmissionRingRadius = 1.65f * _scale;
        _surfMist.EmissionRingInnerRadius = 0.25f * _scale;
        _surfMist.Position = _centerPos + new Vector3(0.0f, 0.18f * _scale, 0.0f);
        _surfMist.Emitting = false;
        AddChild(_surfMist);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_oceanPalette.LightColor, energy: 1.6f, range: 7.5f * _scale);
        _dynamicLight.Position = _centerPos + new Vector3(0.0f, 1.4f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.28f, -1.8f);

        CpuParticles3D sprayBurst = VfxPrimitives.CreateParticleBurst(
            count: 52,
            lifetime: 0.78f,
            speedMin: 3.0f * _scale,
            speedMax: 6.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: _foamColor,
            endColor: OceanRimBlue,
            gravity: new Vector3(0.0f, -6.8f, 0.0f),
            spread: 140.0f,
            starSprite: true,
            additive: true);
        sprayBurst.Direction = (_forward * 0.55f + Vector3.Up * 0.85f).Normalized();
        sprayBurst.Position = _centerPos + new Vector3(0.0f, 1.05f * _scale, 0.0f);
        AddChild(sprayBurst);

        CpuParticles3D foamMist = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.85f,
            speedMin: 1.3f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.62f * _scale,
            startColor: new Color(_foamColor.R, _foamColor.G, _foamColor.B, 0.52f),
            endColor: new Color(DeepOceanBlue.R, DeepOceanBlue.G, DeepOceanBlue.B, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(foamMist);
        foamMist.Position = _centerPos + new Vector3(0.0f, 0.32f * _scale, 0.0f);
        AddChild(foamMist);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateRippleMarks(t);
        UpdateCrestingWaveWall(t);
        UpdateTileGeysers(t);
        UpdateSplashAndCrashRings(t);
        UpdateCrestRibbons(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupRippleMarks()
    {
        _rippleMarks.Clear();

        MeshInstance3D primaryMark = VfxPrimitives.CreateGroundMark(1.70f * _scale, _oceanPalette, patternType: 4, emission: 1.45f);
        primaryMark.Position = _centerPos + new Vector3(0.0f, 0.05f, 0.0f);
        AddChild(primaryMark);
        _rippleMarks.Add(primaryMark);

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxAoeTiles);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = points[i];
            if (pt.DistanceSquaredTo(_centerPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D tileMark = VfxPrimitives.CreateGroundMark(0.95f * _scale, _oceanPalette, patternType: 4, emission: 1.25f);
            tileMark.Position = pt + new Vector3(0.0f, 0.048f, 0.0f);
            AddChild(tileMark);
            _rippleMarks.Add(tileMark);
        }
    }

    private void SetupCrestingWaveWall()
    {
        _waveWallRoot = new Node3D
        {
            Basis = new Basis(_perp, Vector3.Up, -_forward),
            Position = _centerPos - _forward * (1.25f * _scale),
            Visible = false
        };
        AddChild(_waveWallRoot);

        // 3 layered custom extruded curved curling tsunami sheets using vfx_energy_scroll.gdshader
        _waveSheets.Clear();

        float[] halfWidths = { 2.35f, 2.48f, 2.58f };
        float[] heights = { 1.72f, 1.88f, 1.98f };
        float[] curveBacks = { 0.72f, 0.80f, 0.88f };
        float[] curlDepths = { 0.92f, 1.15f, 1.38f };
        float[] vStarts = { 0.0f, 0.08f, 0.38f };
        float[] displaceAmps = { 0.16f, 0.18f, 0.20f };
        float[] emissions = { 1.35f, 1.50f, 1.72f };
        float[] baseAlphas = { 0.78f, 0.74f, 0.84f };
        float[] fresnelPowers = { 2.2f, 2.0f, 1.6f };
        Vector2[] scrolls =
        {
            new(0.22f, -2.2f),
            new(-0.28f, -2.8f),
            new(0.16f, -3.5f)
        };
        float[] zOffsets = { 0.22f, 0.0f, -0.18f };
        float[] pitchStarts = { -0.06f, -0.04f, 0.02f };
        float[] pitchEnds = { 0.14f, 0.20f, 0.28f };

        for (int i = 0; i < WaveSheetCount; i++)
        {
            VfxPalette pal = i == 2 ? _foamPalette : _oceanPalette;
            ArrayMesh sheetMesh = CreateCurlingWaveSheetMesh(
                halfWidth: halfWidths[i] * _scale,
                height: heights[i] * _scale,
                curveBack: curveBacks[i] * _scale,
                curlDepth: curlDepths[i] * _scale,
                vStart: vStarts[i]);

            Material sheetMat = VfxPrimitives.CreateEnergyMaterial(
                pal,
                emission: emissions[i],
                noiseScale: 5.5f,
                scroll: scrolls[i],
                displaceAmp: displaceAmps[i],
                fresnelPower: fresnelPowers[i]);
            if (sheetMat is ShaderMaterial sm)
            {
                sm.SetShaderParameter("vertical_fade", 0.26f + i * 0.03f);
                sm.SetShaderParameter("alpha_scale", baseAlphas[i]);
                sm.SetShaderParameter("time_offset", i * 1.75f);
            }

            MeshInstance3D sheet = new()
            {
                Mesh = sheetMesh,
                MaterialOverride = sheetMat,
                Position = new Vector3(0.0f, 0.0f, zOffsets[i] * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _waveWallRoot.AddChild(sheet);

            _waveSheets.Add(new WaveSheetSpec
            {
                Mesh = sheet,
                BaseAlpha = baseAlphas[i],
                BaseEmission = emissions[i],
                PitchStart = pitchStarts[i],
                PitchEnd = pitchEnds[i]
            });
        }
    }

    private void SetupTileGeysers()
    {
        _tileGeysers.Clear();

        IReadOnlyList<Vector3> points = GetImpactPoints();
        int count = Mathf.Min(points.Count, MaxAoeTiles);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = points[i];
            if (pt.DistanceSquaredTo(_centerPos) < 0.04f)
            {
                continue;
            }

            float dist = pt.DistanceTo(_centerPos);
            MeshInstance3D geyser = VfxPrimitives.CreateEnergyCylinder(
                topRadius: 0.48f * _scale,
                bottomRadius: 0.22f * _scale,
                height: 1.15f * _scale,
                palette: _oceanPalette,
                emission: 1.50f,
                scroll: new Vector2(0.35f, -2.8f));
            VfxPrimitives.SetShaderParam(geyser, "vertical_fade", 0.35f);
            VfxPrimitives.SetShaderParam(geyser, "alpha_scale", 0.65f);
            VfxPrimitives.SetShaderParam(geyser, "displace_amp", 0.11f);
            VfxPrimitives.SetShaderParam(geyser, "noise_scale", 5.2f);
            VfxPrimitives.SetShaderParam(geyser, "time_offset", i * 0.9f);

            float tiltZ = (VfxKit.Hash(i, 19, 7) - 0.5f) * 0.34f;
            float tiltX = (VfxKit.Hash(i, 37, 13) - 0.5f) * 0.34f;
            geyser.Position = pt + new Vector3(0.0f, 0.575f * _scale, 0.0f);
            geyser.Rotation = new Vector3(tiltX, i * 0.8f, tiltZ);
            geyser.Visible = false;
            AddChild(geyser);

            MeshInstance3D foamArc = VfxPrimitives.CreateSlashArc(
                radius: 0.72f * _scale,
                arcAngleDeg: 115.0f,
                thickness: 0.36f * _scale,
                palette: _foamPalette,
                emission: 1.45f);
            foamArc.Basis = new Basis(_perp, Vector3.Up, -_forward);
            foamArc.RotateObjectLocal(Vector3.Right, Mathf.Pi * 0.45f);
            foamArc.Position = pt + new Vector3(0.0f, 0.14f * _scale, 0.0f) + _forward * (0.28f * _scale);
            foamArc.Visible = false;
            VfxPrimitives.SetShaderParam(foamArc, "trail_length", 0.95f);
            VfxPrimitives.SetShaderParam(foamArc, "progress", 0.70f);
            AddChild(foamArc);

            _tileGeysers.Add(new TileWaterGeyser
            {
                GeyserMesh = geyser,
                FoamArc = foamArc,
                BasePos = pt,
                TiltAngles = new Vector3(tiltX, i * 0.8f, tiltZ),
                StartDelay = Mathf.Clamp(dist * 0.045f, 0.04f, 0.18f)
            });
        }
    }

    private void SetupSplashAndCrashRings()
    {
        _splashRings.Clear();
        for (int i = 0; i < SplashRingCount; i++)
        {
            float inner = (0.34f + i * 0.14f) * _scale;
            float outer = (0.62f + i * 0.20f) * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(inner, outer, _oceanPalette, emission: 1.65f);
            ring.Position = _centerPos + new Vector3(0.0f, (0.09f + i * 0.22f) * _scale, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _splashRings.Add(ring);
        }

        _crashRings.Clear();
        for (int i = 0; i < 2; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.45f * _scale, 0.85f * _scale, _foamPalette, emission: 1.85f);
            ring.Position = _centerPos + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _crashRings.Add(ring);
        }
    }

    private void SetupCrestRibbons()
    {
        _crestArcs.Clear();
        for (int i = 0; i < CrestRibbonCount; i++)
        {
            float latFrac = (i / (float)(CrestRibbonCount - 1)) * 2.0f - 1.0f;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_foamPalette, emission: 1.95f, jitterAmp: 0.14f);
            ribbon.Visible = false;
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.6f);
            AddChild(ribbon);

            _crestArcs.Add(new CrestArc
            {
                Ribbon = ribbon,
                LateralFrac = latFrac,
                Reach = (2.15f + 0.40f * VfxKit.Hash(i, 31, 13)) * _scale,
                PeakHeight = (1.35f + 0.22f * VfxKit.Hash(i, 47, 17)) * _scale,
                StartTime = 0.48f + i * 0.045f
            });
        }
    }

    private void UpdateRippleMarks(float t)
    {
        float enterU = VfxKit.Clamp01(t / 0.38f);
        float crashBoost = VfxKit.Bell(t - CrashStartTime, 0.10f, 0.45f);
        float fade = 1.0f - VfxKit.SmoothStep(1.75f, Duration, t);
        float scaleGrow = Mathf.Lerp(0.55f, 1.32f, VfxKit.EaseOutCubic(enterU)) + crashBoost * 0.32f;

        for (int i = 0; i < _rippleMarks.Count; i++)
        {
            MeshInstance3D mark = _rippleMarks[i];
            mark.Visible = fade > 0.01f;
            mark.Scale = new Vector3(scaleGrow, 1.0f, scaleGrow);
            VfxPrimitives.SetShaderParam(mark, "progress", enterU);
            VfxPrimitives.SetShaderParam(mark, "fade", fade);
            VfxPrimitives.SetShaderParam(mark, "emission_strength", 1.45f + crashBoost * 0.6f);
        }
    }

    private void UpdateCrestingWaveWall(float t)
    {
        if (_waveWallRoot is null)
        {
            return;
        }

        float crashU = VfxKit.SmoothStep(CrashStartTime, 2.08f, t);
        float crashCollapse = 1.0f - VfxKit.EaseInCubic(crashU);
        if (t < WaveStartTime || crashCollapse <= 0.01f)
        {
            _waveWallRoot.Visible = false;
            return;
        }

        _waveWallRoot.Visible = true;
        float surgeU = VfxKit.Clamp01((t - WaveStartTime) / 0.52f);
        float surgeEase = VfxKit.EaseOutCubic(surgeU);
        float advanceU = VfxKit.Clamp01((t - WaveStartTime) / 1.35f);

        float forwardOffset = Mathf.Lerp(-1.35f, 1.15f, VfxKit.EaseOutQuad(advanceU)) * _scale;
        float heightScale = Mathf.Lerp(0.24f, 1.18f, VfxKit.EaseOutBack(surgeU)) * crashCollapse;
        float widthScale = Mathf.Lerp(0.68f, 1.15f, surgeEase) * Mathf.Lerp(1.0f, 1.28f, crashU);

        _waveWallRoot.Position = _centerPos + _forward * forwardOffset;
        _waveWallRoot.Scale = new Vector3(widthScale, heightScale, Mathf.Lerp(0.75f, 1.15f, surgeEase));

        float sheetAlpha = Mathf.Clamp(surgeU * 1.4f, 0.0f, 1.0f) * crashCollapse;
        for (int i = 0; i < _waveSheets.Count; i++)
        {
            WaveSheetSpec sheet = _waveSheets[i];
            float pitch = Mathf.Lerp(sheet.PitchStart, sheet.PitchEnd, advanceU);
            sheet.Mesh.Rotation = new Vector3(pitch, 0.0f, 0.0f);
            VfxPrimitives.SetShaderParam(sheet.Mesh, "alpha_scale", sheet.BaseAlpha * sheetAlpha);
            VfxPrimitives.SetShaderParam(sheet.Mesh, "dissolve", crashU * 0.72f);
            VfxPrimitives.SetShaderParam(sheet.Mesh, "emission_strength", sheet.BaseEmission * (1.0f - 0.35f * crashU));
        }
    }

    private void UpdateTileGeysers(float t)
    {
        float crashU = VfxKit.SmoothStep(CrashStartTime, 2.08f, t);
        float crashCollapse = 1.0f - VfxKit.EaseInCubic(crashU);

        for (int i = 0; i < _tileGeysers.Count; i++)
        {
            TileWaterGeyser tile = _tileGeysers[i];
            float start = 0.52f + tile.StartDelay;
            if (t < start || crashCollapse <= 0.01f)
            {
                tile.GeyserMesh.Visible = false;
                tile.FoamArc.Visible = false;
                continue;
            }

            float eruptU = VfxKit.Clamp01((t - start) / 0.34f);
            float eruptEase = VfxKit.EaseOutBack(eruptU);
            float pulse = 1.0f + 0.08f * Mathf.Sin(t * 8.5f + i * 1.1f);
            float yScale = Mathf.Max(0.08f, eruptEase) * crashCollapse;
            float xzScale = Mathf.Lerp(0.55f, 1.10f, VfxKit.EaseOutCubic(eruptU)) * pulse * Mathf.Lerp(1.0f, 1.25f, crashU);

            tile.GeyserMesh.Visible = true;
            tile.GeyserMesh.Position = tile.BasePos + new Vector3(0.0f, 0.575f * _scale * yScale, 0.0f);
            tile.GeyserMesh.Scale = new Vector3(xzScale, yScale, xzScale);
            tile.GeyserMesh.Rotation = tile.TiltAngles + new Vector3(0.0f, (t - start) * 1.8f, 0.0f);
            VfxPrimitives.SetShaderParam(tile.GeyserMesh, "alpha_scale", 0.65f * crashCollapse);
            VfxPrimitives.SetShaderParam(tile.GeyserMesh, "dissolve", crashU * 0.65f);

            tile.FoamArc.Visible = true;
            tile.FoamArc.Scale = new Vector3(xzScale, yScale, xzScale);
            VfxPrimitives.SetShaderParam(tile.FoamArc, "alpha_scale", 0.72f * crashCollapse);
        }
    }

    private void UpdateSplashAndCrashRings(float t)
    {
        for (int i = 0; i < _splashRings.Count; i++)
        {
            MeshInstance3D ring = _splashRings[i];
            float start = 0.54f + i * 0.14f;
            float span = 0.72f;
            if (t < start || t > start + span)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - start) / span);
            float s = Mathf.Lerp(0.45f, 2.35f + i * 0.35f, VfxKit.EaseOutCubic(u));
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float heightLift = (0.10f + i * 0.24f + Mathf.Sin(u * Mathf.Pi) * 0.28f) * _scale;

            ring.Visible = true;
            ring.Position = _centerPos + new Vector3(0.0f, heightLift, 0.0f);
            ring.Scale = new Vector3(s, 1.0f, s);
            ring.Rotation = new Vector3(0.0f, t * (3.5f + i), 0.0f);
            ApplyShockRingAlpha(ring, OceanRimBlue, alpha, 1.65f);
        }

        for (int i = 0; i < _crashRings.Count; i++)
        {
            MeshInstance3D ring = _crashRings[i];
            float start = 1.54f + i * 0.12f;
            float span = 0.58f;
            if (t < start || t > start + span)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - start) / span);
            float s = Mathf.Lerp(0.65f, 3.1f + i * 0.45f, VfxKit.EaseOutCubic(u));
            float alpha = (1.0f - VfxKit.EaseOutQuad(u)) * 0.9f;

            ring.Visible = true;
            ring.Scale = new Vector3(s, 1.0f, s);
            ApplyShockRingAlpha(ring, _foamColor, alpha, 1.85f);
        }
    }

    private void UpdateCrestRibbons(float t)
    {
        for (int i = 0; i < _crestArcs.Count; i++)
        {
            CrestArc arc = _crestArcs[i];
            float endT = arc.StartTime + 1.05f;
            if (t < arc.StartTime || t > endT)
            {
                arc.Ribbon.Visible = false;
                continue;
            }

            float lifeU = VfxKit.Clamp01((t - arc.StartTime) / 1.05f);
            float headU = VfxKit.Clamp01(lifeU / 0.62f);
            float tailU = VfxKit.Clamp01((lifeU - 0.22f) / 0.74f);
            if (headU - tailU < 0.03f)
            {
                arc.Ribbon.Visible = false;
                continue;
            }

            arc.Ribbon.Visible = true;
            Vector3 latOffset = _perp * (arc.LateralFrac * 1.45f * _scale);
            Vector3 startPt = _centerPos - _forward * (1.15f * _scale) + latOffset + new Vector3(0.0f, 0.35f * _scale, 0.0f);
            Vector3 endPt = _centerPos + _forward * arc.Reach + latOffset * 1.20f + new Vector3(0.0f, 0.12f * _scale, 0.0f);

            for (int p = 0; p < CrestPointCount; p++)
            {
                float frac = p / (float)(CrestPointCount - 1);
                float sampleU = Mathf.Lerp(tailU, headU, frac);
                float curlSwirl = Mathf.Sin(sampleU * Mathf.Pi * 2.0f + t * 4.8f + i) * 0.16f * _scale;
                _crestPoints[p] = VfxKit.ArcPoint(startPt, endPt, arc.PeakHeight, sampleU) + _perp * curlSwirl;
            }

            float fade = VfxKit.Span(t, arc.StartTime, endT, 0.20f);
            VfxPrimitives.UpdateRibbon(arc.Ribbon, _crestPoints, 0.22f * _scale * fade, 0.46f * _scale * fade);
            VfxPrimitives.SetShaderParam(arc.Ribbon, "alpha_scale", fade);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_risingDroplets is not null)
        {
            _risingDroplets.Emitting = t >= 0.38f && t <= 1.65f;
        }

        if (_surfMist is not null)
        {
            _surfMist.Emitting = t >= 0.55f && t <= 1.98f;
        }

        if (_dynamicLight is not null)
        {
            float crashU = VfxKit.SmoothStep(CrashStartTime, Duration, t);
            float baseGlow = VfxKit.Span(t, 0.06f, Duration, 0.30f) * 1.8f;
            float surgeSpike = VfxKit.Bell(t - ImpactTime, 0.08f, 0.45f) * 2.2f;
            _dynamicLight.LightEnergy = (baseGlow + surgeSpike) * (1.0f - crashU * 0.85f);
            _dynamicLight.Position = _centerPos + new Vector3(0.0f, Mathf.Lerp(1.4f, 0.45f, crashU) * _scale, 0.0f);
        }
    }

    private static ArrayMesh CreateCurlingWaveSheetMesh(
        float halfWidth,
        float height,
        float curveBack,
        float curlDepth,
        float vStart = 0.0f,
        int latSegs = 28,
        int vertSegs = 14)
    {
        int cols = latSegs + 1;
        int rows = vertSegs + 1;
        Vector3[,] verts = new Vector3[cols, rows];
        Vector2[,] uvs = new Vector2[cols, rows];

        for (int iu = 0; iu < cols; iu++)
        {
            float u = iu / (float)latSegs;
            float lat = u * 2.0f - 1.0f;
            float x = lat * halfWidth;
            float zArc = lat * lat * curveBack;
            float edgeTaper = 1.0f - 0.28f * lat * lat;

            for (int iv = 0; iv < rows; iv++)
            {
                float vFrac = iv / (float)vertSegs;
                float v = Mathf.Lerp(vStart, 1.0f, vFrac);
                float y = Mathf.Sin(v * Mathf.Pi * 0.68f) * height * edgeTaper;
                float zForward = -Mathf.Pow(v, 1.35f) * curlDepth + (1.0f - v) * (0.35f * curlDepth);
                verts[iu, iv] = new Vector3(x, y, zArc + zForward);
                uvs[iu, iv] = new Vector2(u, vFrac);
            }
        }

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int iu = 0; iu < latSegs; iu++)
        {
            for (int iv = 0; iv < vertSegs; iv++)
            {
                EmitWaveVertex(st, verts, uvs, cols, rows, iu, iv);
                EmitWaveVertex(st, verts, uvs, cols, rows, iu + 1, iv);
                EmitWaveVertex(st, verts, uvs, cols, rows, iu + 1, iv + 1);

                EmitWaveVertex(st, verts, uvs, cols, rows, iu, iv);
                EmitWaveVertex(st, verts, uvs, cols, rows, iu + 1, iv + 1);
                EmitWaveVertex(st, verts, uvs, cols, rows, iu, iv + 1);
            }
        }

        return st.Commit();
    }

    private static void EmitWaveVertex(
        SurfaceTool st,
        Vector3[,] verts,
        Vector2[,] uvs,
        int cols,
        int rows,
        int iu,
        int iv)
    {
        int iuPrev = Math.Max(0, iu - 1);
        int iuNext = Math.Min(cols - 1, iu + 1);
        int ivPrev = Math.Max(0, iv - 1);
        int ivNext = Math.Min(rows - 1, iv + 1);

        Vector3 du = verts[iuNext, iv] - verts[iuPrev, iv];
        Vector3 dv = verts[iu, ivNext] - verts[iu, ivPrev];
        Vector3 normal = dv.Cross(du);
        normal = normal.LengthSquared() > 1e-8f ? normal.Normalized() : Vector3.Forward;

        st.SetNormal(normal);
        st.SetUV(uvs[iu, iv]);
        st.AddVertex(verts[iu, iv]);
    }

    private static void ApplyShockRingAlpha(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            float a = VfxKit.Clamp01(alpha);
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, a);
            std.EmissionEnergyMultiplier = baseEmission * a;
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}
