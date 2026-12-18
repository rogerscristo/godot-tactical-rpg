using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Looping procedural status aura attached as a child of a pawn to visualize active status effects.
/// </summary>
[GlobalClass]
public partial class StatusAuraEffect : Node3D
{
    private readonly List<Node3D> _orbitNodes = new();
    private readonly Vector3[] _arcBuffer = new Vector3[7];

    private string _statusKey = string.Empty;
    private VfxPalette _palette;
    private MeshInstance3D? _ringMesh;
    private MeshInstance3D? _haloMesh;
    private MeshInstance3D? _lightningRibbon;
    private OmniLight3D? _light;
    private float _elapsed;
    private float _orbitRadius = 0.48f;
    private float _orbitSpeed = 1.8f;

    /// <summary>
    /// Builds looping visual elements for the named status
    /// (<c>Burn</c>, <c>Freeze</c>, <c>Shock</c>, <c>Poison</c>, <c>Haste</c>, <c>Protect</c>, <c>Shell</c>, <c>Regen</c>, <c>Doom</c>, <c>Slow</c>).
    /// </summary>
    public void Configure(string statusName)
    {
        ClearVisuals();

        _statusKey = (statusName ?? string.Empty).Trim().ToLowerInvariant();
        _elapsed = 0.0f;

        switch (_statusKey)
        {
            case "burn":
                SetupBurn();
                break;
            case "freeze":
                SetupFreeze();
                break;
            case "shock":
                SetupShock();
                break;
            case "poison":
                SetupPoison();
                break;
            case "haste":
                SetupHaste();
                break;
            case "protect":
                SetupProtect();
                break;
            case "shell":
                SetupShell();
                break;
            case "regen":
                SetupRegen();
                break;
            case "doom":
                SetupDoom();
                break;
            case "slow":
                SetupSlow();
                break;
            default:
                _palette = VfxPalettes.Get(VfxTheme.Arcane);
                SetupGenericAura();
                break;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;

        for (int i = 0; i < _orbitNodes.Count; i++)
        {
            Node3D node = _orbitNodes[i];
            if (!IsInstanceValid(node))
            {
                continue;
            }

            float angle = (_elapsed * _orbitSpeed) + (i * Mathf.Tau / Mathf.Max(1, _orbitNodes.Count));
            float bob = 0.07f * Mathf.Sin(_elapsed * 3.0f + i * 1.4f);
            float yBase = _statusKey == "doom" ? 1.35f : 0.62f;
            node.Position = new Vector3(
                Mathf.Cos(angle) * _orbitRadius,
                yBase + bob,
                Mathf.Sin(angle) * _orbitRadius);
            node.RotateY(dt * 2.2f);
        }

        if (_ringMesh is not null && IsInstanceValid(_ringMesh))
        {
            float dir = _statusKey == "slow" ? -0.6f : 1.15f;
            _ringMesh.RotateY(dt * dir);
            float pulse = 0.92f + 0.08f * Mathf.Sin(_elapsed * 3.4f);
            _ringMesh.Scale = new Vector3(pulse, 1.0f, pulse);
        }

        if (_haloMesh is not null && IsInstanceValid(_haloMesh))
        {
            float dir = _statusKey == "haste" ? -2.4f : 0.8f;
            _haloMesh.RotateY(dt * dir);
            if (_statusKey == "doom")
            {
                float hover = 1.45f + 0.06f * Mathf.Sin(_elapsed * 2.5f);
                _haloMesh.Position = new Vector3(0.0f, hover, 0.0f);
            }
        }

        if (_lightningRibbon is not null && IsInstanceValid(_lightningRibbon))
        {
            UpdateShockArc();
        }

        if (_light is not null && IsInstanceValid(_light))
        {
            float flicker = 0.75f + 0.35f * VfxKit.Flicker(_elapsed, 14.0f);
            _light.LightEnergy = (_statusKey == "burn" ? 0.95f : 0.65f) * flicker;
        }
    }

    private void SetupBurn()
    {
        _palette = VfxPalettes.Get(VfxTheme.Fire);
        _ringMesh = VfxPrimitives.CreateShockRing(0.36f, 0.50f, _palette, 1.8f);
        _ringMesh.Position = new Vector3(0.0f, 0.05f, 0.0f);
        AddChild(_ringMesh);

        CpuParticles3D embers = VfxPrimitives.CreateContinuousParticles(
            count: 16,
            lifetime: 0.75f,
            speedMin: 0.55f,
            speedMax: 1.25f,
            scaleMin: 0.06f,
            scaleMax: 0.14f,
            startColor: _palette.Core,
            endColor: _palette.Secondary,
            gravity: new Vector3(0.0f, 1.4f, 0.0f),
            direction: Vector3.Up,
            spread: 38.0f,
            starSprite: false,
            additive: true);
        embers.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        embers.EmissionRingRadius = 0.38f;
        embers.EmissionRingInnerRadius = 0.22f;
        embers.EmissionRingHeight = 0.25f;
        embers.Position = new Vector3(0.0f, 0.25f, 0.0f);
        AddChild(embers);

        _light = VfxPrimitives.CreateDynamicLight(_palette.LightColor, 0.9f, 2.8f);
        _light.Position = new Vector3(0.0f, 0.6f, 0.0f);
        AddChild(_light);
    }

    private void SetupFreeze()
    {
        _palette = VfxPalettes.Get(VfxTheme.Ice);
        _orbitRadius = 0.50f;
        _orbitSpeed = 1.15f;

        _ringMesh = VfxPrimitives.CreateGroundMark(0.56f, _palette, patternType: 1, emission: 1.5f);
        AddChild(_ringMesh);

        ArrayMesh crystalMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.075f, 0.26f, 5);
        Material crystalMat = VfxPrimitives.CreateCrystalMaterial(_palette, 0.88f, 1.4f);

        for (int i = 0; i < 3; i++)
        {
            MeshInstance3D shard = new()
            {
                Mesh = crystalMesh,
                MaterialOverride = crystalMat,
                Rotation = new Vector3(0.28f, 0.0f, 0.2f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(shard);
            _orbitNodes.Add(shard);
        }

        CpuParticles3D frost = VfxPrimitives.CreateContinuousParticles(
            count: 12,
            lifetime: 0.95f,
            speedMin: 0.15f,
            speedMax: 0.4f,
            scaleMin: 0.05f,
            scaleMax: 0.11f,
            startColor: _palette.Core,
            endColor: _palette.Primary,
            gravity: new Vector3(0.0f, -0.35f, 0.0f),
            direction: Vector3.Down,
            spread: 60.0f,
            starSprite: true,
            additive: true);
        frost.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        frost.EmissionSphereRadius = 0.45f;
        frost.Position = new Vector3(0.0f, 0.85f, 0.0f);
        AddChild(frost);
    }

    private void SetupShock()
    {
        _palette = VfxPalettes.Get(VfxTheme.Lightning);
        _ringMesh = VfxPrimitives.CreateShockRing(0.38f, 0.48f, _palette, 2.2f);
        _ringMesh.Position = new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_ringMesh);

        _lightningRibbon = VfxPrimitives.CreateDynamicRibbon(_palette, emission: 2.8f, jitterAmp: 0.06f);
        AddChild(_lightningRibbon);

        CpuParticles3D sparks = VfxPrimitives.CreateContinuousParticles(
            count: 14,
            lifetime: 0.42f,
            speedMin: 0.8f,
            speedMax: 1.8f,
            scaleMin: 0.05f,
            scaleMax: 0.12f,
            startColor: _palette.Core,
            endColor: _palette.Secondary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 180.0f,
            starSprite: true,
            additive: true);
        sparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        sparks.EmissionSphereRadius = 0.42f;
        sparks.Position = new Vector3(0.0f, 0.65f, 0.0f);
        AddChild(sparks);
    }

    private void SetupPoison()
    {
        _palette = VfxPalettes.Get(VfxTheme.Poison);
        _ringMesh = VfxPrimitives.CreateGroundMark(0.55f, _palette, patternType: 2, emission: 1.4f);
        AddChild(_ringMesh);

        CpuParticles3D fumes = VfxPrimitives.CreateContinuousParticles(
            count: 14,
            lifetime: 1.05f,
            speedMin: 0.25f,
            speedMax: 0.65f,
            scaleMin: 0.08f,
            scaleMax: 0.18f,
            startColor: _palette.Primary,
            endColor: _palette.Secondary,
            gravity: new Vector3(0.0f, 0.45f, 0.0f),
            direction: Vector3.Up,
            spread: 35.0f,
            starSprite: false,
            additive: false);
        fumes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        fumes.EmissionRingRadius = 0.36f;
        fumes.EmissionRingInnerRadius = 0.10f;
        fumes.EmissionRingHeight = 0.15f;
        fumes.Position = new Vector3(0.0f, 0.2f, 0.0f);
        AddChild(fumes);
    }

    private void SetupHaste()
    {
        _palette = VfxPalettes.Get(VfxTheme.Time);
        _orbitRadius = 0.52f;
        _orbitSpeed = 3.2f;

        _ringMesh = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(0.56f, 0.38f, 12, 0.03f),
            MaterialOverride = VfxPrimitives.CreateEmissiveMaterial(_palette.Primary, 1.8f, additive: true, unshaded: true),
            Position = new Vector3(0.0f, 0.06f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_ringMesh);

        _haloMesh = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(0.36f, 0.24f, 8, 0.025f),
            MaterialOverride = VfxPrimitives.CreateEmissiveMaterial(_palette.Secondary, 1.9f, additive: true, unshaded: true),
            Position = new Vector3(0.0f, 0.12f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_haloMesh);

        CpuParticles3D streaks = VfxPrimitives.CreateContinuousParticles(
            count: 14,
            lifetime: 0.6f,
            speedMin: 1.0f,
            speedMax: 1.9f,
            scaleMin: 0.05f,
            scaleMax: 0.11f,
            startColor: _palette.Core,
            endColor: _palette.Secondary,
            gravity: Vector3.Zero,
            direction: Vector3.Up,
            spread: 22.0f,
            starSprite: true,
            additive: true);
        streaks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        streaks.EmissionRingRadius = 0.42f;
        streaks.EmissionRingInnerRadius = 0.35f;
        streaks.EmissionRingHeight = 0.1f;
        streaks.Position = new Vector3(0.0f, 0.18f, 0.0f);
        AddChild(streaks);
    }

    private void SetupProtect()
    {
        _palette = VfxPalettes.Get(VfxTheme.Holy);
        _orbitRadius = 0.50f;
        _orbitSpeed = 1.6f;

        _ringMesh = VfxPrimitives.CreateShockRing(0.42f, 0.52f, _palette, 1.9f);
        _ringMesh.Position = new Vector3(0.0f, 0.08f, 0.0f);
        AddChild(_ringMesh);

        Material mat = VfxPrimitives.CreateEmissiveMaterial(_palette.Core, 2.0f, additive: true, unshaded: true);
        ArrayMesh plateMesh = VfxPrimitives.CreateCrystalSpikeMesh(0.06f, 0.20f, 4);
        for (int i = 0; i < 4; i++)
        {
            MeshInstance3D sigil = new()
            {
                Mesh = plateMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(sigil);
            _orbitNodes.Add(sigil);
        }
    }

    private void SetupShell()
    {
        _palette = VfxPalettes.Get(VfxTheme.Arcane);
        _haloMesh = VfxPrimitives.CreateShieldDome(0.58f, _palette, hexScale: 6.0f, emission: 1.5f);
        _haloMesh.Position = new Vector3(0.0f, 0.60f, 0.0f);
        VfxPrimitives.SetShaderParam(_haloMesh, "alpha", 0.34f);
        AddChild(_haloMesh);

        _ringMesh = VfxPrimitives.CreateRuneSeal(0.52f, _palette, starPoints: 6, spinSpeed: 0.7f, emission: 1.6f);
        AddChild(_ringMesh);
    }

    private void SetupRegen()
    {
        _palette = VfxPalettes.Get(VfxTheme.Healing);
        _ringMesh = VfxPrimitives.CreateShockRing(0.36f, 0.48f, _palette, 1.7f);
        _ringMesh.Position = new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_ringMesh);

        CpuParticles3D motes = VfxPrimitives.CreateContinuousParticles(
            count: 14,
            lifetime: 1.1f,
            speedMin: 0.35f,
            speedMax: 0.75f,
            scaleMin: 0.06f,
            scaleMax: 0.14f,
            startColor: _palette.Core,
            endColor: _palette.Primary,
            gravity: new Vector3(0.0f, 0.5f, 0.0f),
            direction: Vector3.Up,
            spread: 28.0f,
            starSprite: true,
            additive: true);
        motes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        motes.EmissionRingRadius = 0.40f;
        motes.EmissionRingInnerRadius = 0.24f;
        motes.EmissionRingHeight = 0.2f;
        motes.Position = new Vector3(0.0f, 0.22f, 0.0f);
        AddChild(motes);
    }

    private void SetupDoom()
    {
        _palette = VfxPalettes.Get(VfxTheme.Shadow);
        _orbitRadius = 0.34f;
        _orbitSpeed = -1.4f;

        _ringMesh = VfxPrimitives.CreateRuneSeal(0.56f, _palette, starPoints: 5, spinSpeed: -0.65f, emission: 1.8f);
        AddChild(_ringMesh);

        _haloMesh = VfxPrimitives.CreateShockRing(0.22f, 0.32f, _palette, 2.2f);
        _haloMesh.Position = new Vector3(0.0f, 1.45f, 0.0f);
        AddChild(_haloMesh);

        CpuParticles3D wisps = VfxPrimitives.CreateContinuousParticles(
            count: 12,
            lifetime: 1.0f,
            speedMin: 0.2f,
            speedMax: 0.5f,
            scaleMin: 0.07f,
            scaleMax: 0.16f,
            startColor: _palette.Primary,
            endColor: _palette.DarkAccent,
            gravity: new Vector3(0.0f, -0.35f, 0.0f),
            direction: Vector3.Down,
            spread: 45.0f,
            starSprite: false,
            additive: false);
        wisps.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        wisps.EmissionRingRadius = 0.35f;
        wisps.EmissionRingInnerRadius = 0.18f;
        wisps.EmissionRingHeight = 0.1f;
        wisps.Position = new Vector3(0.0f, 1.25f, 0.0f);
        AddChild(wisps);
    }

    private void SetupSlow()
    {
        _palette = new VfxPalette(
            Core: new Color(0.82f, 0.88f, 1.00f, 1.0f),
            Primary: new Color(0.46f, 0.58f, 0.86f, 1.0f),
            Secondary: new Color(0.24f, 0.30f, 0.58f, 1.0f),
            DarkAccent: new Color(0.08f, 0.10f, 0.20f, 1.0f),
            LightColor: new Color(0.62f, 0.72f, 0.96f, 1.0f));

        _ringMesh = new MeshInstance3D
        {
            Mesh = VfxPrimitives.CreateGearMesh(0.54f, 0.36f, 10, 0.035f),
            MaterialOverride = VfxPrimitives.CreateEmissiveMaterial(_palette.Primary, 1.3f, additive: false, unshaded: true),
            Position = new Vector3(0.0f, 0.055f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_ringMesh);

        CpuParticles3D weights = VfxPrimitives.CreateContinuousParticles(
            count: 10,
            lifetime: 1.15f,
            speedMin: 0.1f,
            speedMax: 0.28f,
            scaleMin: 0.06f,
            scaleMax: 0.12f,
            startColor: _palette.Core,
            endColor: _palette.Secondary,
            gravity: new Vector3(0.0f, -0.75f, 0.0f),
            direction: Vector3.Down,
            spread: 40.0f,
            starSprite: false,
            additive: false);
        weights.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        weights.EmissionSphereRadius = 0.4f;
        weights.Position = new Vector3(0.0f, 0.9f, 0.0f);
        AddChild(weights);
    }

    private void SetupGenericAura()
    {
        _ringMesh = VfxPrimitives.CreateShockRing(0.36f, 0.48f, _palette, 1.6f);
        _ringMesh.Position = new Vector3(0.0f, 0.06f, 0.0f);
        AddChild(_ringMesh);
    }

    private void UpdateShockArc()
    {
        if (_lightningRibbon is null)
        {
            return;
        }

        int step = Mathf.FloorToInt(_elapsed * 18.0f);
        float baseAngle = VfxKit.Hash(step, 3, 9) * Mathf.Tau;
        float arcSpan = Mathf.Pi * 1.15f;

        for (int i = 0; i < _arcBuffer.Length; i++)
        {
            float u = i / (float)(_arcBuffer.Length - 1);
            float a = baseAngle + u * arcSpan;
            float r = 0.42f + (VfxKit.Hash(step, i, 29) - 0.5f) * 0.18f;
            float y = 0.35f + u * 0.55f + (VfxKit.Hash(step, i, 41) - 0.5f) * 0.22f;
            _arcBuffer[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        VfxPrimitives.UpdateRibbon(_lightningRibbon, _arcBuffer, 0.045f, 0.025f);
    }

    private void ClearVisuals()
    {
        _orbitNodes.Clear();
        _ringMesh = null;
        _haloMesh = null;
        _lightningRibbon = null;
        _light = null;

        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
    }
}
