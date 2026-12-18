using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Procedural 3D VFX for FFT-inspired Doom / Death Curse:
/// rotating 6-point violet-crimson hexagram seal and swirling dark ground pool with rising dark-violet mist,
/// an oversized steeply pitched Grim Reaper spectral crescent slash cleaving downward through TargetPos at 0.95s,
/// double dark shock rings, spiraling skyward purple-white soul-wisp ribbons and bursts,
/// and haunting upward-drifting violet motes.
/// </summary>
[VfxSpell("doom_curse")]
public partial class DoomCurseVfx : VfxBaseEffect
{
    private const int SoulWispRibbonCount = 4;
    private const int SoulWispSamples = 14;

    private sealed class SoulWispRibbonSpec
    {
        public required MeshInstance3D Node { get; init; }
        public required float BaseAngle { get; init; }
        public required float Radius { get; init; }
        public required float MaxHeight { get; init; }
        public required float Delay { get; init; }
        public required float SpinDir { get; init; }
    }

    private readonly List<SoulWispRibbonSpec> _soulWisps = new();
    private readonly Vector3[] _wispBuffer = new Vector3[SoulWispSamples];

    private float _scale;
    private Vector3 _attackDir;
    private Vector3 _perp;

    private VfxPalette _hexagramPalette;
    private VfxPalette _scythePalette;
    private VfxPalette _soulWispPalette;
    private VfxPalette _darkRingPalette;

    private MeshInstance3D? _hexagramSeal;
    private MeshInstance3D? _darkGroundPool;
    private MeshInstance3D? _reaperSlash;
    private MeshInstance3D? _reaperDarkShadowSlash;

    private Node3D? _scytheSweepRoot;
    private Node3D? _scytheArm;
    private StandardMaterial3D? _scytheShaftMat;
    private StandardMaterial3D? _scytheBladeMat;
    private StandardMaterial3D? _scytheEdgeMat;

    private Node3D? _doomClockRoot;
    private MeshInstance3D? _doomClockGear;
    private StandardMaterial3D? _doomClockGearMat;
    private MeshInstance3D? _doomClockHalo;

    private MeshInstance3D? _darkShockRingA;
    private StandardMaterial3D? _darkShockMatA;
    private MeshInstance3D? _darkShockRingB;
    private StandardMaterial3D? _darkShockMatB;
    private MeshInstance3D? _rimShockRing;

    private CpuParticles3D? _darkMist;
    private CpuParticles3D? _hauntingMotes;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.2f;
        ImpactTime = 0.95f;

        _scale = Mathf.Max(0.45f, Context.Scale);

