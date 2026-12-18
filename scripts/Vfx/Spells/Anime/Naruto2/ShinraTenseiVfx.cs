using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Pain's Shinra Tensei (Almighty Push) VFX:
/// contracts inward air-pressure distortion rings around a tiny blinding white pinpoint core above the caster,
/// then unleashes an overwhelming 360-degree gravitational repulsion dome and 4 concentric air-pressure
/// shockwave rings (with positive repulsive FOV punch), flinging 12 tumbling earth/stone boulders outward
/// across a massive cracked crater and billowing dust wave before dissipating cleanly.
/// </summary>
[VfxSpell("shinra_tensei")]
public partial class ShinraTenseiVfx : VfxBaseEffect
{
    private const int ContractRingCount = 3;
    private const int PressureRingCount = 4;
    private const int RubbleCount = 12;

    private static readonly VfxPalette GravitySilverPalette = new(
        Core: new Color(0.98f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.68f, 0.92f, 1.00f, 1.0f),
        Secondary: new Color(0.32f, 0.62f, 0.94f, 1.0f),
        DarkAccent: new Color(0.08f, 0.14f, 0.24f, 1.0f),
        LightColor: new Color(0.84f, 0.96f, 1.00f, 1.0f));

    private static readonly VfxPalette PinpointWhitePalette = new(
        Core: new Color(1.00f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.86f, 0.96f, 1.00f, 1.0f),
        Secondary: new Color(0.45f, 0.80f, 1.00f, 1.0f),
        DarkAccent: new Color(0.10f, 0.16f, 0.28f, 1.0f),
        LightColor: new Color(0.95f, 0.99f, 1.00f, 1.0f));

    private static readonly VfxPalette EarthRubblePalette = new(
        Core: new Color(0.82f, 0.72f, 0.58f, 1.0f),
        Primary: new Color(0.50f, 0.40f, 0.30f, 1.0f),
        Secondary: new Color(0.24f, 0.19f, 0.14f, 1.0f),
        DarkAccent: new Color(0.10f, 0.08f, 0.06f, 1.0f),
        LightColor: new Color(0.86f, 0.90f, 0.95f, 1.0f));

    private sealed class RubbleSpec
    {
        public required MeshInstance3D Mesh { get; init; }
        public required Vector3 StartPos { get; init; }
        public required Vector3 LandPos { get; init; }
        public required float ArcHeight { get; init; }
        public required float LaunchTime { get; init; }
        public required float LandTime { get; init; }
        public required Vector3 SpinAxis { get; init; }
        public required float SpinSpeed { get; init; }
    }

    private readonly MeshInstance3D[] _contractRings = new MeshInstance3D[ContractRingCount];
    private readonly Basis[] _contractRotations = new Basis[ContractRingCount];
    private readonly MeshInstance3D[] _pressureRings = new MeshInstance3D[PressureRingCount];
    private readonly Basis[] _pressureRotations = new Basis[PressureRingCount];
    private readonly RubbleSpec[] _rubble = new RubbleSpec[RubbleCount];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private float _scale;
    private Vector3 _originCenter;

    private MeshInstance3D? _pinpointCore;
    private MeshInstance3D? _repulsionDome;
    private MeshInstance3D? _craterMark;
    private CpuParticles3D? _dustStorm;
    private OmniLight3D? _pushLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.35f;
        ImpactTime = 0.72f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _originCenter = Context.CasterPos + Vector3.Up * (1.1f * _scale);

