using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;
using GodotTacticalRpg.Vfx.Audio;
using GodotTacticalRpg.Vfx.Events;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Scene-level VFX orchestrator that manages active spell/combat effects, turn-blocking queries,
/// camera feel hooks, floating combat text, status auras, and WorldEnvironment bloom setup.
/// </summary>
[GlobalClass]
public partial class VfxManager : Node3D
{
    private const string StatusAuraNodeName = "StatusAura";

    private readonly List<VfxBaseEffect> _activeEffects = new();
    private TacticsSession? _session;
    private bool _lightingEnsured;

    public VfxFeel Feel { get; } = new();

    public bool HasBlockingEffect
    {
        get
        {
            PruneFinishedEffects();
            foreach (VfxBaseEffect effect in _activeEffects)
            {
                if (effect.BlocksTurn && !effect.IsFinished)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public override void _Ready()
    {
        if (_session is not null)
        {
            EnsureLightingAndEnvironment();
        }
    }

    public override void _Process(double delta)
    {
        PruneFinishedEffects();
    }

    public override void _ExitTree()
    {
        Feel.ShakeHandler = null;
        Feel.FovPunchHandler = null;

        if (_session is not null && _session.Vfx == this)
        {
            _session.Vfx = null;
        }

        _session = null;
        _activeEffects.Clear();
    }

    public void BindSession(TacticsSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _session = session;
        session.Vfx = this;
        Feel.ShakeHandler = (intensity, duration) => _session?.Camera?.AddShake(intensity, duration);
        Feel.FovPunchHandler = (deltaFov, duration) => _session?.Camera?.AddFovPunch(deltaFov, duration);

        if (IsInsideTree())
        {
            EnsureLightingAndEnvironment();
        }
    }

    public VfxBaseEffect PlaySpell(
        SpellDefinition spell,
        Vector3 casterPos,
        Vector3 targetPos,
        IReadOnlyList<Vector3> affectedPositions,
        IReadOnlyList<Vector3> targetUnitPositions,
        Action? onImpact = null,
        Action? onComplete = null)
    {
        ArgumentNullException.ThrowIfNull(spell);

        Action? wrappedImpact = () =>
        {
            VfxSoundCue impactCue = spell.IsBeneficial ? VfxSoundCue.Heal : VfxSoundCue.Impact;
            ProceduralVfxAudio.PlayOneShot(this, spell.Theme, impactCue, -9.0f);
            onImpact?.Invoke();
        };

        VfxSpellContext context = new()
        {
            SpellId = spell.Id,
            SpellName = spell.Name,
            CasterPos = casterPos,
            TargetPos = targetPos,
            AffectedPositions = affectedPositions ?? Array.Empty<Vector3>(),
            TargetUnitPositions = targetUnitPositions ?? Array.Empty<Vector3>(),
            Theme = spell.Theme,
            Feel = Feel,
            OnImpact = wrappedImpact,
            OnComplete = onComplete
        };

        ProceduralVfxAudio.PlayOneShot(this, spell.Theme, VfxSoundCue.Cast, -11.0f);
        string vfxId = string.IsNullOrWhiteSpace(spell.VfxId) ? spell.Id : spell.VfxId;
        return PlaySpellById(vfxId, context);
    }

    public VfxBaseEffect PlaySpellById(string vfxId, VfxSpellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        PruneFinishedEffects();

        VfxBaseEffect effect = VfxRegistry.Create(vfxId);
        AddChild(effect);
        _activeEffects.Add(effect);
        effect.Initialize(context);
        return effect;
    }

    public VfxBaseEffect PlayBasicAttack(
        string expertise,
        Vector3 from,
        Vector3 to,
        Action? onHit = null,
        Action? onComplete = null)
    {
        PruneFinishedEffects();

        VfxTheme theme = ResolveExpertiseTheme(expertise);
        ProceduralVfxAudio.PlayOneShot(this, theme, VfxSoundCue.Slash, -11.0f);
        VfxSpellContext context = new()
        {
            SpellId = expertise,
            SpellName = expertise,
            CasterPos = from,
            TargetPos = to,
            AffectedPositions = new[] { to },
            TargetUnitPositions = new[] { to },
            Theme = theme,
            Feel = Feel,
            OnImpact = onHit,
            OnComplete = onComplete
        };

        BasicAttackVfx effect = new()
        {
            Expertise = expertise
        };
        AddChild(effect);
        _activeEffects.Add(effect);
        effect.Initialize(context);
        return effect;
    }

    public void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scale = 1.0f)
    {
        FloatingCombatText floating = FloatingCombatText.Create(worldPos, text, color, scale);
        AddChild(floating);
    }

    public void PlayFootstep(Vector3 pos)
    {
        GameEventVfx.SpawnFootstepDust(this, pos);
    }

    public void PlayJump(Vector3 pos)
    {
        GameEventVfx.SpawnJumpBurst(this, pos);
    }

    public void PlayLand(Vector3 pos)
    {
        GameEventVfx.SpawnLandingRing(this, pos);
    }

    public void PlayDeathBurst(Vector3 pos, bool isEnemy)
    {
        ProceduralVfxAudio.PlayOneShot(this, isEnemy ? VfxTheme.Shadow : VfxTheme.Holy, VfxSoundCue.Death, -9.5f);
        GameEventVfx.SpawnDeathBurst(this, pos, isEnemy);
    }

    public void PlayTilePulse(Vector3 pos, Color color)
    {
        GameEventVfx.SpawnTilePulse(this, pos, color);
    }

    public void PlayTurnStart(Vector3 pos, bool isPlayer)
    {
        GameEventVfx.SpawnTurnStartAura(this, pos, isPlayer);
    }

    public void SyncStatusAura(Node3D pawnNode, StatusEffectType status)
    {
        if (pawnNode is null || !GodotObject.IsInstanceValid(pawnNode))
        {
            return;
        }

        StatusAuraEffect? existing = pawnNode.GetNodeOrNull<StatusAuraEffect>(StatusAuraNodeName);

        if (status == StatusEffectType.None)
        {
            if (existing is not null && GodotObject.IsInstanceValid(existing))
            {
                existing.QueueFree();
            }

            return;
        }

        if (existing is null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new StatusAuraEffect
            {
                Name = StatusAuraNodeName
            };
            pawnNode.AddChild(existing);
        }

        existing.Configure(status.ToString());
    }

    private void EnsureLightingAndEnvironment()
    {
        if (_lightingEnsured)
        {
            return;
        }

        _lightingEnsured = true;
        Node searchRoot = GetTree()?.Root ?? GetParent() ?? this;

        if (FindFirstNodeOfType<WorldEnvironment>(searchRoot) is null)
        {
            ProceduralSkyMaterial skyMaterial = new()
            {
                SkyTopColor = new Color(0.16f, 0.21f, 0.34f),
                SkyHorizonColor = new Color(0.32f, 0.36f, 0.48f),
                GroundBottomColor = new Color(0.10f, 0.11f, 0.15f),
                GroundHorizonColor = new Color(0.22f, 0.24f, 0.31f)
            };

            Sky sky = new()
            {
                SkyMaterial = skyMaterial
            };

            Godot.Environment environment = new()
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightSkyContribution = 0.55f,
                AmbientLightEnergy = 0.35f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                GlowEnabled = true,
                GlowIntensity = 0.44f,
                GlowStrength = 0.72f,
                GlowBloom = 0.14f,
                GlowHdrThreshold = 1.25f
            };

            WorldEnvironment worldEnv = new()
            {
                Name = "VfxWorldEnvironment",
                Environment = environment
            };
            AddChild(worldEnv);
        }

        if (FindFirstNodeOfType<DirectionalLight3D>(searchRoot) is null)
        {
            DirectionalLight3D keyLight = new()
            {
                Name = "VfxKeyLight",
                LightColor = new Color(1.0f, 0.95f, 0.88f),
                LightEnergy = 1.15f,
                ShadowEnabled = true,
                RotationDegrees = new Vector3(-48.0f, 35.0f, 0.0f)
            };
            AddChild(keyLight);
        }
    }

    private void PruneFinishedEffects()
    {
        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            VfxBaseEffect effect = _activeEffects[i];
            if (!GodotObject.IsInstanceValid(effect) || effect.IsQueuedForDeletion() || effect.IsFinished)
            {
                _activeEffects.RemoveAt(i);
            }
        }
    }

    private static T? FindFirstNodeOfType<T>(Node root) where T : Node
    {
        if (root is T match)
        {
            return match;
        }

        int childCount = root.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            T? found = FindFirstNodeOfType<T>(root.GetChild(i));
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static VfxTheme ResolveExpertiseTheme(string expertise)
    {
        return expertise.Trim().ToLowerInvariant() switch
        {
            "knight" => VfxTheme.Holy,
            "cleric" => VfxTheme.Holy,
            "chemist" => VfxTheme.Poison,
            "archer" => VfxTheme.Wind,
            "skeleton" => VfxTheme.Shadow,
            "skeleton captain" => VfxTheme.Shadow,
            "skeleton mage" => VfxTheme.Arcane,
            _ => VfxTheme.Arcane
        };
    }
}
