using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// FFT Divine Ruination / Spirit Blades VFX: 9 ethereal jade-cyan spirit swords form a halo fan above the caster,
/// launch in staggered curved streaks with luminous cyan-gold ribbons to impale target tiles, then detonate in a
/// synchronized white-gold radiant burst.
/// </summary>
[VfxSpell("spirit_blades")]
public partial class SpiritBladesVfx : VfxBaseEffect
{
    private const int BladeCount = 9;
    private const int RibbonSamples = 10;
    private const float StaggerGap = 0.065f;
    private const float LaunchStartTime = 0.42f;
    private const float FlightDuration = 0.28f;
    private const float RadiantBurstTime = 1.55f;
    private const float SwordLength = 1.35f;
    private const float SwordWidth = 0.16f;

    private readonly MeshInstance3D[] _blades = new MeshInstance3D[BladeCount];
    private readonly Material[] _bladeMats = new Material[BladeCount];
    private readonly MeshInstance3D[] _ribbons = new MeshInstance3D[BladeCount];
    private readonly Vector3[] _fanPositions = new Vector3[BladeCount];
    private readonly Vector3[] _fanDirs = new Vector3[BladeCount];
    private readonly Vector3[] _embedGroundPositions = new Vector3[BladeCount];
    private readonly Vector3[] _embedDirs = new Vector3[BladeCount];
    private readonly Vector3[] _curveControls = new Vector3[BladeCount];
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly bool[] _bladeImpaled = new bool[BladeCount];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private VfxPalette _bladePalette;
    private VfxPalette _ribbonPalette;
    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _radiantRing;
    private OmniLight3D? _dynamicLight;
    private float _scale;
    private bool _radiantBurstTriggered;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 2.4f;
        ImpactTime = 1.05f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _radiantBurstTriggered = false;
        Array.Fill(_bladeImpaled, false);

        _bladePalette = new VfxPalette(
            Core: new Color(0.92f, 1.00f, 0.98f, 1.0f),
            Primary: new Color(0.20f, 0.96f, 0.80f, 1.0f),
            Secondary: new Color(0.08f, 0.58f, 0.72f, 1.0f),
            DarkAccent: new Color(0.04f, 0.18f, 0.24f, 1.0f),
            LightColor: new Color(0.56f, 1.00f, 0.90f, 1.0f));

        _ribbonPalette = new VfxPalette(
            Core: new Color(1.00f, 0.98f, 0.86f, 1.0f),
            Primary: new Color(0.30f, 0.96f, 0.86f, 1.0f),
            Secondary: new Color(0.98f, 0.82f, 0.28f, 1.0f),
            DarkAccent: Palette.DarkAccent,
            LightColor: new Color(1.00f, 0.92f, 0.62f, 1.0f));

