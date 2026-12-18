using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic Final Fantasy Zantetsuken / Dimensional Slash VFX: a razor-thin incandescent white-silver cut
/// flashes 5.5m diagonally across the target accompanied by a crisp crescent arc, hangs suspended in
/// breathless tension while vibrating with tiny silver-violet sparks along its seam, and then snaps
/// space apart into a blinding white-violet cross-fissure with twin perpendicular shockwaves and a
/// colossal starburst before sealing shut.
/// </summary>
[VfxSpell("dimensional_slash")]
public partial class DimensionalSlashVfx : VfxBaseEffect
{
    private const int LineSamples = 14;
    private const float MainSlashLength = 5.5f;
    private const float CrossFissureLength = 4.2f;

    private readonly Vector3[] _mainLinePoints = new Vector3[LineSamples];
    private readonly Vector3[] _crossLinePoints = new Vector3[LineSamples];
    private readonly List<MeshInstance3D> _aoeSlashRings = new();

    private VfxPalette _silverCutPalette;
    private VfxPalette _violetFissurePalette;
    private MeshInstance3D? _voidGashRibbon;
    private StandardMaterial3D? _voidGashMat;
    private MeshInstance3D? _violetHaloRibbon;
    private MeshInstance3D? _mainSlashRibbon;
    private MeshInstance3D? _crossFissureRibbon;
    private MeshInstance3D? _crescentArc;
    private MeshInstance3D? _shockwaveMain;
    private MeshInstance3D? _shockwavePerp;
    private MeshInstance3D? _centerFissureFlash;
    private CpuParticles3D? _seamSparks;
    private OmniLight3D? _dynamicLight;

    private Vector3 _cutCenter;
    private Vector3 _slashAxis;
    private Vector3 _crossAxis;
    private Vector3 _slashNormal;
    private float _scale;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.75f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _cutCenter = Context.TargetPos + Vector3.Up * (1.1f * _scale);

