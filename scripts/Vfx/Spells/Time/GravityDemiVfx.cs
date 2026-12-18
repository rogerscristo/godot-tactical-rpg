using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Time Mage Gravity / Demi VFX: coalescing dark-void gravity singularity pulling
/// concentric distortion rings inward, slamming downward with EaseInExpo to crush compression
/// rings into a void gravity crater.
/// </summary>
[VfxSpell("gravity_demi")]
public partial class GravityDemiVfx : VfxBaseEffect
{
    private const int DistortionRingCount = 4;
    private const int CompressionRingCount = 4;

    private static readonly VfxPalette GravityVioletPalette = new(
        Core: new Color(0.96f, 0.78f, 1.00f, 1.0f),
        Primary: new Color(0.62f, 0.16f, 0.96f, 1.0f),
        Secondary: new Color(0.32f, 0.05f, 0.58f, 1.0f),
        DarkAccent: new Color(0.04f, 0.01f, 0.09f, 1.0f),
        LightColor: new Color(0.74f, 0.34f, 1.00f, 1.0f));

    private static readonly VfxPalette MagentaCompressionPalette = new(
        Core: new Color(1.00f, 0.88f, 1.00f, 1.0f),
        Primary: new Color(0.90f, 0.24f, 0.98f, 1.0f),
        Secondary: new Color(0.54f, 0.08f, 0.76f, 1.0f),
        DarkAccent: new Color(0.08f, 0.01f, 0.14f, 1.0f),
        LightColor: new Color(0.86f, 0.42f, 1.00f, 1.0f));

    private static readonly VfxPalette CrushColumnPalette = new(
        Core: new Color(0.70f, 0.34f, 0.98f, 1.0f),
        Primary: new Color(0.48f, 0.10f, 0.86f, 1.0f),
        Secondary: new Color(0.20f, 0.03f, 0.44f, 1.0f),
        DarkAccent: new Color(0.03f, 0.01f, 0.06f, 1.0f),
        LightColor: new Color(0.64f, 0.24f, 0.94f, 1.0f));

    private readonly struct RingEntry
    {
        public readonly MeshInstance3D Node;
        public readonly StandardMaterial3D Material;
        public readonly int Index;

        public RingEntry(MeshInstance3D node, StandardMaterial3D material, int index)
        {
            Node = node;
            Material = material;
            Index = index;
        }
    }

    private readonly List<RingEntry> _pullRings = new();
    private readonly List<RingEntry> _compressionRings = new();

    private float _scale;
    private Vector3 _coalescePos;
    private Vector3 _impactCenter;

    private Node3D? _gravityOrbRoot;
    private MeshInstance3D? _darkCoreSphere;
    private StandardMaterial3D? _darkCoreMat;
    private MeshInstance3D? _purpleAuraSphere;
    private MeshInstance3D? _crushColumn;
    private MeshInstance3D? _gravityCraterMark;
    private CpuParticles3D? _voidDust;
    private OmniLight3D? _gravityLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.92f;
        _scale = Mathf.Max(0.45f, Context.Scale);

        _impactCenter = Context.TargetPos + new Vector3(0.0f, 0.05f, 0.0f);
        _coalescePos = Context.TargetPos + Vector3.Up * (3.2f * _scale);

        // Gravity orb assembly: pitch-black singularity core + vivid purple outer energy aura
        _gravityOrbRoot = new Node3D
        {
            Position = _coalescePos
        };
        AddChild(_gravityOrbRoot);

