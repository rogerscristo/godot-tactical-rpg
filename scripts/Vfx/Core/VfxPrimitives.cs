using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Procedural 3D mesh, shader-material, texture, particle, and dynamic-light factory for VFX effects.
/// </summary>
public static class VfxPrimitives
{
    private const string ShaderDir = "res://assets/shaders/vfx/";
    private const int TextureSize = 64;

    private static readonly Dictionary<string, Shader?> ShaderCache = new();
    private static ImageTexture? _softGlowTex;
    private static ImageTexture? _starSparkTex;
    private static ImageTexture? _smokeTex;
    private static ImageTexture? _ringTex;

    /// <summary>
    /// Returns a cached 64x64 soft radial glow sprite texture.
    /// </summary>
    public static ImageTexture GetSoftGlowTexture()
    {
        if (_softGlowTex is not null)
        {
            return _softGlowTex;
        }

        Image img = Image.CreateEmpty(TextureSize, TextureSize, false, Image.Format.Rgba8);
        float half = (TextureSize - 1) * 0.5f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float falloff = VfxKit.Clamp01(1.0f - r);
                float alpha = falloff * falloff * (0.65f + 0.35f * falloff);
                float core = Mathf.Exp(-r * r * 6.5f);
                float lum = Mathf.Clamp(0.8f + 0.2f * core, 0.0f, 1.0f);
                img.SetPixel(x, y, new Color(lum, lum, lum, alpha));
            }
        }

        _softGlowTex = ImageTexture.CreateFromImage(img);
        return _softGlowTex;
    }

    /// <summary>
    /// Returns a cached 64x64 sharp 4-point star sparkle texture.
    /// </summary>
    public static ImageTexture GetStarSparkTexture()
    {
        if (_starSparkTex is not null)
        {
            return _starSparkTex;
        }

        Image img = Image.CreateEmpty(TextureSize, TextureSize, false, Image.Format.Rgba8);
        float half = (TextureSize - 1) * 0.5f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float edgeMask = VfxKit.Clamp01(1.0f - r);

                float spikeH = Mathf.Exp(-Mathf.Abs(dy) * 14.0f) * Mathf.Exp(-Mathf.Abs(dx) * 2.2f);
                float spikeV = Mathf.Exp(-Mathf.Abs(dx) * 14.0f) * Mathf.Exp(-Mathf.Abs(dy) * 2.2f);
                float core = Mathf.Exp(-r * r * 14.0f);
                float alpha = VfxKit.Clamp01((spikeH + spikeV + core) * edgeMask);
                img.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, alpha));
            }
        }

        _starSparkTex = ImageTexture.CreateFromImage(img);
        return _starSparkTex;
    }

    /// <summary>
    /// Returns a cached 64x64 organic wispy smoke puff texture.
    /// </summary>
    public static ImageTexture GetSmokeTexture()
    {
        if (_smokeTex is not null)
        {
            return _smokeTex;
        }

        Image img = Image.CreateEmpty(TextureSize, TextureSize, false, Image.Format.Rgba8);
        float half = (TextureSize - 1) * 0.5f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                float lobe = 0.84f
                    + 0.12f * Mathf.Sin(angle * 3.0f + 0.7f)
                    + 0.08f * Mathf.Cos(angle * 5.0f - 1.1f)
                    + 0.06f * Mathf.Sin((dx * 5.3f) + Mathf.Cos(dy * 4.7f));
                float baseMask = VfxKit.SmoothStep(1.0f, 0.25f, r / Mathf.Max(0.4f, lobe));
                float wisp = 0.72f + 0.28f * Mathf.Sin(dx * 6.0f + dy * 5.0f);
                float alpha = VfxKit.Clamp01(baseMask * wisp * 0.85f);
                img.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, alpha));
            }
        }

        _smokeTex = ImageTexture.CreateFromImage(img);
        return _smokeTex;
    }

    /// <summary>
    /// Returns a cached 64x64 crisp glowing ring texture.
    /// </summary>
    public static ImageTexture GetRingTexture()
    {
        if (_ringTex is not null)
        {
            return _ringTex;
        }

        Image img = Image.CreateEmpty(TextureSize, TextureSize, false, Image.Format.Rgba8);
        float half = (TextureSize - 1) * 0.5f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float dist = Mathf.Abs(r - 0.74f);
                float ring = Mathf.Exp(-dist * dist * 95.0f);
                float outerFade = VfxKit.Clamp01(1.0f - VfxKit.SmoothStep(0.88f, 1.0f, r));
                float alpha = VfxKit.Clamp01(ring * outerFade);
                img.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, alpha));
            }
        }

        _ringTex = ImageTexture.CreateFromImage(img);
        return _ringTex;
    }

    /// <summary>
    /// Creates an animated energy material using <c>vfx_energy_scroll.gdshader</c> or an emissive fallback.
    /// </summary>
    public static Material CreateEnergyMaterial(
        VfxPalette palette,
        float emission = 2.4f,
        float noiseScale = 4.0f,
        Vector2? scroll = null,
        float displaceAmp = 0.06f,
        float fresnelPower = 2.0f)
    {
        Vector2 scrollVec = scroll ?? new Vector2(0.4f, -1.2f);
        Shader? shader = LoadShader("vfx_energy_scroll.gdshader");
        if (shader is not null)
        {
            ShaderMaterial mat = new() { Shader = shader };
            mat.SetShaderParameter("core_color", palette.Core);
            mat.SetShaderParameter("primary_color", palette.Primary);
            mat.SetShaderParameter("secondary_color", palette.Secondary);
            mat.SetShaderParameter("emission_strength", emission);
            mat.SetShaderParameter("noise_scale", noiseScale);
            mat.SetShaderParameter("scroll_speed", scrollVec);
            mat.SetShaderParameter("displace_amp", displaceAmp);
            mat.SetShaderParameter("fresnel_power", fresnelPower);
            mat.SetShaderParameter("alpha_scale", 0.92f);
            mat.SetShaderParameter("dissolve", 0.0f);
            return mat;
        }

        return CreateEmissiveMaterial(palette.Primary, emission, additive: true, unshaded: true);
    }

    /// <summary>
    /// Creates a horizontal arcane rune seal elevated slightly above Y=0 using <c>vfx_rune_seal.gdshader</c>.
    /// </summary>
    public static MeshInstance3D CreateRuneSeal(
        float radius,
        VfxPalette palette,
        int starPoints = 6,
        float spinSpeed = 0.9f,
        float emission = 2.6f)
    {
        float diameter = Mathf.Max(0.1f, radius * 2.0f);
        PlaneMesh quad = new()
        {
            Size = new Vector2(diameter, diameter)
        };

        Material mat;
        Shader? shader = LoadShader("vfx_rune_seal.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("core_color", palette.Core);
            sm.SetShaderParameter("primary_color", palette.Primary);
            sm.SetShaderParameter("star_points", (float)starPoints);
            sm.SetShaderParameter("spin_speed", spinSpeed);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("progress", 1.0f);
            mat = sm;
        }
        else
        {
            StandardMaterial3D fallback = CreateEmissiveMaterial(palette.Primary, emission, additive: true, unshaded: true);
            fallback.AlbedoTexture = GetRingTexture();
            fallback.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            mat = fallback;
        }

        return new MeshInstance3D
        {
            Mesh = quad,
            MaterialOverride = mat,
            Position = new Vector3(0.0f, 0.06f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a horizontal ground mark elevated slightly above Y=0 using <c>vfx_ground_mark.gdshader</c>.
    /// </summary>
    public static MeshInstance3D CreateGroundMark(
        float radius,
        VfxPalette palette,
        int patternType = 0,
        float emission = 1.8f)
    {
        float diameter = Mathf.Max(0.1f, radius * 2.0f);
        PlaneMesh quad = new()
        {
            Size = new Vector2(diameter, diameter)
        };

        Material mat;
        Shader? shader = LoadShader("vfx_ground_mark.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("primary_color", palette.Primary);
            sm.SetShaderParameter("edge_color", palette.Core);
            sm.SetShaderParameter("dark_color", palette.DarkAccent);
            sm.SetShaderParameter("pattern_type", patternType);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("progress", 1.0f);
            sm.SetShaderParameter("fade", 1.0f);
            mat = sm;
        }
        else
        {
            StandardMaterial3D fallback = CreateEmissiveMaterial(palette.Secondary, emission * 0.8f, additive: false, unshaded: true);
            fallback.AlbedoTexture = GetSoftGlowTexture();
            fallback.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            mat = fallback;
        }

        return new MeshInstance3D
        {
            Mesh = quad,
            MaterialOverride = mat,
            Position = new Vector3(0.0f, 0.045f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a flat procedural shockwave annulus in the XZ plane with additive emissive material.
    /// </summary>
    public static MeshInstance3D CreateShockRing(
        float innerRadius,
        float outerRadius,
        VfxPalette palette,
        float emission = 2.6f)
    {
        float r0 = Mathf.Max(0.01f, innerRadius);
        float r1 = Mathf.Max(r0 + 0.02f, outerRadius);
        const int segments = 40;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < segments; i++)
        {
            float u0 = i / (float)segments;
            float u1 = (i + 1) / (float)segments;
            float a0 = u0 * Mathf.Tau;
            float a1 = u1 * Mathf.Tau;

            Vector3 i0 = new(Mathf.Cos(a0) * r0, 0.0f, Mathf.Sin(a0) * r0);
            Vector3 o0 = new(Mathf.Cos(a0) * r1, 0.0f, Mathf.Sin(a0) * r1);
            Vector3 i1 = new(Mathf.Cos(a1) * r0, 0.0f, Mathf.Sin(a1) * r0);
            Vector3 o1 = new(Mathf.Cos(a1) * r1, 0.0f, Mathf.Sin(a1) * r1);

            Color innerCol = palette.Core;
            Color outerCol = new(palette.Primary.R, palette.Primary.G, palette.Primary.B, 0.25f);

            AddVertex(st, i0, Vector3.Up, new Vector2(u0, 0.0f), innerCol);
            AddVertex(st, o0, Vector3.Up, new Vector2(u0, 1.0f), outerCol);
            AddVertex(st, o1, Vector3.Up, new Vector2(u1, 1.0f), outerCol);

            AddVertex(st, i0, Vector3.Up, new Vector2(u0, 0.0f), innerCol);
            AddVertex(st, o1, Vector3.Up, new Vector2(u1, 1.0f), outerCol);
            AddVertex(st, i1, Vector3.Up, new Vector2(u1, 0.0f), innerCol);
        }

        ArrayMesh mesh = st.Commit();
        StandardMaterial3D mat = CreateEmissiveMaterial(palette.Primary, emission, additive: true, unshaded: true);
        mat.VertexColorUseAsAlbedo = true;
        mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates an energy-material sphere mesh.
    /// </summary>
    public static MeshInstance3D CreateEnergySphere(
        float radius,
        VfxPalette palette,
        float emission = 2.5f,
        float displaceAmp = 0.08f)
    {
        float r = Mathf.Max(0.05f, radius);
        SphereMesh mesh = new()
        {
            Radius = r,
            Height = r * 2.0f,
            RadialSegments = 36,
            Rings = 20
        };

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = CreateEnergyMaterial(palette, emission, 4.0f, null, displaceAmp),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates an open-ended energy cylinder/cone mesh.
    /// </summary>
    public static MeshInstance3D CreateEnergyCylinder(
        float topRadius,
        float bottomRadius,
        float height,
        VfxPalette palette,
        float emission = 2.5f,
        Vector2? scroll = null)
    {
        CylinderMesh mesh = new()
        {
            TopRadius = Mathf.Max(0.01f, topRadius),
            BottomRadius = Mathf.Max(0.01f, bottomRadius),
            Height = Mathf.Max(0.05f, height),
            RadialSegments = 24,
            Rings = 16,
            CapTop = false,
            CapBottom = false
        };

        Material mat = CreateEnergyMaterial(palette, emission, 4.0f, scroll ?? new Vector2(0.0f, -1.8f), 0.06f);
        if (mat is ShaderMaterial sm)
        {
            sm.SetShaderParameter("vertical_fade", 0.26f);
        }
        else if (mat is StandardMaterial3D std)
        {
            std.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        }

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a curved 3D crescent slash arc ribbon in the XZ plane using <c>vfx_slash_arc.gdshader</c>.
    /// </summary>
    public static MeshInstance3D CreateSlashArc(
        float radius,
        float arcAngleDeg,
        float thickness,
        VfxPalette palette,
        float emission = 3.2f)
    {
        float rMid = Mathf.Max(0.15f, radius);
        float halfArc = Mathf.DegToRad(Mathf.Clamp(arcAngleDeg, 10.0f, 350.0f)) * 0.5f;
        float halfThick = Mathf.Max(0.02f, thickness * 0.5f);
        const int segments = 28;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < segments; i++)
        {
            float u0 = i / (float)segments;
            float u1 = (i + 1) / (float)segments;
            float a0 = Mathf.Lerp(-halfArc, halfArc, u0);
            float a1 = Mathf.Lerp(-halfArc, halfArc, u1);

            float taper0 = Mathf.Sin(Mathf.Pi * u0);
            float taper1 = Mathf.Sin(Mathf.Pi * u1);
            float w0 = halfThick * (0.15f + 0.85f * taper0);
            float w1 = halfThick * (0.15f + 0.85f * taper1);

            Vector3 dir0 = new(Mathf.Sin(a0), 0.0f, -Mathf.Cos(a0));
            Vector3 dir1 = new(Mathf.Sin(a1), 0.0f, -Mathf.Cos(a1));

            Vector3 inner0 = dir0 * Mathf.Max(0.04f, rMid - w0);
            Vector3 outer0 = dir0 * (rMid + w0);
            Vector3 inner1 = dir1 * Mathf.Max(0.04f, rMid - w1);
            Vector3 outer1 = dir1 * (rMid + w1);

            Color cInner0 = new(palette.Secondary.R, palette.Secondary.G, palette.Secondary.B, 0.35f * taper0);
            Color cOuter0 = new(palette.Core.R, palette.Core.G, palette.Core.B, taper0);
            Color cInner1 = new(palette.Secondary.R, palette.Secondary.G, palette.Secondary.B, 0.35f * taper1);
            Color cOuter1 = new(palette.Core.R, palette.Core.G, palette.Core.B, taper1);

            AddVertex(st, inner0, Vector3.Up, new Vector2(u0, 0.0f), cInner0);
            AddVertex(st, outer0, Vector3.Up, new Vector2(u0, 1.0f), cOuter0);
            AddVertex(st, outer1, Vector3.Up, new Vector2(u1, 1.0f), cOuter1);

            AddVertex(st, inner0, Vector3.Up, new Vector2(u0, 0.0f), cInner0);
            AddVertex(st, outer1, Vector3.Up, new Vector2(u1, 1.0f), cOuter1);
            AddVertex(st, inner1, Vector3.Up, new Vector2(u1, 0.0f), cInner1);
        }

        ArrayMesh mesh = st.Commit();

        Material mat;
        Shader? shader = LoadShader("vfx_slash_arc.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("core_color", palette.Core);
            sm.SetShaderParameter("primary_color", palette.Primary);
            sm.SetShaderParameter("secondary_color", palette.Secondary);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("progress", 0.5f);
            sm.SetShaderParameter("alpha_scale", 1.0f);
            mat = sm;
        }
        else
        {
            StandardMaterial3D fallback = CreateEmissiveMaterial(palette.Core, emission, additive: true, unshaded: true);
            fallback.VertexColorUseAsAlbedo = true;
            fallback.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            mat = fallback;
        }

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a hexagonal energy barrier dome using <c>vfx_shield_dome.gdshader</c>.
    /// </summary>
    public static MeshInstance3D CreateShieldDome(
        float radius,
        VfxPalette palette,
        float hexScale = 8.0f,
        float emission = 2.1f)
    {
        float r = Mathf.Max(0.1f, radius);
        SphereMesh mesh = new()
        {
            Radius = r,
            Height = r * 2.0f,
            RadialSegments = 36,
            Rings = 20
        };

        Material mat;
        Shader? shader = LoadShader("vfx_shield_dome.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("core_color", palette.Core);
            sm.SetShaderParameter("primary_color", palette.Primary);
            sm.SetShaderParameter("hex_scale", hexScale);
            sm.SetShaderParameter("fresnel_power", 3.4f);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_scale", 0.68f);
            sm.SetShaderParameter("dissolve", 0.0f);
            mat = sm;
        }
        else
        {
            Color col = new(palette.Primary.R, palette.Primary.G, palette.Primary.B, 0.35f);
            StandardMaterial3D fallback = CreateEmissiveMaterial(col, emission * 0.7f, additive: true, unshaded: true);
            fallback.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            mat = fallback;
        }

        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a glossy crystalline material using <c>vfx_crystal_spike.gdshader</c> or a translucent emissive fallback.
    /// </summary>
    public static Material CreateCrystalMaterial(VfxPalette palette, float alpha = 0.92f, float emission = 1.6f)
    {
        Shader? shader = LoadShader("vfx_crystal_spike.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("base_color", palette.Secondary);
            sm.SetShaderParameter("rim_color", palette.Primary);
            sm.SetShaderParameter("core_color", palette.Core);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("alpha_val", alpha);
            sm.SetShaderParameter("dissolve", 0.0f);
            return sm;
        }

        return new StandardMaterial3D
        {
            AlbedoColor = new Color(palette.Primary.R, palette.Primary.G, palette.Primary.B, alpha),
            EmissionEnabled = true,
            Emission = palette.Core,
            EmissionEnergyMultiplier = emission * 0.55f,
            Roughness = 0.14f,
            Metallic = 0.25f,
            Transparency = alpha < 0.99f
                ? BaseMaterial3D.TransparencyEnum.Alpha
                : BaseMaterial3D.TransparencyEnum.Disabled
        };
    }

    /// <summary>
    /// Creates a faceted crystal spike / lance <see cref="ArrayMesh"/> rising along +Y from Y=0.
    /// </summary>
    public static ArrayMesh CreateCrystalSpikeMesh(float radius = 0.22f, float height = 1.4f, int sides = 6)
    {
        int n = Math.Max(3, sides);
        float r = Mathf.Max(0.03f, radius);
        float h = Mathf.Max(0.15f, height);

        float yBase = 0.0f;
        float yChamfer = h * 0.18f;
        float yShoulder = h * 0.68f;
        float yTip = h;

        float rBase = r * 0.68f;
        float rChamfer = r;
        float rShoulder = r * 0.82f;

        Vector3 baseCenter = new(0.0f, yBase, 0.0f);
        Vector3 tip = new(0.0f, yTip, 0.0f);

        Vector3[] ringBase = new Vector3[n];
        Vector3[] ringChamfer = new Vector3[n];
        Vector3[] ringShoulder = new Vector3[n];

        for (int i = 0; i < n; i++)
        {
            float angle = (i / (float)n) * Mathf.Tau;
            float twist = ((i % 2) == 0 ? 1.0f : 0.92f);
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            ringBase[i] = new Vector3(c * rBase, yBase, s * rBase);
            ringChamfer[i] = new Vector3(c * rChamfer * twist, yChamfer, s * rChamfer * twist);
            ringShoulder[i] = new Vector3(c * rShoulder * twist, yShoulder, s * rShoulder * twist);
        }

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;

            // Bottom cap
            AddFlatTriangle(st, baseCenter, ringBase[next], ringBase[i], new Vector2(0.5f, 0.0f));
            // Lower chamfer
            AddFlatQuad(st, ringBase[i], ringBase[next], ringChamfer[next], ringChamfer[i], 0.0f, 0.2f);
            // Mid shaft
            AddFlatQuad(st, ringChamfer[i], ringChamfer[next], ringShoulder[next], ringShoulder[i], 0.2f, 0.7f);
            // Upper spire
            AddFlatTriangle(st, ringShoulder[i], ringShoulder[next], tip, new Vector2(i / (float)n, 0.7f));
        }

        return st.Commit();
    }

    /// <summary>
    /// Creates a stylized faceted greatsword / spirit blade <see cref="ArrayMesh"/> extending from hilt Y=0 to tip Y=length.
    /// </summary>
    public static ArrayMesh CreateSwordMesh(float length = 1.4f, float width = 0.18f)
    {
        float len = Mathf.Max(0.3f, length);
        float halfW = Mathf.Max(0.03f, width * 0.5f);
        float guardY = len * 0.20f;
        float shoulderY = len * 0.80f;
        float gripR = halfW * 0.28f;
        float spineZ = halfW * 0.42f;
        float guardHalfW = halfW * 2.2f;
        float guardHalfH = len * 0.025f;
        float guardHalfZ = halfW * 0.55f;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Pommel & grip (octagonal/square prism)
        AddBox(st, new Vector3(0.0f, len * 0.02f, 0.0f), new Vector3(gripR * 1.6f, len * 0.04f, gripR * 1.6f));
        AddBox(st, new Vector3(0.0f, guardY * 0.5f, 0.0f), new Vector3(gripR, guardY * 0.9f, gripR));

        // Crossguard
        AddBox(st, new Vector3(0.0f, guardY, 0.0f), new Vector3(guardHalfW * 2.0f, guardHalfH * 2.0f, guardHalfZ * 2.0f));

        // Diamond cross-section blade
        Vector3 bLeft = new(-halfW, guardY + guardHalfH, 0.0f);
        Vector3 bRight = new(halfW, guardY + guardHalfH, 0.0f);
        Vector3 bFront = new(0.0f, guardY + guardHalfH, spineZ);
        Vector3 bBack = new(0.0f, guardY + guardHalfH, -spineZ);

        float tipWidth = halfW * 0.62f;
        float tipSpine = spineZ * 0.72f;
        Vector3 sLeft = new(-tipWidth, shoulderY, 0.0f);
        Vector3 sRight = new(tipWidth, shoulderY, 0.0f);
        Vector3 sFront = new(0.0f, shoulderY, tipSpine);
        Vector3 sBack = new(0.0f, shoulderY, -tipSpine);

        Vector3 tip = new(0.0f, len, 0.0f);

        // 4 beveled faces from guard to shoulder
        AddFlatQuad(st, bLeft, bFront, sFront, sLeft, 0.2f, 0.8f);
        AddFlatQuad(st, bFront, bRight, sRight, sFront, 0.2f, 0.8f);
        AddFlatQuad(st, bRight, bBack, sBack, sRight, 0.2f, 0.8f);
        AddFlatQuad(st, bBack, bLeft, sLeft, sBack, 0.2f, 0.8f);

        // 4 beveled faces from shoulder to tip
        AddFlatTriangle(st, sLeft, sFront, tip, new Vector2(0.0f, 0.8f));
        AddFlatTriangle(st, sFront, sRight, tip, new Vector2(0.3f, 0.8f));
        AddFlatTriangle(st, sRight, sBack, tip, new Vector2(0.6f, 0.8f));
        AddFlatTriangle(st, sBack, sLeft, tip, new Vector2(0.9f, 0.8f));

        return st.Commit();
    }

    /// <summary>
    /// Creates a jagged faceted basalt/meteor rock <see cref="ArrayMesh"/> centered at the origin.
    /// </summary>
    public static ArrayMesh CreateRockMesh(float radius = 0.4f, int seed = 1)
    {
        float r = Mathf.Max(0.05f, radius);
        const float phi = 1.61803398875f;

        Vector3[] baseVerts =
        {
            new(-1, phi, 0), new(1, phi, 0), new(-1, -phi, 0), new(1, -phi, 0),
            new(0, -1, phi), new(0, 1, phi), new(0, -1, -phi), new(0, 1, -phi),
            new(phi, 0, -1), new(phi, 0, 1), new(-phi, 0, -1), new(-phi, 0, 1)
        };

        int[][] faces =
        {
            new[] { 0, 11, 5 }, new[] { 0, 5, 1 }, new[] { 0, 1, 7 }, new[] { 0, 7, 10 }, new[] { 0, 10, 11 },
            new[] { 1, 5, 9 }, new[] { 5, 11, 4 }, new[] { 11, 10, 2 }, new[] { 10, 7, 6 }, new[] { 7, 1, 8 },
            new[] { 3, 9, 4 }, new[] { 3, 4, 2 }, new[] { 3, 2, 6 }, new[] { 3, 6, 8 }, new[] { 3, 8, 9 },
            new[] { 4, 9, 5 }, new[] { 2, 4, 11 }, new[] { 6, 2, 10 }, new[] { 8, 6, 7 }, new[] { 9, 8, 1 }
        };

        Vector3[] displaced = new Vector3[baseVerts.Length];
        for (int i = 0; i < baseVerts.Length; i++)
        {
            Vector3 n = baseVerts[i].Normalized();
            float jitter = 0.72f + 0.56f * VfxKit.Hash(seed, i, 17);
            float squash = 0.85f + 0.30f * VfxKit.Hash(seed, i, 53);
            displaced[i] = new Vector3(n.X * jitter, n.Y * jitter * squash, n.Z * jitter) * r;
        }

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        foreach (int[] f in faces)
        {
            Vector3 v0 = displaced[f[0]];
            Vector3 v1 = displaced[f[1]];
            Vector3 v2 = displaced[f[2]];
            Vector3 mid = ((v0 + v1 + v2) / 3.0f).Normalized();
            float bump = 0.82f + 0.36f * VfxKit.Hash(seed, f[0] + f[1] * 7, f[2]);
            Vector3 apex = mid * (r * bump);

            AddFlatTriangle(st, v0, v1, apex, new Vector2(0.5f, 0.5f));
            AddFlatTriangle(st, v1, v2, apex, new Vector2(0.5f, 0.5f));
            AddFlatTriangle(st, v2, v0, apex, new Vector2(0.5f, 0.5f));
        }

        return st.Commit();
    }

    /// <summary>
    /// Creates a procedural clockwork gear <see cref="ArrayMesh"/> in the XZ plane with toothed outer rim and spokes.
    /// </summary>
    public static ArrayMesh CreateGearMesh(
        float outerRadius = 1.0f,
        float innerRadius = 0.65f,
        int teeth = 12,
        float thickness = 0.08f)
    {
        int toothCount = Math.Max(4, teeth);
        float rOuter = Mathf.Max(0.2f, outerRadius);
        float rRoot = Mathf.Lerp(innerRadius, rOuter, 0.72f);
        float rInner = Mathf.Clamp(innerRadius, 0.08f, rRoot - 0.04f);
        float rHub = Mathf.Max(0.05f, rInner * 0.32f);
        float halfY = Mathf.Max(0.01f, thickness * 0.5f);

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Outer ring + teeth
        for (int i = 0; i < toothCount; i++)
        {
            float baseAngle = (i / (float)toothCount) * Mathf.Tau;
            float step = Mathf.Tau / toothCount;

            float a0 = baseAngle;
            float a1 = baseAngle + step * 0.28f;
            float a2 = baseAngle + step * 0.42f;
            float a3 = baseAngle + step * 0.72f;
            float a4 = baseAngle + step * 0.86f;
            float a5 = baseAngle + step;

            AddGearArcSegment(st, a0, a1, rInner, rRoot, halfY);
            AddGearArcSegment(st, a1, a2, rInner, rOuter, halfY);
            AddGearArcSegment(st, a2, a3, rInner, rOuter, halfY);
            AddGearArcSegment(st, a3, a4, rInner, rRoot, halfY);
            AddGearArcSegment(st, a4, a5, rInner, rRoot, halfY);
        }

        // Inner hub + 4 radial spokes
        const int hubSegs = 24;
        for (int i = 0; i < hubSegs; i++)
        {
            float a0 = (i / (float)hubSegs) * Mathf.Tau;
            float a1 = ((i + 1) / (float)hubSegs) * Mathf.Tau;
            AddGearArcSegment(st, a0, a1, rHub * 0.35f, rHub, halfY);
        }

        float spokeWidth = Mathf.Max(0.03f, (rOuter - rInner) * 0.35f);
        float spokeLen = rInner - rHub * 0.85f;
        float spokeMid = rHub * 0.85f + spokeLen * 0.5f;
        for (int s = 0; s < 4; s++)
        {
            float angle = s * Mathf.Pi * 0.5f;
            Vector3 center = new(Mathf.Cos(angle) * spokeMid, 0.0f, Mathf.Sin(angle) * spokeMid);
            Vector3 size = (s % 2 == 0)
                ? new Vector3(spokeLen, halfY * 1.6f, spokeWidth)
                : new Vector3(spokeWidth, halfY * 1.6f, spokeLen);
            AddBox(st, center, size);
        }

        return st.Commit();
    }

    /// <summary>
    /// Creates a stylized arrow/spear <see cref="ArrayMesh"/> pointing along -Z (for direct use with LookAt).
    /// </summary>
    public static ArrayMesh CreateArrowMesh(float length = 0.85f)
    {
        float len = Mathf.Max(0.25f, length);
        float halfLen = len * 0.5f;
        float shaftR = len * 0.055f;
        float headW = len * 0.14f;
        float headStart = -halfLen + len * 0.26f;
        float tipZ = -halfLen;
        float tailZ = halfLen;

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Shaft
        AddBox(st, new Vector3(0.0f, 0.0f, len * 0.08f), new Vector3(shaftR * 2.0f, shaftR * 2.0f, len * 0.82f));

        // Broadhead (4-sided pyramid pointing to -Z)
        Vector3 tip = new(0.0f, 0.0f, tipZ);
        Vector3 hLeft = new(-headW, 0.0f, headStart);
        Vector3 hRight = new(headW, 0.0f, headStart);
        Vector3 hTop = new(0.0f, headW * 0.45f, headStart);
        Vector3 hBottom = new(0.0f, -headW * 0.45f, headStart);

        AddFlatTriangle(st, hLeft, hTop, tip, Vector2.Zero);
        AddFlatTriangle(st, hTop, hRight, tip, Vector2.Zero);
        AddFlatTriangle(st, hRight, hBottom, tip, Vector2.Zero);
        AddFlatTriangle(st, hBottom, hLeft, tip, Vector2.Zero);
        AddFlatTriangle(st, hLeft, hBottom, hRight, Vector2.Zero);
        AddFlatTriangle(st, hLeft, hRight, hTop, Vector2.Zero);

        // Fletching fins at +Z tail
        float finLen = len * 0.25f;
        float finW = headW * 1.15f;
        AddBox(st, new Vector3(0.0f, 0.0f, tailZ - finLen * 0.5f), new Vector3(finW * 1.8f, shaftR * 0.5f, finLen));
        AddBox(st, new Vector3(0.0f, 0.0f, tailZ - finLen * 0.5f), new Vector3(shaftR * 0.5f, finW * 1.8f, finLen));

        return st.Commit();
    }

    /// <summary>
    /// Creates an animated beam/ribbon material using <c>vfx_beam_ribbon.gdshader</c> or an additive fallback.
    /// </summary>
    public static Material CreateBeamMaterial(
        VfxPalette palette,
        float emission = 3.2f,
        float scrollSpeed = 4.5f,
        float jitterAmp = 0.12f)
    {
        Shader? shader = LoadShader("vfx_beam_ribbon.gdshader");
        if (shader is not null)
        {
            ShaderMaterial sm = new() { Shader = shader };
            sm.SetShaderParameter("core_color", palette.Core);
            sm.SetShaderParameter("primary_color", palette.Primary);
            sm.SetShaderParameter("secondary_color", palette.Secondary);
            sm.SetShaderParameter("emission_strength", emission);
            sm.SetShaderParameter("scroll_speed", scrollSpeed);
            sm.SetShaderParameter("jitter_amp", jitterAmp);
            sm.SetShaderParameter("alpha_scale", 1.0f);
            return sm;
        }

        StandardMaterial3D fallback = CreateEmissiveMaterial(palette.Core, emission, additive: true, unshaded: true);
        fallback.VertexColorUseAsAlbedo = true;
        fallback.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return fallback;
    }

    /// <summary>
    /// Creates a dynamic <see cref="ImmediateMesh"/> ribbon node configured with a beam material.
    /// </summary>
    public static MeshInstance3D CreateDynamicRibbon(
        VfxPalette palette,
        float emission = 3.2f,
        float jitterAmp = 0.08f)
    {
        return new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = CreateBeamMaterial(palette, emission, 4.5f, jitterAmp),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Rebuilds a double-sided cross-quad ribbon along local-space <paramref name="points"/>.
    /// </summary>
    public static void UpdateRibbon(
        MeshInstance3D meshNode,
        ReadOnlySpan<Vector3> points,
        float widthStart,
        float widthEnd,
        Vector3? cameraPos = null)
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
        Vector3 cam = cameraPos ?? Vector3.Zero;

        // Pass 1: primary camera/up-aligned strip; Pass 2: orthogonal cross strip for 3D volume at any angle.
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

                Vector3 refVec = cameraPos.HasValue && (cam - p).LengthSquared() > 1e-5f
                    ? (cam - p).Normalized()
                    : (Mathf.Abs(tangent.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up);

                Vector3 sideA = tangent.Cross(refVec);
                if (sideA.LengthSquared() < 1e-6f)
                {
                    sideA = VfxKit.HorizontalPerpendicular(tangent);
                }
                else
                {
                    sideA = sideA.Normalized();
                }

                Vector3 side = plane == 0 ? sideA : tangent.Cross(sideA).Normalized();
                float halfWidth = Mathf.Lerp(widthStart, widthEnd, u) * 0.5f;
                float alpha = 1.0f - 0.15f * u;
                Color col = new(1.0f, 1.0f, 1.0f, alpha);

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

    /// <summary>
    /// Creates a true 3D torus ring mesh that preserves visible thickness even when viewed edge-on.
    /// </summary>
    public static MeshInstance3D CreateTorusRing(
        float radius,
        float tubeRadius,
        VfxPalette palette,
        float emission = 2.0f)
    {
        float rOuter = Mathf.Max(0.12f, radius);
        float rInner = Mathf.Max(0.04f, rOuter - Mathf.Max(0.02f, tubeRadius * 2.0f));
        TorusMesh mesh = new()
        {
            InnerRadius = rInner,
            OuterRadius = rOuter,
            Rings = 36,
            RingSegments = 12
        };

        StandardMaterial3D mat = CreateEmissiveMaterial(palette.Primary, emission, additive: true, unshaded: true);
        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    /// <summary>
    /// Creates a mix-blended dark obsidian core material with priority so additive outer shells do not wash it out.
    /// </summary>
    public static StandardMaterial3D CreateDarkCoreMaterial(Color darkColor, Color rimColor, float alpha = 0.96f)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = new Color(darkColor.R, darkColor.G, darkColor.B, alpha),
            EmissionEnabled = true,
            Emission = rimColor * 0.12f,
            EmissionEnergyMultiplier = 0.4f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            RenderPriority = 1
        };
    }

    /// <summary>
    /// Creates a mix-blended dark/colored smoke or toxic miasma material that reads cleanly over sunlit tiles.
    /// </summary>
    public static StandardMaterial3D CreateSmokePuffMaterial(Color bodyColor, Color rimColor, float alpha = 0.82f)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = new Color(bodyColor.R, bodyColor.G, bodyColor.B, alpha),
            EmissionEnabled = true,
            Emission = rimColor,
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.92f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix
        };
    }

    /// <summary>
    /// Creates an emissive <see cref="StandardMaterial3D"/> with optional additive blending and unshaded mode.
    /// </summary>
    public static StandardMaterial3D CreateEmissiveMaterial(
        Color color,
        float emissionEnergy = 2.2f,
        bool additive = true,
        bool unshaded = true)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = emissionEnergy,
            ShadingMode = unshaded
                ? BaseMaterial3D.ShadingModeEnum.Unshaded
                : BaseMaterial3D.ShadingModeEnum.PerPixel,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive
                ? BaseMaterial3D.BlendModeEnum.Add
                : BaseMaterial3D.BlendModeEnum.Mix,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };
    }

    /// <summary>
    /// Creates a one-shot <see cref="CpuParticles3D"/> burst with procedural glow/star sprite and alpha fade-out.
    /// </summary>
    public static CpuParticles3D CreateParticleBurst(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Color startColor,
        Color endColor,
        Vector3 gravity,
        float spread = 180.0f,
        bool starSprite = false,
        bool additive = true)
    {
        return BuildParticles(
            count,
            lifetime,
            speedMin,
            speedMax,
            scaleMin,
            scaleMax,
            startColor,
            endColor,
            gravity,
            Vector3.Up,
            spread,
            oneShot: true,
            explosiveness: 0.92f,
            starSprite,
            additive);
    }

    /// <summary>
    /// Creates a continuous looping <see cref="CpuParticles3D"/> emitter with procedural glow/star sprite.
    /// </summary>
    public static CpuParticles3D CreateContinuousParticles(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Color startColor,
        Color endColor,
        Vector3 gravity,
        Vector3 direction,
        float spread = 45.0f,
        bool starSprite = false,
        bool additive = true)
    {
        return BuildParticles(
            count,
            lifetime,
            speedMin,
            speedMax,
            scaleMin,
            scaleMax,
            startColor,
            endColor,
            gravity,
            direction,
            spread,
            oneShot: false,
            explosiveness: 0.0f,
            starSprite,
            additive);
    }

    /// <summary>
    /// Creates a shadowless <see cref="OmniLight3D"/> for transient spell illumination.
    /// </summary>
    public static OmniLight3D CreateDynamicLight(Color color, float energy = 2.5f, float range = 6.0f)
    {
        return new OmniLight3D
        {
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            OmniAttenuation = 1.4f,
            ShadowEnabled = false
        };
    }

    /// <summary>
    /// Safely assigns <paramref name="value"/> to <paramref name="param"/> if <paramref name="mesh"/> uses a <see cref="ShaderMaterial"/>.
    /// </summary>
    public static void SetShaderParam(MeshInstance3D? mesh, string param, Variant value)
    {
        if (mesh?.MaterialOverride is ShaderMaterial sm)
        {
            sm.SetShaderParameter(param, value);
        }
    }

    private static CpuParticles3D BuildParticles(
        int count,
        float lifetime,
        float speedMin,
        float speedMax,
        float scaleMin,
        float scaleMax,
        Color startColor,
        Color endColor,
        Vector3 gravity,
        Vector3 direction,
        float spread,
        bool oneShot,
        float explosiveness,
        bool starSprite,
        bool additive)
    {
        StandardMaterial3D quadMat = new()
        {
            AlbedoColor = Colors.White,
            AlbedoTexture = starSprite ? GetStarSparkTexture() : GetSoftGlowTexture(),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            VertexColorUseAsAlbedo = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };

        QuadMesh quad = new()
        {
            Size = Vector2.One,
            Material = quadMat
        };

        Gradient ramp = new();
        ramp.SetColor(0, startColor);
        ramp.SetColor(1, new Color(endColor.R, endColor.G, endColor.B, 0.0f));
        ramp.AddPoint(0.25f, new Color(
            Mathf.Lerp(startColor.R, endColor.R, 0.25f),
            Mathf.Lerp(startColor.G, endColor.G, 0.25f),
            Mathf.Lerp(startColor.B, endColor.B, 0.25f),
            startColor.A));

        return new CpuParticles3D
        {
            Amount = Math.Max(1, count),
            Lifetime = Mathf.Max(0.05f, lifetime),
            OneShot = oneShot,
            Explosiveness = explosiveness,
            Emitting = true,
            Direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Up,
            Spread = spread,
            Gravity = gravity,
            InitialVelocityMin = speedMin,
            InitialVelocityMax = speedMax,
            ScaleAmountMin = scaleMin,
            ScaleAmountMax = scaleMax,
            ColorRamp = ramp,
            Mesh = quad,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    private static Shader? LoadShader(string fileName)
    {
        if (ShaderCache.TryGetValue(fileName, out Shader? cached))
        {
            return cached;
        }

        string path = ShaderDir + fileName;
        Shader? loaded = ResourceLoader.Exists(path) ? ResourceLoader.Load<Shader>(path) : null;
        ShaderCache[fileName] = loaded;
        return loaded;
    }

    private static void AddVertex(SurfaceTool st, Vector3 pos, Vector3 normal, Vector2 uv, Color color)
    {
        st.SetNormal(normal);
        st.SetUV(uv);
        st.SetColor(color);
        st.AddVertex(pos);
    }

    private static void AddFlatTriangle(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector2 uvBase)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;

        st.SetNormal(n);
        st.SetUV(uvBase);
        st.AddVertex(a);

        st.SetNormal(n);
        st.SetUV(uvBase + new Vector2(0.1f, 0.0f));
        st.AddVertex(b);

        st.SetNormal(n);
        st.SetUV(uvBase + new Vector2(0.05f, 0.1f));
        st.AddVertex(c);
    }

    private static void AddFlatQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;

        st.SetNormal(n);
        st.SetUV(new Vector2(0.0f, v0));
        st.AddVertex(a);
        st.SetNormal(n);
        st.SetUV(new Vector2(1.0f, v0));
        st.AddVertex(b);
        st.SetNormal(n);
        st.SetUV(new Vector2(1.0f, v1));
        st.AddVertex(c);

        st.SetNormal(n);
        st.SetUV(new Vector2(0.0f, v0));
        st.AddVertex(a);
        st.SetNormal(n);
        st.SetUV(new Vector2(1.0f, v1));
        st.AddVertex(c);
        st.SetNormal(n);
        st.SetUV(new Vector2(0.0f, v1));
        st.AddVertex(d);
    }

    private static void AddBox(SurfaceTool st, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3 p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = center + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p110 = center + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p010 = center + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p001 = center + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = center + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p111 = center + new Vector3(h.X, h.Y, h.Z);
        Vector3 p011 = center + new Vector3(-h.X, h.Y, h.Z);

        AddFlatQuad(st, p001, p101, p111, p011, 0.0f, 1.0f); // +Z
        AddFlatQuad(st, p100, p000, p010, p110, 0.0f, 1.0f); // -Z
        AddFlatQuad(st, p101, p100, p110, p111, 0.0f, 1.0f); // +X
        AddFlatQuad(st, p000, p001, p011, p010, 0.0f, 1.0f); // -X
        AddFlatQuad(st, p011, p111, p110, p010, 0.0f, 1.0f); // +Y
        AddFlatQuad(st, p000, p100, p101, p001, 0.0f, 1.0f); // -Y
    }

    private static void AddGearArcSegment(
        SurfaceTool st,
        float a0,
        float a1,
        float rIn,
        float rOut,
        float halfY)
    {
        float c0 = Mathf.Cos(a0);
        float s0 = Mathf.Sin(a0);
        float c1 = Mathf.Cos(a1);
        float s1 = Mathf.Sin(a1);

        Vector3 i0Top = new(c0 * rIn, halfY, s0 * rIn);
        Vector3 o0Top = new(c0 * rOut, halfY, s0 * rOut);
        Vector3 o1Top = new(c1 * rOut, halfY, s1 * rOut);
        Vector3 i1Top = new(c1 * rIn, halfY, s1 * rIn);

        Vector3 i0Bot = new(c0 * rIn, -halfY, s0 * rIn);
        Vector3 o0Bot = new(c0 * rOut, -halfY, s0 * rOut);
        Vector3 o1Bot = new(c1 * rOut, -halfY, s1 * rOut);
        Vector3 i1Bot = new(c1 * rIn, -halfY, s1 * rIn);

        AddFlatQuad(st, i0Top, i1Top, o1Top, o0Top, 0.0f, 1.0f);
        AddFlatQuad(st, o0Bot, o1Bot, i1Bot, i0Bot, 0.0f, 1.0f);
        AddFlatQuad(st, o0Top, o1Top, o1Bot, o0Bot, 0.0f, 1.0f);
        AddFlatQuad(st, i1Top, i0Top, i0Bot, i1Bot, 0.0f, 1.0f);
    }
}
