using System;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Aether Blink VFX (FFT Teleport): an arcane seal and rising cyan-violet light threads dissolve
/// the caster's origin point, flash an instantaneous horizontal phase-warp tether to the target,
/// and ignite an arrival rune seal, shock ring, and star-spark burst at ImpactTime.
/// </summary>
[VfxSpell("aether_blink")]
public partial class AetherBlinkVfx : VfxBaseEffect
{
    private const int ThreadCount = 8;
    private const int ThreadSamples = 8;
    private const int WarpSamples = 14;

    private const float OverlapStart = 0.45f;
    private const float OverlapEnd = 1.05f;
    private const float WarpStart = 0.52f;
    private const float WarpEnd = 0.95f;
    private const float Phase2End = 1.25f;

    private static readonly VfxPalette CyanVioletPhase = new(
        Core: new Color(0.95f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.24f, 0.92f, 1.00f, 1.0f),
        Secondary: new Color(0.66f, 0.24f, 0.98f, 1.0f),
        DarkAccent: new Color(0.08f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.54f, 0.92f, 1.00f, 1.0f));

    private static readonly VfxPalette VioletWhiteArrive = new(
        Core: new Color(1.00f, 0.98f, 1.00f, 1.0f),
        Primary: new Color(0.76f, 0.44f, 1.00f, 1.0f),
        Secondary: new Color(0.20f, 0.82f, 1.00f, 1.0f),
        DarkAccent: new Color(0.10f, 0.06f, 0.26f, 1.0f),
        LightColor: new Color(0.82f, 0.86f, 1.00f, 1.0f));

    private readonly MeshInstance3D[] _departThreads = new MeshInstance3D[ThreadCount];
    private readonly MeshInstance3D[] _arriveThreads = new MeshInstance3D[ThreadCount];
    private readonly Vector3[] _threadBuffer = new Vector3[ThreadSamples];
    private readonly Vector3[] _warpBuffer = new Vector3[WarpSamples];

    private float _scale;
    private MeshInstance3D? _departSeal;
    private MeshInstance3D? _departCylinder;
    private MeshInstance3D? _departRift;
    private MeshInstance3D? _departRiftCore;
    private MeshInstance3D? _warpTether;
    private MeshInstance3D? _arriveSeal;
    private MeshInstance3D? _arriveCylinder;
    private MeshInstance3D? _arriveRift;
    private MeshInstance3D? _arriveRiftCore;
    private MeshInstance3D? _arriveShockRing;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 1.75f;
        ImpactTime = 0.72f;

        _scale = Mathf.Max(0.4f, Context.Scale);

