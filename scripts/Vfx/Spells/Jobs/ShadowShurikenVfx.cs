using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Iconic FFT Ninja Throw / Shadow Shuriken VFX: shadow smoke burst at caster, 5 razor-sharp
/// spinning 4-blade violet-silver shurikens fanning out and arcing along curved trajectories
/// with dark-violet &amp; cyan ribbons, converging with X-slash flashes and violet spark bursts.
/// </summary>
[VfxSpell("shadow_shuriken")]
public partial class ShadowShurikenVfx : VfxBaseEffect
{
    private const int ShurikenCount = 5;
    private const int RibbonSamples = 12;
    private const float FanEndTime = 0.30f;
    private const float StaggerGap = 0.05f;
    private const float FlightDuration = 0.42f;
    private const float SpinRate = 18.0f;
    private const float RibbonReelDuration = 0.30f;

    private static readonly VfxPalette ShurikenPalette = new(
        Core: new Color(0.95f, 0.94f, 1.00f, 1.0f),
        Primary: new Color(0.62f, 0.34f, 0.98f, 1.0f),
        Secondary: new Color(0.24f, 0.12f, 0.46f, 1.0f),
        DarkAccent: new Color(0.08f, 0.03f, 0.14f, 1.0f),
        LightColor: new Color(0.74f, 0.48f, 1.00f, 1.0f));

    private static readonly VfxPalette RibbonPalette = new(
        Core: new Color(0.76f, 0.96f, 1.00f, 1.0f),
        Primary: new Color(0.12f, 0.78f, 0.96f, 1.0f),
        Secondary: new Color(0.24f, 0.06f, 0.56f, 1.0f),
        DarkAccent: new Color(0.05f, 0.02f, 0.14f, 1.0f),
        LightColor: new Color(0.36f, 0.86f, 1.00f, 1.0f));

    private struct ShurikenData
    {
        public MeshInstance3D Blade;
        public StandardMaterial3D Material;
        public MeshInstance3D Ribbon;
        public MeshInstance3D SlashA;
        public MeshInstance3D SlashB;
        public Vector3 FanPos;
        public Vector3 ControlPos;
        public Vector3 HitPos;
        public Vector3 GroundPos;
        public float LaunchTime;
        public float HitTime;
        public float RollSign;
        public bool ImpactSpawned;
    }

    private readonly ShurikenData[] _shurikens = new ShurikenData[ShurikenCount];
    private readonly Vector3[] _ribbonPoints = new Vector3[RibbonSamples];
    private readonly List<MeshInstance3D> _aoeRings = new();

    private Vector3 _forward;
    private Vector3 _perp;
    private float _scale;
    private MeshInstance3D? _casterMark;
    private MeshInstance3D? _mainShockRing;
    private OmniLight3D? _dynamicLight;
    private bool _casterSmokeSpawned;
    private bool _dissipateSmokeSpawned;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 1.95f;
        ImpactTime = 0.72f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _casterSmokeSpawned = false;
        _dissipateSmokeSpawned = false;

        Vector3 toTarget = Context.TargetPos - Context.CasterPos;
        Vector3 flat = new(toTarget.X, 0.0f, toTarget.Z);
        _forward = flat.LengthSquared() > 1e-5f ? flat.Normalized() : Vector3.Forward;
        _perp = VfxKit.HorizontalPerpendicular(_forward);

        _casterMark = VfxPrimitives.CreateGroundMark(0.95f * _scale, ShurikenPalette, patternType: 1, emission: 1.9f);
        _casterMark.Position = Context.CasterPos + new Vector3(0.0f, 0.045f, 0.0f);
        AddChild(_casterMark);

        ArrayMesh shurikenMesh = CreateNinjaShurikenMesh(0.52f);
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();

