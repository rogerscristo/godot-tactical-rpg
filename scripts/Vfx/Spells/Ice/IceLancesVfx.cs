using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Showcase Ice Lances VFX: spreads a crystalline frost ground mark while 7 faceted lances
/// materialize in an elevated fan arc behind the caster, fire in staggered succession with
/// glowing cyan-white ribbons to cage the target, and shatter in an incandescent frost burst.
/// </summary>
[VfxSpell("ice_lances")]
public partial class IceLancesVfx : VfxBaseEffect
{
    private const int LanceCount = 7;
    private const int TrailSamples = 8;
    private const float ShatterTime = 1.25f;

    private readonly MeshInstance3D[] _lances = new MeshInstance3D[LanceCount];
    private readonly Material[] _lanceMaterials = new Material[LanceCount];
    private readonly MeshInstance3D[] _trails = new MeshInstance3D[LanceCount];
    private readonly MeshInstance3D[] _lanceRings = new MeshInstance3D[LanceCount];
    private readonly Vector3[] _spawnPositions = new Vector3[LanceCount];
    private readonly Vector3[] _pierceBases = new Vector3[LanceCount];
    private readonly Vector3[] _pierceDirs = new Vector3[LanceCount];
    private readonly float[] _rolls = new float[LanceCount];
    private readonly Vector3[] _trailBuffer = new Vector3[TrailSamples];

    private float _scale;
    private bool _hasShattered;
    private MeshInstance3D? _frostMark;
    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _shatterRing;
    private CpuParticles3D? _coldMist;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.1f;
        ImpactTime = 0.85f;
        _hasShattered = false;
        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 toTarget = Context.TargetPos - Context.CasterPos;
        Vector3 flatForward = new(toTarget.X, 0.0f, toTarget.Z);
        if (flatForward.LengthSquared() < 1e-4f)
        {
            flatForward = Vector3.Forward;
        }
        else
        {
            flatForward = flatForward.Normalized();
        }

        Vector3 right = VfxKit.HorizontalPerpendicular(flatForward);
        Vector3 fanCenter = Context.CasterPos - flatForward * (0.95f * _scale) + Vector3.Up * (2.2f * _scale);

