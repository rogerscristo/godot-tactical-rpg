using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Glacial Prison VFX: pulses a deep sapphire frost seal with rising cold mist,
/// violently erupts 8 inward-leaning hexagonal crystal monoliths around the target
/// to seal a glowing hexagonal frost dome inside, then fractures in a white-cyan shatter flash.
/// </summary>
[VfxSpell("glacial_prison")]
public partial class GlacialPrisonVfx : VfxBaseEffect
{
    private const int PillarCount = 8;
    private const float EruptStartTime = 0.45f;
    private const float FractureTime = 1.45f;

    private readonly MeshInstance3D[] _pillars = new MeshInstance3D[PillarCount];
    private readonly Material[] _pillarMaterials = new Material[PillarCount];
    private readonly Vector3[] _pillarBases = new Vector3[PillarCount];
    private readonly Vector3[] _pillarDirs = new Vector3[PillarCount];
    private readonly float[] _pillarWidthScales = new float[PillarCount];
    private readonly float[] _pillarHeightScales = new float[PillarCount];
    private readonly float[] _pillarRolls = new float[PillarCount];

    private static readonly Color DeepSapphireSecondary = new(0.05f, 0.18f, 0.56f, 1.0f);

    private float _scale;
    private bool _hasFractured;
    private MeshInstance3D? _sapphireSeal;
    private MeshInstance3D? _frostMark;
    private MeshInstance3D? _frostDome;
    private MeshInstance3D? _impactRing;
    private MeshInstance3D? _fractureRing;
    private CpuParticles3D? _risingMist;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.72f;
        _hasFractured = false;
        _scale = Mathf.Max(0.45f, Context.Scale);

        VfxPalette sapphirePalette = Palette with
        {
            Core = Palette.Primary.Lerp(Palette.Core, 0.45f),
            Primary = Palette.Secondary,
            Secondary = Palette.DarkAccent
        };

        _sapphireSeal = VfxPrimitives.CreateRuneSeal(1.36f * _scale, sapphirePalette, starPoints: 8, spinSpeed: -1.15f, emission: 2.5f);
        _sapphireSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        VfxPrimitives.SetShaderParam(_sapphireSeal, "progress", 0.0f);
        AddChild(_sapphireSeal);

