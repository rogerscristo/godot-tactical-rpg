using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Arcane / Light Prism Refraction VFX: a gleaming floating crystal octahedron prism rises above the
/// target as a pure white incoming laser beam fires into it from the caster, splitting the beam into
/// 6 vivid rainbow-spectrum laser rays fanning steeply downward onto affected tiles, each igniting a
/// colored prism shock ring and dazzling white-rainbow star sparks before dissolving in a crystal flash.
/// </summary>
[VfxSpell("prism_refraction")]
public partial class PrismRefractionVfx : VfxBaseEffect
{
    private const int SpectrumRayCount = 6;
    private const int BeamSamples = 8;

    private static readonly Color[] SpectrumColors =
    {
        new(1.00f, 0.20f, 0.22f, 1.0f), // Red
        new(1.00f, 0.54f, 0.12f, 1.0f), // Amber
        new(1.00f, 0.90f, 0.20f, 1.0f), // Gold
        new(0.24f, 0.96f, 0.46f, 1.0f), // Emerald
        new(0.20f, 0.92f, 1.00f, 1.0f), // Cyan
        new(0.74f, 0.30f, 1.00f, 1.0f)  // Violet
    };

    private readonly MeshInstance3D[] _spectrumBeams = new MeshInstance3D[SpectrumRayCount];
    private readonly MeshInstance3D[] _spectrumRings = new MeshInstance3D[SpectrumRayCount];
    private readonly Vector3[] _rayEndpoints = new Vector3[SpectrumRayCount];
    private readonly Vector3[] _beamPoints = new Vector3[BeamSamples];
    private readonly VfxPalette[] _rayPalettes = new VfxPalette[SpectrumRayCount];

    private VfxPalette _whiteBeamPalette;
    private VfxPalette _prismCrystalPalette;
    private Node3D? _prismPivot;
    private Material? _prismTopMat;
    private Material? _prismBottomMat;
    private MeshInstance3D? _prismCoreFlare;
    private MeshInstance3D? _incomingBeam;
    private MeshInstance3D? _casterOriginFlash;
    private OmniLight3D? _dynamicLight;

    private Vector3 _casterBeamOrigin;
    private Vector3 _prismApexPos;
    private float _scale;
    private bool _refractionStartBurst;
    private bool _dissolveFlashBurst;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.3f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterBeamOrigin = Context.CasterPos + Vector3.Up * (1.05f * _scale);
        _prismApexPos = Context.TargetPos + Vector3.Up * (2.6f * _scale);
        _refractionStartBurst = false;
        _dissolveFlashBurst = false;

