using System;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Spells;

/// <summary>
/// Immutable data definition for a tactical spell or martial art, pairing gameplay parameters with its VFX identity.
/// </summary>
public sealed class SpellDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public SpellSchool School { get; init; }
    public VfxTheme Theme { get; init; }
    public string Description { get; init; } = string.Empty;
    public int Range { get; init; } = 4;
    public int AoeRadius { get; init; } = 0;
    public SpellAreaShape AreaShape { get; init; } = SpellAreaShape.Single;
    public SpellTargetType TargetType { get; init; } = SpellTargetType.Enemy;
    public SpellEffectType EffectType { get; init; } = SpellEffectType.Damage;
    public int Power { get; init; } = 14;
    public int MpCost { get; init; } = 10;
    public StatusEffectType StatusApplied { get; init; } = StatusEffectType.None;
    public int StatusDuration { get; init; } = 2;
    public string VfxId { get; init; } = string.Empty;
    public string[] AllowedClasses { get; init; } = Array.Empty<string>();

    public bool IsBeneficial =>
        EffectType is SpellEffectType.Heal or SpellEffectType.Buff
        || TargetType is SpellTargetType.Ally or SpellTargetType.Self;
}
