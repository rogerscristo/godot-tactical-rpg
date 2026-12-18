using System;
using Godot;

namespace GodotTacticalRpg.Vfx.Events;

/// <summary>
/// Factory methods for lightweight, self-cleaning procedural game-event VFX
/// (footsteps, jumps, landings, tile selection pulses, turn-start auras, and unit deaths).
/// </summary>
public static class GameEventVfx
{
    /// <summary>
    /// Spawns a subtle soft dust puff at <paramref name="pos"/> for unit footsteps.
    /// </summary>
    public static void SpawnFootstepDust(Node parent, Vector3 pos)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        TransientEventNode fx = new(duration: 0.45f)
        {
            Position = pos + new Vector3(0.0f, 0.06f, 0.0f)
        };

        Color start = new(0.86f, 0.80f, 0.70f, 0.48f);
        Color end = new(0.68f, 0.62f, 0.54f, 0.0f);
        CpuParticles3D dust = VfxPrimitives.CreateParticleBurst(
            count: 6,
            lifetime: 0.38f,
            speedMin: 0.35f,
            speedMax: 0.85f,
            scaleMin: 0.09f,
            scaleMax: 0.18f,
            startColor: start,
            endColor: end,
            gravity: new Vector3(0.0f, 0.25f, 0.0f),
            spread: 145.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(dust);
        fx.AddChild(dust);

        parent.AddChild(fx);
    }

    /// <summary>
    /// Spawns an expanding launch ring and dust burst at <paramref name="pos"/> when a unit jumps.
    /// </summary>
    public static void SpawnJumpBurst(Node parent, Vector3 pos)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        VfxPalette dustPalette = new(
            Core: new Color(0.95f, 0.92f, 0.82f, 0.85f),
            Primary: new Color(0.82f, 0.75f, 0.62f, 0.70f),
            Secondary: new Color(0.62f, 0.56f, 0.46f, 0.45f),
            DarkAccent: new Color(0.32f, 0.28f, 0.24f, 0.30f),
            LightColor: Colors.White);

        TransientRingEffect fx = new(
            duration: 0.52f,
            startScale: 0.35f,
            endScale: 1.55f,
            riseHeight: 0.08f,
            palette: dustPalette,
            innerRadius: 0.26f,
            outerRadius: 0.42f,
            emission: 1.35f)
        {
            Position = pos + new Vector3(0.0f, 0.06f, 0.0f)
        };

        CpuParticles3D burst = VfxPrimitives.CreateParticleBurst(
            count: 12,
            lifetime: 0.45f,
            speedMin: 0.8f,
            speedMax: 1.8f,
            scaleMin: 0.10f,
            scaleMax: 0.22f,
            startColor: new Color(0.90f, 0.84f, 0.72f, 0.60f),
            endColor: new Color(0.70f, 0.64f, 0.55f, 0.0f),
            gravity: new Vector3(0.0f, -1.2f, 0.0f),
            spread: 115.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(burst);
        fx.AddChild(burst);

        parent.AddChild(fx);
    }

    /// <summary>
    /// Spawns a ground shock ring and outward debris puffs at <paramref name="pos"/> on landing.
    /// </summary>
    public static void SpawnLandingRing(Node parent, Vector3 pos)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        VfxPalette earthDust = new(
            Core: new Color(0.96f, 0.90f, 0.74f, 0.90f),
            Primary: new Color(0.84f, 0.72f, 0.54f, 0.75f),
            Secondary: new Color(0.58f, 0.48f, 0.36f, 0.50f),
            DarkAccent: new Color(0.28f, 0.22f, 0.16f, 0.35f),
            LightColor: Colors.White);

        TransientRingEffect fx = new(
            duration: 0.56f,
            startScale: 0.45f,
            endScale: 1.85f,
            riseHeight: 0.02f,
            palette: earthDust,
            innerRadius: 0.30f,
            outerRadius: 0.48f,
            emission: 1.45f)
        {
            Position = pos + new Vector3(0.0f, 0.05f, 0.0f)
        };

