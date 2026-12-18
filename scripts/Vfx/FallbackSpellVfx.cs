using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// General-purpose procedural spell VFX used whenever a spell's VfxId has no dedicated custom class in VfxRegistry.
/// Renders a floor rune seal, arcing energy orb with trail ribbon, expanding shockwave rings, burst particles, and dynamic OmniLight3D.
/// </summary>
public partial class FallbackSpellVfx : VfxBaseEffect
{
    private const int MaxSecondaryRings = 12;

    private readonly Vector3[] _trailPoints = new Vector3[10];
    private readonly List<MeshInstance3D> _secondaryRings = new();

    private Vector3 _startPos;
    private Vector3 _endPos;
    private float _arcHeight;
    private float _scale;
    private bool _isPointBlank;

    private MeshInstance3D? _casterSeal;
    private MeshInstance3D? _orbMesh;
    private MeshInstance3D? _trailRibbon;
    private MeshInstance3D? _impactRing;
    private OmniLight3D? _dynamicLight;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        Duration = 1.05f;
        ImpactTime = 0.44f;

        _scale = Mathf.Max(0.4f, Context.Scale);
        _startPos = Context.CasterPos + new Vector3(0.0f, 0.85f, 0.0f);
        _endPos = Context.TargetPos + new Vector3(0.0f, 0.45f, 0.0f);

        float horizontalDist = new Vector2(_endPos.X - _startPos.X, _endPos.Z - _startPos.Z).Length();
        _isPointBlank = horizontalDist < 0.2f;
        _arcHeight = _isPointBlank
            ? 0.0f
            : Mathf.Clamp(0.75f + horizontalDist * 0.28f, 0.85f, 3.0f);

        _casterSeal = VfxPrimitives.CreateRuneSeal(0.68f * _scale, Palette, starPoints: 6, spinSpeed: 1.2f, emission: 2.8f);
        _casterSeal.Position = Context.CasterPos + new Vector3(0.0f, 0.05f, 0.0f);
        AddChild(_casterSeal);

        _orbMesh = VfxPrimitives.CreateEnergySphere(0.18f * _scale, Palette, emission: 3.4f, displaceAmp: 0.05f);
        _orbMesh.Position = _isPointBlank ? Context.TargetPos + new Vector3(0.0f, 1.55f, 0.0f) : _startPos;
        AddChild(_orbMesh);