        _frostMark = VfxPrimitives.CreateGroundMark(1.58f * _scale, sapphirePalette, patternType: 1, emission: 1.9f);
        _frostMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "progress", 0.0f);
        VfxPrimitives.SetShaderParam(_frostMark, "fade", 1.0f);
        AddChild(_frostMark);

        ArrayMesh pillarMesh = VfxPrimitives.CreateCrystalSpikeMesh(
            radius: 0.23f * _scale,
            height: 2.25f * _scale,
            sides: 6);

        Vector3 cathedralApex = Context.TargetPos + Vector3.Up * (4.1f * _scale);

        for (int i = 0; i < PillarCount; i++)
        {
            float angle = (i / (float)PillarCount) * Mathf.Tau + (VfxKit.Hash(i, 13, 5) - 0.5f) * 0.10f;
            float ringR = (1.02f + 0.08f * VfxKit.Hash(i, 29, 7)) * _scale;
            Vector3 basePos = Context.TargetPos + new Vector3(
                Mathf.Cos(angle) * ringR,
                -0.18f * _scale,
                Mathf.Sin(angle) * ringR);

            _pillarBases[i] = basePos;
            _pillarDirs[i] = (cathedralApex - basePos).Normalized();
            _pillarWidthScales[i] = 0.88f + 0.24f * VfxKit.Hash(i, 43, 11);
            _pillarHeightScales[i] = Mathf.Lerp(0.72f, 1.28f, VfxKit.Hash(i, 61, 17));
            _pillarRolls[i] = angle + Mathf.Pi / 6.0f;

            VfxPalette pillarPalette = Palette with { Secondary = DeepSapphireSecondary };
            Material mat = VfxPrimitives.CreateCrystalMaterial(pillarPalette, alpha: 0.92f, emission: 0.80f);
            _pillarMaterials[i] = mat;

            MeshInstance3D pillar = new()
            {
                Mesh = pillarMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(pillar);
            _pillars[i] = pillar;
        }

        _frostDome = VfxPrimitives.CreateShieldDome(0.92f * _scale, Palette, hexScale: 9.0f, emission: 1.05f);
        _frostDome.Position = Context.TargetPos + new Vector3(0.0f, 0.88f * _scale, 0.0f);
        _frostDome.Visible = false;
        VfxPrimitives.SetShaderParam(_frostDome, "alpha_scale", 0.0f);
        AddChild(_frostDome);

        _impactRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.60f * _scale, Palette, emission: 3.1f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.065f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _fractureRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.56f * _scale, Palette, emission: 4.0f);
        _fractureRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _fractureRing.Visible = false;
        AddChild(_fractureRing);

        _risingMist = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.85f,
            speedMin: 0.45f * _scale,
            speedMax: 1.15f * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.58f * _scale,
            startColor: new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, 0.36f),
            endColor: new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.38f, 0.0f),
            direction: Vector3.Up,
            spread: 55.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_risingMist);
        _risingMist.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _risingMist.EmissionRingRadius = 1.08f * _scale;
        _risingMist.EmissionRingInnerRadius = 0.42f * _scale;
        _risingMist.Position = Context.TargetPos + new Vector3(0.0f, 0.14f * _scale, 0.0f);
        _risingMist.Emitting = false;
        AddChild(_risingMist);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 1.2f, range: 6.5f * _scale);
        _dynamicLight.Position = Context.TargetPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.32f, 0.26f, -1.8f);

        CpuParticles3D sealBurst = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.52f,
            speedMin: 1.6f * _scale,
            speedMax: 4.0f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        sealBurst.Position = Context.TargetPos + new Vector3(0.0f, 0.65f * _scale, 0.0f);
        AddChild(sealBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSapphireSeal(t);
        UpdatePillars(t);
        UpdateFrostDome(t);
        UpdateRingsAndFracture(t);
        UpdateMist(t);
        UpdateLight(t);
    }

    private void UpdateSapphireSeal(float t)
    {
        float open = VfxKit.Clamp01(t / 0.32f);
        float pulse = 0.85f + 0.28f * Mathf.Sin(t * 16.0f) * VfxKit.Span(t, 0.05f, 0.75f, 0.12f);
        float fade = 1.0f - VfxKit.SmoothStep(1.52f, Duration, t);

        if (_sapphireSeal is not null)
        {
            _sapphireSeal.Visible = fade > 0.01f;
            float tighten = Mathf.Lerp(1.06f, 0.92f, VfxKit.Clamp01(t / 0.45f));
            _sapphireSeal.Scale = Vector3.One * (VfxKit.EaseOutBack(open) * tighten);
            VfxPrimitives.SetShaderParam(_sapphireSeal, "progress", open * fade);
            VfxPrimitives.SetShaderParam(_sapphireSeal, "emission_strength", 2.5f * pulse * fade);
        }

        if (_frostMark is not null)
        {
            float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.45f));
            _frostMark.Visible = fade > 0.01f;
            VfxPrimitives.SetShaderParam(_frostMark, "progress", spread);
            VfxPrimitives.SetShaderParam(_frostMark, "fade", fade);
        }
    }

    private void UpdatePillars(float t)
    {
        float flashPulse = VfxKit.Bell(t - FractureTime, 0.025f, 0.09f);
        float dissolve = VfxKit.SmoothStep(1.50f, 2.02f, t);

        for (int i = 0; i < PillarCount; i++)
        {
            float start = EruptStartTime + i * 0.020f;
            const float eruptDur = 0.24f;
            MeshInstance3D pillar = _pillars[i];

            if (t < start || dissolve >= 0.995f)
            {
                pillar.Visible = false;
                continue;
            }

            pillar.Visible = true;
            float eruptU = VfxKit.Clamp01((t - start) / eruptDur);
            float hPop = eruptU < 1.0f ? Mathf.Max(0.03f, VfxKit.EaseOutBack(eruptU)) : 1.0f;
            float wPop = Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutCubic(eruptU));

            float fractureExpand = 1.0f + 0.10f * flashPulse;
            Vector3 localScale = new(
                _pillarWidthScales[i] * wPop * fractureExpand,
                _pillarHeightScales[i] * hPop,
                _pillarWidthScales[i] * wPop * fractureExpand);

            pillar.Transform = BuildCrystalTransform(_pillarBases[i], _pillarDirs[i], localScale, _pillarRolls[i]);

            float impactGlint = VfxKit.Bell(t - (start + eruptDur * 0.85f), 0.02f, 0.14f);
            float emission = Mathf.Lerp(0.80f + 1.1f * impactGlint, 4.5f, flashPulse) * (1.0f - dissolve * 0.65f);
            UpdateCrystalShader(_pillarMaterials[i], emission, 0.92f * (1.0f - dissolve * 0.3f), dissolve, flashPulse);
        }
    }

    private void UpdateFrostDome(float t)
    {
        if (_frostDome is null)
        {
            return;
        }

        float dissolve = VfxKit.SmoothStep(1.48f, 1.94f, t);
        if (t < 0.54f || dissolve >= 0.995f)
        {
            _frostDome.Visible = false;
            return;
        }

        _frostDome.Visible = true;
        float openU = VfxKit.Clamp01((t - 0.54f) / 0.24f);
        float openScale = VfxKit.EaseOutBack(openU);
        float flashPulse = VfxKit.Bell(t - FractureTime, 0.025f, 0.09f);
        float breath = 1.0f + 0.025f * Mathf.Sin(t * 9.0f) + 0.08f * flashPulse;

        _frostDome.Scale = Vector3.One * (openScale * breath);
        _frostDome.Rotation = new Vector3(0.0f, t * 0.45f, 0.0f);

        float alpha = 0.84f * VfxKit.Clamp01(openU * 1.4f) * (1.0f - dissolve * 0.4f);
        float emission = Mathf.Lerp(1.05f, 4.0f, flashPulse);
        Color primaryCol = Palette.Primary.Lerp(Colors.White, flashPulse);

        VfxPrimitives.SetShaderParam(_frostDome, "primary_color", primaryCol);
        VfxPrimitives.SetShaderParam(_frostDome, "emission_strength", emission);
        VfxPrimitives.SetShaderParam(_frostDome, "alpha_scale", alpha);
        VfxPrimitives.SetShaderParam(_frostDome, "dissolve", dissolve);
    }

    private void UpdateRingsAndFracture(float t)
    {
        if (t >= FractureTime && !_hasFractured)
        {
            _hasFractured = true;
            SpawnFractureShatter();
        }

        if (_impactRing is not null)
        {
            if (t < ImpactTime)
            {
                _impactRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - ImpactTime) / 0.54f);
                _impactRing.Visible = u < 0.99f;
                float ringScale = Mathf.Lerp(0.4f, 2.95f * _scale, VfxKit.EaseOutCubic(u));
                _impactRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                FadeShockRing(_impactRing, Palette.Primary, 3.1f, 1.0f - VfxKit.EaseOutQuad(u));
            }
        }

        if (_fractureRing is not null)
        {
            if (t < FractureTime)
            {
                _fractureRing.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - FractureTime) / 0.52f);
                _fractureRing.Visible = u < 0.99f;
                float ringScale = Mathf.Lerp(0.55f, 3.45f * _scale, VfxKit.EaseOutCubic(u));
                _fractureRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
                FadeShockRing(_fractureRing, Palette.Core, 4.0f, 1.0f - VfxKit.EaseOutQuad(u));
            }
        }
    }

    private void SpawnFractureShatter()
    {
        Context.Feel?.Shake(0.22f, 0.20f);

        CpuParticles3D crystalShards = VfxPrimitives.CreateParticleBurst(
            count: 46,
            lifetime: 0.65f,
            speedMin: 2.4f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: Colors.White,
            endColor: Palette.Primary,
            gravity: new Vector3(0.0f, -5.4f, 0.0f),
            spread: 180.0f,
            starSprite: true,
            additive: true);
        crystalShards.Position = Context.TargetPos + new Vector3(0.0f, 0.95f * _scale, 0.0f);
        AddChild(crystalShards);

        CpuParticles3D frostCloud = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 0.68f,
            speedMin: 1.2f * _scale,
            speedMax: 2.8f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.68f * _scale,
            startColor: new Color(Palette.Core.R, Palette.Core.G, Palette.Core.B, 0.42f),
            endColor: new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, 0.0f),
            gravity: new Vector3(0.0f, 0.3f, 0.0f),
            spread: 160.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(frostCloud);
        frostCloud.Position = Context.TargetPos + new Vector3(0.0f, 0.72f * _scale, 0.0f);
        AddChild(frostCloud);
    }

    private void UpdateMist(float t)
    {
        if (_risingMist is not null)
        {
            _risingMist.Emitting = t >= 0.04f && t <= 1.48f;
        }
    }

    private void UpdateLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float charge = Mathf.Lerp(0.8f, 2.2f, VfxKit.Clamp01(t / 0.45f));
        float sealSpike = 3.2f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.25f);
        float fractureSpike = 5.2f * VfxKit.Bell(t - FractureTime, 0.03f, 0.26f);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.60f, Duration, t);

        _dynamicLight.LightEnergy = (charge + sealSpike + fractureSpike) * fadeOut;
    }

    private void UpdateCrystalShader(Material mat, float emission, float alpha, float dissolve, float flash)
    {
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("base_color", DeepSapphireSecondary.Lerp(Colors.White, flash * 0.85f));
            sm.SetShaderParameter("rim_color", Palette.Primary.Lerp(Colors.White, flash));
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