        CpuParticles3D puffs = VfxPrimitives.CreateParticleBurst(
            count: 14,
            lifetime: 0.50f,
            speedMin: 1.1f,
            speedMax: 2.2f,
            scaleMin: 0.10f,
            scaleMax: 0.24f,
            startColor: new Color(0.86f, 0.78f, 0.64f, 0.65f),
            endColor: new Color(0.55f, 0.48f, 0.38f, 0.0f),
            gravity: new Vector3(0.0f, -2.8f, 0.0f),
            spread: 140.0f,
            starSprite: false,
            additive: false);
        ApplySmokeTexture(puffs);
        fx.AddChild(puffs);

        parent.AddChild(fx);
    }

    /// <summary>
    /// Spawns a crisp expanding tactical selection diamond/ring pulse at <paramref name="pos"/>.
    /// </summary>
    public static void SpawnTilePulse(Node parent, Vector3 pos, Color color)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        Color bright = color.Lerp(Colors.White, 0.45f);
        VfxPalette pulsePalette = new(
            Core: bright,
            Primary: color,
            Secondary: color.Darkened(0.25f),
            DarkAccent: color.Darkened(0.6f),
            LightColor: bright);

        TransientTilePulse fx = new(pulsePalette)
        {
            Position = pos + new Vector3(0.0f, 0.055f, 0.0f)
        };
        parent.AddChild(fx);
    }

    /// <summary>
    /// Spawns a rising faction turn-start aura (gold for player, cyan-spirit for opponent) at <paramref name="pos"/>.
    /// </summary>
    public static void SpawnTurnStartAura(Node parent, Vector3 pos, bool isPlayer)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        VfxPalette palette = isPlayer
            ? VfxPalettes.Get(VfxTheme.Holy)
            : VfxPalettes.Get(VfxTheme.Spirit);

        TransientTurnStartAura fx = new(palette)
        {
            Position = pos
        };
        parent.AddChild(fx);
    }

    /// <summary>
    /// Spawns a dramatic soul-shatter burst, shockwave, rising motes, and flash light when a unit falls.
    /// </summary>
    public static void SpawnDeathBurst(Node parent, Vector3 pos, bool isEnemy)
    {
        if (!IsParentValid(parent))
        {
            return;
        }

        VfxPalette palette = isEnemy
            ? VfxPalettes.Get(VfxTheme.Shadow)
            : VfxPalettes.Get(VfxTheme.Spirit);

        TransientDeathBurst fx = new(palette)
        {
            Position = pos
        };
        parent.AddChild(fx);
    }

    private static bool IsParentValid(Node? parent) =>
        parent is not null && GodotObject.IsInstanceValid(parent);

    internal static void ApplySmokeTexture(CpuParticles3D particles)
    {
        if (particles.Mesh is QuadMesh q && q.Material is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = VfxPrimitives.GetSmokeTexture();
        }
    }
}

/// <summary>
/// Basic weapon/magic attack VFX tailored to unit expertise
/// (Knight, Skeleton Captain, Archer, Skeleton, Chemist, Cleric, Skeleton Mage).
/// </summary>
public partial class BasicAttackVfx : VfxBaseEffect
{
    private enum AttackStyle
    {
        MeleeSlash,
        ArrowShot,
        AlchemicalVial,
        ArcaneBolt
    }

    private readonly Vector3[] _trailPoints = new Vector3[10];

    private AttackStyle _style;
    private Vector3 _origin;
    private Vector3 _target;
    private float _scale;
    private MeshInstance3D? _slashArc;
    private MeshInstance3D? _projectileMesh;
    private MeshInstance3D? _trailRibbon;
    private MeshInstance3D? _impactRing;
    private OmniLight3D? _flashLight;

    /// <summary>
    /// Optional explicit expertise override (falls back to <see cref="VfxSpellContext.SpellName"/> / <see cref="VfxSpellContext.SpellId"/>).
    /// </summary>
    public string Expertise { get; set; } = string.Empty;

