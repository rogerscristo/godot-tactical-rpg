using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Hunter x Hunter — Hisoka Morow's <i>Bungee Gum (Properties of Both Rubber and Gum!)</i> VFX.
/// Phase 1 (0.0-0.45s): Vibrant bubblegum-pink/magenta Nen sparks flash at the caster with
/// rotating pink diamond star-sparks.
/// Phase 2 (0.45-1.45s): 3 glowing elastic bubblegum-pink tether ribbons snap from the caster
/// onto the target and nearby impact points with sinusoidal rubber bounce, stretch taut glowing
/// brighter magenta-white, then snap violently at 0.92s — slamming targets with bouncing
/// magenta-pink shock rings, floating glowing diamond prisms, and pink star-spark bursts.
/// Phase 3 (1.45-2.15s): Elastic ribbons recoil back and dissolve into shimmering pink stardust.
/// </summary>
[VfxSpell("bungee_gum_star")]
public partial class BungeeGumStarVfx : VfxBaseEffect
{
    private const int TetherCount = 3;
    private const int TetherSamples = 18;
    private const int CasterDiamondCount = 4;
    private const int ImpactDiamondCount = 9;

    private const float AttachStartTime = 0.45f;
    private const float RecoilStartTime = 1.45f;

    private static ImageTexture? _cardTexture;

    private static readonly VfxPalette BubblegumPalette = new(
        Core: new Color(1.00f, 0.65f, 0.88f, 1.0f),
        Primary: new Color(1.00f, 0.08f, 0.52f, 1.0f),
        Secondary: new Color(0.55f, 0.02f, 0.35f, 1.0f),
        DarkAccent: new Color(0.24f, 0.02f, 0.16f, 1.0f),
        LightColor: new Color(1.00f, 0.28f, 0.64f, 1.0f));

    private static readonly VfxPalette ElasticSnapPalette = new(
        Core: new Color(1.00f, 0.72f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.12f, 0.56f, 1.0f),
        Secondary: new Color(0.60f, 0.02f, 0.38f, 1.0f),
        DarkAccent: new Color(0.22f, 0.04f, 0.18f, 1.0f),
        LightColor: new Color(1.00f, 0.36f, 0.72f, 1.0f));

    private readonly struct DiamondPrism
    {
        public readonly MeshInstance3D Node;
        public readonly Vector3 StartOffset;
        public readonly Vector3 EndOffset;
        public readonly float OrbitAngle;
        public readonly float OrbitRadius;
        public readonly float Height;
        public readonly float SpinRate;

        public DiamondPrism(
            MeshInstance3D node,
            Vector3 startOffset,
            Vector3 endOffset,
            float orbitAngle,
            float orbitRadius,
            float height,
            float spinRate)
        {
            Node = node;
            StartOffset = startOffset;
            EndOffset = endOffset;
            OrbitAngle = orbitAngle;
            OrbitRadius = orbitRadius;
            Height = height;
            SpinRate = spinRate;
        }
    }

    private readonly Vector3[] _tetherBuffer = new Vector3[TetherSamples];
    private readonly Vector3[] _tetherTargets = new Vector3[TetherCount];
    private readonly MeshInstance3D[] _tetherRibbons = new MeshInstance3D[TetherCount];
    private readonly MeshInstance3D[] _gumAnchors = new MeshInstance3D[TetherCount];
    private readonly MeshInstance3D[] _bounceRings = new MeshInstance3D[TetherCount];
    private readonly StandardMaterial3D[] _bounceRingMats = new StandardMaterial3D[TetherCount];
    private readonly List<MeshInstance3D> _casterDiamonds = new();
    private readonly List<DiamondPrism> _impactDiamonds = new();

    private float _scale;
    private Vector3 _casterGumPos;
    private Vector3 _forward;
    private Vector3 _perp;

    private MeshInstance3D? _casterFlashSphere;
    private MeshInstance3D? _casterRing;
    private StandardMaterial3D? _casterRingMat;
    private CpuParticles3D? _casterStarSparks;
    private CpuParticles3D? _pinkStardust;
    private OmniLight3D? _gumLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.15f;
        ImpactTime = 0.92f;

        _scale = Mathf.Max(0.45f, Context.Scale);
        _casterGumPos = Context.CasterPos + Vector3.Up * (0.95f * _scale);

        Vector3 flatDelta = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        float dist = flatDelta.Length();
        _forward = dist > 1e-4f ? flatDelta / dist : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _casterDiamonds.Clear();
        _impactDiamonds.Clear();