        _silverCutPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(0.90f, 0.95f, 1.00f, 1.0f),
            Secondary: new Color(0.58f, 0.66f, 0.98f, 1.0f),
            DarkAccent: new Color(0.10f, 0.12f, 0.24f, 1.0f),
            LightColor: Colors.White);

        _violetFissurePalette = new VfxPalette(
            Core: new Color(1.00f, 0.98f, 1.00f, 1.0f),
            Primary: new Color(0.76f, 0.36f, 1.00f, 1.0f),
            Secondary: new Color(0.30f, 0.08f, 0.68f, 1.0f),
            DarkAccent: new Color(0.05f, 0.01f, 0.12f, 1.0f),
            LightColor: new Color(0.88f, 0.72f, 1.00f, 1.0f));

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        Vector3 forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        Vector3 perp = VfxKit.HorizontalPerpendicular(forward);

        // Diagonal cut plane facing toward the caster/viewer
        _slashAxis = (perp * 0.78f + Vector3.Up * 0.56f + forward * 0.28f).Normalized();
        _slashNormal = forward.Cross(_slashAxis).Normalized();
        if (_slashNormal.LengthSquared() < 1e-5f)
        {
            _slashNormal = Vector3.Up;
        }
        _crossAxis = _slashNormal;

        // 3-Layer Zantetsuken dimensional rift:
        // Layer 1 (RenderPriority = 2): Opaque pitch-black void gash tapering to razor points
        _voidGashMat = VfxPrimitives.CreateDarkCoreMaterial(
            new Color(0.01f, 0.005f, 0.02f),
            _violetFissurePalette.Primary,
            alpha: 0.98f);
        _voidGashMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _voidGashMat.RenderPriority = 2;
        _voidGashRibbon = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = _voidGashMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_voidGashRibbon);

        // Layer 2 (RenderPriority = 0): Royal-violet spatial halo flanking the void gash
        _violetHaloRibbon = VfxPrimitives.CreateDynamicRibbon(_violetFissurePalette, emission: 3.8f, jitterAmp: 0.02f);
        VfxPrimitives.SetShaderParam(_violetHaloRibbon, "core_width", 0.36f);
        VfxPrimitives.SetShaderParam(_violetHaloRibbon, "fade_ends", 0.04f);
        if (_violetHaloRibbon.MaterialOverride is Material haloMat)
        {
            haloMat.RenderPriority = 0;
        }
        _violetHaloRibbon.Visible = false;
        AddChild(_violetHaloRibbon);

        // Layer 3 (RenderPriority = 3): Hot white razor core slicing down the center
        _mainSlashRibbon = VfxPrimitives.CreateDynamicRibbon(_silverCutPalette, emission: 5.5f, jitterAmp: 0.0f);
        VfxPrimitives.SetShaderParam(_mainSlashRibbon, "core_width", 0.62f);
        VfxPrimitives.SetShaderParam(_mainSlashRibbon, "fade_ends", 0.05f);
        if (_mainSlashRibbon.MaterialOverride is Material coreMat)
        {
            coreMat.RenderPriority = 3;
        }
        _mainSlashRibbon.Visible = false;
        AddChild(_mainSlashRibbon);

        // Secondary perpendicular white-violet dimensional cross-fissure for Phase 3 snap & hold
        _crossFissureRibbon = VfxPrimitives.CreateDynamicRibbon(_violetFissurePalette, emission: 4.8f, jitterAmp: 0.04f);
        VfxPrimitives.SetShaderParam(_crossFissureRibbon, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_crossFissureRibbon, "fade_ends", 0.08f);
        _crossFissureRibbon.Visible = false;
        AddChild(_crossFissureRibbon);

        // Crisp silver crescent slash arc sweeping through the cut plane (0.04 -> 1.10s)
        _crescentArc = VfxPrimitives.CreateSlashArc(2.6f * _scale, 195.0f, 0.44f * _scale, _silverCutPalette, emission: 4.2f);
        VfxPrimitives.SetShaderParam(_crescentArc, "trail_length", 0.84f);
        _crescentArc.Transform = new Transform3D(BuildOrthonormalBasis(_slashAxis, _slashNormal), _cutCenter);
        _crescentArc.Visible = false;
        AddChild(_crescentArc);

        // Seam sparks during the dramatic Zantetsuken pause (Phase 2)
        _seamSparks = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.34f,
            speedMin: 0.35f * _scale,
            speedMax: 1.25f * _scale,
            scaleMin: 0.04f * _scale,
            scaleMax: 0.11f * _scale,
            startColor: _silverCutPalette.Core,
            endColor: _violetFissurePalette.Primary,
            gravity: Vector3.Zero,
            direction: _slashNormal,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        _seamSparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _seamSparks.EmissionBoxExtents = new Vector3(1.85f * _scale, 0.12f * _scale, 0.12f * _scale);
        _seamSparks.Transform = new Transform3D(BuildOrthonormalBasis(_slashAxis, _slashNormal), _cutCenter);
        _seamSparks.Emitting = false;
        AddChild(_seamSparks);

        // Blinding core flare when space snaps apart
        _centerFissureFlash = VfxPrimitives.CreateEnergySphere(0.55f * _scale, _violetFissurePalette, emission: 5.8f, displaceAmp: 0.08f);
        _centerFissureFlash.Position = _cutCenter;
        _centerFissureFlash.Visible = false;
        AddChild(_centerFissureFlash);

        // Twin perpendicular shockwaves blasting from the dimensional snap
        _shockwaveMain = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.72f * _scale, _silverCutPalette, emission: 4.2f);
        _shockwaveMain.Transform = new Transform3D(BuildOrthonormalBasis(_slashAxis, _slashNormal), _cutCenter);
        _shockwaveMain.Visible = false;
        AddChild(_shockwaveMain);

        _shockwavePerp = VfxPrimitives.CreateShockRing(0.30f * _scale, 0.68f * _scale, _violetFissurePalette, emission: 4.0f);
        _shockwavePerp.Transform = new Transform3D(BuildOrthonormalBasis(_crossAxis, _slashAxis), _cutCenter);
        _shockwavePerp.Visible = false;
        AddChild(_shockwavePerp);

        // Optional crisp shock rings on secondary AoE impact points if supplied
        _aoeSlashRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.44f * _scale, _violetFissurePalette, emission: 3.0f);
            ring.Position = pt + new Vector3(0.0f, 0.07f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeSlashRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Colors.White, energy: 0.0f, range: 9.0f * _scale);
        _dynamicLight.Position = _cutCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.52f, 0.35f, -3.2f);

        // Colossal starburst of silver-violet sparks
        CpuParticles3D colossalStars = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.78f,
            speedMin: 3.4f * _scale,
            speedMax: 9.8f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: Colors.White,
            endColor: _violetFissurePalette.Primary,
            gravity: new Vector3(0.0f, -2.0f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        colossalStars.Position = _cutCenter;
        AddChild(colossalStars);

        CpuParticles3D violetBurst = VfxPrimitives.CreateParticleBurst(
            count: 32,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.26f * _scale,
            startColor: _violetFissurePalette.Primary,
            endColor: _violetFissurePalette.Secondary,
            gravity: Vector3.Zero,
            spread: 180.0f,
            starSprite: false,
            additive: true);
        violetBurst.Position = _cutCenter;
        AddChild(violetBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1FlashCut(t);
        UpdateMainAndCrossFissure(t);
        UpdatePhase3Shockwaves(t);
        UpdateDynamicLight(t);
    }

    private void UpdatePhase1FlashCut(float t)
    {
        if (_crescentArc is null)
        {
            return;
        }

        float arcAlpha = VfxKit.Span(t, 0.04f, 1.10f, 0.14f);
        if (t < 0.04f || t > 1.10f || arcAlpha <= 0.01f)
        {
            _crescentArc.Visible = false;
            return;
        }

        _crescentArc.Visible = true;
        float sweep = Mathf.Min(0.84f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.04f) / 0.28f)));
        VfxPrimitives.SetShaderParam(_crescentArc, "progress", sweep);
        VfxPrimitives.SetShaderParam(_crescentArc, "alpha_scale", arcAlpha);
        VfxPrimitives.SetShaderParam(_crescentArc, "emission_strength", 4.2f);
    }

    private void UpdateMainAndCrossFissure(float t)
    {
        float halfMainLen = MainSlashLength * 0.5f * _scale;
        Vector3 mainStart = _cutCenter - _slashAxis * halfMainLen;
        Vector3 mainEnd = _cutCenter + _slashAxis * halfMainLen;

        // Phase 1: flashes across space in 0.12s (0.04s -> 0.16s)
        float flashDrawU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.04f) / 0.12f));
        // Phase 2: dramatic pause 0.22 - 0.75s with subtle high-frequency tremor
        float pauseTension = VfxKit.Span(t, 0.22f, ImpactTime, 0.10f);
        // Phase 3: space snaps apart at 0.75s into a dramatic rift hold then seals shut cleanly by 2.20s
        float snapOpen = t >= ImpactTime
            ? VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.08f)) * (0.82f + 0.25f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f))
            : 0.0f;
        float sealShut = 1.0f - VfxKit.SmoothStep(1.58f, 2.20f, t);

        if (_seamSparks is not null)
        {
            _seamSparks.Emitting = t >= 0.20f && t < ImpactTime;
        }

        if (_mainSlashRibbon is not null && _voidGashRibbon is not null && _voidGashMat is not null && _violetHaloRibbon is not null)
        {
            if (t < 0.04f || sealShut <= 0.01f)
            {
                _mainSlashRibbon.Visible = false;
                _voidGashRibbon.Visible = false;
                _violetHaloRibbon.Visible = false;
            }
            else
            {
                Vector3 currentTip = mainStart.Lerp(mainEnd, flashDrawU);
                float tremorAmp = pauseTension * (0.016f * _scale);

                for (int i = 0; i < LineSamples; i++)
                {
                    float frac = i / (float)(LineSamples - 1);
                    float endMask = Mathf.Sin(frac * Mathf.Pi);
                    float tremor = Mathf.Sin(t * 78.0f + frac * 14.0f) * tremorAmp * endMask;
                    _mainLinePoints[i] = mainStart.Lerp(currentTip, frac) + _slashNormal * tremor;
                }

                float openFactor = Mathf.Lerp(0.35f, 1.0f, snapOpen);
                float gashCenterWidth = 0.30f * _scale * openFactor * sealShut;
                float haloCenterWidth = 0.46f * _scale * openFactor * sealShut;
                float razorCenterWidth = 0.14f * _scale * (1.0f + 0.18f * Mathf.Sin(t * 48.0f) * pauseTension) * sealShut;

                // Layer 1: Opaque pitch-black void gash tapering to razor points
                _voidGashRibbon.Visible = true;
                _voidGashMat.AlbedoColor = new Color(0.01f, 0.005f, 0.02f, 0.98f * sealShut);
                UpdateTaperedGashRibbon(_voidGashRibbon, _mainLinePoints, gashCenterWidth);

                // Layer 2: Royal-violet spatial halo
                _violetHaloRibbon.Visible = true;
                VfxPrimitives.SetShaderParam(_violetHaloRibbon, "emission_strength", 3.6f + snapOpen * 2.2f);
                VfxPrimitives.SetShaderParam(_violetHaloRibbon, "alpha_scale", sealShut);
                UpdateTaperedGashRibbon(_violetHaloRibbon, _mainLinePoints, haloCenterWidth);

                // Layer 3: Hot white razor core
                _mainSlashRibbon.Visible = true;
                VfxPrimitives.SetShaderParam(_mainSlashRibbon, "core_color", Colors.White);
                VfxPrimitives.SetShaderParam(_mainSlashRibbon, "primary_color", _silverCutPalette.Primary);
                VfxPrimitives.SetShaderParam(_mainSlashRibbon, "secondary_color", _violetFissurePalette.Primary);
                VfxPrimitives.SetShaderParam(_mainSlashRibbon, "emission_strength", 5.5f + snapOpen * 2.8f);
                VfxPrimitives.SetShaderParam(_mainSlashRibbon, "alpha_scale", sealShut);
                UpdateTaperedGashRibbon(_mainSlashRibbon, _mainLinePoints, razorCenterWidth);
            }
        }

        if (_crossFissureRibbon is not null)
        {
            float crossEnter = t >= ImpactTime ? VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.06f)) : 0.0f;
            float crossHold = 1.0f - VfxKit.SmoothStep(1.42f, 2.08f, t);
            float crossPulse = t >= ImpactTime ? (0.85f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f)) : 0.0f;
            float crossAlpha = crossEnter * crossHold;
            if (t < ImpactTime || crossAlpha <= 0.01f)
            {
                _crossFissureRibbon.Visible = false;
            }
            else
            {
                _crossFissureRibbon.Visible = true;
                float halfCross = CrossFissureLength * 0.5f * _scale * VfxKit.EaseOutCubic(VfxKit.Clamp01((t - ImpactTime) / 0.10f));
                Vector3 cStart = _cutCenter - _crossAxis * halfCross;
                Vector3 cEnd = _cutCenter + _crossAxis * halfCross;

                for (int i = 0; i < LineSamples; i++)
                {
                    float frac = i / (float)(LineSamples - 1);
                    _crossLinePoints[i] = cStart.Lerp(cEnd, frac);
                }

                float crossW = 0.42f * _scale * crossPulse * crossAlpha;
                VfxPrimitives.SetShaderParam(_crossFissureRibbon, "alpha_scale", VfxKit.Clamp01(crossAlpha));
                VfxPrimitives.SetShaderParam(_crossFissureRibbon, "emission_strength", 4.8f * crossPulse);
                UpdateTaperedGashRibbon(_crossFissureRibbon, _crossLinePoints, crossW);
            }
        }

        if (_centerFissureFlash is not null)
        {
            float flash = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f) : 0.0f;
            _centerFissureFlash.Visible = flash > 0.01f;
            _centerFissureFlash.Scale = Vector3.One * (0.4f + 1.8f * flash);
            VfxPrimitives.SetShaderParam(_centerFissureFlash, "alpha_scale", VfxKit.Clamp01(flash));
        }
    }

    private void UpdatePhase3Shockwaves(float t)
    {
        if (t < ImpactTime)
        {
            if (_shockwaveMain is not null)
            {
                _shockwaveMain.Visible = false;
            }
            if (_shockwavePerp is not null)
            {
                _shockwavePerp.Visible = false;
            }
            for (int i = 0; i < _aoeSlashRings.Count; i++)
            {
                _aoeSlashRings[i].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - ImpactTime) / 0.72f);
        float alpha = 1.0f - VfxKit.EaseOutCubic(u);
        float ringScale = Mathf.Lerp(0.35f, 3.85f, VfxKit.EaseOutCubic(u));

        if (_shockwaveMain is not null)
        {
            _shockwaveMain.Visible = alpha > 0.01f;
            Basis b = BuildOrthonormalBasis(_slashAxis, _slashNormal);
            _shockwaveMain.Transform = new Transform3D(new Basis(b.X * ringScale, b.Y, b.Z * ringScale), _cutCenter);
            if (_shockwaveMain.MaterialOverride is StandardMaterial3D stdMain)
            {
                stdMain.AlbedoColor = new Color(Colors.White.R, Colors.White.G, Colors.White.B, alpha);
            }
        }

        if (_shockwavePerp is not null)
        {
            _shockwavePerp.Visible = alpha > 0.01f;
            float perpScale = ringScale * 0.88f;
            Basis b = BuildOrthonormalBasis(_crossAxis, _slashAxis);
            _shockwavePerp.Transform = new Transform3D(new Basis(b.X * perpScale, b.Y, b.Z * perpScale), _cutCenter);
            if (_shockwavePerp.MaterialOverride is StandardMaterial3D stdPerp)
            {
                Color c = _violetFissurePalette.Primary;
                stdPerp.AlbedoColor = new Color(c.R, c.G, c.B, alpha * 0.92f);
            }
        }

        float aoeScale = Mathf.Lerp(0.35f, 1.85f, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _aoeSlashRings.Count; i++)
        {
            MeshInstance3D ring = _aoeSlashRings[i];
            ring.Visible = alpha > 0.01f;
            ring.Scale = new Vector3(aoeScale, 1.0f, aoeScale);
            if (ring.MaterialOverride is StandardMaterial3D stdAoe)
            {
                Color c = _violetFissurePalette.Primary;
                stdAoe.AlbedoColor = new Color(c.R, c.G, c.B, alpha * 0.85f);
            }
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float cutFlash = VfxKit.Bell(t - 0.04f, 0.04f, 0.16f) * 3.4f;
        float pauseHum = VfxKit.Span(t, 0.35f, ImpactTime, 0.15f) * (0.9f + 0.3f * VfxKit.Flicker(t, 28.0f));
        float snapBlast = t >= ImpactTime ? VfxKit.Bell(t - ImpactTime, 0.03f, 0.32f) * 8.2f : 0.0f;

        _dynamicLight.LightEnergy = cutFlash + pauseHum + snapBlast;
        _dynamicLight.LightColor = Colors.White.Lerp(_violetFissurePalette.LightColor, 0.35f * VfxKit.Span(t, ImpactTime, 1.75f, 0.25f));
    }

    private static Basis BuildOrthonormalBasis(Vector3 rightDir, Vector3 upDir)
    {
        Vector3 y = upDir.LengthSquared() > 1e-6f ? upDir.Normalized() : Vector3.Up;
        Vector3 xCand = rightDir - y * rightDir.Dot(y);
        if (xCand.LengthSquared() < 1e-6f)
        {
            Vector3 fallback = Mathf.Abs(y.Dot(Vector3.Right)) > 0.9f ? Vector3.Forward : Vector3.Right;
            xCand = y.Cross(fallback);
        }

        Vector3 x = xCand.Normalized();
        Vector3 z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    private static void UpdateTaperedGashRibbon(MeshInstance3D meshNode, ReadOnlySpan<Vector3> points, float centerWidth)
    {
        if (meshNode.Mesh is not ImmediateMesh imm)
        {
            return;
        }

        imm.ClearSurfaces();
        if (points.Length < 2)
        {
            return;
        }

        int count = points.Length;
        for (int plane = 0; plane < 2; plane++)
        {
            imm.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 p = points[i];
                Vector3 prev = i > 0 ? points[i - 1] : p;
                Vector3 next = i < count - 1 ? points[i + 1] : p;
                Vector3 tangent = (next - prev).LengthSquared() > 1e-6f
                    ? (next - prev).Normalized()
                    : Vector3.Forward;

                Vector3 refVec = Mathf.Abs(tangent.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
                Vector3 sideA = tangent.Cross(refVec);
                sideA = sideA.LengthSquared() < 1e-6f
                    ? VfxKit.HorizontalPerpendicular(tangent)
                    : sideA.Normalized();

                Vector3 side = plane == 0 ? sideA : tangent.Cross(sideA).Normalized();
                float taper = Mathf.Pow(Mathf.Clamp(Mathf.Sin(u * Mathf.Pi), 0.0f, 1.0f), 0.75f);
                float halfWidth = centerWidth * 0.5f * taper;
                Color col = Colors.White;

                imm.SurfaceSetColor(col);
                imm.SurfaceSetUV(new Vector2(u, 0.0f));
                imm.SurfaceAddVertex(p - side * halfWidth);

                imm.SurfaceSetColor(col);
                imm.SurfaceSetUV(new Vector2(u, 1.0f));
                imm.SurfaceAddVertex(p + side * halfWidth);
            }
            imm.SurfaceEnd();
        }
    }
}