    protected override void OnSetup()
    {
        BlocksTurn = true;
        _scale = Mathf.Max(0.4f, Context.Scale);
        _origin = Context.CasterPos + Vector3.Up * 0.68f;
        _target = Context.TargetPos + Vector3.Up * 0.62f;

        string key = !string.IsNullOrWhiteSpace(Expertise)
            ? Expertise
            : (!string.IsNullOrWhiteSpace(Context.SpellName) ? Context.SpellName : Context.SpellId);
        _style = ResolveStyle(key);

        switch (_style)
        {
            case AttackStyle.MeleeSlash:
                Duration = 0.62f;
                ImpactTime = 0.16f;
                SetupMeleeSlash();
                break;

            case AttackStyle.ArrowShot:
                Duration = 0.72f;
                ImpactTime = 0.28f;
                SetupArrowShot();
                break;

            case AttackStyle.AlchemicalVial:
                Duration = 0.85f;
                ImpactTime = 0.42f;
                SetupAlchemicalVial();
                break;

            case AttackStyle.ArcaneBolt:
                Duration = 0.78f;
                ImpactTime = 0.34f;
                SetupArcaneBolt();
                break;
        }
    }

    protected override void OnImpactBeat()
    {
        Context.Feel?.Impact(0.18f, 0.18f, -0.9f);

        Vector3 hitPos = Context.TargetPos + Vector3.Up * 0.55f;
        int sparkCount = _style == AttackStyle.AlchemicalVial ? 18 : 14;
        bool starSprite = _style != AttackStyle.AlchemicalVial;

        CpuParticles3D sparks = VfxPrimitives.CreateParticleBurst(
            count: sparkCount,
            lifetime: 0.42f,
            speedMin: 1.8f * _scale,
            speedMax: 4.2f * _scale,
            scaleMin: 0.08f * _scale,
            scaleMax: 0.18f * _scale,
            startColor: Palette.Core,
            endColor: Palette.Primary,
            gravity: _style == AttackStyle.AlchemicalVial ? new Vector3(0.0f, -6.0f, 0.0f) : new Vector3(0.0f, -2.5f, 0.0f),
            spread: 155.0f,
            starSprite: starSprite,
            additive: true);
        sparks.Position = hitPos;
        AddChild(sparks);

        if (_style == AttackStyle.AlchemicalVial)
        {
            MeshInstance3D splashMark = VfxPrimitives.CreateGroundMark(0.75f * _scale, Palette, patternType: 2, emission: 1.6f);
            splashMark.Position = Context.TargetPos + new Vector3(0.0f, 0.045f, 0.0f);
            AddChild(splashMark);
        }
    }

    protected override void OnUpdate(float t, float dt)
    {
        switch (_style)
        {
            case AttackStyle.MeleeSlash:
                UpdateMeleeSlash(t);
                break;
            case AttackStyle.ArrowShot:
                UpdateArrowShot(t);
                break;
            case AttackStyle.AlchemicalVial:
                UpdateAlchemicalVial(t);
                break;
            case AttackStyle.ArcaneBolt:
                UpdateArcaneBolt(t);
                break;
        }

        UpdateImpactRingAndLight(t);
    }

    private void SetupMeleeSlash()
    {
        VfxPalette p = Palette;
        _slashArc = VfxPrimitives.CreateSlashArc(0.85f * _scale, 155.0f, 0.34f * _scale, p, emission: 3.4f);
        _slashArc.Position = _origin.Lerp(_target, 0.55f);

        Vector3 flatDir = _target - _origin;
        flatDir.Y = 0.0f;
        float yaw = flatDir.LengthSquared() > 1e-5f
            ? Mathf.Atan2(flatDir.X, -flatDir.Z)
            : 0.0f;
        _slashArc.Rotation = new Vector3(0.28f, yaw, -0.38f);
        AddChild(_slashArc);

        _impactRing = VfxPrimitives.CreateShockRing(0.18f, 0.34f, p, emission: 2.5f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _flashLight = VfxPrimitives.CreateDynamicLight(p.LightColor, 0.0f, 3.8f * _scale);
        _flashLight.Position = _target;
        AddChild(_flashLight);
    }

    private void SetupArrowShot()
    {
        _projectileMesh = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateArrowMesh(0.82f * _scale),
            MaterialOverride = VfxPrimitives.CreateEmissiveMaterial(Palette.Core, 2.4f, additive: true, unshaded: true),
            Position = _origin,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_projectileMesh);

        _trailRibbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 2.8f, jitterAmp: 0.02f);
        AddChild(_trailRibbon);

