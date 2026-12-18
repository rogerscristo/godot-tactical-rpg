using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// FFT Agrias Stasis Sword VFX: a luminous silver-cyan blade plunges at the caster to launch a racing crystalline
/// shockwave trail and frost ground marks toward the target, erupting a colossal translucent glacial greatsword
/// and 6 ice shards before flashing pure white and shattering into diamond dust.
/// </summary>
[VfxSpell("stasis_sword")]
public partial class StasisSwordVfx : VfxBaseEffect
{
    private const int TrailMarkCount = 6;
    private const int TrailRibbonSamples = 12;
    private const int IceShardCount = 6;
    private const float GiantSwordLength = 3.8f;
    private const float GiantSwordWidth = 0.78f;
    private const float CasterSwordLength = 1.65f;
    private const float CasterSwordWidth = 0.22f;

    private readonly MeshInstance3D[] _trailMarks = new MeshInstance3D[TrailMarkCount];
    private readonly Vector3[] _trailRibbonPoints = new Vector3[TrailRibbonSamples];
    private readonly MeshInstance3D[] _shards = new MeshInstance3D[IceShardCount];
    private readonly Material[] _shardMats = new Material[IceShardCount];
    private readonly Vector3[] _shardOrigins = new Vector3[IceShardCount];
    private readonly Vector3[] _shardDirs = new Vector3[IceShardCount];
    private readonly List<MeshInstance3D> _aoeFrostRings = new();

    private VfxPalette _icePalette;
    private MeshInstance3D? _casterBlade;
    private Material? _casterBladeMat;
    private MeshInstance3D? _trailRibbon;
    private MeshInstance3D? _targetFrostMark;
    private MeshInstance3D? _giantSword;
    private Material? _giantSwordMat;
    private MeshInstance3D? _primaryShockRing;
    private MeshInstance3D? _secondaryShockRing;
    private OmniLight3D? _dynamicLight;

    private Vector3 _lineStart;
    private Vector3 _lineEnd;
    private Vector3 _forward;
    private Vector3 _perp;
    private float _scale;
    private bool _casterPlungeBurst;
    private bool _shatterBurstSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterPlungeBurst = false;
        _shatterBurstSpawned = false;