        _whiteBeamPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(0.96f, 0.98f, 1.00f, 1.0f),
            Secondary: new Color(0.82f, 0.92f, 1.00f, 1.0f),
            DarkAccent: new Color(0.20f, 0.24f, 0.34f, 1.0f),
            LightColor: Colors.White);

        _prismCrystalPalette = new VfxPalette(
            Core: Colors.White,
            Primary: new Color(0.88f, 0.96f, 1.00f, 1.0f),
            Secondary: new Color(0.56f, 0.78f, 1.00f, 1.0f),
            DarkAccent: new Color(0.16f, 0.22f, 0.38f, 1.0f),
            LightColor: new Color(0.95f, 0.98f, 1.00f, 1.0f));

        // Gleaming floating crystal octahedron prism (true sharp 6-vertex octahedron)
        _prismPivot = new Node3D
        {
            Position = _prismApexPos,
            Visible = false
        };
        AddChild(_prismPivot);

        ArrayMesh octaMesh = CreateOctahedronMesh(0.44f * _scale, 0.62f * _scale);
        _prismTopMat = VfxPrimitives.CreateCrystalMaterial(_prismCrystalPalette, alpha: 0.90f, emission: 1.25f);
        _prismBottomMat = null;

        MeshInstance3D prismMesh = new()
        {
            Mesh = octaMesh,
            MaterialOverride = _prismTopMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _prismPivot.AddChild(prismMesh);

        _prismCoreFlare = VfxPrimitives.CreateEnergySphere(0.11f * _scale, _whiteBeamPalette, emission: 2.2f, displaceAmp: 0.015f);
        _prismCoreFlare.Position = _prismApexPos;
        _prismCoreFlare.Visible = false;
        AddChild(_prismCoreFlare);

        _casterOriginFlash = VfxPrimitives.CreateEnergySphere(0.22f * _scale, _whiteBeamPalette, emission: 4.2f, displaceAmp: 0.03f);
        _casterOriginFlash.Position = _casterBeamOrigin;
        _casterOriginFlash.Visible = false;
        AddChild(_casterOriginFlash);

        // Pure white incoming laser beam from CasterPos into the floating prism
        _incomingBeam = VfxPrimitives.CreateDynamicRibbon(_whiteBeamPalette, emission: 4.5f, jitterAmp: 0.015f);
        VfxPrimitives.SetShaderParam(_incomingBeam, "core_width", 0.42f);
        VfxPrimitives.SetShaderParam(_incomingBeam, "scroll_speed", 6.5f);
        _incomingBeam.Visible = false;
        AddChild(_incomingBeam);

        // Resolve 6 steep downward endpoints across GetImpactPoints()
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        for (int i = 0; i < SpectrumRayCount; i++)
        {
            Color c = SpectrumColors[i];
            VfxPalette rayPal = new(
                Core: Colors.White.Lerp(c, 0.25f),
                Primary: c,
                Secondary: c * 0.72f,
                DarkAccent: c * 0.25f,
                LightColor: c);
            _rayPalettes[i] = rayPal;

            Vector3 baseTile = impactPoints[i % impactPoints.Count];
            // Spread rays cleanly if multiple rays share a tile so all 6 spectrum rays stay crisp and distinct
            int shareCount = (SpectrumRayCount + impactPoints.Count - 1) / impactPoints.Count;
            if (shareCount > 1)
            {
                float angle = (i / (float)SpectrumRayCount) * Mathf.Tau;
                float spreadR = (impactPoints.Count == 1 ? 0.38f : 0.24f) * _scale;
                baseTile += new Vector3(Mathf.Cos(angle) * spreadR, 0.0f, Mathf.Sin(angle) * spreadR);
            }
            _rayEndpoints[i] = baseTile + new Vector3(0.0f, 0.08f, 0.0f);

            MeshInstance3D ray = VfxPrimitives.CreateDynamicRibbon(rayPal, emission: 4.0f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(ray, "core_width", 0.38f);
            VfxPrimitives.SetShaderParam(ray, "scroll_speed", 7.2f);
            ray.Visible = false;
            AddChild(ray);
            _spectrumBeams[i] = ray;

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.50f * _scale, rayPal, emission: 3.4f);
            ring.Position = _rayEndpoints[i];
            ring.Visible = false;
            AddChild(ring);
            _spectrumRings[i] = ring;
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Colors.White, energy: 2.2f, range: 8.5f * _scale);
        _dynamicLight.Position = _prismApexPos;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.34f, 0.28f, -2.0f);

        for (int i = 0; i < SpectrumRayCount; i++)
        {
            Color rayCol = SpectrumColors[i];
            CpuParticles3D raySparks = VfxPrimitives.CreateParticleBurst(
                count: 14,
                lifetime: 0.64f,
                speedMin: 1.6f * _scale,
                speedMax: 4.6f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.17f * _scale,
                startColor: Colors.White,
                endColor: rayCol,
                gravity: new Vector3(0.0f, -3.2f, 0.0f),
                spread: 145.0f,
                starSprite: true,
                additive: true);
            raySparks.Position = _rayEndpoints[i] + Vector3.Up * (0.12f * _scale);
            AddChild(raySparks);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCrystalPrism(t);
        UpdateIncomingWhiteBeam(t);
        UpdateSpectrumRefraction(t);
        UpdateDissolvePhase(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCrystalPrism(float t)
    {
        if (_prismPivot is null)
        {
            return;
        }

        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.36f));
        float riseY = Mathf.Lerp(1.65f, 2.60f, VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f))) * _scale;
        float bob = Mathf.Sin(t * 3.4f) * (0.06f * _scale);
        float dissolve = VfxKit.SmoothStep(1.68f, Duration, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(1.85f, Duration, t);

        _prismPivot.Visible = alphaFade > 0.01f;
        _prismPivot.Position = Context.TargetPos + Vector3.Up * (riseY + bob);
        _prismPivot.Scale = Vector3.One * appear * (1.0f + 0.14f * VfxKit.Bell(t - 0.58f, 0.06f, 0.28f));
        _prismPivot.Rotation = new Vector3(0.14f * Mathf.Sin(t * 1.9f), t * 2.2f, 0.10f * Mathf.Cos(t * 1.6f));

        float flashWhite = t >= 1.65f ? VfxKit.Bell(t - 1.65f, 0.06f, 0.24f) : 0.0f;
        UpdateCrystalMaterial(_prismTopMat, alphaFade, dissolve, flashWhite);
        UpdateCrystalMaterial(_prismBottomMat, alphaFade, dissolve, flashWhite);

        if (_prismCoreFlare is not null)
        {
            float flareVis = VfxKit.Span(t, 0.42f, 1.85f, 0.18f) * (0.65f + 0.75f * VfxKit.Bell(t - 0.58f, 0.05f, 0.24f));
            _prismCoreFlare.Visible = flareVis > 0.01f;
            _prismCoreFlare.Position = _prismPivot.Position;
            _prismCoreFlare.Scale = Vector3.One * (0.7f + 0.9f * flareVis);
            VfxPrimitives.SetShaderParam(_prismCoreFlare, "alpha_scale", VfxKit.Clamp01(flareVis));
        }
    }

    private void UpdateIncomingWhiteBeam(float t)
    {
        if (_incomingBeam is null || _prismPivot is null)
        {
            return;
        }

        float extendU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.14f) / 0.36f));
        float thinU = 1.0f - VfxKit.SmoothStep(1.55f, 1.95f, t);

        if (_casterOriginFlash is not null)
        {
            float originAlpha = VfxKit.Span(t, 0.10f, 1.75f, 0.16f);
            _casterOriginFlash.Visible = originAlpha > 0.01f;
            _casterOriginFlash.Scale = Vector3.One * (0.75f + 0.45f * Mathf.Sin(t * 18.0f)) * originAlpha;
            VfxPrimitives.SetShaderParam(_casterOriginFlash, "alpha_scale", originAlpha);
        }

        if (t < 0.14f || thinU <= 0.01f)
        {
            _incomingBeam.Visible = false;
            return;
        }

        _incomingBeam.Visible = true;
        Vector3 prismPos = _prismPivot.Position;
        Vector3 currentTip = _casterBeamOrigin.Lerp(prismPos, extendU);
        for (int i = 0; i < BeamSamples; i++)
        {
            float frac = i / (float)(BeamSamples - 1);
            _beamPoints[i] = _casterBeamOrigin.Lerp(currentTip, frac);
        }

        float beamWidth = 0.20f * _scale * thinU;
        VfxPrimitives.SetShaderParam(_incomingBeam, "alpha_scale", thinU);
        VfxPrimitives.UpdateRibbon(_incomingBeam, _beamPoints, beamWidth, beamWidth * 0.85f);
    }

    private void UpdateSpectrumRefraction(float t)
    {
        if (t >= 0.58f && !_refractionStartBurst && _prismPivot is not null)
        {
            _refractionStartBurst = true;
            CpuParticles3D prismFlash = VfxPrimitives.CreateParticleBurst(
                count: 26,
                lifetime: 0.52f,
                speedMin: 1.4f * _scale,
                speedMax: 4.2f * _scale,
                scaleMin: 0.07f * _scale,
                scaleMax: 0.16f * _scale,
                startColor: Colors.White,
                endColor: SpectrumColors[4],
                gravity: Vector3.Zero,
                spread: 180.0f,
                starSprite: true,
                additive: true);
            prismFlash.Position = _prismPivot.Position;
            AddChild(prismFlash);
        }

        Vector3 prismPos = _prismPivot is not null ? _prismPivot.Position : _prismApexPos;
        float thinFade = 1.0f - VfxKit.SmoothStep(1.65f, 2.05f, t);

        for (int i = 0; i < SpectrumRayCount; i++)
        {
            float rayDelay = 0.58f + i * 0.045f;
            MeshInstance3D ray = _spectrumBeams[i];
            MeshInstance3D ring = _spectrumRings[i];

            if (t < rayDelay || thinFade <= 0.01f)
            {
                ray.Visible = false;
            }
            else
            {
                ray.Visible = true;
                float shootU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - rayDelay) / 0.22f));
                Vector3 currentEnd = prismPos.Lerp(_rayEndpoints[i], shootU);
                for (int s = 0; s < BeamSamples; s++)
                {
                    float frac = s / (float)(BeamSamples - 1);
                    _beamPoints[s] = prismPos.Lerp(currentEnd, frac);
                }

                float surge = 1.0f + 0.35f * VfxKit.Bell(t - ImpactTime, 0.05f, 0.28f);
                float width = 0.16f * _scale * thinFade * surge;
                VfxPrimitives.SetShaderParam(ray, "alpha_scale", thinFade);
                VfxPrimitives.UpdateRibbon(ray, _beamPoints, width * 0.72f, width);
            }

            float ringStart = rayDelay + 0.18f;
            float ringU = VfxKit.Clamp01((t - ringStart) / 0.76f);
            float ringAlpha = t >= ringStart ? (1.0f - VfxKit.EaseOutCubic(ringU)) : 0.0f;
            if (t < ringStart || ringAlpha <= 0.01f)
            {
                ring.Visible = false;
            }
            else
            {
                ring.Visible = true;
                float ringScale = Mathf.Lerp(0.32f, 2.05f, VfxKit.EaseOutCubic(ringU));
                ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
                if (ring.MaterialOverride is StandardMaterial3D std)
                {
                    Color c = _rayPalettes[i].Primary;
                    std.AlbedoColor = new Color(c.R, c.G, c.B, ringAlpha);
                }
            }
        }
    }

    private void UpdateDissolvePhase(float t)
    {
        if (t < 1.72f || _dissolveFlashBurst)
        {
            return;
        }

        _dissolveFlashBurst = true;
        Vector3 prismPos = _prismPivot is not null ? _prismPivot.Position : _prismApexPos;

        CpuParticles3D sparkleFlash = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.56f,
            speedMin: 1.4f * _scale,
            speedMax: 4.5f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.19f * _scale,
            startColor: Colors.White,
            endColor: SpectrumColors[5],
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        sparkleFlash.Position = prismPos;
        AddChild(sparkleFlash);
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float rise = VfxKit.Span(t, 0.0f, 0.58f, 0.18f) * 2.2f;
        float impact = VfxKit.Bell(t - ImpactTime, 0.06f, 0.42f) * 5.0f;
        float dissolve = t >= 1.65f ? VfxKit.Bell(t - 1.65f, 0.05f, 0.25f) * 3.4f : 0.0f;
        _dynamicLight.LightEnergy = rise + impact + dissolve;
        _dynamicLight.Position = (_prismPivot is not null ? _prismPivot.Position : _prismApexPos).Lerp(Context.TargetPos + Vector3.Up * (0.9f * _scale), 0.35f * VfxKit.Span(t, 0.58f, 1.65f, 0.2f));
    }

    private void UpdateCrystalMaterial(Material? mat, float alphaFade, float dissolve, float flashWhite)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", _prismCrystalPalette.Secondary.Lerp(Colors.White, flashWhite));
            sm.SetShaderParameter("rim_color", _prismCrystalPalette.Primary.Lerp(Colors.White, flashWhite));
            sm.SetShaderParameter("core_color", _prismCrystalPalette.Core);
            sm.SetShaderParameter("emission_strength", 1.25f + flashWhite * 3.2f);
            sm.SetShaderParameter("alpha_val", 0.90f * alphaFade);
            sm.SetShaderParameter("dissolve", dissolve);
        }
    }

    private static ArrayMesh CreateOctahedronMesh(float r, float h)
    {
        Vector3 top = new(0.0f, h, 0.0f);
        Vector3 bot = new(0.0f, -h, 0.0f);
        Vector3 px = new(r, 0.0f, 0.0f);
        Vector3 nx = new(-r, 0.0f, 0.0f);
        Vector3 pz = new(0.0f, 0.0f, r);
        Vector3 nz = new(0.0f, 0.0f, -r);

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        AddOctaFace(st, px, nz, top, 0.55f, 1.0f);
        AddOctaFace(st, nz, nx, top, 0.55f, 1.0f);
        AddOctaFace(st, nx, pz, top, 0.55f, 1.0f);
        AddOctaFace(st, pz, px, top, 0.55f, 1.0f);

        AddOctaFace(st, nz, px, bot, 0.55f, 0.15f);
        AddOctaFace(st, nx, nz, bot, 0.55f, 0.15f);
        AddOctaFace(st, pz, nx, bot, 0.55f, 0.15f);
        AddOctaFace(st, px, pz, bot, 0.55f, 0.15f);

        return st.Commit();
    }

    private static void AddOctaFace(SurfaceTool st, Vector3 a, Vector3 b, Vector3 apex, float eqV, float apexV)
    {
        Vector3 n = (apex - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;

        st.SetNormal(n);
        st.SetUV(new Vector2(0.0f, eqV));
        st.AddVertex(a);

        st.SetNormal(n);
        st.SetUV(new Vector2(1.0f, eqV));
        st.AddVertex(b);

        st.SetNormal(n);
        st.SetUV(new Vector2(0.5f, apexV));
        st.AddVertex(apex);
    }
}