        _impactRing = VfxPrimitives.CreateShockRing(0.14f, 0.28f, Palette, emission: 2.4f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.55f, 0.0f);
        _impactRing.Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _flashLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, 0.0f, 3.2f * _scale);
        _flashLight.Position = _origin;
        AddChild(_flashLight);
    }

    private void SetupAlchemicalVial()
    {
        _projectileMesh = VfxPrimitives.CreateEnergySphere(0.14f * _scale, Palette, emission: 2.2f, displaceAmp: 0.03f);
        _projectileMesh.Position = _origin;
        AddChild(_projectileMesh);

        _trailRibbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 2.2f, jitterAmp: 0.04f);
        AddChild(_trailRibbon);

        _impactRing = VfxPrimitives.CreateShockRing(0.22f, 0.42f, Palette, emission: 2.3f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _flashLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, 0.0f, 3.6f * _scale);
        _flashLight.Position = _target;
        AddChild(_flashLight);
    }

    private void SetupArcaneBolt()
    {
        _projectileMesh = VfxPrimitives.CreateEnergySphere(0.17f * _scale, Palette, emission: 3.0f, displaceAmp: 0.06f);
        _projectileMesh.Position = _origin;
        AddChild(_projectileMesh);

        _trailRibbon = VfxPrimitives.CreateDynamicRibbon(Palette, emission: 3.0f, jitterAmp: 0.06f);
        AddChild(_trailRibbon);

        _impactRing = VfxPrimitives.CreateShockRing(0.20f, 0.38f, Palette, emission: 2.8f);
        _impactRing.Position = Context.TargetPos + new Vector3(0.0f, 0.06f, 0.0f);
        _impactRing.Visible = false;
        AddChild(_impactRing);

        _flashLight = VfxPrimitives.CreateDynamicLight(Palette.LightColor, 0.0f, 4.0f * _scale);
        _flashLight.Position = _origin;
        AddChild(_flashLight);
    }

    private void UpdateMeleeSlash(float t)
    {
        if (_slashArc is null)
        {
            return;
        }

        float slashT = VfxKit.Clamp01(t / 0.32f);
        float sweep = VfxKit.EaseOutCubic(slashT);
        float fade = 1.0f - VfxKit.SmoothStep(0.18f, 0.42f, t);

        _slashArc.Visible = fade > 0.01f;
        _slashArc.Scale = Vector3.One * (0.78f + 0.36f * sweep);
        VfxPrimitives.SetShaderParam(_slashArc, "progress", sweep);
        VfxPrimitives.SetShaderParam(_slashArc, "alpha", fade);

        if (_slashArc.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(Palette.Core.R, Palette.Core.G, Palette.Core.B, fade);
        }
    }

    private void UpdateArrowShot(float t)
    {
        float flightU = VfxKit.Clamp01(t / ImpactTime);
        float arcH = Mathf.Clamp(_origin.DistanceTo(_target) * 0.12f, 0.2f, 0.75f);

        if (_projectileMesh is not null)
        {
            bool flying = t < ImpactTime + 0.06f;
            _projectileMesh.Visible = flying;
            if (flying)
            {
                Vector3 pos = VfxKit.ArcPoint(_origin, _target, arcH, flightU);
                Vector3 lookTarget = VfxKit.ArcPoint(_origin, _target, arcH, Mathf.Min(1.0f, flightU + 0.05f));
                _projectileMesh.Position = pos;
                Vector3 dir = (lookTarget - pos).Normalized();
                Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
                if (pos.DistanceSquaredTo(lookTarget) > 1e-6f)
                {
                    _projectileMesh.Transform = new Transform3D(
                        Basis.LookingAt(dir, up),
                        pos);
                }
            }
        }

        UpdateProjectileTrail(t, arcH, widthStart: 0.10f * _scale, widthEnd: 0.02f);
    }

    private void UpdateAlchemicalVial(float t)
    {
        float flightU = VfxKit.Clamp01(t / ImpactTime);
        float arcH = Mathf.Clamp(_origin.DistanceTo(_target) * 0.38f, 0.75f, 1.85f);

        if (_projectileMesh is not null)
        {
            bool flying = t <= ImpactTime;
            _projectileMesh.Visible = flying;
            if (flying)
            {
                _projectileMesh.Position = VfxKit.ArcPoint(_origin, _target, arcH, flightU);
                _projectileMesh.Rotation = new Vector3(t * 9.0f, t * 6.5f, t * 4.0f);
            }
        }

        UpdateProjectileTrail(t, arcH, widthStart: 0.14f * _scale, widthEnd: 0.03f);
    }

    private void UpdateArcaneBolt(float t)
    {
        float flightU = VfxKit.Clamp01(t / ImpactTime);
        float arcH = 0.22f;

        if (_projectileMesh is not null)
        {
            bool flying = t <= ImpactTime;
            _projectileMesh.Visible = flying;
            if (flying)
            {
                Vector3 basePos = VfxKit.ArcPoint(_origin, _target, arcH, flightU);
                Vector3 perp = VfxKit.HorizontalPerpendicular(_target - _origin);
                float spiral = Mathf.Sin(flightU * Mathf.Tau * 2.0f) * 0.08f * (1.0f - flightU);
                _projectileMesh.Position = basePos + perp * spiral;
                _projectileMesh.Scale = Vector3.One * (1.0f + 0.15f * Mathf.Sin(t * 25.0f));
            }
        }

        UpdateProjectileTrail(t, arcH, widthStart: 0.20f * _scale, widthEnd: 0.03f);
    }

    private void UpdateProjectileTrail(float t, float arcH, float widthStart, float widthEnd)
    {
        if (_trailRibbon is null)
        {
            return;
        }

        float headU = VfxKit.Clamp01(t / ImpactTime);
        float tailAge = Mathf.Max(0.0f, t - ImpactTime);
        float tailU = VfxKit.Clamp01((t - ImpactTime * 0.45f) / ImpactTime);
        if (t > ImpactTime)
        {
            tailU = Mathf.Lerp(tailU, 1.0f, VfxKit.Clamp01(tailAge / 0.18f));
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
            float u = Mathf.Lerp(headU, tailU, frac);
            _trailPoints[i] = VfxKit.ArcPoint(_origin, _target, arcH, u);
        }

        float fade = 1.0f - VfxKit.SmoothStep(ImpactTime, ImpactTime + 0.22f, t);
        VfxPrimitives.UpdateRibbon(_trailRibbon, _trailPoints, widthStart * fade, widthEnd * fade);
    }

    private void UpdateImpactRingAndLight(float t)
    {
        if (_impactRing is not null)
        {
            if (t >= ImpactTime)
            {
                float age = t - ImpactTime;
                float ringDuration = Mathf.Max(0.15f, Duration - ImpactTime);
                float u = VfxKit.Clamp01(age / ringDuration);
                _impactRing.Visible = u < 0.99f;
                float s = Mathf.Lerp(0.4f, 2.1f * _scale, VfxKit.EaseOutCubic(u));
                _impactRing.Scale = new Vector3(s, 1.0f, s);
                if (_impactRing.MaterialOverride is StandardMaterial3D std)
                {
                    float alpha = 1.0f - VfxKit.EaseOutQuad(u);
                    std.AlbedoColor = new Color(Palette.Primary.R, Palette.Primary.G, Palette.Primary.B, alpha);
                }
            }
            else
            {
                _impactRing.Visible = false;
            }
        }

        if (_flashLight is not null)
        {
            if (t < ImpactTime && _projectileMesh is not null && _projectileMesh.Visible)
            {
                _flashLight.Position = _projectileMesh.Position;
                _flashLight.LightEnergy = 1.4f;
            }
            else
            {
                _flashLight.Position = _target;
                float pulse = VfxKit.Bell(t - ImpactTime, 0.03f, 0.14f);
                _flashLight.LightEnergy = 2.8f * pulse;
            }
        }
    }

    private static AttackStyle ResolveStyle(string expertise)
    {
        string lower = (expertise ?? string.Empty).Trim().ToLowerInvariant();
        if (lower.Contains("skeleton captain", StringComparison.Ordinal) || lower.Contains("knight", StringComparison.Ordinal))
        {
            return AttackStyle.MeleeSlash;
        }

        if (lower.Contains("skeleton mage", StringComparison.Ordinal) || lower.Contains("cleric", StringComparison.Ordinal))
        {
            return AttackStyle.ArcaneBolt;
        }

        if (lower.Contains("chemist", StringComparison.Ordinal))
        {
            return AttackStyle.AlchemicalVial;
        }

        if (lower.Contains("archer", StringComparison.Ordinal) || lower.Contains("skeleton", StringComparison.Ordinal))
        {
            return AttackStyle.ArrowShot;
        }

        return AttackStyle.MeleeSlash;
    }
}