        _icePalette = new VfxPalette(
            Core: new Color(0.96f, 0.99f, 1.00f, 1.0f),
            Primary: new Color(0.46f, 0.92f, 1.00f, 1.0f),
            Secondary: new Color(0.14f, 0.56f, 0.96f, 1.0f),
            DarkAccent: new Color(0.04f, 0.16f, 0.36f, 1.0f),
            LightColor: new Color(0.68f, 0.96f, 1.00f, 1.0f));

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);
        _lineStart = Context.CasterPos;
        _lineEnd = Context.TargetPos;

        _casterBladeMat = VfxPrimitives.CreateCrystalMaterial(_icePalette, alpha: 0.92f, emission: 2.5f);
        _casterBlade = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(CasterSwordLength * _scale, CasterSwordWidth * _scale),
            MaterialOverride = _casterBladeMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_casterBlade);

        _trailRibbon = VfxPrimitives.CreateDynamicRibbon(_icePalette, emission: 3.4f, jitterAmp: 0.06f);
        _trailRibbon.Visible = false;
        AddChild(_trailRibbon);

        for (int i = 0; i < TrailMarkCount; i++)
        {
            float frac = (i + 0.5f) / TrailMarkCount;
            MeshInstance3D mark = VfxPrimitives.CreateGroundMark(0.55f * _scale, _icePalette, patternType: 1, emission: 2.1f);
            mark.Position = _lineStart.Lerp(_lineEnd, frac) + new Vector3(0.0f, 0.048f, 0.0f);
            mark.Rotation = new Vector3(0.0f, VfxKit.Hash(i, 7, 29) * Mathf.Tau, 0.0f);
            mark.Visible = false;
            AddChild(mark);
            _trailMarks[i] = mark;
        }

        _targetFrostMark = VfxPrimitives.CreateGroundMark(1.75f * _scale, _icePalette, patternType: 1, emission: 2.5f);
        _targetFrostMark.Position = Context.TargetPos + new Vector3(0.0f, 0.052f, 0.0f);
        _targetFrostMark.Visible = false;
        AddChild(_targetFrostMark);

        _giantSwordMat = VfxPrimitives.CreateCrystalMaterial(_icePalette, alpha: 0.84f, emission: 1.05f);
        _giantSword = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(GiantSwordLength * _scale, GiantSwordWidth * _scale),
            MaterialOverride = _giantSwordMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        VfxPrimitives.SetShaderParam(_giantSword, "tip_glow", 0.20f);
        AddChild(_giantSword);

        ArrayMesh shardMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.24f * _scale, 1.55f * _scale, sides: 6);
        for (int i = 0; i < IceShardCount; i++)
        {
            float angle = (i / (float)IceShardCount) * Mathf.Tau + 0.25f;
            Vector3 radial = (_perp * Mathf.Cos(angle) + _forward * Mathf.Sin(angle)).Normalized();
            float ringR = (0.98f + 0.24f * VfxKit.Hash(i, 11, 43)) * _scale;
            _shardOrigins[i] = Context.TargetPos + radial * ringR;
            _shardDirs[i] = (Vector3.Up + radial * (0.42f + 0.18f * VfxKit.Hash(i, 17, 61))).Normalized();

            Material shardMat = VfxPrimitives.CreateCrystalMaterial(_icePalette, alpha: 0.88f, emission: 1.05f);
            _shardMats[i] = shardMat;

            MeshInstance3D shard = new()
            {
                Mesh = shardMesh,
                MaterialOverride = shardMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            VfxPrimitives.SetShaderParam(shard, "tip_glow", 0.20f);
            AddChild(shard);
            _shards[i] = shard;
        }

        _primaryShockRing = VfxPrimitives.CreateShockRing(0.40f * _scale, 0.78f * _scale, _icePalette, emission: 3.4f);
        _primaryShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _primaryShockRing.Visible = false;
        AddChild(_primaryShockRing);

        _secondaryShockRing = VfxPrimitives.CreateShockRing(0.30f * _scale, 0.56f * _scale, _icePalette, emission: 2.8f);
        _secondaryShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _secondaryShockRing.Visible = false;
        AddChild(_secondaryShockRing);

        _aoeFrostRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.38f * _scale, _icePalette, emission: 2.4f);
            ring.Position = pt + new Vector3(0.0f, 0.06f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeFrostRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_icePalette.LightColor, energy: 2.2f, range: 7.0f * _scale);
        _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.8f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.38f, 0.32f, -2.2f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.5f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: _icePalette.Core,
            endColor: _icePalette.Secondary,
            gravity: new Vector3(0.0f, -4.6f, 0.0f),
            spread: 155.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterPlunge(t);
        UpdateShockwaveTrail(t);
        UpdateEruptingGlacialSwords(t);
        UpdateFrostShockRings(t);
        UpdateShatter(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterPlunge(float t)
    {
        if (_casterBlade is null)
        {
            return;
        }

        float fade = 1.0f - VfxKit.SmoothStep(0.36f, 0.56f, t);
        if (t > 0.56f || fade <= 0.01f)
        {
            _casterBlade.Visible = false;
            return;
        }

        _casterBlade.Visible = true;
        float appear = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.12f));
        float plungeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.10f) / 0.18f));
        float swordLen = CasterSwordLength * _scale;
        float tipHeight = Mathf.Lerp(2.15f, -0.35f, plungeU) * _scale;

        if (plungeU >= 0.96f && !_casterPlungeBurst)
        {
            _casterPlungeBurst = true;
            CpuParticles3D plungeSparks = VfxPrimitives.CreateParticleBurst(
                count: 16,
                lifetime: 0.38f,
                speedMin: 1.4f * _scale,
                speedMax: 3.4f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: _icePalette.Core,
                endColor: _icePalette.Primary,
                gravity: new Vector3(0.0f, -3.5f, 0.0f),
                spread: 140.0f,
                starSprite: true,
                additive: true);
            plungeSparks.Position = Context.CasterPos + Vector3.Up * (0.15f * _scale);
            AddChild(plungeSparks);
        }

        Vector3 tipPos = Context.CasterPos + Vector3.Up * tipHeight;
        Vector3 hiltPos = tipPos + Vector3.Up * swordLen;
        _casterBlade.Transform = TransformFromDirection(hiltPos, Vector3.Down, appear);

        if (_casterBladeMat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("alpha_val", 0.92f * fade);
            sm.SetShaderParameter("emission_strength", 2.5f + 1.5f * (1.0f - plungeU));
        }
    }

    private void UpdateShockwaveTrail(float t)
    {
        float headU = VfxKit.Clamp01((t - 0.24f) / 0.34f);
        float trailFade = 1.0f - VfxKit.SmoothStep(0.62f, 1.35f, t);

        if (_trailRibbon is not null)
        {
            float tailU = Mathf.Max(0.0f, headU - 0.45f);
            if (t >= 0.24f && headU - tailU > 0.02f && trailFade > 0.01f && _lineStart.DistanceSquaredTo(_lineEnd) > 0.05f)
            {
                _trailRibbon.Visible = true;
                for (int i = 0; i < TrailRibbonSamples; i++)
                {
                    float frac = i / (float)(TrailRibbonSamples - 1);
                    float sampleU = Mathf.Lerp(headU, tailU, frac);
                    float spikeY = (0.16f + 0.12f * Mathf.Sin(sampleU * Mathf.Pi * 3.0f)) * _scale;
                    _trailRibbonPoints[i] = _lineStart.Lerp(_lineEnd, sampleU) + Vector3.Up * spikeY;
                }

                float ribAlpha = 1.0f - VfxKit.SmoothStep(0.55f, 0.90f, t);
                VfxPrimitives.SetShaderParam(_trailRibbon, "alpha_scale", ribAlpha);
                VfxPrimitives.UpdateRibbon(_trailRibbon, _trailRibbonPoints, 0.34f * _scale * ribAlpha, 0.08f * _scale * ribAlpha);
            }
            else
            {
                _trailRibbon.Visible = false;
            }
        }

        for (int i = 0; i < TrailMarkCount; i++)
        {
            float triggerU = (i + 0.5f) / TrailMarkCount;
            float markStart = 0.24f + triggerU * 0.34f;
            MeshInstance3D mark = _trailMarks[i];

            if (t < markStart || trailFade <= 0.01f)
            {
                mark.Visible = false;
                continue;
            }

            mark.Visible = true;
            float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - markStart) / 0.18f));
            VfxPrimitives.SetShaderParam(mark, "progress", prog);
            VfxPrimitives.SetShaderParam(mark, "fade", trailFade);
        }

        if (_targetFrostMark is not null)
        {
            float targetMarkFade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            if (t < 0.54f || targetMarkFade <= 0.01f)
            {
                _targetFrostMark.Visible = false;
            }
            else
            {
                _targetFrostMark.Visible = true;
                float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.54f) / 0.24f));
                VfxPrimitives.SetShaderParam(_targetFrostMark, "progress", prog);
                VfxPrimitives.SetShaderParam(_targetFrostMark, "fade", targetMarkFade);
            }
        }
    }

    private void UpdateEruptingGlacialSwords(float t)
    {
        float whiteFlash = t >= 1.55f ? VfxKit.Bell(t - 1.55f, 0.06f, 0.22f) : 0.0f;
        float dissolve = VfxKit.SmoothStep(1.70f, 2.18f, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(1.92f, Duration, t);

        if (_giantSword is not null)
        {
            if (t < 0.55f || alphaFade <= 0.01f)
            {
                _giantSword.Visible = false;
            }
            else
            {
                _giantSword.Visible = true;
                float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.55f) / 0.37f));
                float buriedTipY = -GiantSwordLength * 1.05f * _scale;
                float finalTipY = -0.44f * _scale;
                float currentTipY = Mathf.Lerp(buriedTipY, finalTipY, eruptU);

                Vector3 tipPos = Context.TargetPos + new Vector3(0.0f, currentTipY, 0.0f);
                Vector3 hiltPos = tipPos + Vector3.Up * (GiantSwordLength * _scale);
                Basis swordBasis = TransformFromDirection(Vector3.Zero, Vector3.Down, 1.0f).Basis
                    .Rotated(Vector3.Up, Mathf.DegToRad(-45.0f));
                _giantSword.Transform = new Transform3D(swordBasis, hiltPos);

                if (_giantSwordMat is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("base_color", _icePalette.Secondary.Lerp(Colors.White, whiteFlash));
                    sm.SetShaderParameter("rim_color", _icePalette.Primary.Lerp(Colors.White, whiteFlash));
                    sm.SetShaderParameter("core_color", _icePalette.Core.Lerp(Colors.White, whiteFlash));
                    sm.SetShaderParameter("emission_strength", 1.05f + whiteFlash * 4.5f);
                    sm.SetShaderParameter("alpha_val", 0.84f * alphaFade);
                    sm.SetShaderParameter("dissolve", dissolve);
                }
            }
        }

        for (int i = 0; i < IceShardCount; i++)
        {
            float shardStart = 0.60f + i * 0.032f;
            MeshInstance3D shard = _shards[i];
            if (t < shardStart || alphaFade <= 0.01f)
            {
                shard.Visible = false;
                continue;
            }

            shard.Visible = true;
            float eruptU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - shardStart) / 0.28f));
            Vector3 origin = _shardOrigins[i] - _shardDirs[i] * (0.20f * _scale);
            shard.Transform = TransformFromDirection(origin, _shardDirs[i], eruptU);

            if (_shardMats[i] is ShaderMaterial sm)
            {
                sm.SetShaderParameter("base_color", _icePalette.Secondary.Lerp(Colors.White, whiteFlash));
                sm.SetShaderParameter("rim_color", _icePalette.Primary.Lerp(Colors.White, whiteFlash));
                sm.SetShaderParameter("core_color", _icePalette.Core.Lerp(Colors.White, whiteFlash));
                sm.SetShaderParameter("emission_strength", 1.05f + whiteFlash * 4.2f);
                sm.SetShaderParameter("alpha_val", 0.88f * alphaFade);
                sm.SetShaderParameter("dissolve", dissolve);
            }
        }
    }

    private void UpdateFrostShockRings(float t)
    {
        if (t < 0.72f)
        {
            if (_primaryShockRing is not null)
            {
                _primaryShockRing.Visible = false;
            }
            if (_secondaryShockRing is not null)
            {
                _secondaryShockRing.Visible = false;
            }
            for (int i = 0; i < _aoeFrostRings.Count; i++)
            {
                _aoeFrostRings[i].Visible = false;
            }
            return;
        }

        float u1 = VfxKit.Clamp01((t - 0.72f) / 0.72f);
        float alpha1 = 1.0f - VfxKit.EaseOutCubic(u1);
        float scale1 = Mathf.Lerp(0.35f, 3.3f * _scale, VfxKit.EaseOutCubic(u1));

        if (_primaryShockRing is not null)
        {
            _primaryShockRing.Visible = u1 < 0.99f;
            _primaryShockRing.Scale = new Vector3(scale1, 1.0f, scale1);
            if (_primaryShockRing.MaterialOverride is StandardMaterial3D std1)
            {
                std1.AlbedoColor = new Color(_icePalette.Core.R, _icePalette.Core.G, _icePalette.Core.B, alpha1);
            }
        }

        float u2 = VfxKit.Clamp01((t - ImpactTime) / 0.68f);
        float alpha2 = t >= ImpactTime ? 1.0f - VfxKit.EaseOutCubic(u2) : 0.0f;
        float scale2 = Mathf.Lerp(0.40f, 2.7f * _scale, VfxKit.EaseOutCubic(u2));

        if (_secondaryShockRing is not null)
        {
            _secondaryShockRing.Visible = t >= ImpactTime && u2 < 0.99f;
            _secondaryShockRing.Scale = new Vector3(scale2, 1.0f, scale2);
            if (_secondaryShockRing.MaterialOverride is StandardMaterial3D std2)
            {
                std2.AlbedoColor = new Color(_icePalette.Primary.R, _icePalette.Primary.G, _icePalette.Primary.B, alpha2);
            }
        }

        float aoeScale = Mathf.Lerp(0.30f, 1.75f * _scale, VfxKit.EaseOutCubic(u2));
        for (int i = 0; i < _aoeFrostRings.Count; i++)
        {
            MeshInstance3D ring = _aoeFrostRings[i];
            ring.Visible = t >= ImpactTime && u2 < 0.99f;
            ring.Scale = new Vector3(aoeScale, 1.0f, aoeScale);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(_icePalette.Primary.R, _icePalette.Primary.G, _icePalette.Primary.B, alpha2 * 0.85f);
            }
        }
    }

    private void UpdateShatter(float t)
    {
        if (t < 1.66f || _shatterBurstSpawned)
        {
            return;
        }

        _shatterBurstSpawned = true;
        Context.Feel?.Shake(0.24f, 0.22f);

        CpuParticles3D diamondDust = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.65f,
            speedMin: 1.6f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: _icePalette.Primary,
            gravity: new Vector3(0.0f, -2.4f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        diamondDust.Position = Context.TargetPos + Vector3.Up * (1.55f * _scale);
        AddChild(diamondDust);
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < 0.26f)
        {
            _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
            _dynamicLight.LightEnergy = 2.6f * VfxKit.Clamp01(t / 0.16f);
        }
        else if (t < 0.58f)
        {
            float u = VfxKit.Clamp01((t - 0.26f) / 0.32f);
            _dynamicLight.Position = _lineStart.Lerp(_lineEnd, u) + Vector3.Up * (0.65f * _scale);
            _dynamicLight.LightEnergy = 3.2f;
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.6f * _scale);
            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.05f, 0.35f);
            float shatterPulse = t >= 1.55f ? VfxKit.Bell(t - 1.55f, 0.05f, 0.25f) : 0.0f;
            _dynamicLight.LightEnergy = 4.6f * impactPulse + 5.2f * shatterPulse;
        }
    }

    private static Transform3D TransformFromDirection(Vector3 origin, Vector3 direction, float scale)
    {
        Vector3 up = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(up.Dot(Vector3.Forward)) > 0.94f ? Vector3.Right : Vector3.Forward;
        Vector3 right = up.Cross(refVec).Normalized();
        Vector3 forward = right.Cross(up).Normalized();
        return new Transform3D(new Basis(right * scale, up * scale, forward * scale), origin);
    }
}