        _darkCoreMat = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.03f, 0.01f, 0.06f), Palette.Primary);

        _darkCoreSphere = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.95f * _scale,
                Height = 1.90f * _scale,
                RadialSegments = 24,
                Rings = 14
            },
            MaterialOverride = _darkCoreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _gravityOrbRoot.AddChild(_darkCoreSphere);

        _purpleAuraSphere = VfxPrimitives.CreateEnergySphere(
            1.14f * _scale,
            GravityVioletPalette,
            emission: 1.8f,
            displaceAmp: 0.09f);
        VfxPrimitives.SetShaderParam(_purpleAuraSphere, "fresnel_power", 3.8f);
        _gravityOrbRoot.AddChild(_purpleAuraSphere);

        // Downward-scrolling dark-violet crush column collapsing onto the target during impact
        _crushColumn = VfxPrimitives.CreateEnergyCylinder(
            topRadius: 1.15f * _scale,
            bottomRadius: 1.15f * _scale,
            height: 3.2f * _scale,
            CrushColumnPalette,
            emission: 1.7f,
            scroll: new Vector2(0.35f, -3.4f));
        VfxPrimitives.SetShaderParam(_crushColumn, "fresnel_power", 2.6f);
        _crushColumn.Position = Context.TargetPos + Vector3.Up * (1.6f * _scale);
        _crushColumn.Visible = false;
        AddChild(_crushColumn);

        // Phase 1: 4 wide concentric horizontal distortion rings pulled upward & inward
        _pullRings.Clear();
        for (int i = 0; i < DistortionRingCount; i++)
        {
            float inner = (0.72f + i * 0.28f) * _scale;
            float outer = inner + 0.16f * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                inner,
                outer,
                GravityVioletPalette,
                emission: 2.5f);
            ring.Position = Context.TargetPos + new Vector3(0.0f, 0.15f * _scale, 0.0f);
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(GravityVioletPalette.Primary, 2.5f);
            ring.MaterialOverride = mat;
            _pullRings.Add(new RingEntry(ring, mat, i));
        }

        // Phase 2-3: 4 bright violet-magenta compression rings that crush downward into the ground
        _compressionRings.Clear();
        for (int i = 0; i < CompressionRingCount; i++)
        {
            float inner = (0.36f + i * 0.22f) * _scale;
            float outer = inner + 0.20f * _scale;
            MeshInstance3D ring = VfxPrimitives.CreateShockRing(
                inner,
                outer,
                MagentaCompressionPalette,
                emission: 3.4f);
            ring.Visible = false;
            AddChild(ring);

            StandardMaterial3D mat = ring.MaterialOverride as StandardMaterial3D
                ?? VfxPrimitives.CreateEmissiveMaterial(MagentaCompressionPalette.Primary, 3.4f);
            ring.MaterialOverride = mat;
            _compressionRings.Add(new RingEntry(ring, mat, i));
        }

        // Dark gravity/void crater mark (patternType = 5)
        _gravityCraterMark = VfxPrimitives.CreateGroundMark(
            2.15f * _scale,
            GravityVioletPalette,
            patternType: 5,
            emission: 2.3f);
        _gravityCraterMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _gravityCraterMark.Visible = false;
        AddChild(_gravityCraterMark);

        // Lingering Phase 3 void dust particles
        _voidDust = VfxPrimitives.CreateContinuousParticles(
            count: 26,
            lifetime: 0.72f,
            speedMin: 0.35f * _scale,
            speedMax: 1.15f * _scale,
            scaleMin: 0.12f * _scale,
            scaleMax: 0.28f * _scale,
            startColor: GravityVioletPalette.Secondary,
            endColor: GravityVioletPalette.DarkAccent,
            gravity: new Vector3(0.0f, 0.55f, 0.0f),
            direction: Vector3.Up,
            spread: 115.0f,
            starSprite: false,
            additive: false);
        _voidDust.Position = Context.TargetPos + new Vector3(0.0f, 0.22f, 0.0f);
        _voidDust.Emitting = false;
        AddChild(_voidDust);

        _gravityLight = VfxPrimitives.CreateDynamicLight(
            GravityVioletPalette.LightColor,
            energy: 0.0f,
            range: 8.0f * _scale);
        _gravityLight.Position = _coalescePos;
        AddChild(_gravityLight);
    }

    protected override void OnImpactBeat()
    {
        // Rock the camera (0.42f shake intensity) on gravity slam!
        Context.Feel?.Impact(0.42f, 0.32f, -2.0f);

        // Blast purple-white sparks outward across the ground
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 42,
            lifetime: 0.58f,
            speedMin: 2.6f * _scale,
            speedMax: 6.4f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: MagentaCompressionPalette.Core,
            endColor: GravityVioletPalette.Primary,
            gravity: new Vector3(0.0f, -5.2f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        sparks.Position = Context.TargetPos + new Vector3(0.0f, 0.24f, 0.0f);
        AddChild(sparks);

        // Secondary dark void implosion burst
        CpuParticles3D voidSmoke = VfxPrimitives.CreateParticleBurst(
            count: 22,
            lifetime: 0.72f,
            speedMin: 1.2f * _scale,
            speedMax: 3.4f * _scale,
            scaleMin: 0.22f * _scale,
            scaleMax: 0.45f * _scale,
            startColor: GravityVioletPalette.Primary,
            endColor: GravityVioletPalette.DarkAccent,
            gravity: new Vector3(0.0f, 0.4f, 0.0f),
            spread: 165.0f,
            starSprite: false,
            additive: false);
        voidSmoke.Position = Context.TargetPos + new Vector3(0.0f, 0.18f, 0.0f);
        AddChild(voidSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateGravityOrb(t);
        UpdateCrushColumn(t);
        UpdatePullRings(t);
        UpdateCompressionRings(t);
        UpdateGravityCrater(t);
        UpdateVoidDust(t);
        UpdateLight(t);
    }

    private void UpdateGravityOrb(float t)
    {
        if (_gravityOrbRoot is null || _darkCoreSphere is null || _darkCoreMat is null || _purpleAuraSphere is null)
        {
            return;
        }

        const float slamStart = 0.52f;
        const float arriveTime = 0.70f;
        const float implodeStart = 1.38f;
        const float implodeEnd = 1.66f;
        Vector3 suspendedPos = Context.TargetPos + Vector3.Up * (0.9f * _scale);

        if (t <= slamStart)
        {
            // Phase 1: Coalesce at TargetPos + Vector3.Up * 3.2f
            float u = VfxKit.Clamp01(t / slamStart);
            float form = VfxKit.EaseOutBack(VfxKit.Clamp01(u / 0.65f));
            float throb = 1.0f + 0.06f * Mathf.Sin(t * 20.0f);
            float fadeIn = VfxKit.SmoothStep(0.0f, 0.22f, t);

            _gravityOrbRoot.Visible = true;
            _gravityOrbRoot.Position = _coalescePos;
            _gravityOrbRoot.Scale = Vector3.One * (form * throb);
            _gravityOrbRoot.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);

            _darkCoreMat.AlbedoColor = new Color(0.03f, 0.01f, 0.06f, 0.96f * fadeIn);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "alpha_scale", 0.92f * fadeIn);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "emission_strength", 1.8f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "dissolve", 0.0f);
            return;
        }

        if (t <= arriveTime)
        {
            // Phase 2a: Slam downward onto TargetPos + Vector3.Up * 0.9f with EaseInExpo
            float slamU = VfxKit.Clamp01((t - slamStart) / (arriveTime - slamStart));
            float drop = VfxKit.EaseInExpo(slamU);

            _gravityOrbRoot.Visible = true;
            _gravityOrbRoot.Position = _coalescePos.Lerp(suspendedPos, drop);

            float stretchPulse = Mathf.Sin(drop * Mathf.Pi);
            float stretchY = 1.0f + 0.34f * stretchPulse;
            float squeezeXZ = 1.0f - 0.14f * stretchPulse;
            _gravityOrbRoot.Scale = new Vector3(squeezeXZ, stretchY, squeezeXZ);
            _gravityOrbRoot.Rotation = new Vector3(0.0f, t * 4.2f, 0.0f);

            _darkCoreMat.AlbedoColor = new Color(0.03f, 0.01f, 0.06f, 0.96f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "alpha_scale", 0.94f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "emission_strength", 1.8f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "dissolve", 0.0f);
            return;
        }

        if (t <= implodeStart)
        {
            // Phase 2b: Suspended prominently at TargetPos + Vector3.Up * 0.9f across 0.70..1.38s
            float impactPulse = VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f);
            float crushThrob = 1.0f + 0.10f * impactPulse + 0.035f * Mathf.Sin(t * 24.0f);

            _gravityOrbRoot.Visible = true;
            _gravityOrbRoot.Position = suspendedPos;
            _gravityOrbRoot.Scale = Vector3.One * crushThrob;
            _gravityOrbRoot.Rotation = new Vector3(0.0f, t * 4.6f, 0.0f);

            _darkCoreMat.AlbedoColor = new Color(0.03f, 0.01f, 0.06f, 0.96f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "alpha_scale", 0.95f);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "emission_strength", 1.8f + 0.35f * impactPulse);
            VfxPrimitives.SetShaderParam(_purpleAuraSphere, "dissolve", 0.0f);
            return;
        }

        // Phase 3: Singularity implodes cleanly inward rather than pancaking into the floor
        float implodeU = VfxKit.Clamp01((t - implodeStart) / (implodeEnd - implodeStart));
        float implodeScale = Mathf.Lerp(1.0f, 0.02f, VfxKit.EaseInCubic(implodeU));
        float alpha = 1.0f - VfxKit.EaseOutQuad(implodeU);

        _gravityOrbRoot.Visible = alpha > 0.01f;
        _gravityOrbRoot.Position = suspendedPos;
        _gravityOrbRoot.Scale = Vector3.One * implodeScale;
        _gravityOrbRoot.Rotation = new Vector3(0.0f, t * 6.0f, 0.0f);

        _darkCoreMat.AlbedoColor = new Color(0.03f, 0.01f, 0.06f, 0.96f * alpha);
        VfxPrimitives.SetShaderParam(_purpleAuraSphere, "alpha_scale", alpha * 0.90f);
        VfxPrimitives.SetShaderParam(_purpleAuraSphere, "emission_strength", 1.8f * alpha);
        VfxPrimitives.SetShaderParam(_purpleAuraSphere, "dissolve", implodeU);
    }

    private void UpdateCrushColumn(float t)
    {
        if (_crushColumn is null)
        {
            return;
        }

        const float colStart = 0.72f;
        const float colEnd = 1.44f;
        if (t < colStart || t > colEnd)
        {
            _crushColumn.Visible = false;
            return;
        }

        float collapseU = VfxKit.Clamp01((t - colStart) / 0.36f);
        float fadeIn = VfxKit.SmoothStep(colStart, colStart + 0.10f, t);
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.12f, colEnd, t);
        float alpha = fadeIn * fadeOut;

        float heightScale = Mathf.Lerp(1.25f, 0.50f, VfxKit.EaseInCubic(collapseU));
        float widthScale = Mathf.Lerp(1.10f, 0.78f, VfxKit.EaseOutCubic(collapseU));

        _crushColumn.Visible = alpha > 0.01f;
        _crushColumn.Position = Context.TargetPos + Vector3.Up * (1.6f * _scale * heightScale);
        _crushColumn.Scale = new Vector3(widthScale, heightScale, widthScale);
        _crushColumn.Rotation = new Vector3(0.0f, -t * 2.2f, 0.0f);

        VfxPrimitives.SetShaderParam(_crushColumn, "alpha_scale", alpha * 0.90f);
        VfxPrimitives.SetShaderParam(_crushColumn, "emission_strength", 1.7f * alpha);
        VfxPrimitives.SetShaderParam(_crushColumn, "dissolve", VfxKit.SmoothStep(1.12f, colEnd, t));
    }

    private void UpdatePullRings(float t)
    {
        const float pullWindowEnd = 0.56f;

        for (int i = 0; i < _pullRings.Count; i++)
        {
            RingEntry entry = _pullRings[i];
            float delay = entry.Index * 0.08f;
            float span = pullWindowEnd - delay;
            if (t <= delay || t >= pullWindowEnd)
            {
                entry.Node.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - delay) / Mathf.Max(0.1f, span));
            float inward = VfxKit.EaseInCubic(u);
            float alpha = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f);

            float startY = (0.20f + entry.Index * 0.22f) * _scale;
            float curY = Mathf.Lerp(startY, _coalescePos.Y - Context.TargetPos.Y, inward);
            float scaleXZ = Mathf.Lerp(1.85f, 0.22f, inward);

            entry.Node.Visible = alpha > 0.01f;
            entry.Node.Position = Context.TargetPos + new Vector3(0.0f, curY, 0.0f);
            entry.Node.Scale = new Vector3(scaleXZ, 1.0f, scaleXZ);
            entry.Node.Rotation = new Vector3(0.0f, -t * (1.8f + entry.Index * 0.5f), 0.0f);

            entry.Material.AlbedoColor = new Color(
                GravityVioletPalette.Primary.R,
                GravityVioletPalette.Primary.G,
                GravityVioletPalette.Primary.B,
                alpha * 0.9f);
            entry.Material.EmissionEnergyMultiplier = 2.6f * alpha;
        }
    }

    private void UpdateCompressionRings(float t)
    {
        const float crushStart = 0.72f;
        const float reboundStart = 1.55f;

        if (t < crushStart)
        {
            for (int i = 0; i < _compressionRings.Count; i++)
            {
                _compressionRings[i].Node.Visible = false;
            }

            return;
        }

        for (int i = 0; i < _compressionRings.Count; i++)
        {
            RingEntry entry = _compressionRings[i];
            float stagger = entry.Index * 0.045f;
            float startT = crushStart + stagger * 0.5f;
            if (t < startT)
            {
                entry.Node.Visible = false;
                continue;
            }

            float alpha;
            float scaleXZ;
            float curY;

            if (t < ImpactTime)
            {
                // Plunging down with the orb toward the ground
                float u = VfxKit.Clamp01((t - startT) / Mathf.Max(0.05f, ImpactTime - startT));
                float drop = VfxKit.EaseInExpo(u);
                curY = Mathf.Lerp((2.4f - entry.Index * 0.25f) * _scale, 0.08f + entry.Index * 0.03f, drop);
                scaleXZ = Mathf.Lerp(0.75f, 1.08f, drop);
                alpha = VfxKit.SmoothStep(startT, startT + 0.10f, t);
            }
            else if (t < reboundStart)
            {
                // Crushed outward across the ground in Phase 2
                float age = Mathf.Max(0.0f, t - (ImpactTime + stagger * 0.4f));
                float u = VfxKit.Clamp01(age / 0.55f);
                curY = 0.06f + entry.Index * 0.015f;
                scaleXZ = Mathf.Lerp(0.85f, 1.75f + entry.Index * 0.28f, VfxKit.EaseOutCubic(u));
                alpha = Mathf.Lerp(1.0f, 0.48f, u);
            }
            else
            {
                // Phase 3: Faint rebound lift and dissipation into void dust
                float rebU = VfxKit.Clamp01((t - reboundStart) / (Duration - reboundStart));
                float bounce = Mathf.Sin(rebU * Mathf.Pi) * (0.28f + entry.Index * 0.08f) * _scale;
                curY = 0.06f + bounce;
                scaleXZ = (1.75f + entry.Index * 0.28f) * Mathf.Lerp(1.0f, 1.12f, rebU);
                alpha = 0.48f * (1.0f - VfxKit.EaseOutQuad(rebU));
            }

            entry.Node.Visible = alpha > 0.01f;
            entry.Node.Position = Context.TargetPos + new Vector3(0.0f, curY, 0.0f);
            entry.Node.Scale = new Vector3(scaleXZ, 1.0f, scaleXZ);
            entry.Node.Rotation = new Vector3(0.0f, t * (entry.Index % 2 == 0 ? 1.4f : -1.4f), 0.0f);

            entry.Material.AlbedoColor = new Color(
                MagentaCompressionPalette.Primary.R,
                MagentaCompressionPalette.Primary.G,
                MagentaCompressionPalette.Primary.B,
                alpha);
            entry.Material.EmissionEnergyMultiplier = 3.4f * alpha;
        }
    }

    private void UpdateGravityCrater(float t)
    {
        if (_gravityCraterMark is null)
        {
            return;
        }

        if (t < ImpactTime)
        {
            _gravityCraterMark.Visible = false;
            return;
        }

        float age = t - ImpactTime;
        float spread = VfxKit.EaseOutCubic(VfxKit.Clamp01(age / 0.28f));
        float fade = 1.0f - VfxKit.SmoothStep(1.55f, 2.18f, t);

        _gravityCraterMark.Visible = fade > 0.01f;
        _gravityCraterMark.Scale = Vector3.One * Mathf.Lerp(0.35f, 1.0f, spread);
        _gravityCraterMark.Rotation = new Vector3(0.0f, age * 0.45f, 0.0f);

        VfxPrimitives.SetShaderParam(_gravityCraterMark, "progress", spread);
        VfxPrimitives.SetShaderParam(_gravityCraterMark, "fade", fade);
        VfxPrimitives.SetShaderParam(_gravityCraterMark, "emission_strength", 2.4f * fade);
    }

    private void UpdateVoidDust(float t)
    {
        if (_voidDust is null)
        {
            return;
        }

        _voidDust.Emitting = t >= 1.35f && t <= 1.95f;
    }

    private void UpdateLight(float t)
    {
        if (_gravityLight is null)
        {
            return;
        }

        if (t < ImpactTime && _gravityOrbRoot is not null)
        {
            _gravityLight.Position = _gravityOrbRoot.Position;
            _gravityLight.LightEnergy = Mathf.Lerp(1.2f, 3.8f, VfxKit.Clamp01(t / ImpactTime));
        }
        else
        {
            _gravityLight.Position = Context.TargetPos + new Vector3(0.0f, 0.65f * _scale, 0.0f);
            float slamPulse = VfxKit.Bell(t - ImpactTime, 0.03f, 0.34f) * 4.6f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.55f, 2.15f, t);
            _gravityLight.LightEnergy = slamPulse * fadeOut;
        }
    }
}
