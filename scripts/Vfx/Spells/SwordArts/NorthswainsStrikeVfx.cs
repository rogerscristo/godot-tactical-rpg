using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// FFT Northswain's Strike / Crush Punch VFX: caster charges a crimson-gold sword aura and sweeps a wide 3D
/// crescent arc toward the target, followed by 3 staggered intersecting X-and-horizontal slash arcs, a dimensional
/// implosion core, an explosive crimson-gold shockwave with star-sparks, and dissolving after-image slash ribbons.
/// </summary>
[VfxSpell("northswains_strike")]
public partial class NorthswainsStrikeVfx : VfxBaseEffect
{
    private const int CrossSlashCount = 3;
    private const int RibbonSamples = 14;
    private const float CrossStartTime = 0.64f;
    private const float CrossStagger = 0.10f;

    private readonly MeshInstance3D[] _crossSlashes = new MeshInstance3D[CrossSlashCount];
    private readonly MeshInstance3D[] _afterImageRibbons = new MeshInstance3D[CrossSlashCount];
    private readonly float[] _slashRolls = { 0.70f, -0.70f, 0.0f };
    private readonly float[] _slashPitches = { 0.22f, -0.18f, 0.05f };
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private VfxPalette _crimsonGoldPalette;
    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _targetSeal;
    private MeshInstance3D? _chargeAura;
    private MeshInstance3D? _chargeBlade;
    private Material? _chargeBladeMat;
    private MeshInstance3D? _sweepSlash;
    private MeshInstance3D? _dimensionalCore;
    private MeshInstance3D? _shockRing;
    private CpuParticles3D? _emberSparks;
    private OmniLight3D? _dynamicLight;

    private Vector3 _forward;
    private Vector3 _perp;
    private float _scale;
    private bool _embersSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.78f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _embersSpawned = false;

        _crimsonGoldPalette = new VfxPalette(
            Core: new Color(1.00f, 0.96f, 0.82f, 1.0f),
            Primary: new Color(0.98f, 0.24f, 0.18f, 1.0f),
            Secondary: new Color(0.98f, 0.76f, 0.20f, 1.0f),
            DarkAccent: new Color(0.24f, 0.04f, 0.05f, 1.0f),
            LightColor: new Color(1.00f, 0.56f, 0.28f, 1.0f));