        Vector3 toTarget = Context.TargetPos - Context.CasterPos;
        Vector3 flatForward = new(toTarget.X, 0.0f, toTarget.Z);
        Vector3 forward = flatForward.LengthSquared() > 1e-5f
            ? flatForward.Normalized()
            : Vector3.Forward;
        Vector3 perp = VfxKit.HorizontalPerpendicular(forward);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.95f * _scale, _bladePalette, starPoints: 9, spinSpeed: 1.4f, emission: 2.6f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_casterSeal);

        ArrayMesh swordMesh = VfxPrimitives.CreateSwordMesh(SwordLength * _scale, SwordWidth * _scale);
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < BladeCount; i++)
        {
            float frac = i / (float)(BladeCount - 1);
            float fanAngle = Mathf.Lerp(-1.32f, 1.32f, frac);
            float cosA = Mathf.Cos(fanAngle);
            float sinA = Mathf.Sin(fanAngle);

            float fanRadius = 2.15f * _scale;
            float heightY = Mathf.Lerp(1.80f, 3.00f, cosA) * _scale;
            _fanPositions[i] = Context.CasterPos
                + perp * (sinA * fanRadius)
                - forward * ((0.35f + 0.28f * cosA) * _scale)
                + Vector3.Up * heightY;

            _fanDirs[i] = (perp * sinA * 0.85f + Vector3.Up * (0.55f + 0.45f * cosA) - forward * 0.15f).Normalized();

            Vector3 tileBase = impactPoints[i % impactPoints.Count];
            float spreadAngle = VfxKit.Hash(i, 19, 41) * Mathf.Tau;
            float spreadDist = (i == 0 ? 0.0f : 0.22f + 0.36f * VfxKit.Hash(i, 31, 7)) * _scale;
            Vector3 tileOffset = new Vector3(Mathf.Cos(spreadAngle), 0.0f, Mathf.Sin(spreadAngle)) * spreadDist;
            _embedGroundPositions[i] = tileBase + tileOffset;

            Vector3 tiltSide = perp * Mathf.Lerp(-0.42f, 0.42f, VfxKit.Hash(i, 53, 11));
            Vector3 tiltFwd = forward * (0.28f + 0.22f * VfxKit.Hash(i, 71, 23));
            _embedDirs[i] = (Vector3.Down + tiltSide + tiltFwd).Normalized();

            Vector3 startTip = _fanPositions[i];
            Vector3 endTip = _embedGroundPositions[i];
            float arcSide = (sinA + (VfxKit.Hash(i, 13, 97) - 0.5f) * 0.35f) * 1.15f * _scale;
            float arcLift = (1.10f + 0.55f * cosA) * _scale;
            _curveControls[i] = startTip.Lerp(endTip, 0.45f) + perp * arcSide + Vector3.Up * arcLift;

            Material bladeMat = VfxPrimitives.CreateCrystalMaterial(_bladePalette, alpha: 0.90f, emission: 1.10f);
            _bladeMats[i] = bladeMat;

            MeshInstance3D blade = new()
            {
                Mesh = swordMesh,
                MaterialOverride = bladeMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            VfxPrimitives.SetShaderParam(blade, "tip_glow", 0.25f);
            AddChild(blade);
            _blades[i] = blade;

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(_ribbonPalette, emission: 3.4f, jitterAmp: 0.03f);
            ribbon.Visible = false;
            AddChild(ribbon);
            _ribbons[i] = ribbon;
        }

        _radiantRing = VfxPrimitives.CreateShockRing(0.32f * _scale, 0.62f * _scale, _ribbonPalette, emission: 3.8f);
        _radiantRing.Position = Context.TargetPos + new Vector3(0.0f, 0.08f, 0.0f);
        _radiantRing.Visible = false;
        AddChild(_radiantRing);

        _aoeRings.Clear();
        int ringCount = Mathf.Min(impactPoints.Count, 8);
        for (int i = 0; i < ringCount; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.22f * _scale, 0.40f * _scale, _bladePalette, emission: 2.6f);
            ring.Position = pt + new Vector3(0.0f, 0.065f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(_bladePalette.LightColor, energy: 2.2f, range: 6.5f * _scale);
        _dynamicLight.Position = Context.CasterPos + Vector3.Up * (2.4f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.22f, 0.22f, -1.1f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateBladesAndRibbons(t);
        UpdateRadiantBurst(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.25f));
        float fade = 1.0f - VfxKit.SmoothStep(LaunchStartTime, LaunchStartTime + 0.42f, t);
        _casterSeal.Visible = fade > 0.01f;
        _casterSeal.Scale = Vector3.One * reveal;
        VfxPrimitives.SetShaderParam(_casterSeal, "progress", VfxKit.Clamp01(t / 0.35f));
        VfxPrimitives.SetShaderParam(_casterSeal, "emission_strength", 2.6f * fade);
    }

    private void UpdateBladesAndRibbons(float t)
    {
        float swordLen = SwordLength * _scale;
        float burstFlash = t >= RadiantBurstTime
            ? VfxKit.Bell(t - RadiantBurstTime, 0.04f, 0.22f)
            : 0.0f;
        float dissolve = VfxKit.SmoothStep(1.85f, Duration, t);
        float alphaFade = 1.0f - VfxKit.SmoothStep(2.05f, Duration, t);

        Color whiteGold = new(1.00f, 0.98f, 0.86f, 1.0f);

        for (int i = 0; i < BladeCount; i++)
        {
            float appearStart = i * 0.024f;
            float appearU = VfxKit.Clamp01((t - appearStart) / 0.24f);
            float launchTime = LaunchStartTime + i * StaggerGap;
            float impaleTime = launchTime + FlightDuration;

            MeshInstance3D blade = _blades[i];
            MeshInstance3D ribbon = _ribbons[i];

            if (appearU <= 0.001f || alphaFade <= 0.01f)
            {
                blade.Visible = false;
                ribbon.Visible = false;
                continue;
            }

            blade.Visible = true;

            Vector3 tipPos;
            Vector3 bladeDir;
            float scaleFactor = VfxKit.EaseOutBack(appearU);

            if (t < launchTime)
            {
                float aimU = VfxKit.SmoothStep(0.20f, launchTime, t);
                Vector3 hoverBob = Vector3.Up * (Mathf.Sin(t * 5.0f + i * 0.7f) * 0.05f * _scale);
                tipPos = _fanPositions[i] + hoverBob;
                Vector3 aimDir = (_embedGroundPositions[i] - tipPos).Normalized();
                bladeDir = _fanDirs[i].Lerp(aimDir, aimU).Normalized();
                ribbon.Visible = false;
            }
            else if (t < impaleTime)
            {
                float u = VfxKit.EaseInCubic(VfxKit.Clamp01((t - launchTime) / FlightDuration));
                tipPos = VfxKit.BezierQuad(_fanPositions[i], _curveControls[i], _embedGroundPositions[i], u);
                float nextU = Mathf.Min(1.0f, u + 0.04f);
                Vector3 nextTip = VfxKit.BezierQuad(_fanPositions[i], _curveControls[i], _embedGroundPositions[i], nextU);
                Vector3 tangent = nextTip - tipPos;
                bladeDir = tangent.LengthSquared() > 1e-6f ? tangent.Normalized() : _embedDirs[i];

                UpdateFlightRibbon(ribbon, i, u, 1.0f);
            }
            else
            {
                if (!_bladeImpaled[i])
                {
                    _bladeImpaled[i] = true;
                    SpawnImpaleBurst(_embedGroundPositions[i]);
                }

                bladeDir = _embedDirs[i];
                // Bury ~28% of the blade tip into the ground tile
                tipPos = _embedGroundPositions[i] + bladeDir * (swordLen * 0.28f);

                float trailFade = 1.0f - VfxKit.SmoothStep(impaleTime, impaleTime + 0.22f, t);
                if (trailFade > 0.01f)
                {
                    UpdateFlightRibbon(ribbon, i, 1.0f, trailFade);
                }
                else
                {
                    ribbon.Visible = false;
                }
            }

            Vector3 hiltPos = tipPos - bladeDir * swordLen;
            blade.Transform = TransformFromDirection(hiltPos, bladeDir, scaleFactor);

            if (_bladeMats[i] is ShaderMaterial sm)
            {
                Color baseCol = _bladePalette.Secondary.Lerp(whiteGold, burstFlash * 0.85f);
                Color rimCol = _bladePalette.Primary.Lerp(whiteGold, burstFlash);
                Color coreCol = _bladePalette.Core.Lerp(whiteGold, burstFlash);
                sm.SetShaderParameter("base_color", baseCol);
                sm.SetShaderParameter("rim_color", rimCol);
                sm.SetShaderParameter("core_color", coreCol);
                sm.SetShaderParameter("emission_strength", 1.10f + burstFlash * 3.8f);
                sm.SetShaderParameter("alpha_val", 0.90f * alphaFade);
                sm.SetShaderParameter("dissolve", dissolve);
            }
        }
    }

    private void UpdateFlightRibbon(MeshInstance3D ribbon, int index, float headU, float fade)
    {
        float tailU = Mathf.Max(0.0f, headU - 0.58f);
        if (headU - tailU < 0.02f)
        {
            ribbon.Visible = false;
            return;
        }

        ribbon.Visible = true;
        for (int s = 0; s < RibbonSamples; s++)
        {
            float frac = s / (float)(RibbonSamples - 1);
            float sampleU = Mathf.Lerp(headU, tailU, frac);
            _ribbonPoints[s] = VfxKit.BezierQuad(_fanPositions[index], _curveControls[index], _embedGroundPositions[index], sampleU);
        }

        VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", fade);
        VfxPrimitives.UpdateRibbon(ribbon, _ribbonPoints, 0.38f * _scale * fade, 0.08f * _scale * fade);
    }

    private void UpdateRadiantBurst(float t)
    {
        if (t < RadiantBurstTime)
        {
            return;
        }

        if (!_radiantBurstTriggered)
        {
            _radiantBurstTriggered = true;
            Context.Feel?.Impact(0.36f, 0.30f, -2.0f);

            CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
                count: 42,
                lifetime: 0.68f,
                speedMin: 2.2f * _scale,
                speedMax: 5.8f * _scale,
                scaleMin: 0.10f * _scale,
                scaleMax: 0.24f * _scale,
                startColor: _ribbonPalette.Core,
                endColor: _ribbonPalette.Secondary,
                gravity: new Vector3(0.0f, -2.8f, 0.0f),
                spread: 170.0f,
                starSprite: true,
                additive: true);
            burst.Position = Context.TargetPos + Vector3.Up * (0.45f * _scale);
            AddChild(burst);
        }

        float age = t - RadiantBurstTime;
        float span = Mathf.Max(0.15f, Duration - RadiantBurstTime);
        float u = VfxKit.Clamp01(age / span);
        float alpha = 1.0f - VfxKit.EaseOutCubic(u);
        float primaryScale = Mathf.Lerp(0.35f, 3.2f * _scale, VfxKit.EaseOutCubic(u));

        if (_radiantRing is not null)
        {
            _radiantRing.Visible = u < 0.99f;
            _radiantRing.Scale = new Vector3(primaryScale, 1.0f, primaryScale);
            if (_radiantRing.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(_ribbonPalette.Core.R, _ribbonPalette.Core.G, _ribbonPalette.Core.B, alpha);
            }
        }

        float secScale = Mathf.Lerp(0.30f, 1.85f * _scale, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(secScale, 1.0f, secScale);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(_bladePalette.Primary.R, _bladePalette.Primary.G, _bladePalette.Primary.B, alpha * 0.85f);
            }
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < LaunchStartTime)
        {
            _dynamicLight.Position = Context.CasterPos + Vector3.Up * (2.4f * _scale);
            _dynamicLight.LightColor = _bladePalette.LightColor;
            _dynamicLight.LightEnergy = Mathf.Lerp(0.4f, 2.8f, VfxKit.Clamp01(t / LaunchStartTime));
        }
        else if (t < RadiantBurstTime)
        {
            float travelU = VfxKit.Clamp01((t - LaunchStartTime) / (RadiantBurstTime - LaunchStartTime));
            _dynamicLight.Position = Context.CasterPos.Lerp(Context.TargetPos, travelU) + Vector3.Up * (1.4f * _scale);
            _dynamicLight.LightColor = _ribbonPalette.LightColor;
            _dynamicLight.LightEnergy = 2.6f + 1.2f * Mathf.Sin(t * 18.0f);
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.1f * _scale);
            _dynamicLight.LightColor = _ribbonPalette.Core;
            _dynamicLight.LightEnergy = 6.2f * VfxKit.Bell(t - RadiantBurstTime, 0.04f, 0.28f);
        }
    }

    private void SpawnImpaleBurst(Vector3 pos)
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.36f,
            speedMin: 1.5f * _scale,
            speedMax: 3.6f * _scale,
            scaleMin: 0.06f * _scale,
            scaleMax: 0.14f * _scale,
            startColor: _ribbonPalette.Core,
            endColor: _bladePalette.Primary,
            gravity: new Vector3(0.0f, -5.0f, 0.0f),
            spread: 130.0f,
            starSprite: true,
            additive: true);
        sparks.Position = pos + Vector3.Up * (0.12f * _scale);
        AddChild(sparks);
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