        if (!_isPointBlank)
        {
            _trailRibbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 2.8f, jitterAmp: 0.04f);
            AddChild(_trailRibbon);
        }

        _impactRing = VfxPrimitives.CreateShockRing(0.28f * _scale, 0.48f * _scale, Palette, emission: 3.2f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _secondaryRings.Clear();
        IReadOnlyList<Vector3> impactPoints = GetImpactPoints();
        int count = Mathf.Min(impactPoints.Count, MaxSecondaryRings);
        for (int i = 0; i < count; i++)
        {
            Vector3 pt = impactPoints[i];
            if (pt.DistanceSquaredTo(Context.TargetPos) < 0.04f)
            {
                continue;
            }

            MeshInstance3D ring = VfxPrimitives.CreateShockRing(0.20f * _scale, 0.34f * _scale, Palette, emission: 2.4f);
            ring.Position = pt + new Vector3(0.0f, 0.055f, 0.0f);
            ring.Visible = false;
            AddChild(ring);
            _secondaryRings.Add(ring);
        }

        _dynamicLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, energy: 2.0f, range: 5.0f * _scale);
        _dynamicLight.Position = _orbMesh.Position;
        AddChild(_dynamicLight);
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.20f, 0.22f, -1.0f);

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 28,
            lifetime: 0.50f,
            speedMin: 1.8f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Secondary,
            gravity: new Vector3(0.0f, -4.2f, 0.0f),
            spread: 165.0f,
            starSprite: true,
            additive: true);
        burst.Position = Context.TargetPos + new Vector3(0.0f, 0.38f, 0.0f);
        AddChild(burst);
    }

    protected override void OnUpdate(float t, float dt)
    {
        UpdateCasterSeal(t);
        UpdateOrbAndTrail(t);
        UpdateImpactRings(t);
        UpdateDynamicLight(t);
    }

    private void UpdateCasterSeal(float t)
    {
        if (_casterSeal is null)
        {
            return;
        }

        float open = VfxKit.EaseOutBack(VfxKit.Clamp01(t / 0.18f));
        float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.30f, t);
        _casterSeal.Visible = fade > 0.01f;
        _casterSeal.Scale = Vector3.One * open;
        _casterSeal.Rotation = new Vector3(0.0f, t * 2.2f, 0.0f);
        VfxPrimitives.SetShaderParam(_casterSeal, "alpha", fade);
    }

    private void UpdateOrbAndTrail(float t)
    {
        if (_orbMesh is null)
        {
            return;
        }

        float u = VfxKit.Clamp01(t / ImpactTime);
        bool flying = t <= ImpactTime;
        _orbMesh.Visible = flying;

        if (flying)
        {
            if (_isPointBlank)
            {
                Vector3 dropOrigin = Context.TargetPos + new Vector3(0.0f, 1.55f, 0.0f);
                _orbMesh.Position = dropOrigin.Lerp(_endPos, VfxKit.EaseInCubic(u));
            }
            else
            {
                _orbMesh.Position = VfxKit.ArcPoint(_startPos, _endPos, _arcHeight, u);
            }

            float pulse = 1.0f + 0.16f * Mathf.Sin(t * 24.0f);
            _orbMesh.Scale = Vector3.One * pulse;
        }

        if (_trailRibbon is null)
        {
            return;
        }

        float headU = VfxKit.Clamp01(t / ImpactTime);
        float tailU = VfxKit.Clamp01((t - ImpactTime * 0.45f) / ImpactTime);
        if (t > ImpactTime)
        {
            tailU = Mathf.Lerp(tailU, 1.0f, VfxKit.Clamp01((t - ImpactTime) / 0.18f));
        }

        if (headU - tailU < 0.02f)
        {
            _trailRibbon.Visible = false;
            return;
        }

        _trailRibbon.Visible = true;
        for (int i = 0; i < _trailPoints.Length; i++)
        {
            float frac = i / (float)(_trailPoints.Length - 1);
            float sampleU = Mathf.Lerp(headU, tailU, frac);
            _trailPoints[i] = VfxKit.ArcPoint(_startPos, _endPos, _arcHeight, sampleU);
        }

        float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.20f, t);
        VfxPrimitives.UpdateRibbon(_trailRibbon, _trailPoints, 0.18f * _scale * fade, 0.03f * _scale * fade);
    }

    private void UpdateImpactRings(float t)
    {
        if (t < ImpactTime)
        {
            if (_impactRing is not null)
            {
                _impactRing.Visible = false;
            }

            for (int i = 0; i < _secondaryRings.Count; i++)
            {
                _secondaryRings[i].Visible = false;
            }

            return;
        }

        float age = t - ImpactTime;
        float span = Mathf.Max(0.15f, Duration - ImpactTime);
        float u = VfxKit.Clamp01(age / span);
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);
        float primaryScale = Mathf.Lerp(0.35f, 2.4f * _scale, VfxKit.EaseOutCubic(u));

        if (_impactRing is not null)
        {
            _impactRing.Visible = u < 0.99f;
            _impactRing.Scale = new Vector3(primaryScale, 1.0f, primaryScale);
            if (_impactRing.MaterialOverride is StandardMaterial3D std)
            {
                std.AlbedoColor = new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, alpha);
            }
        }

        float secScale = Mathf.Lerp(0.3f, 1.55f * _scale, VfxKit.EaseOutCubic(u));
        for (int i = 0; i < _secondaryRings.Count; i++)
        {
            MeshInstance3D ring = _secondaryRings[i];
            ring.Visible = u < 0.99f;
            ring.Scale = new Vector3(secScale, 1.0f, secScale);
            if (ring.MaterialOverride is StandardMaterial3D secMat)
            {
                secMat.AlbedoColor = new Color(Palette.Secondary.R, Palette.Secondary.G, Palette.Secondary.B, alpha * 0.85f);
            }
        }
    }

    private void UpdateDynamicLight(float t)
    {
        if (_dynamicLight is null)
        {
            return;
        }

        if (t < ImpactTime && _orbMesh is not null)
        {
            _dynamicLight.Position = _orbMesh.Position;
            _dynamicLight.LightEnergy = Mathf.Lerp(1.6f, 2.8f, VfxKit.Clamp01(t / ImpactTime));
        }
        else
        {
            _dynamicLight.Position = Context.TargetPos + new Vector3(0.0f, 0.7f, 0.0f);
            float pulse = VfxKit.Bell(t - ImpactTime, 0.04f, 0.22f);
            _dynamicLight.LightEnergy = 4.5f * pulse;
        }
    }
}