        Vector3 diff = Context.TargetPos - Context.CasterPos;
        Vector3 flatDiff = new(diff.X, 0.0f, diff.Z);
        _forward = flatDiff.LengthSquared() > 1e-5f ? flatDiff.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.92f * _scale, _crimsonGoldPalette, starPoints: 5, spinSpeed: 1.8f, emission: 2.8f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        _targetSeal = VfxPrimitives.CreateRuneSeal(1.55f * _scale, _crimsonGoldPalette, starPoints: 5, spinSpeed: -1.2f, emission: 2.8f);
        _targetSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.055f, 0.0f);
        _targetSeal.Visible = false;
        AddChild(_targetSeal);

        _chargeAura = VfxPrimitives.CreateEnergySphere(0.55f * _scale, _crimsonGoldPalette, emission: 3.0f, displaceAmp: 0.10f);
        _chargeAura.Position = Context.CasterPos + Vector3.Up * (1.05f * _scale);
        AddChild(_chargeAura);

        _chargeBladeMat = VfxPrimitives.CreateCrystalMaterial(_crimsonGoldPalette, alpha: 0.92f, emission: 2.8f);
        _chargeBlade = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateSwordMesh(1.50f * _scale, 0.20f * _scale),
            MaterialOverride = _chargeBladeMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_chargeBlade);

        _sweepSlash = VfxPrimitives.CreateSlashArc(1.8f * _scale, 200.0f, 0.48f * _scale, _crimsonGoldPalette, emission: 3.6f);
        _sweepSlash.Visible = false;
        AddChild(_sweepSlash);

        for (int i = 0; i < CrossSlashCount; i++)
        {
            float radius = (i == 2 ? 2.00f : 1.75f) * _scale;
            MeshInstance3D slash = VfxPrimitives.CreateSlashArc(radius, 220.0f, 0.72f * _scale, _crimsonGoldPalette, emission: 4.2f);
            slash.Visible = false;
            AddChild(slash);
            _crossSlashes[i] = slash;

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_crimsonGoldPalette, emission: 3.0f, jitterAmp: 0.04f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _afterImageRibbons[i] = ribbon;
        }

        _dimensionalCore = VfxPrimitives.CreateEnergySphere(0.28f * _scale, _crimsonGoldPalette, emission: 4.2f, displaceAmp: 0.05f);
        _dimensionalCore.Position = Context.TargetPos + Vector3.Up * (0.90f * _scale);
        _dimensionalCore.Visible = false;
        AddChild(_dimensionalCore);

        _shockRing = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.72f * _scale, _crimsonGoldPalette, emission: 3.8f);
        _shockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _shockRing.Visible = false;
        AddChild(_shockRing);

        _aoeRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.38f * _scale, _crimsonGoldPalette, emission: 2.8f);
            ring.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_crimsonGoldPalette.LightColor, energy: 2.4f, range: 7.0f * _scale);
        _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.2f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.42f, 0.30f, -2.3f);

        CpuParticles3D starExplosion = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.65f,
            speedMin: 2.8f * _scale,
            speedMax: 6.6f * _scale,
            scaleMin: 0.10f * _scale,
            scaleMax: 0.25f * _scale,
            startColor: _crimsonGoldPalette.Core,
            endColor: _crimsonGoldPalette.Primary,
            gravity: new Vector3(0.0f, -3.6f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        starExplosion.Position = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        AddChild(starExplosion);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterChargeAndSweep(t);
        UpdateTargetConstellationSeal(t);
        UpdateCrossSlashesAndRibbons(t);
        UpdateDimensionalCore(t);
        UpdateShockRings(t);
        UpdateEmbers(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterChargeAndSweep(float t)
    {
        float chargeFade = 1.0f - VfxKit.SmoothStep(0.34f, 0.50f, t);

        if (_casterSeal is not null)
        {
            float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.18f));
            _casterSeal.Visible = chargeFade > 0.01f;
            _casterSeal.Scale = Vector3.One * open;
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", VfxKit.Clamp01(t / 0.26f));
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.8f * chargeFade);
        }

        if (_chargeAura is not null)
        {
            float swell = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.24f));
            float pulse = 1.0f + 0.15f * Mathf.Sin(t * 28.0f);
            _chargeAura.Visible = chargeFade > 0.01f;
            _chargeAura.Scale = Vector3.One * (swell * pulse * chargeFade);
            VfxPrimitives.SetShaderParam(_chargeAura, "alpha_scale", 0.85f * chargeFade);
        }

        if (_chargeBlade is not null)
        {
            _chargeBlade.Visible = chargeFade > 0.01f;
            if (_chargeBlade.Visible)
            {
                float swingU = VfxKit.SmoothStep(0.16f, 0.44f, t);
                Vector3 raiseDir = (Vector3.Up * 0.85f - _forward * 0.35f + _perp * 0.35f).Normalized();
                Vector3 slashDir = (_forward * 0.90f - _perp * 0.45f + Vector3.Up * 0.15f).Normalized();
                Vector3 bladeDir = raiseDir.Lerp(slashDir, swingU).Normalized();
                Vector3 hiltPos = Context.CasterPos + Vector3.Up * (1.0f * _scale) + _forward * (0.25f * swingU * _scale);
                _chargeBlade.Transform = TransformFromDirection(hiltPos, bladeDir, VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.15f)));
                if (_chargeBladeMat is ShaderMaterial sm)
                {
                    sm.SetShaderParameter("alpha_val", 0.92f * chargeFade);
                }
            }
        }

        if (_sweepSlash is not null)
        {
            if (t < 0.16f || t > 0.56f)
            {
                _sweepSlash.Visible = false;
            }
            else
            {
                _sweepSlash.Visible = true;
                float u = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.16f) / 0.32f));
                float alpha = 1.0f - VfxKit.SmoothStep(0.36f, 0.56f, t);
                Vector3 sweepOrigin = (Context.CasterPos + _forward * (0.45f * _scale)).Lerp(Context.TargetPos, u * 0.65f)
                    + Vector3.Up * (0.95f * _scale);
                Basis baseBasis = new(_perp, Vector3.Up, -_forward);
                _sweepSlash.Transform = new Transform3D(baseBasis.Rotated(_forward, -0.28f), sweepOrigin);
                VfxPrimitives.SetShaderParam(_sweepSlash, "progress", u);
                VfxPrimitives.SetShaderParam(_sweepSlash, "alpha_scale", alpha);
            }
        }
    }

    private void UpdateCrossSlashesAndRibbons(float t)
    {
        Vector3 center = Context.TargetPos + Vector3.Up * (0.90f * _scale);
        Basis baseBasis = new(_perp, Vector3.Up, -_forward);

        for (int i = 0; i < CrossSlashCount; i++)
        {
            float start = CrossStartTime + i * CrossStagger;
            float sweepDur = 0.26f;
            float slashEnd = start + sweepDur + 0.24f;

            Basis oriented = baseBasis
                .Rotated(_forward, _slashRolls[i])
                .Rotated(_perp, _slashPitches[i]);

            MeshInstance3D slash = _crossSlashes[i];
            if (t >= start && t <= slashEnd)
            {
                slash.Visible = true;
                float prog = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - start) / sweepDur));
                float alpha = 1.0f - VfxKit.SmoothStep(start + sweepDur * 0.5f, slashEnd, t);
                slash.Transform = new Transform3D(oriented, center);
                VfxPrimitives.SetShaderParam(slash, "progress", prog);
                VfxPrimitives.SetShaderParam(slash, "alpha_scale", alpha);
            }
            else
            {
                slash.Visible = false;
            }

            MeshInstance3D ribbon = _afterImageRibbons[i];
            float ribbonFade = 1.0f - VfxKit.SmoothStep(1.45f, 2.05f, t);
            if (t < start + 0.04f || ribbonFade <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            ribbon.Visible = true;
            float arcRadius = (i == 2 ? 2.00f : 1.75f) * _scale;
            float headU = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - start) / sweepDur));
            float halfArc = Mathf.DegToRad(105.0f);

            for (int s = 0; s < RibbonSamples; s++)
            {
                float frac = s / (float)(RibbonSamples - 1);
                float angle = Mathf.Lerp(-halfArc, Mathf.Lerp(-halfArc, halfArc, headU), frac);
                Vector3 localPt = new Vector3(Mathf.Sin(angle), 0.0f, -Mathf.Cos(angle)) * arcRadius;
                _ribbonPoints[s] = center + oriented * localPt;
            }

            float widthFactor = (1.0f - VfxKit.SmoothStep(start + 0.30f, 2.05f, t) * 0.65f) * ribbonFade;
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", ribbonFade * 0.85f);
            VfxPrimitives.UpdateRibbon(ribbon, _ribbonPoints, 0.44f * _scale * widthFactor, 0.11f * _scale * widthFactor);
        }
    }

    private void UpdateTargetConstellationSeal(float t)
    {
        if (_targetSeal is null)
        {
            return;
        }

        const float start = 0.28f;
        float fade = 1.0f - VfxKit.SmoothStep(1.45f, 2.05f, t);
        if (t < start || fade <= 0.01f)
        {
            _targetSeal.Visible = false;
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01((t - start) / 0.28f));
        float impactPulse = 1.0f + 0.45f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f);
        _targetSeal.Visible = true;
        _targetSeal.Scale = Vector3.One * Mathf.Max(0.05f, open);
        _targetSeal.Rotation = new Vector3(0.0f, -t * 1.15f, 0.0f);

        VfxPrimitives.SetShaderParam(_targetSeal, "progress", VfxKit.Clamp01((t - start) / 0.32f));
        VfxPrimitives.SetShaderParam(_targetSeal, "primary_color", new Color(
            _crimsonGoldPalette.Primary.R,
            _crimsonGoldPalette.Primary.G,
            _crimsonGoldPalette.Primary.B,
            fade));
        VfxPrimitives.SetShaderParam(_targetSeal, "emission_strength", 2.8f * impactPulse * fade);
    }

    private void UpdateDimensionalCore(float t)
    {
        if (_dimensionalCore is null)
        {
            return;
        }

        if (t < 0.60f || t > ImpactTime + 0.08f)
        {
            _dimensionalCore.Visible = false;
            return;
        }

        _dimensionalCore.Visible = true;
        float coreScale;
        if (t < 0.72f)
        {
            float swellU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - 0.60f) / 0.12f));
            coreScale = Mathf.Lerp(0.15f, 1.15f, swellU);
        }
        else if (t < ImpactTime)
        {
            float implodeU = VfxKit.EaseInCubic(VfxKit.Clamp01((t - 0.72f) / (ImpactTime - 0.72f)));
            coreScale = Mathf.Lerp(1.15f, 0.08f, implodeU);
        }
        else
        {
            float flashU = VfxKit.Clamp01((t - ImpactTime) / 0.08f);
            coreScale = Mathf.Lerp(0.12f, 1.75f, VfxKit.EaseOutCubic(flashU));
            VfxPrimitives.SetShaderParam(_dimensionalCore, "alpha_scale", 1.0f - flashU);
        }

        _dimensionalCore.Scale = Vector3.One * coreScale;
        if (t <= ImpactTime)
        {
            VfxPrimitives.SetShaderParam(_dimensionalCore, "alpha_scale", 0.96f);
        }
    }

    private void UpdateShockRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_shockRing is not null)
            {
                _shockRing.Visible = false;
            }
            for (int i = 0; i < _aoeRings.Count; i++)
            {
                _aoeRings[i].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - ImpactTime) / 0.72f);
        float alpha = 1.0f - VfxKit.EaseOutCubic(u);
        float primaryScale = Mathf.Lerp(0.35f, 3.6f * _scale, VfxKit.EaseOutCubic(u));

        if (_shockRing is not null)
        {
            _shockRing.Visible = u < 0.99f;
            _shockRing.Scale = new Vector3(primaryScale, 1.0f, primaryScale);
            if (_shockRing.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_crimsonGoldPalette.Secondary.R, _crimsonGoldPalette.Secondary.G, _crimsonGoldPalette.Secondary.B, alpha);
            }
        }

        float aoeScale = Mathf.Lerp(0.30f, 1.85f * _scale, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(aoeScale, 1.0f, aoeScale);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(_crimsonGoldPalette.Primary.R, _crimsonGoldPalette.Primary.G, _crimsonGoldPalette.Primary.B, alpha * 0.85f);
            }
        }
    }

    private void UpdateEmbers(float t)
    {
        if (t >= 0.86f && !_embersSpawned)
        {
            _embersSpawned = true;
            _emberSparks = VfxPrimitives.CreateContinuousParticles(
                count: 24,
                lifetime: 0.75f,
                speedMin: 0.8f * _scale,
                speedMax: 2.2f * _scale,
                scaleMin: 0.05f * _scale,
                scaleMax: 0.14f * _scale,
                startColor: _crimsonGoldPalette.Secondary,
                endColor: _crimsonGoldPalette.Primary,
                gravity: new Vector3(0.0f, 1.8f, 0.0f),
                direction: Vector3.Up,
                spread: 65.0f,
                starSprite: false,
                additive: true);
            _emberSparks.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
            AddChild(_emberSparks);
        }

        if (_emberSparks is not null)
        {
            _emberSparks.Emitting = t < 1.85f;
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < 0.45f)
        {
            float u = VfxKit.Clamp01(t / 0.45f);
            _dynamicLight.Position = Context.CasterPos.Lerp(Context.TargetPos, u * 0.4f) + Vector3.Up * (1.2f * _scale);
            _dynamicLight.LightColor = _crimsonGoldPalette.LightColor;
            _dynamicLight.LightEnergy = 2.6f * VfxKit.Clamp01(t / 0.16f);
        }
        else if (t < ImpactTime)
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
            _dynamicLight.LightEnergy = 3.8f + 1.4f * Mathf.Sin(t * 28.0f);
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
            _dynamicLight.LightColor = _crimsonGoldPalette.Core;
            _dynamicLight.LightEnergy = 6.8f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.32f);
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