internal partial class TransientEventNode : Node3D
{
    private readonly float _duration;
    private float _elapsed;

    public TransientEventNode(float duration)
    {
        _duration = Mathf.Max(0.1f, duration);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= _duration)
        {
            QueueFree();
        }
    }
}

internal sealed partial class TransientRingEffect : TransientEventNode
{
    private readonly float _ringDuration;
    private readonly float _startScale;
    private readonly float _endScale;
    private readonly float _riseHeight;
    private readonly VfxPalette _palette;
    private readonly MeshInstance3D _ring;
    private float _age;

    public TransientRingEffect(
        float duration,
        float startScale,
        float endScale,
        float riseHeight,
        VfxPalette palette,
        float innerRadius,
        float outerRadius,
        float emission)
        : base(duration)
    {
        _ringDuration = Mathf.Max(0.1f, duration);
        _startScale = startScale;
        _endScale = endScale;
        _riseHeight = riseHeight;
        _palette = palette;

        _ring = VfxPrimitives.CreateShockRing(innerRadius, outerRadius, palette, emission);
        _ring.Scale = new Vector3(startScale, 1.0f, startScale);
        AddChild(_ring);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        float u = VfxKit.Clamp01(_age / _ringDuration);
        float s = Mathf.Lerp(_startScale, _endScale, VfxKit.EaseOutCubic(u));
        _ring.Scale = new Vector3(s, 1.0f, s);
        _ring.Position = new Vector3(0.0f, _riseHeight * u, 0.0f);

        if (_ring.MaterialOverride is StandardMaterial3D mat)
        {
            float alpha = 1.0f - VfxKit.EaseOutQuad(u);
            mat.AlbedoColor = new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, alpha);
        }