        ResolveThreeTetherTargets();
        SetupPhase1CasterNen();
        SetupPhase2ElasticTethersAndDiamonds();
        SetupPhase3StardustAndLight();
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.36f, 0.28f, -2.0f);

        for (int i = 0; i < TetherCount; i++)
        {
            CpuParticles3D snapStars = VfxPrimitives.CreateParticleBurst(
                count: i == 0 ? 36 : 20,
                lifetime: 0.62f,
                speedMin: 2.0f * _scale,
                speedMax: 5.6f * _scale,
                scaleMin: 0.08f * _scale,
                scaleMax: 0.20f * _scale,
                startColor: ElasticSnapPalette.Core,
                endColor: BubblegumPalette.Primary,
                gravity: new Vector3(0.0f, -2.2f, 0.0f),
                spread: 170.0f,
                starSprite: true,
                additive: true);
            snapStars.Position = _tetherTargets[i];
            AddChild(snapStars);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdatePhase1CasterNen(t);
        UpdatePhase2ElasticTethers(t);
        UpdateBounceRingsAndImpactDiamonds(t);
        UpdatePhase3StardustAndLight(t);
    }

    private void ResolveThreeTetherTargets()
    {
        Vector3 lift = Vector3.Up * (0.85f * _scale);
        IReadOnlyList<Vector3> affected = GetImpactPoints();

        List<Vector3> distinct = new(TetherCount) { Context.TargetPos };
        for (int i = 0; i < affected.Count && distinct.Count < TetherCount; i++)
        {
            Vector3 cand = affected[i];
            bool dup = false;
            for (int j = 0; j < distinct.Count; j++)
            {
                if (distinct[j].DistanceSquaredTo(cand) < 0.04f)
                {
                    dup = true;
                    break;
                }
            }

            if (!dup)
            {
                distinct.Add(cand);
            }
        }

        _tetherTargets[0] = distinct[0] + lift;
        _tetherTargets[1] = distinct.Count > 1
            ? distinct[1] + lift
            : Context.TargetPos + _perp * (0.55f * _scale) + Vector3.Up * (1.15f * _scale);
        _tetherTargets[2] = distinct.Count > 2
            ? distinct[2] + lift
            : Context.TargetPos - _perp * (0.55f * _scale) + Vector3.Up * (0.62f * _scale);
    }

    private void SetupPhase1CasterNen()
    {
        _casterFlashSphere = VfxPrimitives.CreateEnergySphere(0.36f * _scale, BubblegumPalette, emission: 2.4f, displaceAmp: 0.09f);
        _casterFlashSphere.Position = _casterGumPos;
        AddChild(_casterFlashSphere);

        _casterRing = VfxPrimitives.CreateShockRing(0.40f * _scale, 0.66f * _scale, BubblegumPalette, emission: 2.2f);
        _casterRing.Position = Context.CasterPos + new Vector3(0.0f, 0.07f, 0.0f);
        AddChild(_casterRing);
        _casterRingMat = _casterRing.MaterialOverride as StandardMaterial3D
            ?? VfxPrimitives.CreateEmissiveMaterial(BubblegumPalette.Primary, 2.2f);
        _casterRing.MaterialOverride = _casterRingMat;

        // Orbiting 0.32m x 0.46m glowing Hisoka playing-card quads
        QuadMesh cardMesh = new() { Size = new Vector2(0.32f * _scale, 0.46f * _scale) };
        Material cardMat = CreatePlayingCardMaterial(emission: 2.3f);
        for (int i = 0; i < CasterDiamondCount; i++)
        {
            MeshInstance3D d = new()
            {
                Mesh = cardMesh,
                MaterialOverride = cardMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(d);
            _casterDiamonds.Add(d);
        }

        _casterStarSparks = VfxPrimitives.CreateContinuousParticles(
            count: 28,
            lifetime: 0.45f,
            speedMin: 0.8f * _scale,
            speedMax: 2.4f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ElasticSnapPalette.Core,
            endColor: BubblegumPalette.Primary,
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            direction: Vector3.Up,
            spread: 135.0f,
            starSprite: true,
            additive: true);
        _casterStarSparks.Position = _casterGumPos;
        _casterStarSparks.Emitting = true;
        AddChild(_casterStarSparks);
    }

    private void SetupPhase2ElasticTethersAndDiamonds()
    {
        for (int i = 0; i < TetherCount; i++)
        {
            VfxPalette pal = (i == 0) ? ElasticSnapPalette : BubblegumPalette;
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(pal, emission: 2.4f, jitterAmp: 0.02f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.34f);
            VfxPrimitives.SetShaderParam(ribbon, "fade_ends", 0.03f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _tetherRibbons[i] = ribbon;

            MeshInstance3D anchor = VfxPrimitives.CreateEnergySphere(0.18f * _scale, ElasticSnapPalette, emission: 2.4f, displaceAmp: 0.05f);
            anchor.Position = _tetherTargets[i];
            anchor.Visible = false;
            AddChild(anchor);
            _gumAnchors[i] = anchor;

            Vector3 groundPt = new(_tetherTargets[i].X, Context.TargetPos.Y + 0.07f, _tetherTargets[i].Z);
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.62f * _scale, pal, emission: 2.3f);
            ring.Position = groundPt;
            ring.Visible = false;
            AddChild(ring);
            StandardMaterial3D ringMat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(pal.Primary, 2.3f);
            ring.MaterialOverride = ringMat;
            _bounceRings[i] = ring;
            _bounceRingMats[i] = ringMat;
        }

        // Floating 0.32m x 0.46m glowing Hisoka playing-card quads
        QuadMesh cardMesh = new() { Size = new Vector2(0.32f * _scale, 0.46f * _scale) };
        Material cardMat = CreatePlayingCardMaterial(emission: 2.4f);
        for (int i = 0; i < ImpactDiamondCount; i++)
        {
            float angle = (i / (float)ImpactDiamondCount) * Mathf.Tau + (VfxKit.Hash(i, 13, 29) - 0.5f) * 0.3f;
            float r = Mathf.Lerp(0.75f, 1.85f, VfxKit.Hash(i, 37, 53)) * _scale;
            float h = Mathf.Lerp(0.45f, 1.65f, VfxKit.Hash(i, 61, 79)) * _scale;
            float spin = Mathf.Lerp(3.5f, 7.5f, VfxKit.Hash(i, 83, 97)) * (i % 2 == 0 ? 1.0f : -1.0f);

            MeshInstance3D node = new()
            {
                Mesh = cardMesh,
                MaterialOverride = cardMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(node);

            Vector3 startOff = Vector3.Up * (0.65f * _scale);
            Vector3 endOff = new(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r);
            _impactDiamonds.Add(new DiamondPrism(node, startOff, endOff, angle, r, h, spin));
        }
    }

    private void SetupPhase3StardustAndLight()
    {
        _pinkStardust = VfxPrimitives.CreateContinuousParticles(
            count: 36,
            lifetime: 0.75f,
            speedMin: 0.55f * _scale,
            speedMax: 1.85f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: ElasticSnapPalette.Core,
            endColor: BubblegumPalette.Secondary,
            gravity: new Vector3(0.0f, 0.7f, 0.0f),
            direction: Vector3.Up,
            spread: 155.0f,
            starSprite: true,
            additive: true);
        _pinkStardust.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        _pinkStardust.EmissionRingRadius = 1.55f * _scale;
        _pinkStardust.EmissionRingInnerRadius = 0.25f * _scale;
        _pinkStardust.Position = Context.TargetPos + Vector3.Up * (0.75f * _scale);
        _pinkStardust.Emitting = false;
        AddChild(_pinkStardust);

        _gumLight = VfxPrimitives.CreateDynamicLight(BubblegumPalette.LightColor, energy: 1.6f, range: 9.5f * _scale);
        _gumLight.Position = _casterGumPos;
        AddChild(_gumLight);
    }

    private void UpdatePhase1CasterNen(float t)
    {
        float casterFade = 1.0f - VfxKit.SmoothStep(0.38f, 0.62f, t);
        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.20f));

        if (_casterFlashSphere is not null)
        {
            _casterFlashSphere.Visible = casterFade > 0.01f;
            float pulse = 1.0f + 0.14f * Mathf.Sin(t * 22.0f);
            _casterFlashSphere.Scale = Vector3.One * (open * pulse);
            VfxPrimitives.SetShaderParam(_casterFlashSphere, "alpha_scale", casterFade * 0.92f);
            VfxPrimitives.SetShaderParam(_casterFlashSphere, "emission_strength", 2.4f * casterFade);
        }

        if (_casterRing is not null && _casterRingMat is not null)
        {
            _casterRing.Visible = casterFade > 0.01f;
            float s = open * (0.85f + 0.25f * Mathf.Sin(t * 14.0f));
            _casterRing.Scale = new Vector3(s, 1.0f, s);
            _casterRingMat.AlbedoColor = new Color(BubblegumPalette.Primary.R, BubblegumPalette.Primary.G, BubblegumPalette.Primary.B, casterFade);
            _casterRingMat.EmissionEnergyMultiplier = 2.2f * casterFade;
        }

        for (int i = 0; i < _casterDiamonds.Count; i++)
        {
            MeshInstance3D d = _casterDiamonds[i];
            if (casterFade <= 0.01f)
            {
                d.Visible = false;
                continue;
            }

            d.Visible = true;
            float a = i * (Mathf.Tau / CasterDiamondCount) + t * 5.2f;
            float r = (0.58f + 0.12f * Mathf.Sin(t * 10.0f + i)) * _scale;
            d.Position = _casterGumPos + new Vector3(Mathf.Cos(a) * r, 0.18f * Mathf.Sin(t * 8.0f + i * 1.5f) * _scale, Mathf.Sin(a) * r);
            d.Rotation = new Vector3(0.4f * Mathf.Sin(t * 6.0f + i), a + t * 3.0f, 0.35f);
            d.Scale = Vector3.One * (open * casterFade);
        }

        if (_casterStarSparks is not null)
        {
            _casterStarSparks.Emitting = t < AttachStartTime;
        }
    }

    private void UpdatePhase2ElasticTethers(float t)
    {
        if (t < AttachStartTime)
        {
            for (int i = 0; i < TetherCount; i++)
            {
                _tetherRibbons[i].Visible = false;
                _gumAnchors[i].Visible = false;
            }
            return;
        }

        // 0.45 -> 0.57s: instantaneous elastic snap out
        // 0.57 -> 0.92s: stretch taut glowing brighter magenta-white
        // 0.92 -> 1.45s: violent elastic snap + sinusoidal rubber rebound
        // 1.45 -> 2.02s: recoil back to caster
        float recoilU = VfxKit.Clamp01((t - RecoilStartTime) / 0.52f);
        float recoilFade = 1.0f - VfxKit.SmoothStep(1.75f, 2.05f, t);
        float stretchTaut = VfxKit.SmoothStep(0.62f, ImpactTime, t) * (1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.08f, t));
        float snapAge = Mathf.Max(0.0f, t - ImpactTime);
        float snapTwang = t >= ImpactTime ? Mathf.Exp(-snapAge * 4.5f) * Mathf.Sin(snapAge * 34.0f) : 0.0f;

        for (int i = 0; i < TetherCount; i++)
        {
            MeshInstance3D ribbon = _tetherRibbons[i];
            MeshInstance3D anchor = _gumAnchors[i];

            if (recoilFade <= 0.01f)
            {
                ribbon.Visible = false;
                anchor.Visible = false;
                continue;
            }

            float shootDelay = i * 0.03f;
            float shootU = VfxKit.EaseOutBack(VfxKit.Clamp01((t - (AttachStartTime + shootDelay)) / 0.14f));
            if (shootU <= 0.02f)
            {
                ribbon.Visible = false;
                anchor.Visible = false;
                continue;
            }

            Vector3 targetEnd = _tetherTargets[i];
            Vector3 currentEnd = t < RecoilStartTime
                ? _casterGumPos.Lerp(targetEnd, shootU)
                : targetEnd.Lerp(_casterGumPos, VfxKit.EaseInCubic(recoilU));

            Vector3 span = currentEnd - _casterGumPos;
            if (span.LengthSquared() < 1e-4f)
            {
                ribbon.Visible = false;
                anchor.Visible = false;
                continue;
            }

            Vector3 dir = span.Normalized();
            Vector3 latPerp = VfxKit.HorizontalPerpendicular(dir);
            float sideSign = i == 0 ? 0.0f : (i == 1 ? 1.0f : -1.0f);

            // Elastic sinusoidal bounce (rubber + gum!)
            float shootBounce = (1.0f - stretchTaut) * 0.28f * Mathf.Sin((t - AttachStartTime) * 18.0f + i * 2.1f);
            float recoilWhip = recoilU > 0.0f ? Mathf.Sin(recoilU * Mathf.Pi * 3.0f) * 0.34f * (1.0f - recoilU) : 0.0f;
            float lateralAmp = (shootBounce + snapTwang * 0.42f + recoilWhip) * _scale;
            float verticalBow = (0.16f * (1.0f - stretchTaut) + snapTwang * 0.26f) * _scale;

            ribbon.Visible = true;
            for (int s = 0; s < TetherSamples; s++)
            {
                float frac = s / (float)(TetherSamples - 1);
                float arch = Mathf.Sin(frac * Mathf.Pi);
                float wave = Mathf.Sin(frac * Mathf.Tau * 1.5f + t * 16.0f + i) * lateralAmp * arch;
                float arcOffset = sideSign * 0.14f * _scale * arch * (1.0f - stretchTaut * 0.8f);
                _tetherBuffer[s] = _casterGumPos.Lerp(currentEnd, frac)
                    + latPerp * (wave + arcOffset)
                    + Vector3.Up * (verticalBow * arch);
            }

            // Cap emission to 2.2-2.6f so Bungee Gum stays unmistakably hot-magenta pink
            float baseWidth = Mathf.Lerp(0.18f, 0.11f, stretchTaut) * _scale * recoilFade;
            float snapWidthBoost = 1.0f + 0.55f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.16f);
            float emission = Mathf.Clamp(2.2f + 0.22f * stretchTaut + 0.35f * VfxKit.Bell(t - ImpactTime, 0.02f, 0.22f), 2.2f, 2.6f);

            VfxPrimitives.UpdateRibbon(ribbon, _tetherBuffer, baseWidth * snapWidthBoost, baseWidth * 0.88f * snapWidthBoost);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", recoilFade);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", emission);

            // Gum anchor blob stuck on target
            bool anchored = shootU >= 0.85f && t < RecoilStartTime + 0.20f;
            anchor.Visible = anchored;
            if (anchored)
            {
                float gumScale = 1.0f + 0.45f * Mathf.Abs(snapTwang);
                float anchorFade = 1.0f - VfxKit.SmoothStep(RecoilStartTime, RecoilStartTime + 0.20f, t);
                anchor.Position = currentEnd;
                anchor.Scale = Vector3.One * (gumScale * anchorFade);
                VfxPrimitives.SetShaderParam(anchor, "alpha_scale", anchorFade);
                VfxPrimitives.SetShaderParam(anchor, "emission_strength", emission);
            }
        }
    }

    private void UpdateBounceRingsAndImpactDiamonds(float t)
    {
        if (t < ImpactTime)
        {
            for (int i = 0; i < TetherCount; i++) _bounceRings[i].Visible = false;
            for (int i = 0; i < _impactDiamonds.Count; i++) _impactDiamonds[i].Node.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        const float ringLife = 0.68f;

        // Bouncing magenta-pink shock rings at each tethered target
        for (int i = 0; i < TetherCount; i++)
        {
            float rAge = age - i * 0.04f;
            MeshInstance3D ring = _bounceRings[i];
            StandardMaterial3D mat = _bounceRingMats[i];

            if (rAge <= 0.0f || rAge >= ringLife)
            {
                ring.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01(rAge / ringLife);
            float elasticBounce = 1.0f + 0.22f * Mathf.Exp(-rAge * 5.0f) * Mathf.Sin(rAge * 26.0f);
            float rScale = Mathf.Lerp(0.40f, 2.35f, VfxKit.EaseOutCubic(u)) * elasticBounce;
            float rAlpha = 1.0f - VfxKit.EaseOutQuad(u);

            ring.Visible = rAlpha > 0.01f;
            ring.Scale = new Vector3(rScale, 1.0f, rScale);
            Color c = i == 0 ? ElasticSnapPalette.Core : BubblegumPalette.Primary;
            mat.AlbedoColor = new Color(c.R, c.G, c.B, rAlpha);
            mat.EmissionEnergyMultiplier = 2.3f * rAlpha;
        }

        // Floating glowing diamond prisms bursting and orbiting around TargetPos
        float diamondFade = 1.0f - VfxKit.SmoothStep(1.52f, 2.02f, t);
        float burstU = VfxKit.EaseOutBack(VfxKit.Clamp01(age / 0.28f));

        for (int i = 0; i < _impactDiamonds.Count; i++)
        {
            DiamondPrism d = _impactDiamonds[i];
            if (diamondFade <= 0.01f)
            {
                d.Node.Visible = false;
                continue;
            }

            d.Node.Visible = true;
            float floatBob = Mathf.Sin(age * 7.0f + i * 1.1f) * 0.14f * _scale;
            float orbitRot = age * 1.8f;
            Vector3 orbitOffset = new(
                Mathf.Cos(d.OrbitAngle + orbitRot) * d.OrbitRadius,
                d.Height + floatBob,
                Mathf.Sin(d.OrbitAngle + orbitRot) * d.OrbitRadius);

            Vector3 localPos = d.StartOffset.Lerp(orbitOffset, burstU);
            d.Node.Position = Context.TargetPos + localPos;
            d.Node.Rotation = new Vector3(0.45f * Mathf.Sin(age * 4.0f + i), age * d.SpinRate, 0.35f * Mathf.Cos(age * 3.5f + i));
            d.Node.Scale = Vector3.One * (burstU * diamondFade);
        }
    }

    private void UpdatePhase3StardustAndLight(float t)
    {
        if (_pinkStardust is not null)
        {
            _pinkStardust.Emitting = t >= 1.42f && t <= 2.00f;
        }

        if (_gumLight is null)
        {
            return;
        }

        if (t < AttachStartTime)
        {
            _gumLight.Position = _casterGumPos;
            _gumLight.LightColor = BubblegumPalette.LightColor;
            _gumLight.LightEnergy = Mathf.Lerp(1.4f, 3.0f, VfxKit.Clamp01(t / AttachStartTime));
        }
        else if (t < ImpactTime)
        {
            float u = VfxKit.Clamp01((t - AttachStartTime) / (ImpactTime - AttachStartTime));
            _gumLight.Position = _casterGumPos.Lerp(_tetherTargets[0], u);
            _gumLight.LightColor = BubblegumPalette.LightColor.Lerp(ElasticSnapPalette.LightColor, u);
            _gumLight.LightEnergy = Mathf.Lerp(2.8f, 4.6f, u);
        }
        else
        {
            _gumLight.Position = _tetherTargets[0];
            float spike = VfxKit.Bell(t - ImpactTime, 0.02f, 0.28f) * 5.8f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, Duration, t);
            _gumLight.LightEnergy = (2.0f + spike) * fadeOut;
            _gumLight.LightColor = ElasticSnapPalette.LightColor;
        }
    }

    private static StandardMaterial3D CreatePlayingCardMaterial(float emission)
    {
        ImageTexture tex = GetPlayingCardTexture();
        return new StandardMaterial3D
        {
            AlbedoColor = Colors.White,
            AlbedoTexture = tex,
            EmissionEnabled = true,
            Emission = BubblegumPalette.Primary,
            EmissionTexture = tex,
            EmissionEnergyMultiplier = emission,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
    }

    private static ImageTexture GetPlayingCardTexture()
    {
        if (_cardTexture is not null)
        {
            return _cardTexture;
        }

        const int w = 48;
        const int h = 68;
        Image img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float v = y / (float)(h - 1);
                float edgeX = Mathf.Min(u, 1.0f - u);
                float edgeY = Mathf.Min(v, 1.0f - v);
                float minEdge = Mathf.Min(edgeX, edgeY);

                // Rounded-corner playing card mask
                float dxCorner = Mathf.Max(0.0f, Mathf.Abs(u - 0.5f) - 0.42f);
                float dyCorner = Mathf.Max(0.0f, Mathf.Abs(v - 0.5f) - 0.43f);
                float cornerDist = Mathf.Sqrt(dxCorner * dxCorner + dyCorner * dyCorner);
                float cardAlpha = 1.0f - VfxKit.SmoothStep(0.055f, 0.08f, cornerDist);

                // Central diamond suit emblem
                float suitDist = Mathf.Abs(u - 0.5f) * 1.45f + Mathf.Abs(v - 0.5f);
                float suitMask = 1.0f - VfxKit.SmoothStep(0.20f, 0.25f, suitDist);

                // Crisp hot-magenta border frame
                float borderMask = 1.0f - VfxKit.SmoothStep(0.045f, 0.085f, minEdge);

                Color cardFace = new(0.98f, 0.86f, 0.94f, cardAlpha * 0.96f);
                Color hotMagenta = new(1.00f, 0.08f, 0.52f, cardAlpha);
                Color deepSuit = new(0.55f, 0.02f, 0.35f, cardAlpha);

                Color px = cardFace.Lerp(hotMagenta, borderMask);
                px = px.Lerp(deepSuit, suitMask * 0.92f);
                px.A = cardAlpha * 0.96f;
                img.SetPixel(x, y, px);
            }
        }

        _cardTexture = ImageTexture.CreateFromImage(img);
        return _cardTexture;
    }
}