        for (int i = 0; i < ShurikenCount; i++)
        {
            float frac = i / (float)(ShurikenCount - 1);
            float fanSpread = Mathf.Lerp(-1.15f, 1.15f, frac);
            float arcLift = Mathf.Cos(fanSpread * 0.85f) * 0.34f;

            Vector3 fanPos = Context.CasterPos
                + _forward * ((0.85f + 0.20f * Mathf.Cos(fanSpread)) * _scale)
                + _perp * (fanSpread * 0.92f * _scale)
                + Vector3.Up * ((0.90f + arcLift) * _scale);

            Vector3 tilePos = impactPoints[i % impactPoints.Count];
            Vector3 spreadOffset = Vector3.Zero;
            if (impactPoints.Count == 1 && i > 0)
            {
                float angle = (i - 1) * (Mathf.Tau / (ShurikenCount - 1)) + 0.35f;
                spreadOffset = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)) * (0.24f * _scale);
            }

            Vector3 hitGround = tilePos + spreadOffset;
            Vector3 hitPos = hitGround + Vector3.Up * ((0.72f + (i % 2) * 0.16f) * _scale);

            float dist = fanPos.DistanceTo(hitPos);
            float lateralArc = fanSpread * Mathf.Max(0.95f * _scale, dist * 0.32f);
            float vertArc = (0.55f + 0.30f * (1.0f - Mathf.Abs(frac - 0.5f) * 2.0f)) * _scale;
            Vector3 controlPos = fanPos.Lerp(hitPos, 0.48f) + _perp * lateralArc + Vector3.Up * vertArc;

            StandardMaterial3D bladeMat = new()
            {
                AlbedoColor = new Color(0.80f, 0.82f, 0.92f, 1.0f),
                Metallic = 0.90f,
                Roughness = 0.18f,
                EmissionEnabled = true,
                Emission = ShurikenPalette.Primary,
                EmissionEnergyMultiplier = 2.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };

            MeshInstance3D blade = new()
            {
                Mesh = shurikenMesh,
                MaterialOverride = bladeMat,
                Position = Context.CasterPos + Vector3.Up * (0.85f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(blade);

            MeshInstance3D ribbon = VfxPrimitives.CreateDynamicRibbon(RibbonPalette, emission: 3.4f, jitterAmp: 0.03f);
            ribbon.Visible = false;
            AddChild(ribbon);

            MeshInstance3D slashA = VfxPrimitives.CreateSlashArc(1.45f * _scale, 165.0f, 0.34f * _scale, RibbonPalette, emission: 3.8f);
            slashA.Visible = false;
            AddChild(slashA);

            MeshInstance3D slashB = VfxPrimitives.CreateSlashArc(1.45f * _scale, 165.0f, 0.34f * _scale, ShurikenPalette, emission: 3.6f);
            slashB.Visible = false;
            AddChild(slashB);

            float launchTime = FanEndTime + i * StaggerGap;
            _shurikens[i] = new ShurikenData
            {
                Blade = blade,
                Material = bladeMat,
                Ribbon = ribbon,
                SlashA = slashA,
                SlashB = slashB,
                FanPos = fanPos,
                ControlPos = controlPos,
                HitPos = hitPos,
                GroundPos = hitGround,
                LaunchTime = launchTime,
                HitTime = launchTime + FlightDuration,
                RollSign = (i % 2 == 0) ? 1.0f : -1.0f,
                ImpactSpawned = false
            };
        }

        _mainShockRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.56f * _scale, ShurikenPalette, emission: 3.2f);
        _mainShockRing.Position = Context.TargetPos + new Vector3(0.0f, 0.07f, 0.0f);
        _mainShockRing.Visible = false;
        AddChild(_mainShockRing);

        _aoeRings.Clear();
        int cap = Mathf.Min(impactPoints.Count, 10);
        for (int i = 0; i < cap; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.18f * _scale, 0.36f * _scale, RibbonPalette, emission: 2.6f);
            ring.Position = pt + new Vector3(0.0f, 0.06f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _aoeRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(ShurikenPalette.LightColor, energy: 1.8f, range: 6.0f * _scale);
        _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.26f, 0.20f, -1.4f);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterEffects(t);
        UpdateShurikensAndRibbons(t);
        UpdateShockRings(t);
        UpdateDissipationSmoke(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterEffects(float t)
    {
        if (!_casterSmokeSpawned && t >= 0.01f)
        {
            _casterSmokeSpawned = true;
            SpawnShadowSmokeBurst(Context.CasterPos + Vector3.Up * (0.65f * _scale), 22, 0.65f, 1.4f, 3.2f);
        }

        if (_casterMark is null)
        {
            return;
        }

        float reveal = VfxKit.EaseOutCubic(VfxKit.Clamp01(t / 0.18f));
        float fade = 1.0f - VfxKit.SmoothStep(0.35f, 0.85f, t);
        _casterMark.Visible = fade > 0.01f;
        _casterMark.Scale = Vector3.One * reveal;
        VfxPrimitives.SetShaderParam(_casterMark, "progress", reveal);
        VfxPrimitives.SetShaderParam(_casterMark, "fade", fade);
    }

    private void UpdateShurikensAndRibbons(float t)
    {
        Vector3 fanOrigin = Context.CasterPos + Vector3.Up * (0.85f * _scale);

        for (int i = 0; i < ShurikenCount; i++)
        {
            ref ShurikenData s = ref _shurikens[i];

            if (t < s.HitTime)
            {
                s.Blade.Visible = true;
                float appearU = VfxKit.Clamp01(t / 0.16f);
                float scalePop = VfxKit.EaseOutBack(appearU);
                Vector3 pos = EvaluateShurikenPos(in s, fanOrigin, t);
                float spinAngle = t * SpinRate * s.RollSign + i * 0.6f;
                Basis pitched = new Basis(Vector3.Right, 0.55f) * new Basis(Vector3.Up, spinAngle);
                float bladeScale = _scale * scalePop;
                s.Blade.Transform = new Transform3D(
                    new Basis(pitched.X * bladeScale, pitched.Y * bladeScale, pitched.Z * bladeScale),
                    pos);

                s.Material.AlbedoColor = new Color(0.80f, 0.82f, 0.92f, appearU);
                s.Material.EmissionEnergyMultiplier = 2.2f + (t >= s.LaunchTime ? 1.4f : 0.0f);
            }
            else
            {
                s.Blade.Visible = false;
                if (!s.ImpactSpawned)
                {
                    s.ImpactSpawned = true;
                    SpawnShurikenHitBurst(s.HitPos);
                }
            }

            UpdateShurikenRibbon(in s, fanOrigin, t);
            UpdateXSlash(in s, t);
        }
    }

    private Vector3 EvaluateShurikenPos(in ShurikenData s, Vector3 fanOrigin, float sampleT)
    {
        if (sampleT <= s.LaunchTime)
        {
            float fanU = VfxKit.EaseOutCubic(VfxKit.Clamp01(sampleT / FanEndTime));
            Vector3 hover = Vector3.Up * (Mathf.Sin(sampleT * 10.0f + s.RollSign) * 0.03f * _scale);
            return fanOrigin.Lerp(s.FanPos, fanU) + hover;
        }

        float flightU = VfxKit.EaseInCubic(VfxKit.Clamp01((sampleT - s.LaunchTime) / FlightDuration));
        return VfxKit.BezierQuad(s.FanPos, s.ControlPos, s.HitPos, flightU);
    }

    private void UpdateShurikenRibbon(in ShurikenData s, Vector3 fanOrigin, float t)
    {
        if (t < s.LaunchTime + 0.02f)
        {
            s.Ribbon.Visible = false;
            return;
        }

        float headTime;
        float tailTime;
        float fade;

        if (t <= s.HitTime)
        {
            headTime = t;
            tailTime = Mathf.Max(s.LaunchTime, t - 0.24f);
            fade = 1.0f;
        }
        else
        {
            float reelU = VfxKit.Clamp01((t - s.HitTime) / RibbonReelDuration);
            headTime = s.HitTime;
            float baseTail = Mathf.Max(s.LaunchTime, s.HitTime - 0.24f);
            tailTime = Mathf.Lerp(baseTail, s.HitTime, VfxKit.EaseOutCubic(reelU));
            fade = 1.0f - VfxKit.SmoothStep(0.0f, 1.0f, reelU);
        }

        if (headTime - tailTime < 0.008f || fade <= 0.02f)
        {
            s.Ribbon.Visible = false;
            return;
        }

        s.Ribbon.Visible = true;
        for (int idx = 0; idx < RibbonSamples; idx++)
        {
            float frac = idx / (float)(RibbonSamples - 1);
            float sampleT = Mathf.Lerp(headTime, tailTime, frac);
            _ribbonPoints[idx] = EvaluateShurikenPos(in s, fanOrigin, sampleT);
        }

        VfxPrimitives.SetShaderParam(s.Ribbon, "alpha_scale", fade);
        VfxPrimitives.UpdateRibbon(s.Ribbon, _ribbonPoints, 0.16f * _scale * fade, 0.02f * _scale * fade);
    }

    private void UpdateXSlash(in ShurikenData s, float t)
    {
        UpdateSingleSlash(s.SlashA, s.HitPos, t, s.HitTime, 0.26f, 0.72f);
        UpdateSingleSlash(s.SlashB, s.HitPos, t, s.HitTime + 0.03f, 0.26f, -0.72f);
    }

    private void UpdateSingleSlash(
        MeshInstance3D slash,
        Vector3 hitPos,
        float t,
        float startTime,
        float duration,
        float rollRad)
    {
        float endTime = startTime + duration;
        if (t < startTime || t > endTime)
        {
            slash.Visible = false;
            return;
        }

        slash.Visible = true;
        float u = VfxKit.Clamp01((t - startTime) / duration);
        float progress = VfxKit.EaseOutCubic(u);
        float alpha = 1.0f - VfxKit.SmoothStep(0.35f, 1.0f, u);

        Basis basis = new(_perp, Vector3.Up, -_forward);
        slash.Transform = new Transform3D(
            basis.Rotated(_forward, rollRad).Rotated(_perp, 0.18f),
            hitPos);

        VfxPrimitives.SetShaderParam(slash, "progress", progress);
        VfxPrimitives.SetShaderParam(slash, "alpha_scale", alpha);
    }

    private void UpdateShockRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_mainShockRing is not null)
            {
                _mainShockRing.Visible = false;
            }
            for (int i = 0; i < _aoeRings.Count; i++)
            {
                _aoeRings[i].Visible = false;
            }
            return;
        }

        float u = VfxKit.Clamp01((t - ImpactTime) / 0.55f);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float expand = Mathf.Lerp(0.35f, 2.5f * _scale, VfxKit.EaseOutCubic(u));

        if (_mainShockRing is not null)
        {
            _mainShockRing.Visible = u < 0.99f;
            _mainShockRing.Scale = new Vector3(expand, 1.0f, expand);
            if (_mainShockRing.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(ShurikenPalette.Primary.R, ShurikenPalette.Primary.G, ShurikenPalette.Primary.B, alpha);
                std.EmissionEnergyMultiplier = 3.2f * alpha;
            }
        }

        float secExpand = Mathf.Lerp(0.30f, 1.75f * _scale, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _aoeRings.Count; i++)
        {
            MeshInstance3D ring = _aoeRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(secExpand, 1.0f, secExpand);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(RibbonPalette.Primary.R, RibbonPalette.Primary.G, RibbonPalette.Primary.B, alpha * 0.85f);
                secMat.EmissionEnergyMultiplier = 2.6f * alpha;
            }
        }
    }

    private void UpdateDissipationSmoke(float t)
    {
        if (t >= 1.12f && !_dissipateSmokeSpawned)
        {
            _dissipateSmokeSpawned = true;
            SpawnShadowSmokeBurst(Context.TargetPos + Vector3.Up * (0.45f * _scale), 24, 0.78f, 0.9f, 2.4f);
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < FanEndTime)
        {
            _dynamicLight.Position = Context.CasterPos + Vector3.Up * (1.0f * _scale);
            _dynamicLight.LightColor = ShurikenPalette.LightColor;
            _dynamicLight.LightEnergy = Mathf.Lerp(0.4f, 2.2f, VfxKit.Clamp01(t / FanEndTime));
        }
        else if (t < 1.10f)
        {
            float travelU = VfxKit.Clamp01((t - FanEndTime) / (1.05f - FanEndTime));
            _dynamicLight.Position = Context.CasterPos.Lerp(Context.TargetPos, travelU) + Vector3.Up * (0.9f * _scale);
            _dynamicLight.LightColor = ShurikenPalette.LightColor.Lerp(RibbonPalette.LightColor, VfxKit.Flicker(t, 20.0f));
            float hitSpike = 0.0f;
            for (int i = 0; i < ShurikenCount; i++)
            {
                hitSpike += VfxKit.Bell(t - _shurikens[i].HitTime, 0.02f, 0.12f);
            }
            _dynamicLight.LightEnergy = 2.0f + 2.2f * Mathf.Min(hitSpike, 2.0f);
        }
        else
        {
            float fadeOut = 1.0f - VfxKit.SmoothStep(1.10f, Duration, t);
            _dynamicLight.Position = Context.TargetPos + Vector3.Up * (0.75f * _scale);
            _dynamicLight.LightEnergy = 2.4f * fadeOut;
        }
    }

    private void SpawnShadowSmokeBurst(Vector3 pos, int count, float lifetime, float speedMin, float speedMax)
    {
        CpuParticles3D smoke = VfxPrimitives.CreateParticleBurst(
            count: count,
            lifetime: lifetime,
            speedMin: speedMin * _scale,
            speedMax: speedMax * _scale,
            scaleMin: 0.28f * _scale,
            scaleMax: 0.56f * _scale,
            startColor: new Color(0.09f, 0.05f, 0.24f, 0.92f),
            endColor: new Color(0.03f, 0.02f, 0.12f, 0.0f),
            gravity: new Vector3(0.0f, 0.7f, 0.0f),
            spread: 175.0f,
            starSprite: false,
            additive: false);
        if (smoke.Mesh is QuadMesh quad && quad.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
        smoke.Position = pos;
        AddChild(smoke);

        // Volumetric dark-indigo shadow smoke puff cluster using CreateSmokePuffMaterial
        StandardMaterial3D puffMat = VfxPrimitives.CreateSmokePuffMaterial(
            new Color(0.06f, 0.04f, 0.18f),
            new Color(0.24f, 0.10f, 0.52f),
            alpha: 0.86f);
        for (int p = 0; p < 5; p++)
        {
            float a = (p / 5.0f) * Mathf.Tau;
            float r = (0.26f + 0.12f * (p % 2)) * _scale;
            MeshInstance3D puff = new()
            {
                Mesh = new SphereMesh { Radius = r, Height = r * 1.5f, RadialSegments = 12, Rings = 8 },
                MaterialOverride = puffMat,
                Position = pos + new Vector3(Mathf.Cos(a) * 0.34f * _scale, 0.08f * p * _scale, Mathf.Sin(a) * 0.34f * _scale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(puff);
            Tween tw = CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(puff, "scale", Vector3.One * 1.85f, lifetime);
            tw.TweenProperty(puff, "position", puff.Position + Vector3.Up * (0.45f * _scale), lifetime);
            tw.TweenProperty(puffMat, "albedo_color:a", 0.0f, lifetime);
            tw.Chain().TweenCallback(Callable.From(puff.QueueFree));
        }
    }

    private static ArrayMesh CreateNinjaShurikenMesh(float outerRadius = 0.52f)
    {
        float innerRadius = outerRadius * 0.24f;
        float halfThick = outerRadius * 0.07f;
        Vector3 topCenter = new(0.0f, halfThick, 0.0f);
        Vector3 botCenter = new(0.0f, -halfThick, 0.0f);

        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < 4; i++)
        {
            float tipAngle = i * Mathf.Pi * 0.5f;
            float prevWaistAngle = tipAngle - Mathf.Pi * 0.25f + 0.16f;
            float nextWaistAngle = tipAngle + Mathf.Pi * 0.25f + 0.16f;

            Vector3 tip = new(Mathf.Cos(tipAngle) * outerRadius, 0.0f, Mathf.Sin(tipAngle) * outerRadius);
            Vector3 waistPrev = new(Mathf.Cos(prevWaistAngle) * innerRadius, 0.0f, Mathf.Sin(prevWaistAngle) * innerRadius);
            Vector3 waistNext = new(Mathf.Cos(nextWaistAngle) * innerRadius, 0.0f, Mathf.Sin(nextWaistAngle) * innerRadius);

            AddShurikenTri(st, topCenter, waistPrev, tip);
            AddShurikenTri(st, topCenter, tip, waistNext);
            AddShurikenTri(st, botCenter, tip, waistPrev);
            AddShurikenTri(st, botCenter, waistNext, tip);
        }

        return st.Commit();
    }

    private static void AddShurikenTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;
        st.SetNormal(n);
        st.AddVertex(a);
        st.SetNormal(n);
        st.AddVertex(b);
        st.SetNormal(n);
        st.AddVertex(c);
    }

    private void SpawnShurikenHitBurst(Vector3 hitPos)
    {
        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 0.46f,
            speedMin: 2.0f * _scale,
            speedMax: 5.2f * _scale,
            scaleMin: 0.07f * _scale,
            scaleMax: 0.17f * _scale,
            startColor: RibbonPalette.Core,
            endColor: ShurikenPalette.Primary,
            gravity: new Vector3(0.0f, -3.5f, 0.0f),
            spread: 170.0f,
            starSprite: true,
            additive: true);
        sparks.Position = hitPos;
        AddChild(sparks);
    }
}