        base._Process(delta);
    }
}

internal sealed partial class TransientTilePulse : Node3D
{
    private const float Duration = 0.48f;

    private readonly VfxPalette _palette;
    private readonly MeshInstance3D _diamond;
    private readonly MeshInstance3D _innerGlow;
    private float _elapsed;

    public TransientTilePulse(VfxPalette palette)
    {
        _palette = palette;
        StandardMaterial3D diamondMat = VfxPrimitives.CreateEmissiveMaterial(palette.Primary, 2.3f, additive: true, unshaded: true);
        diamondMat.VertexColorUseAsAlbedo = true;
        diamondMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        _diamond = new MeshInstance3D
        {
            Mesh = BuildDiamondRingMesh(0.38f, 0.48f, palette),
            MaterialOverride = diamondMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_diamond);

        _innerGlow = VfxPrimitives.CreateGroundMark(0.46f, palette, patternType: 0, emission: 1.8f);
        _innerGlow.Position = Vector3.Zero;
        AddChild(_innerGlow);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= Duration)
        {
            QueueFree();
            return;
        }

        float u = VfxKit.Clamp01(_elapsed / Duration);
        float s = Mathf.Lerp(0.45f, 1.25f, VfxKit.EaseOutCubic(u));
        float alpha = 1.0f - VfxKit.EaseOutQuad(u);