        // Origin departure seal + dissolving phase cylinder.
        _departSeal = VfxPrimitives.CreateRuneSeal(0.82f * _scale, CyanVioletPhase, starPoints: 6, spinSpeed: 1.7f, emission: 2.9f);
        _departSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_departSeal);

        _departCylinder = VfxPrimitives.CreateEnergyCylinder(
            0.54f * _scale,
            0.62f * _scale,
            2.15f * _scale,
            CyanVioletPhase,
            emission: 2.9f,
            scroll: new Vector2(1.1f, -2.8f));
        _departCylinder.Position = Context.CasterPos + Vector3.Up * (1.08f * _scale);
        AddChild(_departCylinder);

        // Twin vertical diamond dimensional rift slits at CasterPos & TargetPos.
        ArrayMesh riftOuterMesh = CreateDimensionalRiftMesh(0.58f * _scale, 2.35f * _scale);
        ArrayMesh riftInnerMesh = CreateDimensionalRiftMesh(0.32f * _scale, 1.95f * _scale);

        _departRift = new MeshInstance3D
        {
            Mesh = riftOuterMesh,
            MaterialOverride = VfxPrimitives.CreateEnergyMaterial(CyanVioletPhase, emission: 2.6f, noiseScale: 3.5f, scroll: new Vector2(0.0f, -2.2f), displaceAmp: 0.02f, fresnelPower: 1.8f),
            Position = Context.CasterPos + Vector3.Up * (1.18f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_departRift);

        _departRiftCore = new MeshInstance3D
        {
            Mesh = riftInnerMesh,
            MaterialOverride = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.01f, 0.005f, 0.04f), CyanVioletPhase.Primary, 0.96f),
            Position = Context.CasterPos + Vector3.Up * (1.18f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_departRiftCore);

        // 8 vertical glowing cyan-violet light threads around caster and target.
        for (int i = 0; i < ThreadCount; i++)
        {
            VfxPalette threadPal = (i % 2 == 0) ? CyanVioletPhase : VioletWhiteArrive;
            MeshInstance3D departThread = VfxPrimitives.CreateDynamicRibbon(threadPal, emission: 3.4f, jitterAmp: 0.025f);
            AddChild(departThread);
            _departThreads[i] = departThread;

            MeshInstance3D arriveThread = VfxPrimitives.CreateDynamicRibbon(threadPal, emission: 3.4f, jitterAmp: 0.025f);
            arriveThread.Visible = false;
            AddChild(arriveThread);
            _arriveThreads[i] = arriveThread;
        }

        // Blazing horizontal phase-warp tether ribbon connecting origin to destination.
        _warpTether = VfxPrimitives.CreateDynamicRibbon(CyanVioletPhase, emission: 4.8f, jitterAmp: 0.075f);
        _warpTether.Visible = false;
        AddChild(_warpTether);

        // Arrival seal, phase shimmer cylinder, and shock ring at TargetPos.
        _arriveSeal = VfxPrimitives.CreateRuneSeal(0.88f * _scale, VioletWhiteArrive, starPoints: 6, spinSpeed: -1.9f, emission: 3.2f);
        _arriveSeal.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _arriveSeal.Visible = false;
        AddChild(_arriveSeal);

        _arriveCylinder = VfxPrimitives.CreateEnergyCylinder(
            0.56f * _scale,
            0.56f * _scale,
            2.20f * _scale,
            VioletWhiteArrive,
            emission: 2.8f,
            scroll: new Vector2(-1.0f, 2.4f));
        _arriveCylinder.Position = Context.TargetPos + Vector3.Up * (1.10f * _scale);
        _arriveCylinder.Visible = false;
        AddChild(_arriveCylinder);

        _arriveRift = new MeshInstance3D
        {
            Mesh = riftOuterMesh,
            MaterialOverride = VfxPrimitives.CreateEnergyMaterial(VioletWhiteArrive, emission: 2.6f, noiseScale: 3.5f, scroll: new Vector2(0.0f, 2.2f), displaceAmp: 0.02f, fresnelPower: 1.8f),
            Position = Context.TargetPos + Vector3.Up * (1.18f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_arriveRift);

        _arriveRiftCore = new MeshInstance3D
        {
            Mesh = riftInnerMesh,
            MaterialOverride = VfxPrimitives.CreateDarkCoreMaterial(new Color(0.01f, 0.005f, 0.04f), VioletWhiteArrive.Primary, 0.96f),
            Position = Context.TargetPos + Vector3.Up * (1.18f * _scale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_arriveRiftCore);

        _arriveShockRing = VfxPrimitives.CreateShockRing(0.24f * _scale, 0.50f * _scale, CyanVioletPhase, emission: 3.6f);
        _arriveShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _arriveShockRing.Visible = false;
        AddChild(_arriveShockRing);

        _dynamicLight = VfxPrimitives.CreateDynamicLight(CyanVioletPhase.LightColor, energy: 2.0f, range: 6.2f * _scale);
        _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.18f, 0.18f, -1.1f);

        // Bright cyan-white star-spark burst at TargetPos right when gameplay teleports the pawn.
        CpuParticles3D arrivalBurst = VfxPrimitives.CreateParticleBurst(
            count: 36,
            lifetime: 0.64f,
            speedMin: 2.0f * _scale,
            speedMax: 5.4f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.20f * _scale,
            startColor: CyanVioletPhase.Core,
            endColor: VioletWhiteArrive.Primary,
            gravity: new Vector3(0.0f, -1.1f, 0.0f),
            spread: 175.0f,
            starSprite: true,
            additive: true);
        arrivalBurst.Position = Context.TargetPos + Vector3.Up * (0.92f * _scale);
        AddChild(arrivalBurst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateDeparture(t);
        UpdateWarpTether(t);
        UpdateArrival(t);
        UpdateDynamicLight(t);
    }

    private void UpdateDeparture(float t)
    {
        if (_departSeal is not null)
        {
            float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.20f));
            float fade = 1.0f - VfxKit.SmoothStep(0.75f, OverlapEnd, t);
            _departSeal.Visible = fade > 0.01f;
            _departSeal.Scale = Vector3.One * (open * Mathf.Lerp(0.8f, 1.05f, fade));
            _departSeal.Rotation = new Vector3(0.0f, t * 2.8f, 0.0f);
            VfxPrimitives.SetShaderParam(_departSeal, "progress", open * fade);
            VfxPrimitives.SetShaderParam(_departSeal, "emission_strength", 2.9f * fade);
        }

        if (_departCylinder is not null)
        {
            float cylAlive = 1.0f - VfxKit.SmoothStep(0.72f, OverlapEnd, t);
            _departCylinder.Visible = cylAlive > 0.01f && t >= 0.04f;
            if (_departCylinder.Visible)
            {
                float open = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.18f));
                float tighten = Mathf.Lerp(1.12f, 0.42f, VfxKit.SmoothStep(0.32f, OverlapEnd, t));
                float dissolve = VfxKit.SmoothStep(0.55f, OverlapEnd, t);
                _departCylinder.Scale = new Vector3(open * tighten, Mathf.Lerp(0.6f, 1.15f, open), open * tighten);
                _departCylinder.Rotation = new Vector3(0.0f, t * 3.4f, 0.0f);
                VfxPrimitives.SetShaderParam(_departCylinder, "dissolve", dissolve);
                VfxPrimitives.SetShaderParam(_departCylinder, "alpha_scale", 0.78f * cylAlive);
            }
        }

        UpdateDimensionalRift(_departRift, _departRiftCore, t, 0.08f, OverlapEnd, 1.0f);

        UpdateVerticalThreads(
            _departThreads,
            Context.CasterPos,
            t,
            startTime: 0.05f,
            endTime: OverlapEnd,
            spinDir: 1.0f);
    }

    private void UpdateWarpTether(float t)
    {
        if (_warpTether is null)
        {
            return;
        }

        if (t < WarpStart || t > WarpEnd)
        {
            _warpTether.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - WarpStart) / (WarpEnd - WarpStart));
        float spanEnv = VfxKit.Span(t, WarpStart, WarpEnd, soft: 0.10f);
        float impactBoost = 1.0f + 0.30f * VfxKit.Bell(t - ImpactTime, 0.03f, 0.14f);
        float width = 0.46f * _scale * spanEnv * impactBoost;
        if (width <= 0.01f)
        {
            _warpTether.Visible = false;
            return;
        }

        Vector3 start = Context.CasterPos + Vector3.Up * (0.98f * _scale);
        Vector3 end = Context.TargetPos + Vector3.Up * (0.98f * _scale);
        if (start.DistanceSquaredTo(end) < 0.04f)
        {
            // Point-blank fallback: vertical phase flash column so ribbon never degenerates.
            end = start + Vector3.Up * (2.40f * _scale);
        }

        Vector3 dir = end - start;
        Vector3 side = VfxKit.HorizontalPerpendicular(dir);
        for (int i = 0; i < WarpSamples; i++)
        {
            float frac = i / (float)(WarpSamples - 1);
            Vector3 p = start.Lerp(end, frac);
            float arch = Mathf.Sin(frac * Mathf.Pi);
            float wave = Mathf.Sin(frac * 10.0f - t * 38.0f) * 0.09f * _scale * arch;
            p += Vector3.Up * (0.16f * _scale * arch) + side * wave;
            _warpBuffer[i] = p;
        }

        _warpTether.Visible = true;
        VfxPrimitives.UpdateRibbon(_warpTether, _warpBuffer, width * 0.72f, width * 1.15f);
        VfxPrimitives.SetShaderParam(_warpTether, "alpha_scale", VfxKit.Clamp01(1.1f * (1.0f - 0.35f * u)));
    }

    private void UpdateArrival(float t)
    {
        if (_arriveSeal is not null)
        {
            if (t < OverlapStart)
            {
                _arriveSeal.Visible = false;
            }
            else
            {
                float open = VfxKit.EaseOutBack(VfxKit.Clamp01((t - OverlapStart) / 0.22f));
                float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration - 0.08f, t);
                _arriveSeal.Visible = fade > 0.01f;
                _arriveSeal.Scale = Vector3.One * (open * Mathf.Lerp(0.65f, 1.0f, fade));
                _arriveSeal.Rotation = new Vector3(0.0f, -t * 2.6f, 0.0f);
                VfxPrimitives.SetShaderParam(_arriveSeal, "progress", open * fade);
                VfxPrimitives.SetShaderParam(_arriveSeal, "emission_strength", 3.2f * fade);
            }
        }

        if (_arriveCylinder is not null)
        {
            if (t < OverlapStart || t > Phase2End)
            {
                _arriveCylinder.Visible = false;
            }
            else
            {
                float u = VfxKit.Clamp01((t - OverlapStart) / (Phase2End - OverlapStart));
                float fadeIn = VfxKit.SmoothStep(0.0f, 0.25f, u);
                float fadeOut = 1.0f - VfxKit.SmoothStep(0.50f, 1.0f, u);
                float fade = fadeIn * fadeOut;
                _arriveCylinder.Visible = fade > 0.01f;
                float expand = Mathf.Lerp(0.52f, 1.18f, VfxKit.EaseOutCubic(u));
                _arriveCylinder.Scale = new Vector3(expand, 1.0f, expand);
                _arriveCylinder.Rotation = new Vector3(0.0f, -t * 3.0f, 0.0f);
                VfxPrimitives.SetShaderParam(_arriveCylinder, "dissolve", VfxKit.SmoothStep(0.42f, 0.95f, u));
                VfxPrimitives.SetShaderParam(_arriveCylinder, "alpha_scale", 0.72f * fade);
            }
        }

        UpdateDimensionalRift(_arriveRift, _arriveRiftCore, t, OverlapStart, 1.45f, -1.0f);

        if (_arriveShockRing is not null)
        {
            if (t < ImpactTime)
            {
                _arriveShockRing.Visible = false;
            }
            else
            {
                float ringU = VfxKit.Clamp01((t - ImpactTime) / (Phase2End - ImpactTime));
                _arriveShockRing.Visible = ringU < 0.99f;
                float expand = Mathf.Lerp(0.28f, 3.25f * _scale, VfxKit.EaseOutCubic(ringU));
                _arriveShockRing.Scale = new Vector3(expand, 1.0f, expand);
                float alpha = (1.0f - VfxKit.EaseOutQuad(ringU)) * 0.95f;
                if (_arriveShockRing.MaterialOverride is StandardMaterial3D std)
                {
                    std.AlbedoColor = new Color(CyanVioletPhase.Primary.R, CyanVioletPhase.Primary.G, CyanVioletPhase.Primary.B, alpha);
                    std.EmissionEnergyMultiplier = 3.6f * (1.0f - ringU * 0.6f);
                }
            }
        }

        // Phase 2–3: arrival light threads rise and vanish cleanly.
        UpdateVerticalThreads(
            _arriveThreads,
            Context.TargetPos,
            t,
            startTime: ImpactTime,
            endTime: Duration,
            spinDir: -1.0f);
    }

    private void UpdateVerticalThreads(
        MeshInstance3D[] threads,
        Vector3 anchorPos,
        float t,
        float startTime,
        float endTime,
        float spinDir)
    {
        float window = endTime - startTime;
        if (window <= 0.01f)
        {
            return;
        }

        for (int i = 0; i < ThreadCount; i++)
        {
            MeshInstance3D ribbon = threads[i];
            float delay = 0.03f * (i % 4);
            float localStart = startTime + delay;
            if (t < localStart || t > endTime)
            {
                ribbon.Visible = false;
                continue;
            }

            float u = VfxKit.Clamp01((t - localStart) / Mathf.Max(0.15f, endTime - localStart));
            float alphaEnv = VfxKit.Span(u, 0.0f, 1.0f, soft: 0.22f);
            if (alphaEnv <= 0.01f)
            {
                ribbon.Visible = false;
                continue;
            }

            float angle = (i / (float)ThreadCount) * Mathf.Tau + spinDir * t * 1.4f;
            float radius = (0.44f + 0.18f * VfxKit.Hash(i, 9, 27)) * _scale;
            float climbMax = (2.85f + 0.35f * (i % 2)) * _scale;
            float yHead = Mathf.Lerp(0.15f * _scale, climbMax, VfxKit.EaseOutCubic(u));
            float threadLen = Mathf.Lerp(0.95f, 1.35f, Mathf.Sin(u * Mathf.Pi)) * _scale;
            float yTail = Mathf.Max(0.02f, yHead - threadLen);

            Vector3 xzOffset = new(Mathf.Cos(angle) * radius, 0.0f, Mathf.Sin(angle) * radius);
            for (int s = 0; s < ThreadSamples; s++)
            {
                float frac = s / (float)(ThreadSamples - 1);
                float y = Mathf.Lerp(yHead, yTail, frac);
                float swirl = 0.04f * _scale * Mathf.Sin(frac * Mathf.Pi + t * 8.0f + i);
                _threadBuffer[s] = anchorPos + xzOffset + new Vector3(swirl, y, -swirl * 0.6f);
            }

            ribbon.Visible = true;
            float w = 0.24f * _scale * alphaEnv;
            VfxPrimitives.UpdateRibbon(ribbon, _threadBuffer, w, w * 0.25f);
            VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", alphaEnv);
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < WarpStart)
        {
            float build = VfxKit.SmoothStep(0.0f, 0.30f, t);
            _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
            _dynamicLight.LightColor = CyanVioletPhase.LightColor;
            _dynamicLight.LightEnergy = Mathf.Min(2.8f, 2.1f * build);
        }
        else if (t < ImpactTime)
        {
            float warpU = VfxKit.Clamp01((t - WarpStart) / (ImpactTime - WarpStart));
            _dynamicLight.Position = Context.CasterPos.Lerp(Context.TargetPos, warpU) + Vector3.Up * (1.05f * _scale);
            _dynamicLight.LightColor = CyanVioletPhase.LightColor.Lerp(VioletWhiteArrive.Primary, warpU);
            _dynamicLight.LightEnergy = Mathf.Min(2.8f, Mathf.Lerp(2.1f, 2.75f, warpU));
        }
        else
        {
            float age = t - ImpactTime;
            float bell = VfxKit.Bell(age, 0.04f, 0.28f);
            float fade = 1.0f - VfxKit.SmoothStep(Phase2End, Duration, t);
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (1.0f * _scale);
            _dynamicLight.LightColor = CyanVioletPhase.LightColor.Lerp(VioletWhiteArrive.Primary, 0.65f);
            _dynamicLight.LightEnergy = Mathf.Min(2.8f, (2.35f * bell + 0.45f) * fade);
        }
    }

    private static void UpdateDimensionalRift(
        MeshInstance3D? outerRift,
        MeshInstance3D? innerCore,
        float t,
        float startTime,
        float endTime,
        float spinDir)
    {
        if (outerRift is null || innerCore is null)
        {
            return;
        }

        float span = VfxKit.Span(t, startTime, endTime, soft: 0.16f);
        if (span <= 0.01f)
        {
            outerRift.Visible = false;
            innerCore.Visible = false;
            return;
        }

        float u = VfxKit.Clamp01((t - startTime) / Mathf.Max(0.1f, endTime - startTime));
        float openWidth = VfxKit.EaseOutBack(VfxKit.Clamp01(u / 0.30f)) * (1.0f - VfxKit.SmoothStep(0.70f, 1.0f, u) * 0.85f);
        float heightScale = VfxKit.EaseOutCubic(VfxKit.Clamp01(u / 0.22f)) * (1.0f - VfxKit.SmoothStep(0.80f, 1.0f, u) * 0.5f);
        Vector3 riftScale = new(Mathf.Max(0.08f, openWidth), Mathf.Max(0.12f, heightScale), Mathf.Max(0.08f, openWidth));
        Vector3 riftRot = new(0.0f, spinDir * t * 0.85f, 0.0f);

        outerRift.Visible = true;
        outerRift.Scale = riftScale;
        outerRift.Rotation = riftRot;
        VfxPrimitives.SetShaderParam(outerRift, "alpha_scale", 0.90f * span);

        innerCore.Visible = true;
        innerCore.Scale = riftScale;
        innerCore.Rotation = riftRot;
        if (innerCore.MaterialOverride is StandardMaterial3D std)
        {
            Color baseCol = std.AlbedoColor;
            std.AlbedoColor = new Color(baseCol.R, baseCol.G, baseCol.B, 0.96f * span);
        }
    }

    private static ArrayMesh CreateDimensionalRiftMesh(float width, float height)
    {
        float hw = width * 0.5f;
        float hh = height * 0.5f;
        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Two crossed vertical diamond planes so the dimensional slit reads 3D from any camera yaw.
        for (int p = 0; p < 2; p++)
        {
            float angle = p * (Mathf.Pi * 0.5f) + Mathf.Pi * 0.25f;
            float cx = Mathf.Cos(angle) * hw;
            float cz = Mathf.Sin(angle) * hw;
            Vector3 left = new(-cx, 0.0f, -cz);
            Vector3 right = new(cx, 0.0f, cz);
            Vector3 top = new(0.0f, hh, 0.0f);
            Vector3 bot = new(0.0f, -hh, 0.0f);

            AddRiftTriangle(st, left, top, right, new Vector2(0.0f, 0.5f), new Vector2(0.5f, 0.0f), new Vector2(1.0f, 0.5f));
            AddRiftTriangle(st, left, right, bot, new Vector2(0.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(0.5f, 1.0f));
        }

        return st.Commit();
    }

    private static void AddRiftTriangle(
        SurfaceTool st,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector2 uvA,
        Vector2 uvB,
        Vector2 uvC)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Forward;

        st.SetNormal(n);
        st.SetUV(uvA);
        st.AddVertex(a);
        st.SetNormal(n);
        st.SetUV(uvB);
        st.AddVertex(b);
        st.SetNormal(n);
        st.SetUV(uvC);
        st.AddVertex(c);
    }
}