        Vector3 flat = new(
            Context.TargetPos.X - Context.CasterPos.X,
            0.0f,
            Context.TargetPos.Z - Context.CasterPos.Z);
        _attackDir = flat.LengthSquared() > 0.04f ? flat.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_attackDir);

        _hexagramPalette = new VfxPalette(
            Core: new Color(0.74f, 0.34f, 0.96f, 1.0f),
            Primary: new Color(0.46f, 0.08f, 0.72f, 1.0f),
            Secondary: new Color(0.20f, 0.02f, 0.36f, 1.0f),
            DarkAccent: new Color(0.04f, 0.01f, 0.07f, 1.0f),
            LightColor: new Color(0.66f, 0.22f, 0.90f, 1.0f));

        _scythePalette = new VfxPalette(
            Core: new Color(0.98f, 0.94f, 1.00f, 1.0f),
            Primary: new Color(0.72f, 0.24f, 0.98f, 1.0f),
            Secondary: new Color(0.34f, 0.04f, 0.48f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.84f, 0.46f, 1.00f, 1.0f));

        _soulWispPalette = new VfxPalette(
            Core: new Color(0.98f, 0.94f, 1.00f, 1.0f),
            Primary: new Color(0.68f, 0.34f, 1.00f, 1.0f),
            Secondary: new Color(0.34f, 0.06f, 0.62f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.82f, 0.52f, 1.00f, 1.0f));

        _darkRingPalette = new VfxPalette(
            Core: new Color(0.04f, 0.01f, 0.07f, 1.0f),
            Primary: new Color(0.46f, 0.08f, 0.52f, 1.0f),
            Secondary: new Color(0.14f, 0.02f, 0.20f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(0.64f, 0.16f, 0.78f, 1.0f));

        // Phase 1: Dark swirling ground pool + rotating violet-crimson hexagram seal (starPoints = 6)
        _darkGroundPool = VfxPrimitives.CreateGroundMark(1.95f * _scale, _hexagramPalette, patternType: 5, emission: 2.0f);
        _darkGroundPool.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_darkGroundPool);

        _hexagramSeal = VfxPrimitives.CreateRuneSeal(1.75f * _scale, _hexagramPalette, starPoints: 6, spinSpeed: -0.90f, emission: 1.7f);
        _hexagramSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.065f, 0.0f);
        AddChild(_hexagramSeal);

        // Phase 1-2: Hovering dark-violet Doom countdown clockwork ring at TargetPos + Vector3.Up * 1.95f
        SetupDoomClockwork();

        // Phase 2: Oversized Grim Reaper crescent slash + 3D spectral Grim Reaper scythe assembly
        SetupScytheSlash();

        // Double dark shock rings + spectral violet rim shock ring
        _darkShockRingA = VfxPrimitives.CreateShockRing(0.35f * _scale, 0.88f * _scale, _darkRingPalette, emission: 0.5f);
        _darkShockMatA = VfxPrimitives.CreateEmissiveMaterial(_darkRingPalette.Core, 0.35f, additive: false, unshaded: true);
        _darkShockMatA.VertexColorUseAsAlbedo = true;
        _darkShockMatA.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _darkShockRingA.MaterialOverride = _darkShockMatA;
        _darkShockRingA.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _darkShockRingA.Visible = false;
        AddChild(_darkShockRingA);

        _darkShockRingB = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.76f * _scale, _darkRingPalette, emission: 0.5f);
        _darkShockMatB = VfxPrimitives.CreateEmissiveMaterial(_darkRingPalette.Core, 0.35f, additive: false, unshaded: true);
        _darkShockMatB.VertexColorUseAsAlbedo = true;
        _darkShockMatB.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _darkShockRingB.MaterialOverride = _darkShockMatB;
        _darkShockRingB.Position = Context.TargetPos + new Vector3(0.0f, 0.09f, 0.0f);
        _darkShockRingB.Visible = false;
        AddChild(_darkShockRingB);

        _rimShockRing = VfxPrimitives.CreateShockRing(0.50f * _scale, 0.84f * _scale, _scythePalette, emission: 3.1f);
        _rimShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.10f, 0.0f);
        _rimShockRing.Visible = false;
        AddChild(_rimShockRing);

        // Spiraling skyward soul-wisp ribbons
        SetupSoulWisps();

        // Phase 1 eerie dark-violet mist rising (mix-blended so dark mist is legible against sunlit ground)
        _darkMist = VfxPrimitives.CreateContinuousParticles(
            count: 22,
            lifetime: 0.78f,
            speedMin: 0.6f * _scale,
            speedMax: 1.5f * _scale,
            scaleMin: 0.32f * _scale,
            scaleMax: 0.64f * _scale,
            startColor: new Color(0.14f, 0.03f, 0.22f, 0.76f),
            endColor: new Color(0.32f, 0.06f, 0.48f, 0.0f),
            gravity: new Vector3(0.0f, 0.9f, 0.0f),
            direction: Vector3.Up,
            spread: 68.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(_darkMist);
        _darkMist.Position = Context.TargetPos + Vector3.Up * (0.16f * _scale);
        _darkMist.Emitting = false;
        AddChild(_darkMist);

        // Phase 3 haunting violet motes drifting skyward
        _hauntingMotes = VfxPrimitives.CreateContinuousParticles(
            count: 24,
            lifetime: 0.88f,
            speedMin: 0.9f * _scale,
            speedMax: 2.3f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.16f * _scale,
            startColor: _soulWispPalette.Core,
            endColor: _soulWispPalette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            direction: Vector3.Up,
            spread: 44.0f,
            starSprite: true,
            additive: true);
        _hauntingMotes.Position = Context.TargetPos + Vector3.Up * (0.28f * _scale);
        _hauntingMotes.Emitting = false;
        AddChild(_hauntingMotes);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_hexagramPalette.LightColor, energy: 0.0f, range: 7.8f * _scale);
        _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.15f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.35f, 0.28f, -2.0f);

        // Vertical burst of spectral purple-white soul wisps
        CpuParticles3D soulBurst = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.84f,
            speedMin: 2.6f * _scale,
            speedMax: 6.2f * _scale,
            scaleMin: 0.09f * _scale,
            scaleMax: 0.22f * _scale,
            startColor: _soulWispPalette.Core,
            endColor: _soulWispPalette.Primary,
            gravity: new Vector3(0.0f, 2.6f, 0.0f),
            spread: 48.0f,
            starSprite: true,
            additive: true);
        soulBurst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
        AddChild(soulBurst);

        // Dark reaper smoke eruption
        CpuParticles3D reaperSmoke = VfxPrimitives.CreateParticleBurst(
            count: 18,
            lifetime: 0.80f,
            speedMin: 1.4f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.30f * _scale,
            scaleMax: 0.62f * _scale,
            startColor: new Color(0.06f, 0.02f, 0.10f, 0.84f),
            endColor: new Color(0.28f, 0.04f, 0.42f, 0.0f),
            gravity: new Vector3(0.0f, 1.0f, 0.0f),
            spread: 135.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(reaperSmoke);
        reaperSmoke.Position = Context.TargetPos + Vector3.Up * (0.35f * _scale);
        AddChild(reaperSmoke);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateSealAndPool(t);
        UpdateDoomClockwork(t);
        UpdateScytheSlash(t);
        UpdateDoubleDarkRings(t);
        UpdateSoulWisps(t);
        UpdateParticlesAndLight(t);
    }

    private void SetupDoomClockwork()
    {
        _doomClockRoot = new Node3D
        {
            Position = Context.TargetPos + Vector3.Up * (1.95f * _scale),
            Rotation = new Vector3(Mathf.DegToRad(22.0f), 0.0f, 0.0f),
            Visible = false
        };
        AddChild(_doomClockRoot);

        _doomClockGearMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.10f, 0.02f, 0.18f, 0.94f),
            Metallic = 0.65f,
            Roughness = 0.28f,
            EmissionEnabled = true,
            Emission = new Color(0.52f, 0.10f, 0.86f, 1.0f),
            EmissionEnergyMultiplier = 1.65f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _doomClockGear = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(outerRadius: 1.08f * _scale, innerRadius: 0.78f * _scale, teeth: 12, thickness: 0.07f * _scale),
            MaterialOverride = _doomClockGearMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _doomClockRoot.AddChild(_doomClockGear);

        _doomClockHalo = VfxPrimitives.CreateRuneSeal(0.76f * _scale, _hexagramPalette, starPoints: 12, spinSpeed: -1.1f, emission: 1.6f);
        _doomClockHalo.Position = Vector3.Zero;
        _doomClockRoot.AddChild(_doomClockHalo);
    }

    private void SetupScytheSlash()
    {
        // Orient local -Z steeply downward-forward so u=0.5 cleaves down through TargetPos,
        // and local +X diagonally downward-right so u=0 enters from high upper-left.
        Vector3 downSlashDir = (Vector3.Down * 0.92f + _attackDir * 0.39f).Normalized();
        Vector3 basisZ = -downSlashDir;
        Vector3 rawX = _perp * 0.86f - Vector3.Up * 0.38f + _attackDir * 0.34f;
        Vector3 basisX = (rawX - basisZ * rawX.Dot(basisZ)).Normalized();
        Vector3 basisY = basisZ.Cross(basisX).Normalized();
        Basis slashBasis = new(basisX, basisY, basisZ);

        Vector3 scythePivot = Context.TargetPos - downSlashDir * (2.05f * _scale) + Vector3.Up * (0.38f * _scale);

        _reaperSlash = VfxPrimitives.CreateSlashArc(2.1f * _scale, 175.0f, 0.56f * _scale, _scythePalette, emission: 3.4f);
        _reaperSlash.Basis = slashBasis;
        _reaperSlash.Position = scythePivot;
        _reaperSlash.Visible = false;
        VfxPrimitives.SetShaderParam(_reaperSlash, "trail_length", 0.55f);
        AddChild(_reaperSlash);

        // Obsidian shadow under-crescent for razor-sharp dark contrast against sunlit arena
        _reaperDarkShadowSlash = VfxPrimitives.CreateSlashArc(2.06f * _scale, 175.0f, 0.64f * _scale, _darkRingPalette, emission: 0.4f);
        StandardMaterial3D darkSlashMat = VfxPrimitives.CreateEmissiveMaterial(_darkRingPalette.Core, 0.30f, additive: false, unshaded: true);
        darkSlashMat.VertexColorUseAsAlbedo = true;
        darkSlashMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _reaperDarkShadowSlash.MaterialOverride = darkSlashMat;
        _reaperDarkShadowSlash.Basis = slashBasis;
        _reaperDarkShadowSlash.Position = scythePivot + basisY * (0.04f * _scale);
        _reaperDarkShadowSlash.Visible = false;
        AddChild(_reaperDarkShadowSlash);

        // 3D spectral Grim Reaper scythe assembly (2.6m dark obsidian shaft + 1.6m curved crimson-violet blade head)
        _scytheSweepRoot = new Node3D
        {
            Basis = slashBasis,
            Position = scythePivot,
            Visible = false
        };
        AddChild(_scytheSweepRoot);

        _scytheArm = new Node3D();
        _scytheSweepRoot.AddChild(_scytheArm);

        _scytheShaftMat = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.04f, 0.01f, 0.07f), _scythePalette.Primary, 0.96f);
        _scytheShaftMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        MeshInstance3D shaftNode = new()
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.045f * _scale,
                BottomRadius = 0.058f * _scale,
                Height = 2.6f * _scale,
                RadialSegments = 12,
                Rings = 2
            },
            MaterialOverride = _scytheShaftMat,
            Position = new Vector3(0.0f, 0.0f, -0.80f * _scale),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _scytheArm.AddChild(shaftNode);

        _scytheBladeMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.02f, 0.34f, 0.96f),
            Metallic = 0.78f,
            Roughness = 0.20f,
            EmissionEnabled = true,
            Emission = new Color(0.84f, 0.14f, 0.68f, 1.0f),
            EmissionEnergyMultiplier = 2.1f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _scytheEdgeMat = VfxPrimitives.CreateEmissiveMaterial(new Color(0.96f, 0.24f, 0.86f, 1.0f), 2.8f, additive: true, unshaded: true);
        _scytheEdgeMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        (ArrayMesh bladeBodyMesh, ArrayMesh bladeEdgeMesh) = BuildCurvedScytheBladeMeshes(_scale);
        MeshInstance3D bladeBody = new()
        {
            Mesh = bladeBodyMesh,
            MaterialOverride = _scytheBladeMat,
            Position = new Vector3(0.0f, 0.0f, -2.05f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _scytheArm.AddChild(bladeBody);

        MeshInstance3D bladeEdge = new()
        {
            Mesh = bladeEdgeMesh,
            MaterialOverride = _scytheEdgeMat,
            Position = new Vector3(0.0f, 0.0f, -2.05f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _scytheArm.AddChild(bladeEdge);
    }

    private static (ArrayMesh Body, ArrayMesh Edge) BuildCurvedScytheBladeMeshes(float scale)
    {
        const int segments = 12;
        SurfaceTool bodySt = new();
        bodySt.Begin(Mesh.PrimitiveType.Triangles);

        SurfaceTool edgeSt = new();
        edgeSt.Begin(Mesh.PrimitiveType.Triangles);

        Vector3[] spinePts = new Vector3[segments + 1];
        Vector3[] ridgeTop = new Vector3[segments + 1];
        Vector3[] ridgeBot = new Vector3[segments + 1];
        Vector3[] edgePts = new Vector3[segments + 1];
        Vector3[] edgeInner = new Vector3[segments + 1];

        for (int i = 0; i <= segments; i++)
        {
            float s = i / (float)segments;
            // Curved 1.6m arc sweeping forward in +X and curving inward toward +Z
            float phi = s * 1.15f;
            Vector3 spine = new(
                Mathf.Sin(phi) * 1.42f * scale,
                0.0f,
                (1.0f - Mathf.Cos(phi)) * 0.92f * scale);

            // Inward concave normal direction in XZ
            Vector3 tangent = new Vector3(Mathf.Cos(phi) * 1.42f, 0.0f, Mathf.Sin(phi) * 0.92f).Normalized();
            Vector3 inward = new(-tangent.Z, 0.0f, tangent.X);

            float width = Mathf.Lerp(0.38f, 0.02f, Mathf.Pow(s, 1.35f)) * scale;
            float halfThick = Mathf.Lerp(0.036f, 0.006f, s) * scale;

            spinePts[i] = spine;
            ridgeTop[i] = spine + inward * (width * 0.28f) + Vector3.Up * halfThick;
            ridgeBot[i] = spine + inward * (width * 0.28f) - Vector3.Up * halfThick;
            edgePts[i] = spine + inward * width;
            edgeInner[i] = spine + inward * (width * 0.65f);
        }

        for (int i = 0; i < segments; i++)
        {
            // Top & bottom outer spine bevels
            AddBladeQuad(bodySt, spinePts[i], spinePts[i + 1], ridgeTop[i + 1], ridgeTop[i]);
            AddBladeQuad(bodySt, ridgeBot[i], ridgeBot[i + 1], spinePts[i + 1], spinePts[i]);
            // Top & bottom inner blade faces
            AddBladeQuad(bodySt, ridgeTop[i], ridgeTop[i + 1], edgePts[i + 1], edgePts[i]);
            AddBladeQuad(bodySt, edgePts[i], edgePts[i + 1], ridgeBot[i + 1], ridgeBot[i]);

            // Razor-edge glowing crimson-violet rim strip
            AddBladeQuad(edgeSt, edgeInner[i], edgeInner[i + 1], edgePts[i + 1], edgePts[i]);
        }

        return (bodySt.Commit(), edgeSt.Commit());
    }

    private static void AddBladeQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;

        st.SetNormal(n);
        st.AddVertex(a);
        st.SetNormal(n);
        st.AddVertex(b);
        st.SetNormal(n);
        st.AddVertex(c);

        st.SetNormal(n);
        st.AddVertex(a);
        st.SetNormal(n);
        st.AddVertex(c);
        st.SetNormal(n);
        st.AddVertex(d);
    }

    private void SetupSoulWisps()
    {
        _soulWisps.Clear();
        for (int i = 0; i < SoulWispRibbonCount; i++)
        {
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_soulWispPalette, emission: 3.2f, jitterAmp: 0.08f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.8f);
            ribbon.Visible = false;
            AddChild(ribbon);

            _soulWisps.Add(new SoulWispRibbonSpec
            {
                Node = ribbon,
                BaseAngle = (i / (float)SoulWispRibbonCount) * Mathf.Tau,
                Radius = (0.42f + 0.16f * (i % 2)) * _scale,
                MaxHeight = (3.4f + 0.55f * (i % 2)) * _scale,
                Delay = i * 0.045f,
                SpinDir = (i % 2 == 0) ? 1.0f : -1.0f
            });
        }
    }

    private void UpdateSealAndPool(float t)
    {
        float openProg = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.52f));
        float fade = 1.0f - VfxKit.SmoothStep(1.55f, 2.12f, t);

        if (_darkGroundPool is not null)
        {
            _darkGroundPool.Visible = fade > 0.01f;
            _darkGroundPool.Rotation = new Vector3(0.0f, t * 0.35f, 0.0f);
            VfxPrimitives.SetShaderParam(_darkGroundPool, "progress", openProg);
            VfxPrimitives.SetShaderParam(_darkGroundPool, "fade", fade);
        }

        if (_hexagramSeal is not null)
        {
            float sealAlpha = openProg * fade;
            _hexagramSeal.Visible = sealAlpha > 0.01f;
            _hexagramSeal.Scale = Vector3.One * Mathf.Lerp(0.58f, 1.0f, openProg);
            _hexagramSeal.Rotation = new Vector3(0.0f, -t * 0.65f, 0.0f);

            Color primary = new(
                _hexagramPalette.Primary.R,
                _hexagramPalette.Primary.G,
                _hexagramPalette.Primary.B,
                sealAlpha);
            VfxPrimitives.SetShaderParam(_hexagramSeal, "progress", openProg);
            VfxPrimitives.SetShaderParam(_hexagramSeal, "primary_color", primary);
            VfxPrimitives.SetShaderParam(_hexagramSeal, "emission_strength", 1.7f * sealAlpha);
        }
    }

    private void UpdateDoomClockwork(float t)
    {
        if (_doomClockRoot is null || _doomClockGear is null || _doomClockGearMat is null || _doomClockHalo is null)
        {
            return;
        }

        const float clockEnd = 1.65f;
        if (t > clockEnd)
        {
            _doomClockRoot.Visible = false;
            return;
        }

        float emerge = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.32f));
        float fadeOut = 1.0f - VfxKit.SmoothStep(1.20f, clockEnd, t);
        float alpha = VfxKit.SmoothStep(0.04f, 0.18f, t) * fadeOut;

        _doomClockRoot.Visible = alpha > 0.01f;
        float bob = Mathf.Sin(t * 3.2f) * 0.05f * _scale;
        _doomClockRoot.Position = Context.TargetPos + Vector3.Up * (1.95f * _scale + bob);
        _doomClockRoot.Scale = Vector3.One * Mathf.Max(0.05f, emerge * (1.0f + 0.08f * VfxKit.Bell(t - ImpactTime, 0.04f, 0.25f)));

        // Stepped countdown clockwork ticks
        float phase = t * 5.0f;
        float tickStep = Mathf.Floor(phase) + VfxKit.SmoothStep(0.70f, 0.96f, phase - Mathf.Floor(phase));
        _doomClockGear.Rotation = new Vector3(0.0f, -tickStep * (Mathf.Tau / 12.0f), 0.0f);

        _doomClockGearMat.AlbedoColor = new Color(0.10f, 0.02f, 0.18f, 0.94f * alpha);
        _doomClockGearMat.EmissionEnergyMultiplier = (1.65f + 0.8f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.22f)) * alpha;

        Color haloPrimary = new(_hexagramPalette.Primary.R, _hexagramPalette.Primary.G, _hexagramPalette.Primary.B, alpha);
        VfxPrimitives.SetShaderParam(_doomClockHalo, "progress", VfxKit.Clamp01(t / 0.38f));
        VfxPrimitives.SetShaderParam(_doomClockHalo, "primary_color", haloPrimary);
        VfxPrimitives.SetShaderParam(_doomClockHalo, "emission_strength", 1.6f * alpha);
    }

    private void UpdateScytheSlash(float t)
    {
        // Sweeps brutally downward from 0.78s through ImpactTime 0.95s, then lingers/dissolves into Phase 3 (until 1.78s)
        const float slashStart = 0.78f;
        const float slashSweepDur = 0.34f;

        if (_scytheSweepRoot is not null && _scytheArm is not null && _scytheShaftMat is not null && _scytheBladeMat is not null && _scytheEdgeMat is not null)
        {
            const float scytheAppear = 0.56f;
            const float scytheEnd = 1.50f;
            if (t < scytheAppear || t > scytheEnd)
            {
                _scytheSweepRoot.Visible = false;
            }
            else
            {
                float halfArc = Mathf.DegToRad(175.0f) * 0.5f;
                float sweepU = VfxKit.Clamp01((t - slashStart) / slashSweepDur);
                float arcAngle = Mathf.Lerp(-halfArc, halfArc, sweepU);
                float appearAlpha = VfxKit.SmoothStep(scytheAppear, scytheAppear + 0.14f, t);
                float disappearAlpha = 1.0f - VfxKit.SmoothStep(1.18f, scytheEnd, t);
                float scytheAlpha = appearAlpha * disappearAlpha;

                _scytheSweepRoot.Visible = scytheAlpha > 0.01f;
                _scytheArm.Rotation = new Vector3(0.0f, -arcAngle, 0.0f);

                _scytheShaftMat.AlbedoColor = new Color(0.04f, 0.01f, 0.07f, 0.96f * scytheAlpha);
                _scytheBladeMat.AlbedoColor = new Color(0.24f, 0.02f, 0.34f, 0.96f * scytheAlpha);
                _scytheBladeMat.EmissionEnergyMultiplier = 2.1f * scytheAlpha;
                _scytheEdgeMat.AlbedoColor = new Color(0.96f, 0.24f, 0.86f, scytheAlpha);
                _scytheEdgeMat.EmissionEnergyMultiplier = 2.8f * scytheAlpha;
            }
        }

        if (_reaperSlash is null || _reaperDarkShadowSlash is null)
        {
            return;
        }

        if (t < slashStart || t > 1.78f)
        {
            _reaperSlash.Visible = false;
            _reaperDarkShadowSlash.Visible = false;
            return;
        }

        float slashSweepU = VfxKit.Clamp01((t - slashStart) / slashSweepDur);
        float dissolveFade = 1.0f - VfxKit.SmoothStep(1.22f, 1.76f, t);
        float scaleGrow = Mathf.Lerp(0.95f, 1.12f, VfxKit.EaseOutCubic(VfxKit.Clamp01((t - slashStart) / 0.85f)));

        _reaperSlash.Visible = dissolveFade > 0.01f;
        _reaperSlash.Scale = Vector3.One * scaleGrow;
        VfxPrimitives.SetShaderParam(_reaperSlash, "progress", slashSweepU);
        VfxPrimitives.SetShaderParam(_reaperSlash, "alpha_scale", dissolveFade);

        float darkFade = dissolveFade * (1.0f - VfxKit.SmoothStep(1.10f, 1.55f, t));
        _reaperDarkShadowSlash.Visible = darkFade > 0.01f;
        _reaperDarkShadowSlash.Scale = Vector3.One * scaleGrow;
        if (_reaperDarkShadowSlash.MaterialOverride is StandardMaterial3D darkMat)
        {
            darkMat.AlbedoColor = new Color(
                _darkRingPalette.Core.R,
                _darkRingPalette.Core.G,
                _darkRingPalette.Core.B,
                darkFade * 0.92f);
            darkMat.EmissionEnergyMultiplier = 0.30f * darkFade;
        }
    }

    private void UpdateDoubleDarkRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_darkShockRingA is not null) _darkShockRingA.Visible = false;
            if (_darkShockRingB is not null) _darkShockRingB.Visible = false;
            if (_rimShockRing is not null) _rimShockRing.Visible = false;
            return;
        }

        float ageA = t - ImpactTime;
        if (_darkShockRingA is not null && _darkShockMatA is not null)
        {
            float u = VfxKit.Clamp01(ageA / 0.56f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.38f, 3.10f, VfxKit.EaseOutCubic(u));
            _darkShockRingA.Visible = u < 0.98f;
            _darkShockRingA.Scale = new Vector3(s, 1.0f, s);
            _darkShockMatA.AlbedoColor = new Color(
                _darkRingPalette.Core.R,
                _darkRingPalette.Core.G,
                _darkRingPalette.Core.B,
                alpha * 0.94f);
            _darkShockMatA.EmissionEnergyMultiplier = 0.35f * alpha;
        }

        float ageB = t - (ImpactTime + 0.11f);
        if (_darkShockRingB is not null && _darkShockMatB is not null)
        {
            if (ageB < 0.0f)
            {
                _darkShockRingB.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01(ageB / 0.54f);
                float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                float s = Mathf.Lerp(0.32f, 2.70f, VfxKit.EaseOutCubic(u));
                _darkShockRingB.Visible = u < 0.98f;
                _darkShockRingB.Scale = new Vector3(s, 1.0f, s);
                _darkShockMatB.AlbedoColor = new Color(
                    _darkRingPalette.Core.R,
                    _darkRingPalette.Core.G,
                    _darkRingPalette.Core.B,
                    alpha * 0.90f);
                _darkShockMatB.EmissionEnergyMultiplier = 0.35f * alpha;
            }
        }

        if (_rimShockRing is not null)
        {
            float u = VfxKit.Clamp01(ageA / 0.52f);
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            float s = Mathf.Lerp(0.45f, 3.25f, VfxKit.EaseOutCubic(u));
            _rimShockRing.Visible = u < 0.98f;
            _rimShockRing.Scale = new Vector3(s, 1.0f, s);
            ApplyAdditiveRing(_rimShockRing, _scythePalette.Core, alpha, 3.1f);
        }
    }

    private void UpdateSoulWisps(float t)
    {
        for (int i = 0; i < _soulWisps.Count; i++)
        {
            SoulWispRibbonSpec spec = _soulWisps[i];
            float startT = ImpactTime + spec.Delay;
            const float travelDur = 0.72f;

            if (t <= startT || t >= startT + travelDur + 0.12f)
            {
                spec.Node.Visible = false;
                continue;
            }

            float prog = VfxKit.Clamp01((t - startT) / travelDur);
            float headU = VfxKit.EaseOutCubic(prog);
            float tailU = VfxKit.EaseInCubic(VfxKit.Clamp01((prog - 0.18f) / 0.82f));
            if (headU - tailU < 0.02f)
            {
                spec.Node.Visible = false;
                continue;
            }

            spec.Node.Visible = true;
            for (int s = 0; s < SoulWispSamples; s++)
            {
                float frac = s / (float)(SoulWispSamples - 1);
                float u = Mathf.Lerp(tailU, headU, frac);
                float angle = spec.BaseAngle + spec.SpinDir * (u * Mathf.Tau * 1.85f + t * 2.5f);
                float r = spec.Radius * (1.0f + 0.55f * u);
                float y = (0.18f * _scale) + u * spec.MaxHeight;

                _wispBuffer[s] = Context.TargetPos + new Vector3(
                    Mathf.Cos(angle) * r,
                    y,
                    Mathf.Sin(angle) * r);
            }

            float fade = VfxKit.Span(prog, 0.0f, 1.0f, soft: 0.18f);
            VfxPrimitives.UpdateRibbon(spec.Node, _wispBuffer, 0.04f * _scale, 0.14f * _scale);
            VfxPrimitives.SetShaderParam(spec.Node, "alpha_scale", fade);
        }
    }

    private void UpdateParticlesAndLight(float t)
    {
        if (_darkMist is not null)
        {
            _darkMist.Emitting = t >= 0.08f && t <= 1.15f;
        }

        if (_hauntingMotes is not null)
        {
            _hauntingMotes.Emitting = t >= 1.08f && t <= 1.88f;
        }

        if (_dynamicLight is not null)
        {
            float omenGlow = VfxKit.SmoothStep(0.0f, 0.65f, t) * 2.0f;
            float cleaveSpike = VfxKit.Bell(t - ImpactTime, 0.03f, 0.34f) * 4.6f;
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.50f, Duration, t);
            _dynamicLight.LightEnergy = (omenGlow + cleaveSpike) * fadeOut;
        }
    }

    private static void ApplyAdditiveRing(MeshInstance3D ring, Color tint, float alpha, float baseEmission)
    {
        if (ring.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(tint.R, tint.G, tint.B, VfxKit.Clamp01(alpha));
            std.EmissionEnergyMultiplier = baseEmission * VfxKit.Clamp01(alpha);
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