        _diamond.Scale = new Vector3(s, 1.0f, s);
        if (_diamond.MaterialOverride is StandardMaterial3D mat)
        {
            mat.AlbedoColor = new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, alpha);
        }

        _innerGlow.Scale = new Vector3(s * 0.9f, 1.0f, s * 0.9f);
        VfxPrimitives.SetShaderParam(_innerGlow, "alpha", alpha * 0.7f);
        if (_innerGlow.MaterialOverride is StandardMaterial3D glowMat)
        {
            glowMat.AlbedoColor = new Color(_palette.Core.R, _palette.Core.G, _palette.Core.B, alpha * 0.55f);
        }
    }

    private static ArrayMesh BuildDiamondRingMesh(float innerR, float outerR, VfxPalette palette)
    {
        SurfaceTool st = new();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < 4; i++)
        {
            float a0 = i * Mathf.Pi * 0.5f;
            float a1 = (i + 1) * Mathf.Pi * 0.5f;

            Vector3 i0 = new(Mathf.Cos(a0) * innerR, 0.0f, Mathf.Sin(a0) * innerR);
            Vector3 o0 = new(Mathf.Cos(a0) * outerR, 0.0f, Mathf.Sin(a0) * outerR);
            Vector3 i1 = new(Mathf.Cos(a1) * innerR, 0.0f, Mathf.Sin(a1) * innerR);
            Vector3 o1 = new(Mathf.Cos(a1) * outerR, 0.0f, Mathf.Sin(a1) * outerR);

            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Core);
            st.AddVertex(i0);
            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Primary);
            st.AddVertex(o0);
            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Primary);
            st.AddVertex(o1);

            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Core);
            st.AddVertex(i0);
            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Primary);
            st.AddVertex(o1);
            st.SetNormal(Vector3.Up);
            st.SetColor(palette.Core);
            st.AddVertex(i1);
        }

        return st.Commit();
    }
}

internal sealed partial class TransientTurnStartAura : Node3D
{
    private const float Duration = 0.95f;

    private readonly VfxPalette _palette;
    private readonly MeshInstance3D _pillar;
    private readonly MeshInstance3D _ring;
    private readonly OmniLight3D _light;
    private float _elapsed;

    public TransientTurnStartAura(VfxPalette palette)
    {
        _palette = palette;

        _pillar = VfxPrimitives.CreateEnergyCylinder(0.42f, 0.56f, 1.85f, palette, emission: 2.2f);
        _pillar.Position = new Vector3(0.0f, 0.92f, 0.0f);
        AddChild(_pillar);

        _ring = VfxPrimitives.CreateShockRing(0.32f, 0.52f, palette, emission: 2.4f);
        _ring.Position = new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_ring);

        CpuParticles3D motes = VfxPrimitives.CreateParticleBurst(
            count: 16,
            lifetime: 0.85f,
            speedMin: 0.8f,
            speedMax: 1.9f,
            scaleMin: 0.06f,
            scaleMax: 0.14f,
            startColor: palette.Core,
            endColor: palette.Primary,
            gravity: new Vector3(0.0f, 0.6f, 0.0f),
            spread: 28.0f,
            starSprite: true,
            additive: true);
        motes.Direction = Vector3.Up;
        motes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        motes.EmissionRingRadius = 0.45f;
        motes.EmissionRingInnerRadius = 0.25f;
        motes.Position = new Vector3(0.0f, 0.15f, 0.0f);
        AddChild(motes);

        _light = VfxPrimitives.CreateDynamicLight(palette.LightColor, 2.0f, 4.2f);
        _light.Position = new Vector3(0.0f, 0.8f, 0.0f);
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= Duration)
        {
            QueueFree();
            return;
        }

        float u = VfxKit.Clamp01(_elapsed / Duration);
        float bell = VfxKit.Bell(_elapsed, 0.14f, 0.35f);
        float ringScale = Mathf.Lerp(0.55f, 1.85f, VfxKit.EaseOutCubic(u));

        _pillar.Scale = new Vector3(0.85f + 0.30f * u, 0.6f + 0.7f * VfxKit.EaseOutCubic(u), 0.85f + 0.30f * u);
        _pillar.RotateY((float)delta * 2.1f);
        VfxPrimitives.SetShaderParam(_pillar, "alpha", bell * 0.75f);
        if (_pillar.MaterialOverride is StandardMaterial3D pMat)
        {
            pMat.AlbedoColor = new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, bell * 0.55f);
        }

        _ring.Scale = new Vector3(ringScale, 1.0f, ringScale);
        if (_ring.MaterialOverride is StandardMaterial3D rMat)
        {
            rMat.AlbedoColor = new Color(_palette.Core.R, _palette.Core.G, _palette.Core.B, 1.0f - VfxKit.EaseOutQuad(u));
        }

        _light.LightEnergy = 2.2f * bell;
    }
}