        _frostMark = VfxPrimitives.CreateGroundMark(1.48f * _scale, Palette, patternType: 1, emission: 2.0f);
        _frostMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "fade", 1.0f);
        AddChild(_frostMark);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.72f * _scale, Palette, starPoints: 6, spinSpeed: 1.5f, emission: 2.4f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", 0.0f);
        AddChild(_casterSeal);

        Vector3 cageFocus = Context.TargetPos + Vector3.Up * (1.55f * _scale);

        for (int i = 0; i < LanceCount; i++)
        {
            float fanU = (i - (LanceCount - 1) * 0.5f) / ((LanceCount - 1) * 0.5f);
            float fanAngle = fanU * 0.74f;
            float jitterA = (VfxKit.Hash(i, 11, 3) - 0.5f) * 0.12f;
            float jitterB = (VfxKit.Hash(i, 29, 7) - 0.5f) * 0.14f;

            _spawnPositions[i] = fanCenter
                + right * (Mathf.Sin(fanAngle) * 1.48f * _scale)
                + Vector3.Up * (Mathf.Cos(fanAngle * 1.15f) * 0.44f * _scale + jitterA * _scale)
                - flatForward * (Mathf.Abs(fanU) * 0.28f * _scale);

            float ringAngle = (i / (float)LanceCount) * Mathf.Tau + 0.35f + jitterB;
            float ringRadius = (0.92f + 0.20f * VfxKit.Hash(i, 41, 13)) * _scale;
            Vector3 impactPoint = Context.TargetPos + new Vector3(
                Mathf.Cos(ringAngle) * ringRadius,
                -0.08f * _scale,
                Mathf.Sin(ringAngle) * ringRadius);

            // Slant upward and inward with tangential angular offset so the 7 lances cross into a tall 2.0m+ crystalline crown.
            Vector3 radialDir = new Vector3(Mathf.Cos(ringAngle), 0.0f, Mathf.Sin(ringAngle));
            Vector3 tangentDir = new Vector3(-radialDir.Z, 0.0f, radialDir.X);
            float tangentOffset = (VfxKit.Hash(i, 53, 23) - 0.5f) * 0.46f * _scale;
            float heightJitter = (VfxKit.Hash(i, 67, 31) - 0.5f) * 0.22f * _scale;
            Vector3 focusPoint = cageFocus + tangentDir * tangentOffset + Vector3.Up * heightJitter;
            _pierceDirs[i] = (focusPoint - impactPoint).Normalized();
            _pierceBases[i] = impactPoint;
            _rolls[i] = VfxKit.Hash(i, 71, 19) * Mathf.Tau;

            float lengthFrac = ((i * 3) % LanceCount) / (float)(LanceCount - 1);
            float lanceHeight = Mathf.Lerp(2.10f, 2.65f, lengthFrac) * _scale;
            ArrayMesh lanceMesh = VfxPrimitives.CreateCrystalSpikeMesh(
                radius: 0.16f * _scale,
                height: lanceHeight,
                sides: 6);

            Material mat = VfxPrimitives.CreateCrystalMaterial(Palette, alpha: 0.93f, emission: 0.85f);
            _lanceMaterials[i] = mat;

            MeshInstance3D lance = new()
            {
                Mesh = lanceMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(lance);
            _lances[i] = lance;

            MeshInstance3D trail = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 3.3f, jitterAmp: 0.025f);
            trail.Visible = false;
            AddChild(trail);
            _trails[i] = trail;

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.10f * _scale, 0.22f * _scale, Palette, emission: 2.6f);
            ring.Position = new Vector3(impactPoint.X, Context.TargetPos.Y + 0.055f, impactPoint.Z);
            ring.Visible = false;
            AddChild(ring);
            _lanceRings[i] = ring;
        }

        _shatterRing = VfxPrimitives.CreateShockRing(0.26f * _scale, 0.54f * _scale, Palette, emission: 3.8f);
        _shatterRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _shatterRing.Visible = false;
        AddChild(_shatterRing);

        _coldMist = VfxPrimitives.CreateContinuousParticles(
            count: 22,
            lifetime: 0.78f,
            speedMin: 0.25f * _scale,
            speedMax: 0.85f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(Palette.Core.R, Palette.Core.G, Palette.Core.B, 0.34f),
            endColor: new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.22f, 0.0f),
            direction: Vector3.Up,
            spread: 110.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_coldMist);
        _coldMist.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _coldMist.EmissionRingRadius = 0.88f * _scale;
        _coldMist.EmissionRingInnerRadius = 0.22f * _scale;
        _coldMist.Position = Context.TargetPos + new Vector3(0.0f, 0.24f * _scale, 0.0f);
        _coldMist.Emitting = false;
        AddChild(_coldMist);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.6f, range: 6.2f * _scale);
        _dynamicLight.Position = fanCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.25f, -1.5f);

        CpuParticles3D impactSparks = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.48f,
            speedMin: 1.6f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -3.6f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        impactSparks.Position = Context.TargetPos + new Vector3(0.0f, 0.45f * _scale, 0.0f);
        AddChild(impactSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGroundAndSeal(t);
        UpdateLancesAndTrails(t);
        UpdateShatterBeat(t);
        UpdateColdMist(t);
        UpdateLight(t);
    }

    private void UpdateGroundAndSeal(float t)
    {
        if (_frostMark is not null)
        {
            float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
            float fade = 1.0f - VfxKit.SmoothStep(1.42f, Duration, t);
            _frostMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_frostMark, "progress", spread);
            VfxPrimitives.SetShaderParam(_frostMark, "fade", fade);
        }

        if (_casterSeal is not null)
        {
            float open = VfxKit.Clamp01(t / 0.22f);
            float fade = 1.0f - VfxKit.SmoothStep(0.75f, 1.05f, t);
            _casterSeal.Visible = fade > 0.01f && t < 1.08f;
            _casterSeal.Scale = Vector3.One * VfxKit.EaseOutBack(Mathf.Min(open, 1.0f));
            VfxPrimitives.SetShaderParam(_casterSeal, "progress", open * fade);
            VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.4f * fade);
        }
    }

    private void UpdateLancesAndTrails(float t)
    {
        float flashPulse = VfxKit.Bell(t - ShatterTime, 0.03f, 0.09f);
        float dissolve = VfxKit.SmoothStep(1.28f, 1.70f, t);

        for (int i = 0; i < LanceCount; i++)
        {
            float appearStart = 0.04f + i * 0.032f;
            float appearEnd = appearStart + 0.20f;
            float fireStart = 0.38f + i * 0.042f;
            const float flightDur = 0.14f;
            float fireEnd = fireStart + flightDur;

            MeshInstance3D lance = _lances[i];
            MeshInstance3D trail = _trails[i];
            MeshInstance3D ring = _lanceRings[i];

            if (t < appearStart || dissolve >= 0.995f)
            {
                lance.Visible = false;
                trail.Visible = false;
                ring.Visible = false;
                continue;
            }

            lance.Visible = true;
            Vector3 hoverPos = _spawnPositions[i] + Vector3.Up * (0.06f * _scale * Mathf.Sin(t * 7.5f + i * 0.9f));
            Vector3 aimDir = (_pierceBases[i] - hoverPos).Normalized();

            if (t < fireStart)
            {
                float matU = VfxKit.Clamp01((t - appearStart) / (appearEnd - appearStart));
                float scalePop = VfxKit.EaseOutBack(matU);
                float roll = _rolls[i] + t * 1.4f;
                lance.Transform = BuildCrystalTransform(hoverPos, aimDir, new Vector3(scalePop, scalePop, scalePop), roll);
                UpdateCrystalShader(_lanceMaterials[i], 0.85f + 0.35f * matU, 0.93f, 0.0f, flash: 0.0f);
                trail.Visible = false;
                ring.Visible = false;
            }
            else if (t < fireEnd)
            {
                float rawU = VfxKit.Clamp01((t - fireStart) / flightDur);
                float flyU = VfxKit.EaseInCubic(rawU);
                float arcHeight = 0.24f * _scale;
                Vector3 pos = VfxKit.ArcPoint(hoverPos, _pierceBases[i], arcHeight, flyU);
                Vector3 nextPos = VfxKit.ArcPoint(hoverPos, _pierceBases[i], arcHeight, Mathf.Min(1.0f, flyU + 0.06f));
                Vector3 flightDir = (nextPos - pos).LengthSquared() > 1e-6f ? (nextPos - pos).Normalized() : aimDir;
                Vector3 flightStretch = new(0.92f, 1.18f, 0.92f);

                lance.Transform = BuildCrystalTransform(pos, flightDir, flightStretch, _rolls[i] + t * 4.5f);
                UpdateCrystalShader(_lanceMaterials[i], 1.15f, 0.95f, 0.0f, flash: 0.0f);

                UpdateLanceTrail(trail, hoverPos, _pierceBases[i], arcHeight, flyU, fade: 1.0f);
                ring.Visible = false;
            }
            else
            {
                float postImpactAge = t - fireEnd;
                float slamSquash = 1.0f + 0.14f * VfxKit.Bell(postImpactAge, 0.02f, 0.08f);
                float shatterExpand = 1.0f + 0.16f * flashPulse;
                Vector3 embeddedScale = new(slamSquash * shatterExpand, shatterExpand, slamSquash * shatterExpand);

                lance.Transform = BuildCrystalTransform(_pierceBases[i], _pierceDirs[i], embeddedScale, _rolls[i]);

                float emission = Mathf.Lerp(0.85f, 4.2f, flashPulse) * (1.0f - dissolve * 0.65f);
                UpdateCrystalShader(_lanceMaterials[i], emission, 0.94f * (1.0f - dissolve * 0.35f), dissolve, flash: flashPulse);

                float trailFade = 1.0f - VfxKit.Clamp01(postImpactAge / 0.14f);
                if (trailFade > 0.02f)
                {
                    UpdateLanceTrail(trail, hoverPos, _pierceBases[i], 0.24f * _scale, 1.0f, trailFade);
                }
                else
                {
                    trail.Visible = false;
                }

                float ringU = VfxKit.Clamp01(postImpactAge / 0.36f);
                if (ringU < 0.98f)
                {
                    ring.Visible = true;
                    float ringScale = Mathf.Lerp(0.35f, 2.25f * _scale, VfxKit.EaseOutCubic(ringU));
                    ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
                    FadeShockRing(ring, Palette.Primary, 2.6f, 1.0f - VfxKit.EaseOutQuad(ringU));
                }
                else
                {
                    ring.Visible = false;
                }
            }
        }
    }

    private void UpdateLanceTrail(
        MeshInstance3D trail,
        Vector3 start,
        Vector3 end,
        float arcHeight,
        float headU,
        float fade)
    {
        float tailU = Mathf.Max(0.0f, headU - 0.58f);
        if (headU - tailU < 0.02f || fade <= 0.02f)
        {
            trail.Visible = false;
            return;
        }

        trail.Visible = true;
        for (int s = 0; s < TrailSamples; s++)
        {
            float frac = s / (float)(TrailSamples - 1);
            float sampleU = Mathf.Lerp(headU, tailU, frac);
            _trailBuffer[s] = VfxKit.ArcPoint(start, end, arcHeight, sampleU);
        }

        VfxPrimitives.UpdateRibbon(trail, _trailBuffer, 0.16f * _scale * fade, 0.02f * _scale * fade);
    }

    private void UpdateShatterBeat(float t)
    {
        if (t >= ShatterTime && !_hasShattered)
        {
            _hasShattered = true;
            SpawnShatterBurst();
        }

        if (_shatterRing is null)
        {
            return;
        }

        if (t < ShatterTime)
        {
            _shatterRing.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - ShatterTime) / 0.56f);
        _shatterRing.Visible = u < 0.99f;
        float ringScale = Mathf.Lerp(0.45f, 3.35f * _scale, VfxKit.EaseOutCubic(u));
        _shatterRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
        FadeShockRing(_shatterRing, Palette.Core, 3.8f, 1.0f - VfxKit.EaseOutQuad(u));
    }

    private void SpawnShatterBurst()
    {
        Context.Feel?.Shake(0.20f, 0.20f);

        CpuParticles3D shards = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.62f,
            speedMin: 2.2f * _scale,
            speedMax: 5.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: Colors.White,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        shards.Position = Context.TargetPos + new Vector3(0.0f, 0.62f * _scale, 0.0f);
        AddChild(shards);

        CpuParticles3D mistBurst = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 0.72f,
            speedMin: 1.0f * _scale,
            speedMax: 2.6f * _scale,
            scaleMin: 0.34f * _scale,
            scaleMax: 0.72f * _scale,
            startColor: new Color(Palette.Core.R, Palette.Core.G, Palette.Core.B, 0.45f),
            endColor: new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.35f, 0.0f),
            spread: 155.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(mistBurst);
        mistBurst.Position = Context.TargetPos + new Vector3(0.0f, 0.48f * _scale, 0.0f);
        AddChild(mistBurst);
    }

    private void UpdateColdMist(float t)
    {
        if (_coldMist is not null)
        {
            _coldMist.Emitting = t >= 0.12f && t <= 1.65f;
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
            _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.8f * _scale);
            _dynamicLight.LightEnergy = Mathf.Lerp(0.6f, 2.4f, VfxKit.Clamp01(t / 0.45f));
        }
        else if (t < ShatterTime)
        {
            float travelU = VfxKit.Clamp01((t - 0.45f) / 0.40f);
            _dynamicLight.Position = (Context.CasterPos + Vector3.Up * (1.6f * _scale))
                .Lerp(Context.TargetPos + Vector3.Up * (0.75f * _scale), travelU);
            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f);
            _dynamicLight.LightEnergy = 1.6f + 3.4f * impactPulse;
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.75f * _scale);
            float shatterPulse = VfxKit.Bell(t - ShatterTime, 0.03f, 0.28f);
            float tailFade = 1.0f - VfxKit.SmoothStep(1.65f, Duration, t);
            _dynamicLight.LightEnergy = (0.7f + 4.8f * shatterPulse) * tailFade;
        }
    }

    private void UpdateCrystalShader(Material mat, float emission, float alpha, float dissolve, float flash)
    {
        if (mat is ShaderMaterial sm)
        {
            Color baseCol = Palette.Secondary.Lerp(Colors.White, flash * 0.85f);
            Color rimCol = Palette.Primary.Lerp(Colors.White, flash);
            sm.SetShaderParameter("base_color", baseCol);
            sm.SetShaderParameter("rim_color", rimCol);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", dissolve);
        }
        else if (mat is StandardMaterial3D std)
        {
            Color col = Palette.Primary.Lerp(Colors.White, flash);
            std.AlbedoColor = new Color(col.R, col.G, col.B, alpha * (1.0f - dissolve));
            std.Emission = col;
            std.EmissionEnergyMultiplier = emission * 0.55f;
        }
    }

    private static void FadeShockRing(MeshInstance3D ring, Color color, float baseEmission, float alpha)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
            std.EmissionEnergyMultiplier = baseEmission * alpha;
        }
    }

    private static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh q && q.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }

    private static Transform3D BuildCrystalTransform(Vector3 origin, Vector3 yDir, Vector3 localScale, float roll)
    {
        Vector3 y = yDir.LengthSquared() > 1e-6f ? yDir.Normalized() : Vector3.Up;
        Vector3 refVec = Mathf.Abs(y.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 x = y.Cross(refVec).Normalized();
        Vector3 z = x.Cross(y).Normalized();
        Basis b = new(x, y, z);
        if (Mathf.Abs(roll) > 1e-5f)
        {
            b = b.Rotated(y, roll);
        }

        return new Transform3D(new Basis(b.X * localScale.X, b.Y * localScale.Y, b.Z * localScale.Z), origin);
    }
}
