using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Mystic / Dark Soul Bind / Immobilize VFX: four violet-gold anchor seals ignite at diagonal corners
/// around the target, firing four taut crackling spectral energy chains studded with luminous chain-link
/// spheres that snap a rotating violet rune collar around the victim with magenta sparks before
/// shimmering taut and shattering into violet motes.
/// </summary>
[VfxSpell("soul_bind_chains")]
public partial class SoulBindChainsVfx : VfxBaseEffect
{
    private const int AnchorCount = 4;
    private const int LinksPerChain = 6;
    private const int RibbonSamples = 10;

    private static readonly Vector2[] DiagonalSigns =
    {
        new(1.0f, 1.0f),
        new(-1.0f, 1.0f),
        new(-1.0f, -1.0f),
        new(1.0f, -1.0f)
    };

    private readonly Vector3[] _anchorCorners = new Vector3[AnchorCount];
    private readonly MeshInstance3D[] _anchorSeals = new MeshInstance3D[AnchorCount];
    private readonly MeshInstance3D[] _chainRibbons = new MeshInstance3D[AnchorCount];
    private readonly MeshInstance3D[] _chainBackingRibbons = new MeshInstance3D[AnchorCount];
    private readonly StandardMaterial3D[] _chainBackingMats = new StandardMaterial3D[AnchorCount];
    private readonly MeshInstance3D[,] _chainLinks = new MeshInstance3D[AnchorCount, LinksPerChain];
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];

    private VfxPalette _violetGoldPalette;
    private VfxPalette _magentaSnapPalette;
    private MeshInstance3D? _groundBindMark;
    private MeshInstance3D? _collarRune;
    private MeshInstance3D? _collarRing;
    private MeshInstance3D? _impactShockRing;
    private OmniLight3D? _dynamicLight;

    private Vector3 _bindCenter;
    private float _scale;
    private bool _shatterBurstSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.25f;
        ImpactTime = 0.82f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _bindCenter = Context.TargetPos + Vector3.Up * (0.85f * _scale);
        _shatterBurstSpawned = false;

        _violetGoldPalette = new VfxPalette(
            Core: new Color(1.00f, 0.94f, 0.86f, 1.0f),
            Primary: new Color(0.68f, 0.24f, 0.98f, 1.0f),
            Secondary: new Color(0.96f, 0.72f, 0.20f, 1.0f),
            DarkAccent: new Color(0.10f, 0.02f, 0.22f, 1.0f),
            LightColor: new Color(0.80f, 0.44f, 1.00f, 1.0f));

        _magentaSnapPalette = new VfxPalette(
            Core: new Color(1.00f, 0.90f, 0.98f, 1.0f),
            Primary: new Color(0.98f, 0.24f, 0.82f, 1.0f),
            Secondary: new Color(0.54f, 0.14f, 0.92f, 1.0f),
            DarkAccent: new Color(0.16f, 0.02f, 0.20f, 1.0f),
            LightColor: new Color(0.98f, 0.46f, 0.92f, 1.0f));

        _groundBindMark = VfxPrimitives.CreateGroundMark(1.25f * _scale, _violetGoldPalette, patternType: 4, emission: 2.1f);
        _groundBindMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
        _groundBindMark.Visible = false;
        AddChild(_groundBindMark);

        // Phase 1: Four glowing violet-gold anchor seals at ±0.90f X/Z diagonal corners
        for (int i = 0; i < AnchorCount; i++)
        {
            Vector2 s = DiagonalSigns[i];
            Vector3 corner = Context.TargetPos + new Vector3(s.X * 0.90f * _scale, 0.0f, s.Y * 0.90f * _scale);
            _anchorCorners[i] = corner;

            MeshInstance3D seal = VfxPrimitives.CreateRuneSeal(0.42f * _scale, _violetGoldPalette, starPoints: 4, spinSpeed: i % 2 == 0 ? 1.4f : -1.4f, emission: 2.9f);
            seal.Position = corner + new Vector3(0.0f, 0.06f, 0.0f);
            VfxPrimitives.SetShaderParam(seal, "ring_count", 2.0f);
            seal.Visible = false;
            AddChild(seal);
            _anchorSeals[i] = seal;

            // Dark-indigo blend_mix backing ribbon for crisp contrast over sunlit tiles
            StandardMaterial3D backingMat = VfxPrimitives.CreateEmissiveMaterial(
                new Color(0.06f, 0.02f, 0.18f, 0.86f),
                emissionEnergy: 0.45f,
                additive: false,
                unshaded: true);
            backingMat.VertexColorUseAsAlbedo = true;
            backingMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            backingMat.RenderPriority = -1;
            MeshInstance3D backingRibbon = new()
            {
                Mesh = new ImmediateMesh(),
                MaterialOverride = backingMat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(backingRibbon);
            _chainBackingRibbons[i] = backingRibbon;
            _chainBackingMats[i] = backingMat;

            // Crackling spectral energy tether ribbon
            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_violetGoldPalette, emission: 3.5f, jitterAmp: 0.065f);
            VfxPrimitives.SetShaderParam(ribbon, "core_width", 0.30f);
            VfxPrimitives.SetShaderParam(ribbon, "scroll_speed", 5.5f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _chainRibbons[i] = ribbon;

            // Alternating 90-degree rolled hollow chain-link torus rings spaced along each tether
            for (int k = 0; k < LinksPerChain; k++)
            {
                VfxPalette linkPal = (k % 2 == 0) ? _violetGoldPalette : _magentaSnapPalette;
                MeshInstance3D link = VfxPrimitives.CreateTorusRing(0.12f * _scale, 0.022f * _scale, linkPal, emission: 3.4f);
                link.Visible = false;
                AddChild(link);
                _chainLinks[i, k] = link;
            }
        }

        // Rotating violet rune collar ring snapping onto the victim
        _collarRune = VfxPrimitives.CreateRuneSeal(0.68f * _scale, _magentaSnapPalette, starPoints: 6, spinSpeed: 2.2f, emission: 3.2f);
        _collarRune.Position = _bindCenter;
        VfxPrimitives.SetShaderParam(_collarRune, "ring_count", 2.0f);
        _collarRune.Visible = false;
        AddChild(_collarRune);

        _collarRing = VfxPrimitives.CreateShockRing(0.46f * _scale, 0.64f * _scale, _violetGoldPalette, emission: 3.4f);
        _collarRing.Position = _bindCenter;
        _collarRing.Visible = false;
        AddChild(_collarRing);

        _impactShockRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.66f * _scale, _magentaSnapPalette, emission: 3.6f);
        _impactShockRing.Position = _bindCenter;
        _impactShockRing.Visible = false;
        AddChild(_impactShockRing);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_violetGoldPalette.LightColor, energy: 2.0f, range: 6.8f * _scale);
        _dynamicLight.Position = _bindCenter;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.28f, 0.22f, -1.6f);

        CpuParticles3D magentaSparks = VfxPrimitives.CreateParticleBurst(
            count: 34,
            lifetime: 0.58f,
            speedMin: 1.8f * _scale,
            speedMax: 4.8f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: _magentaSnapPalette.Core,
            endColor: _magentaSnapPalette.Primary,
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        magentaSparks.Position = _bindCenter;
        AddChild(magentaSparks);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateAnchorSeals(t);
        UpdateSpectralChains(t);
        UpdateCollarAndShock(t);
        UpdateShatterPhase(t);
        UpdateDynamicLight(t);
    }

    private void UpdateAnchorSeals(float t)
    {
        float sealFadeOut = 1.0f - VfxKit.SmoothStep(1.78f, Duration, t);

        if (_groundBindMark is not null)
        {
            float markProg = VfxKit.EaseOutCubic(VfxKit.Clamp01((t - 0.20f) / 0.35f));
            _groundBindMark.Visible = t >= 0.20f && sealFadeOut > 0.01f;
            VfxPrimitives.SetShaderParam(_groundBindMark, "progress", markProg);
            VfxPrimitives.SetShaderParam(_groundBindMark, "fade", sealFadeOut * 0.85f);
        }

        for (int i = 0; i < AnchorCount; i++)
        {
            float startT = i * 0.055f;
            MeshInstance3D seal = _anchorSeals[i];
            if (t < startT || sealFadeOut <= 0.01f)
            {
                seal.Visible = false;
                continue;
            }

            seal.Visible = true;
            float ignite = VfxKit.EaseOutBack(VfxKit.Clamp01((t - startT) / 0.22f));
            float surge = 1.0f + 0.35f * VfxKit.Bell(t - 0.45f, 0.06f, 0.25f);
            seal.Scale = Vector3.One * ignite;
            seal.Rotation = new Vector3(0.0f, (i % 2 == 0 ? 1.0f : -1.0f) * t * 1.4f, 0.0f);
            VfxPrimitives.SetShaderParam(seal, "progress", ignite * sealFadeOut);
            VfxPrimitives.SetShaderParam(seal, "emission_strength", 2.9f * surge * sealFadeOut);
        }
    }

    private void UpdateSpectralChains(float t)
    {
        float shootU = VfxKit.Clamp01((t - 0.45f) / (ImpactTime - 0.45f));
        float easedReach = VfxKit.EaseOutBack(shootU);
        float shimmerWindow = VfxKit.Span(t, 1.56f, 1.84f, 0.10f);
        float shatterFade = 1.0f - VfxKit.SmoothStep(1.76f, 2.02f, t);

        for (int i = 0; i < AnchorCount; i++)
        {
            MeshInstance3D ribbon = _chainRibbons[i];
            MeshInstance3D backingRibbon = _chainBackingRibbons[i];
            if (t < 0.45f || shatterFade <= 0.01f || shootU <= 0.01f)
            {
                ribbon.Visible = false;
                backingRibbon.Visible = false;
                for (int k = 0; k < LinksPerChain; k++)
                {
                    _chainLinks[i, k].Visible = false;
                }
                continue;
            }

            Vector3 startPos = _anchorCorners[i] + Vector3.Up * (0.10f * _scale);
            Vector3 endPos = startPos.Lerp(_bindCenter, easedReach);
            Vector3 chainVec = endPos - startPos;
            Vector3 dir = chainVec.LengthSquared() > 1e-6f ? chainVec.Normalized() : Vector3.Up;
            Vector3 perp = VfxKit.HorizontalPerpendicular(dir);

            // Taut vibration intensifies slightly during Phase 3 shimmer before shattering
            float vibAmp = (0.018f + 0.042f * shimmerWindow) * _scale * (1.0f - 0.4f * (1.0f - shootU));

            ribbon.Visible = true;
            backingRibbon.Visible = true;
            for (int s = 0; s < RibbonSamples; s++)
            {
                float frac = s / (float)(RibbonSamples - 1);
                float endAnchor = Mathf.Sin(frac * Mathf.Pi);
                float wave = Mathf.Sin(t * 42.0f + frac * 11.0f + i * 1.7f) * vibAmp * endAnchor;
                float sag = (1.0f - Mathf.Clamp(shootU * 1.1f, 0.0f, 1.0f)) * 0.18f * _scale * endAnchor;
                _ribbonPoints[s] = startPos.Lerp(endPos, frac) + perp * wave + Vector3.Up * sag;
            }

            float widthBase = (0.16f + 0.07f * shimmerWindow) * _scale * shatterFade;
            _chainBackingMats[i].AlbedoColor = new Color(0.06f, 0.02f, 0.18f, 0.86f * shatterFade);
            _chainBackingMats[i].EmissionEnergyMultiplier = 0.45f * shatterFade;
            VfxPrimitives.UpdateRibbon(backingRibbon, _ribbonPoints, widthBase * 1.45f, widthBase * 1.15f);

            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", shatterFade);
            VfxPrimitives.SetShaderParam(ribbon, "emission_strength", 3.5f + 2.4f * shimmerWindow);
            VfxPrimitives.UpdateRibbon(ribbon, _ribbonPoints, widthBase, widthBase * 0.78f);

            // Alternating 90-degree rolled hollow chain-link torus rings spaced along each tether
            float yaw = Mathf.Atan2(dir.X, dir.Z);
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.Y, -1.0f, 1.0f));
            for (int k = 0; k < LinksPerChain; k++)
            {
                MeshInstance3D link = _chainLinks[i, k];
                float linkU = (k + 0.7f) / (LinksPerChain + 0.4f);
                if (linkU > Mathf.Clamp(easedReach, 0.0f, 1.1f))
                {
                    link.Visible = false;
                    continue;
                }

                link.Visible = true;
                float pulse = 0.88f + 0.24f * Mathf.Sin(t * 14.0f - k * 1.15f + i * 0.9f);
                float endPin = Mathf.Sin(linkU * Mathf.Pi);
                float linkWave = Mathf.Sin(t * 42.0f + linkU * 11.0f + i * 1.7f) * vibAmp * endPin;
                link.Position = startPos.Lerp(endPos, linkU) + perp * linkWave;
                link.Rotation = new Vector3(pitch, yaw, (k % 2 == 0) ? 0.0f : Mathf.Pi * 0.5f);
                float linkScale = pulse * shatterFade;
                link.Scale = new Vector3(0.85f * linkScale, 0.85f * linkScale, 1.45f * linkScale);
                if (link.MaterialOverride is StandardMaterial3D linkMat)
                {
                    Color linkCol = (k % 2 == 0) ? _violetGoldPalette.Primary : _magentaSnapPalette.Primary;
                    linkMat.AlbedoColor = new Color(linkCol.R, linkCol.G, linkCol.B, shatterFade);
                    linkMat.EmissionEnergyMultiplier = (3.4f + 2.0f * shimmerWindow) * shatterFade;
                }
            }
        }
    }

    private void UpdateCollarAndShock(float t)
    {
        float collarStart = ImpactTime - 0.16f;
        float collarFadeIn = VfxKit.SmoothStep(collarStart, ImpactTime, t);
        float collarFade = 1.0f - VfxKit.SmoothStep(1.76f, 2.04f, t);
        float collarAlpha = collarFadeIn * collarFade;
        float snapU = VfxKit.Clamp01((t - collarStart) / 0.16f);
        float clampScale = Mathf.Lerp(1.85f, 1.0f, VfxKit.EaseOutBack(snapU));

        if (_collarRune is not null)
        {
            if (t < collarStart || collarAlpha <= 0.01f)
            {
                _collarRune.Visible = false;
            }
            else
            {
                _collarRune.Visible = true;
                _collarRune.Scale = Vector3.One * clampScale;
                _collarRune.Rotation = new Vector3(0.14f * Mathf.Sin(t * 3.0f), t * 3.2f, 0.10f * Mathf.Cos(t * 2.5f));
                VfxPrimitives.SetShaderParam(_collarRune, "progress", collarAlpha);
                VfxPrimitives.SetShaderParam(_collarRune, "emission_strength", (3.2f + 1.8f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.22f)) * collarAlpha);
            }
        }

        if (_collarRing is not null)
        {
            if (t < collarStart || collarAlpha <= 0.01f)
            {
                _collarRing.Visible = false;
            }
            else
            {
                _collarRing.Visible = true;
                _collarRing.Scale = new Vector3(clampScale, 1.0f, clampScale);
                _collarRing.Rotation = new Vector3(0.0f, -t * 2.4f, 0.0f);
                if (_collarRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(_violetGoldPalette.Core.R, _violetGoldPalette.Core.G, _violetGoldPalette.Core.B, collarAlpha);
                    std.EmissionEnergyMultiplier = 3.4f * collarAlpha;
                }
            }
        }

        if (_impactShockRing is not null)
        {
            float ringU = VfxKit.Clamp01((t - ImpactTime) / 0.55f);
            float ringAlpha = t >= ImpactTime ? (1.0f - VfxKit.EaseOutCubic(ringU)) : 0.0f;
            float ringScale = Mathf.Lerp(0.45f, 2.55f, VfxKit.EaseOutCubic(ringU));
            _impactShockRing.Visible = t >= ImpactTime && ringAlpha > 0.01f;
            _impactShockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
            if (_impactShockRing.MaterialOverride is StandardMaterial3D stdShock)
            {
                stdShock.AlbedoColor = new Color(_magentaSnapPalette.Core.R, _magentaSnapPalette.Core.G, _magentaSnapPalette.Core.B, ringAlpha);
            }
        }
    }

    private void UpdateShatterPhase(float t)
    {
        if (t < 1.78f || _shatterBurstSpawned)
        {
            return;
        }

        _shatterBurstSpawned = true;
        Context.Feel?.Shake(0.14f, 0.16f);

        CpuParticles3D shatterCollar = VfxPrimitives.CreateParticleBurst(
            count: 30,
            lifetime: 0.48f,
            speedMin: 1.5f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.15f * _scale,
            startColor: _violetGoldPalette.Core,
            endColor: _violetGoldPalette.Primary,
            gravity: new Vector3(0.0f, -1.8f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        shatterCollar.Position = _bindCenter;
        AddChild(shatterCollar);

        // Violet motes shattering along each of the 4 chains
        for (int i = 0; i < AnchorCount; i++)
        {
            CpuParticles3D chainMotes = VfxPrimitives.CreateParticleBurst(
                count: 10,
                lifetime: 0.45f,
                speedMin: 0.9f * _scale,
                speedMax: 2.6f * _scale,
                scaleMin: 0.06f * _scale,
                scaleMax: 0.13f * _scale,
                startColor: _magentaSnapPalette.Core,
                endColor: _violetGoldPalette.Primary,
                gravity: new Vector3(0.0f, -1.4f, 0.0f),
                spread: 150.0f,
                starSprite: false,
                additive: true);
            chainMotes.Position = _anchorCorners[i].Lerp(_bindCenter, 0.55f);
            AddChild(chainMotes);
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        float buildup = VfxKit.Span(t, 0.0f, ImpactTime, 0.25f) * 1.8f;
        float snapFlash = VfxKit.Bell(t - ImpactTime, 0.04f, 0.34f) * 4.2f;
        float shatterPulse = t >= 1.74f ? VfxKit.Bell(t - 1.74f, 0.04f, 0.26f) * 2.6f : 0.0f;
        _dynamicLight.LightEnergy = buildup + snapFlash + shatterPulse;
        _dynamicLight.LightColor = _violetGoldPalette.LightColor.Lerp(_magentaSnapPalette.LightColor, VfxKit.Bell(t - ImpactTime, 0.04f, 0.24f));
    }
}