internal sealed partial class TransientDeathBurst : Node3D
{
    private const float Duration = 1.35f;

    private readonly VfxPalette _palette;
    private readonly MeshInstance3D _shockRing;
    private readonly MeshInstance3D _coreOrb;
    private readonly OmniLight3D _light;
    private float _elapsed;

    public TransientDeathBurst(VfxPalette palette)
    {
        _palette = palette;

        _shockRing = VfxPrimitives.CreateShockRing(0.22f, 0.48f, palette, emission: 3.0f);
        _shockRing.Position = new Vector3(0.0f, 0.08f, 0.0f);
        AddChild(_shockRing);

        _coreOrb = VfxPrimitives.CreateEnergySphere(0.32f, palette, emission: 3.0f, displaceAmp: 0.10f);
        _coreOrb.Position = new Vector3(0.0f, 0.65f, 0.0f);
        AddChild(_coreOrb);

        CpuParticles3D shatterWisps = VfxPrimitives.CreateParticleBurst(
            count: 26,
            lifetime: 0.85f,
            speedMin: 1.5f,
            speedMax: 3.8f,
            scaleMin: 0.10f,
            scaleMax: 0.24f,
            startColor: palette.Core,
            endColor: palette.Secondary,
            gravity: new Vector3(0.0f, 0.4f, 0.0f),
            spread: 180.0f,
            starSprite: false,
            additive: true);
        shatterWisps.Position = new Vector3(0.0f, 0.65f, 0.0f);
        AddChild(shatterWisps);

        CpuParticles3D spiritMotes = VfxPrimitives.CreateParticleBurst(
            count: 20,
            lifetime: 1.2f,
            speedMin: 0.9f,
            speedMax: 2.2f,
            scaleMin: 0.06f,
            scaleMax: 0.14f,
            startColor: palette.Core,
            endColor: palette.Primary,
            gravity: new Vector3(0.0f, 1.8f, 0.0f),
            spread: 45.0f,
            starSprite: true,
            additive: true);
        spiritMotes.Direction = Vector3.Up;
        spiritMotes.Position = new Vector3(0.0f, 0.55f, 0.0f);
        AddChild(spiritMotes);

        _light = VfxPrimitives.CreateDynamicLight(palette.LightColor, 3.2f, 5.5f);
        _light.Position = new Vector3(0.0f, 0.75f, 0.0f);
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= Duration)
        {
            QueueFree();
            return;
        }

        float u = VfxKit.Clamp01(_elapsed / Duration);
        float ringU = VfxKit.Clamp01(_elapsed / 0.75f);
        float ringScale = Mathf.Lerp(0.35f, 2.8f, VfxKit.EaseOutCubic(ringU));
        _shockRing.Scale = new Vector3(ringScale, 1.0f, ringScale);
        if (_shockRing.MaterialOverride is StandardMaterial3D rMat)
        {
            rMat.AlbedoColor = new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 1.0f - VfxKit.EaseOutQuad(ringU));
        }

        float orbBell = VfxKit.Bell(_elapsed, 0.08f, 0.22f);
        _coreOrb.Visible = orbBell > 0.01f;
        float orbScale = 0.4f + 1.4f * VfxKit.EaseOutCubic(VfxKit.Clamp01(_elapsed / 0.45f));
        _coreOrb.Scale = Vector3.One * orbScale;
        VfxPrimitives.SetShaderParam(_coreOrb, "alpha", orbBell);
        if (_coreOrb.MaterialOverride is StandardMaterial3D oMat)
        {
            oMat.AlbedoColor = new Color(_palette.Core.R, _palette.Core.G, _palette.Core.B, orbBell);
        }

        _light.LightEnergy = 3.2f * VfxKit.Bell(_elapsed, 0.06f, 0.28f);
    }
}
