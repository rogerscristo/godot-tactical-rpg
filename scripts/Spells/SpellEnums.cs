namespace GodotTacticalRpg.Spells;

public enum SpellSchool
{
    BlackMagic,
    WhiteMagic,
    TimeMagic,
    SwordArts,
    Geomancy,
    Arcane,
    DarkArts,
    Cosmic,
    Alchemy,
    RangerArts,
    SamuraiArts,
    Summon,
    Bleach,
    Naruto,
    HunterXHunter,
    DragonBall
}

public enum SpellAreaShape
{
    Single,
    Diamond,
    Cross,
    Line,
    Ring,
    Self,
    AllEnemies,
    AllAllies
}

public enum SpellTargetType
{
    Enemy,
    Ally,
    Self,
    AnyTile
}

public enum SpellEffectType
{
    Damage,
    Heal,
    Buff,
    Debuff,
    Drain,
    Teleport
}

public enum StatusEffectType
{
    None,
    Burn,
    Freeze,
    Shock,
    Poison,
    Haste,
    Protect,
    Shell,
    Regen,
    Doom,
    Slow
}
