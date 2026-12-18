using System;
using System.Collections.Generic;
using System.Linq;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Spells;

/// <summary>
/// Central catalog of 60 FFT/FFTA-inspired tactical spells, sword arts, summons, and alchemy skills.
/// </summary>
public static class SpellBook
{
    private const string Knight = "Knight";
    private const string Cleric = "Cleric";
    private const string Chemist = "Chemist";
    private const string Archer = "Archer";
    private const string Skeleton = "Skeleton";
    private const string SkeletonCaptain = "Skeleton Captain";
    private const string SkeletonMage = "Skeleton Mage";

    private static readonly SpellDefinition[] Catalog =
    {
        // --- Fire (4) ---
        new()
        {
            Id = "fireball",
            Name = "Fireball",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Fire,
            Description = "Hurls a blazing sphere of Fira flame that detonates across adjacent tiles.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 15,
            MpCost = 10,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "fireball",
            AllowedClasses = new[] { SkeletonMage, Chemist, Cleric }
        },
        new()
        {
            Id = "flame_pillar",
            Name = "Flame Pillar",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Fire,
            Description = "Summons a towering Firaga vortex from beneath the target tile.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 16,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "flame_pillar",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "inferno_nova",
            Name = "Inferno Nova",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Fire,
            Description = "Unleashes an expanding ring of searing fire around the caster.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Ring,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 17,
            MpCost = 18,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "inferno_nova",
            AllowedClasses = new[] { SkeletonMage, SkeletonCaptain, Knight }
        },
        new()
        {
            Id = "pyroclasm",
            Name = "Pyroclasm Eruption",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Fire,
            Description = "Ruptures the battlefield with molten magma plumes and cinder fallout.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 22,
            MpCost = 22,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "pyroclasm",
            AllowedClasses = new[] { SkeletonMage }
        },

        // --- Ice (4) ---
        new()
        {
            Id = "ice_lances",
            Name = "Ice Lances",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Ice,
            Description = "Launches crystalline Blizzara spears that skewer enemies in a cross pattern.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 15,
            MpCost = 10,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 1,
            VfxId = "ice_lances",
            AllowedClasses = new[] { SkeletonMage, Archer }
        },
        new()
        {
            Id = "blizzard_storm",
            Name = "Blizzard Storm",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Ice,
            Description = "Calls down a howling Blizzaga tempest across a wide diamond zone.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 18,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "blizzard_storm",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "glacial_prison",
            Name = "Glacial Prison",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Ice,
            Description = "Encases a single foe inside jagged permafrost spires.",
            Range = 4,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 14,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 2,
            VfxId = "glacial_prison",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },
        new()
        {
            Id = "frost_nova",
            Name = "Frost Nova",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Ice,
            Description = "Radiates a sub-zero shockwave ring that chills surrounding foes.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Ring,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 14,
            MpCost = 14,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 1,
            VfxId = "frost_nova",
            AllowedClasses = new[] { SkeletonMage, Knight, SkeletonCaptain }
        },

        // --- Lightning (4) ---
        new()
        {
            Id = "chain_lightning",
            Name = "Chain Lightning",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Lightning,
            Description = "Fires a crackling Thundara arc that leaps across nearby foes.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 12,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "chain_lightning",
            AllowedClasses = new[] { SkeletonMage, Archer }
        },
        new()
        {
            Id = "thunderstorm",
            Name = "Thunderstorm",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Lightning,
            Description = "Shatters the sky with consecutive Thundaga lightning strikes.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 20,
            MpCost = 20,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "thunderstorm",
            AllowedClasses = new[] { SkeletonMage }
        },
        new()
        {
            Id = "plasma_orb",
            Name = "Plasma Orb",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Lightning,
            Description = "Projects a slow-drifting ball of ionized lightning along a line.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 14,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 1,
            VfxId = "plasma_orb",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },
        new()
        {
            Id = "judgment_bolt",
            Name = "Judgment Bolt",
            School = SpellSchool.BlackMagic,
            Theme = VfxTheme.Lightning,
            Description = "Calls a concentrated pillar of heavenly lightning onto a single target.",
            Range = 5,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 18,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "judgment_bolt",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },

        // --- Earth / Wind / Water (4) ---
        new()
        {
            Id = "rock_spike_wave",
            Name = "Rock Spike Wave",
            School = SpellSchool.Geomancy,
            Theme = VfxTheme.Earth,
            Description = "Shatters the terrain with a Quake tremor that thrusts jagged stone spikes upward.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 15,
            MpCost = 12,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "rock_spike_wave",
            AllowedClasses = new[] { Skeleton, Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "aero_tornado",
            Name = "Aero Tornado",
            School = SpellSchool.Geomancy,
            Theme = VfxTheme.Wind,
            Description = "Conjures an Aeroga cyclone that tears across tiles and scatters foes.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 15,
            MpCost = 12,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "aero_tornado",
            AllowedClasses = new[] { Archer, Cleric, SkeletonMage }
        },
        new()
        {
            Id = "tidal_surge",
            Name = "Tidal Surge",
            School = SpellSchool.Geomancy,
            Theme = VfxTheme.Water,
            Description = "Sweeps enemies with a surging Waterga wave and pressurized foam burst.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 13,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "tidal_surge",
            AllowedClasses = new[] { Cleric, Chemist, SkeletonMage }
        },
        new()
        {
            Id = "gaias_wrath",
            Name = "Gaia's Wrath",
            School = SpellSchool.Geomancy,
            Theme = VfxTheme.Earth,
            Description = "Channels the geomantic pulse of Carve Model to crush foes in stone.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 15,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "gaias_wrath",
            AllowedClasses = new[] { Knight, SkeletonCaptain, Skeleton }
        },

        // --- Holy / White Magic (4) ---
        new()
        {
            Id = "holy",
            Name = "Holy",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Invokes blinding divine luminescence that sears a wicked soul.",
            Range = 5,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 24,
            MpCost = 20,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "holy",
            AllowedClasses = new[] { Cleric }
        },
        new()
        {
            Id = "curaga",
            Name = "Curaga",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Bathes allies in warm restorative light, mending wounds across a cluster.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Heal,
            Power = 20,
            MpCost = 14,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 2,
            VfxId = "curaga",
            AllowedClasses = new[] { Cleric }
        },
        new()
        {
            Id = "sanctum_beam",
            Name = "Sanctum Beam",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Fires a consecrated column of radiant light down a battlefield lane.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 15,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "sanctum_beam",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "aegis_barrier",
            Name = "Aegis Barrier",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Raises a Wall of sacred wards around allies, granting Protect and Shell.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Buff,
            Power = 8,
            MpCost = 12,
            StatusApplied = StatusEffectType.Protect,
            StatusDuration = 3,
            VfxId = "aegis_barrier",
            AllowedClasses = new[] { Cleric, Knight }
        },

        // --- Sword Arts (4) ---
        new()
        {
            Id = "spirit_blades",
            Name = "Spirit Blades",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Holy,
            Description = "Channels Divine Ruination through spectral greatswords erupting in a line.",
            Range = 3,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 20,
            MpCost = 14,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "spirit_blades",
            AllowedClasses = new[] { Knight }
        },
        new()
        {
            Id = "stasis_sword",
            Name = "Stasis Sword",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Ice,
            Description = "Cleaves space with glacial sword sigils that lock enemies in stasis.",
            Range = 3,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 14,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 1,
            VfxId = "stasis_sword",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "lightning_stab",
            Name = "Lightning Stab",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Lightning,
            Description = "Strikes from afar with Hallowed Bolt, calling thunder through the blade.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 14,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "lightning_stab",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "northswains_strike",
            Name = "Northswain's Strike",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Holy,
            Description = "Calls a lethal constellation seal beneath a foe for decisive execution.",
            Range = 3,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 24,
            MpCost = 18,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 3,
            VfxId = "northswains_strike",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },

        // --- Arcane / Mystic (4) ---
        new()
        {
            Id = "arcane_missiles",
            Name = "Arcane Missiles",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Launches homing bolts of condensed aether that weave cleanly onto the foe.",
            Range = 5,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 14,
            MpCost = 9,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "arcane_missiles",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "arcane_singularity",
            Name = "Arcane Singularity",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Collapses mana into an unstable vortex that implodes across a diamond zone.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 21,
            MpCost = 20,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "arcane_singularity",
            AllowedClasses = new[] { SkeletonMage }
        },
        new()
        {
            Id = "runic_nova",
            Name = "Runic Nova",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Etches glowing mystic glyphs onto the ground before detonating outward.",
            Range = 3,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Ring,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 14,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "runic_nova",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "aether_blink",
            Name = "Aether Blink",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Dissolves the caster into luminous motes to phase instantly to a target tile.",
            Range = 5,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Teleport,
            Power = 0,
            MpCost = 10,
            StatusApplied = StatusEffectType.Haste,
            StatusDuration = 1,
            VfxId = "aether_blink",
            AllowedClasses = new[] { Archer, SkeletonMage, Chemist }
        },

        // --- Time Magic (4) ---
        new()
        {
            Id = "haste",
            Name = "Haste",
            School = SpellSchool.TimeMagic,
            Theme = VfxTheme.Time,
            Description = "Accelerates temporal flow around allies, quickening turns and strides.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Buff,
            Power = 0,
            MpCost = 10,
            StatusApplied = StatusEffectType.Haste,
            StatusDuration = 3,
            VfxId = "haste",
            AllowedClasses = new[] { Cleric, Chemist }
        },
        new()
        {
            Id = "slow_stop",
            Name = "Chrono Stop",
            School = SpellSchool.TimeMagic,
            Theme = VfxTheme.Time,
            Description = "Warps clockwork sigils over enemies, dragging their temporal cadence down.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Debuff,
            Power = 8,
            MpCost = 12,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 3,
            VfxId = "slow_stop",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },
        new()
        {
            Id = "gravity_demi",
            Name = "Gravity",
            School = SpellSchool.TimeMagic,
            Theme = VfxTheme.Time,
            Description = "Crushes targets under Demi distortion spheres proportional to their vitality.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 15,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "gravity_demi",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "meteor",
            Name = "Meteor",
            School = SpellSchool.TimeMagic,
            Theme = VfxTheme.Cosmic,
            Description = "Tears a blazing star-rock from orbit to obliterate an entire sector.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 26,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "meteor",
            AllowedClasses = new[] { SkeletonMage }
        },

        // --- Dark Arts (4) ---
        new()
        {
            Id = "dark_flare",
            Name = "Dark Flare",
            School = SpellSchool.DarkArts,
            Theme = VfxTheme.Shadow,
            Description = "Detonates compressed shadowfire in an abyssal burst.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 14,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "dark_flare",
            AllowedClasses = new[] { SkeletonMage, SkeletonCaptain }
        },
        new()
        {
            Id = "abyssal_rift",
            Name = "Abyssal Rift",
            School = SpellSchool.DarkArts,
            Theme = VfxTheme.Shadow,
            Description = "Splits open a dimensional fissure of creeping void tendrils.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 16,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "abyssal_rift",
            AllowedClasses = new[] { SkeletonCaptain, SkeletonMage }
        },
        new()
        {
            Id = "sanguine_sword",
            Name = "Sanguine Sword",
            School = SpellSchool.DarkArts,
            Theme = VfxTheme.Shadow,
            Description = "Strikes with Night Sword malice, siphoning the target's lifeforce.",
            Range = 3,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Drain,
            Power = 16,
            MpCost = 12,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "sanguine_sword",
            AllowedClasses = new[] { Skeleton, SkeletonCaptain }
        },
        new()
        {
            Id = "doom_curse",
            Name = "Doom Scythe",
            School = SpellSchool.DarkArts,
            Theme = VfxTheme.Shadow,
            Description = "Marks an enemy with an inescapable death omen and dark reaping arc.",
            Range = 4,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Debuff,
            Power = 12,
            MpCost = 14,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 3,
            VfxId = "doom_curse",
            AllowedClasses = new[] { Skeleton, SkeletonCaptain, SkeletonMage }
        },

        // --- Cosmic & Summon (4) ---
        new()
        {
            Id = "ultima",
            Name = "Ultima",
            School = SpellSchool.Cosmic,
            Theme = VfxTheme.Cosmic,
            Description = "The pinnacle forbidden incantation; erupts in a towering cataclysmic sphere.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 30,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "ultima",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "bahamut_megaflare",
            Name = "Megaflare",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Cosmic,
            Description = "Channels the Dragon King's prismatic beam across every foe in sight.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.AllEnemies,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 25,
            MpCost = 28,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "bahamut_megaflare",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "starfall",
            Name = "Starfall",
            School = SpellSchool.Cosmic,
            Theme = VfxTheme.Cosmic,
            Description = "Rains iridescent astral comets across a broad celestial field.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 21,
            MpCost = 20,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "starfall",
            AllowedClasses = new[] { Cleric, SkeletonMage }
        },
        new()
        {
            Id = "celestial_orrery",
            Name = "Zodiac Orrery",
            School = SpellSchool.Cosmic,
            Theme = VfxTheme.Cosmic,
            Description = "Aligns spinning zodiac rings above allies to bless and mend the party.",
            Range = 0,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.AllAllies,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Buff,
            Power = 12,
            MpCost = 20,
            StatusApplied = StatusEffectType.Shell,
            StatusDuration = 3,
            VfxId = "celestial_orrery",
            AllowedClasses = new[] { Cleric }
        },

        // --- Alchemy & Chemist (4) ---
        new()
        {
            Id = "venom_cloud",
            Name = "Venom Cloud",
            School = SpellSchool.Alchemy,
            Theme = VfxTheme.Poison,
            Description = "Dispenses a corrosive Bio mist that lingers over tiles and poisons foes.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Debuff,
            Power = 11,
            MpCost = 10,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 3,
            VfxId = "venom_cloud",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },
        new()
        {
            Id = "elixir_burst",
            Name = "Elixir Burst",
            School = SpellSchool.Alchemy,
            Theme = VfxTheme.Healing,
            Description = "Shatters a volatile restorative ampoule that rejuvenates nearby allies.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Heal,
            Power = 22,
            MpCost = 14,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 2,
            VfxId = "elixir_burst",
            AllowedClasses = new[] { Chemist }
        },
        new()
        {
            Id = "alchemical_bomb",
            Name = "Blast Flask",
            School = SpellSchool.Alchemy,
            Theme = VfxTheme.Fire,
            Description = "Hurls an unstable alchemical flask that detonates in a fiery shrapnel cloud.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 11,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "alchemical_bomb",
            AllowedClasses = new[] { Chemist, Skeleton }
        },
        new()
        {
            Id = "phoenix_flame",
            Name = "Phoenix Flame",
            School = SpellSchool.Alchemy,
            Theme = VfxTheme.Fire,
            Description = "Releases bottled phoenix down embers to revive vitality and sear nearby foes.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Heal,
            Power = 18,
            MpCost = 18,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 3,
            VfxId = "phoenix_flame",
            AllowedClasses = new[] { Chemist, Cleric }
        },

        // --- Ranger, Samurai & Nature (4) ---
        new()
        {
            Id = "rain_of_arrows",
            Name = "Rain of Arrows",
            School = SpellSchool.RangerArts,
            Theme = VfxTheme.Wind,
            Description = "Looses a sky-darkening volley of feathered shafts onto an enemy formation.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 15,
            MpCost = 13,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "rain_of_arrows",
            AllowedClasses = new[] { Archer }
        },
        new()
        {
            Id = "sakura_iaido",
            Name = "Sakura Iaido",
            School = SpellSchool.SamuraiArts,
            Theme = VfxTheme.Spirit,
            Description = "Draws the blade in a single petal-swept arc that cleaves surrounding foes.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Ring,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 15,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "sakura_iaido",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "briar_snare",
            Name = "Briar Snare",
            School = SpellSchool.RangerArts,
            Theme = VfxTheme.Poison,
            Description = "Fires an enchanted thorn arrow that erupts into binding venomous brambles.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Debuff,
            Power = 12,
            MpCost = 10,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 3,
            VfxId = "briar_snare",
            AllowedClasses = new[] { Archer }
        },
        new()
        {
            Id = "solar_arrow",
            Name = "Solar Snipe",
            School = SpellSchool.RangerArts,
            Theme = VfxTheme.Holy,
            Description = "Draws a blazing arrow of condensed sunlight for long-range precision.",
            Range = 7,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 20,
            MpCost = 14,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 1,
            VfxId = "solar_arrow",
            AllowedClasses = new[] { Archer }
        },

        // --- Wave 5 FFT Classics & Summons (12) ---
        new()
        {
            Id = "ifrit_hellfire",
            Name = "Ifrit: Hellfire",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Fire,
            Description = "Summons the Djinn of Flame to engulf the target zone in roaring Hellfire.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 22,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "ifrit_hellfire",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "shiva_diamond_dust",
            Name = "Shiva: Diamond Dust",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Ice,
            Description = "Invokes the Frost Queen to shatter crystalline ice in dazzling Diamond Dust.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 22,
            MpCost = 22,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 2,
            VfxId = "shiva_diamond_dust",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "ramuh_judgment",
            Name = "Ramuh: Judgment",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Lightning,
            Description = "Calls the Storm Patriarch to rain Judgment Bolts over enemy ranks.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 22,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "ramuh_judgment",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "dragoon_jump",
            Name = "Dragoon Dive",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Wind,
            Description = "Leaps high above the arena before crashing down like a meteoric lance.",
            Range = 4,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 21,
            MpCost = 14,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "dragoon_jump",
            AllowedClasses = new[] { Knight }
        },
        new()
        {
            Id = "shadow_shuriken",
            Name = "Shadow Shuriken",
            School = SpellSchool.RangerArts,
            Theme = VfxTheme.Shadow,
            Description = "Hurls spinning obsidian wind-stars along a piercing line.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 14,
            MpCost = 9,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 2,
            VfxId = "shadow_shuriken",
            AllowedClasses = new[] { Archer, Skeleton }
        },
        new()
        {
            Id = "illusionist_phantasm",
            Name = "Stardust Phantasm",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Cosmic,
            Description = "Weaves shimmering illusions that strike all enemies simultaneously.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.AllEnemies,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 16,
            MpCost = 22,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "illusionist_phantasm",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "bards_serenade",
            Name = "Aria Serenade",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Sings a resonant harmonic hymn that uplifts and regenerates all allies.",
            Range = 0,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.AllAllies,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Heal,
            Power = 12,
            MpCost = 16,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 3,
            VfxId = "bards_serenade",
            AllowedClasses = new[] { Cleric }
        },
        new()
        {
            Id = "monk_aurablast",
            Name = "Aurablast",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Fire,
            Description = "Projects a concussive wave of inner chi along a straight martial line.",
            Range = 3,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 17,
            MpCost = 10,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "monk_aurablast",
            AllowedClasses = new[] { Knight }
        },
        new()
        {
            Id = "monk_chakra",
            Name = "Chakra",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Healing,
            Description = "Harmonizes spirit and breath to restore health to the caster and adjacent allies.",
            Range = 0,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Heal,
            Power = 16,
            MpCost = 10,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 2,
            VfxId = "monk_chakra",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "soul_bind_chains",
            Name = "Soul Bind",
            School = SpellSchool.DarkArts,
            Theme = VfxTheme.Shadow,
            Description = "Conjures spectral chains from the ground to shackle and drain a target.",
            Range = 4,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Debuff,
            Power = 14,
            MpCost = 12,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 3,
            VfxId = "soul_bind_chains",
            AllowedClasses = new[] { Skeleton, SkeletonCaptain }
        },
        new()
        {
            Id = "prism_refraction",
            Name = "Prism Ray",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Splits concentrated light through floating crystal facets into multi-hued beams.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 17,
            MpCost = 14,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "prism_refraction",
            AllowedClasses = new[] { Chemist, SkeletonMage, Cleric }
        },
        new()
        {
            Id = "dimensional_slash",
            Name = "Zantetsuken",
            School = SpellSchool.SamuraiArts,
            Theme = VfxTheme.Shadow,
            Description = "Rends reality itself in a single blinding crescent cleave across a line.",
            Range = 3,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 24,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "dimensional_slash",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },

        // --- Wave 6A: Bleach (4) ---
        new()
        {
            Id = "getsuga_tensho",
            Name = "Getsuga Tensho",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Launches a towering black-crimson crescent wave of spiritual pressure across a line.",
            Range = 5,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 24,
            MpCost = 18,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "getsuga_tensho",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "senbonzakura_kageyoshi",
            Name = "Senbonzakura Kageyoshi",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Spirit,
            Description = "Summons colossal spectral pillar blades that dissolve into a razor sakura petal storm.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 25,
            MpCost = 22,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "senbonzakura_kageyoshi",
            AllowedClasses = new[] { Knight, Archer, Cleric }
        },
        new()
        {
            Id = "kurohitsugi",
            Name = "Hado #90: Kurohitsugi",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Seals enemies in a towering obsidian gravity coffin pierced by spiritual lances.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 26,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "kurohitsugi",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "cero_oscuras",
            Name = "Cero Oscuras",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Fires a devastating pitch-black Hollow laser rimmed in blazing neon-emerald reiatsu.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 27,
            MpCost = 24,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "cero_oscuras",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },

        // --- Wave 6B: Naruto (4) ---
        new()
        {
            Id = "rasenshuriken",
            Name = "Rasenshuriken",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Wind,
            Description = "Hurls a spinning wind-chakra shuriken that expands into a slicing microscopic vortex dome.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 22,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "rasenshuriken",
            AllowedClasses = new[] { Archer, Knight }
        },
        new()
        {
            Id = "chidori",
            Name = "Chidori",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Lightning,
            Description = "Blitzes the target with a blinding chirping lance of concentrated blue-white lightning.",
            Range = 3,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 16,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "chidori",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "amaterasu",
            Name = "Amaterasu",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Shadow,
            Description = "Ignites inextinguishable black Sharingan flames directly upon enemies and adjacent tiles.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 24,
            MpCost = 20,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 4,
            VfxId = "amaterasu",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },
        new()
        {
            Id = "kirin",
            Name = "Kirin",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Lightning,
            Description = "Calls down a colossal lightning dragon from boiling stormclouds to obliterate an area.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 28,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "kirin",
            AllowedClasses = new[] { SkeletonMage, Cleric, Archer }
        },

        // --- Wave 6C: Hunter x Hunter (4) ---
        new()
        {
            Id = "jajanken_rock",
            Name = "Jajanken: Rock",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Fire,
            Description = "Channels blazing golden Enhancer Nen into a concussive shockwave punch cannon.",
            Range = 2,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 18,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "jajanken_rock",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "godspeed_narukami",
            Name = "Godspeed: Narukami",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Lightning,
            Description = "Strikes from above with a blinding forked Nen thunderbolt that paralyzes foes.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 18,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "godspeed_narukami",
            AllowedClasses = new[] { Archer, Knight }
        },
        new()
        {
            Id = "hyakushiki_kannon",
            Name = "100-Type Guanyin",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Holy,
            Description = "Unleashes a golden mandala barrage of palm strikes culminating in Zero Hand.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 31,
            MpCost = 30,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "hyakushiki_kannon",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "bungee_gum_star",
            Name = "Bungee Gum",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Arcane,
            Description = "Snaps elastic pink Nen tethers onto enemies, slamming them with rebounding force.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 19,
            MpCost = 14,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "bungee_gum_star",
            AllowedClasses = new[] { Chemist, Archer }
        },

        // --- Wave 6D: Dragon Ball (4) ---
        new()
        {
            Id = "kamehameha",
            Name = "Kamehameha",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Water,
            Description = "Charges and unleashes a massive azure-white ki wave beam across a line of tiles.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 24,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "kamehameha",
            AllowedClasses = new[] { Knight, Cleric, Chemist }
        },
        new()
        {
            Id = "spirit_bomb",
            Name = "Spirit Bomb",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Cosmic,
            Description = "Gathers life energy from across the arena into a colossal turquoise supernova sphere.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 34,
            MpCost = 34,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "spirit_bomb",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "final_flash",
            Name = "Final Flash",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Holy,
            Description = "Fuses twin golden plasma streams into an ultra-wide lightning-coiled golden beam.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 28,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "final_flash",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "special_beam_cannon",
            Name = "Special Beam Cannon",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Arcane,
            Description = "Drills straight through enemies with a corkscrew-wrapped piercing golden laser.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 22,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "special_beam_cannon",
            AllowedClasses = new[] { Archer, Chemist }
        },

        // --- Wave 7A: Bleach Ultimates (4) ---
        new()
        {
            Id = "tensa_zangetsu_burst",
            Name = "Tensa Zangetsu",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Erupts a towering pillar of black-crimson Bankai reiatsu and shockwave rings.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 27,
            MpCost = 24,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "tensa_zangetsu_burst",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "hyorinmaru_dragon",
            Name = "Hyorinmaru",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Ice,
            Description = "Summons a colossal serpentine ice dragon that plunges down and encases foes in frost.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 24,
            StatusApplied = StatusEffectType.Freeze,
            StatusDuration = 2,
            VfxId = "hyorinmaru_dragon",
            AllowedClasses = new[] { Cleric, SkeletonMage }
        },
        new()
        {
            Id = "ryujin_jakka",
            Name = "Ryujin Jakka",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Fire,
            Description = "Encloses enemies in a twelve-pillar solar flame fortress cleft by a blazing greatsword.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 28,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "ryujin_jakka",
            AllowedClasses = new[] { Knight, SkeletonMage }
        },
        new()
        {
            Id = "gran_rey_cero",
            Name = "Gran Rey Cero",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Cosmic,
            Description = "Fires a space-warping royal crimson-blue Cero beam that tears across the battlefield.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "gran_rey_cero",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },

        // --- Wave 7B: Naruto Ultimates (4) ---
        new()
        {
            Id = "susanoo_slash",
            Name = "Susanoo Slash",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Arcane,
            Description = "Manifests a spectral violet ribcage and cleaves the battlefield with a giant spirit blade.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "susanoo_slash",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "tsukuyomi",
            Name = "Tsukuyomi",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Shadow,
            Description = "Raises a crimson Blood Moon over the arena to shatter enemy minds in illusory pillars.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 24,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "tsukuyomi",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "shinra_tensei",
            Name = "Shinra Tensei",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Time,
            Description = "Unleashes an almighty gravitational repulsion sphere that shatters stone across the AoE.",
            Range = 0,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 26,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "shinra_tensei",
            AllowedClasses = new[] { Cleric, SkeletonMage }
        },
        new()
        {
            Id = "bijuu_dama",
            Name = "Bijuu Dama",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Shadow,
            Description = "Compresses crimson and azure chakra into a hyper-dense violet sphere that triggers a mushroom blast.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 33,
            MpCost = 32,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "bijuu_dama",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },

        // --- Wave 7C: Hunter x Hunter Ultimates (4) ---
        new()
        {
            Id = "chain_jail",
            Name = "Chain Jail",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Holy,
            Description = "Coils golden Nen chains around the target and plunges a Judgment blade into its core.",
            Range = 4,
            AoeRadius = 0,
            AreaShape = SpellAreaShape.Single,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 23,
            MpCost = 18,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 3,
            VfxId = "chain_jail",
            AllowedClasses = new[] { Knight, Cleric }
        },
        new()
        {
            Id = "dragon_dive",
            Name = "Dragon Dive",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Holy,
            Description = "Shatters a soaring golden aura dragon into a torrential rain of piercing Nen spears.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 31,
            MpCost = 28,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "dragon_dive",
            AllowedClasses = new[] { Archer, Cleric }
        },
        new()
        {
            Id = "emperor_time",
            Name = "Emperor Time",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Fire,
            Description = "Awakens scarlet Nen mastery with six orbiting category orbs, hastening nearby allies.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Buff,
            Power = 0,
            MpCost = 18,
            StatusApplied = StatusEffectType.Haste,
            StatusDuration = 3,
            VfxId = "emperor_time",
            AllowedClasses = new[] { Cleric, Chemist, Knight }
        },
        new()
        {
            Id = "deep_purple_smoke",
            Name = "Deep Purple",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Shadow,
            Description = "Engulfs enemies in a swirling violet Smoky Jail vortex that clouds and slows foes.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 20,
            MpCost = 18,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 3,
            VfxId = "deep_purple_smoke",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },

        // --- Wave 7D: Dragon Ball Ultimates (4) ---
        new()
        {
            Id = "destructo_disc",
            Name = "Destructo Disc",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Holy,
            Description = "Hurls a razor-sharp spinning golden energy saw disc that slices clean through a line.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 25,
            MpCost = 18,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "destructo_disc",
            AllowedClasses = new[] { Archer, Knight }
        },
        new()
        {
            Id = "galick_gun",
            Name = "Galick Gun",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Arcane,
            Description = "Blasts a royal purple-magenta plasma cannon beam tearing across a line of foes.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 24,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "galick_gun",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },
        new()
        {
            Id = "big_bang_attack",
            Name = "Big Bang Attack",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Water,
            Description = "Fires a dense sapphire ki sphere that detonates into an atomic mushroom blast.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "big_bang_attack",
            AllowedClasses = new[] { Chemist, Knight }
        },
        new()
        {
            Id = "hakai",
            Name = "Hakai",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Shadow,
            Description = "Condenses a God of Destruction erasure orb that disintegrates targets into violet stardust.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 35,
            MpCost = 34,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "hakai",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },

        // --- Wave 8A: Classic FFT Summons #2 (4) ---
        new()
        {
            Id = "leviathan_tsunami",
            Name = "Leviathan: Tsunami",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Water,
            Description = "Summons the sea serpent Leviathan to sweep enemies in a foaming azure tidal wave.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 26,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "leviathan_tsunami",
            AllowedClasses = new[] { Cleric, Chemist }
        },
        new()
        {
            Id = "alexander_divine_judgment",
            Name = "Alexander: Judgment",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Holy,
            Description = "Calls down sacred cathedral laser columns from a floating golden sky-fortress.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 28,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "alexander_divine_judgment",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "odin_gungnir",
            Name = "Odin: Gungnir",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Spirit,
            Description = "Hurls Odin's colossal astral spear Gungnir through a violet sky-gate in a shockwave slam.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Cross,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 24,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "odin_gungnir",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "carbuncle_ruby_light",
            Name = "Carbuncle: Ruby Light",
            School = SpellSchool.Summon,
            Theme = VfxTheme.Holy,
            Description = "Raises a radiant crimson ruby prism that grants protective Shell barriers to allies.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Buff,
            Power = 0,
            MpCost = 18,
            StatusApplied = StatusEffectType.Shell,
            StatusDuration = 3,
            VfxId = "carbuncle_ruby_light",
            AllowedClasses = new[] { Cleric, Chemist }
        },

        // --- Wave 8B: Blue Magic Classics (4) ---
        new()
        {
            Id = "bad_breath",
            Name = "Bad Breath",
            School = SpellSchool.Alchemy,
            Theme = VfxTheme.Poison,
            Description = "Exhales a billowing multicolored Malboro miasma cloud inflicting toxic venom.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 18,
            MpCost = 18,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 4,
            VfxId = "bad_breath",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },
        new()
        {
            Id = "white_wind",
            Name = "White Wind",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Healing,
            Description = "Sweeps pearlescent emerald healing breezes across allies, restoring health and Regen.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Heal,
            Power = 24,
            MpCost = 18,
            StatusApplied = StatusEffectType.Regen,
            StatusDuration = 3,
            VfxId = "white_wind",
            AllowedClasses = new[] { Cleric, Chemist }
        },
        new()
        {
            Id = "mighty_guard",
            Name = "Mighty Guard",
            School = SpellSchool.WhiteMagic,
            Theme = VfxTheme.Holy,
            Description = "Encases allies in triple-tier crystalline hexagonal shields granting Protect.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Ally,
            EffectType = SpellEffectType.Buff,
            Power = 0,
            MpCost = 20,
            StatusApplied = StatusEffectType.Protect,
            StatusDuration = 3,
            VfxId = "mighty_guard",
            AllowedClasses = new[] { Cleric, Knight }
        },
        new()
        {
            Id = "flare_star",
            Name = "Flare Star",
            School = SpellSchool.Cosmic,
            Theme = VfxTheme.Fire,
            Description = "Converges eight orbiting miniature suns into a blazing crimson-gold detonation.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 26,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "flare_star",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },

        // --- Wave 8C: Bonus Bleach & Naruto Ultimates (4) ---
        new()
        {
            Id = "katen_kyokotsu",
            Name = "Katen Kyokotsu",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Weaves scarlet theater threads and twin shadow-ink cleaves through enemies.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 24,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "katen_kyokotsu",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "chibaku_tensei",
            Name = "Chibaku Tensei",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Earth,
            Description = "Raises a black gravity core that tears boulders from the earth into a crushing planetoid.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 32,
            MpCost = 30,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "chibaku_tensei",
            AllowedClasses = new[] { SkeletonMage, Cleric }
        },
        new()
        {
            Id = "night_guy",
            Name = "Night Guy",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Fire,
            Description = "Unleashes an Eight-Gates crimson vapor dragon charging destructively across a line.",
            Range = 5,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 33,
            MpCost = 28,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "night_guy",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "rasengan_barrage",
            Name = "Odama Rasengan",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Water,
            Description = "Slams a gigantic swirling royal-azure chakra sphere down in hurricane shockwaves.",
            Range = 3,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 25,
            MpCost = 18,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "rasengan_barrage",
            AllowedClasses = new[] { Knight, Archer }
        },

        // --- Wave 8D: Bonus HxH & Dragon Ball Ultimates (4) ---
        new()
        {
            Id = "pain_packer_rising_sun",
            Name = "Pain Packer: Rising Sun",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Fire,
            Description = "Raises a blazing miniature crimson sun that scorches the entire battlefield.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 32,
            MpCost = 30,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "pain_packer_rising_sun",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },
        new()
        {
            Id = "ultra_instinct_burst",
            Name = "Ultra Instinct",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Cosmic,
            Description = "Awakens liquid silver-blue starlight aura releasing a serene galaxy shockwave.",
            Range = 0,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Self,
            EffectType = SpellEffectType.Buff,
            Power = 0,
            MpCost = 22,
            StatusApplied = StatusEffectType.Haste,
            StatusDuration = 4,
            VfxId = "ultra_instinct_burst",
            AllowedClasses = new[] { Knight, Archer, Cleric }
        },
        new()
        {
            Id = "spirit_sword",
            Name = "Spirit Sword",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Holy,
            Description = "Telescopes a colossal golden ki blade that cleaves straight through a line of foes.",
            Range = 5,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 24,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "spirit_sword",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "hellzone_grenade",
            Name = "Hellzone Grenade",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Holy,
            Description = "Surrounds the target in sixteen hovering golden ki orbs that converge simultaneously.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "hellzone_grenade",
            AllowedClasses = new[] { Archer, Chemist, SkeletonMage }
        },

        // --- Wave 9A: Bleach Pack #3 Ultimates (4) ---
        new()
        {
            Id = "mugetsu",
            Name = "Mugetsu",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Shadow,
            Description = "Unleashes the Final Getsuga Tensho as a sky-cleaving pitch-black ink eclipse wall.",
            Range = 6,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 36,
            MpCost = 34,
            StatusApplied = StatusEffectType.Doom,
            StatusDuration = 2,
            VfxId = "mugetsu",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "kyoka_suigetsu",
            Name = "Kyoka Suigetsu",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Arcane,
            Description = "Encircles targets in water-mirror prisms that shatter into hypnotic glass shards.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 26,
            MpCost = 22,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 3,
            VfxId = "kyoka_suigetsu",
            AllowedClasses = new[] { Cleric, SkeletonMage }
        },
        new()
        {
            Id = "benihime_crimson",
            Name = "Benihime Crimson Web",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Fire,
            Description = "Projects a crimson blood-mist shield and weaves an explosive scarlet razor net.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 24,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "benihime_crimson",
            AllowedClasses = new[] { Chemist, Knight }
        },
        new()
        {
            Id = "zanka_no_tachi_south",
            Name = "Zanka no Tachi: South",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Fire,
            Description = "Splits the scorched earth to raise charred obsidian ash blades in volcanic soot.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 32,
            MpCost = 28,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "zanka_no_tachi_south",
            AllowedClasses = new[] { SkeletonCaptain, SkeletonMage }
        },

        // --- Wave 9B: Naruto Pack #3 Ultimates (4) ---
        new()
        {
            Id = "kamui_vortex",
            Name = "Kamui Vortex",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Shadow,
            Description = "Twists space into a spiraling Mangekyo pinhole that tears foes into another dimension.",
            Range = 5,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 26,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "kamui_vortex",
            AllowedClasses = new[] { SkeletonMage, Archer }
        },
        new()
        {
            Id = "water_dragon_jutsu",
            Name = "Water Dragon Bullet",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Water,
            Description = "Summons twin coiling sapphire water dragons that crash down in foaming ocean spouts.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 27,
            MpCost = 22,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "water_dragon_jutsu",
            AllowedClasses = new[] { Cleric, Archer }
        },
        new()
        {
            Id = "sand_coffin_burial",
            Name = "Sand Burial",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Earth,
            Description = "Encases the target inside a towering sandstone pyramid before crushing it in desert dust.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 24,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "sand_coffin_burial",
            AllowedClasses = new[] { Chemist, Skeleton }
        },
        new()
        {
            Id = "indra_arrow",
            Name = "Indra's Arrow",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Lightning,
            Description = "Draws a colossal Susanoo thunder bow and looses an apocalyptic violet lightning arrow.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 35,
            MpCost = 34,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 3,
            VfxId = "indra_arrow",
            AllowedClasses = new[] { Archer, SkeletonMage }
        },

        // --- Wave 9C: Hunter x Hunter & Dragon Ball Pack #3 Ultimates (4) ---
        new()
        {
            Id = "rose_bomb",
            Name = "Miniature Rose",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Fire,
            Description = "Detonates an iconic blooming crimson-orange rose cloud raining toxic volcanic fallout.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 36,
            MpCost = 34,
            StatusApplied = StatusEffectType.Poison,
            StatusDuration = 3,
            VfxId = "rose_bomb",
            AllowedClasses = new[] { Chemist, SkeletonMage }
        },
        new()
        {
            Id = "terpsichora_puppet",
            Name = "Terpsichora",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Shadow,
            Description = "Drops crimson marionette threads from a spectral halo to unleash rapid beast-claw slashes.",
            Range = 4,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 22,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "terpsichora_puppet",
            AllowedClasses = new[] { SkeletonCaptain, Knight }
        },
        new()
        {
            Id = "dragon_fist",
            Name = "Dragon Fist",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Holy,
            Description = "Blasts forward with Super Saiyan fury as a colossal Golden Shenron coils around the foe.",
            Range = 4,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 34,
            MpCost = 30,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "dragon_fist",
            AllowedClasses = new[] { Knight, Cleric }
        },
        new()
        {
            Id = "supernova_frieza",
            Name = "Supernova",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Fire,
            Description = "Drops a planet-buster orange-crimson miniature star that shatters the earth in magma.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 36,
            MpCost = 34,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 3,
            VfxId = "supernova_frieza",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },

        // --- Wave 10A: FFT Zodiac & Holy Sword Pack (4) ---
        new()
        {
            Id = "zodiac_summon",
            Name = "Zodiac: Serpentarius",
            School = SpellSchool.Cosmic,
            Theme = VfxTheme.Cosmic,
            Description = "Summons the legendary thirteenth Zodiac starlight obelisks and celestial prism beam.",
            Range = 6,
            AoeRadius = 3,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 36,
            MpCost = 36,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "zodiac_summon",
            AllowedClasses = new[] { Cleric, SkeletonMage }
        },
        new()
        {
            Id = "hallowed_bolt",
            Name = "Hallowed Bolt",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Lightning,
            Description = "Calls emerald-gold holy thunderbolts erupting a cruciform sacred blade and crystals.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 24,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "hallowed_bolt",
            AllowedClasses = new[] { Knight, Cleric }
        },
        new()
        {
            Id = "divine_ruination",
            Name = "Divine Ruination",
            School = SpellSchool.SwordArts,
            Theme = VfxTheme.Holy,
            Description = "Sends five cascading golden-rose cathedral pillars and spinning holy crosses down a line.",
            Range = 5,
            AoeRadius = 4,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 31,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "divine_ruination",
            AllowedClasses = new[] { Knight, Cleric }
        },
        new()
        {
            Id = "cyclops_summon",
            Name = "Cyclops",
            School = SpellSchool.Arcane,
            Theme = VfxTheme.Arcane,
            Description = "Manifests a colossal eldritch astral eye overhead firing an emerald-gold arcane beam.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.AnyTile,
            EffectType = SpellEffectType.Damage,
            Power = 30,
            MpCost = 26,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "cyclops_summon",
            AllowedClasses = new[] { SkeletonMage, Chemist }
        },

        // --- Wave 10B: Anime Cross-Series Finale Pack (4) ---
        new()
        {
            Id = "shikai_zabimaru",
            Name = "Hihio Zabimaru",
            School = SpellSchool.Bleach,
            Theme = VfxTheme.Fire,
            Description = "Unfurls a twelve-segment crimson bone-snake whip blade coiling violently onto the foe.",
            Range = 5,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 22,
            StatusApplied = StatusEffectType.None,
            StatusDuration = 0,
            VfxId = "shikai_zabimaru",
            AllowedClasses = new[] { Knight, SkeletonCaptain }
        },
        new()
        {
            Id = "eight_trigrams_64_palms",
            Name = "8 Trigrams 64 Palms",
            School = SpellSchool.Naruto,
            Theme = VfxTheme.Water,
            Description = "Opens a giant glowing Bagua mandala and bombards the foe with rapid Gentle Fist bursts.",
            Range = 3,
            AoeRadius = 1,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 29,
            MpCost = 24,
            StatusApplied = StatusEffectType.Slow,
            StatusDuration = 2,
            VfxId = "eight_trigrams_64_palms",
            AllowedClasses = new[] { Knight, Cleric }
        },
        new()
        {
            Id = "jajanken_scissors",
            Name = "Jajanken: Scissors",
            School = SpellSchool.HunterXHunter,
            Theme = VfxTheme.Holy,
            Description = "Telescopes a blazing golden Transmuter Nen blade cleaving twin fiery crescent arcs.",
            Range = 3,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Line,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 28,
            MpCost = 20,
            StatusApplied = StatusEffectType.Burn,
            StatusDuration = 2,
            VfxId = "jajanken_scissors",
            AllowedClasses = new[] { Knight, Archer }
        },
        new()
        {
            Id = "warp_kamehameha",
            Name = "Warp Kamehameha",
            School = SpellSchool.DragonBall,
            Theme = VfxTheme.Lightning,
            Description = "Teleports instantaneously beside the target to unleash a point-blank azure plasma blast.",
            Range = 6,
            AoeRadius = 2,
            AreaShape = SpellAreaShape.Diamond,
            TargetType = SpellTargetType.Enemy,
            EffectType = SpellEffectType.Damage,
            Power = 35,
            MpCost = 32,
            StatusApplied = StatusEffectType.Shock,
            StatusDuration = 2,
            VfxId = "warp_kamehameha",
            AllowedClasses = new[] { Knight, Archer, Cleric }
        }
    };

    private static readonly Dictionary<string, SpellDefinition> ById =
        Catalog.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string[]> SignatureLoadouts = new(StringComparer.OrdinalIgnoreCase)
    {
        [Knight] = new[]
        {
            "spirit_blades", "stasis_sword", "lightning_stab", "northswains_strike",
            "getsuga_tensho", "jajanken_rock", "kamehameha", "dimensional_slash"
        },
        [Cleric] = new[]
        {
            "curaga", "holy", "sanctum_beam", "aegis_barrier",
            "haste", "hyakushiki_kannon", "spirit_bomb", "ultima"
        },
        [Chemist] = new[]
        {
            "elixir_burst", "alchemical_bomb", "venom_cloud", "phoenix_flame",
            "bungee_gum_star", "cero_oscuras", "big_bang_attack", "prism_refraction"
        },
        [Archer] = new[]
        {
            "rain_of_arrows", "solar_arrow", "rasenshuriken", "chidori",
            "godspeed_narukami", "special_beam_cannon", "destructo_disc", "senbonzakura_kageyoshi"
        },
        [Skeleton] = new[]
        {
            "sanguine_sword", "doom_curse", "rock_spike_wave",
            "shadow_shuriken", "amaterasu", "deep_purple_smoke"
        },
        [SkeletonCaptain] = new[]
        {
            "dark_flare", "sanguine_sword", "getsuga_tensho", "susanoo_slash",
            "tensa_zangetsu_burst", "dimensional_slash", "abyssal_rift"
        },
        [SkeletonMage] = new[]
        {
            "fireball", "ice_lances", "chain_lightning", "kurohitsugi",
            "kirin", "meteor", "galick_gun", "hakai"
        }
    };

    private static readonly string[] DefaultFallbackIds =
    {
        "fireball", "ice_lances", "chain_lightning", "curaga",
        "spirit_blades", "haste", "arcane_missiles"
    };

    public static IReadOnlyList<SpellDefinition> All => Catalog;

    public static SpellDefinition? GetById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return ById.TryGetValue(id, out SpellDefinition? spell) ? spell : null;
    }

    public static IReadOnlyList<SpellDefinition> GetForExpertise(string expertise)
    {
        if (!string.IsNullOrWhiteSpace(expertise) && SignatureLoadouts.TryGetValue(expertise.Trim(), out string[]? ids))
        {
            return ResolveSpellIds(ids);
        }

        if (!string.IsNullOrWhiteSpace(expertise))
        {
            List<SpellDefinition> matched = Catalog
                .Where(s => s.AllowedClasses.Any(c => string.Equals(c, expertise.Trim(), StringComparison.OrdinalIgnoreCase)))
                .Take(8)
                .ToList();

            if (matched.Count > 0)
            {
                return matched;
            }
        }

        return ResolveSpellIds(DefaultFallbackIds);
    }

    public static IReadOnlyList<SpellDefinition> GetBySchool(SpellSchool school)
    {
        return Catalog.Where(s => s.School == school).ToList();
    }

    private static IReadOnlyList<SpellDefinition> ResolveSpellIds(IEnumerable<string> ids)
    {
        List<SpellDefinition> result = new();
        foreach (string id in ids)
        {
            if (ById.TryGetValue(id, out SpellDefinition? spell))
            {
                result.Add(spell);
            }
        }

        return result;
    }
}