        SetupImplosionPhase();
        SetupRepulsionDomesAndCrater();
        SetupRubbleAndParticles();
    }

    protected override void OnImpactBeat()
    {
        // Massive repulsive Almighty Push FOV punch + camera shake
        Context.Feel?.Impact(0.60f, 0.45f, 3.8f);

        // Billowing 360-degree dust wave (mix-blended for dense earthen smoke look)
        CpuParticles3D dustWave = VfxPrimitives.CreateParticleBurst(
            count: 64,
            lifetime: 1.05f,
            speedMin: 3.4f * _scale,
            speedMax: 7.8f * _scale,
            scaleMin: 0.36f * _scale,
            scaleMax: 0.85f * _scale,
            startColor: new Color(0.76f, 0.70f, 0.62f, 0.82f),
            endColor: new Color(0.42f, 0.38f, 0.34f, 0.0f),
            gravity: new Vector3(0.0f, 0.65f, 0.0f),
            spread: 180.0f,
            starSprite: false,
            additive: false);
        dustWave.Position = Context.CasterPos + Vector3.Up * (0.35f * _scale);
        AddChild(dustWave);

        // Blinding silver-cyan gravitational shock sparks
        CpuParticles3D gravitySparks = VfxPrimitives.CreateParticleBurst(
            count: 68,
            lifetime: 0.72f,
            speedMin: 4.5f * _scale,
            speedMax: 10.5f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.24f * _scale,
            startColor: PinpointWhitePalette.Core,
            endColor: GravitySilverPalette.Primary,
            gravity: new Vector3(0.0f, -1.5f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        gravitySparks.Position = _originCenter;
        AddChild(gravitySparks);

        // Secondary bursts on affected AoE points
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.CasterPos) < 0.04f)
            {
                continue;
            }

            CpuParticles3D tileDust = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.70f,
                speedMin: 1.5f * _scale,
                speedMax: 3.8f * _scale,
                scaleMin: 0.14f * _scale,
                scaleMax: 0.32f * _scale,
                startColor: GravitySilverPalette.Core,
                endColor: GravitySilverPalette.Secondary,
                gravity: new Vector3(0.0f, 0.8f, 0.0f),
                spread: 140.0f,
                starSprite: false,
                additive: true);
            tileDust.Position = points[i] + Vector3.Up * (0.25f * _scale);
            AddChild(tileDust);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateImplosionPhase(t);
        UpdateRepulsionDomesAndCrater(t);
        UpdateRubbleAndParticles(t);
    }

    private void SetupImplosionPhase()
    {
        _pinpointCore = VfxPrimitives.CreateEnergySphere(0.32f * _scale, PinpointWhitePalette, emission: 4.8f, displaceAmp: 0.03f * _scale);
        _pinpointCore.Position = _originCenter;
        AddChild(_pinpointCore);

        for (int i = 0; i < ContractRingCount; i++)
        {
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.75f * _scale, 0.96f * _scale, GravitySilverPalette, emission: 3.2f);
            ring.Position = _originCenter;
            AddChild(ring);
            _contractRings[i] = ring;

            _contractRotations[i] = Basis.Identity
                .Rotated(Vector3.Right, (i - 1) * 0.42f)
                .Rotated(Vector3.Forward, (i % 2 == 0 ? 1.0f : -1.0f) * 0.32f);
        }
    }

    private void SetupRepulsionDomesAndCrater()
    {
        // Crisp translucent high-Fresnel air-distortion repulsion hemisphere (unit radius scaled up to 4.6f)
        _repulsionDome = VfxPrimitives.CreateShieldDome(1.0f, GravitySilverPalette, hexScale: 22.0f, emission: 1.15f);
        _repulsionDome.Position = Context.CasterPos + Vector3.Up * (0.05f * _scale);
        _repulsionDome.Visible = false;
        VfxPrimitives.SetShaderParam(_repulsionDome, "fresnel_power", 4.8f);
        VfxPrimitives.SetShaderParam(_repulsionDome, "alpha_scale", 0.34f);
        AddChild(_repulsionDome);

        // 4 concentric air-pressure ShockRing domes/rings swelling rapidly from 0.4 -> 4.6f
        for (int i = 0; i < PressureRingCount; i++)
        {
            VfxPalette pal = (i == 0) ? PinpointWhitePalette : GravitySilverPalette;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.58f, 1.00f, pal, emission: 3.6f - i * 0.25f);
            ring.Position = _originCenter;
            ring.Visible = false;
            AddChild(ring);
            _pressureRings[i] = ring;

            _pressureRotations[i] = (i == 0)
                ? Basis.Identity
                : Basis.Identity.Rotated(Vector3.Right, (i - 1.5f) * 0.16f).Rotated(Vector3.Forward, ((i % 2 == 0) ? 1.0f : -1.0f) * 0.14f);
        }

        // Massive cracked crater around CasterPos (radius 3.5f)
        _craterMark = VfxPrimitives.CreateGroundMark(3.5f * _scale, EarthRubblePalette, patternType: 2, emission: 2.1f);
        _craterMark.Position = Context.CasterPos + new Vector3(0.0f, 0.045f, 0.0f);
        _craterMark.Visible = false;
        AddChild(_craterMark);

        _aoeRings.Clear();
        IReadOnlyList<Vector3> points = GetImpactPoints();
        int cap = Mathf.Min(points.Count, 12);
        for (int i = 0; i < cap; i++)
        {
            if (points[i].DistanceSquaredTo(Context.CasterPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D aoeRing = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.44f * _scale, GravitySilverPalette, emission: 2.6f);
            aoeRing.Position = points[i] + new Vector3(0.0f, 0.06f, 0.0f);
            aoeRing.Visible = false;
            AddChild(aoeRing);
            _aoeRings.Add(aoeRing);
        }
    }

    private void SetupRubbleAndParticles()
    {
        for (int i = 0; i < RubbleCount; i++)
        {
            float sizeMul = Mathf.Lerp(0.75f, 1.38f, VfxKit.Hash(i, 19, 7));
            ArrayMesh rockMesh = VfxPrimitives.CreateRockMesh(0.26f * _scale * sizeMul, seed: 701 + i * 31);
            Material rockMat = VfxPrimitives.CreateCrystalMaterial(EarthRubblePalette, alpha: 0.96f, emission: 0.35f);

            MeshInstance3D mesh = new()
            {
                Mesh = rockMesh,
                MaterialOverride = rockMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(mesh);

            float angle = (i / (float)RubbleCount) * Mathf.Tau + (VfxKit.Hash(i, 31, 11) - 0.5f) * 0.28f;
            float innerR = Mathf.Lerp(1.4f, 1.75f, VfxKit.Hash(i, 41, 3)) * _scale;
            float outerR = Mathf.Lerp(3.3f, 5.1f, VfxKit.Hash(i, 53, 5)) * _scale;

            Vector3 axis = new Vector3(
                VfxKit.Hash(i, 61, 1) - 0.5f,
                VfxKit.Hash(i, 67, 3) - 0.5f,
                VfxKit.Hash(i, 71, 5) - 0.5f);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Right;
            }

            _rubble[i] = new RubbleSpec
            {
                Mesh = mesh,
                StartPos = Context.CasterPos + new Vector3(Mathf.Cos(angle) * innerR, 0.18f * _scale, Mathf.Sin(angle) * innerR),
                LandPos = Context.CasterPos + new Vector3(Mathf.Cos(angle) * outerR, 0.10f * _scale, Mathf.Sin(angle) * outerR),
                ArcHeight = Mathf.Lerp(1.35f, 2.85f, VfxKit.Hash(i, 79, 9)) * _scale,
                LaunchTime = 0.48f,
                LandTime = 0.48f + Mathf.Lerp(0.72f, 0.96f, VfxKit.Hash(i, 89, 13)),
                SpinAxis = axis.Normalized(),
                SpinSpeed = Mathf.Lerp(7.0f, 14.5f, VfxKit.Hash(i, 97, 17))
            };
        }

        _dustStorm = VfxPrimitives.CreateContinuousParticles(
            count: 36,
            lifetime: 0.95f,
            speedMin: 1.8f * _scale,
            speedMax: 4.4f * _scale,
            scaleMin: 0.25f * _scale,
            scaleMax: 0.60f * _scale,
            startColor: new Color(0.70f, 0.64f, 0.56f, 0.58f),
            endColor: new Color(0.45f, 0.41f, 0.36f, 0.0f),
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            direction: Vector3.Up,
            spread: 85.0f,
            starSprite: false,
            additive: false);
        _dustStorm.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _dustStorm.EmissionRingRadius = 3.2f * _scale;
        _dustStorm.EmissionRingInnerRadius = 0.9f * _scale;
        _dustStorm.Position = Context.CasterPos + Vector3.Up * (0.20f * _scale);
        _dustStorm.Emitting = false;
        AddChild(_dustStorm);

        _pushLight = VfxPrimitives.CreateDynamicLight(GravitySilverPalette.LightColor, energy: 0.0f, range: 14.0f * _scale);
        _pushLight.Position = _originCenter;
        AddChild(_pushLight);
    }

    private void UpdateImplosionPhase(float t)
    {
        if (_pinpointCore is not null)
        {
            if (t <= 0.52f)
            {
                float u = VfxKit.Clamp01(t / 0.52f);
                float condense = Mathf.Lerp(0.85f, 0.22f, VfxKit.EaseInCubic(u));
                _pinpointCore.Visible = true;
                _pinpointCore.Scale = Vector3.One * condense;
                VfxPrimitives.SetShaderParam(_pinpointCore, "alpha_scale", 0.95f);
                VfxPrimitives.SetShaderParam(_pinpointCore, "emission_strength", Mathf.Lerp(2.4f, 6.5f, u));
            }
            else if (t < 0.56f)
            {
                float flashU = VfxKit.Clamp01((t - 0.52f) / 0.04f);
                _pinpointCore.Visible = true;
                _pinpointCore.Scale = Vector3.One * Mathf.Lerp(0.22f, 1.15f, flashU);
                VfxPrimitives.SetShaderParam(_pinpointCore, "alpha_scale", 1.0f - flashU);
            }
            else
            {
                _pinpointCore.Visible = false;
            }
        }

        // 3 air-pressure distortion rings contract tightly inward during 0.0 -> 0.52s
        for (int i = 0; i < ContractRingCount; i++)
        {
            MeshInstance3D ring = _contractRings[i];
            float start = i * 0.07f;
            float end = 0.52f;
            if (t < start || t > end)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseInCubic(VfxKit.Clamp01((t - start) / (end - start)));
            float s = Mathf.Lerp(2.55f, 0.14f, u);
            float alpha = VfxKit.Span(t, start, end, 0.08f);
            ring.Visible = true;
            ring.Basis = _contractRotations[i].Rotated(Vector3.Up, t * (2.6f + i * 0.8f)).Scaled(Vector3.One * s);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(GravitySilverPalette.Primary.R, GravitySilverPalette.Primary.G, GravitySilverPalette.Primary.B, alpha);
                mat.EmissionEnergyMultiplier = 3.2f * alpha;
            }
        }
    }

    private void UpdateRepulsionDomesAndCrater(float t)
    {
        // Repulsion dome swells rapidly 0.52s -> 1.50s from 0.4 -> 4.6f
        if (_repulsionDome is not null)
        {
            if (t < 0.52f || t > 1.75f)
            {
                _repulsionDome.Visible = false;
            }
            else
            {
                float u = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.52f) / 0.82f));
                float fade = 1.0f - VfxKit.SmoothStep(1.05f, 1.75f, t);
                float domeRadius = Mathf.Lerp(0.4f, 4.6f, u) * _scale;

                // Squash Y slightly (0.72x) so it hugs the ground as a monumental repulsion hemisphere
                Vector3 domeScale = new(domeRadius, domeRadius * 0.72f, domeRadius);

                _repulsionDome.Visible = fade > 0.01f;
                _repulsionDome.Scale = domeScale;
                VfxPrimitives.SetShaderParam(_repulsionDome, "alpha_scale", 0.34f * fade);
                VfxPrimitives.SetShaderParam(_repulsionDome, "dissolve", (1.0f - fade) * 0.85f);
            }
        }

        // 4 concentric air-pressure ShockRing domes expanding from 0.4 -> 4.6f
        for (int i = 0; i < PressureRingCount; i++)
        {
            MeshInstance3D ring = _pressureRings[i];
            float rStart = 0.54f + i * 0.075f;
            float rDur = 0.92f + i * 0.08f;
            float rAge = t - rStart;

            if (rAge < 0.0f || rAge > rDur)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(rAge / rDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.36f, 1.0f, rAge / rDur);
            float radius = Mathf.Lerp(0.4f, 4.6f + i * 0.25f, u) * _scale;

            ring.Visible = true;
            ring.Position = Context.CasterPos + Vector3.Up * (Mathf.Lerp(0.95f, 0.28f + i * 0.22f, u) * _scale);
            ring.Basis = _pressureRotations[i].Scaled(Vector3.One * radius);
            if (ring.MaterialOverride is StandardMaterial3D mat)
            {
                Color c = (i == 0) ? PinpointWhitePalette.Core : GravitySilverPalette.Primary;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, fade);
                mat.EmissionEnergyMultiplier = (3.6f - i * 0.25f) * fade;
            }
        }

        // Massive crater cracks
        if (_craterMark is not null)
        {
            if (t < 0.64f)
            {
                _craterMark.Visible = false;
            }
            else
            {
                float cIn = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.64f) / 0.22f));
                float cFade = 1.0f - VfxKit.SmoothStep(1.65f, 2.30f, t);
                _craterMark.Visible = cFade > 0.01f;
                _craterMark.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.0f, cIn);
                VfxPrimitives.SetShaderParam(_craterMark, "progress", cIn);
                VfxPrimitives.SetShaderParam(_craterMark, "fade", cFade);
            }
        }

        // Secondary AoE rings
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            float aStart = ImpactTime + (i % 3) * 0.05f;
            float aAge = t - aStart;
            float aDur = 0.58f;
            MeshInstance3D aRing = _aoeRings[i];
            if (aAge < 0.0f || aAge > aDur)
            {
                aRing.Visible = false;
                continue;
            }

            float u = VfxKit.EaseOutCubic(aAge / aDur);
            float fade = 1.0f - VfxKit.SmoothStep(0.32f, 1.0f, aAge / aDur);
            aRing.Visible = true;
            aRing.Scale = Vector3.One * Mathf.Lerp(0.35f, 2.15f, u);
            if (aRing.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = new Color(GravitySilverPalette.Primary.R, GravitySilverPalette.Primary.G, GravitySilverPalette.Primary.B, fade);
                mat.EmissionEnergyMultiplier = 2.6f * fade;
            }
        }
    }

    private void UpdateRubbleAndParticles(float t)
    {
        for (int i = 0; i < RubbleCount; i++)
        {
            RubbleSpec rock = _rubble[i];
            if (t < rock.LaunchTime || t > 2.28f)
            {
                rock.Mesh.Visible = false;
                continue;
            }

            rock.Mesh.Visible = true;
            float flightDur = Mathf.Max(0.1f, rock.LandTime - rock.LaunchTime);
            float flightU = VfxKit.Clamp01((t - rock.LaunchTime) / flightDur);
            Vector3 pos = VfxKit.ArcPoint(rock.StartPos, rock.LandPos, rock.ArcHeight, flightU);
            float spinAngle = (t - rock.LaunchTime) * rock.SpinSpeed * (1.0f - 0.55f * flightU);

            float fade = 1.0f - VfxKit.SmoothStep(1.65f, 2.25f, t);
            rock.Mesh.Position = pos;
            rock.Mesh.Basis = new Basis(rock.SpinAxis, spinAngle);
            rock.Mesh.Scale = Vector3.One * Mathf.Lerp(0.25f, 1.0f, fade);

            if (rock.Mesh.MaterialOverride is ShaderMaterial sm)
            {
                sm.SetShaderParameter("alpha_val", 0.96f * fade);
                sm.SetShaderParameter("dissolve", (1.0f - fade) * 0.9f);
            }
        }

        if (_dustStorm is not null)
        {
            _dustStorm.Emitting = t >= 0.68f && t <= 1.72f;
        }

        if (_pushLight is not null)
        {
            if (t < 0.52f)
            {
                _pushLight.LightEnergy = 1.8f * VfxKit.Clamp01(t / 0.45f);
            }
            else
            {
                _pushLight.LightEnergy = Mathf.Min(2.6f, 2.6f * VfxKit.Bell(t - 0.52f, 0.14f, 0.42f));
            }
        }
    }
}
